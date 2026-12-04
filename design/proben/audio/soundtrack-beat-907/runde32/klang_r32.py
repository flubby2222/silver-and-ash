"""Zwei Zerr-Synth-Klaenge fuer die Gitarren-Rolle (Runde 32, Issue #907). Alles per Synthese-Skript, kein Versuch, eine Gitarre nachzuahmen.

a  "Saege"   rauer, verzerrter Synth: drei leicht verstimmte Saegezaehne plus Rechteck im Grundton, hart in tanh getrieben, Mittenband um 2,5 kHz (dreifach)
             angehoben, eine Oktave ueber dem Grundton der Basis, kurz gestossen (Einsatz 3 ms, Abfall Tau 0,09 s). Mittig-aggressiv, viel Energie 1 bis 8 kHz, wenig Tiefe unter 250 Hz.
b  "Hohlraum" hohl-metallischer FM-Klang: Traeger im Grundton, Modulator im unharmonischen Verhaeltnis 2,76 (Glocken-Metall), Modulationsgrad faellt
             von 4,5 auf 1,2; danach ein resonanter Tiefpass (Q 3,5), dessen Grenzfrequenz von 220 Hz auf 1,4 kHz aufgeht und wieder zufaellt (hoerbare
             Filterbewegung "wau"). Langsamer Einsatz 35 ms, gehalten (Tau 0,5 s), Sub-Oktave stark, Tiefpass 1,8 kHz, kaum Energie ueber 3 kHz.
Beide spielen dieselben Tonnamen (a eine Oktave hoeher; Grundton der Basis, MIDI 45 bis 52) an denselben Stellen wie bisher die Gitarre: "kurz" = gedaempfter Achtel-Anschlag,
"lang" = offener Akkordanschlag auf der Eins.
Vorlagen: keine gesucht; Bandverteilung und Huellkurve sind aus den Angaben des Auftrags hergeleitet.
"""
import math
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent))
sys.path.insert(0, str(HERE.parents[4] / "tools" / "audio"))

import bauen_musik as M  # noqa: E402
import musik_klang as K  # noqa: E402
from synth import SR, n_of, svf  # noqa: E402

TW = 2.0 * math.pi


def _norm(x, peak=0.9):
    p = max(abs(v) for v in x)
    return [v * peak / p for v in x] if p > 0 else x


def _huelle(i, n, a, r):
    g = 1.0
    if i < a:
        g *= 0.5 - 0.5 * math.cos(math.pi * i / a)
    if i >= n - r:
        g *= 0.5 - 0.5 * math.cos(math.pi * (n - 1 - i) / r)
    return g


def zerr_a(m, dauer):
    f = K.hz(m + 12)                                  # eine Oktave ueber dem Grundton der Basis: Obertonreihe liegt im Mittenband
    n = n_of(dauer)
    ph = [0.0, 0.0, 0.0, 0.0]
    cents = (-11.0, 0.0, 11.0)
    x = [0.0] * n
    for i in range(n):
        s = 0.0
        for j, c in enumerate(cents):
            ph[j] = (ph[j] + f * 2 ** (c / 1200.0) / SR) % 1.0
            s += 2.0 * ph[j] - 1.0
        ph[3] = (ph[3] + f / SR) % 1.0
        s = s / 3.0 + 0.45 * (1.0 if ph[3] < 0.5 else -1.0)
        x[i] = math.tanh(6.0 * (s + 0.12)) - math.tanh(0.72)          # unsymmetrisch getrieben: gerade und ungerade Obertoene
    mid = svf(x, 2500.0, 1.0, "bp")
    x = [a + 3.0 * b for a, b in zip(x, mid)]
    x = svf(svf(x, 9000.0, 0.707, "lp"), 250.0, 0.707, "hp")
    a_, r_ = n_of(0.003), n_of(0.03)
    tau = 0.09
    y = [math.tanh(1.3 * v) * math.exp(-(i / SR) / tau) * _huelle(i, n, a_, r_) for i, v in enumerate(x)]
    return M._tail_fade(_norm(y), 6.0)


def zerr_b(m, dauer):
    f = K.hz(m)
    n = n_of(dauer)
    pc = pm = 0.0
    ps = 0.0
    x = [0.0] * n
    for i in range(n):
        t = i / SR
        idx = 1.2 + 3.3 * math.exp(-t / 0.35)
        pm += TW * f * 2.76 / SR
        pc += TW * f / SR
        ps += TW * f * 0.5 / SR
        x[i] = math.sin(pc + idx * math.sin(pm)) + 0.9 * math.sin(ps)
    # Filterbewegung: Grenzfrequenz geht in 0,5 s von 220 auf 1420 Hz auf und faellt danach langsam zurueck
    fc = []
    for i in range(n):
        t = i / SR
        w = 1.0 - math.exp(-t / 0.18)
        fc.append(220.0 + 1200.0 * w * math.exp(-max(0.0, t - 0.4) / 0.9))
    y = svf(x, fc, 3.5, "lp")
    a_, r_ = n_of(0.035), n_of(0.12)
    y = [math.tanh(1.4 * v) * (0.4 + 0.6 * math.exp(-(i / SR) / 0.5)) * _huelle(i, n, a_, r_) for i, v in enumerate(y)]
    y = svf(svf(y, 1800.0, 0.707, "lp"), 60.0, 0.707, "hp")
    return M._tail_fade(_norm(y), 6.0)


# Gitarren-Rolle: gp = gedaempft (Achtel), go = offen (Akkordanschlag auf der Eins); gleiche Schluessel wie in bauen_r31.py
LAENGEN = {"a": dict(gp=0.20, go=0.65), "b": dict(gp=0.45, go=1.5)}


def rolle(var, art, m):
    d = LAENGEN[var][art]
    return zerr_a(m, d) if var == "a" else zerr_b(m, d)
