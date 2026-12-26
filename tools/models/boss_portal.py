"""Bossraum-Portal (Issue #568, neu gebaut in #1574): grosses Spitzbogen-Portal ueber zwei Zellen und seine zwei Fluegel.

Erzeuger fuer das Spiel. Erzeugt nur Modelle und Texturen nach assets/models/, keine Probebilder, dazu die Liste der
gelesenen Wand-Texturen (tools/models/boss_portal_sources.sha256). Gebaut wird in tuer_bauen.py: die Fluegel in
tuer_fluegel_schlank.py (bosstor), der Stein in tuer_rahmen_schlank.py (bossportal); hoechstens 400 Dreiecke je Datei.

Aufruf (aus dem Repository-Wurzelverzeichnis), danach python tools/models/check_closed.py und tools/models/checksums.py:
    "D:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python tools/models/boss_portal.py

Alles per Skript, nichts heruntergeladen. Spiel-Achsen (x seitlich, y oben, z vorn), Meter. Ursprung: Mitte der Tuer auf
dem Boden, also auf der Grenze der beiden Tuerzellen; der Durchgang laeuft entlang z, die Wandebenen liegen bei z = +-1.
Das Portal fuellt 4 m Wandbreite (x = -2 .. 2) und 6 m Hoehe (die Raumhoehe); die lichte Oeffnung ist 2 m breit und
5,075 m hoch. Unter dem Ansatz (3,2 m) stehen vier Gewaendestufen, darueber der vordere Bogenlauf und dahinter eine
Schraege bis zur Tuerebene; dieselben Masse fuehrt BossPortalShape im Core als Trefferkoerper.

  door_boss.glb             die beiden Fluegel leaf_a (rechts, +x) und leaf_b (links)
  door_frame_boss_<v>.glb   das Steinportal fuer die Wandvariante v (a, b, c, d): portal_front (Stein der +z-Seite) und
                            portal_back (Stein der -z-Seite)
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import pillar_kit as PK  # noqa: E402
import tuer_bauen as TB  # noqa: E402

TOOLS = os.path.dirname(os.path.abspath(__file__))
OUT_DIR = os.path.join(os.path.dirname(os.path.dirname(TOOLS)), "assets", "models")
SOURCES = os.path.join(TOOLS, "boss_portal_sources.sha256")


def main():
    TB.bauen(OUT_DIR, ["door_boss", "door_frame_boss"])
    PK.write_sources(SOURCES, "tools/models/boss_portal.py", "boss portal")


if __name__ == "__main__":
    main()
