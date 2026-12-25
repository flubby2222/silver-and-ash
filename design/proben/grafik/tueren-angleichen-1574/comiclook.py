"""Misst, wie gezeichnet eine Tuer wirkt (#1574, Runde 3): <Python mit numpy> comiclook.py <Modellordner> [<Modellordner> ...]

Gemessen an den von vorn sichtbaren Texeln des geschlossenen Fluegels, ohne Licht (64 Bildpunkte je Meter = 1 je Texel):
  schwarz   Anteil fast schwarzer Texel (L* < 10: Stufe 0 von Altholz und Rusteisen)
  Umriss    Anteil der Nachbarpaare mit hartem Sprung (dE > 15)
  sanft     Anteil der Paare mit einem Zwischenton (0 < dE <= 8)
  glatt     Anteil der Texel, deren acht Nachbarn dieselbe Farbe haben"""
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bilder as B  # noqa: E402
import raumbild as R  # noqa: E402


def werte(ordner, t):
    s = R.Szene()
    B.tuer(s, t, B.NEU, ordner, mit_rahmen=False)
    s.modelle = [(p, uv, np.ones(3), b, v) for p, uv, h, b, v in s.modelle]
    q = B.ortho(s, 2.0, 5.2 if t == "boss" else 3.5, 64, (0, 2.6 if t == "boss" else 1.75, 0), bg=(255, 0, 255))
    da, lab = ~np.all(q == (255, 0, 255), 2), B.als_lab(q.astype(float))
    d = []
    for a, b in ((np.s_[1:], np.s_[:-1]), (np.s_[:, 1:], np.s_[:, :-1])):
        d.append(np.linalg.norm(lab[a] - lab[b], axis=-1)[da[a] & da[b]])
    d = np.concatenate(d)
    gleich = da.copy()
    for dy in (-1, 0, 1):
        for dx in (-1, 0, 1):
            gleich &= np.all(np.roll(q, (dy, dx), (0, 1)) == q, 2)
    return [100 * x for x in ((lab[da][:, 0] < 10).mean(), (d > 15).mean(), ((d > 0) & (d <= 8)).mean(), gleich.sum() / da.sum())]


if __name__ == "__main__":
    for t in B.NEU:
        for ordner in sys.argv[1:]:
            if os.path.exists(os.path.join(ordner, B.NEU[t][0] + ".glb")):
                print("%-9s %-14s schwarz %4.1f %%  Umriss %4.1f %%  sanft %4.1f %%  glatt %4.1f %%" % ((t, os.path.basename(ordner)) + tuple(werte(ordner, t))))
