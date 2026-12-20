import sys, os, math
import bpy, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import kriech_haltung as KH
ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "..", ".."))
for g in ("ghoul", "gorm"):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=os.path.join(ROOT, "assets", "models", g + ".glb"))
    OBJ = {o.name: o for o in bpy.context.scene.objects if o.type == "MESH"}
    P = {n: np.array([o.location.x, o.location.z, -o.location.y]) for n, o in OBJ.items()}
    L = {n: np.array([[v.co.x, v.co.z, -v.co.y] for v in o.data.vertices]) for n, o in OBJ.items()}
    print("==", g)
    for n in OBJ:
        w = L[n] + P[n]
        print(n, "pivot", P[n].round(2), "min", w.min(0).round(2), "max", w.max(0).round(2), "n", len(w))
    if g == "ghoul":
        KH.setze_modell(P, L)
        b = KH.bahn(KH.ENTWUERFE["h1"])
        s = b[65]
        print("fig", s["figur"].round(3).tolist(), "z", s["z"])
        for n, v in s["winkel"].items():
            print(n, [round(x, 1) for x in v])
        F = KH.rahmen({n: tuple(v) for n, v in s["winkel"].items()}, s["figur"])
        allp = np.vstack([(F[n] @ np.c_[L[n], np.ones(len(L[n]))].T).T[:, :3] for n in KH.TEILE])
        print("pose min", allp.min(0).round(3), "max", allp.max(0).round(3))
