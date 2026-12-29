"""Bilder fuer Issue #1064: Axt mit Faust und Aermel (club_hand.glb) zusammen, ohne das Spiel zu starten.

Die Lage kommt aus der Pose-Mathematik des Spiels (axt_haltung.py neben diesem Skript): Manschette starr am Griffpunkt, Axt mit
Ruhedrehung, Biegung und Schlagform je nach `swing` (0 = Ruhe, 0,5 = Mitte, 1 = Ende des Hiebs). Die Unterarm-Drehung zur
Schulter (ForearmTurn) fehlt hier; sie betrifft nur den Unterarmschlauch hinter der Manschette.

  blender --background --python design/proben/grafik/axt-faust-1064/ansicht.py -- <axt.glb> <ausgabeordner> <name>
        [--swing 0.0] [--ich] [--rund] [--ortho 0.62] [--messen]
  --ich     Ich-Sicht: Kamera wie im Spiel (70 Grad senkrecht, 854 x 480), Datei <name>_ich_<swing>.png
  --rund    Rundum-Blatt der Hand-Gegend: vorn, Seite, hinten, oben, schraeg oben, schraeg unten (Datei <name>_rund.png)
  --ortho   Bildhoehe des Rundum-Blatts in Metern (Standard 0,62; Nahaufnahme der Faust 0,22)
  --messen  Abstand Faust-Stiel und Bruecke-Manschette (MESS-Zeilen)
Alle Bilder sind gespiegelt wie das Spiel (linkshaendig), Beleuchtung flach (nur die gebackene Schattierung der Textur).
"""
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "..", ".."))
sys.path[:0] = [os.path.dirname(os.path.abspath(__file__)), os.path.join(ROOT, "tools", "models")]
import axt_haltung as AH  # noqa: E402

C = Matrix(((1, 0, 0, 0), (0, 0, -1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))     # Spiel/Datei-Achsen -> Blender


def zu_blender(M):
    """Zeilenvektor-Matrix (4 x 4, Datei-Achsen) -> Blender-Matrix (Spalten)."""
    return C @ Matrix(M.T.tolist()) @ C.inverted()


def laden(pfad):
    vor = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=pfad)
    return sorted(set(bpy.data.objects) - vor, key=lambda o: o.name)


def szene(axt_glb, swing, wind=0.0, kamera=False):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    huelle = laden(os.path.join(ROOT, "assets", "models", "club_hand.glb"))
    axt = laden(axt_glb)
    if kamera:                                   # Kameraraum: Manschette am Griff, Axt mit Ruhedrehung
        Mh, Ma = AH.huelle_nach_kamera(swing, wind), AH.axt_nach_kamera(swing, wind)
    else:                                        # Aermel-Raum: Manschette im Ursprung
        Mh, Ma = np.eye(4), AH.axt_im_huellenraum(swing, wind)
    hj = os.path.join(os.path.dirname(axt_glb), "haltung.json")   # Runde 4: Axt liegt in der Hand, der Aermel rueckt um diesen Versatz
    if os.path.exists(hj):
        import json
        hd = json.load(open(hj))
        R4, D = np.array(hd["aermel_versatz"]), np.array(hd.get("axt_dreh", np.eye(4).tolist()))
        if hd.get("halte") == "huelle_starr":           # Runde 12: Aermel wie vor dem Issue, Faust-Axt-Einheit starr daran
            Mh = AH.griff(swing, wind) if kamera else np.eye(4)
            Ma = np.array(hd["axt_im_aermel"]) @ Mh
        elif kamera and hd.get("halte") == "aermel":      # Runde 11: Aermel wie auf main, die Axt kippt in der Hand
            Ma = D @ AH.axt_im_huellenraum(swing, wind) @ R4 @ Mh
        elif kamera:
            Mh, Ma = np.linalg.inv(R4) @ Mh, D @ Ma
        else:
            Ma = D @ Ma @ R4
    for o in huelle:
        o.parent = None
    for o in huelle:
        o.matrix_world = zu_blender(Mh) @ o.matrix_world
    for o in axt:
        o.matrix_world = zu_blender(Ma) @ o.matrix_world
    bpy.context.view_layer.update()
    return huelle, axt


def einrichten(breite, hoehe):
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_WORKBENCH"
    sh = sc.display.shading
    sh.light, sh.color_type, sh.show_specular_highlight = "FLAT", "TEXTURE", False
    sh.background_type = "VIEWPORT"
    sh.background_color = (0.13, 0.12, 0.16)
    sc.view_settings.view_transform = "Standard"
    sc.render.resolution_x, sc.render.resolution_y = breite, hoehe
    sc.render.film_transparent = False
    sc.render.image_settings.file_format = "PNG"
    sc.display_settings.display_device = "sRGB"
    for o in bpy.data.objects:                  # Texturen ohne Filterung
        for s in o.material_slots:
            for n in s.material.node_tree.nodes:
                if n.type == "TEX_IMAGE":
                    n.interpolation = "Closest"


