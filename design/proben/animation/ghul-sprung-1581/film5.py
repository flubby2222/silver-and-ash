"""Schneidet den Film der Runde 5 und die Bildfolgen (#1581).

  film5.py <ordner mit s2-*/ und v2-*/> <ordner mit log-*.csv> <arbeitsordner> <zielordner>

Vorher, nur lokal und nie auf main: spiel/*.cs nach src/SilverAndAsh.Core/Presentation/ (Film-Dateien nach Photos/) kopieren, spiel/einbau.patch anwenden, Debug bauen,
runde5_tabelle.py <ordner> laufen lassen und LEAP_TABLES darauf zeigen. Aufnahmen immer mit --hidden: LEAP_SIDE=2 run-miss55, run-hit55, leap-y-miss (Ordner s2-<clip>),
ohne LEAP_SIDE run-hit4, run-hit7, run-miss7 (v2-<clip>), je mit LEAP_LOG=<ordner>/log-<v2|s2>-<clip>.csv. Braucht ffmpeg im PATH."""
import subprocess
import sys
from pathlib import Path

W = Path(__file__).resolve().parents[4]
CLIPS, LOGS, T, ZIEL = map(Path, sys.argv[1:5])
DAVOR, DANACH = 122, 194          # Ticks vor der Ansage und nach ihrem Beginn (Landung 70 + gut zwei Sekunden)
NAH = "crop=960:540:200:52,scale=1280:720:flags=neighbor"     # Seitenansicht naeher heran


def ff(*a):
    subprocess.run(["ffmpeg", "-y", "-v", "error", "-nostdin", "-threads", "2", *map(str, a)], check=True, timeout=900)


def ab_ansage(clip):
    """Bilder eines Clips und die Nummer des Bildes, in dem die Ansage beginnt (Tick 0)."""
    zeilen = (LOGS / f"log-{clip}.csv").read_text().splitlines()
    eins = next(i for i, z in enumerate(zeilen) if z.startswith("1;"))
    return sorted((CLIPS / clip).rglob("frame-*.png")), eins - 1


def teil(clip, kopf, texte, tempo=60, von=-DAVOR, bis=DANACH, nah=False, name=""):
    b, null = ab_ansage(clip)
    s = T / f"{name}{clip}-{tempo}"
    s.mkdir(parents=True, exist_ok=True)
    von = max(von, -null)
    for i, q in enumerate(b[null + von:null + bis]):
        (s / f"frame-{i:04d}.png").write_bytes(q.read_bytes())
    if nah:
        ff("-i", s / "frame-%04d.png", "-vf", NAH, s / "nah-%04d.png")
        for q in s.glob("frame-*.png"):
            q.unlink()
        for q in s.glob("nah-*.png"):
            q.rename(q.with_name("frame-%04d.png" % (int(q.stem[4:]) - 1)))
    mal = 60 // tempo
    txt = s.with_suffix(".txt")
    txt.write_text("\n".join(f"{max(0, (t - von) * mal)};{kopf}|{x}" for t, x in texte if t < bis), encoding="utf-8")
    roh, fertig = T / f"{s.name}.roh.mp4", T / f"{s.name}.teil.mp4"
    subprocess.run([sys.executable, "-X", "utf8", str(W / "tools/clip_beschriften.py"), str(s), str(txt), str(roh), "--fps", str(tempo)], check=True)
    ff("-i", roh, "-r", "60", "-c:v", "libx264", "-crf", "18", "-pix_fmt", "yuv420p", fertig)
    for q in s.glob("*.png"):
        q.unlink()
    return fertig


def folge(clip, ticks, datei, nah=False, spalten=6):
    b, null = ab_ansage(clip)
    l = T / f"{clip}.folge.txt"
    l.write_text("".join(f"file '{b[null + t].resolve().as_posix()}'\nduration 1\n" for t in ticks))
    ff("-f", "concat", "-safe", "0", "-i", l, "-vf", (NAH + "," if nah else "") + f"scale=480:-1,tile={spalten}x{-(-len(ticks) // spalten)}", "-frames:v", "1", "-q:v", "3", ZIEL / datei)


