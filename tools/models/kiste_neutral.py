"""Kiste in neutraler Farbe (Probestueck #1307): eine Kiste fuer alle Stufen, drei Varianten, zwei Zustaende.

Die Stufenfarben der Beute sind Gruen, Blau, Lila, Orange, Rot. Die Kiste nutzt deshalb nur die Reihen Stein und Werkstein der
Hauptpalette (grauer Stein mit leichtem Mauve-Ton, kein Gruen/Blau/Lila/Orange/Rot) und kommt in drei Formen:
  a  Aschentruhe        gebleichtes Holz, gewoelbter Deckel, dunkle Eisenbaender
  b  Reliquienschrein   heller Stein, Satteldach, Pilaster, dunkler Fries
  c  Eisenkassette      dunkler Koerper mit hellem Rahmen und Kreuzstreben, flacher Deckel auf Fuessen
Teile (je Variante und Zustand ein glb): base (Kasten), lid (Deckel, Drehpunkt an der Hinterkante, parent base),
lock (Schloss, parent base). Zustaende: verschlossen (grosser Schlosskasten mit Riegel ueber der Fuge) und unverschlossen
(nur eine flache Schlossplatte mit Schluesselloch).

Aufruf (aus dem Repository-Wurzelordner):
    "D:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python tools/models/kiste_neutral.py -- <Ausgabeordner> [a|b|c|alle] [--ohne-schattierung]
Als Modul: build_variant(name, zustand, collection) liefert (Teile, Atlas); atlas_malen(name).
Nichts heruntergeladen; alles aus diesem Skript und tools/models/psx.py.
"""

import os as _os, sys as _sys; _sys.path.append(_os.path.join(_os.path.dirname(_os.path.abspath(__file__)), ".."))
import arbeitsordner  # noqa: E402,F401  temporary files go to tmp/t of this worktree (#1563)
import math
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy  # noqa: E402
from mathutils import Matrix  # noqa: E402
from psx import V, G, Part, rects_from_pixels, vnoise, blob, save_image, export_material, export_glb, report_parts, raise_fwd  # noqa: E402

TEX = 128
SCHATTIERUNG = True          # Regel 33; --ohne-schattierung schaltet sie fuer das Vergleichsbild ab

# Paletten-Ramp (dunkel -> hell): Stein 0..14, Werkstein 15..18 (assets/palette/hauptpalette.json)
STEIN = [(16, 11, 20), (38, 34, 40), (45, 40, 47), (52, 46, 54), (61, 52, 56), (71, 61, 66), (79, 67, 73), (86, 74, 80),
         (95, 81, 88), (105, 91, 97), (113, 97, 104), (123, 105, 113), (132, 113, 121), (140, 120, 129), (151, 127, 137)]
WERK = [(171, 159, 164), (183, 171, 176), (195, 182, 188), (209, 193, 200)]
RAMP = np.array(STEIN + WERK, float)

W, D, H = 1.0, 0.7, 0.7
HW, HD = W / 2, D / 2
P = 0.014                    # Beschlaege stehen so weit vor; der Koerper ist um P schmaler, die Masse bleiben 1,0 x 0,7

RECTS = {
    "wall": (0, 64, 64, 128), "lid": (64, 64, 128, 128),
    "dark": (0, 32, 32, 64), "trim": (32, 32, 64, 64),
    "lock": (64, 32, 96, 64), "lockface": (96, 32, 128, 64),
    "inside": (0, 0, 32, 32), "foot": (32, 0, 64, 32), "extra": (64, 0, 128, 32),
}
UV = rects_from_pixels(RECTS, TEX)
# Runde 3: "extra" wird geteilt: links flaches helles Metall, rechts "kasten" (helle Schlosskasten-Front mit Schluesselloch, 32 x 32)
RECTS_H = {**RECTS, "extra": (64, 0, 96, 32), "kasten": (96, 0, 128, 32)}
UV_H = rects_from_pixels(RECTS_H, TEX)


# --- Malen: jeder Maler liefert Stufenwerte (Kommazahl auf der Rampe), gerundet wird am Ende ------------------------------

def schatten(v, U, V_, unten=3.0, oben=1.0, seite=1.0):
    """Gebackene Schattierung (Regel 33): Schmutz unten, Lichtkante oben, Verdeckung an den Seitenkanten. Stufen, kein Rauschen."""
    if not SCHATTIERUNG:
        return v
    v = v - unten * np.clip((0.25 - V_) / 0.25, 0, 1)
    v = v + oben * np.clip((V_ - 0.9) / 0.1, 0, 1)
    e = np.minimum(U, 1 - U)
    return v - seite * np.clip((0.08 - e) / 0.08, 0, 1)


def fleck(U, V_, seed, amp=1.4, cy=4, cx=4):
    """Grosse weiche Flecken (mindestens mehrere Texel), keine Koernung."""
    h, w = U.shape
    return (vnoise(h, w, cy, cx, seed) - 0.5) * 2 * amp


def bretter(U, V_, rows, basis, seed, rand=2.0):
    """Waagrechte Bretter: Fuge (2 Texel), helle Oberkante, je Brett eigener Ton, lange Maserlinien."""
    row = np.minimum(np.floor(V_ * rows), rows - 1).astype(int)
    f = (V_ * rows) % 1.0
    rng = np.random.default_rng(seed)
    v = np.full(U.shape, float(basis)) + rng.integers(-1, 2, rows)[row]
    for r in range(rows):
        for _ in range(2):
            fp = rng.uniform(0.3, 0.7)
            wob = 0.06 * np.sin(U * 2 * math.pi * rng.uniform(0.5, 1.2) + rng.uniform(0, 6))
            v -= 1.0 * ((row == r) & (np.abs(f - fp - wob) < 0.07 * rows / 4))
    v += 1.5 * ((f >= 0.78) & (f < 0.88))
    v -= rand * (f < 0.12)
    return v + fleck(U, V_, seed + 1)


def quader(U, V_, zeilen, spalten, basis, seed, fuge=4.0):
    """Quadermauerwerk mit versetzten Fugen, heller Oberkante je Stein."""
    row = np.minimum(np.floor(V_ * zeilen), zeilen - 1).astype(int)
    f = (V_ * zeilen) % 1.0
    u = (U * spalten + 0.5 * (row % 2)) % 1.0
    col = np.floor(U * spalten + 0.5 * (row % 2)).astype(int)
    rng = np.random.default_rng(seed)
    ton = rng.integers(-1, 2, (zeilen, spalten + 2))
    v = np.full(U.shape, float(basis)) + ton[row, col % (spalten + 2)]
    v += 1.5 * ((f >= 0.8) & (f < 0.9))
    v -= fuge * ((f < 0.1) | (u < 0.04 * spalten / 2) | (u > 1 - 0.04 * spalten / 2))
    return v + fleck(U, V_, seed + 2)


def eisen(U, V_, basis=3.0, nieten=2, lichtrand=4.0):
    """Dunkles Band: heller Rand, Nieten mit Lichtpunkt."""
    e = np.minimum(U, 1 - U)
    v = np.full(U.shape, float(basis))
    v += lichtrand * (e < 0.1)
    rv = (V_ * nieten) % 1.0
    r = blob(U, rv, 0.5, 0.5, 0.3, 0.2)
    v += 5.0 * (r > 0.45) + 2.0 * ((r > 0.1) & (r <= 0.45) & (rv > 0.5))
    return v


