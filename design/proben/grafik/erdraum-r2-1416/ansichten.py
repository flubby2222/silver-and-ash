"""Ansichten des Durchbruchs (Issue #1416, Runde 2) ohne Spiel und ohne Blender, mit tools/models/raumbild.py (nur numpy).

Aufruf aus dem Repository-Wurzelverzeichnis, mit Blenders Python (bringt numpy mit):
  python design/proben/grafik/erdraum-r2-1416/ansichten.py <Ordner mit erde_*.glb> <Ausgabeordner>
Schreibt blatt-ansichten.png (oben die Bruchkante, unten der Erdgang; je vorn, Seite, hinten, schraeg oben) und
blatt-bestand.png (Bruchkante zwischen rissiger Wand und zerbrochener Saeule, gleicher Massstab). Druckt die freie Oeffnung.
"""
import os
import sys

import numpy as np

HIER = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HIER, "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "tools", "models"))
import raumbild as R  # noqa: E402

GRUND = (52, 49, 58)
VORN = -2.158      # erdraum_durchbruch.VERSATZ: so weit liegt die Mauerflucht vor dem Ursprung der Datei


def bild(stuecke, auge, ziel, breite=420, hoehe=480, fov=40.0):
    s = R.Szene()
    for datei, ort, gier in stuecke:
        s.modell(datei, ort, gier)
    return s.bild(auge, ziel, breite, hoehe, fov, licht=False, hintergrund=GRUND)


def frei(datei):
    """Kleinste freie Weite je Hoehe und groesste freie Hoehe, aus den Dreiecken der Bruchkante und des Erdgangs gemessen."""
    teile, _ = R.glb_teile(datei)
    links, rechts = np.full(70, -1.0), np.full(70, 1.0)
    decke = np.full(200, 3.5)
    for pos, _n, _uv, idx, _b in teile:
        for t in idx:
            a, b, c = pos[t]
            g = np.random.default_rng(0).dirichlet((0.6, 0.6, 0.6), 500)
            for x, y, _z in np.concatenate([g @ np.stack([a, b, c]), pos[t]]):
                i = min(69, max(0, int(y / 0.05)))
                if y < 2.95 and x < 0:
                    links[i] = max(links[i], x)
                if y < 2.95 and x > 0:
                    rechts[i] = min(rechts[i], x)
                if y > 2.0 and abs(x) < 0.999:
                    k = int((x + 1) * 100)
                    decke[k] = min(decke[k], y)
    w = rechts - links
    print(os.path.basename(datei), "Weite ab 0,4 m Hoehe: kleinste %.2f m, groesste %.2f m; am Boden %.2f m" %
          (w[8:58].min(), w[8:58].max(), w[:8].min()), "| Scheitel ueber |x| < 0,65: %.2f bis %.2f m" %
          (decke[36:165].min(), decke[36:165].max()))


def main():
    quelle, ziel = sys.argv[1:3]
    bruch, gang = (os.path.join(quelle, n + ".glb") for n in ("erde_bruchkante", "erde_stollen"))
    vier = [((0, 1.8, 6.2), (0, 1.75, 0)), ((6.0, 1.8, 1.4), (0, 1.75, -0.5)), ((0, 1.8, -7.6), (0, 1.75, 0)), ((3.6, 5.4, 4.6), (0, 1.5, -0.5))]
    zeilen = [np.concatenate([bild([(m, (0, 0, VORN), 0)], a, z) for a, z in vier], 1) for m in (bruch, gang)]
    R.speichern(os.path.join(ziel, "blatt-ansichten.png"), np.concatenate(zeilen, 0))
    alt = os.path.join(ROOT, "assets", "models")
    R.speichern(os.path.join(ziel, "blatt-bestand.png"), bild(
        [(os.path.join(alt, "cracked_wall_a.glb"), (-2.7, 0, -1.0), 0), (bruch, (0, 0, VORN), 0),
         (os.path.join(alt, "column_broken.glb"), (2.6, 0, -0.4), 0)], (0.6, 2.0, 7.4), (0, 1.6, 0), 1100, 560, 38.0))
    for m in (bruch, gang):
        frei(m)


if __name__ == "__main__":
    main()
