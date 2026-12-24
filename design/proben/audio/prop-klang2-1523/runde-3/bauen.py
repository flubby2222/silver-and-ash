#!/usr/bin/env python3
"""Hoerprobe #1523, Runde 3: Gittertuer nach "neu A", Quietschen dumpfer, gleichmaessiger und (A2) laenger.

Urteil des Menschen: "Wir nehmen A, Das quitschen soll aber etwas abgedumpft werden und gleichmaessiger, vllt auch
laenger, sein."
    python design/proben/audio/prop-klang2-1523/runde-3/bauen.py
Riegel und Anschlag entstehen mit denselben Seeds und Bausteinen wie neu A (../runde-2/bauen.py) und werden auf
denselben Pegel gesetzt; neu ist nur das Quietschen. A1 und A2 unterscheiden sich nur in der Laenge des Schwungs,
das Aufschliessen ist fuer beide dieselbe Datei. Nur Standardbibliothek, feste Seeds (wav.sha256).
"""
import hashlib
import importlib.util
import math
import random
import sys
from pathlib import Path

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
R2 = HERE.parent / "runde-2"
spec = importlib.util.spec_from_file_location("prop_r2", R2 / "bauen.py")
Z = importlib.util.module_from_spec(spec)
spec.loader.exec_module(Z)
B, s, SR = Z.B, Z.s, Z.SR
leer, lege, korn, reiben, raum = B.leer, B.lege, B.korn, B.reiben, B.raum


def weich(punkte, t):
    """Wie verlauf(), aber mit runden Uebergaengen (Kosinus)."""
    if t <= punkte[0][0]:
        return punkte[0][1]
    for (t0, v0), (t1, v1) in zip(punkte, punkte[1:]):
        if t <= t1:
            return v0 + (v1 - v0) * (0.5 - 0.5 * math.cos(math.pi * (t - t0) / (t1 - t0)))
    return punkte[-1][1]


