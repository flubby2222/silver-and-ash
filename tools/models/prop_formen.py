"""Formen fuer Props ueber prop_bausteine.Netz (ab Props Paket 2, #1465): Quader per Grenzen, gezogene Profile,
Ring-Lofts mit Vertiefungen (Augenhoehlen), Knochen und Schaedel. Blender noetig (mathutils).

Koordinaten wie im Spiel: x seitlich, y oben, z vorn, Meter. Jeder Aufruf ergibt einen geschlossenen Koerper.
`lokal(netz, ab, m)` sagt dem Maler, dass er im Raum des Teils malen soll (so passt eine Bemalung auf jede Lage).
"""
import itertools
import math

from mathutils import Matrix, Vector

from prop_bausteine import flach, lage

_nummer = itertools.count()


def neu(feld):
    """Eindeutiger Feldname (jede Flaeche bekommt eigenen Platz im Atlas)."""
    return "%s#%d" % (feld, next(_nummer))


def lokal(netz, ab, m):
    """Alle Flaechen ab Index `ab` werden im Raum vor der Lage m bemalt (AO und Licht bleiben in der Welt)."""
    inv = m.inverted()
    for f in netz.flaechen[ab:]:
        f["mal"] = [inv @ p for p in f["pts"]]


def block(n, x0, x1, y0, y1, z0, z1, tag, feld, m=None, daten=0, verdeckt=(), ersatz=("Stein", 4)):
    """Quader per Grenzen; auf allen senkrechten Flaechen ist v = Hoehe (fuer Fugen und Lichtkanten)."""
    mm = lage((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2)
    if m is not None:
        mm = m @ mm
    n.quader((x1 - x0, y1 - y0, z1 - z0), mm, tag, neu(feld), maser="z", daten=daten, verdeckt=set(verdeckt),
             ersatz=ersatz)


def strang(n, profil, x0, x1, tag, feld, m=None, daten=0, endtag=None):
    """Profil [(z, y)] (konvex) von x0 nach x1 gezogen, Seiten und Enden mit Textur. x0/x1: Zahl oder Liste je
    Profilpunkt (ungleiche Werte ergeben eine Bruchkante)."""
    k = n.neu()
    m = m or Matrix.Identity(4)
    N = len(profil)
    X0 = [x0] * N if isinstance(x0, (int, float)) else list(x0)
    X1 = [x1] * N if isinstance(x1, (int, float)) else list(x1)
    A = [m @ Vector((X0[i], y, z)) for i, (z, y) in enumerate(profil)]
    B = [m @ Vector((X1[i], y, z)) for i, (z, y) in enumerate(profil)]
    f = neu(feld)
    s = 0.0
    for i in range(N):
        j = (i + 1) % N
        ds = math.hypot(profil[j][0] - profil[i][0], profil[j][1] - profil[i][1])
        uv = [(X0[i], s), (X0[j], s + ds), (X1[j], s + ds), (X1[i], s)]
        n.flaeche(k, [A[i], A[j], B[j], B[i]], tag, "%ss%d" % (f, i), uv, daten)
        s += ds
    n.flaeche(k, A, endtag or tag, f + "a", [(z, y) for z, y in profil], daten)
    n.flaeche(k, B[::-1], endtag or tag, f + "b", [(z, y) for z, y in profil][::-1], daten)


def loft(n, ringe, tag, feld, m=None, daten=0, unten=True, oben=True, spitze=None, vertieft=None, glatt=False,
         unten_flach=None, oben_flach=None):
    """Ringe gleicher Eckenzahl verbunden. spitze: Punkt ueber dem letzten Ring. vertieft: {(band, i): (massstab,
    tiefe, tag)} setzt die Flaeche nach innen (Augenhoehle, Nische). unten/oben: Deckel mit Textur, *_flach:
    stattdessen einfarbig (verdeckt)."""
    k = n.neu()
    m = m or Matrix.Identity(4)
    seg = len(ringe[0])
    P = [[m @ Vector(p) for p in r] for r in ringe]
    mitte = [sum((Vector(p) for p in r), Vector()) / seg for r in ringe]
    mid = ringe[len(ringe) // 2]
    U = [0.0]
    for i in range(seg):
        U.append(U[-1] + max((Vector(mid[(i + 1) % seg]) - Vector(mid[i])).length, 0.01))
    S = [0.0]
    for j in range(len(ringe) - 1):
        S.append(S[-1] + sum((Vector(ringe[j + 1][i]) - Vector(ringe[j][i])).length for i in range(seg)) / seg)
    f = neu(feld)
    alle = [Vector(p) for r in ringe for p in r]
    zentrum = m @ (sum(alle, Vector()) / len(alle))
    for j in range(len(ringe) - 1):
        for i in range(seg):
            i2 = (i + 1) % seg
            pts = [P[j][i], P[j][i2], P[j + 1][i2], P[j + 1][i]]
            uv = [(U[i], S[j]), (U[i + 1], S[j]), (U[i + 1], S[j + 1]), (U[i], S[j + 1])]
            if vertieft and (j, i) in vertieft:
                massstab, tiefe, vtag = vertieft[(j, i)]
                c = sum(pts, Vector()) / 4
                nrm = (pts[2] - pts[0]).cross(pts[3] - pts[1]).normalized()
                if nrm.dot(c - zentrum) < 0:
                    nrm = -nrm
                innen = [c + (p - c) * massstab - nrm * tiefe for p in pts]
                for a in range(4):
                    b = (a + 1) % 4
                    breit = (pts[b] - pts[a]).length
                    n.flaeche(k, [pts[a], pts[b], innen[b], innen[a]], vtag, "%sv%d_%d_%d" % (f, j, i, a),
                              [(0, 0), (breit, 0), (breit, tiefe), (0, tiefe)], daten)
                cuv = [(U[i] + (U[i + 1] - U[i]) * q, S[j] + (S[j + 1] - S[j]) * r)
                       for q, r in ((0, 0), (1, 0), (1, 1), (0, 1))]
                n.flaeche(k, innen, vtag, "%si%d_%d" % (f, j, i), cuv, daten)
            else:
                n.flaeche(k, pts, tag, f, uv, daten, glatt)
    if spitze is not None:
        sp = m @ Vector(spitze)
        h = (Vector(spitze) - mitte[-1]).length
        for i in range(seg):
            i2 = (i + 1) % seg
            n.flaeche(k, [P[-1][i], P[-1][i2], sp], tag, f, [(U[i], S[-1]), (U[i + 1], S[-1]),
                                                              ((U[i] + U[i + 1]) / 2, S[-1] + h)], daten, glatt)
    for r, an, fl, name in ((0, unten, unten_flach, "u"), (-1, oben and spitze is None, oben_flach, "o")):
        if not an and fl is None:
            continue
        uv = [(Vector(p).x, Vector(p).z) for p in ringe[r]]
        pts = P[r]
        if r == 0:
            pts, uv = pts[::-1], uv[::-1]
        n.flaeche(k, pts, tag, flach(*fl) if fl else f + name, uv, daten)


def oval(y, rx, zv, zh, seg, cx=0.0, cz=0.0, start=90.0, faktoren=None):
    """Ring um die y-Achse: Halbachsen rx, vorn zv, hinten zh. Ecke 0 liegt vorn (start=90)."""
    pts = []
    for i in range(seg):
        a = math.radians(start + 360.0 * i / seg)
        f = faktoren[i % len(faktoren)] if faktoren else 1.0
        s = math.sin(a)
        pts.append((cx + rx * f * math.cos(a), y, cz + (zv if s > 0 else zh) * f * s))
    return pts


def knochen(n, p0, p1, radius, tag, feld, seg=4, knopf=1.9, daten=0):
    """Roehrenknochen mit dicken Enden."""
    a, b = Vector(p0), Vector(p1)
    u = (b - a).normalized()
    e = min(0.06, (b - a).length * 0.22)
    n.rohr([a, a + u * e, b - u * e, b], [radius * knopf, radius, radius, radius * knopf * 0.9], seg, tag, neu(feld),
           daten=daten)


# Schaedel: je Ring (y, Stirnbein-Steg b, Hoehlenrand s, halbe Breite rx, vorn, hinten), Gesicht nach +z,
# Ursprung unter dem Kinn. Neun Ecken: Flaeche 0 und 7 sind die Augenhoehlen, Flaeche 8 der Steg dazwischen.
SCHAEDEL = [(0.030, 0.012, 0.032, 0.042, 0.066, 0.022), (0.070, 0.013, 0.053, 0.066, 0.076, 0.052),
            (0.114, 0.014, 0.058, 0.080, 0.083, 0.084), (0.162, 0.018, 0.048, 0.078, 0.064, 0.092),
            (0.192, 0.012, 0.030, 0.050, 0.038, 0.064)]


def schaedelring(y, b, s, rx, zv, zh):
    return [(b, y, zv), (s, y, zv * 0.88), (rx, y, 0.0), (rx * 0.74, y, -zh * 0.76), (0.0, y, -zh),
            (-rx * 0.74, y, -zh * 0.76), (-rx, y, 0.0), (-s, y, zv * 0.88), (-b, y, zv)]


def schaedel(n, m, tag="knochen", hoehle="hoehle", daten=0, massstab=1.0, kiefer=True):
    """Schaedel mit zwei eingelassenen Augenhoehlen und Unterkiefer, gemalt in seinem eigenen Raum (Ursprung unter
    dem Kinn, Gesicht +z). Etwa 120 Dreiecke."""
    ab = len(n.flaechen)
    mm = m @ Matrix.Scale(massstab, 4)
    augen = {(1, 0): (0.80, 0.020, hoehle), (1, 7): (0.80, 0.020, hoehle)}
    loft(n, [schaedelring(*r) for r in SCHAEDEL], tag, "schaedel", m=mm, daten=daten, spitze=(0.0, 0.205, -0.012),
         vertieft=augen)
    if kiefer:
        unterkiefer = [[(-0.028, 0.0, -0.004), (-0.026, 0.0, 0.064), (0.026, 0.0, 0.064), (0.028, 0.0, -0.004)],
                       [(-0.050, 0.033, -0.016), (-0.036, 0.033, 0.068), (0.036, 0.033, 0.068), (0.050, 0.033, -0.016)]]
        loft(n, unterkiefer, tag, "kiefer", m=mm, daten=daten)
    lokal(n, ab, mm)


def kleinschaedel(n, m, tag="kleinkopf", daten=0, massstab=1.0):
    """Sparschaedel fuer Haufen und Beiwerk (54 Dreiecke): Augen, Nase und Zaehne sind gemalt
    (prop_maler.kleinschaedel). Ursprung unter dem Kinn, Gesicht +z."""
    ab = len(n.flaechen)
    mm = m @ Matrix.Scale(massstab, 4)
    ringe = [[(0.0, y, zv), (s, y, zv * 0.86), (rx, y, 0.0), (rx * 0.62, y, -zh), (-rx * 0.62, y, -zh), (-rx, y, 0.0),
              (-s, y, zv * 0.86)]
             for y, s, rx, zv, zh in ((0.0, 0.036, 0.044, 0.066, 0.030), (0.072, 0.058, 0.070, 0.078, 0.062),
                                      (0.140, 0.060, 0.084, 0.082, 0.090), (0.188, 0.036, 0.056, 0.050, 0.064))]
    loft(n, ringe, tag, "kleinkopf", m=mm, daten=daten, spitze=(0.0, 0.212, -0.012))
    lokal(n, ab, mm)
