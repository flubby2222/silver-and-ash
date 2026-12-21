"""Probestueck Issue #977: Standardklinge mit Faust am Griff (Hand wie bei der Axt, #1064).

  blender --background --python klinge_hand.py -- <variante H1|H2> <ausgabeordner>

H1 = feste Faust, Daumen ueber den Fingern um den Griff (Axt-Art). H2 = lockerer Griff, Daumen liegt gestreckt oben auf dem Griff.
Griff, Parierstange und Klinge (blade.glb, Knoten "sword") bleiben unveraendert. Neu: kurze Manschette (arm_cuff, mit der Hand
in einem Teil), Unterarm (arm_forearm) mit neuem Drehpunkt. Alles wird im Dateiraum der Klinge (ungeskaliert, Meter) gerechnet
und mit 1,8 in die Datei gebacken. Messwerte: Zeilen mit MESS.
"""
import math
import os
import sys
import time
T0 = time.time()

import bpy
import numpy as np
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "tools", "models"))
sys.path.insert(0, os.path.join(HERE, "vorlage"))
import hand_bausteine as HB            # noqa: E402
HB.DAUMEN_GLIEDER = 2
import daumen_stiel as DS              # noqa: E402
import ausruestung_bausteine as AB     # noqa: E402
import textur_bausteine as TB          # noqa: E402
import arm as ARM                      # noqa: E402
import psx                             # noqa: E402
from psx import V, Part, tube, rects_from_pixels, export_material  # noqa: E402

S = 1.8
K = float(os.environ.get("KH_K", "0.48"))        # Handgroesse gegenueber der natuerlichen Hand
STULPE = 0.022                                   # Handschuhschaft (natuerlich)
R_GRIP = 0.0102
ZC = float(os.environ.get("KH_ZC", "-0.0225"))   # Stelle am Griff (Mitte der Faust), Dateiraum
NEIG = math.radians(15)
RECTS = {"glove": (0, 16, 64, 48), "blade": (0, 64, 128, 128), "silver": (0, 48, 64, 64), "grip": (64, 48, 128, 64),
         "cuff": (0, 0, 64, 16), "sleeve": (64, 0, 128, 48)}
UV = rects_from_pixels(RECTS, 128)
GLOVE = np.array((74, 66, 66), float)
STUFEN = (0.34, 0.48, 0.62, 0.78, 0.94, 1.10, 1.28, 1.50)
LICHT = np.array((0.35, 0.80, -0.50))           # Dateiraum: oben, Kamera-links, zur Kamera hin
RAMP = (0, 28, 64, 36)


def n_(v):
    v = np.asarray(v, float)
    return v / np.linalg.norm(v)


def rahmen_achsen(dx=-0.32, dy=0.95):
    sn = math.sin(NEIG)
    a = math.sqrt(1 - sn * sn) / math.hypot(dx, dy)
    Y = np.array((a * dx, a * dy, sn))
    X = (np.array((0, 0, 1.0)) - sn * Y) / math.cos(NEIG)
    Z = np.cross(X, Y)
    return Y, Z


class NetzK:
    pass


def faust(variante):
    import pickle
    cp = os.path.join(HERE, 'tmp', 'faust_%s_%s_%s.pkl' % (variante, K, ZC))
    if os.path.exists(cp):
        nv_, nf_, Vh_, H_, Y_, y0_ = pickle.load(open(cp, 'rb'))
        nn = NetzK(); nn.v, nn.f = nv_, nf_
        return (nn, Vh_, None, H_, Y_, y0_)
    erg = faust_rechnen(variante)
    n_, Vh_, w_, H_, Y_, y0_ = erg
    nn = NetzK(); nn.v, nn.f = [tuple(map(float, q)) for q in n_.v], [tuple(f) for f in n_.f]
    pickle.dump((nn.v, nn.f, Vh_, H_, Y_, y0_), open(cp, 'wb'))
    return (nn, Vh_, None, H_, Y_, y0_)


