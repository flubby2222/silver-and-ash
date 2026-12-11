"""Messhelfer Runde 38: Spektralschwerpunkt (reine Python-FFT, jeder 4. Rahmen), Leistung, Hall-Anteil."""
import cmath
import math


def _fft(a):
    n = len(a)
    if n == 1:
        return a
    e, o = _fft(a[0::2]), _fft(a[1::2])
    t = [cmath.exp(-2j * math.pi * k / n) * o[k] for k in range(n // 2)]
    return [e[k] + t[k] for k in range(n // 2)] + [e[k] - t[k] for k in range(n // 2)]


def schwerpunkt(x, sr=44100, nf=2048, schritt=4, lo=100.0, hi=16000.0, mit_anteil=False):
    """Leistungsgewichteter Mittelwert der Frequenz (Hz) ueber das Langzeitspektrum, nur Rahmen mit Energie."""
    w = [0.5 - 0.5 * math.cos(2 * math.pi * i / nf) for i in range(nf)]
    acc = [0.0] * (nf // 2)
    for r in range(0, (len(x) - nf) // nf, schritt):
        seg = x[r * nf:(r + 1) * nf]
        if sum(v * v for v in seg) < 1e-9:
            continue
        sp = _fft([v * ww for v, ww in zip(seg, w)])
        for k in range(nf // 2):
            acc[k] += abs(sp[k]) ** 2
    num = den = 0.0
    for k in range(nf // 2):
        f = k * sr / nf
        if lo <= f <= hi:
            num += f * acc[k]
            den += acc[k]
    if mit_anteil:
        hf = sum(acc[k] for k in range(nf // 2) if 1000.0 <= k * sr / nf <= hi)
        return num / den, hf / den
    return num / den


def leistung(x):
    return sum(v * v for v in x) / max(1, len(x))
