"""Eigene gotische Schrift fuer Silver & Ash: Versalien, gebaut wie mit einer Breitfeder geschrieben.

Jeder Buchstabe ist ein Satz von Federzuegen. Eine flache Feder (schmales Rechteck, fester Winkel) wird entlang eines Pfads
gefuehrt; die Strichstaerke ergibt sich aus der Richtung (senkrechte und fallende Striche dick, Striche entlang der Feder
haarfein). Dazu Rauten als Fuesse und Koepfe (Textura), Haken (Schwabacher) und Haarserife (Lombarde).

Drei Richtungen, jede mit eigenem Namen (STILE):
  "textura"   Eisenschrift: streng, schmal, gebrochen (eckige Boegen), Rautenfuesse und -koepfe
  "schwabach" Gluthand: rund, kraeftig, schwungvolle Haken (Schwabacher)
  "lombarde"  Aschekapitale: gebrochene Versalien, breit, Haarserifen und Zierstriche, gut lesbar auch klein

Alle Masse in Versalhoehen (0 = Oberkante, 1 = Grundlinie, y nach unten). Keine fremde Schrift als Vorlage.

API
  glyph_umriss(zeichen, stil)      -> (Liste konvexer Polygone, Breite)   Umriss eines Buchstabens, linke Tinte bei x = 0
  text_umriss(text, stil)          -> ([(zeichen, [Polygone]), ...], Gesamtbreite)  ganzes Wort mit Laufweite und Kerning
  maske(text, stil, hoehe_px)      -> (Maske 0..1, Grundlinie_px)  Graustufenmaske, Versalhoehe = hoehe_px
  kerning                          Tabelle KERN (Paar -> Zusatzabstand)
Als Skript (Blender oder Python mit numpy):
  blender -b --python tools/steam/schrift.py -- <ordner> [--text "SILVER & ASH"]    schreibt Probebloetter je Richtung
"""

import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import logo as lg  # noqa: E402  (nur Huelle und Fuellen)

# ---------------------------------------------------------------------------------------------------------------
# Stile
# ---------------------------------------------------------------------------------------------------------------
STILE = {
    "textura": dict(phi=38, a=0.078, b=0.012, ah=0.028, bh=0.012, rund=0, wk=0.82, spur=0.085, fuss="raute",
                    zier=None, schw=1.0, leer=0.42),
    "schwabach": dict(phi=31, a=0.082, b=0.013, ah=0.030, bh=0.013, rund=1, wk=1.04, spur=0.10, fuss=None,
                      zier="haken", schw=1.12, leer=0.46),
    "lombarde": dict(phi=35, a=0.088, b=0.014, ah=0.032, bh=0.014, rund=1, wk=1.22, spur=0.10, fuss=None,
                     zier="serife", schw=1.0, leer=0.50),
    # Echte Fraktur (S2): gemischte Schreibung, Kleinbuchstaben mit x-Hoehe, gebrochene Boegen, Quadrangel-Rauten
    "fraktur": dict(phi=40, a=0.062, b=0.015, ah=0.028, bh=0.012, kante=0.70, rund=0, wk=0.84, spur=0.075, fuss="raute",
                    zier=None, schw=1.0, leer=0.40, gemischt=True, xt=0.42, rh=0.056, capk=1.22),
    # Fraktur S3: schmal, dicht, sehr feine Haarstriche, gegabelte Oberlaengen, Napf links gebrochen / rechts rund
    "fraktur3": dict(phi=40, a=0.060, b=0.008, ah=0.021, bh=0.006, kante=0.70, rund=0, wk=1.0, spur=0.040, fuss="raute",
                     zier=None, schw=1.0, leer=0.26, gemischt=True, v3=True, xt=0.42, rh=0.050, capk=1.12),
    # Lombarde S4: runde Unzialformen, Schwellzuege, glatte Boegen
    "lombarde4": dict(phi=32, a=0.062, b=0.012, ah=0.028, bh=0.011, rund=2, wk=1.0, spur=0.075, fuss=None,
                      zier=None, schw=1.0, leer=0.44, v4=True),
}

# Zusatzabstand zwischen Paaren (negativ = naeher). Gilt in Versalhoehen.
KERN = {("A", "V"): -0.07, ("V", "A"): -0.07, ("L", "V"): -0.08, ("A", "S"): -0.02, ("R", "A"): -0.02,
        ("V", "E"): -0.03, ("A", "T"): -0.07, ("T", "A"): -0.07, ("L", "T"): -0.08, ("A", "W"): -0.06, ("W", "A"): -0.06,
        ("L", "Y"): -0.08, ("Y", "A"): -0.07, ("P", "A"): -0.06, ("F", "A"): -0.06, ("E", "R"): -0.01, ("S", "I"): 0.0}


# ---------------------------------------------------------------------------------------------------------------
# Buchstaben: (Breite, [Federzug, ...]); Federzug = (art, Punkte, marken). x 0..1 der Breite, y 0..1 der Versalhoehe.
#   art "s" Stamm (breite Feder; bekommt je Stil Rauten, Haken oder Serifen), "b" breite Feder, "h" Haarstrich
#   marken "f" Fussraute am letzten Punkt, "k" Kopfraute am ersten Punkt
# ---------------------------------------------------------------------------------------------------------------
def S(x, y0=0.0, y1=1.0):
    return ("s", [(x, y0), (x, y1)], "")


def B(pts, m=""):
    return ("b", pts, m)


def H(pts):
    return ("h", pts, "")


# Bogen eines Napfes als eckiger Zug; die Glaettung je Stil macht daraus Rundungen
def _bowl(top, bot, x0, x1, rx):
    return [(x0, top), (x1 - rx, top), (x1, top + (bot - top) * 0.22), (x1, bot - (bot - top) * 0.22), (x1 - rx, bot), (x0, bot)]


