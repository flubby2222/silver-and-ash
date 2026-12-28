"""Bausteine fuer zerbrochene Zustaende von Props (Issue #1418): Schalenstuecke, gesplitterte Bretter, Ablegen.

Ergaenzt prop_bausteine.Netz. Ein Truemmerstueck wird dort gebaut, wo es im heilen Stueck sass (Textur, Maserung und
Muster stimmen), und danach an seinen Platz gelegt: bewegen() merkt sich den alten Ort als Malraum, gemalt wird dort,
Schattierung und Bodenschmutz rechnen am neuen Ort.

    v = len(netz.flaechen)
    brett(netz, ...)                  oder netz.quader/drehkoerper/..., schale(netz, ...)
    legen(netz, v, x, z, gier=30)     dreht um die Mitte, faellt senkrecht bis auf Boden oder frueher gelegte Stuecke

Die Reihenfolge zaehlt: was zuerst gelegt ist, traegt, was danach kommt. Blender noetig (mathutils).
"""
import math
import random

from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

from prop_bausteine import flach, lage


# ================================================================================================================ Koerper
def schale(n, aussen, innen, tag, feld_a, feld_i, kante, uv_a, uv_i=None, rundum=False, daten=0, glatt=False,
           tag_i=None):
    """Geschlossenes Schalenstueck. aussen[j][i], innen[j][i]: Punkte, j = Spalte, i = Reihe von unten nach oben.
    kante: Farbe der Bruchraender, flach(...) oder {"unten","oben","links","rechts"}. rundum: Spalten schliessen sich."""
    k = n.neu()
    uv_i = uv_i or uv_a
    tag_i = tag_i or tag
    if not isinstance(kante, dict):
        kante = {s: kante for s in ("unten", "oben", "links", "rechts")}
    J, I = len(aussen), len(aussen[0])
    for j in range(J if rundum else J - 1):
        j1 = (j + 1) % J
        for i in range(I - 1):
            n.flaeche(k, [aussen[j][i], aussen[j1][i], aussen[j1][i + 1], aussen[j][i + 1]], tag, feld_a,
                      [uv_a[j][i], uv_a[j + 1][i], uv_a[j + 1][i + 1], uv_a[j][i + 1]], daten, glatt)
            n.flaeche(k, [innen[j1][i], innen[j][i], innen[j][i + 1], innen[j1][i + 1]], tag_i, feld_i,
                      [uv_i[j + 1][i], uv_i[j][i], uv_i[j][i + 1], uv_i[j + 1][i + 1]], daten, glatt)
        n.flaeche(k, [aussen[j][0], innen[j][0], innen[j1][0], aussen[j1][0]], tag, kante["unten"], None, daten)
        n.flaeche(k, [aussen[j][I - 1], aussen[j1][I - 1], innen[j1][I - 1], innen[j][I - 1]], tag, kante["oben"], None,
                  daten)
    if not rundum:
        for j, seite in ((0, "links"), (J - 1, "rechts")):
            for i in range(I - 1):
                n.flaeche(k, [aussen[j][i], aussen[j][i + 1], innen[j][i + 1], innen[j][i]], tag, kante[seite], None, daten)


