"""Texturen des Gruftwaechters, Runde 4 (#1325): wenige grosse Flaechen, Hell-Dunkel in drei Stufen, Muster folgen der Form.
Jedes Feld (32 x 32) ist ein Streifen fuer EIN Band der Form (v 0 = unteres Ende, v 1 = oberes): unten dunkel (Schatten
unter dem Wulst), oben helle Kante. Rueckennaht (u am Rand) dunkel. Das Gesichtsfeld deckt die ganze Kapuzenoeffnung.
"""
import numpy as np
import warden_texturen as T
import warden_texturen3 as T3
from warden_texturen import HK, SF, HO, EI, MG, STEIN, DARKEST, FIELDS, XS, YS, nz, rim, eye_field


def rows(spec):
    """spec: Liste (bis_zeile_ausschliesslich, Farbe); Zeile 0 = unten."""
    out = np.zeros((32, 32, 3))
    lo = 0
    for hi, c in spec:
        out[lo:hi] = c
        lo = hi
    return out


def seam(img, col, w=2):
    img[:, :w] = col
    img[:, -w:] = col
    return img


def f_pale(v):      # helle Binde: Schattenkante unten, Mitte hell, Lichtkante oben, schraege Wickelnaht
    o = rows([(5, HK[3]), (8, HK[4]), (24, HK[5]), (29, HK[6]), (32, HK[7])])
    o[(((XS + YS // 2) % 14) < 2) & (YS > 7) & (YS < 24)] = HK[4]
    return seam(o, HK[2], 3)


def f_shroud(v):    # mittlere Binde
    o = rows([(5, HK[2]), (9, HK[3]), (26, HK[4]), (32, HK[5])])
    o[(((XS + YS // 2) % 14) < 2) & (YS > 8) & (YS < 26)] = HK[3]
    return seam(o, HK[1], 3)


def f_hide(v):      # dunkler Stoff mit Falten
    o = rows([(6, HK[1]), (12, HK[2]), (28, HK[3]), (32, HK[4])])
    o[((XS % 10) < 2) & (YS > 5) & (YS < 29)] = HK[2]
    o[((XS % 10) == 2) & (YS > 12) & (YS < 29)] = HK[4]
    return seam(o, HK[1], 3)


def f_dark(v):      # Eisen: dunkle Kante unten, helle Kante oben, Nieten
    o = rows([(4, EI[1]), (14, EI[3]), (27, EI[4]), (29, EI[5]), (32, EI[6])])
    o[(YS >= 14) & (YS <= 15) & ((XS % 8) >= 3) & ((XS % 8) <= 4)] = EI[6]
    o[(YS >= 12) & (YS <= 13) & ((XS % 8) >= 3) & ((XS % 8) <= 4)] = EI[1]
    o[(XS % 16) < 2] = EI[2]
    return seam(o, EI[1], 2)


def f_flesh(v):
    return seam(rows([(6, HK[1]), (20, HK[2]), (32, HK[3])]), HK[1], 2)


def f_face(v):
    cx, cy = XS - 15.5, YS - 15.5
    out = T3.f_coif("A")                                   # Kettenhaube als Rahmen
    oval = (cx / 15.4) ** 2 + (cy / 15.4) ** 2 < 1.0
    ring = oval & ~((cx / 13.4) ** 2 + (cy / 13.4) ** 2 < 1.0)
    out[ring] = EI[1]
    out[oval & ~ring] = DARKEST
    sk = ((cx / 10.5) ** 2 + ((YS - 17.0) / 12.5) ** 2) < 1.0
    out[sk] = HK[6]
    out[sk & (YS < 9)] = HK[5]
    out[sk & (YS > 26)] = HK[7]
    out[sk & (np.abs(cx) > 8.5)] = HK[5]
    for ex in (-5.2, 5.2):                                  # Augenhoehlen
        eye = (((XS - 15.5 - ex) / 3.9) ** 2 + ((YS - 19.0) / 4.6) ** 2) < 1.0
        out[eye] = DARKEST
    nose = (YS >= 10) & (YS <= 14) & (np.abs(cx) < (14 - YS) * 0.4 + 1.0)
    out[nose & sk] = DARKEST
    mouth = (YS >= 2) & (YS <= 8) & (np.abs(cx) < 8.0)
    out[mouth & oval] = DARKEST
    out[mouth & (YS >= 4) & (YS <= 7) & ((XS % 5) < 3)] = HK[7]
    return out


FN = {"pale": f_pale, "shroud": f_shroud, "hide": f_hide, "dark": f_dark, "flesh": f_flesh}
KEEP = ("tabard", "leather", "wood", "chain", "brass", "lantern", "coif", "band")


def make_atlas(variant="R4", stance="rest"):
    a = np.zeros((128, 128, 3)) + EI[0]
    for name in KEEP:
        x0, y0 = FIELDS[name]
        f = getattr(T3, "f_" + name)("A")
        a[y0:y0 + 32, x0:x0 + 32] = f if name in T3.NO_DEPTH else T3.tiefe(f, "A")
    for name, fn in FN.items():
        x0, y0 = FIELDS[name]
        a[y0:y0 + 32, x0:x0 + 32] = fn(variant)
    x0, y0 = FIELDS["face"]
    a[y0:y0 + 32, x0:x0 + 32] = f_face(variant)
    x0, y0 = FIELDS["eye"]
    a[y0:y0 + 32, x0:x0 + 32] = eye_field(stance)
    return T3.reduce_colors(a)
