#!/usr/bin/env python3
"""Hoerprobe #1565: Schuss fuer Gewehr und Donnerbuechse, je zwei Fassungen.

    python design/proben/audio/schuss-1565/bauen.py

Nur Standardbibliothek, fester Seed je Fassung (zwei Laeufe ergeben dieselben Dateien, siehe wav.sha256).
Mono, 16 Bit, 44 100 Hz. Jeder Klang ist eine Geste (Anschlag, Koerper, Ausklang) und endet auf Stille.
Spitze hoechstens -1,5 dBFS (wie die Pistole im Spiel); alle vier haben dieselbe Lautheit im lautesten
100-ms-Fenster (ZIEL_L100), damit nur der Klang entscheidet und nicht der Pegel.
"""
import hashlib
import math
import random
import sys
import wave
from array import array
from pathlib import Path

HERE = Path(__file__).resolve().parent
REPO = HERE.parents[3]
sys.path.insert(0, str(REPO / "tools" / "audio"))
import synth as s  # noqa: E402

SR = s.SR
ZIEL_L100 = -10.0   # dBFS RMS im lautesten 100-ms-Fenster; die Pistole liegt bei -12,6 (schwere Waffen lauter)
SPITZE = -1.5


def rausch(sek, rng):
    return s.white(s.n_of(sek), rng)


def schicht(ziel, x, pegel_db, ab=0.0):
    """x auf Spitze 1 bringen und mit pegel_db ab Sekunde `ab` in ziel mischen."""
    s.add_into(ziel, s.normalize(x, 1.0), s.n_of(ab), s.lin(pegel_db))


def stoss(n, f0, f1, fall, tau, anstieg=0.001):
    """Sinus mit exponentiell fallender Tonhoehe (f0 -> f1, Zeitkonstante fall s) und Abfall tau s."""
    freq = [f1 + (f0 - f1) * math.exp(-i / (fall * SR)) for i in range(n)]
    return s.mul(s.osc_sine(freq), s.env_ad(n, anstieg, tau))


def moden(n, liste, rng, anstieg=0.0005):
    """Unharmonische Teiltoene [(Hz, tau s, Pegel)]: Metall."""
    out = s.zeros(n)
    huelle_an = max(1, s.n_of(anstieg))
    for f, tau, g in liste:
        ph = rng.uniform(0, 6.28)
        w = 2 * math.pi * f / SR
        for i in range(n):
            e = math.exp(-i / (tau * SR)) * min(1.0, i / huelle_an)
            out[i] += g * e * math.sin(w * i + ph)
    return out


def saettigung(x, antrieb):
    x = s.normalize(x, 1.0)
    return [math.tanh(antrieb * v) for v in x]


def fertig(x, laenge, ausklang=0.18):
    """Gleichanteil weg, auf Laenge bringen, weich (Kosinus) auf null, Lautheit und Spitze setzen."""
    x = s.hp1(s.pad(x, s.n_of(laenge)), 28.0)
    n = len(x)
    a = s.n_of(ausklang)
    stille = s.n_of(0.012)
    for k in range(a):
        i = n - stille - a + k
        x[i] *= 0.5 * (1 + math.cos(math.pi * k / a))
    for i in range(n - stille, n):
        x[i] = 0.0
    return pegeln(x)


def l100(x):
    w = s.n_of(0.1)
    q = [v * v for v in x]
    lauf = sum(q[:w])
    top = lauf
    for i in range(w, len(q)):
        lauf += q[i] - q[i - w]
        top = max(top, lauf)
    return 10 * math.log10(top / w + 1e-12)


def pegeln(x):
    """Auf ZIEL_L100 bringen; reicht die Spitze nicht, weich saettigen (tanh), bis beides passt."""
    antrieb = 0.0
    for _ in range(60):
        y = s.normalize(x, s.lin(SPITZE))
        if antrieb:
            y = s.normalize([math.tanh(antrieb * v) for v in s.normalize(x, 1.0)], s.lin(SPITZE))
        ist = l100(y)
        if ist >= ZIEL_L100 - 0.15:
            return s.scale(y, s.lin(min(0.0, ZIEL_L100 - ist)))
        antrieb = antrieb * 1.12 if antrieb else 1.1
    raise SystemExit("Lautheit nicht erreichbar")


