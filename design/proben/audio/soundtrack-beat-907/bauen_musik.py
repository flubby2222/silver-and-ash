"""Hoerprobe Soundtrack mit Beat (Issue #907) - Kampfmusik in drei Fassungen und die ruhige Lage dazu.

Aufruf:
  python bauen_musik.py --aus <ordner> [--nur a|b|c] [--ruhig a|b|c|keine]

Grundlage ist die Stimmung von musik-katakomben.ogg (musik_erzeugen.py): e-Moll, Chor-Pad (Vokal u), tiefe Glocke, ein Hall,
eine PS1-Kette; die Akkordfolge ist die der Katakomben (Em, Em/C, Em/A, Fis-Dreiklang), nur auf Takte statt Schlaege gelegt.
Neu ist die Beat-Schicht (Schlagwerk und rhythmischer Bass aus Synthese, Python-Standardbibliothek).

  a  "Schwerer Takt"      84 BPM, 4/4, 16 Takte = 45,7 s. Halbzeit: lange tiefe Bassdrum, ein dumpfer Fellschlag auf der 3,
                           dunkle Rauschhats; Bass: ein langer Subton je Takt (gehoert zur ruhigen Lage).
  b  "Eisen-Marsch"       110 BPM, 4/4, 24 Takte = 52,4 s. Vier Schlaege auf der Bassdrum, Eisenschlag (unharmonisches Metall)
                           statt Snare auf 2 und 4, Hats auf dem Gegenschlag; Bass: Basspuls aus Achteln (Klang wie
                           musik-boss.ogg, Hoerprobe #548).
  c  "Gebrochener Schlag"  140 BPM, 4/4, 28 Takte = 48,0 s. Zweiteiliger Breakbeat: gebrochene Bassdrum, straffe Snare auf 2 und 4
                           mit Geisterschlaegen, leise 16tel-Ticks; Bass: kurze Sub-Stoesse im Muster der Bassdrum.

Die ruhige Lage ("ruhig") ist dieselbe Mischung ohne Beat-Schicht: gleicher Chor, gleiche Glocke (und bei a der Subton),
mit demselben Verstaerkungsfaktor wie die Kampffassung. Eine "uebergang"-Datei blendet am Takt den Beat ein und wieder aus.

Schleife: alle Ereignisse und der Hallschwanz laufen kreisfoermig (musik_erzeugen.render_loop, fold); die PS1-Kette bekommt
vorne das Ende und hinten den Anfang (ambiente_hp3.ps1_loop). Zwei Laeufe ergeben byte-gleiche WAV-Dateien.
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

import ambiente_hp3 as AMB  # noqa: E402
import musik_boss_haendler as BH  # noqa: E402
import musik_klang as K  # noqa: E402
from musik_erzeugen import TAIL, choir_post, fold, pan, render_loop  # noqa: E402
from synth import SR, add_wrapped, hp1, lin, n_of, normalize, reverb, svf, white, write_wav, zeros  # noqa: E402

PEAK_LIMIT_DB = -1.5      # Spitze der Datei (Rahmen der Bible: hoechstens -1 dBFS)
TARGET_MEAN_DB = -24.0    # Mittel wie musik-katakomben.ogg (Massstab aus Issue #427); gilt fuer die Kampffassung
DRUM_SEND = 0.10          # Anteil des Schlagwerks im Hall (die Musik geht mit K.SEND = 0,5 hinein)

# Akkorde der Katakomben (musik_erzeugen.KATA_CHORDS): Noten und Basston
CHORDS = [[40, 47, 52, 55], [40, 48, 52, 55], [40, 48, 52, 57], [42, 47, 50, 54]]
ROOTS = [40, 40, 40, 42]


# --- Schlagwerk-Klaenge (je einmal gerechnet, dann als Liste zwischengespeichert) -------------------------

def _tail_fade(x, ms=8.0):
    n = len(x)
    k = max(1, int(SR * ms / 1000.0))
    for j in range(min(k, n)):
        x[n - 1 - j] *= 0.5 - 0.5 * math.cos(math.pi * j / k)
    return x


def kick(f0, f1, tau_pitch, tau, drive, click, seed, dur=None):
    """Bassdrum: Sinus, dessen Tonhoehe von f0 auf f1 faellt, Saettigung (tanh), kurzer Klick aus tiefem Rauschen."""
    dur = dur or tau * 6.0
    n = n_of(dur)
    out = [0.0] * n
    ph = 0.0
    nd = math.tanh(drive)
    for i in range(n):
        t = i / SR
        f = f1 + (f0 - f1) * math.exp(-t / tau_pitch)
        ph += f / SR
        a = min(1.0, t / 0.002) * math.exp(-t / tau)
        out[i] = math.tanh(drive * math.sin(2.0 * math.pi * ph) * a) / nd
    rng = random.Random(seed)
    cn = n_of(0.012)
    tick = svf(white(cn, rng), 1800.0, 0.7, "lp")
    for i in range(cn):
        out[i] += click * tick[i] * math.exp(-i / (0.003 * SR))
    return _tail_fade(out)


def snare(body_f, body_tau, lo, hi, noise_tau, mix_noise, drive, seed, dur=0.5):
    """Schlag: kurzer Sinuskoerper plus Rauschband (hp lo, lp hi) mit eigener Abklingzeit, leicht gesaettigt."""
    rng = random.Random(seed)
    n = n_of(dur)
    nz = svf(svf(white(n, rng), lo, 0.707, "hp"), hi, 0.707, "lp")
    out = [0.0] * n
    ph = 0.0
    for i in range(n):
        t = i / SR
        f = body_f * (1.0 + 0.5 * math.exp(-t / 0.012))
        ph += f / SR
        a = min(1.0, t / 0.001)
        s = math.sin(2.0 * math.pi * ph) * math.exp(-t / body_tau) + mix_noise * nz[i] * math.exp(-t / noise_tau)
        out[i] = math.tanh(drive * a * s)
    return _tail_fade(out)


def hat(tau, lo, hi, seed, dur=0.2):
    """Hi-Hat: Rauschband (lo..hi), sehr schneller Abfall."""
    rng = random.Random(seed)
    n = n_of(dur)
    nz = svf(svf(white(n, rng), lo, 0.707, "hp"), hi, 0.707, "lp")
    out = [nz[i] * min(1.0, i / (0.0008 * SR)) * math.exp(-i / (tau * SR)) for i in range(n)]
    return _tail_fade(out)


CLANK = ((1.000, 1.00, 0.16), (1.483, 0.70, 0.12), (1.932, 0.55, 0.10), (2.546, 0.40, 0.07), (2.917, 0.30, 0.05), (4.167, 0.18, 0.03))


def clank(f, scale_tau, drive, seed, dur=0.6):
    """Eisenschlag: unharmonische Teiltoene (Verhaeltnisse eines Metallstuecks), kurzer Rauschklick, gesaettigt."""
    rng = random.Random(seed)
    n = n_of(dur)
    out = [0.0] * n
    for ratio, amp, tau in CLANK:
        w = 2.0 * math.pi * f * ratio / SR
        p0 = rng.uniform(0, 6.28)
        d = 1.0 / (tau * scale_tau * SR)
        for i in range(n):
            e = math.exp(-i * d)
            if e < 1e-4:
                break
            out[i] += amp * e * math.sin(w * i + p0)
    cn = n_of(0.02)
    tick = svf(white(cn, rng), 2400.0, 1.5, "bp")
    for i in range(cn):
        out[i] += 0.9 * tick[i] * math.exp(-i / (0.004 * SR))
    for i in range(n):
        out[i] = math.tanh(drive * out[i] * min(1.0, i / (0.001 * SR)))
    return _tail_fade(out)


def sub(m, tau, drive=1.6, dur=None):
    """Subton: Sinus mit leiser zweiter Stufe, saettigt (damit der Ton auch ueber kleine Lautsprecher Obertoene hat)."""
    f = K.hz(m)
    dur = dur or tau * 5.0
    n = n_of(dur)
    out = [0.0] * n
    w = 2.0 * math.pi * f / SR
    for i in range(n):
        t = i / SR
        a = min(1.0, t / 0.012) * math.exp(-t / tau)
        out[i] = math.tanh(drive * (math.sin(w * i) + 0.25 * math.sin(2 * w * i)) * a)
    return _tail_fade(out, 12.0)


# --- Gemeinsames Muster-Geruest -------------------------------------------------------------------------------

def hits(n, events, samples, rng_seed, jitter_ms=0.0):
    """events: (Zeit s, Klangname, Gewicht). Fuegt kreisfoermig ein; jitter_ms verschiebt zufaellig (fester Seed)."""
    rng = random.Random(rng_seed)
    buf = zeros(n)
    for t, name, g in events:
        if jitter_ms:
            t += rng.uniform(-jitter_ms, jitter_ms) / 1000.0
        add_wrapped(buf, samples[name], n_of(max(0.0, t)) % n, g)
    return buf


def bars_plan(plan):
    """plan: [(Akkordnummer, Takte)] -> Liste (Starttakt, Takte, Akkord)."""
    out, t = [], 0
    for ch, nb in plan:
        out.append((t, nb, ch))
        t += nb
    return out


def rhythm_a(bar, plan, nbars):
    """84 BPM Halbzeit. 16tel-Raster, step = bar/16."""
    step = bar / 16.0
    ev = []
    for b in range(nbars):
        t0 = b * bar
        intro = b < 4                      # Takt 0-3: nur Bassdrum und Hats, der Fellschlag kommt ab Takt 4
        last = (b % 8 == 7)
        ks = [0, 6, 10] if (b % 4) != 3 else [0, 3, 6, 10, 14]
        for s in ks:
            ev.append((t0 + s * step, "kick", 1.0 if s == 0 else 0.8))
        if not intro:
            ev.append((t0 + 8 * step, "snare", 1.0))
            if b % 2 == 1:
                ev.append((t0 + 15 * step, "snare", 0.25))
        for s in range(0, 16, 2):
            ev.append((t0 + s * step, "hat", 0.55 if s % 4 == 0 else 0.35))
        if last:                           # Rolle am Ende von 8 Takten
            for s, g in ((12, 0.35), (13, 0.45), (14, 0.6), (15, 0.8)):
                ev.append((t0 + s * step, "hat", g))
    return ev


def rhythm_b(bar, plan, nbars):
    """110 BPM, vier auf den Boden, Eisenschlag auf 2 und 4, Hats auf dem Gegenschlag."""
    step = bar / 16.0
    ev = []
    for b in range(nbars):
        t0 = b * bar
        brk = (b % 8 == 7)
        for s in (0, 4, 8, 12):
            if brk and s == 12:
                continue                   # Luecke vor jedem 8. Takt
            ev.append((t0 + s * step, "kick", 1.0 if s == 0 else 0.85))
        if b >= 4:
            for s in (4, 12):
                if brk and s == 12:
                    ev.append((t0 + 11 * step, "clank", 0.9))
                    ev.append((t0 + 13 * step, "clank", 0.6))
                    continue
                ev.append((t0 + s * step, "clank", 1.0))
        if b >= 8:
            for s in (2, 6, 10, 14):
                ev.append((t0 + s * step, "hat", 0.5))
    return ev


def rhythm_c(bar, plan, nbars):
    """140 BPM, zweiteiliger Breakbeat mit Geisterschlaegen."""
    step = bar / 16.0
    ev = []
    for b in range(nbars):
        t0 = b * bar
        fill = (b % 4 == 3)
        for s in (0, 10):
            ev.append((t0 + s * step, "kick", 1.0 if s == 0 else 0.85))
        if fill:
            ev.append((t0 + 7 * step, "kick", 0.7))
        if b >= 2:
            for s in (4, 12):
                ev.append((t0 + s * step, "snare", 1.0))
            ev.append((t0 + 7 * step, "ghost", 0.5))
            ev.append((t0 + 15 * step, "ghost", 0.6 if fill else 0.4))
            if fill:
                for s, g in ((13, 0.5), (14, 0.7)):
                    ev.append((t0 + s * step, "ghost", g))
        if b >= 6:
            for s in range(16):
                ev.append((t0 + s * step, "hat", 0.55 if s % 2 == 0 else 0.28))
    return ev


def bass_a(bar, plan, nbars):
    """Ein Subton je Takt auf der Eins (gehoert zur ruhigen Lage)."""
    ev = []
    for start, nb, ch in plan:
        for b in range(start, start + nb):
            ev.append((b * bar, "sub", 1.0))
    return ev


def bass_b(bar, plan, nbars):
    """Basspuls aus Achteln (Klang und Betonung wie musik-boss.ogg)."""
    acc = [1.0, 0.5, 0.7, 0.5, 0.9, 0.5, 0.7, 0.5]
    ev = []
    for start, nb, ch in plan:
        for b in range(start, start + nb):
            for i, a in enumerate(acc):
                ev.append((b * bar + i * bar / 8.0, "pulse%d" % ch, a))
    return ev


def bass_c(bar, plan, nbars):
    """Kurze Sub-Stoesse im Muster der Bassdrum (Takt-Schritte 0, 3, 10), Quinte auf 10."""
    step = bar / 16.0
    ev = []
    for start, nb, ch in plan:
        for b in range(start, start + nb):
            ev.append((b * bar, "stossA%d" % ch, 1.0))
            ev.append((b * bar + 3 * step, "stossA%d" % ch, 0.6))
            ev.append((b * bar + 10 * step, "stossB%d" % ch, 0.9))
    return ev


def samples_for(key):
    """Klangbibliothek je Fassung."""
    if key == "a":
        return {"kick": kick(95.0, 38.0, 0.045, 0.34, 1.5, 0.35, 1),
                "snare": snare(165.0, 0.17, 400.0, 3500.0, 0.2, 0.55, 1.3, 2),
                "hat": hat(0.045, 4500.0, 8000.0, 3),
                "sub": sub(28, 1.1, 1.8)}
    if key == "b":
        d = {"kick": kick(150.0, 48.0, 0.025, 0.17, 1.8, 0.7, 4),
             "clank": clank(470.0, 1.0, 1.4, 5),
             "hat": hat(0.03, 5500.0, 9000.0, 6)}
        for ch, r in enumerate(ROOTS):
            d["pulse%d" % ch] = BH.pulse(r, 0.5, 1.0, 0)
        return d
    d = {"kick": kick(125.0, 52.0, 0.03, 0.24, 1.6, 0.5, 7),
         "snare": snare(210.0, 0.11, 600.0, 5200.0, 0.13, 0.8, 1.6, 8),
         "ghost": snare(210.0, 0.05, 700.0, 4500.0, 0.05, 0.8, 1.2, 9, dur=0.25),
         "hat": hat(0.018, 6000.0, 9500.0, 10, dur=0.1)}
    for ch, r in enumerate(ROOTS):
        d["stossA%d" % ch] = sub(r - 12, 0.22, 1.9)
        d["stossB%d" % ch] = sub(r - 12 + 7, 0.2, 1.9)
    return d


VERSIONS = {
    "a": dict(name="schwerer-takt", bpm=84, bars=16, plan=[(0, 4), (1, 4), (2, 4), (3, 4)],
              rhythm=rhythm_a, bass=bass_a, bass_in_bed=True,
              mix=dict(bell=-9.0, choir=0.0, bass=-5.0, drums=-5.0), bell_at=[(0, 40, 0.6), (8, 45, 0.5)],
              jitter=3.0, pans=dict(hat=0.25), formant=(0.3, 0.15, 0.06), low=0.5),
    "b": dict(name="eisen-marsch", bpm=110, bars=24, plan=[(0, 4), (1, 4), (0, 4), (2, 4), (1, 4), (3, 4)],
              rhythm=rhythm_b, bass=bass_b, bass_in_bed=False,
              mix=dict(bell=-10.0, choir=-1.0, bass=-5.0, drums=-5.5), bell_at=[(0, 40, 0.6), (12, 45, 0.5)],
              jitter=2.0, pans=dict(hat=0.3), formant=(0.3, 0.15, 0.06), low=0.5),
    "c": dict(name="gebrochener-schlag", bpm=140, bars=28, plan=[(0, 8), (1, 4), (2, 4), (0, 8), (3, 4)],
              rhythm=rhythm_c, bass=bass_c, bass_in_bed=False,
              mix=dict(bell=-10.0, choir=-1.0, bass=-5.0, drums=-5.0), bell_at=[(0, 40, 0.6), (14, 45, 0.5)],
              jitter=2.5, pans=dict(hat=0.3), formant=(0.3, 0.15, 0.06), low=0.5),
}


# --- Spuren rendern ---------------------------------------------------------------------------------------------

def rohspuren(key, cache):
    spec = VERSIONS[key]
    if cache and Path(cache).exists():
        return pickle.loads(Path(cache).read_bytes())
    bar = 240.0 / spec["bpm"]
    n = n_of(spec["bars"] * bar)
    plan = bars_plan(spec["plan"])
    choir_notes = []
    for start, nb, ch in plan:
        for m in CHORDS[ch]:
            choir_notes.append((start * bar, nb * bar + 0.3, m, 0.9))
    choir_raw = render_loop(choir_notes, lambda m, d, v, k: K.choir_raw(m, d, v, attack=1.6, release=1.8, seed=k), n)
    bell_notes = [(b * bar, 8.0, m, v) for b, m, v in spec["bell_at"]]
    bell = render_loop(bell_notes, lambda m, d, v, k: K.bell(m, max(d, 7.0), v, seed=k), n)
    raw = dict(n=n, choir=choir_raw, bell=bell)
    if cache:
        Path(cache).write_bytes(pickle.dumps(raw))
    return raw


def schlagwerk(key, n):
    """Gibt (Bass, Schlagwerk als Liste mono, Hats getrennt fuer die Lage) zurueck; jeweils Listen der Laenge n."""
    spec = VERSIONS[key]
    bar = 240.0 / spec["bpm"]
    plan = bars_plan(spec["plan"])
    smp = samples_for(key)
    ev = spec["rhythm"](bar, plan, spec["bars"])
    gains = {"kick": 1.0, "snare": 0.8, "ghost": 0.8, "clank": 0.75, "hat": 0.22}
    ev = [(t, nm, g * gains[nm]) for t, nm, g in ev]
    hat_ev = [e for e in ev if e[1] == "hat"]
    rest = [e for e in ev if e[1] != "hat"]
    drums = hits(n, rest, smp, 100 + ord(key), spec["jitter"])
    hats = hits(n, hat_ev, smp, 200 + ord(key), spec["jitter"])
    bass = hits(n, spec["bass"](bar, plan, spec["bars"]), smp, 300 + ord(key), 0.0)
    return bass, drums, hats


def mischen_stereo(key, raw, mit_beat):
    """Gibt die Mischung vor der PS1-Kette (zwei Kanaele, Hall, Gleichanteil entfernt, noch nicht pegelgleich) zurueck."""
    spec = VERSIONS[key]
    n = raw["n"]
    pad = 4.0
    choir = choir_post(raw["choir"][-n_of(pad):] + raw["choir"], spec["formant"], spec["low"], pad)
    bass, drums, hats = schlagwerk(key, n)
    mix = spec["mix"]
    left, right = zeros(n), zeros(n)
    d_l, d_r = zeros(n), zeros(n)          # Schlagwerk (kommt nur zum Teil in den Hall)
    delay = n_of(0.013)

    def put(x, db, p, dst, haas=False):
        g = lin(db)
        l, r = pan([v * g for v in normalize(x, 1.0)], p)
        if haas:
            r = [r[(i - delay) % n] for i in range(n)]
        for i in range(n):
            dst[0][i] += l[i]
            dst[1][i] += r[i]

    put(raw["bell"], mix["bell"], -0.25, (left, right))
    put(choir, mix["choir"], 0.0, (left, right), haas=True)
    if spec["bass_in_bed"] or mit_beat:
        put(bass, mix["bass"], 0.0, (left, right))
    if mit_beat:
        # Schlagwerk als eine Spur (Hats leiser, nach rechts gestellt); Verhaeltnis fest, Gesamtpegel nach "drums"
        both = [a + b for a, b in zip(drums, hats)]
        ref = max(abs(v) for v in both)
        g = lin(mix["drums"]) / ref
        l, r = pan([v * g for v in drums], 0.0)
        hl, hr = pan([v * g for v in hats], spec["pans"]["hat"])
        for i in range(n):
            d_l[i] += l[i] + hl[i]
            d_r[i] += r[i] + hr[i]
    rev = dict(K.REVERB)
    rev.pop("seed")
    wet_l = fold(reverb([a * K.SEND + b * DRUM_SEND for a, b in zip(left, d_l)], tail=TAIL, seed=6, **rev), n)
    wet_r = fold(reverb([a * K.SEND + b * DRUM_SEND for a, b in zip(right, d_r)], tail=TAIL, seed=7, **rev), n)
    full = [[a + dl + K.WET * w for a, dl, w in zip(left, d_l, wet_l)],
            [a + dr + K.WET * w for a, dr, w in zip(right, d_r, wet_r)]]
    pad8 = n_of(8.0)
    return [hp1(c[-pad8:] + c, 20.0)[pad8:] for c in full]


def bauen(key, cache, mit_ruhig):
    """Gibt (kampf, ruhig oder None, Kennzahlen) als WAV-Kanaele zurueck, beide mit demselben Faktor."""
    raw = rohspuren(key, cache)
    fight = mischen_stereo(key, raw, True)
    peak = max(max(abs(v) for v in c) for c in fight)
    sc = lin(K.PEAK_DB) / peak
    fight = [[v * sc for v in c] for c in fight]
    out_f = AMB.ps1_loop(fight)
    n = raw["n"]
    mean_db = 10.0 * math.log10(sum(v * v for c in out_f for v in c) / (2 * n))
    pk = max(max(abs(v) for v in c) for c in out_f)
    g = min(lin(TARGET_MEAN_DB - mean_db), lin(PEAK_LIMIT_DB) / pk)
    res = [[v * g for v in c] for c in out_f]
    calm = None
    if mit_ruhig:
        c = mischen_stereo(key, raw, False)
        c = [[v * sc for v in ch] for ch in c]
        calm = [[v * g for v in ch] for ch in AMB.ps1_loop(c)]
    return res, calm


def uebergang(key, calm, fight):
    """Beat setzt am Takt ein (ein Takt Einblenden vor Takt 4) und nach Takt 12 ueber zwei Takte wieder aus.
    Beide Mischungen enthalten dieselbe Unterlage; ausgeblendet wird nur, was sie unterscheidet."""
    spec = VERSIONS[key]
    bar = 240.0 / spec["bpm"]
    nb = spec["bars"]
    n = len(calm[0])
    in0, in1 = 3 * bar, 4 * bar
    out0, out1 = (nb - 4) * bar, (nb - 2) * bar

    def w(t):
        if t < in0 or t >= out1:
            return 0.0
        if t < in1:
            x = (t - in0) / (in1 - in0)
            return x * x * (3 - 2 * x)
        if t < out0:
            return 1.0
        x = (t - out0) / (out1 - out0)
        x = 1.0 - x
        return x * x * (3 - 2 * x)
    return [[ca[i] + w(i / SR) * (fi[i] - ca[i]) for i in range(n)] for ca, fi in zip(calm, fight)]


def ogg(wav, path):
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", str(wav), "-c:a", "libvorbis", "-q:a", "5",
                    "-map_metadata", "-1", "-fflags", "+bitexact", "-flags:a", "+bitexact", str(path)], check=True)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--aus", required=True)
    ap.add_argument("--nur", choices=sorted(VERSIONS))
    ap.add_argument("--ruhig", choices=sorted(VERSIONS) + ["keine"], default="a")
    a = ap.parse_args()
    out = Path(a.aus)
    out.mkdir(parents=True, exist_ok=True)
    cache = os.environ.get("SILVERASH_MUSIK_CACHE")
    for key, spec in VERSIONS.items():
        if a.nur and a.nur != key:
            continue
        c = Path(cache) / f"b907-{key}.pkl" if cache else None
        fight, calm = bauen(key, c, a.ruhig == key)
        base = f"kampf-{key}-{spec['name']}-{spec['bpm']}bpm"
        wavs = {base: fight}
        if calm is not None:
            wavs[f"ruhig-{key}-{spec['name']}-{spec['bpm']}bpm"] = calm
            wavs[f"uebergang-{key}-{spec['name']}-ruhig-beat-ruhig"] = uebergang(key, calm, fight)
        for name, chans in wavs.items():
            wav = out / (name + ".wav")
            write_wav(wav, chans)
            sha = hashlib.sha256(wav.read_bytes()).hexdigest()
            ogg(wav, out / (name + ".ogg"))
            wav.unlink()
            (out / "wav.sha256").open("a", encoding="utf-8").write(f"{sha}  {name}.wav\n")
            print(name, sha[:12], flush=True)


if __name__ == "__main__":
    main()
