"""Probestueck zu Issue #1377, Runde 3: Armbrust-Skelett sparsam und kraeftig (ausserhalb des Spiels).

Auftrag nach der Abnahme des Kiefers ("Ja, Kiefer passt", 2026-12-23): Kiefer bleibt in Form, Sitz und Gelenk
(tools/models/schaedel_bausteine.py, unterkiefer unveraendert). Neu:
  - Haltungen, Gelenke und Hoehe genau wie im Spiel (POSE aus tools/models/crossbow_skeleton.py), dadurch kurzer Hals.
  - Kraeftige Knochen aus wenigen Dreiecken: Rippenpaare als ein durchgehendes Band mit flacher Aussenseite, Wirbelsaeule
    als ein Rohr mit Wirbelwuelsten, Kappen ohne Spitze. Keine Dornen.
  - Haende als gebogenes Band um den Griff, Finger gemalt (Feld "finger"); dasselbe Feld traegt die Fussstrahlen.
  - Koecher liegt am Ruecken an, Bandelier fuehrt von ihm ueber die Schulter zum Guertel.
Schaedel-Malerei stammt aus skelett_anatomisch.py (Runde 2), Armbrust-Masse und Palette aus crossbow_skeleton.py.

Aufruf:
  "D:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python-exit-code 1 --python <dieses Skript>
Ausgabe nach modelle/ (oder SKELETT_OUT): runde3_rest und runde3_announce, je .glb und .png.
"""

import os
import sys

MYDIR = os.path.dirname(os.path.abspath(__file__))
R2 = os.path.join(MYDIR, "skelett_anatomisch.py")
_src2 = open(R2, encoding="utf-8").read().rstrip()
assert _src2.endswith("main()")
exec(compile(_src2[:-len("main()")], R2, "exec"), globals())
import bmesh  # noqa: E402

OUT = os.environ.get("SKELETT_OUT") or os.path.join(MYDIR, "modelle")
RICHTWERT = 1200          # G1: normaler Gegner 800 bis 1200 Dreiecke
MUND = {"rest": 0, "announce": 4}        # Grad; weiter offen zieht die untere Zahnreihe von vorn zum Grinsen hoch

FINGER_PX = {"finger": (64, 80, 96, 96)}     # frueher "chain", im Modell unbenutzt
UV.update(rects_from_pixels(FINGER_PX, 128))


# --- Sparsame Koerper: ebene Kappen (n - 2 Dreiecke statt n), eigene UV-Stuetzstellen --------------------------------

def haut(p, rings, rect, us=None, vs=None, dunkel=None, closed=False, pol=None):
    """Ringe gleicher Eckenzahl zu einem geschlossenen Koerper. us: n + 1 Stellen rundherum, vs: je Ring eine Stelle (0..1).
    dunkel: (Rechteck, Seiten) - diese Seiten und die erste Kappe zeigen einfarbig die Mitte dieses Rechtecks."""
    n, m = len(rings[0]), len(rings)
    us = us or [k / n for k in range(n + 1)]
    if vs is None:
        mitten = [sum(r, V(0, 0, 0)) / n for r in rings]
        weg = [0.0]
        for a, b in zip(mitten, mitten[1:] + ([mitten[0]] if closed else [])):
            weg.append(weg[-1] + (b - a).length)
        vs = [w / weg[-1] for w in weg]
    x0, y0, x1, y1 = p.rects[rect]
    uv = lambda k, i: (x0 + (x1 - x0) * us[k], y0 + (y1 - y0) * vs[i])       # noqa: E731
    verts = [[p.bm.verts.new(G(q - p.pivot)) for q in ring] for ring in rings]
    faces = []
    mitte = None
    if dunkel:
        a0, b0, a1, b1 = p.rects[dunkel[0]]
        mitte = ((a0 + a1) / 2, (b0 + b1) / 2)
    for i in range(m if closed else m - 1):
        j = (i + 1) % m
        for k in range(n):
            q = [mitte] * 4 if dunkel and k in dunkel[1] else [uv(k, i), uv(k + 1, i), uv(k + 1, i + 1), uv(k, i + 1)]
            faces.append(p._face((verts[i][k], verts[i][(k + 1) % n], verts[j][(k + 1) % n], verts[j][k]), q))
    if not closed:
        faces.append(p._face(list(reversed(verts[0])), [mitte] * n if dunkel else [uv(k, 0) for k in reversed(range(n))]))
        if pol is None:
            faces.append(p._face(verts[-1], [uv(k, m - 1) for k in range(n)]))
        else:                                                                  # letzte Kappe als flache Kuppel
            o = p.bm.verts.new(G(pol - p.pivot))
            faces += [p._face((verts[-1][k], verts[-1][(k + 1) % n], o), [uv(k, m - 1), uv(k + 1, m - 1), uv(k, m - 1)]) for k in range(n)]
    bmesh.ops.recalc_face_normals(p.bm, faces=faces)


