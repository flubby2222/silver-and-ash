#!/usr/bin/env python3
"""Hoerprobe #1589, Runde 2: drei Glocken nach dem Aufbau echter Glocken.

    python design/proben/audio/levelup-1589/runde-2/bauen.py

Urteil Runde 1: "klingt nicht wie ne glocke". Gemessen (tools/audio/klanganalyse.py): 6 bis 9 Teiltoene, Fassung B
fast ganz harmonisch (0,5/1/2/3), Anschlag ueber 4 kHz bei -24 dB, Abfall nach 0,6 s schon abgeschnitten.
Hier: 14 bis 16 Teiltoene in den Verhaeltnissen einer gegossenen Glocke, jeder als Paar (Schwebung), ein harter
Anschlag aus vielen kurzen hohen Teiltoenen, hohe klingen schnell ab, tiefe lang, Steinhall.
"""
import math
import random
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parents[4] / "tools" / "audio" / "hoerfilm"))
import klang as k  # noqa: E402
import synth as s  # noqa: E402

# Verhaeltnis zum Grundton (Prime), Pegel dB, tau s, Schwebung Hz
KIRCHE = [  # Unterton, Prime, Mollterz, Quinte, Oberoktave (Nominal), Dezime, Undezime, Duodezime, Doppeloktave ...
    (0.500, -7, 2.60, 0.7), (1.000, -5, 2.00, 1.1), (1.189, -4, 1.70, 1.5), (1.498, -11, 1.10, 1.9),
    (2.000, 0, 1.55, 2.3), (2.514, -9, 0.85, 2.8), (2.662, -13, 0.75, 3.1), (3.011, -5, 0.80, 3.4),
    (4.166, -8, 0.50, 4.1), (5.433, -11, 0.32, 5.0), (6.796, -14, 0.22, 5.6), (8.215, -17, 0.16, 6.3),
    (9.700, -19, 0.12, 7.0), (11.20, -22, 0.09, 8.0)]

HANDGLOCKE = [  # duennwandiger Messingkelch: weit gespreizt, unharmonisch, kurz
    (1.000, -1, 0.75, 1.7), (1.506, -12, 0.45, 2.1), (2.000, -10, 0.50, 2.4), (2.740, 0, 0.55, 3.0),
    (3.760, -10, 0.32, 3.7), (4.070, -13, 0.28, 4.0), (5.160, -4, 0.30, 4.6), (6.270, -14, 0.18, 5.2),
    (6.880, -12, 0.16, 5.8), (8.350, -8, 0.14, 6.4), (10.40, -15, 0.09, 7.5), (12.20, -18, 0.07, 8.3)]


def teile(f, tabelle, dauer=1.0, paar=0.75):
    """[(Hz, tau, Pegel)] - jeder Teilton als Paar im Abstand der Schwebung."""
    out = []
    for v, db, tau, schwebung in tabelle:
        g = s.lin(db)
        out += [(f * v - schwebung / 2, tau * dauer, g), (f * v + schwebung / 2, tau * dauer * 0.92, g * paar)]
    return [t for t in out if t[0] < 17000]


def anschlag(x, laenge, f_von, f_bis, anzahl, pegel_db, rng, klick_db, klick_hz):
    """Kloeppel auf Bronze: viele kurze hohe Teiltoene (das Klirren) und ein Klick aus Rauschen."""
    n = s.n_of(0.4)
    schwarm = [(rng.uniform(f_von, f_bis), rng.uniform(0.012, 0.055), rng.uniform(0.35, 1.0)) for _ in range(anzahl)]
    k.schicht(x, k.moden(n, schwarm, rng, 0.0002), pegel_db)
    klick = s.svf(k.rausch(0.4, rng), klick_hz, 0.8, "bp")
    k.schicht(x, s.mul(klick, s.env_ad(len(klick), 0.0002, 0.0045)), klick_db)


def hall(x, anteil, tau, rng, vorlauf=0.018):
    """Steinhall: vier Kammfilter mit Daempfung, zwei Allpaesse; anteil = Pegel des Halls zum Direktklang."""
    n = len(x)
    nass = [0.0] * n
    v = s.n_of(vorlauf)
    for ms in (29.7, 37.1, 41.3, 43.7):
        d = s.n_of(ms / 1000 * rng.uniform(0.97, 1.03))
        g = math.exp(-(d / s.SR) / tau)
        puf, tief, j = [0.0] * d, 0.0, 0
        for i in range(n):
            aus = puf[j]
            tief += 0.55 * (aus - tief)
            puf[j] = (x[i - v] if i >= v else 0.0) + g * tief
            nass[i] += 0.25 * aus
            j = (j + 1) % d
    for ms, g in ((5.0, 0.6), (1.7, 0.6)):
        d = s.n_of(ms / 1000)
        puf, j = [0.0] * d, 0
        for i in range(n):
            alt = puf[j]
            ein = nass[i] + g * alt
            puf[j] = ein
            nass[i] = alt - g * ein
            j = (j + 1) % d
    m_x = max(map(abs, x))
    m_n = max(map(abs, nass)) or 1.0
    for i in range(n):
        x[i] += nass[i] * anteil * m_x / m_n
    return x


def kirchturm():
    """A: Kirchturmglocke, Schlagton C5, gross und lang, mit Hall."""
    rng = random.Random(158911)
    laenge = 4.6
    x = k.moden(s.n_of(laenge), teile(523.25, KIRCHE), rng, 0.0004)
    anschlag(x, laenge, 2200, 7500, 28, -7.0, rng, -13.0, 3200)
    hall(x, 0.22, 0.9, rng)
    return k.fertig(x, laenge, 1.6, -14.5, -1.5)


def handglocke():
    """B: Handglocke aus Messing, hell und nah, kurzer Nachklang."""
    rng = random.Random(158912)
    laenge = 2.2
    x = k.moden(s.n_of(laenge), teile(988.0, HANDGLOCKE), rng, 0.0003)
    anschlag(x, laenge, 4000, 11000, 18, -9.0, rng, -12.0, 5500)
    hall(x, 0.08, 0.35, rng, 0.009)
    return k.fertig(x, laenge, 0.8, -14.5, -1.5)


def totengloeckchen():
    """C: Totengloeckchen - kleine gegossene Glocke (Schlagton E6), duenn, mit deutlicher Schwebung im Gewoelbe."""
    rng = random.Random(158913)
    laenge = 2.8
    tabelle = [(v, db + (3 if v == 1.189 else 0) - (4 if v == 0.5 else 0), tau * 0.55, sw * 1.9)
               for v, db, tau, sw in KIRCHE]
    x = k.moden(s.n_of(laenge), teile(1318.5, tabelle, paar=0.9), rng, 0.0003)
    anschlag(x, laenge, 5000, 12000, 20, -10.0, rng, -14.0, 6500)
    hall(x, 0.28, 0.6, rng, 0.025)
    return k.fertig(x, laenge, 1.1, -14.5, -1.5)


if __name__ == "__main__":
    k.schreibe_alle(HERE, {"glocke-a-kirchturm": kirchturm, "glocke-b-hand": handglocke,
                           "glocke-c-totengloeckchen": totengloeckchen})