def faust_rechnen(variante):
    Y, Z = rahmen_achsen()
    w0 = HB.rahmen(np.zeros(3), Y, Z, spiegeln=False)
    pg = np.array((0.0, 0.065, 0.05)) * K
    off = w0(pg)
    W = np.array((-off[0], -off[1], ZC - off[2]))
    def welt_k(P):
        return w0(np.asarray(P, float) * K) + W
    welt = HB.rahmen(W, Y, Z, spiegeln=False)
    def w(P):
        return welt(np.asarray(P, float) * K)
    w.R, w.o, w.spiegeln = welt.R, welt.o, False
    w.zurueck = lambda P: welt.zurueck(P) / K
    o = np.array((0.0, 0.0, ZC)); d = np.array((0.0, 0.0, 1.0))
    abst = lambda P: np.linalg.norm(np.atleast_2d(P)[:, :2], axis=1) - R_GRIP
    print("MESS achsen Y", np.round(Y, 3), "Z", np.round(Z, 3), "handgelenk", np.round(W, 4))
    luft = 0.0015 if variante == "H1" else 0.0045
    ausg = HB.haltung("faust")
    prot = []
    H = HB.anlegen(ausg, abst, w, finger=("zeige", "mittel", "ring", "klein"), luft=luft, fassung="key", protokoll=prot)
    ol = w.zurueck(o); dl = n_(w.zurueck(o + d) - w.zurueck(o))
    r_l = R_GRIP / K
    if variante == "H1":
        cam = np.asarray(ol, float) + np.array((0.0, 0.0, 1.0))
        H, rep = DS.daumen_um_stiel(H, ol, dl, r_l, cam=cam, laenge_max=1.15, kamera_gewicht=0.01, cmc_max=0.010, versuche=160,
                                    seed=7, umfang_ziel=130.0, protokoll=[])
        print("MESS daumen_stiel", rep)
    else:
        # Daumen liegt gestreckt oben auf dem Griff entlang zur Klingenseite (Zeigefingerseite)
        n_aussen = np.array((0.0, 0.0, 1.0)); n_aussen = n_(n_aussen - dl * (n_aussen @ dl))
        ep = float(os.environ.get("KH_DAUMEN_E", "0.0125"))
        best, bk = None, 1e9
        for s0 in (-0.004, 0.0, 0.006):
            ziele = [ol + dl * (s0 + 0.020) + n_aussen * (r_l + ep), ol + dl * (s0 + 0.046) + n_aussen * (r_l + ep)]
            for ab in (10, 40, 70):
                for geg in (0, 30, 60):
                    for dr in (-20, 30, 80):
                        Hs = dict(H); Hs["daumen"] = (ab, geg, dr, 15, 10)
                        Hs, k = HB.daumen_zielen(Hs, ziele, nach_welt=w, abstand=abst, mit_ballen=True, ruhe=0.02, grob=False,
                                                 luft=0.0008, strafe=8.0)
                        if k < bk:
                            best, bk = Hs, k
        H = best
        print("MESS daumen_ziel_rest", round(float(bk), 4))
    teile = []
    orig = HB._schlauch
    def spur(m, *a, **k):
        v0 = len(m.v); orig(m, *a, **k); teile.append((v0, len(m.v)))
    HB._schlauch = spur
    n = HB.netz(H, "key", stulpe_laenge=STULPE)
    HB._schlauch = orig
    Vh = w(np.array(n.v))
    rel = Vh - o
    rr = np.linalg.norm(rel[:, :2], axis=1)
    frei = R_GRIP + 0.0004
    zu = rr < frei
    print("MESS hochgedrueckt", int(zu.sum()), "max_mm", round(float(np.max(frei - rr[zu])) * 1000, 2) if zu.any() else 0)
    q = rel[:, :2] / np.maximum(rr, 1e-9)[:, None]
    Vh[:, :2] += np.where(zu[:, None], q * (frei - rr)[:, None], 0.0)
    print("MESS faust z-Bereich", round(float(Vh[:, 2].min()), 4), round(float(Vh[:, 2].max()), 4),
          "handbreite_mm", round(float(np.ptp(np.array(n.v)[np.array(n.v)[:, 1] > 0][:, 0]) * K * 1000), 1))
    y0 = w(np.array((0.0, -STULPE, 0.0)))
    return n, Vh, w, H, Y, y0


