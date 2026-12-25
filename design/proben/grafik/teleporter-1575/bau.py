"""Gemeinsames der beiden Teleporter-Entwuerfe (Issue #1575): geschlossene Koerper aus Ringen, Steinmaler, gebackenes Licht einer Flamme.

Koordinaten wie im Spiel: x seitlich, y oben, z zur Schauseite, Meter. Gemalt und schattiert wird mit tools/models/prop_bausteine.py,
die Farben kommen aus assets/palette/hauptpalette.json.
"""
import math
import os
import sys

import numpy as np

HIER = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HIER, "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "tools", "models"))
sys.dont_write_bytecode = True
import prop_bausteine as PB  # noqa: E402
import textur_bausteine as TB  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402
from prop_bausteine import Netz, flach  # noqa: E402,F401

PALETTE = PB.palette_laden(os.path.join(ROOT, "assets", "palette", "hauptpalette.json"))
PALETTE["Tiefe"] = PALETTE["Stein"]                      # leere Texel des Atlas: Nebelfarbe
PX = 1 / 64.0
DUNKEL = flach("Stein", 2)
LEUCHTET = ("licht", "glas")                             # Tags, die von selbst leuchten: ohne Schattierung


def loft(netz, ringe, tag, feld, daten=0, unten=DUNKEL, oben=DUNKEL, je_seite=True, versatz=0, oben_tag=None):
    """Geschlossener Koerper aus Ringen gleicher Eckenzahl. Feld je Seite: u quer (Mitte 0), v entlang (Bogenlaenge).
    unten/oben: Feld der Kappen, flach(...) oder ein Name (dann Draufsicht als Feld)."""
    k = netz.neu()
    n = len(ringe[0])
    ringe = [[Vector(p) for p in r] for r in ringe]
    mitten = [sum(r, Vector((0, 0, 0))) / n for r in ringe]
    s = [0.0]
    for i in range(1, len(ringe)):
        s.append(s[-1] + max((ringe[i][0] - ringe[i - 1][0]).length, (mitten[i] - mitten[i - 1]).length, 0.004))
    for i in range(len(ringe) - 1):
        a, b = ringe[i], ringe[i + 1]
        for q in range(n):
            q2 = (q + 1) % n
            wa, wb = (a[q2] - a[q]).length / 2, (b[q2] - b[q]).length / 2
            name = "%s%d" % (feld, (q + versatz) % n) if je_seite else feld
            pts, uv = [a[q], a[q2], b[q2], b[q]], [(-wa, s[i]), (wa, s[i]), (wb, s[i + 1]), (-wb, s[i + 1])]
            if wb < 1e-6:
                pts, uv = pts[:3], [uv[0], uv[1], (0, s[i + 1])]
            elif wa < 1e-6:
                pts, uv = [a[q], b[q2], b[q]], [(0, s[i]), uv[2], uv[3]]
            netz.flaeche(k, pts, tag, name, uv, daten)
    for r, f, tg in ((ringe[0], unten, tag), (ringe[-1], oben, oben_tag or tag)):
        if (r[1] - r[0]).length < 1e-6:
            continue
        netz.flaeche(k, r, tg, f, None if isinstance(f, tuple) else [(p.x, p.z) for p in r], daten)
    return k


def viereck(mitte, quer, hoch, b, h):
    """Ring aus vier Ecken: halbe Breite b entlang quer, halbe Hoehe h entlang hoch."""
    m, q, o = Vector(mitte), Vector(quer), Vector(hoch)
    return [m - q * b - o * h, m + q * b - o * h, m + q * b + o * h, m - q * b + o * h]


def vieleck(r, y, n, dreh=0.0, mitte=(0, 0)):
    return [Vector((mitte[0] + r * math.sin(math.radians(dreh) + 2 * math.pi * k / n), y,
                    mitte[1] + r * math.cos(math.radians(dreh) + 2 * math.pi * k / n))) for k in range(n)]


def richtung(grad):
    """(nach aussen, quer) auf dem Boden; 0 = Schauseite (+z), 90 = +x."""
    a = math.radians(grad)
    return Vector((math.sin(a), 0, math.cos(a))), Vector((math.cos(a), 0, -math.sin(a)))


# ================================================================================================================= Maler
def flecken(t, freq=5.0, seed=0, raster=2):
    """Grobe Flecken -1..1, auf 2x2 Texel gerundet (keine feine Koernung)."""
    g = PX * raster
    P = np.stack([np.floor(t.u / g) * g, np.floor(t.v / g) * g, t.daten * 3.7 + 0.31 * np.round(t.nx * 3 + 7 * t.nz)], 1)
    return TB.rauschen3(P + 7.3, freq, seed)


def kanten_uv(t, breite=PX):
    """Abstand zum Rand der Flaeche quer (u) als Maske: True im aeussersten Texel."""
    return (t.u - t.u0 < breite) | (t.u1 - t.u < breite)


