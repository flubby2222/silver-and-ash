"""Bilder zum Probestueck Erdraum (#1402): Nachbau des Geheimraums "nook" in Blender, dazu Modellblaetter.

Kein Spielbild: Raum, Licht und Farbtiefe sind nach assets/shaders/level.fs und LevelRenderer nachgebaut
(Textur x Richtungshelligkeit, Laterne, Nebel 3,25 bis 18,2 m, 15 Bit mit 4x4-Bayer, Augen 1,6 m, 70 Grad, 854 x 480).

Aufruf (Wurzel des Repositorys), nach tools/textures/erdraum.py und bauen.py:
    blender -b -t 2 --factory-startup --python design/proben/grafik/erdraum-paket4-1402/ansichten.py -- [spiel|blaetter|alle]
Ausgabe: ansichten/*.png. Ohne Zufall ohne Seed; zwei Laeufe liefern gleiche Bilder.
"""
import math
import os
import sys
import tempfile

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(HERE))))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(ROOT, "tools", "models"))
import blf  # noqa: E402
import bmesh  # noqa: E402
import bpy  # noqa: E402
import imbuf  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

import bauen as B  # noqa: E402
import holzverbau as HV  # noqa: E402
import erdraum as E  # noqa: E402  (tools/textures, von holzverbau in den Suchpfad gelegt)
from psx import (V, G, FOG_COLOR, MATS, pass_material, set_pass, setup_render, camera, aim, render_passes, compose,  # noqa: E402
                 save_png, write_light)

OUT = os.path.join(HERE, "ansichten")
TEX = os.path.join(HERE, "texturen")
MOD = os.path.join(HERE, "modelle")
H = 4.0                                                        # Raumhoehe des Nachbaus (Auftrag: 3,5 bis 4,5 m)
JOCHE = (0.14, 1.9, 3.75, 6.25, 8.1, 9.86)
NEBEL = np.array((16, 11, 20), float)
BAYER = np.array([0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5], float).reshape(4, 4)


# =================================================================================================================================
# Bildaufbau
# =================================================================================================================================
def spiel(p):
    """Genau die Formel aus assets/shaders/level.fs; Felder von unten nach oben wie gl_FragCoord."""
    base = p["base"][..., :3]
    light = p["light"][..., :1]
    d = p["dist"][..., :1]
    covered = p["base"][..., 3:4] > 0.5
    h, w = d.shape[:2]
    lantern = np.maximum(1 - 0.65 * np.clip(d / 18.2, 0, 1), 0)
    t = np.clip((d - 3.25) / (18.2 - 3.25), 0, 1)
    fog = t * t * (3 - 2 * t)
    col = np.where(covered, base * light * lantern * (1 - fog) + NEBEL / 255 * fog, NEBEL / 255)
    ys, xs = np.mgrid[0:h, 0:w]
    thr = ((BAYER[ys % 4, xs % 4] + 0.5) / 16)[..., None]
    return np.clip(np.floor(np.clip(col, 0, 1) * 31 + thr), 0, 31) / 31 * 255


def rendern(cam, sicht, auge, ziel, fov=70.0, size=(854, 480), modus="spiel", feucht=False):
    setup_render(*size)
    cam.data.type = "PERSP"
    cam.data.angle = math.radians(fov)
    aim(cam, G(V(*auge)), G(V(*ziel)))
    p = render_passes("erd", sicht)
    if feucht:
        naessen(p, weltlage())
    return spiel(p) if modus == "spiel" else compose(p, "ansicht")


# =================================================================================================================================
# Feuchte Flecken: eine Schicht an der WELTPOSITION ueber den Kacheln (so wie es ein Shader koennte, level.fs hat fragPosition)
# =================================================================================================================================
def weltlage():
    """Vierter Durchgang: Weltposition der Erdflaechen (+ 100, damit nichts negativ wird); Modelle und Stein liefern 0."""
    set_pass("pos")
    scene = bpy.context.scene
    path = os.path.join(tempfile.gettempdir(), "erd_pos.exr")
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    img = bpy.data.images.load(path, check_existing=False)
    w, h = img.size
    a = np.array(img.pixels[:]).reshape(h, w, 4)[..., :3]
    bpy.data.images.remove(img)
    return a


