"""Kerzenlicht-Probe (#1419, Runde 2): baut das Spiel, laesst die verborgene Probe laufen und macht daraus
mp4s, Vergleichsbilder, Bildstreifen und Messwerte. Braucht den Probe-Einbau (src/SilverAndAsh.Game/Probe und
assets/shaders/level.fs dieses Branches), dotnet, ffmpeg und Python (nur Standardbibliothek).

    python design/proben/effekte/kerzenflammen-1419/runde2/erzeugen.py            alles
    python design/proben/effekte/kerzenflammen-1419/runde2/erzeugen.py --nur-bilder   Probenlauf vorhanden
"""
import os
import shutil
import subprocess
import sys

HIER = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HIER, "..", "..", "..", "..", ".."))
ARBEIT = os.path.join(REPO, "artifacts")                # von Git ignoriert
ROH = os.path.join(ARBEIT, "kerzenlicht")
BREITE, HOEHE, BILDER, FPS = 854, 480, 120, 20
STAERKEN = ("ohne", "dezent", "kraeftig")
SCHRIFT = "fontfile='C\\:/Windows/Fonts/arial.ttf':fontcolor=0xEBE6F0:box=1:boxcolor=0x100B14:boxborderw=4"
NAMEN = {"ohne": "ohne Licht", "dezent": "dezent", "kraeftig": "kräftig", "kraeftig-ohne-schein": "kräftig ohne Schein"}


def lauf():
    tmp = os.path.join(ARBEIT, "tmp")
    os.makedirs(tmp, exist_ok=True)
    shutil.rmtree(ROH, ignore_errors=True)
    umgebung = dict(os.environ, TEMP=tmp, TMP=tmp, SILVERANDASH_LIGHTPROBE=os.path.join(
        REPO, "design", "proben", "grafik", "props-paket1-1399", "modell", "kerzenstaender.glb"))
    subprocess.run(["dotnet", "build", "src/SilverAndAsh.Game", "-v", "q", "--nologo"], cwd=REPO, env=umgebung, check=True)
    # --hidden: nie ein sichtbares Fenster; --no-enemies und --seed: jedes Mal derselbe Raum.
    befehl = ["dotnet", "run", "--no-build", "--project", "src/SilverAndAsh.Game", "--",
              "--room", os.path.join(HIER, "combat", "kerzenraum.txt"), "--no-enemies", "--seed", "7",
              "--photo", "entrance", "--hidden", "--out", ROH]
    ergebnis = subprocess.run(befehl, cwd=REPO, env=umgebung, check=True, capture_output=True, text=True, timeout=600)
    zeilen = [z for z in ergebnis.stdout.splitlines() if z.startswith("PROBE")]
    with open(os.path.join(ARBEIT, "probe.log"), "w", encoding="utf-8") as datei:
        datei.write("\n".join(zeilen) + "\n")


def ffmpeg(*argumente):
    subprocess.run(["ffmpeg", "-v", "error", "-y", *argumente], check=True)


def bild(ansicht, staerke, nummer=None):
    ordner = os.path.join(ROH, f"{ansicht}-{staerke}")
    return os.path.join(ordner, "%03d.png" if nummer is None else f"{nummer:03d}.png")


def folge(ansicht, staerke):
    return ["-framerate", str(FPS), "-i", bild(ansicht, staerke)]


def nebeneinander(staerken, filter_je_bild, groesse=13):
    teile = [f"[{i}]{filter_je_bild},drawtext={SCHRIFT}:fontsize={groesse}:x=6:y=6:text='{NAMEN[s]}'[v{i}]"
             for i, s in enumerate(staerken)]
    marken = "".join(f"[v{i}]" for i in range(len(staerken)))
    return ";".join(teile) + f";{marken}hstack={len(staerken)}"


def mp4(eingaben, filter_, ziel):
    ffmpeg(*eingaben, "-filter_complex", filter_, "-c:v", "libx264", "-crf", "22", "-preset", "slow",
           "-pix_fmt", "yuv420p", "-movflags", "+faststart", os.path.join(HIER, ziel))


