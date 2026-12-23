"""Bilder zum Probestueck Brunnen (Issue #1410), Runde 2: Vergleich mit Runde 1, Kneif-Test, Ansichten, Schattierung, Massstab, Bewegung.

Aufruf (Wurzelverzeichnis, TEMP auf einen eigenen Ordner), zuerst die Modelle dieser Runde in denselben Ordner bauen:
    blender --background -t 2 --python design/proben/grafik/brunnen-1410/runde2/brunnen.py -- <ausgabeordner>
    dasselbe noch einmal mit BRUNNEN_FASSUNG=hund (Runde 1, brunnen_*_hund.glb)
    blender --background -t 2 --python design/proben/grafik/brunnen-1410/runde2/ansichten.py -- <ausgabeordner>
Stand Commit 46761a1e; geaendert sind nur die Pfade und die Fusszeile der Blaetter (brunnen_bilder.py).
"""

import os
import shutil
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.dirname(HERE)]
import brunnen as B  # noqa: E402
import bpy  # noqa: E402
import numpy as np  # noqa: E402
import psx  # noqa: E402
from brunnen_bilder import (alt_laden, blatt, freies_bild, mit_material, speichern, spielbild, text,  # noqa: E402
                            zahl_dreiecke)
from brunnen_formen import ROOT, neue_szene  # noqa: E402

AUS = os.path.abspath(sys.argv[sys.argv.index("--") + 1])
NEU = {True: os.path.join(AUS, "brunnen_bereit.glb"), False: os.path.join(AUS, "brunnen_verbraucht.glb")}
RUNDE1 = {n: p.replace(".glb", "_hund.glb") for n, p in NEU.items()}
ASSETS = os.path.join(ROOT, "assets", "models")
os.makedirs(AUS, exist_ok=True)


def gross(a, f):
    return np.repeat(np.repeat(a, f, 0), f, 1)


