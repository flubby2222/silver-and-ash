"""Silberklinge des Jaegers mit Hand

Erzeuger fuer das Spiel (Uebergabe aus dem Probestueck klinge, Branch claude/design-probe-ghul-45a8c4).
Erzeugt nur Modell und Textur, keine Probebilder; die Bilder entstehen im Probestueck-Skript.

Drei Dateien: blade.glb (Parierstange und Klinge fuer die Hand, die Klinge 25 Grad hochgestellt), blade_hand.glb (Hand
und Aermel) und blade_whole.glb (die ganze, gerade Waffe, Issue #841).
blade.glb (Issue #1376) und blade_whole.glb (Issue #1583) laedt das Spiel nicht mehr: Sie gehen ins Archiv
design/archiv/modelle/, der Rest nach assets/models/. Die blade_whole.glb des Spiels kommt seitdem aus
design/proben/animation/klinge-ausholen-1583/skripte/klinge.py.

Aufruf (aus dem Repository-Wurzelverzeichnis):
    "D:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python tools/models/blade.py

Herkunft: alles per Skript, nichts heruntergeladen. Teile, Drehpunkte und Haltungen: design/uebergabe/README.md.
"""


import math
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy  # noqa: E402
from mathutils import Matrix  # noqa: E402
from arm import C, build_sleeve4, paint_sleeve4 as paint_sleeve, paint_cuff3 as paint_cuff  # noqa: E402
from psx import load_png, side_by_side, zoom  # noqa: E402
from psx import bake_scale, export_glb, report_parts  # noqa: E402
from psx import (V, G, Part, tube, rects_from_pixels, vnoise, blob, mix, paint_atlas, save_image,  # noqa: E402
                 export_material, stone_textures, build_room, pass_material, write_light, pose,
                 setup_render, camera, aim, render_passes, compose, save_png)

# Modelle und Texturen des Spiels landen in assets/models (vom Skript in tools/models aus zwei Ebenen hoch).
import arm as _arm  # noqa: E402
OUT_DIR = os.path.join(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))),
                       "assets", "models")
# Die Klinge fuer die alte Hand und die alte ganze Klinge sind archiviert: ausserhalb von assets/, damit sie nicht ausgeliefert wird.
ARCHIVE_DIR = os.path.join(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))),
                           "design", "archiv", "modelle")
TEX = 128

SILVER = np.array((206, 210, 222), float)
DARK_SILVER = np.array((132, 136, 150), float)   # wie der Platzhalter (Parierstange)
TARNISH = np.array((92, 92, 104), float)
LEATHER = np.array((70, 48, 34), float)          # Griffwicklung
WIRE = np.array((170, 172, 184), float)

RECTS = {
    "glove": (0, 16, 64, 48),
    "blade": (0, 64, 128, 128),
    "silver": (0, 48, 64, 64),
    "grip": (64, 48, 128, 64),
    "cuff": (0, 0, 64, 16),
    "sleeve": (64, 0, 128, 48),
}
UV = rects_from_pixels(RECTS, TEX)

BLADE_HAND = (-0.11, -0.095, 0.19)               # Kameraraum, aus WeaponViews.cs
SCALE = 1.8
EYE = V(0, 1.6, -6.0)


def paint_blade(U, V_):
    """u rundherum (Ecken: 0 unten/Ruecken, 0,25 Schneide, 0,5 oben, 0,75 Schneide), v vom Heft zur Spitze."""
    h, w = U.shape
    col = np.broadcast_to(SILVER, (h, w, 3)).copy()
    col *= (0.88 + 0.16 * vnoise(h, w, 30, 4, 81))[..., None]
    edge = np.minimum(np.abs(U - 0.25), np.abs(U - 0.75))
    col = mix(col, SILVER * 1.12, (edge < 0.03).astype(float))                    # geschliffene Schneiden hell
    mid = np.minimum.reduce([np.abs(U - c) for c in (0.125, 0.375, 0.625, 0.875)])
    fuller = (mid < 0.035) & (V_ > 0.05) & (V_ < 0.7)
    col = mix(col, TARNISH, fuller.astype(float) * 0.8)                            # Hohlkehle dunkel
    etch = (V_ < 0.28) & (mid > 0.04) & (edge > 0.04)
    vine = np.abs(np.sin(V_ * 60 + np.sin(U * 50) * 2)) < 0.25
    col = mix(col, TARNISH, (etch & vine).astype(float) * 0.7)                     # Aetzung am Heft
    col = mix(col, TARNISH * 0.8, np.clip((vnoise(h, w, 8, 8, 82) - 0.7) * 2, 0, 0.4))   # Flecken
    return col