def schluessel(U, V_, grund, loch, rand):
    """Schlossflaeche: Rand, Schluesselloch (Kreis plus Schlitz)."""
    v = np.full(U.shape, float(grund))
    e = np.minimum(np.minimum(U, 1 - U), np.minimum(V_, 1 - V_))
    v[e < 0.09] = rand
    kreis = blob(U, V_, 0.5, 0.62, 0.17, 0.17) > 0.15
    schlitz = (np.abs(U - 0.5) < 0.07) & (V_ > 0.2) & (V_ < 0.6)
    v[kreis | schlitz] = loch
    return v


def maler(name):
    """Maler je Rechteck fuer Variante a, b oder c. Rueckgabe: {Rechteck: f(U, V) -> Stufenwerte}."""
    if name == "a":
        return {
            "wall": lambda U, V_: schatten(bretter(U, V_, 4, 15, 11), U, V_),
            "lid": lambda U, V_: schatten(bretter(U, V_, 5, 16, 12), U, V_, unten=0.5, oben=0.0, seite=0.5),
            "dark": lambda U, V_: schatten(eisen(U, V_, 3.0), U, V_, unten=1.5, oben=0, seite=0),
            "trim": lambda U, V_: np.full(U.shape, 17.0),
            "lock": lambda U, V_: eisen(U, V_, 2.0, 1, 3.0),
            "lockface": lambda U, V_: schluessel(U, V_, 2.0, 18.0, 9.0),
            "inside": lambda U, V_: bretter(U, V_, 3, 5, 13, 1.5),
            "foot": lambda U, V_: np.full(U.shape, 2.0) + fleck(U, V_, 15, 0.8),
            "extra": lambda U, V_: np.full(U.shape, 15.0),
        }
    if name == "b":
        return {
            "wall": lambda U, V_: schatten(quader(U, V_, 3, 3, 16, 21), U, V_),
            "lid": lambda U, V_: schatten(quader(U, V_, 5, 4, 14, 22, 3.5), U, V_, unten=0.5, oben=0, seite=0.5),
            "dark": lambda U, V_: schatten(inlay(U, V_), U, V_, unten=1.0, oben=0, seite=0),
            "trim": lambda U, V_: schatten(saeule(U, V_), U, V_, unten=2.0, oben=1.5, seite=0),
            "lock": lambda U, V_: eisen(U, V_, 2.0, 1, 3.0),
            "lockface": lambda U, V_: schluessel(U, V_, 2.0, 18.0, 10.0),
            "inside": lambda U, V_: np.full(U.shape, 5.0) + fleck(U, V_, 25, 1.0),
            "foot": lambda U, V_: schatten(quader(U, V_, 2, 3, 11, 23, 3.0), U, V_, unten=2.0, oben=0, seite=0),
            "extra": lambda U, V_: schatten(np.full(U.shape, 17.0) + fleck(U, V_, 24, 0.8), U, V_, unten=0, oben=0, seite=1.5),
        }
    return {
        "wall": lambda U, V_: schatten(rahmenfeld(U, V_, 4.0, 17.0, kreuz=True), U, V_, unten=1.5, oben=0, seite=0),
        "lid": lambda U, V_: rahmenfeld(U, V_, 5.0, 17.0, kreuz=False),
        "dark": lambda U, V_: schatten(eisen(U, V_, 3.0, 2, 3.0), U, V_, unten=1.5, oben=0, seite=0),
        "trim": lambda U, V_: schatten(np.full(U.shape, 17.0) - 2.0 * (np.minimum(U, 1 - U) < 0.12) + fleck(U, V_, 31, 0.6), U, V_, unten=3, oben=1, seite=0),
        "lock": lambda U, V_: eisen(U, V_, 2.0, 1, 3.0),
        "lockface": lambda U, V_: schluessel(U, V_, 2.0, 18.0, 10.0),
        "inside": lambda U, V_: np.full(U.shape, 2.0) + fleck(U, V_, 33, 0.8),
        "foot": lambda U, V_: np.full(U.shape, 2.0) + fleck(U, V_, 34, 0.8),
        "extra": lambda U, V_: np.full(U.shape, 16.0),
    }


def inlay(U, V_):
    """Dunkler Fries mit hellen Rauten."""
    v = np.full(U.shape, 3.0)
    rv = (U * 3) % 1.0
    raute = (np.abs(rv - 0.5) + np.abs(V_ - 0.5) * 1.6) < 0.38
    v[raute] = 9.0
    return v


def saeule(U, V_):
    """Pilaster/Kranz: helle Flaeche mit zwei senkrechten Rillen."""
    v = np.full(U.shape, 18.0)
    v -= 3.0 * ((np.abs(U - 0.3) < 0.07) | (np.abs(U - 0.7) < 0.07))
    return v


def rahmenfeld(U, V_, innen, rahmen, kreuz):
    """Dunkles Feld mit hellem Rahmen, optional Kreuzstreben (Diagonalen) und Nietenpunkten in den Ecken."""
    e = np.minimum(np.minimum(U, 1 - U), np.minimum(V_, 1 - V_))
    v = np.full(U.shape, float(innen))
    v += 1.0 * (e > 0.2) + 0.0
    rand = e < 0.13
    v[rand] = rahmen - 2.0 * (e[rand] < 0.04)
    if kreuz:
        d = np.minimum(np.abs(U - V_), np.abs(U - (1 - V_)))
        st = (d < 0.05) & (e >= 0.13)
        v[st] = rahmen - 3.0
    for cu in (0.1, 0.9):
        for cv in (0.1, 0.9):
            v[blob(U, V_, cu, cv, 0.05, 0.05) > 0.3] = 5.0
    return v


def atlas_malen(name):
    if name in R4 or name in R5:
        return atlas_r4(name)
    """Atlas 128 x 128 (Zeile 0 unten) als RGB, jede Farbe aus der Rampe (Stein/Werkstein der Hauptpalette)."""
    holz = name in ("a1", "a2", "h1", "h2")
    if name in HELL:
        ph, ramp = maler_holz(*HELL[name], hell=True), RAMPT
    else:
        ph = maler_holz() if holz else maler(name)
        ramp = RAMPW if holz else RAMP
    stufen = np.zeros((TEX, TEX))
    for rn, (x0, y0, x1, y1) in (RECTS_H if name in HELL else RECTS).items():
        pw, phh = x1 - x0, y1 - y0
        U, V_ = np.meshgrid((np.arange(pw) + 0.5) / pw, (np.arange(phh) + 0.5) / phh)
        stufen[y0:y1, x0:x1] = ph[rn](U, V_)
    idx = np.clip(np.round(stufen), 0, len(ramp) - 1).astype(int)
    return ramp[idx]


# --- Geometrie ----------------------------------------------------------------------------------------------------

def unterseite(rect):
    return lambda n: "inside" if n.y < -0.9 else rect


def oberseite_innen(rect):
    return lambda n: "inside" if n.y > 0.9 else rect


def ecken(part, hoehe, y0, rect, breite=0.07):
    """Vier Eckpfosten, die um P vorstehen (Aussenmass 1,0 x 0,7)."""
    for sx in (-1, 1):
        for sz in (-1, 1):
            xa, xb = sorted((sx * (HW - breite), sx * (HW + 0.0)))
            za, zb = sorted((sz * (HD - breite), sz * (HD + 0.0)))
            part.box((xa, y0, za), (xb, hoehe, zb), rect)


