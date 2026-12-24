"""Erzeugt alle Bilder der Probe #1528 (Moos- und Erdschicht) neu und misst, was die README nennt.

Braucht den Branch chore/moos-erde-shader-1528 (der Probecode steckt im Spiel, nicht in diesem Skript), das .NET SDK
und ffmpeg im PATH. Nur numpy wird zusaetzlich gebraucht (liegt im Python von Blender):

    "<Blender>/5.3/python/bin/python.exe" -I design/proben/effekte/moos-erde-1528/erzeugen.py [--vorher <Ordner>]

--vorher: Ordner eines unveraenderten main-Checkouts (wird gebaut). Damit zusaetzlich Bitgleichheit bei Staerke 0 und
die Bildzeit vorher/nachher pruefen. Alle Spielstarts sind unsichtbar (--hidden). Zwischenbilder liegen unter
tmp/moos-erde/ im Repository und werden am Ende geloescht (--behalten laesst sie liegen).
"""
import argparse
import functools
import os
import re
import shutil
import statistics
import struct
import subprocess
import sys
import zlib

import numpy as np

HIER = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HIER, "..", "..", "..", ".."))
TMP = os.path.join(REPO, "tmp", "moos-erde")
SPIEL = os.path.join("src", "SilverAndAsh.Game")
SCHRIFT = "C\\:/Windows/Fonts/consola.ttf"

STAERKEN = (("schwach 0.30", 0.3), ("mittel 0.55", 0.55), ("stark 0.90", 0.9))
SCHICHTEN = {"moosA": "Moos A (Fugen, Straehnen, Fuss, Kanten)", "moosB": "Moos B (Polster)", "erde": "Erde / Dreck"}
FLAECHEN = {"wand": "Wand", "boden": "Boden", "saeule": "Saeule", "treppe": "Treppe"}
# Kamera je Flaeche und Entfernung: Auge und Blickziel in Weltmetern (Szene mit Seed, also immer derselbe Raum).
KAMERAS = {
    "room-combat": {
        "wand-2m": ("80,1.6,148", "80,1.15,150"), "wand-9m": ("80,1.6,141", "80,1.2,150"),
        "boden-2m": ("80,1.6,147.6", "80,0,148.8"), "boden-9m": ("78,1.6,139", "79,0,148"),
    },
    "stairs-4m": {
        "saeule-2m": ("54.9,1.6,71.8", "56,1.0,74"), "saeule-9m": ("56.5,1.6,65", "56,1.4,74"),
        "treppe-2m": ("47,1.6,62", "47,0.7,65"), "treppe-9m": ("44,1.6,57", "47,1.1,65"),
    },
}
ECKE = ("67,1.7,133", "82,0.6,147")  # Abnahmebild: Wandecke in room-combat


# ---------- PNG ohne fremde Pakete ----------

def laden(pfad):
    b = open(pfad, "rb").read()
    i, idat, palette = 8, b"", None
    while i < len(b):
        n = struct.unpack(">I", b[i:i + 4])[0]
        typ, blk = b[i + 4:i + 8], b[i + 8:i + 8 + n]
        i += 12 + n
        if typ == b"IHDR":
            w, h, _, ct = struct.unpack(">IIBB", blk[:10])
        elif typ == b"IDAT":
            idat += blk
        elif typ == b"PLTE":
            palette = np.frombuffer(blk, np.uint8).reshape(-1, 3)
    roh = np.frombuffer(zlib.decompress(idat), np.uint8)
    ch = {0: 1, 2: 3, 3: 1, 6: 4}[ct]
    s = w * ch
    roh = roh.reshape(h, s + 1)
    aus = np.zeros((h, s), np.uint8)
    vorige = [0] * s
    for y in range(h):
        f, zeile = roh[y, 0], roh[y, 1:].tolist()
        for x in range(s):
            a = zeile[x - ch] if x >= ch else 0
            o = vorige[x]
            c = vorige[x - ch] if x >= ch else 0
            if f == 1:
                zeile[x] = (zeile[x] + a) & 255
            elif f == 2:
                zeile[x] = (zeile[x] + o) & 255
            elif f == 3:
                zeile[x] = (zeile[x] + (a + o) // 2) & 255
            elif f == 4:
                p = a + o - c
                pa, pb, pc = abs(p - a), abs(p - o), abs(p - c)
                zeile[x] = (zeile[x] + (a if pa <= pb and pa <= pc else o if pb <= pc else c)) & 255
        aus[y] = zeile
        vorige = zeile
    bild = aus.reshape(h, w, ch)
    if ct == 3:
        bild = palette[bild[:, :, 0]]
    return bild[:, :, :3].copy()


def speichern(pfad, bild):
    bild = np.ascontiguousarray(bild[:, :, :3].astype(np.uint8))
    h, w = bild.shape[:2]
    roh = np.zeros((h, w * 3 + 1), np.uint8)
    roh[:, 1:] = bild.reshape(h, w * 3)

    def chunk(typ, daten):
        return struct.pack(">I", len(daten)) + typ + daten + struct.pack(">I", zlib.crc32(typ + daten))

    open(pfad, "wb").write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 2, 0, 0, 0))
                           + chunk(b"IDAT", zlib.compress(roh.tobytes(), 9)) + chunk(b"IEND", b""))


