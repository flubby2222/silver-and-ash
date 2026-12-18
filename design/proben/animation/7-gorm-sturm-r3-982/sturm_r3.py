"""Gorm: Sturmangriff Runde 3 (#982 / #1231): Astras Haltungen und Zeitplan, Gewicht zurueck (Wurzelhub mit Nachsacken, grosse Fluege),
Ankuendigung = Bruellen (erster Ansturm: Bruellen + Laden; spaetere: Kurzbruellen in 1,2 oder 1,5 s).

Blender im Hintergrund (nichts Sichtbares, nichts Hoerbares):
  blender -b --python sturm_r2.py -- --teil probe|mess|stills|gif [--aus <absoluter Pfad>] [--v 16] [--wn 48] [--ank A] [--sz treffer]

Rig, Kamera, Licht und Renderer: ../5-gorm-sturm-1231/gorm_sturm.py (unveraendert geladen). Astras Haltungen (ready..skid, run)
werden unveraendert aus seiner sturm.py gelesen; neu sind nur: Fussplan mit IK (Stuetzfuss steht im Weltraum), Lauf als Funktion
des Tempos, Anlauframpe, zwei Ankuendigungen, Ueberblendung Warnung -> Lauf. Zeit in Ticks (60 je Sekunde).
"""
import argparse, ast, json, math, os, sys

HIER = os.path.dirname(os.path.abspath(__file__))
_i = sys.argv.index("--")
ap = argparse.ArgumentParser()
ap.add_argument("--teil", default="probe")
ap.add_argument("--aus", default=os.path.join(HIER, "zwischen", "r2"))
ap.add_argument("--samples", type=int, default=12)
ap.add_argument("--astra", default=r"D:\Game\.claude\worktrees\codex-sturm\design\proben\animation\5-gorm-sturm-astra-982\sturm.py")
ap.add_argument("--v", type=float, default=16.0)
ap.add_argument("--wn", type=int, default=48)
ap.add_argument("--ank", default="erst", help="erst = Bruellen + Laden; kurz = Kurzbruellen")
ap.add_argument("--kurz", type=int, default=90, help="Laenge des Kurzbruellens in Ticks (72 oder 90)")
ap.add_argument("--r2", action="store_true", help="Gangmodell von Runde 2 (Vergleich)")
ap.add_argument("--sz", default="treffer")
ap.add_argument("--seite", action="store_true", help="GIF aus der mitlaufenden Seitenkamera statt aus der Spielersicht")
ap.add_argument("--d0", type=float, default=24.0, help="Laufstrecke von der Stelle des Starts bis zum Kontakt in m")
va = ap.parse_args(sys.argv[_i + 1:])
va.aus = os.path.abspath(va.aus)
os.makedirs(va.aus, exist_ok=True)
sys.argv = sys.argv[:_i + 1] + ["--modus", "keiner", "--aus", va.aus, "--samples", str(va.samples)]
_pfad = os.path.abspath(os.path.join(HIER, "..", "5-gorm-sturm-1231", "gorm_sturm.py"))
exec(compile(open(_pfad, encoding="utf-8").read(), _pfad, "exec"), globals())
from mathutils import Quaternion

# ------------------------------------------------------------------------------------------------------------------
# Astras Definitionen unveraendert
# ------------------------------------------------------------------------------------------------------------------
_tree = ast.parse(open(va.astra, encoding="utf-8").read())
_keep = [n for n in _tree.body if (isinstance(n, ast.Assign) and isinstance(n.targets[0], ast.Name)
                                   and n.targets[0].id in ("ready", "sight", "load", "rest", "tired", "impact", "brake", "skid"))
         or (isinstance(n, ast.FunctionDef) and n.name in ("ease", "blend", "run", "motion"))]
AS = {"np": np, "math": math, "sin": math.sin, "cos": math.cos, "pi": math.pi, "radians": math.radians}
exec(compile(ast.Module(_keep, []), va.astra, "exec"), AS)
a_run, a_ease, a_blend = AS["run"], AS["ease"], AS["blend"]
READY, SIGHT, LOAD, REST = [list(map(float, AS[k])) for k in ("ready", "sight", "load", "rest")]
TIRED, IMPACT, BRAKE, SKID = [list(map(float, AS[k])) for k in ("tired", "impact", "brake", "skid")]


def rahmen_astra(v, ab):
    """Astras place() auf meinem Rig (wie vergleich.py): Wurzel mit seitlicher Neigung, Oberschenkel zur Laufrichtung (u=1)."""
    t, r, h, j, a, b, c, d, e, f, n, k, m, l, bank, u = [float(x) for x in v]
    pose = {g: (0.0, 0.0, 0.0) for g in GELENKE}
    pose.update(torso=(t, 0, r), head=(h, 0, -r + 4), jaw=(j, 0, 0), uaN=(a, b, 0), faN=(c, 0, 0), uaP=(d, e, 0), faP=(f, 0, 0),
                thN=(n, 8, 0), shN=(k, 0, 0), thP=(m, 10, 0), shP=(l, 0, 0))
    F = {}
    for name in TEILE:
        gel, eltern, seite = TEILE[name]
        lift, spread, turn = pose.get(gel, (0.0, 0.0, 0.0))
        loc = ry(turn) @ rz(spread * seite) @ rx(-lift)
        p = np.array(PIVOT[name], float)
        if eltern is None:
            F[name] = tr(p + [0, -ab, 0]) @ rz(bank) @ loc
        else:
            M = F[eltern] @ tr(p - np.array(PIVOT[eltern], float))
            if name.startswith("thigh"):
                q = Matrix(M[:3, :3].tolist()).to_quaternion().slerp(Quaternion((1, 0, 0, 0)), u)
                R = np.array(q.to_matrix())
                M = tr(M[:3, 3])
                M[:3, :3] = R
            F[name] = M @ loc
    return F, pose


def tiefster(F):
    return min(float(weltpunkte(F, n)[:, 1].min()) for n in ("shin_nx", "shin_px"))


