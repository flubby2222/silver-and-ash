"""Staerkerer Ghul, Fassung C "Buckel + Kamm" (Issue #851, Probestueck #333, Urteil des Menschen vom 2026-11-20)

Erzeugt Modell und Textur der Ghul-Variante nach assets/models/ (ghoul_strong.glb, ghoul_strong.png). Es nutzt die Bauteile von
tools/models/ghoul.py, ohne dieses zu aendern: der Quelltext wird eingelesen, der Aufruf von main() am Ende entfernt, der Rest
ausgefuehrt, und die fertigen Teile werden verformt (wie im Probestueck design/proben/grafik/ghul-stark-333/ghul_stark.py, Fassung C):
    - breitere Schultern (Schultergurtel x 1,25), laengere Arme (nach vorn), Kopf 8 % kleiner gegenueber dem Rumpf
    - Buckel ueber den Schulterblaettern
    - Kamm aus neun Knochenstacheln auf dem Rueckengrat
    - bleiche Haut: Haut/Knochen-Reihe der Hauptpalette, zwei Stufen heller; Lumpen aus der Stoff-Reihe
Das Modell entsteht in der GROESSE DES NORMALEN GHULS (Faktor 1,0): das Spiel zeichnet es mit variants.ghoul.sizeFactor (1,3) aus
assets/balance.json. Mit "-- --faktor 1.3" entsteht es 1,3-fach (so wie die Probe; zum Nachmessen gegen die Probe).

Aufruf (aus dem Repository-Wurzelverzeichnis; optional -- --ausgabe <Ordner> --faktor <Zahl>):
    "D:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python tools/models/ghoul_strong.py

Herkunft: alles per Skript, nichts heruntergeladen. Teile und Drehpunkte wie ghoul.py (docs/modelle.md): gleiche Namen, gleiche Eltern,
damit GhoulPose (Core) das Modell unveraendert bewegt.
"""

import json
import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
sys.path.insert(0, HERE)
import bpy  # noqa: E402
from psx import (V, G, rects_from_pixels, save_image, export_material, export_glb, report_parts,  # noqa: E402
                 to_game, pose)

OUT_DIR = os.path.join(ROOT, "assets", "models")
SCALE = 1.0


def _option(name, default):
    if "--" in sys.argv:
        args = sys.argv[sys.argv.index("--") + 1:]
        if name in args:
            return args[args.index(name) + 1]
    return default


OUT_DIR = os.path.abspath(_option("--ausgabe", OUT_DIR))
SCALE = float(_option("--faktor", SCALE))

PAL = {r["name"]: np.array(r["farben"], float)
       for k in ("grund", "akzent")
       for r in json.load(open(os.path.join(ROOT, "assets", "palette", "hauptpalette.json"), encoding="utf-8"))[k]}
HAUT, STOFF = PAL["Haut/Knochen"], PAL["Stoff"]

# --- Bauteile des normalen Ghuls laden --------------------------------------------------------------------------------

GHOUL_PATH = os.path.join(HERE, "ghoul.py")
_src = open(GHOUL_PATH, encoding="utf-8").read().rstrip()
assert _src.endswith("\nmain()"), "ghoul.py endet nicht mehr mit main()"
ns = {"__file__": GHOUL_PATH, "__name__": "ghoul_basis"}
exec(compile(_src[:-len("main()")], GHOUL_PATH, "exec"), ns)
TEX = ns["TEX"]
# Die Knochenzacken brauchen ein Feld: Lumpen schrumpfen auf 16 x 16, daneben liegt "bone".
RECTS = dict(ns["RECTS"])
RECTS["rags"] = (80, 0, 96, 16)
RECTS["bone"] = (96, 0, 112, 16)
ns["UV"] = rects_from_pixels(RECTS, TEX)

NECK = ns["NECK"]
SHOULDER_L = V(0.19, 0.67, 0.16)


# --- Verformung der Teile ---------------------------------------------------------------------------------------------

def ss(x, a, b):
    t = min(max((x - a) / (b - a), 0.0), 1.0)
    return t * t * (3 - 2 * t)


def torso(p):
    """Schultergurtel breiter (nur dort, nicht am Becken, nicht am Hals), Buckel ueber den Schulterblaettern."""
    x, y, z = p
    w = ss(z, -0.04, 0.10) * (1 - ss(z, 0.17, 0.24)) * ss(y, 0.5, 0.62)
    x *= 1 + 0.25 * w
    y += 0.075 * math.exp(-(((z - 0.04) / 0.13) ** 2)) * ss(y, 0.50, 0.62)
    return V(x, y, z)


def arm(p):
    """Arm um die (verformte) Schulter: nach vorn gestreckt, Handgelenk bleibt auf Hoehe 0,05."""
    sign = 1 if p.x >= 0 else -1
    sh = V(sign * SHOULDER_L.x, SHOULDER_L.y, SHOULDER_L.z)
    sh2 = torso(sh)
    sy = (sh2.y - 0.05) / (sh.y - 0.05)
    d = p - sh
    return V(sh2.x + d.x, sh2.y + d.y * sy, sh2.z + d.z * 1.22)


def head(p):
    return torso(NECK) + (p - NECK) * 0.92


