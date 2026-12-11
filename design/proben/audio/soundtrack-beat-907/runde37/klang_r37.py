"""Runde 37 (Issue #907): sechs neue Klaenge fuer das Boss-Kampf-Stueck. Alles per Synthese, nichts aufgenommen, keine fremde Datei beteiligt.

Vorlagen wurden nur gemessen (Pipe in den Speicher, keine Ausgabe; Zahlen in messwerte.md, Abschnitt Runde 37):
  tom     Cymatics - Terror Tom 002.wav        112/74 Hz, -20 dB nach 106 ms, -40 dB nach 242 ms
  schlag  Cymatics - Reaper Impact.wav         97 % bei 300-1000 Hz, Schwerpunkt 728 Hz, -20 dB nach 722 ms, 3,8 s lang
  riser   Cymatics - Dubstep Riser 2 - 150 BPM F.wav   Anstieg ueber die ganze Laenge, 50 % 300-1000 Hz, 28 % 1-3 kHz, 19 % 3-8 kHz
  kette   Cymatics - Cocoon Shaker.wav         74 % bei 3-8 kHz, Anstieg 126 ms, -20 dB nach 108 ms
  amboss  Cymatics - Cowbell Chrome.wav        Grundton 492 Hz, -20 dB nach 182 ms, -40 dB nach 784 ms
  arp     keine Vorlage

tom     Sinus faellt vom 2,2fachen auf den Grundton (Tau 20 ms), zweistufiger Abfall (45 / 110 ms), kurzer Obertonklick 2,4fach; Tonhoehe = Akkordgrundton.
schlag  dunkler Gong-Schlag: vier gestimmte Teiltoene (D5 E5 G5 B5, leicht verstimmt) plus Sub 46 Hz und ein Rauschband 300-1000 Hz; Abfall wie Vorlage.
riser   Rauschband, dessen Mittenfrequenz exponentiell von 250 auf 5000 Hz steigt, dazu ein steigender Saegezahn; Pegel waechst quadratisch.
kette   Rauschstoss 3-9 kHz mit weichem Einsatz (15 ms): kein Treffer wie die Hi-Hat, ein Rascheln.
amboss  vier unharmonische Teiltoene (1 / 1,5 / 2,76 / 5,4) mit hartem Einsatz, Abfall wie Vorlage; Tonhoehe = Akkordgrundton zwei Oktaven hoeher.
arp     gezupfter Synth: Saegezahn + Puls, Tiefpass faellt in 90 ms von 4 kHz auf 700 Hz, Abfall 110 ms.
"""
import math
import random
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent))
sys.path.insert(0, str(HERE.parent / "runde31"))
sys.path.insert(0, str(HERE.parents[4] / "tools" / "audio"))

import bauen_musik as M  # noqa: E402
import musik_klang as K  # noqa: E402
from synth import SR, n_of, svf, white  # noqa: E402

TW = 2.0 * math.pi


def _norm(x, peak=0.9):
    p = max(abs(v) for v in x)
    return [v * peak / p for v in x] if p > 0 else x


def tom(m):
    f = K.hz(m)
    n = n_of(0.45)
    out = [0.0] * n
    ph = ph2 = 0.0
    for i in range(n):
        t = i / SR
        fr = f * (1.0 + 1.2 * math.exp(-t / 0.020))
        ph += TW * fr / SR
        ph2 += TW * fr * 2.4 / SR
        env = 0.7 * math.exp(-t / 0.045) + 0.3 * math.exp(-t / 0.11)
        s = math.sin(ph) * env + 0.18 * math.sin(ph2) * math.exp(-t / 0.02)
        out[i] = math.tanh(1.5 * s * min(1.0, t / 0.002))
    rng = random.Random(37)
    cn = n_of(0.012)
    ck = svf(white(cn, rng), 1500.0, 1.2, "bp")
    for i in range(cn):
        out[i] += 0.22 * ck[i] * math.exp(-i / (0.003 * SR))
    out = svf(out, 35.0, 0.707, "hp")
    return M._tail_fade(_norm(out), 10.0)


