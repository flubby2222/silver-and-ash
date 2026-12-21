"""Probestueck #977 Runde 3: Degen-Griff, Arm des Spiels anatomisch gefuehrt, Stoss A3.

  blender --background --python probe.py -- [film]

Teile (blade_hand.glb: arm_cuff, arm_forearm; blade_whole.glb: hilt, sword) bleiben in Form, Groesse und Textur unveraendert; Manschette und
Unterarm werden starr verschoben/gedreht (Achse der Manschette = Handachse), die Hand sitzt mittig in der Manschette. Haltungsrechnung: pose.py,
Bausteine zum Laden/Rendern: szene.py. Die Hand wird in unskalierten Einheiten gepasst (wie klinge_hand.py) und mit 1,8 eingebacken.
"""
import json
import math
import os
import pickle
import subprocess
import sys
import time
T0 = time.time()
HIER = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HIER)
import numpy as np                      # noqa: E402
import bpy                              # noqa: E402
from mathutils import Matrix, Vector    # noqa: E402
import szene as SZ                      # noqa: E402
import pose as PO                       # noqa: E402
ROOT = SZ.WURZEL
BASIS = os.path.dirname(HIER)
sys.path.insert(0, os.path.join(ROOT, "tools", "models"))
sys.path.insert(0, os.path.join(BASIS, "vorlage"))
import hand_bausteine as HB             # noqa: E402
HB.DAUMEN_GLIEDER = 2
import ausruestung_bausteine as AB      # noqa: E402
import textur_bausteine as TB           # noqa: E402
import psx                              # noqa: E402

S = 1.8
K = PO.K_EFF / S
ZC = PO.ZC / S
R_GRIP = 0.0105
STULPE = 0.032
STULPE_WEITE = (0.046, 0.052)
GLOVE = np.array((74, 66, 66), float)
STUFEN = (0.34, 0.48, 0.62, 0.78, 0.94, 1.10, 1.28, 1.50)
LICHT = np.array((0.35, 0.80, -0.50))
RAMP = (0, 28, 64, 36)
TMP = os.path.join(HIER, "tmp")
os.makedirs(TMP, exist_ok=True)
n_ = PO.n_


class NetzK:
    pass


def faust_rechnen():
    X, Y, Zh, W, _ = PO.handachsen()
    Wu = W / S
    w0 = HB.rahmen(np.zeros(3), Y, Zh, spiegeln=False)
    welt = HB.rahmen(Wu, Y, Zh, spiegeln=False)

    def w(P):
        return welt(np.asarray(P, float) * K)
    w.R, w.o, w.spiegeln = welt.R, welt.o, False
    w.zurueck = lambda P: welt.zurueck(P) / K
    o = np.array((0.0, 0.0, ZC)); d = np.array((0.0, 0.0, 1.0))
    abst = lambda P: np.linalg.norm(np.atleast_2d(P)[:, :2], axis=1) - R_GRIP
    ausg = HB.haltung("faust")
    H = HB.anlegen(ausg, abst, w, finger=("zeige", "mittel", "ring", "klein"), luft=0.0045, fassung="key", protokoll=[])
    ol = w.zurueck(o); dl = n_(w.zurueck(o + d) - w.zurueck(o))
    r_l = R_GRIP / K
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
    print("MESS daumen_ziel_rest", round(float(bk), 4), flush=True)
    n = HB.netz(H, "key", stulpe_laenge=STULPE, stulpe_weite=STULPE_WEITE)
    Vh = w(np.array(n.v))
    rel = Vh - o
    rr = np.linalg.norm(rel[:, :2], axis=1)
    frei = R_GRIP + 0.0004
    zu = rr < frei
    print("MESS hochgedrueckt", int(zu.sum()), "max_mm", round(float(np.max(frei - rr[zu])) * 1000, 2) if zu.any() else 0)
    q = rel[:, :2] / np.maximum(rr, 1e-9)[:, None]
    Vh[:, :2] += np.where(zu[:, None], q * (frei - rr)[:, None], 0.0)
    print("MESS faust z-Bereich (file)", round(float(Vh[:, 2].min() * S), 4), round(float(Vh[:, 2].max() * S), 4), flush=True)
    return n, Vh, H


