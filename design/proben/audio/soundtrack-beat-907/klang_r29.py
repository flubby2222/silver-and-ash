"""Bass-Klaenge fuer das Kampf-Stueck (Runde 29, Issue #907): gehaltene Toene statt kurzer Schlaege.

Der Bass von r28 (klang_r28.bass_ton) war ein kurzer, gesaettigter Anschlag (Anstieg 3 ms, Abfall 100 ms bei 0,35 s Laenge) und spielte genau mit jedem Kick-Schlag.
Hier zwei Fassungen, die sich nur im Bass unterscheiden:
  a  Synth-Bass mit gehaltenen Toenen: zwei leicht verstimmte Saegen, Tiefpass fest bei 900 Hz, weicher Einsatz (30 ms), gleichmaessiger Ton bis zum Ende, kurzes Ausklingen.
  b  808-Bass: tiefer Sinus mit leichter Saettigung, kurzer dezenter Tonhoehen-Sprung (x1,25 in 18 ms), lang ausklingend (Abfall 1,1 s), mit Tonhoehen gespielt.
Alles per Skript, keine Aufnahmen, keine Proben.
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


def _huell_halten(n, att, rel):
    """Weicher Einsatz (Kosinus), gleichmaessig gehalten, Ausklingen ueber die letzten rel Sekunden."""
    a, r = n_of(att), n_of(rel)
    out = [1.0] * n
    for i in range(min(a, n)):
        out[i] = 0.5 - 0.5 * math.cos(math.pi * i / a)
    for i in range(min(r, n)):
        out[n - 1 - i] *= 0.5 - 0.5 * math.cos(math.pi * i / r)
    return out


def bass_halten(m, dur, nmax_hz=1500.0):
    """Fassung a: gehaltener Synth-Bass. Saege + Saege (+-4 cent), Obertoene bis nmax_hz, Tiefpass 900 Hz, Sinus darunter, leichte tanh-Saettigung."""
    f = K.hz(m)
    n = n_of(dur)
    out = [0.0] * n
    for c in (-4.0, 4.0):
        fc = f * 2.0 ** (c / 1200.0)
        for k in range(1, 60):
            if fc * k > nmax_hz:
                break
            w = TW * fc * k / SR
            a = 1.0 / k
            for i in range(n):
                out[i] += a * math.sin(w * i)
    sub = [math.sin(TW * f * i / SR) for i in range(n)]
    x = [0.5 * o + 0.9 * s for o, s in zip(out, sub)]
    x = svf(x, 900.0, 0.8, "lp")
    h = _huell_halten(n, 0.03, 0.10)
    y = [math.tanh(1.6 * v / 1.2) * e for v, e in zip(x, h)]
    return M._tail_fade(_norm(y), 6.0)


def bass_808(m, dur, tau=1.1, sweep=1.25, sweep_t=0.018, drive=2.2):
    """Fassung b: 808-artig. Sinus im Grundton mit dezentem Tonhoehen-Sprung (x sweep, Abfall sweep_t), Saettigung (leicht unsymmetrisch: auch gerade Teiltoene), langer Abfall, kurzes Ausklingen am Ende."""
    f = K.hz(m)
    n = n_of(dur)
    ph = 0.0
    x = [0.0] * n
    a = n_of(0.004)
    for i in range(n):
        t = i / SR
        fi = f * (1.0 + (sweep - 1.0) * math.exp(-t / sweep_t))
        ph += fi / SR
        e = math.exp(-t / tau) * (0.5 - 0.5 * math.cos(math.pi * i / a) if i < a else 1.0)
        x[i] = math.tanh(drive * math.sin(TW * ph) * e + 0.15) - math.tanh(0.15)
    r = n_of(0.08)
    for i in range(min(r, n)):
        x[n - 1 - i] *= 0.5 - 0.5 * math.cos(math.pi * i / r)
    x = svf(x, 28.0, 0.707, "hp")
    return M._tail_fade(_norm(x), 6.0)