LETTERS = {
    "A": (0.92, [B([(0.03, 1.0), (0.47, 0.0)], "f"), B([(0.47, 0.0), (0.97, 1.0)], "fk"), H([(0.20, 0.66), (0.80, 0.62)])]),
    "B": (0.74, [S(0.10), B(_bowl(0.0, 0.47, 0.10, 0.84, 0.22)), B(_bowl(0.47, 1.0, 0.10, 0.94, 0.26))]),
    "C": (0.72, [B([(0.94, 0.16), (0.70, 0.0), (0.38, 0.0), (0.08, 0.18), (0.08, 0.82), (0.38, 1.0), (0.70, 1.0), (0.94, 0.84)], "kf")]),
    "D": (0.80, [S(0.10), B([(0.10, 0.0), (0.50, 0.0), (0.92, 0.24), (0.92, 0.76), (0.50, 1.0), (0.10, 1.0)])]),
    "E": (0.64, [S(0.10), B([(0.10, 0.0), (0.66, 0.0), (0.92, 0.15)]), H([(0.10, 0.50), (0.66, 0.47)]),
                 B([(0.10, 1.0), (0.66, 1.0), (0.94, 0.84)])]),
    "F": (0.60, [S(0.10), B([(0.10, 0.0), (0.66, 0.0), (0.92, 0.15)]), H([(0.10, 0.52), (0.70, 0.49)])]),
    "G": (0.80, [B([(0.94, 0.16), (0.70, 0.0), (0.38, 0.0), (0.08, 0.18), (0.08, 0.82), (0.38, 1.0), (0.72, 1.0),
                    (0.93, 0.84), (0.93, 0.52), (0.55, 0.52)], "k")]),
    "H": (0.82, [S(0.08), S(0.92), H([(0.08, 0.50), (0.92, 0.46)])]),
    "I": (0.20, [S(0.50)]),
    "J": (0.52, [B([(0.72, 0.0), (0.72, 0.78), (0.54, 1.0), (0.24, 1.0), (0.06, 0.84)], "k")]),
    "K": (0.80, [S(0.08), H([(0.10, 0.60), (0.96, 0.0)]), B([(0.38, 0.38), (0.96, 1.0)], "f")]),
    "L": (0.64, [S(0.10), B([(0.10, 1.0), (0.72, 1.0), (0.96, 0.84)])]),
    "M": (1.08, [S(0.07), S(0.93), B([(0.07, 0.0), (0.50, 0.80)]), B([(0.50, 0.80), (0.93, 0.0)])]),
    "N": (0.86, [S(0.09), S(0.91), B([(0.09, 0.0), (0.91, 1.0)])]),
    "O": (0.84, [B([(0.34, 0.0), (0.66, 0.0), (0.93, 0.22), (0.93, 0.78), (0.66, 1.0), (0.34, 1.0), (0.07, 0.78),
                    (0.07, 0.22), (0.34, 0.0)])]),
    "P": (0.68, [S(0.10), B(_bowl(0.0, 0.55, 0.10, 0.90, 0.24))]),
    "Q": (0.84, [B([(0.34, 0.0), (0.66, 0.0), (0.93, 0.22), (0.93, 0.78), (0.66, 1.0), (0.34, 1.0), (0.07, 0.78),
                    (0.07, 0.22), (0.34, 0.0)]), B([(0.55, 0.74), (0.97, 1.0)], "f")]),
    "R": (0.76, [S(0.10), B(_bowl(0.0, 0.54, 0.10, 0.88, 0.24)), B([(0.46, 0.54), (0.96, 1.0)], "f")]),
    "S": (0.64, [B([(0.90, 0.18), (0.68, 0.0), (0.34, 0.0), (0.12, 0.16), (0.12, 0.36), (0.40, 0.50), (0.70, 0.58),
                    (0.90, 0.72), (0.90, 0.88), (0.68, 1.0), (0.34, 1.0), (0.08, 0.80)], "kf")]),
    "T": (0.74, [B([(0.05, 0.16), (0.05, 0.0), (0.95, 0.0), (0.95, 0.16)]), S(0.50, 0.0, 1.0)]),
    "U": (0.82, [B([(0.10, 0.0), (0.10, 0.68), (0.28, 0.94), (0.54, 1.0), (0.80, 0.92)], "k"), S(0.90)]),
    "V": (0.92, [B([(0.03, 0.0), (0.50, 1.0)], "kf"), B([(0.50, 1.0), (0.97, 0.0)], "k")]),
    "W": (1.38, [B([(0.02, 0.0), (0.26, 1.0)], "k"), B([(0.26, 1.0), (0.50, 0.10)]), B([(0.50, 0.10), (0.74, 1.0)]),
                 B([(0.74, 1.0), (0.98, 0.0)], "k")]),
    "X": (0.88, [B([(0.05, 0.0), (0.95, 1.0)], "kf"), B([(0.05, 1.0), (0.95, 0.0)], "kf")]),
    "Y": (0.88, [B([(0.05, 0.0), (0.50, 0.52)], "k"), B([(0.95, 0.0), (0.50, 0.52)], "k"), S(0.50, 0.50, 1.0)]),
    "Z": (0.76, [B([(0.06, 0.12), (0.06, 0.0), (0.92, 0.0)]), H([(0.92, 0.02), (0.08, 0.98)]),
                 B([(0.06, 1.0), (0.94, 1.0), (0.94, 0.86)])]),
    "&": (0.96, [B([(0.92, 1.0), (0.64, 0.66), (0.30, 0.34), (0.27, 0.14), (0.44, 0.0), (0.60, 0.10), (0.56, 0.30),
                    (0.22, 0.56), (0.07, 0.78), (0.22, 0.96), (0.50, 1.0), (0.78, 0.86), (0.90, 0.62)], "f")]),
    # Ziffern und Strich fuer Datumszeilen (Trailer-GIFs, #958); nur die bisher gebrauchten
    "0": (0.70, [B([(0.34, 0.0), (0.66, 0.0), (0.90, 0.22), (0.90, 0.78), (0.66, 1.0), (0.34, 1.0), (0.10, 0.78),
                    (0.10, 0.22), (0.34, 0.0)])]),
    "2": (0.66, [B([(0.10, 0.18), (0.32, 0.0), (0.68, 0.0), (0.90, 0.18), (0.88, 0.36), (0.10, 1.0), (0.92, 1.0),
                    (0.92, 0.86)], "k")]),
    "7": (0.66, [B([(0.06, 0.14), (0.06, 0.0), (0.92, 0.0), (0.36, 1.0)], "f")]),
    "-": (0.40, [B([(0.08, 0.53), (0.92, 0.49)])]),
    "1": (0.40, [B([(0.10, 0.22), (0.66, 0.0), (0.66, 1.0)], "f")]),
    "3": (0.64, [B([(0.10, 0.12), (0.34, 0.0), (0.70, 0.0), (0.88, 0.16), (0.88, 0.34), (0.46, 0.48), (0.74, 0.54),
                    (0.92, 0.70), (0.92, 0.84), (0.70, 1.0), (0.34, 1.0), (0.08, 0.86)], "k")]),
    "4": (0.72, [B([(0.68, 0.0), (0.06, 0.68), (0.96, 0.66)]), S(0.68)]),
    "5": (0.66, [B([(0.86, 0.0), (0.18, 0.0), (0.14, 0.46), (0.64, 0.42), (0.90, 0.60), (0.90, 0.82), (0.66, 1.0),
                    (0.32, 1.0), (0.08, 0.86)], "f")]),
    "6": (0.68, [B([(0.80, 0.02), (0.42, 0.14), (0.14, 0.42), (0.10, 0.76), (0.34, 1.0), (0.66, 1.0), (0.90, 0.80),
                    (0.90, 0.64), (0.66, 0.48), (0.34, 0.50), (0.12, 0.66)])]),
    "8": (0.66, [B([(0.34, 0.0), (0.66, 0.0), (0.84, 0.14), (0.84, 0.32), (0.64, 0.47), (0.36, 0.47), (0.16, 0.32),
                    (0.16, 0.14), (0.34, 0.0)]),
                 B([(0.36, 0.47), (0.08, 0.64), (0.08, 0.86), (0.32, 1.0), (0.68, 1.0), (0.92, 0.86), (0.92, 0.64),
                    (0.64, 0.47)])]),
    "9": (0.68, [B([(0.20, 0.98), (0.58, 0.86), (0.86, 0.58), (0.90, 0.24), (0.66, 0.0), (0.34, 0.0), (0.10, 0.20),
                    (0.10, 0.36), (0.34, 0.52), (0.66, 0.50), (0.88, 0.34)])]),
    ".": (0.22, [B([(0.30, 0.92), (0.70, 1.0)])]),
}

# ---------------------------------------------------------------------------------------------------------------
# Fraktur (S2). Kleinbuchstaben in x-Hoehen-Einheiten u: 0 = Oberkante x-Hoehe, 1 = Grundlinie, ASC / DESC = Ober- und
# Unterlaenge. x in Versalhoehen. Grundformen: S Stamm (Kopf k / Fuss f: "d" Raute, "a" Fahne), B breite Feder,
# H Haarfeder, D Raute (x, u, Groesse). Boegen sind gebrochene Sechsecke (Brechpunkte), nie gerundet.
# ---------------------------------------------------------------------------------------------------------------
ASC, DESC = -0.80, 1.78


def _hex(x0, x1, u0=0.0, u1=1.0):
    mx, k = (x0 + x1) / 2, (u1 - u0) * 0.25
    return [(x0, u0 + k), (mx, u0), (x1, u0 + k), (x1, u1 - k), (mx, u1), (x0, u1 - k), (x0, u0 + k)]


def _arch(x0, x1):
    return ("B", [(x0, 0.32), (x1 - 0.02, 0.0)])


