"""Bausteine fuer Probeblaetter von Modellen: Text, Einfuegen, Ansichten aus dem Spiel (Augen 1,6 m, 70 Grad, Nebel).

Aus dem Probestueck zu Issue #1000 (bilder.py) ausgelagert, damit jedes weitere Blatt (Drops, Props, Waffen) sie
benutzt statt sie zu kopieren. Kein Code laeuft beim Import. Aufruf aus einem Blender-Skript:

    sys.path.insert(0, ".../tools/models"); import blatt
    blatt.start()                                   # leere Szene, Kamera, Steinraum
    objs = blatt.lade_glb("assets/models/club.glb", "club")      # Teile mit Durchgangs-Material, ohne Eltern
    blatt.platziere(objs, (x, y, z), yaw_grad)      # Spiel-Achsen, Meter
    bild = blatt.spiel(objs + blatt.RAUM, distanz=5.0)           # 854 x 480, Nebel und Koernung wie im Spiel
    blatt.nah(objs, "vorn")                         # 300 x 300 ohne Nebel

Alle Bilder sind Felder (Zeilen von oben, Werte 0..255); zum Speichern save_png(bild[::-1], pfad) aus psx
(Zeile 0 unten!) mit ABSOLUTEM Pfad. Blender muss mit TEMP auf einem Ordner auf D: laufen.
"""

import math
import os
import tempfile

import numpy as np

import blf
import bpy
import imbuf
from mathutils import Matrix

from psx import (V, G, FOG_COLOR, save_image, pass_material, setup_render, camera, aim, render_passes, compose,
                 write_light, stone_textures, build_room, MATS)

HOME = {}
RAUM = []
KAMERA = None
FIGUR = []


def start():
    """Leere Szene, Kamera und Steinraum. Danach lade_glb/platziere/spiel/nah."""
    global KAMERA, RAUM
    bpy.ops.wm.read_factory_settings(use_empty=True)
    MATS.clear()
    HOME.clear()
    KAMERA = camera()
    before = set(bpy.data.objects)
    build_room(stone_textures(tempfile.mkdtemp(prefix="blatt_stein_")))
    RAUM = [o for o in bpy.data.objects if o not in before and o.type == "MESH"]
    return KAMERA


def text(img, s, x, y, size=30, color=(235, 235, 235), bold=False):
    f = blf.load("C:/Windows/Fonts/" + ("arialbd.ttf" if bold else "arial.ttf"))
    blf.size(f, size)
    w, h = blf.dimensions(f, s)
    W, H = int(w) + 8, int(size * 1.6)
    ib = imbuf.new((W, H))
    blf.color(f, 1, 1, 1, 1)
    blf.position(f, 4, int(size * 0.4), 0)
    with blf.bind_imbuf(f, ib):
        blf.draw_buffer(f, s)
    tmp = os.path.join(tempfile.gettempdir(), "blatt_txt.png")
    ib.filepath = tmp
    imbuf.write(ib)
    im = bpy.data.images.load(tmp)
    im.colorspace_settings.name = "Non-Color"
    a = np.array(im.pixels[:], np.float32).reshape(H, W, 4)[::-1, :, 3]
    bpy.data.images.remove(im)
    hh, ww = img.shape[:2]
    ye, xe = min(hh, y + H), min(ww, x + W)
    m = (a[:ye - y, :xe - x] > 0.5)[..., None]
    img[y:ye, x:xe] = np.where(m, np.array(color, float), img[y:ye, x:xe])


def blit(sheet, tile, x, y):
    h, w = min(tile.shape[0], sheet.shape[0] - y), min(tile.shape[1], sheet.shape[1] - x)
    sheet[y:y + h, x:x + w] = tile[:h, :w]


def vergroessern(bild, faktor):
    """Punktfilter: jedes Pixel wird faktor x faktor."""
    return np.repeat(np.repeat(bild, faktor, axis=0), faktor, axis=1)


def blatt_leer(h, w):
    return np.zeros((h, w, 3)) + FOG_COLOR


def lade_glb(path, name):
    """glb importieren, Material auf Durchgangs-Material (Textur/Licht/Entfernung), Teile ohne Eltern. Liefert die Teile."""
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=path)
    objs = [o for o in bpy.data.objects if o not in before and o.type == "MESH"]
    cache = {}
    for o in objs:
        for slot in o.material_slots:
            tex = next((n.image for n in slot.material.node_tree.nodes if n.type == "TEX_IMAGE"), None)
            if tex is not None:
                cache.setdefault(tex.name, pass_material(f"pm_{name}_{tex.name}", tex))
                slot.material = cache[tex.name]
        mw = o.matrix_world.copy()
        o.parent = None
        o.matrix_world = mw
        o.name = f"{name}_{o.name}"
        HOME[o.name] = o.matrix_world.copy()
    return objs


