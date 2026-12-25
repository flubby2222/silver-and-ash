"""Zeigt ein .glb unter Spielbedingungen, ohne das Spiel zu starten: Steingang, Laterne, Nebel als Sichtgrenze und 15 Bit
mit 4x4-Bayer-Koernung (Durchgaenge aus psx.py), 854 x 480, Augenhoehe 1,6 m, 70 Grad Bildwinkel. Mehrere Modelle geben
je eine Zeile mit gleicher Kamera (vorher/nachher). Dazu der Kneif-Test: Bild auf 1/n verkleinert und wieder vergroessert.

Aufruf:
  blender --background --python tools/models/spielbild.py -- <aus.png> <modell.glb> [<modell.glb> ...]
      [--abstand 2,4,10] [--drehung 35] [--ziel 1.1] [--ohne hat] [--kneif 8]

  --abstand  Entfernungen der Kamera in Metern, je Entfernung ein Bild in der Zeile
  --drehung  Drehung der Figur um die Hochachse in Grad (0 = Blick in die Kamera)
  --ziel     Hoehe des Punkts, auf den die Kamera blickt, in Metern
  --ohne     Netze weglassen, deren Name mit einem der Praefixe beginnt (Komma)
  --kneif    n > 1: zusaetzlich <aus>_kneif.png mit jeder Kachel auf 1/n und zurueck

Kein Ersatz fuer das Foto-Skript des Spiels: Licht je Ecke wie in LookSettings.cs, aber Lampen und Effekte des Levels fehlen.
Erstellt fuer die Ueberholung des Jaegers (Issue #1411); vorher baute sich jedes Probestueck diese Szene selbst.
"""
import os as _os, sys as _sys; _sys.path.append(_os.path.join(_os.path.dirname(_os.path.abspath(__file__)), ".."))
import arbeitsordner  # noqa: E402,F401  temporary files go to tmp/t of this worktree (#1563)
import argparse
import math
import os
import sys
import tempfile

import bpy
import numpy as np
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import psx  # noqa: E402

BREITE, HOEHE, AUGE, BILDWINKEL = 854, 480, 1.6, 70


def laden(pfad, ohne, drehung):
    vorher = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=pfad)
    netze = []
    for o in [o for o in bpy.data.objects if o not in vorher]:
        if o.type != "MESH" or any(o.name.startswith(p) for p in ohne):
            continue
        welt = o.matrix_world.copy()
        o.parent = None
        o.matrix_world = Matrix.Rotation(math.radians(drehung), 4, "Z") @ welt
        for i, m in enumerate(o.data.materials):
            bild = next(n.image for n in m.node_tree.nodes if n.type == "TEX_IMAGE" and n.image)
            o.data.materials[i] = psx.pass_material(m.name, bild)
        netze.append(o)
    bpy.context.view_layer.update()
    for o in netze:
        psx.write_light(o)
    return netze


def kneifen(bild, n):
    h, w = bild.shape[0] // n * n, bild.shape[1] // n * n
    klein = bild[:h, :w].reshape(h // n, n, w // n, n, 3).mean(axis=(1, 3))
    return np.repeat(np.repeat(klein, n, axis=0), n, axis=1)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("aus")
    ap.add_argument("modelle", nargs="+")
    ap.add_argument("--abstand", default="2,4,10")
    ap.add_argument("--drehung", type=float, default=35)
    ap.add_argument("--ziel", type=float, default=1.1)
    ap.add_argument("--ohne", default="")
    ap.add_argument("--kneif", type=int, default=0)
    a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
    ohne = [p for p in a.ohne.split(",") if p]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    psx.setup_render(BREITE, HOEHE)
    raum = psx.build_room(psx.stone_textures(tempfile.gettempdir()))
    kamera = psx.camera()
    kamera.data.angle_y = math.radians(BILDWINKEL)
    figuren = [laden(p, ohne, a.drehung) for p in a.modelle]
    zeilen, gekniffen = [], []
    for i, netze in enumerate(figuren):
        kacheln = []
        for d in (float(x) for x in a.abstand.split(",")):
            psx.aim(kamera, Vector((0, -d, AUGE)), Vector((0, 0, a.ziel)))
            bild = psx.compose(psx.render_passes("spielbild_%d" % os.getpid(), set(raum) | set(netze)), "spiel")
            kacheln.append(bild[:, ::-1])                                     # Spiel rechnet linkshaendig
        zeilen.append(psx.side_by_side(kacheln))
        if a.kneif > 1:
            gekniffen.append(psx.side_by_side([kneifen(k, a.kneif) for k in kacheln]))
    aus = os.path.abspath(a.aus)
    psx.save_png(np.concatenate(zeilen[::-1], axis=0), aus)                  # Bildzeilen laufen von unten nach oben
    if gekniffen:
        psx.save_png(np.concatenate(gekniffen[::-1], axis=0), os.path.splitext(aus)[0] + "_kneif.png")


main()
