"""Gewehr und Donnerbuechse des Jaegers, abgenommene Entwuerfe aus dem Probestueck zu Issue #839

Erzeuger fuer das Spiel (Issue #859, Textur Issue #1476). Zwei Waffen, je eine Datei, zwei Knoten, je eine Textur 128 x 128:

  rifle.glb        Gewehr b "Dornbuechse" mit Griff g2 "Schaftgriff" (Urteil des Menschen zu Runde 2)
  blunderbuss.glb  Donnerbuechse a "Glockenmaul" mit Griff g3 "Kolbenhals" (Urteil des Menschen zu Runde 2)
  rifle.png, blunderbuss.png  die Bilder (in den glb stecken sie eingebettet; das Material heisst wie in der Probe "gewehr_donner")

Knoten: "gun" (alles Starre, Ursprung am Griff = Drehpunkt in der Hand) und "cock" (der Hahn, eigener Drehpunkt). Spitze
des Laufs +z, Schloss auf der Seite x < 0 im Skript. Massstab 1,8 eingebacken wie bei allen Waffen in der Hand, flach
schattiert, rundum geschlossen. Kein eigener Aermel: das Spiel nimmt die alte Pistolenhand (old_pistol_hand.glb, seit #1358; vorher pistol_hand.glb, Regel 30 der
Art Bible: die Faust ist die Stulpe).

Das Skript fasst die Skripte der abgenommenen Probe zusammen (Zweig feat/gewehr-donnerbuechse-probe-839, Commit 4854d328:
entwuerfe.py und runde-2/griffe.py; die Entwuerfe, die nicht abgenommen wurden, und die Griffe g1 sowie g2/g3 der jeweils
anderen Waffe sind weggelassen).

Zwei Schritte, beide geprueft (SHA-256 unten); weicht etwas ab, bricht es ab und schreibt nichts nach assets/:
  1. Die Form, wie abgenommen: Byte fuer Byte runde-2/gewehr-b-g2-schaftgriff.glb, runde-2/donner-a-g3-kolbenhals.glb und
     runde-2/gewehr-donner.png (noch mit dem ersten, gemeinsamen Bild).
  2. Die angenommene Textur aus Issue #1378 (tools/models/langwaffen_textur.py: eigene Abwicklung und Bemalung je Waffe,
     Dreiecke und Normalen unveraendert): Byte fuer Byte design/proben/grafik/langwaffen-textur-1378/.

Aufruf (aus dem Repository-Wurzelverzeichnis, TEMP und TMP auf einen Zwischenordner setzen):
    "D:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python tools/models/long_weapons.py

Schreibt assets/models/rifle.glb, blunderbuss.glb, rifle.png und blunderbuss.png. Danach:
python tools/models/checksums.py. Herkunft: alles per Skript, nichts heruntergeladen.
"""

import os as _os, sys as _sys; _sys.path.append(_os.path.join(_os.path.dirname(_os.path.abspath(__file__)), ".."))
import arbeitsordner  # noqa: E402,F401  temporary files go to tmp/t of this worktree (#1563)
import importlib.util
import math
import os
import sys
import hashlib
import shutil

import numpy as np

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
OUT_DIR = os.path.join(ROOT, "assets", "models")
_spec = importlib.util.spec_from_file_location(
    "armbrust_gemeinsam", os.path.join(ROOT, "design", "proben", "grafik", "stake-crossbow-203", "runde-1", "armbrust_gemeinsam.py"))
AG = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(AG)
import bpy  # noqa: E402
import langwaffen_textur  # noqa: E402
from mathutils import Matrix  # noqa: E402
from psx import (V, Part, rects_from_pixels, vnoise, save_image, export_material, pose, bake_scale, export_glb)  # noqa: E402

TEX = 128
SCALE = 1.8

