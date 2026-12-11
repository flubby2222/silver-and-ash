"""Hoerprobe Soundtrack mit Beat (Issue #907) - Jingles je Seltenheitsstufe beim Fund von Gegenstaenden und Waffen.

Aufruf:
  python bauen_jingles.py --aus <ordner>

Die Stufen stehen in src/SilverAndAsh.Core/Gameplay/Weapons.cs (ItemTier): Worn (Holz), Forged (Stahl), Royal (Gold),
Vampiric (Blutrot); dieselben vier wie die Truhen (ChestTier). Zwei Fassungen der ganzen Reihe, je Stufe eine Datei:

  a  "Glocke und Chor"   Klangwelt der Musik (Glocke mit unharmonischen Teiltoenen, Chor-Pad u, e-Moll), PS1-Kette.
  b  "Eisen und Kehle"   Klangwelt des Beats (Bassdrum, Eisenschlag, Saegezahn-Schwellen, FM-Zupfen, Herzschlag), PS1-Kette.

Aufstieg von unten nach oben ueber Menge, nicht ueber Helligkeit (Regel der Bible: nichts Helles, Suesses, Schrilles):
Laenge 1,0 -> 1,3 -> 1,7 -> 2,0 s, Zahl der Toene 1 -> 2 -> 3 -> 4 Schichten, Mittelpegel steigt um je 1,5 dB, die hoechste
Stufe reicht am tiefsten hinunter (E2). Mono (Beute-Meldung, kein Ort im Raum). Alles synthetisch, Python-Standardbibliothek.
Zwei Laeufe ergeben byte-gleiche Dateien.
"""
import argparse
import hashlib
import math
import random
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[3]
sys.path.insert(0, str(ROOT / "tools" / "audio"))
sys.path.insert(0, str(HERE))

import musik_klang as K  # noqa: E402
import ps1_klang as P  # noqa: E402
from synth import SR, add_into, fade_edges, hp1, lin, n_of, reverb, svf, white, write_wav, zeros  # noqa: E402
import bauen_musik as M  # noqa: E402

PEAK_LIMIT_DB = -2.0
TIERS = [("1-worn", 1.0, -27.0), ("2-forged", 1.3, -25.5), ("3-royal", 1.7, -24.0), ("4-vampiric", 2.0, -22.5)]


def chor(notes, total, attack, release, seed0=0):
    """Chor-Pad (Vokal u wie die Musik): notes = (Beginn s, Dauer s, MIDI, Anschlag)."""
    n = n_of(total)
    raw = zeros(n)
    for k, (s, d, m, v) in enumerate(notes):
        add_into(raw, K.choir_raw(m, d, v, attack=attack, release=release, seed=seed0 + k), n_of(s), 1.0)
    out = zeros(n)
    for (f, q, g) in ((310.0, 5.0, 0.3), (870.0, 6.0, 0.15), (2250.0, 8.0, 0.06)):
        y = svf(raw, f, q, "bp")
        for i, v in enumerate(y):
            out[i] += g * v
    low = svf(raw, 160.0, 1.0, "lp")
    return [o + 0.5 * lo for o, lo in zip(out, low)]


def glocken(notes, total):
    """notes = (Beginn s, MIDI, Anschlag, Laenge s); die Glocke klingt bis zum Ende der Datei aus, nicht laenger."""
    out = zeros(n_of(total))
    for k, (s, m, v, d) in enumerate(notes):
        add_into(out, K.bell(m, d, v, seed=k + 3), n_of(s), 1.0)
    return out


def saege(m, dur, lp_from, lp_to, attack, release, seed=0, detune=(-9.0, 0.0, 8.0)):
    """Saegezahn-Schwelle: drei verstimmte Saegezaehne, Tiefpass faehrt von lp_from nach lp_to, Kosinus-Huellkurve."""
    f = K.hz(m)
    n = n_of(dur)
    rng = random.Random(seed * 41 + m)
    out = [0.0] * n
    for c in detune:
        fv = K.cents(f, c)
        ph = rng.random()
        for i in range(n):
            out[i] += 2.0 * ((fv * i / SR + ph) % 1.0) - 1.0
    cut = [lp_from + (lp_to - lp_from) * (i / n) for i in range(n)]
    y = svf(out, cut, 0.9, "lp")
    a, r = n_of(attack), n_of(release)
    for i in range(n):
        e = 0.5 - 0.5 * math.cos(math.pi * min(1.0, i / a))
        if i >= n - r:
            e *= 0.5 + 0.5 * math.cos(math.pi * (i - (n - r)) / r)
        y[i] *= e * 0.3
    return y


