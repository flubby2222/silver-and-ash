#!/usr/bin/env python3
"""Hoerprobe #1523, Runde 2: Gittertuer quietschend und metallisch (Schloss und Schwung, je Fassung A und B).

Urteil des Menschen zur Runde 1: "Gittertuer sollte eher quitschend und metallisch sein - nacharbeiten".
    python design/proben/audio/prop-klang2-1523/runde-2/bauen.py
Nur Python-Standardbibliothek, feste Seeds, zwei Laeufe sind bytegleich (wav.sha256). Bausteine aus ../bauen.py.

Quietschen: Haft-Gleit-Schwingung als Folge kurzer Rutsch-Stoesse im Hoerbereich (einige hundert je Sekunde, gleitend,
leicht unregelmaessig), die die Eigenschwingungen der Eisenstaebe anregt. Die Stossfolge ist die Tonhoehe.
Anschlag: Eisen-Moden wie beim angenommenen Eisen A plus Staebe, die nachscheppern.
"""
import hashlib
import importlib.util
import math
import random
import sys
from pathlib import Path

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent


def _runde1():
    spec = importlib.util.spec_from_file_location("prop_r1", HERE.parent / "bauen.py")
    modul = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(modul)
    return modul


B = _runde1()
s, SR = B.s, B.SR
leer, lege, korn, moden, eisen_schlag, reiben, raum = (B.leer, B.lege, B.korn, B.moden, B.eisen_schlag, B.reiben,
                                                      B.raum)


def verlauf(punkte, t):
    """Stueckweise linear: punkte = [(Zeit, Wert)]."""
    if t <= punkte[0][0]:
        return punkte[0][1]
    for (t0, v0), (t1, v1) in zip(punkte, punkte[1:]):
        if t <= t1:
            return v0 + (v1 - v0) * (t - t0) / (t1 - t0)
    return punkte[-1][1]


def quietschen(rng, dauer, hz, pegel, moden_hz, wackeln=0.03, rauh=0.35, sprung=0.012):
    """hz und pegel sind Verlaeufe [(Zeit, Wert)]; moden_hz = [(Hz, Guete, Pegel)] der angeregten Staebe.

    wackeln: langsames Zittern der Tonhoehe, rauh: Unregelmaessigkeit der Stosshoehe, sprung: Chance je Stoss, dass
    die Folge kurz auf die halbe Tonhoehe faellt (Haft-Gleit bleibt haengen). So entsteht keine saubere Leiter.
    """
    n = s.n_of(dauer)
    zittern = s.smooth_noise(n, 11, rng)
    anregung = [0.0] * n
    t, halb = 0.0, 0
    while True:
        i = int(t * SR)
        if i >= n - 2:
            break
        f = verlauf(hz, t) * (1.0 + wackeln * zittern[i]) * rng.uniform(0.985, 1.015)
        if halb == 0 and rng.random() < sprung:
            halb = rng.randrange(5, 16)
        if halb:
            f *= 0.5
            halb -= 1
        a = verlauf(pegel, t) * (1.0 - rauh * rng.random())
        bruch = t * SR - i
        anregung[i] += a * (1.0 - bruch)          # Stoss zwischen zwei Abtastwerten verteilen
        anregung[i + 1] += a * (bruch - 0.62)     # mit Rueckschlag: kein Gleichanteil
        anregung[i + 2] -= a * 0.38
        t += 1.0 / f
    out = s.scale(s.svf(anregung, 2600, 0.707, "lp"), 0.5)
    for f, q, g in moden_hz:
        s.add_into(out, s.svf(anregung, f, q, "bp"), 0, g)
    # Reibung der rostigen Flaechen, mit demselben Verlauf wie das Quietschen
    reib = s.svf(s.svf(s.white(n, rng), 3400, 0.707, "lp"), 900, 0.707, "hp")
    grob = s.smooth_noise(n, 70, rng)
    s.add_into(out, [v * max(0.0, 0.6 + 0.4 * grob[i]) * verlauf(pegel, i / SR) for i, v in enumerate(reib)], 0,
               0.05 * max(map(abs, out)))
    # rostig: weich uebersteuern, damit das Quietschen neben dem Anschlag traegt (kleinerer Abstand Spitze/Mittel)
    out = [math.tanh(v * 2.6) for v in s.normalize(out, 1.0)]
    out = s.svf(s.svf(out, 2500, 0.707, "lp"), 3600, 0.707, "lp")   # nicht schrill: oben zweimal gedeckelt
    return s.fade_edges(out, 8.0, 25.0)


