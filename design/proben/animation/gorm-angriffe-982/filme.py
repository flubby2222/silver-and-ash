"""Filme "heute | neu" je Angriff (Probe #982). Aufruf aus dem Wurzelordner nach `dotnet build -c Debug`:
python design/proben/animation/gorm-angriffe-982/filme.py
Braucht den Probe-Einbau (SA_GORM, SA_CAM, Szenen p-*) und ffmpeg. Einzelbilder werden sofort wieder geloescht."""
import os
import shutil
import subprocess
from pathlib import Path

HIER = Path(__file__).resolve().parent
WURZEL = HIER.parents[3]
ZWISCHEN = HIER / "zwischen"
SZENEN = ["p-hammer", "p-hammer-stuck", "p-swing", "p-throw"]
BLATT = {"p-hammer": [26, 46, 60, 66, 185], "p-hammer-stuck": [46, 60, 170, 189, 280],
         "p-swing": [12, 26, 37, 55, 97], "p-throw": [8, 22, 31, 36, 116]}
# Art: Kamera (Winkel, Abstand, Hoehe, Blickhoehe), Bilder je Sekunde (60 = Spieltempo)
ARTEN = {"normal": ("0,8,1.9,1.8", 60), "zeitlupe": ("42,7.5,2.1,1.7", 20)}
AUSSCHNITT = "crop=iw*0.72:ih*0.76:iw*0.14:ih*0.08,scale=640:380,eq=gamma=1.35"
BLATT_AUSSCHNITT = "crop=iw*0.62:ih*0.68:iw*0.19:ih*0.10,scale=300:186,eq=gamma=1.5"


def ps(*argumente):
    subprocess.run(["powershell", "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", str(HIER / "beschriften.ps1"),
                    *argumente], check=True)


def ffmpeg(*argumente):
    subprocess.run(["ffmpeg", "-v", "error", "-y", *map(str, argumente)], check=True)


def filmen(szene, art, wer):
    ziel = ZWISCHEN / f"{art}_{wer}"
    umgebung = dict(os.environ, SA_CAM=ARTEN[art][0], SA_GORM="old" if wer == "heute" else "new")
    return ziel, subprocess.Popen(
        ["dotnet", "run", "--no-build", "--project", "src/SilverAndAsh.Game", "-c", "Debug", "--", "--clip", szene,
         "--hidden", "--window", "854x480", "--out", str(ziel)],
        cwd=WURZEL, env=umgebung, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)


(ZWISCHEN / "blatt").mkdir(parents=True, exist_ok=True)
ps("-Kopf")
for szene in SZENEN:
    for art, (_, bildrate) in ARTEN.items():
        laeufe = {wer: filmen(szene, art, wer) for wer in ("heute", "neu")}
        ordner = {}
        for wer, (ziel, lauf) in laeufe.items():
            if lauf.wait(timeout=420) != 0:
                raise SystemExit(f"{szene} {art} {wer}: Spiel endete mit Fehler")
            ordner[wer] = ziel / szene
        anzahl = {wer: len(list(o.glob("frame-*.png"))) for wer, o in ordner.items()}
        film = HIER / f"{szene[2:]}_{art}.mp4"
        ffmpeg("-framerate", bildrate, "-i", ordner["heute"] / "frame-%04d.png",
               "-framerate", bildrate, "-i", ordner["neu"] / "frame-%04d.png",
               "-loop", "1", "-i", ZWISCHEN / f"kopf_{szene}_{art}.png",
               "-filter_complex",
               f"[0:v]{AUSSCHNITT}[a];[1:v]{AUSSCHNITT}[b];[a][b]hstack[c];[2:v][c]vstack=shortest=1,format=yuv420p",
               "-c:v", "libx264", "-crf", "23", "-r", bildrate, film)
        if art == "normal":
            for wer, o in ordner.items():
                for bild in BLATT[szene]:
                    ffmpeg("-i", o / f"frame-{bild:04d}.png", "-vf", BLATT_AUSSCHNITT, "-frames:v", "1",
                           ZWISCHEN / "blatt" / f"{szene}_{wer}_{bild}.png")
        for o in ordner.values():
            shutil.rmtree(o)
        print(f"{film.name}: {anzahl}", flush=True)
ps("-Blatt")
shutil.rmtree(ZWISCHEN)
print("phasenblatt.png")
