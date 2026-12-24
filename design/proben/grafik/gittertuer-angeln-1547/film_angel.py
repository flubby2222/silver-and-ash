"""Einzelbilder der Nahansicht der oberen Angel während der Öffnung (#1547), Fassung A, ein Bild je Tick.

Oben Schnitt von oben (gleich über dem Zapfenkopf abgeschnitten), unten schräg von der Spielerseite; links Runde 1 um die
Achse aus #1539, rechts das neue Modell. Die Winkel kommen aus zeitverlauf.csv von #1539 (Zeiten dort unverändert).
Aufruf: blender --background --python-exit-code 1 --python film_angel.py -- <Ausgabeordner>
"""
import math
import os
import shutil
import sys

import bpy
import numpy as np
from mathutils import Vector

HIER = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HIER)
import ansichten as A  # noqa: E402
psx = A.psx

VERLAUF = os.path.join(HIER, "..", "..", "animation", "gittertuer-1539", "zeitverlauf.csv")
VORLAUF, ENDE = 12, 156


def main():
    ordner = os.path.abspath(sys.argv[sys.argv.index("--") + 1])
    os.makedirs(ordner, exist_ok=True)
    with open(VERLAUF, encoding="utf-8") as datei:
        grad = {int(z.split(";")[0]): float(z.split(";")[2]) for z in datei.read().split()[1:]}
    bpy.ops.wm.read_factory_settings(use_empty=True)
    psx.setup_render(427, 400)
    kamera = psx.camera()
    modelle = [(A.laden(A.VORHER), A.ALT_ACHSE), (A.laden(A.NACHHER), A.NEU_ACHSE)]
    rahmen = A.laden(A.RAHMEN)
    bpy.context.view_layer.update()
    for o in rahmen:
        psx.write_light(o)

    fertig = {}
    for bild in range(VORLAUF + ENDE + 1):
        winkel = round(grad[max(bild - VORLAUF, 0)], 2)
        pfad = os.path.join(ordner, "frame-%04d.png" % bild)
        if os.path.exists(pfad):                      # ein abgebrochener Lauf macht hier weiter
            fertig.setdefault(winkel, pfad)
            continue
        if winkel in fertig:
            shutil.copyfile(fertig[winkel], pfad)
            continue
        zeilen = []
        for oben in (True, False):
            kacheln = []
            for netze, achse in modelle:
                A.drehen(netze, achse, winkel)
                if oben:
                    kamera.data.type, kamera.data.ortho_scale = "ORTHO", 0.52
                    kamera.data.clip_start = 1.1            # schneidet alles über z 1,8 weg
                    psx.aim(kamera, Vector((0.70, 0.10, 2.9)), Vector((0.70, 0.10, 1.0)))
                else:
                    kamera.data.type, kamera.data.angle_y = "PERSP", math.radians(45)
                    kamera.data.clip_start = 0.02
                    psx.aim(kamera, Vector((0.46, -0.50, 2.20)), Vector((0.78, 0.10, 1.62)))
                passes = psx.render_passes("angel_%d" % os.getpid(), set(netze) | set(rahmen))
                kacheln.append(psx.compose(passes, "spiel"))
            zeilen.append(psx.side_by_side(kacheln, gap=4))
        psx.save_png(np.concatenate(zeilen[::-1], axis=0), pfad)    # Bildzeilen laufen von unten nach oben
        fertig[winkel] = pfad
    print("BILDER", VORLAUF + ENDE + 1, "verschieden", len(fertig))


main()
