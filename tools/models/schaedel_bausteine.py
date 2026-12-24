"""Bausteine fuer einen Totenschaedel mit beweglichem Unterkiefer (Issue #1377).

Aufbau wie am echten Schaedel, auf PS1-Teile vereinfacht:
  hirnschaedel  - Schaedelkapsel mit Brauenwulst, eingezogenen Augenhoehlen und Schlaefen
  oberkiefer    - eigener Koerper von der Nasenwurzel bis zur Zahnkante, als Bogen (vorn rund, hinten breiter)
  jochbogen     - Spange vom Wangenbein bis vor das Ohr; unter ihr verschwindet der Unterkieferast
  unterkiefer   - ein durchgehendes Band als Hufeisen: Gelenk, breiter Ast, Kieferwinkel, Koerper, Kinn und zurueck.
                  Innen offen. Sitzt ein paar Millimeter hinter der oberen Zahnreihe (Ueberbiss), deshalb kein Spalt.
  hals          - Wirbel auf einem durchgehenden duennen Kern bis an die Schaedelbasis

Alle Punkte liegen relativ zur Kopfmitte (Meter, x seitlich, y oben, z vorn, y = 0 auf Hoehe der Augen). T setzt sie in
die Welt (Kopfhaltung). Geoeffnet wird der Mund nur durch eine Drehung um GELENK, nie durch Verschieben.
"""

import math

import bmesh
import numpy as np
from mathutils import Matrix
from psx import G, V, tube

GELENK = (0.0, -0.022, -0.004)     # Achse durch beide Kiefergelenke, dicht vor dem Ohr
# Winkel der Ecken am Hirnschaedel (0 = hinten, 180 = vorn): vorn dichter, damit das Gesicht mehr Texel bekommt
WINKEL = (0, 45, 85, 115, 140, 163, 180, 197, 220, 245, 275, 315)


def oeffnung(grad):
    """Dreht einen Punkt des Unterkiefers um die Gelenkachse; grad > 0 oeffnet (Kinn nach unten und hinten)."""
    M = Matrix.Rotation(math.radians(grad), 3, "X")
    g = V(*GELENK)
    return lambda q: g + M @ (V(*q) - g)


def dehne_u(p, faces, rect, von, nach):
    """Verteilt die Texel eines Rohrs neu: u-Anteile von -> nach (stueckweise linear), damit die Vorderseite mehr bekommt."""
    u0, _, u1, _ = p.rects[rect]
    for f in faces:
        for loop in f.loops:
            q = loop[p.uv].uv
            q.x = u0 + (u1 - u0) * float(np.interp((q.x - u0) / (u1 - u0), von, nach))


def hirnschaedel(p, T, rect="skull"):
    rows = [  # y vorn, y hinten, halbe Breite, vorn, hinten
        (-0.046, -0.050, 0.036, 0.056, 0.055), (-0.026, -0.030, 0.057, 0.064, 0.086), (0.000, -0.002, 0.063, 0.070, 0.099),
        (0.024, 0.024, 0.066, 0.080, 0.104), (0.056, 0.056, 0.071, 0.074, 0.102), (0.087, 0.087, 0.061, 0.053, 0.084),
        (0.106, 0.106, 0.036, 0.024, 0.050)]
    rings = []
    for i, (yv, yh, w, vorn, hinten) in enumerate(rows):
        ring = []
        for k, grad in enumerate(WINKEL):
            th = math.radians(grad)
            tiefe = -math.cos(th)
            fx = fz = 1.0
            if i == 2 and k in (4, 5, 7, 8):
                fz = 0.80                                   # Augenhoehlen liegen unter dem Brauenwulst
            if i in (2, 3) and k in (3, 9):
                fx = 0.93                                   # Schlaefen eingezogen
            f = (tiefe + 1) / 2
            ring.append(T(V(w * math.sin(th) * fx, yh + (yv - yh) * f, tiefe * (vorn if tiefe > 0 else hinten) * fz)))
        rings.append(ring)
    dehne_u(p, p.loft(rings, rect), rect, (0, 3 / 12, 4 / 12, 5 / 12, 7 / 12, 8 / 12, 9 / 12, 1),
            (0, 0.16, 0.29, 0.42, 0.58, 0.71, 0.84, 1))


