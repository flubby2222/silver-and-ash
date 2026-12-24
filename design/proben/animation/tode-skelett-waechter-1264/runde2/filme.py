"""Schneidet aus den Clips von clips.sh zwei Filme und ein Phasenblatt (braucht ffmpeg im PATH).

Aufruf: python filme.py <Ordner von clips.sh> <Zielordner>
Bild k der Clips ist der Stand nach Tick k; der Tod liegt auf Tick 30 (Lichtring-Szene: Tick 70).
tod-waechter-r2.mp4: links B aus Runde 1, rechts B neu - nah, 8 m, Seite in Echtzeit, dann nah und Seite viermal
langsamer. tod-waechter-r2-raum.mp4: nur B neu - an der Wand, an der Saeule, mit angesagtem Lichtring.
"""
import os
import subprocess
import sys

TOD = 30
SCHRIFT = r"fontfile='C\:/Windows/Fonts/arial.ttf'"
clips, ziel = sys.argv[1], sys.argv[2]
NAMEN = {"B1": "B Runde 1", "B2": "B neu"}


def muster(fassung, sicht):
    return f"{clips}/{fassung}-{sicht}/tod-waechter-{sicht}/frame-%04d.png"


def text(worte, groesse=22, y=8):
    return (f"drawtext={SCHRIFT}:text='{worte}':x=(w-tw)/2:y={y}:fontsize={groesse}:fontcolor=white:box=1:"
            f"boxcolor=black@0.6:boxborderw=5")


def ffmpeg(args, filter_, ausgabe, *rest):
    subprocess.run(["ffmpeg", "-loglevel", "error", "-y", *args, "-filter_complex", filter_, *rest, ausgabe], check=True)


def film(name, abschnitte):
    """abschnitte: (Liste (Fassung, Sicht, erstes Bild, Beschriftung), Zahl der Bilder, Verlangsamung)."""
    eingaben, ketten, stuecke = [], [], []
    n = 0
    for r, (felder_, dauer, lang) in enumerate(abschnitte):
        felder = []
        for fassung, sicht, start, worte in felder_:
            eingaben += ["-framerate", "60", "-start_number", str(start), "-i", muster(fassung, sicht)]
            ketten.append(f"[{n}:v]trim=end_frame={dauer},setpts={lang}*(PTS-STARTPTS),fps=60,{text(worte, y=40)},setsar=1[f{n}]")
            felder.append(f"[f{n}]")
            n += 1
        ketten.append("".join(felder) + f"hstack=inputs={len(felder)}[r{r}]")
        stuecke.append(f"[r{r}]")
    ketten.append("".join(stuecke) + f"concat=n={len(stuecke)}:v=1:a=0[aus]")
    ffmpeg(eingaben, ";".join(ketten), f"{ziel}/{name}", "-map", "[aus]", "-c:v", "libx264", "-crf", "23",
           "-preset", "slow", "-pix_fmt", "yuv420p", "-movflags", "+faststart")


def paar(sicht, start, worte):
    return [(f, sicht, start, f"{NAMEN[f]} - {worte}") for f in ("B1", "B2")]


def blatt():
    eingaben, ketten, reihen = [], [], []
    n = 0
    for sicht, worte in (("vorn", "nah"), ("fern", "8 m"), ("seite", "Seite")):
        for fassung in ("B1", "B2"):
            felder = []
            for tick in (0, 32, 60, 76, 96, 108, 124, 140, 158):
                eingaben += ["-start_number", str(TOD + tick), "-i", muster(fassung, sicht)]
                ketten.append(f"[{n}:v]trim=end_frame=1,crop=480:360:187:60,scale=320:240:flags=neighbor,"
                              f"{text(f'{NAMEN[fassung]} {worte} +{tick}', 14, 4)},setsar=1[f{n}]")
                felder.append(f"[f{n}]")
                n += 1
            ketten.append("".join(felder) + f"hstack=inputs={len(felder)}[r{len(reihen)}]")
            reihen.append(f"[r{len(reihen)}]")
    ketten.append("".join(reihen) + f"vstack=inputs={len(reihen)}[aus]")
    ffmpeg(eingaben, ";".join(ketten), f"{ziel}/blatt-waechter-r2.png", "-map", "[aus]", "-frames:v", "1")


os.makedirs(ziel, exist_ok=True)
film("tod-waechter-r2.mp4", [
    (paar("vorn", 8, "Spielersicht nah"), 184, 1),
    (paar("fern", 8, "aus 8 m"), 184, 1),
    (paar("seite", TOD, "von der Seite"), 162, 1),
    (paar("vorn", TOD - 6, "nah, 4x langsamer"), 132, 4),
    (paar("seite", TOD, "Seite, 4x langsamer"), 126, 4),
])
RAUM = [("B2", "wand", 8, "an der Wand"), ("B2", "saeule", 8, "an der Saeule"), ("B2", "ring", 48, "Lichtring angesagt")]
film("tod-waechter-r2-raum.mp4", [(RAUM, 182, 1), (RAUM, 182, 2)])
blatt()
