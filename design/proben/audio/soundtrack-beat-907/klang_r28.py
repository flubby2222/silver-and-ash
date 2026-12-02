"""Klaenge fuer das Kampf-Stueck (Runde 28, Issue #907): verzerrte E-Gitarre, verzerrter Bass, harte Bassdrum und Snare.

Alles per Skript: additive Saite (Teiltoene mit nach oben schneller werdendem Abfall, Anschlagsposition als Kammfilter), zwei Stufen tanh-Verzerrung
mit Hochpass dazwischen und eine Gehaeuse-Kette (Hochpass, zweimal Tiefpass, Praesenzband). Keine Aufnahmen, keine Proben.
"""
import math
import random
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
sys.path.insert(0, str(HERE.parents[3] / "tools" / "audio"))

import bauen_musik as M  # noqa: E402
import musik_klang as K  # noqa: E402
from synth import SR, n_of, svf, white  # noqa: E402

TW = 2.0 * math.pi


def _norm(x, peak=0.9):
    p = max(abs(v) for v in x)
    return [v * peak / p for v in x] if p > 0 else x


def saite(f, tau, dur, pick=0.16, vib=0.0, nmax=30, fmax=7000.0):
    """Gezupfte Saite: Teiltoene k mit Abfall tau/(1+0,22(k-1)), Anschlagsposition pick (Teilton-Gewicht sin(pi k pick)/k)."""
    n = n_of(dur)
    if vib > 0.0:
        th, ph = 0.0, []
        for i in range(n):
            t = i / SR
            fi = f * (1.0 + vib * min(1.0, max(0.0, (t - 0.25) / 0.4)) * math.sin(TW * 5.2 * t))
            th += TW * fi / SR
            ph.append(th)
    else:
        ph = [TW * f * i / SR for i in range(n)]
    out = [0.0] * n
    for k in range(1, nmax + 1):
        if f * k > fmax:
            break
        a = math.sin(math.pi * k * pick) / k
        d = math.exp(-1.0 / (SR * tau / (1.0 + 0.22 * (k - 1))))
        e = 1.0
        for i in range(n):
            out[i] += a * e * math.sin(k * ph[i])
            e *= d
    att = n_of(0.002)
    for i in range(min(att, n)):
        out[i] *= i / att
    return out


def verzerren(x, g1=9.0, g2=3.5, hp=110.0, lp=4000.0, pres=0.35, vor_lp=None, seed=1):
    """Zwei Verzerrerstufen (tanh, die zweite leicht unsymmetrisch), davor Mitteneinbruch-Anhebung, danach Gehaeuse-Kette."""
    x = _norm(x, 1.0)
    if vor_lp:
        x = svf(x, vor_lp, 0.7, "lp")
        x = _norm(x, 1.0)
    mid = svf(x, 800.0, 0.9, "bp")
    x = [a + 0.8 * b for a, b in zip(x, mid)]
    y = [math.tanh(g1 * v) for v in x]
    y = svf(y, hp, 0.7, "hp")
    off = 0.12
    y = [math.tanh(g2 * v + off) - math.tanh(off) for v in y]
    y = svf(svf(y, lp, 0.707, "lp"), lp, 0.707, "lp")
    p = svf(y, 2200.0, 1.2, "bp")
    y = [a + pres * b for a, b in zip(y, p)]
    y = svf(y, 75.0, 0.707, "hp")
    return y


def gitarre(midis, tau, dur, dunkel=False, vib=0.0, g1=9.0, g2=3.5, seed=1):
    """Eine oder mehrere Saiten (Kraftakkord: Grundton, Quinte, Oktave) durch Verzerrer und Gehaeuse; Anschlagsgeraeusch am Anfang."""
    n = n_of(dur)
    mix = [0.0] * n
    for j, m in enumerate(midis):
        s = saite(K.hz(m), tau, dur, pick=0.14 + 0.03 * j, vib=vib)
        for i in range(n):
            mix[i] += s[i]
    rng = random.Random(seed)
    nz = svf(white(n_of(0.012), rng), 2500.0, 1.0, "bp")
    pk = max(abs(v) for v in mix)
    for i, v in enumerate(nz):
        mix[i] += 0.5 * pk * v * math.exp(-i / (0.004 * SR))
    y = verzerren(mix, g1, g2, lp=3400.0 if dunkel else 4000.0, vor_lp=2200.0 if dunkel else None)
    return M._tail_fade(_norm(y), 12.0)


def kraftakkord(m, tau, dur, **kw):
    return gitarre([m, m + 7, m + 12], tau, dur, **kw)


def bass_ton(m, tau, dur, drive=5.0):
    """Verzerrter Bass: Saege (Teiltoene bis 2,4 kHz) plus Sinus im Grundton, tanh, Tiefpass; der unverzerrte Sinus bleibt darunter."""
    f = K.hz(m)
    n = n_of(dur)
    out = [0.0] * n
    for k in range(1, 40):
        if f * k > 2400.0:
            break
        w = TW * f * k / SR
        a = 1.0 / k
        for i in range(n):
            out[i] += a * math.sin(w * i)
    sub = [math.sin(TW * f * i / SR) for i in range(n)]
    env = [min(1.0, (i / SR) / 0.003) * math.exp(-(i / SR) / tau) for i in range(n)]
    y = [math.tanh(drive * (o * 0.6 + 0.8 * s) * e) for o, s, e in zip(out, sub, env)]
    y = svf(y, 1100.0, 0.707, "lp")
    y = [a + 0.5 * s * e for a, s, e in zip(y, sub, env)]
    return M._tail_fade(_norm(y), 10.0)


def kick_hart(seed=31):
    """Harte Bassdrum: kurzer Koerper (160 -> 52 Hz, Abfall 80 ms), tanh, Beater-Klick bei 3,5 kHz, tiefer Anteil gekappt."""
    n = n_of(0.30)
    out = [0.0] * n
    ph = 0.0
    for i in range(n):
        t = i / SR
        f = 52.0 + (170.0 - 52.0) * math.exp(-t / 0.018)
        ph += f / SR
        out[i] = math.tanh(2.6 * math.sin(TW * ph) * min(1.0, t / 0.0015) * math.exp(-t / 0.075))
    rng = random.Random(seed)
    cn = n_of(0.02)
    ck = svf(white(cn, rng), 3500.0, 1.0, "bp")
    for i in range(cn):
        out[i] += 0.55 * ck[i] * math.exp(-i / (0.0035 * SR))
    out = svf(out, 32.0, 0.707, "hp")
    return M._tail_fade(_norm(out), 8.0)


def snare_hart(seed=41):
    """Harte Snare: Koerper (200 Hz, faellt), Rauschband 1,4 bis 8 kHz mit Abfall 0,11 s, Anschlagsklick, tanh."""
    n = n_of(0.40)
    rng = random.Random(seed)
    hi = svf(svf(white(n, rng), 1400.0, 0.707, "hp"), 8000.0, 0.707, "lp")
    ck = svf(white(n_of(0.01), rng), 3200.0, 1.2, "bp")
    out = [0.0] * n
    ph = 0.0
    for i in range(n):
        t = i / SR
        ph += 200.0 * (1.0 + 0.5 * math.exp(-t / 0.010)) / SR
        s = 0.9 * math.sin(TW * ph) * math.exp(-t / 0.05) + 0.9 * hi[i] * math.exp(-t / 0.11)
        if i < len(ck):
            s += 0.8 * ck[i] * math.exp(-i / (0.0025 * SR))
        out[i] = math.tanh(1.8 * min(1.0, t / 0.001) * s)
    return M._tail_fade(_norm(out), 10.0)