def cuff_teil(path, UVr):
    """Wie arm.build_cuff_k, mit eigenen Radien (kuerzer, der Mund passt zum Handgelenk)."""
    m = lambda p: V(*p)
    radii = [0.029, 0.029, 0.029, 0.031]
    part = Part("arm_cuff", (0, 0, 0), UVr, parent="sword")
    pts = [m(p) for p in path][::-1]
    rad = [(r,) * 3 for r in radii][::-1]
    n = len(pts)
    mods = lambda i, k: (1.0 if k % 2 == 0 else 0.8) if i >= n - 3 else 1.0     # noqa: E731
    part.loft(tube(pts, rad, 12, ref_up=V(1, 0, 0), mods=mods), "sleeve", cap_start=True, cap_end=True)
    u0, u1 = part.rects["sleeve"][0], part.rects["sleeve"][2]
    def fn(face, v0, v1):
        for loop in face.loops:
            uv = loop[part.uv].uv
            fr = (uv[1] - v0) / (v1 - v0)
            if len(face.loops) == 3:
                uv[0], uv[1] = (u0 + u1) / 2, v0 + (v1 - v0) * ARM.DARK_V
            else:
                uv[1] = v0 + (v1 - v0) * (0.5 + 0.5 * fr)
    ARM._patch_uv(part, "sleeve", fn)
    return part


