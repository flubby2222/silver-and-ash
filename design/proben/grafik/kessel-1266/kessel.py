"""Kessel-Probestueck #1266, Runde 1: nur das Modell, zwei deutlich verschiedene Varianten, Inhalt als eigene Flaeche.

  haengend   Haengekessel an einem Dreibein ueber einer Feuergrube (Steinring, verkohlte Scheite, Kette, Henkelbuegel)
  stehend    Standkessel: bauchiger Topf auf drei Klauenfuessen, Ohren, Henkelbuegel, Nietenband

Teile je glb: base (alles Feste) und brew (der Sud: eigenes Teil, eigenes Material "kessel_brew", eigenes Bild 32 x 32;
parent base, Drehpunkt in der Mitte der Sudflaeche), damit der Effektdesigner in Runde 2 das Brodeln darauf legen kann.
Keine Flamme und kein Rot: Feuer ist Sache der Effekte. Farben nur aus der Hauptpalette: Eisen (Kessel, Beschlaege),
Stein (Steinring, Kohle, Scheite als Holzkohle), Haut/Knochen als truebes Gruengrau (Sud).

Aufruf (Repository-Wurzel, TEMP/TMP auf einen freien Ordner setzen):
    "D:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python design/proben/grafik/kessel-1266/kessel.py -- <Ausgabeordner> [--ohne-schattierung]
Als Modul: build(variante, collection) -> (Teile, Atlas, Sudbild); alles per Skript, nichts heruntergeladen.
Spiel-Achsen (x seitlich, y oben, z vorn), Meter, Ursprung Mitte am Boden. Vorn ist +z (die Kamera steht bei +z).
"""
import json
import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "tools", "models"))
import bpy  # noqa: E402
from psx import V, Part, rects_from_pixels, vnoise, save_image, export_material, export_glb, report_parts, tube  # noqa: E402

SCHATTIERUNG = True          # Regel 33; --ohne-schattierung schaltet sie fuer das Vergleichsbild ab
TEX = 128

with open(os.path.join(ROOT, "assets", "palette", "hauptpalette.json"), encoding="utf-8") as _f:
    _P = json.load(_f)
RAMPS = {r["name"]: np.array(r["farben"], float) for r in _P["grund"] + _P["akzent"]}
EISEN, STEIN, HOLZ, KNOCHEN = RAMPS["Eisen"], RAMPS["Stein"], RAMPS["Holz"], RAMPS["Haut/Knochen"]

# Atlas 128 x 128 (Pixel, y von unten): Kessel-Mantel (je Profilstrecke 8 oder 9 Zeilen), Stein, Holz, Kohle, Eisen
RECTS = {"kessel": (0, 56, 48, 128), "stein": (48, 96, 80, 128), "holz": (80, 96, 112, 128),
         "kohle": (48, 64, 80, 96), "eisen": (80, 64, 112, 96)}
UV = rects_from_pixels(RECTS, TEX)
BREW_RECTS = {"top": (0, 0, 32, 32), "mound": (8, 8, 24, 24)}
BREW_UV = rects_from_pixels(BREW_RECTS, 32)

# Profil des Kessels (Radius, Hoehe), von unten aussen ueber den Rand nach innen bis zum Innenboden
PROFIL = {
    "haengend": [(0.26, 0.32), (0.42, 0.38), (0.51, 0.52), (0.50, 0.70), (0.53, 0.80), (0.53, 0.83), (0.44, 0.83),
                 (0.42, 0.66), (0.30, 0.56)],
    "stehend": [(0.22, 0.24), (0.38, 0.28), (0.47, 0.42), (0.47, 0.60), (0.41, 0.73), (0.46, 0.77), (0.46, 0.80),
                (0.36, 0.80), (0.38, 0.66), (0.30, 0.50)],
}
ROLLEN = {
    "haengend": ["unten", "unterbauch", "bauch", "unterrand", "randkante", "randoben", "innen", "innen_tief"],
    "stehend": ["unten", "unterbauch", "bauch", "hals", "unterrand", "randkante", "randoben", "innen", "innen_tief"],
}
SUD = {"haengend": dict(y=0.78, r=0.445, dick=0.16, hoeher=0.035), "stehend": dict(y=0.77, r=0.375, dick=0.18, hoeher=0.025)}
NAMEN = {"haengend": "Haengekessel am Dreibein", "stehend": "Standkessel auf Klauenfuessen"}
N = 12
A0 = math.pi / N             # eine Flaeche zeigt nach vorn (+z)