def rauschen3(q, seed):
    """Wertrauschen 0..1 an beliebigen Punkten (..., 3); im Shader dieselbe Rechnung mit einem Hash."""
    i = np.floor(q).astype(np.int64)
    f = q - i
    f = f * f * (3 - 2 * f)

    def ecke(dx, dy, dz):
        h = ((i[..., 0] + dx) * 374761393 + (i[..., 1] + dy) * 668265263 + (i[..., 2] + dz) * 2246822519 + seed * 3266489917)
        h &= 0xffffffff
        h = ((h ^ (h >> 13)) * 1274126177) & 0xffffffff
        return (h >> 16) / 65535.0

    x = [ecke(0, j, k) * (1 - f[..., 0]) + ecke(1, j, k) * f[..., 0] for k in (0, 1) for j in (0, 1)]
    y0 = x[0] * (1 - f[..., 1]) + x[1] * f[..., 1]
    y1 = x[2] * (1 - f[..., 1]) + x[3] * f[..., 1]
    return y0 * (1 - f[..., 2]) + y1 * f[..., 2]


def feuchte(x, y, z):
    """Wie nass eine Stelle ist (etwa 0..1): grosse Flecken, an Waenden in die Laenge gezogen (Sickerwasser laeuft ab),
    mehr unter der Decke (kommt vom Kirchhof darueber) und am Boden (sammelt sich)."""
    q = np.stack([x * 0.8, y * 0.62, z * 0.8], -1)
    n = 0.62 * rauschen3(q, 5) + 0.26 * rauschen3(q * 2.7, 6) + 0.12 * rauschen3(q * 7.0, 7)
    unten = np.clip((0.6 - y) / 0.6, 0, 1) * (y > 0.01)
    return n + 0.12 * unten


def rinnen(x, y, z):
    """Ablaufspuren an den Waenden (0..1): Wasser kommt von oben, jede Spur ist verschieden lang und laeuft unten aus."""
    u = x + z                                                  # an einer Wand ist eine der beiden fest
    wackel = (rauschen3(np.stack([u * 0.0, y * 2.5, u * 0.0], -1), 11) - 0.5) * 0.12
    spur = rauschen3(np.stack([(u + wackel) * 2.1, u * 0.0, (x - z) * 0.03], -1), 9)
    lang = 0.3 + 3.6 * rauschen3(np.stack([u * 1.3, u * 0.0, u * 0.0], -1), 10)
    ende = np.clip((y - (H - lang)) / 0.7, 0, 1)               # unteres Ende franst aus
    nass = np.clip((spur - 0.74 + 0.10 * np.clip((y - (H - 1.0)), 0, 1)) / 0.07, 0, 1) * ende   # oben breiter
    return nass * ((y > 0.01) & (y < H - 0.01))


def naessen(p, lage):
    """Feuchte Erdpixel um Stufen der Erd-Reihe dunkler (bleibt in der Rampe), der Rand als Punktmuster. Gerastert wird im
    Raster von 2 x 2 Texeln der Flaeche (1/32 m), damit die Punkte an der Wand haften (Regel 33)."""
    da = lage[..., 0] > 50
    w = lage - 100                                             # Blender-Achsen (x, -vorn, oben)
    x, y, z = w[..., 0], w[..., 2], -w[..., 1]
    s = 32.0
    liegend = (np.abs(y) < 0.005) | (np.abs(y - H) < 0.005) | (np.abs(y - 2.9) < 0.005)
    iu = np.floor(np.where(liegend, x, x + z) * s + 0.001).astype(np.int64)
    iv = np.floor(np.where(liegend, z, y) * s + 0.001).astype(np.int64)
    mx = np.where(liegend, (iu + 0.5) / s, x)
    my = np.where(liegend, y, (iv + 0.5) / s)
    mz = np.where(liegend, (iv + 0.5) / s, z)
    n = feuchte(mx, my, mz)
    ramp = np.array(HV.ERDE, float)
    base = p["base"][..., :3] * 255
    d = ((base[..., None, :] - ramp) ** 2).sum(-1)
    stufe = d.argmin(-1)
    erde = da & (d.min(-1) < 9)
    punkt = BAYER[iv % 4, iu % 4] / 16.0                       # 0..1 je 2-Texel-Feld
    saum = np.clip((n - 0.555) / 0.05, 0, 1)                   # 0 trocken .. 1 nass
    an_wand = ~liegend
    saum = np.maximum(saum, rinnen(mx, my, mz) * an_wand)
    nass = erde & (saum > punkt)
    kern = erde & (n > 0.66)
    neu = np.clip(stufe - 2 * nass - 1 * kern, 0, len(ramp) - 1)
    # Glanz: nur in den tiefsten Lachen am Boden, sehr vereinzelt (an Waenden sah er wie Schnee aus)
    zufall = (iu * 374761393 + iv * 668265263) & 0xffffffff
    zufall = (((zufall ^ (zufall >> 13)) * 1274126177) & 0xffffffff) >> 16
    glanz = erde & liegend & (my < 0.05) & (n > 0.70) & (zufall % 97 == 0)
    neu = np.where(glanz, np.clip(stufe + 2, 0, len(ramp) - 1), neu)
    p["base"][..., :3] = np.where(erde[..., None], ramp[neu] / 255.0, p["base"][..., :3])


