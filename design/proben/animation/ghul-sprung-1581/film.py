"""Setzt aus den Clips des Probe-Einbaus (spiel/) je Fassung einen beschrifteten Film und eine Bildfolge zusammen (#1581).

  film.py <ordner mit v2-leap-*/ und s2-leap-*/> <ordner mit log-leap-*.csv> <arbeitsordner> <zielordner>

Vorher, nur lokal und nie auf main: tabelle.py laufen lassen, GhoulLeapTable.cs und GhoulLeapProbe.cs nach src/SilverAndAsh.Core/Presentation/,
GhoulLeapFilm.cs nach src/SilverAndAsh.Core/Photos/ kopieren, spiel/einbau.patch anwenden (git apply), Debug bauen und je Clip leap-<a|b>-<hit|miss>
zweimal aufnehmen: LEAP_LOG=<ordner>/log-<clip>.csv ... --clip <clip> --hidden --out <ordner>/v2-<clip>, dann LEAP_SIDE=1 ... --out <ordner>/s2-<clip>.

Braucht ffmpeg im PATH."""
import subprocess
import sys
from pathlib import Path

W = Path(__file__).resolve().parents[4]
CLIPS, LOGS, T, ZIEL = map(Path, sys.argv[1:5])
VORLAUF = 24
TITEL = {"A": "tiefes Kauern, flacher Satz", "B": "Anlauf und hoher Sprung"}
FLUG = {"A": 26, "B": 44}
ANSAGE = {"A": "er duckt sich auf der Stelle tief auf den Boden und wiegt sich", "B": "er springt ein Stück zurück und nimmt Anlauf"}


def ff(*a):
    subprocess.run(["ffmpeg", "-y", "-v", "error", "-nostdin", "-threads", "2", *map(str, a)], check=True, timeout=900)


def bilder(quelle):
    return sorted((CLIPS / quelle).rglob("frame-*.png"))


def beginn(clip):
    zeilen = (LOGS / f"log-{clip}.csv").read_text().splitlines()
    return next(i for i, z in enumerate(zeilen) if z.startswith("0;"))


def teil(f, art, quelle, clip, kopf, texte, ende, tempo, hell=False):
    start = beginn(clip)
    s = T / f"{quelle}-{tempo}"
    s.mkdir(parents=True, exist_ok=True)
    for i, b in enumerate(bilder(quelle)[start - VORLAUF:start + ende]):
        (s / b.name.replace(b.stem, f"frame-{i:04d}")).write_bytes(b.read_bytes())
    mal = 60 // tempo
    kopf = f"Fassung {f}: {TITEL[f]} – {kopf}" + ("" if mal == 1 else ", halbe Geschwindigkeit")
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
    wahl = [b[start + t] for t in range(0, bis, 6)][:24]
    liste = T / f"{quelle}.txt"
    liste.write_text("".join(f"file '{x.resolve().as_posix()}'\nduration 1\n" for x in wahl))
    ff("-f", "concat", "-safe", "0", "-i", liste, "-vf", ("eq=gamma=1.7," if "s2" in quelle else "") + f"scale=480:-1,tile=6x{-(-len(wahl) // 6)}", "-frames:v", "1", "-q:v", "3",
       ZIEL / f"fassung-{f.lower()}-{art}.jpg")


ZIEL.mkdir(parents=True, exist_ok=True)
T.mkdir(parents=True, exist_ok=True)
for f in "AB":
    k, an = f.lower(), 42 + FLUG[f]
    ansage = [(-VORLAUF, "Der große Ghul kommt näher"), (0, f"Ansage, 0,7 s: {ANSAGE[f]}")]
    treffer = ansage + [(42, f"Flug, {FLUG[f] / 60:.2f} s: der Landepunkt steht seit dem Absprung fest".replace(".", ",")), (an, "Landung mit Treffer, 38 Schaden (vorläufig)"), (an + 36, "Er kriecht wieder los")]
    daneben = ansage + [(42, "Flug: der Spieler springt und weicht mit dem Dash zur Seite aus"), (an, "Landung daneben: er rutscht und schüttelt den Kopf"), (an + 34, "Er dreht sich zum Spieler und kriecht wieder los")]
    teile = []
    for tempo in (60, 30):
        teile.append(teil(f, "treffer", f"v2-leap-{k}-hit", f"leap-{k}-hit", "Treffer", treffer, an + 48, tempo))
        teile.append(teil(f, "daneben", f"v2-leap-{k}-miss", f"leap-{k}-miss", "Ausweichen", daneben, an + 84, tempo))
    for tempo in (60, 30):
        teile.append(teil(f, "seite", f"s2-leap-{k}-hit", f"leap-{k}-hit", "von der Seite, Bild aufgehellt", treffer, an + 48, tempo, hell=True))
    l = T / f"liste-{f}.txt"
    l.write_text("".join(f"file '{p.resolve().as_posix()}'\n" for p in teile))
    ff("-f", "concat", "-safe", "0", "-i", l, "-c", "copy", "-movflags", "+faststart", ZIEL / f"ghul-sprung-fassung-{k}.mp4")
    folge(f, "treffer", f"v2-leap-{k}-hit", f"leap-{k}-hit", an + 36)
    folge(f, "daneben", f"v2-leap-{k}-miss", f"leap-{k}-miss", an + 66)
    folge(f, "seite", f"s2-leap-{k}-hit", f"leap-{k}-hit", an + 36)
