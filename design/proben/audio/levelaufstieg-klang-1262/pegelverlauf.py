"""Pegel je 100 ms (dBFS, Effektivwert) einer oder mehrerer WAV-Dateien: fuer die README (Verlauf, Einsaetze, Enden)."""
import math, struct, sys, wave
for p in sys.argv[1:]:
    with wave.open(p, "rb") as w:
        n = w.getnframes(); sr = w.getframerate()
        d = struct.unpack("<%dh" % n, w.readframes(n))
    f = sr // 10
    z = []
    for i in range(0, n - f + 1, f):
        r = math.sqrt(sum(v * v for v in d[i:i + f]) / f) / 32768
        z.append(round(20 * math.log10(r + 1e-9)))
    print(p, z)