def ortho(cam, sicht, richtung, mitte, hoehe, size, grund=None):
    """Parallele Ansicht aus 'richtung' (Spiel-Achsen); hoehe = Meter in der Bildhoehe."""
    setup_render(*size)
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = hoehe                              # sensor_fit VERTICAL: gilt fuer die Bildhoehe
    d = Vector(G(V(*richtung))).normalized()
    c = Vector(G(V(*mitte)))
    aim(cam, c + d * 30, c)
    p = render_passes("erd", sicht)
    img = compose(p, "ansicht")
    if grund is not None:
        img = np.where(p["base"][..., 3:4] > 0.5, img, np.array(grund, float))
    return img


def text(img, s, x, y, size=24, color=(235, 235, 235), bold=False):
    """Schrift in ein Feld mit Zeile 0 oben."""
    f = blf.load("C:/Windows/Fonts/" + ("arialbd.ttf" if bold else "arial.ttf"))
    blf.size(f, size)
    w, _ = blf.dimensions(f, s)
    W, Hh = int(w) + 8, int(size * 1.6)
    ib = imbuf.new((W, Hh))
    blf.color(f, 1, 1, 1, 1)
    blf.position(f, 4, int(size * 0.4), 0)
    with blf.bind_imbuf(f, ib):
        blf.draw_buffer(f, s)
    tmp = os.path.join(tempfile.gettempdir(), "erd_txt.png")
    ib.filepath = tmp
    imbuf.write(ib)
    im = bpy.data.images.load(tmp)
    im.colorspace_settings.name = "Non-Color"
    a = np.array(im.pixels[:], np.float32).reshape(Hh, W, 4)[::-1, :, 3]
    bpy.data.images.remove(im)
    hh, ww = img.shape[:2]
    ye, xe = min(hh, y + Hh), min(ww, x + W)
    m = (a[:ye - y, :xe - x] > 0.5)[..., None]
    img[y:ye, x:xe] = np.where(m, np.array(color, float), img[y:ye, x:xe])


def blit(sheet, tile_bottom_up, x, y):
    t = tile_bottom_up[::-1]
    sheet[y:y + t.shape[0], x:x + t.shape[1]] = t


def speichern(img_bottom_up, name, label=None):
    img = img_bottom_up
    if label:
        top = img[::-1].copy()
        top[-26:] = NEBEL
        text(top, label, 8, top.shape[0] - 27, 15, (170, 165, 175))
        img = top[::-1]
    save_png(img, os.path.join(OUT, name))


# =================================================================================================================================
# Szene
# =================================================================================================================================
HOME = {}
_mat_cache = {}


def bild(pfad):
    img = bpy.data.images.load(pfad, check_existing=True)
    img.colorspace_settings.name = "Non-Color"
    return img


def material(img, raum=False):
    """raum: Erdflaeche des Raums - nur sie liefert im Lage-Durchgang ihre Weltposition (und kann feucht werden)."""
    schluessel = (img.name, raum)
    if schluessel not in _mat_cache:
        mat = pass_material(f"pm_{int(raum)}_{img.name}", img)
        nt, _, outs = MATS[mat.name]
        if raum:
            geo = nt.nodes.new("ShaderNodeNewGeometry")
            plus = nt.nodes.new("ShaderNodeVectorMath")
            plus.inputs[1].default_value = (100.0, 100.0, 100.0)
            nt.links.new(geo.outputs["Position"], plus.inputs[0])
            outs["pos"] = plus.outputs["Vector"]
        else:
            schwarz = nt.nodes.new("ShaderNodeRGB")
            schwarz.outputs[0].default_value = (0.0, 0.0, 0.0, 1.0)
            outs["pos"] = schwarz.outputs[0]
        _mat_cache[schluessel] = mat
    return _mat_cache[schluessel]


def modell(pfad):
    """GLB laden, Materialien auf Durchgangs-Materialien umstellen; liefert die Netz-Objekte (versteckte Vorlage)."""
    vorher = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=pfad)
    neu = [o for o in bpy.data.objects if o not in vorher]
    bpy.context.view_layer.update()
    netze = [o for o in neu if o.type == "MESH"]
    for o in netze:
        w = o.matrix_world.copy()
        o.parent = None
        o.matrix_world = w
        HOME[o.name] = w
        for slot in o.material_slots:
            tex = next((n.image for n in slot.material.node_tree.nodes if n.type == "TEX_IMAGE"), None)
            if tex is not None:
                slot.material = material(tex)
    for o in neu:
        if o.type != "MESH":
            bpy.data.objects.remove(o)
    return netze


