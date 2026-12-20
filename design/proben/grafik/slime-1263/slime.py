"""Slime, der sich teilt (Issue #1263): drei Entwuerfe (a Grabschleim, b Blutklumpen, c Wachskerze) in drei Groessen.

Aufruf (aus dem Repository-Wurzelverzeichnis; TEMP auf D: legen):
    blender --background --python design/proben/grafik/slime-1263/slime.py -- a      (oder b, c)
Erzeugt modelle/slime_<entwurf>_<gross|mittel|klein>.glb und modelle/slime_<entwurf>.png (eine Textur je Entwurf,
128 x 128, nur Stufen der Hauptpalette). Alle Groessen sind dasselbe Netz, nur skaliert (Faktoren unten).

Wabbeln (nicht animiert): Knoten "body" wird um den Bodenmittelpunkt in y gestaucht und in x/z gedehnt (Volumen
erhalten: sy = 1 - k, sxz = 1 + k/2, k etwa 0,08 im Gehen, 0,25 beim Aufprall/Teilen); "extras" (Knochen, Schaedel,
Zunge, Kruste) haengen am selben Drehpunkt, nehmen aber nur die halbe Stauchung mit und hinken einen Tick nach, das
ergibt das Nachschwingen ohne Skelett. Beim Angriff: body streckt sich nach vorn (z), extras bleiben zurueck.
"""

import math
import os
import sys

import numpy as np

