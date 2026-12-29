#!/usr/bin/env python3
"""Hoerprobe #1587, Runde 2: A2 und B2 - dieselbe Richtung, weniger hohl und blechern.

    python design/proben/audio/silber-1587/runde-2/bauen.py

Urteil Runde 1: "Silber sound ist besser, aber etwas zu hohl und blechern". Gemessen (tools/audio/klanganalyse.py):
A bestand aus 3 Toenen ab 1,3 kHz, darunter nichts (hohl); in B klang ein unharmonischer Ton bei 4,2 kHz so lang wie
der Grundton und ein Unterton bei 1,3 kHz am laengsten (blechern, hohl). Hier: das helle Pling bleibt, dazu eine
kurze Masse im Anschlag (400-1200 Hz), ein dichter Muenzkoerper und deutlich kuerzere stoerende Teiltoene.
"""
import random
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parents[4] / "tools" / "audio" / "hoerfilm"))
import klang as k  # noqa: E402
import synth as s  # noqa: E402

ZIEL_L100 = -19.0   # wie Runde 1, damit nur die Klangfarbe entscheidet
SPITZE = -4.0


def masse(x, spitze, rng, pegel_db, ab=0.0):
    """Der Aufschlag einer kleinen massiven Muenze: sehr kurze tiefe Mitten und ein Stoss aus Rauschen, kein Nachklang."""
    n = s.n_of(0.08)
    koerper = k.moden(n, [(430.0, 0.011, 0.8), (690.0, 0.013, 1.0), (1040.0, 0.012, 0.8), (1580.0, 0.010, 0.6)], rng, 0.0003)
    stoss = s.mul(s.svf(k.rausch(0.08, rng), 1500.0, 0.7, "bp"), s.env_ad(n, 0.0002, 0.005))
    k.schicht(koerper, stoss, -5.0)
    k.schicht(x, koerper, pegel_db + s.db(spitze), ab)      # Pegel gegen die Spitze des Klingens


def scheibe(n, f, tau, rng):
    """Dicke kleine Scheibe: viele nah beieinander liegende Teiltoene, die hohen klingen rasch ab."""
    return k.moden(n, [(f, tau, 1.0), (f * 1.004, tau, 0.45), (f * 1.335, tau * 0.45, 0.35), (f * 1.73, tau * 0.35, 0.30),
                       (f * 2.0, tau * 0.55, 0.38), (f * 2.33, tau * 0.22, 0.24), (f * 0.667, tau * 0.40, 0.40),
                       (f * 3.01, tau * 0.18, 0.14)], rng, 0.0005)


def pling(halbtoene, saat):
    """Fassung A2: ein Pling (E6) wie A, mit Masse im Anschlag und kuerzerem, dichterem Koerper."""
    def bau():
        rng = random.Random(saat)
        laenge = 0.34
        n = s.n_of(laenge)
        x = scheibe(n, 1318.5 * 2 ** (halbtoene / 12), 0.072, rng)
        masse(x, max(map(abs, x)), rng, -1.0)
        tick = s.mul(s.svf(k.rausch(laenge, rng), 5000.0, 0.9, "bp"), s.env_ad(n, 0.0002, 0.0022))
        k.schicht(x, tick, -11.0)
        return k.fertig(s.lp1(x, 9500.0), laenge, 0.10, ZIEL_L100, SPITZE)
    return bau


def klirren(halbtoene, saat):
    """Fassung B2: Muenze auf Muenze wie B - beide Anschlaege satter, der zweite klingt hell, aber kurz."""
    def bau():
        rng = random.Random(saat)
        laenge = 0.34
        n = s.n_of(laenge)
        x = s.zeros(n)
        for ab, grund, tau, pegel in ((0.000, 1975.5, 0.022, -4.0), (0.042, 2637.0, 0.055, 0.0)):
            stueck = n - s.n_of(ab)
            x2 = scheibe(stueck, grund * 2 ** (halbtoene / 12), tau, rng)
            tick = s.mul(s.hp1(k.rausch(stueck / k.SR, rng), 2000.0), s.env_ad(stueck, 0.0001, 0.0014))
            k.schicht(x2, tick, -10.0)
            k.schicht(x, x2, pegel, ab)
            masse(x, max(map(abs, x2)), rng, pegel - 2.0, ab)
        return k.fertig(s.lp1(x, 8500.0), laenge, 0.10, ZIEL_L100, SPITZE)
    return bau


KLAENGE = {
    "silber-a2-1": pling(0.0, 158721), "silber-a2-2": pling(0.6, 158722), "silber-a2-3": pling(-0.5, 158723),
    "silber-b2-1": klirren(0.0, 158731), "silber-b2-2": klirren(1.0, 158732), "silber-b2-3": klirren(-0.8, 158733),
}

if __name__ == "__main__":
    k.schreibe_alle(HERE, KLAENGE)
