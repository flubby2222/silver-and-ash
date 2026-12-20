"""Texturfelder des Gruftwaechters K2 (Atlas 128 x 128, 16 Felder je 32 x 32, nur Palettenfarben, harte Stufen).

Die Maler f_* stammen aus tools/models/crypt_warden.py (Fassung K1, vom Menschen abgenommen); neu ist nur die Tiefe:
`vertiefen` schiebt Saeume (erste und letzte Zeilen) und die Rueckenseite (Naht) um eine Palettenstufe nach unten, damit jedes
Teil an Gelenken, Faltenenden und auf der Schattenseite dunkler laeuft. Keine feine Koernung, nur Stufen der Palette.
"""
import json
import os

import numpy as np

from psx import rects_from_pixels, vnoise

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", "..", ".."))

PAL = {r["name"]: np.array(r["farben"], float)
       for k in ("grund", "akzent")
       for r in json.load(open(os.path.join(ROOT, "assets", "palette", "hauptpalette.json"), encoding="utf-8"))[k]}
HK, SF, HO, EI, MG, BR = (PAL["Haut/Knochen"], PAL["Stoff"], PAL["Holz"], PAL["Eisen"], PAL["Messing/Gold"],
                          PAL["Blutrot"])
STEIN = PAL["Stein"]
DARKEST = STEIN[0]

# --- Textur: 128 x 128, 16 Felder je 32 x 32, nur Palettenfarben, harte Stufen (kein Dithering) ---------------------
# Die Farben sind die des Originals (helle Binden, gruene Flecken, blaue Kettenhaube, blaue Ketten, Messing); neu ist
# nur die Tiefe: Faltenschatten, dunkle Nahtkanten, helle Kanten, Abnutzung. Jede Zeile eines Feldes ist 1 Pixel.

NAMES_G = ("flesh", "pale", "shroud", "tabard", "hide", "dark", "leather", "wood", "chain", "brass", "lantern", "eye",
           "coif", "face", "band", "bone")
