"""Bilder fuer #977: Klinge mit Hand in der Ich-Sicht (Pose-Mathematik wie WeaponPose.Blade) und in festen Ansichten.

  blender --background --python ansicht_klinge.py -- <modus> <ausgabe.png> [optionen]
Modi:
  ich   <glb> <zeile-der-tabelle|ruhe> <versatz_m>  Ich-Sicht 854 x 480 (Tabelle tabelle-A3.csv, Zeile = Tick*10+1)
  rund  <glb>                                      vier Ansichten (vorn, Seite, hinten, schraeg oben), Nahaufnahme
  nah   <glb> <wo>                                  Nahaufnahme der Hand von zwei Seiten
Optionen: --leer (Datei ohne Hand: blade_hand.glb heute), --msg (Messwerte der Pose ausgeben).
"""
import math, os, sys, json
import bpy
import numpy as np
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(HERE, "vorlage"))
import haltung_klinge as HK  # noqa: E402

TAB = np.loadtxt(os.path.join(HERE, "tabelle-A3.csv"), delimiter=",")
SCHULTER = np.array(HK.SHOULDER)


def pose_zeile(tick):
    if tick is None:
        return dict(HK.RUHE)
    r = TAB[int(round(tick * 10))]
    return dict(roll=r[0], kipp=r[1], gier=r[2], sx=r[3], sy=r[4], sz=r[5])


def laden(pfad):
    vor = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=pfad)
    return sorted(set(bpy.data.objects) - vor, key=lambda o: o.name)


def datei_ecken(ob):
    M = ob.matrix_world
    return np.array([(p[0], p[2], -p[1]) for p in (M @ v.co for v in ob.data.vertices)])


def mm(m):
    return np.array(m, float)


def turn(frm, to):
    c = float(frm @ to)
    q = np.append(np.cross(frm, to), 1 + c)
    q = q / np.linalg.norm(q)
    x, y, z, w = q
    R = np.array(((1 - 2 * (y * y + z * z), 2 * (x * y + z * w), 2 * (x * z - y * w)),
                  (2 * (x * y - z * w), 1 - 2 * (x * x + z * z), 2 * (y * z + x * w)),
                  (2 * (x * z + y * w), 2 * (y * z - x * w), 1 - 2 * (x * x + y * y))))
    return R          # Zeilenvektor: v' = v @ R


def schulterrichtung(m, piv):
    inv = np.linalg.inv(mm(m))
    p = np.append(SCHULTER, 1.0) @ inv
    d = p[:3] - piv
    return d / np.linalg.norm(d)


def ich_szene(glb, tick, versatz, blatt_mit_klinge=True):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    objs = []
    for g_ in glb.split('+'):
        objs += laden(g_)
    p = pose_zeile(tick)
    p["sz"] -= versatz
    m = HK.haltung(p)
    m0 = HK.haltung(dict(HK.RUHE, sz=-versatz))
    info = {}
    mn = 9e9
    for ob in objs:
        if ob.type != "MESH":
            continue
        F = datei_ecken(ob)
        if ob.name == "arm_forearm":
            piv = np.array(ob.location[0:1] + (ob.location[2],) + (-ob.location[1],))
            piv = np.array((ob.location[0], ob.location[2], -ob.location[1]))
            T = turn(schulterrichtung(m0, piv), schulterrichtung(m, piv))
            F = piv + (F - piv) @ T
        C = np.array([HK.punkt(m, v) for v in F]) * HK.SCHRUMPF   # (x, y oben, z vorn)
        info[ob.name] = C
        if ob.name == 'sword':
            info['_F_sword'] = F
        for v, c in zip(ob.data.vertices, C):
            v.co = Vector((c[0], c[2], c[1]))
        ob.matrix_world = Matrix.Identity(4)
    return objs, info


def einrichten(b, h):
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_WORKBENCH"
    sh = sc.display.shading
    sh.light, sh.color_type, sh.show_specular_highlight = "FLAT", "TEXTURE", False
    sh.background_type = "VIEWPORT"
    sh.background_color = (0.13, 0.12, 0.16)
    sc.view_settings.view_transform = "Standard"
    sc.render.resolution_x, sc.render.resolution_y = b, h
    sc.render.image_settings.file_format = "PNG"
    sc.display_settings.display_device = "sRGB"
    for o in bpy.data.objects:
        for s in o.material_slots:
            for n in s.material.node_tree.nodes:
                if n.type == "TEX_IMAGE":
                    n.interpolation = "Closest"


