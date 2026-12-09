"""Probestueck Issue #1064: Axt mit geschlossener Faust um den Stiel.

Die Faust (mit Handschuhschaft und Bruecke bis in die Manschette) steckt in der Axt-Datei, weil nur die Axt der Ruhe-
Drehung folgt (Anheben 90 Grad, Vorschieben 0,20 m); Manschette und Unterarm (club_hand.glb) bleiben am Griffpunkt.
Die Lage der Faust wird aus der Pose-Mathematik des Spiels gerechnet (tools/models/axt_haltung.py).

Aufruf (aus dem Repository-Wurzelverzeichnis):
  blender --background --python design/proben/grafik/axt-faust-1064/axt_faust.py -- <variante> <ausgabeordner>
Varianten (je Schritt genau eine Sache anders: A -> B das Handgelenk, A -> C die Stelle am Stiel; alle Faeuste sitzen zum Stielende hin verschoben, damit die Bruecke die Manschette nicht schneidet):
  A  Handgelenk zielt vom Manschettenmund auf den Griffpunkt (die Hand sitzt am Stiel, der Schaft knickt leicht)
  B  Handgelenk liegt gerade in der Manschettenachse (der Stiel steht seitlich davor)
  C  wie A, aber die Faust sitzt 20 mm weiter zum Stielende hin (-40 statt -20 mm vom Stiel-Ursprung)
Ergebnis: axt_faust_<variante>.glb und .png, dazu Messwerte auf der Konsole (Zeilen mit MESS).
"""
import json
import math
import os
import sys

import bpy
import numpy as np

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "tools", "models"))
import axt_haltung as AH            # noqa: E402
import hand_bausteine as HB         # noqa: E402
import ausruestung_bausteine as AB  # noqa: E402
import figur_bausteine as FB        # noqa: E402
import textur_bausteine as TB       # noqa: E402

S = 1.8                              # Dateimassstab: Meter -> Aermel-Datei
SPIEGEL = os.environ.get("AXT_SPIEGEL", "1") == "1"   # Daumenseite: gespiegelte Hand (Pfeil der Stielneigung, siehe Bericht)
K_HAND = float(os.environ.get("AXT_K", "0.80"))   # Handgroesse gegenueber der natuerlichen Handschuhhand (Runde 1 = 1.0)
STULPE = float(os.environ.get("AXT_STULPE", "0.022"))   # Laenge des Handschuhschafts (natuerliche Hand, Meter)
FASSUNG = "key"                      # "spiel" (um 280 Dreiecke) oder "key" (um 450)
RAMP_RECT = (64, 80, 128, 104)       # freies Feld im Atlas der Axt (x0, y0, x1, y1; y von unten)
GLOVE = np.array((74, 66, 66), float)   # Handschuh der Aermel-Familie (arm.py GLOVE2)
STUFEN = (0.34, 0.48, 0.62, 0.78, 0.94, 1.10, 1.28, 1.50)
LICHT = np.array((-0.35, 0.80, 0.50))   # Licht von oben vorn (Aermel-Datei-Achsen)


def args():
    a = sys.argv[sys.argv.index("--") + 1:]
    return a[0], a[1]


def stiel_linie(M):
    """Stiel in Metern im Aermel-Raum: (Punkt, Richtung)."""
    o = AH.punkt(M, (0, 0, 0)) / S
    d = AH.richtung(M, (0, 0, 1))
    return o, d / np.linalg.norm(d)


def skaliert(welt, k):
    """Rahmen einer um k verkleinerten Hand: lokale (natuerliche) Punkte werden mit k multipliziert, dann in die Welt gebracht."""
    def w(P):
        return welt(np.asarray(P, float) * k)
    w.R, w.o, w.spiegeln = welt.R, welt.o, welt.spiegeln
    w.zurueck = lambda P: welt.zurueck(P) / k
    return w