def schale_schlank(n, aussen, innen, tag, feld_a, kante, uv_a, feld_i, uv_i=None, rundum=False, daten=0, tag_i=None):
    """Schalenstueck wie schale(), aber innen mit eigenen, wenigeren Reihen (Issue #1443): aussen gleicher Umriss.
    Die unterste Innenreihe laeuft als Innenflaeche schraeg zum Aussenfuss hinunter (keine Unterkante). feld_i: ein Feld
    oder flach(...) fuer alles, oder eine Liste von unten nach oben (je Innenflaeche eines)."""
    k = n.neu()
    tag_i = tag_i or tag
    J, I, K = len(aussen), len(aussen[0]), len(innen[0])
    felder = feld_i if isinstance(feld_i, list) else [feld_i] * K
    for j in range(J if rundum else J - 1):
        j1 = (j + 1) % J
        for i in range(I - 1):
            n.flaeche(k, [aussen[j][i], aussen[j1][i], aussen[j1][i + 1], aussen[j][i + 1]], tag, feld_a,
                      [uv_a[j][i], uv_a[j + 1][i], uv_a[j + 1][i + 1], uv_a[j][i + 1]], daten[j] if
                      isinstance(daten, list) else daten)
        reihen = [(aussen[j][0], aussen[j1][0], uv_a[j][0], uv_a[j + 1][0])]
        reihen += [(innen[j][i], innen[j1][i], (uv_i or uv_a)[j][i], (uv_i or uv_a)[j + 1][i]) for i in range(K)]
        for i in range(K):
            (a, b, ua, ub), (c, d, uc, ud) = reihen[i], reihen[i + 1]
            n.flaeche(k, [b, a, c, d], tag_i, felder[i], [ub, ua, uc, ud], 0)
        n.flaeche(k, [aussen[j][-1], aussen[j1][-1], innen[j1][-1], innen[j][-1]], tag, kante, None, 0)
    if not rundum:
        for j in (0, J - 1):
            n.flaeche(k, aussen[j] + innen[j][::-1], tag, kante, None, 0)


def bogen_schlank(n, r_unten, r_oben, y, winkel, hoehe, tag, feld, innen, daten=0):
    """Gesprungener Reif als Blechband (Netz.band) an den Winkeln (Grad): 4 Dreiecke je Feld."""
    reihen = [[Vector((r * math.cos(math.radians(g)), h, r * math.sin(math.radians(g)))) for g in winkel]
              for r, h in ((r_unten, y - hoehe / 2), (r_oben, y + hoehe / 2))]
    n.band(reihen[0], reihen[1], tag, feld, innen, lambda j, q: (math.radians(winkel[j] - winkel[0]) * r_unten,
                                                                 q * max(hoehe, 0.032)), daten)


def brett_schlank(n, spalten, dicke, m, tag, feld, daten=0, bruch=("Altholz", 6), seite=("Altholz", 3), links=False,
                  unten=None):
    """Brett wie brett(), mit genau einer gezackten Seite (links oder rechts): die Form ist dieselbe, das glatte Ende
    ist aber nicht mitgeteilt. 4 x Spalten + 8 Dreiecke statt 8 x Spalten + 4 (Issue #1443)."""
    k = n.neu()
    h = dicke / 2
    x_min = min(s[1] for s in spalten)
    z_min = spalten[0][0]
    zacken = [(s[1] if links else s[2], s[0]) for s in spalten]
    glatt = [(s[2] if links else s[1], s[0]) for s in (spalten[0], spalten[-1])]
    rand = [glatt[0]] + zacken + [glatt[1]]                                         # Umlauf in (x, z)
    uv = [(x - x_min, z - z_min) for x, z in rand]
    oben = [m @ Vector((x, h, z)) for x, z in rand]
    unt = [m @ Vector((x, -h, z)) for x, z in rand]
    n.flaeche(k, oben, tag, feld, uv, daten)
    n.flaeche(k, unt[::-1], tag, unten if unten else flach("Altholz", 2), uv[::-1], daten)
    for f in n.flaechen[-2:]:
        f["v_teile"] = [s[0] - z_min for s in spalten]                              # die Fasern bleiben gemalt
    letzte = len(rand) - 1
    for i in range(len(rand)):
        j = (i + 1) % len(rand)
        farbe = bruch if 0 < i < letzte - 1 else seite
        n.flaeche(k, [oben[i], unt[i], unt[j], oben[j]], tag, flach(*farbe), None, daten)


