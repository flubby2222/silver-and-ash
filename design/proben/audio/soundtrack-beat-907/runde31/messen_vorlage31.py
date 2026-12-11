"""Vorlagen messen (Runde 31, Issue #907): NUR LESEN. Eine Fremd-Datei wird per ffmpeg in den Speicher gelesen (Pipe, keine Datei),
daraus werden Zahlen berechnet: Dauer, Spitze, Anstieg, Abfall -20/-40 dB, Grundton, Schwerpunkt, Bandanteile. Es entsteht keine Ausgabedatei
und kein Bild. Aufruf: python messen_vorlage31.py <datei> ...
"""
import array
import math
import subprocess
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import messlib as ML  # noqa: E402

BANDER = [(20, 100), (100, 300), (300, 1000), (1000, 3000), (3000, 8000), (8000, 20000)]


def lade(pfad):
    p = subprocess.run(["ffmpeg", "-nostdin", "-loglevel", "error", "-i", pfad, "-ac", "1", "-ar", "44100", "-f", "s16le", "-"], capture_output=True)
    a = array.array("h")
    a.frombytes(p.stdout[: len(p.stdout) // 2 * 2])
    return [v / 32768.0 for v in a]


def messen(pfad):
    x = lade(pfad)
    sr = 44100
    sp_ = max(abs(v) for v in x)
    dauer60 = 0.0
    h = ML.huellkurve(x, sr, 5.0, 20.0)
    top = max(h)
    for i, v in enumerate(h):
        if v > top - 60:
            dauer60 = i * 0.005
    anstieg, spitzenzeit, d20, d40 = ML.huell_kennzahlen(x, sr, 2.0)
    N = 16384
    ip = int(spitzenzeit * sr / 1000.0)
    sp = ML.spektrum(x, ip, N)
    sc, hi3 = ML.schwerpunkt_und_hoehen(sp, sr, N)
    pk = ML.spitzen(sp, sr, N, 4, 40.0, 25.0, 4000.0)
    e = [v * v for v in sp]
    tot = sum(e) + 1e-30
    anteile = []
    for lo, hi in BANDER:
        k0, k1 = int(lo * N / sr), int(hi * N / sr)
        anteile.append(100.0 * sum(e[k0:k1]) / tot)
    print("%s\n  Dauer(-60 dB) %.2f s, Spitze %.1f dBFS, Anstieg %.0f ms, Abfall -20 dB %s ms, -40 dB %s ms, Schwerpunkt %.0f Hz, Anteil >3 kHz %.0f %%" % (
        Path(pfad).name, dauer60, ML.db(sp_), anstieg, "%.0f" % d20 if d20 else "-", "%.0f" % d40 if d40 else "-", sc, hi3))
    print("  Spitzen (Hz/dB): " + ", ".join("%.0f/%.0f" % p for p in pk))
    print("  Bandanteile %% (20-100, 100-300, 300-1k, 1-3k, 3-8k, 8k+): " + " ".join("%.0f" % a for a in anteile))


if __name__ == "__main__":
    for p in sys.argv[1:]:
        messen(p)
