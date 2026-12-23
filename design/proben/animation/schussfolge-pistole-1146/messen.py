"""Misst eine Aufnahme der Probe (Issue #1146, Pistole) aus dem Protokoll des Spiels (SF_LOG, eine Zeile je Bild) und den
Modelldateien. Nur Standardbibliothek. Gerechnet wird mit genau den Matrizen, die das Spiel gezeichnet hat.

Aufruf: python messen.py <Protokoll.log> [--ab N]   (N: erstes Bild, das zaehlt; Standard 0)

Bildraum: 854x480, Sichtfeld 70 Grad senkrecht. Laengen in mm der unverkleinerten Waffe (Matrizen sind im Spiel auf 0,5
zum Auge geschrumpft, das Bild ist dasselbe).
"""
import json
import math
import os
import struct
import sys

WURZEL = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", "..", ".."))
F = 240.0 / math.tan(math.radians(35.0))
MITTE = (427.0, 240.0)


def glb(name):
    b = open(os.path.join(WURZEL, "assets", "models", name), "rb").read()
    n = struct.unpack("<I", b[12:16])[0]
    j = json.loads(b[20:20 + n])
    start = 20 + n + 8
    teile = []
    for knoten in j["nodes"]:
        punkte = []
        for prim in j["meshes"][knoten["mesh"]]["primitives"]:
            a = j["accessors"][prim["attributes"]["POSITION"]]
            v = j["bufferViews"][a["bufferView"]]
            off = start + v.get("byteOffset", 0) + a.get("byteOffset", 0)
            schritt = v.get("byteStride", 12)
            punkte += [struct.unpack_from("<3f", b, off + i * schritt) for i in range(a["count"])]
        teile.append((knoten["name"], punkte))
    return teile


def mal(p, m):
    """Zeilenvektor mal Matrix 4x3 (M11..M13, M21.., M31.., M41..M43)."""
    return tuple(p[0] * m[0 + k] + p[1] * m[3 + k] + p[2] * m[6 + k] + m[9 + k] for k in range(3))


def bild(p):
    return (MITTE[0] + F * p[0] / p[2], MITTE[1] - F * p[1] / p[2])


def im_bild(p):
    if p[2] <= 0.001:
        return False
    x, y = bild(p)
    return 0 <= x < 854 and 0 <= y < 480


def drehwinkel(a, b):
    """Winkel (Grad) zwischen den Drehungen zweier Matrizen (Skalierung herausgerechnet)."""
    def norm(m):
        zeilen = [m[0:3], m[3:6], m[6:9]]
        return [[c / math.sqrt(sum(x * x for x in z)) for c in z] for z in zeilen]
    x, y = norm(a), norm(b)
    spur = sum(x[i][k] * y[i][k] for i in range(3) for k in range(3))
    return math.degrees(math.acos(max(-1.0, min(1.0, (spur - 1) / 2))))


def lesen(pfad):
    rahmen = []
    for zeile in open(pfad):
        w = [float(x) for x in zeile.strip().split(",")]
        kopf, rest = w[:7], w[7:]
        ms = [rest[i:i + 12] for i in range(0, len(rest), 12)]
        rahmen.append(dict(n=int(kopf[0]), fortschritt=kopf[1], kick=kopf[2], reload=kopf[3], gewicht=kopf[4],
                           hahn=kopf[5], knick=kopf[6], m=ms))
    return rahmen


def punkte(rahmen, teile):
    return {name: [mal(p, rahmen["m"][i]) for p in ps] for i, (name, ps) in enumerate(teile)}


