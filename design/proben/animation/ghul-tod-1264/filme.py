"""Schneidet aus den Clips von clips.sh die Filme und das Phasenblatt (braucht ffmpeg im PATH).

Aufruf: python filme.py <Ordner von clips.sh> <Zielordner>
Jeder Clip endet 116 Ticks nach dem Tod; daran werden alle Fassungen auf den Tick genau ausgerichtet.
"""
import os
import subprocess
import sys

NACH = 116
VOR = 24
SCHRIFT = r"fontfile='C\:/Windows/Fonts/arial.ttf'"
clips, ziel = sys.argv[1], sys.argv[2]


def bilder(fassung, szene):
    """Muster der Bilder und Nummer des Bildes, in dem der Ghul stirbt."""
    ordner = f"{clips}/{fassung}-{szene}/ghul-tod-{szene}"
    return f"{ordner}/frame-%04d.png", len([n for n in os.listdir(ordner) if n.startswith("frame-")]) - 1 - NACH


def text(worte, x=12, y=10, groesse=20):
    return f"drawtext={SCHRIFT}:text='{worte}':x={x}:y={y}:fontsize={groesse}:fontcolor=white:box=1:boxcolor=black@0.55:boxborderw=5"


def ffmpeg(eingaben, filter_, ausgabe, *rest):
    args = ["ffmpeg", "-loglevel", "error", "-y"]
    for e in eingaben:
        args += e
    subprocess.run(args + ["-filter_complex", filter_, *rest, ausgabe], check=True)


def film(name, reihen, langsam):
    """reihen: je Abschnitt eine Liste (Fassung, Szene, Beschriftung, Ausschnitt); Felder einer Reihe laufen nebeneinander."""
    vor, dauer = (4, 64) if langsam else (VOR, VOR + NACH + 1)
    eingaben, ketten, stuecke = [], [], []
    for r, reihe in enumerate(reihen):
        felder = []
        for f, (fassung, szene, worte, schnitt) in enumerate(reihe):
            muster, tod = bilder(fassung, szene)
            # Von der Seite steht der Spieler erst ab dem Tod; davor haelt der Film das Bild des Todes an.
            still = vor if "seite" in szene else 0
            n = len(eingaben)
            eingaben.append(["-framerate", "60", "-start_number", str(tod + 1 if still else tod - vor), "-i", muster])
            ketten.append(f"[{n}:v]trim=end_frame={dauer - still},tpad=start={still}:start_mode=clone,{schnitt},{text(worte)},setsar=1[f{r}_{f}]")
            felder.append(f"[f{r}_{f}]")
        ketten.append("".join(felder) + (f"hstack=inputs={len(felder)}" if len(felder) > 1 else "null") + f"[r{r}]")
        stuecke.append(f"[r{r}]")
    zeit = "setpts=4*PTS,fps=60" if langsam else "null"
    ketten.append("".join(stuecke) + f"concat=n={len(stuecke)}:v=1:a=0,{zeit}[aus]")
    ffmpeg(eingaben, ";".join(ketten), f"{ziel}/{name}.mp4", "-map", "[aus]", "-c:v", "libx264", "-crf", "21", "-preset", "slow", "-pix_fmt", "yuv420p", "-movflags", "+faststart")


NAH = "crop=560:420:147:30"
SEITE = "crop=480:360:187:60,scale=560:420"
FERN = "crop=280:210:287:110,scale=560:420:flags=neighbor"
for fassung in ("A", "B"):
    reihen = [
        [(fassung, "kriechen-2m", f"{fassung}  aus dem Kriechen, 2 m", NAH), (fassung, "kriechen-seite", "von der Seite", SEITE)],
        [(fassung, "ausholen-2m", f"{fassung}  aus dem Ausholen", NAH), (fassung, "ausholen-seite", "von der Seite", SEITE)],
        [(fassung, "stark-2m", f"{fassung}  starker Ghul, 2 m", NAH), (fassung, "stark-seite", "von der Seite", SEITE)],
        [(fassung, "kriechen-6m", f"{fassung}  aus 6 m (Ausschnitt vergroessert)", FERN), (fassung, "stark-ausholen-seite", "starker Ghul aus dem Ausholen", SEITE)],
    ]
    film(f"{fassung}_echtzeit", reihen, False)
    film(f"{fassung}_zeitlupe", reihen, True)

ENG = "crop=420:420:217:60,scale=480:480"
ENGSEITE = "crop=360:360:247:60,scale=480:480"
vergleich = [
    [(f, s, f"{f}  {w}", c) for f in ("Astra", "A", "B")]
    for s, w, c in (("kriechen-2m", "Kriechen, 2 m", ENG), ("kriechen-seite", "Kriechen, Seite", ENGSEITE),
                    ("ausholen-2m", "Ausholen", ENG), ("ausholen-seite", "Ausholen, Seite", ENGSEITE))
]
film("vergleich_astra_a_b", vergleich, False)
film("vergleich_astra_a_b_zeitlupe", vergleich, True)

# Phasenblatt: je Reihe eine Fassung und Sicht, je Spalte ein Tick nach dem Tod.
ticks = [1, 8, 14, 20, 26, 34, 90]
eingaben, ketten, reihen = [], [], []
zeilen = [(f, s, w, c) for f in ("Astra", "A", "B") for s, w, c in (("kriechen-2m", "Spieler", "crop=300:260:277:160"), ("kriechen-seite", "Seite", "crop=300:260:277:120"))]
for r, (fassung, szene, worte, schnitt) in enumerate(zeilen):
    muster, tod = bilder(fassung, szene)
    for t in ticks:
        n = len(eingaben)
        eingaben.append(["-i", muster % (tod + t)])
        ketten.append(f"[{n}:v]{schnitt},scale=210:182,{text(f'{fassung} {worte}  {t}', 5, 5, 13)},setsar=1[b{n}]")
    ketten.append("".join(f"[b{r * len(ticks) + i}]" for i in range(len(ticks))) + f"hstack=inputs={len(ticks)}[z{r}]")
    reihen.append(f"[z{r}]")
ketten.append("".join(reihen) + f"vstack=inputs={len(reihen)}[aus]")
ffmpeg(eingaben, ";".join(ketten), f"{ziel}/phasenblatt.png", "-map", "[aus]", "-frames:v", "1")
