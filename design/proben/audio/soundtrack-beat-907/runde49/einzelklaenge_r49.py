"""Runde 49 (Issue #907): die Einzelklaenge eines Schlagzeug-Satzes als einzelne Dateien (One-Shots).
Trocken, so wie klang_r49.py sie erzeugt (mono, Spitze 0,9): ohne Hall, ohne PS1-Kette, ohne Basis. Im Stueck klingen sie durch Hall und Kette weicher.
Ausgabe je Klang: klang-<name>-r49-<satz>.wav und .ogg. Nur Python-Standardbibliothek und ffmpeg.
Aufruf: python einzelklaenge_r49.py --satz c --aus <ordner>
"""
import argparse
import subprocess
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parents[4] / "tools" / "audio"))
sys.path.insert(0, str(HERE))
import klang_r49 as K  # noqa: E402
from synth import SR, write_wav  # noqa: E402


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--satz", required=True, choices=sorted(K.SAETZE))
    ap.add_argument("--aus", required=True)
    a = ap.parse_args()
    aus = Path(a.aus)
    aus.mkdir(parents=True, exist_ok=True)
    for nm, x in K.stimmen(a.satz).items():
        wav = aus / f"klang-{nm}-r49-{a.satz}.wav"
        write_wav(wav, [x])
        subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", str(wav), "-c:a", "libvorbis", "-q:a", "5", "-map_metadata", "-1",
                        "-fflags", "+bitexact", "-flags:a", "+bitexact", str(wav.with_suffix(".ogg"))], check=True)
        print(nm, "%.3f s" % (len(x) / SR), "Spitze %.2f" % max(abs(v) for v in x), wav.name, flush=True)


if __name__ == "__main__":
    main()