def schlag():
    n = n_of(3.4)
    rng = random.Random(371)
    nz = svf(svf(white(n, rng), 300.0, 0.707, "hp"), 1000.0, 0.707, "lp")
    teile = ((587.3, 1.0, 1.0), (659.3 * 1.003, 0.8, 1.15), (784.0, 0.6, 0.9), (987.8 * 0.997, 0.4, 0.8))
    out = [0.0] * n
    for f, a, tm in teile:
        w = TW * f / SR
        for i in range(n):
            out[i] += a * math.sin(w * i) * math.exp(-(i / SR) / (0.40 * tm))
    ph = 0.0
    for i in range(n):
        t = i / SR
        ph += TW * (46.0 + 40.0 * math.exp(-t / 0.12)) / SR
        out[i] += 1.6 * math.sin(ph) * math.exp(-t / 0.55) + 1.3 * nz[i] * math.exp(-t / 0.22)
        out[i] = math.tanh(0.9 * out[i] * min(1.0, t / 0.002))
    return M._tail_fade(_norm(out), 120.0)


def riser(dur):
    n = n_of(dur)
    rng = random.Random(372)
    fc = [250.0 * (5000.0 / 250.0) ** (i / n) for i in range(n)]
    nz = svf(white(n, rng), fc, 1.8, "bp")
    ph = 0.0
    out = [0.0] * n
    for i in range(n):
        ph = (ph + (110.0 * (6.0 ** (i / n))) / SR) % 1.0
        saw = 2.0 * ph - 1.0
        g = (i / n) ** 2
        out[i] = (nz[i] * 1.4 + 0.12 * saw) * g
    out = svf(out, 120.0, 0.707, "hp")
    r = n_of(0.02)
    for i in range(r):
        out[n - 1 - i] *= i / r
    return _norm(out)


def kette():
    n = n_of(0.2)
    rng = random.Random(373)
    x = svf(svf(white(n, rng), 3000.0, 0.8, "hp"), 9000.0, 0.8, "lp")
    out = [v * min(1.0, (i / SR) / 0.015) * math.exp(-(i / SR) / 0.042) for i, v in enumerate(x)]
    return M._tail_fade(_norm(out), 8.0)


def amboss(m):
    f = K.hz(m)
    n = n_of(0.9)
    out = [0.0] * n
    for r, a, tm in ((1.0, 1.0, 0.085), (1.5, 0.45, 0.07), (2.76, 0.55, 0.05), (5.4, 0.3, 0.03)):
        w = TW * f * r / SR
        for i in range(n):
            out[i] += a * math.sin(w * i) * (0.65 * math.exp(-(i / SR) / tm) + 0.35 * math.exp(-(i / SR) / (tm * 4.0)))
    rng = random.Random(374)
    cn = n_of(0.004)
    ck = svf(white(cn, rng), 4000.0, 0.8, "bp")
    for i in range(cn):
        out[i] += 0.5 * ck[i] * (1.0 - i / cn)
    out = [math.tanh(1.3 * v * min(1.0, (i / SR) / 0.0006)) for i, v in enumerate(out)]
    return M._tail_fade(_norm(out), 20.0)


def arp(m):
    f = K.hz(m)
    n = n_of(0.34)
    x = [0.0] * n
    p1 = p2 = p3 = 0.0
    for i in range(n):
        p1 = (p1 + f * 2 ** (-6 / 1200.0) / SR) % 1.0
        p2 = (p2 + f * 2 ** (6 / 1200.0) / SR) % 1.0
        p3 = (p3 + f / SR) % 1.0
        x[i] = 0.5 * (2 * p1 - 1) + 0.5 * (2 * p2 - 1) + 0.3 * (1.0 if p3 < 0.3 else -1.0)
    fc = [700.0 + 3300.0 * math.exp(-(i / SR) / 0.030) for i in range(n)]
    y = svf(x, fc, 1.3, "lp")
    y = [v * min(1.0, (i / SR) / 0.002) * math.exp(-(i / SR) / 0.11) for i, v in enumerate(y)]
    y = svf(y, 150.0, 0.707, "hp")
    return M._tail_fade(_norm(y), 10.0)
