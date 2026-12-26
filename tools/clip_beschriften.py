"""Macht aus den Bildern eines Clips (`--clip`) einen beschrifteten Film.

Unter dem unveränderten Spielbild steht ein Streifen: links, was gerade passiert, rechts auf Wunsch eine Lupe auf die
Bildmitte. Die Texte stehen in einer Datei, je Zeile `<Tick>;<Text>` (gilt bis zur nächsten Zeile, `|` bricht um).

    python tools/clip_beschriften.py tmp/clips/lauf-1/feedback-combo-bright tmp/texte.txt tmp/film.mp4 --lupe 3

Braucht ffmpeg im PATH.
"""
import argparse
import subprocess
import sys
import tempfile
from pathlib import Path

STREIFEN = 140
TICKS_JE_SEKUNDE = 60


def lies_texte(datei):
    zeilen = [z.strip() for z in Path(datei).read_text(encoding="utf-8-sig").splitlines()]
    paare = [z.split(";", 1) for z in zeilen if z and not z.startswith("#")]
    if any(len(p) != 2 for p in paare):
        sys.exit("Jede Zeile braucht die Form <Tick>;<Text>.")
    texte = [(int(tick), text.replace("|", "\n")) for tick, text in paare]
    if texte != sorted(texte, key=lambda t: t[0]):
        sys.exit("Die Ticks müssen aufsteigen.")
    return texte


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("bilder", help="Ordner mit frame-0000.png, frame-0001.png ...")
    p.add_argument("texte", help="Datei mit <Tick>;<Text> je Zeile")
    p.add_argument("film", help="Ziel (.mp4)")
    p.add_argument("--fps", type=int, default=30, help="Bilder je Sekunde (30 = jeder zweite Tick)")
    p.add_argument("--lupe", type=int, default=0, help="Vergrößerung der Bildmitte im Streifen, 0 = keine")
    p.add_argument("--schrift", default="C:/Windows/Fonts/segoeuib.ttf")
    a = p.parse_args()

    texte = lies_texte(a.texte)
    with tempfile.TemporaryDirectory(dir=Path(a.film).resolve().parent) as ordner:
        filter_ = f"[0:v]split[a][b];[a]pad=iw:ih+{STREIFEN}:0:0:color=0x14101a[bild];"
        if a.lupe:
            hoch = (STREIFEN - 8) // a.lupe // 2 * 2
            breit = hoch * 2
            filter_ += (f"[b]crop={breit}:{hoch}:(iw-{breit})/2:(ih-{hoch})/2,scale=iw*{a.lupe}:-1:flags=neighbor[lupe];"
                        f"[bild][lupe]overlay=W-w-4:H-{STREIFEN}+4")
        else:
            filter_ += "[b]nullsink;[bild]null"
        schrift = a.schrift.replace(":", r"\:")
        for nr, (tick, text) in enumerate(texte):
            (Path(ordner) / f"{nr}.txt").write_text(text, encoding="utf-8", newline="\n")
            von = tick / TICKS_JE_SEKUNDE
            bis = texte[nr + 1][0] / TICKS_JE_SEKUNDE if nr + 1 < len(texte) else 1e6
            filter_ += (f",drawtext=fontfile='{schrift}':textfile={nr}.txt:expansion=none:fontsize=26:fontcolor=0xf0e8d0"
                        f":line_spacing=8:x=24:y=h-{STREIFEN}+({STREIFEN}-th)/2:enable='gte(t,{von:.4f})*lt(t,{bis:.4f})'")
        subprocess.run(
            ["ffmpeg", "-v", "error", "-y", "-framerate", str(a.fps), "-i", str(Path(a.bilder).resolve() / "frame-%04d.png"),
             "-filter_complex", filter_, "-c:v", "libx264", "-crf", "16", "-pix_fmt", "yuv420p", str(Path(a.film).resolve())],
            cwd=ordner, check=True)


if __name__ == "__main__":
    main()
