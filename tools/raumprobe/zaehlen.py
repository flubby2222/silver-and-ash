"""Dreiecke eines Raums aus der zahlen.txt von raumprobe.sh: Flaechen des Levels (je 2) und die Modelle darin.

Aufruf: python tools/raumprobe/zaehlen.py <zahlen.txt> [weitere ...]
"""
import collections
import json
import os
import struct
import sys

MODELLE = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "assets", "models")


def dreiecke(name):
    name, endung, teile = name.partition(".glb")            # "datei.glb:bowl,coals": nur diese Knoten
    name, teile = name + endung, teile.strip(":")
    with open(os.path.join(MODELLE, name), "rb") as f:
        f.read(12)
        laenge, _ = struct.unpack("<II", f.read(8))
        gltf = json.loads(f.read(laenge))
    anzahl = 0
    for knoten in gltf["nodes"]:
        if "mesh" not in knoten or (teile and knoten.get("name") not in teile.split(",")):
            continue
        for p in gltf["meshes"][knoten["mesh"]]["primitives"]:
            anzahl += gltf["accessors"][p["indices"] if "indices" in p else p["attributes"]["POSITION"]]["count"] // 3
    return anzahl


for pfad in sys.argv[1:]:
    woerter = [z.split() for z in open(pfad, encoding="utf-8-sig") if z.strip() and not z.startswith("#")]
    flaechen = sum(int(w[1]) for w in woerter if w[0] == "faces")
    modelle = collections.Counter(" ".join(w[1:]) for w in woerter if w[0] == "model")
    summe = 2 * flaechen
    print(f"{pfad}\n  Waende, Boden, Decke: {summe}")
    for name, n in sorted(modelle.items()):
        d = dreiecke(name)
        summe += n * d
        print(f"  {n} x {os.path.basename(name)}: {d} -> {n * d}")
    print(f"  Summe: {summe}")
