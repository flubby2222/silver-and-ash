"""Misst die fertige Klingenhand (Issue #1583) an den glb-Dateien: Schnitte Dreieck gegen Dreieck zwischen Hand, Klinge/Griff und
Aermel (Deckel der Manschette ausgenommen: dort laeuft das Handgelenk hinein), Finger gegen Finger ausserhalb der Wurzeln, Auflage
von Kuppen und Daumen auf dem Griff, Winkel Unterarm-Manschette. --gegenprobe schiebt die Hand 3 mm quer: dann muss es Schnitte geben.
Aufruf: blender --background --python messen.py -- <Modellordner> [--gegenprobe]"""
import os, sys
sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import bpy, numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
import hand as H
a = sys.argv[sys.argv.index("--") + 1:]; ordner = os.path.abspath(a[0]); versatz = np.array([0.003, 0, 0]) if "--gegenprobe" in a else np.zeros(3)


def dreiecke(pfad, name):
    alt = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=pfad)
    neu = [o for o in bpy.data.objects if o not in alt and o.type == "MESH"]
    o = [o for o in neu if o.name.split(".")[0] == name][0]
    V = np.array([(lambda v: (v.x, v.z, -v.y))(o.matrix_world @ v.co) for v in o.data.vertices]); uv = o.data.uv_layers[0].data
    aus = [(V[list(p.vertices)], np.mean([uv[l].uv[:] for l in p.loop_indices], 0)) for p in o.data.polygons]
    for x in neu: bpy.data.objects.remove(x)
    return np.array([t for t, _ in aus]), np.array([u for _, u in aus])


def baum(T): return BVHTree.FromPolygons([Vector(p) for t in T for p in t], [(3 * i, 3 * i + 1, 3 * i + 2) for i in range(len(T))])
def schnitte(A, B):
    p = baum(A).overlap(baum(B))
    return p


bpy.ops.wm.read_factory_settings(use_empty=True)
T, uv = dreiecke(os.path.join(ordner, "klinge_faust.glb"), "sword")
leder = (np.abs(uv[:, 1] * 128 - H.HANDZEILE) < 0.6) & (uv[:, 0] < 0.5)
HAND, WAFFE = T[leder] + versatz, T[~leder]
C, cu = dreiecke(os.path.join(ordner, "klinge_aermel.glb"), "arm_cuff"); F, _ = dreiecke(os.path.join(ordner, "klinge_aermel.glb"), "arm_forearm")
n = np.cross(C[:, 1] - C[:, 0], C[:, 2] - C[:, 0]); n /= np.linalg.norm(n, axis=1)[:, None]
deckel = np.abs(n @ H.ARM) > 0.99
print("MESS Dreiecke: Faust", len(HAND), "Waffe", len(WAFFE), "zusammen", len(T), "Aermel", len(C) + len(F))
p = schnitte(HAND, WAFFE); print("MESS Schnitte Hand/Klinge und Griff:", len(p), [np.round(HAND[i].mean(0) * 1000).tolist() for i, _ in p[:4]])
print("MESS Schnitte Hand/Manschettenwand:", len(schnitte(HAND, C[~deckel])), " Klinge/Aermel:", len(schnitte(WAFFE, C)) + len(schnitte(WAFFE, F)))
print("MESS Schnitte Hand/Deckel (Handgelenk laeuft hinein):", len(schnitte(HAND, C[deckel])))
w = baum(WAFFE); netz = H.bauen()
teil = [t for t, f in zip(netz["teil"], netz["f"]) for _ in range(len(f) - 2)]
teil = np.array(teil)
if len(teil) == len(HAND):
    # Reihenfolge der Dreiecke im glb = Reihenfolge des Netzes? An der Lage pruefen, sonst je Dreieck den naechsten Schlauch nehmen.
    tri = [(f[0], f[k], f[k + 1]) for f in netz["f"] for k in range(1, len(f) - 1)]
    M = np.array([netz["v"][list(d)].mean(0) for d in tri]) * 0.001
    zu = [int(np.argmin(((M - h.mean(0)) ** 2).sum(1))) for h in HAND]; teil = teil[zu]
    for k in ("Zeige", "Mittel", "Ring", "Klein", "Daumen", "Ballen"):
        q = HAND[teil == k]; g = np.concatenate([q[:, 0] * x + q[:, 1] * y + q[:, 2] * (1 - x - y) for x in np.linspace(0, 1, 5) for y in np.linspace(0, 1 - x, 5)])
        d = np.array([w.find_nearest(Vector(p))[3] for p in g]) * 1000
        print("MESS Auflage %-6s kleinster Abstand %.2f mm, unter 2 mm: %.0f %% der Flaeche" % (k, d.min(), (d < 2).mean() * 100))
    fi = ["Zeige", "Mittel", "Ring", "Klein"]
    for i, x in enumerate(fi + ["Daumen"]):
        for y in (fi + ["Daumen"])[i + 1:]:
            A, B = HAND[teil == x], HAND[teil == y]
            # ab dem Mittelgelenk (y < 12 mm) sollen Finger hoechstens anliegen
            c = [np.round(A[i_].mean(0) * 1000).tolist() for i_, j_ in schnitte(A, B) if max(A[i_].mean(0)[1], B[j_].mean(0)[1]) < 0.012]
            if c: print("MESS Finger gegen Finger", x, y, len(c), c[:2])
def achse(T, z):                                             # Mittelpunkte der ersten und letzten Ringe
    s = T.reshape(-1, 3) @ z; P = T.reshape(-1, 3)
    return H.SH._n(np.unique(P[s > s.max() - 1e-4].round(6), axis=0).mean(0) - np.unique(P[s < s.min() + 1e-4].round(6), axis=0).mean(0))
print("MESS Winkel Unterarm/Handachse %.2f Grad" % np.degrees(np.arccos(min(1, achse(F, H.ARM) @ H.ARM))))