def kamera_setzen(pos, ziel, ortho=None, fov=None):
    cam = bpy.data.cameras.new("k")
    ob = bpy.data.objects.new("k", cam)
    bpy.context.scene.collection.objects.link(ob)
    bpy.context.scene.camera = ob
    if ortho:
        cam.type, cam.ortho_scale = "ORTHO", ortho
    else:
        cam.type, cam.sensor_fit = "PERSP", "VERTICAL"
        cam.angle_y = math.radians(fov)
    ob.location = Vector(pos)
    d = Vector(ziel) - Vector(pos)
    ob.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
    cam.clip_start, cam.clip_end = 0.005, 50
    return ob


def rendern(pfad):
    bpy.context.scene.render.filepath = pfad
    bpy.ops.render.render(write_still=True)
    img = bpy.data.images.load(pfad)
    w, h = img.size
    a = np.array(img.pixels[:]).reshape(h, w, 4)[:, ::-1]        # wie das Spiel: waagerecht gespiegelt
    img.pixels = a.ravel()
    img.filepath_raw = pfad
    img.save()
    bpy.data.images.remove(img)
    return a


def main():
    a = sys.argv[sys.argv.index("--") + 1:]
    glb, out, name = a[0], a[1], a[2]
    swing = float(a[a.index("--swing") + 1]) if "--swing" in a else 0.0
    ortho = float(a[a.index("--ortho") + 1]) if "--ortho" in a else 0.62
    os.makedirs(out, exist_ok=True)
    if "--ich" in a:
        szene(glb, swing, kamera=True)
        einrichten(854, 480)
        k = kamera_setzen((0, 0, 0), (0, -1, 0), fov=70)
        k.rotation_euler = (math.radians(90), 0, math.radians(180))      # Blick nach -Y (= Spiel +z), oben = +Z
        rendern(os.path.join(out, "%s_ich_%s.png" % (name, ("%.2f" % swing).replace(".", ""))))
        if "--gross" in a:                       # Ausschnitt der Ich-Sicht in dreifacher Aufloesung: x0,y0,breite,hoehe (Pixel 854 x 480)
            x0, y0, bw, bh = [int(float(t) * 3) for t in a[a.index("--gross") + 1].split(",")]
            einrichten(854 * 3, 480 * 3)
            pfad = os.path.join(out, "%s_nah_%s.png" % (name, ("%.2f" % swing).replace(".", "")))
            gr = rendern(pfad)                   # Zeile 0 = unten
            ausschnitt = gr[3 * 480 - y0 - bh: 3 * 480 - y0, x0: x0 + bw]
            img = bpy.data.images.new("nah", bw, bh)
            img.pixels = ausschnitt.ravel()
            img.filepath_raw = pfad
            img.file_format = "PNG"
            img.save()
    if "--rund" in a:
        huelle, axt = szene(glb, swing)
        einrichten(520, 520)
        M = AH.axt_im_huellenraum(swing)
        g = AH.punkt(M, (0, 0, 0))
        ziel = C @ Vector(tuple(g + np.array((0.0, 0.10, 0.0)) * 0.0) + (1,)) if False else (C @ Vector((*g, 1))).to_3d()
        bilder = []
        # Blickrichtungen in Aermel-Achsen (Spiel): Auge-Offset
        ansichten = {"vorn": (0, 0, 1), "seite": (1, 0, 0), "hinten": (0, 0, -1), "oben": (0, 1, 0.001),
                    "schraeg_oben": (0.6, 0.7, 0.8), "schraeg_unten": (-0.6, -0.5, 0.8)}
        for k, v in ansichten.items():
            v = np.array(v, float) / np.linalg.norm(v)
            pos = (C @ Vector((*(g + v * 1.2), 1))).to_3d()
            kamera_setzen(pos, ziel, ortho=ortho)
            bilder.append(rendern(os.path.join(out, "%s_%s.png" % (name, k))))
        h, w = bilder[0].shape[:2]
        blatt = np.concatenate([np.concatenate(bilder[:3], axis=1), np.concatenate(bilder[3:], axis=1)], axis=0)
        img = bpy.data.images.new("blatt", blatt.shape[1], blatt.shape[0])
        img.pixels = blatt.ravel()
        img.filepath_raw = os.path.join(out, "%s_rund.png" % name)
        img.file_format = "PNG"
        img.save()
        print("Bild:", img.filepath_raw)


main()
