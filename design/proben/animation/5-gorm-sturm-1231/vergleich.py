"""Vergleich Designer gegen Astra: Gorms Sturmangriff (#1231), gleicher Renderer, gleiche Kamera, gleiches Licht.

Blender im Hintergrund (nichts Sichtbares, nichts Hoerbares):
  blender -b --python vergleich.py -- --teil mess|stills|gif [--aus zwischen/vergleich] [--samples 12]

Astras Haltungen und Zeiten werden UNVERAENDERT aus seiner sturm.py uebernommen (nur die Definitionen ready..skid, ease,
blend, run, motion, per ast herausgeloest; Zeit in Bildern zu 1/20 s, hier mit Tick/3 ausgewertet). Sein Rig-Aufbau
(place) wird auf mein Rig (gorm_sturm.py, Spiegel von Rig.cs) uebertragen. Alle Deutungen stehen in README-Vergleich.md.
"""
import argparse, ast, json, math, os, sys

HIER = os.path.dirname(os.path.abspath(__file__))
_i = sys.argv.index("--")
ap = argparse.ArgumentParser()
ap.add_argument("--teil", default="mess")
ap.add_argument("--aus", default=os.path.join(HIER, "zwischen", "vergleich"))
ap.add_argument("--samples", type=int, default=12)
ap.add_argument("--astra", default=r"D:\Game\.claude\worktrees\codex-sturm\design\proben\animation\5-gorm-sturm-astra-982\sturm.py")
va = ap.parse_args(sys.argv[_i + 1:])
os.makedirs(va.aus, exist_ok=True)
sys.argv = sys.argv[:_i + 1] + ["--modus", "keiner", "--aus", va.aus, "--samples", str(va.samples)]
_pfad = os.path.join(HIER, "gorm_sturm.py")
exec(compile(open(_pfad, encoding="utf-8").read(), _pfad, "exec"), globals())
from mathutils import Quaternion

# ------------------------------------------------------------------------------------------------------------------
# Gleiches Spielerverhalten fuer beide: mein Ausweichen, aber nach links (wie in Astras Blatt); Treffer wie gehabt
# ------------------------------------------------------------------------------------------------------------------
SPIEGEL = -1.0


def cam_xz(sz, t):                                   # ueberschreibt die Funktion aus gorm_sturm.py (Aufrufe laufen ueber den Namen)
    p = SZN[sz]
    if sz == "treffer":
        cx = -0.8 * io((t - 100) / 60.0)
        cz = 1.2 * EASE["aus"](min(1.0, max(0.0, (t - p["tE"]) / 20.0)))
    else:
        cx = SPIEGEL * 2.5 * io((t - (p["tE"] - 28)) / 24.0)
        cz = 0.0
    return cx, cz


BAHN["leer"] = bahn("leer")
PLAN["leer"] = fuss_plan("leer", BAHN["leer"])

# ------------------------------------------------------------------------------------------------------------------
# Astras Definitionen unveraendert laden
# ------------------------------------------------------------------------------------------------------------------
_tree = ast.parse(open(va.astra, encoding="utf-8").read())
_keep = [n for n in _tree.body if (isinstance(n, ast.Assign) and isinstance(n.targets[0], ast.Name)
                                   and n.targets[0].id in ("ready", "sight", "load", "rest", "tired", "impact", "brake", "skid"))
         or (isinstance(n, ast.FunctionDef) and n.name in ("ease", "blend", "run", "motion"))]
AS = {"np": np, "math": math, "sin": math.sin, "cos": math.cos, "pi": math.pi, "radians": math.radians}
exec(compile(ast.Module(_keep, []), va.astra, "exec"), AS)
a_motion, a_run, a_ease = AS["motion"], AS["run"], AS["ease"]


def rahmen_astra(v, ab):
    """Astras place() auf meinem Rig: Wurzel (Rumpf) mit seitlicher Neigung, Oberschenkel zur Laufrichtung ausgerichtet (Anteil u)."""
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
            if name.startswith("thigh"):               # Knie nach vorn trotz verwrungener Brust: Drehung zur Laufrichtung (Wurzel) hin
                q = Matrix(M[:3, :3].tolist()).to_quaternion().slerp(Quaternion((1, 0, 0, 0)), u)
                R = np.array(q.to_matrix())
                M = tr(M[:3, 3])
                M[:3, :3] = R
            F[name] = M @ loc
    return F, pose


