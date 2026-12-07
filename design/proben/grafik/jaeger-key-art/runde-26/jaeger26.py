"""Jaeger Runde 26 (Issue #938, Nacharbeit zu PR #947): zweite Haltung "gesenkt" fuer die angenommene Figur.

Die Figur (Runde 25) bleibt, wie sie ist. Dieses Skript laedt jaeger25.py ohne dessen Hauptaufruf und stellt vor dem Bau nur die
Haltung des rechten Arms um (tools/models/haltung_bausteine.py). JAEGER_HALTUNG=erhoben (Vorgabe) aendert nichts und muss die
GLBs aus runde-25 geometrisch gleich ergeben; gesenkt: Pistole neben dem Oberschenkel, Arm locker.

Aufruf:  JAEGER_HALTUNG=gesenkt JAEGER_HUT=an JAEGER_AUFL=1024 blender --background --python jaeger26.py
Ausgabe: jaeger_final_<haltung>_mit_hut.glb (128) und ..._keyart.glb (1024); fuer "erhoben" mit Praefix JAEGER_AUS aus der Umgebung.
"""
import os
import sys
import types

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.abspath(os.path.join(HERE, "..", "..", "..", "..", "..", "tools", "models")))
import haltung_bausteine as HB26  # noqa: E402

HALTUNG = os.environ.get("JAEGER_HALTUNG", "erhoben")
HUT = "_ohne_hut" if os.environ.get("JAEGER_HUT", "an") == "aus" else "_mit_hut"
NAME = "jaeger_final_%s%s" % (HALTUNG, HUT)
os.environ.setdefault("JAEGER_AUS", os.path.join(HERE, NAME + ".glb"))
os.environ.setdefault("JAEGER_ATLAS", os.path.join(HERE, "texturatlas_%s%s" % (HALTUNG, HUT)))
os.environ.setdefault("JAEGER_UV", os.path.join(HERE, "uv_layout_%s%s.png" % (HALTUNG, HUT)))


def load_r25():
    path = os.path.abspath(os.path.join(HERE, "..", "runde-25", "jaeger25.py"))
    src = open(path, encoding="utf-8").read()
    src = src[:src.rfind("\nJ14.main14()")]
    mod = types.ModuleType("jaeger25")
    mod.__file__ = path
    exec(compile(src, path, "exec"), mod.__dict__)
    return mod


J25 = load_r25()
J14 = J25.J14
J11 = J14.J11
J23 = J25.J24.J23
print("HALTUNG26 %s" % HB26.anwenden(J11, J23.SPANNUNG, HALTUNG))
J14.main14()