def rohr(p, pts, rad, rect="bone", sides=4, ref=(0, 1, 0), vs=None, closed=False):
    """Knochen durch pts. rad je Punkt: Zahl oder (halbe Breite, Seite gegen ref, Seite zu ref). sides=3: flache Seite zu ref."""
    c = [V(*q) for q in pts]
    sh = [(r, r, r) if np.isscalar(r) else r for r in rad]
    haut(p, tube(c, sh, sides, ref_up=V(*ref)), rect, vs=vs, closed=closed)


def band(p, ringe, rect="finger"):
    """Flaches Band (Hand, Fuss). Ring = (Mitte, halbe Breite als Vektor, halbe Dicke als Vektor); die Breite traegt u."""
    rings = [[c - w + t, c + w + t, c + w - t, c - w - t] for c, w, t in ((V(*a), V(*b), V(*d)) for a, b, d in ringe)]
    haut(p, rings, rect, us=[0.0, 1.0, 1.0, 0.0, 0.0])


# --- Koerper: Gelenke wie im Spiel -----------------------------------------------------------------------------------

def rumpf(p):
    # Wirbelsaeule: ein Rohr, flache Seite vorn, Grat hinten; Wuelste = Wirbel, Einschnuerungen = Bandscheiben (dunkel)
    linie = np.array([(0.90, -0.030), (0.99, -0.030), (1.10, -0.030), (1.22, -0.052), (1.40, -0.062), (1.50, -0.045)])
    z = lambda y: float(np.interp(y, linie[:, 0], linie[:, 1]))              # noqa: E731
    pts, rad, vs = [(0, 0.900, z(0.90)), (0, 1.000, z(1.0))], [0.020, 0.052], [0.10, 0.45]
    for y in (1.055, 1.125):                                                 # Lende, frei sichtbar
        pts += [(0, y - 0.030, z(y)), (0, y, z(y))]
        rad += [0.030, 0.050]
        vs += [0.0, 0.45]
    pts += [(0, 1.50, z(1.50))]
    rad += [0.032]
    vs += [0.9]
    rohr(p, pts, rad, "bone_dark", 3, ref=(0, 0, 1), vs=vs)
    # Rippen: ein Band je Paar von Knorpel zu Knorpel, hinten auf der Wirbelsaeule; unten laufen sie als Bogen auseinander
    for i, (y, w, fx, fy, fz) in enumerate(RIPPEN):
        halb = [(fx, y + fy, fz), (w * 0.93, y - 0.030, 0.052), (w * 0.80, y + 0.004, -0.048)]
        pts = halb + [(-a, b, c) for a, b, c in reversed(halb)]
        d = 0.028 if i else 0.022
        ringe = []                                                             # Dreikant: flache, hohe Seite zeigt ueberall nach aussen
        for q in pts:
            q = V(*q)
            aus = V(q.x, 0, (q.z - 0.02) * 1.6).normalized()
            hoch = V(0, d, 0) - aus * (0.25 * d)                               # Aussenflaeche oben leicht nach innen geneigt: faengt Licht
            ringe.append([q + hoch + aus * 0.013, q - hoch + aus * 0.013, q - aus * 0.017])
        haut(p, ringe, "bone", us=[0.66, 0.34, 0.02, 0.66], vs=[0.05, 0.28, 0.64, 0.50, 0.28, 0.05])
    p.prism([(-0.034, 1.515, 0.092), (0.034, 1.515, 0.092), (0.018, 1.225, 0.100), (-0.018, 1.225, 0.100)], (0, 0, 0.026), "bone")
    # Schluesselbeine als ein Bogen, Schulterblaetter
    rohr(p, [(0.205, 1.522, 0.030), (0.100, 1.550, 0.070), (0, 1.518, 0.106), (-0.100, 1.550, 0.070), (-0.205, 1.522, 0.030)],
         [0.027, 0.023, 0.024, 0.023, 0.027], "bone", 3, ref=(0, 1, 0))
    for s in (1, -1):
        if s < 0:                                                              # rechts verdeckt es der Koecher ganz
            p.prism([(s * 0.040, 1.500, -0.072), (s * 0.190, 1.505, -0.040), (s * 0.075, 1.315, -0.076)], (0, 0, -0.020), "bone")
        # Darmbeinschaufel, nach aussen gestellt
        p.prism([(s * 0.045, 1.050, -0.055), (s * 0.165, 1.075, 0.005), (s * 0.150, 0.985, 0.045), (s * 0.070, 0.935, -0.010)],
                (s * 0.018, 0.0, -0.022), "bone")
    rohr(p, [(0.120, 0.955, 0.015), (0, 0.885, 0.045), (-0.120, 0.955, 0.015)],
         [0.026, 0.025, 0.026], "bone", 3, ref=(0, 0, 1))                                                       # Scham- und Sitzbein