KLEIN = {
    "i": [("S", .10, 0, 1, "d", "d"), ("D", .10, -0.62, 0.62)],
    "j": [("S", .22, 0, 1.55, "d", ""), ("B", [(.22, 1.55), (.10, 1.78), (-.02, 1.64)]), ("D", .22, -0.62, 0.62),
          ("D", -.02, 1.62, 0.7)],
    "l": [("S", .10, ASC, 1, "a", "d")],
    "t": [("S", .22, -0.40, 1, "", "d"), ("H", [(.02, .14), (.44, .02)])],
    "f": [("S", .24, ASC + 0.12, 1, "", "d"), ("B", [(.24, ASC + 0.16), (.34, ASC + 0.02), (.50, ASC + 0.16)]),
          ("D", .50, ASC + 0.20, 0.7), ("H", [(.04, .14), (.46, .02)])],
    "n": [("S", .10, 0, 1, "d", "d"), _arch(.10, .42), ("S", .42, 0, 1, "", "d")],
    "m": [("S", .10, 0, 1, "d", "d"), _arch(.10, .42), ("S", .42, 0, 1, "", "d"), _arch(.42, .74), ("S", .74, 0, 1, "", "d")],
    "h": [("S", .10, ASC, 1, "a", "d"), _arch(.10, .42), ("S", .42, 0, 1, "", "d")],
    "r": [("S", .10, 0, 1, "d", "d"), ("B", [(.10, .32), (.34, .02), (.42, .26)]), ("D", .42, .26, 0.8)],
    "u": [("S", .10, 0, .82, "d", ""), ("B", [(.10, .80), (.26, 1.0), (.44, .80)]), ("S", .44, 0, 1, "d", "d")],
    "v": [("B", [(.10, .04), (.30, 1.0), (.52, .12)]), ("D", .10, .06, 0.8), ("D", .54, .12, 0.8)],
    "w": [("B", [(.10, .04), (.26, 1.0), (.46, .14), (.62, 1.0), (.84, .12)]), ("D", .10, .06, 0.8), ("D", .86, .12, 0.8)],
    "x": [("B", [(.08, .0), (.42, 1.0)]), ("B", [(.12, 1.0), (.42, .05)]), ("D", .08, .05, 0.8), ("D", .44, .08, 0.8)],
    "y": [("B", [(.10, .04), (.30, .92)]), ("B", [(.54, .06), (.38, .86), (.26, 1.30), (.08, 1.78)]), ("D", .10, .06, 0.8),
          ("D", .56, .08, 0.8), ("D", .08, 1.74, 0.7)],
    "z": [("B", [(.04, .14), (.12, .0), (.44, .05)]), ("B", [(.42, .08), (.10, .94)]), ("B", [(.08, .94), (.20, 1.0), (.46, .88)])],
    "o": [("B", _hex(.10, .42))],
    "c": [("B", [(.44, .20), (.27, .0), (.10, .25), (.10, .75), (.27, 1.0), (.44, .82)]), ("D", .44, .20, 0.7)],
    "e": [("B", [(.43, .52), (.43, .25), (.27, .0), (.10, .25), (.10, .75), (.27, 1.0), (.44, .84)]),
          ("H", [(.11, .52), (.43, .50)])],
    "a": [("B", _hex(.10, .42)), ("S", .42, 0, 1, "", "d")],
    "d": [("B", _hex(.10, .42)), ("S", .42, ASC, 1, "a", "d")],
    "b": [("S", .10, ASC, 1, "a", ""), ("B", _hex(.10, .42))],
    "p": [("S", .10, 0, DESC, "d", ""), ("B", _hex(.10, .42))],
    "q": [("B", _hex(.10, .42)), ("S", .42, 0, DESC, "", "")],
    "g": [("B", _hex(.10, .42)), ("S", .42, 0, 1.45, "", ""),
          ("B", [(.42, 1.45), (.30, 1.74), (.10, 1.80), (.04, 1.62)]), ("D", .04, 1.62, 0.7)],
    "k": [("S", .10, ASC, 1, "a", "d"), ("B", [(.14, .66), (.44, .04)]), ("D", .46, .08, 0.8),
          ("B", [(.26, .40), (.46, .94)]), ("D", .46, .94, 0.8)],
    "s": [("B", [(.38, .14), (.26, .0), (.12, .16), (.16, .40), (.36, .56), (.40, .80), (.26, 1.0), (.08, .86)]),
          ("D", .38, .14, 0.7), ("D", .08, .84, 0.7)],
}

# Grosse Fraktur-Buchstaben, y 0..1 der Versalhoehe (darf darueber hinaus schwingen)
GROSS_F = {
    "S": (0.84, [("b", [(0.82, 0.22), (0.62, 0.02), (0.34, 0.02), (0.14, 0.20), (0.16, 0.42), (0.40, 0.52), (0.70, 0.60),
                        (0.86, 0.78), (0.72, 0.96), (0.42, 0.99), (0.20, 0.86)], ""),
                 ("d", [(0.82, 0.22)], 0.9), ("d", [(0.20, 0.86)], 0.8)]),
    "A": (0.96, [("h", [(0.10, 0.34), (0.50, 0.0)], ""), ("b", [(0.50, 0.0), (0.88, 1.0)], ""), ("d", [(0.88, 0.94)], 1.0),
                 ("b", [(0.14, 0.34), (0.06, 0.62), (0.14, 0.86), (0.32, 1.0), (0.48, 0.96)], ""),
                 ("h", [(0.10, 0.62), (0.70, 0.64)], ""), ("h", [(0.50, 0.0), (0.66, -0.10), (0.82, 0.0)], ""),
                 ("d", [(0.82, 0.0)], 0.7)]),
    # Fraktur-&: Schlaufe oben, geschwungener Schaft, Rautenenden
    "&": (0.98, [("b", [(0.92, 1.0), (0.62, 0.66), (0.30, 0.36), (0.26, 0.14), (0.44, 0.0), (0.62, 0.10), (0.56, 0.32),
                        (0.22, 0.58), (0.07, 0.78), (0.22, 0.96), (0.50, 1.0), (0.78, 0.88), (0.90, 0.64)], ""),
                 ("d", [(0.92, 0.95)], 1.0), ("d", [(0.91, 0.62)], 0.85), ("d", [(0.62, 0.10)], 0.8)]),
}

# ---------------------------------------------------------------------------------------------------------------
# Fraktur S3 (nach Referenzstudie, siehe design/proben/steam/schrift-3/merkmale.md)
# Schmal und dicht: Abstand Stamm-Stamm ~ 1,9 Stammbreiten, Innenraum ~ Stammbreite. Napf: links gebrochen (Facetten),
# rechts rund (nur eine Seite gebrochen). Oberlaengen b, h, k, l gegabelt. Haarstriche sehr fein (ah, bh).
# Eintraege: ("S", x, u0, u1, kopf, fuss) kopf "d" Raute / "a" Fahne / "g" Gabel; fuss "d" Raute
#           ("B", pts[, glatt]) breite Feder (Punkte (x, u) oder (x, u, massstab)); ("H", pts) Haarfeder; ("D", x, u, groesse)
# ---------------------------------------------------------------------------------------------------------------
P3 = 0.19  # Abstand Stammmitte zu Stammmitte


def _napf(xl, xr, links=True, rechts=True):
    """Napf der Fraktur: linke Seite Facetten, rechte Seite rund; fehlt eine Seite, steht dort der Stamm."""
    xm = (xl + xr) / 2
    out = []
    if links:
        out.append(("B", [(xl + .02, .20), (xl, .34), (xl, .72), (xl + .07, 1.0)]))
    out.append(("H", [(xl + .02 if links else xl, .24), (xm - .01, .0)]))
    if rechts:
        out.append(("B", [(xm - .01, .0), (xr - .02, .12), (xr, .38), (xr, .66), (xr - .03, .90), (xm, 1.0)], 2))
    elif links:
        out.append(("H", [(xm - .01, .0), (xr - .03, .02)]))
    return out


