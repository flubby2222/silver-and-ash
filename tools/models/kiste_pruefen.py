"""Prueft die Truhe (assets/models/chest.glb) in jeder Stellung des Oeffnens (Issue #1338): kein Teil unter dem Boden,
kein bewegtes Schlossteil (Kasten, Riegel) mit einem Dreieck von Korpus, Schild oder Deckel in der Begrenzungsbox
ueberlappend, kein Deckeleck im Inneren des Korpus. Die Stellungen rechnet das Skript selbst nach den Formeln der
Bewegungsprobe #1336 (Fassung B) - dieselben Formeln wie SilverAndAsh.Core/Presentation/ChestOpening.cs, dessen Tests
sie als Zahlen pruefen. Ausserdem die Dreieckszahlen (192 / 12 / 204 / 16 / 12 / 12).

Aufruf (Blenders Python bringt NumPy mit; das Systempython hat es nicht):
    "D:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python tools/models/kiste_pruefen.py -- [chest.glb]
Ausgabe: je Pruefung eine Zeile "OK" oder "FEHLER", am Ende Zusammenfassung; Rueckgabewert 0 oder 1.
"""
import json
import math
import os
import struct
import sys

import numpy as np

TOLERANZ = 1e-6  # Meter (0,001 mm)
ERWARTET = {"base": 192, "glow": 12, "lid": 204, "lock": 16, "padlock": 12, "hasp": 12}
ENTRIEGELN = 42
DECKEL = 24


def lade(pfad):
    raw = open(pfad, "rb").read()
    end = 20 + struct.unpack_from("<I", raw, 12)[0]
    doc = json.loads(raw[20:end])
    buf = raw[end + 8:]

    def lies(index, breite, dtype):
        a = doc["accessors"][index]
        v = doc["bufferViews"][a["bufferView"]]
        return np.frombuffer(buf, dtype, a["count"] * breite, v.get("byteOffset", 0) + a.get("byteOffset", 0)).reshape(-1, breite)

    teile = {}
    for knoten in doc["nodes"]:
        prim = doc["meshes"][knoten["mesh"]]["primitives"][0]
        pos = lies(prim["attributes"]["POSITION"], 3, "<f4").astype(np.float64) + np.array(knoten.get("translation", [0, 0, 0]))
        idx = lies(prim["indices"], 1, "<u2").reshape(-1, 3)
        teile[knoten["name"]] = (pos, idx, np.array(knoten.get("translation", [0, 0, 0]), dtype=np.float64))
    return teile


def rx(grad):
    c, s = math.cos(math.radians(grad)), math.sin(math.radians(grad))
    return np.array([[1, 0, 0], [0, c, -s], [0, s, c]])


def rz(grad):
    c, s = math.cos(math.radians(grad)), math.sin(math.radians(grad))
    return np.array([[c, -s, 0], [s, c, 0], [0, 0, 1]])


def ramp(t, a, b):
    return min(1.0, max(0.0, (t - a) / (b - a)))


def schloss(t):
    """Stellung von Kasten und Riegel (Fassung B der Probe #1336): (Drehpunkt Kasten, Drehung Kasten, Drehpunkt Riegel, Drehung Riegel)."""
    heben = 0.015 * ramp(t, 0, 3)
    kipp = 74 * (1 - (1 - ramp(t, 3, 9)) ** 2) - 16 * ramp(t, 9, 13)
    schwung = 68 * math.sin(ramp(t, 9, 25) * 1.95)
    fall = ramp(t, 25, ENTRIEGELN - 4)
    winkel = schwung + 26 * fall
    c, s = math.cos(math.radians(winkel)), math.sin(math.radians(winkel))
    boden = 0.17 * c + 0.10 * s
    prall = 0.018 * math.sin(math.pi * ramp(t, ENTRIEGELN - 4, ENTRIEGELN - 1))
    drehpunkt = np.array([0.13 * fall, 0.375 * (1 - fall ** 2) + boden * fall ** 2 + prall, 0.4 + 0.050 * ramp(t, 0, 10) + 0.085 * fall])
    riegel = drehpunkt + np.array([(0.015 - heben) * s, (heben - 0.015) * c, 0.0])
    return drehpunkt, rz(winkel), riegel, rz(winkel) @ rx(kipp)


