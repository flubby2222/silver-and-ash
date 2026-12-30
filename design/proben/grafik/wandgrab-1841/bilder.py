"""Probebilder #1841, nutzt die Hilfen aus wasserspeier-1810/bilder.py.

Aufruf (aus dem Repository-Wurzelverzeichnis, nach wandgrab_kacheln.py; Spielfotos aus fotoprobe.py):
  blender --background --python design/proben/grafik/wandgrab-1841/bilder.py -- <arbeitsordner> [fotoordner] [niedrig]

Ohne Fotoordner: je Entwurf vier Ansichten, ohne und mit Schattierung, Atlas, Reihe neben dem Bestand. Mit Fotoordner
zusaetzlich das Vergleichsblatt aus dem Spiel (3 m, 9 m, Kneifprobe) und je Entwurf eine Nahansicht.
"""
import itertools
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.join(HERE, "..", "wasserspeier-1810")]
sys.dont_write_bytecode = True

import importlib.util  # noqa: E402

import bpy  # noqa: E402

import wandgrab_kacheln as W  # noqa: E402

_spec = importlib.util.spec_from_file_location("bilder1810", os.path.join(HERE, "..", "wasserspeier-1810", "bilder.py"))
B = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(B)

NAMEN = {"a": "A  Der Gebannte", "b": "B  Der Grabstein", "n": "A niedrig  Der Liegende"}
DATEI = {"a": "wall_tile_tomb_banned", "b": "wall_tile_tomb_stone", "n": "wall_tile_tomb_lying"}
MODELL = os.path.join(HERE, "modell")


def bauen(fassung, ordner, name, ohne_wand=False, schatten=True):
    pal = W.palette()
    bpy.ops.wm.read_factory_settings(use_empty=True)
    W.PF._nummer = itertools.count()
    k, maler, _, _ = W.ENTWUERFE[fassung](W.KB.wandkachel(os.path.join(W.WT.TEXTURES, W.WT.WALL_FILES["a"]), pal["Stein"]))
    if ohne_wand:
        k.flaechen = [f for f in k.flaechen if f["tag"] not in ("wand", "laib", "grund", "verdeckt")]
    os.makedirs(ordner, exist_ok=True)
    W.KB.bauen(k, name, pal, maler, ordner, schatten=schatten)
    return os.path.join(ordner, name + ".glb")


def aufnahme(dateien, ziel, az, ho, breite, w, h, pfad):
    sc = B.szene()
    for d in dateien:
        B.laden(d)
    B.kamera(sc, ziel, az, ho, breite, w, h, pfad)
    return B.lade_png(pfad)


def blatt(teile, kopf, pfad):
    b = np.concatenate(teile, 1)
    B.speichern(np.concatenate([B.titel(b.shape[1], kopf), b], 0), pfad)


def gross(a, n):
    return np.repeat(np.repeat(a, n, 0), n, 1)


