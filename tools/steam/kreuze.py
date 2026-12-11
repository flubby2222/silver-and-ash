"""Gotische Grabkreuze fuer die Key-Art (Issue #937, Runden 7 bis 9): Steinkreuz mit Dreipass-Enden (kleeblatt), Radkreuz,
Eisenkreuz mit Voluten und Stele, dazu altern() fuer Verwitterung, Moos, Flechten und Rost.

Aus design/proben/steam/key-art-9/szene.py herausgeloest, unveraendert. Jede Bauform gibt einen puffer.Buf zurueck (Spielachsen:
x rechts, y in die Tiefe, z oben; Fuss im Ursprung). Aufstellen am Weg: build_kreuze() in der Szene.

    import kreuze
    b = kreuze.kreuz_rad(np.random.default_rng(1), hoehe=2.0)
    b = kreuze.altern(b, rng, ton=1.0, moos=0.5)
    tris, farben, leuchten = b.arrays()
"""
import math

import numpy as np

from puffer import Buf, fbm


def _rot_buf(b, yaw=0.0, lean=(0.0, 0.0), offset=(0, 0, 0)):
    """Dreht einen Puffer: erst Neigung um x und y (Grad), dann Gier, dann an den Ort setzen."""
    ax, ay = math.radians(lean[0]), math.radians(lean[1])
    Rx = np.array([[1, 0, 0], [0, math.cos(ax), -math.sin(ax)], [0, math.sin(ax), math.cos(ax)]])
    Ry = np.array([[math.cos(ay), 0, math.sin(ay)], [0, 1, 0], [-math.sin(ay), 0, math.cos(ay)]])
    cy_, sy_ = math.cos(yaw), math.sin(yaw)
    Rz = np.array([[cy_, -sy_, 0], [sy_, cy_, 0], [0, 0, 1]])
    R = Rz @ Ry @ Rx
    b.T = [t @ R.T + np.asarray(offset, float) for t in b.T]


STEIN = (96, 90, 102)
STEIN_D = (72, 68, 80)
EISEN = (44, 40, 50)
MOOS = (62, 78, 54)


def _aussen(tris, center):
    """Dreht Dreiecke so, dass ihre Normalen vom Mittelpunkt wegzeigen (fuer konvexe Koerper)."""
    tris = np.asarray(tris, float).reshape(-1, 3, 3)
    n = np.cross(tris[:, 1] - tris[:, 0], tris[:, 2] - tris[:, 0])
    ctr = tris.mean(1) - np.asarray(center, float)
    bad = (n * ctr).sum(1) < 0
    tris[bad] = tris[bad][:, ::-1]
    return tris


def fbox(b, c, size, col, fase=0.045, slant=0.0):
    """Quader mit Fasen an allen Kanten. c = Mitte der Grundflaeche (x, y) und Bodenhoehe z; slant kippt die Oberseite (Bruchkante)."""
    sx, sy, sz = size
    f = min(fase, sx * 0.3, sy * 0.3, sz * 0.3)
    sgn = np.array([[-1, -1], [1, -1], [1, 1], [-1, 1]], float)
    rings = []
    for k, (ins, z) in enumerate(((f, 0.0), (0.0, f), (0.0, sz - f), (f, sz))):
        hx, hy = sx / 2 - ins, sy / 2 - ins
        zz = z + (slant * sgn[:, 0] if k >= 2 else 0.0)
        rings.append(np.stack([sgn[:, 0] * hx, sgn[:, 1] * hy, np.broadcast_to(zz, (4,))], 1) + np.array([c[0], c[1], c[2]]))
    tris = []
    for k in range(3):
        for j in range(4):
            j2 = (j + 1) % 4
            tris += [[rings[k][j], rings[k][j2], rings[k + 1][j2]], [rings[k][j], rings[k + 1][j2], rings[k + 1][j]]]
    tris += [[rings[3][0], rings[3][1], rings[3][2]], [rings[3][0], rings[3][2], rings[3][3]]]
    tris += [[rings[0][0], rings[0][1], rings[0][2]], [rings[0][0], rings[0][2], rings[0][3]]]
    b.add(_aussen(tris, (c[0], c[1], c[2] + sz / 2)), col)