def stab(rng, f, tau):
    """Ein Gitterstab: zwei dicht benachbarte, unharmonische Moden."""
    return moden(rng, [(f, tau, 1.0), (f * 1.043, tau * 0.8, 0.6), (f * 2.71, tau * 0.4, 0.35),
                       (f * 4.3, tau * 0.2, 0.15)], tau * 6, 0.0004, 0.02)


def scheppern(rng, x, t0, schlaege, gewicht):
    """Staebe klappern nach: schlaege = [(Versatz s, Hz, Abklingzeit s, Pegel)]."""
    for t, f, tau, g in schlaege:
        tt = t0 + t + rng.uniform(0.0, 0.007)
        lege(x, stab(rng, f, tau), tt, g * gewicht)
        lege(x, korn(rng, 2100, 2.5, 0.15), tt, g * gewicht * 0.4)


def eisen_krach(rng, x, t, gewicht):
    """Der Fluegel schlaegt an: Masse wie Eisen A, darueber klingende Staebe."""
    for f0, tau, g in ((196, 0.085, 0.42), (233, 0.09, 0.34), (317, 0.08, 0.34)):
        lege(x, eisen_schlag(rng, f0, tau), t, g * gewicht)
    for f, tau, g in ((523, 0.11, 0.4), (688, 0.1, 0.32), (874, 0.085, 0.24)):
        lege(x, stab(rng, f, tau), t + 0.004, g * gewicht)
    lege(x, korn(rng, 1500, 8, 0.2), t, 0.75 * gewicht)
    lege(x, korn(rng, 300, 28, 1.0, 0.3), t, 0.55 * gewicht)


def schloss_a():
    """Rostiger Riegel: Schluessel klickt, der Riegel kreischt beim Ziehen und schlaegt metallisch an."""
    rng = random.Random(152321)
    x = leer(0.74)
    lege(x, stab(rng, 1240, 0.018), 0.0, 0.3)
    lege(x, korn(rng, 1900, 3, 0.15), 0.0, 0.4)
    lege(x, reiben(rng, 0.14, 600, 2400, 160, 0.8), 0.006, 0.36)
    q = quietschen(rng, 0.31, [(0, 470), (0.12, 690), (0.2, 640), (0.31, 930)],
                   [(0, 0.2), (0.05, 0.9), (0.14, 0.45), (0.2, 1.0), (0.31, 0.6)],
                   [(880, 7, 0.9), (1470, 9, 0.8), (2350, 8, 0.45)])
    lege(x, q, 0.085, 0.95)
    for f0, tau, g in ((233, 0.05, 0.4), (317, 0.045, 0.35)):
        lege(x, eisen_schlag(rng, f0, tau), 0.395, g)
    lege(x, stab(rng, 640, 0.07), 0.395, 0.5)
    lege(x, korn(rng, 1400, 7, 0.2), 0.395, 0.7)
    scheppern(rng, x, 0.395, ((0.052, 760, 0.035, 0.3), (0.11, 590, 0.03, 0.18), (0.17, 830, 0.025, 0.1)), 1.0)
    return s.svf(raum(x, 0.2, 0.08, 2800), 4200, 0.707, "lp")


def schloss_b():
    """Schloss springt: hartes Knacken, das Schloss schlaegt an die Staebe, der Buegel quietscht beim Aushaengen."""
    rng = random.Random(152322)
    x = leer(0.74)
    lege(x, stab(rng, 1020, 0.03), 0.0, 0.7)
    lege(x, korn(rng, 2200, 4, 0.1), 0.0, 0.85)
    for f0, tau, g in ((317, 0.05, 0.4), (415, 0.04, 0.3)):
        lege(x, eisen_schlag(rng, f0, tau), 0.085, g)
    lege(x, korn(rng, 700, 16, 0.4, 0.3), 0.085, 0.6)
    scheppern(rng, x, 0.085, ((0.0, 560, 0.06, 0.7), (0.038, 745, 0.04, 0.42), (0.079, 615, 0.032, 0.28),
                              (0.128, 800, 0.025, 0.16)), 1.0)
    q = quietschen(rng, 0.26, [(0, 1080), (0.08, 1330), (0.26, 860)], [(0, 0.4), (0.06, 1.0), (0.2, 0.7), (0.26, 0.2)],
                   [(1180, 9, 0.9), (1960, 9, 0.6), (3100, 8, 0.25)], 0.045, 0.3)
    lege(x, q, 0.24, 0.6)
    lege(x, reiben(rng, 0.11, 500, 2200, 150, 0.8), 0.006, 0.36)
    lege(x, stab(rng, 470, 0.05), 0.5, 0.4)
    lege(x, korn(rng, 900, 8, 0.3), 0.5, 0.35)
    return s.svf(raum(x, 0.2, 0.08, 3000), 4400, 0.707, "lp")


