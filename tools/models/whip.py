"""Peitsche des Jaegers (Whip), Entwurf B "Leder" (Issue #202) mit glattem Uebergang vom Griff zum Seil (Issue #984)

Erzeuger fuer das Spiel (Issues #786 und #1379): zwei Haltungen derselben Peitsche, je ein Knoten "handle" (Griff, Drehpunkt am
Ursprung der Hand, Griff entlang +z) und 14 starre Glieder "seg01" ... "seg14" mit Drehpunkt am Gliedanfang, jedes am
vorigen haengend. whip_rest.glb ist die Ruhe (Glieder kurz, zur Schlaufe gelegt), whip_strike.glb der Schlag (Glieder
lang, gerade entlang +z). Massstab 1,8 eingebacken, Textur 128 x 128 ohne Filterung, flach schattiert. Kein Aermel: das
Spiel nimmt den Aermel der Keule (club_hand.glb).

Das Skript kopiert die Formen nicht, es laedt sie aus den abgenommenen Probestuecken: den Griff und den Dolch aus
design/proben/grafik/whip-202/runde-1/peitsche.py (Entwurf B), Hals und Seil aus
design/proben/grafik/peitsche-uebergang-984/uebergang.py. Bevor es etwas schreibt, baut es beide Haltungen genau so wie die
Probe und vergleicht sie Byte fuer Byte mit deren whip_rest.glb und whip_strike.glb; weicht eine ab, bricht es ab. Erst
danach entstehen die Spieldateien. Sie unterscheiden sich von der Probe nur in den Farben: jede Stufe der Hauptpalette ist
durch eine Stufe der Waffenpalette ersetzt (REIHEN; Art Bible, Farben, Regel 10). Formen, Masse und Muster sind dieselben.

Aufruf (aus dem Repository-Wurzelverzeichnis, TEMP und TMP auf einen Zwischenordner setzen):
    "D:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python-exit-code 1 --python tools/models/whip.py

Schreibt assets/models/whip_rest.glb, assets/models/whip_strike.glb und assets/models/whip.png (das gemeinsame Bild
beider Haltungen; in den glb steckt es eingebettet). Danach: python tools/models/checksums.py.
Herkunft: alles per Skript, nichts heruntergeladen.
"""

import os as _os, sys as _sys; _sys.path.append(_os.path.join(_os.path.dirname(_os.path.abspath(__file__)), ".."))
import arbeitsordner  # noqa: E402,F401  temporary files go to tmp/t of this worktree (#1563)
import hashlib
import importlib.util
import json
import os
import sys
import tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
PROBE = os.path.join(ROOT, "design", "proben", "grafik", "whip-202", "runde-1")
UEBERGANG = os.path.join(ROOT, "design", "proben", "grafik", "peitsche-uebergang-984")
WAFFENPALETTE = os.path.join(ROOT, "assets", "palette", "waffenpalette.json")
OUT_DIR = os.path.join(ROOT, "assets", "models")
NAME = "whip"
FILES = {True: "whip_rest.glb", False: "whip_strike.glb"}

# Farben der Probe -> Reihe und Stufen der Waffenpalette, Stufe fuer Stufe. LEATHER malt Seil, Hals und Griffwicklung.
REIHEN = {"WOOD": ("Waffe Holz", (0, 2, 4, 6)), "LEATHER": ("Waffe Holz", (0, 2, 4, 6)), "SILVER": ("Waffe Silber", (2, 4, 5)),
          "GOLD": ("Waffe Messing", (3, 4, 5)), "DARKSTEEL": ("Waffe Stahl", (0, 1, 2))}

sys.path.insert(0, HERE)


def load_probe():
    """Die Bausteine der Probe (peitsche.py ohne ihren main-Teil) in einem eigenen Namensraum."""
    path = os.path.join(PROBE, "peitsche.py")
    with open(path, encoding="utf-8") as f:
        source = f.read().rpartition('if __name__ == "__main__":')[0]
    space = {"__file__": path, "__name__": "whip_probe"}
    exec(compile(source, path, "exec"), space)
    return space


def design_b(p):
    return next(d for d in p["DESIGNS"] if d.key == "b")


def waffenpalette():
    with open(WAFFENPALETTE, encoding="utf-8") as f:
        return {row["name"]: row["farben"] for row in json.load(f)["reihen"]}


def load_uebergang():
    """Das Probestueck #984; es importiert dieses Skript und haelt in p die Probe #202, in die sein main Hals und Seil einsetzt."""
    spec = importlib.util.spec_from_file_location("uebergang", os.path.join(UEBERGANG, "uebergang.py"))
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def export_game(p, rest, image_path, glb_path, palette=None):
    """Baut B wie export_design der Probe (gleiche Teile, gleiche Pruefung) und schreibt das Modell nach glb_path.
    palette: die erlaubten Farben; ohne Angabe die Akzentreihen der Hauptpalette wie in den Proben."""
    d = design_b(p)
    p["bpy"].ops.wm.read_factory_settings(use_empty=True)
    parts = p["build_whip"](d, rest)
    for part in parts:
        edges, open_e, multi, loose = p["closed_report"](part)
        assert open_e == 0 and multi == 0 and loose == 0, (part.name, open_e, multi, loose)
    tex = p["make_atlas"](d.painters)
    colors = {tuple(int(v) for v in c) for c in tex.reshape(-1, 3)}
    palette = {tuple(int(v) for v in c) for c in (palette or [c for row in p["_PAL"]["akzent"] for c in row["farben"]])}
    assert len(colors) <= 16 and colors <= palette, (len(colors), colors - palette)
    image = p["save_image"](NAME, tex, image_path)
    coll = p["bpy"].data.collections.new("Peitsche")
    p["bpy"].context.scene.collection.children.link(coll)
    mat = p["export_material"](NAME, image)
    objs = [part.build(coll, mat, smooth=False) for part in parts]
    tris = sum(len(o.data.polygons) for o in objs)
    p["pose"](objs, {}, root=p["Matrix"].Scale(p["SCALE"], 4))
    p["bake_scale"](objs)
    p["export_glb"](objs, glb_path)
    print(f"MODELL {os.path.basename(glb_path)}: {len(objs)} Teile, {tris} Dreiecke, {len(colors)} Farben, alle Teile geschlossen")


def sha256(path):
    with open(path, "rb") as f:
        return hashlib.sha256(f.read()).hexdigest()


def main():
    u = load_uebergang()
    p = u.p
    with tempfile.TemporaryDirectory() as folder:
        sys.argv = [sys.argv[0], "--", folder]
        u.main()
        for name in FILES.values():
            if sha256(os.path.join(folder, name)) != sha256(os.path.join(UEBERGANG, name)):
                raise SystemExit(f"FEHLER: {name} weicht von der abgenommenen Probe peitsche-uebergang-984/{name} ab")
            print(f"{name} Byte-gleich zur abgenommenen Probe:", sha256(os.path.join(UEBERGANG, name)))
    reihen = waffenpalette()
    for ramp, (row, steps) in REIHEN.items():
        p[ramp] = p["np"].array([reihen[row][i] for i in steps], float)
    os.makedirs(OUT_DIR, exist_ok=True)
    for rest in (True, False):
        export_game(p, rest, os.path.join(OUT_DIR, NAME + ".png"), os.path.join(OUT_DIR, FILES[rest]),
                    [c for row in reihen.values() for c in row])


if __name__ == "__main__":
    main()