FIELDS = {n: ((i % 4) * 32, (i // 4) * 32) for i, n in enumerate(NAMES_G)}
UV = rects_from_pixels({k: (x, y, x + 32, y + 32) for k, (x, y) in FIELDS.items()}, 128)
XS, YS = np.meshgrid(np.arange(32), np.arange(32))


def nz(cy, cx, seed):
    return vnoise(32, 32, cy, cx, seed)


def pick(layers, base):
    out = np.zeros((32, 32, 3)) + base
    for mask, col in layers:
        out[mask] = col
    return out


def rim(mask):
    """Rand einer Flaeche: Pixel der Maske, die einen Nachbarn ausserhalb haben (Kanten werden dunkel oder hell gemalt)."""
    inner = mask & np.roll(mask, 1, 0) & np.roll(mask, -1, 0) & np.roll(mask, 1, 1) & np.roll(mask, -1, 1)
    return mask & ~inner


def ramp(d, period, cols):
    """Farbverlauf in harten Stufen ueber eine Periode (Falte einer Binde: hell, Mitte, Schatten, Naht)."""
    idx = np.minimum((d * len(cols)) // period, len(cols) - 1)
    out = np.zeros((32, 32, 3))
    for i, c in enumerate(cols):
        out[idx == i] = c
    return out


def wrap(base_cols, seed, period=16, slope=2, stain=0.86, deep=None):
    """Diagonal gewickelte Binde: je Wickel ein Verlauf, dunkle Naht, helle Kante, Flecken und Risse."""
    d = (XS + YS * slope) % period
    out = ramp(d, period, base_cols)
    n = nz(3, 3, seed)
    out[n > stain] = base_cols[-2]
    out[rim(n > stain) & (n > stain)] = base_cols[-1]
    if deep is not None:
        tear = (nz(2, 7, seed + 1) > 0.9) & (d % 4 == 0)
        out[tear] = deep
    return out


def f_flesh():
    n, m = nz(6, 4, 211), nz(8, 5, 212)
    out = pick([(n > 0.6, HK[3]), (rim(n > 0.6), HK[3]), (n < 0.25, HK[1]), (np.abs(m - 0.5) < 0.03, HK[1]),
                (YS % 11 == 5, HK[1]), (YS % 11 == 6, HK[3])], HK[2])
    out[rim(n > 0.6) & (YS % 2 == 0)] = HK[2]
    return out


def f_pale():
    out = wrap([HK[5], HK[5], HK[5], HK[5], HK[5], HK[4], HK[4], HK[3]], 221, period=14, slope=1, stain=0.84, deep=HK[3])
    out[(YS % 12 == 5) & (nz(2, 6, 222) > 0.45)] = HK[3]
    return out


def f_shroud():
    return wrap([HK[6], HK[5], HK[5], HK[5], HK[5], HK[5], HK[4], HK[3]], 231, period=18, slope=2, stain=0.85, deep=HK[3])


def f_band():
    """Lose Binde: heller Streifen mit dunkler Kante und Faserlinien."""
    out = pick([(XS % 6 == 2, HK[6]), (XS % 6 == 4, HK[4]), (nz(3, 3, 241) > 0.88, HK[3])], HK[5])
    out[(XS < 3) | (XS > 28)] = HK[4]
    out[(XS < 1) | (XS > 30)] = HK[3]
    return out


def f_hide():
    n1, n2, n3 = nz(6, 4, 251), nz(8, 5, 252), nz(4, 7, 253)
    out = pick([(n1 > 0.5, HK[2]), (rim(n1 > 0.5), HK[0]), (n2 > 0.72, HK[3]), (rim(n2 > 0.72), HK[2]),
                (n3 < 0.1, HK[0])], HK[1])
    out[(n1 > 0.5) & (YS % 9 == 0) & (n3 > 0.4)] = HK[3]
    return out


def f_tabard():
    stripe = (XS >= 13) & (XS <= 18)
    n = nz(4, 6, 261)
    out = pick([(n > 0.62, SF[4]), (n < 0.25, SF[2]), (XS % 8 == 2, SF[2]), (XS % 8 == 3, SF[4]),
                (stripe, MG[2]), (stripe & (YS % 6 < 2), MG[3]), (stripe & (XS == 13), MG[3]),
                (stripe & (XS == 18), SF[2])], SF[3])
    out[(YS < 4) & (nz(2, 9, 262) > 0.4)] = EI[1]                       # ausgefranster unterer Rand
    out[(YS < 2)] = EI[1]
    out[(YS > 29)] = SF[2]
    return out


def f_dark():
    n = nz(5, 5, 271)
    return pick([(n > 0.7, EI[1]), (n < 0.15, EI[3]), ((YS % 16) == 0, EI[1]), ((YS % 16) == 1, EI[3]),
                 (((XS % 8) == 2) & ((YS % 16) == 8), EI[4]), (nz(4, 4, 272) > 0.9, HO[2])], EI[2])


def f_leather():
    n = nz(4, 4, 281)
    return pick([(n > 0.6, HO[2]), (rim(n > 0.6), HO[3]), (n < 0.25, HO[1]), ((YS % 16) == 3, HO[1]),
                 (((YS % 16) == 2) & (XS % 4 < 2), HO[3])], HO[2])


def f_wood():
    return pick([((XS % 6) == 0, HO[1]), ((XS % 6) == 1, HO[3]), (nz(2, 6, 291) > 0.78, HO[3]),
                 (nz(8, 3, 292) > 0.93, HO[1])], HO[2])


def f_chain():
    """Kettenglieder als ovale Ringe: heller Rand, dunkle Mitte, versetzt (Glieder laufen entlang v)."""
    out = np.zeros((32, 32, 3)) + EI[2]
    for row in range(8):
        y0 = row * 4
        xo = 0 if row % 2 == 0 else 4
        for cx in range(xo, 32, 8):
            for (dx, dy, c) in ((1, 0, EI[5]), (2, 0, EI[5]), (0, 1, EI[4]), (3, 1, EI[3]), (1, 3, EI[3]), (2, 3, EI[1])):
                out[y0 + dy, (cx + dx) % 32] = c
            out[y0 + 1:y0 + 3, (cx + 1) % 32] = EI[1]
            out[y0 + 1:y0 + 3, (cx + 2) % 32] = EI[1]
    out[(YS % 8 == 7)] = EI[1]
    return out


def f_brass():
    n = nz(3, 3, 301)
    return pick([(n > 0.6, MG[4]), (n < 0.3, MG[2]), ((XS > 11) & (XS < 17), MG[5]), (YS % 16 == 0, MG[2]),
                 (YS % 16 == 1, MG[5]), (rim(np.ones((32, 32), bool)), MG[2])], MG[3])


def f_lantern():
    glow = (YS > 4) & (YS < 28) & (XS > 3) & (XS < 29)
    return pick([(glow, MG[5]), (glow & (nz(3, 3, 321) > 0.5), MG[4]), (glow & (YS % 8 < 1), EI[2]),
                 (glow & (XS % 8 == 0), EI[2]), (glow & (XS % 8 == 1), MG[3])], EI[2])


def f_coif():
    out = pick([(((XS + YS) % 4) < 2, EI[3]), (((XS - YS) % 4) == 0, EI[1]), (nz(3, 3, 341) > 0.8, EI[4]),
                ((YS % 16) == 0, EI[1])], EI[2])
    out[(((XS + YS) % 4) == 0) & (nz(5, 5, 342) > 0.6)] = EI[4]
    return out



def f_bone():
    return pick([(nz(3, 3, 331) > 0.6, HK[7]), (nz(5, 5, 332) > 0.88, HK[4]), (YS % 9 == 4, HK[5])], HK[6])



EYE_COLS = {"rest": (STEIN[2], STEIN[3], STEIN[4]), "announce": (BR[3], BR[5], BR[6])}


def eye_field(stance):
    """Auge als Scheibe: Rand, Mitte, Kern in harten Stufen (3 Farben), Zeile 0 = unten."""
    rim_c, mid_c, core_c = EYE_COLS[stance]
    d = np.sqrt(((XS - 15.5) / 16.0) ** 2 + ((YS - 15.5) / 16.0) ** 2)
    out = np.zeros((32, 32, 3)) + rim_c
    out[d < 0.66] = mid_c
    out[d < 0.30] = core_c
    return out




RAMPS = [HK, SF, HO, EI, MG, BR]


def _stufe(img, k):
    """Jedes Pixel um k Stufen seiner Palettenreihe verschieben (negativ = dunkler); Farben ausserhalb bleiben."""
    out = img.copy()
    flat = img.reshape(-1, 3)
    res = out.reshape(-1, 3)
    for ramp in RAMPS:
        for i, c in enumerate(ramp):
            sel = (flat == c).all(axis=1)
            if sel.any():
                res[sel] = ramp[int(np.clip(i + k, 0, len(ramp) - 1))]
    return res.reshape(img.shape)


def vertiefen(img, saum=2, seite=2, kante_hell=False, falten=False):
    """Tiefe aus Stufen: Saum oben und unten, Rueckenseite (Naht, u am Rand) eine Stufe dunkler; eine Zeile unter dem
    unteren Saum eine Stufe heller (Lichtkante). Zeile 0 = unten."""
    dark = _stufe(img, -1)
    out = img.copy()
    out[:saum] = dark[:saum]
    out[-saum:] = dark[-saum:]
    out[:, :seite] = dark[:, :seite]
    out[:, -seite:] = dark[:, -seite:]
    if falten:   # Faltenschatten: schraege, versetzte Zeilen eine Stufe dunkler
        ys, xs = np.mgrid[0:img.shape[0], 0:img.shape[1]]
        m = ((ys + (xs // 6) * 3) % 13 == 0) | ((ys + (xs // 6) * 3) % 13 == 1) & (xs % 6 < 3)
        out[m] = dark[m]
    if kante_hell:
        lit = _stufe(img, +1)
        out[saum:saum + 1, seite:-seite] = lit[saum:saum + 1, seite:-seite]
    return out


def make_atlas(stance="rest", tiefe=True):
    a = np.zeros((128, 128, 3)) + EI[0]
    fns = {"flesh": f_flesh, "pale": f_pale, "shroud": f_shroud, "tabard": f_tabard, "hide": f_hide, "dark": f_dark,
           "leather": f_leather, "wood": f_wood, "chain": f_chain, "brass": f_brass, "lantern": f_lantern,
           "coif": f_coif, "band": f_band}
    no_depth = {"lantern", "chain"}
    for name, fn in fns.items():
        x0, y0 = FIELDS[name]
        f = fn()
        a[y0:y0 + 32, x0:x0 + 32] = vertiefen(f, falten=name in ('pale', 'shroud', 'hide', 'tabard')) if tiefe and name not in no_depth else f
    x0, y0 = FIELDS["face"]
    a[y0:y0 + 32, x0:x0 + 32] = DARKEST
    x0, y0 = FIELDS["eye"]
    a[y0:y0 + 32, x0:x0 + 32] = eye_field(stance)
    return a
