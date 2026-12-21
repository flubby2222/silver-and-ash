"""Vergleichsblatt Pistole #1358 Runde 2: D (Runde 1) neben D (Runde 2).
Spalte 1: D Runde 1, Spalte 2: D Runde 2 (Seite, Laufspitze vergroessert, Knauf vergroessert); Spalte 3: nur Runde 2
(schraeg von hinten oben, andere Seite, Ich-Sicht mit Aermel).
Aufruf: "D:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python blatt2.py
Ausgabe: runde-2/blatt.png. Nutzt die Hilfen aus blatt2_kopf.py (aus blatt.py ohne die Ansichten)."""
import os
exec(compile(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "blatt2_kopf.py"), encoding="utf-8").read(), "kopf", "exec"))

TILE = 440
ANSICHTEN = {
    "Seite": (V(0, -0.045, 0.01), V(-1, 0, 0), 16),
    "Laufspitze": (V(0, 0.010, 0.0), V(-1, 0, 0), 4.5),
    "Knauf": (V(0, -0.126, -0.04), V(-1, 0, 0), 7),
    "schraeg hinten oben": (V(0, -0.03, 0.0), V(-0.45, 0.6, -0.65), 15),
    "andere Seite": (V(0, -0.045, 0.01), V(1, 0, 0), 16),
}


def aufnahmen(folder, tag, cam, namen):
    model = load(folder, "pistol.glb", tag)
    hand = load(folder, "pistol_hand.glb", tag)
    for o in [o for o in model if o.name.startswith("flash")]:
        bpy.data.objects.remove(o)
    model = [o for o in bpy.data.objects if o.type == "MESH" and o.get("tag") == tag and o.name.split(".")[0] in ("stock", "barrel", "fittings", "cock")]
    hand = [o for o in bpy.data.objects if o.type == "MESH" and o.get("tag") == tag and o.name.split(".")[0].startswith("arm")]
    out = {}
    place(model, Matrix(), tag)
    for n in namen:
        c, d, f = ANSICHTEN[n]
        out[n] = render(model, cam, G(c + d.normalized() * 0.9), G(c), f, (TILE // 2, TILE // 2))
        out[n] = up(out[n], 2)
    place(model + hand, hand_matrix(), tag)
    out["Ich-Sicht"] = render(model + hand, cam, G(EYE), G(EYE + V(0, 0, 1)), 70, (854, 480))
    for o in model + hand:
        o.hide_render = True
    return out


def main():
    clear()
    cam = camera()
    r1 = aufnahmen(os.path.join(HERE, "runde-1", "D"), "r1", cam, ["Seite", "Laufspitze", "Knauf"])
    r2 = aufnahmen(os.path.join(HERE, "runde-2", "D2"), "r2", cam, list(ANSICHTEN))
    gap, label = 6, 24
    zeilen = [("Seite", "Seite", "schraeg hinten oben"), ("Laufspitze", "Laufspitze vergroessert", "andere Seite"),
              ("Knauf", "Knauf vergroessert", "Ich-Sicht")]
    X0, X1, Y0, Y1 = 470, 854, 200, 480
    zf = TILE / (X1 - X0)
    H = label + len(zeilen) * (TILE + label)
    W = 3 * TILE + 2 * gap
    sheet = np.zeros((H, W, 3)) + FOG_COLOR
    text(sheet, "Pistole #1358, Runde 2: Entwurf D (Vogelkopf), links Runde 1, Mitte Runde 2 (Lauf-Anschluss, Kappe, Platten), rechts weitere Ansichten Runde 2", 6, 2, 15)
    y = label
    for key, titel, extra in zeilen:
        zellen = [(r1[key], f"D Runde 1: {titel}"), (r2[key], f"D Runde 2: {titel}"), (r2[extra], f"D Runde 2: {extra}")]
        for ci, (img, t) in enumerate(zellen):
            if img.shape[1] == 854:
                img = img[Y0:Y1, X0:X1]
                ys = (np.arange(int((Y1 - Y0) * zf)) / zf).astype(int).clip(0, img.shape[0] - 1)
                xs = (np.arange(TILE) / zf).astype(int).clip(0, img.shape[1] - 1)
                img = img[ys][:, xs]
            x = ci * (TILE + gap)
            h = min(TILE, img.shape[0])
            sheet[y + label:y + label + h, x:x + TILE] = img[:h, :TILE]
            text(sheet, t, x + 4, y, 16)
        y += TILE + label
    save_png(sheet[::-1], os.path.join(HERE, "runde-2", "blatt.png"))


main()
