"""HUD-Zeichen des Gegenstands "Red Thread" (Issue #1830): eine Garnspule mit losem Faden, im Stil der anderen
Gegenstands-Zeichen (Knochenfarbe von oben nach unten dunkler, gerastert, braune Fugen, harter Schatten unten rechts).

Aufruf (braucht numpy, kein bpy; das Python von Blender reicht):
  "D:\\Program Files\\Blender Foundation\\Blender 5.3\\5.3\\python\\bin\\python.exe" tools/hud/hud_garn.py [-- <Ausgabeordner>]

Es haengt icon_redthread an beide Atlanten (assets/hud/hud_parts.* und hud_parts_x2.*) an; liegt das Zeichen schon in
gleicher Groesse darin, ersetzt es nur seine Pixel an Ort und Stelle. Alle anderen Teile bleiben, wo sie sind. Ohne
Ausgabeordner schreibt es nach assets/hud/, sonst nach <Ordner>/hud/. Zwei Laeufe liefern bitgleiche Dateien.
"""
import importlib.util
import json
import os
import shutil
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", ".."))
SRC = os.path.join(REPO, "assets", "hud")
OUT = os.path.join(sys.argv[sys.argv.index("--") + 1], "hud") if "--" in sys.argv[:-1] else SRC
MARK = "tools/hud/hud_garn.py"
NAME = "icon_redthread"
SAME_PLACE = "icon_holster"     # Mitte wie die anderen Gegenstands-Zeichen

# Die Farben der anderen Gegenstands-Zeichen: Knochen in vier Stufen, Fuge, Schatten.
BONE = np.array([(240, 234, 216), (219, 218, 194), (199, 202, 172), (178, 186, 150)], np.uint8)
SEAM = (64, 47, 34, 255)
SHADOW = (14, 11, 20, 191)
BAYER = (np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]) + 0.5) / 16.0


def _load(name, file):
    spec = importlib.util.spec_from_file_location(name, os.path.join(HERE, file))
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


LB = _load("hud_lebensbalken", "hud_lebensbalken.py")   # PNG lesen und schreiben, Packen


def box(x, y, x0, y0, x1, y1):
    return (x >= x0) & (x <= x1) & (y >= y0) & (y <= y1)


def seg(x, y, a, b, width):
    ax, ay = a
    bx, by = b
    t = np.clip(((x - ax) * (bx - ax) + (y - ay) * (by - ay)) / ((bx - ax) ** 2 + (by - ay) ** 2), 0, 1)
    return np.hypot(x - ax - t * (bx - ax), y - ay - t * (by - ay)) <= width / 2


def spool(x, y):
    """Koordinaten -1 bis 1 (y nach unten). Gibt (Form, Fugen) zurueck."""
    flanges = box(x, y, -0.82, -0.95, 0.38, -0.62) | box(x, y, -0.82, 0.62, 0.38, 0.95)
    wound = (np.abs(x + 0.22) <= 0.46 + 0.14 * np.cos(y * np.pi / 1.4)) & (np.abs(y) <= 0.66)
    tail = (seg(x, y, (0.3, -0.12), (0.72, 0.06), 0.18) | seg(x, y, (0.72, 0.06), (0.74, 0.46), 0.18)
            | seg(x, y, (0.74, 0.46), (0.56, 0.6), 0.18) | seg(x, y, (0.74, 0.46), (0.95, 0.9), 0.18))
    lines = wound & ~flanges & (seg(x, y, (-0.9, -0.22), (0.5, -0.52), 0.13) | seg(x, y, (-0.9, 0.2), (0.5, -0.1), 0.13)
                                | seg(x, y, (-0.9, 0.62), (0.5, 0.32), 0.13))
    edges = wound & (box(x, y, -0.9, -0.62, 0.5, -0.52) | box(x, y, -0.9, 0.52, 0.5, 0.62))
    return flanges | wound | tail, lines | edges


def icon(w, h, shadow):
    """RGBA-Bild w x h; shadow = Versatz des Schattens in Pixeln (1 einfach, 2 doppelt fein)."""
    inner_w, inner_h = w - shadow, h - shadow
    xs = (np.arange(w) + 0.5) / inner_w * 2 - 1
    ys = (np.arange(h) + 0.5) / inner_h * 2 - 1
    x, y = np.meshgrid(xs, ys)
    body, seams = spool(x, y)
    out = np.zeros((h, w, 4), np.uint8)
    cast = np.zeros_like(body)
    cast[shadow:, shadow:] = body[:-shadow, :-shadow]
    out[cast] = SHADOW
    level = np.clip((y + 1) / 2, 0, 0.999) * (len(BONE) - 1)
    step = np.floor(level + np.tile(BAYER, (h // 4 + 1, w // 4 + 1))[:h, :w] * 0.5 + 0.25).astype(int)
    step = np.clip(step, 0, len(BONE) - 1)
    out[body, :3] = BONE[step[body]]
    out[body, 3] = 255
    out[seams & body] = SEAM
    return out


def append(name, w, h, shadow):
    table = json.load(open(os.path.join(SRC, name + ".json"), encoding="utf-8"))
    atlas = LB.read_png(os.path.join(SRC, name + ".png"))
    ref = next(p for p in table["parts"] if p["name"] == SAME_PLACE)
    image = icon(w, h, shadow)
    old = next((p for p in table["parts"] if p["name"] == NAME), None)
    os.makedirs(OUT, exist_ok=True)
    if old is not None and (old["w"], old["h"]) == (w, h):
        atlas[old["y"]:old["y"] + h, old["x"]:old["x"] + w] = image
        LB.write_png(os.path.join(OUT, name + ".png"), atlas)
        if OUT != SRC:
            shutil.copyfile(os.path.join(SRC, name + ".json"), os.path.join(OUT, name + ".json"))
        print(name, "an Ort und Stelle ersetzt")
        return
    if old is not None:
        raise SystemExit(f"{NAME} liegt in anderer Groesse in {name}: erst git checkout -- assets/hud, dann neu laufen.")
    top = table["height"] + 1
    grown = np.zeros((top + h, table["width"], 4), np.uint8)
    grown[:atlas.shape[0]] = atlas
    grown[top:top + h, 0:w] = image
    table["parts"].append({"name": NAME, "x": 0, "y": top, "w": w, "h": h,
                           "layoutX": ref["layoutX"] + (ref["w"] - w) // 2, "layoutY": ref["layoutY"] + (ref["h"] - h) // 2,
                           "source": MARK})
    table["height"] = top + h
    LB.write_png(os.path.join(OUT, name + ".png"), grown)
    with open(os.path.join(OUT, name + ".json"), "w", newline="\n", encoding="utf-8") as f:
        f.write(json.dumps(table, indent=1, ensure_ascii=False) + "\n")
    print(name, "Teile", len(table["parts"]), "Atlas", table["width"], "x", table["height"])


def main():
    append("hud_parts_x2", 44, 46, 2)
    append("hud_parts", 17, 17, 1)


if __name__ == "__main__":
    main()