def lieferungen():
    doppelt = "scale=iw*2:ih*2:flags=neighbor"
    for ansicht, staerke in (("3m", "dezent"), ("3m", "kraeftig"), ("10m", "kraeftig")):
        mp4(folge(ansicht, staerke), f"[0]{doppelt}", f"kerzen-{ansicht}-{staerke}.mp4")
    # Das angenommene Ergebnis: kraeftig, ohne die Leuchtpunkte.
    for ansicht in ("3m", "10m"):
        mp4(folge(ansicht, "kraeftig-ohne-schein"), f"[0]{doppelt}", f"angenommen-{ansicht}.mp4")

    eingaben = [a for s in STAERKEN for a in folge("3m", s)]
    mp4(eingaben, nebeneinander(STAERKEN, "crop=284:320:285:90") + f",{doppelt}", "kerzen-3m-vergleich.mp4")

    for ansicht in ("3m", "10m"):
        eingaben = [a for s in STAERKEN for a in ("-i", bild(ansicht, s, 0))]
        ausschnitt = "crop=460:360:197:60" if ansicht == "3m" else "crop=460:360:197:80"
        ffmpeg(*eingaben, "-filter_complex", nebeneinander(STAERKEN, ausschnitt, 16), "-frames:v", "1",
               os.path.join(HIER, f"kerzen-{ansicht}-vergleich.png"))

    mit_und_ohne = ("ohne", "kraeftig", "kraeftig-ohne-schein")
    eingaben = [a for s in mit_und_ohne for a in ("-i", bild("3m", s, 0))]
    ffmpeg(*eingaben, "-filter_complex", nebeneinander(mit_und_ohne, "crop=110:90:372:185,scale=440:360:flags=neighbor", 16),
           "-frames:v", "1", os.path.join(HIER, "kerzen-detail.png"))

    # Streifen: zehn Bilder aus der ersten Sekunde (jedes zweite), oben dezent, unten kraeftig.
    reihen = []
    for i, staerke in enumerate(("dezent", "kraeftig")):
        reihen.append(f"[{i}]select='lt(n\\,20)*not(mod(n\\,2))',crop=110:90:372:185,"
                      f"scale=220:180:flags=neighbor,tile=10x1,drawtext={SCHRIFT}:fontsize=13:x=6:y=6:text='{NAMEN[staerke]}'[r{i}]")
    ffmpeg(*folge("3m", "dezent"), *folge("3m", "kraeftig"), "-filter_complex", ";".join(reihen) + ";[r0][r1]vstack",
           "-frames:v", "1", os.path.join(HIER, "kerzen-streifen.png"))


def pixel(pfad):
    roh = subprocess.run(["ffmpeg", "-v", "error", "-i", pfad, "-f", "rawvideo", "-pix_fmt", "rgb24", "-"],
                         check=True, capture_output=True).stdout
    assert len(roh) == BREITE * HOEHE * 3, pfad
    return roh


def mittel(roh, feld):
    """Mittlere Helligkeit (Rec. 601) und Rotanteil eines Feldes (x, y, Breite, Hoehe)."""
    x0, y0, w, h = feld
    r = g = b = 0
    for y in range(y0, y0 + h):
        zeile = roh[(y * BREITE + x0) * 3:(y * BREITE + x0 + w) * 3]
        r += sum(zeile[0::3])
        g += sum(zeile[1::3])
        b += sum(zeile[2::3])
    n = w * h
    return (0.299 * r + 0.587 * g + 0.114 * b) / n, r / max(1, b)


