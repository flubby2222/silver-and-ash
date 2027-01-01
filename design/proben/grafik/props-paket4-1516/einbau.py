"""Props Paket 4 (#1516), Einbau ins Spiel (#1531): die Stuecke mit hoechstens 400 Dreiecken (heil) und 600 (zerbrochen).

Aufruf aus der Wurzel des Repositorys (normales Python 3, ohne Blender):
    python design/proben/grafik/props-paket4-1516/einbau.py [--ordner ZIEL]
Schreibt prop_<name>.glb und .png nach assets/models/.

Vorlage sind die abgenommenen Modelle unter modell/ und die zerbrochenen Zustaende der Betbank aus zerbrochen-1533/
(Issue #1533). Hier wird nichts neu gebaut und nichts neu gemalt: Die Eckpunkte wandern nur so, dass der Ursprung unten in
der Mitte des Trefferkoerpers liegt, und was kein Trefferkoerper ist (Huegel und Brocken am Grabkreuz), kommt in einen
eigenen Knoten. Dreiecke, UVs und Textur bleiben, wie sie abgenommen sind.

Kamin, Karren, Kronleuchter, Regal und Buecherstapel liegen ueber dem Richtwert und kommen nicht ins Spiel.
"""
import argparse
import json
import os
import struct

HIER = os.path.dirname(os.path.abspath(__file__))
WURZEL = os.path.abspath(os.path.join(HIER, "..", "..", "..", ".."))
MODELL = os.path.join(HIER, "modell")
BRUCH = os.path.join(HIER, "..", "zerbrochen-1533", "modell")

FLOAT, UINT16 = 5126, 5123
BREITE = {"VEC2": 2, "VEC3": 3}
HUEGEL_BIS = 0.22       # Huegel und Brocken reichen hoechstens so hoch; Sockel und Kreuz darueber


def lesen(pfad):
    daten = open(pfad, "rb").read()
    n = struct.unpack("<I", daten[12:16])[0]
    return json.loads(daten[20:20 + n]), daten[28 + n:]


def werte(j, binaer, nummer):
    """Die Werte eines Accessors als Liste von Tupeln."""
    a = j["accessors"][nummer]
    sicht = j["bufferViews"][a["bufferView"]]
    ab = sicht.get("byteOffset", 0) + a.get("byteOffset", 0)
    breite = BREITE.get(a["type"], 1)
    zeichen = {FLOAT: "f", UINT16: "H"}[a["componentType"]]
    flach = struct.unpack_from("<%d%s" % (a["count"] * breite, zeichen), binaer, ab)
    return [flach[i:i + breite] for i in range(0, len(flach), breite)]


def koerper(punkte, dreiecke):
    """Zusammenhaengende Koerper: Dreiecke, die sich einen Ort teilen (die UV-Naehte verdoppeln Eckpunkte)."""
    eltern = {}

    def wurzel(x):
        while eltern.setdefault(x, x) != x:
            eltern[x] = eltern[eltern[x]]
            x = eltern[x]
        return x

    orte = [tuple(round(c, 4) for c in p) for p in punkte]
    for d in dreiecke:
        for i in d[1:]:
            eltern[wurzel(orte[i])] = wurzel(orte[d[0]])
    gruppen = {}
    for d in dreiecke:
        gruppen.setdefault(wurzel(orte[d[0]]), []).append(d)
    return list(gruppen.values())


