"""Runde 49 (Issue #907): misst Drum-Vorlagen NUR LESEND (C:/FL Studio/Sample Packs, Cymatics-Regel: nichts kopieren, nichts ausgeben ausser Zahlen).
Je Datei: Dauer, Spitze, Zeit bis -20 dB (Huellkurve 2 ms), Schwerpunkt der ersten 4096 Samples (ab 40 Hz), Anteil <200 Hz, 200-2000, >2000 Hz (Leistung), staerkster Spektralpeak <400 Hz.
Aufruf: python messen_vorlagen_r49.py <datei> [...]   (Ausgabe nur Zahlen und der Dateiname)"""
import array
import math
import subprocess
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import messlib as ML  # noqa: E402

SR = 44100


def lade(pfad):
    raw = subprocess.run(["ffmpeg", "-nostdin", "-loglevel", "error", "-i", str(pfad).replace("\\", "/"), "-f", "f32le", "-ac", "1", "-ar", str(SR), "-"], capture_output=True, check=True).stdout
    a = array.array("f")
    a.frombytes(raw)
    return list(a)


def messen(x):
    pk = max(abs(v) for v in x) or 1e-9
    w = int(0.002 * SR)
    env = [math.sqrt(sum(v * v for v in x[i:i + w]) / w) for i in range(0, len(x) - w, w)]
    top = max(env) or 1e-9
    i0 = env.index(top)
    t20 = next(((i - i0) * 0.002 for i in range(i0, len(env)) if env[i] < top * 0.1), len(env) * 0.002 - i0 * 0.002)
    seg = x[:4096] + [0.0] * max(0, 4096 - len(x))
    f = ML.fft([a * (0.5 - 0.5 * math.cos(2 * math.pi * i / 4096)) for i, a in enumerate(seg)])
    p = [abs(c) ** 2 for c in f[:2048]]
    df = SR / 4096
    tot = sum(p[1:]) or 1e-30
    sc = sum(k * df * p[k] for k in range(1, 2048)) / tot
    b1 = sum(p[k] for k in range(1, 2048) if k * df < 200) / tot
    b2 = sum(p[k] for k in range(1, 2048) if 200 <= k * df < 2000) / tot
    b3 = sum(p[k] for k in range(1, 2048) if k * df >= 2000) / tot
    kp = max(range(1, 2048), key=lambda k: p[k] if k * df < 400 else 0) * df
    return dict(dauer_s=round(len(x) / SR, 3), spitze_db=round(20 * math.log10(pk), 1), t_minus20db_ms=round(t20 * 1000), schwerpunkt_hz=round(sc), b_unter200=round(b1, 3), b_200_2k=round(b2, 3), b_ueber2k=round(b3, 3), peak_unter400_hz=round(kp))


if __name__ == "__main__":
    for d in sys.argv[1:]:
        print(Path(d).name, messen(lade(d)))
