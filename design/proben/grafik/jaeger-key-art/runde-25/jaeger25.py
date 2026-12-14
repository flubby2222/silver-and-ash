"""Jaeger Runde 25 (Issue #938): Gesicht hager aus Runde 24, Augen mit gebrochenem Weiss, ruhigere Schatten um Nase und Mund.

Urteil des Menschen (Runde 24): "Hager. Besser. Die augen sind allerdings etwas creepy. Ein bisschen mehr weiss kaeme gut."
Nachtrag: "bzw. das weiss ist recht dunkel." (gemeint: die Helligkeit, nicht die Flaeche)
Ursache: Der Augapfel war Stein 5 (dunkles Grau) mit dunkler Iris - aus der Naehe ein schwarzes Loch ohne Blickrichtung.
Dazu wirkten die Schatten um Nase und Mund fleckig: drei Rechtecke (unter der Nase, Nasenfluegel, Unterlippenlicht) und
eine halbe Randstufe des Bartes ueberlagerten sich zu Stufenflecken.

Laedt jaeger24.py ohne dessen Hauptaufruf und malt den Kopf mit tools/models/gesicht_bausteine.py neu:
1. Augapfel Knochen 6 ("etwas") oder Knochen 7 ("mehr", hellste warme Stufe); nur der obere Rand eine Stufe tiefer
   (Schatten des Oberlids), Iris Stein 2 mit Pupille Stein 0 und Glanzpunkt, oben vom Lid angeschnitten.
   128er Atlas: Schlitz mit dunkler Mitte und Knochen 6 aussen.
2. ruhig: ein Bogen-Schatten unter Nase und Fluegeln, Bart als eine Flaeche mit gekruemmter Oberkante.
Form, Haar, Hut und alles andere wie Runde 24.

Aufruf:  blender --background --python jaeger25.py
Umgebung: JAEGER_AUGEN=etwas|mehr|dunkel (Vorgabe mehr), JAEGER_RUHIG=1|0 (Vorgabe 1), JAEGER_HUT=an|aus.
"""
import os
import types

HERE = os.path.dirname(os.path.abspath(__file__))
AUGEN = os.environ.get("JAEGER_AUGEN", "mehr")
RUHIG = os.environ.get("JAEGER_RUHIG", "1") == "1"
SUFFIX = ("" if AUGEN == "mehr" else "_augen_" + AUGEN) + "_gurt_unter" + (
    "_ohne_hut" if os.environ.get("JAEGER_HUT", "an") == "aus" else "_mit_hut")
os.environ["JAEGER_GESICHT_FORM"] = "hager"
os.environ.setdefault("JAEGER_AUS", os.path.join(HERE, "jaeger_final%s.glb" % SUFFIX))
os.environ.setdefault("JAEGER_ATLAS", os.path.join(HERE, "texturatlas%s" % SUFFIX))
os.environ.setdefault("JAEGER_UV", os.path.join(HERE, "uv_layout%s.png" % SUFFIX))


def load_r24():
    path = os.path.abspath(os.path.join(HERE, "..", "runde-24", "jaeger24.py"))
    src = open(path, encoding="utf-8").read()
    src = src[:src.rfind("\nJ14.main14()")]
    mod = types.ModuleType("jaeger24")
    mod.__file__ = path
    exec(compile(src, path, "exec"), mod.__dict__)
    return mod


J24 = load_r24()
GB, J16, J18, J14 = J24.GB, J24.J16, J24.J18, J24.J14


def kopf25(c, variante):
    return GB.bemalen(J16.kopf_lokal(c["G"]), c["px"], J16.gross(c), J24.RG, "hager", augen=AUGEN, ruhig=RUHIG)


J18.kopf18 = kopf25
print("GESICHT25 Augen=%s ruhig=%s" % (AUGEN, RUHIG))
J14.main14()
