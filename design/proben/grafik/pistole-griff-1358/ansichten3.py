"""Hilfsbild: viele vergroesserte Ansichten eines Pistolenmodells in einem Blatt.
Aufruf: SRC=<ordner mit pistol.glb> OUTPNG=<abs. png> [SET=platten|kappe] blender --background --python ansichten3.py"""
import os
exec(compile(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "blatt2_kopf.py"), encoding="utf-8").read(), "kopf", "exec"))
T = 320
PL = V(0, -0.012, 0.012)
KA = V(0, -0.12, -0.035)
SETS = {
    "platten": [("hinten oben rechts", PL, V(-0.7, 0.6, -0.6), 14), ("hinten oben links", PL, V(0.7, 0.6, -0.6), 14),
                ("oben", PL, V(0, 1, -0.01), 14), ("unten", PL, V(0, -1, -0.01), 14),
                ("Seite rechts", PL, V(-1, 0.0, 0), 14), ("Seite links", PL, V(1, 0, 0), 14),
                ("hinten", PL, V(0, 0.1, -1), 14), ("vorn oben rechts", PL, V(-0.7, 0.6, 0.6), 14)],
    "kappe": [("hinten", KA, V(0, 0.3, -1), 8), ("rechts", KA, V(-1, 0, 0), 8), ("links", KA, V(1, 0, 0), 8),
              ("unten", KA, V(0, -1, -0.3), 8), ("hinten oben rechts", KA, V(-0.6, 0.7, -0.6), 8),
              ("hinten oben links", KA, V(0.6, 0.7, -0.6), 8), ("hinten unten", KA, V(0, -0.6, -1), 8),
              ("oben", KA, V(0, 1, -0.2), 8)],
}


def main():
    clear()
    cam = camera()
    model = load(os.environ["SRC"], "pistol.glb", "x")
    model = [o for o in bpy.data.objects if o.type == "MESH" and o.get("tag") == "x" and o.name.split(".")[0] in ("stock", "barrel", "fittings", "cock")]
    place(model, Matrix(), "x")
    views = SETS[os.environ.get("SET", "platten")]
    ims = [render(model, cam, G(c + d.normalized() * 0.9), G(c), f, (T // 2, T // 2)) for _, c, d, f in views]
    ims = [up(i, 2) for i in ims]
    cols = 4
    rows = (len(ims) + cols - 1) // cols
    sheet = np.zeros((rows * (T + 20), cols * T, 3)) + FOG_COLOR
    for k, (im, v) in enumerate(zip(ims, views)):
        r, c = divmod(k, cols)
        sheet[r * (T + 20) + 20:(r + 1) * (T + 20), c * T:(c + 1) * T] = im[:T, :T]
        text(sheet, v[0], c * T + 4, r * (T + 20), 14)
    save_png(sheet[::-1], os.environ["OUTPNG"])
    print("Bild:", os.environ["OUTPNG"])


main()
