"""Phasenblatt Runde 9 (#1379): Axt | R8 | R9 in vier Phasen, 1500 px breit.

Aufruf: python blatt_r9.py <Ordner mit den Axt-Filmen>
Der Ordner enthaelt rest-axe-quick/ und rest-axe-charged/ mit frame-*.png (Filmszene wie in ingame_r6_filmszene.cs.txt).
R8 und R9 kommen aus den mp4 in diesem Ordner, jeweils im selben Tick wie die Axt. Braucht nur ffmpeg.
"""
import os
import subprocess
import sys
import tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
FONT = "fontfile='C\\:/Windows/Fonts/arial.ttf'"

# Zeile: Beschriftung, Film (normal / aufgeladen), Tick. Der Schlag beginnt normal bei Tick 20, voll geladen ist Tick 71.
ROWS = {
    "club": [("Ruhe", "normal", 0), ("Ausholen (voll geladen)", "aufgeladen", 71),
             ("Treffer", "normal", 25), ("Stehen im Treffer", "normal", 29)],
    "whip": [("Ruhe", "normal", 0), ("Voll geladen", "aufgeladen", 71),
             ("Schnur läuft nach vorn", "normal", 31), ("Knall am Ziel", "normal", 37)],
}


def run(*args):
    subprocess.run(["ffmpeg", "-v", "error", "-y", *args], check=True)


def cell(source, tick, label, out):
    text = f"drawtext={FONT}:text='{label}':x=(w-tw)/2:y=8:fontsize=17:fontcolor=white:box=1:boxcolor=black@0.75:boxborderw=4"
    pick = f"select='eq(n\\,{tick})'," if source.endswith(".mp4") else ""
    run("-i", source, "-vf", f"{pick}scale=500:-2:flags=area,crop=500:280,format=rgb24,{text}", "-frames:v", "1", out)


def main():
    axe = sys.argv[1]
    for weapon, rows in ROWS.items():
        with tempfile.TemporaryDirectory(dir=axe) as tmp:
            n = 0
            for label, mode, tick in rows:
                axe_frame = os.path.join(axe, "rest-axe-" + ("quick" if mode == "normal" else "charged"), f"frame-{tick:04d}.png")
                r8 = f"ingame_r8_{weapon}_{mode}.mp4"
                if weapon == "whip" and mode == "aufgeladen":
                    r8 = "ingame_r8_whip_aufgeladen_A.mp4"
                sources = [("Axt", axe_frame), ("R8", os.path.join(HERE, r8)),
                           ("R9", os.path.join(HERE, f"ingame_r9_{weapon}_{mode}.mp4"))]
                for name, source in sources:
                    cell(source, tick, f"{name}  {label}  Tick {tick}", os.path.join(tmp, f"c{n:02d}.png"))
                    n += 1
            run("-framerate", "1", "-i", os.path.join(tmp, "c%02d.png"), "-vf", "tile=3x4", "-frames:v", "1",
                "-update", "1", os.path.join(HERE, f"ingame_r9_{weapon}_blatt.png"))


main()
