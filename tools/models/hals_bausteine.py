"""Hals-Bausteine (Issue #1411): Kieferlinie, Kinnunterseite und Hals fuer Koepfe aus gesicht_bausteine.py.

Anlass: "Beim Hunter ist speziell der Hals-Kinn uebergang noch etwas seltsam." Die Kopfringe liefen waagerecht vom Kinn in den
Hals: der Hals war so breit wie der Kiefer, eine Kinnunterseite gab es nicht, das Kinn fiel als gerade Schraege in den Kragen.
Hier endet das Gesicht an einer eigenen Linie. Sie laeuft vom Kinn zum Kieferwinkel und steigt dahinter zum Ohr. Darunter
liegt eine fast waagerechte Flaeche nach hinten zur Kehle, und erst dort beginnt der schmalere Hals.

Koordinaten wie gesicht_bausteine.py: Ursprung Kopfmitte, y oben, z Blickrichtung, x seitlich (Meter). Winkel phi in Grad:
0 vorn, 90 seitlich, 180 hinten.

    ringe = kopf_mit_hals(ROWS, "hager", HALS["hager"])          # statt GB.kopf_zeilen(ROWS, "hager")
    reihe, v = hals_malen(L, px, gross, R["Haut"], reihe, v, HALS["hager"])   # nach GB.bemalen
Reines numpy, kein Blender. Das Gesicht oberhalb von `ab` (Vorgabe Mundwinkel) bleibt Punkt fuer Punkt gleich.
"""
import numpy as np

import gesicht_bausteine as GB

HALS = {
    "hager": dict(
        # Kieferlinie: Hoehe je Winkel. Vorn die Kinnunterkante, bei 90 Grad der Kieferwinkel, dahinter steigt sie zum Ohr
        linie=[(0, -0.0885), (24, -0.0868), (42, -0.0780), (55, -0.0700), (72, -0.0620), (90, -0.0550), (125, -0.0435), (180, -0.0435)],
        ab=-0.041,                                      # darueber bleibt das Gesicht unveraendert
        # Kinnunterkante weiter vorn und etwas breiter als im Stil: vorher lag sie 2 cm hinter der Kinnspitze
        unten=(-0.088, 0.044, 0.048, 0.0700, 0.068, 2.3),
        # Hals: (Hoehe vorn, Hoehe seitlich, Hoehe hinten, halbe Breite, Tiefe vorn, Tiefe hinten), von oben nach unten
        ringe=[(-0.1010, -0.0780, -0.0620, 0.0395, 0.0230, 0.0640),
               (-0.1180, -0.1120, -0.1050, 0.0395, 0.0225, 0.0600),
               (-0.1520, -0.1500, -0.1450, 0.0430, 0.0250, 0.0610),
               (-0.1900, -0.1900, -0.1900, 0.0490, 0.0320, 0.0640)],
        kehlkopf=0.0040,                                # Vorsprung auf der Mitte des zweiten Rings
        kopfnicker=0.0022,                              # Wulst vom Ohr zur Halsgrube
        # Bemalung (Haut-Stufen)
        unterseite=0.5, schatten=0.62, kehle=0.5, hals=2.2, kante=0.5,
        # Anteil am UV-Platz unter der Kieferlinie je Halsring, von oben (siehe uv_uebertragen)
        uv=(0.50, 0.76, 0.97, 1.0)),
}


def linie(phi, h):
    """Hoehe der Kieferlinie je Winkel (Grad, Betrag)."""
    w, y = zip(*h["linie"])
    return np.interp(np.abs(phi), w, y)


def _drei(phi, vorn, seite, hinten):
    return float(np.interp(abs(phi), (0, 90, 180), (vorn, seite, hinten)))


def _hals_punkt(phi, r, k, h):
    yv, ys, yh, b, tv, th = r
    a = np.radians(phi)
    s, c = np.sin(a), np.cos(a)
    x, z = b * s, (tv if c >= 0 else th) * c
    if k == 1 and abs(phi) < 6:
        z += h["kehlkopf"]
    # Kopfnicker: hinter dem Ohr beginnend, je Ring weiter nach vorn
    mitte = (88, 62, 40, 30)[min(k, 3)]
    d = h["kopfnicker"] * np.exp(-0.5 * ((abs(phi) - mitte) / 13.0) ** 2) * (k > 0)
    return (x + d * s, _drei(phi, yv, ys, yh), z + d * c)