def tiefster_schienbeinpunkt(F):
    return min(float(weltpunkte(F, n)[:, 1].min()) for n in ("shin_nx", "shin_px"))


def flug(f):
    return 0.09 * max(0.0, -math.cos(2 * math.pi * f / 5)) if 20 <= f <= 50 else 0.0


def astra_werte(f, miss, spezial=None):
    if spezial == "curve":
        return a_run(2, 14), -13.0
    if spezial == "wall":
        w = a_run(0)
        w[2:7] = [16, -8, 25, 9, 78]
        return w, 0.0
    return a_motion(f, miss), None


def astra_z(T, miss, spezial=None, f_bild=None):
    """Zustand von Astras Gorm zum Tick T (f = T/3 Bilder zu 1/20 s). Wurzelhoehe = tiefste Sohle (+ sein Flug), wie in seiner place()."""
    f = T / 3.0 if f_bild is None else f_bild
    v, yaw = astra_werte(f, miss, spezial)
    F0, _ = rahmen_astra(v, 0.0)
    dz = flug(f) - tiefster_schienbeinpunkt(F0)
    F, pose = rahmen_astra(v, -dz)
    drag = a_ease((f - 18) / 6) * (1 - a_ease((f - 50) / 12))
    return dict(F=F, pose=pose, ab=-dz, t=T, f=f, v=0.0, g=float(drag), ikfehler=0.0, name="Astra", yaw=yaw)


def rahmen_von(z):                                 # ueberschreibt: Astras Rahmen liegt fertig im Zustand
    return z["F"] if "F" in z else rahmen(z["pose"], z["ab"])


def astra_bahn(miss, ende):
    """Weg wie in seiner scene(): 6 m/s ab Bild 20 (9 m Lauf), 1,5 m Bremsweg im Fehlschlag, 13 Grad Kurswinkel; z = -Abstand."""
    xs, zs, ps, vs = [], [], [], []
    for T in range(ende + 1):
        f = T / 3.0
        s = max(0.0, min(30.0, f - 20))
        end = max(0.0, f - 50)
        dist = 11.45 - 0.3 * s
        if miss:
            track = a_ease((f - 40) / 15)
            travel = min(10.0, end)
            dist -= 0.3 * travel * (1 - travel / 20)
            x, yaw = -0.45 - 0.72 * track, -13.0 * track
        else:
            dist -= 0.42 * a_ease(end / 4)
            x, yaw = -0.45, 0.0
        xs.append(x); zs.append(-dist); ps.append(yaw)
    for T in range(ende + 1):
        a, b = max(0, T - 1), min(ende, T + 1)
        vs.append(math.hypot(xs[b] - xs[a], zs[b] - zs[a]) / ((b - a) / 60.0))
    cxs, czs, cys = [], [], []
    cy = None
    for T in range(ende + 1):
        cx, cz = cam_xz("leer", T + 45) if miss else cam_xz("treffer", T + 30)
        # Spieler wie bei mir: 28 Ticks vor dem Kontakt (Tick 150 bei Astra) beginnt das Ausweichen
        cxs.append(cx); czs.append(cz)
        tz = math.degrees(math.atan2(-(xs[T] - cx), -(zs[T] - cz)))
        cy = tz if cy is None else cy + wrap(tz - cy) * 0.10
        cys.append(cy)
    return dict(x=xs, z=zs, psi=ps, v=vs, cx=cxs, cz=czs, cy=cys)


A_ENDE = {"treffer": 240, "leer": 270}
A_BAHN = {sz: astra_bahn(sz == "leer", A_ENDE[sz]) for sz in A_ENDE}


def a_name(sz, T):
    if T < 60:
        return "1 Ankuendigung"
    if T < 150:
        return "2 Lauf"
    if sz == "treffer":
        return "3a Treffer" if T < 180 else "Erholung nach Treffer"
    return "3b Ins Leere" if T < 195 else "Erholung nach Fehlschlag"