# --- Gewehr -------------------------------------------------------------------------------------------------------

def gewehr_a():
    """Peitschknall, dann das Echo der Steinhalle: die Waffe mit der grossen Reichweite."""
    rng = random.Random(156501)
    laenge = 0.90
    trocken = s.zeros(s.n_of(0.30))
    n = len(trocken)
    knall = s.mul(s.hp1(rausch(0.30, rng), 1400.0), s.env_ad(n, 0.0002, 0.007))
    schicht(trocken, knall, 0.0)
    schnitt = s.mul(s.svf(rausch(0.30, rng), 2300.0, 1.1, "bp"), s.env_ad(n, 0.0005, 0.022))
    schicht(trocken, schnitt, -4.0)
    schicht(trocken, stoss(n, 210.0, 58.0, 0.018, 0.075), -3.0)
    koerper = s.mul(s.lp1(s.lp1(rausch(0.30, rng), 900.0), 900.0), s.env_ad(n, 0.001, 0.045))
    schicht(trocken, koerper, -5.0)
    trocken = saettigung(trocken, 1.8)

    x = s.zeros(s.n_of(laenge))
    s.add_into(x, trocken, 0, 1.0)
    # Rueckwuerfe von den Waenden: immer spaeter, leiser, dumpfer und etwas verschmiert
    for ab, pegel, tp in ((0.095, -9.0, 2600.0), (0.190, -13.0, 1700.0), (0.315, -17.5, 1100.0), (0.455, -22.0, 800.0)):
        echo = s.lp1(s.lp1(trocken, tp), tp)
        for versatz, g in ((0.0, 1.0), (0.011, 0.7), (0.027, 0.5)):
            s.add_into(x, echo, s.n_of(ab + versatz), g * s.lin(pegel))
    n = len(x)
    hall = s.mul(s.lp1(s.lp1(rausch(laenge, rng), 1300.0), 1300.0), s.env_ad(n, 0.04, 0.20, delay=0.03))
    schicht(x, hall, -22.0)
    return fertig(x, laenge, 0.25)


def gewehr_b():
    """Schweres Eisenrohr: harter Schlag, das Rohr klingt nach, das Geschoss zieht fauchend davon."""
    rng = random.Random(156502)
    laenge = 0.68
    x = s.zeros(s.n_of(laenge))
    n = len(x)
    an = s.mul(s.hp1(rausch(laenge, rng), 900.0), s.env_ad(n, 0.0002, 0.005))
    schicht(x, an, -1.0)
    schicht(x, stoss(n, 260.0, 66.0, 0.022, 0.055), -5.0)
    pulver = s.mul(s.lp1(rausch(laenge, rng), 2400.0), s.env_ad(n, 0.001, 0.038))
    schicht(x, pulver, -3.0)
    rohr = moden(n, [(236, 0.100, 1.0), (617, 0.085, 0.75), (1130, 0.065, 0.55), (1873, 0.045, 0.40), (2710, 0.030, 0.25)], rng, 0.002)
    schicht(x, rohr, -3.0)
    flug = s.svf(rausch(laenge, rng), s.curve(n, [(0.0, 3400.0), (0.05, 2900.0), (0.45, 750.0), (laenge, 600.0)]), 2.2, "bp")
    flug = s.mul(flug, s.env_points(n, [(0.0, 0.0), (0.028, 1.0), (0.12, 0.62), (0.30, 0.24), (0.55, 0.05), (laenge, 0.0)]))
    schicht(x, flug, -10.0)
    x = saettigung(x, 1.6)
    s.add_into(x, s.reflections(x, [(13, 0.22), (29, 0.14), (47, 0.09)], 0.0, 3000.0), 0, 1.0)
    return fertig(x, laenge, 0.18)


# --- Donnerbuechse ------------------------------------------------------------------------------------------------

