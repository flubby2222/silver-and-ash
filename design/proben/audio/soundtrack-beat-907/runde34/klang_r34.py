"""Runde 34 (Issue #907): Orgel und Lead mit Hall, weicher angesetzt. Alles per Synthese-Skript, nichts aufgenommen, keine fremde Impulsantwort.

orgel34   wie die Orgel aus Runde 33 (additive Teiltoene nach Pfeifenregistern, zwei Stimmen +-3 Cent, Tremulant), aber
          - ohne Saettigung (kein tanh) und ohne Anblas-Hauch,
          - weicher Einsatz (Kosinus-Anstieg: a 0,09 s fuer kurze, 0,35 s fuer gehaltene Akkorde; b 0,6 s) und weicher Ausklang (0,25 / 0,5 s),
          - etwas mehr Luft im Bereich 1-3 kHz (5. und 6. Teilton staerker), Tiefpass 3,8 kHz (a) bzw. 2,8 kHz (b).
lead_weich  Lead-Klang aus Runde 31 (klang_r31.lead, unveraendert), nur der Einsatz wird mit einem Kosinus-Anstieg weicher gemacht.
hall      Schroeder-Hall, groesser als der einfache aus synth.reverb: Vorverzoegerung, Hochpass 200 Hz auf dem Hall-Weg (die Basis wird nicht zugeschmiert),
          acht Kammfilter je Kanal (Laufzeiten 53 bis 99 ms, zwei verschiedene Saetze fuer links und rechts = Stereo), Daempfung der Hoehen im Nachhall
          (Einpol-Tiefpass in der Rueckkopplung), vier Allpaesse zur Verdichtung. Gerechnet mit halber Abtastrate (22,05 kHz), da der Hall ohnehin
          nichts ueber 5 kHz hat. Nur der Hall-Anteil wird zurueckgegeben; das Verhaeltnis Hall/Direkt stellt der Aufrufer ein.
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
import klang_r31 as KL  # noqa: E402
import musik_klang as K  # noqa: E402
from synth import SR, n_of, svf  # noqa: E402

TW = 2.0 * math.pi
REGISTER = ((0.5, 0.25), (1, 1.0), (2, 0.6), (3, 0.4), (4, 0.32), (5, 0.16), (6, 0.12), (8, 0.06))


def _terz(r):
    return 3 if r in (40, 45) else 4


def akkord(root, art):
    if art == "oh":
        return [root, root + 7, root + 12, root + 12 + _terz(root), root + 19, root + 24]
    return [root, root + 7, root + 12, root + 12 + _terz(root), root + 19]       # weich angesetzt: mit Terz, ohne die hoechste Oktave


def orgel34(root, dauer, art, att, rel, lp_hz, seed=0):
    """art oh = gehalten (langsames Anschwellen), ow = weich angesetzt und kurz; att/rel = Einsatz/Ausklang in s."""
    rng = random.Random(seed * 17 + root)
    halten = art == "oh"
    n = n_of(dauer + rel)
    out = [0.0] * n
    for m in akkord(root, art):
        f0 = K.hz(m)
        gw = 1.0 if m < root + 12 else 0.8
        for det in (-3.0, 3.0):
            f = f0 * 2 ** (det / 1200.0)
            p0 = rng.uniform(0, TW)
            for k, w in REGISTER:
                fk = f * k
                if fk > 7000.0:
                    continue
                wk = TW * fk / SR
                am = 0.5 * w * gw
                sn = math.sin
                out = [o + am * sn(wk * i + p0) for i, o in enumerate(out)]
    wt = TW * 4.5 / SR
    dn, rn, an = n_of(dauer), n_of(rel), n_of(att)
    for i in range(n):
        g = 1.0 + 0.03 * math.sin(wt * i)
        if halten:
            g *= 0.80 + 0.20 * min(1.0, i / max(1.0, 0.8 * dn))
        if i < an:
            g *= 0.5 - 0.5 * math.cos(math.pi * i / an)
        if i >= dn:
            g *= 0.5 + 0.5 * math.cos(math.pi * min(1.0, (i - dn) / rn))
        out[i] *= g
    out = svf(svf(out, lp_hz, 0.707, "lp"), 60.0, 0.707, "hp")
    p = max(abs(v) for v in out)
    return M._tail_fade([0.9 * v / p for v in out], 8.0)


def lead_weich(m, dur, att):
    x = KL.lead(m, dur)
    an = n_of(att)
    return [v * (0.5 - 0.5 * math.cos(math.pi * i / an)) if i < an else v for i, v in enumerate(x)]


# --- Hall -------------------------------------------------------------------------------------------------------------------------------------
COMB_MS = ((53.1, 61.3, 67.7, 73.9, 79.3, 85.7, 91.1, 97.3), (55.7, 63.9, 69.1, 75.7, 81.1, 87.3, 93.7, 99.1))
AP_MS = ((13.3, 8.7, 5.1, 3.3), (14.1, 9.3, 5.7, 3.9))


def hall(x, rt60, damp_hz=3500.0, pre_ms=22.0, kanal=0, hp_hz=200.0, lp_hz=5500.0, tail=None):
    """Nur der Hall-Anteil (ohne Direktsignal), Laenge len(x) + tail (Standard rt60 + 0,5 s). Gleiche Abtastrate wie die Eingabe."""
    if tail is None:
        tail = rt60 + 0.5
    rt60 = rt60 * 1.17          # Eichung: gemessene Nachhallzeit (Impulsantwort) liegt wegen Daempfung ca. 15 % unter dem Kammfilter-Wert
    n_out = len(x) + n_of(tail)
    # Eingang: auf halbe Abtastrate (Mittel je zwei Werte), Hochpass, Vorverzoegerung
    h = [0.5 * (x[i] + x[i + 1]) for i in range(0, len(x) - 1, 2)]
    hr = SR / 2.0
    h = svf(svf(h, hp_hz, 0.707, "hp"), hp_hz, 0.707, "hp")
    nh = n_out // 2 + 2
    pre = int(pre_ms / 1000.0 * hr)
    src = [0.0] * pre + h + [0.0] * max(0, nh - pre - len(h))
    src = src[:nh]
    damp = 1.0 - math.exp(-2.0 * math.pi * damp_hz / hr)
    wet = [0.0] * nh
    for ms in COMB_MS[kanal]:
        d = max(1, int(ms / 1000.0 * hr))
        g = 10.0 ** (-3.0 * (d / hr) / rt60)
        buf = [0.0] * d
        idx = 0
        f = 0.0
        for i in range(nh):
            y = buf[idx]
            f += damp * (y - f)
            buf[idx] = src[i] + g * f
            wet[i] += y
            idx += 1
            if idx == d:
                idx = 0
    wet = [v * 0.18 for v in wet]
    for ms in AP_MS[kanal]:
        d = max(1, int(ms / 1000.0 * hr))
        buf = [0.0] * d
        idx = 0
        o = [0.0] * nh
        for i in range(nh):
            b = buf[idx]
            v = wet[i] + 0.6 * b
            o[i] = b - 0.6 * v
            buf[idx] = v
            idx += 1
            if idx == d:
                idx = 0
        wet = o
    wet = svf(wet, lp_hz, 0.707, "lp")
    up = [0.0] * (2 * len(wet))
    for i, v in enumerate(wet):
        up[2 * i] = v
        up[2 * i + 1] = 0.5 * (v + (wet[i + 1] if i + 1 < len(wet) else 0.0))
    up = up[:n_out]
    return up + [0.0] * (n_out - len(up))


def hall_rt60(rt60, damp_hz, kanal=0):
    """Nachhallzeit des Halls aus der Impulsantwort (Schroeder-Rueckwaertsintegration, T30 auf 60 dB hochgerechnet) in s."""
    n = n_of(2.0)
    imp = [1.0] + [0.0] * (n - 1)
    ir = hall(imp, rt60, damp_hz, kanal=kanal, tail=rt60 * 1.6 + 0.5)
    e = [v * v for v in ir]
    s = 0.0
    kurve = [0.0] * len(e)
    for i in range(len(e) - 1, -1, -1):
        s += e[i]
        kurve[i] = s
    db = [10 * math.log10(max(k / kurve[0], 1e-20)) for k in kurve]
    t5 = next(i for i, v in enumerate(db) if v < -5.0)
    t35 = next(i for i, v in enumerate(db) if v < -35.0)
    return 2.0 * (t35 - t5) / SR