# Hoehe, halbe Breite, vorderes Ende (x, dy, z)
# Fuenf statt sieben Paare: 7 cm Abstand sind auf 10 m rund drei Bildpunkte, Knochen und Luecke bleiben getrennt lesbar
RIPPEN = [(1.484, 0.116, 0.026, -0.040, 0.094), (1.414, 0.150, 0.026, -0.046, 0.104), (1.344, 0.168, 0.024, -0.046, 0.108),
          (1.274, 0.170, 0.050, -0.040, 0.102), (1.204, 0.154, 0.088, -0.034, 0.080)]


def bein(p, s, stride, spread):
    fz = stride if s > 0 else -stride * 0.6
    knie, ank = V(s * (0.11 + spread * 0.5), 0.51, 0.05 + fz * 0.5), V(s * (0.11 + spread), 0.09, fz)
    kopf, roll = V(s * 0.072, 0.955, 0.0), V(s * 0.128, 0.930, 0.0)
    rohr(p, [kopf, roll, (roll + knie) / 2 + V(0, 0, 0.012), knie + V(0, 0.012, 0)],
         [0.030, 0.042, 0.032, (0.048, 0.042, 0.050)], "bone", 4, ref=(0, 0, 1))
    rohr(p, [knie + V(0, 0.022, 0), knie.lerp(ank, 0.55) + V(-s * 0.004, 0, 0.006), ank + V(0, -0.040, 0)],
         [(0.044, 0.038, 0.040), 0.030, (0.037, 0.034, 0.034)], "bone", 4, ref=(0, 0, 1))
    g = V(ank.x, 0, ank.z)
    band(p, [(g + V(0, 0.030, -0.055), (0.024, 0, 0), (0, 0.024, 0)), (g + V(0, 0.036, 0.035), (0.036, 0, 0), (0, 0.030, 0)),
             (g + V(s * 0.006, 0.018, 0.180), (0.042, 0, 0), (0, 0.012, 0))])


