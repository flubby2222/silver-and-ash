"""Misst die Ghul-Trefferposen aus dem Probecode an den Netzpunkten von assets/models/ghoul.glb.

Eingabe ist eine CSV, die ein kleines Konsolenprogramm aus SilverAndAsh.Core schreibt (Zeile:
"Variante|Richtung|Haltung|Serie|Tick|base-oder-hit|slip;16*11 Zahlen", Zeilenvektor-Matrizen in der Reihenfolge von
GhoulPose.Parts). Aufruf: python messen.py <frames.csv> <ghoul.glb>  (braucht numpy, z. B. das Python aus Blender).
"""
import json
import struct
import sys

import numpy as np

NAMEN = ["torso", "head", "jaw", "upper_arm_nx", "forearm_nx", "upper_arm_px", "forearm_px", "thigh_nx", "shin_nx", "thigh_px", "shin_px"]
KONTAKT = {4: [0.055, -0.3924, 0.4168], 6: [-0.055, -0.3924, 0.3668], 8: [0.0147, -0.078, -0.3945], 10: [-0.0147, -0.078, -0.3945]}


def netze(pfad):
    daten = open(pfad, "rb").read()
    laenge = struct.unpack_from("<I", daten, 12)[0]
    kopf = json.loads(daten[20:20 + laenge])
    roh = daten[28 + laenge:]
    ergebnis = {}
    for knoten in kopf["nodes"]:
        if "mesh" not in knoten:
            continue
        punkte = []
        for teil in kopf["meshes"][knoten["mesh"]]["primitives"]:
            zugriff = kopf["accessors"][teil["attributes"]["POSITION"]]
            sicht = kopf["bufferViews"][zugriff["bufferView"]]
            start = sicht.get("byteOffset", 0) + zugriff.get("byteOffset", 0)
            schritt = sicht.get("byteStride", 12)
            for i in range(zugriff["count"]):
                punkte.append(struct.unpack_from("<3f", roh, start + i * schritt))
        ergebnis[knoten["name"]] = np.c_[np.array(punkte), np.ones(len(punkte))]
    return ergebnis


def main():
    ecken = netze(sys.argv[2])
    posen = {}
    for zeile in open(sys.argv[1]):
        schluessel, *werte = zeile.rstrip().split(";")
        var, richtung, haltung, serie, tick, art, _ = schluessel.split("|")
        posen[(var, richtung, haltung, serie, int(tick), art)] = np.array(werte, float).reshape(11, 4, 4)

    punkte = lambda m: [(ecken[n] @ m[i])[:, :3] for i, n in enumerate(NAMEN)]
    for var in ("A", "B"):
        boden, gleiten, abgehoben, sprung = 0.0, 0.0, 0.0, 0.0
        for (v, richtung, haltung, serie, tick, art), m in posen.items():
            if v != var or art != "hit" or tick >= 100:
                continue
            basis = posen[(v, richtung, haltung, serie, tick, "base")]
            tief = min(p[:, 1].min() for p in punkte(m))
            tief_basis = min(p[:, 1].min() for p in punkte(basis))
            boden = min(boden, tief - min(tief_basis, -0.02))
            for i, c in KONTAKT.items():
                p = (np.r_[c, 1] @ m[i])[:3]
                q = (np.r_[c, 1] @ basis[i])[:3]
                if q[1] > 0.05:
                    continue
                if p[1] < q[1] + 0.025:
                    gleiten = max(gleiten, float(np.hypot(p[0] - q[0], p[2] - q[2])))
                else:
                    abgehoben = max(abgehoben, float(np.linalg.norm(p - q)))
            if serie == "0" and 0 < tick <= 40:
                vor = posen[(v, richtung, haltung, serie, tick - 1, art)]
                sprung = max(sprung, max(np.linalg.norm(a - b, axis=1).max() for a, b in zip(punkte(vor), punkte(m))))
        print("Variante %s: unter Boden zusätzlich %.1f cm, Auflage gleitet %.1f cm, hebt ab bis %.1f cm, "
              "größter Sprung je Tick nach dem Treffer %.0f cm" % (var, -boden * 100, gleiten * 100, abgehoben * 100, sprung * 100))
        reihe = []
        for tick in range(40):
            a = punkte(posen[(var, "vorn", "ruhe", "1", tick, "hit")])
            b = punkte(posen[(var, "vorn", "ruhe", "1", tick + 1, "hit")])
            reihe.append(max(np.linalg.norm(x - y, axis=1).max() for x, y in zip(a, b)) * 100)
        print("  drei Treffer (Tick 0, 10, 34), größte Änderung je Tick in cm: " + " ".join("%d" % round(x) for x in reihe))


main()