def schild(text, breite, hoehe=22):
    pfad = os.path.join(TMP, "schild.png")
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "lavfi", "-i", f"color=c=0x100b14:s={breite}x{hoehe}", "-vf",
                    f"drawtext=fontfile='{SCHRIFT}':text='{text}':fontcolor=white:fontsize=15:x=6:y=4",
                    "-frames:v", "1", pfad], check=True)
    return laden(pfad)


def nebeneinander(kacheln, luecke=6):
    teile = []
    for k in kacheln:
        teile += [k, np.full((k.shape[0], luecke, 3), 255)]
    return np.concatenate(teile[:-1], 1)


def beschriftet(kacheln, texte):
    return nebeneinander([np.concatenate([schild(t, k.shape[1]), k], 0) for t, k in zip(texte, kacheln)])


# ---------- Spiel ----------

def zeile(name, auge, ziel, moos=0.0, stil=0, erde=0.0):
    return f"{name}|{auge}|{ziel}|{moos}|{stil}|{erde}"


def schicht_werte(schicht, staerke):
    return {"moosA": (staerke, 0, 0.0), "moosB": (staerke, 1, 0.0), "erde": (0.0, 0, staerke)}[schicht]


def spiel(projekt, argumente, umgebung=None):
    env = dict(os.environ, **(umgebung or {}))
    r = subprocess.run(["dotnet", "run", "--no-build", "--project", os.path.join(projekt, SPIEL), "--"] + argumente,
                       env=env, capture_output=True, text=True, encoding="utf-8", errors="replace")
    if r.returncode != 0:
        sys.exit(f"Spiel beendet mit {r.returncode}: {argumente}\n{r.stdout[-2000:]}\n{r.stderr[-2000:]}")
    return r.stdout


def fotos(ordnername, szene, zeilen):
    ordner = os.path.join(TMP, ordnername, szene)
    shutil.rmtree(ordner, ignore_errors=True)
    liste = os.path.join(TMP, f"{ordnername}-{szene}.txt")
    open(liste, "w").write("\n".join(zeilen) + "\n")
    spiel(REPO, ["--photo", szene, "--hidden", "--out", ordner], {"SA_SHOTS": liste})
    return ordner


# ---------- Bilder ----------