def paint_silver(U, V_):
    h, w = U.shape
    col = np.broadcast_to(DARK_SILVER, (h, w, 3)).copy()
    col = mix(col, SILVER, np.clip(np.abs(np.sin(U * 9 + V_ * 4)), 0, 1) * 0.5)
    col *= (0.85 + 0.25 * vnoise(h, w, 6, 6, 83))[..., None]
    return col


def paint_grip(U, V_):
    h, w = U.shape
    col = np.broadcast_to(LEATHER, (h, w, 3)).copy()
    wrap = ((U * 2 + V_ * 7) % 1.0)
    col *= (0.75 + 0.4 * (wrap > 0.15))[..., None]                                 # schraege Wicklung
    col = mix(col, WIRE, (wrap < 0.06).astype(float) * 0.9)                        # Silberdraht dazwischen
    col *= (0.85 + 0.25 * vnoise(h, w, 6, 10, 84))[..., None]
    return col


PAINTERS = {"blade": paint_blade, "silver": paint_silver, "grip": paint_grip,
            "cuff": paint_cuff, "sleeve": paint_sleeve}
PAINTERS.update(_arm.design_painters(_arm.DESIGN))


def build_sword():
    part = Part("sword", (0, 0, 0), UV)
    # Griff mit Lederwicklung, Knauf, Parierstange mit eingerollten Enden.
    # Griff und Knauf stecken ganz in der geschlossenen Manschette (Issue #637): Der Knauf reichte bis z = -0,076 und
    # schaute im vollen Schlag unten links aus dem Aermel; jetzt endet er bei -0,054 (Datei: -0,097), wo die Manschette
    # ihn noch rundum einschliesst. Sichtbar ist davon ohnehin nichts, der Griff liegt hinter der Manschettenoeffnung.
    part.loft(tube([C(0, 0, -0.042), C(0, 0, -0.021), C(0, 0, 0.0)],
                   [(0.0095, 0.0095, 0.0095), (0.0105, 0.0105, 0.0105), (0.0095, 0.0095, 0.0095)], 8), "grip")
    part.loft(tube([C(0, 0, -0.054), C(0, 0, -0.050), C(0, 0, -0.042)],
                   [(0.009, 0.009, 0.009), (0.015, 0.015, 0.015), (0.011, 0.011, 0.011)], 8), "silver")
    part.box((-0.028, -0.005, -0.004), (0.028, 0.006, 0.008), "silver")
    for s in (-1, 1):
        part.spike((s * 0.026, 0.0, 0.002), (s * 0.036, -0.012, 0.012), 0.005, "silver")
    # Klinge: 25 Grad nach oben, Rautenquerschnitt, zur Spitze schmaler.
    up = math.radians(25)
    axis = C(0, math.sin(up), math.cos(up))
    base = C(0, 0.003, 0.009)
    pts = [base + axis * t for t in (0.0, 0.05, 0.11, 0.15)]
    part.loft(tube(pts, [(0.0105, 0.0028, 0.0028), (0.0098, 0.0026, 0.0026), (0.0082, 0.0022, 0.0022),
                         (0.0045, 0.0015, 0.0015)], 4, ref_up=V(0, 1, 0)), "blade")
    return part


BLADE_BASE = (0.0, 0.0, 0.009)                   # Klingenansatz der ganzen Waffe: auf der Achse, ohne Versatz


