"""Hoerprobe Soundtrack mit Beat (Issue #907), Runde 2: eigene Stuecke mit Melodie, Zusammenspiel und Solo-Passagen.

Aufruf:
  python bauen_musik2.py --aus <ordner> [--nur kampf-a100|kampf-a116|kampf-c2|ruhig-c]

Stuecke (alle e-Moll, Akkorde der Katakomben: Em, C/E, Am/E, Hm; Gesamtpegel und PS1-Kette wie in Runde 1):
  kampf-a100  "schwerer-marsch"        100 BPM, 4/4, 24 Takte = 57,6 s   (Fassung a aus Runde 1, neu gesetzt: Schlag auf 2 und 4)
  kampf-a116  "schwerer-marsch"        116 BPM, 4/4, 24 Takte = 49,7 s   (dieselbe Anlage, dichteres Schlagwerk)
  kampf-c2    "gebrochener-schlag-2"   140 BPM, 4/4, 32 Takte = 54,9 s   (Fassung c aus Runde 1, neuer Anfang, Zusammenspiel)
  ruhig-c     "ruhiges-stueck"          70 BPM, 4/4, 16 Takte = 54,9 s   (eigenes Stueck, Herzschlag-Puls, halbe Zeit zu c2)

Aufbau: ein Bett (Chor "u" in Akkorden plus tiefe Glocke), eine Melodie aus Frage (Takt 1 der Zweiergruppe) und Antwort
(Takt 2), dazu Schlagwerk und ein Bass, der der Bassdrum folgt. Frage und Bassdrum teilen sich dieselben Schritte (Schlag
und Ton zusammen), in der Antwort spielt die Melodie dort, wo das Schlagwerk Pause hat. Ein Gegenspieler (gezupfte Harfe) fuellt
die Luecken der Melodie. Am Ende von Phrasen leiten Toms (auf e, a, g, e gestimmt) in den naechsten Teil. Wechselnde
Solo-Instrumente (Orgel, Harfe, Glas, Stimme) fuehren zwischendurch allein; dann ist das Bett leiser und das Schlagwerk
nur Puls. Kein Gleiten der Tonhoehe in den Stimmen (jeder Ton ist ein gesetzter Ton; nur Bassdrum und Toms fallen kurz im
Anschlag, wie bei jedem Fell).

Schleife: Ereignisse laufen kreisfoermig (add_wrapped), Hallschwanz wird auf den Anfang gefaltet, PS1-Kette mit Vor- und
Nachlauf. Die WAV wird vor dem Umwandeln in OGG gemessen (Naht).
"""
import argparse
import hashlib
import math
import os
import pickle
import random
import subprocess
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[3]
sys.path.insert(0, str(ROOT / "tools" / "audio"))
sys.path.insert(0, str(HERE))

import ambiente_hp3 as AMB  # noqa: E402
import musik_klang as K  # noqa: E402
from musik_erzeugen import TAIL, choir_post, fold, pan, render_loop  # noqa: E402
from synth import SR, add_wrapped, hp1, lin, n_of, normalize, reverb, write_wav, zeros  # noqa: E402
import bauen_musik as M  # noqa: E402

PEAK_LIMIT_DB = -1.5
DRUM_SEND = 0.10

# Melodie-Toene je Akkord (MIDI), Bass-Grundton, Bett-Noten (die Akkorde der Katakomben)
PROG = [
    dict(name="Em", tones=[64, 67, 71, 74, 76, 79, 83, 86], root=28, pad=[40, 47, 52, 55]),
    dict(name="C", tones=[60, 64, 67, 72, 76, 79, 84, 88], root=36, pad=[40, 48, 52, 55]),
    dict(name="Am", tones=[57, 60, 64, 69, 72, 76, 81, 84], root=33, pad=[40, 48, 52, 57]),
    dict(name="Hm", tones=[59, 62, 66, 71, 74, 78, 83, 86], root=35, pad=[42, 47, 50, 54]),
]
TOM_HZ = [123.5, 110.0, 98.0, 82.4]      # h2, a2, g2, e2