HIER = os.path.dirname(os.path.abspath(__file__))
WURZEL = os.path.abspath(os.path.join(HIER, "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(WURZEL, "tools", "models"))
import bpy  # noqa: E402
from psx import V, Part, rects_from_pixels, save_image, export_material, export_glb, bake_scale  # noqa: E402
from schleim_bausteine import (abstand_schief, blob_ringe, ellipsoid_ringe, rohr, knochen_radien, felder, abstand, stufen,  # noqa: E402
                               dreieck, flecken, atlas, wrap)

GROESSEN = {"gross": 1.0, "mittel": 0.62, "klein": 0.38}
SIZE = 128
RECTS_PX = {"body": (0, 0, 128, 76), "extras": (0, 76, 128, 100), "knochen": (0, 100, 64, 128),
            "schaedel": (64, 100, 128, 128)}
RECTS = rects_from_pixels(RECTS_PX, SIZE)

# Reihen der Hauptpalette (dunkel -> hell)
HK = [(16, 25, 20), (40, 58, 43), (72, 89, 67), (109, 118, 96), (140, 148, 115), (170, 172, 139), (195, 192, 164), (216, 210, 192)]
STOFF = [(18, 17, 34), (23, 24, 48), (30, 34, 62), (36, 45, 76), (60, 75, 116), (86, 107, 154), (126, 145, 178), (168, 181, 199)]
BLUT = [(27, 9, 15), (64, 17, 28), (105, 20, 34), (150, 20, 30), (175, 25, 35), (200, 30, 40), (225, 58, 48), (231, 110, 85)]
STEIN = [(16, 11, 20), (38, 34, 40), (45, 40, 47), (52, 46, 54), (61, 52, 56), (71, 61, 66), (79, 67, 73), (86, 74, 80),
         (95, 81, 88), (105, 91, 97), (113, 97, 104)]
KNOCHEN = HK[3:8]


# --- Malen ---------------------------------------------------------------------------------------------------------

def segment_abstand(a, ph, p0, p1, breite):
    """Abstand (in Breiten) zu einer Strecke p0 -> p1 im (a * cos(phi), phi)-Raum, fuer Knochen unter der Haut."""
    x, y = a * np.cos(ph), ph
    ax, ay, bx, by = p0[0], p0[1], p1[0], p1[1]
    dx, dy = bx - ax, by - ay
    t = np.clip(((x - ax) * dx + (y - ay) * dy) / (dx * dx + dy * dy), 0, 1)
    return np.hypot(x - (ax + t * dx), y - (ay + t * dy)) / breite


def schmutz_saum(img, ph, n, grenze=0.11):
    """Saum zum Boden: Schmutz in Stein-Stufen (Regel 33, Punkt 4), Rand per Rauschen unregelmaessig."""
    m = ph < grenze + (n - 0.5) * 0.10
    img[m] = np.array(STEIN[4])
    m2 = ph < (grenze - 0.05) + (n - 0.5) * 0.10
    img[m2] = np.array(STEIN[3])
    return img


def augen_schlitz(img, a, ph, mitten, rx, ry, pit):
    """Schlitzaugen, zur Mitte hin abfallend (finster): dunkle Hoehle, truber Augapfel, Lid-Schatten, senkrechte Pupille."""
    for a0, p0, w in mitten:
        img[abstand_schief(a, ph, a0, p0, rx, ry, w) < 1.0] = np.array(pit)
        ball = abstand_schief(a, ph, a0, p0 - 0.015, rx * 0.80, ry * 0.62, w)
        img[ball < 1.0] = np.array(HK[6])
        img[(ball < 1.0) & (ball > 0.55) & (np.sin(w) * 0 + ph > p0 + 0.2 * ry)] = np.array(HK[5])
        img[abstand_schief(a, ph, a0 + 0.02 * np.sign(a0), p0 - 0.015, rx * 0.20, ry * 0.60, w) < 1.0] = np.array(pit)
    return img


def maler_koerper(spec):
    phis, ramp, pit = spec["phis"], spec["ramp"], spec["pit"]

    def maler(U, V_):
        h, w = U.shape
        a, ph = felder(U, V_, phis)
        n = flecken(h, w, spec.get("seed", 3), 5)
        s = 0.50 + 0.30 * np.sin(ph) + (n - 0.5) * 0.22 - 0.30 * np.exp(-ph / 0.20)
        s += 0.05 * np.cos(a + 0.8)                                         # Licht von oben links
        img = stufen(np.clip(s, 0, 0.999), ramp)
        glanz = spec["glanz"]
        for a0, p0, wa, wp in spec.get("glanzflecken", ()):
            img[abstand(a, ph, a0, p0, wa, wp) < 1.0] = np.array(glanz)
        img = spec["merkmale"](img, a, ph, n)
        return schmutz_saum(img, ph, n, spec.get("saum", 0.11))
    return maler


def maler_knochen(ende_dunkel=0.2):
    def maler(U, V_):
        h, w = U.shape
        n = flecken(h, w, 9, 4)
        s = 0.55 + 0.35 * np.cos((U - 0.28) * 2 * np.pi) * 0.7 + (n - 0.5) * 0.12
        s = np.where((V_ < ende_dunkel) | (V_ > 1 - 0.08), s - 0.35, s)
        return stufen(np.clip(s, 0, 0.999), KNOCHEN)
    return maler


def maler_schaedel(pit):
    phis = np.linspace(-1.3, 1.3, 8)

    def maler(U, V_):
        h, w = U.shape
        a, ph = felder(U, V_, phis)
        n = flecken(h, w, 11, 4)
        s = 0.62 + 0.28 * np.sin(ph) + (n - 0.5) * 0.14
        img = stufen(np.clip(s, 0, 0.999), KNOCHEN)
        for sgn in (-1, 1):                                                 # Augenhoehlen, nicht quadratisch
            d = abstand(a, ph, sgn * 0.5, 0.10 - 0.04 * sgn, 0.30, 0.27)
            img[d < 1.0] = np.array(pit)
        img[abstand(a, ph, 0, -0.30, 0.10, 0.16) < 1.0] = np.array(pit)    # Nase
        zahn = (ph < -0.62) & (np.abs(a) < 0.95) & (dreieck(a / 0.30) < 0.22)
        img[zahn] = np.array(HK[1])
        img[(ph < -0.95) & (np.abs(a) < 1.1)] = np.array(HK[2])             # Unterkiefer im Schatten
        return img
    return maler


def maler_extras(ramp, saeume=True):
    def maler(U, V_):
        h, w = U.shape
        n = flecken(h, w, 5, 4)
        s = 0.55 + (n - 0.5) * 0.30 - 0.25 * (V_ > 0.8)
        return stufen(np.clip(s, 0, 0.999), ramp)
    return maler


# --- Entwurf a: Grabschleim (breite Kuppel, Rippen und Schaedel im Gel) ---------------------------------------------

PHIS_A = [0, 0.12, 0.26, 0.40, 0.54, 0.68, 0.82, 0.96, 1.10, 1.22, 1.32]


def form_a(a, ph, i):
    lump = 1 + 0.05 * math.sin(3 * a + 1) + 0.035 * math.sin(5 * a + 2)
    r = 0.60 * max(math.cos(ph), 0.02) ** 0.8 * lump * (0.88 if i == 0 else 1.0)
    return r, 0.62 * math.sin(ph) * (1 + 0.06 * math.sin(2 * a))


DELLEN_A = [(-0.36, 0.64, 0.22, 0.14, 0.26), (0.34, 0.60, 0.22, 0.14, 0.26),    # Augenhoehlen
            (0.0, 0.25, 0.52, 0.14, 0.22),                                        # Maul
            (0.0, 0.05, 0.45, 0.12, -0.10)]                                       # vorgeschobene Unterlippe


def merkmale_a(img, a, ph, n):
    # Knochenreste unter der Haut (dunkler als offene Knochen, Gel liegt davor)
    for p0, p1 in (((-0.9, 0.35), (-0.55, 0.80)), ((0.75, 0.30), (1.15, 0.72)), ((-0.20, 0.95), (0.35, 1.12))):
        img[segment_abstand(a, ph, p0, p1, 0.07) < 1.0] = np.array(HK[3])
    # Maul: Frown-Bogen, schiefer Zackenrand, ungleiche Zaehne aus Knochen
    p0a = 0.28 - 0.13 * (a / 0.55) ** 2 + 0.03 * a
    y = (ph - p0a) / 0.11
    maul = (np.abs(a) < 0.58 * (1 - 0.25 * np.abs(y))) & (np.abs(y) < 1.0)
    zahn = 0.55 * dreieck(a / 0.13) + 0.35 * dreieck(a / 0.31 + 0.2)
    img[maul] = np.array(HK[0])
    img[maul & (y > 0.15 - zahn)] = np.array(HK[7])
    img[maul & (y < -0.35 + 0.8 * dreieck(a / 0.17 + 0.5) * (a > -0.2))] = np.array(HK[6])
    return augen_schlitz(img, a, ph, [(-0.36, 0.64, -0.5), (0.34, 0.60, 0.4)], 0.25, 0.11, HK[0])


SPEC_A = dict(phis=PHIS_A, ramp=HK[1:5], glanz=HK[5], pit=HK[0], merkmale=merkmale_a, seed=3,
              glanzflecken=[(-0.75, 0.95, 0.30, 0.10), (-0.40, 1.12, 0.12, 0.05), (0.8, 0.55, 0.10, 0.05)])


def teile_a(maler):
    teile = []
    p = Part("body", (0, 0, 0), RECTS)
    p.loft(blob_ringe(20, PHIS_A, form_a, DELLEN_A), "body")
    teile.append(p)
    for i in range(3):                                                         # Rippen, kruemmen sich nach vorn
        x, z = -0.28 + 0.2 * i, -0.18 + 0.12 * i
        pfad = [(x, 0.40, z), (x - 0.02, 0.66, z + 0.02), (x + 0.04, 0.86, z + 0.12), (x + 0.12, 0.92, z + 0.30),
                (x + 0.18, 0.84, z + 0.44)]
        p = Part(f"extras_rippe{i}", (0, 0, 0), RECTS)
        p.loft(rohr(pfad, [0.030, 0.034, 0.030, 0.024, 0.016], 6), "knochen")
        teile.append(p)
    p = Part("extras_schaedel", (0, 0, 0), RECTS)                                # Schaedel halb im linken Gel
    a0 = -0.95
    p.loft(ellipsoid_ringe((0.47 * math.sin(a0), 0.23, 0.47 * math.cos(a0)), (0.15, 0.17, 0.19), a0 + 0.25), "schaedel")
    teile.append(p)
    return teile


# --- Entwurf b: Blutklumpen (schiefer Haufen, ein grosses Auge, Zunge, Krusten) ------------------------------------

PHIS_B = [0, 0.12, 0.26, 0.40, 0.54, 0.68, 0.82, 0.96, 1.10, 1.22, 1.32]


def form_b(a, ph, i):
    lump = 1 + 0.12 * math.cos(2 * (a - 0.6)) + 0.09 * math.cos(3 * a + 2) + 0.06 * math.cos(5 * a + 1)
    r = 0.55 * max(math.cos(ph), 0.02) ** 0.7 * lump * (0.88 if i == 0 else 1.0)
    return r, 0.55 * math.sin(ph) * (1 + 0.22 * math.cos(a + 2.4) + 0.10 * math.sin(2 * a))


DELLEN_B = [(0.10, 0.50, 0.21, 0.19, 0.22),                                       # Augenhoehle
            (-1.5, 0.6, 0.45, 0.35, -0.22), (2.0, 0.5, 0.45, 0.35, -0.20), (0.9, 0.9, 0.35, 0.3, -0.16),
            (-0.7, 0.25, 0.3, 0.2, -0.2), (3.0, 0.9, 0.3, 0.3, -0.16), (-2.6, 0.3, 0.3, 0.25, -0.18)]  # Klumpen


def merkmale_b(img, a, ph, n):
    h, w = n.shape
    n2 = flecken(h, w, 9, 9)
    img[n2 > 0.64] = np.array(BLUT[3])                                              # frischere Gerinnsel
    img[np.abs(n2 - 0.5) < 0.035] = np.array(BLUT[0])                               # dunkle Risse zwischen den Klumpen
    for a0, p0, rx, ry in ((0.10, 0.50, 0.21, 0.19),):
        d = abstand(a, ph, a0, p0, rx, ry)
        img[d < 1.0] = np.array(BLUT[0])
        ball = abstand(a, ph, a0, p0 - 0.02, rx * 0.74, ry * 0.74)
        img[ball < 1.0] = np.array(HK[7])
        img[(ball < 1.0) & (ph > p0 + ry * 0.35)] = np.array(HK[5])
        img[abstand(a, ph, a0, p0 - 0.06, rx * 0.27, ry * 0.55) < 1.0] = np.array(BLUT[0])   # Schlitzpupille
    # kleine Zaehne im Spalt unter dem Auge
    y = (ph - (0.22 - 0.05 * a)) / 0.06
    spalt = (np.abs(a - 0.1) < 0.45) & (np.abs(y) < 1.0 - 0.5 * np.abs(a - 0.1))
    img[spalt] = np.array(BLUT[0])
    img[spalt & (y > 0.1 - 0.9 * dreieck(a / 0.12))] = np.array(HK[6])
    return img


SPEC_B = dict(phis=PHIS_B, ramp=BLUT[1:4], glanz=BLUT[5], pit=BLUT[0], merkmale=merkmale_b, seed=5,
              glanzflecken=[(-0.9, 0.95, 0.26, 0.07), (0.7, 0.8, 0.09, 0.04), (2.3, 0.7, 0.10, 0.04), (-2.0, 0.45, 0.1, 0.05)])


def teile_b(maler):
    teile = []
    p = Part("body", (0, 0, 0), RECTS)
    p.loft(blob_ringe(20, PHIS_B, form_b, DELLEN_B), "body")
    teile.append(p)
    p = Part("extras_zunge", (0, 0, 0), RECTS)
    pfad = [(0, 0.09, 0.40), (0, 0.06, 0.55), (0.02, 0.045, 0.68), (0.05, 0.04, 0.78), (0.07, 0.04, 0.84)]
    p.loft(rohr(pfad, [0.11, 0.12, 0.11, 0.095, 0.07], 8, breite=1.5), "extras")
    teile.append(p)
    for i, (b, t) in enumerate((((-0.15, 0.52, -0.10), (-0.22, 0.80, -0.22)), ((0.12, 0.48, -0.22), (0.22, 0.72, -0.34)),
                                ((-0.32, 0.38, 0.12), (-0.45, 0.58, 0.14)))):
        p = Part(f"extras_kruste{i}", (0, 0, 0), RECTS)
        p.spike(b, t, 0.07, "extras", sides=5)
        teile.append(p)
    p = Part("extras_rippe", (0, 0, 0), RECTS)                                       # Rippe sticht schraeg heraus
    pfad = [(0.22, 0.30, 0.0), (0.30, 0.52, 0.05), (0.40, 0.72, 0.16), (0.46, 0.84, 0.30)]
    p.loft(rohr(pfad, [0.036, 0.034, 0.028, 0.018], 6), "knochen")
    teile.append(p)
    return teile


# --- Entwurf c: Wachskerze (hoher Tropfen, Schaedel vorn, Oberschenkelknochen als Docht) ---------------------------

PHIS_C = [0, 0.10, 0.22, 0.36, 0.50, 0.64, 0.78, 0.92, 1.06, 1.18, 1.28, 1.36]


def form_c(a, ph, i):
    lump = 1 + 0.05 * math.sin(4 * a + 1) + 0.07 * math.sin(2 * a + 0.5) + 0.04 * math.sin(7 * a)
    flare = {0: 0.88, 1: 1.18, 2: 1.06}.get(i, 1.0)
    return 0.50 * max(math.cos(ph), 0.02) ** 1.25 * lump * flare, 1.0 * math.sin(ph) * (1 + 0.04 * math.sin(a))


DELLEN_C = [(0.0, 0.52, 0.28, 0.22, 0.26), (0.0, 0.92, 0.32, 0.12, -0.16),         # Schaedeltasche, Gelwulst darueber
            (-1.0, 0.75, 0.14, 0.35, -0.20), (1.1, 0.65, 0.13, 0.38, -0.20), (2.3, 0.8, 0.15, 0.30, -0.18),
            (-2.3, 0.6, 0.15, 0.30, -0.18), (0.62, 0.30, 0.12, 0.26, -0.20), (-0.6, 0.35, 0.12, 0.28, -0.16),
            (1.8, 0.25, 0.14, 0.20, -0.2), (-1.7, 0.22, 0.14, 0.2, -0.2)]


def merkmale_c(img, a, ph, n):
    for a0, lo in ((-1.0, 0.15), (1.1, 0.12), (2.3, 0.2), (-2.3, 0.12), (0.62, 0.08), (-0.6, 0.1)):   # Tropfspuren
        spur = (np.abs(wrap(a - a0)) * np.cos(ph) < 0.07 + 0.03 * (ph < lo + 0.3)) & (ph > lo) & (ph < 1.0)
        img[spur] = np.array(STOFF[5])
    img[np.abs(flecken(*n.shape, 13, 10) - 0.5) < 0.03] = np.array(STOFF[1])         # Risse im Wachs
    return img


SPEC_C = dict(phis=PHIS_C, ramp=STOFF[1:5], glanz=STOFF[5], pit=STOFF[0], merkmale=merkmale_c, seed=7,
              glanzflecken=[(-0.9, 1.0, 0.22, 0.08), (0.8, 0.9, 0.10, 0.05), (2.4, 0.85, 0.12, 0.05)])


def teile_c(maler):
    teile = []
    p = Part("body", (0, 0, 0), RECTS)
    p.loft(blob_ringe(20, PHIS_C, form_c, DELLEN_C), "body")
    teile.append(p)
    p = Part("extras_schaedel", (0, 0, 0), RECTS)
    p.loft(ellipsoid_ringe((0, 0.50, 0.27), (0.17, 0.19, 0.20), 0.0), "schaedel")
    teile.append(p)
    p = Part("extras_docht", (0, 0, 0), RECTS)
    pfad = [(0, 0.80, -0.02), (0.01, 0.92, -0.02), (0.02, 1.04, -0.025), (0.025, 1.18, -0.03), (0.03, 1.30, -0.03),
            (0.035, 1.38, -0.03), (0.035, 1.44, -0.03)]
    p.loft(rohr(pfad, knochen_radien(7, 0.032, 0.05), 8), "knochen")
    teile.append(p)
    return teile


ENTWUERFE = {"a": (SPEC_A, teile_a, "Grabschleim"), "b": (SPEC_B, teile_b, "Blutklumpen"), "c": (SPEC_C, teile_c, "Wachskerze")}


# --- Ausgabe -------------------------------------------------------------------------------------------------------

def main():
    name = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else "a"
    spec, teile_fn, titel = ENTWUERFE[name]
    out = os.path.join(HIER, "modelle")
    os.makedirs(out, exist_ok=True)
    maler = {"body": maler_koerper(spec), "extras": maler_extras(spec["ramp"]), "knochen": maler_knochen(),
             "schaedel": maler_schaedel(spec["pit"])}
    tex = atlas(RECTS_PX, maler, SIZE)
    farben = len({tuple(c) for c in tex.reshape(-1, 3).astype(int)})
    print(f"TEXTUR {name} {SIZE}x{SIZE} Farben {farben}")
    for g, faktor in GROESSEN.items():
        bpy.ops.wm.read_factory_settings(use_empty=True)
        image = save_image(f"slime_{name}", tex, os.path.join(out, f"slime_{name}.png"))
        coll = bpy.data.collections.new("Slime")
        bpy.context.scene.collection.children.link(coll)
        mat = export_material(f"slime_{name}", image)
        objs = [p.build(coll, mat, smooth=True) for p in teile_fn(maler)]
        for o in objs:
            o.scale = (faktor,) * 3
        bake_scale(objs)
        tris = sum(len(o.data.polygons) for o in objs)
        print(f"DREIECKE {name} {g} {tris}")
        export_glb(objs, os.path.join(out, f"slime_{name}_{g}.glb"))


main()
