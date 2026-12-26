"""HUD-Zeichen der Peitsche als kleines Rendering ihres 3D-Modells (Issue #786, seit #1379 in der Waffenpalette).

Aufruf (Blender rendert das Modell; nichts wird heruntergeladen):
  "D:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python tools/hud/hud_peitsche.py [-- <Ausgabeordner>]

Rendern, Waffenpalette, Schatten und Einsetzen kommen von tools/hud/hud_klinge.py. icon_whip (in Ruhe, etwas dunkler) und
icon_whip_active (gewaehlt) behalten Platz und Groesse; beide Tabellen bleiben gleich. Blick wie beim bisherigen Zeichen: von
der Seite und 45 Grad von oben, damit Griff und Schlaufe zu sehen sind. Fehlen die Teile im Atlas, legt sie die fruehere Fassung an
(design/archiv/code/keule-peitsche-1379/hud_peitsche.py). Zwei Laeufe liefern bitgleiche Dateien.
"""
import importlib.util, os

HERE = os.path.dirname(os.path.abspath(__file__))
STUECK = dict(modell="whip_rest", ansicht="frei", az=0, el=45, rand=1, waffe=True, hell=1.0, reihen=["Waffe Silber", "Waffe Holz"])
SPREIZEN = {"icon_whip": [36, 170], "icon_whip_active": [44, 215]}

if __name__ == "__main__":
    spec = importlib.util.spec_from_file_location("hud_klinge", os.path.join(HERE, "hud_klinge.py"))
    klinge = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(klinge)
    klinge.ersetzen(STUECK, SPREIZEN)