def ab_aus_vektor(v):
    """Wurzelhoehe so, dass Astras eigene Beine den Boden beruehren (seine Formel ohne Flug)."""
    F0, _ = rahmen_astra(list(v[:15]) + [1.0], 0.0)
    return tiefster(F0)


def rahmen_von(z):
    return z["F"]


# ------------------------------------------------------------------------------------------------------------------
# Lauf als Funktion des Tempos (Schrittweite nach Alexander: S/l = 2,3 * Fr^0,3, Beinlaenge l = 1,4 m)
# ------------------------------------------------------------------------------------------------------------------
LBEIN = 1.4
GRAV = 9.81
R2 = va.r2                 # Gangmodell der Runde 2 (nur fuer den Vergleich im Blatt)
STAND_SWEEP = 0.9   # Weg, den die Stuetzbein-Sohle unter der Huefte durchlaeuft, hoechstens (m): laenger = mehr Bodenkontakt
KAPPA = 0.25               # Tangente beim Schwung (Anteil von -v*Dauer)
N_OFF = 0.5
IKG = {"P": np.array([20.0, -30.0]), "N": np.array([20.0, -30.0])}
SAG = 0.15                 # Nachsacken der Huefte beim Aufsetzen (m), voll ab 8 m/s
HOP = 0.11                 # Hub der Huefte im Flug (m), stilisiert (physikalisch ~0,05)


def zyklus_ticks(v):
    """Takt: Runde 3 haelt Astras Takt (30 Ticks bei 6 m/s) und geht bei 10 m/s und mehr auf 34 Ticks: weitere, schwerere Spruenge statt mehr Schritte."""
    return 30.0 + 4.0 * min(1.0, max(0.0, (v - 6.0) / 4.0)) + max(0.0, 6.0 - v) * 3.0


def doppelschritt(v):
    if R2:
        fr = max(v, 0.05) ** 2 / (GRAV * LBEIN)
        return max(0.35, LBEIN * 2.3 * fr ** 0.3)
    return max(0.35, max(v, 0.3) * zyklus_ticks(v) / 60.0)


def beta(v):
    return min(0.55 if R2 else 0.46, max(0.12 if R2 else 0.08, STAND_SWEEP / doppelschritt(v)))


def rate(v):                                   # Zyklen je Sekunde
    if R2:
        return v / doppelschritt(v)
    return 60.0 / zyklus_ticks(v)


def hub(v):
    return min(0.55, 0.12 + 0.03 * v)


# ------------------------------------------------------------------------------------------------------------------
# Spielerweg, Wurzelbahn
# ------------------------------------------------------------------------------------------------------------------
SPIEGEL = -1.0


def cam_xz2(kind, t, tK):
    if kind == "treffer":
        return -0.8 * io((t - (tK - 80)) / 60.0), 1.2 * EASE["aus"](min(1.0, max(0.0, (t - tK) / 20.0)))
    return SPIEGEL * 2.5 * io((t - (tK - 28)) / 24.0), 0.0


def bahn2(v_top, wn, kind, d0):
    ramp = 36
    tK = int(round(wn + ramp / 2.0 + d0 / v_top * 60.0))
    brems = 10 if kind == "treffer" else 54
    ende = tK + (120 if kind == "treffer" else 160)
    n = ende + 1

    def vel(t):
        if t < wn:
            return 0.0
        if t < wn + ramp:
            return v_top * io((t - wn) / float(ramp))
        if t < tK:
            return v_top
        u = (t - tK) / float(brems)
        if u >= 1:
            return 0.0
        return v_top * (1 - u) if kind == "treffer" else v_top * (1 - u) ** 1.6

    cxs, czs = [], []
    for t in range(n):
        cx, cz = cam_xz2(kind, t, tK)
        cxs.append(cx); czs.append(cz)

    def rechne(z0):
        xs, zs, ps, vs, cys = [], [], [], [], []
        x, z, psi, cy = 0.0, z0, 0.0, None
        for t in range(n):
            v = vel(t)
            xs.append(x); zs.append(z); ps.append(psi); vs.append(v)
            tz = math.degrees(math.atan2(-(x - cxs[t]), -(z - czs[t])))
            cy = tz if cy is None else cy + wrap(tz - cy) * 0.10
            cys.append(cy)
            if t >= wn + 10 and z < -0.8 and t < tK + brems:
                d = max(0, t - 10)
                ziel = math.degrees(math.atan2(cxs[d] - x, czs[d] - z))
                psi += max(-0.50, min(0.50, wrap(ziel - psi) * 0.25))          # hoechstens 0,5 Grad/Tick = 30 Grad/s
                psi = max(-28.0, min(28.0, psi))
            x += v / 60.0 * math.sin(math.radians(psi))
            z += v / 60.0 * math.cos(math.radians(psi))
        return dict(x=xs, z=zs, psi=ps, v=vs, cx=cxs, cz=czs, cy=cys)

    z0 = -(3.0 + d0)
    for _ in range(6):
        b = rechne(z0)
        z0 += CONTACT_Z - b["z"][tK]
    b = rechne(z0)
    b.update(tK=tK, ende=ende, wn=wn, kind=kind, ramp=ramp)
    return b


# ------------------------------------------------------------------------------------------------------------------
# Fussplan: Phase aus dem Tempo, Standphasen im Weltraum fest, Schwung im Wurzelrahmen (Hermite + Hubbogen)
# ------------------------------------------------------------------------------------------------------------------
def phasen(b):
    n = len(b["x"])
    phi, trav, started, s = [0.0] * n, 0.0, False, 0.0
    t_stop = n - 1
    for t in range(b["tK"], n):
        if b["v"][t] < 0.4:
            t_stop = t
            break
    for t in range(n):
        if t > 0:
            trav += b["v"][t] / 60.0
        if not started and trav >= 0.25:
            started = True
        if t > 0:
            s = phi[t - 1]
            if started and t <= t_stop:
                s += rate(b["v"][t]) / 60.0
                # Anlauf: die Fuesse muessen nach Wegstrecke loskommen (hinten stehender Fuss nicht weiter als ~0,6 m zurueck)
                s = max(s, 0.5 * min(1.0, max(0.0, (trav - 0.2) / 0.7)))
        phi[t] = s
    return phi, t_stop


