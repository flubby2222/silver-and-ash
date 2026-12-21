"""Pistole #1358, Runde 3: Entwurf D2 mit eingelassenen Seitenplatten und rundum geschlossenem Kappenkragen.

Form, Anschluss an die Laufspitze und Vorderteil bleiben wie in Runde 2 (gleiche Stationen, gleiche Beschlaege vorn).
Neu:
  1. Seitenplatten: der Umriss wird auf die echte (facettierte) Holzflaeche projiziert (Strahl gegen das Holznetz).
     Die Platte besteht aus Ringen vom Rand zur Mitte: der Rand liegt 0,0010 im Holz, die Flaeche ueber dem Holz
     hoechstens 0,0004 (Ueberstand). Der Rand verschwindet im Holz, nichts steht ab.
  2. Kappenkragen: der erste Ring liegt (verkleinert) im Holz, die Zwinge wachsen aus dem Holz heraus; kein freier Steg.
Ausgabe: runde-3/D3/pistol.glb, pistol_hand.glb, pistol.png, runde-3/pruefung.txt (Vorderteil gleich wie Runde 2).
Aufruf: "D:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python griff_runde3.py
"""
import math
import os

_here = os.path.dirname(os.path.abspath(__file__))
_s = open(os.path.join(_here, "griff_runde2.py"), encoding="utf-8").read()
exec(compile(_s[:_s.index("def main2")], "griff_runde2.py", "exec"), globals())
OUT = os.path.join(HERE, "runde-3")
os.makedirs(OUT, exist_ok=True)
from mathutils.bvhtree import BVHTree  # noqa: E402
from mathutils import Vector  # noqa: E402


def G(p):
    return Vector((p[0], -p[2], p[1]))


VARIANTS["D3"] = dict(name="D Runde 3", st=VARIANTS["D2"]["st"])
RIM_IN = 0.0010      # Plattenrand liegt so tief im Holz
OVER = 0.0004        # Flaeche der Platte ueber dem Holz (Ueberstand)
SHRINKS = [1.0, 0.90, 0.72, 0.50, 0.28]
WOOD = {}


def wood_bvh():
    if "b" not in WOOD:
        part = build_stock_v("D3")
        WOOD["b"] = BVHTree.FromBMesh(part.bm)
    return WOOD["b"]


def wood_xr(side, y, z):
    """Halbe Breite des Holzes (facettierte Flaeche) an (y, z) auf der Seite side; None ausserhalb."""
    o = G(V(-side * 0.05, y, z))
    d = G(V(side, 0, 0))
    hit = wood_bvh().ray_cast(o, d)
    return None if hit[0] is None else abs(hit[0].x)


def plate3(part, side):
    dicht = []
    for k, (y, z) in enumerate(PLATE):
        y2, z2 = PLATE[(k + 1) % len(PLATE)]
        dicht += [(y, z), ((y + y2) / 2, (z + z2) / 2)]
    cy = sum(p[0] for p in dicht) / len(dicht)
    cz = sum(p[1] for p in dicht) / len(dicht)
    rings = []
    for s in SHRINKS:
        ring = []
        for y, z in dicht:
            py, pz = cy + (y - cy) * s, cz + (z - cz) * s
            x = wood_xr(side, py, pz)
            if x is None:
                raise SystemExit(f"Platte ausserhalb des Holzes bei y {py:.4f} z {pz:.4f}")
            off = -RIM_IN if s == 1.0 else OVER
            ring.append(C(side * (x + off), py, pz))
        rings.append(ring)
    part.loft(rings, "silver", flat_end=True)


