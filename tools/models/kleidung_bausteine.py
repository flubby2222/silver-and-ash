"""Kleidung fuer Figuren: Hose mit Schritt (ein geschlossenes Netz fuer Becken und beide Beine). Entstanden am Jaeger
(Runde 22, Issue #938: "Es sieht aus, als haette der Charakter keinen Schritt"), gedacht fuer jede Figur mit Hose.

Alle Punkte in Spielachsen (x rechts, y oben, z vorn; Meter). Reines numpy, kein Blender.

Aufbau (Hosen-Topologie):
- Becken: Ringe mit 2n-2 Ecken um den Rumpf (oben im Rumpf versteckt, darunter knapp ausserhalb), dann zwei
  Uebergangsringe zum Schrittring.
- Schrittring: die oberen Ringe beider Beine teilen sich die innerste Ecke C (der Schrittpunkt, tiefer als die Huefte);
  vorn und hinten schliesst je ein Dreieck (Beinring rechts, Beinring links, C). Damit trennen sich die Beine sichtbar
  unter dem Becken statt als Roehren aus dem Rumpf zu kommen.
- Beine: Ringe entlang Huefte -> Knie, oben waagerecht, unten senkrecht zur Beinachse. Reithose: aussen ausgestellt,
  vorn etwas voller, Zugfalten vom Schritt schraeg zur Innenseite des Oberschenkels.
- Ende im Stiefel: Stoffstau ueber dem Schaftrand (Wulst, der den Rand leicht ueberhaengt, mit Wellen), darunter
  verschwindet das Bein im Schaft und endet mit einer Kappe.

Beispiel (design/proben/grafik/jaeger-key-art/runde-22/jaeger22.py):
    h = KB.hose_mit_schritt(HIP_R, HIP_L, KNEE_R, KNEE_L, rumpf, rand_r=stiefel_r["rand"], rand_l=stiefel_l["rand"])
    finish_multi("leg_hose", h["v"], h["f"], [0] * len(h["f"]), [TROUSER], [BRIGHT])
rumpf(y, alpha) liefert den Abstand der Rumpfoberflaeche von der Koerperachse (x = z = 0) in Richtung alpha
(0 = vorn, +pi/2 = rechts), alpha als Array.
"""
import math

import numpy as np


def _n(v):
    v = np.asarray(v, float)
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)


def _sst(a, b, x):
    t = np.clip((np.asarray(x, float) - a) / (b - a), 0.0, 1.0)
    return t * t * (3 - 2 * t)


def _rahmen(d, seite):
    """Ring-Rahmen fuer die Achse d: (vorn, aussen); aussen zeigt bei seite=+1 nach +x, bei -1 nach -x."""
    d = _n(d)
    f = _n(np.array((0.0, 0.0, 1.0)) - d * d[2])
    return f, seite * np.cross(d, f)


def ring(mitte, d, seite, phi, radius, kipp=0.0):
    """Punkte eines Rings: phi (Grad, Array) 0 = vorn, +90 = aussen, 180 = hinten, -90 = innen; radius je Punkt;
    kipp hebt vorn um kipp*cos(phi) entlang d (Stiefelrand: vorn hoeher)."""
    f, a = _rahmen(d, seite)
    p = np.radians(phi)
    r = np.broadcast_to(np.asarray(radius, float), p.shape)
    return (np.asarray(mitte, float)[None] + (np.cos(p)[:, None] * f + np.sin(p)[:, None] * a) * r[:, None]
            + _n(d)[None] * (kipp * np.cos(p))[:, None])