def kopf_mit_hals(rows, stil, h):
    """Ringe von unten (Hals im Kragen) nach oben, gleiche Spalten wie GB.kopf_zeilen."""
    st = dict(GB.STILE[stil] if isinstance(stil, str) else stil)
    st["zeilen"] = [h["unten"] if abs(z[0] - h["unten"][0]) < 1e-9 else z for z in st["zeilen"]]
    rf = GB.grundform(rows, st)
    ys = [y for y in GB.ZEILEN_Y if y >= -0.0881]
    u0 = ys[0]
    oben = []
    for y in ys:
        vorn = [GB.phi_aus_u(rf, y, u) for u in GB.SPALTEN_U]
        w = vorn + GB.SPALTEN_HINTEN
        ring = []
        for a in w + [-a for a in reversed(w[1:-1])]:
            yy = y
            if y < h["ab"]:                              # Zeilen unter dem Mundwinkel zwischen Kieferlinie und `ab` verteilen
                t = (y - u0) / (h["ab"] - u0)
                yj = float(linie(a, h))
                yy = yj + (h["ab"] - yj) * t
            P, (nx, nz) = GB.ring_punkt(rf, yy, a)
            g = float(np.clip(nz / 0.35, 0, 1))
            d = float(GB.zuege(P[0], yy, st)) * g
            ring.append((P[0] + d * nx, yy, P[2] + d * nz))
        oben.append(ring)
    # Winkel der Spalten fuer den Hals: nach dem untersten Gesichtsring, damit die Kinnunterseite nicht verdreht
    vorn = [GB.phi_aus_u(rf, u0, u) for u in GB.SPALTEN_U]
    vorn = [min(90.0, 1.15 * a) for a in vorn]
    w = vorn + GB.SPALTEN_HINTEN
    alle = w + [-a for a in reversed(w[1:-1])]
    hals = [[tuple(float(q) for q in _hals_punkt(a, r, k, h)) for a in alle] for k, r in enumerate(h["ringe"])]
    return hals[::-1] + oben


def halsbinde(h, unten=-0.186, oben=-0.146, luft=0.006, bauch=0.0035, knoten=0.004, hinten=0.006):
    """Schmales Tuch um den Hals: (Ecken, Flaechen, UV je Ecke) im Kopf-System. Vier Ringe, der oberste liegt im Hals,
    die Innenwand schliesst ihn mit dem untersten (Regel 21). `unten`/`oben` = Hoehe vorn, `hinten`
    hebt den Nacken an. UV: u 0..1 von vorn nach hinten (beide Seiten gespiegelt), v 0..1 von unten nach oben; die Abbildung in den Atlas macht der Aufrufer."""
    R_ = h["ringe"]
    yv = [r[0] for r in R_]
    W = [0, 18, 42, 72, 105, 142, 180]
    alle = W + [-a for a in reversed(W[1:-1])]
    n = len(alle)

    def am_hals(phi, y):
        k = max(i for i in range(len(yv) - 1) if y <= yv[i] or i == 0)
        t = (y - yv[k]) / (yv[k + 1] - yv[k])
        A, B = (np.array(_hals_punkt(phi, R_[j], j, h)) for j in (k, k + 1))
        return A + (B - A) * t

    prof = [(unten, luft, 0.0), (0.5 * (unten + oben), luft + bauch, 0.5), (oben, luft, 0.94), (oben + 0.0025, -0.002, 1.0)]
    V, UV = [], []
    for y, d, tv in prof:
        for phi in alle:
            a = np.radians(phi)
            P = am_hals(phi, y)
            dd = d + knoten * (tv == 0.5) * (abs(phi) < 30)
            V.append((P[0] + dd * np.sin(a), P[1] + hinten * (1 - np.cos(a)) / 2, P[2] + dd * np.cos(a)))
            UV.append((abs(phi) / 180.0, tv))
    F = [(r * n + j, r * n + (j + 1) % n, (r + 1) * n + (j + 1) % n, (r + 1) * n + j) for r in range(len(prof) - 1) for j in range(n)]
    o = (len(prof) - 1) * n
    F += [(o + j, o + (j + 1) % n, (j + 1) % n, j) for j in range(n)]                    # innen zurueck: rundum geschlossen (Regel 21)
    return [tuple(float(q) for q in v) for v in V], F, UV


