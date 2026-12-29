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


# ====================================================================================================== Eisenketten
# Ab Props Paket 3 (#1473). Glieder gleicher Groesse und Ausrichtung teilen sich ihre Felder (kongruente Flaechen):
# eine Kette kostet so nur wenige Texel.

def basis(p, xa, ya):
    """Lage aus Ursprung und Achsen: xa = Richtung der oertlichen x-Achse, ya = der y-Achse (z = x cross y)."""
    xa, ya = Vector(xa).normalized(), Vector(ya).normalized()
    za = xa.cross(ya).normalized()
    ya = za.cross(xa)
    return Matrix(((xa.x, ya.x, za.x, p[0]), (xa.y, ya.y, za.y, p[1]), (xa.z, ya.z, za.z, p[2]), (0, 0, 0, 1)))


def _umriss(L, W, ecken):
    if ecken == 4:
        return [(W / 2, -L / 2), (W / 2, L / 2), (-W / 2, L / 2), (-W / 2, -L / 2)]
    c = L / 2 - W * 0.38
    return [(W / 2, -c), (W / 2, c), (0.0, L / 2), (-W / 2, c), (-W / 2, -c), (0.0, -L / 2)]


def glied(n, m, L, W, s, tag, feld, ecken=6, daten=0):
    """Ein Kettenglied als geschlossener Rahmen in der oertlichen xy-Ebene (laengs y, breit x, Drahtstaerke s).
    ecken 6: Glied von vorn (spitz gerundet, 48 Dreiecke); 4: Glied von der Kante (32 Dreiecke)."""
    k = n.neu()
    aussen = _umriss(L, W, ecken)
    innen = _umriss(L - 2 * s, W - 2 * s, ecken)
    h = s / 2
    N = len(aussen)
    u = 0.0
    for i in range(N):
        j = (i + 1) % N
        O0, O1, I0, I1 = aussen[i], aussen[j], innen[i], innen[j]
        ds = math.hypot(O1[0] - O0[0], O1[1] - O0[1])
        flaechen = (("v", [(O0, h), (O1, h), (I1, h), (I0, h)], (0.0, s)),
                    ("h", [(I0, -h), (I1, -h), (O1, -h), (O0, -h)], (0.0, s)),
                    ("a", [(O0, -h), (O1, -h), (O1, h), (O0, h)], (0.0, s)),
                    ("i", [(I0, h), (I1, h), (I1, -h), (I0, -h)], (0.0, s)))
        for name, ecke, (v0, v1) in flaechen:
            pts = [m @ Vector((x, y, z)) for (x, y), z in ecke]
            uv = [(u, v0), (u + ds, v0), (u + ds, v1), (u, v1)]
            n.flaeche(k, pts, tag, "%s_g%d_%d%s" % (feld, ecken, i, name), uv, daten)
        u += ds


def teilung(L, s):
    """Abstand von Glied zu Glied, damit sie ineinander haengen."""
    return L - 2 * s * 0.85


def kette_hang(n, x, y_oben, z, anzahl, L, W, s, tag, feld, daten=0, zuerst=0):
    """Kette, die von y_oben senkrecht durchhaengt; Glieder abwechselnd von vorn und von der Kante.
    Liefert die Unterkante."""
    y = y_oben - L / 2
    for i in range(anzahl):
        quer = (i + zuerst) % 2
        xa = (0, 0, 1) if quer else (1, 0, 0)
        glied(n, basis((x, y, z), xa, (0, 1, 0)), L, W, s, tag, "%s%d" % (feld, quer), 4 if quer else 6, daten)
        y -= teilung(L, s)
    return y_oben - (L + (anzahl - 1) * teilung(L, s))