def mantel(r_von_y, winkel, unten, oben, dicke, reihen=(0.0, 0.5, 1.0), rippe=None, r_ref=0.2, start=-90.0):
    """Punkte und uv fuer schale() auf einem Drehkoerper. winkel: Grad je Spalte; unten/oben: y je Spalte (Liste oder
    Zahl); r_von_y(y) Aussenradius; rippe(grad) Faktor. uv wie prop_bausteine: u = Winkel ab start x r_ref, v = y."""
    J = len(winkel)
    unten = [unten] * J if isinstance(unten, (int, float)) else list(unten)
    oben = [oben] * J if isinstance(oben, (int, float)) else list(oben)
    aussen, innen, uv = [], [], []
    for j, grad in enumerate(winkel):
        a = math.radians(grad)
        f = rippe(grad) if rippe else 1.0
        sa, si, su = [], [], []
        for t in reihen:
            y = unten[j] + (oben[j] - unten[j]) * t
            r = r_von_y(y) * f
            sa.append(Vector((r * math.cos(a), y, r * math.sin(a))))
            si.append(Vector(((r - dicke) * math.cos(a), y, (r - dicke) * math.sin(a))))
            su.append((math.radians(grad - start) * r_ref, y))
        aussen.append(sa)
        innen.append(si)
        uv.append(su)
    uv.append([(math.radians(winkel[0] + 360 - start) * r_ref, v) for _, v in uv[0]])      # Spalte fuer rundum
    return aussen, innen, uv


def enden(laenge, breite, seed, spalten=4, links=0.0, rechts=0.05):
    """Spalten eines gesplitterten Bretts: (z, x_links, x_rechts). links/rechts: Tiefe der Zacken (0 = glattes Ende)."""
    r = random.Random(seed)
    aus = []
    for j in range(spalten + 1):
        z = -breite / 2 + breite * j / spalten
        hin = (j % 2) * 2 - 1
        x0 = -laenge / 2 + (hin * 0.5 * links + r.uniform(-0.5, 0.5) * links if links else 0.0)
        x1 = laenge / 2 + (-hin * 0.5 * rechts + r.uniform(-0.5, 0.5) * rechts if rechts else 0.0)
        aus.append((z, x0, x1))
    return aus


def brett(n, spalten, dicke, m, tag, feld, daten=0, bruch=("Altholz", 6), seite=("Altholz", 3), links=False,
          rechts=True, unten=None):
    """Brett in der xz-Ebene (x = Laenge, z = Breite), Dicke entlang y (mittig). spalten: aus enden() oder eigene Liste
    [(z, x_links, x_rechts)]. links/rechts: ist das Ende eine Bruchkante (hell). unten: Feld oder None (dunkel)."""
    k = n.neu()
    h = dicke / 2
    x_min = min(s[1] for s in spalten)
    z_min = spalten[0][0]

    def p(x, y, z):
        return m @ Vector((x, y, z))

    for (za, a0, a1), (zb, b0, b1) in zip(spalten, spalten[1:]):
        uv = [(a0 - x_min, za - z_min), (a1 - x_min, za - z_min), (b1 - x_min, zb - z_min), (b0 - x_min, zb - z_min)]
        n.flaeche(k, [p(a0, h, za), p(a1, h, za), p(b1, h, zb), p(b0, h, zb)], tag, feld, uv, daten)
        n.flaeche(k, [p(b0, -h, zb), p(b1, -h, zb), p(a1, -h, za), p(a0, -h, za)], tag,
                  unten if unten else flach("Altholz", 2), uv[::-1], daten)
        n.flaeche(k, [p(a0, -h, za), p(a0, h, za), p(b0, h, zb), p(b0, -h, zb)], tag,
                  flach(*(bruch if links else seite)), None, daten)
        n.flaeche(k, [p(a1, h, za), p(a1, -h, za), p(b1, -h, zb), p(b1, h, zb)], tag,
                  flach(*(bruch if rechts else seite)), None, daten)
    for (z, x0, x1) in (spalten[0], spalten[-1]):
        n.flaeche(k, [p(x0, -h, z), p(x1, -h, z), p(x1, h, z), p(x0, h, z)], tag, flach(*seite), None, daten)


# ================================================================================================================ Ablegen
def bewegen(n, von, matrix):
    """Flaechen ab Index von verschieben/drehen. Der alte Ort bleibt als Malraum erhalten."""
    for f in n.flaechen[von:]:
        if "mal" not in f:
            f["mal"] = [p.copy() for p in f["pts"]]
        f["pts"] = [matrix @ p for p in f["pts"]]


def verformen(n, von, fn):
    """Punkte ab von durch fn(p) ersetzen (eingedrueckt, geschert). Der alte Ort bleibt als Malraum erhalten."""
    for f in n.flaechen[von:]:
        if "mal" not in f:
            f["mal"] = [p.copy() for p in f["pts"]]
        f["pts"] = [fn(p) for p in f["pts"]]


