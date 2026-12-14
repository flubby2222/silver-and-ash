"""Reitstiefel fuer Figuren: Fuss mit eigener Sohle und Absatz, Schaft mit Knoechelfalten und Rueckennaht, drei Arten
von Schaftrand, Riemen mit Schnallen. Entstanden am Jaeger (Runde 22, Issue #938: "Die Stiefel sind nicht schlecht, aber
noch etwas bare"), gedacht fuer jede Figur mit hohen Stiefeln.

Alle Punkte in Spielachsen (x rechts, y oben, z vorn; Meter). Reines numpy, kein Blender.

    st = SB.stiefel(knoechel, zehe_richtung, knie, huefte, seite=+1, variante="A")
    st["v"], st["f"], st["mat"]   Ecken, Flaechen, Material je Flaeche (SB.MATERIALIEN: leder, sohle, stulpe, riemen, eisen)
    st["rand"]                    Schaftrand (mitte, achse, radius, kipp) fuer kleidung_bausteine.hose_mit_schritt
    st["fuss"]                    Fussrahmen (O, xf, up, zf) und st["schaft"] (Ringe) fuer die Bemalung

Varianten:
  A "Stulpe":     umgeschlagene Stulpe (Innenleder nach aussen, braun), aussen mit Kerbe; Spornriemen ueber dem Rist
                  mit Schnalle aussen.
  B "Schnallen":  gerollter Rand, Kniebund-Riemen unter dem Knie und Knoechelriemen, je mit Schnalle aussen.
  C "Kniekappe":  vorn hoch ueber das Knie gezogener Schild, hinten tiefer ausgeschnitten, gerollter Rand, Riemen
                  unter dem Rand und Spornriemen.
Riemen liegen straff (konvexe Huelle des Querschnitts durch den Stiefel), so springen sie ueber Mulden.
"""
import math

import numpy as np

MATERIALIEN = ("leder", "sohle", "stulpe", "riemen", "eisen")
LEDER, SOHLE, STULPE, RIEMEN, EISEN = range(5)

# Fuss: (z, Unterkante Oberleder = Oberkante Sohle, Oberkante, halbe Breite). Ferse auf dem Absatz (3 cm), Ballen 1,2 cm.
FUSS = [(-0.074, 0.030, 0.096, 0.031), (-0.058, 0.030, 0.110, 0.042), (-0.030, 0.030, 0.114, 0.046),
        (0.000, 0.026, 0.108, 0.046), (0.030, 0.018, 0.100, 0.046), (0.066, 0.012, 0.082, 0.048),
        (0.104, 0.012, 0.066, 0.047), (0.140, 0.013, 0.056, 0.044), (0.166, 0.015, 0.049, 0.040),
        (0.184, 0.017, 0.041, 0.033)]
# Sohle: (z, Unterkante); Absatz hinten bis z = -0.016 (senkrechte Vorderkante), Gelenk hohl, Spitze leicht gehoben
SOHLE_Z = [(-0.081, 0.002), (-0.076, 0.0), (-0.050, 0.0), (-0.022, 0.0), (-0.016, 0.0), (-0.0135, 0.011), (0.010, 0.010),
           (0.040, 0.004), (0.066, 0.0), (0.104, 0.0), (0.140, 0.001), (0.166, 0.004), (0.184, 0.008), (0.192, 0.012)]
WELT = 0.004          # Rahmen: Sohle steht rundum so weit ueber das Oberleder
SOHLE_UEBER = 0.002   # Sohle reicht so weit in das Oberleder (keine Luecke)


def _n(v):
    v = np.asarray(v, float)
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)