# Die Form: die abgenommenen Dateien der Probe #839 (runde-2/...), Datei name -> SHA-256.
ACCEPTED = {
    "rifle.glb": "540e1df13d5d8e7703a309d311d01c0cfa90a5c84138ff3de826341e616fa3dd",
    "blunderbuss.glb": "f43edb8ed5b4bea2b645d94af22fbbd7fcd57c99f97663285dc8215fcab8276c",
    "gewehr-donner.png": "26750797a2e9937b465c4fabadfd24145afeefa1fd59b49c9bab44166bfa7ed8",
}
# Das Spiel: die angenommenen Dateien der Probe #1378 (design/proben/grafik/langwaffen-textur-1378/).
PAINTED = {
    "rifle.glb": "9d210539b65a8f2f43bad4a346fdc29a5662a46f887782a5625108fca08f5f24",
    "rifle.png": "3191b5aa1e19e24858132a4cb09817c19e81d02f15dc3067ddbd0314ba081564",
    "blunderbuss.glb": "a7abc1561f5f6b9a4a5b6b9d32b0ecb773a0c604bc28d7633c6440aacf8f766f",
    "blunderbuss.png": "cbfe1da092b194e0000b5149a6cf64cd791ebb6a9a467074812238c2fcd01b7b",
}
sweep, beam, rod, disc_x, circle, step = AG.sweep, AG.beam, AG.rod, AG.disc_x, AG.circle, AG.step
ROWS = AG._ROWS
EBONY = ROWS["Holz"][0:4]                  # geschwaerztes Holz
BRASS = ROWS["Messing/Gold"][1:6]

RECTS = {
    "iron": (0, 0, 64, 32),
    "dark": (64, 0, 128, 32),
    "silver": (0, 32, 64, 56),
    "gold": (64, 32, 128, 56),
    "wood": (0, 56, 64, 96),
    "ebony": (64, 56, 128, 96),
    "bone": (0, 96, 32, 128),
    "bellg": (32, 96, 64, 128),
    "belli": (64, 96, 96, 128),
    "bore": (96, 96, 128, 112),
    "lens": (96, 112, 128, 128),
}
UV = rects_from_pixels(RECTS, TEX)
BELL_DARK = 0.85                          # Anteil der Glocken-Textur (entlang) mit Metall; dahinter das russige Innere


def brass_painter(U, V_):
    h, w = U.shape
    f = 0.25 + 0.6 * vnoise(h, w, 4, 10, 409)
    f = np.where(vnoise(h, w, 8, 8, 410) < 0.10, 0.05, f)                  # Flecken
    return step(BRASS, f)


def bell_painter(metal):
    def paint(U, V_):
        h, w = U.shape
        soot = step(AG.DARKSTEEL[:2], 0.2 + 0.5 * vnoise(h, w, 4, 4, 411))
        return np.where((V_ < BELL_DARK)[..., None], metal(U, V_), soot)
    return paint


def lens_painter(U, V_):
    f = np.where((np.abs(U - 0.36) < 0.1) & (np.abs(V_ - 0.64) < 0.1), 1, 0)
    return np.where(f[..., None] > 0, AG.SILVER[1], AG.DARKSTEEL[0])


PAINTERS = {
    "iron": AG.iron_painter, "dark": AG.dark_painter, "silver": AG.silver_painter, "gold": brass_painter,
    "wood": AG.wood_painter(AG.WOOD_DARK, 201), "ebony": AG.wood_painter(EBONY, 203), "bone": AG.bone_painter,
    "bellg": bell_painter(brass_painter), "belli": bell_painter(AG.iron_painter),
    "bore": lambda U, V_: np.broadcast_to(AG.DARKSTEEL[0], U.shape + (3,)).copy(), "lens": lens_painter,
}


def make_atlas():
    atlas = np.zeros((TEX, TEX, 3)) + AG.DARKSTEEL[0]
    for name, (x0, y0, x1, y1) in RECTS.items():
        pw, ph = x1 - x0, y1 - y0
        U, V_ = np.meshgrid((np.arange(pw) + 0.5) / pw, (np.arange(ph) + 0.5) / ph)
        atlas[y0:y1, x0:x1] = PAINTERS[name](U, V_)
    return atlas


# --- Bausteine --------------------------------------------------------------------------------------------------------