def platziere(objs, pos, yaw=0.0):
    """Teile auf Spiel-Position pos (Fusspunkt), um die Senkrechte um yaw Grad gedreht; ihre Grundlage ist HOME."""
    for o in objs:
        o.matrix_world = Matrix.Translation(G(V(*pos))) @ Matrix.Rotation(math.radians(yaw), 4, "Z") @ HOME[o.name]
    bpy.context.view_layer.update()
    for o in objs:
        write_light(o)


def verstecke(*gruppen):
    for g in gruppen:
        platziere(g, (60, 0, 60))


def ausdehnung(objs):
    lo, hi = np.full(3, 1e9), np.full(3, -1e9)
    for o in objs:
        for c in o.bound_box:
            p = o.matrix_world @ V(*c)
            g = (p.x, p.z, -p.y)
            lo, hi = np.minimum(lo, g), np.maximum(hi, g)
    return lo, hi


def render(sichtbar, loc, target, fov, size, mode):
    setup_render(*size)
    KAMERA.data.angle = math.radians(fov)
    aim(KAMERA, loc, target)
    return compose(render_passes("bt", sichtbar), mode)[::-1]


def spiel(sichtbar, distanz=5.0, size=(854, 480), eye_y=1.6, tgt_y=0.9, fov=70):
    """Spielansicht: Augen eye_y, Blick auf (0, tgt_y, 0), Kamera distanz vor dem Ursprung, Nebel und Koernung."""
    return render(sichtbar, G(V(0, eye_y, distanz)), G(V(0, tgt_y, 0)), fov, size, "spiel")


VIEWS = {"vorn": V(0, .1, 1), "Seite": V(1, .1, 0), "hinten": V(0, .1, -1), "schräg oben": V(.6, .9, .7)}


def nah(objs, view, size=(300, 300), fov=30, abstand=2.4):
    """Nahansicht ohne Nebel von der Seite view (Schluessel von VIEWS), Teile stehen am Ursprung."""
    lo, hi = ausdehnung(objs)
    c = V(*((lo + hi) / 2))
    r = float(max(hi - lo))
    d = VIEWS[view].normalized()
    return render(objs, G(c + d * r * abstand), G(c), fov, size, "ansicht")


# --- Lage wie im Spiel (WeaponLoot.Frames / WeaponPicture) ----------------------------------------------------------

_GM = np.array([[1, 0, 0], [0, 0, -1], [0, 1, 0]], float)      # Spiel -> Blender (Spalten-Vektoren)


def _rot_y(d):
    c, s = math.cos(math.radians(d)), math.sin(math.radians(d))
    return np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]])        # Zeilenvektor-Konvention des Spiels, als Spalte: x'=x c+z s


def _rot_x(d):
    c, s = math.cos(math.radians(d)), math.sin(math.radians(d))
    return np.array([[1, 0, 0], [0, c, -s], [0, s, c]])


def _rot_z(d):
    c, s = math.cos(math.radians(d)), math.sin(math.radians(d))
    return np.array([[c, -s, 0], [s, c, 0], [0, 0, 1]])


def lege_wie_spiel(objs, spitze_rechts=True, roll=0.0, tilt=-35.0, laenge=0.8, tiefster=0.12):
    """Setzt HOME der Teile so, wie das Spiel eine Waffe als Beute legt (WeaponLoot.Frames): Datei mit Spitze +z nach
    rechts (+x) drehen (spitze_rechts), um roll rollen, auf die Mitte des Kastens setzen, um tilt neigen (negativ: Spitze nach unten, wie WeaponLoot.TipDownDegrees), so skalieren,
    dass die laengste Seite VOR dem Anheben laenge misst, und bis tiefster (m) anheben. Gerechnet mit den echten Ecken,
    wie im Spiel (TexturedModel.RestCorners), nicht mit dem Kasten. Liefert den Massstab."""
    pre = (_rot_x(roll) @ _rot_y(90.0)) if spitze_rechts else _rot_x(roll)
    m = _rot_z(tilt) @ pre
    pts = []
    for o in objs:
        for v in o.data.vertices:
            p = o.matrix_world @ v.co
            pts.append(pre @ np.array([p.x, p.z, -p.y]))
    pts = np.array(pts)
    lo, hi = pts.min(axis=0), pts.max(axis=0)
    scale = laenge / float((hi - lo).max())
    centre = _rot_z(tilt) @ ((lo + hi) / 2)
    low = float(((pts @ _rot_z(tilt).T)[:, 1] - centre[1]).min()) * scale
    t = np.array([-centre[0] * scale, -centre[1] * scale + (tiefster - low), -centre[2] * scale])
    full = np.eye(4)
    full[:3, :3] = m * scale
    full[:3, 3] = t
    gb = np.eye(4)
    gb[:3, :3] = _GM
    conj = gb @ full @ np.linalg.inv(gb)
    for o in objs:
        HOME[o.name] = Matrix(conj.tolist()) @ HOME[o.name]
    return scale