def main():
    a = sys.argv[sys.argv.index("--") + 1:]
    variante, out = a[0], a[1]
    os.makedirs(out, exist_ok=True)
    n, Vh, w, H, Y, y0 = faust(variante)
    print('MESS zeit faust', round(time.time() - T0), flush=True)
    # Manschette: Mund (Deckel) knapp hinter dem Ende des Handschuhschafts, dann entlang -Y, Ende = neuer Drehpunkt
    M0 = y0 - Y * 0.0008
    p0, p1, p2 = M0, M0 - Y * 0.014, M0 - Y * 0.028
    piv = p2 - Y * 0.012
    for _ in range(3):
        ax = np.array(ARM._sim.rest_axis("blade", tuple(piv * S)))
        piv = p2 + ax * 0.012
    path = [tuple(p0), tuple(p1), tuple(p2), tuple(piv)]
    print("MESS drehpunkt_neu", np.round(piv, 4), "alt", (0.035, -0.020, -0.070), "ruheachse", np.round(ax, 3))
    ARM._k_cuff_path = lambda weapon: path
    bpy.ops.wm.read_factory_settings(use_empty=True)
    coll = bpy.data.collections.new("K"); bpy.context.scene.collection.children.link(coll)
    bpy.ops.import_scene.gltf(filepath=os.path.join(ROOT, "assets", "models", "blade.glb"))
    sword = bpy.data.objects["sword"]
    quelle = bpy.data.images.load(os.path.join(ROOT, "assets", "models", "blade.png"))
    mat0 = sword.data.materials[0]
    cuffp = cuff_teil(path, UV)
    cuff = cuffp.build(coll, mat0, smooth=True)
    fore = ARM.build_forearm_k("blade", UV).build(coll, mat0, smooth=True)
    for ob in (cuff, fore):
        ob.data.transform(Matrix.Scale(S, 4))
        ob.location = ob.location * S
    cuff.location = Vector((0, 0, 0))
    # Hand-Objekt (Dateiraum x S)
    nh = type("N", (), {})()
    nh.v, nh.f = [tuple(p * S) for p in Vh], n.f
    hand = AB.objekt_aus_netz("hand", nh)
    coll.objects.link(hand) if hand.name not in coll.objects else None
    bpy.context.view_layer.update()
    # Knoechel-Lichtkanten
    Pl = np.array(n.v); Nl = np.zeros_like(Pl)
    for f in n.f:
        q = Pl[list(f)]; fn = np.cross(q[1] - q[0], q[2] - q[0])
        for i in f:
            Nl[i] += fn
    vol = sum(np.dot(Pl[f[0]], np.cross(Pl[f[i]], Pl[f[i + 1]])) for f in n.f for i in range(1, len(f) - 1))
    Nl *= 1.0 if vol > 0 else -1.0
    Nl /= np.maximum(np.linalg.norm(Nl, axis=1, keepdims=True), 1e-12)
    KNOE = HB.knoechel_licht(Pl, Nl, HB.knoechel_punkte(H), (0.0, 0.0, -1.0))
    ao = TB.ao_ecken([sword, cuff, fore, hand], strahlen=48, weite=0.02 * S, nur=["hand"])
    print('MESS zeit ao', round(time.time() - T0), flush=True)
    nv = TB.ecken_normalen(hand)
    ns = np.stack([nv[:, 0], nv[:, 2], -nv[:, 1]], 1)               # Blender -> Dateiraum
    lam = np.clip(ns @ n_(LICHT), -1, 1)
    s = 0.78 + 0.34 * lam - 1.3 * ao["hand"] ** 0.9 + 0.55 * KNOE
    k = np.clip(np.round(s * 8 - 0.5), 0, len(STUFEN) - 1)
    print("MESS schattierung ao", np.round(np.percentile(ao["hand"], [0, 25, 50, 75, 100]), 2), "lam", np.round(np.percentile(lam, [0, 50, 100]), 2), "knoe", np.round(np.percentile(KNOE, [0, 50, 100]), 2), "stufen", np.bincount(k.astype(int), minlength=8))
    uvn = cuff.data.uv_layers[0].name
    me = hand.data
    while len(me.uv_layers):
        me.uv_layers.remove(me.uv_layers[0])
    layer = me.uv_layers.new(name=uvn)
    x0, y0_, x1, y1 = RAMP
    v_c = (y0_ + 4 + 0.5) / 128.0
    for poly in me.polygons:
        for li in poly.loop_indices:
            vi = me.loops[li].vertex_index
            layer.data[li].uv = ((x0 + (k[vi] + 0.5) * (x1 - x0) / len(STUFEN)) / 128.0, v_c)
    # Atlas: Rampe im freien Feld (Handschuh-Rechteck, vorher unbenutzt)
    wd, ht = quelle.size
    arr = np.array(quelle.pixels[:]).reshape(ht, wd, 4)[..., :3] * 255
    arr[0:48, 0:64] = np.clip(GLOVE * STUFEN[3], 0, 255).round()     # alte Handschuh-/Manschetten-Felder (ungenutzt) frei machen
    for kk, f in enumerate(STUFEN):
        arr[y0_:y1, x0 + kk * 8: x0 + (kk + 1) * 8] = np.clip(GLOVE * f, 0, 255).round()
    print("MESS farben_gesamt", len({tuple(p) for p in np.round(arr.reshape(-1, 3))}))
    png = os.path.abspath(os.path.join(out, "klinge_hand_%s.png" % variante))
    img = bpy.data.images.new("klinge_hand", wd, ht)
    img.pixels = np.concatenate([arr / 255.0, np.ones((ht, wd, 1))], axis=2).ravel()
    img.filepath_raw = png; img.file_format = "PNG"; img.save(); img.reload()
    mat = export_material("blade", img)
    for ob in (sword, cuff, fore, hand):
        ob.data.materials.clear(); ob.data.materials.append(mat)
    # Hand in die Manschette einfuegen (starr an der Waffe)
    bpy.ops.object.select_all(action="DESELECT")
    for ob in (cuff, hand):
        ob.select_set(True)
    bpy.context.view_layer.objects.active = cuff
    bpy.ops.object.join()
    cuff.name = "arm_cuff"
    for p in cuff.data.polygons:
        p.use_smooth = False
    ANZ = {ob.name: sum(len(p.vertices) - 2 for p in ob.data.polygons) for ob in (sword, cuff, fore)}
    print("MESS dreiecke", ANZ, "hand", sum(len(f) - 2 for f in n.f))
    glb = os.path.join(out, "klinge_hand_%s.glb" % variante)
    psx.export_glb([sword, cuff, fore], glb)
    import json
    json.dump({"pivot": [float(c) * S for c in piv], "pivot_ungeskaliert": [float(c) for c in piv]}, open(os.path.join(out, "drehpunkt_%s.json" % variante), "w"))
    print("MESS fertig", glb)


main()
