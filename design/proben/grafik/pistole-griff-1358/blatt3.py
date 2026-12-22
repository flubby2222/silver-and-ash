"""Vergleichsblatt Pistole #1358 Runde 3: Runde 2 (links) gegen Runde 3 (rechts), ohne Muendungsfeuer.
Zeilen: Platte rechts schraeg hinten oben, Platte links schraeg hinten oben, Kappe hinten, Kappe hinten oben, Seite.
Aufruf: blender --background --python blatt3.py   Ausgabe: runde-3/blatt.png"""
import os
exec(compile(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "blatt2_kopf.py"), encoding="utf-8").read(), "kopf", "exec"))
T = 440
PL = V(0, -0.012, 0.012)
KA = V(0, -0.12, -0.035)
ZEILEN = [("Platte rechts, schraeg hinten oben", PL, V(-0.7, 0.6, -0.6), 12),
          ("Platte links, schraeg hinten oben", PL, V(0.7, 0.6, -0.6), 12),
          ("Kappe von hinten", KA, V(0, 0.3, -1), 8),
          ("Kappe hinten oben", KA, V(-0.6, 0.7, -0.6), 8),
          ("Seite", V(0, -0.045, 0.01), V(-1, 0, 0), 16)]


def shots(folder, tag, cam):
    load(folder, "pistol.glb", tag)
    model = [o for o in bpy.data.objects if o.type == "MESH" and o.get("tag") == tag]
    assert not any(o.name.startswith("flash") for o in model), "Muendungsfeuer im Modell"
    place(model, Matrix(), tag)
    out = [up(render(model, cam, G(c + d.normalized() * 0.9), G(c), f, (T // 2, T // 2)), 2) for _, c, d, f in ZEILEN]
    for o in model:
        o.hide_render = True
    return out


def main():
    clear()
    cam = camera()
    a = shots(os.path.join(HERE, "runde-3", "D2"), "r2", cam)
    b = shots(os.path.join(HERE, "runde-3", "D3"), "r3", cam)
    gap, label = 6, 24
    H = label + len(ZEILEN) * (T + label)
    sheet = np.zeros((H, 2 * T + gap, 3)) + FOG_COLOR
    text(sheet, "Pistole #1358, Runde 3: links Runde 2, rechts Runde 3 (Platten eingelassen, Kappenkragen geschlossen), ohne Muendungsfeuer", 6, 2, 15)
    y = label
    for k, (titel, *_r) in enumerate(ZEILEN):
        for ci, (img, t) in enumerate(((a[k], "Runde 2: "), (b[k], "Runde 3: "))):
            x = ci * (T + gap)
            sheet[y + label:y + label + T, x:x + T] = img[:T, :T]
            text(sheet, t + titel, x + 4, y, 16)
        y += T + label
    save_png(sheet[::-1], os.path.join(HERE, "runde-3", "blatt.png"))
    print("Bild:", os.path.join(HERE, "runde-3", "blatt.png"))


main()