def halsknoten(mitte, breite=0.029, hoehe=0.017, tiefe=0.017):
    """Knoten der Halsbinde, liegt vor dem Ansatz des Jabots: (Ecken, Flaechen, hell je Flaeche) in den Achsen von `mitte`
    (x seitlich, y oben, z vorn). Vier Ringe entlang x, zu den Enden schmaler; hell = False auf der Unterseite."""
    V, F, hell = [], [], []
    n = 6
    for x, g in ((-1.0, 0.55), (-0.45, 1.0), (0.45, 1.0), (1.0, 0.55)):
        for k in range(n):
            a = 2 * np.pi * (k + 0.5) / n
            V.append((mitte[0] + breite * x, mitte[1] + hoehe * g * np.sin(a), mitte[2] + tiefe * g * np.cos(a)))
    for r in range(3):
        for k in range(n):
            F.append((r * n + k, r * n + (k + 1) % n, (r + 1) * n + (k + 1) % n, (r + 1) * n + k))
            hell.append(np.sin(2 * np.pi * (k + 1) / n) > -0.5)
    F += [tuple(range(n))[::-1], tuple(3 * n + k for k in range(n))]
    return [tuple(float(q) for q in v) for v in V], F, hell + [True, True]


def winkel(L):
    """Winkel (Grad, Betrag) der Punkte um die Kopfachse, mit den Halbachsen von Kiefer und Hinterkopf."""
    return np.degrees(np.abs(np.arctan2(np.abs(L[:, 0]) / 0.050, L[:, 2] / np.where(L[:, 2] >= 0, 0.068, 0.068))))


def hals_malen(L, px, gross, haut, reihe, v, h):
    """Kinnunterseite dunkel mit Schlagschatten auf der Kehle, Hals darunter heller, Lichtkante auf der Kieferlinie.
    Gemalt wird nur Haut unterhalb bzw. dicht ueber der Linie; der Bartschatten endet an der Kante."""
    phi = winkel(L)
    y = L[:, 1]
    yj = linie(phi, h)
    rad = np.hypot(L[:, 0] / 0.050, L[:, 2] / 0.068)
    ist = reihe == haut
    unter = ist & (y < yj - 0.0003)
    # Der Hals hat eigene, schmalere Halbachsen: Winkel und Abstand danach, sonst franst der Schatten vorn aus
    _, _, _, b, tv, th = h["ringe"][0]
    tz = L[:, 2] / np.where(L[:, 2] >= 0, tv, th)
    ph, rh = np.degrees(np.arctan2(np.abs(L[:, 0]) / b, tz)), np.hypot(L[:, 0] / b, tz)
    y0, y1 = (np.interp(ph, (0, 90, 180), h["ringe"][k][:3]) for k in (0, 1))    # Falte Unterseite / Hals, erster Halsring
    am_hals = unter & ((rh < 1.12) | (y < y1))
    v = v.copy()
    v[unter] = h["unterseite"]
    v[am_hals] = h["hals"]                               # eine ruhige Stufe: gemalte Kopfnicker wurden im Spielatlas zu Streifen
    v[am_hals & (y > y0 + h["schatten"] * (y1 - y0))] = h["kehle"]               # Schlagschatten des Kiefers auf der Kehle
    # Lichtkante: schmaler Streifen auf dem Kiefer ueber der Kante, vorn und seitlich
    k = ist & ~unter & (y < yj + max(0.0045, 1.0 * px)) & (phi < 62) & (rad > 0.7)
    v[k] = v[k] + h["kante"]
    return reihe, v


# ---------------------------------------------------------------------------------------------------------------------------
# UV: der neue Kopf liegt im Atlas genau dort, wo der alte lag
# ---------------------------------------------------------------------------------------------------------------------------
def _roh(P, mitte, blick, vorn):
    """Kugel-UV wie textur_bausteine.kugel_uv fuer Punkte (Blender-Achsen), ohne Naht-Behandlung: Winkel und Radius."""
    a = np.arctan2(P[:, 0] - mitte[0], -(P[:, 1] - mitte[1])) - blick
    return np.arctan2(np.sin(a), np.cos(a)), np.hypot(P[:, 0] - mitte[0], P[:, 1] - mitte[1])


def _hoehe(z, band):
    lo, hi, f = band
    return np.where(z < lo, lo + (z - lo) * f, np.where(z > hi, hi + (z - hi) * f, z))