def setzen(vorlage, pos, yaw=0.0):
    """Kopie der Vorlage an Spiel-Position pos mit Gierwinkel (Grad; 90 dreht +x nach -z und +z nach +x)."""
    out = []
    for o in vorlage:
        k = o.copy()
        k.data = o.data.copy()
        bpy.context.scene.collection.objects.link(k)
        k.matrix_world = Matrix.Translation(G(V(*pos))) @ Matrix.Rotation(math.radians(yaw), 4, "Z") @ HOME[o.name]
        out.append(k)
    bpy.context.view_layer.update()
    for k in out:
        write_light(k)
    return out


def flaeche(name, ecken, normale, uvs, img, raum=False):
    bm = bmesh.new()
    uv = bm.loops.layers.uv.verify()
    pts = [Vector(G(V(*p))) for p in ecken]
    n = Vector(G(V(*normale)))
    a = (pts[1] - pts[0]).cross(pts[2] - pts[0])
    if a.dot(n) < 0:
        pts, uvs = pts[::-1], uvs[::-1]
    face = bm.faces.new([bm.verts.new(p) for p in pts])
    for loop, q in zip(face.loops, uvs):
        loop[uv].uv = q
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    obj["smooth"] = False
    obj.data.materials.append(material(img, raum))
    bpy.context.scene.collection.objects.link(obj)
    write_light(obj)
    return obj


def streuung(i, j, w=0):
    """Feste, gut gemischte Zahl je Kachel (ohne lange Reihen gleicher Varianten)."""
    h = (i * 374761393 + j * 668265263 + w * 2246822519) & 0xffffffff
    h = ((h ^ (h >> 13)) * 1274126177) & 0xffffffff
    return h >> 16


class Erde(list):
    """Erd-Kacheln einer Flaeche (8 m; Waende quer 6,4 m, siehe WAND_S). Das Spiel waehlt je Raum eine Variante; der Nachbau nimmt die erste."""


# Wandabwicklung: s = Weg in Metern rund um den Raum, je Wandseite eine Zeile; an allen Ecken (auch an der Tuerzelle) ohne Sprung.
# Der Umfang ist 32 m. Mit 8 m je Kachel quer waeren gegenueberliegende Waende gleich (halber Umfang = 2 ganze Kacheln); darum
# liegen quer 5 statt 4 Kacheln im Umfang (6,4 m je Kachel, 80 statt 64 Texel/m): gegenueber ist um eine halbe Kachel versetzt.
# Am Kachelbild selbst aendert das nichts; die Hoehe bleibt 8 m. Gespiegelte Waende an der Ecke ergaben Schmetterlingsmuster.
# Versatz und 6,4 m quer sind ein vorlaeufiger Vorschlag der Leitung, noch kein Urteil; entschieden wird am Spielbild in #1416.
WAND_WEITE = 6.4
WAND_S = {"hinten": lambda x: 10 - x, "x0": lambda z: 16 - z, "tuer": lambda x: 16 + x, "x10": lambda z: 26 + z,
          "zelle_x4": lambda z: 20 - z, "zelle_x6": lambda z: 22 + z}


def ebene(name, achse, wert, a0, a1, b0, b1, normale, bilder, kachel=1.0, seite=None):
    """Ebene Flaeche in 1-m-Kacheln (UV = Welt in Metern). achse: 'x' (a = z, b = y), 'z' (a = x, b = y), 'y' (a = x, b = z).
    bilder: Liste von Varianten, je Kachel per fester Streuung gewaehlt."""
    out = []
    i = math.floor(a0)
    while i < a1 - 1e-6:
        j = math.floor(b0)
        while j < b1 - 1e-6:
            u0, u1 = max(a0, i), min(a1, i + 1)
            v0, v1 = max(b0, j), min(b1, j + 1)
            if u1 - u0 > 1e-6 and v1 - v0 > 1e-6:
                q = [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]
                if achse == "x":
                    ecken = [(wert, b, a) for a, b in q]
                elif achse == "z":
                    ecken = [(a, b, wert) for a, b in q]
                else:
                    ecken = [(a, wert, b) for a, b in q]
                if isinstance(bilder, Erde):                    # eine Variante je Raum, ueber die Weltlage gelegt
                    if seite:
                        uvs = [(WAND_S[seite](a) / WAND_WEITE, b / E.METER) for a, b in q]
                    else:
                        uvs = [(a / E.METER, b / E.METER) for a, b in q]
                    img = bilder[0]
                else:
                    uvs = [(a - i, b - j) for a, b in q]
                    img = bilder[streuung(i, j, int(wert * 4)) % len(bilder)]
                out.append(flaeche(f"{name}_{i}_{j}", ecken, normale, uvs, img, isinstance(bilder, Erde)))
            j += 1
        i += 1
    return out


