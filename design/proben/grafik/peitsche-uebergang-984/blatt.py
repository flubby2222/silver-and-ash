"""Vergleichsblatt heute | neu aus echten Spielbildern (1280 x 720, Ich-Sicht) mit Nahansicht des Uebergangs, und zwei Filme.

Aufruf: python blatt.py <Ordner heute> <Ordner neu>
Jeder Ordner enthaelt quick/rest-whip-quick/ und charged/rest-whip-charged/ mit frame-*.png (Filmszene wie in
../axthand-keule-peitsche-1379/ingame_r6_filmszene.cs.txt). Braucht nur ffmpeg. Schreibt vergleich.png und film_*.mp4.
"""
import os
import subprocess
import sys
import tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
FONT = "fontfile='C\\:/Windows/Fonts/arial.ttf'"
# Beschriftung, Film, Bild, linke obere Ecke der Nahansicht (320 x 280)
PHASEN = [("Ruhe", "quick", 0, (290, 75)), ("Voll geladen", "charged", 71, (110, 100)),
          ("Seil läuft nach vorn", "quick", 28, (250, 70)), ("Direkt vor dem Treffer", "quick", 31, (370, 110)),
          ("Treffer", "quick", 37, (450, 100))]


def run(*args):
    subprocess.run(["ffmpeg", "-v", "error", "-y", *args], check=True)


def main():
    with tempfile.TemporaryDirectory(dir=sys.argv[2]) as tmp:
        n = 0
        for label, film, bild, (x, y) in PHASEN:
            for name, ordner in (("heute", sys.argv[1]), ("neu", sys.argv[2])):
                q = os.path.join(ordner, film, f"rest-whip-{film}", f"frame-{bild:04d}.png")
                text = f"drawtext={FONT}:text='{name}  {label}':x=8:y=6:fontsize=20:fontcolor=white:box=1:boxcolor=black@0.75:boxborderw=4"
                run("-i", q, "-filter_complex", f"[0]split[a][b];[a]scale=640:360:flags=area[g];[b]crop=320:280:{x}:{y},"
                    f"scale=412:360:flags=neighbor[k];[g][k]hstack,{text}", "-frames:v", "1", os.path.join(tmp, f"c{n:02d}.png"))
                n += 1
        run("-framerate", "1", "-i", os.path.join(tmp, "c%02d.png"), "-vf", f"tile=2x{len(PHASEN)}:padding=6", "-frames:v", "1",
            "-update", "1", os.path.join(HERE, "vergleich.png"))
    for film, name in (("quick", "normal"), ("charged", "aufgeladen")):
        ein = [w for o in sys.argv[1:3] for w in ("-framerate", "30", "-i", os.path.join(o, film, f"rest-whip-{film}", "frame-%04d.png"))]
        teile = ";".join(f"[{i}]scale=854:480:flags=area,drawtext={FONT}:text='{t}, halbes Tempo':x=300:y=8:fontsize=18:fontcolor=white[v{i}]"
                         for i, t in enumerate(("heute", "neu")))
        run(*ein, "-filter_complex", teile + ";[v0][v1]hstack", "-c:v", "libx264", "-crf", "24", "-pix_fmt", "yuv420p",
            os.path.join(HERE, f"film_{name}.mp4"))


main()
