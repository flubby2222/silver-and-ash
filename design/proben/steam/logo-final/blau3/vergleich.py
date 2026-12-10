# Vergleich alt (oben) und neu (unten): blender -b --python vergleich.py -- alt.png neu.png aus.png
import bpy, sys, numpy as np
a, b, o = sys.argv[sys.argv.index("--") + 1:][:3]
ia, ib = bpy.data.images.load(a), bpy.data.images.load(b)
w = max(ia.size[0], ib.size[0]); ha, hb = ia.size[1], ib.size[1]
out = np.zeros((ha + hb + 10, w, 4), dtype=np.float32); out[..., 3] = 1
pa = np.array(ia.pixels[:], dtype=np.float32).reshape(ha, ia.size[0], 4)
pb = np.array(ib.pixels[:], dtype=np.float32).reshape(hb, ib.size[0], 4)
out[0:hb, :ib.size[0]] = pb          # Pufferanfang = unten im Bild: neu unten
out[hb + 10:, :ia.size[0]] = pa      # alt oben
im = bpy.data.images.new("v", w, out.shape[0])
im.pixels = out.ravel()
im.filepath_raw = o
im.file_format = "PNG"
im.save()