def _schulter(x1, x2):
    """Bogen von n, m, h: Haarstrich steigt auf, dann kurzer dicker Abstrich in den naechsten Stamm."""
    return [("H", [(x1, .30), (x1 + .06, .0)]), ("B", [(x1 + .06, .0), (x2, .20)])]


KLEIN3 = {
    "i": [("S", .06, 0, 1, "d", "d"), ("D", .06, -0.62, 0.62)],
    "j": [("S", .08, 0, 1.52, "d", ""), ("B", [(.08, 1.52), (.04, 1.74), (-.06, 1.68)]), ("D", .08, -0.62, 0.62),
          ("D", -.06, 1.66, 0.7)],
    "l": [("S", .06, ASC, 1, "g", "d")],
    "t": [("S", .10, -0.38, 1, "", "d"), ("B", [(-.04, .11), (.24, .05)])],
    "f": [("S", .10, ASC + 0.10, 1, "", "d"), ("B", [(.10, ASC + .16), (.18, ASC + .02), (.34, ASC + .14)]),
          ("D", .34, ASC + .18, 0.7), ("B", [(-.04, .11), (.26, .05)])],
    "n": [("S", .06, 0, 1, "d", "d"), *_schulter(.06, .06 + P3), ("S", .06 + P3, .12, 1, "", "d")],
    "m": [("S", .06, 0, 1, "d", "d"), *_schulter(.06, .06 + P3), ("S", .06 + P3, .12, 1, "", "d"),
          *_schulter(.06 + P3, .06 + 2 * P3), ("S", .06 + 2 * P3, .12, 1, "", "d")],
    "h": [("S", .06, ASC, 1, "g", "d"), *_schulter(.06, .06 + P3), ("S", .06 + P3, .12, 1, "", "d")],
    "r": [("S", .06, 0, 1, "d", "d"), ("H", [(.06, .30), (.17, .02)]), ("B", [(.17, .02), (.27, .10), (.30, .26)]),
          ("D", .30, .30, 0.8)],
    "u": [("S", .06, 0, .86, "d", ""), ("B", [(.06, .84), (.14, 1.0), (.22, .96)]), ("H", [(.22, .96), (.06 + P3, .86)]),
          ("S", .06 + P3, 0, 1, "d", "d")],
    "v": [("S", .06, 0, .84, "d", ""), ("B", [(.06, .82), (.14, .98), (.24, 1.0)]), ("B", [(.24, 1.0), (.30, .84), (.31, .20)]),
          ("D", .31, .16, 0.9)],
    "w": [("S", .06, 0, .84, "d", ""), ("B", [(.06, .82), (.14, .98), (.24, 1.0)]), ("B", [(.24, 1.0), (.29, .84), (.30, .20)]),
          ("B", [(.30, .14), (.30, .84), (.38, .98), (.48, 1.0)]), ("B", [(.48, 1.0), (.54, .84), (.55, .20)]), ("D", .55, .16, 0.9)],
    "x": [("B", [(.04, .0), (.30, 1.0)]), ("H", [(.32, .02), (.04, 1.0)]), ("D", .04, .05, 0.8), ("D", .34, .06, 0.8)],
    "y": [("S", .06, 0, .78, "d", ""), ("B", [(.06, .76), (.14, .96), (.26, .98)]), ("B", [(.34, .10), (.30, .90), (.22, 1.34), (.04, 1.78)]),
          ("D", .35, .10, 0.8), ("D", .04, 1.74, 0.7)],
    "z": [("B", [(.02, .12), (.08, .0), (.30, .04)]), ("B", [(.30, .10), (.04, .94)]), ("B", [(.04, .94), (.14, 1.0), (.32, .90)])],
    "o": [*_napf(.06, .06 + P3)],
    "c": [("B", [(.30, .22), (.22, .0), (.06, .22), (.06, .74), (.20, 1.0), (.32, .86)], 1), ("D", .31, .20, 0.7)],
    "e": [("B", [(.28, .46), (.26, .20), (.18, .0), (.06, .22), (.06, .74), (.18, 1.0), (.32, .88)], 1),
          ("H", [(.07, .48), (.28, .46)])],
    "a": [*_napf(.06, .06 + P3, rechts=False), ("S", .06 + P3, .12, 1, "", "d")],
    "d": [*_napf(.06, .06 + P3, rechts=False), ("S", .06 + P3, ASC, 1, "a", "d")],
    "b": [("S", .06, ASC, 1, "g", ""), *_napf(.06, .06 + P3, links=False)],
    "p": [("S", .06, 0, DESC, "d", "d"), *_napf(.06, .06 + P3, links=False)],
    "q": [*_napf(.06, .06 + P3, rechts=False), ("S", .06 + P3, .12, DESC, "", "d")],
    "g": [*_napf(.06, .06 + P3, rechts=False), ("S", .06 + P3, .12, 1.46, "", ""),
          ("B", [(.06 + P3, 1.46), (.16, 1.76), (.04, 1.78), (-.02, 1.62)]), ("D", -.02, 1.60, 0.7)],
    "k": [("S", .06, ASC, 1, "g", "d"), ("H", [(.08, .62), (.30, .04)]), ("D", .32, .08, 0.8),
          ("B", [(.18, .36), (.34, .92)]), ("D", .34, .94, 0.8)],
    "s": [("B", [(.26, .16), (.18, .0), (.08, .14), (.10, .38), (.24, .54), (.28, .80), (.18, 1.0), (.04, .86)], 1),
          ("D", .27, .16, 0.7), ("D", .04, .84, 0.7)],
}

# Grosse Buchstaben (Versalhoehe 1). Art "c" = geglaetteter Zug, dritter Wert = Federmassstab (Schwellzug).
GROSS_F3 = {
    # S: Bauch geschwollen, oben Haken mit Raute, unten Schleife; Rüssel: Haarstrich oben links ausschwingend
    "S": (0.78, [("c", [(0.78, 0.20, 0.45), (0.64, 0.03, 0.8), (0.38, 0.0, 1.15), (0.18, 0.14, 1.3), (0.20, 0.34, 1.35),
                        (0.44, 0.48, 1.3), (0.66, 0.60, 1.3), (0.76, 0.78, 1.3), (0.64, 0.95, 1.1), (0.40, 1.0, 0.8),
                        (0.20, 0.92, 0.5)], ""),
                 ("d", [(0.78, 0.19)], 0.85), ("d", [(0.18, 0.90)], 0.8)]),
    # A (Fraktur): grosser Napf links als Schwellzug, rechter Stamm, Haarstrich-Schlaufe oben mit Rüssel nach rechts
    "A": (0.86, [("c", [(0.50, 0.06, 0.5), (0.30, 0.14, 1.0), (0.14, 0.40, 1.25), (0.14, 0.68, 1.3), (0.26, 0.92, 1.1),
                        (0.46, 0.98, 0.7)], ""),
                 ("b", [(0.72, 0.10), (0.72, 0.94)], ""), ("d", [(0.72, 0.96)], 0.9),
                 ("h", [(0.46, 0.98), (0.60, 0.82), (0.72, 0.70)], ""),
                 ("h", [(0.50, 0.06), (0.60, -0.04), (0.72, 0.08)], ""), ("d", [(0.72, 0.08)], 1.0)]),
    "&": (0.86, [("c", [(0.84, 1.0, 0.5), (0.58, 0.66, 1.1), (0.28, 0.36, 1.2), (0.24, 0.14, 1.0), (0.40, 0.0, 0.9),
                        (0.56, 0.10, 0.9), (0.52, 0.30, 1.1), (0.22, 0.56, 1.25), (0.06, 0.78, 1.3), (0.20, 0.96, 1.1),
                        (0.46, 1.0, 0.8), (0.70, 0.86, 0.7), (0.82, 0.62, 0.5)], ""),
                 ("d", [(0.85, 0.99)], 0.8), ("d", [(0.82, 0.60)], 0.75), ("d", [(0.56, 0.08)], 0.7)]),
}