class _Netz:
    def __init__(self):
        self.v, self.f, self.mat = [], [], []

    def add(self, p):
        self.v.append(tuple(float(x) for x in p))
        return len(self.v) - 1

    def grid(self, rows, mat, wrap=True, cap0=False, cap1=False, mats=None):
        idx = [[self.add(p) for p in row] for row in rows]
        nc = len(idx[0])
        for r in range(len(idx) - 1):
            for c in range(nc if wrap else nc - 1):
                c2 = (c + 1) % nc
                self.f.append((idx[r][c], idx[r][c2], idx[r + 1][c2], idx[r + 1][c]))
                self.mat.append(mats[r] if mats is not None else mat)
        for cap, row in ((cap0, idx[0]), (cap1, idx[-1])):
            if cap:
                ctr = self.add(np.mean([self.v[i] for i in row], 0))
                for c in range(nc):
                    self.f.append((row[c], row[(c + 1) % nc], ctr))
                    self.mat.append(mat)
        return idx

    def quader(self, c, ex, ey, ez, mat):
        c = np.asarray(c, float)
        i = [self.add(c + ex * sx + ey * sy + ez * sz) for sx in (-1, 1) for sy in (-1, 1) for sz in (-1, 1)]
        for f in ((0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)):
            self.f.append(tuple(i[k] for k in f))
            self.mat.append(mat)


def ring_rahmen(d, seite):
    """(vorn, aussen) senkrecht zu d; aussen zeigt bei seite=+1 nach +x."""
    d = _n(d)
    f = _n(np.array((0.0, 0.0, 1.0)) - d * d[2])
    return f, seite * np.cross(d, f)


def ring(mitte, d, seite, phi, radius, kipp=0.0, ab=None):
    """phi in Grad (0 vorn, +90 aussen, 180 hinten); radius je Punkt; kipp hebt vorn; ab (je Punkt) senkt entlang d."""
    f, a = ring_rahmen(d, seite)
    p = np.radians(np.asarray(phi, float))
    r = np.broadcast_to(np.asarray(radius, float), p.shape)
    h = kipp * np.cos(p) - (0.0 if ab is None else np.asarray(ab, float))
    return np.asarray(mitte, float)[None] + (np.cos(p)[:, None] * f + np.sin(p)[:, None] * a) * r[:, None] + _n(d)[None] * h[:, None]


def _fuss_ring(yb, yt, w):
    h = yt - yb
    return [(w * 0.86, yb), (w * 1.0, yb + 0.010), (w * 0.98, yb + 0.012 + 0.30 * h), (w * 0.80, yt - 0.22 * h),
            (w * 0.38, yt), (-w * 0.38, yt), (-w * 0.80, yt - 0.22 * h), (-w * 0.98, yb + 0.012 + 0.30 * h),
            (-w * 1.0, yb + 0.010), (-w * 0.86, yb)]


def _fuss_bei(z):
    zs = [r[0] for r in FUSS]
    return tuple(float(np.interp(z, zs, [r[k] for r in FUSS])) for k in (1, 2, 3))


# ---------------------------------------------------------------------------------------------------------------------------
# Straffe Riemen: Querschnitt des Stiefels in einer Ebene, konvexe Huelle, gleichmaessig neu abgetastet
# ---------------------------------------------------------------------------------------------------------------------------
def _dreiecke(V, F):
    T = []
    for f in F:
        for k in range(1, len(f) - 1):
            T.append((f[0], f[k], f[k + 1]))
    V = np.asarray(V, float)
    T = np.asarray(T, int)
    return V[T[:, 0]], V[T[:, 1]], V[T[:, 2]]


def _strahl(A, B, C, o, d):
    """Kleinster Treffer t >= 0 des Strahls o + t d mit den Dreiecken (A, B, C); None ohne Treffer."""
    e1, e2 = B - A, C - A
    p = np.cross(d[None], e2)
    det = (e1 * p).sum(1)
    ok = np.abs(det) > 1e-12
    inv = np.where(ok, 1.0 / np.where(ok, det, 1.0), 0.0)
    s = o[None] - A
    u = (s * p).sum(1) * inv
    q = np.cross(s, e1)
    v = (q * d[None]).sum(1) * inv
    t = (q * e2).sum(1) * inv
    m = ok & (u >= 0) & (v >= 0) & (u + v <= 1) & (t > 0)
    return float(t[m].min()) if m.any() else None


def _huelle(P):
    """Konvexe Huelle 2D (monotone Kette), gegen den Uhrzeigersinn."""
    pts = sorted(set(map(tuple, np.round(P, 7))))
    if len(pts) < 3:
        return np.array(pts)

    def kreuz(o, a, b):
        return (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0])
    lo, hi = [], []
    for p in pts:
        while len(lo) >= 2 and kreuz(lo[-2], lo[-1], p) <= 0:
            lo.pop()
        lo.append(p)
    for p in reversed(pts):
        while len(hi) >= 2 and kreuz(hi[-2], hi[-1], p) <= 0:
            hi.pop()
        hi.append(p)
    return np.array(lo[:-1] + hi[:-1])