# Modi: Schlagwerk, Lautstaerke des Betts, fuehrendes Instrument, Lage (Halbtoene), Gegenspieler, Glas-Akzente, Solo?
MODES = {
    "tutti":      dict(drums="full", bed=1.0, lead="stimme", lift=0, counter=True, glass=False, solo=False),
    "tutti_hoch": dict(drums="full", bed=1.0, lead="stimme", lift=0, counter=True, glass=True, solo=False),
    "solo_orgel": dict(drums="pulse", bed=0.45, lead="orgel", lift=-12, counter=False, glass=False, solo=True),
    "solo_harfe": dict(drums="thin", bed=0.5, lead="harfe", lift=12, counter=False, glass=False, solo=True),
    "solo_glas":  dict(drums="pulse", bed=0.5, lead="glas", lift=12, counter=False, glass=False, solo=True),
    "solo_stimme": dict(drums="thin", bed=0.6, lead="stimme", lift=0, counter=False, glass=False, solo=True),
    "r_stimme":   dict(drums="herz", bed=1.0, lead="stimme", lift=0, counter=False, glass=False, solo=False),
    "r_orgel":    dict(drums="herz", bed=0.7, lead="orgel", lift=-12, counter=False, glass=False, solo=True),
    "r_harfe":    dict(drums="herz", bed=0.7, lead="harfe", lift=12, counter=False, glass=False, solo=True),
    "r_glas":     dict(drums="herz", bed=0.7, lead="glas", lift=12, counter=False, glass=False, solo=True),
}

# Schlagwerk-Muster je Stil (Schritte der 16tel in einem Takt). call = Frage-Takt, ans = Antwort-Takt
STYLES = {
    "c":    dict(kit="c", call_k=[0, 3, 6], call_s=[4, 12], call_g=[7], ans_k=[0, 7], ans_s=[4, 12], ans_g=[15], hat=16),
    "a100": dict(kit="a", call_k=[0, 6], call_s=[4, 12], call_g=[], ans_k=[0, 10], ans_s=[4, 12], ans_g=[], hat=8),
    "a116": dict(kit="a", call_k=[0, 3, 6], call_s=[4, 12], call_g=[7], ans_k=[0, 7, 10], ans_s=[4, 12], ans_g=[], hat=8),
    "ruhig": dict(kit="c", call_k=[], call_s=[], call_g=[], ans_k=[], ans_s=[], ans_g=[], hat=0),
}

# Melodie-Verlauf (Startton-Index je Zweiertakt-Gruppe, wird ueber die Gruppen wiederholt)
CONTOUR_C = [3, 3, 4, 2, 4, 4, 5, 3, 3, 4, 5, 4, 2, 3, 4, 3]
CONTOUR_A = [3, 4, 3, 2, 4, 5, 4, 3, 3, 3, 4, 2]
CONTOUR_R = [3, 2, 3, 1, 4, 3, 2, 2]

PIECES = {
    "kampf-a100": dict(name="schwerer-marsch", bpm=100, style="a100", contour=CONTOUR_A, bars=24, drum_db=-5.0, target=-24.0, motif="fast",
                       form=[(4, "tutti"), (4, "solo_orgel"), (4, "tutti_hoch"), (4, "solo_harfe"), (4, "solo_stimme"), (4, "tutti_hoch")]),
    "kampf-a116": dict(name="schwerer-marsch", bpm=116, style="a116", contour=CONTOUR_A, bars=24, drum_db=-5.0, target=-24.0, motif="fast",
                       form=[(4, "tutti"), (4, "solo_orgel"), (4, "tutti_hoch"), (4, "solo_harfe"), (4, "solo_stimme"), (4, "tutti_hoch")]),
    "kampf-c2": dict(name="gebrochener-schlag-2", bpm=140, style="c", contour=CONTOUR_C, bars=32, drum_db=-7.0, target=-24.0, motif="fast",
                     form=[(6, "tutti"), (4, "solo_harfe"), (6, "tutti_hoch"), (4, "solo_glas"), (4, "tutti"), (4, "solo_orgel"), (4, "tutti_hoch")]),
    "ruhig-c": dict(name="ruhiges-stueck", bpm=70, style="ruhig", contour=CONTOUR_R, bars=16, drum_db=-5.0, target=-26.0, motif="slow",
                    form=[(4, "r_stimme"), (4, "r_orgel"), (4, "r_harfe"), (2, "r_glas"), (2, "r_stimme")]),
}

