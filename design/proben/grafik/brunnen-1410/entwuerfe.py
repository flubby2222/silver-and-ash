"""Brunnen "Sirius' Relief" (Issue #1410), Schritt 1: drei grobe Entwuerfe als Formen in Steinstufen ohne Malerei.

A Vier Hunde    achteckiges Becken, Pfeiler mit Schale, vier Hundekoepfe als Ausguesse, sitzender Hund als Bekroenung
B Quellstein    achteckiges Becken, vierseitige Stele mit Stern, Wasserschleier an allen vier Seiten
C Dreischaler   die heutige Form in Achteck, geschlossener Schleier unter jeder Schale, Stern als Bekroenung

Aufruf (Wurzelverzeichnis, TEMP auf einen eigenen Ordner):
    blender --background -t 2 --python design/proben/grafik/brunnen-1410/entwuerfe.py -- <ausgabeordner>
"""

import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from brunnen_formen import (V, Part, figur_hund, kopf_ausguss, lathe, neue_szene, strahl, wasser_kegel)  # noqa: E402
from brunnen_bilder import ALT, alt_laden, blatt, mit_material, spielbild, freies_bild, text, zahl_dreiecke  # noqa: E402
import numpy as np  # noqa: E402
import psx  # noqa: E402

OUT = os.path.abspath(sys.argv[sys.argv.index("--") + 1]) if "--" in sys.argv else HERE
os.makedirs(OUT, exist_ok=True)

# Farbfelder: je Feld ein kleiner Verlauf in einer Palettenreihe (unten dunkel, oben hell)
FELDER = {"stein": ("Stein", (6, 7, 8, 9)), "hell": ("Stein", (10, 11, 11, 12)), "tief": ("Stein", (2, 3, 4, 5)),
          "wasser": ("Stoff", (4, 5, 5, 6)), "fall": ("Stoff", (5, 6, 7, 7))}


def farbtafel():
    img = np.zeros((4, 8 * len(FELDER), 3))
    rects = {}
    for i, (name, (reihe, stufen)) in enumerate(FELDER.items()):
        for y, s in enumerate(stufen):
            img[y, i * 8:i * 8 + 8] = psx_ramps()[reihe][s]
        w = img.shape[1]
        rects[name] = ((i * 8 + 1) / w, 0.5 / 4, (i * 8 + 7) / w, 3.5 / 4)
    return img, rects


def psx_ramps():
    from brunnen_formen import RAMPS
    return RAMPS


IMG, R = farbtafel()


def ein(name):
    """UV-Funktion fuer lathe: ganzes Feld je Seitenflaeche."""
    def uv(tag, ecken):
        u0, v0, u1, v1 = R[tag]
        ys = [p.y for p in ecken]
        lo, hi = min(ys), max(ys)
        return [(u0 + (u1 - u0) * (i % 2), v0 + (v1 - v0) * ((p.y - lo) / (hi - lo) if hi - lo > 0.02 else 0.6)) for i, p in enumerate(ecken)]
    return uv


UV = ein("")


def becken(p, r=0.97, rand=0.81):
    lathe(p, [(0, 0, None), (r, 0, "tief"), (r, 0.12, "stein"), (r - 0.10, 0.14, "hell"), (r - 0.10, 0.22, "stein"),
              (r - 0.19, 0.30, "hell"), (r - 0.21, rand - 0.21, "stein"), (r - 0.12, rand - 0.12, "tief"),
              (r - 0.12, rand - 0.02, "hell"), (r - 0.16, rand, "hell"), (r - 0.31, rand, "hell"),
              (r - 0.33, 0.40, "tief"), (0, 0.36, "tief")], UV)


def entwurf_a(nass):
    body, col = Part("body", (0, 0, 0), R), Part("column", (0, 0, 0), R)
    becken(body)
    lathe(col, [(0, 0.30, None), (0.27, 0.30, "tief"), (0.27, 0.46, "stein"), (0.17, 0.54, "hell"), (0.15, 1.02, "stein"),
                (0.36, 1.18, "stein"), (0.42, 1.27, "stein"), (0.42, 1.35, "hell"), (0.35, 1.36, "hell"), (0.32, 1.28, "tief"),
                (0.14, 1.28, "tief"), (0.14, 1.50, "stein"), (0.23, 1.56, "stein"), (0.23, 1.63, "hell"), (0, 1.63, "hell")], UV)
    for k in range(4):
        kopf_ausguss(col, 90 * k, 0.27, 1.21, "stein", "tief", 1.25)
    figur_hund(col, 1.63, 0.67, lambda glied: "hell")
    if not nass:
        return [body, col]
    wb, w1, f = Part("water_basin", (0, 0, 0), R), Part("water_bowl1", (0, 0, 0), R), Part("falls", (0, 0, 0), R)
    wasser_kegel(wb, 0.655, 0.75, 0.45, lambda ps: [((R["wasser"][0] + R["wasser"][2]) / 2, 0.6)] * len(ps))
    wasser_kegel(w1, 0.345, 1.325, 1.285, lambda ps: [((R["wasser"][0] + R["wasser"][2]) / 2, 0.6)] * len(ps))
    for k in range(4):
        strahl(f, 90 * k, 0.485, 1.155, 0.74, 0.13, R["fall"], weit=0.06, fuss=1.5)
    return [body, col, wb, w1, f]