def _punkte(flaechen):
    return [p for f in flaechen for p in f["pts"]]


def mitte(n, von):
    p = _punkte(n.flaechen[von:])
    return Vector([(min(q[i] for q in p) + max(q[i] for q in p)) / 2 for i in range(3)])


def _baum(flaechen):
    verts, tris = [], []
    for f in flaechen:
        o = len(verts)
        verts.extend(tuple(p) for p in f["pts"])
        tris.extend((o, o + i, o + i + 1) for i in range(1, len(f["pts"]) - 1))
    return BVHTree.FromPolygons(verts, tris)


def _netzdaten(flaechen):
    """(Punkte, Dreiecke, Zahl der Ecken): Ecken, dazu Kantenmitten und Flaechenmitten als Tastpunkte."""
    ecken, tris = [], []
    for f in flaechen:
        o = len(ecken)
        ecken.extend(f["pts"])
        tris.extend((o, o + i, o + i + 1) for i in range(1, len(f["pts"]) - 1))
    tast = {}
    for f in flaechen:
        k = len(f["pts"])
        for i in range(k):
            m = (f["pts"][i] + f["pts"][(i + 1) % k]) / 2
            tast[tuple(round(v, 4) for v in m)] = m
        m = sum(f["pts"], Vector()) / k
        tast[tuple(round(v, 4) for v in m)] = m
    return ecken + list(tast.values()), tris, len(ecken)


def _schwerpunkt(ecken, tris):
    summe, flaeche = Vector(), 0.0
    for a, b, c in tris:
        w = (ecken[b] - ecken[a]).cross(ecken[c] - ecken[a]).length
        summe += (ecken[a] + ecken[b] + ecken[c]) * (w / 3)
        flaeche += w
    return summe / max(flaeche, 1e-9)


def _sturz(punkte, ecken, tris, statisch, traeger):
    """(Fallweg, trifft ein frueheres Stueck): wie weit es senkrecht fallen kann."""
    weg, auf_koerper = min(p.y for p in ecken), False
    if statisch is None:
        return weg, auf_koerper
    unten, oben = Vector((0, -1, 0)), Vector((0, 1, 0))
    for p in punkte:
        hit = statisch.ray_cast(p, unten, weg)
        if hit[0] is not None and hit[3] < weg:
            weg, auf_koerper = hit[3], True
    x0, x1 = min(p.x for p in ecken), max(p.x for p in ecken)
    z0, z1 = min(p.z for p in ecken), max(p.z for p in ecken)
    bewegt = BVHTree.FromPolygons([tuple(p) for p in ecken], tris)
    for p in traeger:
        if x0 <= p.x <= x1 and z0 <= p.z <= z1:
            hit = bewegt.ray_cast(p, oben, weg)
            if hit[0] is not None and hit[3] < weg:
                weg, auf_koerper = hit[3], True
    return weg, auf_koerper


