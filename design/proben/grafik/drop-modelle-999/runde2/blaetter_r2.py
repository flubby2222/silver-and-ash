"""Blaetter zu Runde 2 der Drop-Modelle (#999): spiel.png (Spielersicht 854 x 480 aus 3 m und 5 m) und nah.png
(Peitsche Runde 1 | A | B und Axt Runde 1 | neu | Jagdaxt A als Vorlage, je schraeg oben und von der Seite).

Aufruf: blender --background --python blaetter_r2.py -- <absoluter Ausgabeordner> <jagdaxt_a.glb>
(TEMP auf einen Ordner auf D:). Die Vorlage liegt auf origin/chore/jagdaxt-ueberholung-1448 und wird geholt mit
    git show a885a415:design/proben/grafik/jagdaxt-1448/jagdaxt_a.glb > <Datei>
Alle Stuecke liegen so, wie WeaponLoot sie legt (blatt.lege_wie_spiel).
"""
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
PROBE = os.path.dirname(HERE)
ROOT = os.path.abspath(os.path.join(PROBE, "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "tools", "models"))
import blatt  # noqa: E402
from psx import save_png  # noqa: E402

LIFT = {"phiole": 0.12, "schluessel": 0.18, "silber": 0.0}
X = {"keule": -1.95, "axt": -1.35, "a": -0.65, "b": 0.36, "phiole": 1.1, "schluessel": 1.47, "silber": 1.84}
NAME = {"keule": "Keule", "axt": "Axt neu", "a": "Peitsche A", "b": "Peitsche B", "phiole": "Phiole",
        "schluessel": "Schlüssel", "silber": "Silber"}


def lade(vorlage):
    alt, neu, vgl = (os.path.join(PROBE, "modelle"), os.path.join(HERE, "modelle"), os.path.join(PROBE, "vergleich"))
    t = {}
    for n, p, roll in (("keule", os.path.join(alt, "club_drop.glb"), 0), ("axt", os.path.join(neu, "axe_drop.glb"), 0),
                       ("a", os.path.join(neu, "whip_drop_a.glb"), 0), ("b", os.path.join(neu, "whip_drop_b.glb"), 0),
                       ("peitsche1", os.path.join(alt, "whip_drop.glb"), 0), ("axt1", os.path.join(alt, "axe_drop.glb"), 0),
                       ("vorlage", vorlage, -90)):
        t[n] = blatt.lade_glb(p, n)
        print("MASSSTAB", n, round(blatt.lege_wie_spiel(t[n], roll=roll), 3))
    for n in ("phiole", "schluessel", "silber"):
        t[n] = blatt.lade_glb(os.path.join(vgl, n + "_a.glb"), n)
    return t


def spielblatt(t):
    blatt.verstecke(*t.values())
    sicht = list(blatt.RAUM)
    for n, x in X.items():
        blatt.platziere(t[n], (x, LIFT.get(n, 0.0), 0), 20)
        sicht += t[n]
    kopf, w, h = 34, 854, 480
    aus = 224                                              # Hoehe des vergroesserten Ausschnitts
    s = blatt.blatt_leer(2 * (h + kopf) + kopf + aus, w)

    def namen(y, f, zeilen=1):
        for j, (n, x) in enumerate(X.items()):
            blatt.text(s, NAME[n], int(w / 2 + x * f - 3.6 * len(NAME[n])), y + 18 * (j % zeilen), 14)
    for i, d in enumerate((3.0, 5.0)):
        b = blatt.spiel(sicht, d)
        y = i * (h + kopf)
        f = (h / 2) / np.tan(np.radians(35)) / d          # Pixel je Meter in der Bildmitte
        blatt.text(s, f"Spielersicht aus {d:.0f} m, 854 x 480", 6, y + 3, 17, bold=True)
        blatt.blit(s, b, 0, y + kopf)
        namen(y + kopf + h - 90, f, 2)
    y = 2 * (h + kopf)
    blatt.text(s, "Ausschnitt aus dem Bild aus 5 m, doppelt vergrößert", 6, y + 3, 17, bold=True)
    blatt.blit(s, blatt.vergroessern(b[218:218 + aus // 2, w // 4:w // 4 + w // 2], 2), 0, y + kopf)
    namen(y + kopf + aus - 40, 2 * f, 2)
    return s


def nahblatt(t):
    sz, kopf, zk = 560, 34, 30
    s = blatt.blatt_leer(kopf + 4 * (sz + zk), 3 * sz)
    blatt.text(s, "Beute-Modelle #999, Runde 2: von Nahem, in der Lage, in der das Spiel sie hinlegt", 8, 4, 20, bold=True)
    reihen = [[("peitsche1", "Peitsche Runde 1"), ("a", "Peitsche A"), ("b", "Peitsche B")],
              [("axt1", "Axt Runde 1"), ("axt", "Axt neu"), ("vorlage", "Vorlage: Jagdaxt A (#1448)")]]
    for r, reihe in enumerate(reihen):
        for v, (sicht, wort) in enumerate((("schräg oben", "schräg oben"), ("vorn", "von der Seite"))):
            y = kopf + (2 * r + v) * (sz + zk)
            for c, (n, titel) in enumerate(reihe):
                blatt.verstecke(*t.values())
                blatt.platziere(t[n], (0, 0, 0), 0)
                blatt.text(s, f"{titel}, {wort}", c * sz + 8, y + 4, 17)
                blatt.blit(s, blatt.nah(t[n], sicht, size=(sz, sz), abstand=2.15), c * sz, y + zk)
    return s


def main():
    out, vorlage = sys.argv[sys.argv.index("--") + 1:][:2]
    os.makedirs(out, exist_ok=True)
    blatt.start()
    t = lade(vorlage)
    save_png(spielblatt(t)[::-1], os.path.join(out, "spiel.png"))
    save_png(nahblatt(t)[::-1], os.path.join(out, "nah.png"))


if __name__ == "__main__":
    main()