def donner_a():
    """Donnerschlag: breit und tief, danach prasselt das Schrot in den Stein."""
    rng = random.Random(156511)
    laenge = 0.80
    x = s.zeros(s.n_of(laenge))
    n = len(x)
    an = s.mul(s.lp1(rausch(laenge, rng), 3500.0), s.env_ad(n, 0.0003, 0.016))
    schicht(x, an, -2.0)
    wumms = s.mul(s.svf(rausch(laenge, rng), 330.0, 0.9, "lp"), s.env_ad(n, 0.003, 0.135))
    schicht(x, wumms, 0.0)
    schicht(x, stoss(n, 130.0, 41.0, 0.045, 0.15, 0.002), -1.0)
    bauch = s.mul(s.svf(rausch(laenge, rng), 820.0, 0.7, "bp"), s.env_ad(n, 0.001, 0.055))
    schicht(x, bauch, -4.0)
    x = saettigung(x, 2.6)
    # Schrot: viele kleine Koerner, dicht am Anfang, werden leiser und duenner - sie sind der Ausklang
    for _ in range(46):
        ab = 0.055 + rng.random() ** 1.7 * 0.33
        dauer = rng.uniform(0.004, 0.012)
        korn = s.svf(rausch(dauer, rng), rng.uniform(1100.0, 3600.0), rng.uniform(1.5, 3.5), "bp")
        korn = s.mul(korn, s.env_ad(len(korn), 0.0003, dauer / 3.5))
        schicht(x, korn, -13.0 - 26.0 * (ab - 0.055) - rng.uniform(0.0, 7.0), ab)
    nach = s.mul(s.lp1(s.lp1(rausch(laenge, rng), 520.0), 520.0), s.env_ad(n, 0.03, 0.19, delay=0.02))
    schicht(x, nach, -13.0)
    return fertig(x, laenge, 0.22)


def donner_b():
    """Feuerstoss aus der Trichtermuendung: fauchend, mittig, trocken, mit einem Schlag auf Eisen."""
    rng = random.Random(156512)
    laenge = 0.60
    x = s.zeros(s.n_of(laenge))
    n = len(x)
    an = s.mul(rausch(laenge, rng), s.env_ad(n, 0.0002, 0.004))
    schicht(x, an, -4.0)
    feuer = s.svf(rausch(laenge, rng), s.curve(n, [(0.0, 7000.0), (0.03, 4200.0), (0.12, 1300.0), (0.30, 520.0), (laenge, 300.0)]), 0.8, "lp")
    feuer = s.mul(feuer, s.env_points(n, [(0.0, 0.0), (0.002, 1.0), (0.05, 0.72), (0.14, 0.34), (0.28, 0.10), (0.48, 0.012), (laenge, 0.0)]))
    schicht(x, feuer, 0.0)
    bauch = s.mul(s.svf(rausch(laenge, rng), 255.0, 1.3, "bp"), s.env_ad(n, 0.002, 0.085))
    schicht(x, bauch, -3.0)
    schicht(x, stoss(n, 170.0, 72.0, 0.03, 0.08), -5.0)
    trichter = moden(n, [(188, 0.11, 1.0), (471, 0.085, 0.8), (862, 0.060, 0.55), (1419, 0.040, 0.3)], rng, 0.001)
    schicht(x, trichter, -8.0)
    x = saettigung(x, 3.2)
    s.add_into(x, s.reflections(x, [(9, 0.20), (19, 0.12)], 0.0, 2400.0), 0, 1.0)
    return fertig(x, laenge, 0.14)


KLAENGE = {"gewehr-a": gewehr_a, "gewehr-b": gewehr_b, "donner-a": donner_a, "donner-b": donner_b}


def schreibe(pfad, x):
    with wave.open(str(pfad), "wb") as w:
        w.setparams((1, 2, SR, 0, "NONE", "NONE"))
        w.writeframes(array("h", (round(max(-1.0, min(1.0, v)) * 32767) for v in x)).tobytes())


def main():
    summen = []
    for name, bau in KLAENGE.items():
        pfad = HERE / f"{name}.wav"
        schreibe(pfad, bau())
        summen.append(f"{hashlib.sha256(pfad.read_bytes()).hexdigest()}  {pfad.name}")
        print(summen[-1])
    (HERE / "wav.sha256").write_text("\n".join(summen) + "\n", encoding="ascii", newline="\n")


if __name__ == "__main__":
    main()