OCT = circle(8, math.pi / 8)
CHAMFER = [(-1, -0.45), (-0.45, -1), (0.45, -1), (1, -0.45), (1, 0.45), (0.45, 1), (-0.45, 1), (-1, 0.45)]
AXIS_Y = 0.030                             # Hoehe der Laufachse ueber dem Griffursprung (Gewehr); so hoch, dass der Kolben ueber die Stulpe passt


def body(part, stations, rect, profile=CHAMFER):
    """Koerper in der Ebene x = 0 entlang z. stations: (z, Oberkante, Unterkante, halbe Breite)."""
    sweep(part, [(0, (t + b) / 2, z) for z, t, b, w in stations], [(w, (t - b) / 2) for z, t, b, w in stations], rect, profile)


def grip(part, rect, cap):
    """Der Griff der Pistole (gleiche Mittellinie, gleiche Dicke) samt Kappe - er steckt in derselben Stulpe."""
    sweep(part, [(0, 0.012, 0.022), (0, -0.012, 0.008), (0, -0.032, -0.006), (0, -0.052, -0.016), (0, -0.064, -0.020)],
          [(0.0105, 0.012), (0.010, 0.012), (0.011, 0.0135), (0.0125, 0.0155), (0.013, 0.0165)], rect, CHAMFER, up=V(0, 0, 1))
    sweep(part, [(0, -0.062, -0.0195), (0, -0.071, -0.022)], [(0.0142, 0.018), (0.012, 0.014)], cap, CHAMFER, up=V(0, 0, 1))


def guard(part, rect, trigger="iron"):
    """Abzugsbuegel vor dem Griff und der Abzug darin."""
    sweep(part, [(0, 0.011, 0.052), (0, -0.006, 0.046), (0, -0.016, 0.034), (0, -0.018, 0.022), (0, -0.012, 0.013)],
          [(0.0028, 0.0022)] * 5, rect, up=V(1, 0, 0))
    part.prism([V(-0.002, 0.011, 0.032), V(-0.002, -0.006, 0.028), V(-0.002, -0.003, 0.024), V(-0.002, 0.011, 0.026)], (0.004, 0, 0), trigger)


def ring_at(y, z, rx, ry, shape):
    return [V(rx * a, y + ry * b, z) for a, b in shape]


def barrel(part, y, z0, z1, r0, r1, rect, ring=None, sides=OCT):
    """Lauf entlang z auf Hoehe y, vorn Ring (rect, Laenge, Ueberstand) und dunkle Bohrung."""
    sweep(part, [(0, y, z0), (0, y, (z0 + z1) / 2), (0, y, z1)], [(r0, r0), ((r0 + r1) / 2,) * 2, (r1, r1)], rect, sides)
    if ring:
        rrect, length, extra = ring
        sweep(part, [(0, y, z1 - length * 0.6), (0, y, z1 + length * 0.4)], [(r1 + extra,) * 2] * 2, rrect, sides)
        z1 = z1 + length * 0.4
    sweep(part, [(0, y, z1 - 0.0002), (0, y, z1 + 0.0006)], [(r1 * 0.58,) * 2] * 2, "bore", sides)


def band(part, y, z, w, h, length, rect):
    sweep(part, [(0, y, z - length / 2), (0, y, z + length / 2)], [(w, h)] * 2, rect, CHAMFER)


