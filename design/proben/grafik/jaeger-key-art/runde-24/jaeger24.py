"""Jaeger Runde 24 (Issue #938): Gesicht mit Form statt Aufdruck.

Urteil des Menschen (Runde 23): "Das Gesicht macht irgendwie noch einen seltsamen eindruck. Wie so ein legomaennchen."
Ursache: Augen, Brauen und Mund waren auf eine glatte, fast zylindrische Flaeche gemalt; keine Brauenkante, keine
Augenhoehlen, keine Jochbeine, kein Kiefer; die Nase ein flacher Keil; weisse Augen wirken wie ein Comic.

Laedt jaeger23.py ohne dessen Hauptaufruf und tauscht nur den Kopf (tools/models/gesicht_bausteine.py):
1. Form: ein dichteres Kopfraster (21 Ringe, vorn 15 Spalten), darauf Brauenwulst, Augenhoehlen, Jochbeine, eingefallene
   Wangen, Nasenruecken mit Kante und Fluegeln, Lippen, Kinn, Kieferwinkel. Harte Kanten nur vorn, wo die Form knickt.
2. Augen kleiner und tiefer, ohne reines Weiss: dunkle Stein-Stufe mit kleinem Glanzpunkt.
3. Mund als Flaechen (Unterlippe heller, Spalt dunkel), Falten neben der Nase.
4. Haut in Stufen: Lichtkanten auf Nasenruecken, Jochbein, Brauen und Kinn; kuehle Bartzone als Flaeche; Verdeckung der
   Augenhoehlen nur halb, weil die Form den Schatten jetzt selbst wirft.
Haar, Hut und alles andere wie Runde 23.

Aufruf:  blender --background --python jaeger24.py
Umgebung: JAEGER_GESICHT_FORM=hager|weich|alt (Vorgabe hager; alt = Kopf wie Runde 23), JAEGER_HUT=an|aus,
JAEGER_AUS / JAEGER_ATLAS / JAEGER_UV wie Runde 23 (Vorgabe in diesem Ordner, mit Stil im Namen ausser bei hager).
"""
import os
import sys
import types

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "tools", "models"))
import gesicht_bausteine as GB  # noqa: E402

FORM = os.environ.get("JAEGER_GESICHT_FORM", "hager")
SUFFIX = ("" if FORM == "hager" else "_" + FORM) + "_gurt_unter" + (
    "_ohne_hut" if os.environ.get("JAEGER_HUT", "an") == "aus" else "_mit_hut")
os.environ.setdefault("JAEGER_AUS", os.path.join(HERE, "jaeger_final%s.glb" % SUFFIX))
os.environ.setdefault("JAEGER_ATLAS", os.path.join(HERE, "texturatlas%s" % SUFFIX))
os.environ.setdefault("JAEGER_UV", os.path.join(HERE, "uv_layout%s.png" % SUFFIX))


def load_r23():
    path = os.path.abspath(os.path.join(HERE, "..", "runde-23", "jaeger23.py"))
    src = open(path, encoding="utf-8").read()
    src = src[:src.rfind("\nJ14.main14()")]
    mod = types.ModuleType("jaeger23")
    mod.__file__ = path
    exec(compile(src, path, "exec"), mod.__dict__)
    return mod


J23 = load_r23()
J9, J11, J12, J14, J16, J18 = J23.J9, J23.J11, J23.J12, J23.J14, J23.J16, J23.J18
R = J16.R
RG = {"Haut": R["Haut"], "Stein": R["Stein"], "Haarbraun": R["Haarbraun"], "Knochen": R["Knochen"]}


def build_head24(var):
    ringe = GB.kopf_zeilen(var["rows"], FORM)
    m = J9.M()
    m.grid(ringe, wrap=True, cap1=True)
    x, _, z = m.v[-1]
    m.v[-1] = (x, J12.HEAD_TOP, z - 0.012)
    for s in (-1, 1):
        J12.ear_mesh(m, s)
    m.v = [tuple(p) for p in J11.head_to_game(np.array(m.v))]
    ob = J9.finish("head", m, J12.SKIN, bright=1.0)
    k = GB.scharfe_kanten(ob, grad=38.0, nur_vorn=True, kopf_lokal=J16.kopf_lokal)
    print("GESICHT24 Form=%s Ecken=%d Flaechen=%d harte Kanten=%d" % (FORM, len(m.v), len(ob.data.polygons), k))
    return ob


def kopf24(c, variante):
    return GB.bemalen(J16.kopf_lokal(c["G"]), c["px"], J16.gross(c), RG, FORM)


if FORM != "alt":
    J12.build_head = build_head24
    J18.kopf18 = kopf24

J14.main14()
