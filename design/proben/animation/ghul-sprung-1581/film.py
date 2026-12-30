"""Setzt aus den Clips des Probe-Einbaus (spiel/) je Fassung einen beschrifteten Film und eine Bildfolge zusammen (#1581).

  film.py <ordner mit v2-leap-*/ und s2-leap-*/> <ordner mit log-*-leap-*.csv> <arbeitsordner> <zielordner> [Fassungen, sonst D]

Y ist Fassung B der Runde 4 (Arme angelegt, Rammstoß), ein eigener Schnitt unter 30 s aus leap-y-hit4, -hit7, -miss (v2) und leap-y-hit, -miss (s2), ohne Aufhellung.
N ist Fassung A, Runde 2, D ist Runde 3; dazu entsteht je ein Vergleichsfilm mit der Runde davor (links), er braucht auch deren Clips (a, dann n).

Vorher, nur lokal und nie auf main: tabelle.py <Grad> laufen lassen (den Winkel nennt messen.cs mit dem Wort "drehung"), GhoulLeapTable.cs und GhoulLeapProbe.cs nach src/SilverAndAsh.Core/Presentation/,
GhoulLeapFilm.cs nach src/SilverAndAsh.Core/Photos/ kopieren, spiel/einbau.patch anwenden (git apply), Debug bauen und je Clip leap-<a|b|n|d>-<hit|miss>
zweimal aufnehmen: LEAP_LOG=<ordner>/log-v2-<clip>.csv ... --clip <clip> --hidden --out <ordner>/v2-<clip>, dann LEAP_SIDE=1 (von der anderen Seite: 2, fuer leap-y-miss) ... --out <ordner>/s2-<clip>.

Braucht ffmpeg im PATH."""
import subprocess
import sys
from pathlib import Path

W = Path(__file__).resolve().parents[4]
CLIPS, LOGS, T, ZIEL = map(Path, sys.argv[1:5])
WELCHE = sys.argv[5] if len(sys.argv) > 5 else "D"
VORLAUF = 12 if WELCHE == "Y" else 24
TITEL = {"A": "tiefes Kauern, flacher Satz", "B": "Anlauf und hoher Sprung", "N": "tiefes Kauern, flacher Satz", "D": "geducktes Lauern, geschlossener Satz", "Y": "Arme angelegt, Rammstoß"}
NAME = {"A": "Fassung A", "B": "Fassung B", "N": "Fassung A, Runde 2", "D": "Fassung A, Runde 3", "Y": "Fassung B"}
DATEI = {"A": "fassung-a", "B": "fassung-b", "N": "r2-fassung-a", "D": "r3-fassung-a", "Y": "r4-fassung-b"}
FLUG = {"A": 26, "B": 44, "N": 28, "D": 28, "Y": 28}
ANSAGE = {"A": "er duckt sich auf der Stelle tief auf den Boden und wiegt sich", "B": "er springt ein Stück zurück und nimmt Anlauf",
          "N": "er bäumt sich auf, schlägt die Klauen auf den Boden, zieht sich zurück und hält",
          "D": "er sackt zusammen, scharrt mit den Klauen vor der Brust und hält bebend"}


def ff(*a):
    subprocess.run(["ffmpeg", "-y", "-v", "error", "-nostdin", "-threads", "2", *map(str, a)], check=True, timeout=900)


def bilder(quelle):
    return sorted((CLIPS / quelle).rglob("frame-*.png"))


def beginn(clip):
    zeilen = next(p for p in (LOGS / f"log-{a}-{clip}.csv" for a in ("v2", "s2")) if p.exists()).read_text().splitlines()
    return next(i for i, z in enumerate(zeilen) if z.startswith("0;"))


