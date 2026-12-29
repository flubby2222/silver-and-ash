"""HUD-Zeichen der Wurfmesser als kleines Rendering ihres 3D-Modells (Issue #821, seit #1459 in der Waffenpalette).

Aufruf (Blender rendert das Modell; nichts wird heruntergeladen):
  "D:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python tools/hud/hud_wurfmesser.py [-- <Ausgabeordner>]

Rendern, Waffenpalette, Schatten und Einsetzen kommen von tools/hud/hud_klinge.py. icon_knives (in Ruhe, etwas dunkler) und
icon_knives_active (gewaehlt) behalten Platz und Groesse; beide Tabellen bleiben gleich. Fehlen die Teile im Atlas, legt sie die
fruehere Fassung an (design/archiv/code/wurfmesser-1459/hud_wurfmesser.py). Zwei Laeufe liefern bitgleiche Dateien.
"""
import importlib.util, os

HERE = os.path.dirname(os.path.abspath(__file__))
STUECK = dict(modell="throwing_knife", ansicht="seite", drehung=20, rand=1, waffe=True, hell=.8, reihen=["Klingensilber", "Waffe Stahl", "Waffe Holz"])
SPREIZEN = {"icon_knives": [40, 205], "icon_knives_active": [40, 225]}

if __name__ == "__main__":
    spec = importlib.util.spec_from_file_location("hud_klinge", os.path.join(HERE, "hud_klinge.py"))
    klinge = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(klinge)
    klinge.ersetzen(STUECK, SPREIZEN)
