"""Prueft, ob sich zwei Teile eines Modells beruehren - im Raum und in der Silhouette aus mehreren Blickrichtungen.

Aufruf:
    blender --background --python tools/models/abstand_pruefen.py -- <modell.glb> <muster_a> <muster_b> [--rand 0.01]

muster_a / muster_b sind Teile von Objektnamen (mehrere mit Komma), z. B. "pistol,barrel,stock" und "hat_brim".
Ausgabe: kleinster Abstand im Raum und fuer 16 Blickrichtungen rund um die Figur (und von schraeg oben), ob sich die
Umrisse ueberlappen bzw. wie weit sie auseinanderliegen. Silhouetten werden als Rasterbild (2 mm) verglichen.
Erstellt fuer den Jaeger der Key-Art (Issue #938, Muendung darf die Krempe in keiner Ansicht beruehren).
"""
import math
import sys

import bpy
import numpy as np
from mathutils import Vector


def args():
    a = sys.argv[sys.argv.index("--") + 1:]
    rand = 0.01
    if "--rand" in a:
        i = a.index("--rand")
        rand = float(a[i + 1])
        del a[i:i + 2]
    return a[0], a[1].split(","), a[2].split(","), rand


def verts(pats):
    out = []
    for o in bpy.data.objects:
        if o.type != "MESH" or not any(p in o.name for p in pats):
            continue
        dg = bpy.context.evaluated_depsgraph_get()
        m = o.evaluated_get(dg).to_mesh()
        mw = o.matrix_world
        out.extend([tuple(mw @ v.co) for v in m.vertices])
        o.evaluated_get(dg).to_mesh_clear()
    return np.array(out)


def raster(P2, lo, cell, shape):
    idx = np.floor((P2 - lo) / cell).astype(int)
    ok = (idx[:, 0] >= 0) & (idx[:, 1] >= 0) & (idx[:, 0] < shape[0]) & (idx[:, 1] < shape[1])
    img = np.zeros(shape, bool)
    img[idx[ok, 0], idx[ok, 1]] = True
    # Luecken zwischen Ecken schliessen (grob: 2 Zellen dilatieren)
    for _ in range(2):
        g = img.copy()
        g[1:, :] |= img[:-1, :]
        g[:-1, :] |= img[1:, :]
        g[:, 1:] |= img[:, :-1]
        g[:, :-1] |= img[:, 1:]
        img = g
    return img


def main():
    path, pa, pb, rand = args()
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=path)
    A, B = verts(pa), verts(pb)
    if len(A) == 0 or len(B) == 0:
        print("PRUEFUNG FEHLT: Teile nicht gefunden", len(A), len(B))
        return
    # Raum: kleinster Abstand (Stichprobe)
    sa = A[np.random.default_rng(0).choice(len(A), min(len(A), 4000), replace=False)]
    dmin = min(float(np.min(np.linalg.norm(B - p, axis=1))) for p in sa)
    print("ABSTAND Raum %.3f m" % dmin)
    worst = 1e9
    cell = 0.002
    for elev in (0.0, 35.0):
        for k in range(16):
            az = 2 * math.pi * k / 16
            e = math.radians(elev)
            d = Vector((math.sin(az) * math.cos(e), -math.cos(az) * math.cos(e), math.sin(e)))
            u = Vector((0, 0, 1)) - d * d.z
            u.normalize()
            r = d.cross(u)
            M = np.array([tuple(r), tuple(u)])
            A2, B2 = A @ M.T, B @ M.T
            lo = np.minimum(A2.min(0), B2.min(0)) - 0.02
            hi = np.maximum(A2.max(0), B2.max(0)) + 0.02
            shape = tuple(np.ceil((hi - lo) / cell).astype(int) + 1)
            ia, ib = raster(A2, lo, cell, shape), raster(B2, lo, cell, shape)
            ov = int((ia & ib).sum())
            if ov:
                gap = -ov * cell * cell
            else:
                pa_ = np.argwhere(ia) * cell
                pb_ = np.argwhere(ib) * cell
                sub = pa_[:: max(1, len(pa_) // 1500)]
                gap = min(float(np.min(np.linalg.norm(pb_ - p, axis=1))) for p in sub)
            worst = min(worst, gap)
            tag = "UEBERLAPPUNG" if ov else ("knapp" if gap < rand else "frei")
            print("ANSICHT az %5.1f elev %4.1f  %s  %s" % (math.degrees(az), elev, tag,
                                                         ("%.1f cm2" % (ov * cell * cell * 1e4)) if ov else "%.3f m" % gap))
    print("ERGEBNIS", "frei" if worst >= rand else "beruehrt oder knapp", "(kleinster Abstand in einer Ansicht %.3f m)" % worst)


main()