def teil(f, art, quelle, clip, kopf, texte, ende, tempo, hell=False):
    start = beginn(clip)
    s = T / f"{quelle}-{tempo}"
    s.mkdir(parents=True, exist_ok=True)
    for i, b in enumerate(bilder(quelle)[start - VORLAUF:start + ende]):
        (s / b.name.replace(b.stem, f"frame-{i:04d}")).write_bytes(b.read_bytes())
    mal = 60 // tempo
    kopf = f"{NAME[f]}: {TITEL[f]} – {kopf}" + ("" if mal == 1 else ", halbe Geschwindigkeit")
    txt = T / f"{quelle}-{tempo}.txt"
    txt.write_text("\n".join(f"{max(0, (t + VORLAUF) * mal)};{kopf}|{x}" for t, x in texte), encoding="utf-8")
    roh, fertig = T / f"{quelle}-{tempo}.roh.mp4", T / f"{quelle}-{tempo}.teil.mp4"
    subprocess.run([sys.executable, "-X", "utf8", str(W / "tools/clip_beschriften.py"), str(s), str(txt), str(roh), "--fps", str(tempo)], check=True)
    ff("-i", roh, *(["-vf", "split[a][b];[a]crop=iw:ih-140:0:0,eq=gamma=1.7[x];[b][x]overlay=0:0"] if hell else []), "-r", "60", "-c:v", "libx264", "-crf", "18", "-pix_fmt", "yuv420p", fertig)
    for b in s.glob("frame-*.png"):
        b.unlink()
    return fertig


def folge(f, art, quelle, clip, bis):
    start, b = beginn(clip), bilder(quelle)
    wahl = [b[start + t] for t in range(0, bis, 6)][:30]
    liste = T / f"{quelle}.txt"
    liste.write_text("".join(f"file '{x.resolve().as_posix()}'\nduration 1\n" for x in wahl))
    ff("-f", "concat", "-safe", "0", "-i", liste, "-vf", ("eq=gamma=1.7," if "s2" in quelle and f != "Y" else "") + f"scale=480:-1,tile=6x{-(-len(wahl) // 6)}", "-frames:v", "1", "-q:v", "3",
       ZIEL / f"{DATEI[f]}-{art}.jpg")


ZIEL.mkdir(parents=True, exist_ok=True)
T.mkdir(parents=True, exist_ok=True)
for f in WELCHE.replace("Y", ""):
    k, an = f.lower(), 42 + FLUG[f]
    ansage = [(-VORLAUF, "Der große Ghul kommt näher"), (0, f"Ansage, 0,7 s: {ANSAGE[f]}")]
    treffer = ansage + [(42, f"Flug, {FLUG[f] / 60:.2f} s: der Landepunkt steht seit dem Absprung fest".replace(".", ",")), (an, "Landung mit Treffer, 38 Schaden (vorläufig)"), (an + 36, "Er kriecht wieder los")]
    daneben = ansage + [(42, "Flug: der Spieler springt und weicht mit dem Dash zur Seite aus"), (an, "Landung daneben: " + ("er rutscht und schüttelt den Kopf" if f not in "ND" else "Hände zuerst, der Schwung trägt ihn weiter")),
                        (an + (34 if f not in "ND" else 27), "Er dreht sich zum Spieler und kriecht wieder los" if f not in "ND" else "Er dreht sich mit Schritten zum Spieler und kriecht los")]
    teile = []
    for tempo in (60, 30):
        teile.append(teil(f, "treffer", f"v2-leap-{k}-hit", f"leap-{k}-hit", "Treffer", treffer, an + 48, tempo))
        teile.append(teil(f, "daneben", f"v2-leap-{k}-miss", f"leap-{k}-miss", "Ausweichen", daneben, an + 84, tempo))
    for tempo in (60, 30):
        teile.append(teil(f, "seite", f"s2-leap-{k}-hit", f"leap-{k}-hit", "von der Seite, Bild aufgehellt", treffer, an + 48, tempo, hell=True))
        if f in "ND":
            teile.append(teil(f, "seite-daneben", f"s2-leap-{k}-miss", f"leap-{k}-miss", "Ausweichen, Seite, aufgehellt", daneben, an + 84, tempo, hell=True))
    l = T / f"liste-{f}.txt"
    l.write_text("".join(f"file '{p.resolve().as_posix()}'\n" for p in teile))
    ff("-f", "concat", "-safe", "0", "-i", l, "-c", "copy", "-movflags", "+faststart", ZIEL / f"{DATEI[f].replace('fassung', 'ghul-sprung-fassung')}.mp4")
    folge(f, "treffer", f"v2-leap-{k}-hit", f"leap-{k}-hit", an + 36)
    folge(f, "daneben", f"v2-leap-{k}-miss", f"leap-{k}-miss", an + (66 if f not in "ND" else 72))
    folge(f, "seite", f"s2-leap-{k}-hit", f"leap-{k}-hit", an + 36)
    if f in "ND":
        folge(f, "seite-daneben", f"s2-leap-{k}-miss", f"leap-{k}-miss", an + 72)


