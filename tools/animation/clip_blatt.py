"""Bildfolge-Blatt und GIF aus den Einzelbildern einer Bewegungs-Szene (--clip), nur mit ffmpeg (kein PIL noetig).

Beispiele (jeweils als Skriptdatei starten, nie per "python -"):
  python tools/animation/clip_blatt.py blatt --ordner A=<ordner-a> --ordner B=<ordner-b> --von 0 --bis 80 --schritt 6 --aus blatt.png
  python tools/animation/clip_blatt.py gif --ordner <ordner> --aus clip.gif [--von 0 --bis 86] [--breite 640]

Die Ordner enthalten frame-0000.png ...; ein Bild = FRAME_TICKS Ticks (Standard 2). Mehrere --ordner ergeben je eine
Zeile; --schritt zaehlt in Bildern, die Beschriftung zeigt den Tick (nach --tick0 Ticks Vorlauf als t=0 gerechnet).
--zuschnitt b:h:x:y (ffmpeg-crop) schneidet vorher zu (Standard: das ganze Bild).
"""
import argparse, os, shutil, subprocess, sys

FONT = "C\\:/Windows/Fonts/arial.ttf"


def ffmpeg(*args):
    r = subprocess.run(["ffmpeg", "-y", "-loglevel", "error", *args], capture_output=True, text=True)
    if r.returncode != 0:
        sys.exit(r.stderr)


def frames(ordner, von, bis, schritt):
    namen = sorted(f for f in os.listdir(ordner) if f.startswith("frame-") and f.endswith(".png"))
    bis = min(bis, len(namen) - 1)
    return [os.path.join(ordner, namen[i]) for i in range(von, bis + 1, schritt)], list(range(von, bis + 1, schritt))


def zeile(name, ordner, a, arbeit, idx):
    pfade, nummern = frames(ordner, a.von, a.bis, a.schritt)
    sel = os.path.join(arbeit, f"sel{idx}")
    shutil.rmtree(sel, ignore_errors=True)
    os.makedirs(sel)
    for i, p in enumerate(pfade):
        shutil.copy(p, os.path.join(sel, f"s-{i:04d}.png"))
    vf = []
    if a.zuschnitt:
        vf.append(f"crop={a.zuschnitt}")
    vf.append(f"scale={a.breite}:-1")
    tick = f"({a.von}+n*{a.schritt})*{a.frame_ticks}-{a.tick0}"
    vf.append(f"drawtext=fontfile='{FONT}':text='{name} t=%{{expr_int_format\\:{tick}\\:d\\:3}}':x=6:y=6:fontsize=18:fontcolor=yellow:box=1:boxcolor=black@0.6")
    vf.append(f"tile={(a.spalten or len(pfade))}x{-(-len(pfade)//(a.spalten or len(pfade)))}:padding=2:color=black")
    ziel = os.path.join(arbeit, f"zeile{idx}.png")
    ffmpeg("-framerate", "1", "-i", os.path.join(sel, "s-%04d.png"), "-vf", ",".join(vf), "-frames:v", "1", ziel)
    return ziel


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("modus", choices=["blatt", "gif"])
    ap.add_argument("--ordner", action="append", required=True)
    ap.add_argument("--aus", required=True)
    ap.add_argument("--von", type=int, default=0)
    ap.add_argument("--bis", type=int, default=999)
    ap.add_argument("--schritt", type=int, default=3)
    ap.add_argument("--breite", type=int, default=320)
    ap.add_argument("--zuschnitt")
    ap.add_argument("--frame-ticks", type=int, default=2, dest="frame_ticks")
    ap.add_argument("--tick0", type=int, default=0)
    ap.add_argument("--spalten", type=int, default=0)
    ap.add_argument("--fps", type=float, default=30)
    a = ap.parse_args()
    arbeit = os.path.join(os.path.dirname(os.path.abspath(a.aus)), "_arbeit")
    os.makedirs(arbeit, exist_ok=True)
    eintraege = [(o.split("=", 1) if "=" in o else ("", o)) for o in a.ordner]
    if a.modus == "blatt":
        zeilen = [zeile(n, o, a, arbeit, i) for i, (n, o) in enumerate(eintraege)]
        if len(zeilen) == 1:
            shutil.copy(zeilen[0], a.aus)
        else:
            ins = []
            for z in zeilen:
                ins += ["-i", z]
            ffmpeg(*ins, "-filter_complex", f"vstack=inputs={len(zeilen)}", a.aus)
    else:
        name, ordner = eintraege[0]
        pfade, _ = frames(ordner, a.von, a.bis, 1)
        sel = os.path.join(arbeit, "gifsel")
        shutil.rmtree(sel, ignore_errors=True)
        os.makedirs(sel)
        for i, p in enumerate(pfade):
            shutil.copy(p, os.path.join(sel, f"g-{i:04d}.png"))
        vf = (f"scale={a.breite}:-1:flags=lanczos,split[a][b];[a]palettegen=max_colors=96[p];[b][p]paletteuse=dither=bayer:bayer_scale=4")
        ffmpeg("-framerate", str(a.fps), "-i", os.path.join(sel, "g-%04d.png"), "-filter_complex", vf, "-loop", "0", a.aus)
    shutil.rmtree(arbeit, ignore_errors=True)


main()