def erdraum(vorlagen, vorne=True):
    """Der Nachbau: Geheimraum 10 x 6 m, Tuerzelle, gemauerter Gang davor. vorne=False: ohne Tuerwand, Zelle und Gang
    (Blick von aussen aus 10 m auf den ganzen Raum)."""
    wand, boden, decke = (Erde(bild(os.path.join(TEX, f"erde_{n}_{v}.png")) for v in "abcd") for n in ("wall", "floor", "ceiling"))
    atex = os.path.join(ROOT, "assets", "textures")
    st_wand = [bild(os.path.join(atex, f"catacomb_wall{v}.png")) for v in ("", "_b", "_c", "_d")]
    st_boden = [bild(os.path.join(atex, f"catacomb_floor{v}.png")) for v in ("", "_b")]
    st_decke = [bild(os.path.join(atex, f"catacomb_ceiling{v}.png")) for v in ("", "_b")]
    o = []
    # Erdraum x 0..10, z 0..6
    o += ebene("boden", "y", 0.0, 0, 10, 0, 6, (0, 1, 0), boden)
    o += ebene("decke", "y", H, 0, 10, 0, 6, (0, -1, 0), decke)
    o += ebene("w_hinten", "z", 6.0, 0, 10, 0, H, (0, 0, -1), wand, seite="hinten")
    o += ebene("w_x0", "x", 0.0, 0, 6, 0, H, (1, 0, 0), wand, seite="x0")
    o += ebene("w_x10", "x", 10.0, 0, 6, 0, H, (-1, 0, 0), wand, seite="x10")
    raum = list(o)
    o += ebene("w_tuer_l", "z", 0.0, 0, 4, 0, H, (0, 0, 1), wand, seite="tuer")
    o += ebene("w_tuer_r", "z", 0.0, 6, 10, 0, H, (0, 0, 1), wand, seite="tuer")
    o += ebene("w_tuer_o", "z", 0.0, 4, 6, 2.86, H, (0, 0, 1), wand, seite="tuer")
    # Tuerzelle z -2..0: hinten (zum Gang) Stein, ab dem Durchbruch bei z = -1 Erde
    o += ebene("t_boden_e", "y", 0.0, 4, 6, -1, 0, (0, 1, 0), boden)
    o += ebene("t_boden_s", "y", 0.0, 4, 6, -2, -1, (0, 1, 0), st_boden)
    o += ebene("t_decke_e", "y", 2.90, 4, 6, -1, 0, (0, -1, 0), decke)
    o += ebene("t_decke_s", "y", 3.5, 4, 6, -2, -1, (0, -1, 0), st_decke)
    for x, n in ((4.0, 1), (6.0, -1)):
        o += ebene(f"t_wand_e{n}", "x", x, -1, 0, 0, 2.9, (n, 0, 0), wand, seite="zelle_x4" if x == 4.0 else "zelle_x6")
        o += ebene(f"t_wand_s{n}", "x", x, -2, -1, 0, 3.5, (n, 0, 0), st_wand)
    o += ebene("t_sturz", "z", -1.0, 4, 6, 2.9, 3.5, (0, 0, -1), st_wand)
    o += ebene("t_fuge", "z", -1.0, 4, 6, 2.9, 3.0, (0, 0, 1), st_wand)
    # Gemauerter Gang davor x 3..7, z -9..-2
    o += ebene("g_boden", "y", 0.0, 3, 7, -9, -2, (0, 1, 0), st_boden)
    o += ebene("g_decke", "y", 3.5, 3, 7, -9, -2, (0, -1, 0), st_decke)
    o += ebene("g_l", "x", 3.0, -9, -2, 0, 3.5, (1, 0, 0), st_wand)
    o += ebene("g_r", "x", 7.0, -9, -2, 0, 3.5, (-1, 0, 0), st_wand)
    o += ebene("g_end_l", "z", -2.0, 3, 4, 0, 3.5, (0, 0, -1), st_wand)
    o += ebene("g_end_r", "z", -2.0, 6, 7, 0, 3.5, (0, 0, -1), st_wand)
    o += ebene("g_ruecken", "z", -9.0, 3, 7, 0, 3.5, (0, 0, 1), st_wand)
    if not vorne:
        for ob in o[len(raum):]:
            ob.hide_render = True
        o = raum

    # Holzverbau
    for x in JOCHE:
        o += setzen(vorlagen["joch_h40"], (x, 0, 0))
    for n, (a, b) in enumerate(zip(JOCHE[:-1], JOCHE[1:])):
        o += setzen(vorlagen[f"decke_{n}"], (a, 0, 0))
        o += setzen(vorlagen[f"wand_{n}"], (b, 0, 6.0), 180)
        if n != 2 and vorne:                                  # im Feld der Tuer keine Bretter an der Tuerwand
            o += setzen(vorlagen[f"wand_{n}"], (a, 0, 0))
    if vorne:
        o += setzen(vorlagen["tuerstock"], (5.0, 0, -0.14))
        o += setzen(vorlagen["bruchkante"], (5.0, 0, -1.0))
    for pos, yaw in (((0.75, 0, 0.05), 0), ((9.1, 0, 5.95), 180), ((0.05, 0, 3.6), 90), ((9.95, 0, 2.3), -90),
                     ((2.9, 0, 5.95), 180)):
        o += setzen(vorlagen["erdhaufen"], pos, yaw)
    for pos, yaw in (((2.7, H, 2.6), 0), ((5.3, H, 3.9), 110), ((7.3, H, 2.45), 200), ((0.8, H, 4.4), 75),
                     ((9.2, H, 1.2), 310), ((4.3, H, 5.75), 40), ((6.9, H, 5.8), 160)):
        o += setzen(vorlagen["wurzeln"], pos, yaw)
    return o


