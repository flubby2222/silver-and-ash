"""Alle benannten Haltungen der Hand (tools/models/hand_bausteine.py) nebeneinander als GLB, Finger nach oben, Handflaeche
nach vorn (+z). Aufruf: blender --background --python hand_blatt.py -- <aus.glb> [key|spiel] [pistole_frei]
Die Pistolen-Haltungen zeigen die Grundhaltung ohne Anlegen (am Jaeger legt jaeger20.py sie an den Griff)."""
import os
import sys

import bpy
import numpy as np

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), *[".."] * 5))
sys.path.insert(0, os.path.join(ROOT, "tools", "models"))
import ausruestung_bausteine as AB  # noqa: E402
import hand_bausteine as HB  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:]
aus, fassung = argv[0], (argv[1] if len(argv) > 1 else "key")
for ob in list(bpy.data.objects):
    bpy.data.objects.remove(ob)
namen = ["offen", "haengend", "klinge", "faust", "pistole", "pistole_abzug"]
for i, name in enumerate(namen):
    m = HB.netz(HB.haltung(name), fassung)
    V = np.array(m.v) + np.array((0.17 * (i - (len(namen) - 1) / 2), 1.0, 0.0))
    m.v = [tuple(p) for p in V]
    print("HAND %s %s: %d Dreiecke" % (fassung, name, HB.dreiecke(m)))
    ob = AB.objekt_aus_netz("hand_" + name, m, (0.055, 0.05, 0.055))
bpy.ops.export_scene.gltf(filepath=aus, export_format="GLB", use_selection=False)