def oberkiefer(p, T, rect, rachen):
    """Ringe von unten (Zahnkante) nach oben (Nasenwurzel). Ecke 0 hinten = Naht. Zahnkante an den Ecken tiefer (kein Grinsen).
    rachen: dunkles Feld fuer Gaumen und Rueckseite, sonst ziehen sich die Zahnstriche ueber den Gaumen."""
    def ring(y, w, vorn, hinten, ecke=0.0):
        halb = [(0.0, hinten), (0.80, hinten), (1.0, (vorn + hinten) * 0.50), (0.66, vorn - 0.012)]
        pts = halb + [(0.0, vorn)] + [(-a, b) for a, b in reversed(halb[1:])]
        return [T(V(a * w, y - ecke * abs(a), b)) for a, b in pts]
    faces = p.loft([ring(-0.070, 0.034, 0.077, 0.014, 0.005), ring(-0.050, 0.036, 0.081, 0.010),
                    ring(-0.028, 0.032, 0.076, 0.010),
                    ring(-0.004, 0.012, 0.073, 0.020)], rect)
    x0, y0, x1, y1 = p.rects[rachen]
    for k, f in enumerate(faces):
        reihe, ecke = divmod(k, 8)
        if (reihe < 3 and ecke in (0, 7)) or 24 <= k < 32:       # Rueckwand; Kappe unten = Gaumen
            for loop in f.loops:
                loop[p.uv].uv = ((x0 + x1) / 2, (y0 + y1) / 2)
    faces = [f for k, f in enumerate(faces) if not ((k < 24 and k % 8 in (0, 7)) or 24 <= k < 32)]
    dehne_u(p, faces, rect, (0, 2 / 8, 3 / 8, 5 / 8, 6 / 8, 1), (0, 0.07, 0.30, 0.70, 0.93, 1))


def jochbogen(p, T, rect="bone"):
    for s in (1, -1):
        c = [T(V(s * x, y, z)) for x, y, z in ((0.012, -0.034, 0.050), (0.044, -0.030, 0.049), (0.0630, -0.024, 0.026),
                                               (0.0635, -0.019, 0.000), (0.055, -0.016, -0.018))]
        p.loft(tube(c, [(0.009, 0.013, 0.013), (0.009, 0.012, 0.012), (0.005, 0.007, 0.008), (0.005, 0.007, 0.007),
                        (0.005, 0.006, 0.006)], 4, ref_up=V(0, 1, 0)), rect)


# Unterkiefer, rechte Haelfte vom Gelenk zur Kinnmitte: (untere/hintere Kante, obere/vordere Kante)
KIEFER = [((0.060, -0.018, -0.014), (0.060, -0.020, 0.006)),        # Gelenkkopf, steckt unter dem Jochbogen am Schaedel
          ((0.058, -0.052, -0.018), (0.056, -0.046, 0.014)),        # Ast: breite Platte
          ((0.053, -0.090, -0.008), (0.047, -0.074, 0.020)),        # Kieferwinkel
          ((0.038, -0.106, 0.034), (0.031, -0.076, 0.040)),         # Koerper mit Backenzaehnen
          ((0.021, -0.118, 0.065), (0.018, -0.070, 0.062)),         # Kinnhoecker
          ((0.0, -0.116, 0.074), (0.0, -0.068, 0.072))]             # Kinnmitte, 5 mm hinter der oberen Zahnreihe


