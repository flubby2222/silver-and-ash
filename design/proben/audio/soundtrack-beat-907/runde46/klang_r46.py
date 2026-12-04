"""Runde 46 (Issue #907): die zwei Klaenge des Kampfstuecks und der Raum, in den sie gesetzt werden. Reine Synthese, nur Standardbibliothek.

Element 1  herz      Herzschlag-Puls (lub / dub): weicher, dumpfer Koerper auf der Wurzel des Basis-Akkords (E2 82 Hz in den ersten drei Bloecken, im letzten Fis2 92 Hz).
                     Anstieg 8 ms (Kosinus), kein Rauschstoss, kein Klick, Tonhoehe faellt nur um 6 %; je Schlag leichte Streuung von Tonhoehe (+-1,2 %)
                     und Pegel (+-0,5 dB), damit er nicht maschinell wirkt. Gegenueber r45 (Mitte 130-190 Hz mit Rauschstoss) tiefer, runder, ohne Anschlagknack.
Element 2  synth     der zerhackte Synth-Akkord aus r45-b (klang-gatepad): je Ton drei Saegezaehne (-9/0/+9 Cent), Tiefpass, Gate nach Triolen-Muster.
                     Neu: Tiefpass deutlich tiefer (Grenzfrequenzen in bauen_r46.py), damit er nicht heller ist als die Basis.
Raum       raum()    DERSELBE Hall wie in der Basis (tools/audio/musik_klang.REVERB: rt60 2,8 s, Groesse 1,5, Daempfung 2500 Hz, Send 0,5, Anteil 0,7,
                     Seeds 6/7 links/rechts, 4 s Schwanz, kreisfoermig gefaltet) und danach dieselbe PS1-Kette (tools/audio/ambiente_hp3.ps1_loop:
                     22 050 Hz, ADPCM, SPU-Interpolation). Die Basis und die Elemente laufen also durch denselben Raum und dieselbe Klangkette.
"""
import math
import random
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parents[4] / "tools" / "audio"))
sys.path.insert(0, str(HERE.parent / "runde45"))
import klang_r45 as K45  # noqa: E402  (Wellentabellen, Zustandsvariablenfilter, Saegezahn-Summe des Synths)
import ambiente_hp3 as AMB  # noqa: E402
import musik_klang as MK  # noqa: E402
from synth import SR, lin, n_of, reverb  # noqa: E402

TWO_PI = 2.0 * math.pi
HALL_TAIL = 4.0                 # wie TAIL in musik_erzeugen.py


def _mid(m):
    return 440.0 * 2.0 ** ((m - 69) / 12.0)


def lp1(x, fc):
    a = 1.0 - math.exp(-TWO_PI * fc / SR)
    y = 0.0
    out = [0.0] * len(x)
    for i, v in enumerate(x):
        y += a * (v - y)
        out[i] = y
    return out


def brown(n, seed, fc):
    r = random.Random(seed)
    return lp1(lp1([r.uniform(-1.0, 1.0) for _ in range(n)], fc), fc)


def herzschlag(teil, midi, seed):
    """Ein weicher Herzschlag-Teil ('lub' voll, 'dub' kleiner und kuerzer) auf der MIDI-Note `midi`. Mono, Spitze 1."""
    rnd = random.Random(seed)
    f0 = _mid(midi) * (1.0 + rnd.uniform(-0.012, 0.012))
    if teil == "lub":
        tau_a, dauer, drop, att = 0.100, 0.55, 0.06, 0.008
    else:
        tau_a, dauer, drop, att = 0.070, 0.42, 0.05, 0.007
    n = n_of(dauer)
    ph = 0.0
    out = [0.0] * n
    ts = math.tanh(1.25)
    for i in range(n):
        t = i / SR
        f = f0 * (1.0 + drop * math.exp(-t / 0.045))
        ph += TWO_PI * f / SR
        a_in = 0.5 - 0.5 * math.cos(math.pi * min(1.0, t / att))
        env = a_in * math.exp(-t / tau_a)
        # Grundton, zweite Oberschwingung (kuerzer), dritte (noch kuerzer): runder Koerper
        s = math.sin(ph) + 0.50 * math.sin(2.0 * ph + 0.4) * math.exp(-t / (0.55 * tau_a)) + 0.16 * math.sin(3.0 * ph + 0.9) * math.exp(-t / (0.35 * tau_a))
        out[i] = math.tanh(1.25 * s * env) / ts
    r = brown(n, seed + 100, 130.0)
    for i in range(n):
        t = i / SR
        out[i] += 2.2 * r[i] * (0.5 - 0.5 * math.cos(math.pi * min(1.0, t / 0.012))) * math.exp(-t / (0.9 * tau_a)) * 0.35
    out = lp1(out, 420.0)
    pk = max(abs(v) for v in out) or 1.0
    g = (1.0 + 0.5 * (rnd.uniform(-1.0, 1.0)) * 0.1) / pk        # Pegelstreuung ca. +-0,4 dB
    out = [v * g for v in out]
    fo = n_of(0.040)
    for j in range(fo):
        out[n - 1 - j] *= 0.5 - 0.5 * math.cos(math.pi * j / fo)
    return out


def synth_stimmen(noten, laenge, versatz):
    """Saegezahn-Summe des r45-Synths (je Ton drei Stimmen)."""
    return K45.gatepad_roh(noten, laenge, versatz)


def fold(wet, n):
    w = list(wet[:n])
    for i, v in enumerate(wet[n:]):
        if i < n:
            w[i] += v
    return w


def hall_einheit(dry_l, dry_r):
    """Der Hall der Basis (musik_erzeugen.chain): Send 0,5, Hall nach REVERB, 4 s Schwanz auf den Anfang gefaltet. Gibt den Hall mit Send, aber OHNE den Anteil 0,7 zurueck."""
    n = len(dry_l)
    rev = dict(MK.REVERB)
    rev.pop("seed")
    wl = fold(reverb([v * MK.SEND for v in dry_l], tail=HALL_TAIL, seed=6, **rev), n)
    wr = fold(reverb([v * MK.SEND for v in dry_r], tail=HALL_TAIL, seed=7, **rev), n)
    return wl, wr


def einbetten(dry, wet, dry_g, wet_g, lp_hz=None):
    """Mischung wie die Basis: trocken * dry_g + wet_g * Hall (wet_g = 0,7 ist die Basis-Einstellung). lp_hz: zusaetzlicher Tiefpass auf dem Trockenen (dunkler)."""
    out = []
    for d, w in zip(dry, wet):
        if lp_hz:
            d = lp1(d, lp_hz)
        out.append([dry_g * a + wet_g * b for a, b in zip(d, w)])
    return out


def ps1(stereo):
    """PS1-Kette wie in der Basis (kreisfoermig)."""
    return AMB.ps1_loop(stereo)
