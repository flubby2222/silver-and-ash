"""Nahansicht einer Hand an einem gehaltenen Gegenstand (Pistolengriff) aus vier Richtungen des Griffs: vorn (Finger),
aussen (Handruecken), hinten (Rueckenstueck, wo ein durchstechender Griff zuerst auffaellt) und innen (Daumen).
Nur Hand und Gegenstand werden gerendert, Aermel, Manschette und Rumpf sind ausgeblendet.

Aufruf:
    blender --background --python tools/models/gehalten_nah.py -- <modell.glb> <ausgabe.png> --rahmen <kontakt.json>
        [--teile hand_r,stock,barrel,fittings,cock] [--vergleich alt.glb] [--ausschnitt 0.17] [--groesse 420]
        [--richtungen vorn,aussen,hinten,innen,oben] [--versatz s,u,v]

--rahmen   JSON mit {"rahmen": {"mitte": [...], "s": [...], "u": [...], "v": [...]}} in Blender-Weltachsen (s laengs des
           Griffs nach unten, u nach aussen, v nach vorn), wie es der Erzeuger in <modell>.kontakt.json schreibt.
--vergleich zweites Modell (alte Fassung): obere Zeile, das Hauptmodell darunter; gleicher Rahmen, gleiche Kamera.
--richtungen Spalten in dieser Reihenfolge; "oben" schaut von oben den Griff hinunter (Lauf zeigt im Bild nach oben).
--versatz  Bildmitte in Griffachsen (Meter) gegen die Rahmenmitte verschoben, etwa fuer eine Daumen-Nahansicht.
Erstellt fuer den Jaeger der Key-Art (Issue #938); taugt fuer jede Figur mit Waffe in der Hand.
"""
import os as _os, sys as _sys; _sys.path.append(_os.path.join(_os.path.dirname(_os.path.abspath(__file__)), ".."))
import arbeitsordner  # noqa: E402,F401  temporary files go to tmp/t of this worktree (#1563)
import argparse
import json
import os
import sys
import tempfile

import bpy
import numpy as np
from mathutils import Matrix, Vector

ap = argparse.ArgumentParser()
ap.add_argument("glb")
ap.add_argument("out")
ap.add_argument("--rahmen", required=True)
ap.add_argument("--teile", default="hand_r,stock,barrel,fittings,cock,trigger,pistol")
ap.add_argument("--vergleich", default="")
ap.add_argument("--ausschnitt", type=float, default=0.17)
ap.add_argument("--groesse", type=int, default=420)
ap.add_argument("--richtungen", default="vorn,aussen,hinten,innen")
ap.add_argument("--versatz", default="0,0,0")
a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
with open(a.rahmen, encoding="utf-8") as f:
    R = json.load(f)["rahmen"]
M, S, U, V = (Vector(R[k]) for k in ("mitte", "s", "u", "v"))
_vs, _vu, _vv = (float(x) for x in a.versatz.split(","))
M = M + S * _vs + U * _vu + V * _vv
teile = a.teile.split(",")

bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene


def load(path):
    before = set(sc.objects)
    bpy.ops.import_scene.gltf(filepath=os.path.abspath(path))
    neu = [o for o in sc.objects if o not in before]
    for o in neu:
        if o.type == "MESH" and not any(t in o.name for t in teile):
            o.hide_render = True
    return [o for o in neu if o.type == "MESH" and not o.hide_render]


gruppen = ([load(a.vergleich)] if a.vergleich else []) + [load(a.glb)]
engines = [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items]
sc.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines else "BLENDER_EEVEE"
sc.render.resolution_x = sc.render.resolution_y = a.groesse
sc.view_settings.view_transform = "Standard"
w = bpy.data.worlds.new("w")
sc.world = w
w.use_nodes = True
w.node_tree.nodes["Background"].inputs[0].default_value = (0.55, 0.56, 0.6, 1)
w.node_tree.nodes["Background"].inputs[1].default_value = 1.0
cd = bpy.data.cameras.new("cam")
cd.type = "ORTHO"
cd.ortho_scale = a.ausschnitt
cam = bpy.data.objects.new("cam", cd)
sc.collection.objects.link(cam)
sc.camera = cam
ld = bpy.data.lights.new("key", "SUN")
ld.energy = 3.5
key = bpy.data.objects.new("key", ld)
sc.collection.objects.link(key)

ALLE = {"vorn": V, "aussen": U, "hinten": -V, "innen": -U, "oben": -S}
RICHTUNGEN = [(n, ALLE[n]) for n in a.richtungen.split(",")]
with tempfile.TemporaryDirectory(prefix="gehalten_nah_") as tmp:   # verschwindet auch bei einem Abbruch (#1442)
    zeilen = []
    for gi, grp in enumerate(gruppen):
        for g2 in gruppen:
            for o in g2:
                o.hide_render = g2 is not grp
        kacheln = []
        for name, d in RICHTUNGEN:
            z = d.normalized()                       # Kamera schaut entgegen z
            oben = V if name == "oben" else -S       # Griff zeigt im Bild nach unten; von oben: Lauf nach oben
            y = (oben - z * oben.dot(z)).normalized()
            x = y.cross(z)
            rot = Matrix((x, y, z)).transposed().to_4x4()
            cam.matrix_world = Matrix.Translation(M + z * 1.0) @ rot
            key.matrix_world = Matrix.Translation(M) @ (Matrix.Rotation(0.5, 4, x) @ Matrix.Rotation(-0.4, 4, y) @ rot)
            p = os.path.join(tmp, "%d_%s.png" % (gi, name))
            sc.render.filepath = p
            bpy.ops.render.render(write_still=True)
            img = bpy.data.images.load(p)
            kacheln.append(np.array(img.pixels[:], dtype=np.float32).reshape(a.groesse, a.groesse, 4))
        zeilen.append(np.concatenate(kacheln, axis=1))
blatt = np.concatenate(zeilen[::-1], axis=0)
im = bpy.data.images.new("blatt", blatt.shape[1], blatt.shape[0])
im.pixels = blatt.ravel()
im.filepath_raw = os.path.abspath(a.out)
im.file_format = "PNG"
im.save()
print("BLATT", im.filepath_raw, "Spalten:", a.richtungen, "; Zeilen:", "alt, neu" if a.vergleich else "neu")
