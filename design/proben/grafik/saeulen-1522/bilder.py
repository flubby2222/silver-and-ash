"""Bilder zum Probestueck #1522. In Blender nachgestellt, KEINE Spielbilder (wie #1401: Helligkeit je Flaeche, Laterne,
Nebel, 15 Bit, Punktmuster aus tools/models/psx.py; ohne Fackeln, Effekte, HUD).

Aufruf: blender -b -t 2 --python-exit-code 1 --python design/proben/grafik/saeulen-1522/bilder.py -- <Zielordner> [Bild ...]
Die Helfer (Raum, Kamera, Ansichten) kommen aus den Bildern von #1401.
"""

import importlib.util
import math
import os
import sys

import bpy
import numpy as np

HIER = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HIER, "..", "..", "..", ".."))
ALT = os.path.join(ROOT, "design", "proben", "grafik", "gewoelbe-paket3-1401")
sys.path[:0] = [os.path.join(ROOT, "tools", "models"), HIER]

_spec = importlib.util.spec_from_file_location("bilder_1401", os.path.join(ALT, "bilder.py"))
b = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(b)

import column_base as cb  # noqa: E402
import psx  # noqa: E402
import szenen_1522 as sz  # noqa: E402

MEINE = os.path.join(HIER, "modelle")
ORDNER = (MEINE, b.MODELLE, b.BESTAND)


def wo(name):
    return next(o for o in ORDNER if os.path.exists(os.path.join(o, name + ".glb")))


def szene(liste):
    for name, ort, grad in liste:
        b.stelle(name, ort, grad, wo(name))


NEU = ["saeule_gedrungen_3", "pfeiler_eckig_3", "stumpf_buendel", "konsole_kelch", "konsole_neidkopf"]


def ansichten_neu():
    reihen = []
    for n in NEU:
        z = np.concatenate(b.ansichten(n, 250, MEINE), axis=1)
        reihen.append(b.leiste(z, "%s, %d Dreiecke      vorn / Seite / hinten / schräg oben / schräg unten"
                               % (n.replace("_", " "), b.dreiecke(n, MEINE))))
    return np.concatenate(reihen, axis=0)


# (Modell oder None, Beschriftung, Breite in m, an der Wand mit Wandhoehe oder None, Hoehe des Ursprungs, neu)
REIHE = [("hunter", "Maßfigur 1,88 m", 1.5, None, 0.0, False),
         ("column_intact", "Säule im Spiel (12-Eck)", 1.2, None, 0.0, False),
         ("wall_pillar_room_a", "Wandpfeiler im Spiel", 1.2, 6.0, 0.0, False),
         ("saeule_rund_3", "Rundsäule (#1401)", 1.25, None, 0.0, False),
         ("saeule_buendel_3", "Bündelpfeiler (#1401)", 1.25, None, 0.0, False),
         ("halbsaeule_3", "Halbsäule (#1401)", 1.35, 3.3, 0.0, False),
         ("saeule_gedrungen_3", "NEU gedrungene Säule", 1.5, None, 0.0, True),
         ("pfeiler_eckig_3", "NEU eckiger Pfeiler", 1.35, None, 0.0, True),
         ("stumpf_buendel", "NEU Säulenstumpf", 1.75, None, 0.0, True),
         ("column_broken", "Zerbrochen (im Spiel)", 2.4, None, 0.0, False),
         ("konsole_kelch", "NEU Konsole Kelch", 1.35, 3.3, 3.0, True),
         ("konsole_neidkopf", "NEU Konsole Neidkopf", 1.35, 3.3, 3.0, True)]