def prisma(b, poly, d, col, fase=0.03, zy=0.0):
    """Platte mit Fasen aus einem sternfoermigen Umriss (x, z); Dicke d entlang y."""
    poly = np.asarray(poly, float)
    cen = poly.mean(0)
    rad = np.linalg.norm(poly - cen, axis=1).mean()
    s = 1.0 - fase / rad
    ins = cen + (poly - cen) * s
    yy = (-d / 2, -d / 2 + fase, d / 2 - fase, d / 2)
    rings = []
    for k, yk in enumerate(yy):
        p = ins if k in (0, 3) else poly
        rings.append(np.stack([p[:, 0], np.full(len(p), yk + zy), p[:, 1]], 1))
    n = len(poly)
    tris = []
    for k in range(3):
        for j in range(n):
            j2 = (j + 1) % n
            tris += [[rings[k][j], rings[k][j2], rings[k + 1][j2]], [rings[k][j], rings[k + 1][j2], rings[k + 1][j]]]
    for k in (0, 3):
        cc = np.array([cen[0], yy[k] + zy, cen[1]])
        for j in range(n):
            tris.append([cc, rings[k][j], rings[k][(j + 1) % n]])
    b.add(_aussen(tris, (cen[0], zy, cen[1])), col)


def lappen(b, cx, cz, r, d, col):
    """Ein Lappen eines Dreipasses: gefaster Zylinder (Achtkant) quer zur Kreuzebene."""
    ys = (-d / 2, -d / 2 + 0.025, d / 2 - 0.025, d / 2)
    b.tube([(cx, y, cz) for y in ys], [r * 0.78, r, r, r * 0.78], n=8, col=col)


def dreipass(b, ex, ez, dx, dz, r, d, col):
    """Dreipass-Ende: Spitzenlappen und zwei Seitenlappen am Ende eines Arms; Ende E, Richtung (dx, dz)."""
    px, pz = -dz, dx
    lappen(b, ex + dx * 0.45 * r, ez + dz * 0.45 * r, r * 0.95, d, col)
    for sg in (-1, 1):
        lappen(b, ex + px * sg * 0.88 * r - dx * 0.1 * r, ez + pz * sg * 0.88 * r - dz * 0.1 * r, r * 0.82, d, col)


def _kopf(b, z_unten, schaft_h, zc_rel, arm, w, d, col):
    """Kopfstueck eines Steinkreuzes: Schaft, Querbalken und je ein Dreipass an den drei freien Armen. z_unten = Unterkante des Schafts."""
    fbox(b, (0, 0, z_unten), (w, d, schaft_h), col)
    zc = z_unten + zc_rel
    fbox(b, (0, 0, zc - w / 2), (2 * arm, d * 0.95, w), col)
    r = w * 0.62
    dreipass(b, 0.0, z_unten + schaft_h, 0.0, 1.0, r, d, col)
    dreipass(b, arm, zc, 1.0, 0.0, r, d, col)
    dreipass(b, -arm, zc, -1.0, 0.0, r, d, col)


def _sockel(b, breit, stufen=3):
    """Gestufter Sockel; gibt die Oberkante zurueck."""
    z = 0.0
    sx, sy = breit, breit * 0.78
    for k in range(stufen):
        h = (0.20, 0.17, 0.15)[k % 3]
        fbox(b, (0, 0, z), (sx, sy, h), STEIN_D if k == 0 else STEIN, fase=0.025)
        z += h
        sx, sy = sx * 0.78, sy * 0.78
    return z


def _truemmer(b, rng, breit, n=3):
    for _ in range(n):
        a = rng.uniform(0, 2 * math.pi)
        r = breit * rng.uniform(0.65, 0.95)
        s = rng.uniform(0.10, 0.2)
        fbox(b, (math.cos(a) * r, math.sin(a) * r * 0.8, -0.02), (s * 1.4, s, s * 0.6), STEIN_D, fase=0.02)


def kreuz_kleeblatt(rng, hoehe=1.9, angebrochen=False):
    """Steinkreuz mit Dreipass an allen drei freien Armen, gestufter Sockel; angebrochen: Schaft bricht schraeg, das Kopfstueck liegt daneben."""
    b = Buf()
    d, w = 0.17, 0.21 * (hoehe / 1.9) ** 0.5
    z0 = _sockel(b, 1.05 * (hoehe / 1.9) ** 0.5)
    arm = hoehe * 0.30
    H = hoehe * 0.86
    if not angebrochen:
        _kopf(b, z0, H, H * 0.70, arm, w, d, STEIN)
    else:
        fbox(b, (0, 0, z0), (w, d, H * 0.42), STEIN, slant=0.09)
        f = Buf()
        _kopf(f, 0.0, H * 0.55, H * 0.42, arm, w, d, STEIN)
        _rot_buf(f, 0.5, (78, 8), (0.95, -0.55, 0.16))
        b.T += f.T; b.C += f.C; b.E += f.E
    _truemmer(b, rng, 0.62, 3 if angebrochen else 2)
    return b


