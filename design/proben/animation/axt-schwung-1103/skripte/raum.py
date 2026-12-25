"""Kameraraum des Spiels in numpy: Haltungen (wie WeaponPose), Projektion, Bildraster mit Tiefe und Durchdringung.

Kamera wie im Spiel: x rechts, y oben, z vorn; 854x480, 70 Grad senkrecht; Modelle um die Hälfte zum Auge geschrumpft.
Zeilenvektoren wie System.Numerics (v' = v * M).
"""
import numpy as np

BREITE, HOEHE = 854, 480
BRENNWEITE = (HOEHE / 2) / np.tan(np.radians(35))
NAHEBENE = 0.005
SCHRUMPF = 0.5
ELLBOGEN = np.array([-0.24, -0.14, 0.05])
VERSATZ = np.array([-0.10, -0.04, 0.0])      # AxeFistShift der abgenommenen Ruhehaltung (#1064)

FAUST_IM_AERMEL = np.array([                  # AxeFistInSleeve (#1064, Runde 13)
    [0.07391530796264974, 0.20308063957941427, -0.8065480649513718, 0],
    [-0.7846433383562336, 0.2855868196769334, 0, 0],
    [0.27585568477370914, 0.7579072649439581, 0.21611390266060487, 0],
    [-0.047770106716494884, 0.026638148080299434, 0.1337293714059227, 1]])


def eins():
    return np.eye(4)


def verschiebe(x, y, z):
    m = np.eye(4)
    m[3, :3] = (x, y, z)
    return m


def skaliere(x, y=None, z=None):
    return np.diag([x, x if y is None else y, x if z is None else z, 1.0])


def dreh_x(grad):
    c, s = np.cos(np.radians(grad)), np.sin(np.radians(grad))
    return np.array([[1, 0, 0, 0], [0, c, s, 0], [0, -s, c, 0], [0, 0, 0, 1.0]])


def dreh_y(grad):
    c, s = np.cos(np.radians(grad)), np.sin(np.radians(grad))
    return np.array([[c, 0, -s, 0], [0, 1, 0, 0], [s, 0, c, 0], [0, 0, 0, 1.0]])


def dreh_z(grad):
    c, s = np.cos(np.radians(grad)), np.sin(np.radians(grad))
    return np.array([[c, s, 0, 0], [-s, c, 0, 0], [0, 0, 1, 0], [0, 0, 0, 1.0]])


def klinge(schwung=0.0, ausholen=0.0):
    """WeaponPose.Blade ohne Zittern."""
    weg = np.array([-0.11, -0.095, 0.19]) + np.array([-0.03, -0.01, -0.03]) * ausholen + np.array([0.09, 0.0, 0.03]) * schwung
    return skaliere(-1, 1, 1) @ dreh_z(-(20 + 8 * schwung)) @ dreh_x(-40 * ausholen + 12 * schwung) \
        @ dreh_y(50 * schwung - 35 * ausholen) @ verschiebe(*weg)


def pistole():
    """WeaponPose.Pistol(0)."""
    return skaliere(-1, 1, 1) @ dreh_z(15) @ verschiebe(0.130565, -0.075, 0.255)


def ruhe_aermel():
    return klinge() @ verschiebe(*VERSATZ)


def bewegung(schluessel):
    """Schlüssel (Nicken, Rollen, Gieren, x, y, z, Massstab): Drehung um den Ellbogen, dann Weg, dann Maßstab ums Auge."""
    nick, roll, gier, x, y, z, k = schluessel
    e = ELLBOGEN
    return verschiebe(*(-e)) @ dreh_z(roll) @ dreh_x(nick) @ dreh_y(gier) @ verschiebe(*e) @ verschiebe(x, y, z) @ skaliere(k)


def wende(ecken, matrix):
    return ecken @ matrix[:3, :3] + matrix[3, :3]


def projiziere(ecken):
    z = np.maximum(ecken[:, 2], 1e-6)
    return np.stack([BREITE / 2 + BRENNWEITE * ecken[:, 0] / z, HOEHE / 2 - BRENNWEITE * ecken[:, 1] / z], axis=1)


def _schneide_nah(dreieck):
    """Ein Dreieck (3x3) an der Nahebene beschneiden: Liste von Dreiecken."""
    drin = dreieck[:, 2] >= NAHEBENE
    if drin.all():
        return [dreieck]
    if not drin.any():
        return []
    punkte = []
    for i in range(3):
        a, b = dreieck[i], dreieck[(i + 1) % 3]
        if a[2] >= NAHEBENE:
            punkte.append(a)
        if (a[2] >= NAHEBENE) != (b[2] >= NAHEBENE):
            t = (NAHEBENE - a[2]) / (b[2] - a[2])
            punkte.append(a + t * (b - a))
    return [np.array([punkte[0], punkte[i], punkte[i + 1]]) for i in range(1, len(punkte) - 1)]


