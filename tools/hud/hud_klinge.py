"""HUD-Zeichen der Silberklinge als kleines Rendering ihres 3D-Modells (Issue #1657), Gegenstueck zu tools/hud/hud_axt.py.

Aufruf (Blender rendert das Modell; nichts wird heruntergeladen):
  "D:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python tools/hud/hud_klinge.py [-- <Ausgabeordner>]

Laeuft nach tools/hud/hud_teile.py und tools/hud/hud_atlas_doppelt.py (sie zeichnen das alte, flache Zeichen). icon_blade und
icon_blade_active behalten Platz und Groesse: Nur ihre Pixel aendern sich, alle anderen Teile und beide Tabellen bleiben gleich.
Das Rendern und die Waffenpalette (Klingensilber, Stahl, Holz; Art Bible, Farben, Regel 10) kommen von tools/models/kartenbild.py,
damit das Zeichen dieselben Farben wie das Kartenbild hat; hier kommt nur der Schatten rechts unten dazu wie bei den anderen
Zeichen. Ohne Ausgabeordner schreibt es nach assets/hud/, sonst nach <Ordner>/hud/. Zwei Laeufe liefern bitgleiche Dateien.
"""
import importlib.util, json, os, shutil, subprocess, sys, tempfile

import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", ".."))
SRC = os.path.join(REPO, "assets", "hud")
OUT = os.path.join(sys.argv[sys.argv.index("--") + 1], "hud") if "--" in sys.argv else SRC
STUECK = dict(modell="blade_whole", ansicht="oben", rand=0, waffe=True, hell=.8, reihen=["Klingensilber", "Waffe Stahl", "Waffe Holz"])
UMRISS = (255, 0, 255)                  # Merkfarbe: der Umriss der Karten faellt hier weg
SPREIZEN = {"icon_blade": [40, 205], "icon_blade_active": [40, 225]}   # in Ruhe etwas dunkler; das ruhende Zeichen steht im Bonus-Fenster neben Herz und Auge
SCHATTEN = (14, 11, 20, 178)            # INK mit 0,7 Deckung wie hud_hochaufgeloest.py


def _load(name, file):
    spec = importlib.util.spec_from_file_location(name, os.path.join(HERE, file))
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


LB = _load("hud_lebensbalken", "hud_lebensbalken.py")  # PNG lesen und schreiben


def rendern(w, h, ordner, stueck, spreizen):
    """Beide Zeichen auf w x h Pixeln, harte Kante, Farben der Waffenpalette: Name -> RGBA."""
    tabelle = os.path.join(ordner, "zeichen.json")
    with open(tabelle, "w", encoding="utf-8") as f:
        json.dump([dict(stueck, name=n, spreizen=s, umriss=UMRISS) for n, s in spreizen.items()], f)
    subprocess.run([bpy.app.binary_path, "--background", "--python-exit-code", "1", "--python", os.path.join(REPO, "tools", "models", "kartenbild.py"),
                    "--", "--out", ordner, "--groesse", f"{w}x{h}", "--tabelle", tabelle], check=True, stdout=subprocess.DEVNULL)
    bilder = {n: LB.read_png(os.path.join(ordner, n + ".png")).copy() for n in spreizen}
    for b in bilder.values():
        b[(b[..., :3] == UMRISS).all(-1)] = 0
    return bilder


def halbieren(bild):
    """Fasst je 2 x 2 Pixel zusammen: gedeckt, sobald einer gedeckt ist (sonst verschwindet die duenne Parierstange), Farbe vom hellsten."""
    h, w = bild.shape[0] // 2, bild.shape[1] // 2
    v = bild.reshape(h, 2, w, 2, 4).transpose(0, 2, 1, 3, 4).reshape(h, w, 4, 4)
    wahl = (v[..., :3].astype(int).sum(-1) + 1000 * (v[..., 3] > 0)).argmax(-1)
    return np.take_along_axis(v, wahl[..., None, None], 2)[:, :, 0]


def mit_schatten(bild, sh):
    h, w = bild.shape[:2]
    aus = np.zeros((h + sh, w + sh, 4), np.uint8)
    voll = bild[..., 3] > 0
    aus[sh:, sh:][voll] = SCHATTEN
    aus[:h, :w][voll] = bild[voll]
    return aus


def ersetzen(stueck, spreizen):
    """Zeichnet die Zeichen aus <spreizen> (Name -> Helligkeit von, bis) als Rendering von <stueck> auf ihre Plaetze in beiden Atlanten."""
    os.makedirs(OUT, exist_ok=True)
    for name, sh in (("hud_parts_x2", 2), ("hud_parts", 1)):
        table = json.load(open(os.path.join(SRC, name + ".json"), encoding="utf-8"))
        atlas = LB.read_png(os.path.join(SRC, name + ".png")).copy()
        teile = [p for p in table["parts"] if p["name"] in spreizen]
        with tempfile.TemporaryDirectory(prefix="hudklinge") as ordner:
            w, h = teile[0]["w"] - sh, teile[0]["h"] - sh
            bilder = rendern(w, h, ordner, stueck, spreizen) if sh == 2 else {n: halbieren(b) for n, b in rendern(2 * w, 2 * h, ordner, stueck, spreizen).items()}
        for p in teile:
            atlas[p["y"]:p["y"] + p["h"], p["x"]:p["x"] + p["w"]] = mit_schatten(bilder[p["name"]], sh)
        LB.write_png(os.path.join(OUT, name + ".png"), atlas)
        if OUT != SRC:
            shutil.copyfile(os.path.join(SRC, name + ".json"), os.path.join(OUT, name + ".json"))
        print(name, stueck["modell"], "an Ort und Stelle ersetzt", flush=True)


if __name__ == "__main__":
    ersetzen(STUECK, SPREIZEN)
