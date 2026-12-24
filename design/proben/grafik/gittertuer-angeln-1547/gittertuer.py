"""Gittertür mit Angeln, die an der Wand bleiben (#1547). Probestück, baut auf der abgenommenen Runde 1 aus #1473.

Aufruf: blender --background --python-exit-code 1 --python gittertuer.py [-- --ordner ZIEL]
Schreibt nach modell/: gittertuer.glb, gittertuer.png, kennzahlen.json, models.sha256 (ohne Liste lädt das Spiel das Modell nicht).

Was sich gegenüber ../props-paket3-1473 (gittertuer) ändert, alles andere ist dasselbe Netz und dieselbe Bemalung:
- Die Drehachse (ACHSE) liegt an der Außenkante des Flügels, 2,5 cm hinter seiner Rückseite. Die alten Angelrollen auf
  der Vorderseite entfallen; vorn sitzt an ihrer Stelle ein flacher, genieteter Bandlappen mit demselben Umriss.
- Knoten "pintle" (neu, steht fest): je Angel ein Kloben - Zapfen mit Kopf auf der Achse, Arm in die Laibung, Mauerplatte.
- Am Flügel je Angel ein Auge (sechseckiger Ring) um den Zapfen, am Ende des hinteren Bandes.
- "lock" ist in lockcase (Kasten, Führungen), bolt, bail und padlock geteilt; Drehpunkte wie in der Bewegungsprobe.
"""
import hashlib
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