def _roh_uv(ob, mitte, blick, vorn, band):
    me = ob.data
    M = ob.matrix_world
    P = np.array([tuple(M @ v.co) for v in me.vertices])
    a, r = _roh(P, mitte, blick, vorn)
    h = _hoehe(P[:, 2], band)
    aus = np.zeros((len(me.loops), 2))
    for p in me.polygons:
        li = list(p.loop_indices)
        vi = [me.loops[i].vertex_index for i in li]
        w = a[vi]
        if w.max() - w.min() > np.pi:
            w = np.where(w < 0, w + 2 * np.pi, w)
        aus[li, 0] = (w + vorn * np.sin(w)) * np.maximum(r[vi], 0.03)
        aus[li, 1] = h[vi]
    return aus


def uv_uebertragen(alt, neu, mitte, blick, vorn, band, h, res=128):
    """`alt` liegt schon im Atlas (uv_atlas mit kugel_uv). Je UV-Insel wird die Abbildung (Drehung, Massstab, Ort) bestimmt und
    auf `neu` angewandt: Das Gesicht behaelt jeden Texel, der Vergleich vorher/nachher zeigt nur die Form. Unter der Kieferlinie
    liegt der Hals als eigener Streifen: seine Kanten fallen auf ganze Texel, die Kieferlinie bleibt scharf statt gezackt. Voraussetzung: `alt` aus GB.kopf_zeilen, `neu` aus kopf_mit_hals, sonst gleich gebaut (gleiche Ohren und Kappe)."""
    import textur_bausteine as TB
    n = 2 * (len(GB.SPALTEN_U) + len(GB.SPALTEN_HINTEN)) - 2
    nr = len(h["ringe"])
    versatz = (nr - sum(1 for y in GB.ZEILEN_Y if y < -0.0881)) * n    # so viel weiter hinten steht dieselbe Ecke im neuen Netz
    A = _roh_uv(alt, mitte, blick, vorn, band)
    lay = alt.data.uv_layers.active.data
    B = np.array([tuple(d.uv) for d in lay])
    pa = alt.data.polygons
    K, fehler, insel = {}, 0.0, {}
    for k, gruppe in enumerate(TB.uv_inseln(alt)):
        li = [i for p in gruppe for i in pa[p].loop_indices]
        X = np.c_[A[li], np.ones(len(li))]
        K[k], *_ = np.linalg.lstsq(X, B[li], rcond=None)
        fehler = max(fehler, float(np.abs(X @ K[k] - B[li]).max()))
        for p in gruppe:
            insel[frozenset(pa[p].vertices)] = k
    U = np.c_[_roh_uv(neu, mitte, blick, vorn, band), np.ones(len(neu.data.loops))]
    if not neu.data.uv_layers:
        neu.data.uv_layers.new(name="UVMap")
    lay = neu.data.uv_layers.active.data
    # Hals als eigener Streifen: unter dem Kinn, wo vorher der alte Hals lag, einen Texel Abstand, Raender auf ganzen Texeln
    hals = [p for p in neu.data.polygons if min(p.vertices) < nr * n]
    vb = B[:, 1].min()
    gesicht = [p for p in neu.data.polygons if min(p.vertices) >= nr * n]
    haupt = max(set(insel.values()), key=list(insel.values()).count)
    vj = min((U[li] @ K[haupt])[1] for p in gesicht for li in p.loop_indices if neu.data.loops[li].vertex_index < (nr + 1) * n)
    unten, oben = np.ceil(vb * res - 0.3) / res, (np.floor(vj * res + 0.3) - 1) / res
    print("HALSSTREIFEN %.2f Texel hoch, Kinn bei %.2f" % ((oben - unten) * res, vj * res))
    anteil = (0.0,) + tuple(h["uv"])
    im_hals = {p.index for p in hals}
    for p in neu.data.polygons:
        q = [v - versatz for v in p.vertices]
        while min(q) < 0:                                # Halsringe, die der alte Kopf nicht hat: Insel derselben Spalte
            q = [v + n for v in q]
        while frozenset(q) not in insel:
            q = [v + n for v in q]
        M = K[insel[frozenset(q)]]
        for li in p.loop_indices:
            u = U[li] @ M
            if p.index in im_hals:
                u[1] = oben + (unten - oben) * anteil[nr - neu.data.loops[li].vertex_index // n]
            lay[li].uv = (float(u[0]), float(u[1]))
    return fehler