def arm3(p, s, sh, wr, pole):
    S, W_ = V(*sh), V(*wr)
    E = V(*ik(sh, wr, pole))
    d = (E - S).normalized()
    rohr(p, [S - d * 0.026, S + d * 0.010, E - d * 0.006, E + d * 0.018], [0.022, 0.042, 0.035, 0.024], "bone", 4, ref=(0, 0, 1))
    f = (W_ - E).normalized()
    quer = f.cross(d)                                                          # Drehachse des Ellenbogens
    quer = quer.normalized() if quer.length > 0.1 else f.cross(V(0, 1, 0)).normalized()
    rohr(p, [E - f * 0.022 + quer * 0.010, W_ + quer * 0.012], [0.030, 0.021], "bone", 3, ref=tuple(quer))
    rohr(p, [E + f * 0.020 - quer * 0.017, W_ - quer * 0.012], [0.020, 0.025], "bone", 3, ref=tuple(-quer))
    return E


def haende(p, X, zl):
    """Beide Haende am Holz (Armbrust-Koordinaten). Liefert die Handgelenke. zl: Stelle der linken Hand am Vorderschaft."""
    def lege(ringe):
        band(p, [(X.p(c), X.d(w), X.d(t)) for c, w, t in ringe])
    # rechts: Handruecken aussen am Griff, Finger vorn herum, Daumen hinten herum nach innen
    lege([((0.036, -0.104, 0.120), (0, 0.018, 0.004), (0.013, 0, 0)), ((0.041, -0.068, 0.205), (0, 0.031, 0), (0.011, 0, 0)),
          ((0.034, -0.065, 0.254), (0, 0.031, 0), (0.008, 0, 0.008)), ((-0.030, -0.063, 0.253), (0, 0.028, 0), (0, 0, 0.008))])
    rohr(p, [X.p((0.030, -0.090, 0.128)), X.p((-0.026, -0.060, 0.142)), X.p((-0.036, -0.044, 0.200))], [0.014, 0.014, 0.011],
         "bone", 3, ref=tuple(X.d((0, 1, 0))))
    # links: Handflaeche unter dem Schaft, Finger an der rechten Seite hoch, Daumen links
    lege([((-0.062, -0.092, zl - 0.070), (-0.012, 0, 0.016), (0, -0.013, 0)), ((-0.018, -0.047, zl - 0.012), (-0.010, 0, 0.034), (0, -0.011, 0)),
          ((0.036, -0.043, zl + 0.006), (-0.002, 0, 0.034), (0.008, -0.008, 0)), ((0.038, 0.010, zl + 0.008), (0, 0, 0.031), (0.008, 0, 0))])
    rohr(p, [X.p((-0.050, -0.078, zl - 0.050)), X.p((-0.042, -0.040, zl - 0.020)), X.p((-0.038, 0.004, zl + 0.012))], [0.014, 0.013, 0.011],
         "bone", 3, ref=tuple(X.d((-1, 0, 0))))
    return tuple(X.p((0.036, -0.108, 0.112))), tuple(X.p((-0.066, -0.095, zl - 0.078)))


# --- Kopf: dieselben Masse wie Runde 2, weniger Ringe; Unterkiefer unveraendert ---------------------------------------