def kreuzt(phi, ziel, ab, bis):
    for t in range(max(1, int(ab)), bis + 1):
        if phi[t] >= ziel:
            d = phi[t] - phi[t - 1]
            return t - 1 + ((ziel - phi[t - 1]) / d if d > 1e-9 else 1.0)
    return None


FIN = {"P": -0.18, "N": 0.24}
LAT = {"P": 0.44, "N": -0.44}
ZSTART = {"P": -0.35, "N": 0.45}


def fussplan(b, phi, t_stop):
    n = len(b["x"])
    plan = {}
    letztes_ende = 0.0
    for bein in ("P", "N"):
        off = 0.0 if bein == "P" else N_OFF
        segs = []
        P = welt_von_lokal(wurzel(b, 0), LAT[bein], ZSTART[bein])
        t0s = -1e9
        k = 0
        offen = None
        while True:
            tl = kreuzt(phi, k + off + 1e-9, 1, t_stop)
            if tl is None:
                break
            segs.append(dict(k="s", t0=t0s, t1=tl, P=P))
            tt = None
            for t in range(int(tl) + 4, n):
                if t > t_stop + 1:
                    break
                if phi[t] >= k + off + 1 - beta(b["v"][t]):
                    tt = t
                    break
            if tt is None:
                offen = dict(k="w", t0=tl, h=hub(b["v"][int(tl)]))
                break
            vt = b["v"][tt]
            zt = 0.5 * beta(vt) * doppelschritt(vt)
            Pn = welt_von_lokal(wurzel(b, tt), LAT[bein], zt)
            segs.append(dict(k="w", t0=tl, t1=float(tt), zb=zt, h=hub(b["v"][int(tl)]), v0=b["v"][int(tl)], v1=vt))
            P, t0s = Pn, float(tt)
            k += 1
        plan[bein] = dict(segs=segs, P=P, t0s=t0s, offen=offen)
    # Schlussschritte: nach dem Stopp setzen die Beine nach, bis der Stand zum Koerper passt
    frei = t_stop + 2.0
    reihe = sorted(plan, key=lambda bn: (plan[bn]["offen"] is None,
                                         -abs(lokal_von_welt(wurzel(b, t_stop), plan[bn]["P"])[1] - FIN[bn])))
    for bn in reihe:
        d = plan[bn]
        r_end = wurzel(b, n - 1)
        if d["offen"] is not None:
            t0 = d["offen"]["t0"]
            t1 = max(t0 + 10, t_stop + 6.0, frei)
            hh = 0.22
        else:
            fehl = abs(lokal_von_welt(wurzel(b, t_stop), d["P"])[1] - FIN[bn])
            if fehl <= 0.12:
                d["segs"].append(dict(k="s", t0=d["t0s"], t1=1e9, P=d["P"]))
                continue
            t0 = frei
            d["segs"].append(dict(k="s", t0=d["t0s"], t1=t0, P=d["P"]))
            t1 = t0 + 14.0
            hh = 0.2
        d["segs"].append(dict(k="w", t0=t0, t1=t1, zb=FIN[bn], h=hh, v0=0.0, v1=0.0))
        Pn = welt_von_lokal(wurzel(b, t1), LAT[bn], FIN[bn])
        d["segs"].append(dict(k="s", t0=t1, t1=1e9, P=Pn))
        frei = t1 + 2.0
    return {bn: plan[bn]["segs"] for bn in plan}


def hermite(a, bz, ma, mb, u):
    h00, h10, h01, h11 = 2 * u ** 3 - 3 * u ** 2 + 1, u ** 3 - 2 * u ** 2 + u, -2 * u ** 3 + 3 * u ** 2, u ** 3 - u ** 2
    return h00 * a + h10 * ma + h01 * bz + h11 * mb


def fuss_ziel(b, segs, t):
    """(z, y) des Fussziels im Wurzelrahmen zum Tick t (y = Hoehe der Sohlenunterseite)."""
    for i, s in enumerate(segs):
        if s["t0"] <= t <= s["t1"]:
            if s["k"] == "s":
                return lokal_von_welt(wurzel(b, t), s["P"])[1], 0.0, True
            prev = segs[i - 1]
            a = lokal_von_welt(wurzel(b, s["t0"]), prev["P"])[1]
            dur = (s["t1"] - s["t0"]) / 60.0
            u = (t - s["t0"]) / (s["t1"] - s["t0"])
            z = hermite(a, s["zb"], -KAPPA * s["v0"] * dur, -KAPPA * s["v1"] * dur, u)
            return z, s["h"] * math.sin(math.pi * u ** 0.65) ** 1.3, False
    return 0.0, 0.0, True


# ------------------------------------------------------------------------------------------------------------------
# Bein-IK in Astras Rahmen (Oberschenkel in Laufrichtung ausgerichtet): nur Huefte und Knie, in der Laengsebene
# ------------------------------------------------------------------------------------------------------------------
def torso_rahmen(v, ab):
    t, r, bank = float(v[0]), float(v[1]), float(v[14])
    return tr(np.array(PIVOT["torso"], float) + [0, -ab, 0]) @ rz(bank) @ ry(r) @ rx(-t)


def bein_auswerten(Ft, bein, th, sh):
    thn, shn = ("thigh_nx", "shin_nx") if bein == "N" else ("thigh_px", "shin_px")
    seite, spread = (-1, 8.0) if bein == "N" else (1, 10.0)
    M = Ft @ tr(np.array(PIVOT[thn], float) - np.array(PIVOT["torso"], float))
    Fth = tr(M[:3, 3]) @ rz(spread * seite) @ rx(-th)
    Fsh = Fth @ tr(np.array(PIVOT[shn], float) - np.array(PIVOT[thn], float)) @ rx(-sh)
    sole = (Fsh @ np.append(SOLE[bein], 1.0))[:3]
    pts = LOKAL[shn] @ Fsh[:3, :3].T + Fsh[:3, 3]
    return sole, float(pts[:, 1].min())