def beute():
    a = os.path.join(ROOT, "assets", "models")
    o = []
    o += setzen(modell(os.path.join(a, "chest.glb")), (5.0, 0.32, 3.3), 180)
    o += setzen(modell(os.path.join(a, "phiole_a.glb")), (3.9, 0.3, 2.6), 20)
    o += setzen(modell(os.path.join(a, "schluessel_a.glb")), (6.05, 0.25, 2.5), 25)
    o += setzen(modell(os.path.join(a, "munition_d.glb")), (3.1, 0.2, 3.4), 0)
    return o


# Bretter je Feld (Hoehe, Breite): meist dicht am Fuss, wo die Erde drueckt; einzelne hoeher, keine Leiter
WANDBRETTER = (((0.17, 0.26), (0.45, 0.24), (0.72, 0.22)), ((1.3, 0.22),), ((0.18, 0.28), (0.5, 0.24)),
               ((2.05, 0.22), (2.3, 0.2)), ((0.19, 0.27), (0.46, 0.22)))


def vorlagen_laden():
    """Eigene Teile: feste aus modelle/, die Verzug-Felder werden je Feldlaenge neu gebaut."""
    v = {n: modell(os.path.join(MOD, f"erd_{n}.glb")) for n in ("joch_h40", "tuerstock", "bruchkante", "erdhaufen", "wurzeln")}
    tmp = tempfile.mkdtemp(prefix="erd_verzug_")
    for n, (a, b) in enumerate(zip(JOCHE[:-1], JOCHE[1:])):
        caps = [B.vier(-0.14, 0.14, H - 0.07, H - 0.07, 0, B.S), B.vier(b - a - 0.14, b - a + 0.14, H - 0.07, H - 0.07, 0, B.S),
                B.vier(-1, 4, H, H, 0, B.S)]
        for name, bau, verd in ((f"decke_{n}", HV.deckenverzug(b - a, H, B.S, seed=5 + 2 * n), caps),
                                (f"wand_{n}", HV.wandverzug(b - a, WANDBRETTER[n], seed=7 + n), [B.vier(-1, 4, 0, H, 0, 0)])):
            ob = B.bauen(name, bau, 48.0, verd, 0.2, tmp)
            for slot in ob.material_slots:
                img = next(nd.image for nd in slot.material.node_tree.nodes if nd.type == "TEX_IMAGE")
                slot.material = material(img)
            bpy.context.view_layer.update()
            HOME[ob.name] = ob.matrix_world.copy()
            v[name] = [ob]
    return v


# =================================================================================================================================
# Ansichten
# =================================================================================================================================
LABEL = "Kein Spielbild - Nachbau in Blender (Probestueck #1402); das echte Spielbild wird nachgereicht."