def a_zustand(sz, T):
    z = astra_z(T, sz == "leer")
    z["v"] = A_BAHN[sz]["v"][T]
    z["name"] = a_name(sz, T)
    b = A_BAHN[sz]
    z["root"] = (b["x"][T], b["z"][T], b["psi"][T])
    return z


# ------------------------------------------------------------------------------------------------------------------
# Messungen (gleiches Verfahren fuer beide)
# ------------------------------------------------------------------------------------------------------------------
KANAL = [("torso", 0), ("torso", 1), ("torso", 2), ("head", 0), ("head", 2), ("jaw", 0), ("uaN", 0), ("uaN", 1), ("uaP", 0), ("uaP", 1),
         ("faN", 0), ("faP", 0)]


def abstand_pose(pa, pb):
    return max(abs(pa[g][i] - pb[g][i]) for g, i in KANAL)


def wmat(r):
    return tr([r[0], 0, r[1]]) @ ry(r[2])


def sohle_bahn(z):
    """Weltlage des Fussmittelpunkts (SOLE) und tiefster Schienbeinpunkt je Bein im Zustand z."""
    F = rahmen_von(z)
    W = wmat(z["root"])
    out = {}
    for bn, n in (("P", "shin_px"), ("N", "shin_nx")):
        pw = (W @ F[n] @ np.append(SOLE[bn], 1.0))[:3]
        tief = float((LOKAL[n] @ (W @ F[n])[:3, :3].T + (W @ F[n])[:3, 3])[:, 1].min())
        out[bn] = (pw, tief)
    return out


def rutschen(folge):
    """folge: Liste (Tick, {bein: (pw, tief)}). Je Bodenkontakt (zusammenhaengend tief <= 2 cm, >= 4 Ticks): Abstand Anfang-Ende und Weglaenge."""
    erg = []
    for bn in ("P", "N"):
        run = []
        for t, d in folge + [(None, None)]:
            if d is not None and d[bn][1] <= 0.02:
                run.append((t, d[bn][0]))
                continue
            if len(run) >= 4:
                a, b = run[0][1], run[-1][1]
                weg = sum(math.hypot(run[i + 1][1][0] - run[i][1][0], run[i + 1][1][2] - run[i][1][2]) for i in range(len(run) - 1))
                erg.append(dict(bein=bn, von=run[0][0], bis=run[-1][0], versatz=math.hypot(b[0] - a[0], b[2] - a[2]), weg=weg))
            run = []
    return erg