def kopf(p, c, T, grad):
    W = lambda q: T(c + V(*q) * 1.05)                                          # noqa: E731
    # Hirnschaedel: 10 Ecken, 5 Ringe. (Hoehe vorn, hinten, halbe Breite, vorn, hinten, v im Feld "skull")
    winkel = (0, 58, 106, 138, 163, 180, 197, 222, 254, 302)
    alt_t = np.interp(np.arange(13) / 12, (0, 3 / 12, 4 / 12, 5 / 12, 7 / 12, 8 / 12, 9 / 12, 1), (0, 0.16, 0.29, 0.42, 0.58, 0.71, 0.84, 1))
    us = [float(np.interp(w, sb.WINKEL + (360,), alt_t)) for w in winkel + (360,)]
    rows = [(-0.046, -0.050, 0.038, 0.056, 0.058, 0.0), (0.000, -0.004, 0.064, 0.070, 0.099, 2 / 6), (0.024, 0.024, 0.068, 0.081, 0.105, 3 / 6),
            (0.078, 0.078, 0.067, 0.064, 0.093, 0.79), (0.106, 0.106, 0.036, 0.026, 0.050, 1.0)]
    rings = []
    for i, (yv, yh, w, vorn, hinten, _) in enumerate(rows):
        ring = []
        for k, g in enumerate(winkel):
            th = math.radians(g)
            t = -math.cos(th)
            fz = 0.80 if i == 1 and k in (3, 4, 6, 7) else 1.0
            fx = 0.93 if i in (1, 2) and k in (2, 8) else 1.0
            ring.append(W((w * math.sin(th) * fx, yh + (yv - yh) * (t + 1) / 2, t * (vorn if t > 0 else hinten) * fz)))
        rings.append(ring)
    haut(p, rings, "skull", us=us, vs=[r[5] for r in rows], pol=W((0, 0.113, -0.018)))

    # Oberkiefer: Zahnbogen wie bisher, Rueckseite als Keil (liegt hinter Jochbogen und Kieferast)
    def ring(y, w, vorn, hinten, ecke=0.0):
        h = [(1.0, (vorn + hinten) * 0.50), (0.66, vorn - 0.012)]
        return [W((a * w, y - ecke * abs(a), b)) for a, b in [(0, hinten)] + h + [(0, vorn)] + [(-a, b) for a, b in reversed(h)]]
    haut(p, [ring(-0.070, 0.034, 0.077, 0.014, 0.005), ring(-0.028, 0.032, 0.077, 0.010), ring(-0.004, 0.012, 0.073, 0.020)], "oberkiefer",
         us=[0, 0.07, 0.30, 0.50, 0.70, 0.93, 1], vs=[0, 2 / 3, 1], dunkel=("rachen", (0, 5)))
    for s in (1, -1):
        rohr(p, [W((s * x, y, z)) for x, y, z in ((0.012, -0.034, 0.050), (0.045, -0.030, 0.048), (0.0625, -0.022, 0.016), (0.056, -0.016, -0.018))],
             [(0.013, 0.010, 0.013), (0.013, 0.009, 0.011), (0.009, 0.006, 0.008), (0.007, 0.005, 0.006)], "bone", 3, ref=tuple(W((s, 0, 0.6)) - W((0, 0, 0))))
    sb.unterkiefer(p, W, grad, "kiefer_r", "kiefer_l", schief=0.003)
    return W


def hals(p, W):
    """Drei Halswirbel vom Brustkorb in die Schaedelbasis; der Kopf sitzt immer auf der Saeule."""
    a, b = V(0, 1.490, -0.045), W((0, -0.036, -0.026))
    pts, rad, vs = [], [], []
    for t, r, v in ((0, 0.038, 0.45), (0.24, 0.024, 0.0), (0.48, 0.036, 0.45), (0.72, 0.024, 0.0), (1, 0.036, 0.45)):
        q = a.lerp(b, t)
        pts.append(q + V(0, 0, 0.010 * math.sin(math.pi * t)))
        rad.append(r)
        vs.append(v)
    rohr(p, pts, rad, "bone_dark", 3, ref=(0, 0, 1), vs=vs)


# --- Armbrust: Masse und Farben wie im Spiel (Fassung F), Querschnitte vier- statt sechseckig ------------------------

