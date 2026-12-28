"""Tueren (Issue #245): Holztuer, Eisentuer, Haendler-, Beuteraum- und Gittertuer, Risswand. Das Bosstor baut boss_portal.py.

Erzeuger fuer das Spiel. Erzeugt nur Modelle und Texturen nach assets/models/, keine Probebilder, dazu die Liste der gelesenen
Wand-Texturen (tools/models/door_frame_sources.sha256).

Aufruf (aus dem Repository-Wurzelverzeichnis), danach python tools/models/check_closed.py und tools/models/checksums.py:
    "D:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python tools/models/door.py

Alles per Skript, nichts heruntergeladen. Spiel-Achsen (x seitlich, y oben, z vorn), Meter. Ursprung: Mitte des Durchgangs
auf dem Boden, Tuerflaeche in der x/y-Ebene, Dicke in z. Durchgang = Zelle des Spiels: 2 m breit, 2 m tief, 3,5 m hoch.

Je Tuerart zwei Sorten Dateien, gebaut von tuer_bauen.py (Issue #1574, hoechstens 400 Dreiecke je Datei):
  door_<art>.glb               nur bewegliche Teile (leaf_a, leaf_b bzw. leaf, lock), kein Stein. Haendler-, Beuteraum- und
                               Gittertuer (merchant, loot, gate) stehen bisher nur im Musterraum; Knoten in tuer_weitere.py.
  door_frame_<art>_<v>.glb     der Steinrahmen fuer die Wandvariante v (a, b, c, d): Knoten "portal_front" (Stein der +z-Seite)
                               und "portal_back" (Stein der -z-Seite), beide fest; die Wandflaeche zeigt die Wandkachel der
                               Variante Pixel fuer Pixel. Das Spiel zeichnet portal_front aus der Datei der Variante der
                               +z-Seite und portal_back aus der der -z-Seite (DoorFrameLook im Core).
                               door_frame_locked traegt Eisen- und Gittertuer: Sie gehen nur zu portal_back hin auf, dort ist
                               die Nische oben gerade; vorn ist es der Rahmen der Holztuer.
Aendert sich eine Wand-Textur oder die Palette, passt der Rahmen nicht mehr; ein Test vergleicht door_frame_sources.sha256 mit
assets/textures/textures.sha256 und schlaegt fehl, bis dieses Skript neu gelaufen ist.

Die Risswand hat nur den Knoten "cracks". Wie das Spiel die Teile bewegt: docs/modelle.md (Tueren).
"""
import math
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy  # noqa: E402
import pillar_kit as PK  # noqa: E402
import tuer_bauen as TB  # noqa: E402
from psx import Part, rects_from_pixels, vnoise, save_image, export_material, export_glb, report_parts  # noqa: E402

sys.path.insert(0, os.path.join(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))), "tools", "palette"))
import snap as palette_snap  # noqa: E402

TOOLS = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(TOOLS))
OUT_DIR = os.path.join(ROOT, "assets", "models")
SOURCES = os.path.join(TOOLS, "door_frame_sources.sha256")
TEX = 128
TUEREN = ["door_normal", "door_locked", "door_merchant", "door_loot", "door_gate", "door_frame_normal", "door_frame_locked"]


# --- Risswand (aus Runde 1 unveraendert: eigener Atlas, alles dunkel) -------------------------------------------------

CRACKED_RECTS = {
    "planks": (0, 0, 44, 128),
    "plate": (44, 0, 108, 64),
    "iron": (44, 64, 76, 96),
    "edge": (76, 64, 108, 96),
    "bone": (108, 0, 128, 32),
    "glow": (108, 32, 128, 64),
    "lock": (44, 96, 108, 128),
    "dark": (108, 64, 128, 128),
}
CRACKED_UV = rects_from_pixels(CRACKED_RECTS, TEX)


def cracked_painters():
    return {name: (lambda U, V_: np.broadcast_to(np.array((28, 24, 30), float), U.shape + (3,)).copy() *
                   (0.8 + 0.4 * vnoise(U.shape[0], U.shape[1], 4, 4, 9))[..., None]) for name in CRACKED_RECTS}