def messe(sz, wer):
    ende = SZN[sz]["ende"] if wer == "designer" else A_ENDE[sz]
    for _s in IKGUESS:
        IKGUESS[_s][:] = (30.0, -60.0)
    zeilen, folge, poses, roots = [], [], [], []
    for T in range(ende + 1):
        z = zustand(sz, T) if wer == "designer" else a_zustand(sz, T)
        if wer == "designer":
            z["name"] = z["name"]
        if T % 2 == 0:
            zeilen.append(messen(z))
        folge.append((T, sohle_bahn(z)))
        poses.append(z["pose"])
        roots.append(z["root"])
    v = [math.hypot(roots[min(ende, T + 1)][0] - roots[max(0, T - 1)][0], roots[min(ende, T + 1)][1] - roots[max(0, T - 1)][1])
         / ((min(ende, T + 1) - max(0, T - 1)) / 60.0) for T in range(ende + 1)]
    start = next(T for T in range(ende + 1) if v[T] > 0.05)                                    # Wurzel setzt sich in Bewegung
    t_k = SZN[sz]["tE"] if wer == "designer" else 150                                          # Kontakt (Treffer) bzw. Beginn Bremsen (Fehlschlag)
    weg = sum(v[T] / 60.0 for T in range(start, t_k))
    steht = next(T for T in range(t_k, ende + 1) if all(v[U] < 0.05 for U in range(T, ende + 1)))
    rest = poses[-1]
    bereit = next(T for T in range(t_k, ende + 1) if all(abstand_pose(poses[U], rest) <= 10.0 for U in range(T, ende + 1)))
    psi = [r[2] for r in roots]
    rate = max(abs(psi[T + 1] - psi[T]) * 60.0 for T in range(ende))
    lenk_start = next((T for T in range(ende + 1) if abs(psi[T]) > 0.5), None)
    rut = rutschen(folge)
    return dict(wer=wer, sz=sz, ende=ende, start=start, kontakt=t_k, weg_m=round(weg, 2), v_max=round(max(v), 2),
                v_lauf=round(sum(v[T] for T in range(start + 60 if wer == "designer" else start, t_k)) / max(1, t_k - (start + 60 if wer == "designer" else start)), 2),
                steht=steht, bereit=bereit, steht_s=round((steht - t_k) / 60.0, 2), bereit_s=round((bereit - t_k) / 60.0, 2),
                angreifbar_s=round((bereit - steht) / 60.0, 2),
                psi_max=round(max(abs(x) for x in psi), 1), psi_rate=round(rate, 1), lenk_start=lenk_start,
                hoehe_max=max(x["hoehe_max"] for x in zeilen), hoehe_lauf=max(x["hoehe_max"] for x in zeilen if x["t"] <= t_k),
                boden_min=min(x["boden_min"] for x in zeilen), keule_boden=min(x["keule_boden"] for x in zeilen),
                eindringen=max(x["eindringen"] for x in zeilen),
                eindringen_wo=max(zeilen, key=lambda x: x["eindringen"])["eindringen_wo"],
                bildrand_ab=max(x["bildrand_ab"] for x in zeilen), z_max=max(x["z_max"] for x in zeilen),
                rutsch_max=round(max([r["versatz"] for r in rut] or [0.0]), 3), rutsch_mittel=round(sum(r["versatz"] for r in rut) / max(1, len(rut)), 3),
                rutsch_weg_max=round(max([r["weg"] for r in rut] or [0.0]), 3), kontakte=len(rut),
                rutsch_anteil=round(sum(r["versatz"] for r in rut) / max(1e-6, sum(r["bis"] - r["von"] for r in rut) / 60.0), 2),
                ik_fehler=max(x["ik_fehler"] for x in zeilen))


def teil_mess():
    erg = []
    for sz in ("treffer", "leer"):
        for wer in ("designer", "astra"):
            m = messe(sz, wer)
            erg.append(m)
            print("MESS", sz, wer, json.dumps(m), flush=True)
    json.dump(erg, open(os.path.join(va.aus, "vergleich_mess.json"), "w", encoding="utf-8"), indent=1)


# ------------------------------------------------------------------------------------------------------------------
# Einzelbilder je Abschnitt
# ------------------------------------------------------------------------------------------------------------------
# (id, Abschnitt, Designer: (Szene, Tick, ueber, yaw), Astra: (Szene, Tick, Spezial))
PAARE = [
    ("p1", "1 Ankuendigung", ("treffer", 54, {}, 0.0), ("treffer", 54, None)),
    ("p2", "2 Lauf", ("treffer", 135, {}, 0.0), ("treffer", 135, None)),
    ("p3", "3 Kurve", ("treffer", 150, {"lenk": -1.0}, -13.0), ("leer", None, "curve")),
    ("p4", "4 Durchbruch", ("treffer", 150, {"durch": 1.0}, 0.0), ("treffer", None, "wall")),
    ("p5", "5 Treffer", ("treffer", 184, {}, 0.0), ("treffer", 159, None)),
    ("p6", "6 Erholung nach Treffer", ("treffer", 213, {}, 0.0), ("treffer", 183, None)),
    ("p7", "7 Auslaufen", ("leer", 222, {}, 0.0), ("leer", 177, None)),
    ("p8", "8 Erholung nach Fehlschlag", ("leer", 275, {}, 0.0), ("leer", 230, None)),
]
KONTAKT_D = {"treffer": 180, "leer": 195}
KONTAKT_A = 150