def raster(netze, stufe=4):
    """netze: Liste (Ecken im Kameraraum, Dreiecke, Marke). Gibt das Markenbild (0 = leer) in 1/stufe Auflösung."""
    b, h = BREITE // stufe, HOEHE // stufe
    tiefe = np.zeros((h, b))          # 1/z, größer = näher
    marke = np.zeros((h, b), dtype=np.int16)
    for ecken, dreiecke, nummer in netze:
        nummern = np.broadcast_to(np.asarray(nummer), (len(dreiecke),))
        for d, dreieck in enumerate(dreiecke):
            for teil in _schneide_nah(ecken[dreieck]):
                p = projiziere(teil) / stufe
                x0, y0 = np.floor(p.min(0)).astype(int)
                x1, y1 = np.ceil(p.max(0)).astype(int)
                x0, y0, x1, y1 = max(x0, 0), max(y0, 0), min(x1, b - 1), min(y1, h - 1)
                if x0 > x1 or y0 > y1:
                    continue
                (ax, ay), (bx, by), (cx, cy) = p
                flaeche = (bx - ax) * (cy - ay) - (by - ay) * (cx - ax)
                if abs(flaeche) < 1e-9:
                    continue
                xs = np.arange(x0, x1 + 1) + 0.5
                ys = np.arange(y0, y1 + 1)[:, None] + 0.5
                w0 = ((bx - xs) * (cy - ys) - (by - ys) * (cx - xs)) / flaeche
                w1 = ((cx - xs) * (ay - ys) - (cy - ys) * (ax - xs)) / flaeche
                w2 = 1 - w0 - w1
                innen = (w0 >= 0) & (w1 >= 0) & (w2 >= 0)
                if not innen.any():
                    continue
                inv = w0 / teil[0, 2] + w1 / teil[1, 2] + w2 / teil[2, 2]
                ziel_t = tiefe[y0:y1 + 1, x0:x1 + 1]
                vorn = innen & (inv > ziel_t)
                ziel_t[vorn] = inv[vorn]
                marke[y0:y1 + 1, x0:x1 + 1][vorn] = nummern[d]
    return marke


def _kanten_treffen(e_a, d_a, e_b, d_b):
    """Zahl der Kanten von Netz a, die ein Dreieck von Netz b durchstoßen (Möller-Trumbore)."""
    kanten = np.unique(np.sort(np.concatenate([d_a[:, [0, 1]], d_a[:, [1, 2]], d_a[:, [2, 0]]]), axis=1), axis=0)
    p, q = e_a[kanten[:, 0]], e_a[kanten[:, 1]]
    tri = e_b[d_b]
    t_lo, t_hi = tri.min(1), tri.max(1)
    # Vorauswahl über die Hüllquader
    lo, hi = np.minimum(p, q), np.maximum(p, q)
    nah_k = np.all((hi >= t_lo.min(0)) & (lo <= t_hi.max(0)), axis=1)
    nah_t = np.all((t_hi >= lo[nah_k].min(0)) & (t_lo <= hi[nah_k].max(0)), axis=1) if nah_k.any() else nah_k[:0]
    if not nah_k.any() or not nah_t.any():
        return 0
    p, q, lo, hi = p[nah_k], q[nah_k], lo[nah_k], hi[nah_k]
    tri, t_lo, t_hi = tri[nah_t], t_lo[nah_t], t_hi[nah_t]
    treffer = 0
    for start in range(0, len(p), 256):
        ende = start + 256
        ueber = np.all((hi[start:ende, None, :] >= t_lo[None]) & (lo[start:ende, None, :] <= t_hi[None]), axis=2)
        ik, it = np.nonzero(ueber)
        if not len(ik):
            continue
        o = p[start:ende][ik]
        r = q[start:ende][ik] - o
        v0 = tri[it, 0]
        e1, e2 = tri[it, 1] - v0, tri[it, 2] - v0
        h = np.cross(r, e2)
        det = np.einsum("ij,ij->i", e1, h)
        gut = np.abs(det) > 1e-14
        inv = np.where(gut, 1.0 / np.where(gut, det, 1), 0)
        s = o - v0
        u = inv * np.einsum("ij,ij->i", s, h)
        c = np.cross(s, e1)
        v = inv * np.einsum("ij,ij->i", r, c)
        t = inv * np.einsum("ij,ij->i", e2, c)
        treffer += int(np.sum(gut & (u >= 0) & (v >= 0) & (u + v <= 1) & (t >= 0) & (t <= 1)))
    return treffer


def durchstiche(a, b):
    """a, b: Listen (Ecken, Dreiecke). Zahl der Kante-Dreieck-Durchstiche in beide Richtungen."""
    zahl = 0
    for ea, da in a:
        for eb, db in b:
            zahl += _kanten_treffen(ea, da, eb, db) + _kanten_treffen(eb, db, ea, da)
    return zahl


def abstand(a, b):
    """Kleinster Abstand Ecke-zu-Ecke (Meter im geschrumpften Raum), grobe Luftangabe."""
    kleinster = np.inf
    pa = np.vstack([e for e, _ in a])
    pb = np.vstack([e for e, _ in b])
    for start in range(0, len(pa), 512):
        d = np.linalg.norm(pa[start:start + 512, None, :] - pb[None], axis=2)
        kleinster = min(kleinster, float(d.min()))
    return kleinster