def bein_ik(Ft, bein, zz, yy):
    def f(x):
        s, tief = bein_auswerten(Ft, bein, x[0], x[1])
        return np.array([s[2] - zz, tief - yy])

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

    best = loese(IKG[bein])
    for st in ((30.0, -60.0), (60.0, -110.0), (-20.0, -30.0), (10.0, -5.0), (80.0, -140.0), (-50.0, -80.0)):
        if best[1] < 5e-3:
            break
        c = loese(st)
        if c[1] < best[1]:
            best = c
    IKG[bein] = best[0].copy()
    return best


# ------------------------------------------------------------------------------------------------------------------
# Haltungen: Ankuendigung A / B (Astra-Vektor mit angehaengter Wurzelhoehe ab), Lauf, Auslauf
# ------------------------------------------------------------------------------------------------------------------
def v17(vec, ab=None):
    v = list(map(float, vec))
    v[15] = 1.0
    return np.array(v + [ab_aus_vektor(v) if ab is None else ab], float)


AB_LOAD = ab_aus_vektor(LOAD)
AB_MID = ab_aus_vektor(list(a_run(2.5, 0)))
START = v17(READY, 0.42)                                     # Schlusspose des Bruellens (meine Fassung)
LOADV = v17(LOAD)

SIGHTV = v17(SIGHT)
EASING = {"io": lambda u: u * u * (3 - 2 * u), "aus": lambda u: 1 - (1 - u) ** 3, "ein": lambda u: u ** 2.2, "lin": lambda u: u}


def hv(p, ab=None):
    """Haltung des Bruell-Skripts (Gelenk -> (Heben, Spreizen, Drehen)) als Astra-Vektor; Beine macht spaeter der IK."""
    g = lambda k: p.get(k, (0, 0, 0))
    v = [g("torso")[0], g("torso")[2], g("head")[0], g("jaw")[0], g("uaN")[0], g("uaN")[1], g("faN")[0], g("uaP")[0], g("uaP")[1],
         g("faP")[0], g("thN")[0], g("shN")[0], g("thP")[0], g("shP")[0], 0.0, 1.0]
    return np.array(v + [ab_aus_vektor(v) if ab is None else ab], float)


# Bruell-Haltungen (gorm_bruellen.py, Variante B, angenommen) und die Ruhehaltung davor
P_REST = dict(torso=(-8, 0, 0), head=(-6, 0, 0), jaw=(-22, 0, 0), uaP=(8, 18, 0), uaN=(8, 18, 0), faP=(24, 0, 0), faN=(24, 0, 0))
P_DUCK = dict(torso=(-32, 0, 10), head=(-8, 0, -8), jaw=(-4, 0, 0), uaP=(-10, 16, 0), uaN=(-30, 16, 0), faP=(95, 0, 0), faN=(36, 0, 0),
              thP=(55, 14, 0), thN=(55, 14, 0), shP=(-75, 0, 0), shN=(-75, 0, 0))
P_AUF = dict(torso=(28, 0, 0), head=(50, 0, 0), jaw=(-54, 0, 0), uaP=(10, 132, 0), uaN=(10, 132, 0), thP=(0, 14, 0), thN=(0, 14, 0))
P_HALT = dict(torso=(22, 0, 0), head=(42, 0, 0), jaw=(-48, 0, 0), uaP=(14, 124, 0), uaN=(14, 124, 0), thP=(0, 14, 0), thN=(0, 14, 0))
V_REST, V_DUCK, V_AUF, V_HALT = hv(P_REST), hv(P_DUCK), hv(P_AUF), hv(P_HALT)


def mix(a, b, k):
    return a * (1 - k) + b * k


def keys_erst(wn_laden):
    """Erster Ansturm: Bruellen (1,5 s, Ducken 30, Aufrichten 15, Setzen 10, Halten 35) und Laden (Warnung des Codes, 0,8 s)."""
    f = wn_laden / 48.0
    k = [(0, V_REST, "io"), (30, V_DUCK, "io"), (45, V_AUF, "aus"), (55, V_HALT, "io"), (90, V_HALT, "lin")]
    t = 90
    for dt, v, e in ((22, START, "aus"), (14, SIGHTV, "io"), (10, LOADV, "io"), (2, LOADV, "lin")):
        t += dt * f
        k.append((t, v, e))
    return k, 90.0, 90.0 + 22 * f      # Beben von ... bis (Tick), nur Halten


def keys_kurz(dauer):
    """Spaetere Ansturm: Kurzfassung desselben Bruellens, ganze Dauer = Warnung des Codes (ersetzt die 0,8 s)."""
    f = dauer / 90.0
    d_k, a_k = mix(V_REST, V_DUCK, 0.8), mix(V_REST, V_AUF, 0.9)
    h_k = mix(V_REST, V_HALT, 0.9)
    t, k = 0.0, [(0.0, V_REST, "io")]
    for dt, v, e in ((25, d_k, "io"), (10, a_k, "aus"), (25, h_k, "lin"), (16, START, "aus"), (14, LOADV, "io")):
        t += dt * f
        k.append((t, v, e))
    return k, (25 + 10) * f, (25 + 10 + 25) * f


