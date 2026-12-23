"""Beurteilungsbilder Props Paket 2, Runde 2 (#1465). Kein Spielbild: Blender-Nachbau (psx).

Aufruf: blender --background --python bilder.py [-- --nur abnahme,vergleich,neun_meter,nahblatt,ansichten,
                                                     bestand,texturen,abdeckung]      Ziel: blaetter/
Kamera, Raum und Werkzeuge kommen aus ../bilder.py (Runde 1). "vorher" sind die Modelle aus ../modell.
"""
import importlib.util
import json
import math
import os
import sys
import tempfile

import bpy
import numpy as np
from bpy_extras.object_utils import world_to_camera_view

HIER = os.path.dirname(os.path.abspath(__file__))
R1DIR = os.path.abspath(os.path.join(HIER, ".."))
sys.dont_write_bytecode = True


def _modul(name, pfad):
    spec = importlib.util.spec_from_file_location(name, pfad)
    m = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(m)
    return m


R = _modul("bilder1465r1", os.path.join(R1DIR, "bilder.py"))
P2 = _modul("props1465r2", os.path.join(HIER, "props.py"))
B, psx, V, G = R.B, R.psx, R.V, R.G

ZIEL = os.path.join(HIER, "blaetter")
NEU = os.path.join(HIER, "modell")
ALT = os.path.join(R1DIR, "modell")
TMP = os.path.join(tempfile.gettempdir(), "props1465r2")
FLACH = os.path.join(TMP, "flach")
ALLE = list(R.P.STUECKE)                                  # acht Stuecke in der Reihenfolge von Runde 1
GEAENDERT = list(P2.STUECKE)
R.ZIEL = B.ZIEL = ZIEL
R.TMP = B.TMP = TMP
B.MODELL, B.FLACH = NEU, FLACH
text, titel, raster, speichern, aufnahme = B.text, B.titel, B.raster, B.speichern, B.aufnahme
NAMEN, szene, spielfigur, kneif = R.NAMEN, R.szene, R.spielfigur, R.kneif


def ordner(name, vorher=False):
    return ALT if vorher or name not in GEAENDERT else NEU


def stueck(name, x=0.0, z=0.0, gier=0.0, vorher=False, wo=None):
    return B.laden(os.path.join(wo or ordner(name, vorher), name + ".glb"), x, z, gier)


R.stueck = stueck


def zahlen(vorher=False):
    z = {}
    for d in (ALT,) if vorher else (ALT, NEU):
        with open(os.path.join(d, "kennzahlen.json"), encoding="utf-8") as f:
            z.update({e["name"]: e for e in json.load(f)})
    return z


# ================================================================================================================ Abnahme
# vorn die flachen Stuecke, hinten die hohen; gegeneinander versetzt, damit sich nichts verdeckt
STELLUNG = (("sargstapel", -4.45, -3.7, 30), ("statue", -1.95, -3.8, 12), ("altar", 0.35, -3.95, 0),
            ("kohlebecken", 2.55, -3.6, 0), ("sarkophag_zu", 4.65, -3.55, -55), ("sarkophag_offen", -2.45, -0.1, 8),
            ("schaedelgruppe", -0.2, -0.2, -8), ("knochenhaufen", 1.5, -0.25, -18))
FIGUR = (2.95, 1.0, -20)
KAMERA = ((0.0, 4.15, 4.6), (0.0, 0.35, -2.15), 50)


def abdeckung(stellung, figur, kamera):
    """Bildschirm-Kaesten aller Stuecke; meldet Ueberschneidungen und Kaesten ausserhalb des Bildes."""
    augen, ziel, fov = kamera
    cam = psx.camera()
    psx.setup_render(854, 480)
    cam.data.angle = math.radians(fov)
    psx.aim(cam, G(V(*augen)), G(V(*ziel)))
    kaesten = {}
    for name, netze in [(n, stueck(n, x, z, g)) for n, x, z, g in stellung] + [("figur", spielfigur(*figur))]:
        bpy.context.view_layer.update()
        p = [world_to_camera_view(bpy.context.scene, cam, o.matrix_world @ v.co) for o in netze for v in o.data.vertices]
        kaesten[name] = (min(a.x for a in p) * 854, (1 - max(a.y for a in p)) * 480, max(a.x for a in p) * 854,
                         (1 - min(a.y for a in p)) * 480)
    schlecht = []
    namen = list(kaesten)
    for i, a in enumerate(namen):
        x0, y0, x1, y1 = kaesten[a]
        print("KASTEN %-16s x %4.0f..%4.0f  y %4.0f..%4.0f" % (a, x0, x1, y0, y1))
        if x0 < 0 or y0 < 0 or x1 > 854 or y1 > 480:
            schlecht.append(a + " ragt aus dem Bild")
        for b in namen[i + 1:]:
            u0, v0, u1, v1 = kaesten[b]
            if min(x1, u1) > max(x0, u0) and min(y1, v1) > max(y0, v0):
                schlecht.append("%s / %s: %.0f x %.0f px" % (a, b, min(x1, u1) - max(x0, u0), min(y1, v1) - max(y0, v0)))
    print("ABDECKUNG", "keine" if not schlecht else schlecht)


def abnahmeraum(vorher=False):
    szene((6.0, 4.5, -9.0, 5.5), ende=-4.75)
    for name, x, z, gier in STELLUNG:
        stueck(name, x, z, gier, vorher=vorher)
    spielfigur(*FIGUR)
    return aufnahme(KAMERA[0], KAMERA[1], KAMERA[2], (854, 480), "spiel")


