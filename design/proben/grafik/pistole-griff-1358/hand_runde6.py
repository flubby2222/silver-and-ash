"""Pistole #1358, Runde 6: Hand nach der Klingen-Faust-Methode (Roehren um den Griff: Handruecken, Daumen, Finger mit Knoecheln),
gerader Arm, Hahn mit Schlosskoerper, kein Muendungsfeuer-Teil. Ausgabe: runde-6/D6/pistol.glb, pistol_hand.glb, pruefung.txt.
Umgebung: SCHULTER="x,y,z", GRIP="x,y,z" (Lage der Pistole im Bild, nur Probe), R5_OUT, SCHICHT (Gegenprobe: Finger in den Griff).
Aufruf: blender --background --python hand_runde5.py"""
import os
import sys

HERE5 = os.path.dirname(os.path.abspath(__file__))
os.environ.setdefault("HS", "1.0")
_s4 = open(os.path.join(HERE5, "hand_runde4.py"), encoding="utf-8").read()
exec(compile(_s4[:_s4.rindex("main4()")], "hand_runde4.py", "exec"), globals())

OUT5 = os.environ.get("R5_OUT", os.path.join(HERE5, "runde-6", "D6"))
GRIP5 = tuple(float(x) for x in os.environ.get("GRIP", "0.095,-0.08,0.18").split(","))
_sim = _arm._sim
_orig_ptc = _sim.pistol_to_camera


def _ptc(p, kick=0.0):
    r = math.radians
    q = (-p[0], p[1], p[2])
    q = _sim.rz(r(15))(q)
    q = _sim.rx(r(-14 * kick))(q)
    g = (GRIP5[0], GRIP5[1] + 0.012 * kick, GRIP5[2] - 0.035 * kick)
    return (q[0] + g[0], q[1] + g[1], q[2] + g[2])


_sim.pistol_to_camera = _ptc
GAP = 0.0004
X_ = np.array((1.0, 0, 0))
LEDER = [(25, 22, 22), (36, 32, 32), (46, 41, 41), (58, 51, 51), (70, 62, 62), (81, 73, 73), (95, 84, 84), (111, 99, 99)]


class Netz:
    def __init__(self):
        self.v, self.f, self.teil = [], [], []


def freimachen(abstand, p, r, gap=GAP):
    """Punkt p so weit vom Griff wegschieben, dass eine Kugel mit Radius r nicht eindringt."""
    p = np.array(p, float)
    e = 0.0007
    for _ in range(10):
        d = float(abstand(hw(p))[0])
        if d >= r + gap:
            break
        g = np.zeros(3)
        for i in range(3):
            o = np.zeros(3); o[i] = e
            g[i] = float(abstand(hw(p + o))[0]) - float(abstand(hw(p - o))[0])
        if np.linalg.norm(g) < 1e-9:
            break
        p = p + norm(g) * (r + gap - d + 1e-4)
    return p


def oval(c, t, w, a, b, n=8, hoecker=0.0):
    """Ring um c: Breite a entlang w, Tiefe b senkrecht dazu; Ecke 0 liegt auf +k-Seite (Aussen) und kann gehoben werden."""
    t = norm(t)
    w = norm(w - (w @ t) * t)
    k = np.cross(t, w)
    R = []
    for i in range(n):
        th = 2 * math.pi * i / n
        bb = b + (hoecker if i == 0 else 0.0)
        R.append(c + w * math.cos(th) * a * 0 + k * math.cos(th) * bb + w * math.sin(th) * a)
    return np.array(R)


