"""Aufstellungen fuer Bilder und Anschlusspruefung (Issue #1522): reine Daten.

Raum 12 x 12 m wie in #1401 (3 x 3 Felder zu 4 m, Saeulen an den Feldecken (+-2, +-2), Kaempfer 3,0 m), dazu die
Konsolen an den Waenden an Stelle der Halbsaeulen und der Stumpf im Inneren eines Feldes.

Aufruf der Pruefung (die neuen Modelle und gewoelbefeld_4, gurtbogen_4 aus #1401 liegen dafuer zusammen in <Ordner>):
    blender -b -t 2 --python-exit-code 1 --python tools/models/anschluss_pruefen.py -- <diese Datei> <Ordner> krypta pfeilerraum hoch8 [--gegenprobe]
"""

import importlib.util
import os

_HIER = os.path.dirname(os.path.abspath(__file__))
_spec = importlib.util.spec_from_file_location("szenen_1401", os.path.join(_HIER, "..", "gewoelbe-paket3-1401", "szenen.py"))
_alt = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(_alt)


def halbe_breite(szene):
    return 6.0


def _saeulen(name):
    return [(name, (x, 0, z), 0) for x in (-2, 2) for z in (-2, 2)]


def _konsolen(name, kaempfer):
    return [(name, (x, kaempfer, z), w) for x, z, w in _alt._wandstellen()]


def krypta():
    return _alt.gewoelbe(3) + _saeulen("saeule_gedrungen_3") + _konsolen("konsole_kelch", 3) + [("stumpf_buendel", (0, 0, 0), 20)]


def pfeilerraum():
    return _alt.gewoelbe(3) + _saeulen("pfeiler_eckig_3") + _konsolen("konsole_neidkopf", 3) + [("stumpf_buendel", (0.3, 0, -4), 200)]


def hoch8():
    return _alt.gewoelbe(5) + _saeulen("pfeiler_eckig_5") + _konsolen("konsole_kelch", 5)


_TRAEGER = ("saeule", "halbsaeule", "pfeiler", "konsole")
AUFLAGER = [("gewoelbefeld_4", (0, 0.001), _TRAEGER), ("gurtbogen_4", (-0.04, -0.03), _TRAEGER)]
TIEFE = [("gurtbogen", "gewoelbefeld", 0.16), ("gurtbogen", "gurtbogen", 0.26)]
WEGE = {}
GEGENPROBE = [("saeule_gedrungen", (0.4, 0, 0)), ("pfeiler_eckig", (0, -0.2, 0)), ("konsole_kelch", (0, -0.3, 0)),
              ("konsole_neidkopf", (0, -0.3, 0)), ("stumpf", (0, 0.1, 0))]