def faust():
    cp = os.path.join(TMP, "faust_%s_%s_%s_%s.pkl" % (PO.K_EFF, PO.ZC, PO.TH, PO.PH))
    if os.path.exists(cp):
        v, f, Vh, H = pickle.load(open(cp, "rb"))
        nn = NetzK(); nn.v, nn.f = v, f
        return nn, Vh, H
    n, Vh, H = faust_rechnen()
    nn = NetzK(); nn.v, nn.f = [tuple(map(float, q)) for q in n.v], [tuple(f) for f in n.f]
    pickle.dump((nn.v, nn.f, Vh, H), open(cp, "wb"))
    return nn, Vh, H


def main():
    film = "film" in sys.argv
    tab = PO.angepasste_tabelle((427.0, 265.0), 0.10, -0.04)
    np.savetxt(os.path.join(HIER, "degen.csv"), tab, fmt="%.8f", delimiter=",", header=",".join(PO.KEYS), comments="")
    n, Vh, H = faust()
    print("MESS zeit faust", round(time.time() - T0), flush=True)
    G = PO.manschette_rahmen()
    T = SZ.laden()
    sword, Psw = T["sword"]; hilt, Phi = T["hilt"]; cuff, Pcu = T["arm_cuff"]; fore, Pfo = T["arm_forearm"]
    # --- Manschette und Unterarm starr verschoben (Mund -> neue Stelle, Achse -> Handachse)
    Rc, M, piv = G["Rc"], G["M"], G["piv"]
    mv = lambda P: M + (P - PO.M_ORIG) @ Rc
    Pcu = mv(Pcu); Pfo = mv(Pfo)
    # Unterarm: Ruheachse = Richtung Drehpunkt -> Schulter (wie das Spiel sie als Ruhe nimmt)
    fern = np.linalg.norm(Pfo - piv, axis=1)
    ende = Pfo[fern > fern.max() - 0.12].mean(0)
    achse = n_(ende - piv)
    d_ruhe = n_(PO.schulter_datei(PO.ruhe()) - piv)
    Rf = SZ.dreh_zeile(achse, d_ruhe)
    Pfo = (Pfo - piv) @ Rf + piv
    print("MESS unterarm achse->schulter grad", round(math.degrees(math.acos(float(np.clip(achse @ d_ruhe, -1, 1)))), 1),
          "laenge", round(float(fern.max()), 3), flush=True)
    # --- Hand (Dateiraum, x1,8) in die Manschette
    nh = type("N", (), {})(); nh.v, nh.f = [tuple(p * S) for p in Vh], n.f
    hand = AB.objekt_aus_netz("hand", nh)
    bpy.context.scene.collection.objects.link(hand) if hand.name not in bpy.context.scene.collection.objects else None
    # Teile in Blender-Koordinaten der Datei setzen (laden hat sie schon dort; cuff/fore neu)
    cuff.data.vertices.foreach_set("co", SZ.zu_blender(Pcu).astype("f").ravel()); cuff.data.update()
    fore.data.vertices.foreach_set("co", SZ.zu_blender(Pfo).astype("f").ravel()); fore.data.update()
    bpy.context.view_layer.update()
    # --- Schattierung der Hand
    Pl = np.array(n.v); Nl = np.zeros_like(Pl)
    for f in n.f:
        q = Pl[list(f)]; fn = np.cross(q[1] - q[0], q[2] - q[0])
        for i in f:
            Nl[i] += fn
    vol = sum(np.dot(Pl[f[0]], np.cross(Pl[f[i]], Pl[f[i + 1]])) for f in n.f for i in range(1, len(f) - 1))
    Nl *= 1.0 if vol > 0 else -1.0
    Nl /= np.maximum(np.linalg.norm(Nl, axis=1, keepdims=True), 1e-12)
    KNOE = HB.knoechel_licht(Pl, Nl, HB.knoechel_punkte(H), (0.0, 0.0, -1.0))
    ao = TB.ao_ecken([sword, hilt, cuff, fore, hand], strahlen=48, weite=0.02 * S, nur=["hand"])
    nv = TB.ecken_normalen(hand)
    ns = np.stack([nv[:, 0], nv[:, 2], -nv[:, 1]], 1)
    lam = np.clip(ns @ n_(LICHT), -1, 1)
    s = 0.78 + 0.34 * lam - 1.3 * ao["hand"] ** 0.9 + 0.55 * KNOE
    k = np.clip(np.round(s * 8 - 0.5), 0, len(STUFEN) - 1)
    print("MESS stufen", np.bincount(k.astype(int), minlength=8), flush=True)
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
    # --- Atlas: Rampe im freien Feld (u 0..64, v 0..48 wird von keinem Teil benutzt)
    im_c = [nd.image for nd in cuff.active_material.node_tree.nodes if nd.type == "TEX_IMAGE"][0]
    im_h = [nd.image for nd in hilt.active_material.node_tree.nodes if nd.type == "TEX_IMAGE"][0]
    wd, ht = im_c.size
    arr = np.array(im_c.pixels[:]).reshape(ht, wd, 4)[..., :3] * 255
    arr_h = np.array(im_h.pixels[:]).reshape(ht, wd, 4)[..., :3] * 255
    print("MESS atlas gleich", bool(np.allclose(arr, arr_h)), flush=True)
    arr[0:48, 0:64] = np.clip(GLOVE * STUFEN[3], 0, 255).round()
    for kk, f in enumerate(STUFEN):
        arr[y0_:y1, x0 + kk * 8: x0 + (kk + 1) * 8] = np.clip(GLOVE * f, 0, 255).round()
    print("MESS farben_gesamt", len({tuple(p) for p in np.round(arr.reshape(-1, 3))}))
    png = os.path.join(HIER, "degen.png")
    img = bpy.data.images.new("degen", wd, ht)
    img.pixels = np.concatenate([arr / 255.0, np.ones((ht, wd, 1))], axis=2).ravel()
    img.filepath_raw = png; img.file_format = "PNG"; img.save(); img.reload()
    mat = psx.export_material("blade", img)
    for ob in (sword, hilt, cuff, fore, hand):
        ob.data.materials.clear(); ob.data.materials.append(mat)
    bpy.ops.object.select_all(action="DESELECT")
    for ob in (cuff, hand):
        ob.select_set(True)
    bpy.context.view_layer.objects.active = cuff
    bpy.ops.object.join()
    cuff.name = "arm_cuff"
    for p in cuff.data.polygons:
        p.use_smooth = False
    Pcu = SZ.aus_blender(np.array([tuple(v.co) for v in cuff.data.vertices]))
    anz = {o.name: sum(len(p.vertices) - 2 for p in o.data.polygons) for o in (sword, hilt, cuff, fore)}
    print("MESS dreiecke", anz, flush=True)
    # --- Messung: Handgelenk, Spitze, Arm-Ende
    Pcu_ = Pcu
    teile = {"sword": (sword, Psw), "hilt": (hilt, Phi), "arm_cuff": (cuff, Pcu_), "arm_forearm": (fore, Pfo)}
    spitze = Psw[Psw[:, 2] > Psw[:, 2].max() - 1e-4].mean(0)
    mess = []
    zeilen = []
    for i, row in enumerate(tab):
        m = PO.matrix(row); R = m[:3, :3]; t = m[3, :3]
        dpose = n_(PO.schulter_datei(row) - piv)
        Turn = SZ.dreh_zeile(d_ruhe, dpose)
        lat, fl, ges = PO.winkel(row, G["X"], G["Y"], G["Z"], piv)
        px, tp = PO.spitze_px(row)
        Pf = ((Pfo - piv) @ Turn + piv) @ R + t
        zeilen.append(Turn)
        fe = fern > fern.max() - 0.12
        ep = SZ.projizieren(Pf[fe])
        innen = (Pf[fe][:, 2] > 0.005) & (ep[:, 0] >= 0) & (ep[:, 0] <= 854) & (ep[:, 1] >= 0) & (ep[:, 1] <= 480)
        zmin = min(Pf[:, 2].min(), (Pcu @ R + t)[:, 2].min(), (Phi @ R + t)[:, 2].min())
        mess.append((lat, fl, ges, px, int(innen.sum()), zmin))
    for i in (0, 40, 80):
        print("MESS tick", i // 10, "lat %.1f fl %.1f ges %.1f" % mess[i][:3], "spitze", np.round(mess[i][3], 1), "armende sichtbar", mess[i][4], "zmin %.3f" % mess[i][5])
    lw = max(abs(m_[0]) for m_ in mess); fw = max(abs(m_[1]) for m_ in mess)
    print("MESS wrist max lat %.1f max flex %.1f" % (lw, fw), "armende max sichtbar", max(m_[4] for m_ in mess), "zmin min %.4f" % min(m_[5] for m_ in mess), flush=True)
    json.dump({"lat_max": lw, "flex_max": fw, "ges_max": max(m_[2] for m_ in mess), "ruhe": mess[0][:3], "tick4": mess[40][:3], "tick8": mess[80][:3],
               "spitze8": list(map(float, mess[80][3])), "armende_sichtbar": max(m_[4] for m_ in mess), "zmin": min(m_[5] for m_ in mess), "dreiecke": anz,
               "piv": piv.tolist(), "TH": PO.TH, "PH": PO.PH},
              open(os.path.join(TMP, "mess.json"), "w"), indent=1)
    # --- Rendern
    sc, cam = SZ.einrichten()
    ob_list = {"sword": sword, "hilt": hilt, "arm_cuff": cuff, "arm_forearm": fore}

    def stelle(i):
        m = PO.matrix(tab[i]) if np.ndim(i) == 0 else None
        R, t = m[:3, :3], m[3, :3]
        for nme, (o, P) in teile.items():
            if nme == "arm_forearm":
                Pc = ((P - piv) @ zeilen[i] + piv) @ R + t
            else:
                Pc = P @ R + t
            SZ.setzen(o, Pc)

    def render(pfad):
        sc.render.filepath = pfad
        bpy.ops.render.render(write_still=True)

    cam.data.type = "PERSP"; cam.data.angle_y = math.radians(SZ.FOV)
    sc.render.resolution_x, sc.render.resolution_y = SZ.W, SZ.H
    cam.rotation_mode = "XYZ"; cam.location = (0, 0, 0); cam.rotation_euler = (math.pi / 2, 0, 0)
    for i in (0, 40, 80):
        stelle(i)
        p = os.path.join(HIER, "tick%d.png" % (i // 10))
        render(p); SZ.fadenkreuz(p)
    subprocess.run(["ffmpeg", "-loglevel", "error", "-y", "-i", os.path.join(HIER, "tick0.png"), "-i", os.path.join(BASIS, "bilder", "axt_referenz.png"),
                    "-filter_complex", "hstack", "-frames:v", "1", os.path.join(HIER, "vergleich.png")], check=True)
    if film:
        fd = os.path.join(HIER, "film"); os.makedirs(fd, exist_ok=True)
        for j in range(68):
            stelle(round(2.5 * j))
            p = os.path.join(TMP, "f%03d.png" % j)
            render(p); SZ.fadenkreuz(p)
        subprocess.run(["ffmpeg", "-loglevel", "error", "-y", "-framerate", "60", "-i", os.path.join(TMP, "f%03d.png"), "-filter_complex",
                        "[0:v]split=2[a][b];[a]select=not(mod(n\\,4)),setpts=N/60/TB,tpad=start_mode=clone:start=24:stop_mode=clone:stop=24[r];"
                        "[r][b]concat=n=2:v=1:a=0,fps=60,format=yuv420p", "-c:v", "libx264", "-crf", "15", os.path.join(fd, "stoss.mp4")], check=True)
        for j in range(68):
            os.remove(os.path.join(TMP, "f%03d.png" % j))
    # --- Ansichten (Ruhe bzw. Tick 8), orthogonal, Kameraraum -> Blender (x, z, y)
    cam.data.type = "ORTHO"; cam.data.clip_start = 0.01; cam.data.clip_end = 20
    sc.render.resolution_x, sc.render.resolution_y = 1000, 620
    stelle(0)
    for name, d, ctr, sk, up in [("seite", (1, 0, 0), (-0.15, -0.30, 0.22), 1.9, None), ("oben", (0, 0, 1), (-0.18, -0.20, 0.22), 1.9, None),
                                 ("nah", (-0.8, 0.45, 0.35), (-0.11, -0.095, 0.19), 0.42, None)]:
        c = Vector((ctr[0], ctr[2], ctr[1])); dv = Vector((d[0], d[2], d[1])).normalized()
        cam.data.ortho_scale = sk
        cam.location = c + dv * 3
        cam.rotation_euler = (-dv).to_track_quat("-Z", "Y").to_euler()
        render(os.path.join(HIER, name + ".png"))
    print("MESS fertig", round(time.time() - T0), flush=True)
    # --- Export: Teile in Dateiraum, Unterarm um den Drehpunkt (Knoten = Drehpunkt)
    for nme, (o, P) in teile.items():
        if nme == "arm_forearm":
            o.data.vertices.foreach_set("co", SZ.zu_blender(P - piv).astype("f").ravel()); o.data.update()
            o.location = Vector(SZ.zu_blender(piv))
        else:
            o.data.vertices.foreach_set("co", SZ.zu_blender(P).astype("f").ravel()); o.data.update()
    bpy.data.objects.remove(cam)
    psx.export_glb([sword, hilt, cuff, fore], os.path.join(HIER, "degen.glb"))
    json.dump({"pivot": [float(c) for c in piv]}, open(os.path.join(HIER, "drehpunkt.json"), "w"))


main()
