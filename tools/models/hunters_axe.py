"""Jagdaxt des Jaegers (Hunter's Axe, Stufe Royal), Fassung "A mit Haken" aus dem Probestueck zu Issue #1448

Erzeuger fuer das Spiel (Issue #1541): ein Knoten "axe" mit Drehpunkt am Griff, Stiel entlang +z, Schneide nach -x,
Massstab 1,8 eingebacken, Textur 128 x 128 ohne Filterung. Ohne Hand: Die Faust ist ein eigenes Modell (melee_fist.py),
der Aermel ebenso (fist_sleeve.py); dieselbe Axtdatei liegt als Beute am Boden und steht auf der Karte.

Das Skript kopiert die Formen nicht, es laedt sie aus dem abgenommenen Probestueck
design/proben/grafik/jagdaxt-1448/jagdaxt.py. Bevor es etwas schreibt, baut es die Fassung einmal genau so wie die Probe
und vergleicht das Ergebnis Byte fuer Byte mit der abgenommenen Datei jagdaxt_a.glb; weicht es ab, bricht es ab.

Farben (Issue #1742): Die Probe malt mit der Hauptpalette, das Spiel zeigt nur die Waffenpalette (Art Bible, Farben, Regel 10).
Die Maler bleiben dieselben, getauscht werden die beiden Reihen, aus denen sie ihre Stufen nehmen (EISEN, HOLZ unten): Wange,
Auge und Haken neutraler Stahl wie am Gewehr, die geschliffene Schneide Klingensilber wie an der Silberklinge. Danach prueft
das Skript, dass Ecken, Normalen, UVs, Dreiecke und Knoten der Spieldatei Byte fuer Byte die der Probe sind (gleiche_form).

Aufruf (aus dem Repository-Wurzelverzeichnis):
    "D:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python-exit-code 1 --python tools/models/hunters_axe.py

Schreibt assets/models/hunters_axe.glb und assets/models/hunters_axe.png. Danach: python tools/models/checksums.py.
Herkunft: alles per Skript, nichts heruntergeladen. Die Vorgaengerin (C3 "Schartig", #201/#776) liegt weiter unter
design/proben/grafik/hunters-axe-201/.
"""

import os as _os, sys as _sys; _sys.path.append(_os.path.join(_os.path.dirname(_os.path.abspath(__file__)), ".."))
import arbeitsordner  # noqa: E402,F401  temporary files go to tmp/t of this worktree (#1563)
import json
import os
import struct
import sys
import tempfile

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
PROBE = os.path.join(ROOT, "design", "proben", "grafik", "jagdaxt-1448")
OUT_DIR = os.path.join(ROOT, "assets", "models")
NAME = "hunters_axe"

sys.path[:0] = [HERE, PROBE]
import jagdaxt  # noqa: E402
from textur_bausteine import palette_laden  # noqa: E402

WAF = {n: np.array(f, float) for n, f in palette_laden(os.path.join(ROOT, "assets", "palette", "waffenpalette.json")).items()}
STAHL, KLINGE = WAF["Waffe Stahl"], WAF["Klingensilber"]
# Stufe fuer Stufe in der Rolle der Reihe Eisen: 0 bis 5 Wange, Auge, Haken und Fugen, 5 bis 7 die geschliffene Schneide.
EISEN = np.array([WAF["Waffe Schwarz"][0], STAHL[0], STAHL[1], STAHL[3], STAHL[4], STAHL[5], KLINGE[4], KLINGE[7]])
# Ebenso fuer die Reihe Holz: 0 bis 3 Leder der Wicklung, 1 bis 5 Stiel und Schnur. Die Reihe der Waffenpalette ist enger als
# die alte; darum grosse Schritte und ab Stufe 3 die hellste, sonst laufen die Lagen der Wicklung ineinander.
HOLZ = WAF["Waffe Holz"][[0, 1, 3, 6, 6, 6]]


def inhalt(pfad):
    with open(pfad, "rb") as f:
        return f.read()


def zerlegt(pfad):
    """Kopf (JSON) einer .glb und ihre Datenbloecke; der Block des Bildes ist None."""
    d = inhalt(pfad)
    n = struct.unpack_from("<I", d, 12)[0]
    kopf, daten = json.loads(d[20:20 + n]), d[28 + n:]
    bilder = {b["bufferView"] for b in kopf["images"]}
    return kopf, [None if i in bilder else daten[v.get("byteOffset", 0):v.get("byteOffset", 0) + v["byteLength"]]
                  for i, v in enumerate(kopf["bufferViews"])]


def gleiche_form(a, b):
    """Sind Ecken, Normalen, UVs, Dreiecke und Knoten beider Dateien gleich (alles ausser Bild und Material)?"""
    (ka, da), (kb, db) = zerlegt(a), zerlegt(b)
    return da == db and all(ka.get(k) == kb.get(k) for k in ("accessors", "meshes", "nodes", "scenes"))


def main():
    with tempfile.TemporaryDirectory(dir=ROOT) as ordner:
        jagdaxt.ausgeben("a", ordner)
        if inhalt(os.path.join(ordner, "jagdaxt_a.glb")) != inhalt(os.path.join(PROBE, "jagdaxt_a.glb")):
            raise SystemExit("FEHLER: weicht von der abgenommenen Probe jagdaxt-1448/jagdaxt_a.glb ab")
        print("Byte-gleich zur abgenommenen Probe jagdaxt_a.glb")
    jagdaxt.EISEN, jagdaxt.HOLZ = EISEN, HOLZ
    jagdaxt.ausgeben("a", OUT_DIR, name=NAME)
    if not gleiche_form(os.path.join(OUT_DIR, NAME + ".glb"), os.path.join(PROBE, "jagdaxt_a.glb")):
        raise SystemExit("FEHLER: die Form weicht von der abgenommenen Probe ab")
    print("Form und UVs gleich der abgenommenen Probe, nur die Farben sind andere")


if __name__ == "__main__":
    main()