def teil_stills():
    meta = []
    for pid, abs_, dd, aa in PAARE:
        sz, t, ueber, yaw = dd
        for _s in IKGUESS:
            IKGUESS[_s][:] = (30.0, -60.0)
        for tt in range(max(0, t - 3), t):
            zustand(sz, tt, {k: v for k, v in ueber.items() if k in ("g", "phi")})
        zd = zustand(sz, t, ueber)
        szA, tA, spez = aa
        if spez == "curve":
            za = astra_z(32, True, "curve", f_bild=32.0)          # sein Blatt: Bild 32 (1,60 s), Lauf-Phase t=2 fest, 13 Grad Kurs, Neigung 14
            tA_lbl = 96
        elif spez == "wall":
            za = astra_z(90, False, "wall", f_bild=30.0)          # sein Blatt: Bild 30 (1,50 s), Lauf-Phase 0 mit Saeulen-Haltung
            tA_lbl = 90
        else:
            za = a_zustand(szA, tA)
            tA_lbl = tA
        yawA = za["yaw"] if za.get("yaw") is not None else 0.0
        md = messen(dict(zd, t=t))
        ma = messen(dict(za, t=tA_lbl, v=0.0))
        eintrag = dict(id=pid, abschnitt=abs_, designer=dict(sz=sz, tick=t, name=zd["name"], mess=md, yaw=yaw, kontakt=KONTAKT_D[sz]),
                       astra=dict(sz=szA, tick=tA_lbl, f=za["f"], name=za["name"], mess=ma, yaw=yawA, kontakt=KONTAKT_A, spezial=spez))
        meta.append(eintrag)
        for wer, z, yw in (("d", zd, yaw), ("a", za, yawA)):
            for an in ("n6", "f12", "seite"):
                if an in ("n6", "f12"):
                    D = float(an[1:])
                    W = welt_matrix(0, -D, yw)
                    stelle(z, W)
                    marker.hide_render = True
                    kamera_spieler(0, 0, 0)
                    render(os.path.join(va.aus, "s_%s_%s_%s.png" % (pid, wer, an)), hintergrund_welt(0, 0, 0), D)
                else:
                    W = welt_matrix(0, 0, yw)
                    stelle(z, W)
                    kamera_seite(0)
                    marker.hide_render = True
                    render(os.path.join(va.aus, "s_%s_%s_%s.png" % (pid, wer, an)), hintergrund_seite(0))
        print("PAAR", pid, t, tA_lbl, flush=True)
    json.dump(meta, open(os.path.join(va.aus, "paare.json"), "w", encoding="utf-8"), indent=1, ensure_ascii=False)


# ------------------------------------------------------------------------------------------------------------------
# GIF "ins Leere" in Echtzeit (30 Bilder/s, jedes 2. Tick), gleiche Kamera, gleiches Spielerverhalten
# ------------------------------------------------------------------------------------------------------------------
def teil_gif():
    marker.hide_render = True
    for wer in ("designer", "astra"):
        sz = "leer"
        b = BAHN[sz] if wer == "designer" else A_BAHN[sz]
        ende = SZN[sz]["ende"] if wer == "designer" else A_ENDE[sz]
        out = os.path.join(va.aus, "gif_" + wer)
        os.makedirs(out, exist_ok=True)
        for _s in IKGUESS:
            IKGUESS[_s][:] = (30.0, -60.0)
        info = []
        for t in range(0, ende + 1):
            z = zustand(sz, t) if wer == "designer" else a_zustand(sz, t)
            if t % 2 == 0:
                x, zz, psi = z["root"]
                stelle(z, welt_matrix(x, zz, psi))
                kamera_spieler(b["cx"][t], b["cz"][t], b["cy"][t])
                D = math.hypot(x - b["cx"][t], zz - b["cz"][t])
                render(os.path.join(out, "f%04d.png" % t), hintergrund_welt(b["cx"][t], b["cz"][t], b["cy"][t]), D)
                info.append(dict(t=t, name=z["name"], abstand=round(D, 2)))
        json.dump(info, open(os.path.join(out, "frames.json"), "w", encoding="utf-8"), indent=1)
        print("GIF", wer, len(info), "Bilder", flush=True)


if va.teil == "mess":
    teil_mess()
elif va.teil == "stills":
    teil_stills()
elif va.teil == "gif":
    teil_gif()