def roehre(netz, ringe, name, deckel=True):
    o = len(netz.v)
    S = len(ringe[0])
    for R in ringe:
        netz.v.extend(map(tuple, R))
    quads = []
    for i in range(len(ringe) - 1):
        for k in range(S):
            a, b = o + i * S + k, o + i * S + (k + 1) % S
            quads.append((a, b, b + S, a + S))
    c0 = np.mean(ringe[0], 0)
    c1 = np.mean(ringe[-1], 0)
    i0 = len(netz.v); netz.v.append(tuple(c0))
    i1 = len(netz.v); netz.v.append(tuple(c1))
    for k in range(S):
        quads.append((o + (k + 1) % S, o + k, i0))
        e = o + (len(ringe) - 1) * S
        quads.append((e + k, e + (k + 1) % S, i1))
    # Orientierung: Normale nach aussen (weg von der Achse der Roehre)
    ctr = [np.mean(R, 0) for R in ringe]
    V = np.array(netz.v)
    for q in quads:
        pts = V[list(q)]
        m = pts.mean(0)
        ni = int(np.argmin([np.linalg.norm(m - c) for c in ctr]))
        n = np.cross(pts[1] - pts[0], pts[2] - pts[0])
        # Aussen = von der naechsten Ringmitte weg; Kappen: von der Roehrenmitte weg
        ref = ctr[ni]
        if q[-1] in (i0, i1) or len(q) == 3:
            ref = (c0 + c1) / 2
        if n @ (m - ref) < 0:
            q = tuple(reversed(q))
        netz.f.append(q)
        netz.teil.append(name)


def griff_pkt(s, phi, ax, bz):
    """Punkt auf der Ellipse um den Griff, Station s (abwaerts), Winkel phi: 0 hinten, 90 rechts (-x), 180 vorn, 270 links."""
    p = np.radians(phi)
    return C0 + S_ACHSE * s + (-V_ACHSE) * math.cos(p) * bz + (-X_) * math.sin(p) * ax


FING = {  # name: (Station s, Radius, Bogen von..bis in Grad, Knoechelhoehe)
    "mittel": (0.0035, 0.0048, (50, 235)),
    "ring": (0.0130, 0.0046, (50, 235)),
    "klein": (0.0225, 0.0040, (50, 230)),
}
AX, BZ = BREIT, 0.0165


def ausschieben(abstand, V, gap=GAP):
    """Jede Ecke, die im Griff oder in einem Beschlag steckt, auf die Oberflaeche schieben (Hand schmiegt sich an)."""
    V = np.array(V, float)
    e = 0.0006
    for i in range(len(V)):
        for _ in range(12):
            d = float(abstand(hw(V[i]))[0])
            if d >= gap * 0.8:
                break
            g = np.zeros(3)
            for k in range(3):
                o = np.zeros(3); o[k] = e
                g[k] = float(abstand(hw(V[i] + o))[0]) - float(abstand(hw(V[i] - o))[0])
            if np.linalg.norm(g) < 1e-9:
                break
            V[i] = V[i] + norm(g) * min(gap - d + 1e-4, 0.004)
    return V


HANDLAENGE = float(os.environ.get("HL", "0.030"))     # Handgelenk-Mitte (hinterster Ring + 22 mm) bis zum Griff
MUND_VOR = 0.022       # wie bei der Klinge (kopf19.py MUND_VOR): Mund der Manschette liegt 22 mm vor der hintersten Handring-Mitte