def kette_boden(n, punkte, L, W, s, tag, feld, daten=0, y=0.0):
    """Kette, die auf dem Boden liegt: Glieder entlang des Linienzugs [(x, z)], abwechselnd flach und stehend.
    Liefert [(x, z, richtung)] der beiden Enden."""
    pts = [Vector((px, 0.0, pz)) for px, pz in punkte]
    wege = [0.0]
    for a, b in zip(pts, pts[1:]):
        wege.append(wege[-1] + (b - a).length)

    def bei(t):
        for i in range(len(pts) - 1):
            if t <= wege[i + 1] or i == len(pts) - 2:
                k = (t - wege[i]) / max(wege[i + 1] - wege[i], 1e-6)
                return pts[i].lerp(pts[i + 1], k), (pts[i + 1] - pts[i]).normalized()

    anzahl = max(1, int((wege[-1] - L) / teilung(L, s)) + 1)
    for i in range(anzahl):
        p, d = bei(L / 2 + i * teilung(L, s))
        quer = Vector((-d.z, 0.0, d.x))
        if i % 2:
            glied(n, basis((p.x, y + W / 2, p.z), (0, 1, 0), d), L, W, s, tag, "%s1" % feld, 4, daten)
        else:
            glied(n, basis((p.x, y + s / 2, p.z), quer, d), L, W, s, tag, "%s0" % feld, 6, daten)
    a, da = bei(0.0)
    b, db = bei(wege[-1])
    return (a, da), (b, db)


def manschette(n, m, r, hoehe, dicke, oeffnung, tag, feld, seg=7, daten=0):
    """Offene Fessel: Band in der oertlichen xy-Ebene (Innenradius r, Bandhoehe entlang z), Oeffnung (Grad) bei -y,
    an den Enden je eine Lasche fuer das Schloss."""
    k = n.neu()
    a0, a1 = math.radians(-90 + oeffnung / 2), math.radians(270 - oeffnung / 2)
    R, h = r + dicke, hoehe / 2
    winkel = [a0 + (a1 - a0) * i / seg for i in range(seg + 1)]

    def p(a, rad, z):
        return m @ Vector((rad * math.cos(a), rad * math.sin(a), z))

    u = 0.0
    for i, (w0, w1) in enumerate(zip(winkel, winkel[1:])):
        du = (w1 - w0) * R
        for name, pts, v in (("a", [p(w0, R, -h), p(w1, R, -h), p(w1, R, h), p(w0, R, h)], hoehe),
                             ("i", [p(w0, r, h), p(w1, r, h), p(w1, r, -h), p(w0, r, -h)], hoehe),
                             ("v", [p(w0, R, h), p(w1, R, h), p(w1, r, h), p(w0, r, h)], dicke),
                             ("h", [p(w0, r, -h), p(w1, r, -h), p(w1, R, -h), p(w0, R, -h)], dicke)):
            n.flaeche(k, pts, tag, "%s_m%d%s" % (feld, i, name), [(u, 0), (u + du, 0), (u + du, v), (u, v)], daten)
        u += du
    for name, a in (("e0", a0), ("e1", a1)):
        pts = [p(a, r, -h), p(a, R, -h), p(a, R, h), p(a, r, h)]
        n.flaeche(k, pts, tag, "%s_m%s" % (feld, name), [(0, 0), (dicke, 0), (dicke, hoehe), (0, hoehe)], daten)
    for i, a in enumerate((a0, a1)):
        mitte = Vector((math.cos(a) * (R + dicke * 0.45), math.sin(a) * (R + dicke * 0.45), 0.0))
        n.quader((dicke * 1.5, dicke * 1.1, hoehe * 0.85), m @ Matrix.Translation(mitte) @ Matrix.Rotation(a, 4, "Z"),
                 tag, "%s_lasche%d" % (feld, i), teilfeld=True)


def eisenring(n, m, R, s, tag, feld, seg=8, daten=0):
    """Ring in der oertlichen xy-Ebene (Radius R bis Drahtmitte, quadratischer Draht s)."""
    q = [(R - s / 2, -s / 2), (R + s / 2, -s / 2), (R + s / 2, s / 2), (R - s / 2, s / 2)]
    n.ring(q, seg, m @ Matrix.Rotation(math.radians(90), 4, "X"), tag, neu(feld), daten=daten)
