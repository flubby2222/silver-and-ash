"""Ich-Sicht in Blender mit den Kamera- und Haltungswerten aus dem Code (KEINE Spielbilder, Issue #1379).

  blender -b -t 2 --python design/proben/grafik/axthand-keule-peitsche-1379/ansicht.py -- <auftraege.json>
auftraege.json: Liste aus {"art": "club"|"whip", "aermel": "heute" | <Ordner mit <art>_faust.glb und haltung_<art>.json>, "starr": false,
"progress": 1.0, "wind": 0.0, "bild": <png>, "gross": 1}. Kamera im Auge, senkrecht 70 Grad, 854 x 480, gespiegelt wie das
Spiel, Workbench flach mit Textur ohne Filterung, Nebelfarbe als Hintergrund, Fadenkreuz in der Mitte.
"""
import json
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix

HIER = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HIER, "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "tools", "models"))
import nahkampf_haltung as NH       # noqa: E402

C = Matrix(((1, 0, 0, 0), (0, 0, -1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))
NEBEL = (16, 11, 20)


def zu_blender(M):
    """Spiel-Matrix (Zeilenvektoren) als Blender-Weltmatrix."""
    return C @ Matrix(np.asarray(M).T.tolist()) @ C.inverted()


def laden(pfad):
    vor = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=pfad)
    return {o.name.split(".")[0]: o for o in set(bpy.data.objects) - vor}


def stellen(ob, M):
    """Objekt aus der Datei: seine Ecken (mit Datei-Lage) durch die Spiel-Matrix M in die Kamera."""
    welt = ob.matrix_world.copy()
    ob.parent = None
    ob.matrix_world = zu_blender(M) @ welt


def modell(n):
    return os.path.join(ROOT, "assets", "models", n)


def waffe_stellen(art, progress, wind, D_w, ordner=None):
    M = np.diag([NH.datei_werte(art)[2]] * 3 + [1.0]) @ D_w @ NH.biegung(progress, wind) @ NH.griff_heute(art, progress, wind)
    if art == "club":
        for o in laden(modell("club.glb")).values():
            bpy.context.view_layer.update()
            stellen(o, M)
        return
    schlag = progress < 1 and NH.schlagkurve(progress) >= NH.zahl("StrikeFrom", NH._PEITSCHE)
    datei = "whip_strike.glb" if schlag else "whip_rest.glb"
    eigen = os.path.join(ordner, datei) if ordner else None       # Probe-Kopie im Ordner (knauf.py) geht vor
    teile = laden(eigen if eigen and os.path.exists(eigen) else modell(datei))
    bpy.context.view_layer.update()
    namen = ["handle"] + ["seg%02d" % i for i in range(1, 15)]
    lagen = {n: np.array(teile[n].matrix_local.translation) for n in namen if n in teile}
    drehungen = NH.peitsche_drehungen(progress) if schlag else [np.eye(4)] * 15
    # Schlaufe und Riemen behalten die heutige Richtung (haengen nach unten, zielen ins Fadenkreuz) und sitzen an der neuen
    # Griffspitze; im Spiel waere das eine eigene Matrix neben der des Griffs (wie heute LoopMotion).
    M_heute = np.diag([NH.datei_werte(art)[2]] * 3 + [1.0]) @ NH.biegung(progress, wind) @ NH.griff_heute(art, progress, wind)
    rahmen, anker = None, None
    for i, n in enumerate(namen):
        o = teile[n]
        p = lagen[n]
        T = np.eye(4)
        T[3, :3] = (p[0], p[2], -p[1])
        rahmen = drehungen[i] @ T @ (np.eye(4) if rahmen is None else rahmen)
        o.parent = None
        if i == 0:
            o.matrix_world = zu_blender(rahmen @ M)
            continue
        if anker is None:
            anker = NH.punkt(rahmen, (0, 0, 0))
        alt, neu = NH.punkt(M_heute, anker), NH.punkt(M, anker)
        V, S, Z = np.eye(4), np.diag([neu[2] / alt[2]] * 3 + [1.0]), np.eye(4)
        V[3, :3], Z[3, :3] = -alt, neu
        o.matrix_world = zu_blender(rahmen @ M_heute @ V @ S @ Z)


def axt_stellen(auftrag):
    """Angenommene Axt-Faust (Runde 14, #1064) zum Vergleich: die Einheit aus Faust und Axt ist starr ("huelle_starr") und
    folgt der Griffhaltung der Axt aus dem Probe-Branch. auftrag: aermel = Ordner mit axt_faust_final.glb und haltung.json,
    modul = dessen Ordner tools/models mit axt_haltung.py."""
    sys.path.insert(0, auftrag["modul"])
    import axt_haltung as AH
    progress, wind = auftrag.get("progress", 1.0), auftrag.get("wind", 0.0)
    swing = 0.0 if progress >= 1.0 and wind == 0.0 else NH.schlagkurve(progress)
    h = json.load(open(os.path.join(auftrag["aermel"], "haltung.json")))
    G = AH.griff(swing, wind)
    arm = laden(modell("club_hand.glb"))                        # Aermel des Jaegers
    bpy.context.view_layer.update()
    for o in arm.values():
        stellen(o, G)
    for o in laden(os.path.join(auftrag["aermel"], "axt_faust_final.glb")).values():   # Faust samt Axt, ein Netz
        bpy.context.view_layer.update()
        stellen(o, np.array(h["axt_im_aermel"]) @ G)