def abnahme():
    img = abnahmeraum()
    speichern(img, "abnahme_spielaufloesung")
    speichern(titel(img, "Abnahmebild #1465 Runde 2: acht Stuecke + Jaeger (1,8 m) - Blender-Nachbau, kein Spielbild",
                    14), "abnahme")
    speichern(raster([[titel(kneif(img), "Kneif-Test 1/8 (Runde 2)")],
                      [titel(kneif(abnahmeraum(vorher=True)), "Kneif-Test 1/8 (Modelle aus Runde 1, gleiche Stellung)")]]),
              "kneiftest")


# ============================================================================================================== Vergleich
def nah(name, vorher):
    zahl = zahlen()[name]
    b, h, tief = zahl["masse"]
    szene((3.0, 4.0, -8.0, 2.0), ende=-2.0)
    stueck(name, 0.0, 0.0, 24.0 if name != "altar" else 12.0, vorher=vorher)
    d = max(1.55, max(b, h * 1.45) * 1.08) + max(0.0, tief - 1.5) * 0.9
    auge = max(1.0, min(1.9, h * 0.6 + 0.85))
    return aufnahme((0.0, auge, d), (0.0, h * 0.44, 0.0), 58, (600, 440), "spiel")


def vergleich():
    alt, neu = zahlen(True), zahlen()
    zeilen = [[titel(nah(n, True), "%s  VORHER  %d Dreiecke" % (NAMEN[n], alt[n]["dreiecke"]), 17),
               titel(nah(n, False), "%s  NACHHER  %d Dreiecke" % (NAMEN[n], neu[n]["dreiecke"]), 17)]
              for n in GEAENDERT]
    speichern(raster(zeilen[:4], 6), "vergleich_1")
    speichern(raster(zeilen[4:], 6), "vergleich_2")


def nahblatt():
    zellen = [titel(nah(n, False), NAMEN[n], 17) for n in ALLE]
    speichern(raster([zellen[0:3], zellen[3:6], zellen[6:8]]), "nahblatt")


# ============================================================================================================= Neun Meter
REIHE = ("sarkophag_zu", "statue", "sargstapel", "altar", "kohlebecken", "sarkophag_offen", "knochenhaufen",
         "schaedelgruppe")


def neun(vorher):
    """Spielkamera: 854 x 480, 70 Grad senkrecht, Augen 1,6 m, 9 m Abstand."""
    szene((9.0, 4.5, -13.0, 2.5), ende=-2.5)
    z = zahlen(vorher)
    x = -(sum(z[n]["masse"][0] + 0.22 for n in REIHE) - 0.22) / 2
    for name in REIHE:
        breite = z[name]["masse"][0]
        stueck(name, x + breite / 2, 0.0, 20.0 if name != "sargstapel" else 34.0, vorher=vorher)
        x += breite + 0.22
    spielfigur(-8.9, 0.0, -10)
    return aufnahme((0.0, 1.6, 9.0), (0.0, 1.0, 0.0), 70, (854, 480), "spiel")


def neun_meter():
    alt, neu = neun(True), neun(False)
    speichern(neu, "neun_meter_spielaufloesung")
    speichern(raster([[titel(alt, "VORHER: alle acht aus 9 m, 854 x 480 - kein Spielbild")],
                      [titel(neu, "NACHHER: dieselbe Kamera, dasselbe Licht")]]), "neun_meter")

    def lupe(img):
        return np.repeat(np.repeat(img[175:315, 60:674], 3, 0), 3, 1)
    speichern(raster([[titel(lupe(alt), "VORHER, Ausschnitt x3", 22)], [titel(lupe(neu), "NACHHER, Ausschnitt x3", 22)]]),
              "neun_meter_lupe")


# ================================================================================================================= Uebrige
def ansichten():
    for name in GEAENDERT:
        szene()
        P2.bauen(name, FLACH, schattiert=False)
        B.szene = lambda raum=None, ende=None: szene(raum, ende)
        B.stueck = lambda n, x=0.0, z=0.0, gier=0.0, ordner=NEU: stueck(n, x, z, gier, wo=ordner)
        B.ansichten(name, zahlen()[name])


def bestand():
    R.bestand()


def texturen():
    zellen = []
    for name in ALLE:
        a = psx.load_png(os.path.join(ordner(name), name + ".png"))[::-1]
        h, w = a.shape[:2]
        a = np.repeat(np.repeat(a, 2, 0), 2, 1)
        a = np.concatenate([np.full((24, a.shape[1], 3), 24.0), a], 0)
        text(a, "%s %dx%d (x2)" % (NAMEN[name], w, h), 2, 0, 14)
        zellen.append(a)
    speichern(raster([zellen[0:3], zellen[3:6], zellen[6:8]], 10, (24, 24, 24)), "texturen")


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    nur = argv[argv.index("--nur") + 1].split(",") if "--nur" in argv else None
    os.makedirs(ZIEL, exist_ok=True)
    os.makedirs(TMP, exist_ok=True)
    psx.TMP = os.path.join(TMP, "passes")
    for key, fn in (("abnahme", abnahme), ("vergleich", vergleich), ("neun_meter", neun_meter), ("nahblatt", nahblatt),
                    ("ansichten", ansichten), ("bestand", bestand), ("texturen", texturen)):
        if nur is None or key in nur:
            fn()
    if nur and "abdeckung" in nur:
        szene()
        abdeckung(STELLUNG, FIGUR, KAMERA)


if __name__ == "__main__":
    main()