# --- Malen: Stufenwerte (Kommazahl auf der Reihe), gerundet wird am Ende ----------------------------------------------------

def rgb(level, ramp):
    idx = np.clip(np.rint(level), 0, len(ramp) - 1).astype(int)
    return ramp[idx]


def kessel_mantel(variante, h=72, w=48):
    """Eine Zeilengruppe je Profilstrecke (von unten). Dunkles Gusseisen, Nietenband am Bauch, helle Kante oben am Rand."""
    rollen = ROLLEN[variante]
    zeilen = h // len(rollen)
    a = np.zeros((h, w))
    x = np.arange(w)
    facette = (x % 4)                      # 12 Flaechen mit je 4 Pixeln
    for j, rolle in enumerate(rollen):
        for r in range(zeilen):
            t = r / (zeilen - 1)
            row = np.full(w, 1.0)
            if rolle == "unten":
                row[:] = 0.4 + 0.3 * t
            elif rolle == "unterbauch":
                row[:] = 0.8 + 0.7 * t
            elif rolle == "bauch":
                row[:] = 1.5 + 0.2 * t
                if r in (1, 2):                      # Schatten unter dem Band
                    row[:] = 0.7
                elif r in (zeilen - 3, zeilen - 2):   # Nietenband
                    row[:] = 2.2
                    if r == zeilen - 3:
                        row[(facette == 1) | (facette == 2)] = 3.4   # Nieten 2 x 2 je Flaeche (hier eine Zeile, die zweite folgt)
                elif r == zeilen - 1:
                    row[:] = 3.0                      # Lichtkante des Bandes
            elif rolle == "hals":
                row[:] = 1.2 + 0.5 * t
                if r >= zeilen - 3:
                    row[:] = 2.3
            elif rolle == "unterrand":
                row[:] = 0.4 + 0.6 * t                # Schlagschatten unter dem Wulst
            elif rolle == "randkante":
                row[:] = 2.6
            elif rolle == "randoben":
                row[:] = 3.6 if r in (0, 1, zeilen - 1) else 3.0
            elif rolle == "innen":
                row[:] = 1.2 - 0.9 * (1 - t) + 0.2     # Russ: nach unten dunkler
            elif rolle == "innen_tief":
                row[:] = 0.3
            a[j * zeilen + r] = row
    if SCHATTIERUNG:
        a[:, facette == 0] -= 0.5                      # Verdeckung in den Fugen der Flaechen
        a[:, 0:2] -= 0.4                               # Schweissnaht an der Naht des Rings
        # zweite Nietenzeile direkt unter der ersten (2 x 2 Pixel)
        j = rollen.index("bauch")
        r2 = j * zeilen + zeilen - 4
        for f in range(N):
            a[r2, f * 4 + 1:f * 4 + 3] = 3.4
    return a


def eisen_klein(w=32, h=32):
    a = np.full((h, w), 1.8)
    a[h - 4:] += 1.4            # Lichtkante oben
    a[:5] -= 1.0                # Schmutz unten
    a[:, :2] -= 0.7
    a[:, w - 2:] -= 0.7
    a[::8] -= 0.5
    return a