def blaetter():
    """Je Schicht und Entfernung ein Blatt: Zeilen = Flaechen, Spalten = ohne/schwach/mittel/stark."""
    ordner = {}
    for szene, ansichten in KAMERAS.items():
        zeilen = []
        for ansicht, (auge, ziel) in ansichten.items():
            zeilen.append(zeile(f"{ansicht}_aus", auge, ziel))
            for schicht in SCHICHTEN:
                for _, s in STAERKEN:
                    zeilen.append(zeile(f"{ansicht}_{schicht}_{s}", auge, ziel, *schicht_werte(schicht, s)))
        ordner[szene] = fotos("blaetter", szene, zeilen)

    lesen = functools.lru_cache(maxsize=None)(laden)

    def bild(ansicht, name):
        szene = "room-combat" if ansicht in KAMERAS["room-combat"] else "stairs-4m"
        voll = lesen(os.path.join(ordner[szene], f"{ansicht}_{name}.png"))
        oben = 100 if ansicht.startswith("boden") else 60
        return voll[oben:oben + 360, 187:667]

    for schicht, titel in SCHICHTEN.items():
        for weite in ("2m", "9m"):
            koepfe = [f"{titel}, {weite}  -  ohne"] + [name for name, _ in STAERKEN]
            zeilen = [nebeneinander([schild(t, 480) for t in koepfe])]
            for schluessel, name in FLAECHEN.items():
                ansicht = f"{schluessel}-{weite}"
                reihe = nebeneinander([bild(ansicht, "aus")] + [bild(ansicht, f"{schicht}_{s}") for _, s in STAERKEN])
                zeilen += [schild(name, reihe.shape[1]), reihe]
            speichern(os.path.join(HIER, f"blatt_{schicht}_{weite}.png"), np.concatenate(zeilen, 0))
    return bild


def abnahme():
    werte = (("ohne Schicht", 0.0, 0.0), ("Moos A mittel", 0.55, 0.0), ("Erde mittel", 0.0, 0.55),
             ("beides mittel", 0.55, 0.55))
    ordner = fotos("abnahme", "room-combat",
                   [zeile(str(i), *ECKE, moos=m, erde=e) for i, (_, m, e) in enumerate(werte)])
    k = [laden(os.path.join(ordner, f"{i}.png")) for i in range(4)]
    oben = beschriftet(k[:2], [w[0] for w in werte[:2]])
    unten = beschriftet(k[2:], [w[0] for w in werte[2:]])
    speichern(os.path.join(HIER, "abnahme-raum.png"),
              np.concatenate([oben, np.full((6, oben.shape[1], 3), 255), unten], 0))


def beute_und_ghul():
    werte = (("ohne", 0.0), ("Moos A + Erde mittel", 0.55), ("Moos A + Erde stark", 0.9))
    reihen, roh = [], {}
    for szene, was in (("ghoul-4m", "Ghul 4 m"), ("loot-shimmer-3m", "Beute 3 m")):
        ordner = fotos("figuren", szene, [zeile(str(i), "-", "-", moos=s, erde=s) for i, (_, s) in enumerate(werte)])
        k = [laden(os.path.join(ordner, f"{i}.png")) for i in range(3)]
        roh[szene] = k
        reihen.append(beschriftet(k, [f"{was}  -  {w[0]}" for w in werte]))
    speichern(os.path.join(HIER, "beute-und-ghul.png"),
              np.concatenate([reihen[0], np.full((6, reihen[0].shape[1], 3), 255), reihen[1]], 0))
    return roh


def nah(bild):
    """Fuenffach vergroesserter Wandfuss (2 m, stark): Texelraster, Lichtkante, Unterkante."""
    k = [np.repeat(np.repeat(bild("wand-2m", f"{s}_0.9")[180:330, 143:343], 5, 0), 5, 1) for s in SCHICHTEN]
    speichern(os.path.join(HIER, "nah-wandfuss.png"), beschriftet(k, ["Moos A", "Moos B", "Erde"]))