def entwurf_b(nass):
    body, col = Part("body", (0, 0, 0), R), Part("column", (0, 0, 0), R)
    becken(body)
    q = 45.0
    lathe(col, [(0, 0.30, None), (0.36, 0.30, "tief"), (0.36, 0.50, "stein"), (0.30, 0.54, "hell"), (0.24, 1.60, "stein"),
                (0.31, 1.66, "tief"), (0.31, 1.76, "hell"), (0.22, 1.82, "hell"), (0.20, 1.98, "stein"), (0, 2.30, "hell")], UV, n=4, rot=q)
    if not nass:
        return [body, col]
    wb, f = Part("water_basin", (0, 0, 0), R), Part("falls", (0, 0, 0), R)
    wasser_kegel(wb, 0.655, 0.75, 0.45, lambda ps: [((R["wasser"][0] + R["wasser"][2]) / 2, 0.6)] * len(ps))
    for k in range(4):
        a = math.radians(90 * k)
        o, s = V(math.sin(a), 0, math.cos(a)), V(math.cos(a), 0, -math.sin(a))
        f.prism([o * 0.16 + s * x + V(0, y, 0) for x, y in ((-0.13, 1.56), (0.13, 1.56), (0.17, 0.70), (-0.17, 0.70))], o * 0.07, "fall")
    return [body, col, wb, f]


def entwurf_c(nass):
    body, col = Part("body", (0, 0, 0), R), Part("column", (0, 0, 0), R)
    becken(body)
    lathe(col, [(0, 0.30, None), (0.24, 0.30, "tief"), (0.24, 0.46, "stein"), (0.15, 0.52, "hell"), (0.13, 1.05, "stein"),
                (0.46, 1.22, "stein"), (0.48, 1.30, "hell"), (0.42, 1.31, "hell"), (0.38, 1.24, "tief"), (0.12, 1.24, "tief"),
                (0.10, 1.56, "stein"), (0.28, 1.68, "stein"), (0.30, 1.75, "hell"), (0.25, 1.76, "hell"), (0.22, 1.70, "tief"),
                (0.07, 1.70, "tief"), (0.06, 1.95, "stein"), (0, 1.97, "stein")], UV)
    for ax in (V(1, 0, 0), V(0, 0, 1), V(0, 1, 0)):       # Stern aus drei gestreckten Doppelpyramiden
        c = V(0, 2.08, 0)
        lang = 0.21
        quer = [V(0, 1, 0), V(0, 0, 1)] if ax.x else ([V(1, 0, 0), V(0, 1, 0)] if ax.z else [V(1, 0, 0), V(0, 0, 1)])
        ring = [c + quer[0] * 0.06 + quer[1] * 0.06, c - quer[0] * 0.06 + quer[1] * 0.06, c - quer[0] * 0.06 - quer[1] * 0.06, c + quer[0] * 0.06 - quer[1] * 0.06]
        col.convex([[ring[i], ring[(i + 1) % 4], c + ax * (lang * s)] for i in range(4) for s in (1, -1)], "hell")
    if not nass:
        return [body, col]
    wb, w1, w2, f = (Part(n, (0, 0, 0), R) for n in ("water_basin", "water_bowl1", "water_bowl2", "falls"))
    mitte = lambda ps: [((R["wasser"][0] + R["wasser"][2]) / 2, 0.6)] * len(ps)
    wasser_kegel(wb, 0.655, 0.75, 0.45, mitte)
    wasser_kegel(w1, 0.41, 1.305, 1.26, mitte)
    wasser_kegel(w2, 0.24, 1.755, 1.72, mitte)
    for r, y1, y0 in ((0.50, 1.29, 0.70), (0.315, 1.74, 1.29)):
        lathe(f, [(r + 0.02, y0, None), (r, y1, "fall"), (r - 0.03, y1, "fall"), (r - 0.01, y0, "fall"), (r + 0.02, y0, "fall")], UV)
    return [body, col, wb, w1, w2, f]


def main():
    sp4, sp10, hell = [], [], []
    for name, bau in (("alt", None), ("A", entwurf_a), ("B", entwurf_b), ("C", entwurf_c)):
        for nass in (True, False):
            coll = neue_szene()
            if bau is None:
                objs = alt_laden(ALT[nass])
            else:
                bild = psx.save_image("farben", IMG, os.path.join(psx.TMP + "_farben.png"))
                objs = [p.build(coll, psx.export_material("m", bild), smooth=False) for p in bau(nass)]
                mit_material(objs, bild)
                print("DREIECKE", name, "bereit" if nass else "verbraucht", zahl_dreiecke(objs))
            titel = {"alt": "bisher", "A": "A Vier Hunde", "B": "B Quellstein", "C": "C Dreischaler"}[name]
            zustand = "bereit" if nass else "verbraucht"
            if nass:
                hell.append(text(freies_bild(objs, 18, 420, 520), titel, 0, 0))
            sp4.append(text(spielbild(4)[60:460, 217:637], "%s, %s, 4 m" % (titel, zustand), 0, 0, 16))
            sp10.append(text(np.repeat(np.repeat(spielbild(10)[160:330, 322:532], 2, 0), 2, 1), "%s, 10 m (2x)" % zustand, 0, 0, 16))
    blatt([hell, sp4[0::2], sp4[1::2], sp10[0::2], sp10[1::2]], os.path.join(OUT, "entwuerfe.png"))


if not os.environ.get("NUR_IMPORT"):
    main()
