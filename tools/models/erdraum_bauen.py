"""Erdraum (Issue #1416): die Holzteile des Geheimraums "nook" als Modelle fuers Spiel, nach dem angenommenen Probestueck
design/proben/grafik/erdraum-paket4-1402. Formen, Masse und Seeds sind dieselben; weniger Dreiecke hat nur das Joch
(holzverbau.schlank). Haufen, Wurzeln und der Erdstaub auf dem Holz haben die Farben der Fassung r2 (holzverbau.ERDFASSUNG).
Den Durchbruch in der Mauer baut erdraum_durchbruch.py.

Aufruf (aus dem Repository-Wurzelverzeichnis), danach python tools/models/checksums.py:
    blender -b -t 2 --factory-startup --python-exit-code 1 --python tools/models/erdraum_bauen.py [-- [<Ausgabeordner>] [--erde r1]
        [--mit-tuerstock]]

--mit-tuerstock baut auch den Tuerstock, der mit Runde 2 entfiel; mit --erde r1 entstehen die Farben der ersten Fassung.

Schreibt erde_joch, erde_haufen, erde_wurzeln, erde_decke_1..5 und erde_wand_1..5 (.glb mit eigenem Atlas)
nach assets/models. Kein Zufall ohne Seed: zwei Laeufe liefern gleiche Dateien. Wo was steht: assets/rooms/secret/nook.fittings.
"""
import os
import shutil
import sys
import tempfile

HIER = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HIER))
sys.path.insert(0, HIER)
sys.dont_write_bytecode = True
import bpy  # noqa: E402
import numpy as np  # noqa: E402

import holzverbau as HV  # noqa: E402
from psx import export_glb, export_material, save_image  # noqa: E402

RICHTWERT = 400                                                 # Dreiecke je Requisite (Art Bible)
S, H = 6.0, 4.0                                                 # Tiefe und Hoehe des Raums
OEFFNUNG = 3.5                                                  # Hoehe der Tuerzelle im Spiel
JOCHE = (0.14, 1.9, 3.75, 6.25, 8.1, 9.86)                      # Lage der Joche, x ab der Innenecke
# Bretter je Feld (Hoehe, Breite): meist dicht am Fuss, wo die Erde drueckt; einzelne hoeher, keine Leiter
WANDBRETTER = (((0.17, 0.26), (0.45, 0.24), (0.72, 0.22)), ((1.3, 0.22),), ((0.18, 0.28), (0.5, 0.24)),
               ((2.05, 0.22), (2.3, 0.2)), ((0.19, 0.27), (0.46, 0.22)))


def vier(x0, x1, y0, y1, z0, z1):
    """Ebenes Viereck aus zwei Grenzwerten je Achse (eine Achse hat gleiche Werte)."""
    if x0 == x1:
        p = [(x0, y0, z0), (x0, y1, z0), (x0, y1, z1), (x0, y0, z1)]
    elif y0 == y1:
        p = [(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)]
    else:
        p = [(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0)]
    return [np.array(q, float) for q in p]


def teile(mit_tuerstock=False):
    """Name -> (Bau, Texeldichte, Verdecker, Strahlweite)."""
    out = {
        "joch": (HV.schlank(HV.joch(S, H, seed=1), ringe_weg={"kappe": (1, 4)}), 64.0,
                 [vier(-1, 1, 0, H, 0, 0), vier(-1, 1, 0, H, S, S), vier(-1, 1, 0, 0, 0, S), vier(-1, 1, H, H, 0, S)], 0.3),
        "tuerstock": (HV.schlank(HV.tuerstock(hoehe=OEFFNUNG - 0.3)), 64.0,
                      [vier(-1, -1, 0, H, -0.6, 0.6), vier(1, 1, 0, H, -0.6, 0.6), vier(-1, 1, 0, 0, -0.6, 0.6)], 0.3),
        "haufen": (HV.erdhaufen(), 48.0, [vier(-1, 1, 0, 1, 0, 0), vier(-1, 1, 0, 0, 0, 1)], 0.2),
        "wurzeln": (HV.wurzeln(), 48.0, [vier(-1, 1, 0, 0, -1, 1)], 0.15),
    }
    for n, (a, b) in enumerate(zip(JOCHE[:-1], JOCHE[1:])):
        balken = [vier(-0.14, 0.14, H - 0.07, H - 0.07, 0, S), vier(b - a - 0.14, b - a + 0.14, H - 0.07, H - 0.07, 0, S),
                  vier(-1, 4, H, H, 0, S)]
        out[f"decke_{n + 1}"] = (HV.deckenverzug(b - a, H, S, seed=5 + 2 * n), 48.0, balken, 0.2)
        out[f"wand_{n + 1}"] = (HV.wandverzug(b - a, WANDBRETTER[n], seed=7 + n), 48.0, [vier(-1, 4, 0, H, 0, 0)], 0.2)
    if not mit_tuerstock:
        del out["tuerstock"]
    return out


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    mit_tuerstock = "--mit-tuerstock" in args
    if "--erde" in args:
        HV.ERDFASSUNG = args.pop(args.index("--erde") + 1)
        assert HV.ERDFASSUNG in ("r1", "r2"), HV.ERDFASSUNG
    ordner = [a for a in args if not a.startswith("--")]
    ziel = os.path.abspath(ordner[0]) if ordner else os.path.join(ROOT, "assets", "models")
    os.makedirs(ziel, exist_ok=True)
    bilder = tempfile.mkdtemp(prefix="erdraum_")               # der Atlas steckt in der .glb
    try:
        for name, (bau, dichte, verdecker, weite) in teile(mit_tuerstock).items():
            bpy.ops.wm.read_factory_settings(use_empty=True)
            voll = "erde_" + name
            bild, infos = HV.malen(bau, dichte, verdecker, bvh_weite=weite)
            img = save_image(voll, bild, os.path.join(bilder, voll + ".png"))
            coll = bpy.data.collections.new(voll)
            bpy.context.scene.collection.children.link(coll)
            ob = HV.objekte(bau, infos, export_material(voll, img), coll, voll)
            zahl = len(ob.data.polygons)
            assert zahl <= RICHTWERT, f"{voll}: {zahl} Dreiecke, Richtwert {RICHTWERT}"
            export_glb([ob], os.path.join(ziel, voll + ".glb"))
            print("TRIS", voll, zahl, "Atlas", tuple(img.size))
    finally:
        shutil.rmtree(bilder)


if __name__ == "__main__":
    main()