def gang():
    """Kurzer Clip: die Kamera geht in 2,3 s von 5 m auf 2 m an die Wand (ruhig im Raum oder schwimmend?)."""
    bilder, werte = 28, (("Moos A mittel", 0.55, 0, 0.0), ("Moos B mittel", 0.55, 1, 0.0),
                         ("Moos A + Erde mittel", 0.55, 0, 0.55))
    zeilen = []
    for n in range(bilder):
        z = 145.0 + 3.0 * n / (bilder - 1)
        for i, (_, moos, stil, erde) in enumerate(werte):
            zeilen.append(zeile(f"{i}_{n:02d}", f"80,1.6,{z:.3f}", f"80,0.8,{z + 2:.3f}", moos, stil, erde))
    ordner = fotos("gang", "room-combat", zeilen)
    folge = os.path.join(TMP, "gang-folge")
    os.makedirs(folge, exist_ok=True)
    koepfe = [schild(w[0], 320) for w in werte]
    for n in range(bilder):
        k = [laden(os.path.join(ordner, f"{i}_{n:02d}.png"))[180:420, 267:587] for i in range(3)]
        speichern(os.path.join(folge, f"{n:02d}.png"),
                  nebeneinander([np.concatenate([kopf, t], 0) for kopf, t in zip(koepfe, k)]))
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-framerate", "12", "-i", os.path.join(folge, "%02d.png"), "-vf",
                    "split[a][b];[a]palettegen=max_colors=64:stats_mode=full[p];[b][p]paletteuse=dither=none",
                    os.path.join(HIER, "gang.gif")], check=True)


# ---------- Messen ----------

HELL = np.array([0.299, 0.587, 0.114])


def messen(bild, figuren):
    print("\nAnteil der Bildpunkte auf Bloecken, die die Schicht aendert (Mittel ueber 4 Flaechen, min-max):")
    for schicht in SCHICHTEN:
        for weite in ("2m", "9m"):
            teile = []
            for _, s in STAERKEN:
                anteile = []
                for f in FLAECHEN:
                    a = bild(f"{f}-{weite}", "aus").astype(int)
                    b = bild(f"{f}-{weite}", f"{schicht}_{s}").astype(int)
                    anteile.append((np.abs(a - b).sum(2) > 12)[a @ HELL > 22].mean() * 100)
                teile.append(f"{s}: {np.mean(anteile):.0f} % ({min(anteile):.0f}-{max(anteile):.0f})")
            print(f"  {schicht} {weite}: " + "  ".join(teile))
    print("Mittlere Helligkeit (0-255), 2 m Wand und Boden, stark:")
    for schicht in SCHICHTEN:
        stein, deckt, farbe = [], [], []
        for ansicht in ("wand-2m", "boden-2m"):
            a = bild(ansicht, "aus").astype(int)
            b = bild(ansicht, f"{schicht}_0.9").astype(int)
            m = np.abs(a - b).sum(2) > 12
            stein.append(a[~m] @ HELL)
            deckt.append(b[m] @ HELL)
            farbe.append(b[m])
        print(f"  {schicht}: Stein {np.concatenate(stein).mean():.0f}, Schicht {np.concatenate(deckt).mean():.0f},"
              f" Mittelfarbe {np.round(np.concatenate(farbe).mean(0)).astype(int)}")
    ohne, stark = figuren["ghoul-4m"][0].astype(int), figuren["ghoul-4m"][2].astype(int)
    haut = ohne[210:300, 395:460]
    maske = (haut[:, :, 1] > 90) & (haut[:, :, 1] >= haut[:, :, 2])
    um = np.abs(ohne - stark).sum(2) > 12
    um[:190] = False
    um[340:] = False
    um[:, :300] = False
    um[:, 560:] = False
    print(f"Ghul-Haut {(haut[maske] @ HELL).mean():.0f}, Schicht um ihn (stark) {(stark[um] @ HELL).mean():.0f}")
    beute = figuren["loot-shimmer-3m"][2].astype(int)[200:260, 210:265]
    gruen = (beute[:, :, 1] > beute[:, :, 0] + 25) & (beute[:, :, 1] > beute[:, :, 2] + 25) & (beute @ HELL > 70)
    print(f"Gewoehnliche Beute (gruen) {(beute[gruen] @ HELL).mean():.0f},"
          f" Farbe {np.round(beute[gruen].mean(0)).astype(int)}")