def straff_umlegen(V, F, mitte, e1, e2, n=28, abstand=0.0012, strahlen=72, start=None):
    """Straffer Ring um das Netz (V, F) in der Ebene durch `mitte` mit den Richtungen e1, e2: (P, N), n Punkte.
    start (Richtung in der Ebene): dort liegt Punkt 0 (z. B. die Schnalle)."""
    A, B, C = _dreiecke(V, F)
    mitte = np.asarray(mitte, float)
    e1, e2 = _n(e1), _n(e2)
    pts = []
    for th in np.linspace(0, 2 * math.pi, strahlen, endpoint=False):
        r = e1 * math.cos(th) + e2 * math.sin(th)
        o = mitte + r * 0.4
        t = _strahl(A, B, C, o, -r)
        if t is not None:
            q = o - r * t - mitte
            pts.append((q @ e1, q @ e2))
    H = _huelle(np.array(pts))
    L = np.r_[0, np.cumsum(np.linalg.norm(np.diff(np.vstack([H, H[:1]]), axis=0), axis=1))]
    s0 = 0.0
    if start is not None:
        w = math.atan2(np.asarray(start) @ e2, np.asarray(start) @ e1)
        ang = np.arctan2(H[:, 1], H[:, 0])
        s0 = L[int(np.argmin(np.abs(np.angle(np.exp(1j * (ang - w))))))]
    s = (s0 + np.linspace(0, L[-1], n, endpoint=False)) % L[-1]
    H2 = np.vstack([H, H[:1]])
    Q = np.stack([np.interp(s, L, H2[:, 0]), np.interp(s, L, H2[:, 1])], 1)
    T = np.roll(Q, -1, 0) - np.roll(Q, 1, 0)
    N2 = _n(np.stack([T[:, 1], -T[:, 0]], 1))                  # gegen den Uhrzeigersinn: aussen rechts der Laufrichtung
    Q = Q + N2 * abstand
    P = mitte[None] + Q[:, :1] * e1[None] + Q[:, 1:] * e2[None]
    N = _n(N2[:, :1] * e1[None] + N2[:, 1:] * e2[None])
    return P, N


def riemen(netz, P, N, breite, dicke, mat=RIEMEN, geschlossen=True):
    """Flaches Band auf der Flaeche (Unterseite auf P, Normale N)."""
    P, N = np.asarray(P, float), _n(N)
    T = (np.roll(P, -1, 0) - np.roll(P, 1, 0)) if geschlossen else np.gradient(P, axis=0)
    S = _n(np.cross(N, _n(T)))
    h = 0.5 * breite
    rows = [[p - s * h, p + s * h, p + s * h + nn * dicke, p - s * h + nn * dicke] for p, nn, s in zip(P, N, S)]
    if geschlossen:
        rows = rows + rows[:1]
        idx = netz.grid(rows, mat, wrap=True)
        # letzte Reihe = erste: Ecken verschmelzen, damit der Ring geschlossen ist
        alt, neu = idx[-1], idx[0]
        ersatz = dict(zip(alt, neu))
        netz.f = [tuple(ersatz.get(i, i) for i in f) for f in netz.f]
    else:
        netz.grid(rows, mat, wrap=True, cap0=True, cap1=True)


def schnalle(netz, mitte, normale, laengs, quer_halb=0.012, laengs_halb=0.010, stab=0.0016, mat=EISEN):
    """Rechteckiger Rahmen (4 Stege) mit Dorn, flach auf dem Riemen; laengs = Laufrichtung des Riemens."""
    n, t = _n(normale), _n(laengs)
    a = _n(np.cross(n, t))
    c = np.asarray(mitte, float) + n * stab
    for sx in (-1, 1):
        netz.quader(c + t * sx * laengs_halb, t * stab, a * (quer_halb + stab), n * stab, mat)
    for sy in (-1, 1):
        netz.quader(c + a * sy * quer_halb, t * (laengs_halb - stab), a * stab, n * stab, mat)
    netz.quader(c + n * stab * 0.8, t * (laengs_halb + stab * 0.5), a * stab * 0.6, n * stab * 0.6, mat)