# ---------------------------------------------------------------------------------------------------------------
# Federfuehrung
# ---------------------------------------------------------------------------------------------------------------
# ---------------------------------------------------------------------------------------------------------------
# Lombarde S4 (Stil "lombarde4"): runde Unzialformen, Schwellzuege mit duennen Enden, Haarlinien schliessen C und E,
# Dornen an den Baeuchen. Alle Zuege sind (x, y, Federmassstab)-Punktfolgen; Boegen entstehen aus Ellipsen (_bg),
# dadurch sind sie glatt und nicht eckig. Arten: "c" Schwellzug, "h" Haarstrich, "t" Dorn (Dreieck), "d" Raute.
# ---------------------------------------------------------------------------------------------------------------
def _bg(cx, cy, rx, ry, a0, a1, n=18, s0=0.35, s1=0.35, sm=1.0, prof=None):
    """Ellipsenbogen von Winkel a0 nach a1 (Grad, 0 = rechts, 90 = oben). Massstab: Enden s0/s1, Bauch + sm (oder prof(t, winkel))."""
    out = []
    for i in range(n + 1):
        t = i / n
        ang = a0 + (a1 - a0) * t
        r = math.radians(ang)
        s = prof(t, ang) if prof else (1 - t) * s0 + t * s1 + sm * math.sin(math.pi * t)
        out.append((cx + rx * math.cos(r), cy - ry * math.sin(r), s))
    return out


def _c(pts):
    return ("c", pts, "")


def _hl(pts):
    return ("h", pts, "")


def _dorn(pts):
    return ("t", pts, "")


def _stamm(x, y0=0.0, y1=1.0, s=1.0):
    return _c([(x, y0, s * 1.25), (x, (y0 + y1) / 2, s * 1.45), (x, y1, s * 1.25)])


def _ser(x, y, w=0.15):
    """Plattenserife an einem Stammende (oben y < 0.5, unten sonst); Breite absolut in Versalhoehen."""
    return ("r", [(x, y, 0.12 if w >= 0.1 else 0.085)], "")


def _rund(t, ang):  # Schwellung an den senkrechten Seiten einer Ellipse, duenn oben und unten
    return 0.42 + 0.95 * math.cos(math.radians(ang)) ** 2


