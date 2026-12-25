"""Aermel der Ich-Sicht (Manschette und Unterarm) mit den Massen aus tools/models/arm.py (Fassung k), gerade am Handgelenk."""
import math

import numpy as np

S = 1.8
MANSCHETTE = ((0.0, 0.040), (0.013, 0.031), (0.037, 0.029), (0.082, 0.031))      # Abstand vom Mund, Radius (ohne Massstab)
UNTERARM = ((-0.018, 0.027), (0.0, 0.030), (0.30, 0.040), (0.72, 0.052))
MUND_VOR = 0.016                                                                # so weit liegt der Mund vor dem Handgelenk (Dateimass)
DUNKEL_V = 0.007
U0, U1, V1 = 0.5, 1.0, 48 / 128


def _rohr(mitten, radien, achse, zacken=0, seiten=12):
    u = np.cross(achse, (0, 1.0, 0)); u /= np.linalg.norm(u); w = np.cross(achse, u)
    V = [c + r * (0.8 if i < zacken and k % 2 else 1.0) * (math.cos(2 * math.pi * k / seiten) * u + math.sin(2 * math.pi * k / seiten) * w)
         for i, (c, r) in enumerate(zip(mitten, radien)) for k in range(seiten)]
    n, F = len(mitten), []
    for i in range(n - 1):
        for k in range(seiten):
            j = (k + 1) % seiten
            F.append((i * seiten + k, i * seiten + j, (i + 1) * seiten + j, (i + 1) * seiten + k))
    F.append(tuple(range(seiten))[::-1]); F.append(tuple((n - 1) * seiten + k for k in range(seiten)))
    return np.array(V), F


def drehpunkt(gelenk, arm):
    return np.asarray(gelenk) + np.asarray(arm) * (MUND_VOR - MANSCHETTE[-1][0] * S)


def teile(gelenk, arm):
    """[(Name, Ecken, Flaechen, uv je Flaeche und Ecke)] im Dateiraum; arm: Richtung Ellbogen -> Hand."""
    a = np.asarray(arm, float)
    mund, dreh, aus = np.asarray(gelenk) + a * MUND_VOR, drehpunkt(gelenk, arm), []
    for name, reihen, start, zacken, v in (("arm_cuff", MANSCHETTE, mund, 3, (1.0, 0.5)), ("arm_forearm", UNTERARM, dreh, 0, (0.5, 0.02))):
        V, F = _rohr([start - a * s * S for s, _ in reihen], [r * S for _, r in reihen], -a, zacken)
        n, uv = len(reihen), []
        for f in F:
            if len(f) > 4:
                uv.append([((U0 + U1) / 2, DUNKEL_V * V1)] * len(f)); continue
            ks = [i % 12 for i in f]
            if max(ks) - min(ks) > 6: ks = [12 if k == 0 else k for k in ks]
            uv.append([(U0 + (U1 - U0) * k / 12, V1 * (v[0] + (v[1] - v[0]) * (i // 12) / (n - 1))) for i, k in zip(f, ks)])
        aus.append((name, V, F, uv))
    return aus