def kamera(pos, ziel, ortho=None, fov=None, up=(0, 0, 1)):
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
    ob.rotation_euler = (Vector(ziel) - Vector(pos)).to_track_quat("-Z", "Y").to_euler()
    cam.clip_start, cam.clip_end = 0.005, 50
    return ob


def rendern(pfad):
    bpy.context.scene.render.filepath = os.path.abspath(pfad)
    bpy.ops.render.render(write_still=True)


def kreuz(pfad):
    """Fadenkreuz (Bildmitte) einzeichnen."""
    pfad = os.path.abspath(pfad)
    img = bpy.data.images.load(pfad)
    w, h = img.size
    a = np.array(img.pixels[:]).reshape(h, w, 4)
    cx, cy = w // 2, h // 2
    a[cy - 1:cy + 1, cx - 8:cx + 8] = (1, 1, 0, 1)
    a[cy - 8:cy + 8, cx - 1:cx + 1] = (1, 1, 0, 1)
    img.pixels = a.ravel(); img.filepath_raw = pfad; img.save()


def ich_bild(glb, tick, versatz, out, mit_kreuz):
    objs, info = ich_szene(glb, tick, versatz)
    einrichten(854, 480)
    kamera((0, 0, 0), (0, 1, 0), fov=70)
    bpy.data.objects["k"].rotation_euler = (math.radians(90), 0, 0)
    rendern(out)
    if mit_kreuz:
        kreuz(out)
    f = (480 / 2) / math.tan(math.radians(35))
    i = int(np.argmax(info["_F_sword"][:, 2]))
    t = info["sword"][i]
    tp = (427 + f * t[0] / t[2], 240 - f * t[1] / t[2])
    fa = info.get("arm_forearm")
    sicht = -1
    if fa is not None:
        # hinteres Ende des Unterarms: Ecken mit der groessten Entfernung zum Drehpunkt (oberste 15 %)
        d = np.linalg.norm(fa - fa.mean(axis=0), axis=1)
        fern = fa[d >= np.quantile(d, 0.85)]
        sichtbar = [c for c in fern if c[2] > HK.NAHEBENE and 0 <= 427 + f * c[0] / c[2] <= 854 and 0 <= 240 - f * c[1] / c[2] <= 480]
        sicht = len(sichtbar)
    mz = {k: round(float(v[:, 2].min()), 4) for k, v in info.items() if not k.startswith("_") and k != "arm_forearm"}
    print("MESS", os.path.basename(out), "tick", tick, "versatz", versatz, "spitze_px", tuple(round(x, 1) for x in tp),
          "abstand_zum_kreuz_px", round(math.hypot(tp[0] - 427, tp[1] - 240), 1), "tiefe", round(float(t[2]), 3),
          "minz", mz, "armende_sichtbar", sicht)


def main():
    a = sys.argv[sys.argv.index("--") + 1:]
    modus, out = a[0], a[1]
    if modus == "ich":
        glb = a[2]; tick = None if a[3] == "ruhe" else float(a[3]); versatz = float(a[4])
        ich_bild(glb, tick, versatz, out, "--kreuz" in a)
    if modus == "serie":
        # serie <praefix> <glb> <versatz1,versatz2,...>: je Versatz Ruhe, Tick 4, Tick 8
        glb = a[2]
        for vs in [float(x) for x in a[3].split(",")]:
            for tk in (None, 4.0, 8.0):
                nm = "ruhe" if tk is None else "t%d" % tk
                ich_bild(glb, tk, vs, "%s_v%02d_%s.png" % (out, round(vs * 100), nm), True)
    if modus == "ansicht":
        # ansicht <out> <glb> <richtung fx,fy,fz> <ziel fx,fy,fz> <ortho_scale>
        bpy.ops.wm.read_factory_settings(use_empty=True)
        laden(a[2])
        d = [float(x) for x in a[3].split(",")]
        z = [float(x) for x in a[4].split(",")]
        bl = lambda v: Vector((v[0], -v[2], v[1]))      # noqa: E731
        einrichten(int(os.environ.get("KH_B", "480")), int(os.environ.get("KH_H", "480")))
        zielp = bl(z)
        up = (0, 0, 1)
        kamera(zielp + bl(d).normalized() * 2.0, zielp, ortho=float(a[5]))
        rendern(out)
    return


main()
