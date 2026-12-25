#!/usr/bin/env python3
"""#1589, Runde 4: Glocke A mit kuerzerem Ausklang, zwei Laengen zur Wahl (K1, K2).

    python design/proben/audio/levelup-1589/runde-4/bauen.py

Urteil Runde 3: "Glocke sollte nicht so lange ausklingen". Dieselbe Glocke wie in Runde 3 (Teiltoene, Zufall, Anschlag,
Lautstaerke): Die ersten 100 ms sind Abtastwert fuer Abtastwert gleich (das Skript prueft es). Danach klingt jeder
Teilton schneller ab, die tiefen am staerksten (tau_neu = D * (tau / D) ** 0,3: die Reihenfolge bleibt, tief klingt
weiter am laengsten), der Hall ebenso. Kein abgeschnittener Schluss: Die Datei laeuft lange genug aus, D wird je
Fassung so gesucht, dass sie bis zur genannten Zeit hoerbar ist (30 dB unter der Spitze).
"""
import importlib.util
import math
import random
import sys
import wave
from array import array
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.dont_write_bytecode = True
_spec = importlib.util.spec_from_file_location("glocke_runde3", HERE.parent / "runde-3" / "bauen.py")
r3 = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(r3)
r2, k, s = r3.r2, r3.k, r3.s

GLEICH = 0.1                      # bis hierhin (Sekunden) unveraendert
HALL_TAU = 0.9 * r3.ABFALL        # Abklingzeit des Halls in Runde 3
FASSUNGEN = {                     # Name: (hoerbar bis s, Dateilaenge s, Ausblenden am Ende s)
    "glocke-a-k1": (1.2, 1.8, 0.4),
    "glocke-a-k2": (0.8, 1.25, 0.3),
}


def kappe(tau, d):
    """Neue Abklingzeit: kurze bleiben, lange werden stark gestaucht."""
    return tau if tau <= d else d * (tau / d) ** 0.3


def moden(n, liste, rng, anstieg, d):
    """Wie klang.moden (gleiche Phasen), ab GLEICH klingt jeder Teilton mit kappe(tau, d) ab."""
    out = s.zeros(n)
    an = max(1, s.n_of(anstieg))
    ab = s.n_of(GLEICH)
    for f, tau, g in liste:
        ph = rng.uniform(0, 6.28)
        w = 2 * math.pi * f / s.SR
        dazu = 1 / kappe(tau, d) - 1 / tau
        for i in range(n):
            e = math.exp(-i / (tau * s.SR)) * min(1.0, i / an)
            if i > ab:
                e *= math.exp(-(i - ab) / s.SR * dazu)
            if e < 1e-5 and i > an:
                break
            out[i] += g * e * math.sin(w * i + ph)
    return out


def roh(n_sek, d=None):
    """(Direktklang, Hallanteil) vor dem Fertigmachen; d=None: die Glocke der Runde 3."""
    rng = random.Random(158911)
    teile = r2.teile(523.25, r2.KIRCHE, dauer=r3.ABFALL)
    n = s.n_of(n_sek)
    voll = k.moden(n, teile, rng, 0.0004)
    zustand = rng.getstate()
    r2.anschlag(voll, n_sek, 2200, 7500, 28, -7.0, rng, -13.0, 3200)
    nass = list(voll)
    r2.hall(nass, 0.22, HALL_TAU, rng)
    nass = [a - b for a, b in zip(nass, voll)]        # Hall aus dem ungedaempften Klang: der Anfang bleibt gleich
    if d is None:
        return voll, nass
    rng = random.Random(158911)
    direkt = moden(n, teile, rng, 0.0004, d)
    assert rng.getstate() == zustand                  # dieselbe Zufallsfolge fuer den Anschlag
    r2.anschlag(direkt, n_sek, 2200, 7500, 28, -7.0, rng, -13.0, 3200)
    ab = s.n_of(GLEICH)
    dazu = 1 / kappe(HALL_TAU, d) - 1 / HALL_TAU
    nass = [v * math.exp(-max(0, i - ab) / s.SR * dazu) for i, v in enumerate(nass)]
    return direkt, nass