def baender(part, y0, y1, xs, rect):
    for x in xs:
        part.box((x - 0.045, y0, -HD), (x + 0.045, y1, HD), rect)


def profil_a(z0, hoch):
    """Gewoelbter Deckel (z, y): acht Punkte, konvex."""
    return [(-z0, 0.0), (z0, 0.0), (z0, 0.09), (0.24, 0.21), (0.10, hoch), (-0.10, hoch), (-0.24, 0.21), (-z0, 0.09)]


def grow(prof, k=P):
    return [(z * 1.04, y + (k if y > 0.05 else 0.0)) for z, y in prof]


def schloss(var, zustand, y_fuge, hasp_hoch, hell):
    """Schloss als eigenes Teil, Drehpunkt oben am Riegel. verschlossen: Kasten 0,2 x 0,18 plus Riegel ueber der Fuge;
    unverschlossen: nur flache Platte mit Schluesselloch."""
    z0 = HD
    part = Part("lock", (0.0, y_fuge + hasp_hoch, z0 + 0.02), UV, parent="base")
    flaeche = lambda n: "lockface" if n.z > 0.9 else "lock"
    if zustand == "verschlossen":
        part.box((-0.13, y_fuge - 0.23, z0), (0.13, y_fuge - 0.015, z0 + 0.075), flaeche)
        part.box((-0.04, y_fuge - 0.02, z0), (0.04, y_fuge + hasp_hoch, z0 + 0.032), "lock")
    else:
        part.box((-0.065, y_fuge - 0.16, z0), (0.065, y_fuge - 0.03, z0 + 0.022), flaeche)
    return part


def build_a(zustand):
    base_h = 0.42
    base = Part("base", (0, 0, 0), UV)
    base.box((-HW + 0.03, 0, -HD + 0.03), (HW - 0.03, 0.07, HD - 0.03), "foot")                       # dunkler Sockel
    base.box((-HW + P, 0.07, -HD + P), (HW - P, base_h, HD - P), oberseite_innen("wall"))
    baender(base, 0.07, base_h - 0.006, (-0.3, 0.3), "dark")
    ecken(base, base_h - 0.006, 0.07, "dark", 0.075)
    lid = Part("lid", (0.0, base_h, -HD), UV, parent="base")
    prof = [(-HW, y + base_h, z) for z, y in profil_a(HD, H - base_h)]
    lid.prism(prof, (W, 0, 0), unterseite("lid"))
    for x in (-0.3, 0.3):
        b = [(x - 0.045, y + base_h, z) for z, y in grow(profil_a(HD, H - base_h))]
        b = [(bx, min(by, H - 0.004 + 0.0), bz) for bx, by, bz in b]
        lid.prism(b, (0.09, 0, 0), unterseite("dark"))
    return [base, lid, schloss("a", zustand, base_h, 0.085, False)]


def build_b(zustand):
    base_h = 0.38
    base = Part("base", (0, 0, 0), UV)
    base.box((-HW, 0, -HD), (HW, 0.07, HD), "foot")                                                    # Sockel
    base.box((-HW + 0.035, 0.07, -HD + 0.035), (HW - 0.035, base_h - 0.04, HD - 0.035), "wall")
    for sx in (-1, 1):
        for sz in (-1, 1):                                                                              # Pilaster
            xa, xb = sorted((sx * (HW - 0.115), sx * (HW - 0.02)))
            za, zb = sorted((sz * (HD - 0.115), sz * (HD - 0.02)))
            base.box((xa, 0.07, za), (xb, base_h - 0.04, zb), "trim")
    base.box((-HW + 0.01, base_h - 0.04, -HD + 0.01), (HW - 0.01, base_h, HD - 0.01), oberseite_innen("trim"))   # Kranz
    for s in (-1, 1):                                                                                   # dunkler Fries
        base.box((-HW + 0.12, base_h - 0.145, s * (HD - 0.035) - (0 if s > 0 else 0.008)),
                 (HW - 0.12, base_h - 0.065, s * (HD - 0.035) + (0.008 if s > 0 else 0)), "dark")
        base.box((s * (HW - 0.035) - (0 if s > 0 else 0.008), base_h - 0.145, -HD + 0.12),
                 (s * (HW - 0.035) + (0.008 if s > 0 else 0), base_h - 0.065, HD - 0.12), "dark")
    lid = Part("lid", (0.0, base_h, -HD), UV, parent="base")
    z0 = HD - 0.01
    prof = [(-z0, 0.0), (z0, 0.0), (z0, 0.07), (0.0, 0.265), (-z0, 0.07)]
    lid.prism([(-HW + 0.01, y + base_h, z) for z, y in prof], (W - 0.02, 0, 0),
              lambda n: "inside" if n.y < -0.9 else ("extra" if abs(n.x) > 0.9 else "lid"))
    lid.box((-HW + 0.01, base_h + 0.245, -0.035), (HW - 0.01, base_h + 0.29, 0.035), "dark")        # Firstbalken
    for s in (-1, 1):                                                                                   # Zierspitzen
        lid.spike((s * (HW - 0.06), base_h + 0.29, 0.0), (s * (HW - 0.06), H, 0.0), 0.035, "trim")
    return [base, lid, schloss("b", zustand, base_h, 0.065, False)]


def build_c(zustand):
    fuss, kasten_top, lid_top = 0.09, 0.45, 0.57
    base = Part("base", (0, 0, 0), UV)
    for sx in (-1, 1):
        for sz in (-1, 1):                                                                              # Fuesse
            xa, xb = sorted((sx * (HW - 0.12), sx * (HW - 0.02)))
            za, zb = sorted((sz * (HD - 0.12), sz * (HD - 0.02)))
            base.box((xa, 0, za), (xb, fuss + 0.02, zb), "dark")
    base.box((-HW + P, fuss, -HD + P), (HW - P, kasten_top, HD - P), oberseite_innen("wall"))
    ecken(base, kasten_top - 0.004, fuss, "trim", 0.08)
    lid = Part("lid", (0.0, kasten_top, -HD), UV, parent="base")
    lid.box((-HW, kasten_top, -HD), (HW, lid_top, HD), lambda n: "inside" if n.y < -0.9 else ("lid" if n.y > 0.9 else "trim"))
    lid.box((-HW + 0.17, lid_top, -HD + 0.14), (HW - 0.17, lid_top + 0.07, HD - 0.14),
            lambda n: "lid" if n.y > 0.9 else "trim")
    for x in (-0.14, 0.14):                                                                             # Tragebuegel
        lid.box((x - 0.02, lid_top + 0.07, -0.025), (x + 0.02, H, 0.025), "trim")
    lid.box((-0.16, H - 0.035, -0.025), (0.16, H, 0.025), "trim")
    return [base, lid, schloss("c", zustand, kasten_top, 0.10, True)]