def faust_bauen(variante, M):
    """Netze (Hand, Bruecke) in Metern im Aermel-Raum und Messwerte."""
    o, d = stiel_linie(M)
    r = 0.0094
    abst = lambda P: np.linalg.norm(np.cross(np.atleast_2d(P) - o, d), axis=1) - r
    gerade = False
    verschub = float(os.environ.get("AXT_VERSCHUB", "0.035"))
    # Seit #1097 steht der Stiel in der Manschettenachse. Die Hand greift quer: Knoechel vom Betrachter weg, Handflaeche zur Bildmitte.
    Hinv = np.linalg.inv(AH.huelle_nach_kamera(0.0))
    vor, rechts = HB._n(AH.richtung(Hinv, (0, 0, 1))), HB._n(AH.richtung(Hinv, (1, 0, 0)))
    a = math.radians(float(os.environ.get("AXT_BLICK", "0")))
    ziel = vor * math.cos(a) + rechts * math.sin(a)
    quer = HB._n(ziel - d * (d @ ziel))
    w = math.radians(float(os.environ.get("AXT_NEIGUNG", "30")))   # Handgelenk tiefer als die Knoechel: es zielt in den Manschettenmund
    distal = quer * math.cos(w) + d * math.sin(w)
    dz = d - distal * (d @ distal)
    print("MESS stiel_neigung_zu_distal_grad", round(math.degrees(math.asin(float(d @ distal))), 1), "d", np.round(d, 3), "distal", np.round(distal, 3))
    xl = HB._n(dz)
    zl = np.cross(xl, distal)
    if zl @ (rechts * math.cos(a) - vor * math.sin(a)) < 0:
        zl = -zl
    global SPIEGEL                                    # Daumenseite (lokal +x) zur Klinge: "Daumen oben" (Urteil vom 2026-12-09)
    SPIEGEL = bool(HB.rahmen(np.zeros(3), distal, zl, spiegeln=False).R[:, 0] @ d < 0)
    print("MESS spiegeln", SPIEGEL)
    welt = skaliert(HB.rahmen(np.zeros(3), distal, zl, spiegeln=SPIEGEL), K_HAND)
    def bauen(pg, roll):
        c, sn = math.cos(roll), math.sin(roll)
        zr = zl * c + xl * sn                         # Hand um die Handachse gerollt
        w0 = skaliert(HB.rahmen(np.zeros(3), distal, zr, spiegeln=SPIEGEL), K_HAND)
        W = (o + d * verschub) - w0(pg) + w0(np.zeros(3))
        if gerade:
            W = np.array((0.0, 0.0, W[2]))
        welt = skaliert(HB.rahmen(W, distal, zr, spiegeln=SPIEGEL), K_HAND)
        prot = []
        finger = ("zeige", "mittel", "ring", "klein")
        H = HB.anlegen(HB.haltung("faust"), abst, welt, finger=finger, luft=0.0015, fassung=FASSUNG, protokoll=prot)
        # Daumen um den Stiel: Endgelenk und Kuppe liegen aussen auf den Mittelgliedern von Zeige- und Mittelfinger (Urteil 2026-12-09)
        ol, dl = welt.zurueck(o), HB._n(welt.zurueck(o + d) - welt.zurueck(o))
        def aussen(name):
            pts, _ = HB.finger_kette(name, H)
            m = 0.5 * (pts[1] + pts[2])
            q = (m - ol) - dl * ((m - ol) @ dl)
            return m + HB._n(q) * float(os.environ.get("AXT_DAUMEN_AUF", "0.017"))
        H, rest = HB.daumen_zielen(H, [aussen("zeige"), aussen("mittel")], nach_welt=welt, abstand=abst, mit_ballen=True, ruhe=0.02)
        prot.append(("daumen", tuple(round(float(x), 1) for x in H["daumen"]), "rest", round(float(rest), 4)))
        n = HB.netz(H, FASSUNG, stulpe_laenge=STULPE)
        Vh = welt(np.array(n.v))
        return n, Vh, welt, W, H, prot
    if os.environ.get("AXT_PG"):
        kand = [(tuple(map(float, os.environ["AXT_PG"].split(","))), math.radians(float(os.environ.get("AXT_ROLL", "0"))))]
    else:
        kand = [((0.0, y, z), math.radians(r)) for y in (0.060, 0.070, 0.080) for z in (0.026, 0.033, 0.040) for r in (-20, 0, 20)]
    besten = None
    for (pgt, roll) in kand:
        n, Vh, welt, W, H, prot = bauen(np.array(pgt), roll)
        m = float(np.sum(np.minimum(abst(Vh), 0.0))) * 1000
        print("SUCHE pg", pgt, "roll", round(math.degrees(roll)), "min_mm", round(m, 2), flush=True)
        if besten is None or m > besten[0]:
            besten = (m, pgt, roll, n, Vh, welt, W, H, prot)
    m, pgt, roll, n, Vh, welt, W, H, prot = besten
    print("MESS gewaehlt pg", pgt, "roll_grad", round(math.degrees(roll)), "haltung", prot)
    # Finger, die am Anschlag noch im Stiel stecken, werden auf die Stieloberflaeche gedrueckt (flach am Griff, wie im Griff)
    frei = float(os.environ.get("AXT_FREI", "0.0004"))
    rel = Vh - o
    q = rel - np.outer(rel @ d, d)
    rr = np.linalg.norm(q, axis=1)
    zu = rr < 0.0094 + frei
    print("MESS hochgedrueckt_punkte", int(zu.sum()), "max_mm", round(float(np.max(0.0094 + frei - rr[zu])) * 1000, 2) if zu.any() else 0.0)
    Vh = Vh + np.where(zu[:, None], q / np.maximum(rr, 1e-9)[:, None] * (0.0094 + frei - rr)[:, None], 0.0)
    if SPIEGEL:                                       # Spiegeln dreht den Umlaufsinn der Flaechen
        n.f = [tuple(reversed(f)) for f in n.f]
    y0 = welt(np.array((0.0, -STULPE, 0.0)))        # Ende des Handschuhschafts (Handgelenkraum -> Aermel-Raum)
    return n, Vh, welt, W, o, d, abst, y0, H


