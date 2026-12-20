"""Bausteine fuer Schleim- und Klumpenkoerper (Slime #1263): Blob aus Ringen, Ellipsoid, Knochenrohr, Malhelfer.

Alle Koerper sind Ringstapel fuer Part.loft (psx.py): u = rundherum (u = 0,5 ist VORNE, +z; Naht hinten), v = von unten
nach oben. Der Winkel a ist der Azimut von vorn (0 = vorn, + = zur +x-Seite), phi die Hoehe (0 = Boden, ~1,4 = oben).
Maler bekommen (U, V) je Texel und rechnen mit denselben a, phi, damit Gesicht und Schatten auf der Form sitzen.
Kein Code laeuft beim Import.
"""

import math

import numpy as np

from psx import V, frames, vnoise


def wrap(d):
    return (d + np.pi) % (2 * np.pi) - np.pi


# --- Geometrie ------------------------------------------------------------------------------------------------------

def blob_ringe(n, phis, form, dellen=()):
    """Ringe fuer einen Klumpen. form(a, phi, i) -> (Radius, Hoehe). dellen: (a0, phi0, wa, wphi, tiefe); positive Tiefe
    drueckt den Radius ein (Mulde), negative woelbt aus (Beule)."""
    rings = []
    for i, ph in enumerate(phis):
        ring = []
        for k in range(n):
            a = 2 * math.pi * k / n - math.pi
            r, y = form(a, ph, i)
            for a0, p0, wa, wp, t in dellen:
                da = float(wrap(a - a0)) * max(math.cos(ph), 0.35)
                r *= 1 - t * math.exp(-(da / wa) ** 2 - ((ph - p0) / wp) ** 2)
            ring.append(V(r * math.sin(a), y, r * math.cos(a)))
        rings.append(ring)
    return rings


def ellipsoid_ringe(mitte, radien, yaw=0.0, n=10, m=8, phi_max=1.3):
    """Ellipsoid (z. B. Schaedel) mit Mitte, Halbachsen (x, y, z) und Drehung um die Senkrechte; vorn = +z vor der Drehung."""
    cy, sy = math.cos(yaw), math.sin(yaw)
    rings = []
    for i in range(m):
        ph = -phi_max + 2 * phi_max * i / (m - 1)
        ring = []
        for k in range(n):
            a = 2 * math.pi * k / n - math.pi
            x, y, z = radien[0] * math.cos(ph) * math.sin(a), radien[1] * math.sin(ph), radien[2] * math.cos(ph) * math.cos(a)
            ring.append(V(mitte[0] + x * cy + z * sy, mitte[1] + y, mitte[2] - x * sy + z * cy))
        rings.append(ring)
    return rings


def rohr(punkte, radien, seiten=6, breite=None):
    """Ringe um einen Pfad (Knochen, Zunge). radien je Punkt; breite (optional) streckt den Ring seitlich (flache Zunge)."""
    centres = [V(*p) for p in punkte]
    axis0 = (centres[-1] - centres[0]).normalized()
    ref = V(0, 0, 1) if abs(axis0.y) > 0.9 else V(0, 1, 0)
    rings = []
    for (axis, side, up), c, r in zip(frames(centres, ref), centres, radien):
        w, h = (r, r) if breite is None else (r * breite, r)
        rings.append([c + side * (w * math.cos(2 * math.pi * k / seiten + 0.4)) + up * (h * math.sin(2 * math.pi * k / seiten + 0.4))
                      for k in range(seiten)])
    return rings


def knochen_radien(laenge_punkte, schaft, kopf):
    """Radien eines Knochens: Gelenkknopf, Schaft, Gelenkknopf."""
    n = laenge_punkte
    return [kopf if i in (0, n - 1) else (kopf * 0.8 if i in (1, n - 2) else schaft) for i in range(n)]


# --- Malen ----------------------------------------------------------------------------------------------------------

def felder(U, V_, phis):
    """Azimut a (0 = vorn) und Hoehenwinkel phi je Texel; phis = Ringwinkel der Form von unten nach oben."""
    return (U - 0.5) * 2 * np.pi, np.interp(V_, np.linspace(0, 1, len(phis)), phis)


def abstand(a, ph, a0, p0, wa, wp):
    """Elliptisch normierter Abstand zu einem Merkmal bei (a0, p0); < 1 liegt innen."""
    return np.sqrt((wrap(a - a0) * np.cos(ph) / wa) ** 2 + ((ph - p0) / wp) ** 2)


def abstand_schief(a, ph, a0, p0, wa, wp, w):
    """Wie abstand, die Ellipse um den Winkel w (im Bogenmass, + = nach rechts steigend) gekippt: Schlitzaugen, Brauen."""
    x, y = wrap(a - a0) * np.cos(ph), ph - p0
    xr, yr = x * np.cos(w) + y * np.sin(w), -x * np.sin(w) + y * np.cos(w)
    return np.sqrt((xr / wa) ** 2 + (yr / wp) ** 2)


def stufen(s, reihe):
    """Helligkeit 0..1 -> Stufe der Reihe (harte Stufen, keine Mischfarben)."""
    r = np.asarray(reihe, float)
    return r[np.clip((s * len(r)).astype(int), 0, len(r) - 1)]


def dreieck(x):
    """Dreieckswelle 0..1 mit Periode 1."""
    return np.abs((x % 1.0) * 2 - 1)


def flecken(h, w, seed, zelle=5):
    """Grobes Wertrauschen 0..1 mit Zellen von mindestens `zelle` Texeln (keine feine Koernung)."""
    return vnoise(h, w, max(h // zelle, 1), max(w // zelle, 1), seed)


def atlas(rects_px, maler, size=128):
    """Atlas (Zeile 0 unten) aus Rechtecken und Malern (U, V -> RGB)."""
    arr = np.zeros((size, size, 3))
    for name, (x0, y0, x1, y1) in rects_px.items():
        ph, pw = y1 - y0, x1 - x0
        U, V_ = np.meshgrid((np.arange(pw) + 0.5) / pw, (np.arange(ph) + 0.5) / ph)
        arr[y0:y1, x0:x1] = maler[name](U, V_)
    return arr