def cap_d3(part):
    st = VARIANTS["D3"]["st"]
    s0, s1 = st[0], st[1]
    cz, cy = s0[2] - s0[0], s0[3] - s0[1]
    L = math.hypot(cz, cy)
    nz, ny = -cy / L, cz / L
    mid0 = ((s0[0] + s0[2]) / 2, (s0[1] + s0[3]) / 2)
    mid1 = ((s1[0] + s1[2]) / 2, (s1[1] + s1[3]) / 2)
    if (mid0[0] - mid1[0]) * nz + (mid0[1] - mid1[1]) * ny < 0:
        nz, ny = -nz, -ny
    cat = catmull(st, 4)          # echte Stationen des Holzes: t = 0 (Knauf), 0,25, 0,5
    sh = lambda d: (nz * d, ny * d)
    rings = [ring_of(cat[2], 0.80), ring_of(cat[1], 1.07), ring_of(s0, 1.06), ring_of(s0, 1.06, sh(0.004)),
             ring_of(s0, 0.82, sh(0.0075)), ring_of(s0, 0.40, sh(0.011)), ring_of(s0, 0.14, sh(0.0145)),
             ring_of(s0, 0.05, sh(0.0185))]
    part.loft(rings, "silver", flat_end=True)


def rear_d3(part):
    cap_d3(part)
    plate3(part, -1)
    plate3(part, 1)
    guard = [C(0, y, z) for y, z in GUARD["D"]]
    part.loft(tube(guard, [(0.0028, 0.0022, 0.0022)] * len(guard), 4, ref_up=V(1, 0, 0)), "silver")
    part.prism([C(-0.002, -0.009, 0.0175), C(-0.002, -0.0215, 0.0145), C(-0.002, -0.0225, 0.0115),
                C(-0.002, -0.0185, 0.0115), C(-0.002, -0.009, 0.0125)], (0.004, 0, 0), "steel")


VARIANTS["D3"]["rear"] = [rear_d3]
_run_alt = run


def run(v, tex, image_path_tex):
    """Wie run aus griff_entwuerfe.py, aber ohne das Bauteil flash (Muendungsfeuer): das Spiel zeichnet es seit #853 nicht mehr."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    folder = os.path.join(OUT, v)
    os.makedirs(folder, exist_ok=True)
    image = NS["save_image"]("pistol", tex, os.path.join(folder, "pistol.png"))
    coll = bpy.data.collections.new("Pistole")
    bpy.context.scene.collection.children.link(coll)
    mat = NS["export_material"]("pistol", image)
    model = [build_stock_v(v).build(coll, mat, smooth=True), NS["build_barrel"]().build(coll, mat, smooth=False),
             build_fittings_v(v).build(coll, mat, smooth=False), NS["build_cock"]().build(coll, mat, smooth=False)]
    hands = [p.build(coll, mat, smooth=True) for p in NS["build_hand_parts"]()]
    allp = model + hands
    NS["pose"](allp, {}, root=NS["Matrix"].Scale(NS["SCALE"], 4))
    NS["bake_scale"](allp)
    NS["export_glb"](model, os.path.join(folder, "pistol.glb"))
    NS["export_glb"](hands, os.path.join(folder, "pistol_hand.glb"))
    return {o.name: tris_of(o) for o in model}


def main3():
    rects = NS["RECTS"]
    tex = NS["paint_atlas"](rects, NS["PAINTERS"], NS["TEX"], colors=32, seed=5)
    cut = CUT * NS["SCALE"]
    res = {"D2": run("D2", tex, None), "D3": run("D3", tex, None)}
    lines = []
    for name in ("barrel", "cock", "stock"):
        a, b = set(res["D2"][name]), set(res["D3"][name])
        lines.append(f"D3 {name} ganz: gleich wie Runde 2: {a == b}")
    a = {t for t in res["D2"]["fittings"] if all(p[2] >= cut for p in t)}
    b = {t for t in res["D3"]["fittings"] if all(p[2] >= cut for p in t)}
    lines.append(f"D3 fittings vor z={CUT}: Runde 2 {len(a)}, Runde 3 {len(b)}, gleich: {a == b}")
    for v in ("D2", "D3"):
        lines.append(f"{v} Dreiecke: " + ", ".join(f"{k} {len(t)}" for k, t in res[v].items())
                     + f" = {sum(len(t) for t in res[v].values())} (ohne Muendungsfeuer und Aermel)")
    open(os.path.join(OUT, "pruefung.txt"), "w", encoding="utf-8").write("\n".join(lines) + "\n")
    print("\n".join(lines))


main3()