def zupfen(m, dur, mod=1.4, index=2.2, tau=0.35):
    """FM-Zupfton (Traeger : Modulator = 1 : mod) mit abklingendem Index; dumpfer als eine Glocke."""
    f = K.hz(m)
    n = n_of(dur)
    out = [0.0] * n
    for i in range(n):
        t = i / SR
        e = math.exp(-t / tau)
        out[i] = e * math.sin(2 * math.pi * f * t + index * e * math.sin(2 * math.pi * f * mod * t)) * min(1.0, t / 0.002)
    return out


def klopf(f, dur, seed, tau=0.05, lo=300.0, hi=1500.0):
    """Holz-Klopfen: Rauschband plus kurzer Sinus."""
    rng = random.Random(seed)
    n = n_of(dur)
    nz = svf(svf(white(n, rng), lo, 0.707, "hp"), hi, 0.707, "lp")
    return [(nz[i] * 0.9 + math.sin(2 * math.pi * f * i / SR)) * min(1.0, i / (0.001 * SR)) * math.exp(-i / (tau * SR)) for i in range(n)]


def raum(x, total, rt60=1.3):
    """Kurzer kalter Hall (nur so lang wie das Stueck; ein Hall, wie in der Musik, aber kuerzer)."""
    wet = reverb([v * 0.5 for v in x], rt60=rt60, size=1.2, damp_hz=2500.0, tail=0.0, seed=6)[:len(x)]
    return [a + 0.6 * b for a, b in zip(x, wet)]


# --- Fassung a: Glocke und Chor ------------------------------------------------------------------------------

def a_worn(total):
    x = glocken([(0.0, 52, 0.55, 0.9)], total)                     # eine dumpfe Glocke E3
    t = klopf(180.0, 0.12, 1, tau=0.03, lo=200.0, hi=900.0)
    add_into(x, [v * 0.05 for v in t], 0)
    return x


def a_forged(total):
    x = glocken([(0.0, 52, 0.8, 1.2), (0.20, 59, 0.75, 1.1)], total)   # E3, dann B3
    add_into(x, [v * 0.06 for v in klopf(300.0, 0.1, 2, tau=0.02, lo=500.0, hi=2500.0)], 0)
    return x


def a_royal(total):
    x = glocken([(0.0, 52, 0.85, 1.6), (0.18, 55, 0.8, 1.5), (0.36, 59, 0.85, 1.4)], total)  # E3 G3 B3
    c = chor([(0.30, 1.2, 52, 0.9), (0.30, 1.2, 59, 0.9), (0.30, 1.2, 64, 0.8)], total, 0.5, 0.6, 10)
    add_into(x, [v * 0.9 for v in c], 0)
    return x


def a_vampiric(total):
    # Chor schwillt an (gleichmaessiger Anstieg bis 0,75 s), dann der tiefe Glockenschlag; darunter ein Subton
    c = chor([(0.0, 1.5, 40, 0.9), (0.0, 1.5, 47, 0.9), (0.0, 1.5, 50, 0.8), (0.0, 1.5, 55, 0.8)], total, 0.75, 0.9, 20)
    x = [v * 1.3 for v in c]
    add_into(x, glocken([(0.75, 40, 1.0, 1.4), (0.75, 52, 0.7, 1.2), (0.95, 59, 0.6, 1.0)], total), 0)
    add_into(x, [v * 0.35 for v in M.sub(28, 0.5, 1.6)], n_of(0.75))
    return x


# --- Fassung b: Eisen und Kehle --------------------------------------------------------------------------------

def b_worn(total):
    x = zeros(n_of(total))
    k = M.kick(110.0, 55.0, 0.03, 0.12, 1.4, 0.4, 31)
    add_into(x, k, 0, 0.8)
    add_into(x, [v * 0.35 for v in klopf(140.0, 0.1, 5, tau=0.025, lo=250.0, hi=1200.0)], n_of(0.15))
    return x