def schwung_a():
    """Alte Angel, ein langer Zug: das Quietschen steigt, faellt und stirbt ab, dann Anschlag mit Scheppern."""
    rng = random.Random(152323)
    x = leer(1.6)
    q = quietschen(rng, 0.97, [(0, 390), (0.17, 590), (0.34, 520), (0.55, 820), (0.72, 700), (0.97, 350)],
                   [(0, 0.3), (0.07, 0.85), (0.3, 0.5), (0.38, 0.95), (0.6, 1.0), (0.78, 0.55), (0.97, 0.3)],
                   [(760, 8, 1.0), (1330, 10, 0.75), (2240, 9, 0.45), (3150, 8, 0.2)])
    lege(x, q, 0.0, 1.0)
    lege(x, reiben(rng, 0.97, 110, 650, 55), 0.0, 0.13)
    eisen_krach(rng, x, 0.94, 1.0)
    scheppern(rng, x, 0.94, ((0.075, 610, 0.05, 0.34), (0.15, 505, 0.045, 0.22), (0.235, 730, 0.035, 0.14),
                             (0.33, 560, 0.03, 0.08)), 1.0)
    return s.svf(raum(x, 0.24, 0.1, 2800), 4200, 0.707, "lp")


def schwung_b():
    """Die Angel haengt: drei ruckende, hellere Quietscher, dann hartes Zuschlagen und laengeres Scheppern."""
    rng = random.Random(152324)
    x = leer(1.6)
    staebe = [(1100, 9, 0.9), (1750, 10, 0.7), (2700, 9, 0.35)]
    for t, dauer, hz, gain in ((0.0, 0.25, [(0, 640), (0.18, 990), (0.25, 900)], 0.85),
                               (0.27, 0.24, [(0, 830), (0.17, 1220), (0.24, 1120)], 0.95),
                               (0.53, 0.42, [(0, 1180), (0.1, 1300), (0.42, 560)], 1.0)):
        q = quietschen(rng, dauer, hz, [(0, 0.35), (0.04, 1.0), (dauer * 0.75, 0.8), (dauer, 0.25)], staebe,
                       0.045, 0.3, 0.02)
        lege(x, q, t, gain)
    for t in (0.24, 0.51):    # zwischen den Rucken haengt der Fluegel: kurzer Stoss im Eisen
        lege(x, eisen_schlag(rng, 233, 0.035), t, 0.2)
        lege(x, korn(rng, 600, 18, 1.0, 0.3), t, 0.22)
    lege(x, reiben(rng, 0.94, 140, 800, 70), 0.0, 0.14)
    eisen_krach(rng, x, 0.94, 1.0)
    scheppern(rng, x, 0.94, ((0.055, 790, 0.055, 0.55), (0.11, 545, 0.05, 0.42), (0.17, 905, 0.04, 0.3),
                             (0.238, 660, 0.04, 0.22), (0.315, 760, 0.03, 0.14), (0.41, 590, 0.03, 0.08)), 1.0)
    return s.svf(raum(x, 0.24, 0.1, 3000), 4400, 0.707, "lp")


# Name -> (Baufunktion, lautestes 100-ms-Fenster dBFS, Ausblenden ms, hoechste Laenge s)
KLAENGE = {
    "gitter-schloss-a": (schloss_a, -19.5, 110, 0.8),
    "gitter-schloss-b": (schloss_b, -19.5, 110, 0.8),
    "gitter-schwung-a": (schwung_a, -18.5, 130, 1.65),
    "gitter-schwung-b": (schwung_b, -18.5, 130, 1.65),
}


def main():
    summen = []
    for name, (bau, ziel_db, fade, lang) in KLAENGE.items():
        x = B.abschluss(bau(), ziel_db, fade, lang)
        pfad = HERE / f"{name}.wav"
        B.schreibe(pfad, x)
        summen.append(f"{hashlib.sha256(pfad.read_bytes()).hexdigest()}  {name}.wav")
        print(f"{name}: {len(x) / SR:.2f} s, Spitze {s.db(max(map(abs, x))):.1f} dBFS, "
              f"Fenster {s.db(B.lautestes(x)):.1f} dBFS")
    (HERE / "wav.sha256").write_text("\n".join(summen) + "\n", encoding="ascii", newline="\n")


if __name__ == "__main__":
    main()
