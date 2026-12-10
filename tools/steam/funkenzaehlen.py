"""Zaehlt sichtbare Funken in Einzelbildern: helle Punkte (lokale Maxima) ueber einer Schwelle im Unterschied zum Hintergrund ohne Funken.
Aufruf: blender -b --python funkenzaehlen.py -- <hintergrund.png> <bild1.png> [bild2.png ...] [--schwelle 0.12]
Gibt je Bild die Zahl aller Funken und die der hellen (doppelte Schwelle) aus."""
import sys
import numpy as np
import bpy

arg = sys.argv[sys.argv.index("--") + 1:]
schw = 0.12
if "--schwelle" in arg:
    i = arg.index("--schwelle")
    schw = float(arg[i + 1])
    del arg[i:i + 2]


def laden(p):
    im = bpy.data.images.load(p)
    im.colorspace_settings.name = "Non-Color"
    w, h = im.size
    return np.array(im.pixels[:], np.float32).reshape(h, w, 4)[::-1, :, :3]


bg = laden(arg[0])
for p in arg[1:]:
    f = laden(p)
    d = np.clip(f - bg, 0, None).max(axis=2)
    pad = np.pad(d, 1, mode="constant")
    mx = np.ones_like(d, bool)
    for dy in (0, 1, 2):
        for dx in (0, 1, 2):
            if dy == 1 and dx == 1:
                continue
            mx &= d >= pad[dy:dy + d.shape[0], dx:dx + d.shape[1]]
    print("ZAEHLUNG", p, "alle", int((mx & (d > schw)).sum()), "hell", int((mx & (d > 2 * schw)).sum()), flush=True)