def armbrust(P, S, X, announce, long=0.80):
    xb = lambda lo, hi, r: xbox(P, X, lo, hi, r)                               # noqa: E731
    xb((-0.028, -0.034, 0.0), (0.028, 0.02, long), "wood")
    xb((-0.04, -0.075, -0.005), (0.04, 0.034, 0.09), "wood")
    xb((-0.022, -0.09, 0.16), (0.022, -0.030, 0.24), "wood")
    zb = long - 0.10
    oben = tuple(X.d((0, 1, 0)))
    def schenkel(us, grow, rect):
        # vier Ecken stehen auf der Spitze: 1,12 gleicht die gegenueber sechs Ecken kleinere Flaeche aus
        sh = [((lerp(BOW["w"], abs(u)) + grow) * 1.12, (lerp(BOW["v"], abs(u)) + grow) * 1.12, (lerp(BOW["v"], abs(u)) + grow) * 1.12) for u in us]
        haut(P, tube([X.p(limb_point(u, zb)) for u in us], sh, 4, ref_up=V(*oben)), rect)
    schenkel([-1.0, -0.72, -0.38, 0.0, 0.38, 0.72, 1.0], 0.0, "wood")
    schenkel([-0.13, 0.13], 0.009, "leather")
    for s in (1, -1):
        schenkel([s * 0.50, s * 0.56], 0.006, "leather")
    tipL, tipR = limb_point(-1.0, zb), limb_point(1.0, zb)
    zs = NUSS_Z if announce else tipL[2]
    rohr(S, [X.p(tipL), X.p((0.0, SEHNE_Y, zs)), X.p(tipR)], [0.012] * 3, "bone", 3, ref=oben)
    xb((-0.05, -0.06, long - 0.03), (0.05, 0.01, long + 0.035), "iron")
    P.prism([X.p((-0.012, 0.012, 0.318)), X.p((-0.012, 0.034, 0.335)), X.p((-0.012, 0.012, 0.352))], X.d((0.024, 0, 0)), "bone")     # Nuss
    P.prism([X.p((-0.007, -0.030, 0.290)), X.p((-0.007, -0.030, 0.325)), X.p((-0.007, -0.074, 0.300))], X.d((0.014, 0, 0)), "iron")   # Abzug
    z0 = 0.35 if announce else zs + 0.02
    rohr(P, [X.p((0, 0.032, z0)), X.p((0, 0.032, long + 0.13))], [0.014, 0.014], "wood", 3, ref=oben)
    xspike(P, X, (0, 0.03, long + 0.12), (0, 0.03, long + 0.22), 0.026, "iron", 3)


def ausruestung(K, rag):
    # Koecher: liegt schraeg auf Rippen und Schulterblatt, Oeffnung hinter der rechten Schulter
    unten, oben = V(-0.030, 1.165, -0.106), V(0.100, 1.530, -0.128)
    haut(K, tube([unten, oben], [(0.045, 0.036, 0.036), (0.057, 0.044, 0.044)], 5, ref_up=V(0, 0, 1)), "wood")
    ax = (oben - unten).normalized()
    for dx, dz, l in ((-0.026, 0.004, 0.105), (0.022, 0.014, 0.125), (0.012, -0.020, 0.085)):      # Bolzen: Befiederung oben breit, Schaft im Koecher
        K.spike(tuple(oben + ax * l + V(dx, 0, dz)), tuple(oben - ax * 0.10 + V(dx * 0.5, 0, dz * 0.5)), 0.021, "cloth_light", 3)
    # Bandelier: vom Koecher ueber die rechte Schulter und die Brust zum Guertel links
    rohr(K, [(0.105, 1.500, -0.112), (0.118, 1.572, -0.010), (0.108, 1.515, 0.098), (0.020, 1.350, 0.138), (-0.100, 1.180, 0.108), (-0.165, 1.060, 0.045)],
         [(0.030, 0.010, 0.012)] * 6, "leather", 3, ref=(0, 0, -1))
    # Schulterplatte links: Kuppel, nach aussen geneigt, der Oberarmkopf steckt darin
    c, n = V(-0.212, 1.512, 0.030), math.radians(16)
    K_ = [[c + V(q[0] * math.cos(n) - y * math.sin(n), q[0] * math.sin(n) + y * math.cos(n), q[1])
           for q in ((rx_ * math.sin(math.pi * k / 3), rz_ * math.cos(math.pi * k / 3)) for k in range(6))]
          for y, rx_, rz_ in ((-0.048, 0.112, 0.104), (0.020, 0.098, 0.092), (0.062, 0.044, 0.042))]
    haut(K, K_, "iron")
    # Guertel: haengt vorn von Darmbeinkamm zu Darmbeinkamm und traegt die Tuchfetzen
    rohr(K, [(0.172, 1.066, -0.020), (0.130, 1.040, 0.098), (-0.130, 1.040, 0.098), (-0.172, 1.066, -0.020)],
         [(0.021, 0.012, 0.012)] * 4, "leather", 3, ref=(0, 0, -1))
    # Tuchfetzen wie im Spiel: vorn lang, links und rechts kurz; sie tragen die Silhouette auf 10 m
    rag.prism([(-0.135, 1.045, 0.092), (0.135, 1.045, 0.092), (0.105, 0.560, 0.100), (-0.085, 0.610, 0.100)], (0, 0, 0.018), "cloth_light")
    rag.prism([(0.130, 1.040, 0.080), (0.205, 1.040, 0.020), (0.205, 0.720, 0.030), (0.135, 0.760, 0.086)], (0.012, 0, 0.012), "cloth_light")
    rag.prism([(-0.130, 1.040, 0.080), (-0.205, 1.040, 0.020), (-0.208, 0.790, 0.030), (-0.135, 0.850, 0.086)], (-0.012, 0, 0.012), "cloth")


