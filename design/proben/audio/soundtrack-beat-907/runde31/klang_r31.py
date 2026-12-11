"""Die sechs Klaenge von Runde 31 (Issue #907): Kick, Snare, Hi-Hat, Bass, Lead, E-Gitarre. Alles per Synthese-Skript, nichts aufgenommen.

Vorlagen (nur gemessen, nicht kopiert; Zahlen in messwerte.md, Abschnitt Runde 31): Cymatics 808 Mob Kick 5, Snare 4, Closed Hihat 3 und
Cymatics Apex One Shots Vol 3 BASS Doom, LEAD Hornet. Nachgebaut sind Hüllkurve, Grundton und Bandverteilung, nicht die Aufnahme.

kick    Sinus faellt von 165 auf 50 Hz (Tau 22 ms), Abfall -20 dB nach etwa 150 ms, kleiner Klick bei 3 kHz, damit er auch auf kleinen Lautsprechern zu hoeren ist.
snare   Koerper 185 Hz (kurz) plus Rauschband 0,9 bis 5,5 kHz mit Abfall -20 dB nach etwa 80 ms, zweiter Rauschstoss 14 ms spaeter (Klatschen).
hihat   geschlossen: sechs unharmonische Rechtecke (808-Verhaeltnisse) plus Rauschen, Hochpass 4,8 kHz, Tiefpass 9,5 kHz, Abfall -20 dB nach etwa 25 ms.
bass    gehaltener Ton: Rechteck (nur ungerade Obertoene) plus Sinus im Grundton und eine leise Oktave, Tiefpass mit Resonanz, dessen Grenzfrequenz
        im Rhythmus eines Taktes (2 s) zwischen 450 und 1500 Hz atmet. Kein Anschlag-Stoss, 20 ms Einsatz, Abfall nur auf etwa 70 Prozent.
lead    Synth: zwei leicht verstimmte Saegezaehne plus Rechteck eine Oktave tiefer, Tiefpass der beim Einsatz auf 3,2 kHz aufgeht und auf 1,6 kHz zurueckfaellt,
        sanftes Vibrato (5,4 Hz, ab 0,3 s, aufsummierte Phase). Kein nachgebautes Instrument.
gitarre unveraendert aus klang_r28.py (Urteil Runde 28: "Passt so"): gedaempfter Kraftakkord, offener Akkord, Einzelton, mit denselben Parametern wie in bauen_r28.py.
"""
import math
import random
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent))
sys.path.insert(0, str(HERE.parents[4] / "tools" / "audio"))

import bauen_musik as M  # noqa: E402
import klang_r28 as G  # noqa: E402
import musik_klang as K  # noqa: E402
from synth import SR, n_of, svf, white  # noqa: E402

TW = 2.0 * math.pi


def _norm(x, peak=0.9):
    p = max(abs(v) for v in x)
    return [v * peak / p for v in x] if p > 0 else x


def kick():
    n = n_of(0.36)
    out = [0.0] * n
    ph = 0.0
    for i in range(n):
        t = i / SR
        f = 50.0 + 115.0 * math.exp(-t / 0.022)
        ph += TW * f / SR
        out[i] = math.tanh(1.7 * math.sin(ph) * min(1.0, t / 0.002) * math.exp(-t / 0.068))
    rng = random.Random(311)
    cn = n_of(0.02)
    ck = svf(white(cn, rng), 3000.0, 1.0, "bp")
    for i in range(cn):
        out[i] += 0.30 * ck[i] * math.exp(-i / (0.004 * SR))
    out = svf(out, 30.0, 0.707, "hp")
    return M._tail_fade(_norm(out), 10.0)


def snare():
    n = n_of(0.34)
    rng = random.Random(411)
    rau = svf(svf(white(n, rng), 900.0, 0.707, "hp"), 5500.0, 0.707, "lp")
    d = n_of(0.014)
    out = [0.0] * n
    ph = 0.0
    for i in range(n):
        t = i / SR
        ph += TW * 185.0 * (1.0 + 0.35 * math.exp(-t / 0.012)) / SR
        s = 0.28 * math.sin(ph) * math.exp(-t / 0.035)
        s += 1.0 * rau[i] * math.exp(-t / 0.042)
        if i >= d:
            s += 0.6 * rau[i - d] * math.exp(-(i - d) / (0.030 * SR))
        out[i] = math.tanh(1.5 * min(1.0, t / 0.0008) * s)
    return M._tail_fade(_norm(out), 10.0)