def build_whole():
    """Die ganze Waffe ohne Hand (Issue #841, abgenommen in #840): Knauf, Griff, Parierstange und Klinge auf einer
    Achse, der z-Achse der Datei. Dieselben Masse, dieselbe Textur und dieselben 152 Dreiecke wie build_sword, aber
    die Klinge ohne den Knick von 25 Grad und ohne die 3 mm Versatz, die Parierstange nach oben und unten gleich dick.

    build_sword bleibt fuer die Hand, wie es ist: Dort ist der Knick die abgenommene Haltung, Griff und Knauf stecken
    unsichtbar in der Manschette. Ueberall, wo die Waffe ohne Aermel zu sehen ist (HUD, Inventar, Beute am Boden),
    sah man ihn als abgeknickten Griff - dort wird diese Datei gezeichnet.

    Zwei Teile: "sword" (Parierstange und Klinge) und "hilt" (Griff und Knauf), beide mit Drehpunkt im Ursprung."""
    sword = Part("sword", (0, 0, 0), UV)
    hilt = Part("hilt", (0, 0, 0), UV)
    hilt.loft(tube([C(0, 0, -0.042), C(0, 0, -0.021), C(0, 0, 0.0)],
                   [(0.0095, 0.0095, 0.0095), (0.0105, 0.0105, 0.0105), (0.0095, 0.0095, 0.0095)], 8), "grip")
    hilt.loft(tube([C(0, 0, -0.054), C(0, 0, -0.050), C(0, 0, -0.042)],
                   [(0.009, 0.009, 0.009), (0.015, 0.015, 0.015), (0.011, 0.011, 0.011)], 8), "silver")
    sword.box((-0.028, -0.0055, -0.004), (0.028, 0.0055, 0.008), "silver")
    for s in (-1, 1):
        sword.spike((s * 0.026, 0.0, 0.002), (s * 0.036, -0.012, 0.012), 0.005, "silver")
    pts = [C(*BLADE_BASE) + C(0, 0, 1) * t for t in (0.0, 0.05, 0.11, 0.15)]
    sword.loft(tube(pts, [(0.0105, 0.0028, 0.0028), (0.0098, 0.0026, 0.0026), (0.0082, 0.0022, 0.0022),
                          (0.0045, 0.0015, 0.0015)], 4, ref_up=V(0, 1, 0)), "blade")
    return [sword, hilt]


def export_whole():
    """Schreibt blade_whole.glb in einer eigenen, leeren Szene, nachdem blade.glb und blade_hand.glb geschrieben sind:
    So aendert die ganze Waffe an den Dateien fuer die Hand kein Byte (zwei Teile namens "sword" in einer Szene bekaemen
    von Blender verschiedene Namen). Die Textur ist die eben geschriebene blade.png."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    image = bpy.data.images.load(os.path.join(OUT_DIR, "blade.png"))
    coll = bpy.data.collections.new("KlingeGanz")
    bpy.context.scene.collection.children.link(coll)
    mat = export_material("blade", image)
    parts = [part.build(coll, mat, smooth=False) for part in build_whole()]
    pose(parts, {}, root=Matrix.Scale(SCALE, 4))
    bake_scale(parts)
    export_glb(parts, os.path.join(ARCHIVE_DIR, "blade_whole.glb"))
    report_parts("blade_whole", parts)


def build_hand_parts():
    return _arm.build_hand_parts("blade", UV)


def hand_matrix(t=0.0, wind=0.0):
    """Lage der Hand nach WeaponViews.DrawBlade: t = Schlag (0..1 am Hoehepunkt), wind = Ausholen (0..1)."""
    tilt = 20 + t * 25
    sweep = t * 95 - 35 * wind
    off = C(-0.03 * wind + t * 0.06, 0.015 * wind + t * 0.04, -0.04 * wind)
    roll = Matrix.Rotation(math.radians(-tilt), 4, "Y")       # Oberseite zur Bildmitte (rechts = -x)
    yaw = Matrix.Rotation(math.radians(-sweep), 4, "Z")       # Spitze nach rechts
    return Matrix.Translation(G(EYE + C(*BLADE_HAND) + off)) @ yaw @ roll @ Matrix.Scale(SCALE, 4)


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    os.makedirs(OUT_DIR, exist_ok=True)
    os.makedirs(ARCHIVE_DIR, exist_ok=True)
    tex = paint_atlas(RECTS, PAINTERS, TEX, colors=32, seed=9)
    image = save_image("blade", tex, os.path.join(OUT_DIR, "blade.png"))
    coll = bpy.data.collections.new("Klinge")
    bpy.context.scene.collection.children.link(coll)
    mat = export_material("blade", image)
    sword = build_sword().build(coll, mat, smooth=False)
    hands = [part.build(coll, mat, smooth=True) for part in build_hand_parts()]
    pose([sword] + hands, {}, root=Matrix.Scale(SCALE, 4))
    bake_scale([sword] + hands)
    export_glb([sword], os.path.join(ARCHIVE_DIR, "blade.glb"))
    export_glb(hands, os.path.join(OUT_DIR, "blade_hand.glb"))
    report_parts("blade", [sword] + hands)
    export_whole()


main()
