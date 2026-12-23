"""Vorher/Nachher-Blatt und Kneif-Test fuer den Brunnen (Issue #1410): zwei Staende, je bereit und verbraucht, aus
2, 4 und 10 m mit gleicher Kamera und gleichem Licht.

Aufruf (Wurzelverzeichnis, TEMP auf einen eigenen Ordner):
    blender --background -t 2 --python design/proben/grafik/brunnen-1410/vergleich.py -- <ausgabeordner>
        [<name A> <bereit A.glb> <verbraucht A.glb> <name B> <bereit B.glb> <verbraucht B.glb>]
Ohne Modelle: das Spielmodell aus assets/models ("im Spiel") gegen die Dateien in diesem Ordner ("Runde 3").
Schreibt vorher_nachher.png und kneiftest_vorher_nachher.png und gibt Dreiecke und sichtbare Bildpunkte aus.
"""

import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import brunnen  # noqa: E402,F401  (setzt den Suchpfad auf tools/models)
import numpy as np  # noqa: E402
from brunnen_bilder import ALT, HERKUNFT, alt_laden, blatt, spielbild, text, zahl_dreiecke  # noqa: E402
from brunnen_formen import neue_szene  # noqa: E402

BLICKE = ((2, 20), (4, 20), (10, 8))  # Abstand in m, Winkel in Grad


def gross(a, f):
    return np.repeat(np.repeat(a, f, 0), f, 1)


def kneif(a, f=8):
    """Auf 1/f verkleinern (Mittelwert) und wieder vergroessern."""
    h, b = a.shape[0] // f * f, a.shape[1] // f * f
    return gross(a[:h, :b].reshape(h // f, f, b // f, f, 3).mean((1, 3)), f)


def ausschnitt(bild, d):
    """Mitte des Spielbilds; aus 10 m die mittlere Haelfte davon, doppelt gross."""
    return gross(bild[150:390, 322:532], 2) if d == 10 else bild[:, 217:637]


def main():
    arg = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if len(arg) not in (1, 7):
        sys.exit("Aufruf: vergleich.py -- <ausgabeordner> [<name A> <bereit A> <verbraucht A> <name B> <bereit B> <verbraucht B>]")
    aus = os.path.abspath(arg[0])
    os.makedirs(aus, exist_ok=True)
    fuss = HERKUNFT
    if len(arg) == 7:
        staende = ((arg[1], arg[2], arg[3]), (arg[4], arg[5], arg[6]))
    else:
        staende = (("im Spiel", ALT[True], ALT[False]),
                   ("Runde 3", os.path.join(HERE, "brunnen_bereit.glb"), os.path.join(HERE, "brunnen_verbraucht.glb")))
        fuss += ". \u201eim Spiel\u201c: das heutige Modell aus assets/models, ebenfalls in Blender gezeigt."
    bilder = {}
    for name, bereit, verbraucht in staende:
        for zustand, pfad in (("bereit", bereit), ("verbraucht", verbraucht)):
            neue_szene()
            print("DREIECKE %s, %s: %d" % (name, zustand, zahl_dreiecke(alt_laden(os.path.abspath(pfad)))))
            for d, w in BLICKE:
                bilder[(name, zustand, d)] = spielbild(d, w)
    reihen, kn = [], []
    for d, _ in BLICKE:
        spalten = [(n[0], z) for z in ("bereit", "verbraucht") for n in staende]
        titel = ["%s, %s, %d m%s" % (n, z, d, " (2x)" if d == 10 else "") for n, z in spalten]
        reihen.append([text(ausschnitt(bilder[(n, z, d)], d), t, 0, 0) for (n, z), t in zip(spalten, titel)])
        kn.append([text(ausschnitt(kneif(bilder[(n, z, d)]), d), t, 0, 0) for (n, z), t in zip(spalten, titel)])
        for n in staende:
            u = np.abs(bilder[(n[0], "bereit", d)] - bilder[(n[0], "verbraucht", d)]).max(-1)
            print("SICHTBAR bereit gegen verbraucht, %s, %d m: %d Pixel" % (n[0], d, (u >= 20).sum()))
    blatt(reihen, os.path.join(aus, "vorher_nachher.png"), fuss=fuss)
    blatt(kn, os.path.join(aus, "kneiftest_vorher_nachher.png"), fuss="Kneif-Test: 1/8 der Aufl\u00f6sung. " + fuss)
    print("FERTIG")


main()