def schreiben(pfad, quelle, binaer, knoten, mitte):
    """knoten: [(name, dreiecke)]; jeder bekommt eigene Eckpunkte, um `mitte` (x, z) verschoben."""
    teil = quelle["meshes"][quelle["nodes"][0]["mesh"]]["primitives"][0]
    arten = teil["attributes"]
    spalten = {art: werte(quelle, binaer, nr) for art, nr in arten.items()}
    indizes = None
    puffer, sichten, accessoren, meshes, nodes = bytearray(), [], [], [], []

    def sicht(inhalt, ziel=None):
        while len(puffer) % 4:
            puffer.append(0)
        s = {"buffer": 0, "byteOffset": len(puffer), "byteLength": len(inhalt)}
        if ziel:
            s["target"] = ziel
        puffer.extend(inhalt)
        sichten.append(s)
        return len(sichten) - 1

    for name, dreiecke in knoten:
        benutzt = sorted({i for d in dreiecke for i in d})
        neu = {alt: k for k, alt in enumerate(benutzt)}
        primitiv = {"attributes": {}, "material": teil["material"]}
        for art, nr in arten.items():
            liste = [spalten[art][i] for i in benutzt]
            if art == "POSITION":
                liste = [(p[0] - mitte[0], p[1], p[2] - mitte[1]) for p in liste]
            art_ = quelle["accessors"][nr]
            roh = struct.pack("<%df" % (len(liste) * len(liste[0])), *[c for w in liste for c in w])
            a = {"bufferView": sicht(roh, 34962), "componentType": FLOAT, "count": len(liste), "type": art_["type"]}
            if art == "POSITION":
                gelesen = struct.unpack("<%df" % (len(liste) * 3), roh)
                a["min"] = [min(gelesen[k::3]) for k in range(3)]
                a["max"] = [max(gelesen[k::3]) for k in range(3)]
            primitiv["attributes"][art] = len(accessoren)
            accessoren.append(a)
        indizes = [neu[i] for d in dreiecke for i in d]
        accessoren.append({"bufferView": sicht(struct.pack("<%dH" % len(indizes), *indizes), 34963),
                           "componentType": UINT16, "count": len(indizes), "type": "SCALAR"})
        primitiv["indices"] = len(accessoren) - 1
        nodes.append({"mesh": len(meshes), "name": name})
        meshes.append({"name": name, "primitives": [primitiv]})

    bilder = []
    for bild in quelle["images"]:
        s = quelle["bufferViews"][bild["bufferView"]]
        ab = s.get("byteOffset", 0)
        bilder.append(dict(bild, bufferView=sicht(binaer[ab:ab + s["byteLength"]])))
    while len(puffer) % 4:
        puffer.append(0)

    j = {k: quelle[k] for k in ("asset", "materials", "textures", "samplers", "scene") if k in quelle}
    j.update(scenes=[{"name": "Scene", "nodes": list(range(len(nodes)))}], nodes=nodes, meshes=meshes,
             accessors=accessoren, bufferViews=sichten, buffers=[{"byteLength": len(puffer)}], images=bilder)
    text = json.dumps(j, separators=(",", ":")).encode()
    text += b" " * (-len(text) % 4)
    with open(pfad, "wb") as f:
        f.write(struct.pack("<4sII", b"glTF", 2, 12 + 8 + len(text) + 8 + len(puffer)))
        f.write(struct.pack("<I4s", len(text), b"JSON") + text)
        f.write(struct.pack("<I4s", len(puffer), b"BIN\0") + puffer)


def huelle(punkte, dreiecke):
    p = [punkte[i] for d in dreiecke for i in d]
    return [min(q[k] for q in p) for k in range(3)], [max(q[k] for q in p) for k in range(3)]


# name im Spiel: (Vorlage, Vorlage fuer den Ursprung - alle Zustaende eines Stuecks wandern gleich)
STUECKE = {
    "prop_betbank": (os.path.join(MODELL, "betbank"), "betbank"),
    "prop_betbank_damaged": (os.path.join(BRUCH, "betbank_angeschlagen"), "betbank"),
    "prop_betbank_broken": (os.path.join(BRUCH, "betbank_zerbrochen"), "betbank"),
    "prop_teppich": (os.path.join(MODELL, "teppich"), "teppich"),
    "prop_grabkreuz": (os.path.join(MODELL, "grabkreuz"), "grabkreuz"),
}


def teile(vorlage):
    j, binaer = lesen(vorlage + ".glb")
    teil = j["meshes"][j["nodes"][0]["mesh"]]["primitives"][0]
    assert len(j["nodes"]) == 1 and "translation" not in j["nodes"][0], vorlage
    punkte = werte(j, binaer, teil["attributes"]["POSITION"])
    flach = [i for (i,) in werte(j, binaer, teil["indices"])]
    dreiecke = [flach[k:k + 3] for k in range(0, len(flach), 3)]
    knoten = [("body", dreiecke)]
    if os.path.basename(vorlage) == "grabkreuz":
        alle = koerper(punkte, dreiecke)
        flache = [d for k in alle if huelle(punkte, k)[1][1] <= HUEGEL_BIS for d in k]
        hohe = [d for k in alle if huelle(punkte, k)[1][1] > HUEGEL_BIS for d in k]
        assert flache and hohe, "Huegel und Kreuz nicht getrennt"
        knoten = [("body", hohe), ("mound", flache)]
    return j, binaer, punkte, knoten


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--ordner", default=os.path.join(WURZEL, "assets", "models"))
    ordner = ap.parse_args().ordner
    mitten = {}
    for name, (vorlage, stueck) in STUECKE.items():
        j, binaer, punkte, knoten = teile(vorlage)
        if stueck not in mitten:                    # der heile Stand kommt zuerst und gibt den Ursprung vor
            lo, hi = huelle(punkte, knoten[0][1])
            mitten[stueck] = ((lo[0] + hi[0]) / 2, (lo[2] + hi[2]) / 2)
        mitte = mitten[stueck]
        schreiben(os.path.join(ordner, name + ".glb"), j, binaer, knoten, mitte)
        with open(vorlage + ".png", "rb") as f, open(os.path.join(ordner, name + ".png"), "wb") as g:
            g.write(f.read())
        for knotenname, dreiecke in knoten:
            lo, hi = huelle(punkte, dreiecke)
            print("%-22s %-6s dreiecke=%-4d min=%s max=%s" % (
                name, knotenname, len(dreiecke),
                [round(lo[0] - mitte[0], 3), round(lo[1], 3), round(lo[2] - mitte[1], 3)],
                [round(hi[0] - mitte[0], 3), round(hi[1], 3), round(hi[2] - mitte[1], 3)]))


if __name__ == "__main__":
    main()