def ende(x, laenge, ausklang):
    """Gleichanteil weg, weich (Kosinus) auf null, letzte 12 ms still - wie klang.fertig, ohne Pegeln."""
    x = s.hp1(x, 28.0)
    n = len(x)
    assert n == s.n_of(laenge)
    a, stille = s.n_of(ausklang), s.n_of(0.012)
    for i in range(a):
        x[n - stille - a + i] *= 0.5 * (1 + math.cos(math.pi * i / a))
    for i in range(n - stille, n):
        x[i] = 0.0
    return x


def verstaerkung():
    """Der Faktor, mit dem Runde 3 gepegelt ist: derselbe gilt hier, damit der Anfang gleich laut bleibt."""
    direkt, nass = roh(r3.LAENGE)
    x = ende([a + b for a, b in zip(direkt, nass)], r3.LAENGE, 0.7)
    fertig = k.pegeln(x, r3.ZIEL_L100, -1.5)
    return max(map(abs, fertig)) / max(map(abs, x))


def huellkurve(x, fenster=0.02, schritt=0.005):
    """[(Ende des Fensters in s, RMS dB)] mit Fenstern von `fenster` Sekunden."""
    w, h = s.n_of(fenster), s.n_of(schritt)
    return [((i + w) / s.SR, 10 * math.log10(sum(v * v for v in x[i:i + w]) / w + 1e-12))
            for i in range(0, len(x) - w + 1, h)]


def hoerbar(x, db=30.0):
    """Bis wann (s) ein 20-ms-Fenster noch hoechstens db unter dem lautesten liegt."""
    env = huellkurve(x)
    top = max(v for _, v in env)
    return max(t for t, v in env if v >= top - db)


def glocke(name, g):
    ziel, laenge, ausklang = FASSUNGEN[name]
    unten, oben = 0.02, 1.2
    for _ in range(14):                              # D suchen: groesser = laenger hoerbar
        d = (unten + oben) / 2
        direkt, nass = roh(laenge, d)
        x = ende([a + b for a, b in zip(direkt, nass)], laenge, ausklang)
        if hoerbar(x) > ziel:
            oben = d
        else:
            unten = d
    return [v * g for v in x], d


def lese(pfad):
    with wave.open(str(pfad), "rb") as w:
        return array("h", w.readframes(w.getnframes()))


def main():
    g = verstaerkung()
    gefunden = {}

    def bau(name):
        x, gefunden[name] = glocke(name, g)
        return x

    k.schreibe_alle(HERE, {name: (lambda n=name: bau(n)) for name in FASSUNGEN})
    alt = lese(HERE.parent / "runde-3" / "glocke-a-kurz.wav")
    n = s.n_of(GLEICH)
    for name in FASSUNGEN:
        neu = lese(HERE / f"{name}.wav")
        abweichung = max(abs(a - b) for a, b in zip(alt[:n], neu[:n]))
        assert abweichung == 0, (name, "Anfang weicht ab", abweichung)
        x = [v / 32767 for v in neu]
        env = huellkurve(x)
        top = max(v for _, v in env)
        ab = FASSUNGEN[name][1] - 0.012 - FASSUNGEN[name][2]
        bei = next(v for t, v in env if t >= ab + 0.01) - top
        print(f"{name}: D={gefunden[name]:.3f} hoerbar {hoerbar(x):.2f} s (40 dB: {hoerbar(x, 40):.2f} s), "
              f"beim Ausblenden ab {ab:.2f} s schon {bei:.0f} dB, erste 100 ms gleich Runde 3")
    x = [v / 32767 for v in alt]
    print(f"Runde 3: hoerbar {hoerbar(x):.2f} s (40 dB: {hoerbar(x, 40):.2f} s)")


if __name__ == "__main__":
    main()