# --- Runde 2 (#1307): Aschentruhe A in hellem Holz mit Schmiedeeisen-Beschlaegen, zwei Fassungen --------------------------
# Rampe: Holz (Reihe Holz 1..7 und das hellste Knochen-Gelb als Maserlicht), danach Stein dunkel -> hell und Werkstein fuer das Eisen.
# Index 0..7 Holz, 8..22 Stein, 23..26 Werkstein.
HOLZ = [(52, 27, 34), (80, 41, 37), (110, 76, 46), (138, 99, 58), (167, 125, 69), (187, 150, 89), (199, 172, 117), (195, 192, 164)]
RAMPW = np.array(HOLZ + STEIN + WERK, float)
# Runde 3: Reihe Treibholz der Hauptpalette (tools/palette/hauptpalette.py), danach Stein und Werkstein wie in RAMPW.
TREIBHOLZ = [(44, 36, 34), (70, 58, 50), (98, 82, 66), (126, 106, 84), (150, 128, 100), (168, 147, 117), (190, 170, 140), (208, 192, 166)]
RAMPT = np.array(TREIBHOLZ + STEIN + WERK, float)
HELL = {"h1": (5.5, 5.7), "h2": (3.5, 3.7)}   # Brettbasis (Wand, Deckel) auf der Treibholz-Reihe: H1 heller, H2 dunkler und waermer
IO = 8      # Versatz fuer Eisenstufen in RAMPW
LICHT = IO + len(STEIN)  # erste Werkstein-Stufe


def maler_holz(wand=3.7, deckel=3.9, hell=False):
    """Holz: Bretter (Fugen, Maserlinien, helle Oberkante), Eisen: Stein dunkel mit Kantenlicht, Nieten hell.
    hell=True (Runde 3): das Schloss ist helles Metall (Werkstein) mit dunklem Schluesselloch, "extra" ist das helle Metall."""
    def holz(rows, basis, seed, **kw):
        return lambda U, V_: schatten(bretter(U, V_, rows, basis, seed, rand=1.5) * 1.0, U, V_, **kw)
    return {
        "wall": holz(4, wand, 11, unten=2.0, oben=0.5, seite=0.8),
        "lid": holz(5, deckel, 12, unten=0.5, oben=0.0, seite=0.5),
        "dark": lambda U, V_: schatten(eisen(U, V_, 3.0, 2, 4.0) + IO, U, V_, unten=1.5, oben=0, seite=0),
        "trim": lambda U, V_: np.full(U.shape, float(IO + 11)) - 1.0 * (V_ < 0.4),
        "lock": lambda U, V_: eisen(U, V_, 2.5, 1, 4.0) + IO,
        "lockface": lambda U, V_: schluessel(U, V_, 2.5, 21.0 - IO, 9.0) + IO,
        "inside": lambda U, V_: bretter(U, V_, 3, 2.4, 13, 1.0),
        "foot": lambda U, V_: np.full(U.shape, 2.0 + IO) + fleck(U, V_, 15, 0.6),
        "extra": lambda U, V_: np.full(U.shape, 4.0),
    } if not hell else {**maler_holz(wand, deckel), **{
        "kasten": lambda U, V_: schluessel(U, V_, LICHT + 2.0, IO + 1.0, LICHT),
        "extra": lambda U, V_: np.full(U.shape, LICHT + 2.0) - 2.0 * (V_ < 0.3),
    }}


def profil_h(d, hoch):
    """Gewoelbter Deckel, um d nach innen versetzt (Koerper) oder d=0 (Band)."""
    z0 = HD - d
    return [(-z0, 0.0), (z0, 0.0), (z0, 0.09), (0.24 - 0.7 * d, 0.21 - 0.5 * d), (0.10 - 0.3 * d, hoch - d),
            (-0.10 + 0.3 * d, hoch - d), (-0.24 + 0.7 * d, 0.21 - 0.5 * d), (-z0, 0.09)]


def niete_z(part, x, y, z):
    part.spike((x, y, z), (x, y, z + 0.018), 0.018, "trim", sides=3)


def niete_x(part, x, y, z, s):
    part.spike((x, y, z), (x + s * 0.018, y, z), 0.018, "trim", sides=3)


def schloss_holz(zustand, y_fuge, stufe, hell=False, uv=None):
    """Schlossplatte als Schild (Spitze unten), Schlosskasten und Riegel ueber der Fuge; unverschlossen haengt das Schloss offen daneben.
    hell (Runde 3): Kasten, Riegel und offenes Schloss aus hellem Metall (Rechteck "extra"/"lockface") auf der dunklen Platte.
    zustand "platte": nur die Schlossplatte ohne Schluesselloch und ohne Schloss; "glatt": gibt es nicht als Teil (siehe build_holz)."""
    zf = HD - 0.03
    part = Part("lock", (0.0, y_fuge + 0.075, HD + 0.02), uv or (UV_H if hell else UV), parent="base")
    yf = y_fuge
    if stufe == 1:
        pts = [(-0.14, yf + 0.0, zf), (0.14, yf + 0.0, zf), (0.14, yf - 0.12, zf), (0.0, yf - 0.25, zf), (-0.14, yf - 0.12, zf)]
    else:
        pts = [(-0.155, yf - 0.02, zf), (-0.10, yf + 0.045, zf), (0.10, yf + 0.045, zf), (0.155, yf - 0.02, zf),
               (0.155, yf - 0.13, zf), (0.0, yf - 0.28, zf), (-0.155, yf - 0.13, zf)]
    face = (lambda n: "lock") if zustand in ("verschlossen", "platte") else (lambda n: "lockface" if n.z > 0.9 else "lock")
    part.prism(pts, (0, 0, 0.04), face)
    licht = "extra" if hell else "lock"
    if zustand == "verschlossen":
        if hell:      # groesserer heller Kasten mit dunklem Schluesselloch, heller Riegel ueber der Fuge
            part.box((-0.10, yf - 0.215, HD + 0.01), (0.10, yf - 0.045, HD + 0.09), lambda n: "kasten" if n.z > 0.9 else "extra")
            part.box((-0.055, yf - 0.06, HD + 0.01), (0.055, yf + 0.08, HD + 0.05), "extra")
        else:
            part.box((-0.08, yf - 0.20, HD + 0.01), (0.08, yf - 0.05, HD + 0.075), lambda n: "lockface" if n.z > 0.9 else "lock")
            part.box((-0.045, yf - 0.06, HD + 0.01), (0.045, yf + 0.075, HD + 0.045), "lock")
    elif zustand == "unverschlossen":
        if hell:      # offenes Vorhaengeschloss: heller Koerper, Buegel aus einem Schenkel, quer nach rechts geschwenkt
            part.box((0.16, yf - 0.28, HD - 0.005), (0.28, yf - 0.13, HD + 0.055), licht)
            part.box((0.17, yf - 0.13, HD - 0.005), (0.195, yf - 0.03, HD + 0.035), licht)
            part.box((0.17, yf - 0.055, HD - 0.005), (0.33, yf - 0.03, HD + 0.035), licht)
        else:
            part.box((0.175, yf - 0.22, HD - 0.005), (0.235, yf - 0.115, HD + 0.04), "lock")
            part.box((0.195, yf - 0.115, HD - 0.005), (0.215, yf - 0.06, HD + 0.02), "lock")
    return part


