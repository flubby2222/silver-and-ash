"""Pistole #1358: Uebergang Schaft-Griff neu geformt, drei Entwuerfe (B, C, D) neben dem heutigen Stand (A).

Der vordere Teil (Lauf, Muendungsring, Vorderschaft, Ladestock, Hahn) wird aus tools/models/pistol.py uebernommen,
dessen Funktionen hier ohne den Aufruf von main() geladen werden (es wird nichts nach assets/ geschrieben).
Ausgabe: runde-1/<A|B|C|D>/pistol.glb, pistol_hand.glb, pistol.png sowie runde-1/pruefung.txt.

Aufruf: "D:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python griff_entwuerfe.py
"""
import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(HERE))))
PISTOL = os.path.join(ROOT, "tools", "models", "pistol.py")
sys.path.insert(0, os.path.join(ROOT, "tools", "models"))

_src = open(PISTOL, encoding="utf-8").read()
assert _src.rstrip().endswith("main()")
NS = {"__file__": PISTOL, "__name__": "pistol_erzeuger"}
exec(compile(_src.rstrip()[:-len("main()")], PISTOL, "exec"), NS)

bpy = NS["bpy"]
V, C, Part, tube, UV = NS["V"], NS["C"], NS["Part"], NS["tube"], NS["UV"]
OUT = os.path.join(HERE, "runde-1")
CUT = 0.04          # Trennstelle: alles vor z = 0,04 (Modellmass) muss gleich bleiben


# --- Wirbelsaeule des Schaftes -------------------------------------------------------------------------------------

def catmull(pts, per):
    """Gleichmaessige Catmull-Rom-Kurve durch pts (Liste von Tupeln beliebiger Laenge), per Stuetzstellen je Segment."""
    p = [np.array(q, float) for q in pts]
    p = [2 * p[0] - p[1]] + p + [2 * p[-1] - p[-2]]
    out = []
    for i in range(1, len(p) - 2):
        for s in range(per):
            t = s / per
            a, b, c, d = p[i - 1], p[i], p[i + 1], p[i + 2]
            out.append(0.5 * (2 * b + (-a + c) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (-a + 3 * b - 3 * c + d) * t ** 3))
    out.append(p[-2])
    return out


def ring_of(st, shrink=1.0, shift=(0.0, 0.0), sides=8):
    """Ring aus einer Station (Fz, Fy, Tz, Ty, w): F = Vorder-/Unterseite, T = Hinter-/Oberseite des Schnitts. Der Ring
    ist die Ellipse durch F und T mit der halben Breite w; shift verschiebt ihn (dz, dy), shrink skaliert ihn."""
    fz, fy, tz, ty, w = st
    mz, my = (fz + tz) / 2 + shift[0], (fy + ty) / 2 + shift[1]
    uz, uy = (tz - fz) / 2 * shrink, (ty - fy) / 2 * shrink
    ring = []
    for k in range(sides):
        th = 2 * math.pi * k / sides
        ring.append(C(w * shrink * math.sin(th), my - uy * math.cos(th), mz - uz * math.cos(th)))
    return ring


def rear_stock(stations, per=2, sides=8):
    """Ringe vom Knauf bis in den Vorderschaft; die Stationen werden mit Catmull-Rom verdichtet."""
    return [ring_of(s, sides=sides) for s in catmull(stations, per)]


def fore_loft(part):
    """Der unveraenderte Vorderschaft aus pistol.py (gleiche Ringe, gleiche Zahlen)."""
    fore = [C(0, -0.002, 0.012), C(0, -0.004, 0.06), C(0, -0.005, 0.123), C(0, -0.005, 0.125)]
    part.loft(tube(fore, [(0.0105, 0.010, 0.006), (0.009, 0.009, 0.005), (0.0075, 0.007, 0.004),
                          (0.0068, 0.0064, 0.0036)], 8), "wood")


# Ring des Vorderschafts bei z = 0,012: (w, unten, oben) = (0,0105, 0,010, 0,006), Mitte y = -0,002. Hinten laeuft der Schaft
# mit leichter Uebergroesse (+4 %) in ihn hinein und taucht bis z 0,032 darunter weg (-4 %): keine Kante, kein Spalt.
def into_fore(keys_tail):
    return keys_tail