def baue_hand5(abstand):
    netz = Netz()
    s_c = float(os.environ.get("SC", "-0.009"))
    M = C0 + S_ACHSE * s_c - V_ACHSE * (BZ - 0.004)            # Mitte der Handflaeche, hinter dem Griff, leicht im Holz
    piv_d = M - np.array((0, 0, 1.0)) * 0.15
    for _ in range(6):
        achse = np.array(_sim.rest_axis("pistol", tuple(1.8 * c for c in piv_d)))
        distal_d = -achse
        piv_d = M - distal_d * (HANDLAENGE + 0.075)
    w = norm(S_ACHSE - (S_ACHSE @ distal_d) * distal_d)
    W = M - distal_d * HANDLAENGE
    spec = [(-MUND_VOR, 0.0150, 0.0125), (0.0, 0.0158, 0.0128), (HANDLAENGE*0.35, 0.0172, 0.0135), (HANDLAENGE*0.70, 0.0185, 0.0142), (HANDLAENGE, 0.0190, 0.0145),
            (HANDLAENGE + 0.006, 0.0185, 0.0140)]
    ringe = [oval(W + distal_d * z, distal_d, w, a * 1.08, b, 10) for z, a, b in spec]
    # Ring-Ecken schmiegen sich an den Griff, die Kappe vorn liegt im Holz und wird auf die Oberflaeche gezogen
    ringe = [ausschieben(abstand, R) for R in ringe]
    roehre(netz, ringe, "Ruecken")
    log("Handgelenk", np.round(W, 4).tolist(), "Handmitte", np.round(M, 4).tolist(), "Handachse", np.round(distal_d, 3).tolist(),
        "Winkel zur Griffachse", round(float(np.degrees(np.arccos(distal_d @ (-S_ACHSE)))), 1), "Mund vor hinterstem Ring mm", MUND_VOR * 1000)
    for name, (s, r, (p0, p1)) in FING.items():
        cs = np.array([freimachen(abstand, griff_pkt(s, ph, AX + r * 0.9, BZ + r * 0.9), r * 0.98) for ph in np.linspace(p0 + 25, p1, 8)])
        rings = []
        for i, c in enumerate(cs):
            t = cs[min(i + 1, len(cs) - 1)] - cs[max(i - 1, 0)]
            rr = r * (1.0 - 0.25 * i / (len(cs) - 1))
            rings.append(oval(c, t, S_ACHSE, rr, rr * 0.94, 8, hoecker=0.0028 if i in (0, 1) else 0.0))
        roehre(netz, rings, name)
    ri = 0.0048
    pts = [(-0.0170, -0.0305, -0.0050), (-0.0170, -0.0268, 0.0040), (-0.0125, -0.0215, 0.0085), (-0.0060, -0.0172, 0.0097)]
    zr = np.array([freimachen(abstand, np.array(q), ri * 0.95) for q in pts])
    rings = []
    for i, c in enumerate(zr):
        t = zr[min(i + 1, len(zr) - 1)] - zr[max(i - 1, 0)]
        rr = ri * (1.0 - 0.2 * i / (len(zr) - 1))
        rings.append(oval(c, t, S_ACHSE, rr, rr * 0.95, 8, hoecker=0.0010 if i == 0 else 0.0))
    roehre(netz, rings, "zeige")
    # Daumen: waechst aus der Flaeche der Hand (Start im Handballen links oben), liegt links am Griff an
    rt = 0.0058
    XL = AX + rt + 0.0004
    th = [M + np.array((0.004, 0.010, 0.000)), M + np.array((XL + 0.001, 0.008, 0.002)), np.array((XL, M[1] + 0.008, M[2] + 0.014)),
          np.array((XL, M[1] + 0.009, M[2] + 0.027)), np.array((XL, M[1] + 0.010, M[2] + 0.040))]
    th = np.array([freimachen(abstand, c, rt * 0.7) if i > 1 else c for i, c in enumerate(th)])
    rings = []
    for i, c in enumerate(th):
        t = th[min(i + 1, len(th) - 1)] - th[max(i - 1, 0)]
        rr = rt * (1.15 - 0.45 * i / (len(th) - 1))
        rings.append(oval(c, t, S_ACHSE, rr, rr * 0.9, 8))
    roehre(netz, rings, "daumen")
    netz.v = [tuple(p) for p in ausschieben(abstand, netz.v)]
    return netz, W, distal_d, piv_d


def pruefen(netz, abstand):
    V = np.array(netz.v)
    d = abstand(hw(V))
    log("Abstand Hand gegen Griff, Buegel, Beschlaege, Hahn: min mm", round(float(d.min()) * 1000, 2),
        "Ecken unter 0:", int((d < 0).sum()), "von", len(V))
    for nm in sorted(set(netz.teil)):
        idx = sorted({i for f, t in zip(netz.f, netz.teil) if t == nm for i in f})
        log("  Teil", nm, "min mm", round(float(d[idx].min()) * 1000, 2))
    # Gegenprobe: alle Finger 6 mm in den Griff schieben, die Pruefung muss dann anschlagen
    V2 = V.copy()
    for nm in ("mittel", "ring", "klein"):
        idx = sorted({i for f, t in zip(netz.f, netz.teil) if t == nm for i in f})
        for i in idx:
            g = freimachen(abstand, V[i], 0.0)
            V2[i] = V[i] - norm(V[i] - (C0 + S_ACHSE * 0.012)) * 0.006
    d2 = abstand(hw(V2))
    log("Gegenprobe (Finger 6 mm hinein): min mm", round(float(d2.min()) * 1000, 2), "Ecken unter 0:", int((d2 < 0).sum()))