ZIEL.mkdir(parents=True, exist_ok=True)
T.mkdir(parents=True, exist_ok=True)
LAUF = (-DAVOR, "Der Lauf des Spiels, unverändert")
ANSAGE = (0, "Ansage, 0,7 s: Er läuft weiter, die Schritte werden kürzer und tiefer")
DANEBEN = [LAUF, ANSAGE, (42, "Absprung aus dem letzten Schritt; der Landepunkt steht fest"), (70, "Hand, Fuß, Hand, Fuß: Er setzt im Laufschritt auf"), (95, "Ab hier wieder der Lauf des Spiels, erst geradeaus, dann im Bogen zum Jäger")]
TREFFER = [LAUF, ANSAGE, (42, "Absprung aus dem letzten Schritt"), (64, "Treffer: Er rammt mit Kopf und Schulter und streift vorbei"), (72, "Hand, Fuß, Hand, Fuß: Er kommt neben dem Jäger auf"), (95, "Ab hier wieder der Lauf des Spiels")]

teile = [teil("s2-run-miss55", "Runde 5, daneben, von der Seite", DANEBEN, nah=True),
         teil("s2-run-hit55", "Runde 5, Treffer, von der Seite", TREFFER, nah=True),
         teil("s2-run-miss55", "Runde 5, daneben, halbes Tempo", DANEBEN, 30, -24, 130, True),
         teil("s2-run-hit55", "Runde 5, Treffer, halbes Tempo", TREFFER, 30, -24, 130, True),
         teil("v2-run-hit4", "Runde 5, Spielersicht, Treffer aus 4 m", TREFFER),
         teil("v2-run-hit7", "Runde 5, Spielersicht, Treffer aus 7 m", TREFFER),
         teil("v2-run-miss7", "Runde 5, Spielersicht, daneben aus 7 m", DANEBEN)]
alt = [(-DAVOR, "Lauf des Spiels"), (0, "Ansage: Er bleibt stehen und duckt sich"), (42, "Flug"), (70, "Landung: Er schlittert aus und steht"), (130, "Er kriecht wieder los")]
neu = [(-DAVOR, "Lauf des Spiels"), (0, "Ansage: Er läuft geduckt weiter"), (42, "Flug"), (70, "Landung: Er läuft weiter")]
h = [teil("s2-leap-y-miss", "Runde 4, Fassung B", alt, von=-48, bis=176, name="v"), teil("s2-run-miss55", "Runde 5", neu, von=-48, bis=176, nah=True, name="v")]
vergleich = T / "vergleich.mp4"
ff("-i", h[0], "-i", h[1], "-filter_complex", ";".join(f"[{i}]split[p{i}][q{i}];[p{i}]crop=800:720:{x}:0,scale=640:576[r{i}];[q{i}]crop=640:140:0:720[s{i}];[r{i}][s{i}]vstack[h{i}]" for i, x in enumerate((240, 190))) + ";[h0][h1]hstack,pad=1280:860:0:72", "-r", "60", "-c:v", "libx264", "-crf", "18", "-pix_fmt", "yuv420p", vergleich)
teile.append(vergleich)
l = T / "liste.txt"
l.write_text("".join(f"file '{p.resolve().as_posix()}'\n" for p in teile))
ff("-f", "concat", "-safe", "0", "-i", l, "-c", "copy", "-movflags", "+faststart", ZIEL / "r5-ghul-sprung.mp4")
ALLE = [-6, 0, 6, 12, 18, 24, 30, 36, 40, 44, 50, 56, 60, 64, 66, 68, 70, 72, 74, 76, 78, 82, 86, 90, 94, 98, 104, 110, 116, 122]
folge("s2-run-miss55", ALLE, "r5-seite-daneben.jpg", True)
folge("s2-run-hit55", ALLE, "r5-seite-treffer.jpg", True)
folge("v2-run-hit4", ALLE, "r5-treffer-4m.jpg")
folge("v2-run-hit7", ALLE, "r5-treffer-7m.jpg")
folge("s2-run-miss55", list(range(66, 96)), "r5-landung-jeder-tick.jpg", True)