def quietschen_ruhig(rng, dauer, hz, rein=0.1, raus=0.14):
    """Haft-Gleit-Stoesse wie in Runde 2, aber ruhig: kaum Zittern, gleiche Stosshoehe, keine Spruenge, dumpf,
    und auf gleiche Lautstaerke nachgeregelt."""
    n = s.n_of(dauer)
    zittern = s.smooth_noise(n, 4, rng)
    anregung = [0.0] * n
    t = 0.0
    while True:
        i = int(t * SR)
        if i >= n - 2:
            break
        f = weich(hz, t) * (1.0 + 0.007 * zittern[i]) * rng.uniform(0.993, 1.007)
        a = 1.0 - 0.18 * rng.random()
        bruch = t * SR - i
        anregung[i] += a * (1.0 - bruch)
        anregung[i + 1] += a * (bruch - 0.62)
        anregung[i + 2] -= a * 0.38
        t += 1.0 / f
    out = s.scale(s.svf(anregung, 1700, 0.707, "lp"), 0.5)
    for f, q, g in ((680, 2.5, 1.0), (1350, 3.5, 0.6), (2250, 4.0, 0.15)):    # breite Staebe: ruhiger Pegel
        s.add_into(out, s.svf(anregung, f, q, "bp"), 0, g)
    out = [math.tanh(v * 1.8) for v in s.normalize(out, 1.0)]
    out = s.svf(s.svf(out, 2000, 0.707, "lp"), 3000, 0.707, "lp")
    reib = s.svf(s.svf(s.white(n, rng), 2600, 0.707, "lp"), 800, 0.707, "hp")
    s.add_into(out, reib, 0, 0.06 * max(map(abs, out)) / max(map(abs, reib)))
    # Pegel glaetten: 30-ms-Mittel auf einen Wert ziehen, dann ein einziger ruhiger Bogen
    fenster = s.n_of(0.03)
    summe = [0.0]
    for v in out:
        summe.append(summe[-1] + v * v)
    glatt = []
    for i, v in enumerate(out):
        a, b = max(0, i - fenster // 2), min(n, i + fenster // 2)
        glatt.append(v / max(0.02, math.sqrt(max(0.0, summe[b] - summe[a]) / (b - a))) ** 0.9)

    def bogen(x):
        if x < rein:
            return math.sin(0.5 * math.pi * x / rein) ** 2
        if x > dauer - raus:
            return math.sin(0.5 * math.pi * max(0.0, dauer - x) / raus) ** 2
        return 1.0

    return [v * bogen(i / SR) for i, v in enumerate(glatt)]


# ---------- Schloss: neu A, nur der Riegel quietscht anders ----------
def schloss():
    original = Z.quietschen

    def ersatz(rng, dauer, *a, **k):
        original(rng, dauer, *a, **k)     # Zufallsfolge wie in neu A verbrauchen: alles danach bleibt gleich
        return quietschen_ruhig(random.Random(152331), dauer, [(0, 520), (dauer, 700)], 0.05, 0.06)

    Z.quietschen = ersatz
    try:
        return Z.schloss_a()
    finally:
        Z.quietschen = original


# ---------- Schwung: Quietschen und Anschlag getrennt, damit beide Pegel stimmen ----------
def schwung(dauer):
    """(quietschen, rest): rest = Reiben, Anschlag und Scheppern wie neu A, um die Mehrlaenge nach hinten geschoben."""
    rng = random.Random(152323)
    # die Zufallsfolge von neu A bis zum Anschlag verbrauchen, damit Anschlag und Scheppern Stueck fuer Stueck gleich sind
    Z.quietschen(rng, 0.97, [(0, 390), (0.17, 590), (0.34, 520), (0.55, 820), (0.72, 700), (0.97, 350)],
                 [(0, 0.3), (0.07, 0.85), (0.3, 0.5), (0.38, 0.95), (0.6, 1.0), (0.78, 0.55), (0.97, 0.3)],
                 [(760, 8, 1.0), (1330, 10, 0.75), (2240, 9, 0.45), (3150, 8, 0.2)])
    reiben(rng, 0.97, 110, 650, 55)
    anschlag = dauer - 0.03
    lang = anschlag + 0.66
    rest = leer(lang)
    lege(rest, reiben(random.Random(152332), dauer, 110, 650, 30), 0.0, 0.1)
    Z.eisen_krach(rng, rest, anschlag, 1.0)
    Z.scheppern(rng, rest, anschlag, ((0.075, 610, 0.05, 0.34), (0.15, 505, 0.045, 0.22), (0.235, 730, 0.035, 0.14),
                                      (0.33, 560, 0.03, 0.08)), 1.0)
    q = leer(lang)
    bogen = [(0, 470), (dauer * 0.3, 570), (dauer * 0.72, 585), (dauer, 500)]    # ein ruhiger Bogen, keine Wellen
    lege(q, quietschen_ruhig(random.Random(152333), dauer, bogen), 0.0, 1.0)

    def fertig(x):
        return s.svf(s.svf(raum(x, 0.24, 0.1, 2800), 4200, 0.707, "lp"), 45, 0.707, "hp")

    return fertig(q), fertig(rest), anschlag


def mische_auf_pegel(q, rest, anschlag, ziel_quietschen, ziel_anschlag):
    """Beide Teile so skalieren, dass ihre lautesten 100-ms-Fenster auf den Werten von neu A liegen."""
    i = s.n_of(anschlag)
    r = s.scale(rest, s.lin(ziel_anschlag) / B.lautestes(rest[i:]))
    g = s.lin(ziel_quietschen) / B.lautestes(q[:i])
    x = [g * a + b for a, b in zip(q, r)]
    grenze = max(map(abs, x)) * s.lin(-42)
    letzte = max(j for j, v in enumerate(x) if abs(v) > grenze)
    return s.fade_edges(s.pad(x, letzte + s.n_of(0.09)), 1.0, 130)


def pegel_neu_a():
    """Lautestes Fenster des Quietschens und des Anschlags in ../runde-2/gitter-schwung-a.wav (dBFS)."""
    import wave
    from array import array
    with wave.open(str(R2 / "gitter-schwung-a.wav"), "rb") as w:
        x = [v / 32768 for v in array("h", w.readframes(w.getnframes()))]
    i = s.n_of(0.94)
    return s.db(B.lautestes(x[:i])), s.db(B.lautestes(x[i:]))


# Name -> Laenge des Quietschens (s)
SCHWUNG = {"gitter-schwung-a1": 0.97, "gitter-schwung-a2": 1.9}


def main():
    alt_q, alt_a = pegel_neu_a()
    dateien = {"gitter-schloss": B.abschluss(schloss(), -19.5, 110, 0.8)}
    for name, dauer in SCHWUNG.items():
        dateien[name] = mische_auf_pegel(*schwung(dauer), alt_q, alt_a)
    summen = []
    for name, x in dateien.items():
        pfad = HERE / f"{name}.wav"
        B.schreibe(pfad, x)
        summen.append(f"{hashlib.sha256(pfad.read_bytes()).hexdigest()}  {name}.wav")
        spitze = s.db(max(map(abs, x)))
        assert spitze <= -1.0, (name, spitze)
        print(f"{name}: {len(x) / SR:.2f} s, Spitze {spitze:.1f} dBFS, Fenster {s.db(B.lautestes(x)):.1f} dBFS")
    (HERE / "wav.sha256").write_text("\n".join(summen) + "\n", encoding="ascii", newline="\n")


if __name__ == "__main__":
    main()