def warn_vec(t, wn, modus, kurz):
    """Haltung zum Tick t vor dem Anlauf: wn = Ticks bis zum Start des Anlaufs."""
    keys, b0, b1 = keys_erst(wn - 90.0) if modus == "erst" else keys_kurz(float(wn))
    out = keys[-1][1].copy()
    for (a, u, _), (b2, w, e) in zip(keys, keys[1:]):
        if t <= b2:
            k = EASING[e](min(1.0, max(0.0, (t - a) / (b2 - a))))
            out = u * (1 - k) + w * k
            break
    if b0 <= t < b1:                                   # Beben im Halten: Koerper und Arme zittern, Kiefer klappert, klingt ab
        uu = (t - b0) / (b1 - b0)
        env = 1.0 - 0.6 * uu
        s = math.sin(2 * math.pi * (t - b0) / 5.0)
        s2 = math.sin(2 * math.pi * (t - b0) / 4.0 + 1.0)
        out = out.copy()
        out[0] += 1.6 * 1.6 * env * s
        out[2] += 1.2 * 1.6 * env * s2
        out[3] += -3.5 * 1.6 * env * (0.5 + 0.5 * s2)
        out[4] += 2.5 * 1.6 * env * s
        out[7] += 2.5 * 1.6 * env * s2
        out[5] += 3 * env * s
        out[8] += 3 * env * s2
    return out


class Lauf:
    """Alle Zustaende eines Sturmangriffs (ein Zustand je Tick): Vektor, Rahmen, Wurzel, Beine per IK."""

    def __init__(self, v_top, wn, art, kind, d0=24.0):
        global IKG
        IKG = {"P": np.array([30.0, -60.0]), "N": np.array([30.0, -60.0])}
        if art == "erst":
            wn = 90 + wn                                # Bruellen 1,5 s + Laden (wn Ticks)
        self.cfg = dict(v=v_top, wn=wn, art=art, kind=kind, d0=d0, kurz=va.kurz)
        self.b = bahn2(v_top, wn, kind, d0)
        b = self.b
        self.phi, self.t_stop = phasen(b)
        self.plan = fussplan(b, self.phi, self.t_stop)
        n = len(b["x"])
        self.n = n
        self.dynamik()
        # Neigung aus der Lenkrate
        rate_ = [0.0] * n
        for t in range(1, n - 1):
            rate_[t] = (b["psi"][t + 1] - b["psi"][t - 1]) / 2.0
        gl = [sum(rate_[max(0, t - 6):t + 7]) / len(rate_[max(0, t - 6):t + 7]) for t in range(n)]
        self.bank = [max(-1.0, min(1.0, -g / 0.45)) * 13.0 for g in gl]
        self.z = []
        self.zug = {}
        for t in range(n):
            self.z.append(self.zustand(t))

    def dynamik(self):
        """Wurzelhoehe aus den Fussfolgen: im Stand Nachsacken (schnell hinunter, langsam hoch), im Flug Bogen mit langem Scheitel."""
        b, n = self.b, self.n
        self.sag, self.hop, self.sagw, self.hopw, self.rise = [0.0] * n, [0.0] * n, [0.0] * n, [0.0] * n, [0.0] * n
        # Landungen: (Aufsetzen, Abheben) je Fuss, ohne den Anfangsstand und den Endstand
        land = []
        for bn in ("P", "N"):
            for s in self.plan[bn]:
                if s["k"] == "s" and s["t0"] > -1e8 and s["t1"] < 1e8:
                    land.append((s["t0"], s["t1"]))
        land.sort()
        if R2:                                           # Runde 2: nur Hub, wenn beide Fuesse in der Luft sind
            steht = [[fuss_ziel(b, self.plan[bn], t)[2] for bn in ("P", "N")] for t in range(n)]
            t = 0
            while t < n:
                if not any(steht[t]) and b["v"][t] > 2.0:
                    a = t
                    while t < n and not any(steht[t]):
                        t += 1
                    dauer = t - a
                    amp = min(0.10, 2.2 * GRAV * (dauer / 60.0) ** 2 / 8.0)
                    for k in range(a, t):
                        self.rise[k] = amp * math.sin(math.pi * (k - a + 0.5) / dauer) ** 1.4
                else:
                    t += 1
            return
        for i, (td, lo) in enumerate(land):
            v = b["v"][min(n - 1, int(td))]
            if v < 2.0:
                continue
            gew = min(1.0, v / 8.0)
            for t in range(int(math.ceil(td)), min(n, int(td) + 14)):
                u = (t - td) / 13.0                      # schnell hinunter (Aufsetzen), langsam wieder hoch: Nachsacken
                w = math.sin(math.pi * min(1.0, max(0.0, u)) ** 0.6)
                self.sagw[t] = max(self.sagw[t], w * gew)
            nxt = land[i + 1][0] if i + 1 < len(land) else None
            if nxt is not None and nxt > lo + 1:
                dur = nxt - lo
                hh = min(1.0, dur / 10.0) * gew
                for t in range(int(math.ceil(lo)), min(n, int(nxt))):
                    w = ((t - lo) / dur) ** 0.5              # Scheitel frueh im Flug: zum Aufsetzen ist der Rumpf schon wieder unten
                    self.hopw[t] = max(self.hopw[t], hh * (max(0.0, 1.0 - (2 * w - 1) ** 2)) ** 0.85)
        for t in range(n):
            self.sag[t] = SAG * self.sagw[t]
            self.hop[t] = HOP * self.hopw[t]

    def run_vec(self, t, w=1.0):
        """Laufhaltung zum Tick t (w = Anteil der Anlauframpe): Astras run() mit Phase aus dem Fussplan plus Wurzel- und Rumpfdynamik."""
        b = self.b
        psi_arm = self.phi[t] - (0.5 - beta(max(b["v"][t], 1.0)))
        vr = np.array(list(a_run(10.0 * psi_arm, self.bank[t])) + [AB_MID])
        if R2:
            vr[16] = AB_MID - self.rise[t]
            return vr
        sg, hp = self.sagw[t] * w, self.hopw[t] * w
        vr[16] = AB_MID + SAG * sg - HOP * hp
        vr[0] += -4.0 * sg + 2.0 * hp            # Rumpf kippt beim Aufsetzen nach vorn, richtet sich im Flug auf
        vr[2] += 6.0 * sg                        # Kopf sackt nach (laeuft dem Rumpf nach)
        vr[4] += -6.0 * sg + 3.0 * hp            # Arme fallen beim Aufsetzen, fliegen im Flug mit
        vr[7] += -6.0 * sg + 3.0 * hp
        return vr

    def vec(self, t):
        b, wn, tK = self.b, self.cfg["wn"], self.b["tK"]
        if t < wn:
            return warn_vec(t, wn, self.cfg["art"], self.cfg["kurz"]), ("1 Bruellen" if (self.cfg["art"] == "erst" and t < 90) else "1 Laden" if self.cfg["art"] == "erst" else "1 Kurzbruellen")
        if t <= tK:
            w = io((t - wn) / float(b["ramp"]))
            vr = self.run_vec(t, w)
            vl = LOADV.copy()
            vl[14] = 0.0
            out = vl * (1 - w) + vr * w
            return out, ("2 Anlauf" if t < wn + b["ramp"] else "3 Lauf")
        run_c = self.vec_lauf_kontakt()
        s = t - tK
        if self.cfg["kind"] == "treffer":
            keys = [(0, run_c), (9, v17(IMPACT)), (18, v17(IMPACT)), (33, v17(TIRED)), (57, v17(TIRED)), (90, v17(REST))]
            name = "4a Treffer" if s < 33 else "Erholung nach Treffer"
        else:
            keys = [(0, run_c), (15, v17(BRAKE)), (30, v17(SKID)), (45, v17(TIRED)), (84, v17(TIRED)), (120, v17(REST))]
            name = "4b Ins Leere" if s < 45 else "Erholung nach Fehlschlag"
        return a_blend(s, [(a, list(x)) for a, x in keys]), name

    def vec_lauf_kontakt(self):
        if not hasattr(self, "_rc"):
            self._rc = self.run_vec(self.b["tK"], 1.0)
        return self._rc

    def zustand(self, t):
        b = self.b
        vv, name = self.vec(t)
        ab = float(vv[16])
        v16 = np.array(vv[:16], float)
        v16[15] = 1.0
        Ft = torso_rahmen(v16, ab)
        res = 0.0
        for bein, (i_th, i_sh) in (("N", (10, 11)), ("P", (12, 13))):
            zz, yy, steht = fuss_ziel(b, self.plan[bein], t)
            if not steht and not R2 and t < b["tK"] + 1:
                yy += 0.8 * HOP * self.hopw[t]          # die Beine heben sich mit dem Rumpf (Flug), sonst reicht die Schrittlaenge nicht
            x, r = bein_ik(Ft, bein, zz, yy)
            v16[i_th], v16[i_sh] = x[0], x[1]
            res = max(res, r)
        F, pose = rahmen_astra(v16, ab)
        if t < self.cfg["wn"]:
            # Sicherung gegen Durchstiche im Boden beim Wechsel aus der Bruell-Schlusspose: Arme werden bei Bedarf angehoben
            for _ in range(14):
                tief = {"N": min(float(weltpunkte(F, n)[:, 1].min()) for n in ("forearm_nx", "upper_arm_nx", "hook", "wrap_nx") if n in F),
                        "P": min(float(weltpunkte(F, n)[:, 1].min()) for n in ("forearm_px", "upper_arm_px", "club") if n in F)}
                if min(tief.values()) >= -0.005:
                    break
                for k, i in (("N", 4), ("P", 7)):
                    if tief[k] < -0.005:
                        v16[i] += 4.0
                F, pose = rahmen_astra(v16, ab)
        v = b["v"][t]
        return dict(F=F, pose=pose, ab=ab, t=t, v=v, g=min(1.0, v / 8.0), ikfehler=res, name=name, root=wurzel(b, t), vec=v16)


