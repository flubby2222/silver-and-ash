"""Jaeger Runde 26 (Issue #938, Guertel): Urteil des Menschen: "Ich glaube, wenn der Guertel die Farbe des Gurtes haette und
flacher anlaege, kaeme das gut."

Laedt jaeger25.py ohne dessen Hauptaufruf (Gesicht, Augen, Hut, Haltung bleiben exakt) und aendert nur den Huefguertel:
1. Farbe: der Guertel wird wie das Bandelier gemalt (Malart "riemen" = riemen19: Holz-Reihe, gleiche Grundstufe, Lichtkante,
   Steppnaht, Koernung; Schattierung wie die neuen Teile, J18.NEU). Kein eigener Wert, dieselbe Funktion.
2. Flach: Abstand zum Mantel 1.5 mm statt 7 mm, ohne Wulst, Lederstaerke 3.5 mm statt 6 mm, in der vorderen Mantelöffnung
   legt er sich auf die Weste. Schnalle flacher (Rahmen 1.8 mm). Dolch, Beutel, Bandelier haengen per Strahl am Guertel
   und folgen ihm von selbst.

Aufruf:  JAEGER_HUT=an|aus [JAEGER_AUFL=128,1024] blender --background --python jaeger26_guertel.py
Ausgabe: jaeger_final_guertel_mit_hut.glb (+ _keyart.glb), Atlanten gleichen Namens.
Umgebung (nur fuer Proben): JAEGER_GUERTEL=alt baut den Guertel wie Runde 25 (Gegenprobe), BG_LUFT, BG_DICKE.
"""
import os
import sys
import types

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.abspath(os.path.join(HERE, "..", "..", "..", "..", "..", "tools", "models")))

ALT = os.environ.get("JAEGER_GUERTEL", "neu") == "alt"
SUFFIX = "_guertel" + ("_ohne_hut" if os.environ.get("JAEGER_HUT", "an") == "aus" else "_mit_hut")
os.environ.setdefault("JAEGER_AUS", os.path.join(HERE, "jaeger_final%s.glb" % SUFFIX))
os.environ.setdefault("JAEGER_ATLAS", os.path.join(HERE, "texturatlas%s" % SUFFIX))
os.environ.setdefault("JAEGER_UV", os.path.join(HERE, "uv_layout%s.png" % SUFFIX))

LUFT_MANTEL = float(os.environ.get("BG_LUFT", "0.0225"))   # Mantel aussen liegt bei 0.018 ueber dem Koerper
LUFT_FRONT = float(os.environ.get("BG_FRONT", "0.0195"))   # vorn auf der Weste (Koerper + 0.007); 0.0115 versank im Bauch
DICKE = float(os.environ.get("BG_DICKE", "0.0035"))         # Runde 25: 0.006
HALBE_HOEHE = 0.022                                         # Runde 25: 0.023
OFFEN = float(os.environ.get("BG_OFFEN","0.16"))                                                # Weste nur im schmalen Streifen vorn; ab 0.36 rad (Mantelkante) voller Abstand


def load_r25():
    path = os.path.abspath(os.path.join(HERE, "..", "runde-25", "jaeger25.py"))
    src = open(path, encoding="utf-8").read()
    src = src[:src.rfind("\nJ14.main14()")]
    mod = types.ModuleType("jaeger25")
    mod.__file__ = path
    exec(compile(src, path, "exec"), mod.__dict__)
    return mod


J25 = load_r25()
J14, J18 = J25.J14, J25.J18
FB, J9, J12 = J14.FB, J14.J9, J14.J12


def build_belt26():
    rows = FB.guertel_anliegend(36, J14.BELT_Y, HALBE_HOEHE, J14.BELT_DIP, J14.torso_r, LUFT_MANTEL, LUFT_FRONT, OFFEN, float(os.environ.get("BG_WEICH","0.12")))
    m = J9.M()
    m.grid([[tuple(q) for q in r] for r in rows], wrap=True)
    J9.finish("belt", m, J12.LEATHER, solid=DICKE, offset=1.0, axis=[J9.V(0, y, 0) for y in J14.np.linspace(0.9, 1.2, 8)],
              bright=1.3)
    m = J9.M()
    FB.schnalle_rahmen(m, rows, DICKE, halb_breite=0.021, halb_hoehe=0.0185, dicke=0.0018, leiste=0.005)
    J9.finish("buckle", m, J12.SILVER)


if not ALT:
    J14.build_belt14 = build_belt26
    J12.build_belt = build_belt26
    J18.NEU["belt"] = "riemen"       # Malart und Schattierung wie das Bandelier
print("GUERTEL26 %s luft=%.4f dicke=%.4f" % ("alt" if ALT else "neu", LUFT_MANTEL, DICKE))
J14.main14()
