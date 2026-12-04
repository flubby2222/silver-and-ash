"""Runde 49 (Issue #907): drei Schlagzeug-Saetze fuer die unveraenderte Basis musik-katakomben.ogg. Alles per Synthese-Skript, nichts aufgenommen, kein Sample.

Jeder Satz hat hoechstens vier Klaenge und ein festes Muster (4/4 bei gefuehlten 120 BPM, Takt 2,0 s = 16 Schritte zu 0,125 s; Basis-Viertel 1,0 s = 8 Schritte).
Alle Einsaetze beginnen mit einer Rampe von mindestens 0,6 ms bei Null (kein Sprung), damit der Anschlag selbst keinen Klick erzeugt.

  a  Trocken   kick (Sinus faellt von 210 auf 150 Hz in ~6 ms, kurz, Tau 45 ms, kleiner Klick), clap (drei Rauschstoesse im Band um 1,3 kHz, 9 ms Abstand, kurzer Schwanz), hat (Hochpass 6,5 kHz, 12 ms)
  b  Schwer    kick (Sub-Sinus 33 Hz, faellt aus 47 Hz, Tau 280 ms, Saettigung), snare (Koerper 128 Hz plus Rauschband um 2,2 kHz, Tau 110 ms), hat (Band um 5,5 kHz, weich, 30 ms)
  c  Treibend  kick (Sinus faellt von 138 auf 108 Hz, Tau 150 ms), shaker (Band um 7,5 kHz, 3 ms Anstieg, 20 ms), rim (zwei kurze Sinusse 520 und 1480 Hz), offener hat (Hochpass 6 kHz, Tau 120 ms)
"""
import math
import random
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parents[4] / "tools" / "audio"))
from synth import SR, n_of, svf, white  # noqa: E402

TW = 2.0 * math.pi
BAR = 2.0
STEP = BAR / 16.0
BARS = 32


def _anst(i, ms):
    return min(1.0, i / max(1.0, ms * 0.001 * SR))


def _ende(x, ms=8.0):
    n = len(x)
    k = min(n, int(ms * 0.001 * SR))
    for i in range(k):
        x[n - 1 - i] *= i / k if k else 1.0
    return x


def _norm(x, peak=0.9):
    p = max(abs(v) for v in x)
    return [v * peak / p for v in x] if p > 0 else x


def _sinus_fall(n, f_end, f_add, tau_f, tau_a, att_ms, sat):
    out = [0.0] * n
    ph = 0.0
    for i in range(n):
        t = i / SR
        ph += TW * (f_end + f_add * math.exp(-t / tau_f)) / SR
        out[i] = math.tanh(sat * math.sin(ph) * _anst(i, att_ms) * math.exp(-t / tau_a))
    return out


def kick_a():
    out = _sinus_fall(n_of(0.30), 150.0, 60.0, 0.006, 0.045, 1.2, 1.8)
    rng = random.Random(4911)
    cn = n_of(0.012)
    ck = svf(white(cn, rng), 1800.0, 1.0, "bp")
    for i in range(cn):
        out[i] += 0.16 * ck[i] * _anst(i, 0.6) * math.exp(-i / (0.003 * SR))
    return _ende(_norm(svf(out, 40.0, 0.707, "hp")))


def kick_b():
    out = _sinus_fall(n_of(0.90), 33.0, 14.0, 0.050, 0.280, 3.0, 2.4)
    return _ende(_norm(svf(out, 20.0, 0.707, "hp")), 20.0)


def kick_c():
    out = _sinus_fall(n_of(0.50), 108.0, 30.0, 0.008, 0.150, 2.0, 1.8)
    return _ende(_norm(svf(out, 30.0, 0.707, "hp")), 12.0)


def clap_a():
    n = n_of(0.22)
    rng = random.Random(4921)
    r = svf(white(n, rng), 1300.0, 1.2, "bp")
    out = [0.0] * n
    for k, d in enumerate((0.0, 0.009, 0.018)):
        o = n_of(d)
        for i in range(o, n):
            t = (i - o) / SR
            tau = 0.0055 if k < 2 else 0.060
            out[i] += r[i] * _anst(i - o, 0.8) * math.exp(-t / tau) * (0.7 if k < 2 else 1.0)
    return _ende(_norm(out))


def snare_b():
    n = n_of(0.42)
    rng = random.Random(4931)
    r = svf(svf(white(n, rng), 2200.0, 0.6, "bp"), 6500.0, 0.707, "lp")
    out = [0.0] * n
    ph = 0.0
    for i in range(n):
        t = i / SR
        ph += TW * 128.0 * (1.0 + 0.5 * math.exp(-t / 0.02)) / SR
        s = 0.55 * math.sin(ph) * math.exp(-t / 0.06) + 1.6 * r[i] * math.exp(-t / 0.11)
        out[i] = math.tanh(1.2 * s * _anst(i, 1.5))
    return _ende(_norm(out), 15.0)