def deckelwinkel(t):
    if t <= 0:
        return 0.0
    if t < 7:
        return 1.4 * (t / 7) ** 3
    if t < 10:
        return 1.4 * (1 - ((t - 7) / 3) ** 3)
    return 113 * ((t - 10) / 14) ** 2.2 if t < DECKEL else 113.0


def dreiecke(pos, idx):
    return pos[idx]  # (n, 3, 3)


def boxen(tris):
    return tris.min(axis=1), tris.max(axis=1)


def ueberlappt(box_a, box_b):
    (amin, amax), (bmin, bmax) = box_a, box_b
    return (amin[:, None, :] < bmax[None, :, :] - TOLERANZ).all(-1) & (amax[:, None, :] > bmin[None, :, :] + TOLERANZ).all(-1)


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
    pfad = args[0] if args else os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "assets", "models", "chest.glb")
    teile = lade(pfad)
    fehler = 0

    def melde(ok, text):
        nonlocal fehler
        fehler += 0 if ok else 1
        print(("OK     " if ok else "FEHLER ") + text)

    for name, n in ERWARTET.items():
        melde(len(teile[name][1]) == n, f"{name}: {len(teile[name][1])} Dreiecke (erwartet {n})")

    ruhe = {"padlock": teile["padlock"][2], "hasp": teile["hasp"][2]}
    fest = {n: dreiecke(teile[n][0], teile[n][1]) for n in ("base", "lock", "lid")}
    fest_boxen = {n: boxen(t) for n, t in fest.items() if n != "lid"}
    koerper = boxen(np.concatenate([fest["base"], fest["lock"]]))
    base_min, base_max = teile["base"][0].min(0), teile["base"][0].max(0)

    # 1. Schlossteile: Ticks 0..41 (danach unsichtbar), nie unter dem Boden, nie in einem Dreieck-Kasten von Korpus/Schild.
    schlecht = []
    for t in range(0, ENTRIEGELN):
        drehpunkt, d_kasten, riegel, d_riegel = schloss(t)
        for name, ort, dreh in (("padlock", drehpunkt, d_kasten), ("hasp", riegel, d_riegel)):
            pos = (teile[name][0] - ruhe[name]) @ dreh.T + ort
            tris = dreiecke(pos, teile[name][1])
            if pos[:, 1].min() < -TOLERANZ:
                schlecht.append(f"Tick {t} {name}: unter dem Boden bei y = {pos[:, 1].min():.5f}")
            for ziel, zbox in (("Korpus", boxen(fest["base"])), ("Schild", boxen(fest["lock"])), ("Deckel", boxen(fest["lid"]))):
                treffer = ueberlappt(boxen(tris), zbox)
                if treffer.any():
                    schlecht.append(f"Tick {t} {name} ueberlappt {ziel} ({int(treffer.sum())} Dreieckspaare)")
    melde(not schlecht, f"Kasten und Riegel, Ticks 0 bis {ENTRIEGELN - 1}: unter dem Boden oder in Korpus, Schild, Deckel" + ("" if not schlecht else "\n  " + "\n  ".join(schlecht[:12])))

    # 2. Deckel: Ticks 0..24 (unverschlossen) - nie unter dem Boden, keine Ecke im Inneren des Korpus.
    gelenk = teile["lid"][2]
    schlecht = []
    for t in range(0, DECKEL + 1):
        pos = (teile["lid"][0] - gelenk) @ rx(-deckelwinkel(t)).T + gelenk
        if pos[:, 1].min() < -TOLERANZ:
            schlecht.append(f"Tick {t}: Deckel unter dem Boden, y = {pos[:, 1].min():.5f}")
        innen = ((pos > base_min + 0.001) & (pos < base_max - 0.001)).all(1)
        if innen.any():
            schlecht.append(f"Tick {t}: {int(innen.sum())} Deckelecken im Korpus")
    melde(not schlecht, f"Deckel, Ticks 0 bis {DECKEL}: unter dem Boden oder im Korpus" + ("" if not schlecht else "\n  " + "\n  ".join(schlecht[:12])))

    print("FEHLER GESAMT:", fehler)
    return 1 if fehler else 0


if __name__ == "__main__":
    sys.exit(main())
