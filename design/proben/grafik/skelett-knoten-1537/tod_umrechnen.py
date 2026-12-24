"""Rechnet die Tabelle des Todes A (#1264, Körper über Stücknummern) auf die Knoten des neuen Modells um (#1537).

Aufruf (Python von Blender, braucht numpy):
    python tod_umrechnen.py <skelett_A.tod alt> <crossbow_skeleton_rest.glb neu> <skelett_A.tod neu> [<crossbow_skeleton_rest.glb alt>]

Format wie bisher ("TOD1", siehe gemeinsam.py von #1264), jetzt mit einem Körper je Knoten in der Reihenfolge des Rigs
(knoten.md): Ruheursprung = Drehpunkt des Knotens, Quaternion unverändert, Ort = Ort des Drehpunkts im Figurenraum. Ecke
= R(q) * Ecke im Knoten + Ort; es zählen also keine Eckennummern mehr, die Tabelle übersteht Änderungen am Netz.
Einziger Eingriff: In der alten Tabelle stehen Oberschenkel und Schienbeine bei Tick 0 bis 8,4 mm neben der Ruhelage
(messung.txt nennt 8,8 mm). Dieser Versatz wird in den ersten AUSBLENDEN Ticks herausgerechnet, damit nichts springt.
Prüft: Tick 0 ist die Ruhelage; mit dem alten Modell dazu, dass jede alte Ecke ab da in jedem Tick am selben Ort liegt.
"""
import json
import re
import struct
import sys
from pathlib import Path

import numpy as np

# Knoten, die es in der alten Tabelle nicht gab: sie gehen mit diesem Körper mit
MIT = {"hals": "brust", "sehne_r": "armbrust", "sehne_l": "armbrust", "bolzen": "armbrust", "bolzenspitze": "armbrust"}
AUSBLENDEN = 12
# Körpernummern der alten Tabelle (KNOCHEN in skelett.py, #1264)
ALT = ["schaedel", "kiefer", "brust", "becken", "oberarm_r", "unterarm_r", "hand_r", "oberarm_l", "unterarm_l", "hand_l",
       "oberschenkel_r", "oberschenkel_l", "schienbein_r", "schienbein_l", "fuss_r", "fuss_l", "armbrust", "koecher",
       "schulterstueck", "schurz", "lappen_r", "lappen_l"]


def lade_glb(pfad):
    """Name -> (Drehpunkt, Ecken relativ zum Drehpunkt)."""
    d = Path(pfad).read_bytes()
    n = struct.unpack_from("<I", d, 12)[0]
    j, start = json.loads(d[20:20 + n]), 28 + n
    teile = {}
    for k in j["nodes"]:
        a = j["accessors"][j["meshes"][k["mesh"]]["primitives"][0]["attributes"]["POSITION"]]
        v = j["bufferViews"][a["bufferView"]]
        assert "byteStride" not in v
        ecken = np.frombuffer(d, "<f4", a["count"] * 3, start + v.get("byteOffset", 0) + a.get("byteOffset", 0))
        teile[k["name"]] = (np.array(k.get("translation", (0, 0, 0)), float), ecken.reshape(-1, 3).astype(float))
    return teile


def lies(pfad):
    d = Path(pfad).read_bytes()
    assert d[:4] == b"TOD1"
    nk, nt = struct.unpack_from("<ii", d, 4)
    ruhe = np.frombuffer(d, "<f4", nk * 3, 12).reshape(nk, 3).astype(float)
    o = 12 + nk * 12
    (anzahl,), o = struct.unpack_from("<i", d, o), o + 4
    teile = {}
    for _ in range(anzahl):
        (ln,) = struct.unpack_from("<i", d, o)
        name = d[o + 4:o + 4 + ln].decode()
        (ne,) = struct.unpack_from("<i", d, o + 4 + ln)
        o += 8 + ln
        teile[name] = np.frombuffer(d, np.uint8, ne, o).astype(int)
        o += ne
    return ruhe, teile, np.frombuffer(d, "<f4", nt * nk * 7, o).reshape(nt, nk, 7).astype(float)


def drehe(q, p):
    """Punkte p (n x 3) mit Quaternion q (x, y, z, w)."""
    u, w = q[:3], q[3]
    t = 2 * np.cross(u, p)
    return p + w * t + np.cross(u, t)


def mal(a, b):
    """Erst b, dann a."""
    return np.array([*(a[3] * b[:3] + b[3] * a[:3] + np.cross(a[:3], b[:3])), a[3] * b[3] - a[:3] @ b[:3]])