def build_holz(zustand, stufe, hell=False):
    base_h, d = 0.42, 0.03
    base = Part("base", (0, 0, 0), UV)
    base.box((-HW + 0.01, 0, -HD + 0.01), (HW - 0.01, 0.07, HD - 0.01), "foot")
    base.box((-HW + d, 0.07, -HD + d), (HW - d, base_h, HD - d), oberseite_innen("wall"))
    ecken(base, base_h - 0.006, 0.07, "dark", 0.085)
    for x in (-0.3, 0.3):
        base.box((x - 0.055, 0.07, -HD), (x + 0.055, base_h - 0.006, HD), "dark")
        for y in (0.13, 0.24, 0.35):
            niete_z(base, x - (0.0 if stufe == 1 else 0.0), y, HD)
    if stufe == 2:
        for x in (-0.3, 0.3):                                    # Bandspitzen ueber den Sockel
            base.prism([(x - 0.055, 0.075, HD), (x + 0.055, 0.075, HD), (x, 0.015, HD)], (0, 0, 0.014), "dark")
        for s in (-1, 1):                                        # Seitenbaender mit Nieten
            xe = s * (HW - d)
            base.box((min(xe, xe + s * 0.03), 0.07, -0.07), (max(xe, xe + s * 0.03), base_h - 0.006, 0.07), "dark")
            for y in (0.14, 0.30):
                niete_x(base, xe + s * 0.012, y, 0.0, s)
        for x in (-0.12, 0.12):                                  # Zierniete auf dem Sockel
            niete_z(base, x, 0.035, HD - 0.01)
    lid = Part("lid", (0.0, base_h, -HD), UV, parent="base")
    hoch = H - base_h
    body = [(-HW + d, y + base_h, z) for z, y in profil_h(d, hoch - 0.0)]
    lid.prism(body, (W - 2 * d, 0, 0), lambda n: "inside" if n.y < -0.9 else "lid")
    for x in (-0.3, 0.3):
        band = [(x - 0.055, y + base_h, z) for z, y in profil_h(0.0, hoch)]
        lid.prism(band, (0.11, 0, 0), unterseite("dark"))
        niete_z(lid, x, base_h + 0.045, HD)
    if stufe == 2:
        for s in (-1, 1):                                        # Deckelkappen an den Stirnseiten
            xe = s * (HW - d)
            lid.prism([(xe, base_h + 0.03, -0.07), (xe, base_h + 0.03, 0.07), (xe, base_h + 0.21, 0.05), (xe, base_h + 0.21, -0.05)],
                      (s * 0.03, 0, 0), "dark")
    if zustand == "glatt":
        return [base, lid]
    return [base, lid, schloss_holz(zustand, base_h, stufe, hell)]


def build_a1(zustand):
    return build_holz(zustand, 1)


def build_a2(zustand):
    return build_holz(zustand, 2)


def build_h(zustand):
    """Runde 3: Beschlag A1 unveraendert, Schloss aus hellem Metall. Zustaende: verschlossen, unverschlossen (offenes Schloss),
    platte (nur Schlossplatte), glatt (ganz ohne Schloss und Platte)."""
    if zustand == "glatt":
        return build_holz("glatt", 1, True)
    return build_holz(zustand, 1, True)


BUILDERS = {"a": build_a, "b": build_b, "c": build_c, "a1": build_a1, "a2": build_a2, "h1": build_h, "h2": build_h}
NAMEN = {"a": "Aschentruhe R1", "b": "Reliquienschrein", "c": "Eisenkassette", "a1": "A1 Holz zurueckhaltend", "a2": "A2 Holz schmuckvoll", "h1": "H1 Treibholz hell", "h2": "H2 Treibholz dunkler"}


def build_variant(name, zustand, collection, atlas_image=None, material=None):
    teile = BUILDERS[name](zustand)
    if material is None:
        img = save_image(f"kiste_{name}", atlas_malen(name), os.path.join(os.environ.get("TEMP", "."), f"kiste_{name}.png"))
        material = export_material(f"kiste_{name}", img)
    return [t.build(collection, material, smooth=False) for t in teile], material


def place(objs, x=0.0, z=0.0, yaw=0.0, lid_open=0.0):
    """Kiste bei (x, z) stellen, um yaw Grad (um y) gedreht; Deckel um lid_open Grad nach hinten klappen."""
    root = Matrix.Translation(G(V(x, 0, z))) @ Matrix.Rotation(math.radians(-yaw), 4, "Z")
    for o in objs:
        m = root @ Matrix.Translation(G(V(*list(o["pivot"]))))
        if o.name.endswith("lid") or o.name == "lid":
            m = m @ raise_fwd(lid_open)
        o.matrix_world = m
    bpy.context.view_layer.update()


# --- Runde 4 (#1307): Truhe H2 hohl, Innenraum in drei Fassungen, Leuchtflaeche am Boden ------------------------------------
# Gewaehlt vom Auftraggeber: H2 (Treibholz dunkler), Beschlaege A1, helles Schloss; offen = Fassung "platte".
# Teile (glb-Knoten): base (Fuss, Boden, vier Waende, Baender, Ecken, Nieten), lid (Deckel, Drehpunkt hinten), lock (Schlossplatte/-kasten,
# haengt an base), glow (Leuchtflaeche am Boden innen, eigenes Material "kiste_glow", haengt an base).
R4 = {"h2f": "futter", "h2r": "holz", "h2i": "inhalt"}
R5 = {"h2f5": "futter", "h2r5": "holz", "h2i5": "inhalt"}     # Runde 5: Deckel innen hohl und ganz belegt
ALLE = {**R4, **R5}
WAND_T = 0.05        # Wandstaerke
RECTS_4 = {
    "wall": (0, 64, 64, 128), "lid": (64, 64, 128, 128),
    "dark": (0, 32, 32, 64), "lockface": (32, 40, 56, 64), "kasten": (56, 40, 80, 64),
    "glow": (80, 40, 96, 56), "trim": (80, 56, 88, 64), "extra": (88, 56, 96, 64), "lock": (96, 48, 112, 64), "foot": (112, 56, 128, 64),
    "inwall": (0, 0, 32, 32), "infloor": (32, 0, 64, 32), "inlid": (64, 0, 96, 32),
}
UV_4 = rects_from_pixels(RECTS_4, TEX)


def gewebe(U, V_, basis, amp=1.0):
    """Tuch: Schachbrett-Gewebe auf Texelebene (zwei Stufen, keine Koernung)."""
    h, w = U.shape
    return basis + amp * ((np.arange(w)[None, :] + np.arange(h)[:, None]) % 2)


def steppung(U, V_, basis, amp=0.9):
    """Steppnaht: dunkle Rautenlinien auf dem Futter."""
    h, w = U.shape
    xi, yi = np.arange(w)[None, :], np.arange(h)[:, None]
    return basis - amp * (((xi + yi) % 8 == 0) | ((xi - yi) % 8 == 0))


def inhalt_boden(U, V_):
    """Boden mit Inhalt: graues Tuchbuendel (Falten) und angedeutete Silbermuenzen; alles aus Stein-Stufen, neutral zu den Stufenfarben."""
    v = np.full(U.shape, IO + 5.0) + 1.6 * np.sin(U * 9 + 1.5 * np.sin(V_ * 5)) + fleck(U, V_, 31, 1.0, 3, 3)
    v += 1.0 * (np.sin(V_ * 7 + U * 3) > 0.6)
    for cx, cy in ((0.28, 0.35), (0.62, 0.55), (0.45, 0.78), (0.78, 0.25), (0.15, 0.7)):
        rand = blob(U, V_, cx, cy, 0.085, 0.085) > 0.3
        kern = blob(U, V_, cx, cy, 0.05, 0.05) > 0.3
        licht = blob(U, V_, cx - 0.02, cy + 0.025, 0.025, 0.025) > 0.3
        v[rand] = IO + 9.0
        v[kern] = IO + 12.0
        v[licht] = IO + 14.0
    return v


