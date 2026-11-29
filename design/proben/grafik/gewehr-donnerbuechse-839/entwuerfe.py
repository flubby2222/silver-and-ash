"""Probestuecke Gewehr und Donnerbuechse (Issue #839): je drei Entwuerfe als Modell.

Schreibt neben das Skript sechs glb und die gemeinsame Textur:
    gewehr-a-jaegerbuechse.glb    Nussholz, achtkantiger Eisenlauf, Silberbeschlaege, Steinschloss (Familie der Pistole)
    gewehr-b-dornbuechse.glb      geschwaerztes Holz, Eisen, Radschloss, silberner Dorn unter der Muendung
    gewehr-c-fernrohrbuechse.glb  schlanker Lauf, Messingfernrohr auf zwei Ringen, Messingbeschlaege
    donner-a-glockenmaul.glb      Nussholz, Messinglauf, der sich zur Glocke weitet
    donner-b-wolfsrachen.glb      geschwaerztes Holz, Eisenlauf mit dickem Maulring und Knochenzaehnen
    donner-c-sargnagel.glb        flacher, breiter Eisentrichter (Entenschnabel) mit Baendern und Nagelkoepfen
    gewehr-donner.png             128 x 128, hoechstens 32 Farben, nur Farben der Hauptpalette

Aufbau wie die vorhandenen Fernwaffen (tools/models/pistol.py, stake_crossbow.py):
  Ursprung = Griff = Drehpunkt in der Hand. +z vorn (Schussrichtung), +y oben, x seitlich; Schloss auf der Seite x < 0
  (im Bild rechts, wie bei der Pistole). Massstab 1,8 eingebacken (Dateimass = 1,8 x Skriptmass).
  Zwei Knoten ohne Eltern: "gun" (alles Starre) und "cock" (Hahn, eigener Drehpunkt, fuer Schuss und Nachladen).
  Der Griff ist der Griff der Pistole (gleiche Mittellinie): er sitzt in derselben Stulpe (pistol_hand.glb, Regel 30).
  Der Kolben laeuft ueber der Stulpe nach hinten; seine Unterkante folgt der Oberkante der Stulpe mit Abstand.
  Lauf, Schaft und Kolben liegen in der Ebene x = 0, die Laufachse ist parallel zu z (wird beim Bauen geprueft).

Alles per Blender-Python und NumPy, nichts heruntergeladen.
Aufruf: blender --background --python entwuerfe.py
"""

import importlib.util
import math
import os
import sys

import numpy as np

sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(HERE))))
_spec = importlib.util.spec_from_file_location(
    "armbrust_gemeinsam", os.path.join(ROOT, "design", "proben", "grafik", "stake-crossbow-203", "runde-1", "armbrust_gemeinsam.py"))
AG = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(AG)
import bpy  # noqa: E402
from mathutils import Matrix  # noqa: E402
from psx import (V, Part, rects_from_pixels, vnoise, save_image, export_material, pose, bake_scale, export_glb)  # noqa: E402

TEX = 128
SCALE = 1.8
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


def gewehr_a():
    g, c = Part("gun", (0, 0, 0), UV), Part("cock", (0, 0, 0), UV)
    st = rifle_stock(0.186)
    body(g, st, "wood")
    grip(g, "wood", "silver")
    guard(g, "silver")
    barrel(g, AXIS_Y, -0.004, 0.207, 0.0088, 0.0070, "iron", ring=("silver", 0.012, 0.0022))
    band(g, 0.0265, 0.092, 0.0112, 0.0138, 0.007, "silver")
    band(g, 0.0262, 0.162, 0.0100, 0.0125, 0.007, "silver")
    butt_plate(g, st, "silver")
    rod(g, (0, 0.0145, 0.070), (0, 0.0145, 0.196), 0.0024, "wood", sides=4)                               # Ladestock
    rod(g, (0, 0.0145, 0.1955), (0, 0.0145, 0.203), 0.0031, "silver", sides=4)
    g.box((-0.0012, 0.0365, 0.196), (0.0012, 0.0415, 0.204), "silver")                                    # Korn
    g.box((-0.0048, 0.0375, 0.016), (0.0048, 0.0410, 0.024), "dark")                                      # Kimme
    pivot = flintlock(g, c, 0.031, 0.034, plate="silver")
    return g, c, pivot, 0.2118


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


