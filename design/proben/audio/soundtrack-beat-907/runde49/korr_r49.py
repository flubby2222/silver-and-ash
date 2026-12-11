"""Runde 49: Korrelationen (unveraenderte Formeln aus pruefen_r45; dort laeuft beim Import die Pruefung, darum hier eine Kopie)."""
import math


def korr(a, b):
    n = min(len(a), len(b))
    ma, mb = sum(a[:n]) / n, sum(b[:n]) / n
    sab = saa = sbb = 0.0
    for x, y in zip(a, b):
        x -= ma
        y -= mb
        sab += x * y
        saa += x * x
        sbb += y * y
    return sab / math.sqrt(saa * sbb) if saa > 0 and sbb > 0 else 0.0


def kreuz(x, y, lag=880):
    """Maximum der normierten Kreuzkorrelation |r| bei Versaetzen +-lag Samples (Einzelklaenge, kurz)."""
    n = min(len(x), len(y), 14000)
    x, y = x[:n], y[:n]
    best = 0.0
    ex = math.sqrt(sum(v * v for v in x))
    ey = math.sqrt(sum(v * v for v in y))
    for d in range(-lag, lag + 1, 4):
        if d >= 0:
            s = sum(a * b for a, b in zip(x[d:], y))
        else:
            s = sum(a * b for a, b in zip(x, y[-d:]))
        best = max(best, abs(s) / (ex * ey))
    return best