def unterkiefer(p, T, grad, rect_rechts, rect_links, dicke=0.011, schief=0.0):
    """Hufeisen aus einem Band. UV: u vom Gelenk zum Kinn, v aussen 0..0.7 (unten -> Zahnkante), Oberkante und Innenseite
    darueber; je Koerperhaelfte ein eigenes Rechteck. schief: das Kinn rutscht um so viele Meter zur Seite."""
    dreh = oeffnung(grad)
    n = len(KIEFER)
    ringe = []
    for i in range(2 * n - 1):
        j, s = (i, 1) if i < n else (2 * n - 2 - i, -1)
        u, o = KIEFER[j]
        # nach innen: Ast zur Mitte, am Kinn nach hinten
        t = j / (n - 1)
        innen = V(-s * math.cos(t * t * math.pi / 2), 0, -math.sin(t * t * math.pi / 2)) * dicke
        a, b = V(s * u[0] + schief * t, u[1], u[2]), V(s * o[0] + schief * t, o[1], o[2])
        ringe.append([T(dreh(q)) for q in (a, b, b + innen * 0.8, a + innen)])
    laenge = [0.0]
    for (a, b), (c, d) in zip(KIEFER, KIEFER[1:]):
        laenge.append(laenge[-1] + ((V(*a) + V(*b)) / 2 - (V(*c) + V(*d)) / 2).length)
    us = [x / laenge[-1] for x in laenge]
    vs = (0.0, 0.70, 0.78, 1.0)
    verts = [[p.bm.verts.new(G(q - p.pivot)) for q in ring] for ring in ringe]
    faces = []
    for i in range(2 * n - 2):
        rechts = i < n - 1
        j0, j1 = (i, i + 1) if rechts else (2 * n - 2 - i, 2 * n - 3 - i)
        x0, y0, x1, y1 = p.rects[rect_rechts if rechts else rect_links]
        for k in range(4):
            k2 = (k + 1) % 4
            va, vb = vs[k], (vs[k2] if k2 else 1.0)
            if k == 3:
                va, vb = 0.0, 0.0                            # Unterkante: dunkelste Zeile
            uv = lambda u, v: (x0 + (x1 - x0) * u, y0 + (y1 - y0) * v)       # noqa: E731
            faces.append(p._face((verts[i][k], verts[i + 1][k], verts[i + 1][k2], verts[i][k2]),
                                 (uv(us[j0], va), uv(us[j1], va), uv(us[j1], vb), uv(us[j0], vb))))
    for ring, rect in ((verts[0], rect_rechts), (verts[-1], rect_links)):
        x0, y0, x1, y1 = p.rects[rect]
        faces.append(p._face(ring, [(x0, y0 + (y1 - y0) * v) for v in vs]))
    bmesh.ops.recalc_face_normals(p.bm, faces=faces)


def wirbelkette(p, punkte, wirbel, kern, rect="bone_dark", hoehe=0.40, sides=5, dorn=0.0):
    """Wirbelkoerper zwischen den Punkten einer Linie, verbunden durch einen duennen Kern (Bandscheiben): nichts schwebt.
    hoehe: Anteil des Abstands, den ein Wirbel nach oben und unten einnimmt; dorn: Laenge der Dornfortsaetze."""
    c = [V(*q) for q in punkte]
    p.loft(tube(c, [(kern, kern, kern)] * len(c), 4, ref_up=V(0, 0, 1)), rect)
    for i in range(len(c) - 1):
        m, d = (c[i] + c[i + 1]) / 2, (c[i + 1] - c[i])
        ende = d * hoehe * 0.72                              # die Kappen von loft ragen noch etwas hinaus
        p.loft(tube([m - ende, m + ende], [(wirbel, wirbel * 0.85, wirbel * 0.85)] * 2, sides, ref_up=V(0, 0, 1)), rect)
        if dorn:
            p.spike(m + V(0, 0, -wirbel * 0.6), m + V(0, -dorn * 0.45, -wirbel * 0.6 - dorn), 0.009, rect)
