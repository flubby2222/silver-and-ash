"""Bilder zum Probestueck Brunnen (Issue #1410), Runde 3: Vergleich mit Runde 2, Strahl im Profil, Becken von
oben, Kneif-Test, Ansichten, Schattierung, Massstab, Bewegung.

Aufruf (Wurzelverzeichnis, TEMP auf einen eigenen Ordner):
    blender --background -t 2 --python design/proben/grafik/brunnen-1410/ansichten.py -- <ausgabeordner>
Zeigt die fertigen Dateien brunnen_bereit.glb und brunnen_verbraucht.glb aus diesem Ordner, nicht einen neuen Bau
(Ausnahme: das Vergleichsbild ohne Schattierung). Die Modelle von Runde 2 baut es dafuer frisch mit runde2/brunnen.py
in den TEMP-Ordner.
"""

import os
import shutil
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import brunnen as B  # noqa: E402
import bpy  # noqa: E402
import numpy as np  # noqa: E402
import psx  # noqa: E402
from brunnen_bilder import (HERKUNFT, alt_laden, blatt, freies_bild, mit_fuss, mit_material, speichern,  # noqa: E402
                            spielbild, text, zahl_dreiecke)
from brunnen_formen import ROOT, neue_szene  # noqa: E402

AUS = os.path.abspath(sys.argv[sys.argv.index("--") + 1]) if "--" in sys.argv else os.path.join(HERE, "ansichten")
NEU = {True: os.path.join(HERE, "brunnen_bereit.glb"), False: os.path.join(HERE, "brunnen_verbraucht.glb")}
R2 = os.path.join(psx.TMP, "brunnen1410_runde2")
RUNDE2 = {n: os.path.join(R2, os.path.basename(p)) for n, p in NEU.items()}
FUSS = HERKUNFT + ". Die M\u00fcnzen unter Wasser sind auf die Wasserfl\u00e4che gemalt."
ASSETS = os.path.join(ROOT, "assets", "models")
os.makedirs(AUS, exist_ok=True)
shutil.rmtree(R2, ignore_errors=True)
os.makedirs(R2)
subprocess.run([bpy.app.binary_path, "--background", "-t", "2", "--python-exit-code", "1", "--python",
                os.path.join(HERE, "runde2", "brunnen.py"), "--", R2], check=True, stdout=subprocess.DEVNULL,
               env={**os.environ, "BRUNNEN_FASSUNG": "spitze"})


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


# ---------------------------------------------------------------- Runde 2 / Runde 3 und Kneif-Test
spalten = [("Runde 2, bereit", RUNDE2[True]), ("Runde 3, bereit", NEU[True]), ("Runde 2, verbraucht", RUNDE2[False]),
           ("Runde 3, verbraucht", NEU[False])]
blicke = (("nah (1,3 m)", dict(abstand=1.3, winkel=45, ziel=(0, 0.75, 0))), ("2 m", dict(abstand=2, winkel=20)),
          ("4 m", dict(abstand=4, winkel=20)), ("10 m", dict(abstand=10, winkel=8)))
reihen, kn, bilder = [[] for _ in range(5)], [[], [], []], {}
for titel, pfad in spalten:
    objs = szene(pfad)
    print("DREIECKE", titel, zahl_dreiecke(objs))
    for i, (n, blick) in enumerate(blicke):
        voll = bilder[(titel, i)] = spielbild(**blick)
        if titel == "Runde 3, bereit" and i:
            speichern(voll, ziel("spiel_%dm" % (0, 2, 4, 10)[i]))
        if i < 3:
            reihen[i].append(text(voll[:, 217:637], "%s, %s" % (titel, n), 0, 0))
        if i == 2:
            reihen[3].append(text(gross(voll[200:400, 322:532], 2), "%s, 4 m, Ausschnitt 2x" % titel, 0, 0))
        if i in (1, 2):
            kn[i - 1].append(text(kneif(voll)[:, 217:637], "%s, %s" % (titel, n), 0, 0))
        if i == 3:
            kn[2].append(text(gross(kneif(voll)[150:390, 322:532], 2), "%s, %s (2x)" % (titel, n), 0, 0))