def flammen(roh, feld, rot, blau):
    """Hoehe und Breite der gelben Flecken im Feld: je zusammenhaengender Fleck (8er-Nachbarschaft)."""
    x0, y0, w, h = feld
    offen = set()
    for y in range(y0, y0 + h):
        for x in range(x0, x0 + w):
            r, g, b = roh[(y * BREITE + x) * 3:(y * BREITE + x) * 3 + 3]
            if r >= rot and g >= rot * 0.72 and b < r * blau:
                offen.add((x, y))
    flecken = []
    while offen:
        rand = [offen.pop()]
        fleck = [rand[0]]
        while rand:
            x, y = rand.pop()
            for nachbar in ((x + dx, y + dy) for dx in (-1, 0, 1) for dy in (-1, 0, 1)):
                if nachbar in offen:
                    offen.remove(nachbar)
                    rand.append(nachbar)
                    fleck.append(nachbar)
        xs, ys = [p[0] for p in fleck], [p[1] for p in fleck]
        flecken.append((min(xs), max(xs) - min(xs) + 1, max(ys) - min(ys) + 1, len(fleck)))
    groesste = sorted(flecken, key=lambda f: -f[3])[:3]
    return ", ".join(f"{b} x {h} px" for _, b, h, _ in sorted(groesste))


def messen():
    zeilen = []
    felder = {
        "3m": {"Wand neben den Kerzen": (470, 190, 40, 30), "Boden vor der Wand": (360, 318, 44, 24), "Wand am Bildrand": (20, 190, 40, 30)},
        "10m": {"Wand neben den Kerzen": (448, 232, 24, 16), "Boden vor der Wand": (448, 283, 24, 8), "Wand am Bildrand": (60, 232, 24, 16)},
    }
    for ansicht, teile in felder.items():
        daten = {s: [pixel(bild(ansicht, s, i)) for i in range(BILDER)] for s in STAERKEN}
        for name, feld in teile.items():
            grund = sum(mittel(b, feld)[0] for b in daten["ohne"]) / BILDER
            warm = mittel(daten["ohne"][0], feld)[1]
            zeilen.append(f"{ansicht} {name}: ohne Licht Helligkeit {grund:.1f} von 255, Rot/Blau {warm:.2f}")
            for staerke in ("dezent", "kraeftig"):
                werte = [mittel(b, feld)[0] for b in daten[staerke]]
                m = sum(werte) / BILDER
                schritt = max(abs(werte[i] - werte[i - 1]) for i in range(BILDER))
                zeilen.append(
                    f"{ansicht} {name}: {staerke} {m:.1f} (+{(m / grund - 1) * 100:.0f} %), Rot/Blau "
                    f"{mittel(daten[staerke][0], feld)[1]:.2f}, Schwankung {min(werte):.1f}..{max(werte):.1f} "
                    f"({(max(werte) - min(werte)) / m * 100:.1f} % Spitze-Spitze), groesster Sprung je Bild {schritt / m * 100:.1f} %")

        # Naht: Unterschied vom letzten zum ersten Bild gegen den zwischen zwei Nachbarbildern.
        k = daten["kraeftig"]
        unterschiede = [sum(x != y for x, y in zip(k[i - 1], k[i])) // 3 for i in range(BILDER)]
        zeilen.append(f"{ansicht} Naht (kraeftig): Bild 120 nach 1 aendert rund {unterschiede[0]} Pixel, "
                      f"Nachbarbilder sonst im Mittel {sum(unterschiede[1:]) // (BILDER - 1)}, hoechstens {max(unterschiede[1:])}")

    zeilen.append("3m Flammen (Bild 0, ohne Licht, gelbe Flecken): " + flammen(pixel(bild("3m", "ohne", 0)), (370, 180, 115, 70), 180, 0.62))
    zeilen.append("10m Flammen (Bild 0, ohne Licht, gelbe Flecken): " + flammen(pixel(bild("10m", "ohne", 0)), (405, 225, 46, 40), 80, 0.68))
    with open(os.path.join(ARBEIT, "probe.log"), encoding="utf-8") as datei:
        zeilen += ["", "Ausgabe der Probe (Lichtfaktor = Flackern, Zeit je Bild = Median aus fuenf Runden):"] + datei.read().split("\n")
    with open(os.path.join(HIER, "messwerte.txt"), "w", encoding="utf-8", newline="\n") as datei:
        datei.write("\n".join(zeilen).rstrip() + "\n")


if __name__ == "__main__":
    if "--nur-bilder" not in sys.argv:
        lauf()
    lieferungen()
    messen()