def gewehr_c():
    g, c = Part("gun", (0, 0, 0), UV), Part("cock", (0, 0, 0), UV)
    st = rifle_stock(0.150, slim=0.92)
    body(g, st, "wood")
    grip(g, "wood", "gold")
    guard(g, "gold")
    barrel(g, AXIS_Y, -0.004, 0.209, 0.0080, 0.0060, "iron", ring=("gold", 0.008, 0.0016))
    band(g, 0.0265, 0.146, 0.0096, 0.0122, 0.007, "gold")
    butt_plate(g, st, "gold")
    ys = 0.0515                                                                                            # Achse des Fernrohrs
    sweep(g, [(0, ys, 0.004), (0, ys, 0.014), (0, ys, 0.020), (0, ys, 0.104), (0, ys, 0.112), (0, ys, 0.128)],
          [(0.0078,) * 2, (0.0078,) * 2, (0.0058,) * 2, (0.0058,) * 2, (0.0086,) * 2, (0.0086,) * 2], "gold", OCT)
    for z, r in ((0.004, 0.0056), (0.128, 0.0064)):
        sweep(g, [(0, ys, z - 0.0005), (0, ys, z + 0.0005)], [(r, r)] * 2, "lens", OCT)
    for z in (0.034, 0.090):
        g.box((-0.0030, 0.0360, z - 0.004), (0.0030, 0.0470, z + 0.004), "dark")                          # Ringfuesse
        band(g, ys, z, 0.0070, 0.0070, 0.006, "dark")
    g.box((-0.0012, 0.0355, 0.199), (0.0012, 0.0400, 0.206), "gold")
    pivot = flintlock(g, c, 0.031, 0.036, plate="gold")
    return g, c, pivot, 0.2122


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


def donner_b():
    g, c = Part("gun", (0, 0, 0), UV), Part("cock", (0, 0, 0), UV)
    st = blunder_stock(0.090)
    body(g, st, "ebony")
    grip(g, "ebony", "dark")
    guard(g, "dark")
    y = 0.033
    bell(g, y, [(-0.004, 0.0118, 0.0118), (0.060, 0.0114, 0.0114), (0.110, 0.0140, 0.0140), (0.136, 0.0205, 0.0205), (0.136, 0.0258, 0.0258), (0.150, 0.0268, 0.0268)],
         [(0.150, 0.0212, 0.0212), (0.132, 0.0150, 0.0150)], "belli", OCT)
    band(g, 0.0270, 0.058, 0.0130, 0.0172, 0.008, "dark")
    band(g, y, 0.004, 0.0130, 0.0130, 0.010, "dark")
    butt_plate(g, st, "dark", extra=0.0016, length=0.006)
    for deg, long in ((52, 0.016), (90, 0.022), (128, 0.016), (232, 0.016), (270, 0.022), (308, 0.016)):  # Zaehne: oben drei, unten drei
        ca, sa = math.cos(math.radians(deg)), math.sin(math.radians(deg))
        g.spike((0.0240 * ca, y + 0.0240 * sa, 0.1485), (0.0200 * ca, y + 0.0200 * sa, 0.150 + long), 0.0050, "bone", sides=4)
    pivot = flintlock(g, c, 0.031, 0.034, plate="dark")
    return g, c, pivot, 0.150