VARIANTS = {}
# Stationen (Fz, Fy, Tz, Ty, w) vom Knauf nach vorn; F = Vorder-/Unterseite, T = Hinter-/Oberseite. Die letzten beiden
# Stationen liegen im Vorderschaft (Ring z 0,012 mit +4 %, z 0,03 mit -4 %): der Schaft waechst aus ihm heraus.
TAIL = [(0.012, -0.0124, 0.012, 0.0042, 0.0109), (0.030, -0.0120, 0.030, 0.0027, 0.00954)]

# B "Schwanenhals": schlanke Handwurzel, weich geschwungene S-Linie, Bauch unter dem Schloss, Kugelknauf.
VARIANTS["B"] = dict(name="B Schwanenhals", st=[
    (-0.014, -0.074, -0.032, -0.070, 0.0105), (-0.0145, -0.064, -0.0325, -0.058, 0.0135),
    (-0.009, -0.052, -0.0295, -0.047, 0.0115), (-0.003, -0.038, -0.0258, -0.034, 0.0102),
    (0.002, -0.028, -0.0215, -0.0215, 0.0100), (0.006, -0.0205, -0.0165, -0.011, 0.0102),
    (0.0095, -0.0155, -0.009, 0.000, 0.0106), (0.0115, -0.0135, 0.004, 0.0050, 0.0108)] + TAIL)

# C "Fischschwanz": steiler, gerader Griff, eckiger Knick unter dem Schloss, flacher Knauf mit seitlich ausgestellter Flosse.
VARIANTS["C"] = dict(name="C Fischschwanz", st=[
    (-0.002, -0.0765, -0.031, -0.0745, 0.0145), (0.0005, -0.066, -0.0285, -0.062, 0.0160),
    (0.0025, -0.052, -0.0255, -0.047, 0.0125), (0.0035, -0.040, -0.0225, -0.0345, 0.0108),
    (0.0050, -0.029, -0.0185, -0.0185, 0.0104), (0.0085, -0.0195, -0.0125, -0.0045, 0.0105),
    (0.0115, -0.0135, 0.0, 0.0053, 0.0108)] + TAIL)

# D "Vogelkopf": stark nach hinten geneigter Griff, gewoelbte Ferse, Knauf biegt am Ende nach unten ein.
VARIANTS["D"] = dict(name="D Vogelkopf", st=[
    (-0.020, -0.0725, -0.0385, -0.0625, 0.0105), (-0.0235, -0.0635, -0.0425, -0.0520, 0.0125),
    (-0.0195, -0.0505, -0.0405, -0.0385, 0.0110), (-0.0125, -0.0385, -0.0345, -0.0275, 0.0100),
    (-0.0035, -0.0295, -0.0260, -0.0170, 0.0100), (0.0045, -0.0210, -0.0170, -0.0050, 0.0104),
    (0.0100, -0.0150, -0.0060, 0.0040, 0.0108), (0.0115, -0.0130, 0.0040, 0.0050, 0.0108)] + TAIL)


def build_stock_v(v):
    """Schaft: ein durchgehendes Rohr vom Knauf in den Vorderschaft. Die Silberdraht-Einlage der Holztextur (v 0,25 bis
    0,75 des Feldes) soll nur auf dem Griff liegen und nicht im Knick: ab der Handwurzel (Station GRIFF_BIS) werden die
    v-Werte auf das Streifenende des Holzfeldes ohne Einlage gelegt (gleiche Pixel, kein neues Feld)."""
    part = Part("stock", (0, 0, 0), UV)
    st = VARIANTS[v]["st"]
    faces = part.loft(rear_stock(st), "wood")
    n = 2 * (len(st) - 1) + 1
    tg = 2 * VARIANTS[v].get("grip_to", 5) / (n - 1)
    v0, v1 = UV["wood"][1], UV["wood"][3]
    for f in faces:
        for loop in f.loops:
            t = (loop[part.uv].uv[1] - v0) / (v1 - v0)
            t2 = t / tg * 0.98 if t <= tg + 1e-9 else 0.78 + 0.22 * (t - tg) / (1 - tg)
            loop[part.uv].uv[1] = v0 + t2 * (v1 - v0)
    fore_loft(part)
    return part


