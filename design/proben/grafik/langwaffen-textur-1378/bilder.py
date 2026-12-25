"""Blaetter und Filme der Probe #1378 aus fertigen Spielbildern. Nur ffmpeg, ganzzahlige Vergroesserung, nichts heruntergeladen.

Aufruf: python bilder.py <spielbilder> <ausgabe>
<spielbilder> enthaelt je Stand (main, abg = abgelehnte Fassung, neu) die Ordner
    fotos/<stand>/<szene>/<szene>.png        aus  SilverAndAsh.Game.exe --photo <szene> --hidden --window 854x480 --out ...
    clips/<stand>/<szene>/frame-0001.png ... aus  SilverAndAsh.Game.exe --clip  <szene> --hidden --window 854x480 --out ...
(nur Debug-Build). Nach dem Tausch der GLB die Pruefsummen neu schreiben, sonst zeichnet das Spiel Ersatzkaesten.
"""
import subprocess
import sys

QUELLE, ZIEL = sys.argv[1:3]
FONT = "C\\:/Windows/Fonts/arialbd.ttf"
STAND = (("main", "heute im Spiel"), ("abg", "abgelehnte Fassung"), ("neu", "neu"))
WAFFE = {"rifle": "Gewehr", "blunderbuss": "Donnerbuechse"}
# Bildnummern im Clip: Schuss (Rueckstoss) und Nachladen (Waffe gekippt, Ladestock am Lauf)
BILD = {"rifle": (9, 40), "blunderbuss": (9, 28)}


def ffmpeg(eingaben, filter_, aus, *mehr):
    subprocess.run(["ffmpeg", "-v", "error", "-y", *eingaben, "-filter_complex", filter_, "-map", "[o]", *mehr, aus], check=True)
    print(aus)


def text(t, groesse=18):
    return f"drawtext=fontfile='{FONT}':text='{t}':x=8:y=6:fontsize={groesse}:fontcolor=white"


def raster(zeilen, aus):
    """zeilen: Listen aus (Pfad, Titel, Zuschnitt-Filter)."""
    ein, fil, reihen = [], [], []
    n = 0
    for r, zeile in enumerate(zeilen):
        for pfad, titel, schnitt in zeile:
            ein += ["-i", pfad]
            fil.append(f"[{n}]format=rgb24{schnitt},pad=iw+4:ih+30:2:28:color=0x404040,{text(titel)}[b{n}]")
            n += 1
        fil.append("".join(f"[b{i}]" for i in range(n - len(zeile), n)) + (f"hstack={len(zeile)}" if len(zeile) > 1 else "null") + f"[r{r}]")
        reihen.append(f"[r{r}]")
    fil.append("".join(reihen) + (f"vstack={len(reihen)}" if len(reihen) > 1 else "null") + "[o]")
    ffmpeg(ein, ";".join(fil), aus, "-frames:v", "1")


def foto(stand, szene):
    return f"{QUELLE}/fotos/{stand}/{szene}/{szene}.png"


def clip(stand, szene, nr):
    return f"{QUELLE}/clips/{stand}/{szene}/frame-{nr:04d}.png"


for w, name in WAFFE.items():
    schuss, laden = BILD[w]
    raster([[(foto(s, f"rest-{w}"), f"{name} in Ruhe - {t}", "") for s, t in STAND],
            [(clip(s, f"{w}-shot", schuss), f"{name} Schuss - {t}", "") for s, t in STAND],
            [(clip(s, f"{w}-reload", laden), f"{name} Nachladen - {t}", "") for s, t in STAND]], f"{ZIEL}/blatt-{w}.png")
    ein, fil = [], []
    for i, sz in enumerate((f"{w}-rest-walk", f"{w}-shot", f"{w}-reload")):
        ein += ["-framerate", "30", "-i", f"{QUELLE}/clips/neu/{sz}/frame-%04d.png"]
        fil.append(f"[{i}]format=yuv444p,setsar=1[c{i}]")
    ffmpeg(ein, ";".join(fil) + ";[c0][c1][c2]concat=n=3:v=1,scale=1708:-2:flags=neighbor,format=yuv420p[o]", f"{ZIEL}/film-{w}.mp4",
           "-c:v", "libx264", "-crf", "20", "-preset", "slow")

nah = ",crop=420:270:434:210,scale=1260:-1:flags=neighbor"
raster([[(foto("neu", "rest-rifle"), "Gewehr neu (Ausschnitt 3x)", nah), (foto("main", "rest-blade-pistol"), "Pistole im Spiel (Vorbild, 3x)", nah),
         (foto("neu", "rest-blunderbuss"), "Donnerbuechse neu (Ausschnitt 3x)", nah)]], f"{ZIEL}/ausschnitt-neben-pistole.png")
klein = ",scale=107:60:flags=area,scale=856:480:flags=neighbor"
raster([[(foto(s, f"rest-{w}"), f"Kneif-Test 1/8 - {n}", klein) for s, w, n in
         (("neu", "rifle", "Gewehr"), ("main", "blade-pistol", "Pistole"), ("neu", "blunderbuss", "Donnerbuechse"))]], f"{ZIEL}/kneif-test.png")
