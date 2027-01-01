"""Bilder zu Runde 2 (#1521): vorher/nachher aus 2 m und 6 m und vier Ansichten. Nachbau in Blender, kein Spielbild.

Aufruf: blender --background --python-exit-code 1 --python bilder2.py [-- --nur netz,fass,krug,schutt,ansichten]
Raum, Kamera und Blickwinkel wie ../bilder.py. Texturen mit Alpha werden hart ausgestanzt (Schwelle 0,5), so wie es
beim Einbau der Shader taete.
"""
import math
import os
import shutil
import sys
import tempfile

import bpy

HIER = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HIER))
sys.dont_write_bytecode = True
import bilder as B  # noqa: E402  (setzt auch den Pfad nach tools/models)
import probe_raum as R  # noqa: E402
import psx  # noqa: E402

ALT = B.MODELL
NEU = os.path.join(HIER, "modell")
TMP = os.path.join(tempfile.gettempdir(), "props1521r2")
WAHL = {}                      # Name -> (Ordner, Datei), sonst Runde 1


def ausstanzen(netze):
    """Materialien, deren Bild durchsichtige Stellen hat: dort nichts zeichnen."""
    for o in netze:
        for slot in o.material_slots:
            nt = slot.material.node_tree
            tex = next(n for n in nt.nodes if n.type == "TEX_IMAGE")
            out = next(n for n in nt.nodes if n.type == "OUTPUT_MATERIAL")
            emit = next(n for n in nt.nodes if n.type == "EMISSION")
            tex.image.alpha_mode = "CHANNEL_PACKED"
            hart = nt.nodes.new("ShaderNodeMath")
            hart.operation = "GREATER_THAN"
            hart.inputs[1].default_value = 0.5
            durch = nt.nodes.new("ShaderNodeBsdfTransparent")
            mix = nt.nodes.new("ShaderNodeMixShader")
            nt.links.new(tex.outputs["Alpha"], hart.inputs[0])
            nt.links.new(hart.outputs[0], mix.inputs["Fac"])
            nt.links.new(durch.outputs[0], mix.inputs[1])
            nt.links.new(emit.outputs[0], mix.inputs[2])
            nt.links.new(mix.outputs[0], out.inputs["Surface"])


def stueck(name, x=0.0, z=0.0, gier=0.0, y=None, ordner=None, hoehe=B.HOCH):
    ordner, datei = WAHL.get(name, (ALT, name))
    if y is None:
        y = hoehe if name in B.HAENGEND else 0.0
    netze = R.laden(os.path.join(ordner, datei + ".glb"), x, z, gier, y)
    if datei.endswith("_bild"):
        ausstanzen(netze)
    return netze


B.stueck = stueck              # blick_spiel aus Runde 1 laedt damit die gewaehlte Fassung


def bild(name, dist, fassung, titel, groesse):
    WAHL.clear()
    if fassung:
        WAHL[name] = fassung
    return R.titel(B.blick_spiel(name, dist, groesse), "%s, %d m" % (titel, dist), 15)


def blatt(datei, name, spalten, groesse=(560, 420)):
    zeilen = [[bild(name, d, f, t, groesse) for t, f in spalten] for d in (2.0, 6.0)]
    R.speichern(R.raster(zeilen), HIER, datei)


def netz():
    blatt("vorher_nachher_spinnweben", "spinnweben",
          (("vorher", None), ("A: Faeden (Geometrie)", (NEU, "spinnweben")),
           ("B: Netzbild (Shader-Zeile)", (NEU, "spinnweben_bild"))), (640, 420))


def fass():
    blatt("vorher_nachher_fassstapel", "fassstapel_zerbrochen",
          (("vorher", None), ("nachher", (NEU, "fassstapel_zerbrochen"))))


def krug():
    blatt("vorher_nachher_tonkrug", "tonkrug_zerbrochen",
          (("vorher", None), ("nachher", (NEU, "tonkrug_zerbrochen"))))


def schutt():
    blatt("vorher_nachher_schutthaufen", "schutthaufen", (("vorher", None), ("nachher, mehr Kontrast", (NEU, "schutthaufen"))))


def ansichten():
    for name, heil in (("spinnweben", None), ("spinnweben_bild", None), ("fassstapel_zerbrochen", "fassstapel"),
                       ("tonkrug_zerbrochen", "tonkrug")):
        web = name.startswith("spinnweben")
        if web:
            mitte, r = (0.42, -0.62, 0.42), 1.15
            winkel = ((45, -12, "vorn (Raumecke)"), (15, -12, "links davon"), (75, -12, "rechts davon"),
                      (45, -38, "von unten"))
        else:
            mitte, r = ((0.0, 0.3, 0.0), 0.98) if heil == "fassstapel" else ((0.0, 0.1, 0.0), 0.5)
            winkel = ((0, 22, "vorn"), (90, 22, "Seite"), (180, 22, "hinten"), (35, 45, "schraeg oben"))
        d = r / math.sin(math.radians(15))
        zellen = []
        for i, (az, hoch, s) in enumerate(winkel):
            R.leer()
            netze = R.laden(os.path.join(NEU, name + ".glb"))
            if name.endswith("_bild"):
                ausstanzen(netze)
            a, e = math.radians(az), math.radians(hoch)
            ort = (mitte[0] + math.sin(a) * math.cos(e) * d, mitte[1] + math.sin(e) * d,
                   mitte[2] + math.cos(a) * math.cos(e) * d)
            zellen.append(R.titel(R.aufnahme(ort, mitte, 30, (340, 320), "hell", grund=(46, 40, 52)),
                                  "%s: %s" % (name, s) if i == 0 else s))
        R.speichern(R.raster([zellen]), HIER, "ansicht_" + name)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    nur = argv[argv.index("--nur") + 1].split(",") if "--nur" in argv else None
    os.makedirs(TMP, exist_ok=True)
    R.einrichten(TMP)
    for key, fn in (("netz", netz), ("fass", fass), ("krug", krug), ("schutt", schutt), ("ansichten", ansichten)):
        if nur is None or key in nur:
            fn()
    shutil.rmtree(TMP, ignore_errors=True)


if __name__ == "__main__":
    main()