def donner_c():
    g, c = Part("gun", (0, 0, 0), UV), Part("cock", (0, 0, 0), UV)
    st = blunder_stock(0.084)
    body(g, st, "wood")
    grip(g, "wood", "dark")
    guard(g, "dark")
    y = 0.032
    bell(g, y, [(-0.004, 0.0112, 0.0104), (0.050, 0.0116, 0.0102), (0.100, 0.0190, 0.0112), (0.140, 0.0290, 0.0128), (0.154, 0.0330, 0.0136), (0.160, 0.0336, 0.0140)],
         [(0.160, 0.0300, 0.0104), (0.140, 0.0240, 0.0082)], "belli", CHAMFER)
    for z, w, h in ((0.052, 0.0128, 0.0114), (0.104, 0.0212, 0.0126), (0.150, 0.0334, 0.0146)):          # Baender
        band(g, y, z, w, h, 0.007, "dark")
        for sx in (-0.55, 0.55):                                                                           # Nagelkoepfe oben
            g.box((sx * w - 0.0022, y + h - 0.0005, z - 0.0022), (sx * w + 0.0022, y + h + 0.0022, z + 0.0022), "silver")
    butt_plate(g, st, "dark", extra=0.0016, length=0.006)
    pivot = flintlock(g, c, 0.031, 0.034)
    return g, c, pivot, 0.160


DESIGNS = [
    ("gewehr-a", "Gewehr a Jaegerbuechse", "gewehr-a-jaegerbuechse.glb", gewehr_a),
    ("gewehr-b", "Gewehr b Dornbuechse", "gewehr-b-dornbuechse.glb", gewehr_b),
    ("gewehr-c", "Gewehr c Fernrohrbuechse", "gewehr-c-fernrohrbuechse.glb", gewehr_c),
    ("donner-a", "Donnerbuechse a Glockenmaul", "donner-a-glockenmaul.glb", donner_a),
    ("donner-b", "Donnerbuechse b Wolfsrachen", "donner-b-wolfsrachen.glb", donner_b),
    ("donner-c", "Donnerbuechse c Sargnagel", "donner-c-sargnagel.glb", donner_c),
]


def axis_report(part):
    """Liegt alles Starre spiegelgleich zur Ebene x = 0 (ausser dem Schloss)? Schwerpunkt der Ecken mit |x| <= 0,0115 je z-Scheibe."""
    # Jede Ecke mit x > 0 braucht ihr Spiegelbild bei -x (das Schloss liegt nur bei x < 0 und bleibt aussen vor).
    pts = {(round(v.co.x, 6), round(v.co.y, 6), round(v.co.z, 6)) for v in part.bm.verts}
    missing = [p for p in pts if p[0] > 1e-6 and (round(-p[0], 6), p[1], p[2]) not in pts]
    return float(len(missing))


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
    image = save_image("gewehr_donner", image_arr, os.path.join(HERE, "gewehr-donner.png"))
    coll = bpy.data.collections.new("Waffe")
    bpy.context.scene.collection.children.link(coll)
    mat = export_material("gewehr_donner", image)
    objs = [gun.build(coll, mat, smooth=False), cock.build(coll, mat, smooth=False)]
    tris = [len(o.data.polygons) for o in objs]
    assert sum(tris) <= 1500, tris
    pose(objs, {}, root=Matrix.Scale(SCALE, 4))
    bake_scale(objs)
    export_glb(objs, os.path.join(HERE, fname))
    co = np.array([o.matrix_world @ v.co for o in objs for v in o.data.vertices])
    print(f"MODELL {label}: {sum(tris)} Dreiecke (gun {tris[0]}, cock {tris[1]}), geschlossen (Kanten {edges}), Schiefe x {skew:.1e}, "
          f"Dateimass x {co[:, 0].min():.3f}..{co[:, 0].max():.3f}, oben {co[:, 2].min():.3f}..{co[:, 2].max():.3f}, "
          f"vorn {-co[:, 1].max():.3f}..{-co[:, 1].min():.3f}, Muendung {muzzle * SCALE:.3f}, Hahn-Drehpunkt {tuple(round(p * SCALE, 4) for p in pivot)}")


def main():
    atlas = make_atlas()
    colors = len({tuple(c) for c in atlas.reshape(-1, 3)})
    assert colors <= 32, colors
    print(f"TEXTUR {TEX}x{TEX}, {colors} Farben")
    for key, label, fname, builder in DESIGNS:
        export(key, label, fname, builder, atlas)


if __name__ == "__main__":
    main()