def flintlock(part, cock, y, z, plate="iron", metal="iron"):
    """Steinschloss auf der Seite x < 0: Schlossplatte, Pfanne, Batterie; der Hahn mit Stein als eigenes Teil.
    y = Oberkante des Schafts am Schloss, z = Mitte des Schlosses."""
    x = -0.0118
    part.prism([V(x, y - 0.016, z - 0.026), V(x, y - 0.006, z - 0.030), V(x, y - 0.003, z + 0.016), V(x, y - 0.010, z + 0.026), V(x, y - 0.018, z + 0.006)],
               (-0.0016, 0, 0), plate)
    part.box((-0.0195, y - 0.003, z + 0.004), (-0.0105, y + 0.001, z + 0.017), "dark")                    # Pfanne
    part.prism([V(-0.0125, y + 0.001, z + 0.012), V(-0.0125, y + 0.001, z + 0.019), V(-0.0125, y + 0.018, z + 0.016), V(-0.0125, y + 0.016, z + 0.010)],
               (-0.006, 0, 0), metal)                                                                      # Batterie
    xa, xb = -0.0135, -0.0185
    cock.prism([V(xa, y - 0.012, z - 0.022), V(xa, y - 0.012, z - 0.012), V(xa, y + 0.011, z - 0.020), V(xa, y + 0.013, z - 0.028)], (xb - xa, 0, 0), metal)
    cock.box((xb, y + 0.009, z - 0.029), (xa, y + 0.017, z - 0.010), metal)                               # Lippen
    cock.prism([V(xa - 0.0008, y + 0.011, z - 0.012), V(xa - 0.0008, y + 0.015, z - 0.012), V(xa - 0.0008, y + 0.013, z - 0.002)], (xb - xa + 0.0016, 0, 0), "bone")
    cock.box((xb + 0.0012, y + 0.017, z - 0.025), (xa - 0.0012, y + 0.022, z - 0.020), "dark")            # Schraube
    return (-0.016, y - 0.011, z - 0.017)


def wheellock(part, cock, y, z):
    """Radschloss: Rad auf der Schlossplatte, der Hahn (mit Kies) greift von vorn auf das Rad."""
    x = -0.0118
    part.prism([V(x, y - 0.019, z - 0.022), V(x, y - 0.005, z - 0.026), V(x, y - 0.003, z + 0.034), V(x, y - 0.012, z + 0.040), V(x, y - 0.021, z + 0.010)],
               (-0.0016, 0, 0), "dark")
    disc_x(part, (-0.0155, y - 0.008, z), 0.0115, 0.0022, "iron")
    disc_x(part, (-0.0185, y - 0.008, z), 0.0035, 0.0012, "silver", sides=6)
    part.box((-0.0195, y - 0.001, z - 0.006), (-0.0105, y + 0.003, z + 0.008), "dark")                    # Pfanne ueber dem Rad
    xa, xb = -0.0135, -0.0185
    cock.prism([V(xa, y - 0.010, z + 0.026), V(xa, y - 0.010, z + 0.034), V(xa, y + 0.014, z + 0.016), V(xa, y + 0.012, z + 0.009)], (xb - xa, 0, 0), "iron")
    cock.box((xb, y + 0.006, z - 0.002), (xa, y + 0.015, z + 0.016), "iron")
    cock.prism([V(xa - 0.0008, y + 0.004, z + 0.002), V(xa - 0.0008, y + 0.008, z + 0.006), V(xa - 0.0008, y + 0.008, z - 0.002)], (xb - xa + 0.0016, 0, 0), "gold")
    return (-0.016, y - 0.009, z + 0.030)


def butt_plate(part, stations, rect, extra=0.0012, length=0.005):
    z, t, b, w = stations[0]
    sweep(part, [(0, (t + b) / 2, z - length * 0.7), (0, (t + b) / 2, z + length * 0.3)], [(w + extra, (t - b) / 2 + extra)] * 2, rect, CHAMFER)


def bell(part, y, outer, inner, rect, shape):
    """Hohle Glocke in einem Stueck: aussen von hinten nach vorn, ueber die Lippe und innen zurueck (geschlossen).
    outer/inner: (z, halbe Breite, halbe Hoehe). Die Textur laeuft entlang: Metall bis BELL_DARK, dahinter Russ."""
    rings = [ring_at(y, z, rx, ry, shape) for z, rx, ry in outer + inner]
    cut = len(outer) / (len(rings) - 1)
    assert BELL_DARK < cut < BELL_DARK + 0.03, cut                  # die Grenze Metall/Russ liegt kurz hinter der Lippe
    part.loft(rings, rect, flat_end=True)


# --- Die sechs Entwuerfe ----------------------------------------------------------------------------------------------

