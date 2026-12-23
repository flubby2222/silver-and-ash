"""Messungen fuer die Proben: Durchstoesse (Kante gegen Dreieck), Naht am Fluegelgelenk, Loecher im Umriss.

Reine numpy-Rechnung auf den posierten Netzen (rig.Modell.welt), damit jeder Tick gemessen werden kann.
"""
import numpy as np


def kanten(tri):
    e = np.concatenate([tri[:, [0, 1]], tri[:, [1, 2]], tri[:, [2, 0]]])
    return np.unique(np.sort(e, axis=1), axis=0)


def netz(m, rahmen, namen):
    """Ecken (Welt), Dreiecke und Kanten mehrerer Teile als ein Netz."""
    ecken, tris, ab = [], [], 0
    for n in namen:
        v = m.welt(rahmen, n)
        ecken.append(v)
        tris.append(m.tri[n] + ab)
        ab += len(v)
    ecken, tris = np.concatenate(ecken), np.concatenate(tris)
    return ecken, tris, kanten(tris)


def schnitte(a, b, rand=0.02):
    """Welche Kanten von a stechen durch Dreiecke von b? Bool je Kante von a.

    rand: Anteil an den Kantenenden, der nicht zaehlt (Beruehrung an gemeinsamen Punkten).
    """
    va, _, ka = a
    vb, tb, _ = b
    p0 = va[ka[:, 0]][:, None, :]
    d = va[ka[:, 1]][:, None, :] - p0
    v0 = vb[tb[:, 0]][None]
    e1 = vb[tb[:, 1]][None] - v0
    e2 = vb[tb[:, 2]][None] - v0
    h = np.cross(d, e2)
    det = np.sum(e1 * h, axis=2)
    ok = np.abs(det) > 1e-12
    inv = 1.0 / np.where(ok, det, 1.0)
    s = p0 - v0
    u = np.sum(s * h, axis=2) * inv
    q = np.cross(s, e1)
    v = np.sum(d * q, axis=2) * inv
    t = np.sum(e2 * q, axis=2) * inv
    treffer = ok & (u > 1e-4) & (v > 1e-4) & (u + v < 1 - 1e-4) & (t > rand) & (t < 1 - rand)
    return treffer.any(axis=1)


def nahtpaare(m, innen, aussen, grenze=0.006):
    """Ecken von innen und aussen, die in Ruhe am selben Ort liegen (die Naht der Haut)."""
    a = m.ecken[innen] + m.piv[innen]
    b = m.ecken[aussen] + m.piv[aussen]
    d = np.linalg.norm(a[:, None] - b[None], axis=2)
    return np.array([(i, int(d[i].argmin())) for i in range(len(a)) if d[i].min() < grenze])


def naht(m, rahmen, innen, aussen, paare):
    """Groesster Abstand (m), um den die Naht in dieser Haltung aufklafft."""
    a = m.welt(rahmen, innen)[paare[:, 0]]
    b = m.welt(rahmen, aussen)[paare[:, 1]]
    return float(np.linalg.norm(a - b, axis=1).max())


def loecher(maske):
    """Pixel Hintergrund, die ganz von der Figur eingeschlossen sind."""
    ys, xs = np.nonzero(maske)
    if len(xs) == 0:
        return 0
    m = np.pad(maske[ys.min():ys.max() + 1, xs.min():xs.max() + 1], 1)
    aussen = np.zeros_like(m)
    aussen[0, :] = aussen[-1, :] = aussen[:, 0] = aussen[:, -1] = True
    while True:
        n = aussen.copy()
        n[1:, :] |= aussen[:-1, :]
        n[:-1, :] |= aussen[1:, :]
        n[:, 1:] |= aussen[:, :-1]
        n[:, :-1] |= aussen[:, 1:]
        n &= ~m
        if (n == aussen).all():
            return int((~m & ~aussen).sum())
        aussen = n
