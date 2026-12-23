"""Probestueck Issue #1379: die geschlossene Faust der Jagdaxt (Runde 14, #1064) um den Griff von Keule und Peitsche.

Die Waffen bleiben, wie sie sind (Modell, Textur, Schlag); neu ist nur die Aermel-Datei: Manschette und Unterarm aus
club_hand.glb, an der Manschette die Faust mit Handschuhschaft (Handachse = Manschettenachse, 0 Grad Knick). Der Aermel
haengt starr an der Waffe (die Datei liegt fertig im Waffenraum, also vor ClubBend und Griffhaltung). Die Ruhehaltung
der ganzen Einheit wandert um eine kleine starre Verschiebung D (aus lage_suchen.py).

Aufruf (aus dem Repository-Wurzelverzeichnis):
  blender -b -t 2 --python design/proben/grafik/axthand-keule-peitsche-1379/faust.py -- <club|whip> <ausgabeordner>
      [--neigung 25] [--phi 0] [--griff 0.0] [--lage <datei.json:nummer>] [--gerade | --schulter] [--axt] [--entwurf]
  --neigung  Winkel des Stiels gegen die Querachse der Hand (Grad); 90 - neigung = Winkel Stiel zu Handschuhschaft
  --phi      Drehung des Arms um die Waffenachse (Grad); 0 = so nah wie moeglich an der heutigen Armrichtung
  --griff    Mitte der Faust auf der Waffenachse (Meter Waffenraum nach Massstab; 0 = Ursprung der Waffe)
  --lage     neigung, phi, griff und eine Verschiebung D der Ruhehaltung aus lage_suchen.py (Runde 2: lage_suchen_r2.py)
  --gerade   Unterarm um das Gelenk gerade in die Manschette drehen (sonst bleibt er wie in club_hand.glb)
  --schulter Unterarm in Ruhe zur Schulter drehen (Runde 2); in den Schlagphasen fuehrt ihn ForearmTurn wie heute
  --ring     Manschette als Pelzring ums Handgelenk (aermel_ring.py)
  --gestreckt  mit --ring, Runde 5: Aermel ein Stueck bis ausserhalb des Bildes, schmaler Ring
  --kippen, --runter   Ruhelage nachstellen (Grad, Meter)
  --axt      Daumenbahn und Stielneigung der angenommenen Axt-Faust (auch ueber "axt" in der Lage-Datei)
  --entwurf  Daumen mit wenig Versuchen (schnell, nur zum Waehlen)
  --daumen   Runde 3: Daumenbahn mit drei Gliedern aus daumen_r3.py (datei daumen_r3_<art>.json)
  --deckel-voll  Runde 3: der ganze Deckel am Mund bekommt das Pelzfutter (keine dunkle Oeffnung)
  --label    Netze und Dreiecksmarken fuer das Messen und die Lagensuche als .npz ablegen
Ergebnis: <waffe>_faust.glb (Teile arm_cuff und arm_forearm, Ersatz fuer club_hand.glb), <waffe>_faust.png,
haltung_<waffe>.json; Messwerte auf der Konsole (Zeilen mit MESS).
"""
import json
import math
import os
import sys

import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree
import numpy as np

HIER = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HIER, "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "tools", "models"))
import nahkampf_haltung as NH       # noqa: E402
import hand_bausteine as HB         # noqa: E402
import daumen_stiel as DS           # noqa: E402
import ausruestung_bausteine as AB  # noqa: E402
import textur_bausteine as TB       # noqa: E402
sys.path.insert(0, HIER)
import aermel_ring as AR            # noqa: E402

HB.DAUMEN_GLIEDER = 2               # wie die abgenommene Axt-Faust (Runde 14)
S = 1.8                             # Massstab, in Aermel- und Waffendateien eingebacken
K_HAND, STULPE, HOCH = 0.60, 0.022, 0.012          # wie die Axt-Faust
GRIFF_LOKAL = np.array((0.0, 0.065, 0.05))         # Stielmitte in der Handflaeche (natuerliche Hand), wie die Axt-Faust
FASSUNG = "key"
GLOVE = np.array((74, 66, 66), float)              # Handschuh der Aermel-Familie (arm.py GLOVE2)
STUFEN = (0.34, 0.48, 0.62, 0.78, 0.94, 1.10, 1.28, 1.50)
RAMP_RECT = (0, 64, 64, 96)                        # im neuen Bild: Platz fuer die Handschuh-Rampen (y von unten)
LICHT_KAMERA = np.array((-0.35, 0.80, -0.50))      # Licht von oben vorn (Kameraraum)
WAFFEN = {"club": ("club.glb", "club"), "whip": ("whip_rest.glb", "handle")}
# Runde 2: Daumen der angenommenen Axt-Faust (Runde 14, #1064), CMC, MCP, IP, Kuppe in natuerlichen Handachsen (m), um einen
# Stiel mit 9,4 mm Radius; das Netz endet am IP-Gelenk (DAUMEN_GLIEDER = 2).
DAUMEN_AXT = np.array(((24.2, 20.8, 13.5), (53.3, 43.4, 48.1), (52.1, 62.8, 79.4), (47.4, 93.3, 75.8))) / 1000
R_AXT = 0.0094
NEIG_AXT, HOCH_AXT = 15.0, 0.002                    # Runde 2: Stiel wie bei der Axt, Handgelenk kurz


