"""Schriftband in der eigenen Schrift (schrift.py): dunkler Streifen mit silberner Zeile, etwa unter einem GIF.

    blender --background --python tools/steam/textband.py -- --auftraege auftraege.json

Jeder Auftrag ist {aus, text, breite, hoehe[, bild]}. Die Zeile wird mittig gesetzt und schrumpft, bis sie mit Rand in die Breite passt. Kein Werbetext auf Capsules:
das Band ist nur für Bilder in der Beschreibung oder in Ankündigungen gedacht.
"""
import argparse
import json
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bildhilfe as bh  # noqa: E402
import schrift  # noqa: E402

GRUND = np.array((14, 12, 20), np.float32)            # das Violettschwarz der Gewoelbe
LINIE = np.array((110, 30, 40), np.float32)           # dunkles Blutrot als Trennstrich
OBEN = np.array((240, 242, 246), np.float32)          # Silber, oben hell
UNTEN = np.array((168, 174, 190), np.float32)


def band(text, breite, hoehe):
    versal = int(hoehe * 0.50)
    while True:
        maske, oberkante = schrift.maske(text, "lombarde", versal)
        if maske.shape[1] <= breite - 16 or versal <= 8:
            break
        versal -= 1
    bild = np.zeros((hoehe, breite, 3), np.float32) + GRUND
    bild[:2] = LINIE
    x = (breite - maske.shape[1]) // 2
    y = int(round((hoehe - versal) / 2 - oberkante)) + 1
    voll = np.zeros((hoehe, breite), np.float32)
    ys, ye = max(0, y), min(hoehe, y + maske.shape[0])
    voll[ys:ye, x:x + maske.shape[1]] = maske[ys - y:ye - y]
    schatten = np.zeros_like(voll)
    schatten[2:, 2:] = voll[:-2, :-2]
    bild = bild * (1 - 0.8 * schatten[..., None])
    verlauf = np.clip((np.arange(hoehe) - (hoehe - versal) / 2) / versal, 0, 1)[:, None, None]
    farbe = OBEN * (1 - verlauf) + UNTEN * verlauf
    return bild * (1 - voll[..., None]) + farbe * voll[..., None]


def auftrag(a):
    """Ein Band schreiben; mit "bild" wird es unter das geladene Bild gesetzt."""
    streifen = band(a["text"], a["breite"], a["hoehe"])
    if a.get("bild"):
        streifen = np.concatenate([bh.load_png(a["bild"])[..., :3], streifen], axis=0)
    bh.save_png(streifen, a["aus"])


if __name__ == "__main__":
    p = argparse.ArgumentParser()
    p.add_argument("--auftraege", required=True, help="JSON-Liste aus {aus, text, breite, hoehe[, bild]}")
    a = p.parse_args(sys.argv[sys.argv.index("--") + 1:])
    with open(a.auftraege, encoding="utf-8") as datei:
        for eintrag in json.load(datei):
            auftrag(eintrag)
