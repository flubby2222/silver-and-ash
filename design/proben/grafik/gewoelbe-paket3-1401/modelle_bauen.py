"""Probestueck Gewoelbe, Emporen, Treppen, Gelaender (Issue #1401): baut die Modelle (.glb) und ihre Atlanten.

Aufruf (aus dem Repository-Wurzelverzeichnis):
    "D:/Program Files/Blender Foundation/Blender 5.3/blender.exe" -b -t 2 --python design/proben/grafik/gewoelbe-paket3-1401/modelle_bauen.py -- [Namen ...]
Ohne Namen alle. `--ohne` backt ohne Schattierung (nur fuer das Vergleichsblatt, Ordner als naechstes Wort),
`--nach <Ordner>` schreibt woandershin (Farbproben). `--stand runde1` oder `runde2` baut mit den Skripten jener Runde aus dem
gleichnamigen Ordner; dann ist `--nach` Pflicht, damit der angenommene Stand nicht ueberschrieben wird.
Formen: tools/models/gewoelbe_bausteine.py, Atlas und Schattierung: tools/models/bauteil_kit.py. Nichts davon ist im Spiel.
"""

import os
import sys
import time

import bpy

HIER = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HIER, "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "tools", "models"))
if "--stand" in sys.argv:
    if "--nach" not in sys.argv:
        raise SystemExit("--stand braucht --nach <Ordner>")
    I = sys.argv.index("--stand")
    STAND = os.path.join(HIER, sys.argv[I + 1])
    if not os.path.isfile(os.path.join(STAND, "bauteil_kit.py")):
        raise SystemExit("Kein Skriptstand in " + STAND)
    sys.path.insert(0, STAND)
    del sys.argv[I:I + 2]

import bauteil_kit as kit  # noqa: E402
import gewoelbe_bausteine as gb  # noqa: E402
import psx  # noqa: E402


def umfeld(name):
    """Nachbarteile, die beim Backen Schatten werfen (Dreiecke in den Achsen des Stuecks)."""
    out = []
    if name.startswith(("gewoelbefeld", "gurtbogen_4", "gurtbogen_8")):
        f = 8.0 if name.endswith("8") else 4.0
        g, s, feld = gb.gurtbogen(f), gb.saeule_rund(2.0), gb.gewoelbefeld(f)
        c = f / 2
        if name.startswith("gewoelbefeld"):
            out += [g.dreiecke((0, 0, -c)), g.dreiecke((0, 0, c))]
            out += [d[..., ::-1] for d in out]
            out += [s.dreiecke((x, -2, z)) for x in (-c, c) for z in (-c, c)]
        else:
            out += [feld.dreiecke((0, 0, -c)), feld.dreiecke((0, 0, c)), s.dreiecke((-c, -2, 0)), s.dreiecke((c, -2, 0))]
    if name == "empore_stein_gewoelbe":
        g, s = gb.gurt_empore(), gb.saeule_rund(2.0)
        out += [g.dreiecke((0, 2, -2)), g.dreiecke((0, 2, 2))]
        out += [d[..., ::-1] + (0, 0, 0) for d in [g.dreiecke((0, 0, -2)), g.dreiecke((0, 0, 2))]]
        out[2] = out[2] + (0, 2, 0)
        out[3] = out[3] + (0, 2, 0)
        out += [s.dreiecke((x, 0, z)) for x in (-2, 2) for z in (-2, 2)]
    if name == "gurtbogen_empore":
        e = gb.empore_gewoelbe()
        out += [e.dreiecke((0, -2, -2))]
    return out


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    ordner, schatten = os.path.join(HIER, "modelle"), True
    if "--ohne" in argv:
        i = argv.index("--ohne")
        ordner, schatten = os.path.abspath(argv[i + 1]), False
        del argv[i:i + 2]
    if "--nach" in argv:
        i = argv.index("--nach")
        ordner = os.path.abspath(argv[i + 1])
        del argv[i:i + 2]
    os.makedirs(ordner, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    liste = gb.alle()
    summe = {}
    for name in argv or liste:
        t = time.time()
        bau, steht = liste[name]
        st = bau()
        boden = steht or name.startswith(("gelaender", "endpfosten", "treppenpfosten"))
        bild, uv, netze, bericht = kit.backen(st, umfeld(name), boden=boden, schattierung=schatten)
        im = psx.save_image(name, bild, os.path.join(ordner, name + ".png"))
        me = kit.netz(st, uv, netze, name)
        o = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(o)
        me.materials.append(psx.export_material(name, im))
        psx.export_glb([o], os.path.join(ordner, name + ".glb"))
        summe[name] = len(me.polygons)
        print("Modell: %-26s %4d Dreiecke, Atlas %3d x %3d, %2d Farben, %.0f s"
              % (name, len(me.polygons), *bericht["atlas"], bericht["farben"], time.time() - t), flush=True)


if __name__ == "__main__":
    main()
