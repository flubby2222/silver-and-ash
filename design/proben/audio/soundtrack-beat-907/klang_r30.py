"""Bass-Klaenge Runde 30 (Issue #907): zwei Charaktere, die sich deutlich unterscheiden.

a  Rauer, heller Synth-Bass, durchgehend klingend: drei Saegezaehne (-11, 0, +11 cent) plus eine Saege eine Oktave hoeher (leise) und ein Sinus im Grundton,
   durch einen Tiefpass mit Resonanz, dessen Grenzfrequenz langsam kreist (550 bis 3200 Hz, Periode 2 s), danach harte tanh-Saettigung (Raueheit).
   Weicher Einsatz (25 ms), kein Abfall, kein Tonhoehen-Sprung.
b  808 mit hoerbarer Saettigung: Sinus mit Gleiten (Glide) von der vorigen Tonhoehe in 70 ms, kurzer Anschlag-Sprung, Abfall exp(-t/0,55 s), starke
   asymmetrische tanh-Saettigung (Obertoene 2., 3., 5. ...), nur leichter Tiefpass bei 3 kHz.
Alles per Skript, keine Aufnahmen. Beide Funktionen sind Modulfunktionen, damit sie in einem Pool laufen koennen.
"""
import math
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
sys.path.insert(0, str(HERE.parents[3] / "tools" / "audio"))

import bauen_musik as M  # noqa: E402
import musik_klang as K  # noqa: E402
from synth import SR, n_of, svf  # noqa: E402

TW = 2.0 * math.pi


def _norm(x, peak=0.9):
    p = max(abs(v) for v in x)
    return [v * peak / p for v in x] if p > 0 else x


def _saw(f, n, ph0=0.0):
    out = [0.0] * n
    ph = ph0
    d = f / SR
    for i in range(n):
        out[i] = 2.0 * ph - 1.0
        ph += d
        if ph >= 1.0:
            ph -= 1.0
    return out


def bass_rau(m, dur, fc_lo=1300.0, fc_hi=6500.0, per=2.0, q=2.8, drive=8.0):
    """Fassung a: gehaltener, rauer, heller Synth-Bass."""
    f = K.hz(m)
    n = n_of(dur)
    s1 = _saw(f * 2 ** (-11 / 1200.0), n, 0.00)
    s2 = _saw(f, n, 0.31)
    s3 = _saw(f * 2 ** (11 / 1200.0), n, 0.63)
    s4 = _saw(2.0 * f * 2 ** (5 / 1200.0), n, 0.12)
    x = [0.36 * (a + b + c) + 0.55 * d + 0.35 * math.sin(TW * f * i / SR) for i, (a, b, c, d) in enumerate(zip(s1, s2, s3, s4))]
    mid = 0.5 * (fc_lo + fc_hi)
    amp = 0.5 * (fc_hi - fc_lo)
    fc = [mid - amp * math.cos(TW * i / (per * SR)) for i in range(n)]       # Start dunkel, oeffnet langsam, schliesst wieder
    y = svf(x, fc, q, "lp")
    a, r = n_of(0.025), n_of(0.10)
    for i in range(min(a, n)):
        y[i] *= 0.5 - 0.5 * math.cos(math.pi * i / a)
    for i in range(min(r, n)):
        y[n - 1 - i] *= 0.5 - 0.5 * math.cos(math.pi * i / r)
    y = [math.tanh(drive * v / 1.4) for v in y]
    y = svf(y, 30.0, 0.707, "hp")
    return M._tail_fade(_norm(y), 6.0)


def bass_808g(m, dur, von=None, tau=0.8, drive=3.6, glide=0.07, sweep=1.3, sweep_t=0.012):
    """Fassung b: 808 mit Gleiten von der Tonhoehe `von` (MIDI) in den Ton m, kurzem Anschlag-Sprung, Abfall tau und starker Saettigung."""
    f = K.hz(m)
    f0 = K.hz(von if von is not None else m)
    n = n_of(dur)
    ph = 0.0
    x = [0.0] * n
    a = n_of(0.003)
    for i in range(n):
        t = i / SR
        g = math.exp(-t / (glide / 3.0))                                      # Glide: Rest nach 70 ms unter 10 %
        fi = (f + (f0 - f) * g) * (1.0 + (sweep - 1.0) * math.exp(-t / sweep_t))
        ph += fi / SR
        e = math.exp(-t / tau) * (0.5 - 0.5 * math.cos(math.pi * i / a) if i < a else 1.0)
        x[i] = math.tanh(drive * math.sin(TW * ph) * e + 0.25) - math.tanh(0.25)
    r = n_of(0.06)
    for i in range(min(r, n)):
        x[n - 1 - i] *= 0.5 - 0.5 * math.cos(math.pi * i / r)
    x = svf(svf(x, 480.0, 0.707, "lp"), 480.0, 0.707, "lp")
    x = svf(x, 28.0, 0.707, "hp")
    return M._tail_fade(_norm(x), 6.0)


def bauen(spec):
    """Pool-Aufgabe: spec = (name, art, m, dur, von)."""
    name, art, m, dur, von = spec
    return name, (bass_rau(m, dur) if art == "a" else bass_808g(m, dur, von))