LOMB4 = {
    "A": (0.96, [_c([(0.05, 1.0, 0.45), (0.18, 0.62, 0.5), (0.34, 0.22, 0.6), (0.52, 0.03, 0.8), (0.68, 0.2, 1.1),
                     (0.80, 0.6, 1.35), (0.93, 1.0, 1.05)]),
                 _hl([(0.20, 0.68), (0.50, 0.62), (0.82, 0.68)]), _ser(0.05, 0.98, 0.10), _ser(0.93, 0.98, 0.14)]),
    "B": (0.74, [_stamm(0.14, 0.0, 1.0, 1.0), _ser(0.14, 0.02), _ser(0.14, 0.98),
                 _c([(0.14, 0.04, 0.8), (0.28, 0.03, 0.7)] + _bg(0.44, 0.26, 0.33, 0.23, 90, -90, 14, 0.7, 0.6, 0.8)
                    + [(0.14, 0.49, 0.7)]),
                 _c([(0.14, 0.50, 0.8), (0.30, 0.49, 0.7)] + _bg(0.46, 0.745, 0.38, 0.25, 90, -90, 14, 0.7, 0.6, 0.9)
                    + [(0.14, 0.99, 0.7)])]),
    "C": (0.78, [_c(_bg(0.50, 0.50, 0.42, 0.49, 52, 308, 22, 0.28, 0.3, 1.15)),
                 _hl([(0.725, 0.12), (0.86, 0.22), (0.90, 0.36), (0.86, 0.46)]),
                 _dorn([(0.05, 0.42), (-0.07, 0.50), (0.05, 0.58)])]),
    "D": (0.82, [_stamm(0.14), _ser(0.14, 0.02), _ser(0.14, 0.98),
                 _c([(0.14, 0.03, 0.8), (0.30, 0.03, 0.7)] + _bg(0.40, 0.50, 0.44, 0.47, 90, -90, 20, 0.7, 0.7, 0.75)
                    + [(0.14, 0.97, 0.7)]), _dorn([(0.84, 0.42), (0.96, 0.50), (0.84, 0.58)])]),
    "E": (0.74, [_c(_bg(0.48, 0.50, 0.40, 0.49, 52, 308, 22, 0.28, 0.3, 1.15)),
                 _hl([(0.14, 0.50), (0.46, 0.47), (0.72, 0.50)]),
                 _hl([(0.70, 0.13), (0.83, 0.21), (0.86, 0.34), (0.76, 0.47)]),
                 _dorn([(0.05, 0.42), (-0.07, 0.50), (0.05, 0.58)])]),
    "F": (0.62, [_stamm(0.14), _ser(0.14, 0.98),
                 _c([(0.14, 0.05, 0.8), (0.40, 0.03, 0.8), (0.66, 0.05, 0.6), (0.84, 0.12, 0.4), (0.90, 0.26, 0.3)]),
                 _hl([(0.14, 0.52), (0.40, 0.49), (0.66, 0.52)])]),
    "G": (0.80, [_c(_bg(0.50, 0.50, 0.42, 0.49, 52, 335, 24, 0.28, 0.5, 1.15)),
                 _c([(0.90, 0.50, 0.7), (0.90, 0.72, 1.0), (0.80, 0.92, 0.8)]), _hl([(0.52, 0.52), (0.72, 0.50), (0.92, 0.52)]),
                 _hl([(0.725, 0.12), (0.84, 0.22), (0.88, 0.32)]), _dorn([(0.05, 0.42), (-0.07, 0.50), (0.05, 0.58)])]),
    "H": (0.86, [_stamm(0.12), _stamm(0.88), _ser(0.12, 0.02, 0.16), _ser(0.12, 0.98, 0.16), _ser(0.88, 0.02, 0.16),
                 _ser(0.88, 0.98, 0.16),
                 _c([(0.12, 0.58, 0.4), (0.26, 0.45, 0.8), (0.50, 0.40, 1.1), (0.74, 0.45, 0.8), (0.88, 0.57, 0.4)])]),
    "I": (0.34, [_stamm(0.50, 0.0, 1.0, 1.0), _ser(0.50, 0.02, 0.17), _ser(0.50, 0.98, 0.17)]),
    "J": (0.56, [_c([(0.68, 0.03, 0.9), (0.68, 0.55, 1.25), (0.56, 0.85, 1.1), (0.38, 0.97, 0.8), (0.20, 0.93, 0.5),
                     (0.10, 0.80, 0.3)]), _ser(0.68, 0.02, 0.18)]),
    "K": (0.80, [_stamm(0.12), _ser(0.12, 0.02, 0.16), _ser(0.12, 0.98, 0.16),
                 _hl([(0.16, 0.60), (0.50, 0.30), (0.86, 0.03)]),
                 _c([(0.38, 0.40, 0.5), (0.56, 0.68, 1.1), (0.78, 0.92, 1.1), (0.92, 0.99, 0.6)])]),
    "L": (0.66, [_stamm(0.17), _ser(0.17, 0.02, 0.16),
                 _c([(0.17, 0.96, 0.9), (0.40, 0.995, 0.8), (0.66, 0.98, 0.6), (0.84, 0.90, 0.4), (0.92, 0.76, 0.3)])]),
    "M": (1.12, [_stamm(0.08, 0.0, 1.0, 1.0), _ser(0.08, 0.02, 0.15), _ser(0.08, 0.98, 0.15), _stamm(0.92, 0.0, 1.0, 1.0),
                 _ser(0.92, 0.98, 0.15), _c([(0.08, 0.30, 0.5)] + _bg(0.30, 0.34, 0.22, 0.30, 160, 20, 12, 0.5, 0.9, 0.5)[2:-2]
                                            + [(0.52, 0.45, 0.9), (0.52, 0.75, 1.2), (0.52, 0.98, 0.9)]),
                 _c([(0.52, 0.40, 0.5)] + _bg(0.72, 0.34, 0.20, 0.30, 160, 20, 12, 0.5, 0.9, 0.5)[2:-2]
                    + [(0.92, 0.40, 0.9)]), _ser(0.52, 0.98, 0.15)]),
    "N": (0.88, [_stamm(0.12), _stamm(0.88), _ser(0.12, 0.02, 0.15), _ser(0.12, 0.98, 0.15), _ser(0.88, 0.02, 0.15),
                 _ser(0.88, 0.98, 0.15), _c([(0.12, 0.05, 0.4), (0.34, 0.30, 0.8), (0.50, 0.52, 1.3), (0.68, 0.76, 0.8),
                                             (0.88, 0.95, 0.4)])]),
    "O": (0.86, [_c(_bg(0.50, 0.50, 0.44, 0.49, 0, 360, 32, prof=_rund)),
                 _dorn([(0.04, 0.42), (-0.07, 0.50), (0.04, 0.58)]), _dorn([(0.96, 0.42), (1.07, 0.50), (0.96, 0.58)])]),
    "P": (0.66, [_stamm(0.14), _ser(0.14, 0.02), _ser(0.14, 0.98),
                 _c([(0.14, 0.04, 0.8), (0.28, 0.03, 0.7)] + _bg(0.44, 0.30, 0.38, 0.27, 90, -90, 14, 0.7, 0.6, 0.9)
                    + [(0.14, 0.57, 0.7)])]),
    "Q": (0.86, [_c(_bg(0.50, 0.50, 0.44, 0.49, 0, 360, 32, prof=_rund)),
                 _c([(0.52, 0.76, 0.4), (0.70, 0.90, 0.8), (0.94, 1.0, 0.9)]),
                 _dorn([(0.04, 0.42), (-0.07, 0.50), (0.04, 0.58)])]),
    "R": (0.76, [_stamm(0.14), _ser(0.14, 0.02), _ser(0.14, 0.98),
                 _c([(0.14, 0.04, 0.8), (0.28, 0.03, 0.7)] + _bg(0.46, 0.29, 0.38, 0.26, 90, -90, 14, 0.7, 0.6, 0.9)
                    + [(0.14, 0.55, 0.7)]),
                 _c([(0.46, 0.55, 0.6), (0.62, 0.76, 1.1), (0.80, 0.94, 1.1), (0.95, 0.99, 0.6)])]),
    "S": (0.66, [_c(_bg(0.50, 0.265, 0.30, 0.235, 28, 270, 16, 0.35, 1.3, 0.2)
                    + _bg(0.50, 0.735, 0.34, 0.255, 90, -152, 16, 1.3, 0.35, 0.2)[1:]),
                 _dorn([(0.74, 0.12), (0.88, 0.10), (0.84, 0.24)]), _dorn([(0.26, 0.90), (0.12, 0.92), (0.16, 0.78)])]),
    "T": (0.76, [_c([(0.04, 0.22, 0.3), (0.12, 0.07, 0.6), (0.50, 0.03, 0.8), (0.88, 0.07, 0.6), (0.96, 0.22, 0.3)]),
                 _stamm(0.50, 0.04, 1.0, 1.0), _ser(0.50, 0.98, 0.17)]),
    "U": (0.84, [_c([(0.10, 0.03, 0.9), (0.10, 0.50, 1.25)] + _bg(0.50, 0.52, 0.40, 0.47, 180, 360, 16, prof=lambda t, a: 1.25 - 0.1 * math.sin(math.pi * t))[1:-1]
                    + [(0.90, 0.52, 1.0), (0.90, 0.75, 0.9)]),
                 _stamm(0.90, 0.03, 0.97, 0.9), _ser(0.10, 0.02, 0.15), _ser(0.90, 0.02, 0.15)]),
    "V": (0.96, [_c([(0.05, 0.03, 0.7), (0.20, 0.34, 1.1), (0.38, 0.74, 1.3), (0.50, 0.99, 1.0)]),
                 _c([(0.50, 0.99, 1.0), (0.66, 0.62, 0.8), (0.82, 0.26, 0.7), (0.95, 0.03, 0.55)])]),
    "W": (1.46, [_c([(0.03, 0.03, 0.7), (0.19, 0.50, 1.2), (0.33, 0.98, 1.0)]),
                 _c([(0.33, 0.98, 1.0), (0.44, 0.50, 0.6), (0.52, 0.12, 0.5)]),
                 _c([(0.52, 0.12, 0.7), (0.64, 0.50, 1.2), (0.74, 0.98, 1.0)]),
                 _c([(0.74, 0.98, 1.0), (0.87, 0.50, 0.6), (0.97, 0.03, 0.4)])]),
    "X": (0.90, [_c([(0.07, 0.03, 0.6), (0.50, 0.50, 1.3), (0.93, 0.97, 0.7)]),
                 _c([(0.93, 0.03, 0.6), (0.50, 0.50, 0.7), (0.07, 0.97, 0.6)])]),
    "Y": (0.90, [_c([(0.06, 0.03, 0.6), (0.28, 0.30, 1.1), (0.50, 0.55, 1.2)]), _c([(0.50, 0.55, 0.7), (0.72, 0.28, 0.7), (0.94, 0.03, 0.55)]),
                 _stamm(0.50, 0.50, 1.0, 1.0), _ser(0.50, 0.98, 0.15)]),
    "Z": (0.78, [_c([(0.06, 0.18, 0.3), (0.12, 0.05, 0.6), (0.50, 0.03, 0.7), (0.90, 0.05, 0.6)]),
                 _hl([(0.88, 0.07), (0.12, 0.93)]),
                 _c([(0.10, 0.97, 0.6), (0.50, 0.99, 0.8), (0.88, 0.95, 0.6), (0.96, 0.80, 0.3)])]),
    "&": (1.0, [_c([(0.88, 0.98, 0.5), (0.70, 0.78, 0.9), (0.50, 0.55, 1.0), (0.34, 0.36, 0.9), (0.30, 0.17, 0.9),
                    (0.42, 0.04, 0.8), (0.56, 0.12, 0.8), (0.54, 0.30, 0.9), (0.36, 0.50, 1.0), (0.16, 0.68, 1.2),
                    (0.10, 0.84, 1.2), (0.20, 0.96, 1.1), (0.42, 0.99, 1.0), (0.62, 0.90, 1.0), (0.80, 0.68, 0.9),
                    (0.92, 0.52, 0.5)]), _ser(0.90, 0.98, 0.10), _dorn([(0.62, 0.08), (0.74, 0.02), (0.72, 0.16)])]),
}

KERN4 = {("S", "I"): -0.01, ("I", "L"): -0.02, ("L", "V"): -0.10, ("V", "E"): -0.05, ("E", "R"): -0.01, ("A", "S"): -0.02,
         ("S", "H"): -0.01, ("L", "T"): -0.08, ("T", "A"): -0.08, ("A", "V"): -0.08, ("V", "A"): -0.08, ("L", "Y"): -0.08,
         ("Y", "A"): -0.07, ("P", "A"): -0.06, ("F", "A"): -0.06, ("R", "A"): -0.02, ("A", "T"): -0.07}