def ohne_startversatz(bahn, drehpunkt):
    """Zieht den Unterschied zwischen Tick 0 und der Ruhelage ab, sanft auslaufend."""
    x0, zurueck = bahn[0, :3].copy(), bahn[0, 3:] * (-1, -1, -1, 1)
    aus = bahn.copy()
    for t in range(AUSBLENDEN):
        u = t / AUSBLENDEN
        w = 1 - u * u * (3 - 2 * u)
        teil = zurueck * w + np.array((0, 0, 0, 1 - w))         # winzige Winkel: linear mischen genügt
        q = bahn[t, 3:]
        aus[t, 3:] = mal(q, teil / np.linalg.norm(teil))
        aus[t, :3] = bahn[t, :3] - w * drehe(mal(q, zurueck), (x0 - drehpunkt)[None])[0]
    return aus


def main():
    quelle, modell, ziel = sys.argv[1:4]
    ruhe, teile, bilder = lies(quelle)
    knoten = lade_glb(modell)
    # Reihenfolge des Rigs aus der Tabelle neben diesem Skript
    namen = re.findall(r"^\| \d+ \| `(\w+)`", (Path(__file__).parent / "knoten.md").read_text(encoding="utf-8"), re.M)
    assert sorted(namen) == sorted(knoten), "knoten.md und Modell verschieden"
    alt = [ALT.index(MIT.get(n, n)) for n in namen]
    dreh = np.array([knoten[n][0] for n in namen])
    neu = np.zeros((len(bilder), len(namen), 7))
    for t, bild in enumerate(bilder):
        for k, a in enumerate(alt):
            x, q = bild[a, :3], bild[a, 3:] / np.linalg.norm(bild[a, 3:])
            neu[t, k] = [*(x + drehe(q, dreh[k] - ruhe[a])), *q]
    versatz = np.linalg.norm(neu[0, :, :3] - dreh, axis=1).max()
    neu = np.stack([ohne_startversatz(neu[:, k], dreh[k]) for k in range(len(namen))], axis=1)
    start = max(np.abs(drehe(neu[0, k, 3:], knoten[n][1]) + neu[0, k, :3] - dreh[k] - knoten[n][1]).max() for k, n in enumerate(namen))
    print(f"{len(namen)} Knoten, {len(neu)} Ticks; Drehpunkte bei Tick 0 vorher bis {versatz * 1000:.1f} mm neben der Ruhelage, Ecken jetzt {start * 1000:.4f} mm")
    assert start < 1e-4, "Tick 0 ist nicht die Ruhelage"
    with open(ziel, "wb") as f:
        f.write(b"TOD1" + struct.pack("<ii", len(namen), len(neu)) + dreh.astype("<f4").tobytes() + struct.pack("<i", len(namen)))
        for k, n in enumerate(namen):
            ecken = len(knoten[n][1])
            f.write(struct.pack("<i", len(n)) + n.encode() + struct.pack("<i", ecken) + bytes([k]) * ecken)
        f.write(neu.astype("<f4").tobytes())
    if len(sys.argv) > 4:
        # Jede alte Ecke sucht ihre neue (gleicher Ort in Ruhe, gleicher Körper) und muss überall mit ihr zusammenbleiben
        _, _, geschrieben = lies(ziel)
        frueh, groesste, ohne = 0.0, 0.0, 0
        for name, (_, ecken) in lade_glb(sys.argv[4]).items():
            for p, a in zip(ecken, teile[name]):
                nah = min(((np.linalg.norm(knoten[n][1] + dreh[k] - p, axis=1).min(), k) for k, n in enumerate(namen) if alt[k] == a))
                if nah[0] > 1e-4:
                    ohne += 1
                    continue
                k = nah[1]
                q0, q1 = bilder[:, a], geschrieben[:, k]
                for t, (b0, b1) in enumerate(zip(q0, q1)):
                    d = drehe(b0[3:] / np.linalg.norm(b0[3:]), (p - ruhe[a])[None])[0] + b0[:3] - drehe(b1[3:], (p - dreh[k])[None])[0] - b1[:3]
                    if t < AUSBLENDEN:
                        frueh = max(frueh, np.linalg.norm(d))
                    else:
                        groesste = max(groesste, np.linalg.norm(d))
        print(f"gegen die alte Tabelle: größte Abweichung {frueh * 1000:.1f} mm vor Tick {AUSBLENDEN}, danach {groesste * 1000:.4f} mm; {ohne} Ecken ohne Gegenstück")
        assert groesste < 1e-5 and frueh < 0.010 and ohne == 0


if __name__ == "__main__":
    main()