# Pegel der Schichten (dB, nach Normierung auf Spitze 1)
# Pegelpruefung der ersten Fassung: Melodie lag 12 dB unter dem Bett (RMS), Bett -7,8 dBFS gegen Stimme -19,7. Deshalb die
# Melodie-Schichten angehoben; Bett, Bass und Schlagwerk bleiben, damit der Beat-Pegel gegen das Bett wie geplant ist.
LAYER_DB = dict(bed=0.0, bell=-9.0, stimme=6.0, harfe=3.0, glas=2.0, orgel=3.0, bass=-5.0)
LAYER_PAN = dict(bed=0.0, bell=-0.25, stimme=-0.1, harfe=0.4, glas=-0.4, orgel=0.1, bass=0.0)


# --- Instrumente --------------------------------------------------------------------------------------------------

def stimme(m, dur, vel=1.0, seed=0):
    """Hohe Chorstimme: zwei leicht verstimmte Stimmquellen, Obertonreihe mit Formanten (um 650 Hz und 2,7 kHz), leises Vibrato."""
    rng = random.Random(seed * 131 + m)
    f = K.hz(m)
    n = n_of(dur + 0.4)
    nh = max(3, min(14, int(7000.0 / f)))
    amps = []
    for h in range(1, nh + 1):
        fh = f * h
        a = 1.0 / h
        a *= 1.0 + 2.2 * math.exp(-((fh - 650.0) / 300.0) ** 2) + 0.7 * math.exp(-((fh - 2700.0) / 450.0) ** 2)
        amps.append(a)
    out = [0.0] * n
    tw = 2.0 * math.pi
    for det in (-6.0, 6.0):
        fv = K.cents(f, det)
        vf = rng.uniform(5.0, 5.6)
        vp, ph = rng.uniform(0, 6.28), rng.random()
        k = fv * 0.003 / (tw * vf)
        w = tw * vf / SR
        for i in range(n):
            p = fv * i / SR + ph + k * (math.cos(vp) - math.cos(w * i + vp))
            x = tw * p
            s = 0.0
            for h, a in enumerate(amps, 1):
                s += a * math.sin(h * x)
            out[i] += s
    env = K.adsr(n, dur, 0.05, 0.35)
    return [v * e * 0.08 * vel for v, e in zip(out, env)]


def harfe(m, dur, vel=1.0, seed=0):
    """Gezupfter Ton: FM (Traeger : Modulator = 1 : 2) mit abklingendem Index, harte Kante, kein Gleiten."""
    f = K.hz(m)
    n = n_of(max(dur, 1.2))
    tw = 2.0 * math.pi
    out = [0.0] * n
    for i in range(n):
        t = i / SR
        idx = 0.25 + 2.2 * math.exp(-t / 0.09)
        env = math.exp(-t / 0.5) * min(1.0, t / 0.0015)
        out[i] = (math.sin(tw * f * t + idx * math.sin(tw * 2.0 * f * t)) + 0.3 * math.sin(tw * 3.0 * f * t) * math.exp(-t / 0.15)) * env
    return M._tail_fade([v * 0.3 * vel for v in out], 20.0)


def orgel(m, dur, vel=1.0, seed=0):
    return K.organ(m, dur, vel, regs=((1, 1.0), (2, 0.55), (3, 0.3), (4, 0.2), (6, 0.1)), attack=0.12, release=0.5, seed=seed)


def glas(m, dur, vel=1.0, seed=0):
    return K.bell(m, 3.0, vel, seed=seed)


VOICES = dict(stimme=stimme, harfe=harfe, orgel=orgel, glas=glas)


def render_notes(inst, notes, n, memo):
    """notes: (t, midi, dur, vel). Gleiche Toene werden nur einmal gerechnet."""
    buf = zeros(n)
    for t, m, d, v in notes:
        key = (inst, m, round(d, 2), round(v, 2))
        if key not in memo:
            memo[key] = VOICES[inst](m, d, v, 5)
        add_wrapped(buf, memo[key], n_of(t) % n, 1.0)
    return buf


# --- Partitur -----------------------------------------------------------------------------------------------------

def bar_modes(spec):
    out = []
    for nb, mode in spec["form"]:
        out += [mode] * nb
    assert len(out) == spec["bars"], (len(out), spec["bars"])
    return out