def _feder(cx, cy, a, b, phi, kante=0.0):
    """Eckpunkte der Feder bei (cx, cy): lange Achse nach rechts oben (y nach unten), also (cos, -sin)."""
    c, s = math.cos(math.radians(phi)), math.sin(math.radians(phi))
    dx, dy, nx, ny = a * c, -a * s, b * s, b * c
    if kante > 0:  # Federenden abgeschraegt: keine spitzen Zipfel an Knicken (Fraktur)
        e = 1 - kante
        ex, ey = dx * e, dy * e
        return [(cx + dx + nx * 0.35, cy + dy + ny * 0.35), (cx + ex + nx, cy + ey + ny), (cx - ex + nx, cy - ey + ny),
                (cx - dx + nx * 0.35, cy - dy + ny * 0.35), (cx - dx - nx * 0.35, cy - dy - ny * 0.35),
                (cx - ex - nx, cy - ey - ny), (cx + ex - nx, cy + ey - ny), (cx + dx - nx * 0.35, cy + dy - ny * 0.35)]
    return [(cx + dx + nx, cy + dy + ny), (cx + dx - nx, cy + dy - ny), (cx - dx - nx, cy - dy - ny), (cx - dx + nx, cy - dy + ny)]


def _fuehren(pts, a, b, phi, kante=0.0):
    """Konvexe Polygone einer Feder, die entlang pts gefuehrt wird (Punkte (x, y) oder (x, y, massstab))."""
    ns = [_feder(p[0], p[1], a * (p[2] if len(p) > 2 else 1.0), b, phi, kante) for p in pts]
    if len(ns) == 1:
        return [ns[0]]
    return [lg._huelle(n0 + n1) for n0, n1 in zip(ns[:-1], ns[1:])]


def _chaikin(pts, n):
    """Ecken schneiden: offene Zuege behalten Anfang und Ende, geschlossene (erster = letzter) werden zyklisch geglaettet."""
    geschl = len(pts) > 3 and abs(pts[0][0] - pts[-1][0]) < 1e-9 and abs(pts[0][1] - pts[-1][1]) < 1e-9
    for _ in range(n):
        p = pts[:-1] if geschl else pts
        L = len(p)
        neu = [] if geschl else [p[0]]
        for i in range(L if geschl else L - 1):
            q, r = p[i], p[(i + 1) % L]
            n = min(len(q), len(r))  # auch ein dritter Wert (Federmassstab) wird mitgeglaettet
            neu += [tuple(0.75 * q[i] + 0.25 * r[i] for i in range(n)), tuple(0.25 * q[i] + 0.75 * r[i] for i in range(n))]
        if not geschl:
            neu.append(p[-1])
        else:
            neu.append(neu[0])
        pts = neu
    return pts


def _raute(cx, cy, hw, hh):
    return [(cx - hw, cy), (cx, cy - hh), (cx + hw, cy), (cx, cy + hh)]


def glyph_umriss(zeichen, stil="lombarde"):
    """Umriss eines Buchstabens: (Liste konvexer Polygone, Breite). Die linke Tinte liegt bei x = 0."""
    st = STILE[stil] if isinstance(stil, str) else stil
    if st.get("gemischt"):
        if zeichen.islower():
            return (_klein3 if st.get("v3") else _klein)(zeichen, st)
        st = dict(st)  # grosse Buchstaben der Fraktur: kraeftigere Feder
        for k in ("a", "b"):
            st[k] *= st["capk"]
    tab = GROSS_F3 if st.get("v3") else GROSS_F
    if st.get("v4"):
        w, zuege = LOMB4[zeichen.upper()]
    else:
        w, zuege = tab[zeichen] if st.get("gemischt") and zeichen in tab else LETTERS[zeichen.upper()]
    w *= st["wk"]
    phi, a, b = st["phi"], st["a"], st["b"]
    rs = math.radians(phi)
    m = a * math.sin(rs) + b * math.cos(rs)  # senkrechte Ausdehnung der Feder, damit Ober- und Unterkante sauber liegen

    def abb(p):
        return (p[0] * w, m + p[1] * (1 - 2 * m)) + tuple(p[2:])
    polys = []
    for art, pts, marken in zuege:
        pp = [abb(p) for p in pts]
        if art == "d":
            polys.append(_raute(pp[0][0], pp[0][1], 0.085 * marken, 0.058 * marken))
            continue
        if art == "r":  # Plattenserife, buendig mit Ober- bzw. Unterkante
            x, hw = pp[0][0], pp[0][2]
            y0, y1 = (0.0, 0.034) if pp[0][1] < 0.5 else (0.966, 1.0)
            polys.append([(x - hw, y0), (x + hw, y0), (x + hw, y1), (x - hw, y1)])
            continue
        if art == "t":  # Dorn: Dreieck
            polys.append([p[:2] for p in pp])
            continue
        if art == "h":
            polys += _fuehren(_chaikin(pp, st["rund"]), st["ah"], st["bh"], phi, st.get("kante", 0.0))
            continue
        if art == "c":  # geschwungener Zug mit Schwellung (dritter Wert = Federmassstab)
            polys += _fuehren(_chaikin(pp, 2), a, b, phi, st.get("kante", 0.0))
            continue
        if art == "s":
            x, y0, y1 = pp[0][0], pp[0][1], pp[1][1]
            if st["fuss"] == "raute":  # Stamm als Rechteck zwischen den Rauten (saubere Enden)
                hw = a * math.cos(rs) + b * math.sin(rs)
                ya = 0.075 if y0 < 0.1 else y0
                yb = 0.925 if y1 > 0.9 else y1
                polys.append([(x - hw, ya), (x + hw, ya), (x + hw, yb), (x - hw, yb)])
                y0, y1 = ya, yb
            else:
                if st["schw"] != 1.0:  # Schwellung: Mitte des Stamms etwas breiter
                    pp = [(x, y0, 0.92), (x, (y0 + y1) / 2, st["schw"]), (x, y1, 0.92)]
                polys += _fuehren(pp, a, b, phi)
            marken = "fk" if st["fuss"] else ""
            pp = [(x, y0), (x, y1)]
            if st["zier"] == "serife":  # Haarserifen oben und unten
                for yy in (y0 - m + 0.015, y1 + m - 0.015):
                    polys.append([(x - 0.17, yy - 0.015), (x + 0.17, yy - 0.015), (x + 0.17, yy + 0.015), (x - 0.17, yy + 0.015)])
            elif st["zier"] == "haken" and zeichen.upper() != "I":  # geschwungener Haken am Stammkopf
                polys += _fuehren(_chaikin([(x + 0.03, y0 + 0.01), (x - 0.10, y0 + 0.05), (x - 0.19, y0 + 0.20)], 2),
                                  st["ah"], st["bh"], phi)
        else:
            polys += _fuehren(_chaikin(pp, st["rund"]), a, b, phi, st.get("kante", 0.0))
            if st["zier"] == "serife" and ("k" in marken or "f" in marken) and False:
                pass
        if st["fuss"] == "raute" and art == "s":
            if "f" in marken:
                x, y = pp[-1][0], pp[-1][1]
                if y > 0.8:
                    polys.append(_raute(x, 1 - 0.075, 0.11, 0.075))
            if "k" in marken:
                x, y = pp[0][0], pp[0][1]
                if y < 0.2:
                    polys.append(_raute(x, 0.075, 0.10, 0.075))
    xs = [p[0] for q in polys for p in q]
    x0 = min(xs)
    polys = [[(p[0] - x0, p[1]) for p in q] for q in polys]
    return polys, max(xs) - x0