_BIEGUNG = NH.biegung


def szene(auftrag):
    # "halten": Vorschlag fuer die Schlagbewegung (nicht im Spiel) - die Ruhebiegung der Keule bleibt im Schlag stehen
    NH.biegung = (lambda progress=1.0, wind=0.0: _BIEGUNG(1.0, wind)) if auftrag.get("halten") else _BIEGUNG
    bpy.ops.wm.read_factory_settings(use_empty=True)
    art, progress, wind = auftrag["art"], auftrag.get("progress", 1.0), auftrag.get("wind", 0.0)
    D_w = np.eye(4)
    if art == "axt":
        axt_stellen(auftrag)
        return
    if auftrag["aermel"] == "heute":
        arm = laden(modell("club_hand.glb"))
        bpy.context.view_layer.update()
        piv = arm["arm_forearm"].matrix_world.translation
        pivot = (piv.x, piv.z, -piv.y)
        G = NH.griff_heute(art, progress, wind)
        T = NH.unterarm(G, NH.griff_heute(art), pivot)
    else:
        ordner = auftrag["aermel"]
        arm = laden(os.path.join(ordner, "%s_faust.glb" % art))
        bpy.context.view_layer.update()
        h = json.load(open(os.path.join(ordner, "haltung_%s.json" % art)))
        D_w = np.array(h["ruhe_versatz_waffenraum"])
        G = D_w @ NH.biegung(progress, wind) @ NH.griff_heute(art, progress, wind)
        # Faust und Manschette starr an der Waffe (0 Grad); der Unterarm dreht wie heute zur Schulter (ForearmTurn)
        ruhe = D_w @ NH.biegung() @ NH.griff_heute(art)
        T = np.eye(4) if auftrag.get("starr") else NH.unterarm(G, ruhe, h["pivot"])
    stellen(arm["arm_cuff"], G)
    stellen(arm["arm_forearm"], T @ G)
    waffe_stellen(art, progress, wind, D_w, None if auftrag["aermel"] == "heute" else auftrag["aermel"])


def rendern(pfad, gross, nebel=None):
    sc = bpy.context.scene
    cam = bpy.data.cameras.new("k")
    ob = bpy.data.objects.new("k", cam)
    sc.collection.objects.link(ob)
    sc.camera = ob
    cam.type, cam.sensor_fit, cam.angle_y = "PERSP", "VERTICAL", math.radians(70)
    cam.clip_start, cam.clip_end = 0.005, 50
    ob.rotation_euler = (math.radians(90), 0, math.radians(180))
    sc.render.engine = "BLENDER_WORKBENCH"
    sh = sc.display.shading
    sh.light, sh.color_type, sh.show_specular_highlight = "FLAT", "TEXTURE", False
    sc.view_settings.view_transform = "Standard"
    sc.render.resolution_x, sc.render.resolution_y = 854 * gross, 480 * gross
    sc.render.film_transparent = True
    sc.render.image_settings.file_format = "PNG"
    sc.render.image_settings.color_mode = "RGBA"
    for o in bpy.data.objects:
        for s in o.material_slots:
            for n in s.material.node_tree.nodes:
                if n.type == "TEX_IMAGE":
                    n.interpolation = "Closest"
    sc.render.filepath = pfad
    bpy.ops.render.render(write_still=True)
    img = bpy.data.images.load(pfad)
    w, h = img.size
    a = np.array(img.pixels[:]).reshape(h, w, 4)[:, ::-1]        # wie das Spiel: waagerecht gespiegelt
    al = a[..., 3:4]
    a = np.concatenate([a[..., :3] * al + np.array(nebel or NEBEL) / 255.0 * (1 - al), np.ones((h, w, 1))], axis=2)
    cx, cy, g = w // 2, h // 2, gross
    for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        for r in range(3 * g, 9 * g):
            for q in range(-(g // 2), (g + 1) // 2):
                a[cy + dy * r + (q if dx else 0), cx + dx * r + (q if dy else 0), :3] = (0.86, 0.84, 0.78)
    img2 = bpy.data.images.new("aus", w, h, alpha=True)
    img2.pixels = a.ravel()
    img2.filepath_raw = pfad
    img2.file_format = "PNG"
    img2.save()


def main():
    for auftrag in json.load(open(sys.argv[sys.argv.index("--") + 1], encoding="utf-8")):
        szene(auftrag)
        rendern(auftrag["bild"], auftrag.get("gross", 1), auftrag.get("nebel"))
        print("BILD", auftrag["bild"])


if __name__ == "__main__":
    main()
