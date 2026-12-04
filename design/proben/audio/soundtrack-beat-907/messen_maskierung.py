"""Maskierung des Motivs durch das Chorbett (#907 Runde 4). Eingabe: zwei Mono-WAV (Bett-Stem, Motiv-Stem, gleiche Laenge, 44,1 kHz),
Aufruf:  python -I messen_maskierung.py <bett.wav> <motiv.wav> [r3]     (r3: Motiv in E5-Lage wie Runde 3)
Je Motivton (Fenster 0,15 s nach dem Einsatz, 16384 Punkte, soweit der Ton reicht) und je Teilton 1-3: Energie des Motivs in der kritischen
Band um den Teilton (Breite nach Zwicker: 25 + 75 * (1 + 1,4 * (f/kHz)^2)^0,69 Hz) gegen die Energie des Bettes in derselben Band, in dB.
Positiv = das Motiv ist lauter als das Bett in dieser Band. Nur Zahlen."""
import math
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
sys.path.insert(0, str(HERE.parents[3] / "tools" / "audio"))
import messlib as L  # noqa: E402

BPM_STEP = 240.0 / 120 / 16.0
MOTIV = [(2, 0, 76, 4), (2, 4, 79, 6), (2, 10, 78, 6), (3, 0, 76, 8), (3, 10, 71, 6),
         (4, 0, 76, 4), (4, 4, 79, 6), (4, 10, 78, 6), (5, 0, 74, 8), (5, 10, 76, 22),
         (14, 0, 76, 4), (14, 4, 79, 6), (14, 10, 78, 20)]


def band(sp, sr, n, f):
    bw = 25.0 + 75.0 * (1.0 + 1.4 * (f / 1000.0) ** 2) ** 0.69
    lo, hi = f - bw / 2, f + bw / 2
    return sum(v * v for kb, v in enumerate(sp) if lo <= kb * sr / n < hi)


def main():
    bett, sr = L.lese_wav(sys.argv[1])
    motiv, _ = L.lese_wav(sys.argv[2])
    tief = not (len(sys.argv) > 3 and sys.argv[3] == "r3")
    n = 16384
    print("| Ton | Teilton 1 dB | Teilton 2 dB | Teilton 3 dB |")
    print("|---|---|---|---|")
    alle = []
    for b, s, m, l in MOTIV:
        m = m - 12 if tief else m
        f0 = 440.0 * 2 ** ((m - 69) / 12.0)
        t0 = int(((b * 16 + s) * BPM_STEP + 0.15) * sr)
        sb = L.spektrum(bett, t0, n)
        sm = L.spektrum(motiv, t0, n)
        zs = []
        for k in (1, 2, 3):
            eb = band(sb, sr, n, k * f0)
            em = band(sm, sr, n, k * f0)
            zs.append(10.0 * math.log10(max(em, 1e-30) / max(eb, 1e-30)))
        alle.append(zs)
        print("| MIDI %d (%.0f Hz), Takt %d Schritt %d | %.1f | %.1f | %.1f |" % (m, f0, b, s, zs[0], zs[1], zs[2]))
    print("| Mittel | %.1f | %.1f | %.1f |" % tuple(sum(z[i] for z in alle) / len(alle) for i in range(3)))


if __name__ == "__main__":
    main()