def main():
    pfad = sys.argv[1]
    ab = int(sys.argv[sys.argv.index("--ab") + 1]) if "--ab" in sys.argv else 0
    teile = glb("pistol.glb") + glb("pistol_hand.glb")
    r = [x for x in lesen(pfad) if x["n"] >= ab]
    alle = [punkte(x, teile) for x in r]

    sprung_px = sprung_mm = dreh = hahn_sprung = waffe_px = 0.0
    wo = {}
    for i in range(1, len(r)):
        if r[i]["n"] != r[i - 1]["n"] + 1:    # dazwischen war die Pistole weggesteckt
            continue
        if r[i]["kick"] - r[i - 1]["kick"] > 0.3:    # der Schuss selbst: Rueckstoss und Hahnfall springen wie bisher
            continue
        for name in ("stock", "barrel", "arm_cuff"):
            for a, b in zip(alle[i - 1][name], alle[i][name]):
                mm = math.dist(a, b) * 2000.0
                if mm > sprung_mm:
                    sprung_mm, wo["mm"] = mm, r[i]["n"]
                if im_bild(a) and im_bild(b):
                    px = math.dist(bild(a), bild(b))
                    if px > sprung_px:
                        sprung_px, wo["px"] = px, f"{r[i]['n']} {name}"
                    if name != "arm_cuff" and r[i]["kick"] < 0.001 and r[i]["gewicht"] < 0.001:
                        waffe_px = max(waffe_px, px)
        d = drehwinkel(r[i - 1]["m"][3], r[i]["m"][3])    # Schaft
        if d > dreh:
            dreh, wo["dreh"] = d, r[i]["n"]
        hahn_sprung = max(hahn_sprung, abs(r[i]["hahn"] - r[i - 1]["hahn"]))

    # Auslenkung gegen die Ruhe, nur Bilder ohne Rueckstoss und ohne Nachladen
    muendung = max(range(len(teile[0][1])), key=lambda k: teile[0][1][k][2])
    ruhe = bild(alle[0]["barrel"][muendung])
    aus = max([math.dist(bild(a["barrel"][muendung]), ruhe) for x, a in zip(r, alle)
               if x["kick"] < 0.001 and x["gewicht"] < 0.001] or [0.0])

    sichtbar = [p for a in alle for ps in a.values() for p in ps if p[2] >= 0.025 and im_bild(p)]
    abstand = min(math.dist(bild(p), MITTE) for a in alle for name in ("stock", "barrel", "cock", "fittings", "arm_cuff")
                  for p in a[name] if p[2] > 0.001)
    weite = max(math.sqrt(sum(c * c for c in p)) for p in sichtbar)
    stulpe = [sum(1 for p in a["arm_cuff"] if im_bild(p)) for a in alle]
    naht = sum(1 for x, a in zip(r, alle) if im_bild((x["m"][5][9], x["m"][5][10], x["m"][5][11])))
    print(f"Bilder {len(r)}")
    print(f"groesster Sprung je Tick (ohne Schussbild): {sprung_px:.1f} px (Bild {wo.get('px')}), {sprung_mm:.1f} mm (Bild {wo.get('mm')}); "
          f"Lauf/Schaft allein nach dem Rueckstoss {waffe_px:.1f} px")
    print(f"groesste Drehung je Tick: {dreh:.2f} Grad (Bild {wo.get('dreh')}); Hahn {hahn_sprung:.1f} Grad je Tick")
    print(f"Muendung: groesste Auslenkung gegen Ruhe {aus:.1f} px")
    print(f"Knick Stulpe-Unterarm: Ruhe {r[0]['knick']:.2f}, groesster {max(x['knick'] for x in r):.2f} Grad; "
          f"ohne Rueckstoss und Nachladen {max([x['knick'] for x in r if x['kick'] < 0.001 and x['gewicht'] < 0.001] or [0]):.2f} Grad")
    print(f"naechster Punkt zum Fadenkreuz: {abstand:.0f} px; weitester sichtbarer Punkt vom Auge: {weite:.3f} m (Grenze 0.299)")
    print(f"Stulpen-Ecken im Bild: {min(stulpe)}..{max(stulpe)} (Ruhe {stulpe[0]}); Naht Stulpe-Unterarm im Bild in {naht} Bildern")


if __name__ == "__main__":
    main()