def apply(name, p):
    if name == "torso":
        p = torso(p)
    elif name.startswith(("upper_arm", "forearm")):
        p = arm(p)
    elif name in ("head", "jaw"):
        p = head(p)
    return p * SCALE


def warp(part):
    """Alle Ecken und den Drehpunkt des Teils durch die Verformung schicken (Spiel-Achsen, absolut)."""
    newpiv = apply(part.name, part.pivot)
    for v in part.bm.verts:
        v.co = G(apply(part.name, part.pivot + to_game(v.co)) - newpiv)
    part.pivot = newpiv


# --- Kamm ---------------------------------------------------------------------------------------------------------------

SPINE = [(-0.23, 0.551), (-0.12, 0.611), (-0.02, 0.714), (0.07, 0.764), (0.15, 0.761)]   # (z, y) oben auf dem Grat


def add_crest(part):
    """Knochenkamm: neun fuenfseitige Zacken (geschlossene Pyramiden, Fuss im Rumpf versenkt) auf dem Rueckengrat."""
    heights = (0.07, 0.09, 0.12, 0.15, 0.17, 0.16, 0.14, 0.11, 0.08)
    for i, h in enumerate(heights):
        f = i / (len(heights) - 1) * (len(SPINE) - 1)
        k = min(int(f), len(SPINE) - 2)
        a, b = SPINE[k], SPINE[k + 1]
        t = f - k
        z, y = a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t
        part.spike((0, y - 0.03, z), (0, y + h, z - 0.35 * h), 0.032, "bone", sides=5)


def build_parts():
    torso_part, head_part, jaw = ns["build_torso"](), ns["build_head"](), ns["build_jaw"]()
    add_crest(torso_part)
    parts = [torso_part, head_part, jaw] + ns["build_arm"](1, 0.0) + ns["build_arm"](-1, 0.05)
    parts += ns["build_leg"](1) + ns["build_leg"](-1)
    for p in parts:
        warp(p)
    return parts


# --- Textur: Haut/Knochen-Reihe der Hauptpalette ----------------------------------------------------------------------

def lum(c):
    return c[..., 0] * 0.299 + c[..., 1] * 0.587 + c[..., 2] * 0.114


def to_ramp(img, ramp, boost=1.0, add=0.0):
    """Jeden Pixel auf die Stufe der Palettenreihe mit der naechsten Helligkeit legen (harte Stufen)."""
    y = np.clip(lum(img) * boost + add, 0, 255)
    idx = np.abs(y[..., None] - lum(ramp)[None, None, :]).argmin(-1)
    return ramp[idx]


def paint_bone(U, V_):
    """Knochenzacken: Fuss dunkel (Stufe 4), Mitte Stufe 6, Spitze Stufe 7, feine Rillen laengs."""
    ridge = ((np.floor(U * 10) % 2) == 0)
    out = np.where(V_[..., None] < 0.3, HAUT[4], np.where(V_[..., None] < 0.7, HAUT[6], HAUT[7]))
    return np.where(ridge[..., None] & (V_[..., None] > 0.15), np.where(V_[..., None] < 0.7, HAUT[5], HAUT[6]), out)


def pale_atlas():
    """Gleicher Malvorgang wie ghoul.py (gleiche Maler), dann je Feld auf die Palette: Haut -> Haut/Knochen um zwei
    Stufen heller, Lumpen -> Stoff (Helligkeit gleich), Knochenzacken auf die Haut/Knochen-Reihe gelegt (ohne Aufhellung)."""
    painters = dict(ns["PAINTERS"])
    painters["bone"] = paint_bone
    paint = 4
    atlas = np.zeros((TEX * paint, TEX * paint, 3))
    for name, (x0, y0, x1, y1) in RECTS.items():
        ph, pw = (y1 - y0) * paint, (x1 - x0) * paint
        U, V_ = np.meshgrid((np.arange(pw) + 0.5) / pw, (np.arange(ph) + 0.5) / ph)
        atlas[y0 * paint:y1 * paint, x0 * paint:x1 * paint] = painters[name](U, V_)
    small = atlas.reshape(TEX, paint, TEX, paint, 3).mean(axis=(1, 3))
    out = np.zeros_like(small)
    for name, (x0, y0, x1, y1) in RECTS.items():
        sub = small[y0:y1, x0:x1]
        if name == "rags":
            out[y0:y1, x0:x1] = to_ramp(sub, STOFF)
        elif name == "bone":
            out[y0:y1, x0:x1] = to_ramp(sub, HAUT)  # Mittelwert der 4x-Malung auf die Reihe legen, sonst Mischfarben
        else:
            out[y0:y1, x0:x1] = to_ramp(sub, HAUT, boost=1.30, add=8)
    return out


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    os.makedirs(OUT_DIR, exist_ok=True)
    image = save_image("ghoul_strong", pale_atlas(), os.path.join(OUT_DIR, "ghoul_strong.png"))
    coll = bpy.data.collections.new("GhulStark")
    bpy.context.scene.collection.children.link(coll)
    model = [p.build(coll, export_material("ghoul_strong", image)) for p in build_parts()]
    pose(model, {})
    export_glb(model, os.path.join(OUT_DIR, "ghoul_strong.glb"))
    report_parts("ghoul_strong", model)


main()
