"""Schneidet aus den Clips von clips.sh je Figur einen Film und ein Phasenblatt (braucht ffmpeg im PATH).

Aufruf: python filme.py <Ordner von clips.sh> <Zielordner>
Bild k der Clips ist der Stand nach Tick k; der Tod liegt auf Tick 30. Film: erst aus Spielersicht in Echtzeit
(heute | A | B), dann von der Seite ab dem Tod, dann die ersten 72 Ticks ab dem Tod viermal langsamer.
Blatt: A oben, B unten, alle 12 Ticks ab dem Tod (0 bis 96), Spielersicht und Seite.
"""
import os
import subprocess
import sys

TOD = 30
SCHRIFT = r"fontfile='C\:/Windows/Fonts/arial.ttf'"
clips, ziel = sys.argv[1], sys.argv[2]


def muster(fassung, figur, sicht):
    return f"{clips}/{fassung}-{figur}-{sicht}/tod-{figur}-{sicht}/frame-%04d.png"


def text(worte, groesse=22):
    return f"drawtext={SCHRIFT}:text='{worte}':x=10:y=8:fontsize={groesse}:fontcolor=white:box=1:boxcolor=black@0.55:boxborderw=5"


def ffmpeg(args, filter_, ausgabe, *rest):
    subprocess.run(["ffmpeg", "-loglevel", "error", "-y", *args, "-filter_complex", filter_, *rest, ausgabe], check=True)


def film(figur):
    abschnitte = [("vorn", 8, 141, "Spielersicht", 1), ("seite", TOD, 118, "von der Seite", 1), ("vorn", TOD - 6, 78, "4x langsamer", 4)]
    eingaben, ketten, stuecke = [], [], []
    n = 0
    for r, (sicht, start, dauer, worte, lang) in enumerate(abschnitte):
        felder = []
        for fassung in ("heute", "A", "B"):
            eingaben += ["-framerate", "60", "-start_number", str(start), "-i", muster(fassung, figur, sicht)]
            ketten.append(f"[{n}:v]trim=end_frame={dauer},setpts={lang}*(PTS-STARTPTS),fps=60,scale=640:360:flags=neighbor,"
                          f"{text(fassung + ' - ' + worte)},setsar=1[f{n}]")
            felder.append(f"[f{n}]")
            n += 1
        ketten.append("".join(felder) + f"hstack=inputs=3[r{r}]")
        stuecke.append(f"[r{r}]")
    ketten.append("".join(stuecke) + f"concat=n={len(stuecke)}:v=1:a=0[aus]")
    ffmpeg(eingaben, ";".join(ketten), f"{ziel}/tod-{figur}.mp4", "-map", "[aus]", "-c:v", "libx264", "-crf", "23",
           "-preset", "slow", "-pix_fmt", "yuv420p", "-movflags", "+faststart")


def blatt(figur):
    eingaben, ketten, reihen = [], [], []
    n = 0
    for sicht in ("vorn", "seite"):
        for fassung in ("A", "B"):
            felder = []
            for tick in range(0, 97, 12):
                eingaben += ["-start_number", str(TOD + tick), "-i", muster(fassung, figur, sicht)]
                ketten.append(f"[{n}:v]trim=end_frame=1,crop=640:400:107:60,scale=320:200:flags=neighbor,"
                              f"{text(f'{fassung} {sicht} +{tick}', 16)},setsar=1[f{n}]")
                felder.append(f"[f{n}]")
                n += 1
            ketten.append("".join(felder) + f"hstack=inputs={len(felder)}[r{len(reihen)}]")
            reihen.append(f"[r{len(reihen)}]")
    ketten.append("".join(reihen) + f"vstack=inputs={len(reihen)}[aus]")
    ffmpeg(eingaben, ";".join(ketten), f"{ziel}/blatt-{figur}.png", "-map", "[aus]", "-frames:v", "1")


os.makedirs(ziel, exist_ok=True)
for name in ("waechter", "skelett"):
    film(name)
    blatt(name)
