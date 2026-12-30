"""Schneidet den Vergleichsfilm der Runde 6 (Runde 5 gegen A gegen B) und die Bildfolgen (#1581), 1280x720.

  film6.py <ordner mit 5-*/, a-*/, b-*/> <ordner mit log-*.csv> <arbeitsordner> <zielordner>

Vorher wie bei film5.py die Probe nur lokal einbauen; LEAP_TABLES zeigt fuer 5- auf die Tabellen von runde5_tabelle.py, fuer a- und b- auf <ordner>/a und <ordner>/b von
runde6_tabelle.py. Aufnahmen mit --hidden: s2-run-miss55 (LEAP_SIDE=2), v2-run-hit4, v2-run-hit7."""
import subprocess
import sys
from pathlib import Path

CLIPS, LOGS, T, ZIEL = map(Path, sys.argv[1:5])
FETT, MAGER = "C\\:/Windows/Fonts/arialbd.ttf", "C\\:/Windows/Fonts/arial.ttf"
NAMEN = {"5": "Runde 5 (bisher)", "a": "A  Kauern", "b": "B  Aus dem Galopp"}
BREIT = "crop=960:540:200:52,scale=1280:720:flags=neighbor"
SCHMAL_SEITE, SCHMAL_VORN = "crop=340:574:470:30,scale=426:720:flags=neighbor", "crop=340:574:470:100,scale=426:720:flags=neighbor"
AUS = ["-c:v", "libx264", "-crf", "21", "-preset", "slow", "-pix_fmt", "yuv420p"]


def ff(*a):
    subprocess.run(["ffmpeg", "-y", "-v", "error", "-nostdin", "-threads", "2", *map(str, a)], check=True, timeout=900)


def eingang(clip, von, tempo):
    """ffmpeg-Eingang ab Tick von: Bild null zeigt Tick 0 der Ansage."""
    eins = next(i for i, z in enumerate((LOGS / f"log-{clip}.csv").read_text().splitlines()) if z.startswith("1;"))
    q = sorted((CLIPS / clip).rglob("frame-*.png"))[eins - 1 + von]
    return ["-framerate", tempo, "-start_number", int(q.stem.split("-")[1]), "-i", q.parent / "frame-%0{}d.png".format(len(q.stem.split("-")[1]))]


def text(t, x, y, g=26, farbe="0xf0e8d0", schrift=FETT, wann=""):
    return f"drawtext=fontfile='{schrift}':text='{t}':x={x}:y={y}:fontsize={g}:fontcolor={farbe}:box=1:boxcolor=black@0.6:boxborderw=8" + (f":enable='{wann}'" if wann else "")


def phasen(von, tempo, treffer):
    k = [(von, 0, "Lauf des Spiels"), (0, 42, "Ansage, 0,7 s"), (42, 66 if treffer else 70, "Sprung"), (66 if treffer else 70, 999, "Treffer" if treffer else "Landung")]
    return [text(n, "(w-text_w)/2", 672, 24, "0xe0b060", FETT, f"gte(t,{max(a - von, 0) / tempo:.4f})*lt(t,{(b - von) / tempo:.4f})") for a, b, n in k if b > von]


def einzeln(f, clip, von, bis, tempo, kopf, treffer, nr):
    z = T / f"{nr:02d}.mp4"
    ff(*eingang(f"{f}-{clip}", von, tempo), "-frames:v", (bis - von) * 60 // tempo, "-vf", ",".join([BREIT, "fps=60", text(NAMEN[f], 24, 20, 34), text(kopf, 24, 72, 22, "0xc8c0b0", MAGER)] + phasen(von, tempo, treffer)), *AUS, z)
    return z


def drei(clip, von, bis, tempo, kopf, treffer, nr, schnitt):
    z = T / f"{nr:02d}.mp4"
    ein = [x for f in "5ab" for x in eingang(f"{f}-{clip}", von, tempo)]
    filt = ";".join(f"[{i}]{schnitt},{text(NAMEN[f], '(w-text_w)/2', 16, 24)}[p{i}]" for i, f in enumerate("5ab"))
    filt += ";[p0][p1][p2]hstack=3,pad=1280:720:1:0,drawbox=x=426:y=0:w=2:h=720:color=black:t=fill,drawbox=x=852:y=0:w=2:h=720:color=black:t=fill,fps=60,"
    ff(*ein, "-frames:v", (bis - von) * 60 // tempo, "-filter_complex", filt + ",".join([text(kopf, "(w-text_w)/2", 62, 20, "0xc8c0b0", MAGER)] + phasen(von, tempo, treffer)), *AUS, z)
    return z


def folge(clip, ticks, datei, schnitt, spalten):
    """Bildfolge: Runde 5, A und B untereinander, jede Spalte ein Tick."""
    zeilen = []
    for f in "5ab":
        von, ziel = min(ticks), T / f"{f}.folge.png"
        wahl = "+".join(f"eq(n,{t - von})" for t in ticks)
        ff(*eingang(f"{f}-{clip}", von, 60), "-vf", f"select='{wahl}',{schnitt},scale=240:-1,tile={spalten}x{-(-len(ticks) // spalten)}", "-frames:v", "1", "-fps_mode", "passthrough", ziel)
        zeilen.append(ziel)
    ff(*[x for z in zeilen for x in ("-i", z)], "-filter_complex", "[0][1][2]vstack=3", "-frames:v", "1", "-q:v", "3", ZIEL / datei)


if __name__ == "__main__":
    ZIEL.mkdir(parents=True, exist_ok=True)
    T.mkdir(parents=True, exist_ok=True)
    s = "s2-run-miss55"
    teile = [einzeln(f, s, -36, 100, 60, "von der Seite, normales Tempo", False, i) for i, f in enumerate("5ab")]
    teile += [einzeln(f, s, -4, 58, 30, "von der Seite, halbes Tempo", False, 3 + i) for i, f in enumerate("5ab")]
    teile += [drei(s, -4, 76, 30, "nebeneinander, halbes Tempo", False, 6, SCHMAL_SEITE),
              drei("v2-run-hit4", -20, 80, 60, "Spielersicht aus 4 m, normales Tempo", True, 7, SCHMAL_VORN),
              drei("v2-run-hit4", -4, 72, 30, "Spielersicht aus 4 m, halbes Tempo", True, 8, SCHMAL_VORN),
              drei("v2-run-hit7", -20, 80, 60, "Spielersicht aus 7 m, normales Tempo", True, 9, SCHMAL_VORN),
              drei("v2-run-hit7", -4, 72, 30, "Spielersicht aus 7 m, halbes Tempo", True, 10, SCHMAL_VORN)]
    liste = T / "liste.txt"
    liste.write_text("".join(f"file '{p.resolve().as_posix()}'\n" for p in teile))
    ff("-f", "concat", "-safe", "0", "-i", liste, "-c", "copy", "-movflags", "+faststart", ZIEL / "r6-ansetzen-5-gegen-a-gegen-b.mp4")
    folge(s, list(range(0, 57, 3)) + [60], "r6-seite-jeder-dritte-tick.jpg", "crop=340:300:470:180", 10)
    folge("v2-run-hit7", list(range(0, 57, 3)) + [60], "r6-vorn-7m-jeder-dritte-tick.jpg", "crop=340:300:470:215", 10)
    folge("v2-run-hit4", list(range(0, 57, 3)) + [60], "r6-vorn-4m-jeder-dritte-tick.jpg", "crop=480:424:400:190", 10)