def spielbilder(cam):
    v = vorlagen_laden()
    beute_liste = beute()
    szene = erdraum(v) + beute_liste
    for name, auge, ziel in (("abnahme_erdraum_spiel.png", (5.0, 1.6, 0.05), (5.0, 1.15, 4.0)),
                             ("uebergang_stein_erde_spiel.png", (5.55, 1.6, -4.3), (4.75, 1.35, 0.5)),
                             ("ecke_spiel.png", (0.9, 1.6, 0.9), (7.0, 1.3, 4.6)),
                             ("nah_joch_spiel.png", (2.9, 1.6, 2.6), (3.8, 1.9, 6.0)),
                             ("decke_spiel.png", (5.0, 1.6, 0.6), (5.0, 3.4, 3.6)),
                             ("eckprobe_hinten_x0.png", (2.3, 1.6, 3.9), (0.0, 1.5, 6.0)),       # Ecken: kein Sprung
                             ("eckprobe_hinten_x10.png", (7.7, 1.6, 3.9), (10.0, 1.5, 6.0))):
        speichern(rendern(cam, szene, auge, ziel, feucht=True), name, LABEL)
    for o in szene:
        o.hide_render = True
    ganz = erdraum(v, vorne=False) + szene[-len(beute_liste):]
    for o in ganz:
        o.hide_render = False
    speichern(rendern(cam, ganz, (5.0, 1.6, -4.0), (5.0, 1.6, 6.0), feucht=True), "raum_10m.png",
              LABEL.split(";")[0] + "; 10 m zur Rueckwand, Tuerwand ausgeblendet.")
    return szene