def kreuz_rad(rng, hoehe=2.0):
    """Radkreuz (Nimbus): Steinkreuz mit dickem Ring um die Kreuzung, Armenden auslaufend, gestufter Sockel."""
    b = Buf()
    d, w = 0.18, 0.22
    z0 = _sockel(b, 1.0, stufen=2)
    H = hoehe
    zc = z0 + H * 0.66
    fbox(b, (0, 0, z0), (w, d, H), STEIN)
    arm = H * 0.31
    R = arm * 0.78
    fbox(b, (0, 0, zc - w / 2), (2 * arm, d * 0.95, w), STEIN)
    ring = [(math.sin(a) * R, 0, zc + math.cos(a) * R) for a in np.linspace(0, 2 * math.pi, 17)]
    b.tube(ring, 0.06, 0.085, n=6, col=STEIN, caps=(False, False), ref=(0, 1, 0))
    for sg in (-1, 1):                                               # aufgeweitete Armenden ausserhalb des Rings
        fbox(b, (sg * (arm + 0.03), 0, zc - w * 0.8), (w * 1.1, d, w * 1.6), STEIN)
    fbox(b, (0, 0, z0 + H - 0.01), (w * 1.5, d, w * 1.1), STEIN)  # Kopf
    fbox(b, (0, 0, zc - 0.11), (w * 1.5, d + 0.03, 0.22), STEIN_D, fase=0.02)   # Nabe
    _truemmer(b, rng, 0.55, 2)
    return b


def _volute(b, cx, cz, R, sg, col, tw=0.017):
    """Eisen-Volute (Spirale) mit Mittelpunkt c; sg = Seite."""
    pts = []
    for t in np.linspace(0, 1, 11):
        a = 2 * math.pi * 1.15 * t
        r = R * (1 - 0.78 * t)
        pts.append((cx + sg * math.cos(a + math.pi) * r - sg * R, 0.0, cz + math.sin(a + math.pi) * r))
    b.tube(pts, tw, tw, n=4, col=col, caps=(False, False))


def kreuz_eisen(rng, hoehe=2.0):
    """Schmiedeeisernes Kreuz auf gestuftem Steinfuss: Lilienspitzen, Vierpass-Ring, Voluten, Kugeln, Zierspitzen."""
    b = Buf()
    z0 = _sockel(b, 0.62, stufen=2)
    zc = z0 + hoehe * 0.70
    arm = hoehe * 0.27
    sd = 0.028
    b.tube([(0, 0, z0), (0, 0, z0 + hoehe)], sd, n=6, col=EISEN)
    b.tube([(-arm, 0, zc), (arm, 0, zc)], sd, n=6, col=EISEN)
    ring = [(math.sin(a) * 0.17, 0, zc + math.cos(a) * 0.17) for a in np.linspace(0, 2 * math.pi, 13)]
    b.tube(ring, 0.017, n=4, col=EISEN, caps=(False, False))
    for ex, ez, dx, dz in ((0, z0 + hoehe, 0, 1), (arm, zc, 1, 0), (-arm, zc, -1, 0)):
        px, pz = -dz, dx
        b.cone((ex, 0, ez), 0.05, 0.0, n=4, col=EISEN) if False else None
        tip = (ex + dx * 0.20, 0, ez + dz * 0.20)
        b.tube([(ex, 0, ez), tip], [0.03, 0.0], n=5, col=EISEN, caps=(False, True))                # Mittelspitze
        for sg in (-1, 1):                                                                           # Lilienblaetter
            pts = [(ex + px * sg * s * 0.09 + dx * (0.02 + s * 0.11), 0, ez + pz * sg * s * 0.09 + dz * (0.02 + s * 0.11 - s * s * 0.03))
                   for s in np.linspace(0, 1, 5)]
            b.tube(pts, [0.02, 0.014, 0.012, 0.008, 0.0], n=4, col=EISEN, caps=(False, False))
        b.sphere((ex + dx * 0.04, 0, ez + dz * 0.04), 0.035, 0.035, 0.035, EISEN, n=5, m=3)
    for sg in (-1, 1):                                                                               # Voluten unter dem Querbalken
        _volute(b, sg * (0.05 + 0.1), zc - 0.19, 0.12, sg, EISEN)
        b.sphere((sg * arm * 0.55, 0, zc + 0.12), 0.03, 0.03, 0.03, EISEN, n=5, m=3)
        b.tube([(sg * 0.03, 0, zc - 0.5), (sg * 0.13, 0, zc - 0.43), (sg * 0.2, 0, zc - 0.33)], 0.016, n=4, col=EISEN, caps=(False, False))
    for zz in (0.2, 0.35):                                                                          # Bund am Schaft
        b.tube([(0, 0, z0 + zz), (0, 0, z0 + zz + 0.03)], 0.05, n=6, col=EISEN)
    _truemmer(b, rng, 0.4, 2)
    return b