def rifle_stock(nose, slim=1.0):
    """Schaft des Gewehrs: Kolben ueber der Stulpe, Handgelenk, Schlossbereich, Vorderschaft bis nose."""
    return [(-0.074, 0.0270, -0.006, 0.0095), (-0.056, 0.0315, 0.001, 0.0100), (-0.034, 0.0345, 0.009, 0.0102), (-0.011, 0.0350, 0.0155, 0.0100),
            (0.012, 0.0320, 0.010, 0.0118), (0.046, 0.0300, 0.009, 0.0118), (0.076, 0.0275, 0.0125, 0.0100 * slim), (nose, 0.0265, 0.0165, 0.0086 * slim)]


def gewehr_b():
    g, c = Part("gun", (0, 0, 0), UV), Part("cock", (0, 0, 0), UV)
    st = rifle_stock(0.112)
    body(g, st, "ebony")
    grip(g, "ebony", "dark")
    guard(g, "dark")
    barrel(g, AXIS_Y, -0.004, 0.186, 0.0092, 0.0078, "iron", ring=("dark", 0.010, 0.0018))
    band(g, 0.0265, 0.108, 0.0102, 0.0128, 0.009, "dark")                                                 # Schaftkappe
    band(g, 0.0220, -0.022, 0.0118, 0.0150, 0.006, "dark")                                                # Eisenband am Handgelenk
    butt_plate(g, st, "dark", extra=0.0016, length=0.006)
    beam(g, (0, 0.0190, 0.112), (0, 0.0190, 0.180), 0.0030, 0.0042, "dark")                               # Schiene unter dem Lauf
    band(g, 0.0240, 0.170, 0.0096, 0.0128, 0.012, "dark")                                                 # Tuelle des Dorns
    g.spike((0, 0.0165, 0.170), (0, 0.0165, 0.2170), 0.0062, "silver", sides=4)                           # der Dorn
    wheel_pivot = wheellock(g, c, 0.031, 0.030)
    return g, c, wheel_pivot, 0.190


def blunder_stock(nose):
    return [(-0.060, 0.0275, -0.003, 0.0102), (-0.040, 0.0325, 0.0060, 0.0108), (-0.011, 0.0350, 0.0155, 0.0105),
            (0.012, 0.0320, 0.010, 0.0128), (0.046, 0.0290, 0.009, 0.0128), (nose, 0.0250, 0.0130, 0.0108)]


def donner_a():
    g, c = Part("gun", (0, 0, 0), UV), Part("cock", (0, 0, 0), UV)
    st = blunder_stock(0.098)
    body(g, st, "wood")
    grip(g, "wood", "gold")
    guard(g, "gold")
    y = 0.033
    bell(g, y, [(-0.004, 0.0112, 0.0112), (0.050, 0.0108, 0.0108), (0.100, 0.0118, 0.0118), (0.128, 0.0150, 0.0150), (0.146, 0.0205, 0.0205), (0.158, 0.0262, 0.0262)],
         [(0.158, 0.0232, 0.0232), (0.142, 0.0165, 0.0165)], "bellg", OCT)
    band(g, 0.0270, 0.060, 0.0128, 0.0170, 0.007, "iron")
    band(g, y, 0.004, 0.0124, 0.0124, 0.010, "iron")                                                      # Pulversack-Ring
    butt_plate(g, st, "gold")
    pivot = flintlock(g, c, 0.031, 0.034)
    return g, c, pivot, 0.158


def axis_report(part):
    """Liegt alles Starre spiegelgleich zur Ebene x = 0 (ausser dem Schloss)? Schwerpunkt der Ecken mit |x| <= 0,0115 je z-Scheibe."""
    # Jede Ecke mit x > 0 braucht ihr Spiegelbild bei -x (das Schloss liegt nur bei x < 0 und bleibt aussen vor).
    pts = {(round(v.co.x, 6), round(v.co.y, 6), round(v.co.z, 6)) for v in part.bm.verts}
    missing = [p for p in pts if p[0] > 1e-6 and (round(-p[0], 6), p[1], p[2]) not in pts]
    return float(len(missing))


WORK = arbeitsordner.neu("long_weapons_")   # Zwischenordner; erst nach der Pruefung nach assets/models