def abnahme():
    """Alle Stuecke nebeneinander, orthografisch, im selben Massstab; Wandstuecke vor einer Wandscheibe."""
    b.leer()
    luecke, x, orte = 0.3, 0.0, []
    for name, text, breit, wand, y, neu in REIHE:
        m = x + breit / 2
        b.stelle(name, (m, y, 0.0), 0, wo(name))
        if wand:
            h = 6.0 if name.startswith("wall_pillar") else wand
            b.flaeche("catacomb_wall_b.png", (m - breit / 2, 0, -0.001), (m + breit / 2, 0, -0.001), (m + breit / 2, h, -0.001),
                      (m - breit / 2, h, -0.001), [(0, 0), (breit, 0), (breit, h), (0, h)])
        orte.append((m, text, neu, name))
        x += breit + luecke
    x -= luecke
    b.flaeche("catacomb_floor.png", (-0.5, -0.002, 1.3), (x + 0.5, -0.002, 1.3), (x + 0.5, -0.002, -0.9), (-0.5, -0.002, -0.9),
              [(-0.5, -1.3), (x + 0.5, -1.3), (x + 0.5, 0.9), (-0.5, 0.9)])
    W, H, pm = 2360, 800, 108.0
    blick = np.array((0.30, 0.14, 1.0))
    blick /= np.linalg.norm(blick)
    ziel = np.array((x / 2, H / pm / 2 - 0.75, 0.0))
    bild_ = np.array(b.foto(ziel + blick * 30, ziel, (W, H), art="hell", ortho=H / pm, hell=1.35), float)
    rechts = np.array((blick[2], 0, -blick[0]))
    rechts /= np.linalg.norm(rechts)
    for i, (m, text, neu, name) in enumerate(orte):
        u = float((np.array((m, 0, 0)) - ziel) @ rechts)
        px = int(W / 2 + u * pm - len(text) * 3.4)
        tri = "" if name == "hunter" else "%d Dreiecke" % b.dreiecke(name, wo(name))
        farbe = (255, 221, 150) if neu else (235, 230, 240)
        cb.text(bild_, text, max(px, 2), H - 44, 14, color=farbe)
        cb.text(bild_, tri, max(int(W / 2 + u * pm - len(tri) * 3.2), 2), H - 20, 13)
    return b.leiste(bild_, "Alle Stücke im selben Maßstab (108 px/m), Sockel auf dem Boden, Kämpfer bei 3,0 m; gelb = neu in #1522")


def _raum(name, ort, ziel, hoehe=6, winkel=70):
    b.leer()
    b.raum(hoehe)
    szene(getattr(sz, name)())
    return b.foto(ort, ziel, winkel=winkel)


def gewoelbe_krypta():
    return _raum("krypta", (-5.0, 1.6, 3.2), (1.0, 2.2, -2.0))


def gewoelbe_pfeiler():
    return _raum("pfeilerraum", (-4.4, 1.6, 4.9), (1.0, 2.3, -2.4))


def gewoelbe_hoch8():
    return _raum("hoch8", (-4.6, 1.6, 5.2), (0.6, 3.2, -3.0), 8)


def nah():
    """Anschluesse aus der Naehe: Kapitell zum Gewoelbe, Fuss aus 1 m Hoehe von der Seite, Konsolen aus Augenhoehe."""
    blicke = [("gedrungene Säule, Kapitell und Rippen", "krypta", (-3.7, 1.6, -0.1), (-2.0, 2.75, -2.0), 6, 70),
              ("Fuss und Eckzehen, 1,6 m", "krypta", (-0.95, 0.9, -0.8), (-2.0, 0.3, -2.0), 6, 55),
              ("eckiger Pfeiler, Kämpfer", "pfeilerraum", (-0.2, 1.6, -0.2), (-2.0, 2.6, -2.0), 6, 70),
              ("Konsole Kelch unter dem Gurt", "krypta", (-0.6, 1.6, -3.4), (-2.0, 2.6, -6.0), 6, 55),
              ("Konsole Neidkopf, 2,8 m", "pfeilerraum", (-1.2, 1.6, -3.4), (-2.0, 2.45, -6.0), 6, 45),
              ("Säulenstumpf, 2,3 m", "krypta", (1.4, 1.6, 1.8), (0.0, 0.8, 0.0), 6, 70)]
    f = []
    for t, s, ort, ziel, h, w in blicke:
        b.leer()
        b.raum(h)
        szene(getattr(sz, s)())
        f.append(b.leiste(b.foto(ort, ziel, (640, 400), winkel=w), t))
    return b.tafel(f, 3)


BILDER = {f.__name__: f for f in (ansichten_neu, abnahme, gewoelbe_krypta, gewoelbe_pfeiler, gewoelbe_hoch8, nah)}


def main():
    argv = sys.argv[sys.argv.index("--") + 1:]
    ziel = os.path.abspath(argv[0])
    os.makedirs(ziel, exist_ok=True)
    for name in argv[1:] or BILDER:
        cb.png(BILDER[name](), os.path.join(ziel, name + ".png"))
        print("Bild", name, flush=True)


if __name__ == "__main__":
    main()