def b_forged(total):
    x = zeros(n_of(total))
    add_into(x, M.clank(330.0, 1.4, 1.4, 41, dur=1.0), 0, 0.8)
    add_into(x, M.clank(440.0, 1.6, 1.4, 42, dur=1.0), n_of(0.19), 0.8)
    add_into(x, M.kick(110.0, 50.0, 0.03, 0.15, 1.4, 0.3, 43), 0, 0.5)
    return x


def b_royal(total):
    x = zeros(n_of(total))
    for i, (s, m) in enumerate(((0.0, 52), (0.13, 55), (0.26, 59), (0.39, 64))):    # E3 G3 B3 E4, aufwaerts
        add_into(x, zupfen(m, 1.2, tau=0.4), n_of(s), 0.7)
    add_into(x, saege(40, 1.6, 150.0, 700.0, 0.7, 0.5, 51), 0, 0.9)
    add_into(x, M.kick(100.0, 45.0, 0.03, 0.2, 1.4, 0.3, 52), 0, 0.5)
    return x


def b_vampiric(total):
    x = zeros(n_of(total))
    for s, g in ((0.0, 0.9), (0.38, 0.55)):                                          # Herzschlag, zweiter Schlag leiser
        add_into(x, K.drum(120.0, 61.7, 0.6, g, seed=61), n_of(s), 1.0)
    add_into(x, saege(40, 1.7, 120.0, 1100.0, 0.9, 0.7, 62, detune=(-14.0, 0.0, 13.0)), n_of(0.3), 0.9)
    add_into(x, saege(47, 1.5, 120.0, 900.0, 0.9, 0.7, 63), n_of(0.4), 0.5)
    add_into(x, M.kick(80.0, 33.0, 0.06, 0.5, 1.6, 0.2, 64), n_of(0.95), 1.0)
    add_into(x, K.bell(40, 1.0, 0.9, seed=65), n_of(0.95), 0.9)
    return x


BUILD = {"a": [a_worn, a_forged, a_royal, a_vampiric], "b": [b_worn, b_forged, b_royal, b_vampiric]}
NAMES = {"a": "glocke-und-chor", "b": "eisen-und-kehle"}


def fertig(x, total, target_mean):
    """Raum, Gleichanteil, PS1-Kette, Pegel; die Datei laeuft ueber die letzten 0,35 s weich auf null aus (Regel 7)."""
    n = n_of(total)
    x = (list(x) + [0.0] * n)[:n]
    x = raum(x, total)
    x = hp1(x, 20.0)
    k = n_of(0.35)
    for j in range(k):
        x[n - 1 - j] *= 0.5 - 0.5 * math.cos(math.pi * j / k)
    pk = max(abs(v) for v in x)
    x = [v * lin(-3.0) / pk for v in x]
    ints = [int(round(v * 32767)) for v in x]
    y = [v / 32767.0 for v in P.process([ints], rate=22050)[0]]
    mean_db = 10.0 * math.log10(max(1e-20, sum(v * v for v in y) / n))
    pk = max(abs(v) for v in y)
    g = min(lin(target_mean - mean_db), lin(PEAK_LIMIT_DB) / pk)
    return [v * g for v in y]


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--aus", required=True)
    a = ap.parse_args()
    out = Path(a.aus)
    out.mkdir(parents=True, exist_ok=True)
    for ver in ("a", "b"):
        series = []
        for fn, (name, dur, target) in zip(BUILD[ver], TIERS):
            y = fertig(fn(dur), dur, target)
            series.append(y)
            p = out / f"jingle-{ver}-{name}-{NAMES[ver]}.wav"
            write_wav(p, [y])
            print(p.name, hashlib.sha256(p.read_bytes()).hexdigest()[:12], flush=True)
        # Sammeldatei: die ganze Reihe von unten nach oben, 1,2 s Pause dazwischen (nur zum Anhoeren, dieselben Samples)
        gap = [0.0] * n_of(1.2)
        reihe = []
        for i, y in enumerate(series):
            reihe += y + (gap if i < len(series) - 1 else [])
        p = out / f"jingle-{ver}-reihe-{NAMES[ver]}.wav"
        write_wav(p, [reihe])
        print(p.name, hashlib.sha256(p.read_bytes()).hexdigest()[:12], flush=True)


if __name__ == "__main__":
    main()
