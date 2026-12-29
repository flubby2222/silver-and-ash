#!/usr/bin/env python3
"""Hoerprobe #1587: Silber einsammeln mit mehr "Pling", zwei Fassungen mit je drei Spielarten.

    python design/proben/audio/silber-1587/bauen.py

Viele Muenzen kurz hintereinander: Im Spiel hat jede Datei nur eine Stimme, ein neuer Start schneidet den alten ab.
Deshalb je Fassung drei leicht verschiedene Dateien (wechseln sich ab), kurzer Abfall und wenig ueber 5 kHz.
"""
import random
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parents[3] / "tools" / "audio" / "hoerfilm"))
import klang as k  # noqa: E402
import synth as s  # noqa: E402

ZIEL_L100 = -19.0   # heute -22,2: etwas praesenter, weiter deutlich unter Schuss und Treffer
SPITZE = -4.0


def pling(halbtoene, saat):
    """Fassung A: ein einzelnes klares Pling (E6) mit einem leisen Anschlag auf Metall."""
    def bau():
        rng = random.Random(saat)
        laenge = 0.42
        n = s.n_of(laenge)
        f = 1318.5 * 2 ** (halbtoene / 12)
        x = k.moden(n, [(f, 0.115, 1.0), (f * 1.0035, 0.115, 0.30), (f * 2.0, 0.060, 0.42),
                        (f * 2.76, 0.030, 0.22), (f * 5.40, 0.008, 0.10)], rng, 0.0008)
        tick = s.mul(s.svf(k.rausch(laenge, rng), 5200.0, 1.4, "bp"), s.env_ad(n, 0.0002, 0.0018))
        k.schicht(x, tick, -14.0)
        return k.fertig(s.lp1(x, 9000.0), laenge, 0.12, ZIEL_L100, SPITZE)
    return bau


def klirren(halbtoene, saat):
    """Fassung B: Muenze schlaegt auf Muenze - zwei rasche Anschlaege, der zweite hoeher und klingend."""
    def bau():
        rng = random.Random(saat)
        laenge = 0.40
        n = s.n_of(laenge)
        x = s.zeros(n)
        for ab, grund, tau, pegel in ((0.000, 1975.5, 0.030, -4.0), (0.042, 2637.0, 0.085, 0.0)):
            f = grund * 2 ** (halbtoene / 12)
            stueck = n - s.n_of(ab)
            scheibe = k.moden(stueck, [(f, tau, 1.0), (f * 1.006, tau, 0.35), (f * 1.59, tau * 0.55, 0.40),
                                       (f * 2.14, tau * 0.30, 0.20), (f * 0.5, tau * 1.2, 0.30)], rng, 0.0004)
            tick = s.mul(s.hp1(k.rausch(stueck / k.SR, rng), 2500.0), s.env_ad(stueck, 0.0001, 0.0012))
            k.schicht(scheibe, tick, -11.0)
            k.schicht(x, scheibe, pegel, ab)
        return k.fertig(s.lp1(x, 8000.0), laenge, 0.12, ZIEL_L100, SPITZE)
    return bau


KLAENGE = {
    "silber-a-1": pling(0.0, 158701), "silber-a-2": pling(0.6, 158702), "silber-a-3": pling(-0.5, 158703),
    "silber-b-1": klirren(0.0, 158711), "silber-b-2": klirren(1.0, 158712), "silber-b-3": klirren(-0.8, 158713),
}

if __name__ == "__main__":
    k.schreibe_alle(HERE, KLAENGE)