def export(key, label, fname, builder, image_arr):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    gun, cock, pivot, muzzle = builder()
    open_e, multi, loose, edges = AG.closed_report([gun, cock])
    assert open_e == 0 and multi == 0 and loose == 0, (label, open_e, multi, loose)
    skew = axis_report(gun)
    assert skew < 1e-6, (label, skew)
    # Hahn: Ecken auf seinen Drehpunkt umrechnen
    from psx import G
    off = G(V(*pivot))
    for v in cock.bm.verts:
        v.co -= off
    cock.pivot = V(*pivot)
    image = save_image("gewehr_donner", image_arr, os.path.join(WORK, "gewehr-donner.png"))
    coll = bpy.data.collections.new("Waffe")
    bpy.context.scene.collection.children.link(coll)
    mat = export_material("gewehr_donner", image)
    objs = [gun.build(coll, mat, smooth=False), cock.build(coll, mat, smooth=False)]
    tris = [len(o.data.polygons) for o in objs]
    assert sum(tris) <= 1500, tris
    pose(objs, {}, root=Matrix.Scale(SCALE, 4))
    bake_scale(objs)
    export_glb(objs, os.path.join(WORK, fname))
    co = np.array([o.matrix_world @ v.co for o in objs for v in o.data.vertices])
    print(f"MODELL {label}: {sum(tris)} Dreiecke (gun {tris[0]}, cock {tris[1]}), geschlossen (Kanten {edges}), Schiefe x {skew:.1e}, "
          f"Dateimass x {co[:, 0].min():.3f}..{co[:, 0].max():.3f}, oben {co[:, 2].min():.3f}..{co[:, 2].max():.3f}, "
          f"vorn {-co[:, 1].max():.3f}..{-co[:, 1].min():.3f}, Muendung {muzzle * SCALE:.3f}, Hahn-Drehpunkt {tuple(round(p * SCALE, 4) for p in pivot)}")


# Griff der Runde 1 (aus entwuerfe.grip): Mittellinie (y, z) und halbe Masse (Breite, Tiefe), dazu die Kappe
R1_AXIS = [(0.012, 0.022), (-0.012, 0.008), (-0.032, -0.006), (-0.052, -0.016), (-0.064, -0.020)]
R1_SIZE = [(0.0105, 0.012), (0.010, 0.012), (0.011, 0.0135), (0.0125, 0.0155), (0.013, 0.0165)]
R1_TIP = (-0.071, -0.022)

# g2 Schaftgriff: Stufe unter dem Kolbenhals, G2_DROP unter dessen Unterkante an der Stelle G2_Z
G2_DROP, G2_Z = 0.019, -0.011

GUARD_R1 = [(0.011, 0.052), (-0.006, 0.046), (-0.016, 0.034), (-0.018, 0.022), (-0.012, 0.013)]
GUARD_G2 = GUARD_R1[:4] + [(-0.012, 0.012), (0.008, 0.004)]


def under(st, z):
    """Unterkante des Schafts an der Stelle z."""
    return float(np.interp(z, [s[0] for s in st], [s[2] for s in st]))


def guard_path(part, rect, pts, trigger="iron"):
    sweep(part, [(0, y, z) for y, z in pts], [(0.0028, 0.0022)] * len(pts), rect, up=V(1, 0, 0))
    part.prism([V(-0.002, 0.011, 0.032), V(-0.002, -0.006, 0.028), V(-0.002, -0.003, 0.024), V(-0.002, 0.011, 0.026)], (0.004, 0, 0), trigger)


def g2_body(st):
    """(z, Oberkante, Unterkante, halbe Breite); die Oberkante liegt im Schaft, das hintere Ende laeuft im Kolben aus."""
    zb = -0.042
    yk = under(st, G2_Z) - G2_DROP
    return [(zb, 0.012, under(st, zb) + 0.001, 0.0088), (-0.014, 0.017, yk, 0.0102), (-0.004, 0.017, yk + 0.001, 0.0100),
            (0.004, 0.017, yk + 0.0085, 0.0094), (0.010, 0.016, 0.0115, 0.0086)]