def modelle(n):
    return os.path.join(ROOT, "assets", "models", n)


def von_blender(P):
    P = np.asarray(P, float)
    return np.stack([P[..., 0], P[..., 2], -P[..., 1]], -1)


def n_(v):
    return np.asarray(v, float) / np.linalg.norm(v)


def laden(pfad):
    vor = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=pfad)
    return {o.name.split(".")[0]: o for o in set(bpy.data.objects) - vor}


def ecken(ob):
    """Weltecken in Datei-Achsen."""
    return von_blender(np.array([tuple(ob.matrix_world @ v.co) for v in ob.data.vertices]))


def profil(ob, skala):
    """Radius der Waffenoberflaeche entlang der Achse (Datei-z), per Strahl von der Achse nach aussen (weitester Treffer,
    16 Richtungen). Die Ecken allein taugen nicht: Deckelmitten liegen auf der Achse und ziehen den Radius zu klein (Keule
    am Griff 12 statt 17,5 mm), Ringe von Baendern ziehen ihn zu gross (Peitsche 25 statt 17,5 mm)."""
    ob.data.calc_loop_triangles()
    P = ecken(ob) * skala
    baum = BVHTree.FromPolygons([tuple(p) for p in P], [tuple(t.vertices) for t in ob.data.loop_triangles])
    zs = np.arange(P[:, 2].min() + 0.0011, P[:, 2].max(), 0.002)
    rs = np.zeros(len(zs))
    for i, z in enumerate(zs):
        for k in range(16):
            w = 2 * math.pi * k / 16 + 0.01
            d = Vector((math.cos(w), math.sin(w), 0.0))
            start, weit = Vector((0.0, 0.0, z)), 0.0
            for _ in range(32):
                treffer = baum.ray_cast(start, d)[0]
                if treffer is None:
                    break
                weit = math.hypot(treffer.x, treffer.y)
                start = treffer + d * 1e-5
            rs[i] = max(rs[i], weit)
    return zs, rs


def skaliert(welt, k):
    def w(P):
        return welt(np.asarray(P, float) * k)
    w.R, w.o, w.spiegeln = welt.R, welt.o, welt.spiegeln
    w.zurueck = lambda P: welt.zurueck(P) / k
    return w


def rot_zwischen(a, b):
    """3x3 (Zeilenvektoren): dreht a auf b auf dem kuerzesten Weg."""
    a, b = n_(a), n_(b)
    k = np.cross(a, b)
    s_, c_ = float(np.linalg.norm(k)), float(a @ b)
    if s_ < 1e-9:
        return np.eye(3)
    k = k / s_
    K = np.array(((0, -k[2], k[1]), (k[2], 0, -k[0]), (-k[1], k[0], 0)))
    return (np.eye(3) + s_ * K + (1 - c_) * K @ K).T