def stein_block(w=32, h=32):
    n = vnoise(h, w, 3, 3, 4)
    a = 6.4 + 1.6 * (n - 0.5) * 2
    a[h - 3:] += 1.6            # helle Oberkante
    a[:4] -= 2.0                # Schmutz und Verdeckung unten
    a[:, :2] -= 1.2
    a[:, w - 3:] -= 1.6
    for k in range(12):         # ein Riss
        a[10 + k, 8 + (k * 5) // 6: 10 + (k * 5) // 6] -= 2.5
    return a


def holz_kohle(w=32, h=32):
    col = (np.arange(w) // 4) % 3
    a = 1.6 + 1.0 * (col == 1) - 0.6 * (col == 2)
    a = np.tile(a, (h, 1))
    a[h - 3:] += 1.0
    a[:5] -= 0.8
    return a


def kohle(w=32, h=32):
    n = vnoise(h, w, 6, 6, 9)
    a = 0.8 + 2.2 * (n > 0.62) + 1.2 * (n > 0.8)
    return a


def sud_bild():
    """Truebes Gruengrau aus Haut/Knochen: dunkle Mitte, Schaumring am Rand, Blasen. 32 x 32, Zeile 0 unten."""
    y, x = np.mgrid[0:32, 0:32]
    u, v = (x + 0.5) / 32 - 0.5, (y + 0.5) / 32 - 0.5
    r = np.hypot(u, v) / 0.5
    n = vnoise(32, 32, 4, 4, 11)
    a = 2.5 + 1.2 * (n > 0.55) - 1.0 * (n < 0.3)
    a = np.where(r > 0.78, 4.4, a)                    # Schaumring
    a = np.where(r > 0.93, 3.2, a)                    # feiner dunkler Rand am Kesselrand
    rng = np.random.default_rng(5)
    for _ in range(10):                               # Blasen: 4 x 4 mit hellem Ring und dunkler Mitte
        bx, by = rng.integers(5, 27, 2)
        if np.hypot(bx - 16, by - 16) > 12:
            continue
        a[by - 1:by + 3, bx - 1:bx + 3] = 5.3
        a[by:by + 2, bx:bx + 2] = 3.0
    for _ in range(4):                                # Glanzpunkte 2 x 2
        bx, by = rng.integers(6, 26, 2)
        a[by:by + 2, bx:bx + 2] = 6.2
    return a


def atlas_malen(variante):
    img = np.tile(STEIN[0], (TEX, TEX, 1))

    def put(name, level, ramp):
        x0, y0, x1, y1 = RECTS[name]
        img[y0:y1, x0:x1] = rgb(level, ramp)
    put("kessel", kessel_mantel(variante), EISEN)
    put("stein", stein_block(), STEIN)
    put("holz", holz_kohle(), STEIN)
    put("kohle", kohle(), STEIN)
    put("eisen", eisen_klein(), EISEN)
    return img


# --- Geometrie ------------------------------------------------------------------------------------------------------------

def drehen(x, z, a):
    return x * math.cos(a) - z * math.sin(a), x * math.sin(a) + z * math.cos(a)


def ring(r, y, n=N, a0=A0):
    return [V(r * math.cos(a0 + 2 * math.pi * k / n), y, r * math.sin(a0 + 2 * math.pi * k / n)) for k in range(n)]


def frustum(part, bot, top, rect):
    n = len(bot)
    polys = [[bot[k], bot[(k + 1) % n], top[(k + 1) % n], top[k]] for k in range(n)] + [list(bot), list(reversed(top))]
    part.convex(polys, rect)


def quad(cx, cy, cz, hw, hd, ang=0.0):
    pts = []
    for sx, sz in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
        x, z = drehen(sx * hw, sz * hd, ang)
        pts.append(V(cx + x, cy, cz + z))
    return pts


def block(part, cx, cz, ang, w, d, h, y0, rect, spitz=0.9):
    frustum(part, quad(cx, y0, cz, w / 2, d / 2, ang), quad(cx, y0 + h, cz, w / 2 * spitz, d / 2 * spitz, ang), rect)


def kessel_koerper(part, variante):
    rings = [ring(r, y) for r, y in PROFIL[variante]]
    part.loft(rings, "kessel")


def buegel(part, links, rechts, hoehe, dicke=0.022, schritte=5):
    """Henkelbuegel als Halbbogen in der x-y-Ebene (vierseitiger Querschnitt)."""
    cx, cy = (links[0] + rechts[0]) / 2, links[1]
    rx = (rechts[0] - links[0]) / 2
    pts = [V(cx - rx * math.cos(math.pi * i / schritte), cy + hoehe * math.sin(math.pi * i / schritte), 0.0) for i in range(schritte + 1)]
    part.loft(tube(pts, [(dicke, dicke, dicke)] * len(pts), 4, ref_up=V(0, 0, 1)), "eisen")


def haengend_teile():
    base = Part("base", (0, 0, 0), UV)
    # Feuergrube: Kohlebett, Steinring, zwei verkohlte Scheite
    base.prism([(0.70 * math.cos(A0 + 2 * math.pi * k / 8), 0, 0.70 * math.sin(A0 + 2 * math.pi * k / 8)) for k in range(8)],
               (0, 0.12, 0), "kohle")
    hoehen = (0.22, 0.26, 0.20, 0.25, 0.23, 0.27, 0.21, 0.24)
    for k in range(8):
        a = 2 * math.pi * k / 8 + 0.2
        block(base, 0.80 * math.cos(a), 0.80 * math.sin(a), -a + math.pi / 2, 0.44, 0.28, hoehen[k], 0.0, "stein")
    for ang, off in ((0.35, 0.0), (1.95, 0.0)):
        x0, z0 = drehen(-0.45, 0.0, ang)
        x1, z1 = drehen(0.45, 0.0, ang)
        for dy, hh in ((0.10, 0.12),):
            frustum(base, quad(0, dy, 0, 0.45, 0.06, ang), quad(0, dy + hh, 0, 0.45, 0.05, ang), "holz")
    # Dreibein aus Eisenstangen, Spitze mit Ring, Kette, Buegel
    for k in range(3):
        a = math.radians(270 + 120 * k)
        foot = V(1.25 * math.cos(a), 0, 1.25 * math.sin(a))
        top = V(0.07 * math.cos(a), 1.86, 0.07 * math.sin(a))
        def sq(c, hw):
            return [V(c.x + dx, c.y, c.z + dz) for dx, dz in ((-hw, -hw), (hw, -hw), (hw, hw), (-hw, hw))]
        frustum(base, sq(foot, 0.045), sq(top, 0.032), "eisen")
    base.prism([(0.11 * math.cos(A0 + 2 * math.pi * k / 6), 1.80, 0.11 * math.sin(A0 + 2 * math.pi * k / 6)) for k in range(6)],
               (0, 0.14, 0), "eisen")
    for i, yc in enumerate((1.72, 1.57, 1.42, 1.27)):
        w, d = (0.05, 0.03) if i % 2 == 0 else (0.03, 0.05)
        base.box((-w / 2, yc - 0.085, -d / 2), (w / 2, yc + 0.085, d / 2), "eisen")
    kessel_koerper(base, "haengend")
    buegel(base, (-0.53, 0.80), (0.53, 0.80), 0.37)
    return base


def stehend_teile():
    base = Part("base", (0, 0, 0), UV)
    kessel_koerper(base, "stehend")
    for k in range(3):
        a = math.radians(30 + 120 * k)
        c, s = math.cos(a), math.sin(a)

        def sq(r, y, hw):
            return [V(r * c + dx * c - dz * s, y, r * s + dx * s + dz * c) for dx, dz in ((-hw, -hw), (hw, -hw), (hw, hw), (-hw, hw))]
        frustum(base, sq(0.38, 0.0, 0.050), sq(0.26, 0.27, 0.065), "eisen")
        frustum(base, quad(0.38 * c + 0.07 * c, 0.0, 0.38 * s + 0.07 * s, 0.075, 0.05, -a),
                quad(0.38 * c + 0.07 * c, 0.055, 0.38 * s + 0.07 * s, 0.07, 0.045, -a), "eisen")
    for sx in (-1, 1):                                     # Ohren am Rand
        base.box((sx * 0.43 if sx > 0 else -0.57, 0.68, -0.05), (0.57 if sx > 0 else -0.43, 0.80, 0.05), "eisen")
    buegel(base, (-0.54, 0.74), (0.54, 0.74), 0.36)
    return base


def sud_teil(variante):
    s = SUD[variante]
    brew = Part("brew", (0, s["y"], 0), BREW_UV, parent="base")
    pts = [(s["r"] * math.cos(A0 + 2 * math.pi * k / N), s["y"] - s["dick"], s["r"] * math.sin(A0 + 2 * math.pi * k / N)) for k in range(N)]
    brew.prism(pts, (0, s["dick"], 0), "top")
    pts2 = [(0.62 * s["r"] * math.cos(2 * math.pi * k / 8), s["y"], 0.62 * s["r"] * math.sin(2 * math.pi * k / 8)) for k in range(8)]
    brew.prism(pts2, (0, s["hoeher"], 0), "mound")
    return brew


def build(variante, collection):
    base = haengend_teile() if variante == "haengend" else stehend_teile()
    atlas = atlas_malen(variante)
    sud = sud_bild()
    img = save_image(f"kessel_{variante}", atlas, os.path.join(os.environ.get("TEMP", "."), f"kessel_{variante}.png"))
    bimg = save_image(f"kessel_brew_{variante}", rgb(sud, KNOCHEN), os.path.join(os.environ.get("TEMP", "."), f"kessel_brew_{variante}.png"))
    return base, sud_teil(variante), atlas, rgb(sud, KNOCHEN), img, bimg


def main():
    global SCHATTIERUNG
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    out = os.path.abspath(args[0]) if args else os.path.join(os.getcwd(), "kessel")
    if "--ohne-schattierung" in args:
        SCHATTIERUNG = False
    os.makedirs(out, exist_ok=True)
    for variante in ("haengend", "stehend"):
        bpy.ops.wm.read_factory_settings(use_empty=True)
        coll = bpy.data.collections.new("Kessel")
        bpy.context.scene.collection.children.link(coll)
        base, brew, atlas, sudrgb, img, bimg = build(variante, coll)
        # Bilder an den Zielort, dann Materialien (zwei Materialien = zwei Primitive in der glb)
        apng, bpng = os.path.join(out, f"kessel_{variante}.png"), os.path.join(out, f"kessel_{variante}_brew.png")
        img = save_image(f"kessel_{variante}", atlas, apng)
        bimg = save_image(f"kessel_brew_{variante}", sudrgb, bpng)
        mat = export_material(f"kessel_{variante}", img)
        bmat = export_material("kessel_brew", bimg)
        objs = [base.build(coll, mat, smooth=False), brew.build(coll, bmat, smooth=False)]
        export_glb(objs, os.path.join(out, f"kessel_{variante}.glb"))
        report_parts(f"kessel_{variante}", objs)
        tris = {o.name: len(o.data.polygons) for o in objs}
        lo = np.min([np.min([tuple(o.matrix_world @ v.co) for v in o.data.vertices], axis=0) for o in objs], axis=0)
        hi = np.max([np.max([tuple(o.matrix_world @ v.co) for v in o.data.vertices], axis=0) for o in objs], axis=0)
        print(f"MASS kessel_{variante} breite {hi[0]-lo[0]:.3f} tiefe {hi[1]-lo[1]:.3f} hoehe {hi[2]-lo[2]:.3f} "
              f"dreiecke {sum(tris.values())} {tris} farben_atlas {len(np.unique(atlas.reshape(-1, 3), axis=0))} "
              f"farben_sud {len(np.unique(sudrgb.reshape(-1, 3), axis=0))}")


if __name__ == "__main__":
    main()