def flimmern():
    """Wie viele Bildpunkte aendern sich stark, wenn die Kamera um 1 cm zur Seite geht (9 m, ohne/mit Schicht)."""
    werte = (("ohne", 0.0, 0, 0.0), ("Moos A stark", 0.9, 0, 0.0), ("Moos B stark", 0.9, 1, 0.0),
             ("Erde stark", 0.0, 0, 0.9))
    zeilen = []
    for i, (_, moos, stil, erde) in enumerate(werte):
        for k in range(6):
            x = 80.0 + 0.01 * k
            zeilen.append(zeile(f"{i}_{k}", f"{x:.2f},1.6,141", f"{x:.2f},1.2,150", moos, stil, erde))
    ordner = fotos("flimmern", "room-combat", zeilen)
    print("Flimmern bei 9 m: Anteil Bildpunkte mit Helligkeitssprung > 20 je 1 cm Kameraschritt:")
    for i, (name, *_) in enumerate(werte):
        k = [laden(os.path.join(ordner, f"{i}_{n}.png")).astype(float) @ HELL for n in range(6)]
        anteil = np.mean([(np.abs(k[n + 1] - k[n]) > 20).mean() for n in range(5)]) * 100
        print(f"  {name}: {anteil:.2f} %")


def bitgleich(vorher):
    gleich, anders = 0, []
    for szene in ("room-combat", "stairs-4m", "column-intact-6m", "ghoul-4m", "loot-shimmer-3m", "room-corridor"):
        a, b = os.path.join(TMP, "bit-vorher", szene), os.path.join(TMP, "bit-nachher", szene)
        for projekt, ziel in ((vorher, a), (REPO, b)):
            shutil.rmtree(ziel, ignore_errors=True)
            spiel(projekt, ["--photo", szene, "--hidden", "--out", ziel])
        for datei in sorted(os.listdir(a)):
            if not datei.endswith(".png"):
                continue
            if open(os.path.join(a, datei), "rb").read() == open(os.path.join(b, datei), "rb").read():
                gleich += 1
            else:
                anders.append(datei)
    print(f"\nStaerke 0 gegen main: {gleich} Bilder bytegleich, abweichend: {anders or 'keine'}")


def bildzeit(vorher, wiederholungen=3):
    faelle = (("main", vorher, 0, 0, 0), ("Probe, Staerke 0", REPO, 0, 0, 0), ("Moos A 0.9", REPO, 0.9, 0, 0),
              ("Moos B 0.9", REPO, 0.9, 1, 0), ("Erde 0.9", REPO, 0, 0, 0.9), ("beides 0.9", REPO, 0.9, 0, 0.9))
    werte = {}
    for _ in range(wiederholungen):
        for szene in ("room-combat", "stairs-4m"):
            for name, projekt, moos, stil, erde in faelle:
                aus = spiel(projekt, ["--bench", szene, "--hidden"],
                            {"SA_MOSS": str(moos), "SA_STYLE": str(stil), "SA_EARTH": str(erde)})
                m = re.search(r"mean ([\d.]+) ms.*?median ([\d.]+) ms", aus)
                werte.setdefault((szene, name), []).append(float(m.group(2)))
    print("\nBildzeit, Median je Lauf in ms (Debug-Bau, 1280 x 720); Mitte der Laeufe und Spanne:")
    for (szene, name), v in werte.items():
        print(f"  {szene:12s} {name:18s} {statistics.median(v):6.2f}  ({min(v):.2f}-{max(v):.2f})")


def main():
    args = argparse.ArgumentParser()
    args.add_argument("--vorher")
    args.add_argument("--behalten", action="store_true")
    args = args.parse_args()
    os.makedirs(TMP, exist_ok=True)
    for projekt in filter(None, (REPO, args.vorher)):
        subprocess.run(["dotnet", "build", os.path.join(projekt, SPIEL), "-v", "q", "--nologo"], check=True)
    bild = blaetter()
    abnahme()
    figuren = beute_und_ghul()
    nah(bild)
    gang()
    messen(bild, figuren)
    flimmern()
    subprocess.run([sys.executable, "-I", os.path.join(REPO, "tools", "png_schlank.py"), HIER], check=True)
    if args.vorher:
        bitgleich(os.path.abspath(args.vorher))
        bildzeit(os.path.abspath(args.vorher))
    if not args.behalten:
        shutil.rmtree(TMP, ignore_errors=True)


if __name__ == "__main__":
    main()