def aermelachsen():
    """Achse der Manschette (zum Mund hin), Mitte des Mundes, Gelenk und Unterarm-Achse (zum Gelenk hin) aus club_hand.glb."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    arm = laden(modelle("club_hand.glb"))
    pivot = von_blender(np.array(arm["arm_forearm"].matrix_world.translation))
    Pc, Pf = np.unique(np.round(ecken(arm["arm_cuff"]), 5), axis=0), ecken(arm["arm_forearm"])
    fern = Pf[np.linalg.norm(Pf - pivot, axis=1) > 0.3]
    f_datei = n_(pivot - fern.mean(0))
    hinten = Pc[np.linalg.norm(Pc - pivot, axis=1) < 0.065]
    a_c = n_(Pc.mean(0) - hinten.mean(0))
    for _ in range(3):                                   # Mundmitte: Mittel der vordersten Ecken
        t = (Pc - pivot) @ a_c
        mund = Pc[t > t.max() - 0.035].mean(0)
        a_c = n_(mund - pivot)
    return a_c, mund, pivot, f_datei


def lage(art, neigung, phi, griff, axt=False):
    """Aermel und Hand zur Waffe. Kamera, Ruhe: Hand- und Manschettenachse f (eine Gerade, 0 Grad Knick) im Winkel
    90 - neigung zur Waffenachse w, um w gedreht um phi (0 = so nah wie moeglich an der heutigen Armrichtung).
    Liefert Handrahmen (im Aermelraum), Griffpunkt, Stielrichtung, X (Aermel -> Waffenraum) und die Kennwerte."""
    a_c, mund, pivot, f_datei = aermelachsen()
    BG = NH.biegung() @ NH.griff_heute(art)              # Waffenraum (nach Massstab) -> Kamera
    w = n_(NH.richtung(BG, (0, 0, 1)))
    gc = NH.punkt(BG, (0, 0, griff))
    heute = -n_(NH.vektor("BladeShoulder") - NH.punkt(NH.griff_heute(art), pivot))   # Kamera
    theta = math.radians(90.0 - neigung)
    e1 = n_(heute - w * (heute @ w))
    e2 = n_(np.cross(w, e1))
    ph = math.radians(phi)
    f = math.cos(theta) * w + math.sin(theta) * (math.cos(ph) * e1 + math.sin(ph) * e2)
    # Hand im Aermelraum: Achse a_c, Stiel im Winkel theta dazu (Seite beliebig, die Drehung holt ihn nach w)
    T = n_(np.cross(a_c, (0.0, 1.0, 0.0)))
    zl = np.cross(a_c, T)
    W = mund + a_c * (STULPE + (HOCH_AXT if axt else HOCH))
    welt = skaliert(HB.rahmen(W / S, a_c, zl, spiegeln=True), K_HAND)
    o2 = welt(GRIFF_LOKAL)                               # natuerliche Meter; Aermeldatei = * S
    d = n_(welt.R[:, 0] * math.copysign(1.0, welt.R[:, 0] @ T) * math.cos(math.radians(neigung))
           + welt.R[:, 1] * math.sin(math.radians(neigung)))
    if axt:                                              # Runde 2: Stiel wie bei der Axt-Faust, Kopf auf der Daumenseite
        h_ = np.array((math.cos(math.radians(neigung)), math.sin(math.radians(neigung)), 0.0))
        d = n_(welt(GRIFF_LOKAL + h_ * 0.01) - welt(GRIFF_LOKAL))
    A = np.array((a_c, n_(d - a_c * (d @ a_c)), np.cross(a_c, n_(d - a_c * (d @ a_c)))))
    wq = n_(w - f * (w @ f))
    B = np.array((f, wq, -np.cross(f, wq)))  # Kamera ist gespiegelt
    R = A.T @ B
    G = np.eye(4)
    G[:3, :3] = R
    G[3, :3] = gc - (o2 * S) @ R
    X = G @ np.linalg.inv(BG)                            # Aermeldatei -> Waffenraum
    f_px = math.degrees(math.acos(float(np.clip(f @ heute, -1, 1))))
    print("MESS stiel_zu_unterarm_grad", round(math.degrees(math.acos(float(np.clip(d @ a_c, -1, 1)))), 1),
          "unterarm_gegen_heute_grad", round(f_px, 1), "unterarm_kamera", np.round(f, 2).tolist(),
          "det", round(float(np.linalg.det(X[:3, :3])), 3))
    return welt, o2, d, X, a_c, mund, pivot, f_datei, f


def mundfaecher(cuff, pivot, a_c):
    """Deckel im Mund der Manschette: Mittelecke und die zwoelf Flaechen um sie."""
    P = ecken(cuff)
    vorn = []
    for p in cuff.data.polygons:
        Q = P[list(p.vertices)]
        if ((Q - pivot) @ a_c).mean() > 0.13 and float(n_(np.cross(Q[1] - Q[0], Q[2] - Q[0])) @ a_c) > 0.55:
            vorn += list(p.vertices)
    mitte = max(set(vorn), key=vorn.count)
    deckel = [p for p in cuff.data.polygons if mitte in p.vertices]
    assert len(deckel) == 12, len(deckel)
    return mitte, deckel


def pelz_deckel(cuff, neu, pivot, a_c, uv_name, voll=False):
    """Pelzfutter am Mund der Manschette: Der Deckel ist von vorn dunkelblau und verdeckt den weissen Kragen. Sein aeusseres
    Drittel bekommt den Pelzstreifen des Kragens (dieselben Pixel), innen bleibt die dunkle Oeffnung. neu: Bild, y von unten."""
    me = cuff.data
    P = ecken(cuff)
    mitte, deckel = mundfaecher(cuff, pivot, a_c)
    e1 = n_(np.cross(a_c, (0.0, 1.0, 0.0)))
    e2 = np.cross(a_c, e1)
    dunkel = neu[1, 96].copy()
    pelz = neu[40:48, 64:128].copy()
    neu[84:112, 0:64] = dunkel
    neu[98:100, 0:64] = pelz.reshape(-1, 3)[np.argmin(pelz.reshape(-1, 3).sum(1))]
    neu[100:108, 0:64] = pelz
    neu[108:112, 0:64] = pelz[-1:]
    if voll:                                             # ganzer Deckel Pelz mit gezackten Bueschen: keine Oeffnung, kein Muster
        farben = np.unique(pelz.reshape(-1, pelz.shape[-1]), axis=0)
        mittel, hell = farben[np.argsort(farben[:, :3].sum(1))][-2:]
        neu[84:112, 0:64] = hell
        for spalte in range(64):                         # Buesche 4 Texel breit, unterschiedlich tief zur Mitte hin schattiert
            neu[84:96 + (3, 5, 2, 4, 6, 3)[(spalte // 4) % 6], spalte] = mittel
    layer = me.uv_layers[uv_name]
    for p in deckel:
        li = list(p.loop_indices)
        v = [me.loops[i].vertex_index for i in li]
        w = {j: math.atan2(float((P[j] - P[mitte]) @ e2), float((P[j] - P[mitte]) @ e1)) % (2 * math.pi) for j in v if j != mitte}
        if max(w.values()) - min(w.values()) > math.pi:
            w = {j: x + 2 * math.pi if x < math.pi else x for j, x in w.items()}
        um = sum(w.values()) / len(w)
        for i, j in zip(li, v):
            u = (um if j == mitte else w[j]) / (2 * math.pi) * 48
            layer.data[i].uv = (u / 128, ((91.0 if voll else 86.0) if j == mitte else 107.6) / 128)
    print("MESS pelzfutter_deckelflaechen", len(deckel), "voll", voll)
    return {p.index for p in deckel}


def baken(ob, vorher, X):
    """Ecken eines Objekts in Datei-Achsen: erst `vorher`, dann die Matrix X; das Objekt steht danach im Ursprung."""
    P = vorher(ecken(ob))
    Q = (np.c_[P, np.ones(len(P))] @ X)[:, :3]
    ob.parent = None
    from mathutils import Matrix
    ob.matrix_world = Matrix.Identity(4)
    for v, q in zip(ob.data.vertices, Q):
        v.co = (q[0], -q[2], q[1])
    ob.data.update()


def ursprung(ob, p):
    """Drehpunkt des Objekts auf den Punkt p (Datei-Achsen) legen, ohne die Ecken zu bewegen."""
    from mathutils import Matrix
    q = Vector((p[0], -p[2], p[1]))
    ob.data.transform(Matrix.Translation(-q))
    ob.matrix_world = Matrix.Translation(q)


def netz_von(ob):
    me = ob.data
    me.calc_loop_triangles()
    return ecken(ob), [tuple(t.vertices) for t in me.loop_triangles]


def schnitte(a, b):
    ta = BVHTree.FromPolygons([tuple(p) for p in a[0]], a[1])
    tb = BVHTree.FromPolygons([tuple(p) for p in b[0]], b[1])
    return len(ta.overlap(tb))


def zusammen(*netze):
    V, F, n = [], [], 0
    for v, f in netze:
        V.append(v)
        F += [tuple(i + n for i in t) for t in f]
        n += len(v)
    return np.concatenate(V), F


def ohne_deckel(netz, mund, a_c, tiefe):
    """Netz ohne die Dreiecke am Mund der Manschette (der Deckel, durch den die Hand hineingeht)."""
    V, F = netz
    return V, [t for t in F if ((V[list(t)] - mund) @ a_c).max() < -tiefe]


def kamera_zu_waffe(art, D):
    """Verschiebung D der Ruhehaltung im Kameraraum (nach der Griffhaltung) als Matrix im Waffenraum (vor dem Schlag):
    so bleibt der Schlag unveraendert und nur die Ausgangslage wandert."""
    BG = NH.biegung() @ NH.griff_heute(art)
    return BG @ np.asarray(D, float) @ np.linalg.inv(BG)


def daumen_axt(H, dl, r_griff):
    """Daumenbahn der angenommenen Axt-Faust: gleiche Gelenkpunkte um denselben Griff, die Gelenke hinter dem Sattelgelenk
    um den Radiusunterschied (Keule 10,4 mm statt 9,4) radial nach aussen geschoben."""
    o, pts = GRIFF_LOKAL, DAUMEN_AXT.copy()
    plus = (r_griff - R_AXT) / K_HAND
    for i in (1, 2, 3):
        rel = pts[i] - o
        q = rel - dl * (rel @ dl)
        pts[i] = pts[i] + n_(q) * plus
    pol = n_((o - pts[2]) - dl * ((o - pts[2]) @ dl))
    H = dict(H)
    H["daumen_bahn"] = (pts, pol)
    knick = [math.degrees(math.acos(float(np.clip(n_(pts[i + 1] - pts[i]) @ n_(pts[i + 2] - pts[i + 1]), -1, 1)))) for i in (0, 1)]
    return H, "axt knick_grad %s" % [round(k) for k in knick]


def daumen_neu(H, datei, dl):
    """Runde 3: Daumenbahn mit drei Gliedern aus daumen_r3.py (natuerliche Handachsen), Polster zum Stiel."""
    pts = np.array(json.load(open(datei))["punkte"])
    HB.DAUMEN_GLIEDER = 3
    mitte = (pts[1] + pts[2]) / 2
    pol = n_((GRIFF_LOKAL + dl * ((mitte - GRIFF_LOKAL) @ dl)) - mitte)
    H = dict(H)
    H["daumen_bahn"] = (pts, pol)
    u = [n_(pts[i + 1] - pts[i]) for i in range(3)]
    knick = [math.degrees(math.acos(float(np.clip(u[i] @ u[i + 1], -1, 1)))) for i in (0, 1)]
    return H, "r3 knick_grad %s" % [round(k) for k in knick]


def label_ablegen(pfad, teile, ob_h, ob_b, cuff, fore, deckel, neu, uv_name):
    """Netze in Aermel-Koordinaten samt Dreiecksmarken fuer das Messen und die Lagensuche (messbild.py):
    0 Handteller/Schwimmhaut, 1..4 Finger (Zeige bis klein), 5 Daumen, 6 Stulpe, 7 Bruecke, 8 Aermel, 9 Kragen, 10 Deckel,
    11 Oberarm."""
    d = {}
    lab_v = np.zeros(len(ob_h.data.vertices), int)
    for k, (v0, v1) in enumerate(teile):
        lab_v[v0:v1] = k                                  # 0 Teller, 1..4 Finger, 5 Daumen, 6 Stulpe
    for name, ob in (("h", ob_h), ("b", ob_b), ("c", cuff), ("f", fore)):
        me = ob.data
        me.calc_loop_triangles()
        d["V" + name] = ecken(ob)
        T = np.array([t.vertices[:] for t in me.loop_triangles])
        d["T" + name] = T
        if name == "h":
            L = lab_v[T].max(1)
        elif name == "c":
            L = np.full(len(T), 8)
            uv = me.uv_layers[uv_name].data
            for i, t in enumerate(me.loop_triangles):
                m = np.mean([uv[li].uv[:] for li in t.loops], 0)
                farbe = neu[int(m[1] * neu.shape[0]) % neu.shape[0], int(m[0] * neu.shape[1]) % neu.shape[1]]
                if t.polygon_index in deckel:
                    L[i] = 10
                elif farbe @ (0.3, 0.6, 0.1) > 120:
                    L[i] = 9
        else:
            L = np.full(len(T), 7 if name == "b" else 11)
        d["L" + name] = L
    np.savez(pfad, **d)
    print("MESS label", pfad)


def messen(art, waffe, cuff, fore, ob_h, ob_b, a_w, mund_w, D_w, boden=None):
    """Alles im Waffenraum (Dateimass). Waffe, Faust und Arm sind eine starre Einheit (0 Grad Knick in jeder Phase)."""
    W, Ma, Un = netz_von(waffe), netz_von(cuff), netz_von(fore)
    Fa = zusammen(netz_von(ob_h), netz_von(ob_b))
    for name, prog, wind in NH.PHASEN:
        G = D_w @ NH.biegung(prog, wind) @ NH.griff_heute(art, prog, wind)
        nah = min(np.linalg.norm((np.c_[V, np.ones(len(V))] @ G)[:, :3], axis=1).min() for V in (Un[0], Ma[0], Fa[0]))
        print("MESS phase", name, "naechster_punkt_zum_auge_m", round(float(nah), 3))
    print("MESS schnitte_waffe_gegen_aermel", schnitte(W, zusammen(Ma, Un)))
    # Regel 30: die Hand geht durch den Deckel in den Mund; alles andere der Manschette bleibt unberuehrt
    if boden is None:
        innen = ohne_deckel(Ma, mund_w, a_w, 0.004 * S)
    else:                                                # Ring (Runde 4): nur der Boden der Kehle zaehlt als Deckel
        cuff.data.calc_loop_triangles()
        innen = (Ma[0], [f for f, t in zip(Ma[1], cuff.data.loop_triangles) if t.polygon_index not in boden])
    print("MESS schnitte_faust_gegen_manschette_ohne_deckel", schnitte(Fa, innen), "mit_deckel", schnitte(Fa, Ma),
          "faust_gegen_unterarm", schnitte(Fa, Un), "dreiecke_ohne_deckel", len(innen[1]), "von", len(Ma[1]))
    zurueck = (Fa[0] - 0.04 * S * a_w, Fa[1])
    print("MESS gegenprobe faust_40mm_ins_handgelenk_schnitte_ohne_deckel", schnitte(zurueck, innen))
    print("MESS faust_gegen_waffe_dreiecksschnitte", schnitte(netz_von(ob_h), W))


def main():
    a = sys.argv[sys.argv.index("--") + 1:]
    art, out = a[0], a[1]

    def opt(n, v):
        return float(a[a.index(n) + 1]) if n in a else v

    neigung, phi, griff = opt("--neigung", 25.0), opt("--phi", 0.0), opt("--griff", 0.0)
    axt = "--axt" in a
    D = np.eye(4)
    if "--lage" in a:                                    # Datei:Nummer mit neig, phi, griff und D (Kameraraum)
        datei, nr = a[a.index("--lage") + 1].rsplit(":", 1)
        e = json.load(open(datei))[int(nr)]
        neigung, phi, griff, D = e["neig"], e["phi"], e["griff"], np.array(e["D"])
        axt = axt or e.get("axt", False)
    if "--runter" in a:                                  # Runde 4: ganze Haltung tiefer (Meter im Kameraraum)
        D = D.copy()
        D[3, 1] -= float(a[a.index("--runter") + 1])
    if "--kippen" in a:                                  # Runde 4: Stiel um den Griffpunkt nach vorn kippen (Grad):
        k = math.radians(float(a[a.index("--kippen") + 1]))   # Kopf naeher ans Auge, Knauf weiter weg, Griffhoehe gleich
        BG = NH.biegung() @ NH.griff_heute(art)
        q = (np.append(NH.punkt(BG, (0, 0, griff)), 1.0) @ D)[:3]
        w_z = lambda M: float((np.append(NH.punkt(BG, (0, 0, griff + 0.1)), 1.0) @ D @ M)[2])
        dreh = []
        for k_ in (k, -k):
            R = np.eye(4)
            R[1:3, 1:3] = ((math.cos(k_), math.sin(k_)), (-math.sin(k_), math.cos(k_)))
            hin, her = np.eye(4), np.eye(4)
            hin[3, :3], her[3, :3] = -q, q
            dreh.append(hin @ R @ her)
        D = D @ min(dreh, key=w_z)
    D_w = kamera_zu_waffe(art, D)
    os.makedirs(out, exist_ok=True)
    welt, o2, d, X, a_c, mund, pivot, f_datei, f_cam = lage(art, neigung, phi, griff, axt)
    Mw = np.linalg.inv(X)                                # Waffenraum -> Aermeldatei
    skala = NH.datei_werte(art)[2]

    # Waffenprofil (Waffenraum nach Massstab)
    wname, teil = WAFFEN[art]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    waffe = laden(modelle(wname))[teil]
    zs, rs = profil(waffe, skala)
    r_griff = float(np.interp(griff, zs, rs)) / S
    print("MESS griffradius_mm_bei_faustmitte", round(r_griff * 1000, 2), "(Axt 9,4)")

    def abst(P):
        """Vorzeichenabstand zur Waffenoberflaeche (natuerliche Meter im Aermel-Raum)."""
        rel = np.atleast_2d(P) - o2
        t = rel @ d
        rho = np.linalg.norm(rel - np.outer(t, d), axis=1)
        return rho - np.interp(griff + t * S, zs, rs) / S

    H = HB.anlegen(HB.haltung("faust"), abst, welt, finger=("zeige", "mittel", "ring", "klein"), luft=0.0015, fassung=FASSUNG)
    ol, dl = welt.zurueck(o2), n_(welt.zurueck(o2 + d) - welt.zurueck(o2))
    entwurf = "--entwurf" in a
    if "--daumen" in a:                                  # Runde 3: geplante Bahn (daumen_r3.py), drei Glieder
        H, rep = daumen_neu(H, a[a.index("--daumen") + 1], dl)
        H, schub = HB.schwimmhaut_frei(H, welt, abst, luft=0.001)
        rep += " schwimmhaut_schub_mm %.1f" % (schub * 1000)
    elif axt:
        H, rep = daumen_axt(H, dl, r_griff)
    else:
        H, rep = DS.daumen_um_stiel(H, ol, dl, r_griff / K_HAND, cam=ol + np.array((0.0, 0.0, 1.0)), laenge_max=1.15,
                                    kamera_gewicht=0.01, cmc_max=0.010, versuche=24 if entwurf else 160, seed=7, umfang_ziel=130)
    print("MESS daumen", rep)
    for nm in ("zeige", "mittel", "ring", "klein"):
        pts, _ = HB.finger_kette(nm, H)
        print("MESS finger", nm, "beugung", [round(float(v), 0) for v in H[nm][1:]], "spalt_kuppe_mm",
              round(float(min(abst(welt(q))[0] for q in pts[1:])) * 1000 - HB.FINGER[nm][2][2] * K_HAND * 1000, 1))

    teile = []
    orig = HB._schlauch

    def spur(m, *a_, **k):
        v0 = len(m.v)
        orig(m, *a_, **k)
        teile.append((v0, len(m.v)))

    HB._schlauch = spur
    n = HB.netz(H, FASSUNG, stulpe_laenge=STULPE)
    HB._schlauch = orig
    Vh = welt(np.array(n.v))
    # Punkte im Griff auf die Oberflaeche druecken (die Hand liegt am Griff an, wie bei der Axt)
    frei = np.full(len(Vh), 0.0004)
    frei[teile[5][0]:teile[5][1]] = 0.0011                # Daumen: seine Kanten queren die Ecken des achtkantigen Stiels
    rel = Vh - o2
    t = rel @ d
    q = rel - np.outer(t, d)
    rr = np.linalg.norm(q, axis=1)
    tief = frei - abst(Vh)
    zu = tief > 0
    print("MESS hochgedrueckt_punkte", int(zu.sum()), "max_mm", round(float(tief[zu].max()) * 1000, 2) if zu.any() else 0.0,
          "knauf_oder_kopf_beruehrt_punkte", int((zu & (np.abs(np.interp(griff + t * S, zs, rs) / S - r_griff) > 0.0015)).sum()))
    Vh = Vh + np.where(zu[:, None], q / np.maximum(rr, 1e-9)[:, None] * tief[:, None], 0.0)
    n.f = [tuple(reversed(f)) for f in n.f]              # gespiegelte Hand: Umlaufsinn umdrehen

    # Handschuhschaft als Bruecke in den Manschettenmund
    z_ = a_c
    ende = welt(np.array((0.0, -STULPE, 0.0)))
    if "--gestreckt" in a:
        AR.gestreckt()
    ring = "--ring" in a                                 # Runde 4: Handschuhschaft bis auf den Boden der Kehle
    start = mund / S - a_c * 0.020 if ring else mund / S + a_c * 0.0006
    hw, ht = 0.034 * K_HAND, 0.026 * K_HAND
    ringe = []
    for cc, hw_, ht_ in ((start, hw * 1.05, ht * 1.05), ((start + ende) / 2, hw * 1.03, ht * 1.03), (ende, hw, ht)):
        uk = n_(np.cross(z_, welt.R[:, 2]))
        vk = n_(np.cross(z_, uk))
        ringe.append(np.array([cc + uk * hw_ * np.cos(2 * np.pi * (i + 0.5) / 8) + vk * ht_ * np.sin(2 * np.pi * (i + 0.5) / 8)
                               for i in range(8)]))
    # Blender: Aermel laden, Waffe in den Aermel-Raum stellen (nur fuer die Verschattung), Faust bauen
    bpy.ops.wm.read_factory_settings(use_empty=True)
    arm = laden(modelle("club_hand.glb"))
    cuff, fore = arm["arm_cuff"], arm["arm_forearm"]
    uv_name = cuff.data.uv_layers[0].name
    waffe = laden(modelle(wname))[teil]
    boden, pivot_ring = None, pivot
    if ring:
        M_r = X @ D_w @ NH.biegung() @ NH.griff_heute(art)
        licht_a = n_(NH.richtung(np.linalg.inv(M_r), LICHT_KAMERA))
        for _ in range(3):                               # Bogen und Drehpunkt haengen voneinander ab
            so = n_(NH.vektor("BladeShoulder") - (np.append(pivot_ring, 1.0) @ M_r)[:3])
            e = n_(NH.richtung(np.linalg.inv(M_r), so))
            pivot_ring = AR.mittellinie(mund, a_c, e, AR.LAENGE)[0]
        if "--zum-auge" in a:
            AR.ZUM_AUGE = float(a[a.index("--zum-auge") + 1])
        if AR.ZUM_AUGE is not None:                      # im Treffer: auf dem Bild gerade weiter, in der Tiefe zum Auge
            M_t = X @ D_w @ NH.biegung(1.0, 0.0) @ NH.griff_heute(art, 0.40, 0.0)
            vom_mund = (np.append(mund, 1.0) @ M_t)[:3]
            if "--nach-unten" in a:
                AR.NACH_UNTEN = float(a[a.index("--nach-unten") + 1])
            d = n_(n_(NH.richtung(M_t, -a_c)) - AR.ZUM_AUGE * n_(vom_mund) - np.array((0.0, AR.NACH_UNTEN, 0.0)))
            e = n_(NH.richtung(np.linalg.inv(M_t), d))
        cuff, pivot_ring, boden = AR.objekt(cuff, mund, a_c, welt.R[:, 2], e, rot_zwischen, uv_name, licht_a)
        print("MESS manschette_bogen_grad", round(math.degrees(math.acos(float(np.clip(-a_c @ e, -1, 1))))),
              "drehpunkt_verschoben_mm", round(float(np.linalg.norm(pivot_ring - pivot)) * 1000, 1))
    from mathutils import Matrix
    C = Matrix(((1, 0, 0, 0), (0, 0, -1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))
    M_ws = np.diag((skala, skala, skala, 1.0)) @ Mw
    waffe.parent = None
    waffe.matrix_world = C @ Matrix(M_ws.T.tolist()) @ C.inverted() @ waffe.matrix_world
    br = HB.Netz()
    HB._schlauch(br, ringe, None, boden=True, deckel=True)
    n_hand, n_br = HB.Netz(), HB.Netz()
    n_hand.v, n_hand.f = [tuple(p) for p in Vh * S], n.f
    n_br.v, n_br.f = [tuple(p) for p in np.array(br.v) * S], br.f
    ob_h = AB.objekt_aus_netz("hand", n_hand)
    ob_b = AB.objekt_aus_netz("bruecke", n_br)
    bpy.context.view_layer.update()

    # Knoechel-Lichtkanten (Regel 33), Normalen in lokalen Handachsen
    Pl = np.array(n.v)
    Nl = np.zeros_like(Pl)
    for fa in n.f:
        q_ = Pl[list(fa)]
        fn = np.cross(q_[1] - q_[0], q_[2] - q_[0])
        for i in fa:
            Nl[i] += fn
    vol = sum(np.dot(Pl[fa[0]], np.cross(Pl[fa[i]], Pl[fa[i + 1]])) for fa in n.f for i in range(1, len(fa) - 1))
    Nl *= 1.0 if vol > 0 else -1.0
    Nl /= np.maximum(np.linalg.norm(Nl, axis=1, keepdims=True), 1e-12)
    KNOE = HB.knoechel_licht(Pl, Nl, HB.knoechel_punkte(H), (0.0, 0.0, -1.0))
    licht = n_(NH.richtung(np.linalg.inv(X @ D_w @ NH.biegung() @ NH.griff_heute(art)), LICHT_KAMERA))
    ao = TB.ao_ecken([waffe, ob_h, ob_b, cuff], strahlen=48, weite=0.03, nur=["hand", "bruecke"])

    # Bild: Aermel-Atlas kopiert, alles ausser dem Aermel auf Handschuhfarbe, Rampen in RAMP_RECT
    bild = cuff.material_slots[0].material.node_tree.nodes
    quelle = next(nd.image for nd in bild if nd.type == "TEX_IMAGE")
    w, h = quelle.size
    arr = np.array(quelle.pixels[:]).reshape(h, w, 4)[..., :3] * 255
    behalten = np.zeros((h, w), bool)
    behalten[0:48, 64:128] = True                        # Feld, das Manschette und Unterarm benutzen
    neu = np.where(behalten[..., None], arr, GLOVE)
    x0, y0, x1, y1 = RAMP_RECT
    for zeile, faktor in ((0, 1.0), (1, 0.92)):
        for k, fk in enumerate(STUFEN):
            xa, xb = x0 + k * (x1 - x0) // len(STUFEN), x0 + (k + 1) * (x1 - x0) // len(STUFEN)
            neu[y0 + 1 + 5 * zeile: y0 + 6 + 5 * zeile, xa:xb] = np.clip(GLOVE * fk * faktor, 0, 255).round()
    assert (w, h) == (128, 128), (w, h)
    if ring:
        AR.pelz_malen(neu)
        deckel = boden
    else:
        deckel = pelz_deckel(cuff, neu, pivot, a_c, uv_name, voll="--deckel-voll" in a)
    print("MESS farben_neues_bild", len({tuple(p) for p in np.round(neu.reshape(-1, 3))}),
          "davon_aermel", len({tuple(p) for p in np.round(arr[behalten])}))
    png = os.path.join(out, "%s_faust.png" % art)
    img = bpy.data.images.new("%s_faust" % art, w, h)
    img.pixels = np.concatenate([neu / 255.0, np.ones((h, w, 1))], axis=2).ravel()
    img.filepath_raw = png
    img.file_format = "PNG"
    img.save()
    mat = cuff.material_slots[0].material.copy()
    mat.name = "%s_faust" % art
    next(nd for nd in mat.node_tree.nodes if nd.type == "TEX_IMAGE").image = img

    for ob, zeile in ((ob_h, 0), (ob_b, 1)):
        me = ob.data
        nv = von_blender(TB.ecken_normalen(ob))
        lam = np.clip(nv @ licht, -1, 1)
        kn = KNOE if zeile == 0 else np.zeros(len(nv))
        s_ = 0.66 + 0.34 * lam - 1.6 * ao[ob.name] ** 0.9 + 0.55 * kn
        if zeile == 1:
            s_ = 0.60 + 0.34 * lam - 0.55 * ao[ob.name]
        k = np.clip(np.round(s_ * 8 - 0.5), 0, len(STUFEN) - 1)
        layer = me.uv_layers[uv_name] if uv_name in me.uv_layers else me.uv_layers.new(name=uv_name)
        v_c = (y0 + 3 + 5 * zeile + 0.5) / h
        for poly in me.polygons:
            for li in poly.loop_indices:
                u = (x0 + (k[me.loops[li].vertex_index] + 0.5) * (x1 - x0) / len(STUFEN)) / w
                layer.data[li].uv = (u, v_c)
    for ob in (cuff, fore, ob_h, ob_b):
        ob.data.materials.clear()
        ob.data.materials.append(mat)
        for p in ob.data.polygons:
            p.use_smooth = False
    bpy.data.objects.remove(waffe)
    waffe = None
    # Unterarm wie in club_hand.glb (oder mit --gerade um das Gelenk in die Manschettenachse gedreht), dann alles backen
    R_g = rot_zwischen(f_datei, a_c) if "--gerade" in a else np.eye(3)
    if ring:                                             # Unterarm setzt den Bogen der Manschette fort: in Ruhe kein Knick
        if "--gestreckt" in a:
            AR.unterarm_stummel(fore, pivot)
        else:
            AR.unterarm_anfang(fore, pivot, -f_datei)
        R_g = rot_zwischen(-f_datei, e)
    elif "--schulter" in a:    # in Ruhe zeigt der Unterarm zur Schulter; danach fuehrt ihn das Spiel (ForearmTurn) wie heute
        M_r = X @ D_w @ NH.biegung() @ NH.griff_heute(art)
        so = n_(NH.vektor("BladeShoulder") - (np.append(pivot, 1.0) @ M_r)[:3])
        ellbogen = n_(NH.richtung(np.linalg.inv(M_r), so))           # Gelenk -> Ellbogen in den Achsen von club_hand
        R_g = rot_zwischen(-f_datei, ellbogen)
        print("MESS handgelenk_knick_grad", round(math.degrees(math.acos(float(np.clip((f_datei @ R_g) @ a_c, -1, 1))))))
    if "--label" in a:
        label_ablegen(a[a.index("--label") + 1], teile, ob_h, ob_b, cuff, fore, deckel, neu, uv_name)
    baken(fore, lambda P: (P - pivot) @ R_g + pivot_ring, X)
    for ob in (cuff, ob_h, ob_b):
        baken(ob, lambda P: P, X)
    pivot_neu = (np.append(pivot_ring, 1.0) @ X)[:3]
    mund_w = (np.append(mund, 1.0) @ X)[:3]
    vor = set(bpy.data.objects)
    waffe2 = laden(modelle(wname))[teil]
    baken(waffe2, lambda P: P * skala, np.eye(4))
    a_w = n_(NH.richtung(X, a_c))
    print("MESS achse_manschette_waffenraum", [round(float(v), 5) for v in a_w], "mund", [round(float(v), 5) for v in mund_w])
    bpy.context.view_layer.update()
    messen(art, waffe2, cuff, fore, ob_h, ob_b, a_w, mund_w, D_w, boden)
    for o in set(bpy.data.objects) - vor:
        bpy.data.objects.remove(o)
    ursprung(fore, pivot_neu)
    bpy.ops.object.select_all(action="DESELECT")
    for ob in (cuff, ob_h, ob_b):
        ob.select_set(True)
    bpy.context.view_layer.objects.active = cuff
    bpy.ops.object.join()
    cuff.name = "arm_cuff"
    fore.name = "arm_forearm"
    for ob in list(bpy.data.objects):
        if ob not in (cuff, fore):
            bpy.data.objects.remove(ob)
    bpy.ops.object.select_all(action="SELECT")
    glb = os.path.join(out, "%s_faust.glb" % art)
    bpy.ops.export_scene.gltf(filepath=glb, export_format="GLB", use_selection=True, export_yup=True, export_normals=True,
                              export_vertex_color="NONE", export_materials="EXPORT", export_texcoords=True)
    json.dump({"waffe": art, "neigung": neigung, "phi": phi, "griff": griff, "massstab_waffe": skala,
               "ruhe_versatz_waffenraum": D_w.tolist(), "pivot": pivot_neu.tolist()},
              open(os.path.join(out, "haltung_%s.json" % art), "w"), indent=1)
    cuff.data.calc_loop_triangles()
    fore.data.calc_loop_triangles()
    print("MESS dreiecke arm_cuff_mit_faust", len(cuff.data.loop_triangles), "arm_forearm", len(fore.data.loop_triangles))
    print("MESS fertig", glb)


if __name__ == "__main__":
    main()