def _klein(zeichen, st):
    """Kleinbuchstabe der Fraktur: (Polygone, Breite)."""
    prims = KLEIN[zeichen]
    a, b, ah, bh, phi = st["a"], st["b"], st["ah"], st["bh"], st["phi"]
    rs = math.radians(phi)
    m = a * math.sin(rs) + b * math.cos(rs)
    hw = a * math.cos(rs) + b * math.sin(rs)
    xt, dh = st["xt"], st["rh"]
    dw = hw * 1.65

    def Y(u):
        return xt + m + u * (1 - xt - 2 * m)

    def P(pts):
        return [(x * st["wk"], Y(u)) for x, u in pts]
    polys = []
    for p in prims:
        k = p[0]
        if k == "S":
            _, x, u0, u1, kk, ff = p
            x *= st["wk"]
            top, bot = Y(u0) - m, Y(u1) + m
            ya = top + (dh if kk == "d" else 0.10 if kk == "a" else 0.0)
            yb = bot - (dh if ff == "d" else 0.0)
            polys.append([(x - hw, ya), (x + hw, ya), (x + hw, yb), (x - hw, yb)])
            if kk == "d":
                polys.append(_raute(x, top + dh, dw, dh))
            elif kk == "a":
                polys.append([(x - hw - 0.10, top + 0.11), (x - hw + 0.03, top), (x + hw, top), (x + hw, top + 0.11)])
            if ff == "d":
                polys.append(_raute(x, bot - dh, dw, dh))
        elif k == "B":
            polys += _fuehren(P(p[1]), a, b, phi, st["kante"])
        elif k == "H":
            polys += _fuehren(P(p[1]), ah, bh, phi, st["kante"])
        elif k == "D":
            polys.append(_raute(p[1] * st["wk"], Y(p[2]), dw * p[3], dh * p[3]))
    xs = [q[0] for pl in polys for q in pl]
    x0 = min(xs)
    return [[(q[0] - x0, q[1]) for q in pl] for pl in polys], max(xs) - x0


def _gabel(x, top, hw, fh):
    """Gegabelter Stammkopf: zwei Zinken mit V-Kerbe; top = Oberkante, fh = Hoehe unter der Kerbe."""
    y1 = top + fh
    links = [(x - hw, y1), (x - hw - .040, top), (x - .012, top + .012), (x, top + .055), (x, y1)]
    rechts = [(x, y1), (x, top + .055), (x + .012, top + .012), (x + hw + .030, top - .004), (x + hw, y1)]
    return [lg._huelle(links), lg._huelle(rechts)]


def _klein3(zeichen, st):
    """Kleinbuchstabe der Fraktur S3: (Polygone, Breite)."""
    a, b, ah, bh, phi = st["a"], st["b"], st["ah"], st["bh"], st["phi"]
    rs = math.radians(phi)
    m = a * math.sin(rs) + b * math.cos(rs)
    hw = a * math.cos(rs) + b * math.sin(rs)
    xt, dh = st["xt"], st["rh"]
    dw = hw * 1.5

    def Y(u):
        return xt + m + u * (1 - xt - 2 * m)

    def P(pts):
        return [(q[0], Y(q[1])) for q in pts]
    polys = []
    for p in KLEIN3[zeichen]:
        k = p[0]
        if k == "S":
            _, x, u0, u1, kk, ff = p
            top, bot = Y(u0) - m, Y(u1) + m
            ya = top + (dh if kk == "d" else 0.10 if kk == "a" else 0.085 if kk == "g" else 0.0)
            yb = bot - (dh if ff == "d" else 0.0)
            polys.append([(x - hw, ya), (x + hw, ya), (x + hw, yb), (x - hw, yb)])
            if kk == "d":
                polys.append(_raute(x, top + dh, dw, dh))
            elif kk == "a":
                polys.append([(x - hw - 0.09, top + 0.11), (x - hw + 0.02, top), (x + hw, top), (x + hw, top + 0.11)])
            elif kk == "g":
                polys += _gabel(x, top, hw, 0.085)
            if ff == "d":
                polys.append(_raute(x, bot - dh, dw, dh))
        elif k == "B":
            pts = P(p[1])
            if len(p) > 2:
                pts = _chaikin(pts, p[2])
            polys += _fuehren(pts, a, b, phi, st["kante"])
        elif k == "H":
            polys += _fuehren(P(p[1]), ah, bh, phi, st["kante"])
        elif k == "D":
            polys.append(_raute(p[1], Y(p[2]), dw * p[3], dh * p[3]))
    xs = [q[0] for pl in polys for q in pl]
    x0 = min(xs)
    return [[(q[0] - x0, q[1]) for q in pl] for pl in polys], max(xs) - x0


def text_umriss(text, stil="lombarde", kerning=True):
    """Wort als [(zeichen, [Polygone])] mit Laufweite und Kerning; Gesamtbreite. Buchstaben stehen bei x ab 0."""
    st = STILE[stil] if isinstance(stil, str) else stil
    out, cur, vor = [], 0.0, None
    for ch in (text if st.get("gemischt") else text.upper()):
        if ch == " ":
            cur += st["leer"]
            vor = None
            continue
        polys, w = glyph_umriss(ch, st)
        if vor is not None:
            cur += st["spur"] + ((KERN4 if st.get("v4") else KERN).get((vor, ch), 0.0) if kerning else 0.0)
        out.append((ch, [[(x + cur, y) for x, y in q] for q in polys]))
        cur += w
        vor = ch
    return out, cur


def maske(text, stil="lombarde", hoehe_px=200, pad=0.12, ss=3):
    """Graustufenmaske (0..1) des Wortes; Versalhoehe = hoehe_px. Rueckgabe (Maske, y der Oberkante in Pixeln)."""
    import bildhilfe as bh
    lay, breite = text_umriss(text, stil)
    U = hoehe_px * ss
    ys = [y for _, polys in lay for q in polys for _, y in q]
    oben, unten = max(0.0, -min(ys)), max(0.0, max(ys) - 1)  # Oberlaengen / Unterlaengen / Schwuenge
    W, Hh = int(math.ceil((breite + 2 * pad) * U)), int(math.ceil((1 + oben + unten + 2 * pad) * U))
    W, Hh = W - W % ss, Hh - Hh % ss
    m = np.zeros((Hh, W), np.float32)
    for _, polys in lay:
        for q in polys:
            lg._fuellen(m, [((x + pad) * U, (y + pad + oben) * U) for x, y in q])
    out = bh.resize(m[..., None], W // ss, Hh // ss)[..., 0]
    return out, (pad + oben) * hoehe_px


# ---------------------------------------------------------------------------------------------------------------
# Probebloetter
# ---------------------------------------------------------------------------------------------------------------
def _zeile(text, stil, hoehe):
    m, _ = maske(text, stil, hoehe)
    return m


def _stapeln(zeilen, rand=40, luecke=30, bg=(14, 12, 20)):
    Wm = max(z.shape[1] for z in zeilen) + 2 * rand
    Hm = sum(z.shape[0] for z in zeilen) + luecke * (len(zeilen) - 1) + 2 * rand
    bild = np.zeros((Hm, Wm, 3), np.float32) + np.array(bg, np.float32)
    y = rand
    for z in zeilen:
        x = (Wm - z.shape[1]) // 2
        a = z[..., None]
        bild[y:y + z.shape[0], x:x + z.shape[1]] = bild[y:y + z.shape[0], x:x + z.shape[1]] * (1 - a) + 238 * a
        y += z.shape[0] + luecke
    return bild


def probeblatt(stil, text="SILVER & ASH"):
    if STILE[stil].get("gemischt"):
        return _stapeln([_zeile("ABCDEFGHIJKLM", stil, 130), _zeile("NOPQRSTUVWXYZ &", stil, 130),
                         _zeile("abcdefghijklm", stil, 130), _zeile("nopqrstuvwxyz", stil, 130), _zeile(text, stil, 230)])
    return _stapeln([_zeile("ABCDEFGHIJKLM", stil, 150), _zeile("NOPQRSTUVWXYZ &", stil, 150), _zeile(text, stil, 260)])


def _hauptprogramm(argv):
    import bildhilfe as bh
    ordner = os.path.abspath(argv[0])
    os.makedirs(ordner, exist_ok=True)
    text = argv[argv.index("--text") + 1] if "--text" in argv else "SILVER & ASH"
    nur = argv[argv.index("--nur") + 1].split(",") if "--nur" in argv else list(STILE)
    for stil in nur:
        if STILE[stil].get("gemischt") and "--text" not in argv:
            text = "Silver & Ash"
        bh.save_png(probeblatt(stil, text), os.path.join(ordner, "probe-%s.png" % stil))
        print("OK", stil)


if __name__ == "__main__":
    _hauptprogramm(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:])