def alter(t, seed=0, staerke=1.0):
    """Verwitterung in Stufen: Rinnspuren von oben, Schmutz zum Boden hin, einzelne grosse Flecken."""
    g = PX * 2
    P = np.stack([np.floor(t.u / g) * g * 14.0, t.v * 1.1, t.daten * 3.7 + 0.31 * np.round(t.nx * 3 + 7 * t.nz)], 1)
    rinnen = np.clip(TB.rauschen3(P + 3.3, 1.0, seed + 21) - 0.12, 0, 1)
    grob = np.clip(flecken(t, 3.0, seed + 11) - 0.25, 0, 1)
    return -staerke * (3.2 * rinnen + 2.6 * grob + 2.0 * TB.verlauf(t.y, 0.55, 0.05))


def steinmaler(basis, schicht=0.0, versatz=0.0, kante=1.6, fleck=1.1, seed=0, fuge=3.6, kehle=None, alt=1.0):
    """Behauener Stein: grobe Flecken, helle Kanten, Lagerfugen alle `schicht` Meter (dunkle Fuge, helle Kante darunter).
    kehle: Abstand von der Mitte, in dem laengs eine dunkle Hohlkehle laeuft (Rundstab in der Mitte)."""
    def maler(t):
        s = basis + fleck * flecken(t, 6.0, seed) + 0.5 * flecken(t, 2.2, seed + 3) + alter(t, seed, alt)
        if kehle:
            s[np.abs(np.abs(t.u) - kehle) < PX * .75] -= 3.2
            s[np.abs(t.u) < kehle - PX] += 0.9
        rand = kanten_uv(t)
        bruch = flecken(t, 7.0, seed + 9)[rand]
        s[rand] += np.where(bruch > -0.45, kante, -2.2)                                     # Lichtkante, stellenweise abgeplatzt
        if schicht:
            w = np.mod(t.v + versatz, schicht)
            nr = np.floor((t.v + versatz) / schicht)
            s += 0.8 * np.sin(nr * 2.4 + seed)
            s[(w >= schicht - 2 * PX) & (w < schicht - PX)] += 1.0
            s[w >= schicht - PX] -= fuge
        t.setzen(None, "Stein", s)
    return maler


# ================================================================================================================= Licht
def schein(netz, quellen, P, N, weite=0.55):
    """Zusaetzliche Stufen durch die Flammen quellen [(Ort, Staerke)]: weich abfallend, mit Schatten der Bauteile."""
    baum = PB._baum(Netz_ohne(netz, LEUCHTET), False)[0]
    aus = np.zeros(len(P))
    jit = [Vector(v) for v in ((0, 0, 0), (.05, 0, 0), (-.05, 0, 0), (0, 0, .05), (0, 0, -.05))]
    for ort, staerke in quellen:
        L = np.array(tuple(ort)) - P
        d = np.linalg.norm(L, axis=1)
        nl = np.clip((L * N).sum(1) / np.maximum(d, 1e-6) * 0.85 + 0.15, 0, 1)
        w = staerke * nl / (1 + (d / weite) ** 2)
        for i in np.nonzero(w > 0.25)[0]:
            o = Vector(P[i]) + Vector(N[i]) * 0.006
            frei = 0
            for j in jit:
                r = Vector(ort) + j - o
                frei += baum.ray_cast(o, r.normalized(), r.length)[0] is None
            aus[i] += w[i] * frei / len(jit)
    return aus


class Netz_ohne:
    """Sicht auf ein Netz ohne die leuchtenden Teile (eine Flamme wirft keinen Schatten)."""

    def __init__(self, netz, tags):
        self.flaechen = [f for f in netz.flaechen if f["tag"] not in tags]


def mit_schein(maler, netz, quellen, weite=0.55, hoechstens=3.6):
    """Alle Maler der nicht leuchtenden Tags um das gebackene Licht der Flammen ergaenzen."""
    if not quellen:
        return maler

    def huelle(m):
        def f(t):
            m(t)
            t.stufe = t.stufe + np.minimum(hoechstens, schein(netz, quellen, np.stack([t.x, t.y, t.z], 1),
                                                              np.stack([t.nx, t.ny, t.nz], 1), weite))
        return f
    return {k: (m if k in LEUCHTET else huelle(m)) for k, m in maler.items()}


def flammenmaler():
    """Kalte Flamme, Reihe Stoff: Kern fast weiss, Spitze und Docht blauer. v laeuft vom Docht (0) zur Spitze."""
    def maler(t):
        q = (t.v - t.v0.min()) / max(1e-6, t.v1.max() - t.v0.min())
        breite = np.maximum(t.u1.max(), 1e-6)
        zunge = 0.60 - 0.30 * np.abs(t.u) / breite                                          # heller Kern mit einer Spitze je Seite
        s = np.where(q < zunge, 7.0, np.where(q < zunge + 0.20, 6.0, 5.0))
        s = np.where(q < 0.10, 5.0, s)                                                      # am Docht kuehler
        t.setzen(None, "Stoff", s)
    return maler
