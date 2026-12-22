"""Pistole #1358 Runde 4: Ansichten der Hand. Umgebung: A4_ORDNER (Ordner mit pistol.glb und pistol_hand.glb), A4_AUS (PNG),
A4_ZEIT (Beschriftung). Aufruf: blender --background --python ansichten4.py"""
import os
exec(compile(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "blatt2_kopf.py"), encoding="utf-8").read(), "kopf", "exec"))
T = 420
ORD = os.environ.get("A4_ORDNER", os.path.join(HERE, "runde-4", "D4"))
AUS = os.environ.get("A4_AUS", os.path.join(HERE, "runde-4", "ansichten.png"))
C0 = V(0, -0.03, 0.0)
ZEILEN = [("Hand von rechts", C0, V(-1, 0.05, 0.0), 22), ("Hand von links", C0, V(1, 0.05, 0.0), 22),
          ("von vorn rechts", C0, V(-0.6, 0.2, 0.8), 22), ("von oben rechts", C0, V(-0.5, 1, -0.1), 22),
          ("von hinten rechts", C0, V(-0.6, 0.3, -0.8), 22), ("Seite, Arm lang", V(0, -0.05, -0.15), V(-1, 0.1, 0), 40)]


def main():
    clear()
    cam = camera()
    load(ORD, "pistol.glb", "m")
    load(ORD, "pistol_hand.glb", "h")
    allo = [o for o in bpy.data.objects if o.type == "MESH"]
    place(allo, Matrix(), "m") if False else None
    for o in allo:
        o.matrix_world = o.matrix_world
    tiles = []
    for t in ("m", "h"):
        place([o for o in allo if o.get("tag") == t], Matrix(), t)
    for _, c, d, f in ZEILEN:
        tiles.append(up(render(allo, cam, G(c + d.normalized() * 0.9), G(c), f, (T // 2, T // 2)), 2))
    place([o for o in allo if o.get("tag") == "m"], hand_matrix(), "m")
    place([o for o in allo if o.get("tag") == "h"], hand_matrix(), "h")
    full = render(allo, cam, G(EYE), G(EYE + V(0, 0, 1)), 70, (854, 480))
    gap, label = 6, 24
    W = 3 * T + 2 * gap
    H = label + 2 * (T + label) + 480 + label
    sheet = np.zeros((H, max(W, 854), 3)) + FOG_COLOR
    text(sheet, os.environ.get("A4_ZEIT", "Pistole #1358 Runde 4"), 6, 2, 15)
    y = label
    for k, (titel, *_r) in enumerate(ZEILEN):
        x = (k % 3) * (T + gap)
        if k % 3 == 0 and k:
            y += T + label
        sheet[y + label:y + label + T, x:x + T] = tiles[k][:T, :T]
        text(sheet, titel, x + 4, y, 16)
    y += T + label
    text(sheet, "Ich-Sicht Ruhe", 4, y, 16)
    sheet[y + label:y + label + 480, :854] = full[:480, :854]
    save_png(sheet[::-1], AUS)
    print("Bild:", AUS)


main()