def hat_a():
    n = n_of(0.10)
    rng = random.Random(4941)
    r = svf(svf(white(n, rng), 6500.0, 0.707, "hp"), 10500.0, 0.707, "lp")
    return _ende(_norm([r[i] * _anst(i, 0.6) * math.exp(-i / (0.012 * SR)) for i in range(n)]), 5.0)


def hat_b():
    n = n_of(0.20)
    rng = random.Random(4951)
    r = svf(white(n, rng), 5500.0, 0.8, "bp")
    return _ende(_norm([r[i] * _anst(i, 1.0) * math.exp(-i / (0.030 * SR)) for i in range(n)]), 10.0)


def shaker_c():
    n = n_of(0.12)
    rng = random.Random(4961)
    r = svf(white(n, rng), 7500.0, 0.9, "bp")
    return _ende(_norm([r[i] * _anst(i, 3.0) * math.exp(-i / (0.020 * SR)) for i in range(n)]), 6.0)


def rim_c():
    n = n_of(0.10)
    rng = random.Random(4971)
    r = svf(white(n, rng), 3000.0, 1.0, "bp")
    out = []
    for i in range(n):
        t = i / SR
        s = math.sin(TW * 520.0 * t) * math.exp(-t / 0.012) + 0.6 * math.sin(TW * 1480.0 * t) * math.exp(-t / 0.008) + 0.25 * r[i] * math.exp(-t / 0.004)
        out.append(s * _anst(i, 0.7))
    return _ende(_norm(out), 6.0)


def open_c():
    n = n_of(0.50)
    rng = random.Random(4981)
    r = svf(svf(white(n, rng), 6000.0, 0.707, "hp"), 10500.0, 0.707, "lp")
    return _ende(_norm([r[i] * _anst(i, 1.0) * math.exp(-i / (0.120 * SR)) for i in range(n)]), 20.0)


# Klaenge je Satz: name -> (Funktion, Pegel, Pan (-1 links .. 1 rechts), Hall-Anteil)
SAETZE = {
    "a": dict(kick=(kick_a, 1.0, 0.0, 0.20), clap=(clap_a, 0.75, 0.0, 0.85), hat=(hat_a, 0.40, 0.25, 0.55)),
    "b": dict(kick=(kick_b, 1.0, 0.0, 0.30), snare=(snare_b, 0.85, 0.0, 1.00), hat=(hat_b, 0.30, -0.2, 0.60)),
    "c": dict(kick=(kick_c, 1.0, 0.0, 0.20), shaker=(shaker_c, 1.0, -0.25, 0.45), rim=(rim_c, 0.9, 0.3, 0.70), open=(open_c, 0.8, 0.2, 0.55)),
}
NAMEN = {"a": "Trocken", "b": "Schwer", "c": "Treibend"}


def takt_muster(v, k):
    """Ereignisse eines Taktes k (0-basiert) als Liste (Schritt, Klang, Anschlagstaerke). Das Muster ist fest; die Abwandlung kommt hoechstens alle 4 oder 8 Takte."""
    ev = []
    if v == "a":
        ev += [(0, "kick", 1.0), (8, "kick", 0.9), (4, "clap", 1.0), (12, "clap", 1.0)]
        ev += [(s, "hat", 0.8 if s in (6, 14) else 0.55) for s in (2, 6, 10, 14)]
        if k % 8 == 7:
            ev.append((14, "kick", 0.7))
    elif v == "b":
        ev += [(0, "kick", 1.0), (8, "snare", 1.0)]
        ev.append((11, "kick", 0.75))
        if k % 8 == 7:
            ev.append((14, "kick", 0.6))
        ev += [(s, "hat", 0.7 if s in (4, 12) else 0.45) for s in (0, 4, 8, 12)]
    else:
        ev += [(s, "kick", 1.0) for s in (0, 4, 8, 12)]
        ev += [(4, "rim", 0.9), (12, "rim", 0.9)]
        for s in range(16):
            if s == 14 and k % 4 == 3:
                ev.append((14, "open", 1.0))
            else:
                ev.append((s, "shaker", 1.0 if s % 4 == 2 else (0.55 if s % 2 == 0 else 0.35)))
    return ev


def ereignisse(v, bars=BARS):
    return [(k * BAR + s * STEP, nm, g) for k in range(bars) for s, nm, g in takt_muster(v, k)]


def stimmen(v):
    return {nm: SAETZE[v][nm][0]() for nm in SAETZE[v]}