def build_fittings_v(v):
    """Vorderes (Ladestock, Griffplatte oben, Pfanne, Batterie) wie in pistol.py; hinteres je Entwurf."""
    part = Part("fittings", (0, 0, 0), UV, parent="stock")
    cfg = VARIANTS.get(v, {})
    for fn in cfg.get("rear", []):
        fn(part)
    part.loft(tube([C(0, -0.010, 0.04), C(0, -0.010, 0.042), C(0, -0.010, 0.148), C(0, -0.010, 0.15)],
                   [(0.0022, 0.0022, 0.0022)] * 4, 4), "wood")
    part.loft(tube([C(0, -0.010, 0.15), C(0, -0.010, 0.155), C(0, -0.010, 0.156)], [(0.003, 0.003, 0.003)] * 3, 4),
              "silver")
    part.box((-0.0045, 0.0125, 0.018), (0.0045, 0.0165, 0.046), "silver")
    part.box((-0.0125, 0.008, 0.016), (-0.004, 0.011, 0.03), "lock")
    part.prism([C(0.006, 0.011, 0.024), C(0.006, 0.011, 0.031), C(0.006, 0.025, 0.029), C(0.006, 0.023, 0.023)],
               (-0.0035, 0, 0), "lock")
    return part


def tris_of(obj):
    """Dreiecke eines Teils in Spielachsen (x, y, z) in Modellmass, gerundet: fuer den Vergleich vorn."""
    me, m = obj.data, obj.matrix_world
    out = []
    for p in me.polygons:
        pts = []
        for i in p.vertices:
            w = m @ me.vertices[i].co
            pts.append((round(w.x, 6), round(w.z, 6), round(-w.y, 6)))
        out.append(tuple(sorted(pts)))
    return out


def run(v, tex, image_path_tex):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    folder = os.path.join(OUT, v)
    os.makedirs(folder, exist_ok=True)
    image = NS["save_image"]("pistol", tex, os.path.join(folder, "pistol.png"))
    coll = bpy.data.collections.new("Pistole")
    bpy.context.scene.collection.children.link(coll)
    mat = NS["export_material"]("pistol", image)
    if v == "A":
        model = [NS["build_stock"]().build(coll, mat, smooth=True), NS["build_barrel"]().build(coll, mat, smooth=False),
                 NS["build_fittings"]().build(coll, mat, smooth=False), NS["build_cock"]().build(coll, mat, smooth=False)]
    else:
        model = [build_stock_v(v).build(coll, mat, smooth=True), NS["build_barrel"]().build(coll, mat, smooth=False),
                 build_fittings_v(v).build(coll, mat, smooth=False), NS["build_cock"]().build(coll, mat, smooth=False)]
    flash = NS["build_flash"]().build(coll, mat, smooth=False)
    hands = [p.build(coll, mat, smooth=True) for p in NS["build_hand_parts"]()]
    allp = model + [flash] + hands
    NS["pose"](allp, {}, root=NS["Matrix"].Scale(NS["SCALE"], 4))
    NS["bake_scale"](allp)
    NS["export_glb"](model + [flash], os.path.join(folder, "pistol.glb"))
    NS["export_glb"](hands, os.path.join(folder, "pistol_hand.glb"))
    return {o.name: tris_of(o) for o in model}


def main():
    rects = NS["RECTS"]
    tex = NS["paint_atlas"](rects, NS["PAINTERS"], NS["TEX"], colors=32, seed=5)
    cut = CUT * NS["SCALE"]
    res = {}
    for v in ("A", "B", "C", "D"):
        if v != "A" and "rear" not in VARIANTS[v]:
            VARIANTS[v]["rear"] = REAR[v]()
        res[v] = run(v, tex, None)
    lines = []
    for v in ("B", "C", "D"):
        for name in ("barrel", "cock", "stock", "fittings"):
            a = {t for t in res["A"][name] if all(p[2] >= cut for p in t)}
            b = {t for t in res[v][name] if all(p[2] >= cut for p in t)}
            lines.append(f"{v} {name}: Dreiecke vor z={CUT}: alt {len(a)}, neu {len(b)}, gleich: {a == b}")
    for v in ("A", "B", "C", "D"):
        lines.append(f"{v} Dreiecke gesamt: " + ", ".join(f"{k} {len(t)}" for k, t in res[v].items())
                     + f" = {sum(len(t) for t in res[v].values())} (ohne Muendungsfeuer und Aermel)")
    open(os.path.join(OUT, "pruefung.txt"), "w", encoding="utf-8").write("\n".join(lines) + "\n")
    print("\n".join(lines))


REAR = {}
exec(open(os.path.join(HERE, "griff_hinten.py"), encoding="utf-8").read())
main()