def cracked_node():
    """Risse im Mauerwerk: duenne dunkle Streifen knapp vor beiden Flaechen der Wandzelle (Zelltiefe 2 m, also z = +-1)."""
    part = Part("cracks", (0, 0, 0), CRACKED_UV)
    lines = [  # (x0, y0, x1, y1, breite)
        (0.00, 1.15, 0.30, 1.45, 0.024), (0.30, 1.45, 0.34, 1.85, 0.018), (0.30, 1.45, 0.62, 1.55, 0.016),
        (0.00, 1.15, -0.25, 1.05, 0.022), (-0.25, 1.05, -0.32, 0.65, 0.02), (-0.25, 1.05, -0.55, 1.2, 0.014),
        (0.00, 1.15, 0.06, 0.70, 0.024), (0.06, 0.70, -0.05, 0.30, 0.018), (0.06, 0.70, 0.30, 0.55, 0.014),
        (0.34, 1.85, 0.2, 2.25, 0.012), (-0.32, 0.65, -0.5, 0.3, 0.012),
    ]
    for face in (-1, 1):
        z = face * (1.0 + 0.012)
        for x0, y0, x1, y1, wd in lines:
            dx, dy = x1 - x0, y1 - y0
            ln = math.hypot(dx, dy)
            nx, ny = -dy / ln * wd / 2, dx / ln * wd / 2
            pts = [(x0 - nx, y0 - ny, z), (x1 - nx, y1 - ny, z), (x1 + nx, y1 + ny, z), (x0 + nx, y0 + ny, z)]
            part.prism(pts, (0, 0, face * 0.004), "dark")
    return part


# --- Ausgabe ------------------------------------------------------------------------------------------------------

def colours_of(tex):
    return len({tuple(p) for p in np.round(tex).reshape(-1, 3).astype(int)})


def write(name, tex, parts):
    """Ein Modell mit eigener Textur nach assets/models/<name>.glb und .png."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    coll = bpy.data.collections.new("Tuer")
    bpy.context.scene.collection.children.link(coll)
    image = save_image(name, tex, os.path.join(OUT_DIR, name + ".png"))
    mat = export_material(name, image)
    objs = [p.build(coll, mat, smooth=False) for p in parts]
    export_glb(objs, os.path.join(OUT_DIR, name + ".glb"))
    report_parts(name, objs)
    h, w = tex.shape[:2]
    print(f"TEXTUR {name} {w}x{h} Farben {colours_of(tex)}")


def paint_on_stein(pixel_rects, painters_, size, paint=4):
    """Wie psx.paint_atlas, aber ohne k-Means: das in paint-facher Groesse gemalte und verkleinerte Bild wird Pixel fuer
    Pixel auf die naechste Stufe der Reihe Stein der Hauptpalette gesetzt (Issue #280). Feld [y][x][rgb], Zeile 0 unten."""
    w, h = size if isinstance(size, tuple) else (size, size)
    atlas = np.zeros((h * paint, w * paint, 3))
    for name, (x0, y0, x1, y1) in pixel_rects.items():
        ph, pw = (y1 - y0) * paint, (x1 - x0) * paint
        U, V_ = np.meshgrid((np.arange(pw) + 0.5) / pw, (np.arange(ph) + 0.5) / ph)
        atlas[y0 * paint:y1 * paint, x0 * paint:x1 * paint] = painters_[name](U, V_)
    small = atlas.reshape(h, paint, w, paint, 3).mean(axis=(1, 3))
    return palette_snap.snap(np.clip(small, 0, 255), palette_snap.colours("Stein"))


def main():
    TB.bauen(OUT_DIR, TUEREN)
    write("door_cracked", paint_on_stein(CRACKED_RECTS, cracked_painters(), TEX), [cracked_node()])
    PK.write_sources(SOURCES, "tools/models/door.py", "door frames")


if __name__ == "__main__":
    main()