# ------------------------------------------------------------------------------------------------------------------
# Messung (gleiches Verfahren wie im Vergleich)
# ------------------------------------------------------------------------------------------------------------------
def wmat(r):
    return tr([r[0], 0, r[1]]) @ ry(r[2])


def sohle_bahn(z):
    F = z["F"]
    W = wmat(z["root"])
    out = {}
    for bn, n in (("P", "shin_px"), ("N", "shin_nx")):
        pw = (W @ F[n] @ np.append(SOLE[bn], 1.0))[:3]
        tief = float((LOKAL[n] @ (W @ F[n])[:3, :3].T + (W @ F[n])[:3, 3])[:, 1].min())
        out[bn] = (pw, tief)
    return out


def rutschen(folge):
    erg = []
    for bn in ("P", "N"):
        run = []
        for t, d in folge + [(None, None)]:
            if d is not None and d[bn][1] <= 0.02:
                run.append((t, d[bn][0]))
                continue
            if len(run) >= 4:
                a, b2 = run[0][1], run[-1][1]
                weg = sum(math.hypot(run[i + 1][1][0] - run[i][1][0], run[i + 1][1][2] - run[i][1][2]) for i in range(len(run) - 1))
                erg.append(dict(bein=bn, von=run[0][0], bis=run[-1][0], versatz=math.hypot(b2[0] - a[0], b2[2] - a[2]), weg=weg))
            run = []
    return erg


KANAL = [("torso", 0), ("torso", 1), ("torso", 2), ("head", 0), ("head", 2), ("jaw", 0), ("uaN", 0), ("uaN", 1), ("uaP", 0), ("uaP", 1),
         ("faN", 0), ("faP", 0)]


def abstand_pose(pa, pb):
    return max(abs(pa[g][i] - pb[g][i]) for g, i in KANAL)