# ---------------------------------------------------------------------------------------------------------------------------
# Stiefel
# ---------------------------------------------------------------------------------------------------------------------------
def stiefel(knoechel, zehe, knie, huefte, seite=1, variante="A", ns=14):
    up = np.array((0.0, 1.0, 0.0))
    ank, knie, huefte = (np.asarray(x, float) for x in (knoechel, knie, huefte))
    zf = _n(np.asarray(zehe, float))
    xf = np.cross(up, zf)
    O = np.array((ank[0], 0.0, ank[2]))

    def welt(x, y, z):
        return O + xf * x + up * y + zf * z

    nz = _Netz()
    # ---- Oberleder des Fusses
    rows = [[welt(x, y, z) for (x, y) in _fuss_ring(yb, yt, w)] for (z, yb, yt, w) in FUSS]
    i = nz.grid(rows, LEDER)
    for r, cz, ty in ((0, -0.081, 0.064), (len(rows) - 1, 0.191, 0.028)):
        ctr = nz.add(welt(0.0, ty, cz))
        row = i[r]
        for c in range(len(row)):
            a_, b_ = row[c], row[(c + 1) % len(row)]
            nz.f.append((b_, a_, ctr) if r == 0 else (a_, b_, ctr))
            nz.mat.append(LEDER)
    # ---- Sohle mit Rahmen und Absatz (eigene Schale)
    srows = []
    for z, yb in SOHLE_Z:
        ob, _, w = _fuss_bei(min(max(z, FUSS[0][0]), FUSS[-1][0]))
        W = w * 1.0 + WELT
        if z < FUSS[0][0]:
            W *= 0.78
        if z > FUSS[-1][0]:
            W *= 0.70
        yt = ob + SOHLE_UEBER
        b = 0.0035
        srows.append([welt(x, y, z) for (x, y) in ((W, yt), (W, yb + b), (W - b, yb), (-W + b, yb), (-W, yb + b), (-W, yt))])
    nz.grid(srows, SOHLE, cap0=True, cap1=True)

    # ---- Schaft
    sh = _n(knie - ank)
    th = _n(huefte - knie)
    phi = np.arange(ns) * 360.0 / ns
    vorn = np.maximum(0, np.cos(np.radians(phi))) ** 2
    naht = (np.abs(((phi - 180.0 + 180) % 360) - 180) < 1e-6) * 0.0015   # Rueckennaht als feiner Grat
    kipp = {"A": 0.018, "B": 0.016, "C": 0.050}[variante]
    rand_r = {"A": 0.083, "B": 0.082, "C": 0.086}[variante]
    rand_c = knie + th * ({"A": 0.075, "B": 0.070, "C": 0.068}[variante])
    schaft = [(ank - up * 0.030, sh, 0.050 + 0 * vorn, 0.0),
              (ank + up * 0.024, sh, 0.054 + 0.004 * vorn, 0.0),         # Knoechelfalten (Ziehharmonika) vorn
              (ank + sh * 0.046, sh, 0.055 - 0.003 * vorn, 0.0),
              (ank + sh * 0.068, sh, 0.055 + 0.003 * vorn, 0.0),
              (ank + sh * 0.092, sh, 0.055 - 0.002 * vorn, 0.0),
              (ank + sh * 0.20, sh, 0.060, 0.0),
              (knie - sh * 0.17, sh, 0.064, 0.0),
              (knie - sh * 0.08, sh, 0.068, 0.0),
              (knie + th * 0.01, _n(sh + th), 0.074, kipp * 0.3),
              (rand_c, th, rand_r, kipp)]
    srings = [ring(c, d, seite, phi, r + (naht if 0 < k < len(schaft) - 1 else 0), kipp=kp)
              for k, (c, d, r, kp) in enumerate(schaft)]
    rand_info = {"mitte": rand_c, "achse": th, "radius": rand_r, "kipp": kipp}
    stulpe_info = None
    if variante == "A":
        # Rand rollt nach aussen und faellt als Stulpe herab; vorn 8,5 cm, seitlich 7 cm, aussen eine Kerbe
        aussen = np.radians(phi - 90.0)
        lang = 0.070 + 0.015 * np.cos(np.radians(phi)) ** 2 + 0.004 * (np.cos(np.radians(phi)) < 0)
        kerbe = 0.030 * np.maximum(0, np.cos(aussen * 4.0)) ** 2 * (np.abs(np.angle(np.exp(1j * aussen))) < math.pi / 8)
        lang = lang - kerbe
        oben = ring(rand_c + th * 0.006, th, seite, phi, rand_r + 0.006, kipp=kipp)
        mitte_ = ring(rand_c, th, seite, phi, rand_r + 0.010, kipp=kipp, ab=0.35 * lang)
        unten = ring(rand_c, th, seite, phi, rand_r + 0.014, kipp=kipp, ab=lang)
        zurueck = ring(rand_c, th, seite, phi, rand_r - 0.004, kipp=kipp, ab=lang + 0.003)
        idx = nz.grid(srings, LEDER)
        jdx = nz.grid([srings[-1], oben, mitte_, unten, zurueck], STULPE)
        stulpe_info = {"lang": lang, "phi": phi}
    else:
        rolle = [ring(rand_c + th * 0.004, th, seite, phi, rand_r + 0.004, kipp=kipp),
                 ring(rand_c - th * 0.010, th, seite, phi, rand_r + 0.005, kipp=kipp),
                 ring(rand_c - th * 0.015, th, seite, phi, rand_r - 0.002, kipp=kipp)]
        idx = nz.grid(srings, LEDER)
        nz.grid([srings[-1]] + rolle, LEDER)    # eigenes Gitter: als ein Rohr mit Umschlag zerfiel die UV-Abwicklung
    leder_v, leder_f = list(nz.v), list(nz.f)

    # ---- Riemen und Schnallen (straff um den fertigen Stiefel gelegt)
    def schaft_riemen(k, s, breite=0.016, dicke=0.003, tilt=0.0):
        c0, d0, _, _ = schaft[k]
        c1, d1, _, _ = schaft[k + 1]
        c = c0 + (c1 - c0) * s
        d = _n(d0 + (d1 - d0) * s)
        f, a = ring_rahmen(d, seite)
        f2 = _n(f + d * tilt)
        P, N = straff_umlegen(leder_v, leder_f, c, f2, a, n=28, start=a)
        riemen(nz, P, N, breite, dicke)
        T = P[1] - P[-1]
        schnalle(nz, P[0] + N[0] * dicke, N[0], T)
        # Zunge: ein Stueck Riemen ueber die Schnalle hinaus
        Pz = P[[-3, -2, -1, 0, 1, 2]] + N[[-3, -2, -1, 0, 1, 2]] * dicke
        riemen(nz, Pz[2:], N[[-1, 0, 1, 2]], breite * 0.9, dicke * 0.8, geschlossen=False)
        return c

    def sporn_riemen(dicke=0.003, breite=0.014):
        # ueber den Rist vor dem Knoechel, unter dem hohlen Gelenk durch; Ebene schraeg (oben weiter hinten)
        c = welt(0.0, 0.060, 0.004)
        e_hoch = _n(up * 1.0 - zf * 0.38)
        P, N = straff_umlegen(leder_v, leder_f, c, xf * seite, e_hoch, n=30, start=xf * seite)
        riemen(nz, P, N, breite, dicke)
        T = P[1] - P[-1]
        schnalle(nz, P[0] + N[0] * dicke, N[0], T, quer_halb=0.010, laengs_halb=0.008)
        Pz = P[[-1, 0, 1, 2]] + N[[-1, 0, 1, 2]] * dicke
        riemen(nz, Pz, N[[-1, 0, 1, 2]], breite * 0.9, dicke * 0.8, geschlossen=False)

    riemen_info = []
    if variante == "A":
        sporn_riemen()
        riemen_info.append("sporn")
    elif variante == "B":
        riemen_info.append(schaft_riemen(7, 0.5))
        riemen_info.append(schaft_riemen(3, 0.5, breite=0.013))
    else:
        riemen_info.append(schaft_riemen(8, 0.35))
        sporn_riemen()
    return {"v": nz.v, "f": nz.f, "mat": nz.mat, "rand": rand_info, "fuss": (O, xf, up, zf),
            "schaft": schaft, "stulpe": stulpe_info, "seite": seite, "variante": variante}
