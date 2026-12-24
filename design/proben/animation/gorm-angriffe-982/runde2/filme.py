"""Filme "heute | Runde 1 | Runde 2" je Angriff (Probe #982, Runde 2). Aufruf aus dem Wurzelordner nach
`dotnet build src/SilverAndAsh.Game -c Debug`:
python design/proben/animation/gorm-angriffe-982/runde2/filme.py
Braucht den Probe-Einbau (SA_GORM, SA_CAM, Szenen p-* und p2-*) und ffmpeg. Einzelbilder liegen unter tmp/ und
werden sofort wieder geloescht. Hoechstens zwei Aufnahmen zugleich."""
import os
import shutil
import subprocess
import sys
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

HIER = Path(__file__).resolve().parent
WURZEL = HIER.parents[4]
ZWISCHEN = WURZEL / "tmp" / "filme-r2"
SZENEN = ["hammer", "hammer-stuck", "swing", "throw"]
# Aufruf ohne Angabe: alle Angriffe; sonst nur die genannten ("hammer" = beide Phasen, "p2-hammer" = nur Phase 2) (die Blaetter entstehen aus den vorhandenen Filmen).
GEWAEHLT = sys.argv[1:]
VERSIONEN = [("heute", "old"), ("runde1", "r1"), ("runde2", "new")]
# Kamera: Winkel, Abstand, Hoehe, Blickhoehe
VORN, SCHRAEG = "0,8,1.9,1.8", "42,7.5,2.1,1.7"
# Phase 1: Spieltempo von vorn und Zeitlupe schraeg (zwei Aufnahmen). Phase 2: eine Aufnahme von vorn, auch verlangsamt.
PHASEN = {
    "p": {"normal": (VORN, 60), "zeitlupe": (SCHRAEG, 20)},
    "p2": {"normal": (VORN, 60), "zeitlupe": (VORN, 20)},
}
# Bilder im Phasenblatt (Tick der Szene): Ausholen, Ausholpose, Schlag, Durchschwung, Erholung
BLATT = {
    "p-hammer": [24, 44, 57, 63, 180], "p-hammer-stuck": [44, 60, 170, 190, 281],
    "p-swing": [9, 23, 38, 55, 87], "p-throw": [7, 19, 31, 38, 92],
    "p2-hammer": [20, 34, 43, 49, 145], "p2-hammer-stuck": [34, 46, 150, 168, 270],
    "p2-swing": [18, 28, 39, 50, 74], "p2-throw": [16, 24, 33, 39, 132],
}
AUSSCHNITT = "crop=iw*0.66:ih*0.76:iw*0.17:ih*0.08,scale=480:312,eq=gamma=1.35"
# Ein Feld eines Films (480x312 unter 48 Zeilen Kopf), etwas enger geschnitten und heller.
BLATT_AUSSCHNITT = "crop=451:279:{x}:56,scale=300:186,eq=gamma=1.11"


def ps(*argumente):
    subprocess.run(["powershell", "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", str(HIER / "beschriften.ps1"),
                    "-Zwischen", str(ZWISCHEN), *argumente], check=True)


def ffmpeg(*argumente):
    subprocess.run(["ffmpeg", "-v", "error", "-y", *map(str, argumente)], check=True)


def filmen(szene, kamera, wer, env):
    ziel = ZWISCHEN / f"{szene}_{wer}_{kamera.split(',')[0]}"
    umgebung = dict(os.environ, SA_CAM=kamera, SA_GORM=env)
    subprocess.run(
        ["dotnet", "run", "--no-build", "--project", "src/SilverAndAsh.Game", "-c", "Debug", "--", "--clip", szene,
         "--hidden", "--window", "854x480", "--out", str(ziel)],
        cwd=WURZEL, env=umgebung, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, check=True, timeout=600)
    return ziel / szene


ZWISCHEN.mkdir(parents=True, exist_ok=True)
(ZWISCHEN / "blatt").mkdir(exist_ok=True)
ps("-Kopf")
with ThreadPoolExecutor(max_workers=2) as zwei:
    for praefix, arten in PHASEN.items():
        for kurz in SZENEN:
            szene = f"{praefix}-{kurz}"
            if GEWAEHLT and kurz not in GEWAEHLT and szene not in GEWAEHLT:
                continue
            kameras = sorted({kamera for kamera, _ in arten.values()})
            laeufe = {(kamera, wer): zwei.submit(filmen, szene, kamera, wer, env)
                      for kamera in kameras for wer, env in VERSIONEN}
            ordner = {schluessel: lauf.result() for schluessel, lauf in laeufe.items()}
            name = kurz if praefix == "p" else f"phase2_{kurz}"
            for art, (kamera, bildrate) in arten.items():
                eingaben = []
                for wer, _ in VERSIONEN:
                    eingaben += ["-framerate", bildrate, "-i", ordner[(kamera, wer)] / "frame-%04d.png"]
                ffmpeg(*eingaben, "-loop", "1", "-i", ZWISCHEN / f"kopf_{szene}_{art}.png", "-filter_complex",
                       f"[0:v]{AUSSCHNITT}[a];[1:v]{AUSSCHNITT}[b];[2:v]{AUSSCHNITT}[c];[a][b][c]hstack=inputs=3[r];"
                       f"[3:v][r]vstack=shortest=1,format=yuv420p",
                       "-c:v", "libx264", "-crf", "23", "-r", bildrate, HIER / f"{name}_{art}.mp4")
            anzahl = {f"{wer}@{kamera.split(',')[0]}": len(list(o.glob('frame-*.png'))) for (kamera, wer), o in ordner.items()}
            for o in ordner.values():
                shutil.rmtree(o.parent)
            print(f"{name}: {anzahl}", flush=True)
for praefix in PHASEN:
    for kurz in SZENEN:
        name = kurz if praefix == "p" else f"phase2_{kurz}"
        for feld, (wer, _) in enumerate(VERSIONEN):
            for bild in BLATT[f"{praefix}-{kurz}"]:
                ffmpeg("-i", HIER / f"{name}_normal.mp4", "-vf",
                       f"select=eq(n\\,{bild}),{BLATT_AUSSCHNITT.format(x=480 * feld + 15)}", "-frames:v", "1",
                       ZWISCHEN / "blatt" / f"{praefix}-{kurz}_{wer}_{bild}.png")
ps("-Blatt")
shutil.rmtree(ZWISCHEN)
print("fertig")
