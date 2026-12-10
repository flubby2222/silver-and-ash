"""Misst die Lesbarkeit des Schriftzugs ohne Schild: Kontrast (WCAG, relative Leuchtdichte) zwischen Schrift und Hintergrund in einem Ring um die Buchstaben.
Aufruf: blender -b --python schrift_kontrast.py -- <bild_mit_schrift.png> <bild_ohne_logo.png> [mehr paare ...]
Schrift = Bildpunkte, die sich stark vom Bild ohne Logo unterscheiden. Ring = 2..6 Bildpunkte neben der Schrift, einmal im Bild ohne Logo ("roh") und einmal im
Bild mit Schrift (mit Halo). Ausgabe: Kontrastverhaeltnis Schrift:Ring; 3:1 ist das Minimum fuer grosse Schrift (WCAG), 4,5:1 fuer normale."""
import sys
import numpy as np
import bpy


def laden(p):
    im = bpy.data.images.load(p)
    im.colorspace_settings.name = "Non-Color"
    w, h = im.size
    return np.array(im.pixels[:], np.float32).reshape(h, w, 4)[::-1, :, :3]


def lum(rgb):
    lin = np.where(rgb <= 0.04045, rgb / 12.92, ((rgb + 0.055) / 1.055) ** 2.4)
    return 0.2126 * lin[..., 0] + 0.7152 * lin[..., 1] + 0.0722 * lin[..., 2]


def dilat(m, r):
    out = m.copy()
    for dy in range(-r, r + 1):
        for dx in range(-r, r + 1):
            if dx * dx + dy * dy <= r * r:
                out |= np.roll(np.roll(m, dy, 0), dx, 1)
    return out


arg = sys.argv[sys.argv.index("--") + 1:]
for i in range(0, len(arg), 2):
    mit, roh = laden(arg[i]), laden(arg[i + 1])
    d = np.abs(mit - roh).max(axis=2)
    schrift = d > 0.35
    ring = dilat(schrift, 6) & ~dilat(schrift, 2)
    ls, lr_roh, lr_mit = lum(mit)[schrift].mean(), lum(roh)[ring].mean(), lum(mit)[ring].mean()
    k = lambda a, b: (max(a, b) + 0.05) / (min(a, b) + 0.05)
    print("KONTRAST", arg[i].split("steam/")[-1], "Schrift %d Bildpunkte" % int(schrift.sum()),
          "Leuchtdichte Schrift %.3f, Ring roh %.3f, Ring mit Halo %.3f" % (ls, lr_roh, lr_mit),
          "Kontrast roh %.1f:1, mit Halo %.1f:1" % (k(ls, lr_roh), k(ls, lr_mit)), flush=True)
