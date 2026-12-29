"""Blaetter fuer die Drop-Modelle (#999): Blatt 1 aus 3 m und 5 m in Spielersicht samt angenommener Beute zum Vergleich,
Blatt 2 Nahaufnahmen (vorn, Seite, hinten, schraeg oben), dazu ein Bild in Spielaufloesung (854 x 480).

Aufruf: blender --background --python blaetter.py -- <absoluter Ausgabeordner>   (TEMP auf einen Ordner auf D:)
Liest modelle/*.glb im Ordner dieses Skripts und vergleich/*.glb (angenommene Beute-Stuecke aus Issue #1000).
"""
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(HERE))))
sys.path.insert(0, os.path.join(ROOT, "tools", "models"))
import blatt  # noqa: E402
from psx import save_png  # noqa: E402

DROPS = ["club_drop", "axe_drop", "whip_drop"]
VGL = ["phiole_a", "schluessel_a", "silber_a"]
LIFT = {"phiole_a": 0.12, "schluessel_a": 0.18, "silber_a": 0.0}


def lade():
    t = {}
    for n in DROPS:
        t[n] = blatt.lade_glb(os.path.join(HERE, "modelle", n + ".glb"), n)
        sc = blatt.lege_wie_spiel(t[n])
        print("MASSSTAB", n, round(sc, 3))
    for n in VGL:
        t[n] = blatt.lade_glb(os.path.join(HERE, "vergleich", n + ".glb"), n)
    return t


def aufstellen(t, yaw):
    xs = {"club_drop": -1.0, "axe_drop": -0.4, "whip_drop": 0.2, "phiole_a": 0.7, "schluessel_a": 1.05, "silber_a": 1.4}
    for n, o in t.items():
        blatt.platziere(o, (xs[n], LIFT.get(n, 0.0), 0), yaw)


def main():
    out = sys.argv[sys.argv.index("--") + 1]
    os.makedirs(out, exist_ok=True)
    blatt.start()
    t = lade()
    alle = [o for v in t.values() for o in v]
    sicht = alle + blatt.RAUM
    aufstellen(t, 20)
    b3 = blatt.spiel(sicht, 3.0)
    b5 = blatt.spiel(sicht, 5.0)
    save_png(b5[::-1], os.path.join(out, "spiel_854x480_5m.png"))
    # Blatt 1: oben 3 m, unten 5 m, rechts daneben der 5-m-Ausschnitt (Mitte, 4-fach, Punktfilter)
    h, w = b3.shape[:2]
    sheet = np.zeros((h * 2 + 60, w, 3))
    sheet[:] = 18
    blatt.text(sheet, "Drop-Modelle #999 - Spielersicht 854x480: oben 3 m, unten 5 m (links Keule, Axt, Peitsche; rechts Phiole, Schluessel, Silber = angenommen)", 8, 4, 18)
    blatt.blit(sheet, b3, 0, 30)
    blatt.blit(sheet, b5, 0, 30 + h)
    save_png(sheet[::-1], os.path.join(out, "blatt1_3m_5m.png"))
    # Ausschnitt 5 m vergroessert
    cy, cx = h // 2 + 25, w // 2
    crop = b5[cy - 70:cy + 70, cx - 213:cx + 213]
    save_png(blatt.vergroessern(crop, 3)[::-1], os.path.join(out, "ausschnitt_5m_x3.png"))
    # Blatt 2: Nahaufnahmen, je Modell eine Zeile mit vier Ansichten (ohne Nebel); zuerst nur eines sichtbar
    ansichten = ["vorn", "Seite", "hinten", "schräg oben"]
    namen = DROPS
    sz = 300
    sh2 = np.zeros((len(namen) * (sz + 24) + 30, sz * 4, 3))
    sh2[:] = 18
    blatt.text(sh2, "Drop-Modelle #999 - Nahaufnahmen: vorn, Seite, hinten, schraeg oben (so wie das Spiel sie legt, ohne Drehung)", 8, 4, 18)
    for i, n in enumerate(namen):
        blatt.verstecke(*t.values())
        for o in t[n]:
            o.hide_render = False
            o.hide_viewport = False
        blatt.platziere(t[n], (0, 0.12, 0), 0)
        blatt.text(sh2, n, 8, 30 + i * (sz + 24), 18)
        for j, v in enumerate(ansichten):
            try:
                img = blatt.nah(t[n], v)
            except Exception as e:  # unbekannte Ansicht
                print("ANSICHT?", v, e)
                continue
            blatt.blit(sh2, img, j * sz, 30 + i * (sz + 24) + 24)
    save_png(sh2[::-1], os.path.join(out, "blatt2_nah.png"))


if __name__ == "__main__":
    main()