def grip2(st):
    def build(part, rect, cap):
        b = g2_body(st)
        yk = b[1][2]
        body(part, b, rect)
        body(part, [(-0.014, yk + 0.002, yk - 0.0012, 0.0110), (-0.004, yk + 0.003, yk - 0.0002, 0.0108)], cap)
    return build


def spur(st):
    """g3: Fingersporn an der Eisenzunge."""
    def build(part, rect, _cap):
        a, b = under(st, -0.020), under(st, -0.027)
        sweep(part, [(0, a + 0.001, -0.020), (0, a - 0.008, -0.0240), (0, b - 0.0135, -0.032)],
                [(0.0030, 0.0030), (0.0028, 0.0026), (0.0022, 0.0016)], rect, up=V(1, 0, 0))
    return build


def tang(st):
    """g3: Der Buegel schwingt hinten an den Kolbenhals und laeuft als Zunge an dessen Unterkante aus."""
    tail = [(under(st, z) - 0.0008, z) for z in (-0.006, -0.016, -0.028, -0.038)]
    return GUARD_R1[:4] + [(-0.013, 0.011), (0.000, 0.002)] + tail


def g3_guard(st):
    def build(part, rect, trigger="iron"):
        guard_path(part, rect, tang(st), trigger)
        spur(st)(part, rect, None)
    return build


RIFLE_ST, BLUNDER_ST = rifle_stock(0.112), blunder_stock(0.098)
_R1_GRIP, _R1_GUARD = grip, guard


def with_parts(base, new_grip, new_guard):
    """Den Entwurf mit anderem Griff und Buegel bauen (die Bausteine grip und guard sind Namen des Moduls)."""
    def build():
        global grip, guard
        grip, guard = new_grip, new_guard
        try:
            return base()
        finally:
            grip, guard = _R1_GRIP, _R1_GUARD
    return build


DESIGNS = [
    ("rifle", "Gewehr b Dornbuechse, g2 Schaftgriff", "rifle.glb",
     with_parts(gewehr_b, grip2(RIFLE_ST), lambda p, r, t="iron": guard_path(p, r, GUARD_G2, t))),
    ("blunderbuss", "Donnerbuechse a Glockenmaul, g3 Kolbenhals", "blunderbuss.glb",
     with_parts(donner_a, lambda p, r, c: None, g3_guard(BLUNDER_ST))),
]


def sha256(path):
    with open(path, "rb") as f:
        return hashlib.sha256(f.read()).hexdigest()


def main():
    atlas = make_atlas()
    colors = len({tuple(c) for c in atlas.reshape(-1, 3)})
    assert colors <= 32, colors
    print(f"TEXTUR {TEX}x{TEX}, {colors} Farben")
    for key, label, fname, builder in DESIGNS:
        export(key, label, fname, builder, atlas)
    bad = [name for name, want in ACCEPTED.items() if sha256(os.path.join(WORK, name)) != want]
    if bad:
        raise SystemExit(f"ABBRUCH: weicht von der abgenommenen Probe ab: {', '.join(bad)} (nichts nach assets/ geschrieben)")
    painted = os.path.join(WORK, "bemalt")
    os.makedirs(painted)
    for name in ("rifle", "blunderbuss"):
        langwaffen_textur.bauen(name, painted, True, vorlage=WORK)
    bad = [name for name, want in PAINTED.items() if sha256(os.path.join(painted, name)) != want]
    if bad:
        raise SystemExit(f"ABBRUCH: Textur weicht von der angenommenen Probe ab: {', '.join(bad)} (nichts nach assets/ geschrieben)")
    os.makedirs(OUT_DIR, exist_ok=True)
    for name in PAINTED:
        shutil.copyfile(os.path.join(painted, name), os.path.join(OUT_DIR, name))
    shutil.rmtree(WORK, ignore_errors=True)
    print("OK: Form und Textur Byte fuer Byte wie abgenommen, geschrieben nach assets/models")


if __name__ == "__main__":
    main()