# --- Textur: Finger- und Fussstrahlen, Zahnreihe unten ----------------------------------------------------------------

def m_finger(U, V_):
    """Vier Strahlen, v von der Wurzel (Handgelenk, Ferse) zur Spitze; Gelenke als dunkle Kerben, keine Koernung."""
    h, w = U.shape
    x, y = np.floor(U * w).astype(int), np.floor(V_ * h).astype(int)           # 32 x 16
    t = x % 8
    col = np.zeros((h, w, 3)) + HK[6]
    col[(t == 3) | (t == 4)] = HK[7]
    col[(t <= 1) | (t >= 6)] = HK[5]
    col[((y == 7) | (y == 11))] = HK[4]                                        # Fingergelenke
    col[((y == 8) | (y == 12)) & (t > 1) & (t < 6)] = HK[7]
    luecke = ((t == 0) & (x > 0)) | ((t == 7) & (x < w - 1))                  # Aussenkanten bleiben Knochen, sie faerben die Schmalseiten
    col[luecke & (y >= 5)] = HK[1]
    col[luecke & (y >= 3) & (y < 5)] = HK[3]
    wurzel = y < 3
    col[wurzel] = HK[5]
    col[wurzel & ((x // 5 + y // 2) % 2 == 0)] = HK[4]                         # Handwurzel
    col[y < 1] = HK[3]
    col[((x == 0) | (x == w - 1)) & (y >= 1)] = HK[6]                          # Schmalseite: Hand- und Fusskante hell, sonst dunkelgruene Fuesse
    return col


_atlas2 = make_atlas


def make_atlas(angry):                                                         # noqa: F811
    a = _atlas2(angry)
    for name, (x0, y0, x1, y1) in FINGER_PX.items():
        U, V_ = np.meshgrid((np.arange(x1 - x0) + 0.5) / (x1 - x0), (np.arange(y1 - y0) + 0.5) / (y1 - y0))
        a[y0:y1, x0:x1] = m_finger(U, V_)
    # Licht: im Spiel blieb die Figur auf 10 m von vorn dunkler als die heutige. Eine Stufe heller, wo die Flaeche nach vorn
    # zeigt; Raender, Fugen und Kratzer behalten ihre Stufe. (Spalten von, bis, Zeilen von, bis; Zeile 0 = unten)
    def heller(x0, x1, y0, y1, stufen):
        teil = a[y0:y1, x0:x1]
        alt = teil.copy()
        for n in stufen:
            teil[np.all(np.isclose(alt, HK[n], atol=1e-4), axis=2)] = HK[n + 1]
    heller(14, 50, 88, 128, (5, 6))                                            # Stirn, Brauen, Schlaefen vorn
    heller(68, 92, 98, 128, (3, 5, 6))                                         # Knochen, helle Bahn
    if angry:                                                                  # Warnzeichen: von vorn schaut nur der obere Rand der
        U, V_ = np.meshgrid((np.arange(64) + 0.5) / 64, (np.arange(48) + 0.5) / 48)   # Augenhoehlen ueber den Bogen, also Glut bis dorthin
        teil = a[80:128, 0:64]
        hoehle = np.all(np.isclose(teil, EI[0], atol=1e-4), axis=2) & (V_ > 0.28) & (V_ < 0.425)
        A = np.abs(np.abs(U - 0.5) - 0.125)
        teil[hoehle & (A < 0.048)] = BR[5]
        teil[(hoehle | np.all(np.isclose(teil, BR[5], atol=1e-4), axis=2)) & (A < 0.030) & (V_ < 0.40)] = BR[6]
    x0, y0, x1, y1 = KOPF_PX["rachen"]
    a[y0:y1, x0:x1] = HK[3]                                                    # Rueckseite Oberkiefer: Schatten statt Loch
    return a


# --- Zusammenbau ------------------------------------------------------------------------------------------------------

def build3(stance, report):
    cfg = POSE[stance]
    body, gear, kit, rag, string = (Part(n, (0, 0, 0), UV) for n in PARTS)
    for q in (gear, kit, rag, string):
        q.flat = True
    stand = [0]

    def zaehle(name):
        n = sum(len(f.verts) - 2 for f in body.bm.faces)
        report.append("  %-8s %d" % (name, n - stand[0]))
        stand[0] = n
    X = Xf(cfg["butt"], cfg["pitch"], cfg["yaw"])
    rumpf(body)
    zaehle("rumpf")
    for s in (1, -1):
        bein(body, s, cfg["stride"], cfg["spread"])
    zaehle("beine")
    wr, wl = haende(body, X, cfg["lh"][2])
    zaehle("haende")
    arm3(body, 1, (0.21, 1.50, 0.03), wr, cfg["rpole"])
    arm3(body, -1, (-0.21, 1.50, 0.03), wl, cfg["lpole"])
    zaehle("arme")
    c = V(0, 1.740, 0.075)
    W = kopf(body, c, head_xf(c, cfg["nod"], cfg["dx"]), MUND[stance])
    zaehle("kopf")
    hals(body, W)
    zaehle("hals")
    armbrust(gear, string, X, stance == "announce")
    ausruestung(kit, rag)
    return [body, gear, kit, rag, string]


def main3():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    MATS.clear()
    os.makedirs(OUT, exist_ok=True)
    report = []
    for stance in STANCES:
        key = "runde3_" + stance
        atlas = make_atlas(stance == "announce")
        assert len({tuple(q) for q in atlas.reshape(-1, 3).round().astype(int)}) <= 32
        image = save_image("sk_" + key, atlas, os.path.join(OUT, key + ".png"))
        objs = put_in_scene(build3(stance, report), export_material("sk_" + key, image), "exp_" + key)
        export_glb(objs, os.path.join(OUT, key + ".glb"))
        tris = {o.name: len(o.data.polygons) for o in objs}
        lo, hi = extent(objs)
        report.append("%s Dreiecke %s Summe %d  x %.2f..%.2f y %.3f..%.3f z %.2f..%.2f" % (
            key, tris, sum(tris.values()), lo[0], hi[0], lo[1], hi[1], lo[2], hi[2]))
        for o in objs:
            bpy.data.objects.remove(o, do_unlink=True)
    print("\n".join(report))


main3()
