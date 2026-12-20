import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from szene import *
bpy.ops.wm.read_factory_settings(use_empty=True)
MATS.clear()
gang()
sets = {}
for name, frame in (("normal", "normal_a"), ("locked", "locked_a"), ("boss", "boss_a")):
    o = laden(os.path.join(MODELS, f"door_{name}.glb"), name) + laden(os.path.join(MODELS, f"door_frame_{frame}.glb"), name + "f")
    stellen(o)
    sets[name] = o
    print(name, tri_count(o), [x.name for x in o])
    lo = [min(to_game(x.matrix_world @ V(*c)).y for c in x.bound_box) for x in o]
    print(lo)
from szene import _state
for name, o in sets.items():
    img = foto(o + _state["room"], (0, 1.6, 8), (0, 1.6, 0))
    save_png(img[::-1], os.path.join(HERE, f"_test_{name}.png"))
