"""Runde 47: Knistern-Stellen (Klickzahl 7 bis 12) nach Pegelstufen, dekodierte Dateien, je Kanal. Aufruf: python knistern_stufen_r47.py <datei> [<datei> ...]"""
import array
import subprocess
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import klick_r47 as KL  # noqa: E402


def dek(p):
    raw = subprocess.run(["ffmpeg", "-nostdin", "-loglevel", "error", "-i", str(p), "-f", "f32le", "-ac", "2", "-ar", "44100", "-"], capture_output=True, check=True).stdout
    a = array.array("f")
    a.frombytes(raw)
    return [a[0::2], a[1::2]]


def job(x):
    return KL.messen([x])[0]


if __name__ == "__main__":
    files = sys.argv[1:]
    jobs = [c for f in files for c in dek(f)]
    with ProcessPoolExecutor(max_workers=8) as ex:
        res = list(ex.map(job, jobs))
    for i, f in enumerate(files):
        for c in (0, 1):
            r = res[2 * i + c]
            kn = r["knisterstellen"]
            print("%s kanal %d: Knistern ab -75 dBFS %d, ab -55 %d, ab -50 %d, ab -45 %d; staerkste %.1f dBFS; Klicks (Zahl >= 12, ab -75 dBFS) %d" % (
                Path(f).name, c, len([s for s in kn if s[2] >= -75]), len([s for s in kn if s[2] >= -55]), len([s for s in kn if s[2] >= -50]), len([s for s in kn if s[2] >= -45]),
                max([s[2] for s in kn] + [-200.0]), len([s for s in r["stellen"] if s[2] >= -75])))
