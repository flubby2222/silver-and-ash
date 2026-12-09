"""Jaeger Runde 27 (Issue #1074): Mantel-Schoesse mit subtilerer, nach unten auslaufender Schattierung.

Urteil des Menschen zu den Lauf-Clips: "Die schatten am beweglichen part des mantels muessen wir aendern. Mach sie subtiler.
Vorallem im oberen bereich." Ursache: gebackene Textur-Schattierung (J18.schattierung: Ecken-AO, Schattenband unter dem
Guertel, Saumverdunkelung) auf coat_l/coat_r; im Faltenwurf wandern die Flaechen, der Schatten bleibt stehen.

Laedt jaeger26_guertel.py ohne dessen Hauptaufruf und setzt nur die Schattierung der Mantelschoesse (coat_*) auf
tools/models/schatten_verlauf.py: ungeschattet + f(y) * (geschattet - ungeschattet). Form, Gewichte, Farben, Saumflecken,
alle anderen Teile bleiben bit-gleich (nur coat_* aendert sich).

Zweiter Teil, gleiche Bausteine: die gemalten Saumflecken (Staub, Erde, Spritzer aus J18.saum_malen) reichen bis 26 cm ueber
den Saum und sind ebenfalls harte dunkle Bloecke. Sie werden nach oben ausgeduennt: ein Fleck bleibt, wo ein glattes
Rauschfeld (Zellen ~6 cm) unter der Staerke f(y) liegt; so wird er nicht schwaecher, sondern seltener, und die Palettenstufen
bleiben dieselben.

Runde 28 (Urteil: "Lass die am unteren rand bestehen. nach oben hin entferne sie"): Hoehe nun ueber dem Saum (c["saum"]) statt
ab dem Gurt; am Saum voll (UNTEN 1,0), die untere Handbreite (HALT 0,10 m) voll, dann auf OBEN 0,0 nach AUSLAUF 0,14 m, also
ab 0,24 m ueber dem Saum nichts mehr. Vorgabe fuer Schattierung und Flecken gleich.
Umgebung: MANTEL_SCHATTEN_OBEN/UNTEN/AUSLAUF/HALT (0.0 / 1.0 / 0.14 m / 0.10 m) fuer die Schattierung,
MANTEL_FLECKEN_OBEN/UNTEN/AUSLAUF/HALT (gleiche Vorgaben) fuer die Saumflecken, dazu die Umgebung von
Runde 26 (JAEGER_AUFL, JAEGER_AUS, JAEGER_ATLAS, JAEGER_UV, JAEGER_HUT). OBEN=1 UNTEN=1 ergibt exakt Runde 26.
Aufruf:  JAEGER_AUFL=128 blender --background --python jaeger27_mantel_schatten.py
"""
import os
import sys
import types

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
TOOLS = os.path.abspath(os.path.join(HERE, "..", "..", "..", "..", "..", "tools", "models"))
sys.path.insert(0, TOOLS)
import schatten_verlauf as SV

SUFFIX = "_mantel_schatten" + ("_ohne_hut" if os.environ.get("JAEGER_HUT", "an") == "aus" else "_mit_hut")
os.environ.setdefault("JAEGER_AUS", os.path.join(HERE, "jaeger_final%s.glb" % SUFFIX))
os.environ.setdefault("JAEGER_ATLAS", os.path.join(HERE, "texturatlas%s" % SUFFIX))
os.environ.setdefault("JAEGER_UV", os.path.join(HERE, "uv_layout%s.png" % SUFFIX))

STAERKE = SV.aus_umgebung(SV.Staerke(oben=0.0, unten=1.0, auslauf=0.14, halt=0.10))


def load_r26():
    path = os.path.abspath(os.path.join(HERE, "..", "runde-26", "jaeger26_guertel.py"))
    src = open(path, encoding="utf-8").read()
    src = src[:src.rfind("\nJ14.main14()")]
    mod = types.ModuleType("jaeger26")
    mod.__file__ = path
    exec(compile(src, path, "exec"), mod.__dict__)
    return mod


J26 = load_r26()
J14, J18 = J26.J14, J26.J18
_SCH = J18.schattierung


def schattierung27(c, reihe, v, w):
    out = _SCH(c, reihe, v, w)
    if c["name"].startswith("coat_"):
        f = SV.faktor_vom_saum(c["saum"], STAERKE)
        out = SV.mischen(v, out, f)
    return out


J18.schattierung = schattierung27

FLECKEN = SV.aus_umgebung(SV.Staerke(oben=0.0, unten=1.0, auslauf=0.14, halt=0.10), "MANTEL_FLECKEN_")
_SAUM = J18.saum_malen
TB = J18.TB


def saum_malen27(c, reihe, v):
    r2, v2 = _SAUM(c, reihe, v)
    f = SV.faktor_vom_saum(c["saum"], FLECKEN)
    u = TB.rauschen3(c["G"], 1.0 / 0.06, 211) * 0.5 + 0.5
    behalten = u < f                                   # Fleck bleibt nur, wo das Feld unter der Staerke liegt
    geaendert = (r2 != reihe) | (v2 != v)
    zurueck = geaendert & ~behalten
    return np.where(zurueck, reihe, r2), np.where(zurueck, v, v2)


J18.saum_malen = saum_malen27
print("MANTEL27 Schatten %s; Flecken %s" % (STAERKE, FLECKEN))
J14.main14()