def hihat():
    n = n_of(0.16)
    rng = random.Random(511)
    nz = white(n, rng)
    sq = [0.0] * n
    for f in (205.3, 304.4, 369.6, 522.7, 540.0, 800.0):
        w = TW * f * 3.0 / SR                       # 808-Verhaeltnisse, dreifach nach oben geschoben (0,6 bis 2,4 kHz, Obertoene bis 8 kHz)
        for i in range(n):
            sq[i] += 1.0 if math.sin(w * i) > 0 else -1.0
    x = [0.5 * a / 6.0 + 0.9 * b for a, b in zip(sq, nz)]
    x = svf(svf(x, 4800.0, 0.8, "hp"), 4800.0, 0.8, "hp")
    x = svf(svf(x, 9500.0, 0.707, "lp"), 9500.0, 0.707, "lp")
    out = [v * min(1.0, (i / SR) / 0.0005) * math.exp(-(i / SR) / 0.0115) for i, v in enumerate(x)]
    return M._tail_fade(_norm(out), 6.0)


def bass(m, dur):
    f = K.hz(m)
    n = n_of(dur)
    x = [0.0] * n
    for k in range(1, 60, 2):                         # Rechteck: nur ungerade Teiltoene, 1/k
        if f * k > 4500.0:
            break
        w = TW * f * k / SR
        a = 1.0 / k
        for i in range(n):
            x[i] += a * math.sin(w * i)
    w1, w2 = TW * f / SR, TW * 2.0 * f / SR
    x = [1.0 * v + 0.38 * math.sin(w1 * i) + 0.22 * math.sin(w2 * i) for i, v in enumerate(x)]
    fc = [975.0 - 525.0 * math.cos(TW * i / (2.0 * SR)) for i in range(n)]
    y = svf(x, fc, 1.9, "lp")
    a, r = n_of(0.020), n_of(0.09)
    env = [0.7 + 0.3 * math.exp(-(i / SR) / 1.6) for i in range(n)]
    for i in range(n):
        g = env[i]
        if i < a:
            g *= 0.5 - 0.5 * math.cos(math.pi * i / a)
        if i >= n - r:
            g *= 0.5 - 0.5 * math.cos(math.pi * (n - 1 - i) / r)
        y[i] = math.tanh(1.2 * y[i] * g)
    y = svf(y, 28.0, 0.707, "hp")
    return M._tail_fade(_norm(y), 8.0)


def lead(m, dur):
    f = K.hz(m)
    n = n_of(dur)
    ph1 = ph2 = ph3 = 0.0
    th = 0.0
    x = [0.0] * n
    for i in range(n):
        t = i / SR
        vib = 1.0 + 0.004 * min(1.0, max(0.0, (t - 0.3) / 0.4)) * math.sin(TW * 5.4 * t)
        d = f * vib / SR
        ph1 = (ph1 + d * 2 ** (-7 / 1200.0)) % 1.0
        ph2 = (ph2 + d * 2 ** (7 / 1200.0)) % 1.0
        ph3 = (ph3 + 0.5 * d) % 1.0
        sq = 1.0 if ph3 < 0.5 else -1.0
        x[i] = 0.5 * (2.0 * ph1 - 1.0) + 0.5 * (2.0 * ph2 - 1.0) + 0.16 * sq
    fc = [1600.0 + 1600.0 * math.exp(-(i / SR) / 0.16) for i in range(n)]
    y = svf(x, fc, 1.5, "lp")
    a, r = n_of(0.012), n_of(0.12)
    for i in range(n):
        g = 0.82 + 0.18 * math.exp(-(i / SR) / 1.2)
        if i < a:
            g *= 0.5 - 0.5 * math.cos(math.pi * i / a)
        if i >= n - r:
            g *= 0.5 - 0.5 * math.cos(math.pi * (n - 1 - i) / r)
        y[i] = math.tanh(1.1 * y[i] * g)
    y = svf(y, 150.0, 0.707, "hp")
    return M._tail_fade(_norm(y), 8.0)


# Gitarre: genau die Aufrufe aus bauen_r28.py (gp = gedaempft, go = offen, gl = Einzelton)
def gitarre_gedaempft(m):
    return G.kraftakkord(m, 0.07, 0.24, dunkel=True, seed=m)


def gitarre_offen(m):
    return G.kraftakkord(m, 0.55, 1.4, seed=m)


def gitarre_ton(m):
    return G.gitarre([m], 0.9, 2.0, vib=0.006, seed=m)