def maler_r4(innen, r5=False):
    """H2-Atlas der Runde 4 (r5=True: Runde 5, Deckel-Innenseite repariert): Aussenseite wie H2 (Runde 3), dazu Innenflaechen je Fassung und die Leuchtflaeche."""
    m = maler_holz(*HELL["h2"], hell=True)
    if innen == "holz":
        m["inwall"] = lambda U, V_: schatten(bretter(U, V_, 3, 1.7, 41, rand=0.8), U, V_, unten=0.9, oben=0, seite=0.4)
        m["infloor"] = lambda U, V_: schatten(bretter(U, V_, 3, 1.5, 42, rand=0.8), U, V_, unten=0.0, oben=0, seite=0.5)
        m["inlid"] = lambda U, V_: schatten(bretter(U, V_, 3, 1.9, 43, rand=0.8), U, V_, unten=0.0, oben=0, seite=0.5)
        if r5:      # Runde 5: Bretter wie aussen (laufen entlang x, 5 Reihen), dazu die Nagelenden der Baender (2 x 2 Texel)
            def holz_deckel(U, V_):
                v = schatten(bretter(U, V_, 5, 3.2, 43, rand=0.8), U, V_, unten=0.0, oben=0, seite=0.5)
                h, w = U.shape
                for u in NAGEL_U:
                    for vv in NAGEL_V:
                        x, y = int(round(u * w)) - 1, int(round(vv * h)) - 1
                        v[y:y + 2, x:x + 2] = IO + 3.0
                        v[y + 1, x] = IO + 8.0
                return v
            m["inlid"] = holz_deckel
    else:
        m["inwall"] = lambda U, V_: schatten(gewebe(U, V_, 0.3, 1.0) + fleck(U, V_, 44, 0.4), U, V_, unten=0.9, oben=0, seite=0.3)
        if r5:      # Runde 5: Futter schlicht wie im Korpus (kein Rautenmuster), Holzrand in den Randzonen von v
            def futter_mulde(U, V_):
                rand = (V_ < 0.25) | (V_ >= 0.75)
                vl = np.clip(np.where(V_ < 0.25, V_ / 0.25, (V_ - 0.75) / 0.25), 0, 0.999)
                holz = schatten(bretter(U, vl, 1, 3.3, 46, rand=0.8), U, vl, unten=0.0, oben=0, seite=0.4)
                tuch = schatten(gewebe(U, V_, 0.3, 1.0) + fleck(U, V_, 44, 0.15), U, V_, unten=0.0, oben=0, seite=0.3)
                tuch = tuch - 1.0 * ((V_ >= 0.25) & (V_ < 0.31)) - 1.0 * ((V_ >= 0.69) & (V_ < 0.75))     # Verdeckung am Rand
                return np.where(rand, holz, tuch)
            m["inlid"] = futter_mulde
        else:
            m["inlid"] = lambda U, V_: schatten(steppung(gewebe(U, V_, 0.5, 1.0), U, V_, 0.9), U, V_, unten=0.0, oben=0, seite=0.3)
        m["infloor"] = (lambda U, V_: schatten(gewebe(U, V_, 0.2, 1.0) + fleck(U, V_, 45, 0.4), U, V_, unten=0.0, oben=0, seite=0.3)) \
            if innen == "futter" else inhalt_boden
    m["glow"] = lambda U, V_: np.full(U.shape, LICHT + 3.0)
    return m


def atlas_r4(name):
    ph = maler_r4(ALLE[name], name in R5)
    stufen = np.zeros((TEX, TEX))
    for rn, (x0, y0, x1, y1) in RECTS_4.items():
        pw, phh = x1 - x0, y1 - y0
        U, V_ = np.meshgrid((np.arange(pw) + 0.5) / pw, (np.arange(phh) + 0.5) / phh)
        stufen[y0:y1, x0:x1] = ph[rn](U, V_)
    idx = np.clip(np.round(stufen), 0, len(RAMPT) - 1).astype(int)
    return RAMPT[idx]


def _fl(part, pts, rect, lo, hi, want, uv=None):
    """Eine Flaeche aus Spiel-Punkten (x, y, z) anlegen. Normale zeigt nach want (Vektor). UV planar entlang der Hauptachse der
    Normale, normiert auf lo..hi (wie Part.convex), oder uv = Liste (u, v) je Punkt in 0..1 innerhalb des Rechtecks."""
    pts = [V(*p) for p in pts]
    n = sum((pts[i].cross(pts[(i + 1) % len(pts)]) for i in range(len(pts))), V(0, 0, 0))
    if n.dot(V(*want)) < 0:
        pts.reverse()
        n = -n
        if uv:
            uv = list(reversed(uv))
    n = n.normalized()
    u0, v0, u1, v1 = part.rects[rect]
    ax = max(range(3), key=lambda i: abs(n[i]))
    ua, va = {0: (2, 1), 1: (0, 2), 2: (0, 1)}[ax]
    verts = [part.bm.verts.new(G(p - part.pivot)) for p in pts]
    if uv is None:
        lo, hi = V(*lo), V(*hi)
        uv = [((p[ua] - lo[ua]) / max(hi[ua] - lo[ua], 1e-4), (p[va] - lo[va]) / max(hi[va] - lo[va], 1e-4)) for p in pts]
    part._face(verts, [(u0 + (u1 - u0) * a, v0 + (v1 - v0) * b) for a, b in uv])


def _schnitt(l1, l2):
    """Schnittpunkt zweier Geraden (Punkt, Richtung) in der (z, y)-Ebene."""
    (p, a), (q, b) = l1, l2
    det = a[0] * b[1] - a[1] * b[0]
    s = ((q[0] - p[0]) * b[1] - (q[1] - p[1]) * b[0]) / det
    return (p[0] + s * a[0], p[1] + s * a[1])


RAND = 0.045      # Holzrand rund um die Deckelmulde (Runde 5)
NAGEL_V = (0.06, 0.38, 0.62, 0.95)    # Nagelenden der Baender auf der Holzfassung, Lage entlang der Bogenlaenge
NAGEL_U = (0.5 - 0.3 / 0.84, 0.5 + 0.3 / 0.84)


