"""Schneidet aus den Clips von clips.sh die Filme und das Phasenblatt (braucht ffmpeg im PATH).

Aufruf: python filme.py <Ordner von clips.sh> <Zielordner>
        python filme.py --wand <Ordner> <Zielordner>   (Runde 4, Tod an der Wand vorher|nachher: im Ordner liegen nein/ und ja/, je ein
                                                       Durchlauf von clips.sh mit SILVER_GHUL_WAND=nein und SILVER_GHUL_WAND=ja)
Jeder Clip endet 116 Ticks nach dem Tod; daran werden alle Fassungen auf den Tick genau ausgerichtet.
"""
import os
import subprocess
import sys

NACH = 116
VOR = 24
SCHRIFT = r"fontfile='C\:/Windows/Fonts/arial.ttf'"
clips, ziel = sys.argv[-2], sys.argv[-1]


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
    vor, dauer = (12, 72) if langsam else (VOR, VOR + NACH + 1)
    eingaben, ketten, stuecke = [], [], []
    for r, reihe in enumerate(reihen):
        felder = []
        for f, (fassung, szene, worte, schnitt) in enumerate(reihe):
            muster, tod = bilder(fassung, szene)
            # Von der Seite steht der Spieler erst ab dem Tod; dieser Abschnitt beginnt mit dem Tod.
            still = vor if "seite" in szene else 0
            n = len(eingaben)
            eingaben.append(["-framerate", "60", "-start_number", str(tod + 1 if still else tod - vor), "-i", muster])
            ketten.append(f"[{n}:v]trim=end_frame={dauer - still},setpts=PTS-STARTPTS,{schnitt},{text(worte)},setsar=1[f{r}_{f}]")
            felder.append(f"[f{r}_{f}]")
        ketten.append("".join(felder) + (f"hstack=inputs={len(felder)}" if len(felder) > 1 else "null") + f"[r{r}]")
        stuecke.append(f"[r{r}]")
    zeit = "setpts=4*PTS,fps=60" if langsam else "null"
    ketten.append("".join(stuecke) + f"concat=n={len(stuecke)}:v=1:a=0,{zeit}[aus]")
    ffmpeg(eingaben, ";".join(ketten), f"{ziel}/{name}.mp4", "-map", "[aus]", "-c:v", "libx264", "-crf", "21", "-preset", "slow", "-pix_fmt", "yuv420p", "-movflags", "+faststart")


def wand():
    """Je Szene vorher|nachher, erst in Echtzeit (90 Ticks ab dem Tod), dann die ersten 45 Ticks viermal langsamer."""
    eingaben, ketten, stuecke = [], [], []
    for fassung, szene, worte in (
            ("Astra", "wand-schraeg", "schräg zur Wand"), ("A", "wand-schraeg", "schräg zur Wand"), ("B", "wand-schraeg", "schräg zur Wand"),
            ("A", "wand-vor", "Kopf zur Wand"), ("B", "wand-ausholen", "Ausholen"), ("Astra", "wand-stark", "starker Ghul"), ("Astra", "anlaufen", "frei, beim Anlaufen")):
        for dauer, zeit, tempo in ((90, "null", ""), (45, "setpts=4*PTS,fps=60", ", 4x langsamer")):
            felder = []
            for lage, wort in (("nein", "vorher"), ("ja", "nachher")):
                muster, tod = bilder(f"{lage}/{fassung}", szene)
                n = len(eingaben)
                eingaben.append(["-framerate", "60", "-start_number", str(tod), "-i", muster])
                schnitt = "crop=560:400:147:60,scale=672:480"
                ketten.append(f"[{n}:v]trim=end_frame={dauer},setpts=PTS-STARTPTS,{zeit},{schnitt},{text(f'{wort}   {fassung}, {worte}{tempo}')},setsar=1[f{n}]")
                felder.append(f"[f{n}]")
            ketten.append("".join(felder) + f"hstack=inputs=2[r{len(stuecke)}]")
            stuecke.append(f"[r{len(stuecke)}]")
    ketten.append("".join(stuecke) + f"concat=n={len(stuecke)}:v=1:a=0[aus]")
    ffmpeg(eingaben, ";".join(ketten), f"{ziel}/tod_an_der_wand.mp4", "-map", "[aus]", "-c:v", "libx264", "-crf", "22", "-preset", "slow", "-pix_fmt", "yuv420p", "-movflags", "+faststart")


if sys.argv[1] == "--wand":
    wand()
    sys.exit()

ENG = "crop=420:420:217:60,scale=480:480"
ENGSEITE = "crop=360:360:247:60,scale=480:480"
FERN = "crop=210:210:322:110,scale=480:480:flags=neighbor"


def vergleich(name, fassungen, szenen):
    reihen = [[(f, s, f"{f}  {w}", c) for f in fassungen] for s, w, c in szenen]
    film(name, reihen, False)
    film(f"{name}_zeitlupe", reihen, True)


KRIECHEN_AUSHOLEN = (("kriechen-2m", "Kriechen, 2 m", ENG), ("kriechen-seite", "Kriechen, Seite", ENGSEITE),
                     ("ausholen-2m", "Ausholen", ENG), ("ausholen-seite", "Ausholen, Seite", ENGSEITE))
vergleich("vergleich_astra_a_b", ("Astra", "A", "B"), KRIECHEN_AUSHOLEN)
if os.path.isdir(f"{clips}/Astra-stark-2m"):
    vergleich("vergleich_stark_und_6m", ("Astra", "A", "B"), (
        ("stark-2m", "stark, 2 m", ENG), ("stark-seite", "stark, Seite", ENGSEITE),
        ("stark-ausholen-seite", "stark, Ausholen", ENGSEITE), ("kriechen-6m", "6 m (vergroessert)", FERN)))
if os.path.isdir(f"{clips}/Astra-Runde-1-kriechen-2m"):
    vergleich("astra_runde1_runde2", ("Astra-Runde-1", "Astra"), KRIECHEN_AUSHOLEN)

# Phasenblatt: je Reihe eine Fassung und Sicht, je Spalte ein Tick nach dem Tod.
ticks = [1, 8, 14, 20, 26, 34, 90]
eingaben, ketten, reihen = [], [], []
zeilen = [(f, s, w, c) for f in ("Astra", "A", "B") for s, w, c in (
    ("kriechen-2m", "Spieler", "crop=300:260:277:160"), ("kriechen-seite", "Seite", "crop=300:260:277:120"), ("ausholen-seite", "Ausholen", "crop=300:260:277:120"))]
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
