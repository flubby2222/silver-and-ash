"""Pruefung fuer naht_pruefen.py mit selbst gebauten Signalen (Issue #1254): jede Auffaelligkeit wird an einer Naht gefunden,
die sie wirklich hat, und eine saubere Naht bleibt ohne Befund.

Aufruf: python tools/audio/naht_pruefen.tests.py
"""

import array
import math
import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).parent))
import naht_pruefen as n  # noqa: E402

RATE = 44100


def sinus(sekunden: float, pegel: float, frequenz: float = 220.0, phase: float = 0.0) -> list[int]:
    """Stereo-Frames (verschachtelt) eines Sinus; die Phase wird in Frames weitergefuehrt."""
    werte = []
    for i in range(round(sekunden * RATE)):
        wert = round(32767 * pegel * math.sin(2 * math.pi * frequenz * (i + phase) / RATE))
        werte += [wert, wert]
    return werte


def messen(werte: list[int], naht_s: float) -> dict[str, float]:
    return n.messe(array.array("h", werte), RATE, naht_s, 1.0, 2)


class NahtPruefenTests(unittest.TestCase):
    def test_a_continuous_tone_has_no_finding(self):
        werte = sinus(3.0, 0.3)
        w = messen(werte, 1.5)
        self.assertAlmostEqual(w["davor"], w["danach"], delta=0.1)
        self.assertLess(w["verhaeltnis"], 1.1)
        self.assertLess(w["luecke"], 1.0)  # ein Nulldurchgang ist hoechstens ein Frame

    def test_a_gap_of_30_ms_is_measured(self):
        werte = sinus(1.5, 0.3)
        luecke = [0] * (2 * round(0.03 * RATE))
        werte = werte + luecke + sinus(1.5, 0.3, phase=1.5 * RATE + 0.03 * RATE)
        self.assertAlmostEqual(messen(werte, 1.5)["luecke"], 30.0, delta=1.0)

    def test_a_level_step_of_6_db_is_measured(self):
        werte = sinus(1.5, 0.4) + sinus(1.5, 0.2, phase=1.5 * RATE)
        w = messen(werte, 1.5)
        self.assertAlmostEqual(w["danach"] - w["davor"], -6.0, delta=0.2)

    def test_a_click_makes_the_jump_larger_than_the_material_before(self):
        # Ein Sinus, der an der Naht um eine Viertelperiode versetzt weitergeht: vom Nulldurchgang auf den Scheitel.
        werte = sinus(1.5, 0.3) + sinus(1.5, 0.3, phase=1.5 * RATE + RATE / 220 / 4)
        self.assertGreater(messen(werte, 1.5)["verhaeltnis"], 2.0)


if __name__ == "__main__":
    unittest.main()