def main():
    variante, out = args()
    os.makedirs(out, exist_ok=True)
    M = AH.axt_im_huellenraum(0.0)
    Minv = np.linalg.inv(M)
    n, Vh, welt, W, o, d, abst, y0, H = faust_bauen(variante, M)
    print("MESS handgelenk_m", np.round(W, 4), "abstand_manschette_m", round(float(np.linalg.norm(W)), 4))
    # Bruecke: Ringe vom Manschettenmund (innen) zum Ende des Schafts
    # Der Schaft taucht in den Manschettenmund: die Bruecke ist so schmal wie das Handgelenk und endet in der Manschette.
    z_ = np.array((0.0, 0.0, 1.0))
    ende = y0
    seit = ende - z_ * (ende @ z_)
    tief = float(os.environ.get("AXT_TIEF", "0.030"))
    start = seit / max(np.linalg.norm(seit), 1e-9) * min(np.linalg.norm(seit), float(os.environ.get("AXT_MUND", "0.013"))) - z_ * tief
    t = (ende - start) / np.linalg.norm(ende - start)
    tw = welt.R[:, 1] / np.linalg.norm(welt.R[:, 1])
    hw, ht = 0.034 * K_HAND, 0.026 * K_HAND
    p1 = start + z_ * float(os.environ.get("AXT_GERADE", "0.028"))   # erst gerade aus dem Mund, am Kragen vorbei (Regel 30), dann zur Hand
    t1 = (ende - p1) / np.linalg.norm(ende - p1)
    pfad = ((start, z_, hw * 1.05, ht * 1.05), (p1, (z_ + t1) / np.linalg.norm(z_ + t1), hw * 1.03, ht * 1.03), (ende, (t1 + tw) / np.linalg.norm(t1 + tw), hw, ht))
    ringe = []
    for c, tk, hw, ht in pfad:
        uk = np.cross(tk, welt.R[:, 2])
        uk /= np.linalg.norm(uk)
        vk = np.cross(tk, uk)
        ringe.append(np.array([c + uk * hw * np.cos(2 * np.pi * (i + 0.5) / 8) + vk * ht * np.sin(2 * np.pi * (i + 0.5) / 8)
                               for i in range(8)]))
    br = HB.Netz()
    HB._schlauch(br, ringe, None, boden=True, deckel=True)
    # in Axt-Datei-Achsen
    def zur_axt(P):
        P = np.asarray(P, float) * S
        return (np.c_[P, np.ones(len(P))] @ Minv)[:, :3]
    dh = abst(Vh)
    Pn = np.array(n.v) * K_HAND                       # lokale Handachsen, Meter (Mittelhand + Finger + Daumen, ohne Schaft: y > 0)
    hand = Pn[Pn[:, 1] > 0.0]
    breite = float(hand[:, 0].max() - hand[:, 0].min())
    knoechel = Pn[(Pn[:, 1] > 0.05 * K_HAND) & (Pn[:, 1] < 0.095 * K_HAND)]
    entlang = (Vh - o) @ d
    quer = np.linalg.norm(np.cross(Vh - o, d), axis=1)
    print("MESS k_hand", K_HAND, "handbreite_mm", round(breite * 1000, 1), "fausthoehe_entlang_stiel_mm",
          round(float(entlang[Pn[:, 1] > 0.0].max() - entlang[Pn[:, 1] > 0.0].min()) * 1000, 1), "faust_quer_max_mm",
          round(float(quer[Pn[:, 1] > 0.0].max()) * 1000, 1), "stiel_durchmesser_mm", round(2 * 0.0094 * 1000, 1),
          "manschette_breite_mm", 70, "gesamt_entlang_mm", round(float(entlang.max() - entlang.min()) * 1000, 1))
    for i in np.argsort(dh)[:4]:
        print("MESS  tiefster_punkt_lokal_nat_mm", np.round(np.array(n.v)[i] * 1000, 1), "abstand_mm", round(float(dh[i]) * 1000, 2))
    print("MESS faust_stiel_abstand_min_mm", round(float(dh.min()) * 1000, 2), "(<0 = Eckpunkt im Stiel)")
    for sw in (0.0, 0.5, 1.0):                        # wohin wandert der Bruecken-Anfang im Huellenraum
        Ms = AH.axt_im_huellenraum(sw)
        p = (np.r_[np.asarray(start) * S, 1.0] @ np.linalg.inv(M) @ Ms)[:3] / S
        print("MESS bruecke_anfang_huelle_m swing", sw, np.round(p, 4), "versatz_zum_Mund_mm", round(float(np.linalg.norm(p - start)) * 1000, 1))
    hand_v = zur_axt(Vh)
    br_v = zur_axt(np.array(br.v))
    # Blender: Axt importieren
    bpy.ops.wm.read_factory_settings(use_empty=True)
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=os.path.join(ROOT, "assets", "models", "hunters_axe.glb"))
    axt = (set(bpy.data.objects) - before).pop()
    uv_name = axt.data.uv_layers[0].name
    n_hand = type("N", (), {})()
    n_hand.v, n_hand.f = [tuple(p) for p in hand_v], n.f
    n_br = type("N", (), {})()
    n_br.v, n_br.f = [tuple(p) for p in br_v], br.f
    ob_h = AB.objekt_aus_netz("hand", n_hand)
    ob_b = AB.objekt_aus_netz("bruecke", n_br)
    bpy.context.view_layer.update()
    # Knoechel-Lichtkanten (Regel 33): je Ecke der Hand, Normalen in lokalen Handachsen
    Pl = np.array(n.v)
    Nl = np.zeros_like(Pl)
    for f in n.f:
        q = Pl[list(f)]
        fn = np.cross(q[1] - q[0], q[2] - q[0])
        for i in f:
            Nl[i] += fn
    vol = sum(np.dot(Pl[f[0]], np.cross(Pl[f[i]], Pl[f[i + 1]])) for f in n.f for i in range(1, len(f) - 1))
    Nl *= 1.0 if vol > 0 else -1.0                       # Wicklung nach aussen
    Nl /= np.maximum(np.linalg.norm(Nl, axis=1, keepdims=True), 1e-12)
    KP = HB.knoechel_punkte(H)
    KNOE = HB.knoechel_licht(Pl, Nl, KP, (0.0, 0.0, -1.0))
    # Schattierung je Ecke
    ao = TB.ao_ecken([axt, ob_h, ob_b], strahlen=48, weite=0.03, nur=["hand", "bruecke"])
    for ob, zeile in ((ob_h, 0), (ob_b, 1)):
        me = ob.data
        nv = TB.ecken_normalen(ob)                       # Blender-Achsen
        ns = np.stack([nv[:, 0], nv[:, 2], -nv[:, 1]], 1)     # Axt-Datei-Achsen
        # in Aermel-Achsen drehen, dort steht das Licht
        nc = ns @ M[:3, :3] / S * (1 / 0.835) if False else ns @ (M[:3, :3] / np.linalg.norm(M[:3, :3], axis=1, keepdims=True))
        lam = np.clip(nc @ (LICHT / np.linalg.norm(LICHT)), -1, 1)
        kn = KNOE if zeile == 0 else np.zeros(len(nv))
        s = 0.66 + 0.34 * lam - 1.6 * ao[ob.name] ** 0.9 + 0.55 * kn
        if zeile == 1:                                   # Bruecke: weicher, sonst steht sie als schwarzer Klotz im Ausschnitt
            s = 0.60 + 0.34 * lam - 0.55 * ao[ob.name]
        k = np.clip(np.round(s * 8 - 0.5), 0, len(STUFEN) - 1)
        x0, y0_, x1, y1 = RAMP_RECT
        layer = me.uv_layers.new(name=uv_name) if uv_name not in me.uv_layers else me.uv_layers[uv_name]
        v_c = (y0_ + 3 + 5 * zeile + 0.5) / 128.0
        for poly in me.polygons:
            for li in poly.loop_indices:
                vi = me.loops[li].vertex_index
                u = (x0 + (k[vi] + 0.5) * (x1 - x0) / len(STUFEN)) / 128.0
                layer.data[li].uv = (u, v_c)
    # Bild: Axt-Atlas mit Rampen im freien Feld
    quelle = bpy.data.images.load(os.path.join(ROOT, "assets", "models", "hunters_axe.png"))
    w, h = quelle.size
    arr = np.array(quelle.pixels[:]).reshape(h, w, 4)[..., :3] * 255
    x0, y0_, x1, y1 = RAMP_RECT
    print("MESS freies_feld_farben", len({tuple(p) for p in np.round(arr[y0_:y1, x0:x1].reshape(-1, 3))}))
    for zeile, faktor in ((0, 1.0), (1, 0.92)):
        for k, f in enumerate(STUFEN):
            c = np.clip(GLOVE * f * faktor, 0, 255).round()
            xa, xb = x0 + k * (x1 - x0) // len(STUFEN), x0 + (k + 1) * (x1 - x0) // len(STUFEN)
            arr[y0_ + 3 + 5 * zeile - 2: y0_ + 3 + 5 * zeile + 3, xa:xb] = c
    farben = len({tuple(p) for p in np.round(arr.reshape(-1, 3))})
    print("MESS farben_gesamt", farben)
    png = os.path.join(out, "axt_faust_%s.png" % variante)
    img = bpy.data.images.new("axt_faust", w, h)
    img.pixels = np.concatenate([arr / 255.0, np.ones((h, w, 1))], axis=2).ravel()
    img.filepath_raw = png
    img.file_format = "PNG"
    img.save()
    img.reload()
    mat = bpy.data.materials.new("axt_faust")
    mat.use_nodes = True
    tex = mat.node_tree.nodes.new("ShaderNodeTexImage")
    tex.image = img
    tex.interpolation = "Closest"
    mat.node_tree.links.new(tex.outputs["Color"], mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"])
    for ob in (axt, ob_h, ob_b):
        ob.data.materials.clear()
        ob.data.materials.append(mat)
    # zusammenfuegen
    bpy.ops.object.select_all(action="DESELECT")
    for ob in (axt, ob_h, ob_b):
        ob.select_set(True)
    bpy.context.view_layer.objects.active = axt
    bpy.ops.object.join()
    axt.name = "axe"
    for p in axt.data.polygons:
        p.use_smooth = False
    glb = os.path.join(out, "axt_faust_%s.glb" % variante)
    bpy.ops.object.select_all(action="DESELECT")
    axt.select_set(True)
    bpy.ops.export_scene.gltf(filepath=glb, export_format="GLB", use_selection=True, export_yup=True, export_normals=True,
                              export_vertex_color="NONE", export_materials="EXPORT", export_texcoords=True)
    print("MESS dreiecke_hand", sum(len(f) - 2 for f in n.f), "bruecke", sum(len(f) - 2 for f in br.f))
    print("MESS fertig", glb)


main()