def fallen(n, von, sinken=0.003, ruhen=True, kippen=80.0):
    """Flaechen ab von senkrecht fallen lassen, bis sie den Boden (y = 0) oder fruehere Flaechen beruehren.

    ruhen=True: danach in kleinen Schritten um waagrechte Achsen kippen, solange der Schwerpunkt dabei sinkt (hoechstens
    `kippen` Grad insgesamt). So liegt ein Stueck auf mehreren Punkten statt an einer Ecke in der Luft zu haengen.
    Auf fruehere Stuecke sinkt es um `sinken` ein, damit die Beruehrung sichtbar und messbar ist."""
    punkte, tris, ne = _netzdaten(n.flaechen[von:])
    statisch, traeger = None, []
    if von:
        statisch = _baum(n.flaechen[:von])
        traeger = _netzdaten(n.flaechen[:von])[0]
    zone = getattr(n, "zone", None)

    def lage_nach(m):
        q = [m @ p for p in punkte]
        e = q[:ne]
        weg, auf = _sturz(q, e, tris, statisch, traeger)
        s = _schwerpunkt(e, tris)
        return Matrix.Translation((0, -weg, 0)) @ m, s.y - weg, auf, s

    gesamt, hoehe, auf, s = lage_nach(Matrix.Identity(4))
    gekippt = 0.0
    for schritt in (8.0, 3.0, 1.0):
        while ruhen and gekippt < kippen:
            s = _schwerpunkt([gesamt @ p for p in punkte[:ne]], tris)
            beste = None
            for k in range(8):
                w = math.tau * k / 8
                dreh = (Matrix.Translation(s) @ Matrix.Rotation(math.radians(schritt), 4, (math.cos(w), 0, math.sin(w)))
                        @ Matrix.Translation(-s))
                m, h, a, _ = lage_nach(Matrix.Translation((0, 0.06, 0)) @ dreh @ gesamt)
                if h < hoehe - 0.0008 and (beste is None or h < beste[1]):
                    e = [m @ p for p in punkte[:ne]]
                    if zone and (min(p.x for p in e) < zone[0] - 1e-4 or max(p.x for p in e) > zone[1] + 1e-4
                                 or min(p.z for p in e) < zone[2] - 1e-4 or max(p.z for p in e) > zone[3] + 1e-4):
                        continue
                    beste = (m, h, a)
            if beste is None:
                break
            gesamt, hoehe, auf = beste
            gekippt += schritt
    if auf:
        tief = min((gesamt @ p).y for p in punkte[:ne])
        gesamt = Matrix.Translation((0, -min(sinken, tief), 0)) @ gesamt
    bewegen(n, von, gesamt)


def legen(n, von, x=None, z=None, gier=0.0, nick=0.0, roll=0.0, hoch=2.0, faellt=True, ruhen=True, kippen=80.0):
    """Teil ab von um seine Mitte drehen (roll, nick, gier), Mitte ueber (x, z) auf Hoehe hoch setzen und fallen lassen.
    faellt=False: bleibt auf Hoehe hoch (Mitte). Niedriges hoch heisst: unter einem Hindernis hindurch.
    ruhen=False: nur senkrecht fallen, nicht nachkippen (fuer Teile, die ineinander stecken)."""
    c = mitte(n, von)
    x = c.x if x is None else x
    z = c.z if z is None else z
    bewegen(n, von, Matrix.Translation((x, hoch, z)) @ lage(gier=gier, nick=nick, roll=roll) @ Matrix.Translation(-c))
    einpassen(n, von)
    if faellt:
        fallen(n, von, ruhen=ruhen, kippen=kippen)


def aufsetzen(n, von, y=0.0):
    """Teil ab von senkrecht so verschieben, dass sein tiefster Punkt auf y liegt, und in die Zone schieben."""
    einpassen(n, von)
    bewegen(n, von, Matrix.Translation((0, y - min(p.y for p in _punkte(n.flaechen[von:])), 0)))


def einpassen(n, von):
    """Teil ab von als Ganzes waagrecht in die Zone n.zone (x0, x1, z0, z1, hoehe) schieben, falls es hinausragt."""
    zone = getattr(n, "zone", None)
    if zone is None:
        return
    p = _punkte(n.flaechen[von:])
    dx = max(0.0, zone[0] - min(q.x for q in p)) - max(0.0, max(q.x for q in p) - zone[1])
    dz = max(0.0, zone[2] - min(q.z for q in p)) - max(0.0, max(q.z for q in p) - zone[3])
    if dx or dz:
        bewegen(n, von, Matrix.Translation((dx, 0, dz)))


def ausserhalb(n):
    """Groesster Ueberstand der Flaechen ueber die Zone n.zone in Metern (0 = alles darin)."""
    z = n.zone
    p = _punkte(n.flaechen)
    return max(0.0, z[0] - min(q.x for q in p), max(q.x for q in p) - z[1], z[2] - min(q.z for q in p),
               max(q.z for q in p) - z[3])


def zone_von(netz):
    """(x0, x1, z0, z1, hoehe) eines heilen Stuecks: die Truemmer bleiben darin."""
    p = _punkte(netz.flaechen)
    return (min(q.x for q in p), max(q.x for q in p), min(q.z for q in p), max(q.z for q in p), max(q.y for q in p))
