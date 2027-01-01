"""Props Paket 5 (#1521), Einbau ins Spiel (#1544): die Stuecke mit hoechstens 400 Dreiecken.

Aufruf aus der Wurzel des Repositorys (normales Python 3, ohne Blender):
    python design/proben/grafik/props-paket5-1521/einbau.py [--ordner ZIEL]
Schreibt prop_schutthaufen.glb/.png und prop_kerzengruppe.png nach assets/models/.

Hier wird nichts neu gebaut und nichts neu gemalt. Beim Schutthaufen (modell/) bleiben Dreiecke, UVs und Textur, wie sie
abgenommen sind: Was vorn als Auslauf ueber den Trefferkoerper hinausreicht, kommt in einen eigenen Knoten "crumbs" (wie
der Huegel am Grabkreuz), und alle Eckpunkte wandern 8,5 cm nach vorn, damit hinten nichts in der Wand steckt. Mit dem
ganzen Umriss (1,19 m tief) kaeme in einem Gang von einer Zelle Breite kein Ghul an ihm vorbei. Das Modell der
Kerzengruppe ist schon seit #1585 im Spiel (tools/models/gorms_halle/bestand_holen.py); hier kommt nur sein Bild als Datei
dazu. Der Tonkrug ist seit #1867 drin.

Fassstapel (992 Dreiecke, zerbrochen 876), kopflose Statue (536), grosser Kerzenstaender (796), Laterne (590) und
Spinnweben A (496) liegen ueber dem Richtwert 400 (zerbrochen 600) und kommen ohne Ja des Menschen nicht ins Spiel.
"""
import argparse
import importlib.util
import json
import os
import struct

HIER = os.path.dirname(os.path.abspath(__file__))
MODELLE = os.path.normpath(os.path.join(HIER, "..", "..", "..", "..", "assets", "models"))
GRENZE = 400
KOERPER_TIEF = 0.96     # Trefferkoerper in PropLibrary.RubbleHeap: 1,69 x 0,96 m, 0,95 m hoch
VOR = 0.085             # so weit wandert der Haufen nach vorn, damit hinten nichts in der Wand steckt

# Lesen und Schreiben der .glb mit mehreren Knoten kommt aus dem Einbau von Paket 4.
_spec = importlib.util.spec_from_file_location("einbau4", os.path.join(HIER, "..", "props-paket4-1516", "einbau.py"))
P4 = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(P4)


def schutthaufen(quelle, ziel):
    """Dieselben Dreiecke in zwei Knoten: "rubble" (Trefferkoerper) und "crumbs" (der Auslauf davor)."""
    j, binaer = P4.lesen(quelle)
    teil = j["meshes"][j["nodes"][0]["mesh"]]["primitives"][0]
    assert len(j["nodes"]) == 1 and "translation" not in j["nodes"][0], quelle
    punkte = P4.werte(j, binaer, teil["attributes"]["POSITION"])
    flach = [i for (i,) in P4.werte(j, binaer, teil["indices"])]
    dreiecke = [flach[k:k + 3] for k in range(0, len(flach), 3)]
    grenze = KOERPER_TIEF / 2 - VOR
    haufen = [d for d in dreiecke if max(punkte[i][2] for i in d) <= grenze]
    auslauf = [d for d in dreiecke if max(punkte[i][2] for i in d) > grenze]
    P4.schreiben(ziel, j, binaer, [("rubble", haufen), ("crumbs", auslauf)], (0.0, -VOR))
    for name, liste in (("rubble", haufen), ("crumbs", auslauf)):
        lo, hi = P4.huelle(punkte, liste)
        print(name, len(liste), [round(lo[0], 3), round(lo[1], 3), round(lo[2] + VOR, 3)],
              [round(hi[0], 3), round(hi[1], 3), round(hi[2] + VOR, 3)])


def bild_und_dreiecke(roh):
    """Das eingebettete PNG und die Zahl der Dreiecke einer .glb-Datei."""
    n = struct.unpack("<I", roh[12:16])[0]
    j = json.loads(roh[20:20 + n])
    binaer = roh[28 + n:]
    sicht = j["bufferViews"][j["images"][0]["bufferView"]]
    ab = sicht.get("byteOffset", 0)
    dreiecke = sum(j["accessors"][t["indices"]]["count"] // 3 for m in j["meshes"] for t in m["primitives"])
    return binaer[ab:ab + sicht["byteLength"]], dreiecke


def lesen(pfad):
    with open(pfad, "rb") as datei:
        return datei.read()


def schreiben(pfad, roh):
    with open(pfad, "wb") as datei:
        datei.write(roh)


def main():
    frage = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    frage.add_argument("--ordner", default=MODELLE)
    ziel = frage.parse_args().ordner
    os.makedirs(ziel, exist_ok=True)

    quellen = {
        "schutthaufen": os.path.join(HIER, "modell", "schutthaufen.glb"),
        "kerzengruppe": os.path.join(MODELLE, "prop_kerzengruppe.glb"),
    }
    for name, quelle in quellen.items():
        roh = lesen(quelle)
        bild, dreiecke = bild_und_dreiecke(roh)
        if dreiecke > GRENZE:
            raise SystemExit("%s hat %d Dreiecke, ueber dem Richtwert %d" % (name, dreiecke, GRENZE))
        if name == "schutthaufen":
            schutthaufen(quelle, os.path.join(ziel, "prop_%s.glb" % name))
        schreiben(os.path.join(ziel, "prop_%s.png" % name), bild)
        print(name, dreiecke)


if __name__ == "__main__":
    main()