blatt(reihen[:4], ziel("runde2_runde3"), fuss=FUSS)
blatt(kn, ziel("kneiftest_runde3"), fuss=FUSS)
for r in (2, 3):
    for i in (2, 3):
        d = np.abs(bilder[("Runde %d, bereit" % r, i)] - bilder[("Runde %d, verbraucht" % r, i)])
        print("SICHTBAR bereit gegen verbraucht, Runde %d, %s: %d Pixel" % (r, blicke[i][0], (d.max(-1) >= 20).sum()))
d = np.abs(bilder[("Runde 2, verbraucht", 1)] - bilder[("Runde 3, verbraucht", 1)])
print("STEIN verbraucht 2 m, groesste Abweichung Runde 2 zu 3:", d.max())

# ---------------------------------------------------------------- Strahl im Profil und Becken von oben
profil, oben = [[], []], [[], []]
for r, pfad in ((2, RUNDE2[True]), (3, NEU[True])):
    objs = szene(pfad)
    profil[0].append(text(freies_bild(objs, 0, 700, 560, ortho=1.45, ziel=1.03, hoehe=1.6, hell=1.0), "Runde %d, Strahlen links und rechts im Profil" % r, 0, 0))
    profil[1].append(text(freies_bild(objs, 35, 700, 560, ortho=1.45, ziel=0.98, hoehe=3.2, hell=1.0), "Runde %d, schraeg" % r, 0, 0))
    ohne = [o for o in objs if o.name.split(".")[0] not in ("body", "column")]
    oben[0].append(text(freies_bild(objs, 50, 700, 560, ortho=1.35, ziel=0.70, hoehe=11, hell=1.0), "Runde %d, Becken von oben" % r, 0, 0))
    oben[1].append(text(freies_bild(ohne, 50, 700, 560, ortho=1.45, ziel=0.75, hoehe=11, hell=1.0), "Runde %d, nur das Wasser" % r, 0, 0))
blatt(profil, ziel("strahl_profil"), fuss=FUSS)
blatt(oben, ziel("becken_oben"), fuss=FUSS)
# Pflichtbild nach Regel 38: genau von der Seite, ganzes Spielbild in 854 x 480, unvergroessert
szene(NEU[True])
blatt([[text(spielbild(d, 0), "Runde 3, bereit, genau von der Seite, %d m" % d, 0, 0)] for d in (2, 4)], ziel("strahl_seite_spielbild"))
objs, lauf = szene(NEU[True]), []
for k in range(4):
    lauf.append(text(freies_bild(objs, 50, 480, 400, ortho=0.62, ziel=0.42, hoehe=11, hell=1.0), "Muenzen am Grund, Bild %d von 4" % (k + 1), 0, 0))
    verschieben(objs, 1)
blatt([lauf], ziel("muenzen_bewegung"), fuss=FUSS)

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
blatt(z, ziel("ansichten"), fuss=FUSS)
blatt([nah[:2], nah[2:]], ziel("nahbilder"), fuss=FUSS)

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
blatt(v, ziel("schattierung"), fuss=FUSS)

# ---------------------------------------------------------------- Massstab neben Modellen aus dem Spiel
neue_szene()
reihe = []
for name, x in (("column_intact", -4.0), ("chest", -2.4), (None, -0.4), ("well_of_sirius_bereit", 1.9), ("teleporter_unlocked", 4.0)):
    reihe += alt_laden(NEU[True] if name is None else os.path.join(ASSETS, name + ".glb"), (x, 0, 0))
b = freies_bild(reihe, 0, 1700, 620, ortho=3.6, ziel=1.5, hoehe=2.4, abstand=12)
speichern(mit_fuss(text(b, "Saeule, Kiste, neuer Brunnen, alter Brunnen, Teleporter (alle im selben Massstab)", 0, 0), FUSS), ziel("massstab"))

tex = psx.load_png(os.path.join(HERE, "textur.png"))[::-1]
speichern(gross(tex, 4), ziel("textur_4x"))
print("FERTIG")
