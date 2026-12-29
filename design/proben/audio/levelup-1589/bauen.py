#!/usr/bin/env python3
"""Hoerprobe #1589: Levelaufstieg als EIN heller Glockenschlag, zwei Fassungen.

    python design/proben/audio/levelup-1589/bauen.py
"""
import random
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parents[3] / "tools" / "audio" / "hoerfilm"))
import klang as k  # noqa: E402
import synth as s  # noqa: E402

ZIEL_L100 = -16.0   # heute -18,5; der Schlag soll ueber dem Kampf stehen
SPITZE = -3.0


def teiltoene(f, liste):
    """Jeder Teilton doppelt, um wenige Cent verstimmt: die langsame Schwebung einer gegossenen Glocke."""
    out = []
    for verhaeltnis, tau, g, schwebung in liste:
        out.append((f * verhaeltnis, tau, g))
        out.append((f * verhaeltnis + schwebung, tau, g * 0.45))
    return out


def glocke_a():
    """Kleine Kirchenglocke: Grundton G5 mit Unterton, Mollterz und Quinte, klingt warm lange aus."""
    rng = random.Random(158901)
    laenge = 1.80
    n = s.n_of(laenge)
    x = k.moden(n, teiltoene(784.0, [
        (0.500, 0.85, 0.30, 0.7), (1.000, 0.55, 0.60, 1.1), (1.189, 0.42, 0.42, 1.3), (1.498, 0.28, 0.22, 1.7),
        (2.000, 0.50, 1.00, 1.9), (2.520, 0.20, 0.30, 2.3), (3.010, 0.22, 0.36, 2.9), (4.070, 0.11, 0.24, 3.1),
        (5.230, 0.05, 0.14, 4.0)]), rng, 0.0015)
    schlag = s.mul(s.hp1(k.rausch(laenge, rng), 2800.0), s.env_ad(n, 0.0002, 0.004))
    k.schicht(x, schlag, -13.0)
    hoeh = s.reflections(x, [(23, 0.16), (41, 0.11), (67, 0.08)], 0.0, 4200.0)
    s.add_into(x, hoeh, 0, 1.0)
    return k.fertig(x, laenge, 0.70, ZIEL_L100, SPITZE)


def glocke_b():
    """Silberne Glocke: heller (C6), reiner, ohne Mollterz, kuerzer - ein klares Ting."""
    rng = random.Random(158902)
    laenge = 1.25
    n = s.n_of(laenge)
    x = k.moden(n, teiltoene(1046.5, [
        (0.500, 0.40, 0.18, 0.8), (1.000, 0.40, 1.00, 1.4), (2.000, 0.27, 0.55, 2.2), (2.990, 0.17, 0.38, 2.6),
        (4.170, 0.09, 0.26, 3.4), (5.430, 0.05, 0.15, 4.2)]), rng, 0.0008)
    schlag = s.mul(s.hp1(k.rausch(laenge, rng), 3500.0), s.env_ad(n, 0.0001, 0.0025))
    k.schicht(x, schlag, -11.0)
    s.add_into(x, s.reflections(x, [(19, 0.12), (37, 0.07)], 0.0, 6000.0), 0, 1.0)
    return k.fertig(s.lp1(x, 11000.0), laenge, 0.45, ZIEL_L100, SPITZE)


if __name__ == "__main__":
    k.schreibe_alle(HERE, {"glocke-a": glocke_a, "glocke-b": glocke_b})
