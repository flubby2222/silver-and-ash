"""Prueft die Nieten des Lebensbalkens (Issue #412, neu gefasst mit #1058 und #973).

Aufruf (Blender dient nur als Python mit numpy; nichts wird heruntergeladen):
  "D:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python tools/hud/hud_nieten_pruefen.py [-- <hud-Ordner>]

Ohne Ordner prueft es assets/hud. Seit #973 waechst der Balken mit dem Logarithmus des Lebensmaximums und das Spiel setzt die Nieten
des unteren Rands selbst (Teil life_rivet, LifeBar.Shape und HudLayout.ArrangeLife); in frame_life ist nur noch die Eckniete am
linken Ende eingebrannt. Das Skript prueft, in beiden Atlanten (einfach und doppelt):
  1. frame_life traegt Nieten (Muster der Halbkugel aus hud_nieten.py, Radius 3) nur ganz links, in den ersten 4 * R + 2 Spalten:
     Das Spiel kuerzt frame_life von rechts (HudLayout.CutFrame) und darf dabei nie eine Niete anschneiden. Am kuerzesten Balken
     (LifeBar.ReferenceLength Spalten, das Leben beim Start) bleibt weit mehr als diese Ecke stehen.
  2. life_rivet ist genau eine solche Halbkugel mit Mitte in der Mitte des Feldes (doppelt (4, 4)) und liegt senkrecht auf dem
     unteren Rand von frame_life.
  3. der einfache Atlas ist an diesen beiden Teilen jedes zweite Pixel des doppelten.
Es beendet mit Fehlercode 1 bei jedem Fehler, auch wenn es gar keine Niete findet.
"""
import sys, os, json, importlib.util
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", ".."))
R = 3                    # Radius der Nieten im doppelten Raster


def load(name):
    spec = importlib.util.spec_from_file_location(name, os.path.join(HERE, name + ".py"))
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


def rivets(frame, dome, sil):
    """Mitten aller Nieten (Muster der Halbkugel, Radius 3) im doppelten Bild frame (H x W x 4) und das gesuchte Muster."""
    n = 2 * R + 1
    want = np.zeros((n, n, 4), np.uint8)
    mask = dome >= 0
    for j in range(n):
        for i in range(n):
            if mask[j, i]:
                want[j, i, :3] = sil[dome[j, i]]
                want[j, i, 3] = 255
    found = []
    h, w = frame.shape[:2]
    for cy in range(R, h - R):
        for cx in range(R, w - R):
            if np.array_equal(frame[cy - R:cy + R + 1, cx - R:cx + R + 1][mask], want[mask]):
                found.append((cx, cy))
    return found, want


def main():
    nieten = load("hud_nieten")
    lebens = load("hud_lebensbalken")
    dome = nieten.dome_levels(R)
    folder = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv and len(sys.argv) > sys.argv.index("--") + 1 else os.path.join(REPO, "assets", "hud")

    cut = {}
    for name, scale in (("hud_parts_x2", 2), ("hud_parts", 1)):
        table = {p["name"]: p for p in json.load(open(os.path.join(folder, name + ".json"), encoding="utf-8"))["parts"]}
        atlas = lebens.read_png(os.path.join(folder, name + ".png"))

        def crop(p):
            return atlas[p["y"]:p["y"] + p["h"], p["x"]:p["x"] + p["w"]]

        cut[scale] = (crop(table["frame_life"]), crop(table["life_rivet"]), table["frame_life"], table["life_rivet"])

    fails = []
    frame2, rivet2, pf2, pr2 = cut[2]
    frame1, rivet1, _pf1, _pr1 = cut[1]
    if not np.array_equal(frame1, frame2[::2, ::2]):
        fails.append("frame_life im einfachen Atlas ist nicht jedes zweite Pixel des doppelten")
    if not np.array_equal(rivet1, rivet2[::2, ::2]):
        fails.append("life_rivet im einfachen Atlas ist nicht jedes zweite Pixel des doppelten")

    corner, _ = rivets(frame2, dome, nieten.SIL)
    print("Nieten auf frame_life (doppeltes Raster, x, y):", sorted(corner))
    if not corner:
        fails.append("keine Eckniete auf frame_life gefunden (Muster oder Lage stimmen nicht)")
    for cx, _cy in corner:
        if cx > 4 * R + 2:
            fails.append("Niete in frame_life bei x=%d (doppeltes Raster): rechts der linken Ecke, das Spiel koennte sie anschneiden" % cx)

    single, want = rivets(rivet2, dome, nieten.SIL)
    if single != [(4, 4)]:
        fails.append("life_rivet ist keine einzelne Halbkugel mit Mitte (4, 4): %s" % single)
    if int((rivet2[:, :, 3] > 0).sum()) != int(want[:, :, 3].astype(bool).sum()):
        fails.append("life_rivet enthaelt mehr als die Halbkugel")
    body = pf2["body"]
    rim_bottom = body[1] + body[3] - 1
    centre_y = pr2["layoutY"] - pf2["layoutY"] + 4
    print("life_rivet: Mitte y=%d im Bild der Fassung, unterer Rand bis y=%d (doppeltes Raster)" % (centre_y, rim_bottom))
    if not (rim_bottom - 2 * R <= centre_y <= rim_bottom):
        fails.append("life_rivet liegt senkrecht nicht auf dem unteren Rand von frame_life (Mitte y=%d, Rand bis %d)" % (centre_y, rim_bottom))

    for f in fails:
        print("FEHLER:", f)
    if fails:
        print("%d Fehler" % len(fails))
        sys.exit(1)
    print("OK: frame_life traegt nur die linke Eckniete, life_rivet ist eine ganze Halbkugel auf dem unteren Rand, beide Atlanten stimmen")


main()