def kreuz_stele(rng, hoehe=1.8):
    """Spitzbogen-Grabstele mit Kreuz im Relief, gestufter Sockel; angeschlagene Kante."""
    b = Buf()
    d = 0.2
    z0 = _sockel(b, 0.98, stufen=2)
    Hk = hoehe * 0.58
    fbox(b, (0, 0, z0), (0.66, d, Hk), STEIN)
    zt = z0 + Hk
    arc = [(-0.33 + 0.66 * u, zt + 0.52 * math.sin(math.pi * u) ** 0.9 * (1 - abs(2 * u - 1) ** 2.2)) for u in np.linspace(0, 1, 11)]
    prisma(b, [(-0.33, zt - 0.01)] + arc[1:-1] + [(0.33, zt - 0.01)], d, STEIN)
    yv = -d / 2 - 0.012                                                                              # Relief: erhabenes Kreuz mit Dreipass
    fbox(b, (0, yv, zt - 0.62), (0.075, 0.035, 0.78), STEIN_D, fase=0.01)
    fbox(b, (0, yv, zt - 0.14), (0.36, 0.035, 0.075), STEIN_D, fase=0.01)
    for ex, ez in ((0, zt + 0.17), (-0.2, zt - 0.1), (0.2, zt - 0.1)):
        lappen(b, ex, ez, 0.045, 0.035, STEIN_D) if False else None
    _truemmer(b, rng, 0.5, 2)
    return b


def _vierteln(t, c):
    a, bb, cc = t[:, 0], t[:, 1], t[:, 2]
    m01, m12, m20 = (a + bb) / 2, (bb + cc) / 2, (cc + a) / 2
    out = np.stack([np.stack([a, m01, m20], 1), np.stack([m01, bb, m12], 1), np.stack([m20, m12, cc], 1),
                    np.stack([m01, m12, m20], 1)], 1).reshape(-1, 3, 3)
    return out, np.repeat(c, 4, axis=0)


def altern(b, rng, ton=1.0, moos=0.6, tint=(1.0, 1.0, 1.0), stein=True, seed=1):
    """Verwittert einen Puffer: feiner unterteilt, Farbrauschen, dunkler Fuss, Moos unten und auf Oberkanten, Flechten, Lichtkante zum Mond."""
    t, c, _ = b.arrays()
    for _ in range(2 if stein else 1):
        t, c = _vierteln(t, c)
    ctr = t.mean(1)
    nrm = np.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0])
    nrm /= np.linalg.norm(nrm, axis=1)[:, None] + 1e-9
    z = ctr[:, 2]
    n1 = fbm(ctr[:, 0] * 7 + ctr[:, 1] * 5, z * 7, seed, 3)
    n2 = fbm(ctr[:, 0] * 11 - ctr[:, 1] * 9, z * 11 + 3, seed + 9, 3)
    col = c * ton * np.array(tint)[None] * (0.82 + 0.4 * n1)[:, None]
    col *= np.where(z < 0.35, 0.78, 1.0)[:, None]
    if stein:
        pm = moos * (np.clip(1.0 - z / 1.1, 0, 1) * 1.4 + np.where(nrm[:, 2] > 0.4, 0.55, 0.0))
        m = np.clip((pm - n2 * 0.9) * 3.0, 0, 1)[:, None] * 0.8
        mc = np.array(MOOS)[None] * (0.8 + 0.5 * n1)[:, None] * np.array((1.0, 1.05, 0.9))[None]
        col = col * (1 - m) + mc * m
        lich = (rng.uniform(size=len(t)) < 0.05)[:, None]
        col = np.where(lich, np.array((128, 130, 112))[None] * (0.8 + 0.3 * n1)[:, None], col)
    else:
        col = col * (1 + 0.35 * np.clip(n2 - 0.55, 0, 1)[:, None] * np.array((1.6, 0.8, 0.4))[None])       # Rostspuren
    L = np.array((0.12, 1.0, 0.55))
    L /= np.linalg.norm(L)
    rim = np.clip(nrm @ L, 0, 1)
    em = (rim ** 1.5)[:, None] * np.array((0.085, 0.022, 0.022))[None]
    out = Buf()
    out.add(t, np.clip(col, 0, 255), em)
    return out
