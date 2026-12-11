"""Runde 47 (Issue #907): die Klaenge des Kampfstuecks. Reine Synthese, nur Standardbibliothek.

Aenderungen gegenueber Runde 46 (Urteil: 'zu dumpf', 'zu wenig los', 'Knacken und Knistern'):
  herz    heller und deutlicher: staerker gesaettigter Koerper (mehr Obertoene), dazu ein weicher Klopfer aus bandbegrenztem Rauschen (300 bis 2000 Hz, Anstieg 4 ms Kosinus,
          also kein Klick-Anteil), Tiefpass 2 kHz statt 420 Hz (Mitte zwischen r45 und r46). Tonhoehe, Muster und Raum wie in Runde 46.
  synth   Hauptstimme wie r46 (zerhackter Saegezahn-Akkord, K45.gatepad_roh), aber Filter 494 bis 1900 Hz statt 122 bis 281 Hz und etwas mehr Resonanz: Biss, ohne ueber 3 kHz zu kommen.
  gegen   NEU: Gegenstimme des Synths, eine kleine Figur aus vier Akkordtoenen je Takt (Schritte 1, 4, 7, 10 des Triolenrasters, also genau dort, wo die Hauptstimme Pause hat),
          dieselbe Klangquelle (drei Saegezaehne je Ton), eine Oktave hoeher, eigener Filter. Jeder Ton hat einen weichen Anstieg (8 ms) und Abfall (70 ms).
  puls    NEU (nur Fassung b): leises rhythmisches Element, ein kurzer weicher Sinus-Puls (zwei Oktaven ueber dem Herzton, 3 Obertoene, Anstieg 4 ms, Abfall 60 ms),
          fest auf den Sechzehntel-Zwischenstellen zwischen den Herzschlaegen. Kein Rauschen, kein Tom, keine Snare, kein Kick.
"""
import math
import random
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parents[4] / "tools" / "audio"))
sys.path.insert(0, str(HERE.parent / "runde45"))
sys.path.insert(0, str(HERE.parent / "runde46"))
import klang_r46 as K46  # noqa: E402
import klang_r45 as K45  # noqa: E402
from synth import SR, n_of  # noqa: E402

TWO_PI = 2.0 * math.pi
lp1 = K46.lp1
ps1 = K46.ps1

HERZ_P = dict(drive=1.9, klopf=1.5, klopf_lo=300.0, klopf_hi=2000.0, klopf_tau=0.025, lp_hz=2000.0)


def _mid(m):
    return 440.0 * 2.0 ** ((m - 69) / 12.0)


def bandrauschen(n, seed, lo, hi):
    r = random.Random(seed)
    x = [r.uniform(-1.0, 1.0) for _ in range(n)]
    x = lp1(lp1(x, hi), hi)
    y = lp1(x, lo)
    return [a - b for a, b in zip(x, y)]


def herzschlag(teil, midi, seed, p=None):
    """Weicher Herzschlag-Teil ('lub' voll, 'dub' kleiner und kuerzer) auf der MIDI-Note `midi`; mono, Spitze 1. Hell und deutlicher als r46 (siehe Moduldoku)."""
    p = dict(HERZ_P, **(p or {}))
    rnd = random.Random(seed)
    f0 = _mid(midi) * (1.0 + rnd.uniform(-0.012, 0.012))
    if teil == "lub":
        tau_a, dauer, drop, att = 0.100, 0.55, 0.06, 0.008
    else:
        tau_a, dauer, drop, att = 0.070, 0.42, 0.05, 0.007
    n = n_of(dauer)
    ph = 0.0
    out = [0.0] * n
    d = p["drive"]
    ts = math.tanh(d)
    for i in range(n):
        t = i / SR
        f = f0 * (1.0 + drop * math.exp(-t / 0.045))
        ph += TWO_PI * f / SR
        a_in = 0.5 - 0.5 * math.cos(math.pi * min(1.0, t / att))
        env = a_in * math.exp(-t / tau_a)
        s = math.sin(ph) + 0.50 * math.sin(2.0 * ph + 0.4) * math.exp(-t / (0.55 * tau_a)) + 0.16 * math.sin(3.0 * ph + 0.9) * math.exp(-t / (0.35 * tau_a))
        out[i] = math.tanh(d * s * env) / ts
    ka = 0.004                                    # Anstieg des Klopfers 4 ms (Kosinus), kein Sprung
    r = bandrauschen(n, seed + 100, p["klopf_lo"], p["klopf_hi"])
    rm = max(abs(v) for v in r) or 1.0
    for i in range(n):
        t = i / SR
        out[i] += p["klopf"] * (r[i] / rm) * (0.5 - 0.5 * math.cos(math.pi * min(1.0, t / ka))) * math.exp(-t / p["klopf_tau"])
    out = lp1(lp1(out, p["lp_hz"]), p["lp_hz"] * 2.0)
    pk = max(abs(v) for v in out) or 1.0
    g = (1.0 + 0.5 * (rnd.uniform(-1.0, 1.0)) * 0.1) / pk
    out = [v * g for v in out]
    fo = n_of(0.040)
    for j in range(fo):
        out[n - 1 - j] *= 0.5 - 0.5 * math.cos(math.pi * j / fo)
    return out


def puls(midi, seed=0, laenge=0.30):
    """Weicher Sinus-Puls: Grundton plus drei schwache Obertoene, Anstieg 4 ms (Kosinus), exponentieller Abfall (tau 22 ms), am Ende ausgeblendet. Mono, Spitze 1."""
    rnd = random.Random(seed)
    f = _mid(midi) * (1.0 + rnd.uniform(-0.004, 0.004))
    n = n_of(laenge)
    out = [0.0] * n
    ph = 0.0
    for i in range(n):
        t = i / SR
        ph += TWO_PI * f / SR
        a_in = 0.5 - 0.5 * math.cos(math.pi * min(1.0, t / 0.004))
        s = math.sin(ph) + 0.35 * math.sin(2.0 * ph + 0.3) * math.exp(-t / 0.014) + 0.18 * math.sin(3.0 * ph + 1.1) * math.exp(-t / 0.009) + 0.08 * math.sin(4.0 * ph) * math.exp(-t / 0.006)
        out[i] = s * a_in * math.exp(-t / 0.022)
    pk = max(abs(v) for v in out) or 1.0
    out = [v / pk for v in out]
    fo = n_of(0.060)
    for j in range(fo):
        out[n - 1 - j] *= 0.5 - 0.5 * math.cos(math.pi * j / fo)
    return out


def gegen_ton(midi, laenge_s, versatz=0.0):
    """Ein Ton der Gegenstimme: Summe dreier Saegezaehne (wie die Hauptstimme), Anstieg 8 ms, Abfall ueber die letzten 70 ms (Kosinus), mono."""
    n = n_of(laenge_s)
    x = K45.gatepad_roh([midi], n, versatz)
    fi, fo = n_of(0.008), n_of(0.070)
    for j in range(fi):
        x[j] *= 0.5 - 0.5 * math.cos(math.pi * j / fi)
    for j in range(fo):
        x[n - 1 - j] *= 0.5 - 0.5 * math.cos(math.pi * j / fo)
    return x