def modellblaetter(cam):
    grund = (58, 54, 62)
    joch = modell(os.path.join(MOD, "erd_joch_h40.glb"))
    j0 = setzen(joch, (0, 0, 0))
    # Blatt Joch: vier Ansichten, mit/ohne Schattierung, Atlas
    W = 1600
    sheet = np.zeros((1270, W, 3)) + NEBEL
    text(sheet, "Joch (H 4,0 m, Spannweite 6 m): 548 Dreiecke, Atlas 256 x 512 bei 64 px/m", 12, 8, 28, bold=True)
    blit(sheet, ortho(cam, j0, (1, 0, 0), (0, 2.0, 3.0), 4.7, (640, 470), grund), 12, 90)
    text(sheet, "vorn", 12, 58)
    blit(sheet, ortho(cam, j0, (0, 0, -1), (0, 2.0, 3.0), 4.7, (220, 470), grund), 662, 90)
    text(sheet, "Seite", 662, 58)
    blit(sheet, ortho(cam, j0, (-1, 0, 0), (0, 2.0, 3.0), 4.7, (640, 470), grund), 892, 90)
    text(sheet, "hinten", 892, 58)
    text(sheet, "schräg oben", 12, 576)
    blit(sheet, rendern(cam, j0, (5.2, 6.0, -2.2), (0.0, 2.2, 3.0), 46, (640, 640), "ansicht"), 12, 610)
    # mit/ohne gebackene Schattierung, Ausschnitt Kopf
    tmp = tempfile.mkdtemp(prefix="erd_ohne_")
    bau, dichte, verd, weite = B.teile()["joch_h40"]
    ohne = B.bauen("ohne", bau, dichte, verd, weite, tmp, schattierung=False)
    for slot in ohne.material_slots:
        img = next(nd.image for nd in slot.material.node_tree.nodes if nd.type == "TEX_IMAGE")
        slot.material = material(img)
    bpy.context.view_layer.update()
    write_light(ohne)
    for k, (obj, titel) in enumerate((([ohne], "ohne Backen"), (j0, "mit Backen (Regel 33)"))):
        blit(sheet, rendern(cam, obj, (2.7, 2.7, 2.9), (0.0, 3.25, 0.6), 45, (300, 300), "ansicht"), 668 + k * 310, 610)
        text(sheet, titel, 668 + k * 310, 576)
        blit(sheet, rendern(cam, obj, (1.7, 1.2, 2.0), (0.0, 0.45, 0.2), 42, (300, 300), "ansicht"), 668 + k * 310, 920)
    atlas = np.round(HV._bild_laden(os.path.join(MOD, "erd_joch_h40.png")))
    a2 = np.repeat(np.repeat(atlas, 1, 0), 1, 1)
    blit(sheet, a2, 1300, 610)
    text(sheet, "Atlas 1:1", 1300, 576)
    save_png(sheet[::-1], os.path.join(OUT, "blatt_joch.png"))

    # Blatt Vergleich: gleicher Massstab neben zwei Modellen der Architektur
    a = os.path.join(ROOT, "assets", "models")
    pfeiler = modell(os.path.join(a, "wall_pillar_room_a.glb"))
    rahmen = modell(os.path.join(a, "door_frame_normal_a.glb"))
    stock = modell(os.path.join(MOD, "erd_tuerstock.glb"))
    for o in bpy.data.objects:
        if o.type == "MESH":
            o.hide_render = True
    reihe = setzen(joch, (0, 0, 0), 0)                     # von +x aus gesehen: links ist das groessere z
    reihe_k = []
    for vorlage, z, yaw in ((pfeiler, -1.3, 90), (rahmen, -3.5, 90), (stock, -6.2, 90)):
        reihe_k += setzen(vorlage, (0, 0, z), yaw)
    sheet = np.zeros((660, 1600, 3)) + NEBEL
    text(sheet, "Gleiche Kamera, gleicher Maßstab: Joch | Wandpfeiler Raum (Spiel) | Türrahmen normal (Spiel) | Türstock Erdraum",
         12, 8, 24, bold=True)
    blit(sheet, ortho(cam, reihe + reihe_k, (1, 0.1, 0), (0, 2.3, -0.6), 5.4, (1576, 580), grund), 12, 60)
    save_png(sheet[::-1], os.path.join(OUT, "blatt_vergleich.png"))

    # Blatt Teile
    sheet = np.zeros((900, 1600, 3)) + NEBEL
    text(sheet, "Weitere Teile: " + ", ".join(f"{t} {len(modell(os.path.join(MOD, f'erd_{n}.glb'))[0].data.polygons)}"
                                                for n, t in (("tuerstock", "Türstock"), ("bruchkante", "Bruchkante"),
                                                             ("erdhaufen", "Erdhaufen"), ("wurzeln", "Wurzelbüschel")))
         + " Dreiecke", 12, 8, 26, bold=True)
    for o in bpy.data.objects:
        if o.type == "MESH":
            o.hide_render = True
    eintraege = (("tuerstock", "Türstock", 3.3, 1.45), ("bruchkante", "Bruchkante (Durchbruch)", 3.5, 1.55),
                 ("erdhaufen", "Erdhaufen", 1.9, 0.15), ("wurzeln", "Wurzelbüschel", 1.9, -0.45))
    for k, (n, titel, hoehe, mitte) in enumerate(eintraege):
        teil = setzen(modell(os.path.join(MOD, f"erd_{n}.glb")), (0, 0, 0))
        x0 = 12 + k * 397
        text(sheet, titel + ": vorn, schräg oben", x0, 50, 20)
        blit(sheet, ortho(cam, teil, (0, 0, -1), (0, mitte, 0), hoehe, (385, 385), grund), x0, 82)
        blit(sheet, ortho(cam, teil, (0.7, 0.55, -0.6), (0, mitte, 0), hoehe, (385, 385), grund), x0, 480)
        for o in teil:
            o.hide_render = True
    save_png(sheet[::-1], os.path.join(OUT, "blatt_teile.png"))

    # Texturblatt: je Flaeche vier Varianten (1 Texel = 1 Bildpunkt), darunter ein 1:1-Ausschnitt der Wandvariante a
    sheet = np.zeros((60 + 3 * 292 + 540, 4 * 264 + 12, 3)) + NEBEL
    text(sheet, "Erd-Kacheln 512 x 512 = 8 x 8 m, halbe Groesse: Wand, Boden, Decke a-d", 12, 8, 24, bold=True)
    for r, n in enumerate(("wall", "floor", "ceiling")):
        for k, v in enumerate("abcd"):
            text(sheet, f"erde_{n}_{v}", 12 + k * 264, 44 + r * 292, 17)
            blit(sheet, HV._bild_laden(os.path.join(TEX, f"erde_{n}_{v}.png"))[::2, ::2], 12 + k * 264, 70 + r * 292)
    y0 = 60 + 3 * 292
    text(sheet, "erde_wall_a 1:1 (Ausschnitt 8 x 4 m)", 12, y0, 17)
    blit(sheet, HV._bild_laden(os.path.join(TEX, "erde_wall_a.png"))[:256], 12, y0 + 30)
    text(sheet, "Erd-Reihe (Vorschlag), Stufe 0 bis 11", 540, y0, 17)
    for i, f in enumerate(HV.ERDE):
        sheet[y0 + 30:y0 + 70, 540 + i * 42:540 + i * 42 + 40] = f
    save_png(sheet[::-1], os.path.join(OUT, "blatt_texturen.png"))


def main():
    os.makedirs(OUT, exist_ok=True)
    was = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else "alle"
    for schritt, funktion in (("spiel", spielbilder), ("blaetter", modellblaetter)):
        if was in (schritt, "alle"):
            bpy.ops.wm.read_factory_settings(use_empty=True)
            MATS.clear()
            HOME.clear()
            _mat_cache.clear()
            funktion(camera())


if __name__ == "__main__":
    main()