def glove_painter5(U, V_):
    k = np.clip((U * 8).astype(int), 0, 7)
    tab = np.array(LEDER, float)
    return tab[k]


def glove_faces5(part, netz, abstand):
    u0, v0, u1, v1 = part.rects["glove"]
    P = np.array(netz.v)
    verts = [part.bm.verts.new(G(Vector(tuple(p)) - part.pivot)) for p in P]
    L = norm((0.38, 0.46, -0.8))
    n = 0
    for f, tl in zip(netz.f, netz.teil):
        pts = np.array([P[i] for i in f])
        c = pts.mean(0)
        nr = np.cross(pts[1] - pts[0], pts[2] - pts[0])
        if np.linalg.norm(nr) < 1e-14:
            continue
        nr = norm(nr)
        light = float(nr @ L)
        d = float(abstand(hw(c))[0])
        ao = float(np.clip(d / 0.010, 0.0, 1.0))
        k = int(np.clip(round(2.5 + 2.4 * light - 1.8 * (1 - ao) + (1 if tl == "daumen" else 0) - (0.8 if tl == "Ruecken" else 0)
                                - (1 if len(f) == 3 else 0)), 0, 7))
        uu = u0 + (u1 - u0) * (k + 0.5) / 8
        vv = (v0 + v1) / 2
        try:
            part._face([verts[i] for i in f], [(uu, vv)] * len(f))
            n += 1
        except ValueError:
            pass
    return n


def main5():
    os.makedirs(OUT5, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    rects = NS["RECTS"]
    painters = dict(NS["PAINTERS"])
    painters["glove"] = glove_painter5
    tex = NS["paint_atlas"](rects, painters, NS["TEX"], colors=32, seed=5)
    image = NS["save_image"]("pistol", tex, os.path.join(OUT5, "pistol.png"))
    coll = bpy.data.collections.new("Pistole")
    bpy.context.scene.collection.children.link(coll)
    mat = NS["export_material"]("pistol", image)
    parts = tool_objs(coll)
    objs = hand_frame_objs(parts, coll, mat)
    abstand = HB.abstand_aus_objekten(spiegel_kopien(objs))
    netz, W, distal_d, piv_d = baue_hand5(abstand)
    pruefen(netz, abstand)
    ring = [W + distal_d * 0.006, W - distal_d * 0.004, W - distal_d * 0.030, W - distal_d * 0.075]
    pfad = [(-p[0], p[1], p[2]) for p in ring]
    _arm._k_cuff_path = lambda weapon: pfad
    cuff, fore = NS["build_hand_parts"]()
    n = glove_faces5(cuff, netz, abstand)
    hands = [cuff.build(coll, mat, smooth=False), fore.build(coll, mat, smooth=True)]
    model = [objs[k] for k in ("stock", "barrel", "fittings", "cock")]
    allp = model + hands
    NS["pose"](allp, {}, root=NS["Matrix"].Scale(NS["SCALE"], 4))
    NS["bake_scale"](allp)
    NS["export_glb"](model, os.path.join(OUT5, "pistol.glb"))
    NS["export_glb"](hands, os.path.join(OUT5, "pistol_hand.glb"))
    log("Schulter", SCHULTER, "Grip", GRIP5, "Handflaechen", n, "Dreiecke Hand", sum(len(f) - 2 for f in netz.f))
    log("Dreiecke Modell", {o.name: len(o.data.polygons) for o in model}, "Hand-Teile", {o.name: len(o.data.polygons) for o in hands})
    open(os.path.join(OUT5, "pruefung.txt"), "w", encoding="utf-8").write("\n".join(LOG) + "\n")


main5()