def kneif(a, f=8):
    """Auf 1/f verkleinern (Mittelwert) und wieder vergroessern."""
    h, b = a.shape[0] // f * f, a.shape[1] // f * f
    return gross(a[:h, :b].reshape(h // f, f, b // f, f, 3).mean((1, 3)), f)


def szene(pfad, versatz=(0, 0, 0)):
    neue_szene()
    return alt_laden(pfad, versatz)


def ziel(name):
    return os.path.join(AUS, name + ".png")


def verschieben(objs, k):
    """Bild k der Wasserbewegung wie im Spiel: Flaechen je Bild 1/4, Faelle 1/8 der Texturbreite weiter."""
    for o in objs:
        name = o.name.split(".")[0]
        schritt = 0.25 if name.startswith("water") else 0.125 if name == "falls" else 0
        if schritt:
            for d in o.data.uv_layers.active.data:
                d.uv[0] += schritt * k


# ---------------------------------------------------------------- Runde 1 / Runde 2 und Kneif-Test
spalten = [("Runde 1, bereit", RUNDE1[True]), ("Runde 2, bereit", NEU[True]), ("Runde 1, verbraucht", RUNDE1[False]),
           ("Runde 2, verbraucht", NEU[False])]
reihen, kn = [[], [], []], [[], [], []]
for titel, pfad in spalten:
    objs = szene(pfad)
    print("DREIECKE", titel, zahl_dreiecke(objs))
    for i, (d, w) in enumerate(((2, 20), (4, 20), (10, 8))):
        voll = spielbild(d, w)
        if titel == "Runde 2, bereit" and i == 0:
            speichern(voll, ziel("spiel_2m"))
        if titel == "Runde 2, bereit" and i == 1:
            speichern(voll, ziel("spiel_4m"))
        k = kneif(voll)
        if d == 10:
            aus = [gross(b[150:390, 322:532], 2) for b in (voll, k)]
        else:
            aus = [b[:, 217:637] for b in (voll, k)]
        reihen[i].append(text(aus[0], "%s, %d m%s" % (titel, d, " (2x)" if d == 10 else ""), 0, 0))
        kn[i].append(text(aus[1], "%s, %d m" % (titel, d), 0, 0))
blatt(reihen, ziel("runde1_runde2"))
blatt(kn, ziel("kneiftest_runde2"))

# ---------------------------------------------------------------- vier Ansichten, Einzelheiten, Bewegung
z = []
for nass in (True, False):
    objs = szene(NEU[nass])
    st = "bereit" if nass else "verbraucht"
    z.append([text(freies_bild(objs, w, 440, 480, ortho=2.65, ziel=1.15, hoehe=h), "%s, %s" % (st, n), 0, 0)
              for w, h, n in ((0, 1.9, "vorn"), (90, 1.9, "Seite"), (180, 1.9, "hinten"), (35, 5.0, "schraeg oben"))])
    if nass:
        det = [text(freies_bild(objs, w, 440, 440, ortho=o, ziel=t, hoehe=h), n, 0, 0) for w, h, t, o, n in (
            (25, 2.4, 1.92, 0.95, "Spitze auf dem Sims"), (28, 2.2, 1.22, 0.70, "Speier mit Wasserstrahl"),
            (0, 1.0, 0.45, 1.15, "Becken mit Hundsstern"), (45, 6.0, 0.80, 1.35, "Wasser mit Muenzen"))]
        nah = [text(freies_bild(objs, w, 700, 700, ortho=o, ziel=t, hoehe=h), n, 0, 0) for w, h, t, o, n in (
            (25, 2.4, 1.92, 0.90, "Spitze"), (62, 2.0, 1.22, 0.52, "Speier von der Seite"),
            (12, 2.6, 1.22, 0.52, "Speier von vorn"), (45, 5.0, 0.76, 0.95, "Wasser mit Muenzen"))]
z.insert(1, det)
blatt(z, ziel("ansichten"))
blatt([nah[:2], nah[2:]], ziel("nahbilder"))

tmp = os.path.join(psx.TMP, "film")
os.makedirs(tmp, exist_ok=True)
for k in range(4):
    objs = szene(NEU[True])
    verschieben(objs, k)
    speichern(spielbild(2.2, 25), os.path.join(tmp, "b%d.png" % k))
if shutil.which("ffmpeg"):
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-stream_loop", "9", "-framerate", "20/3", "-i", os.path.join(tmp, "b%d.png"),
                    "-r", "60", "-vf", "scale=1708:960:flags=neighbor", "-c:v", "libx264", "-pix_fmt", "yuv420p", "-crf", "20", "-an",
                    os.path.join(AUS, "bewegung.mp4")], check=True)

# ---------------------------------------------------------------- ohne / mit Schattierung (gleiche Geometrie, gleiches Licht)
v = []
for mit in (False, True):
    objs, bild = B.bauen(neue_szene(), True, mit, os.path.join(psx.TMP, "tex_%d.png" % mit))
    mit_material(objs, bild)
    n = "mit Schattierung" if mit else "ohne Schattierung"
    v.append([text(freies_bild(objs, 25, 560, 560, ortho=2.6, ziel=1.13, hoehe=2.6), n, 0, 0),
              text(freies_bild(objs, 25, 560, 560, ortho=1.1, ziel=1.05, hoehe=2.0), n, 0, 0)])
blatt(v, ziel("schattierung"))

# ---------------------------------------------------------------- Massstab neben Modellen aus dem Spiel
neue_szene()
reihe = []
for name, x in (("column_intact", -4.0), ("chest", -2.4), (None, -0.4), ("well_of_sirius_bereit", 1.9), ("teleporter_unlocked", 4.0)):
    reihe += alt_laden(NEU[True] if name is None else os.path.join(ASSETS, name + ".glb"), (x, 0, 0))
b = freies_bild(reihe, 0, 1700, 620, ortho=3.6, ziel=1.5, hoehe=2.4, abstand=12)
speichern(text(b, "Saeule, Kiste, neuer Brunnen, alter Brunnen, Teleporter (alle im selben Massstab)", 0, 0), ziel("massstab"))

tex = psx.load_png(os.path.join(AUS, "textur.png"))[::-1]
speichern(gross(tex, 4), ziel("textur_4x"))
print("FERTIG")
