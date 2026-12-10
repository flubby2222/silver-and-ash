"""Rendert nur das Library Logo fuer Steam (transparent, genau --breite Pixel breit), mit denselben Logo-Schaltern wie zuschnitt.py.

Aufruf (Blender, weil das Schild ueber bpy gerendert wird; SCHILD_CACHE zeigt auf den Cache-Ordner des Schilds):
  blender --background --python tools/steam/bibliotheks_logo.py -- --aus <datei.png> [--breite 1280] \
      --logo-stil B_L1B4 --logo-modul schild --nur-schrift --metall silber
Steam verlangt fuer das Library Logo 1280 px Breite und/oder 720 px Hoehe (Steamworks, Library Assets).
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bildhilfe as bh   # noqa: E402
import zuschnitt as zs   # noqa: E402


def main():
    a = zs.parse_args()
    breite = int(a.get("breite") or 1280)
    if not a.get("aus"):
        sys.exit("--aus <datei.png> fehlt")
    img = zs.bibliotheks_logo(a, breite)
    bh.save_png(img, a["aus"])
    print("BIBLIOTHEKS_LOGO %dx%d -> %s" % (img.shape[1], img.shape[0], a["aus"]))


if __name__ == "__main__":
    main()
