"""Prueft die Nieten des Lebensbalkens (Issue #412, neu gefasst mit #1058, #973 und #1630).

Aufruf (Blender dient nur als Python mit numpy; nichts wird heruntergeladen):
  "D:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python tools/hud/hud_nieten_pruefen.py [-- <hud-Ordner>]

Ohne Ordner prueft es assets/hud. Das Spiel kuerzt die Lanze frame_life von rechts (HudLayout.CutFrame) und setzt die Nieten in der
Mitte zwischen zwei langen Strichen selbst (life_rivet_top auf dem oberen, life_rivet auf dem unteren Rand, LifeBar.Shape und
HudLayout.ArrangeLife). Die Setzregel der Nieten selbst prueft tools/design/metall.py beim Zeichnen (nieten_pruefen). Dieses Skript
prueft, in beiden Atlanten (einfach und doppelt):
  1. frame_life ist ab der Spalte FREI (hinter dem linken Ende) Spalte fuer Spalte gleich: Dort steht keine Niete, die der Zuschnitt
     anschneiden koennte.
  2. life_rivet und life_rivet_top sind nicht leer und liegen ganz im unteren beziehungsweise oberen Teil von frame_life.
Es beendet mit Fehlercode 1 bei jedem Fehler.
"""
import sys, os, json, importlib.util
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", ".."))
FREI = 16                # erste Spalte (Entwurfs-Einheiten), ab der frame_life ein gerades Stueck ist


def load(name):
    spec = importlib.util.spec_from_file_location(name, os.path.join(HERE, name + ".py"))
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


def main():
    lebens = load("hud_lebensbalken")
    folder = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv and len(sys.argv) > sys.argv.index("--") + 1 else os.path.join(REPO, "assets", "hud")

    fails = []
    for name, scale in (("hud_parts", 1), ("hud_parts_x2", 2)):
        table = {p["name"]: p for p in json.load(open(os.path.join(folder, name + ".json"), encoding="utf-8"))["parts"]}
        atlas = lebens.read_png(os.path.join(folder, name + ".png"))

        def crop(p):
            return atlas[p["y"]:p["y"] + p["h"], p["x"]:p["x"] + p["w"]]

        frame = crop(table["frame_life"])
        start = FREI * scale
        uneven = [x for x in range(start, frame.shape[1]) if not np.array_equal(frame[:, x], frame[:, start])]
        if uneven:
            fails.append("%s: frame_life ist nicht gerade ab Spalte %d (erste Abweichung %d)" % (name, start, uneven[0]))
        if not (frame[:, start, 3] > 0).any():
            fails.append("%s: frame_life ist in Spalte %d leer" % (name, start))

        for rivet, lower in (("life_rivet", True), ("life_rivet_top", False)):
            part = table[rivet]
            rows = np.nonzero(crop(part)[:, :, 3].any(1))[0]
            if rows.size == 0:
                fails.append("%s: %s ist leer" % (name, rivet))
                continue
            top = part["layoutY"] - table["frame_life"]["layoutY"] + int(rows[0])
            bottom = part["layoutY"] - table["frame_life"]["layoutY"] + int(rows[-1])
            middle = table["frame_life"]["h"] // 2
            print("%s: %s Zeilen %d bis %d der Fassung (Mitte %d)" % (name, rivet, top, bottom, middle))
            if top < 0 or bottom >= table["frame_life"]["h"] or (top < middle if lower else bottom >= middle):
                fails.append("%s: %s liegt nicht auf dem %s Rand" % (name, rivet, "unteren" if lower else "oberen"))

    for f in fails:
        print("FEHLER:", f)
    if fails:
        print("%d Fehler" % len(fails))
        sys.exit(1)
    print("OK: frame_life ist hinter dem linken Ende gerade, die Nieten liegen auf ihrem Rand")


main()