def deckel_r5(base_h, d, t, innen):
    """Runde 5 (#1307): Deckel als Schale, hohl wie der Korpus. Aussenform und Aussen-UV wie Runde 4 (Bogenprofil profil_h(d)),
    Wandstaerke t; unten offen. Innenflaeche = ein durchgehender Streifen (u = x, v = Bogenlaenge vom Scharnier zur Vorderkante)
    plus zwei Stirnwaende. Fassungen: "holz" linear (Bretter wie aussen, Nagelenden der Baender); sonst Futter in der Mulde mit
    schmalem Holzrand (v-Zonen: 0..0,25 Rand hinten, 0,25..0,75 Futter, 0,75..1 Rand vorn). Baender und Nieten sitzen nur aussen:
    je Band ein Streifen zwischen profil_h(0) und der Aussenhaut."""
    hoch = H - base_h
    P = profil_h(d, hoch)
    n = len(P)
    xl, xr = -HW + d, HW - d
    z0 = HD - d
    lin = []
    for k in range(1, n):
        a, b = P[k], P[(k + 1) % n]
        dz, dy = b[0] - a[0], b[1] - a[1]
        ln = math.hypot(dz, dy)
        lin.append(((a[0] + (-dy / ln) * t, a[1] + (dz / ln) * t), (dz, dy)))
    J = {1: (z0 - t, 0.0), 0: (-(z0 - t), 0.0)}
    for k in range(2, n):
        J[k] = _schnitt(lin[k - 2], lin[k - 1])
    assert J[2][1] > RAND + 0.01 and J[n - 1][1] > RAND + 0.01
    cl, cr = xl + t, xr - t
    lid = Part("lid", (0.0, base_h, -HD), UV_4, parent="base")
    g = lambda x, zy: (x, zy[1] + base_h, zy[0])
    lo, hi = (xl, base_h, -z0), (xr, base_h + hoch - d, z0)
    zonen = innen != "holz"
    # Aussenhaut
    for k in range(1, n):
        a, b = P[k], P[(k + 1) % n]
        _fl(lid, [g(xl, a), g(xr, a), g(xr, b), g(xl, b)], "lid", lo, hi, (0, -(b[0] - a[0]), b[1] - a[1]))
    # Stirnflaechen (U-Form) und Randstreifen unten
    for x, w in ((xl, (-1, 0, 0)), (xr, (1, 0, 0))):          # Stirnplatten: ganze Flaeche, der Hohlraum endet erst bei +-t
        _fl(lid, [g(x, p) for p in [P[0], J[0], J[1]] + list(P[1:])], "lid", lo, hi, w)
    for x0, x1 in ((xl, cl), (cr, xr)):                       # Unterkante der Stirnplatten
        _fl(lid, [g(x0, J[0]), g(x1, J[0]), g(x1, J[1]), g(x0, J[1])], "lid", lo, hi, (0, -1, 0))
    # Randstreifen y=0: aussen volle Breite, innen (Seite J) an cl/cr geteilt, damit alle Kanten zu den Nachbarflaechen passen
    _fl(lid, [g(xl, P[0]), g(xr, P[0]), g(xr, J[0]), g(cr, J[0]), g(cl, J[0]), g(xl, J[0])], "lid", lo, hi, (0, -1, 0))
    _fl(lid, [g(xl, J[1]), g(cl, J[1]), g(cr, J[1]), g(xr, J[1]), g(xr, P[1]), g(xl, P[1])], "lid", lo, hi, (0, -1, 0))
    # Innenstreifen J0 -> J7 .. J1, mit Teilpunkten bei RAND vom Scharnier und von der Vorderkante
    pfad = [J[0]] + [J[k] for k in range(n - 1, 0, -1)]
    L = sum(math.hypot(b[0] - a[0], b[1] - a[1]) for a, b in zip(pfad, pfad[1:]))
    pfad = [pfad[0], (J[0][0], RAND)] + pfad[1:-1] + [(J[1][0], RAND), pfad[-1]]
    s = [0.0]
    for a, b in zip(pfad, pfad[1:]):
        s.append(s[-1] + math.hypot(b[0] - a[0], b[1] - a[1]))

    def vs(x):
        if not zonen:
            return x / L
        if x <= RAND + 1e-9:
            return 0.25 * x / RAND
        if x >= L - RAND - 1e-9:
            return 0.75 + 0.25 * (x - (L - RAND)) / RAND
        return 0.25 + 0.5 * (x - RAND) / (L - 2 * RAND)

    for i in range(len(pfad) - 1):
        a, b = pfad[i], pfad[i + 1]
        into = (0, -(b[0] - a[0]), b[1] - a[1])
        _fl(lid, [g(cl, a), g(cr, a), g(cr, b), g(cl, b)], "inlid", lo, hi, into,
            uv=[(0, vs(s[i])), (1, vs(s[i])), (1, vs(s[i + 1])), (0, vs(s[i + 1]))])
    # Stirnwaende innen: unten der Randstreifen, darueber die Flaeche
    ring = [J[k] for k in range(1, n)] + [J[0]]
    zlo, zhi = J[0][0], J[1][0]
    ymax = max(p[1] for p in ring)

    def vy(y):
        if not zonen:
            return y / ymax
        return 0.25 * y / RAND if y <= RAND else 0.25 + 0.5 * (y - RAND) / (ymax - RAND)

    unten = [(J[0][0], 0.0), (J[1][0], 0.0), (J[1][0], RAND), (J[0][0], RAND)]
    oben = [(J[0][0], RAND), (J[1][0], RAND)] + [J[k] for k in range(2, n)]
    for x, w in ((cl, (1, 0, 0)), (cr, (-1, 0, 0))):
        for poly in (unten, oben):
            _fl(lid, [g(x, p) for p in poly], "inlid", lo, hi, w, uv=[((p[0] - zlo) / (zhi - zlo), vy(p[1])) for p in poly])
    # Baender: Streifen zwischen profil_h(0) und der Aussenhaut
    A = profil_h(0.0, hoch)
    folge = list(range(1, n)) + [0]
    for cx in (-0.3, 0.3):
        bl, bh = (cx - 0.055, base_h, -HD), (cx + 0.055, base_h + hoch, HD)
        x0, x1 = cx - 0.055, cx + 0.055
        for i in range(len(folge) - 1):
            a, b = A[folge[i]], A[folge[i + 1]]
            _fl(lid, [g(x0, a), g(x1, a), g(x1, b), g(x0, b)], "dark", bl, bh, (0, -(b[0] - a[0]), b[1] - a[1]))
            a, b = P[folge[i]], P[folge[i + 1]]
            _fl(lid, [g(x0, a), g(x1, a), g(x1, b), g(x0, b)], "dark", bl, bh, (0, (b[0] - a[0]), -(b[1] - a[1])))
        for i in range(len(folge) - 1):
            a, b, a2, b2 = A[folge[i]], A[folge[i + 1]], P[folge[i]], P[folge[i + 1]]
            for x, w in ((x0, (-1, 0, 0)), (x1, (1, 0, 0))):
                _fl(lid, [g(x, a), g(x, b), g(x, b2), g(x, a2)], "dark", bl, bh, w)
        for a, b in ((A[0], P[0]), (P[1], A[1])):
            _fl(lid, [g(x0, a), g(x1, a), g(x1, b), g(x0, b)], "dark", bl, bh, (0, -1, 0))
        niete_z(lid, cx, base_h + 0.045, HD)
    return lid