def chord_of(bar):
    return PROG[(bar // 2) % 4]


def melody_events(spec, modes):
    """Gibt {Instrument: [(t, midi, dur, vel)]} der fuehrenden Stimme, des Gegenspielers und der Glas-Akzente."""
    bar_s = 240.0 / spec["bpm"]
    st = bar_s / 16.0
    lead, counter, glass = {}, [], []
    slow = spec["motif"] == "slow"
    for p in range(spec["bars"] // 2):
        ch = PROG[p % 4]
        tones = ch["tones"]
        b = spec["contour"][p % len(spec["contour"])]
        end_of_section = (p % 4 == 3)
        for half in (0, 1):
            bar = 2 * p + half
            mode = MODES[modes[bar]]
            t0 = bar * bar_s
            if slow:
                steps, idx, lens = ([0, 8], [b, b + 2], [6, 6]) if half == 0 else ([0, 6, 10], [b + 2, b + 1, b], [4, 4, 6])
                if half == 1 and end_of_section:
                    lens = [4, 4, 12]
            else:
                if half == 0:
                    steps, idx, lens = [0, 3, 6], [b, b + 1, b + 2], [2, 2, 2]
                else:
                    steps, idx, lens = [8, 10, 12, 14], [b + 2, b + 1, b, b + 1], [2, 2, 2, 2]
                    if end_of_section:
                        steps, idx, lens = [8, 10, 12], [b + 2, b + 1, b], [2, 2, 8]
            inst = mode["lead"]
            for s, i, ln in zip(steps, idx, lens):
                m = tones[min(i, 7)] + mode["lift"]
                if inst == "stimme" and m > 86:
                    m -= 12
                d = ln * st * (0.95 if inst != "harfe" else 1.0)
                lead.setdefault(inst, []).append((t0 + s * st, m, d, 1.0 if s in (0, 8) else 0.85))
            if mode["counter"]:
                if half == 0:
                    cs, ci = [9, 11, 13, 15], [b, b + 1, b + 2, b + 1]
                else:
                    cs, ci = [1, 3, 5, 7], [b + 2, b + 1, b + 1, b]
                for s, i in zip(cs, ci):
                    counter.append((t0 + s * st, tones[min(i, 4)] + 12, 0.5, 0.55))
            if mode["glass"] and half == 0:
                glass.append((t0, tones[0] + 24, 3.0, 0.7))
                glass.append((t0 + 8 * st, tones[2] + 12, 3.0, 0.5))
    return lead, counter, glass


def drum_events(spec, modes):
    """(t, Name, Gewicht) fuer Schlagwerk und Hats, dazu Bass-Ereignisse. Frage- und Antwort-Takt teilen sich die Schritte."""
    bar_s = 240.0 / spec["bpm"]
    st = bar_s / 16.0
    sty = STYLES[spec["style"]]
    ev, hats, bass = [], [], []
    nb = spec["bars"]
    for bar in range(nb):
        mode = MODES[modes[bar]]["drums"]
        nxt = MODES[modes[(bar + 1) % nb]]["drums"]
        t0 = bar * bar_s
        half = bar % 2
        root = chord_of(bar)["root"]

        def kick(s, g):
            ev.append((t0 + s * st, "kick", g))
            bass.append((t0 + s * st, "sub%d" % root, g))
        if mode == "full":
            ks, ss, gs = (sty["call_k"], sty["call_s"], sty["call_g"]) if half == 0 else (sty["ans_k"], sty["ans_s"], sty["ans_g"])
            fill_heavy = (bar % 4 == 3) or nxt != "full"
            for s in ks:
                kick(s, 1.0 if s == 0 else 0.85)
            for s in ss:
                if fill_heavy and s == 12:
                    continue
                ev.append((t0 + s * st, "snare", 1.0))
            for s in gs:
                if not (fill_heavy and s >= 12):
                    ev.append((t0 + s * st, "ghost", 0.5))
            if sty["hat"]:
                step = 16 // sty["hat"]
                for s in range(0, 16, step):
                    if fill_heavy and s >= 12:
                        continue
                    hats.append((t0 + s * st, "hat", 0.55 if s % (2 * step) == 0 else 0.3))
            if half == 1:
                if fill_heavy:
                    for s, tm, g in ((12, 0, 0.8), (13, 1, 0.8), (14, 2, 0.9), (15, 3, 1.0)):
                        ev.append((t0 + s * st, "tom%d" % tm, g))
                else:
                    ev.append((t0 + 14 * st, "tom1", 0.6))
                    ev.append((t0 + 15 * st, "tom3", 0.7))
            elif fill_heavy:
                for s, g in ((12, 0.4), (13, 0.5), (14, 0.7), (15, 0.9)):
                    ev.append((t0 + s * st, "ghost", g))
        elif mode in ("thin", "pulse"):
            kick(0, 0.7 if mode == "thin" else 0.55)
            if mode == "thin":
                for s in range(0, 16, 4):
                    hats.append((t0 + s * st, "hat", 0.3))
            if mode == "pulse" and half == 1:
                kick(8, 0.4)
            if nxt == "full" and half == 1:                         # Rolle in den naechsten vollen Teil
                for s, g in ((12, 0.35), (13, 0.45), (14, 0.65), (15, 0.9)):
                    ev.append((t0 + s * st, "ghost", g))
        elif mode == "herz":
            bass.append((t0, "herz%d" % root, 0.8))
            bass.append((t0 + 6 * st, "herz%d" % root, 0.4))
    return ev, hats, bass


def samples_for(kit):
    if kit == "c":
        d = {"kick": M.kick(105.0, 41.2, 0.03, 0.22, 1.6, 0.4, 7),
             "snare": M.snare(210.0, 0.11, 600.0, 5200.0, 0.13, 0.8, 1.6, 8),
             "ghost": M.snare(210.0, 0.05, 700.0, 4500.0, 0.05, 0.8, 1.2, 9, dur=0.25),
             "hat": M.hat(0.018, 6000.0, 9500.0, 10, dur=0.1)}
    else:
        d = {"kick": M.kick(95.0, 41.2, 0.045, 0.30, 1.5, 0.35, 1),
             "snare": M.snare(175.0, 0.15, 450.0, 3800.0, 0.17, 0.6, 1.4, 2),
             "ghost": M.snare(175.0, 0.05, 500.0, 3500.0, 0.05, 0.6, 1.1, 3, dur=0.25),
             "hat": M.hat(0.035, 4800.0, 8500.0, 3)}
    for i, f in enumerate(TOM_HZ):
        d["tom%d" % i] = M.kick(f * 1.3, f, 0.04, 0.2, 1.2, 0.15, 20 + i, dur=0.7)
    for ch in PROG:
        d["sub%d" % ch["root"]] = M.sub(ch["root"], 0.22, 1.9)
        d["herz%d" % ch["root"]] = M.sub(ch["root"], 0.6, 1.6)
    return d


def bar_curve(values, bar_s, n):
    """Weiche Pegelkurve je Takt (Kosinus zwischen den Taktmitten, kreisfoermig)."""
    nb = len(values)
    out = [0.0] * n
    for i in range(n):
        x = i / SR / bar_s - 0.5
        b = math.floor(x)
        fr = x - b
        w = 0.5 - 0.5 * math.cos(math.pi * fr)
        out[i] = values[b % nb] * (1.0 - w) + values[(b + 1) % nb] * w
    return out


# --- Rendern ------------------------------------------------------------------------------------------------------

def rohbett(key, spec, cache):
    """Das teure Bett (Chor-Rohstimmen und tiefe Glocke), zwischengespeichert."""
    if cache and Path(cache).exists():
        return pickle.loads(Path(cache).read_bytes())
    bar = 240.0 / spec["bpm"]
    n = n_of(spec["bars"] * bar)
    notes = []
    for p in range(spec["bars"] // 2):
        for m in PROG[p % 4]["pad"]:
            notes.append((2 * p * bar, 2 * bar + 0.3, m, 0.9))
    choir_raw = render_loop(notes, lambda m, d, v, k: K.choir_raw(m, d, v, attack=1.6, release=1.8, seed=k), n)
    bell_notes = [(0.0, 8.0, 40, 0.6), (spec["bars"] // 2 * bar, 8.0, 45, 0.5)]
    bell = render_loop(bell_notes, lambda m, d, v, k: K.bell(m, max(d, 7.0), v, seed=k), n)
    raw = dict(n=n, choir=choir_raw, bell=bell)
    if cache:
        Path(cache).write_bytes(pickle.dumps(raw))
    return raw


def layers(key, spec, raw):
    """Alle Schichten als Mono-Listen (Laenge n), noch ohne Pegel, plus die Takt-Modi."""
    n = raw["n"]
    bar_s = 240.0 / spec["bpm"]
    modes = bar_modes(spec)
    memo = {}
    lead, counter, glass = melody_events(spec, modes)
    L = {}
    pad = 4.0
    choir = choir_post(raw["choir"][-n_of(pad):] + raw["choir"], (0.3, 0.15, 0.06), 0.5, pad)
    curve = bar_curve([MODES[m]["bed"] for m in modes], bar_s, n)
    L["bed"] = [a * c for a, c in zip(choir, curve)]
    L["bell"] = [a * c for a, c in zip(raw["bell"], curve)]
    for inst, notes in lead.items():
        L[inst] = render_notes(inst, notes, n, memo)
    if counter:
        L["harfe"] = [a + b for a, b in zip(L.get("harfe", zeros(n)), render_notes("harfe", counter, n, memo))]
    if glass:
        L["glas"] = [a + b for a, b in zip(L.get("glas", zeros(n)), render_notes("glas", glass, n, memo))]
    smp = samples_for(STYLES[spec["style"]]["kit"])
    ev, hats, bass = drum_events(spec, modes)
    gains = {"kick": 1.0, "snare": 0.8, "ghost": 0.8, "hat": 0.22}
    for i in range(4):
        gains["tom%d" % i] = 0.8
    rng_seed = sum(map(ord, key))
    ev = [(t, nm, g * gains[nm]) for t, nm, g in ev]
    hats = [(t, nm, g * gains[nm]) for t, nm, g in hats]
    L["drums"] = M.hits(n, ev, smp, 100 + rng_seed, 1.5)
    L["hats"] = M.hits(n, hats, smp, 200 + rng_seed, 1.5)
    L["bass"] = M.hits(n, bass, smp, 300 + rng_seed, 0.0)
    return L, modes, lead, n


def rms_db(x):
    return 10.0 * math.log10(max(1e-20, sum(v * v for v in x) / max(1, len(x))))


def mischen(key, spec, raw):
    L, modes, lead, n = layers(key, spec, raw)
    left, right = zeros(n), zeros(n)
    d_l, d_r = zeros(n), zeros(n)
    delay = n_of(0.013)
    report = []

    def put(name, x, db, p, haas=False):
        if max((abs(v) for v in x), default=0.0) < 1e-9:
            return
        g = lin(db)
        y = [v * g for v in normalize(x, 1.0)]
        report.append((name, db, rms_db(y), max(abs(v) for v in y)))
        l, r = pan(y, p)
        if haas:
            r = [r[(i - delay) % n] for i in range(n)]
        for i in range(n):
            left[i] += l[i]
            right[i] += r[i]
    put("Bett (Chor)", L["bed"], LAYER_DB["bed"], 0.0, haas=True)
    put("tiefe Glocke", L["bell"], LAYER_DB["bell"], LAYER_PAN["bell"])
    for inst in ("stimme", "harfe", "glas", "orgel"):
        if inst in L:
            put(inst, L[inst], LAYER_DB[inst], LAYER_PAN[inst])
    put("Bass", L["bass"], LAYER_DB["bass"], 0.0)
    both = [a + b for a, b in zip(L["drums"], L["hats"])]
    ref = max(abs(v) for v in both)
    if ref > 1e-9:
        g = lin(spec["drum_db"]) / ref
        dl, dr = pan([v * g for v in L["drums"]], 0.0)
        hl, hr = pan([v * g for v in L["hats"]], 0.3)
        for i in range(n):
            d_l[i] += dl[i] + hl[i]
            d_r[i] += dr[i] + hr[i]
        report.append(("Schlagwerk+Hats", spec["drum_db"], rms_db([a + b for a, b in zip(d_l, d_r)]) - 3.0, ref * g))
    rev = dict(K.REVERB)
    rev.pop("seed")
    wet_l = fold(reverb([a * K.SEND + b * DRUM_SEND for a, b in zip(left, d_l)], tail=TAIL, seed=6, **rev), n)
    wet_r = fold(reverb([a * K.SEND + b * DRUM_SEND for a, b in zip(right, d_r)], tail=TAIL, seed=7, **rev), n)
    full = [[a + dl + K.WET * w for a, dl, w in zip(left, d_l, wet_l)],
            [a + dr + K.WET * w for a, dr, w in zip(right, d_r, wet_r)]]
    pad8 = n_of(8.0)
    full = [hp1(c[-pad8:] + c, 20.0)[pad8:] for c in full]
    return full, report, modes


def bauen(key, cache):
    spec = PIECES[key]
    raw = rohbett(key, spec, cache)
    full, report, modes = mischen(key, spec, raw)
    peak = max(max(abs(v) for v in c) for c in full)
    sc = lin(K.PEAK_DB) / peak
    full = [[v * sc for v in c] for c in full]
    out = AMB.ps1_loop(full)
    n = raw["n"]
    mean_db = 10.0 * math.log10(sum(v * v for c in out for v in c) / (2 * n))
    pk = max(max(abs(v) for v in c) for c in out)
    g = min(lin(spec["target"] - mean_db), lin(PEAK_LIMIT_DB) / pk)
    res = [[v * g for v in c] for c in out]
    return res, report, modes, spec


def naht(chans):
    parts = []
    for c in chans:
        n = len(c)
        d = sorted(abs(c[i] - c[i - 1]) for i in range(1, n))
        p999 = d[int(0.999 * (len(d) - 1))]
        jump = abs(c[0] - c[-1])
        parts.append(f"{jump:.5f} <= {p999:.5f} {'ok' if jump <= p999 else 'NICHT ok'}")
    return "; ".join(parts)


def ogg(wav, path):
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", str(wav), "-c:a", "libvorbis", "-q:a", "5",
                    "-map_metadata", "-1", "-fflags", "+bitexact", "-flags:a", "+bitexact", str(path)], check=True)


def aufbau(out, key, spec, report, modes, name, sha, seam):
    bar_s = 240.0 / spec["bpm"]
    lines = [f"## {name}", "",
             f"{spec['bpm']} BPM, 4/4, {spec['bars']} Takte = {spec['bars'] * bar_s:.1f} s, Stil `{spec['style']}`.", "",
             "| Takte | Zeit | Modus | fuehrendes Instrument | Schlagwerk | Bett |", "|---|---|---|---|---|---|"]
    b = 0
    for nb, mode in spec["form"]:
        m = MODES[mode]
        lines.append(f"| {b + 1}-{b + nb} | {b * bar_s:.1f}-{(b + nb) * bar_s:.1f} s | {mode}{' (Solo)' if m['solo'] else ''} | {m['lead']} | {m['drums']} | {m['bed']:.2f} |")
        b += nb
    lines += ["", "Pegel der Schichten vor der PS1-Kette (Faktor in dB, RMS und Spitze nach dem Faktor, dBFS-Skala der Mischung vor Skalierung):", "",
              "| Schicht | Faktor | RMS | Spitze |", "|---|---|---|---|"]
    for nm, db, r, pk in report:
        lines.append(f"| {nm} | {db:+.1f} dB | {r:.1f} dB | {20 * math.log10(max(pk, 1e-9)):.1f} dB |")
    lines += ["", f"WAV: SHA-256 `{sha}`, Naht der WAV: {seam}", ""]
    (out / f"aufbau-{key}.md").write_text("\n".join(lines), encoding="utf-8")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--aus", required=True)
    ap.add_argument("--nur", choices=sorted(PIECES))
    a = ap.parse_args()
    out = Path(a.aus)
    out.mkdir(parents=True, exist_ok=True)
    cache = os.environ.get("SILVERASH_MUSIK_CACHE")
    for key, spec in PIECES.items():
        if a.nur and a.nur != key:
            continue
        c = Path(cache) / f"b907r2-{key}.pkl" if cache else None
        res, report, modes, spec = bauen(key, c)
        name = f"{key}-{spec['name']}-{spec['bpm']}bpm"
        wav = out / (name + ".wav")
        write_wav(wav, res)
        sha = hashlib.sha256(wav.read_bytes()).hexdigest()
        seam = naht(res)
        ogg(wav, out / (name + ".ogg"))
        wav.unlink()
        aufbau(out, key, spec, report, modes, name, sha, seam)
        (out / "wav.sha256").open("a", encoding="utf-8").write(f"{sha}  {name}.wav\n")
        print(name, sha[:12], seam, flush=True)
        for r in report:
            print("  %-18s %+5.1f dB  rms %6.1f  peak %6.1f" % (r[0], r[1], r[2], 20 * math.log10(max(r[3], 1e-9))), flush=True)


if __name__ == "__main__":
    main()
