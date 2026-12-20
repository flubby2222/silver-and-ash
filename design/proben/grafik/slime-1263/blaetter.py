"""Probeblaetter zum Slime (#1263): je Entwurf ein Blatt (3 m und 5 m aus Spielersicht, Groessenreihe, vier Nahansichten)
und eine Uebersicht aller Entwuerfe. Aufruf (TEMP auf D:):
    blender --background --python design/proben/grafik/slime-1263/blaetter.py
"""
import os
import sys

import numpy as np

HIER = os.path.dirname(os.path.abspath(__file__))
WURZEL = os.path.abspath(os.path.join(HIER, "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(WURZEL, "tools", "models"))
import blatt  # noqa: E402
from psx import save_png  # noqa: E402

MOD = os.path.join(HIER, "modelle")
BILD = os.path.join(HIER, "bilder")
os.makedirs(BILD, exist_ok=True)
NAMEN = {"a": "A  Grabschleim (gruen)", "b": "B  Blutklumpen (rot)", "c": "C  Wachskerze (blau)"}


def lade(d, g, tag, nur=None):
    return blatt.lade_glb(os.path.join(MOD, f"slime_{d}_{g}.glb"), f"{tag}_{d}_{g}")


def titel(img, s):
    blatt.text(img, s, 10, 6, size=22)
    return img


def blatt_entwurf(d, ghul, ghul_objs):
    gross, mittel, klein = lade(d, "gross", "s"), lade(d, "mittel", "s"), lade(d, "klein", "s")
    alle = gross + mittel + klein
    blatt.platziere(ghul_objs, (1.2, 0, 0), 0)
    blatt.platziere(gross, (0, 0, 0), 0)
    blatt.platziere(mittel, (60, 0, 60)); blatt.platziere(klein, (60, 0, 60))
    r3 = blatt.spiel(gross + ghul_objs + blatt.RAUM, distanz=3.0)
    r5 = blatt.spiel(gross + ghul_objs + blatt.RAUM, distanz=5.0)
    # Groessenreihe bei 4 m
    blatt.platziere(klein, (-1.7, 0, 0)); blatt.platziere(mittel, (-0.9, 0, 0)); blatt.platziere(gross, (0.35, 0, 0))
    blatt.platziere(ghul_objs, (1.7, 0, 0))
    reihe = blatt.spiel(alle + ghul_objs + blatt.RAUM, distanz=4.0)
    blatt.platziere(gross, (0, 0, 0)); blatt.platziere(mittel, (60, 0, 60)); blatt.platziere(klein, (60, 0, 60))
    blatt.platziere(ghul_objs, (60, 0, 60))
    nah = [blatt.nah(gross, v, size=(427, 240)) for v in ("vorn", "Seite", "hinten", "schräg oben")]
    sheet = blatt.blatt_leer(1000, 1708)
    blatt.blit(sheet, titel(r3, f"{NAMEN[d]}  3 m, gross, Ghul daneben"), 0, 40)
    blatt.blit(sheet, titel(r5, "5 m"), 854, 40)
    blatt.blit(sheet, titel(reihe, "4 m: klein, mittel, gross, Ghul"), 0, 520)
    for i, im in enumerate(nah):
        blatt.blit(sheet, im, 854 + (i % 2) * 427, 520 + (i // 2) * 240)
    blatt.text(sheet, "Nahansicht: vorn, Seite (oben)  hinten, schraeg oben (unten)", 860, 1000 - 34, size=16)
    save_png(sheet[::-1], os.path.join(BILD, f"blatt_{d}.png"))
    for o in alle:
        blatt.platziere([o], (60, 0, 60))
    return gross


def main():
    blatt.start()
    ghul = blatt.lade_glb(os.path.join(WURZEL, "assets", "models", "ghoul.glb"), "ghul")
    fled = blatt.lade_glb(os.path.join(WURZEL, "assets", "models", "bat.glb"), "bat")
    blatt.platziere(fled, (60, 0, 60))
    for d in "abc":
        blatt_entwurf(d, None, ghul)
    # Uebersicht
    gs = {d: lade(d, "gross", "u") for d in "abc"}
    for d, x in zip("abc", (-2.0, -0.3, 1.4)):
        blatt.platziere(gs[d], (x, 0, 0))
    blatt.platziere(ghul, (3.0, 0, 0), 0)
    blatt.platziere(fled, (-3.4, 1.7, 0.5), 0)
    sicht = sum(gs.values(), []) + ghul + fled + blatt.RAUM
    u3 = blatt.spiel(sicht, distanz=4.0)
    u5 = blatt.spiel(sicht, distanz=6.0)
    sheet = blatt.blatt_leer(1000, 854)
    blatt.blit(sheet, titel(u3, "A  B  C  Ghul  Fledermaus  (4 m)"), 0, 40)
    blatt.blit(sheet, titel(u5, "6 m"), 0, 520)
    save_png(sheet[::-1], os.path.join(BILD, "uebersicht.png"))


main()
