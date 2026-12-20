"""Texturen des Gruftwaechters, Runde 3 (Issue #1325): zwei Varianten auf derselben Form.

A = kraeftige Hell-Dunkel-Gliederung: gesteppte Polster, Platten mit Kanten und Nieten, Riemen mit Naht und Beschlaegen.
B = verwittert: gewickelte, fleckige Binden mit Rissen, Rost auf Eisen, Gruenspan auf Messing, Moos auf dem Umhang,
    Stoffmuster (Koeper), rissiges Leder.
Alles harte Stufen aus der Hauptpalette, keine Koernung unter 2 x 2 Texel, Licht von oben (Zeile 0 = unten).
Feldgroessen und Namen wie in warden_texturen.py (Atlas 128 x 128, 16 Felder je 32 x 32).
"""
import numpy as np

import warden_texturen as T
from warden_texturen import (HK, SF, HO, EI, MG, STEIN, DARKEST, FIELDS, XS, YS, nz, pick, rim, eye_field, RAMPS)


def lv(level, cols):
    out = np.zeros((32, 32, 3)) + cols[0]
    for i, c in enumerate(cols):
        out[level == i] = c
    return out


def puff(w, h, cols, ox=0, oy=0):
    """Polsterzellen w x h: Naht dunkel, nach innen heller, obere Haelfte eine Stufe heller (Licht von oben)."""
    cx, cy = (XS + ox) % w, (YS + oy) % h
    s = np.minimum(np.minimum(cx, w - 1 - cx), np.minimum(cy, h - 1 - cy))
    s = np.minimum(s, 2) + (cy >= h // 2) * (s > 0)
    return lv(np.minimum(s, len(cols) - 1), cols), cx, cy


def dashes(mask, on=2):
    return mask & (((XS // on) + (YS // on)) % 2 == 0)


def blobs(cy, cx, seed, thr):
    return nz(cy, cx, seed) > thr


# --- Felder -------------------------------------------------------------------------------------------------------

def f_pale(v):
    if v == "A":
        out, cx, cy = puff(8, 8, [HK[2], HK[4], HK[5], HK[6]])
        out[(cy == 0) | (cy == 1) & (cx % 2 == 0)] = HK[1]
        out[cx == 0] = HK[2]
        out[(cy == 6) & (cx > 1) & (cx < 6) & (cx % 2 == 0)] = HK[6]
        return out
    # B: schraeg gewickelte Binde, Wickelkante hell, Fleck- und Risszonen
    d = (XS + YS * 1) % 10
    out = lv(np.where(d < 2, 0, np.where(d < 3, 1, np.where(d < 7, 3, 2))), [HK[2], HK[4], HK[5], HK[6]])
    n = nz(3, 3, 421)
    out[n > 0.62] = HK[4]
    out[rim(n > 0.62)] = HK[3]
    n2 = nz(2, 6, 422)
    tear = (n2 > 0.76) & (YS % 12 < 4)
    out[tear] = HK[1]
    out[rim(tear)] = HK[2]
    drip = (nz(1, 8, 423) > 0.72) & (YS < 20)           # Brauchspuren laufen nach unten
    out[drip] = HK[4]
    return out


def f_shroud(v):
    if v == "A":
        d = (XS + YS * 2) % 12
        out = lv(np.where(d < 1, 0, np.where(d < 3, 1, np.where(d < 8, 3, 2))), [HK[2], HK[3], HK[4], HK[5]])
        out[dashes(d == 0)] = HK[1]
        out[(d == 11)] = HK[6]
        return out
    # B: Koepergewebe (Zickzack) mit Flecken
    z = ((XS // 2) + np.abs(((YS // 2) % 6) - 3)) % 4
    out = lv(z, [HK[2], HK[3], HK[4], HK[3]])
    out[(YS % 12) == 0] = HK[1]
    n = nz(3, 3, 431)
    out[n > 0.66] = HK[5]
    out[rim(n > 0.66)] = HK[4]
    out[(nz(2, 7, 432) > 0.8) & (YS % 12 < 3)] = HK[1]
    return out


def f_hide(v):
    c = XS % 8
    base = lv(np.where(c == 0, 0, np.where(c < 3, 1, np.where(c < 6, 2, 3))), [HK[0], HK[1], HK[2], HK[3]])
    base[(c == 6)] = HK[4]
    base[(c == 5) & (YS % 6 < 3)] = HK[4]
    if v == "A":
        base[dashes(c == 0, 2)] = HK[0]
        return base
    n = nz(4, 4, 441)
    base[n > 0.6] = HK[4]                                # Moos
    base[rim(n > 0.6)] = HK[3]
    base[(nz(3, 7, 442) > 0.85) & (YS % 10 < 3)] = HK[0]
    return base


def f_flesh(v):
    out = lv(np.where(YS % 10 < 1, 0, np.where(YS % 10 < 6, 2, 3)), [HK[1], HK[2], HK[3], HK[3]]) if False else \
        pick([((YS % 10) < 2, HK[1]), ((YS % 10) > 6, HK[4])], HK[3])
    n = nz(5, 4, 451)
    out[n > 0.66] = HK[2]
    out[(np.abs(nz(8, 5, 452) - 0.5) < 0.04)] = HK[1]    # Adern
    if v == "B":
        out[(nz(3, 3, 453) > 0.75)] = HO[1]               # Schorf
        out[(nz(4, 4, 454) > 0.8)] = HK[4]
    return out


def f_tabard(v):
    stripe = (XS >= 12) & (XS <= 19)
    w = XS % 4
    out = pick([(w == 0, SF[2]), (w == 2, SF[4]), (YS % 8 == 0, SF[2])], SF[3])
    out[stripe] = MG[3]
    out[stripe & (XS % 4 < 2)] = MG[4]
    out[stripe & (XS == 12)] = MG[2]
    out[stripe & (XS == 19)] = MG[2]
    out[stripe & (YS % 10 < 2)] = MG[2]
    out[(XS == 10) | (XS == 21)] = SF[4]
    out[dashes((XS == 9) | (XS == 22))] = MG[2]
    out[(YS < 5)] = SF[2]
    out[(YS < 2)] = SF[0] if v == "B" else SF[2]
    if v == "B":
        out[(nz(4, 5, 461) > 0.7)] = SF[2]
        out[(nz(3, 3, 462) > 0.82)] = HO[1]
        hole = (nz(3, 3, 463) > 0.88) & (YS < 14)
        out[hole] = SF[0]
        out[(YS < 4) & (nz(2, 9, 464) > 0.45)] = SF[0]
    return out


def f_dark(v):
    cx, cy = XS % 16, YS % 16
    out = np.zeros((32, 32, 3)) + EI[3]
    out[cy >= 8] = EI[4]
    out[cy == 15] = EI[6]
    out[cx == 0] = EI[5]
    out[(cx == 15) | (cy == 0)] = EI[1]
    out[(cx == 14) | (cy == 1)] = EI[2]
    for (rx, ry) in ((3, 3), (11, 3), (3, 11), (11, 11)):
        m = (cx >= rx) & (cx < rx + 2) & (cy >= ry) & (cy < ry + 2)
        out[m] = EI[5]
        out[m & (cx == rx + 1) & (cy == ry)] = EI[2]
        out[(cx >= rx) & (cx < rx + 2) & (cy == ry - 1)] = EI[1]
    if v == "B":
        n = nz(4, 4, 471)
        rust = n > 0.6
        out[rust] = HO[2]
        out[rim(rust)] = HO[3]
        out[(nz(5, 5, 472) > 0.86)] = HO[1]
        drip = np.zeros((32, 32), bool)
        for rx in (3, 11):
            for ry in (3, 11):
                for rr in (0, 16):
                    drip |= (cx >= rx) & (cx < rx + 2) & (cy < ry) & (cy > ry - 6 - (rx % 5)) & (nz(1, 1, rx * 7 + ry) > 0.35)
        out[drip] = HO[2]
        out[(nz(6, 6, 473) > 0.9)] = EI[1]
    return out


def f_leather(v):
    out = np.zeros((32, 32, 3)) + HO[2]
    out[(XS < 3) | (XS > 28)] = HO[1]
    out[(XS >= 10) & (XS <= 13)] = HO[3]
    out[dashes((XS == 4) | (XS == 27), 2)] = HO[3]
    if v == "A":
        stud = ((XS >= 14) & (XS < 17)) & ((YS % 16) >= 6) & ((YS % 16) < 9)
        out[stud] = MG[5]
        out[stud & (YS % 16 == 6)] = MG[3]
        out[(YS % 16) == 5] = np.where(((XS >= 14) & (XS < 17))[..., None], HO[1], out[(YS % 16) == 5][0]) if False else out[(YS % 16) == 5]
        return out
    cr = (nz(2, 6, 481) > 0.78) & (YS % 4 < 2)
    out[cr] = HO[1]
    out[(nz(4, 4, 482) > 0.72)] = HO[3]
    out[(nz(4, 4, 483) > 0.84)] = HO[0]
    stud = ((XS >= 14) & (XS < 17)) & ((YS % 16) >= 6) & ((YS % 16) < 9)
    out[stud] = HO[3]
    out[stud & (YS % 16 == 6)] = HO[1]
    return out


def f_wood(v):
    c = XS % 8
    out = lv(np.where(c == 0, 0, np.where(c < 4, 1, np.where(c < 6, 2, 1))), [HO[1], HO[2], HO[3]])
    n = nz(3, 5, 491)
    knot = n > 0.8
    out[knot] = HO[1]
    out[rim(knot)] = HO[3]
    out[(c == 7)] = HO[3] if v == "A" else HO[1]
    if v == "B":
        out[(nz(8, 2, 492) > 0.8)] = HO[0]
        out[(nz(5, 5, 493) > 0.86)] = HK[2]            # Moos
    return out


def f_chain(v):
    out = np.zeros((32, 32, 3)) + EI[1]
    for row in range(8):
        y0 = row * 4
        xo = 0 if row % 2 == 0 else 4
        for cx in range(xo, 32, 8):
            rusty = v == "B" and ((row * 5 + cx) % 3 == 0)
            lit, mid, dk = (HO[3], HO[2], HO[1]) if rusty else (EI[6], EI[4], EI[2])
            for (dx, dy, c) in ((1, 0, lit), (2, 0, lit), (0, 1, mid), (3, 1, dk), (1, 3, dk), (2, 3, EI[1]), (0, 2, mid)):
                out[y0 + dy, (cx + dx) % 32] = c
            out[y0 + 1:y0 + 3, (cx + 1) % 32] = EI[0] if False else EI[1]
            out[y0 + 1:y0 + 3, (cx + 2) % 32] = EI[1]
    return out


def f_brass(v):
    cx, cy = XS % 16, YS % 16
    out = np.zeros((32, 32, 3)) + MG[4]
    out[cy >= 8] = MG[5]
    out[(cx == 0) | (cy == 15)] = MG[5] if v == "A" else MG[4]
    out[(cx == 15) | (cy == 0)] = MG[2]
    out[(cx == 14) | (cy == 1)] = MG[3]
    for (rx, ry) in ((3, 3), (11, 3), (3, 11), (11, 11)):
        m = (cx >= rx) & (cx < rx + 2) & (cy >= ry) & (cy < ry + 2)
        out[m] = MG[5]
        out[(cx >= rx) & (cx < rx + 2) & (cy == ry - 1)] = MG[2]
    if v == "B":
        g = nz(4, 4, 501) > 0.55
        out[g] = HK[3]
        out[rim(g)] = HK[2]
        out[(g & (YS % 6 < 2))] = HK[4]
        out[(nz(5, 5, 502) > 0.85)] = MG[1]
    return out


def f_lantern(v):
    glow = (YS > 3) & (YS < 29) & (XS > 2) & (XS < 30)
    cx = XS % 8
    pane = glow & (cx > 1)
    out = np.zeros((32, 32, 3)) + EI[1]
    out[pane] = MG[4]
    out[pane & (np.abs(YS - 16) < 9) & (cx > 2) & (cx < 7)] = MG[5]
    out[pane & (np.abs(YS - 16) < 4) & (cx > 3) & (cx < 6)] = MG[6]
    out[pane & ((YS < 8) | (YS > 25))] = MG[3]
    out[(XS % 8 == 1) & glow] = EI[3]
    if v == "B":
        out[pane & (YS > 22)] = MG[2]                   # Russ am Dach
        out[pane & (YS > 24)] = MG[1]
        out[pane & (cx > 2) & (cx < 6) & (YS > 8) & (YS < 12) & (XS > 8) & (XS < 16)] = MG[2]   # blinde Scheibe
    return out


def f_coif(v):
    d = ((XS + YS) % 4)
    out = lv(d, [EI[1], EI[3], EI[5], EI[4]])
    out[((XS - YS) % 4) == 0] = EI[2]
    out[(YS % 16) >= 14] = EI[5]
    out[(YS % 16) == 0] = EI[1]
    if v == "B":
        r = nz(4, 4, 511) > 0.68
        out[r] = HO[2]
        out[rim(r)] = HO[1]
        out[(nz(6, 6, 512) > 0.9)] = HO[3]
    return out


def f_band(v):
    out = pick([(XS % 8 < 2, HK[4]), (XS % 8 == 5, HK[3])], HK[5])
    out[(XS < 3) | (XS > 28)] = HK[3]
    out[(XS < 1) | (XS > 30)] = HK[1]
    if v == "B":
        out[(nz(3, 3, 521) > 0.7)] = HK[3]
    return out


# --- Gesicht (32 breit; unten 18 Zeilen werden auf 3 x 2 Viereck des Kopfes gelegt) -----------------------------------

def f_face(v):
    out = np.zeros((32, 32, 3)) + DARKEST
    cx = np.abs(XS - 15.5)
    # Stirnwulst und Wangen aus Knochen, nur in Schattenstufen (die Kapuze sitzt davor)
    out[(YS >= 11) & (YS <= 12) & (cx < 10)] = HK[2]
    out[(YS == 13) & (cx < 8)] = HK[3]
    out[(YS >= 14) & (YS <= 15) & (cx < 6)] = HK[2]
    # Augenhoehlen (die linke Hoehle (x kleiner) traegt das Auge auf der eigenen Platte)
    for ex in (9.5, 22.0):
        d = np.sqrt(((XS - ex) / 4.2) ** 2 + ((YS - 7.0) / 3.6) ** 2)
        out[(d < 1.35) & (d >= 1.0)] = HK[1]
        out[d < 1.0] = DARKEST
    # Nasenbein und Nasenloch
    out[(YS >= 7) & (YS <= 10) & (cx < 1.6)] = HK[2]
    out[(YS >= 4) & (YS <= 6) & (cx < 1.6)] = HK[1]
    # Wangenknochen
    out[(YS >= 3) & (YS <= 4) & (cx > 4) & (cx < 11)] = HK[3]
    if v == "A":
        # nackter Schaedel: Zahnreihe
        teeth = (YS <= 2) & (cx < 8)
        out[teeth] = HK[4]
        out[teeth & (XS % 3 == 0)] = DARKEST
        out[(YS == 3) & (cx < 6)] = HK[1]
        out[(YS >= 3) & (YS <= 4) & (cx >= 11) & (cx < 12.5)] = HK[2]
    else:
        # Mundtuch: zerrissene Binde ueber der unteren Haelfte, Fetzen haengen
        cloth = (YS <= 4 + ((XS // 3) % 3)) & (cx < 11)
        out[cloth] = HK[4]
        out[cloth & (YS % 3 == 0)] = HK[3]
        out[cloth & (XS % 5 == 1)] = HK[2]
        out[(YS <= 0) & (cx < 6) & (XS % 4 < 2)] = HK[1]
    return out


FN = {"pale": f_pale, "shroud": f_shroud, "tabard": f_tabard, "hide": f_hide, "dark": f_dark, "leather": f_leather,
      "wood": f_wood, "chain": f_chain, "brass": f_brass, "lantern": f_lantern, "coif": f_coif, "band": f_band,
      "flesh": f_flesh}
NO_DEPTH = {"lantern", "chain", "face", "eye", "bone"}


def dunkler(img, k):
    return T._stufe(img, -k)


def tiefe(img, v):
    """Hem und Naht: untere Zeilen zwei bis eine Stufe dunkler (Schmutz), erste Spalten Naht eine Stufe dunkler."""
    d1, d2 = dunkler(img, 1), dunkler(img, 2)
    out = img.copy()
    out[:2] = d2[:2]
    out[2:5] = d1[2:5]
    out[-1:] = d1[-1:]
    out[:, :1] = d1[:, :1]
    out[:, -1:] = d1[:, -1:]
    if v == "B":
        out[5:8] = np.where((nz(2, 6, 531)[5:8] > 0.5)[..., None], d1[5:8], img[5:8])   # Schmutzsaum unregelmaessig
    return out


def reduce_colors(a, maxc=32):
    """Notbremse: seltenste Farben auf die naechste haeufigere abbilden, bis maxc erreicht."""
    flat = a.reshape(-1, 3)
    while True:
        cols, cnt = np.unique(flat, axis=0, return_counts=True)
        if len(cols) <= maxc:
            return a, len(cols)
        i = int(np.argmin(cnt))
        c = cols[i]
        rest = np.delete(cols, i, axis=0)
        near = rest[np.argmin(((rest - c) ** 2).sum(1))]
        flat[(flat == c).all(axis=1)] = near
        a = flat.reshape(a.shape)


def make_atlas(variant="A", stance="rest"):
    a = np.zeros((128, 128, 3)) + EI[0]
    for name, fn in FN.items():
        x0, y0 = FIELDS[name]
        f = fn(variant)
        a[y0:y0 + 32, x0:x0 + 32] = f if name in NO_DEPTH else tiefe(f, variant)
    x0, y0 = FIELDS["face"]
    a[y0:y0 + 32, x0:x0 + 32] = f_face(variant)
    x0, y0 = FIELDS["eye"]
    a[y0:y0 + 32, x0:x0 + 32] = eye_field(stance)
    a, n = reduce_colors(a)
    return a, n