HIER = os.path.dirname(os.path.abspath(__file__))
WURZEL = os.path.abspath(os.path.join(HIER, "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(WURZEL, "tools", "models"))
sys.path.insert(0, os.path.abspath(os.path.join(HIER, "..", "props-paket3-1473")))
sys.dont_write_bytecode = True
import prop_bausteine as PB  # noqa: E402
import prop_formen as F  # noqa: E402
import props as R1  # noqa: E402
from prop_bausteine import lage  # noqa: E402

LAIBUNG = 0.865                 # halbe Breite des Türrahmens in der Türebene (door_frame_locked_a)
ACHSE = (0.835, -0.07)          # x = Außenkante des Flügels, z = 2,5 cm hinter seiner Rückseite
ANGELN = (0.42, 1.66)           # Höhen der Angeln wie in Runde 1
AUGE_AUSSEN, AUGE_INNEN, AUGE_HOCH = 0.029, 0.019, 0.047   # Radius außen/innen, halbe Höhe
ZAPFEN = 0.016


def saeule(n, umriss, y0, y1, tag, feld):
    """Grundriss [(x, -z)] (gegen den Uhrzeigersinn) von y0 bis y1 hochgezogen, alle Flächen mit Textur."""
    k = n.neu()
    oben = [Vector((x, y1, -v)) for x, v in umriss]
    unten = [Vector((x, y0, -v)) for x, v in umriss]
    n.flaeche(k, oben, tag, feld + "o", list(umriss))
    n.flaeche(k, unten[::-1], tag, feld + "u", list(umriss)[::-1])
    weg = 0.0
    for i in range(len(umriss)):
        j = (i + 1) % len(umriss)
        lang = math.dist(umriss[i], umriss[j])
        uv = [(weg + lang, y1), (weg, y1), (weg, y0), (weg + lang, y0)]
        n.flaeche(k, [oben[j], oben[i], unten[i], unten[j]], tag, "%ss%d" % (feld, i), uv)
        weg += lang


def angeln(n):
    ax, az = ACHSE
    n.gruppe("leaf", (ax, 0.0, az))
    for i, y in enumerate(ANGELN):
        # Bänder über die Stäbe wie bisher; vorn bis kurz vor die Laibung, hinten ins Auge
        F.strang(n, [(0.038, y - 0.042), (0.062, y - 0.042), (0.062, y + 0.042), (0.038, y + 0.042)], 0.44,
                 LAIBUNG - 0.003, "platte", "a%dv" % i)
        # Das hintere Band läuft in das Auge hinein und wird dabei so dick wie dieses (Draufsicht, Punkte als x, -z).
        umriss = [(0.44, 0.038), (ax - 0.065, 0.038), (ax - 0.022, 0.047), (ax - 0.022, 0.090), (ax - 0.065, 0.062), (0.44, 0.062)]
        saeule(n, umriss, y - 0.042, y + 0.042, "platte", "a%dh" % i)
        # Bandlappen vorn: Umriss der früheren Rolle von vorn, aber flach - er gehört sichtbar zum Flügel
        x0, x1 = 0.808, LAIBUNG - 0.003
        umriss = [(x0, y - 0.108), (x0 + 0.022, y - 0.13), (x1 - 0.022, y - 0.13), (x1, y - 0.108),
                  (x1, y + 0.108), (x1 - 0.022, y + 0.13), (x0 + 0.022, y + 0.13), (x0, y + 0.108)]
        n.prisma(umriss, 0.022, Matrix.Translation((0, 0, 0.056)), "platte", "lappen%d" % i, seiten=("Eisen", 2),
                 rueck=("Eisen", 1))
        # Auge: Ring um den Zapfen
        n.ring([(AUGE_INNEN, -AUGE_HOCH), (AUGE_AUSSEN, -AUGE_HOCH), (AUGE_AUSSEN, AUGE_HOCH), (AUGE_INNEN, AUGE_HOCH)],
               6, lage(ax, y, az), "rahmen", "auge%d" % i, spiegeln=False)

    n.gruppe("pintle", (ax, 0.0, az))
    for i, y in enumerate(ANGELN):
        # Zapfen mit Kopf (er hält das Auge, die Tür lässt sich nicht ausheben) ...
        n.drehkoerper([(0.0, -0.103), (ZAPFEN, -0.103), (ZAPFEN, 0.060), (0.025, 0.066), (0.025, 0.080), (0.0, 0.098)],
                      6, lage(ax, y, az), "rahmen", "zapfen%d" % i)
        # ... der Arm unter dem Auge in die Laibung (endet im Stein) und die Mauerplatte
        F.block(n, ax - 0.016, LAIBUNG + 0.035, y - 0.097, y - 0.060, az - 0.018, az + 0.018, "rahmen", "kloben%d" % i)
        F.block(n, LAIBUNG - 0.012, LAIBUNG + 0.002, y - 0.150, y - 0.050, az - 0.050, az + 0.042, "platte",
                "anker%d" % i)


def schloss_teilen(n):
    """Die Flächen des Knotens `lock` auf vier Knoten verteilen; Drehpunkt je Knoten die Mitte seines Umrisses."""
    ziel = {"kasten": "lockcase", "platte": "lockcase", "riegel": "bolt", "buegel": "bail", "schloss": "padlock"}
    for f in n.flaechen:
        if f["node"] == "lock":
            f["node"] = ziel[f["tag"]]
    del n.drehpunkte["lock"]
    for name in ("lockcase", "bolt", "bail", "padlock"):
        pts = [p for f in n.flaechen if f["node"] == name for p in f["pts"]]
        mitte = [round((min(p[k] for p in pts) + max(p[k] for p in pts)) / 2, 4) for k in range(3)]
        n.gruppe(name, mitte)


def gittertuer():
    netz, maler = R1.gittertuer()
    # alte Angeln weg: Körper des Flügels, die über x = 0,86 hinausragen (Rollen und Bänder)
    alt = {f["k"] for f in netz.flaechen if f["node"] == "leaf" and any(p.x > 0.86 for p in f["pts"])}
    assert len(alt) == 6, alt
    netz.flaechen = [f for f in netz.flaechen if f["k"] not in alt]
    schloss_teilen(netz)
    angeln(netz)
    return netz, maler


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    ordner = argv[argv.index("--ordner") + 1] if "--ordner" in argv else os.path.join(HIER, "modell")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    netz, maler = gittertuer()
    z = PB.bauen(netz, "gittertuer", R1.PALETTE, maler, ordner, max_farben=32)
    print("MODELL gittertuer masse=%s unten=%s dreiecke=%d atlas=%s ppm=%.1f farben=%d knoten=%s" % (
        z["masse"], z["unten"], z["dreiecke"], z["atlas"], z["ppm"], z["farben"], z["knoten"]))
    PB.kennzahlen_schreiben([z], os.path.join(ordner, "kennzahlen.json"))
    with open(os.path.join(ordner, "gittertuer.glb"), "rb") as datei:
        glb = datei.read()
    with open(os.path.join(ordner, "models.sha256"), "w", newline="\n") as datei:
        datei.write("%s %d gittertuer.glb\n" % (hashlib.sha256(glb).hexdigest(), len(glb)))


if __name__ == "__main__":
    main()