def hose_mit_schritt(huefte_r, huefte_l, knie_r, knie_l, rumpf, rand_r=None, rand_l=None, n=16, schritt_y=0.862,
                     schritt_ring_y=0.905, bein_y=(0.855, 0.80, 0.745, 0.69), radien=(0.090, 0.088, 0.083, 0.077, 0.071),
                     becken=((1.050, -0.006), (1.025, 0.003), (1.000, 0.006), (0.970, 0.007)),
                     ausstellen=0.010, vorn_voll=0.004, sitz=0.012, zugfalten=0.005, stau=0.006, ende_tief=0.055):
    """Hose als ein geschlossenes Netz. Rueckgabe dict:
    v (Liste Punkte), f (Flaechen, Vierecke und Dreiecke), teil (je Ecke 0 Becken, 1 rechtes Bein, -1 linkes Bein),
    schritt (Punkt C), achsen {+1/-1: (huefte, knie)}, stau {+1/-1: (Randmitte, Achse)} fuer die Bemalung.

    rand_r / rand_l: Stiefelrand je Seite als dict mitte, achse, radius, kipp (Ringpunkt = mitte + radial*radius
    + achse*kipp*cos(phi)); ohne Rand endet das Bein bei der letzten Hoehe in bein_y mit einer Kappe.
    becken: (y, Abstand zur Rumpfoberflaeche) von oben; der oberste Ring liegt im Rumpf (unter dem Guertel versteckt).
    """
    phi = -90.0 + np.arange(n) * 360.0 / n                       # k = 0: innen (Schrittpunkt), k = n/4: vorn
    V, F, teil = [], [], []

    def add(p, t):
        V.append(tuple(float(x) for x in p))
        teil.append(t)
        return len(V) - 1

    seiten = {+1: (np.asarray(huefte_r, float), np.asarray(knie_r, float), rand_r),
              -1: (np.asarray(huefte_l, float), np.asarray(knie_l, float), rand_l)}

    def achse_bei(s, y):
        A, K, _ = seiten[s]
        return A + (K - A) * (A[1] - y) / (A[1] - K[1])

    def richtung_bei(s, y):
        A, K, _ = seiten[s]
        b = _sst(schritt_ring_y, 0.78, y)
        return _n(np.array((0.0, 1.0, 0.0)) * (1 - b) + _n(A - K) * b)

    # ---- Schrittring: je Bein ein Ring, innen zum Schrittpunkt abgesenkt, die innerste Ecke liegt auf x = 0
    C = np.array((0.0, schritt_y, 0.5 * (achse_bei(1, schritt_ring_y)[2] + achse_bei(-1, schritt_ring_y)[2])))
    innen = np.maximum(0.0, -np.sin(np.radians(phi)))
    schritt_ringe = {}
    for s in (1, -1):
        c = achse_bei(s, schritt_ring_y)
        r = radien[0] + (abs(c[0]) - radien[0]) * innen ** 2
        r = r + vorn_voll * np.maximum(0, np.cos(np.radians(phi))) + 0.4 * ausstellen * np.maximum(0, np.sin(np.radians(phi))) ** 2
        P = ring(c, np.array((0.0, 1.0, 0.0)), s, phi, r)
        P[:, 1] -= (schritt_ring_y - schritt_y) * innen ** 2
        P[0] = C
        schritt_ringe[s] = P

    # ---- Becken: Ecke j <-> (Seite, k): rechts k = 1..n-1, dann links k = n-1..1 (einmal rundum)
    zuordnung = [(1, k) for k in range(1, n)] + [(-1, k) for k in range(n - 1, 0, -1)]
    J = np.array([schritt_ringe[s][k] for s, k in zuordnung])
    alpha = np.arctan2(J[:, 0], J[:, 2])
    dirs = np.stack([np.sin(alpha), np.zeros_like(alpha), np.cos(alpha)], 1)

    def rumpf_ring(y, ab):
        r = np.asarray(rumpf(y, alpha), float) + ab
        return np.array((0.0, y, 0.0))[None] + dirs * r[:, None]

    reihen = [rumpf_ring(y, ab) for y, ab in becken]
    T = reihen[-1]
    for t in (2.0 / 3.0, 1.0 / 3.0):                             # Uebergang Rumpf -> Schrittring, Sitz und Vorderteil voller
        w = float(_sst(0.0, 1.0, t))
        P = J * (1 - w) + T * w
        bauch = math.sin(math.pi * t)
        r_aus = (sitz * np.maximum(0, -np.cos(alpha)) ** 1.5 + 0.5 * vorn_voll * np.maximum(0, np.cos(alpha))
                 + 0.004 * np.abs(np.sin(alpha))) * bauch
        P = P + dirs * r_aus[:, None]
        reihen.append(P)
    reihen.append(J)
    m = len(zuordnung)
    idx = [[add(p, 0) for p in R] for R in reihen]
    for a in range(len(idx) - 1):
        for j in range(m):
            j2 = (j + 1) % m
            F.append((idx[a][j], idx[a][j2], idx[a + 1][j2], idx[a + 1][j]))
    mitte_oben = add(np.mean(reihen[0], 0), 0)
    for j in range(m):
        F.append((idx[0][(j + 1) % m], idx[0][j], mitte_oben))
    unten = idx[-1]
    ic = add(C, 0)
    pos = {zuordnung[j]: unten[j] for j in range(m)}
    F.append((pos[(-1, 1)], pos[(1, 1)], ic))                     # vorn
    F.append((pos[(1, n - 1)], pos[(-1, n - 1)], ic))             # hinten

    # ---- Beine
    stau_info = {}
    for s in (1, -1):
        A, K, rand = seiten[s]
        oben = [ic] + [pos[(s, k)] for k in range(1, n)]
        reihen_b = []
        for i, y in enumerate(bein_y):
            c = achse_bei(s, y)
            d = richtung_bei(s, y)
            r = np.full(n, radien[i + 1])
            hoch = float(_sst(0.69, 0.80, y) * (1 - _sst(0.83, 0.90, y)))
            r = r + (0.004 + ausstellen * hoch) * np.maximum(0, np.sin(np.radians(phi))) ** 2      # Reithose: aussen weit
            r = r + vorn_voll * np.maximum(0, np.cos(np.radians(phi)))
            # Zugfalten vom Schritt schraeg nach vorn-innen: Grat wandert mit sinkender Hoehe von innen nach vorn
            q = float(np.clip((schritt_ring_y - y) / 0.17, 0, 1))
            mitte_f = -90.0 + 75.0 * q
            dphi = np.radians(phi - mitte_f)
            grat = np.maximum(0, np.cos(2.2 * dphi)) ** 2 * (np.abs(dphi) < math.pi / 2.2)
            r = r + zugfalten * (1 - q) ** 0.7 * grat * (1 if i % 2 == 0 else 0.6)
            reihen_b.append(ring(c, d, s, phi, r))
        if rand is not None:
            rc, ra, rr, rk = (np.asarray(rand["mitte"], float), _n(rand["achse"]), float(rand["radius"]),
                              float(rand.get("kipp", 0.0)))
            wellen = np.cos(np.radians(3 * phi) + (0.7 if s > 0 else 2.1))
            for h, dr, wel in ((0.045, -0.010, -0.4), (0.024, stau, 1.0), (0.009, 0.0, 0.5), (-0.010, -0.011, 0.0),
                               (-ende_tief, -0.017, 0.0)):
                r = rr + dr + stau * 0.45 * wel * wellen
                reihen_b.append(ring(rc + ra * h, ra, s, phi, r, kipp=rk))
            stau_info[s] = (rc, ra, rr, rk)
        rows = [oben] + [[add(p, s) for p in R] for R in reihen_b]
        for a in range(len(rows) - 1):
            for k in range(n):
                k2 = (k + 1) % n
                F.append((rows[a][k], rows[a][k2], rows[a + 1][k2], rows[a + 1][k]))
        ende = add(np.mean(reihen_b[-1], 0) - (_n(rand["achse"]) * 0.006 if rand is not None else 0), s)
        for k in range(n):
            F.append((rows[-1][(k + 1) % n], rows[-1][k], ende))
    return {"v": V, "f": F, "teil": np.array(teil), "schritt": C,
            "achsen": {s: (seiten[s][0], seiten[s][1]) for s in (1, -1)}, "stau": stau_info,
            "schritt_ring_y": schritt_ring_y}