def spielblatt(fotos, titel, datei, oben):
    """Je Stueck ein Ausschnitt aus 3 m, darunter die Reihe aus 9 m und die Kneifprobe. oben: erste Zeile des Fernbilds."""
    foto = lambda n: B.lade_png(os.path.join(fotos, n + ".png"))[..., :4]
    n = len(titel)
    b = 426 * 4
    nah = np.concatenate([foto("grab-3m-%d" % i)[:, 214:640] for i in range(n)], 1)
    rand = (b - nah.shape[1]) // 2
    nah = np.pad(nah, ((0, 0), (rand, b - nah.shape[1] - rand), (0, 0)))
    nah[nah[..., 3] == 0] = B.HG + (1.0,)
    fern = foto("grab-9m")
    k = fern[:480, 3:851][:, :, :3].reshape(60, 8, 106, 8, 3).mean((1, 3))
    knf = np.concatenate([gross(k, 16), np.ones((960, 1696, 1), np.float32)], 2)
    knf = np.pad(knf, ((0, 0), (4, 4), (0, 0)))[2 * oben:2 * oben + 580]
    knf[..., 3] = 1
    zwei = gross(fern, 2)[2 * oben:2 * oben + 580, 2:2 + b]
    B.speichern(np.concatenate([B.titel(b, [(rand + 8 + 426 * i, t + ", 3 m") for i, t in enumerate(titel)]), nah,
                                B.titel(b, [(8, "dieselbe Reihe aus 9 m (zweifach vergrößert)")]), zwei,
                                B.titel(b, [(8, "Kneifprobe: das 9-m-Bild auf 1/8 verkleinert")]), knf[:, :b]], 0),
                os.path.join(HERE, datei))


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    teil = os.path.abspath(args[0])
    os.makedirs(teil, exist_ok=True)
    p = lambda n: os.path.join(teil, n + ".png")
    if len(args) > 1:
        fotos = os.path.abspath(args[1])
        if len(args) > 2:                                          # niedrige Fassung
            spielblatt(fotos, ["heute: niedriges Wandgrab", NAMEN["n"], NAMEN["a"]], "04-niedrig-vergleich.png", 0)
            nahe = [("n", 1)]
        else:
            spielblatt(fotos, ["heute: Wandgrab", NAMEN["a"], NAMEN["b"], "zum Vergleich: zugemauertes Fenster"],
                       "01-vergleich-im-spiel.png", 0)
            nahe = [("a", 1), ("b", 2)]
        for f, i in nahe:
            B.speichern(gross(B.lade_png(os.path.join(fotos, "grab-3m-%d.png" % i)), 2), os.path.join(HERE, "02-nah-%s.png" % f))
        return
    m = (0.0, 1.97, 0.0)
    for f in "abn":
        kachel = os.path.join(MODELL, DATEI[f] + ".glb")
        allein = bauen(f, teil, "allein_" + f, ohne_wand=True)
        roh = bauen(f, teil, "roh_" + f, schatten=False)
        bild = [aufnahme([d], m, az, ho, 4.3, 400, 560, p("%s%d" % (f, i))) for i, (d, az, ho) in enumerate(
            [(kachel, 0, 0), (allein, -90, 0), (allein, 180, 0), (kachel, -35, 25), (roh, -20, 0), (kachel, -20, 0)])]
        blatt(bild, [(8 + 400 * i, t) for i, t in enumerate([NAMEN[f] + ": vorn", "Seite (ohne Wandfeld)", "hinten (ohne Wandfeld)",
                                                             "schräg oben", "ohne Schattierung", "mit Schattierung"])],
              os.path.join(HERE, "ansichten_%s.png" % f))
    alt = os.path.join(W.ROOT, "assets", "models", "wall_tile_")
    reihe = [("im Spiel: Wandgrab", [alt + "tomb_foot.glb", alt + "tomb_top.glb"]), ("im Spiel: niedriges Wandgrab", [alt + "tomb_low.glb"]),
             ("im Spiel: Blendfenster", [alt + "blind_window.glb"])]
    reihe += [(NAMEN[f], [os.path.join(MODELL, DATEI[f] + ".glb")]) for f in "abn"]
    blatt([aufnahme(d, (0, 2.8, 0), -20, 0, 6.0, 340, 640, p("r%d" % i)) for i, (_, d) in enumerate(reihe)],
          [(6 + 340 * i, t) for i, (t, _) in enumerate(reihe)], os.path.join(HERE, "vergleich_bestand.png"))
    atl = [np.pad(gross(B.lade_png(os.path.join(MODELL, DATEI[f] + ".png")), 2), ((0, 0), (6, 6), (0, 0))) for f in "abn"]
    for a in atl:
        a[..., 3] = 1
    blatt(atl, [(8 + 524 * i, NAMEN[f] + ": Atlas, zweifach") for i, f in enumerate("abn")], os.path.join(HERE, "atlanten.png"))


if __name__ == "__main__":
    main()
