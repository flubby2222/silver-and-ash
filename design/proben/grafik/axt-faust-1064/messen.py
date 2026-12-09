"""Regel-30-Pruefung (BVH): durchstoesst die Axt samt Faust und Bruecke die Manschette oder den Unterarm?

Aufruf: blender --background --python messen.py -- <axt.glb> [swing]
Ausgabe: Zeilen MESS mit der Zahl sich schneidender Dreieckspaare (Soll 0). Gegenprobe: Axt ohne Faust (Soll 0)
und die Axt um 40 mm in die Manschette geschoben (Soll > 0).
"""
import os
import sys
import bpy
import numpy as np
from mathutils.bvhtree import BVHTree

HIER = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HIER, "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "tools", "models"))
import axt_haltung as AH  # noqa: E402


def laden(pfad):
    vor = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=pfad)
    return [o for o in set(bpy.data.objects) - vor if o.type == "MESH"]


def dreiecke(obs, M=None, versatz=(0, 0, 0)):
    """Weltdreiecke in Blender-Achsen; M (Datei->Huellenraum) nur fuer die Axt."""
    V, F = [], []
    for ob in obs:
        d = ob.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
        base = len(V)
        for v in d.vertices:
            p = np.array(ob.matrix_world @ v.co)           # Blender-Achsen
            if M is not None:
                f = np.array((p[0], p[2], -p[1], 1.0))      # zurueck in Datei-Achsen
                f = (f @ M)[:3] + np.array(versatz)
                p = np.array((f[0], -f[2], f[1]))
            V.append(tuple(p))
        for poly in d.polygons:
            idx = list(poly.vertices)
            for i in range(1, len(idx) - 1):
                F.append((base + idx[0], base + idx[i], base + idx[i + 1]))
    return V, F


def main():
    a = sys.argv[sys.argv.index("--") + 1:]
    pfad = a[0]
    sw = float(a[1]) if len(a) > 1 else 0.0
    bpy.ops.wm.read_factory_settings(use_empty=True)
    arm = laden(os.path.join(ROOT, "assets", "models", "club_hand.glb"))
    arm = [o for o in arm if o.name.startswith(("arm_cuff", "arm_forearm"))]
    Va, Fa = dreiecke(arm)
    bv_arm = BVHTree.FromPolygons(Va, Fa)
    M = AH.axt_im_huellenraum(sw)
    hj = os.path.join(os.path.dirname(pfad), "haltung.json")
    if os.path.exists(hj):
        import json
        hd = json.load(open(hj))
        M = np.array(hd.get("axt_dreh", np.eye(4).tolist())) @ M @ np.array(hd["aermel_versatz"])
    if os.path.exists(hj) and "spiegel" in hd:       # Aermel wie in ansicht.py an der Axt-Ebene spiegeln
        Sm = np.linalg.inv(M) @ np.array(hd["spiegel"]) @ M
        def sp(p):
            f = np.array((p[0], p[2], -p[1], 1.0)) @ Sm
            return (f[0], -f[2], f[1])
        Va = [sp(p) for p in Va]
        bv_arm = BVHTree.FromPolygons(Va, Fa)
    for name, glb, versatz in (("Axt mit Faust", pfad, (0, 0, 0)),
                               ("Gegenprobe Axt original", os.path.join(ROOT, "assets", "models", "hunters_axe.glb"), (0, 0, 0)),
                               ("Gegenprobe Faust 40 mm ins Handgelenk geschoben", pfad, (0, 0, -0.04 * 1.8))):
        for o in list(bpy.data.objects):
            if o.name not in [x.name for x in arm]:
                bpy.data.objects.remove(o)
        axt = laden(glb)
        V, F = dreiecke(axt, M, versatz)
        bv = BVHTree.FromPolygons(V, F)
        ov = bv.overlap(bv_arm)
        if ov and name == "Axt mit Faust":
            C = np.array([np.mean([V[i] for i in F[a_]], axis=0) for a_, _ in ov])
            Cf = np.c_[C[:, 0], C[:, 2], -C[:, 1]]
            for a_, b_ in ov[:6]:
                ca = np.mean([V[i] for i in F[a_]], axis=0); cb = np.mean([Va[i] for i in Fa[b_]], axis=0)
                print("MESS  paar axt", a_, np.round((ca[0], ca[2], -ca[1]), 3), "arm", b_, np.round((cb[0], cb[2], -cb[1]), 3))
            ids = sorted({a_ for a_, _ in ov})
            print("MESS  axt_dreiecke_im_schnitt", ids[0], "bis", ids[-1], "anzahl", len(ids), "davon_ab_1072", sum(1 for i in ids if i >= 1072))
            print("MESS  schnitt_mitte_min", Cf.min(0).round(3), "max", Cf.max(0).round(3))
        print("MESS regel30", name, "swing", sw, "schneidende_dreieckspaare", len(bv.overlap(bv_arm)), "dreiecke_axt", len(F))


main()
