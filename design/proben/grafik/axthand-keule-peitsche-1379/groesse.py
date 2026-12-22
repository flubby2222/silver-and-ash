"""Groesse und Lage der Waffe im Bild (854 x 480), heute gegen neu, nur aus den Ecken der Waffe (ohne Aermel und Hand):
Laenge (Bildpunkt von z = 0 auf der Achse bis zum oberen Ende), Breite und Hoehe des Kopfs quer zur Achse und der Abstand
der naechsten Kopf-Ecke zum Fadenkreuz, je Phase.

  blender -b -t 2 --factory-startup --python groesse.py -- <club|whip> <haltung_oder_lage.json[:nr]>
"""
import json
import math
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import faust as F  # noqa: E402

NH = F.NH
FP = 240 / math.tan(math.radians(35))
KOPF_AB = {"club": 0.13, "whip": 0.15}


def scr(P, M):
    Q = (np.c_[P, np.ones(len(P))] @ M)[:, :3]
    return np.stack([427 + Q[:, 0] / Q[:, 2] * FP, 240 - Q[:, 1] / Q[:, 2] * FP], 1)


def masse(V, art, G):
    a = scr(np.array(((0, 0, 0), (0, 0, V[:, 2].max())), float), G)
    achse = (a[1] - a[0]) / np.linalg.norm(a[1] - a[0])
    quer = np.array((-achse[1], achse[0]))
    kopf = scr(V[V[:, 2] >= KOPF_AB[art]], G)
    return (float(np.linalg.norm(a[1] - a[0])), float(np.ptp(kopf @ quer)), float(np.ptp(kopf @ achse)),
            float(np.linalg.norm(kopf - (427, 240), axis=1).min()), np.round(kopf.mean(0)).astype(int).tolist())


def main():
    a = sys.argv[sys.argv.index("--") + 1:]
    art, datei = a[0], a[1]
    nr = 0
    if not os.path.exists(datei):
        datei, nr = datei.rsplit(":", 1)
    e = json.load(open(datei))
    e = e[int(nr)] if isinstance(e, list) else e
    wname, teil = F.WAFFEN[art]
    F.bpy.ops.wm.read_factory_settings(use_empty=True)
    V = F.ecken(F.laden(F.modelle(wname))[teil]) * NH.datei_werte(art)[2]
    BG = NH.biegung() @ NH.griff_heute(art)
    Dw = np.array(e["ruhe_versatz_waffenraum"]) if "ruhe_versatz_waffenraum" in e else BG @ np.array(e["D"]) @ np.linalg.inv(BG)
    for n, p, w in NH.PHASEN:
        G = NH.biegung(p, w) @ NH.griff_heute(art, p, w)
        for wer, M in (("heute", G), ("neu", Dw @ G)):
            l, b, h, k, m = masse(V, art, M)
            print("GROESSE", art, n, wer, "laenge_px %.0f kopf_breite_px %.0f kopf_hoehe_px %.0f kopf_zum_kreuz_px %.0f" % (l, b, h, k),
                  "kopfmitte", m)


if __name__ == "__main__":
    main()
