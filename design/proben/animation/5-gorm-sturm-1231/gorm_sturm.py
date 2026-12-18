"""Gorm: Sturmangriff (Ankuendigung, Lauf, Treffer/Auslaufen, Durchbruch) - Probestueck #1231.

Blender im Hintergrund (nichts Sichtbares, nichts Hoerbares):
  blender -b --python gorm_sturm.py -- --modus messung|stills|gif [--sz treffer|leer] [--aus zwischen]

Rig und Rechnung wie in 4-gorm-bruellen-1230 (Spiegel von Rig.cs / GormPose.cs; Haltung = (Lift, Spread, Turn) je Gelenk).
Neu gegenueber dem Spiel: 'Absenkung' (Wurzelhoehe der Hueften; im Spiel-Rig noch nicht vorhanden), ein Zwei-Knochen-IK
fuer die Beine (damit der Stuetzfuss im Lauf nicht rutscht), eine Weltwurzel (Ort, Kurs) und ein Gelenk-Takt, der zum
Schlag der Bossmusik passt (120 BPM, 1 Schlag = 30 Ticks = ein Lauf-Zyklus aus zwei Schritten).
Zeiten in Ticks (60 je Sekunde); alle Abschnitte stehen in SEQ unten und sind Vorschlaege fuer die Code-Sitzung.
"""
import argparse, json, math, os, sys
import bpy
import numpy as np
from mathutils import Matrix, Vector

HIER = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HIER, "..", "..", "..", ".."))
ap = argparse.ArgumentParser()
ap.add_argument("--aus", default=os.path.join(HIER, "zwischen"))
ap.add_argument("--modus", default="messung")
ap.add_argument("--sz", default="treffer,leer")
ap.add_argument("--schritt", type=int, default=2, help="GIF: jeder n-te Tick (2 = 30 Bilder/s)")
ap.add_argument("--ansichten", default="n6,f12,seite")
ap.add_argument("--ticks", default="", help="nur diese Ticks (GIF-Modus, zum Pruefen)")
ap.add_argument("--phase1", action="store_true", help="Koerpertextur aus dem glb (Phase 1) statt Phase 2")
ap.add_argument("--samples", type=int, default=12)
args = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
args.aus = os.path.abspath(args.aus)
os.makedirs(args.aus, exist_ok=True)

# ------------------------------------------------------------------------------------------------------------------
# Rig (Spiegel von Rig.cs / GormPose.cs; glTF-Achsen: x seitlich, y oben, z vorn)
# ------------------------------------------------------------------------------------------------------------------
PIVOT = {
    "torso": (0, 1.15, 0), "head": (0, 2.5, 0.42), "jaw": (0, 2.7, 0.58),
    "upper_arm_px": (0.86, 2.3, 0.26), "upper_arm_nx": (-0.86, 2.22, 0.26),
    "forearm_px": (1.04, 1.46, 0.42), "forearm_nx": (-1.04, 1.38, 0.42), "wrap_nx": (-1.04, 1.38, 0.42),
    "club": (1.0, 0.56, 0.58),
    "thigh_px": (0.36, 1.12, 0), "thigh_nx": (-0.36, 1.12, 0), "shin_px": (0.44, 0.6, 0.12), "shin_nx": (-0.44, 0.6, 0.12),
}
# Teil: (Gelenk, Eltern, Seite)
TEILE = {
    "torso": ("torso", None, 0), "head": ("head", "torso", 0), "jaw": ("jaw", "head", 0),
    "upper_arm_px": ("uaP", "torso", 1), "forearm_px": ("faP", "upper_arm_px", 1), "club": ("club", "forearm_px", 0),
    "upper_arm_nx": ("uaN", "torso", -1), "forearm_nx": ("faN", "upper_arm_nx", -1), "wrap_nx": ("wrap", "forearm_nx", -1),
    "thigh_px": ("thP", "torso", 1), "shin_px": ("shP", "thigh_px", 1),
    "thigh_nx": ("thN", "torso", -1), "shin_nx": ("shN", "thigh_nx", -1),
}
GELENKE = ["torso", "head", "jaw", "uaP", "uaN", "faP", "faN", "thP", "thN", "shP", "shN"]
FAUST = np.array([0, -0.88, 0.06])      # GormPose.Fist, im Rahmen von forearm_nx
MAUL = np.array([0, 0.15, 0.40])        # Maulmitte, im Rahmen von head (Ursprung des Bruell-Effekts)


def rx(d):
    c, s = math.cos(math.radians(d)), math.sin(math.radians(d))
    return np.array([[1, 0, 0, 0], [0, c, -s, 0], [0, s, c, 0], [0, 0, 0, 1]], float)


def ry(d):
    c, s = math.cos(math.radians(d)), math.sin(math.radians(d))
    return np.array([[c, 0, s, 0], [0, 1, 0, 0], [-s, 0, c, 0], [0, 0, 0, 1]], float)


def rz(d):
    c, s = math.cos(math.radians(d)), math.sin(math.radians(d))
    return np.array([[c, -s, 0, 0], [s, c, 0, 0], [0, 0, 1, 0], [0, 0, 0, 1]], float)


def tr(v):
    m = np.eye(4)
    m[:3, 3] = v
    return m


def rahmen(pose, absenkung=0.0):
    """Spaltenmatrizen (v' = F v); Teil-Eckpunkte liegen relativ zum Drehpunkt."""
    F = {}
    for name in TEILE:
        j, eltern, seite = TEILE[name]
        lift, spread, turn = pose.get(j, (0, 0, 0))
        T = rx(-lift) if False else np.eye(4)
        # Rig.Lift(d) = RotX(-d); Zeilen Lift*RotZ*RotY  ==  Spalten RotY @ RotZ @ Lift
        t = ry(turn) @ rz(spread * seite) @ rx(-lift)
        if j == "head":
            t = t @ ry(pose.get("_kopfnach", 0.0))      # Astra: Maske nach der Neigung zurueckdrehen (um die Kopf-Hochachse)
        p = np.array(PIVOT[name], float)
        if eltern is None:
            F[name] = tr(p + [0, -absenkung, 0]) @ t
        else:
            F[name] = F[eltern] @ tr(p - np.array(PIVOT[eltern], float)) @ t
    return F


def punkt(F, teil, lokal):
    v = F[teil] @ np.array([*lokal, 1.0])
    return v[:3]

bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
bpy.ops.import_scene.gltf(filepath=os.path.join(ROOT, "assets", "models", "gorm.glb"))
OBJ = {o.name: o for o in sc.objects if o.type == "MESH"}
C = Matrix(((1, 0, 0, 0), (0, 0, -1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))     # glTF (x,y,z) -> Blender (x,-z,y)
Ci = C.inverted()
LOKAL = {}
for n, o in OBJ.items():                                                     # Eckpunkte im glTF-Teilrahmen
    LOKAL[n] = np.array([[v.co.x, v.co.z, -v.co.y] for v in o.data.vertices], float)
for o in OBJ.values():
    o.rotation_mode = "QUATERNION"
if not args.phase1:                                                              # Phase-2-Koerpertextur (wie in Astras Probe)
    for o in OBJ.values():
        for m in o.data.materials:
            for nd in (m.node_tree.nodes if m and m.use_nodes else []):
                if nd.type == "TEX_IMAGE" and nd.image and "body" in nd.image.name.lower():
                    nd.image = bpy.data.images.load(os.path.join(ROOT, "assets", "models", "gorm_body_phase2.png"))
HOOK_FILE = LOKAL["hook"]


def weltpunkte(F, n):
    return (F[n] @ np.c_[LOKAL[n], np.ones(len(LOKAL[n]))].T).T[:, :3]


# Kasten von Rumpf und Kopf (Naeherung fuer Durchstiche), im Rahmen des Teils, auf 80 % geschrumpft
def kasten(n):
    p = LOKAL[n]
    mn, mx = p.min(0), p.max(0)
    mid = (mn + mx) / 2
    return mid - (mx - mn) * 0.4, mid + (mx - mn) * 0.4


KASTEN = {n: kasten(n) for n in ("torso", "head")}


def eindringen(F):
    """Groesste Eindringtiefe (m) von Armen/Keule/Wickel in Rumpf- und Kopfkasten (Naeherung)."""
    worst = 0.0
    wo = ""
    for arm in ("upper_arm_px", "upper_arm_nx", "forearm_px", "forearm_nx", "club", "wrap_nx"):
        w = weltpunkte(F, arm)
        for k in ("torso", "head"):
            lo, hi = KASTEN[k]
            loc = (np.linalg.inv(F[k]) @ np.c_[w, np.ones(len(w))].T).T[:, :3]
            tief = np.minimum(loc - lo, hi - loc).min(1)
            m = tief.max()
            if m > worst:
                worst, wo = m, f"{arm}->{k}"
    return worst, wo


# ------------------------------------------------------------------------------------------------------------------
# Haltungen (Lift, Spread, Turn in Grad je Gelenk; 'ab' = Absenkung der Hueften in m). Beine macht der IK.
# ------------------------------------------------------------------------------------------------------------------
def H(ab, **kw):
    p = {g: (0, 0, 0) for g in GELENKE}
    p.update(kw)
    p["ab"] = ab
    return p


# Ausgangshaltung = Oberkoerper von Bruellen B (Tick 180), aber beide Fuesse am Boden (statt Bein in der Luft)
S0 = H(0.42, torso=(-42, 0, 36), head=(34, 0, -32), jaw=(-14, 0, 0), uaN=(40, 16, 0), faN=(55, 0, 0), uaP=(-25, 12, 0), faP=(95, 0, 0))
ANK_A = H(0.52, torso=(-54, 0, 40), head=(42, 0, -36), jaw=(-20, 0, 0), uaN=(75, 12, 0), faN=(105, 0, 0), uaP=(-50, 20, 0), faP=(50, 0, 0))
ANK_B = H(0.56, torso=(-50, 0, 46), head=(46, 0, -42), jaw=(-26, 0, 0), uaN=(80, 14, 0), faN=(112, 0, 0), uaP=(-60, 22, 0), faP=(40, 0, 0))
LAUF = H(0.30, torso=(-32, 0, 30), head=(26, 0, -28), jaw=(-10, 0, 0), uaN=(60, 14, 0), faN=(75, 0, 0), uaP=(-38, 20, 0), faP=(55, 0, 0))
DURCH = H(0.34, torso=(-38, 0, 52), head=(-2, 0, -50), jaw=(-6, 0, 0), uaN=(92, 16, 0), faN=(118, 0, 0), uaP=(-20, 28, 0), faP=(85, 0, 0))
STOSS = H(0.30, torso=(-48, 0, 44), head=(-8, 0, -40), jaw=(-30, 0, 0), uaN=(104, 12, 0), faN=(30, 0, 0), uaP=(-8, 30, 0), faP=(70, 0, 0))
KEUCH = H(0.42, torso=(-28, 0, 14), head=(20, 0, -10), jaw=(-16, 0, 0), uaN=(8, 18, 0), faN=(24, 0, 0), uaP=(6, 18, 0), faP=(30, 0, 0))
REST_T = H(0.20, torso=(-10, 0, 0), head=(-4, 0, 0), jaw=(-22, 0, 0), uaN=(8, 18, 0), faN=(24, 0, 0), uaP=(8, 18, 0), faP=(24, 0, 0))
BREMS = H(0.30, torso=(-6, 0, 18), head=(18, 0, -14), jaw=(-28, 0, 0), uaN=(34, 64, 0), faN=(36, 0, 0), uaP=(30, 64, 0), faP=(36, 0, 0))
TAUMEL = H(0.36, torso=(-20, 0, 26), head=(14, 0, -10), jaw=(-20, 0, 0), uaN=(18, 34, 0), faN=(30, 0, 0), uaP=(14, 32, 0), faP=(36, 0, 0))
KEUCH_L = H(0.42, torso=(-30, 0, 34), head=(20, 0, -12), jaw=(-18, 0, 0), uaN=(8, 20, 0), faN=(24, 0, 0), uaP=(6, 20, 0), faP=(30, 0, 0))
SUCH = H(0.32, torso=(-14, 0, 62), head=(12, 0, 36), jaw=(-14, 0, 0), uaN=(10, 20, 0), faN=(22, 0, 0), uaP=(6, 20, 0), faP=(26, 0, 0))

EASE = {
    "io": lambda u: u * u * (3 - 2 * u),
    "aus": lambda u: 1 - (1 - u) ** 3,
    "ein": lambda u: u * u,
    "lin": lambda u: u,
}

V = 7.0                  # Lauftempo in m/s (Vorschlag; Spieler 6 m/s)
BEAT = 30                # Ticks je Schlag (120 BPM)
CONTACT_Z = -3.0         # Wurzel von Gorm beim Aufprall (m vor dem Spieler, Spieler im Ursprung)
SZN = {
    "treffer": dict(tE=180, brems=10, bremsart="lin", ende=300, letzter_mid=198, nachsetzen=8),
    "leer": dict(tE=195, brems=54, bremsart="pow", ende=369, letzter_mid=245, nachsetzen=58),
}


def seq(sz):
    p = SZN[sz]
    tE = p["tE"]
    a = [(30, "Ducken", "io", ANK_A), (60, "Anspannen", "io", ANK_B), (90, "Anlauf", "io", LAUF), (tE, "Lauf", "lin", LAUF)]
    if sz == "treffer":
        a += [(tE + 4, "Stoss", "aus", STOSS), (tE + 16, "Rueckprall", "io", KEUCH), (tE + 75, "Erholung", "lin", KEUCH),
              (tE + 105, "Aufrichten", "io", REST_T), (p["ende"], "Ende", "lin", REST_T)]
    else:
        a += [(tE + 24, "Bremsen", "aus", BREMS), (tE + 54, "Auslaufen", "io", TAUMEL), (tE + 84, "Erholung", "io", KEUCH_L),
              (tE + 144, "Suchen", "io", SUCH), (p["ende"], "Aufrichten", "io", SUCH)]
    return a


def io(u):
    u = min(1.0, max(0.0, u))
    return u * u * (3 - 2 * u)


def vel(sz, t):
    p = SZN[sz]
    if t < 60:
        return 0.0
    if t < 120:
        return V * io((t - 60) / 60.0)
    if t < p["tE"]:
        return V
    u = (t - p["tE"]) / p["brems"]
    if u >= 1:
        return 0.0
    return V * (1 - u) if p["bremsart"] == "lin" else V * (1 - u) ** 1.6


def cam_xz(sz, t):
    p = SZN[sz]
    if sz == "treffer":                         # Spieler weicht ein wenig seitlich aus, wird beim Aufprall zurueckgestossen
        cx = -0.8 * io((t - 100) / 60.0)
        cz = 1.2 * EASE["aus"](min(1.0, max(0.0, (t - p["tE"]) / 20.0)))
    else:                                       # Spieler springt spaet 2,5 m zur Seite
        cx = 2.5 * io((t - (p["tE"] - 28)) / 24.0)
        cz = 0.0
    return cx, cz


def wrap(a):
    return (a + 180) % 360 - 180


def bahn_rechnen(sz, z0):
    p = SZN[sz]
    n = p["ende"] + 1
    xs, zs, ps, vs, cxs, czs, cys = [], [], [], [], [], [], []
    for t in range(n):
        cx, cz = cam_xz(sz, t)
        cxs.append(cx); czs.append(cz)
    x, z, psi = 0.0, z0, 0.0
    cy = None
    for t in range(n):
        v = vel(sz, t)
        xs.append(x); zs.append(z); ps.append(psi); vs.append(v)
        tz = math.degrees(math.atan2(-(x - cxs[t]), -(z - czs[t])))     # Blickrichtung der Kamera auf Gorm (Grad um Blender-z)
        cy = tz if cy is None else cy + wrap(tz - cy) * 0.10
        cys.append(cy)
        if t >= 60 and z < -0.8 and t < p["tE"] + p["brems"]:           # eingeschraenktes Lenken: verzoegert, Drehrate begrenzt
            d = max(0, t - 10)
            ziel = math.degrees(math.atan2(cxs[d] - x, czs[d] - z))
            psi += max(-0.40, min(0.40, wrap(ziel - psi) * 0.25))
            psi = max(-28.0, min(28.0, psi))
        x += v / 60.0 * math.sin(math.radians(psi))
        z += v / 60.0 * math.cos(math.radians(psi))
    return dict(x=xs, z=zs, psi=ps, v=vs, cx=cxs, cz=czs, cy=cys)


def bahn(sz):
    z0 = -14.0
    for _ in range(5):
        b = bahn_rechnen(sz, z0)
        z0 += CONTACT_Z - b["z"][SZN[sz]["tE"]]
    return bahn_rechnen(sz, z0)


def wurzel(b, t):
    t = min(max(t, 0.0), len(b["x"]) - 1.001)
    i = int(t)
    f = t - i
    return tuple(b[k][i] * (1 - f) + b[k][i + 1] * f for k in ("x", "z", "psi"))


def welt_von_lokal(r, lx, lz):
    x, z, psi = r
    s, c = math.sin(math.radians(psi)), math.cos(math.radians(psi))
    return (x + lx * c + lz * s, z - lx * s + lz * c)


def lokal_von_welt(r, P):
    x, z, psi = r
    s, c = math.sin(math.radians(psi)), math.cos(math.radians(psi))
    dx, dz = P[0] - x, P[1] - z
    return (dx * c - dz * s, dx * s + dz * c)


def fuss_plan(sz, b):
    """Je Bein: Liste von Standphasen (Aufsetzen, Abheben, Weltpunkt). Der Weltpunkt bleibt in der Standphase fest: kein Rutschen."""
    p = SZN[sz]
    tE = p["tE"]
    plan = {}
    for bein, off, lat, zl, lift0 in (("P", 75, 0.44, -0.35, 62), ("N", 90, -0.44, 0.45, 70)):
        e = [dict(touch=-1e9, lift=lift0, P=welt_von_lokal(wurzel(b, 0), lat, zl), h=0.0)]
        k = 0
        while off + 30 * k <= p["letzter_mid"]:
            mid = off + 30 * k
            r = wurzel(b, mid)
            v = b["v"][min(int(mid), len(b["v"]) - 1)]
            acc = (1 - v / V) if mid < 120 else 0.0
            br = (1 - v / V) if mid >= tE else 0.0
            zc = 0.0 + 0.40 * br - 0.20 * acc
            e.append(dict(touch=mid - 3.8, lift=mid + 3.8, P=welt_von_lokal(r, lat, zc)))
            k += 1
        plan[bein] = e
    # Schlussschritte: nach dem Stopp setzen die Beine nach, bis der Stand zum Koerper passt (Fuss P hinten, Fuss N vorn)
    rend = wurzel(b, len(b["x"]) - 1)
    final = {"P": (0.44, -0.30), "N": (-0.44, 0.35)}
    fehl = {bn: abs(lokal_von_welt(rend, plan[bn][-1]["P"])[1] - final[bn][1]) for bn in plan}
    l = p["nachsetzen"] + tE
    for bn in sorted(fehl, key=lambda k: -fehl[k]):
        if fehl[bn] > 0.25:
            l = max(l, plan[bn][-1]["touch"] + 8.6)
            plan[bn][-1]["lift"] = l
            plan[bn].append(dict(touch=l + 14, lift=1e9, P=welt_von_lokal(rend, *final[bn]), h=0.18))
            l += 16
    for bn in plan:
        plan[bn][-1]["lift"] = 1e9
    return plan


def fuss_lokal(b, plan, bein, t):
    """(z, y) des Fusses im Wurzelrahmen (Gorm blickt +z) zum Tick t."""
    e = plan[bein]
    r = wurzel(b, t)
    g = min(1.0, b["v"][min(int(t), len(b["v"]) - 1)] / V)
    for i, s in enumerate(e):
        if s["touch"] <= t <= s["lift"]:
            return lokal_von_welt(r, s["P"])[1], 0.0
        if t < s["touch"]:
            a = e[i - 1]
            u = (t - a["lift"]) / (s["touch"] - a["lift"])
            P = (a["P"][0] + (s["P"][0] - a["P"][0]) * io(u), a["P"][1] + (s["P"][1] - a["P"][1]) * io(u))
            h = s.get("h", 0.34 * (0.35 + 0.65 * g))
            return lokal_von_welt(r, P)[1], h * math.sin(math.pi * u ** 0.65) ** 1.3
    return lokal_von_welt(r, e[-1]["P"])[1], 0.0


# ------------------------------------------------------------------------------------------------------------------
# IK der Beine (zwei Gelenke, in der Laengsebene des Koerpers)
# ------------------------------------------------------------------------------------------------------------------
SOLE = {}
for _s, _n in (("P", "shin_px"), ("N", "shin_nx")):
    _p = LOKAL[_n]
    SOLE[_s] = _p[_p[:, 1] < _p[:, 1].min() + 0.06].mean(0)
IKGUESS = {"P": np.array([30.0, -60.0]), "N": np.array([30.0, -60.0])}


def sohle_tief(pose, ab, bein):
    """Tiefster Punkt des Unterschenkels (Fussunterseite) in Weltkoordinaten (y)."""
    F = rahmen(pose, ab)
    n = "shin_px" if bein == "P" else "shin_nx"
    return float((LOKAL[n] @ F[n][:3, :3].T + F[n][:3, 3])[:, 1].min())


def sohle_welt(pose, ab, bein):
    F = rahmen(pose, ab)
    n = "shin_px" if bein == "P" else "shin_nx"
    return (F[n] @ np.append(SOLE[bein], 1.0))[:3]


def ik(pose, ab, bein, zz, yy):
    th, sh = ("thP", "shP") if bein == "P" else ("thN", "shN")
    turn = -pose["torso"][2]

    def f(v):
        q = dict(pose)
        q[th] = (v[0], 0, turn)
        q[sh] = (v[1], 0, 0)
        s = sohle_welt(q, ab, bein)
        return np.array([s[2] - zz, sohle_tief(q, ab, bein) - yy])

    def loese(x):
        x = np.array(x, float)
        for _ in range(30):
            r = f(x)
            if np.abs(r).max() < 5e-4:
                break
            J = np.zeros((2, 2))
            for k in range(2):
                d = np.zeros(2)
                d[k] = 0.5
                J[:, k] = (f(x + d) - r) / 0.5
            try:
                st = np.linalg.solve(J + np.eye(2) * 1e-3, -r)
            except np.linalg.LinAlgError:
                break
            x = x + np.clip(st, -20, 20)
            x[0] = np.clip(x[0], -70, 125)
            x[1] = np.clip(x[1], -160, 8)
        return x, float(np.abs(f(x)).max())

    best = loese(IKGUESS[bein])
    for st in ((30.0, -60.0), (60.0, -110.0), (-20.0, -30.0), (10.0, -5.0), (80.0, -140.0), (-50.0, -80.0)):
        if best[1] < 5e-3:
            break
        c = loese(st)
        if c[1] < best[1]:
            best = c
    IKGUESS[bein] = best[0].copy()
    return best


# ------------------------------------------------------------------------------------------------------------------
# Zustand je Tick
# ------------------------------------------------------------------------------------------------------------------
BAHN, PLAN = {}, {}
for _sz in SZN:
    BAHN[_sz] = bahn(_sz)
    PLAN[_sz] = fuss_plan(_sz, BAHN[_sz])


def lerp_pose(a, b, e):
    o = {g: tuple(a[g][i] + (b[g][i] - a[g][i]) * e for i in range(3)) for g in GELENKE}
    o["ab"] = a["ab"] + (b["ab"] - a["ab"]) * e
    return o


def basis_pose(sz, t):
    vor, start = S0, 0
    for tend, name, ease, ziel in seq(sz):
        if t <= tend:
            u = (t - start) / max(1, tend - start)
            return lerp_pose(vor, ziel, EASE[ease](min(1.0, max(0.0, u)))), name, start, tend
        vor, start = ziel, tend
    return dict(vor), "Ende", start, start


def addp(p, g, d):
    p[g] = tuple(p[g][i] + d[i] for i in range(3))


def zustand(sz, t, ueber=None):
    """Haltung im Wurzelrahmen, Bein-IK, Weltwurzel. ueber: dict(durch=0..1, lenk=-1..1) fuer Einzelbilder."""
    ueber = ueber or {}
    b, plan, p = BAHN[sz], PLAN[sz], SZN[sz]
    pose, name, s0, s1 = basis_pose(sz, t)
    ab = pose["ab"]
    v = b["v"][t]
    g = min(1.0, v / V)
    if "g" in ueber:
        g = ueber["g"]
    # Zittern in der Ankuendigung: wird staerker bis zum Start
    if 30 <= t < 60 or (t < 30 and False):
        a = (t - 30) / 30.0
        ph = 2 * math.pi * t / 4.5
        addp(pose, "torso", (1.4 * a * math.sin(ph), 0, 0)); addp(pose, "head", (1.0 * a * math.sin(ph + 1), 0, 0))
        addp(pose, "uaN", (2.0 * a * math.sin(ph + 2), 0, 0)); addp(pose, "uaP", (2.0 * a * math.sin(ph), 0, 0))
        ab += 0.012 * a * math.sin(ph)
    # Lauf: Schrittzyklus = ein Schlag (30 Ticks), zwei Schritte
    phi = (t - 60) / 30.0
    if "phi" in ueber:
        phi = ueber["phi"]
    if g > 0 and t < p["tE"] + 12:
        w = g
        addp(pose, "torso", (2.0 * w * math.cos(4 * math.pi * phi), 0, 4.0 * w * math.sin(2 * math.pi * phi)))
        addp(pose, "head", (-1.0 * w * math.cos(4 * math.pi * phi), 0, -3.0 * w * math.sin(2 * math.pi * phi)))
        addp(pose, "uaP", (24 * w * math.sin(2 * math.pi * (phi - 0.55)), 0, 0))
        addp(pose, "uaN", (6 * w * math.sin(2 * math.pi * phi), 0, 0))
        addp(pose, "faP", (10 * w * math.sin(2 * math.pi * (phi - 0.35)), 0, 0))
        ab += 0.05 * w * math.cos(4 * math.pi * (phi - 0.5))
    # Kurve: Rumpf und Kopf fuehren in die Kurve, der aussen liegende Arm schwingt aus
    if "lenk" in ueber:
        lenk = ueber["lenk"]
    else:
        i = min(max(t, 2), len(b["psi"]) - 3)
        lenk = max(-1.0, min(1.0, (b["psi"][i + 2] - b["psi"][i - 2]) / 4.0 / 0.30)) * g
    if abs(lenk) > 1e-4:
        addp(pose, "torso", (-3.0 * abs(lenk), 0, 12.0 * lenk))
        addp(pose, "head", (0, 0, 9.0 * lenk))
        if lenk > 0:
            addp(pose, "uaN", (0, 20.0 * lenk, 0))
            addp(pose, "faN", (-10.0 * lenk, 0, 0))
        else:
            addp(pose, "uaP", (0, 20.0 * -lenk, 0))
    # Durchbruch durch eine Saeule: eine Haltung im Lauf, ohne Tempoverlust (Einzelbild)
    d = ueber.get("durch", 0.0)
    if d > 0:
        mix = lerp_pose(pose, {**DURCH, "ab": DURCH["ab"]}, d)
        mix["ab"] = ab * (1 - d) + DURCH["ab"] * d
        pose, ab = mix, mix["ab"]
    # Erholung: Atmen
    if name in ("Erholung", "Suchen", "Aufrichten", "Rueckprall") and sz in ("treffer", "leer"):
        z = (t - (p["tE"] + 16)) / 30.0
        addp(pose, "torso", (2.4 * math.sin(2 * math.pi * z), 0, 0))
        addp(pose, "jaw", (-5.0 * (0.5 + 0.5 * math.sin(2 * math.pi * z)), 0, 0))
        addp(pose, "uaP", (1.5 * math.sin(2 * math.pi * z + 1), 0, 0))
        ab += 0.012 * math.sin(2 * math.pi * z)
    # Keule darf den Boden nicht beruehren: Unterarm (Keulenarm) so weit heben, bis die Keule frei ist
    for teil, gel in (("club", "faP"), ("forearm_px", "faP"), ("forearm_nx", "faN")):
        for _ in range(40):
            yk = weltpunkte(rahmen(pose, ab), teil)[:, 1].min()
            if yk >= 0.12 or pose[gel][0] > 150:
                break
            pose[gel] = (pose[gel][0] + 4, pose[gel][1], pose[gel][2])
    # Rumpf darf nicht in den Boden: Absenkung begrenzen
    for _ in range(40):
        if weltpunkte(rahmen(pose, ab), "torso")[:, 1].min() >= 0.02:
            break
        ab -= 0.01
    # Beine
    res = 0.0
    for bein in ("P", "N"):
        if "fuss" in ueber:
            zz, yy = ueber["fuss"][bein]
        else:
            zz, yy = fuss_lokal(b, plan, bein, t)
        xk, r = ik(pose, ab, bein, zz, yy)
        th, sh = ("thP", "shP") if bein == "P" else ("thN", "shN")
        pose[th] = (xk[0], 0, -pose["torso"][2])
        pose[sh] = (xk[1], 0, 0)
        res = max(res, r)
    r = wurzel(b, t)
    return dict(pose=pose, ab=ab, name=name, v=v, g=g, root=r, ikfehler=res, lenk=lenk, t=t)


def rahmen_von(z):
    return rahmen(z["pose"], z["ab"])


def messen(z):
    F = rahmen_von(z)
    alle = np.vstack([weltpunkte(F, n) for n in TEILE])
    d, wo = eindringen(F)
    th = math.tan(math.radians(35))
    tw = th * 854 / 480

    def passt(D):
        zz = D - alle[:, 2]
        if (zz <= 0.3).any():
            return False
        return bool((np.abs((alle[:, 1] - 1.6) / zz) / th <= 1).all() and (np.abs(alle[:, 0] / zz) / tw <= 1).all())

    lo, hi = 2.0, 30.0
    for _ in range(26):
        mid = (lo + hi) / 2
        if passt(mid):
            hi = mid
        else:
            lo = mid
    return dict(t=z["t"], abschnitt=z["name"], v=round(z["v"], 2), ab=round(z["ab"], 3), hoehe_max=round(float(alle[:, 1].max()), 2),
                boden_min=round(float(alle[:, 1].min()), 3), keule_boden=round(float(weltpunkte(F, "club")[:, 1].min()), 3),
                breite_max=round(float(np.abs(alle[:, 0]).max()), 2), z_max=round(float(alle[:, 2].max()), 2),
                z_min=round(float(alle[:, 2].min()), 2), eindringen=round(float(d), 3), eindringen_wo=wo,
                ik_fehler=round(z["ikfehler"], 4), bildrand_ab=round(hi, 2))

# ------------------------------------------------------------------------------------------------------------------
# Szene
# ------------------------------------------------------------------------------------------------------------------
def lin(rgb255):
    return tuple(((c / 255) / 12.92) if c / 255 <= 0.04045 else (((c / 255) + 0.055) / 1.055) ** 2.4 for c in rgb255)


KETTE = [bpy.data.objects.new("kl%d" % i, OBJ["chain_link"].data) for i in range(60)]
for o in KETTE:
    sc.collection.objects.link(o)
    o.rotation_mode = "QUATERNION"
HAKEN = OBJ["hook"]
OBJ["chain_link"].hide_render = True

engines = [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items]
sc.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines else "BLENDER_EEVEE"
try:
    sc.eevee.taa_render_samples = args.samples
except AttributeError:
    pass
sc.view_settings.view_transform = "Standard"
sc.render.image_settings.file_format = "PNG"
sc.render.image_settings.color_mode = "RGBA"
pal = json.load(open(os.path.join(ROOT, "assets", "palette", "hauptpalette.json"), encoding="utf-8"))
NEBEL = lin(pal["nebelfarbe"])

world = bpy.data.worlds.new("w")
sc.world = world
world.use_nodes = True
wn = world.node_tree
bg = wn.nodes["Background"]
bg.inputs[0].default_value = (0.30, 0.29, 0.36, 1)
bg.inputs[1].default_value = 1.0
sc.render.film_transparent = True


def material(name, farbe):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    m.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (*farbe, 1)
    m.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 0.95
    return m


def licht(name, art, staerke, ort, farbe, rot=None, groesse=1.0):
    d = bpy.data.lights.new(name, art)
    d.energy = staerke
    d.color = farbe
    if art == "AREA":
        d.size = groesse
    o = bpy.data.objects.new(name, d)
    sc.collection.objects.link(o)
    o.location = ort
    if rot:
        o.rotation_euler = rot
    return o


# Fackel des Spielers (warm, von vorn-links) und kuehles Randlicht von hinten
SONNE = licht("sonne", "SUN", 3.0, (0, 0, 10), lin((214, 170, 64)), rot=(math.radians(62), 0, math.radians(-20)))
RAND = licht("rand", "SUN", 1.0, (0, 0, 10), lin((126, 144, 165)), rot=(math.radians(110), 0, math.radians(160)))

cd = bpy.data.cameras.new("cam")
cam = bpy.data.objects.new("cam", cd)
sc.collection.objects.link(cam)
sc.camera = cam

mark = bpy.data.objects.new("maul", None)
sc.collection.objects.link(mark)
bpy.ops.mesh.primitive_uv_sphere_add(radius=0.12, location=(0, 0, 0))
marker = bpy.context.object
mm = bpy.data.materials.new("marker")
mm.use_nodes = True
nt = mm.node_tree
em = nt.nodes.new("ShaderNodeEmission")
em.inputs["Color"].default_value = (1.0, 0.1, 0.05, 1)
em.inputs["Strength"].default_value = 6.0
nt.links.new(em.outputs[0], nt.nodes["Material Output"].inputs["Surface"])
marker.data.materials.append(mm)
marker.hide_render = True


def blender_pos(p):
    return Vector((p[0], -p[2], p[1]))



def welt_matrix(x, z, psi):
    return tr([x, 0, z]) @ ry(psi)


def setze_kette(F, W, g):
    """Kette von der Faust zum Boden und von dort nach hinten ausgelegt (im Lauf gestreckt hinterher), am Ende der Haken."""
    fl = punkt(F, "forearm_nx", FAUST)
    drop = np.array([fl[0], 0.05, fl[2] - 0.45 * g])
    d0 = np.array([-0.5, 0.0, 0.85])
    d1 = np.array([0.08, 0.0, -1.0])
    d = d0 * (1 - g) + d1 * g
    d = d / np.linalg.norm(d)
    ende = drop + d * (1.1 + 0.6 * g)

    def w(p):
        return blender_pos((W @ np.append(p, 1.0))[:3])

    faust, boden_p, ende_b = w(fl), w(drop), w(ende)
    pts = [faust, boden_p, ende_b]
    gesamt = [(pts[i + 1] - pts[i]).length for i in range(2)]
    laenge = sum(gesamt)
    n = min(len(KETTE), max(1, int(laenge / 0.19)))
    for i, o in enumerate(KETTE):
        if i >= n:
            o.hide_render = True
            continue
        o.hide_render = False
        s = min(0.17 + i * 0.19 if laenge > 0.35 else laenge / 2, laenge)
        seg = 0 if s <= gesamt[0] or gesamt[1] < 1e-6 else 1
        a, b2 = pts[seg], pts[seg + 1]
        sl = s if seg == 0 else s - gesamt[0]
        tang = (b2 - a).normalized()
        q = tang.to_track_quat("Z", "Y").to_matrix().to_4x4()
        rot = Matrix.Rotation(math.radians(90 * (i % 2)), 4, "Z")
        o.matrix_world = Matrix.Translation(a + tang * sl) @ q @ rot
    tang = (ende_b - boden_p).normalized()
    q = tang.to_track_quat("Z", "Y").to_matrix().to_4x4()
    HAKEN.matrix_world = Matrix.Translation(ende_b - tang * 0.35) @ q @ Matrix.Scale(1.8, 4)


def stelle(z, W):
    F = rahmen_von(z)
    for n, o in OBJ.items():
        if n in F:
            o.matrix_world = C @ Matrix((W @ F[n]).tolist()) @ Ci
    setze_kette(F, W, z["g"])
    return F


def kamera_spieler(cx, cz, cy):
    cd.type = "PERSP"
    cd.sensor_fit = "VERTICAL"
    cd.sensor_height = 24
    cd.lens = 12 / math.tan(math.radians(35))
    cd.clip_start, cd.clip_end = 0.1, 100
    cam.location = (cx, -cz, 1.6)
    cam.rotation_euler = (math.pi / 2, 0, math.radians(cy))
    sc.render.resolution_x, sc.render.resolution_y = 854, 480
    sc.render.resolution_percentage = 100


def kamera_seite(zc):
    cd.type = "ORTHO"
    cd.ortho_scale = 7.2
    cd.clip_start, cd.clip_end = 0.1, 100
    cam.location = (-20, -zc, 3.2)
    cam.rotation_euler = (math.pi / 2, 0, -math.pi / 2)
    sc.render.resolution_x, sc.render.resolution_y = 600, 720
    sc.render.resolution_percentage = 100


FPX = 240 / math.tan(math.radians(35))
FOG = np.array([16, 11, 20]) / 255.0
BODEN, WAND, DECKE = np.array([44, 38, 46]) / 255.0, np.array([66, 58, 70]) / 255.0, np.array([34, 30, 38]) / 255.0
HALB = 8.0                      # halbe Breite der Halle (Wandabstand von der Mitte)
DECKH = 6.0


def nebelfaktor(d):
    """Nebel des Spiels: linear ab 3,25 m, bei 10 m ~43 % (volle Dichte ~19 m)."""
    return np.clip((d - 3.25) / 15.7, 0, 1)


_YS, _XS = np.mgrid[0:480, 0:854]


def hintergrund_welt(cx, cz, cy_deg):
    """Halle in Weltkoordinaten (Boden mit 2-m-Raster als Bewegungsreferenz, Waende mit Pfeilerbaendern, Decke 6 m), mit Nebel."""
    c = math.radians(cy_deg)
    fx, fy = -math.sin(c), math.cos(c)
    rxx, ryy = math.cos(c), math.sin(c)
    u = (_XS + 0.5 - 427) / FPX
    v = -(_YS + 0.5 - 240) / FPX
    bx, by = cx, -cz
    dx, dy = fx + u * rxx, fy + u * ryy
    INF = 1e9
    tf = np.where(v < -1e-6, 1.6 / np.maximum(-v, 1e-6), INF)
    tc = np.where(v > 1e-6, (DECKH - 1.6) / np.maximum(v, 1e-6), INF)
    twr = np.where(dx > 1e-6, (HALB - bx) / np.where(dx > 1e-6, dx, 1), INF)
    twl = np.where(dx < -1e-6, (-HALB - bx) / np.where(dx < -1e-6, dx, 1), INF)
    twf = np.where(dy < -1e-6, (-30 - by) / np.where(dy < -1e-6, dy, 1), INF)       # Rueckwand hinter dem Spieler (gross, im Nebel)
    twb = np.where(dy > 1e-6, (30 - by) / np.where(dy > 1e-6, dy, 1), INF)
    tw = np.minimum(np.minimum(twr, twl), np.minimum(twf, twb))
    t = np.minimum(np.minimum(tf, tc), tw)
    X, Y = bx + t * dx, by + t * dy
    farbe = np.tile(WAND, (480, 854, 1))
    ist_boden, ist_decke = (t == tf), (t == tc)
    # Boden: Schachbrett 2 m + Linien (Breite waechst mit der Entfernung gegen Aliasing)
    rast = (np.floor(X / 2) + np.floor(Y / 2)) % 2
    bod = BODEN * (0.86 + 0.28 * rast[..., None])
    lw = 0.035 + 0.9 * t / FPX
    lin_x = np.abs(((X + 1) % 2) - 1) < lw
    lin_y = np.abs(((Y + 1) % 2) - 1) < lw
    bod = np.where((lin_x | lin_y)[..., None], np.array([120, 108, 96]) / 255.0, bod)
    farbe = np.where(ist_boden[..., None], bod, farbe)
    # Decke
    dec = DECKE * (0.9 + 0.2 * (((np.floor(Y / 4)) % 2)[..., None]))
    farbe = np.where(ist_decke[..., None], dec, farbe)
    # Waende: Pfeilerbaender alle 4 m
    pf = (np.abs(((Y + 2) % 4) - 2) < 0.5)
    hoehe = 1.6 + t * v
    wand = WAND * (0.8 + 0.4 * pf[..., None]) * (0.75 + 0.25 * np.clip(hoehe / DECKH, 0, 1))[..., None]
    farbe = np.where((~ist_boden & ~ist_decke)[..., None], wand, farbe)
    farbe = farbe * (0.55 + 0.45 * np.exp(-t / 9.0))[..., None]
    f = nebelfaktor(t)[..., None]
    return farbe * (1 - f) + FOG * f


def hintergrund_seite(zc):
    ys, xs = np.mgrid[0:720, 0:600]
    hoehe = 3.2 - (ys + 0.5 - 360) / 100.0
    wz = zc + (xs + 0.5 - 300) / 100.0
    farbe = np.tile(np.array([40, 36, 46]) / 255.0, (720, 600, 1))
    farbe[hoehe > DECKH] = np.array([22, 18, 26]) / 255.0
    par = (np.floor(wz) % 2)[..., None]
    farbe = np.where((hoehe < 0)[..., None], np.array([22, 18, 26]) / 255.0 * (0.8 + 0.5 * par), farbe)
    farbe[(np.abs(wz - np.round(wz)) < 0.008) & (hoehe < 0.0) & (hoehe > -0.12)] = np.array((150, 140, 120)) / 255.0
    for h, cc in ((0.0, (150, 140, 120)), (DECKH, (190, 70, 60)), (3.5, (90, 90, 110))):
        zeile = np.abs(hoehe - h) < 0.012
        if h == 3.5:
            zeile &= ((xs // 14) % 2 == 0)
        farbe[zeile] = np.array(cc) / 255.0
    for m in range(0, 7):
        farbe[(np.abs(hoehe - m) < 0.012) & (xs < 14)] = np.array((150, 140, 120)) / 255.0
    return farbe


def fertig(roh, ziel, bgr, D=None):
    img = bpy.data.images.load(roh)
    h, w = img.size[1], img.size[0]
    px = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)[::-1]
    bpy.data.images.remove(img)
    rgb, a = px[..., :3], px[..., 3:4]
    if D is not None:
        f = float(nebelfaktor(D))
        rgb = rgb * (1 - f) + FOG * f
    out = np.clip(rgb * a + bgr * (1 - a), 0, 1)
    sr = out[::-1].reshape(-1, 3)
    flat = np.concatenate([sr, np.ones((sr.shape[0], 1))], axis=1).astype(np.float32).ravel()
    n = bpy.data.images.new("fertig", w, h, alpha=False)
    n.pixels = flat
    n.filepath_raw = ziel
    n.file_format = "PNG"
    n.save()
    bpy.data.images.remove(n)
    os.remove(roh)


def render(ziel, bgr, D=None):
    roh = os.path.join(args.aus, "_roh.png")
    sc.render.filepath = roh
    bpy.ops.render.render(write_still=True)
    fertig(roh, ziel, bgr, D)


# ------------------------------------------------------------------------------------------------------------------
# Einzelbilder (Schluesselhaltungen) und GIF-Bilder
# ------------------------------------------------------------------------------------------------------------------
STILLS = [
    # (id, Abschnitt, Szene, Tick, ueber, Titel)
    ("a0", "1 Ankuendigung", "treffer", 0, {}, "Ausgangshaltung"),
    ("a1", "1 Ankuendigung", "treffer", 30, {}, "Ducken, Schulter aufs Ziel"),
    ("a2", "1 Ankuendigung", "treffer", 60, {}, "Anspannen (zittert), Abstoss"),
    ("l0", "2 Lauf", "treffer", 75, {}, "Anlauf (2. Schritt)"),
    ("l1", "2 Lauf", "treffer", 135, {}, "Lauf: Stuetzphase"),
    ("l2", "2 Lauf", "treffer", 142, {}, "Lauf: Flugphase"),
    ("l3", "2 Lauf", "treffer", 150, {"lenk": 1.0}, "Lauf: Kurve nach rechts"),
    ("l4", "2 Lauf", "treffer", 150, {"durch": 1.0}, "Durchbruch Saeule"),
    ("t0", "3a Treffer", "treffer", 184, {}, "Aufprall: Schulterstoss"),
    ("t1", "3a Treffer", "treffer", 196, {}, "Rueckprall"),
    ("t2", "3a Treffer", "treffer", 240, {}, "Erholung (keucht)"),
    ("t3", "3a Treffer", "treffer", 285, {}, "Aufrichten"),
    ("e0", "3b Auslaufen", "leer", 222, {}, "Bremsen"),
    ("e1", "3b Auslaufen", "leer", 252, {}, "Auslaufen, taumelt"),
    ("e2", "3b Auslaufen", "leer", 300, {}, "Erholung (keucht)"),
    ("e3", "3b Auslaufen", "leer", 350, {}, "Sucht den Spieler"),
]


def modus_stills():
    meta = []
    for sid, abs_, sz, t, ueber, titel in STILLS:
        for _sz in IKGUESS:
            IKGUESS[_sz][:] = (30.0, -60.0)
        for tt in range(max(0, t - 3), t):                 # IK-Startwert einschwingen
            zustand(sz, tt, {k: v for k, v in ueber.items() if k in ("g", "phi")})
        z = zustand(sz, t, ueber)
        m = messen(z)
        meta.append(dict(id=sid, abschnitt=abs_, szene=sz, tick=t, titel=titel, name=z["name"], mess=m))
        for an in args.ansichten.split(","):
            if an in ("n6", "n10", "f12", "f15", "n4"):
                D = float(an[1:])
                W = welt_matrix(0, -D, 0)
                stelle(z, W)
                marker.hide_render = True
                if "durch" in ueber:
                    marker.location = blender_pos((W @ np.append(np.array(PIVOT["upper_arm_nx"]), 1.0))[:3])
                kamera_spieler(0, 0, 0)
                render(os.path.join(args.aus, "s_%s_%s.png" % (sid, an)), hintergrund_welt(0, 0, 0), D)
            else:
                W = welt_matrix(0, 0, 0)
                F = stelle(z, W)
                kamera_seite(0)
                marker.hide_render = "durch" not in ueber
                if "durch" in ueber:
                    sp = F["upper_arm_nx"] @ np.append(np.zeros(3), 1.0)
                    marker.location = blender_pos(sp[:3])
                render(os.path.join(args.aus, "s_%s_%s.png" % (sid, an)), hintergrund_seite(0))
        print("STILL", sid, t, z["name"], m["boden_min"], m["hoehe_max"], m["ik_fehler"])
    with open(os.path.join(args.aus, "stills.json"), "w", encoding="utf-8") as f:
        json.dump(meta, f, indent=1, ensure_ascii=False)


def modus_gif():
    marker.hide_render = True
    for sz in args.sz.split(","):
        b, p = BAHN[sz], SZN[sz]
        out = os.path.join(args.aus, "gif_" + sz)
        os.makedirs(out, exist_ok=True)
        ticks = [int(x) for x in args.ticks.split(",") if x] or list(range(0, p["ende"] + 1, args.schritt))
        for _sz in IKGUESS:
            IKGUESS[_sz][:] = (30.0, -60.0)
        info = []
        for t in range(0, p["ende"] + 1):
            z = zustand(sz, t)
            if t in ticks:
                x, zz, psi = z["root"]
                stelle(z, welt_matrix(x, zz, psi))
                kamera_spieler(b["cx"][t], b["cz"][t], b["cy"][t])
                D = math.hypot(x - b["cx"][t], zz - b["cz"][t])
                render(os.path.join(out, "f%04d.png" % t), hintergrund_welt(b["cx"][t], b["cz"][t], b["cy"][t]), D)
                info.append(dict(t=t, name=z["name"], abstand=round(D, 2)))
        with open(os.path.join(out, "frames.json"), "w", encoding="utf-8") as f:
            json.dump(info, f, indent=1)
        print("GIF", sz, len(info), "Bilder")


def modus_messung():
    erg = {}
    for sz in SZN:
        p, b = SZN[sz], BAHN[sz]
        for _sz in IKGUESS:
            IKGUESS[_sz][:] = (30.0, -60.0)
        zeilen = []
        for t in range(0, p["ende"] + 1):
            z = zustand(sz, t)
            if t % 2 == 0:
                zeilen.append(messen(z))
        erg[sz] = dict(zeilen=zeilen, start_abstand=round(-b["z"][0], 2), tE=p["tE"], ende=p["ende"], brems=p["brems"],
                       plan={bn: [dict(touch=round(s["touch"], 1) if s["touch"] > -1e8 else None, lift=round(s["lift"], 1) if s["lift"] < 1e8 else None,
                                       P=[round(s["P"][0], 2), round(s["P"][1], 2)]) for s in PLAN[sz][bn]] for bn in PLAN[sz]},
                       cam=[[round(b["cx"][t], 2), round(b["cz"][t], 2), round(b["cy"][t], 1)] for t in range(0, p["ende"] + 1, 10)],
                       psi_max=round(max(abs(x) for x in b["psi"]), 1), pfad=[[round(b["x"][t], 2), round(b["z"][t], 2)] for t in range(0, p["ende"] + 1, 10)])
        m = zeilen
        print("MESSUNG", sz, "start", erg[sz]["start_abstand"], "hoehe_max", max(x["hoehe_max"] for x in m), "boden_min", min(x["boden_min"] for x in m),
              "keule_boden", min(x["keule_boden"] for x in m), "eindringen", max(x["eindringen"] for x in m),
              "bildrand_ab", max(x["bildrand_ab"] for x in m), "breite", max(x["breite_max"] for x in m), "z_max", max(x["z_max"] for x in m),
              "ik_fehler", max(x["ik_fehler"] for x in m), "psi_max", erg[sz]["psi_max"])
    with open(os.path.join(args.aus, "messung.json"), "w", encoding="utf-8") as f:
        json.dump(erg, f, indent=1)


if args.modus == "messung":
    modus_messung()
elif args.modus == "stills":
    modus_stills()
elif args.modus == "gif":
    modus_gif()
