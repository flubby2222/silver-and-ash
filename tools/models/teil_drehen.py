"""Dreht Teile eines .glb um ihren Drehpunkt und schreibt je Winkel eine neue Datei: eine Haltung ansehen, ohne das Spiel zu starten
(Maul offen, Arm gebeugt). Das Netz bleibt gleich, nur die Drehung des Knotens kommt dazu; Kinder drehen nicht mit, weil unsere
Modelle flache Knoten haben. Ohne Blender lauffaehig (normales Python 3).

Aufruf (aus dem Repository-Wurzelverzeichnis):
    python tools/models/teil_drehen.py assets/models/ghoul.glb tmp/kiefer jaw --winkel 0,-38,-46
schreibt tmp/kiefer/ghoul_jaw_000.glb, ghoul_jaw_-38.glb, ghoul_jaw_-46.glb. Danach etwa tools/rundum-blatt.py --wie-spiel darauf.
Achtung: durchblick_pruefen.py liest nur die Verschiebung der Knoten, nicht die Drehung; auf diese Dateien angewandt prueft es weiter
die Ruhehaltung.

Die Winkel zaehlen wie `Rig.Lift` im Spiel: positiv hebt, was vorn liegt, negativ senkt es (Maul auf). Mehrere Teile mit Komma.
--achse x (Vorgabe), y oder z in glTF-Achsen (x seitlich, y oben, z vorn); fuer y und z gilt die Rechte-Hand-Regel.
"""
import argparse
import json
import math
import os
import struct


def gedreht(daten, teile, achse, grad):
    laenge = struct.unpack_from("<I", daten, 12)[0]
    kopf = json.loads(daten[20:20 + laenge])
    offen = set(teile)
    for knoten in kopf["nodes"]:
        if knoten.get("name") in offen:
            offen.discard(knoten["name"])
            if "rotation" in knoten or "matrix" in knoten or knoten.get("children"):
                raise SystemExit(f"{knoten['name']}: hat schon eine Drehung oder Kinder, das kann dieses Werkzeug nicht")
            halb = math.radians(-grad if achse == "x" else grad) / 2
            knoten["rotation"] = [math.sin(halb) if a == achse else 0.0 for a in "xyz"] + [math.cos(halb)]
    if offen:
        raise SystemExit(f"Teil fehlt im Modell: {', '.join(sorted(offen))}")
    text = json.dumps(kopf, separators=(",", ":")).encode("utf-8")
    text += b" " * (-len(text) % 4)
    rest = daten[20 + laenge:]
    return struct.pack("<4sII", b"glTF", 2, 20 + len(text) + len(rest)) + struct.pack("<I4s", len(text), b"JSON") + text + rest


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("glb")
    ap.add_argument("ordner")
    ap.add_argument("teile")
    ap.add_argument("--winkel", required=True, help="Grad, mit Komma getrennt")
    ap.add_argument("--achse", choices="xyz", default="x")
    a = ap.parse_args()
    daten = open(a.glb, "rb").read()
    os.makedirs(a.ordner, exist_ok=True)
    stamm = os.path.splitext(os.path.basename(a.glb))[0]
    for w in a.winkel.split(","):
        ziel = os.path.join(a.ordner, f"{stamm}_{a.teile.replace(',', '+')}_{float(w):03g}.glb")
        with open(ziel, "wb") as f:
            f.write(gedreht(daten, a.teile.split(","), a.achse, float(w)))
        print(ziel)


if __name__ == "__main__":
    main()