def build_r4(zustand, name="h2f", glow=True, r5=False):
    """Hohle Truhe. zustand: verschlossen | platte (offen). Aussenmasse wie Runde 3 (1,0 breit, 0,70 hoch).
    Hohlraum innen 0,84 x 0,54, Boden bei y = 0,12, Rand bei y = 0,42 (Wandstaerke 0,05 plus 0,03 Rahmen)."""
    base_h, d, t = 0.42, 0.03, WAND_T
    xi, zi = HW - d - t, HD - d - t
    base = Part("base", (0, 0, 0), UV_4)
    base.box((-HW + 0.01, 0, -HD + 0.01), (HW - 0.01, 0.07, HD - 0.01), "foot")
    base.box((-xi - 0.02, 0.07, -zi - 0.02), (xi + 0.02, 0.12, zi + 0.02), lambda n: "infloor" if n.y > 0.9 else "wall")
    base.box((-HW + d, 0.07, -zi), (-xi, base_h, zi), lambda n: "inwall" if n.x > 0.9 else "wall")
    base.box((xi, 0.07, -zi), (HW - d, base_h, zi), lambda n: "inwall" if n.x < -0.9 else "wall")
    base.box((-HW + d, 0.07, zi), (HW - d, base_h, HD - d), lambda n: "inwall" if n.z < -0.9 else "wall")
    base.box((-HW + d, 0.07, -HD + d), (HW - d, base_h, -zi), lambda n: "inwall" if n.z > 0.9 else "wall")
    ecken(base, base_h - 0.006, 0.07, "dark", 0.075)
    for x in (-0.3, 0.3):
        for z0, z1 in ((HD - d - 0.02, HD), (-HD, -HD + d + 0.02)):
            base.box((x - 0.055, 0.07, z0), (x + 0.055, base_h - 0.006, z1), "dark")
        for y in (0.13, 0.24, 0.35):
            niete_z(base, x, y, HD)
    if r5:
        lid = deckel_r5(base_h, d, t, ALLE[name])
    else:
        lid = Part("lid", (0.0, base_h, -HD), UV_4, parent="base")
        hoch = H - base_h
        body = [(-HW + d, y + base_h, z) for z, y in profil_h(d, hoch)]
        lid.prism(body, (W - 2 * d, 0, 0), lambda n: "inlid" if n.y < -0.9 else "lid")
        for x in (-0.3, 0.3):
            band = [(x - 0.055, y + base_h, z) for z, y in profil_h(0.0, hoch)]
            lid.prism(band, (0.11, 0, 0), lambda n: "dark")
            niete_z(lid, x, base_h + 0.045, HD)
    teile = [base, lid, schloss_holz(zustand, base_h, 1, True, UV_4)]
    if glow:
        g = Part("glow", (0.0, 0.12, 0.0), UV_4, parent="base")
        g.box((-0.30, 0.12, -0.19), (0.30, 0.126, 0.19), "glow")
        teile.append(g)
    return teile


BUILDERS.update({n: (lambda z, n=n: build_r4(z, n)) for n in R4})
BUILDERS.update({n: (lambda z, n=n: build_r4(z, n, r5=True)) for n in R5})
NAMEN.update({"h2f": "H2 innen Futter", "h2r": "H2 innen rohes Holz", "h2i": "H2 innen Inhalt (Tuch, Silbermuenzen)"})


def main_r5(out):
    """Runde 5: wie main_r4, aber mit hohlem Deckel. Dateien: kiste_h2_<zustand>_<futter|holz|inhalt>.glb"""
    os.makedirs(out, exist_ok=True)
    for name, innen in R5.items():
        for zustand in ("verschlossen", "platte"):
            bpy.ops.wm.read_factory_settings(use_empty=True)
            coll = bpy.data.collections.new("Kiste")
            bpy.context.scene.collection.children.link(coll)
            atlas = atlas_r4(name)
            png = os.path.join(out, f"kiste_h2_{innen}.png")
            img = save_image(f"kiste_h2_{innen}", atlas, png)
            mat = export_material(f"kiste_h2_{innen}", img)
            gmat = export_material("kiste_glow", img)
            objs = [t.build(coll, gmat if t.name == "glow" else mat, smooth=False) for t in build_r4(zustand, name, r5=True)]
            place(objs)
            stem = f"kiste_h2_{zustand}_{innen}"
            export_glb(objs, os.path.join(out, stem + ".glb"))
            report_parts(stem, objs)
            tris = {o.name: len(o.data.polygons) for o in objs}
            print(f"MASS {stem} dreiecke {sum(tris.values())} {tris} farben {len(np.unique(atlas.reshape(-1, 3), axis=0))}")


def main_r4(out):
    """Je Innenfassung ein Atlas, je Zustand (verschlossen, platte) ein glb. Dateien: kiste_h2_<zustand>_<futter|holz|inhalt>.glb"""
    os.makedirs(out, exist_ok=True)
    for name, innen in R4.items():
        for zustand in ("verschlossen", "platte"):
            bpy.ops.wm.read_factory_settings(use_empty=True)
            coll = bpy.data.collections.new("Kiste")
            bpy.context.scene.collection.children.link(coll)
            atlas = atlas_r4(name)
            png = os.path.join(out, f"kiste_h2_{innen}.png")
            img = save_image(f"kiste_h2_{innen}", atlas, png)
            mat = export_material(f"kiste_h2_{innen}", img)
            gmat = export_material("kiste_glow", img)
            objs = [t.build(coll, gmat if t.name == "glow" else mat, smooth=False) for t in build_r4(zustand, name)]
            place(objs)
            stem = f"kiste_h2_{zustand}_{innen}"
            export_glb(objs, os.path.join(out, stem + ".glb"))
            report_parts(stem, objs)
            tris = {o.name: len(o.data.polygons) for o in objs}
            print(f"MASS {stem} dreiecke {sum(tris.values())} {tris} farben {len(np.unique(atlas.reshape(-1, 3), axis=0))}")


def main():
    global SCHATTIERUNG
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if len(args) > 1 and args[1] == "r5":
        return main_r5(os.path.abspath(args[0]))
    if len(args) > 1 and args[1] == "r4":
        return main_r4(os.path.abspath(args[0]))
    out = os.path.abspath(args[0]) if args else os.path.join(os.getcwd(), "kisten")
    os.makedirs(out, exist_ok=True)
    namen = ["h1", "h2"] if len(args) < 2 or args[1] in ("alle", "--ohne-schattierung") else [args[1]]
    if "--ohne-schattierung" in args:
        SCHATTIERUNG = False
    for name in namen:
        for zustand in (("verschlossen", "unverschlossen", "platte", "glatt") if name in HELL else ("verschlossen", "unverschlossen")):
            bpy.ops.wm.read_factory_settings(use_empty=True)
            coll = bpy.data.collections.new("Kiste")
            bpy.context.scene.collection.children.link(coll)
            teile = BUILDERS[name](zustand)
            atlas = atlas_malen(name)
            png = os.path.join(out, f"kiste_{name}.png")
            img = save_image(f"kiste_{name}", atlas, png)
            mat = export_material(f"kiste_{name}", img)
            objs = [t.build(coll, mat, smooth=False) for t in teile]
            place(objs)
            export_glb(objs, os.path.join(out, f"kiste_{name}_{zustand}.glb"))
            report_parts(f"kiste_{name}_{zustand}", objs)
            lo = np.min([np.min([tuple(o.matrix_world @ v.co) for v in o.data.vertices], axis=0) for o in objs], axis=0)
            hi = np.max([np.max([tuple(o.matrix_world @ v.co) for v in o.data.vertices], axis=0) for o in objs], axis=0)
            print(f"MASS kiste_{name}_{zustand} breite {hi[0]-lo[0]:.3f} tiefe {hi[1]-lo[1]:.3f} hoehe {hi[2]-lo[2]:.3f} "
                  f"dreiecke {sum(len(o.data.polygons) for o in objs)} farben {len(np.unique(atlas.reshape(-1, 3), axis=0))}")


if __name__ == "__main__":
    main()