def vergleich(alt, neu, datei):
    """Runde davor (alt) links, neue Runde rechts, beide ab dem Beginn der Ansage; das Bild steht, wo eine Seite kuerzer ist."""
    paare = []
    for art, ende, bis, wie in (("v2", "hit", 48, "Treffer"), ("v2", "miss", 80, "Ausweichen"), ("s2", "hit", 48, "von der Seite, aufgehellt"), ("s2", "miss", 80, "Ausweichen von der Seite, aufgehellt")):
        for tempo in (60, 30):
            halb = []
            for f, name in (alt, neu):
                an = 42 + FLUG[f]
                texte = [(-VORLAUF, "Kriechen"), (0, "Ansage"), (42, "Flug"), (an, "Landung")]
                clip = f"leap-{f.lower()}-{ende}"
                TITEL[f] = name
                halb.append(teil(f, "vergleich", f"{art}-{clip}", clip, wie, texte, 70 + bis, tempo, hell=art == "s2"))
            aus = T / f"vergleich-{art}-{ende}-{tempo}.mp4"
            ff("-i", halb[0], "-i", halb[1], "-filter_complex", "[0]scale=960:-2[a];[1]scale=960:-2[b];[a][b]hstack", "-r", "60", "-c:v", "libx264", "-crf", "18", "-pix_fmt", "yuv420p", aus)
            paare.append(aus)
    l = T / "liste-vergleich.txt"
    l.write_text("".join(f"file '{p.resolve().as_posix()}'\n" for p in paare))
    ff("-f", "concat", "-safe", "0", "-i", l, "-c", "copy", "-movflags", "+faststart", ZIEL / datei)


def film_b():
    ansage = [(-VORLAUF, "Er kriecht heran"), (0, "Ansage, 0,7 s: Er duckt sich, die Hände gehen nach hinten unter den Körper"), (42, "Flug, 0,47 s: Arme angelegt, Kopf und Schulter voran")]
    treffer = ansage + [(65, "Aufprall: Der Kopf rammt, die Klauen schlagen von außen zu"), (74, "Er prallt zurück und federt auf den Händen nach")]
    daneben = [*ansage[:2], (42, "Flug: Der Spieler weicht zur Seite aus"), (65, "Die Klauen greifen ins Leere"), (76, "Er schlittert auf Händen und Füßen aus"), (97, "Er dreht sich mit Schritten zum Spieler und kriecht los")]
    teile = [teil("Y", "", f"v2-leap-y-hit{m}", f"leap-y-hit{m}", f"Treffer aus {m} m", treffer, 106, t) for m in "47" for t in (60, 30)]
    teile += [teil("Y", "", "s2-leap-y-hit", "leap-y-hit", "Treffer von der Seite", treffer, 106, t) for t in (60, 30)]
    teile += [teil("Y", "", "v2-leap-y-miss", "leap-y-miss", "Danebenspringen", daneben, 142, 60)]
    teile += [teil("Y", "", "s2-leap-y-miss", "leap-y-miss", "Danebenspringen von der Seite", daneben, 142, t) for t in (60, 30)]
    l = T / "liste-Y.txt"
    l.write_text("".join(f"file '{p.resolve().as_posix()}'\n" for p in teile))
    ff("-f", "concat", "-safe", "0", "-i", l, "-c", "copy", "-movflags", "+faststart", ZIEL / "r4-ghul-sprung-b.mp4")
    for art, quelle, bis in (("treffer-4m", "v2-leap-y-hit4", 108), ("treffer-7m", "v2-leap-y-hit7", 108), ("seite", "s2-leap-y-hit", 108), ("daneben", "v2-leap-y-miss", 144), ("seite-daneben", "s2-leap-y-miss", 144)):
        folge("Y", art, quelle, quelle[3:], bis)


if "Y" in WELCHE:
    film_b()
NAME.update(A="A", N="A", D="A")
if "N" in WELCHE:
    vergleich(("A", "Runde 1 (alt)"), ("N", "Runde 2 (neu)"), "r2-vergleich-alt-neu.mp4")
if "D" in WELCHE:
    vergleich(("N", "Runde 2 (alt)"), ("D", "Runde 3 (neu)"), "r3-vergleich-r2-r3.mp4")