def messe(L):
    b, ende, tK = L.b, L.n - 1, L.b["tK"]
    zs = L.z
    zeilen = [messen(zs[t]) for t in range(0, L.n, 2)]
    folge = [(t, sohle_bahn(zs[t])) for t in range(L.n)]
    roots = [z["root"] for z in zs]
    v = b["v"]
    start = next(t for t in range(ende + 1) if v[t] > 0.05)
    steht = next(t for t in range(tK, ende + 1) if all(v[u] < 0.05 for u in range(t, ende + 1)))
    rest = zs[-1]["pose"]
    bereit = next(t for t in range(tK, ende + 1) if all(abstand_pose(zs[u]["pose"], rest) <= 10.0 for u in range(t, ende + 1)))
    psi = b["psi"]
    rate_ = max(abs(psi[t + 1] - psi[t]) * 60.0 for t in range(ende))
    rut = rutschen(folge)
    ik_max = max(z["ikfehler"] for z in zs)
    ik_gut = sum(1 for z in zs if z["ikfehler"] > 0.01)
    # Schrittgroessen im Beharrungslauf
    ber = [t for t in range(ende + 1) if v[t] >= 0.98 * L.cfg["v"] and t <= tK]
    toucht = {}
    for bn in ("P", "N"):
        toucht[bn] = [s["t0"] for s in L.plan[bn] if s["k"] == "s" and s["t0"] > -1e8 and ber and ber[0] <= s["t0"] <= tK]
    diffs = [b2 - a for bn in toucht for a, b2 in zip(toucht[bn], toucht[bn][1:])]
    zyk = sum(diffs) / len(diffs) if diffs else float("nan")
    stand = [s["t1"] - s["t0"] for bn in ("P", "N") for s in L.plan[bn] if s["k"] == "s" and s["t0"] > -1e8 and s["t1"] < 1e8
             and ber and ber[0] <= s["t0"] <= tK]
    flug = [i for i in range(len(ber)) if False]
    zeit_flug = sum(1 for t in ber if not any(fuss_ziel(b, L.plan[bn], t)[2] for bn in ("P", "N"))) / max(1, len(ber))
    hh = max(x["hoehe_max"] for x in zeilen if x["t"] <= tK)
    abl = [zs[t]["ab"] for t in ber[len(ber) // 4:]] if ber else [0.0]
    return dict(wurzel_hub=round(max(abl) - min(abl), 3), wurzel_min=round(min(abl), 3), wurzel_max=round(max(abl), 3),
                cfg=L.cfg, ende=ende, start=start, kontakt=tK, v_max=round(max(v), 2), steht_s=round((steht - tK) / 60.0, 2),
                bereit_s=round((bereit - tK) / 60.0, 2), angreifbar_s=round((bereit - steht) / 60.0, 2),
                psi_max=round(max(abs(x) for x in psi), 1), psi_rate=round(rate_, 1),
                hoehe_max=max(x["hoehe_max"] for x in zeilen), hoehe_lauf=hh,
                breite_max=max(x["breite_max"] for x in zeilen),
                boden_min=min(x["boden_min"] for x in zeilen), keule_boden=min(x["keule_boden"] for x in zeilen),
                eindringen=max(x["eindringen"] for x in zeilen),
                eindringen_wo=max(zeilen, key=lambda x: x["eindringen"])["eindringen_wo"],
                bildrand_ab=max(x["bildrand_ab"] for x in zeilen),
                rutsch_max=round(max([r["versatz"] for r in rut] or [0.0]), 3),
                rutsch_mittel=round(sum(r["versatz"] for r in rut) / max(1, len(rut)), 3),
                rutsch_weg_max=round(max([r["weg"] for r in rut] or [0.0]), 3), kontakte=len(rut),
                rutsch_anteil=round(sum(r["versatz"] for r in rut) / max(1e-6, sum(r["bis"] - r["von"] for r in rut) / 60.0), 2),
                ik_fehler=round(ik_max, 4), ik_ticks_ueber_1cm=ik_gut,
                zyklus_ticks=round(zyk, 1), doppelschritt_m=round(L.cfg["v"] * zyk / 60.0, 2) if zyk == zyk else None,
                kontakt_ticks=round(sum(stand) / len(stand), 1) if stand else None, flugteil=round(zeit_flug, 2),
                rutsch_liste=[dict(bein=r["bein"], von=r["von"], bis=r["bis"], versatz=round(r["versatz"], 3)) for r in rut if r["versatz"] > 0.15])


# ------------------------------------------------------------------------------------------------------------------
# Teile
# ------------------------------------------------------------------------------------------------------------------
def konfigs():
    erg = []
    for kind in ("treffer", "leer"):
        erg.append((16.0, 48, "erst", kind))
        erg.append((16.0, 72, "kurz", kind))
        erg.append((16.0, 90, "kurz", kind))
    erg += [(10.0, 48, "erst", "treffer"), (10.0, 90, "kurz", "leer"), (6.0, 48, "erst", "treffer"), (12.0, 48, "erst", "treffer")]
    return erg


def teil_probe():
    L = Lauf(va.v, va.wn, va.ank, va.sz, va.d0)
    m = messe(L)
    print("PROBE", json.dumps(m), flush=True)
    schlimm = sorted(range(L.n), key=lambda t: -L.z[t]["ikfehler"])[:8]
    print("IKSCHLIMM", [(t, round(L.z[t]["ikfehler"], 3), L.z[t]["name"]) for t in schlimm], flush=True)
    print("TK", L.b["tK"], "T_STOP", L.t_stop, "ENDE", L.n - 1, flush=True)


def teil_mess():
    erg = []
    for (v, wn, art, kind) in konfigs():
        L = Lauf(v, wn, art, kind, va.d0)
        m = messe(L)
        erg.append(m)
        print("MESS", v, wn, art, kind, json.dumps({k: m[k] for k in ("rutsch_max", "rutsch_mittel", "ik_fehler", "hoehe_lauf", "eindringen")}), flush=True)
    json.dump(erg, open(os.path.join(va.aus, "mess_r3.json"), "w", encoding="utf-8"), indent=1)


def still(z, name, D, yaw=0.0, ansichten=("n6", "f12", "seite")):
    for an in ansichten:
        if an in ("n6", "f12"):
            Dd = float(an[1:])
            stelle(z, welt_matrix(0, -Dd, yaw))
            marker.hide_render = True
            kamera_spieler(0, 0, 0)
            render(os.path.join(va.aus, "s_%s_%s.png" % (name, an)), hintergrund_welt(0, 0, 0), Dd)
        else:
            stelle(z, welt_matrix(0, 0, yaw))
            kamera_seite(0)
            marker.hide_render = True
            render(os.path.join(va.aus, "s_%s_%s.png" % (name, an)), hintergrund_seite(0))


def astra_z(T, miss=False):
    """Astras Runde 1 (Vorher), wie im Vergleich: Wurzelhoehe aus seiner Formel."""
    f = T / 3.0
    v = AS["motion"](f, miss)
    F0, _ = rahmen_astra(v, 0.0)
    fl = 0.09 * max(0.0, -math.cos(2 * math.pi * f / 5)) if 20 <= f <= 50 else 0.0
    dz = fl - tiefster(F0)
    F, pose = rahmen_astra(v, -dz)
    return dict(F=F, pose=pose, ab=-dz, t=T, v=0.0, g=0.0 if f < 18 else 1.0, ikfehler=0.0, name="Astra R1", root=(0, 0, 0))


def teil_stills():
    meta = {}
    tag = "R2" if R2 else "R3"
    pts6 = [0, 0.2, 0.4, 0.55, 0.75, 1.0]
    L = Lauf(16.0, 48, "erst", "treffer", va.d0)
    tK = L.b["tK"]
    # Lauf: ein voller Zyklus im Beharrungslauf, 6 gleiche Abstaende, Seite und Spielersicht
    zyk = int(round(zyklus_ticks(16.0))) if not R2 else int(round(60.0 / rate(16.0)))
    t0 = tK - 3 * zyk
    for i in range(6):
        t = t0 + int(round(i * zyk / 6.0))
        z = L.z[t]
        still(z, "%s_lauf%d" % (tag, i), 12, yaw=L.b["psi"][t])
        meta["%s_lauf%d" % (tag, i)] = dict(tick=t, mess=messen(z))
    if R2:
        json.dump(meta, open(os.path.join(va.aus, "stills_r2.json"), "w", encoding="utf-8"), indent=1)
        return
    # Aufsetzen: sechs Ticks um eine Landung (3 Ticks vor bis 13 danach)
    land = [s["t0"] for bn in ("P", "N") for s in L.plan[bn] if s["k"] == "s" and s["t0"] > -1e8 and tK - 90 < s["t0"] < tK - 20]
    td = int(round(sorted(land)[0]))
    for i, dt in enumerate((-8, -2, 2, 6, 10, 16)):
        z = L.z[td + dt]
        still(z, "R3_land%d" % i, 12, yaw=L.b["psi"][td + dt])
        meta["R3_land%d" % i] = dict(tick=td + dt, mess=messen(z))
    # Bruellen (erster Ansturm)
    for i, fr in enumerate(pts6):
        t = int(round(fr * (L.cfg["wn"] - 1)))
        still(L.z[t], "R3_bruell%d" % i, 12)
        meta["R3_bruell%d" % i] = dict(tick=t, mess=messen(L.z[t]))
    for dauer in (72, 90):
        K = Lauf(16.0, dauer, "kurz", "treffer", va.d0)
        for i, fr in enumerate(pts6):
            t = int(round(fr * (dauer - 1)))
            still(K.z[t], "K%d_%d" % (dauer, i), 12)
            meta["K%d_%d" % (dauer, i)] = dict(tick=t, mess=messen(K.z[t]))
    # Astra Runde 1: Lauf ueber einen Doppelschritt (30 Ticks) mitten im Lauf
    for i in range(6):
        T = 75 + int(round(i * 30 / 6.0))
        z = astra_z(T)
        still(z, "R1_lauf%d" % i, 12)
        meta["R1_lauf%d" % i] = dict(tick=T, mess=messen(z))
    for i in range(6):
        T = 111 + int(round(i * 2))
        z = astra_z(T)
        still(z, "R1_land%d" % i, 12)
        meta["R1_land%d" % i] = dict(tick=T, mess=messen(z))
    json.dump(meta, open(os.path.join(va.aus, "stills_r3.json"), "w", encoding="utf-8"), indent=1)


def teil_gif():
    marker.hide_render = True
    L = Lauf(va.v, va.wn, va.ank, va.sz, va.d0)
    b = L.b
    out = os.path.join(va.aus, "gif_%s" % os.path.basename(va.aus.rstrip("/\\")))
    out = va.aus
    info = []
    for t in range(0, L.n, 2):
        z = L.z[t]
        x, zz, psi = z["root"]
        stelle(z, welt_matrix(x, zz, psi))
        D = math.hypot(x - b["cx"][t], zz - b["cz"][t])
        if va.seite:
            kamera_seite(zz)
            marker.hide_render = True
            render(os.path.join(out, "f%04d.png" % t), hintergrund_seite(zz))
        else:
            kamera_spieler(b["cx"][t], b["cz"][t], b["cy"][t])
            render(os.path.join(out, "f%04d.png" % t), hintergrund_welt(b["cx"][t], b["cz"][t], b["cy"][t]), D)
        info.append(dict(t=t, name=z["name"], abstand=round(D, 2)))
    json.dump(info, open(os.path.join(out, "frames.json"), "w", encoding="utf-8"), indent=1)
    print("GIF", len(info), "Bilder", flush=True)


def teil_gifastra():
    """Astras Runde 1 in der Seitenansicht (Lauf 6 m/s, wie in seinem Probestueck), fuer das GIF Seite an Seite."""
    marker.hide_render = True
    info = []
    for T in range(36, 200, 2):
        z = astra_z(T)
        zz = 6.0 * (min(150, max(60, T)) - 60) / 60.0
        z["root"] = (0.0, zz, 0.0)
        stelle(z, welt_matrix(0.0, zz, 0.0))
        kamera_seite(zz)
        marker.hide_render = True
        render(os.path.join(va.aus, "f%04d.png" % T), hintergrund_seite(zz))
        info.append(dict(t=T, name="Astra R1", abstand=0.0))
    json.dump(info, open(os.path.join(va.aus, "frames.json"), "w", encoding="utf-8"), indent=1)
    print("GIF", len(info), "Bilder", flush=True)


{"probe": teil_probe, "mess": teil_mess, "stills": teil_stills, "gif": teil_gif, "gifastra": teil_gifastra}[va.teil]()
