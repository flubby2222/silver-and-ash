"""Hoerprobe Soundtrack mit Beat, Runde 3 (Issue #907): EIN kurzer Loop, kampf-r3-a. Ausgang ist der Klang der Runde 1 (Fassung c).

Aufruf:  python bauen_r3.py --aus <ordner> [--pegel]      (--pegel: nur die Pegel je Schicht vor dem Bauen ausgeben)
Umgebungsvariable SILVERASH_MUSIK_CACHE: Ordner fuer das zwischengespeicherte Chorbett (dauert sonst lange).

Aufbau (120 BPM, 4/4, 16 Takte = 32,0 s; ein Takt = 2,000 s, die Schleife schliesst ohne Rundung):
  Takt 0-1   Einleitung: nur das Chorbett (Em) und die tiefe Glocke, im Takt 1 setzt der Bass ein und eine Pauke fuehrt mit
             anschwellenden Schlaegen in Takt 2 hinein.
  Takt 2-3   Frage (Motiv), Takt 4-5 Antwort (Motiv leicht verandert, Schluss auf E). Die Motivtoene liegen auf den Schlaegen von
             Bassdrum (Schritt 0 und 10) und Snare (Schritt 4); am Ende jeder Phrase antwortet die Pauke.
  Takt 6-13  Gleiche Akkordfolge (Em/A, Em, Em/C, Em/A), Hats setzen ein, kein Motiv (Raum zum Hoeren).
  Takt 14-15 Wendung zur Dominante H-Dur (H, Fis, H, Dis): das Motiv beginnt noch einmal (E G Fis) und bleibt auf Fis (Quinte von H)
             stehen; Takt 15 endet mit einem Paukenwirbel. Der Neustart loest nach e-Moll auf.
Schichten: Bett (Chor + Glocke), Schlagwerk (Bassdrum, Pauke, Snare, Geisterschlaege, Hats), Bass (Sub-Stoesse, ohne Hall), Motiv
(Hochstimme, streng harmonische Teiltoene). Jeder Klang aus Anschlag, Koerper und Hoehen (Bauweise nach den Messungen in messwerte.md).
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
sys.path.insert(0, str(HERE))
sys.path.insert(0, str(ROOT / "tools" / "audio"))

import ambiente_hp3 as AMB  # noqa: E402
import bauen_musik as M  # noqa: E402
import musik_klang as K  # noqa: E402
from musik_erzeugen import TAIL, choir_post, fold, pan, render_loop  # noqa: E402
from synth import SR, add_wrapped, hp1, lin, n_of, normalize, reverb, svf, white, write_wav, zeros  # noqa: E402

BPM = 120
BAR = 240.0 / BPM            # 2,000 s
BARS = 16
STEP = BAR / 16.0
N = n_of(BARS * BAR)
PEAK_LIMIT_DB = -1.5
TARGET_MEAN_DB = -24.0
DRUM_SEND = 0.10
MOTIV_SEND = 0.5
MOTIV_NACH_KETTE = True       # Ergebnis der Messung in messwerte.md (PS1-Kette macht die Hochstimme rauh)

CHORDS = [[40, 47, 52, 55], [40, 48, 52, 55], [40, 48, 52, 57], [47, 54, 59, 63]]   # Em, Em/C, Em/A, H-Dur (Dominante)
ROOTS = [40, 40, 40, 47]
PLAN = [(0, 4), (1, 2), (2, 2), (0, 2), (1, 2), (2, 2), (3, 2)]                      # (Akkord, Takte), zusammen 16
FORMANT = (0.3, 0.15, 0.06)
LOW = 0.5

# Pegel der Schichten (gegen die Spitze 1,0 der Rohspur, wie Runde 1); Schlagwerk gegenueber Runde 1 c (-5 dB) um 2,5 dB leiser
MIX = dict(bell=-10.0, choir=-1.0, bass=-5.0, drums=-2.8, motiv=-6.0)
PANS = dict(bell=-0.25, drums=0.0, hat=0.3, motiv=0.15)

# Das Motiv (Hand gesetzt): (Takt, Schritt zu 1/16, MIDI, Laenge in Schritten, Anschlagstaerke).
# E5=76, G5=79, Fis5=78, D5=74, H4=71. Fuenf Toene je Phrase; Frage endet auf H (offen), Antwort auf E (geschlossen).
MOTIV = [
    (2, 0, 76, 4, 1.00), (2, 4, 79, 6, 0.90), (2, 10, 78, 6, 0.85), (3, 0, 76, 8, 0.90), (3, 10, 71, 6, 0.95),      # Frage
    (4, 0, 76, 4, 1.00), (4, 4, 79, 6, 0.90), (4, 10, 78, 6, 0.85), (5, 0, 74, 8, 0.90), (5, 10, 76, 22, 1.00),     # Antwort
    (14, 0, 76, 4, 0.95), (14, 4, 79, 6, 0.85), (14, 10, 78, 20, 0.90),                                               # Wendung
]


# --- Klaenge (Anschlag, Koerper, Hoehen), gemessen gegen die Vorlagen -----------------------------------------------

def _fade(x, ms=8.0):
    return M._tail_fade(x, ms)


def kick3(seed=21):
    """Bassdrum: Klick (Anschlag, tief gefiltert), Koerper (Sinus 120 -> 41,2 Hz, kurzer Abfall), Nachklang (Sinus auf E1, langsam)."""
    n = n_of(0.9)
    out = [0.0] * n
    ph = 0.0
    nd = math.tanh(1.5)
    for i in range(n):
        t = i / SR
        f = 41.2 + (120.0 - 41.2) * math.exp(-t / 0.022)
        ph += f / SR
        body = math.tanh(1.5 * math.sin(2 * math.pi * ph) * min(1.0, t / 0.002) * math.exp(-t / 0.06)) / nd
        tail = 0.30 * math.sin(2 * math.pi * 41.2 * t) * min(1.0, t / 0.006) * math.exp(-t / 0.11)
        out[i] = body + tail
    rng = random.Random(seed)
    cn = n_of(0.012)
    tick = svf(white(cn, rng), 900.0, 0.7, "lp")
    for i in range(cn):
        out[i] += 0.30 * tick[i] * math.exp(-i / (0.003 * SR))
    return _fade(out)


MEMBRAN = ((1.00, 1.00, 1.0), (1.82, 0.50, 0.8), (2.75, 0.63, 0.7), (3.66, 0.25, 0.55), (5.67, 0.07, 0.4))   # Frame Drum Large: Verhaeltnis, Pegel, Abfall


def tom3(m, seed):
    """Pauke/Rahmentrommel: Teiltoene eines Fells (1 : 1,82 : 2,75 : 3,66 : 5,67), zwei Stufen im Abfall (Anschlag ~9 ms, Koerper ~60 ms)."""
    f0 = K.hz(m)
    n = n_of(0.8)
    out = [0.0] * n
    rng = random.Random(seed)
    for ratio, amp, dec in MEMBRAN:
        ph0 = 0.0
        w = 2 * math.pi * f0 * ratio / SR
        ph = 0.0
        for i in range(n):
            t = i / SR
            ph += w * (1.0 + 0.08 * math.exp(-t / 0.03))
            env = (0.15 + 0.85 * math.exp(-t / 0.009)) * math.exp(-t / (0.09 * dec)) * min(1.0, t / 0.003)
            if env < 1e-4 and t > 0.1:
                break
            out[i] += amp * env * math.sin(ph + ph0)
    cn = n_of(0.01)
    tick = svf(white(cn, rng), 1200.0, 0.7, "lp")
    for i in range(cn):
        out[i] += 0.25 * tick[i] * math.exp(-i / (0.002 * SR))
    return _fade([math.tanh(1.2 * v) for v in out])


def snare3(body_f, tau_body, tau_hi, mix_hi, seed, dur=0.4):
    """Snare: Klick (Anschlag, Band um 3,5 kHz), Koerper (Sinus, faellt), Hoehen (Rauschband 1,6 bis 9 kHz mit eigenem Abfall)."""
    rng = random.Random(seed)
    n = n_of(dur)
    hi = svf(svf(white(n, rng), 1600.0, 0.707, "hp"), 9000.0, 0.707, "lp")
    ck = svf(white(n_of(0.01), rng), 3500.0, 1.2, "bp")
    out = [0.0] * n
    ph = 0.0
    for i in range(n):
        t = i / SR
        ph += body_f * (1.0 + 0.4 * math.exp(-t / 0.012)) / SR
        a = min(1.0, t / 0.0012)
        s = math.sin(2 * math.pi * ph) * math.exp(-t / tau_body) + mix_hi * hi[i] * math.exp(-t / tau_hi)
        if i < len(ck):
            s += 0.7 * ck[i] * math.exp(-i / (0.0025 * SR))
        out[i] = math.tanh(1.4 * a * s)
    return _fade(out)


def kit():
    d = {"kick": kick3(), "snare": snare3(190.0, 0.035, 0.045, 1.2, 22), "ghost": snare3(190.0, 0.02, 0.025, 0.9, 23, dur=0.2),
         "hat": M.hat(0.018, 6000.0, 9500.0, 10, dur=0.1),
         "tomE": tom3(40, 24),               # E2 (82,4 Hz)
         "tomB": tom3(35, 25)}               # H1 (61,7 Hz)
    for ch, r in enumerate(ROOTS):
        d["stossA%d" % ch] = M.sub(r - 12, 0.22, 1.9)
        d["stossB%d" % ch] = M.sub(r - 12 + 7, 0.2, 1.9)
    return d


def hohe_stimme(m, dur, vel=1.0, seed=0):
    """Hochstimme des Motivs: streng harmonische Teiltoene (ganzzahlige Vielfache, additiv, nur bis 9 kHz), reine Stimmung (gleichstufig,
    K.hz), kein Vibrato, keine Verstimmung, kein Gleiten. Drei Schichten:
    Anschlag (Teiltoene 1-8, Abfall 30 ms), Koerper (1-4, Anstieg 26 ms wie die Klaviatur-Vorlage, Abfall 0,5 s), Hoehen (5-9, 0,14 s)."""
    f = K.hz(m)
    rel = 0.35
    n = n_of(dur + rel)
    body = ((1, 1.0), (2, 0.40), (3, 0.20), (4, 0.08))
    out = [0.0] * n
    layers = []
    layers.append(([(k, 0.55 / k) for k in range(1, 9)], lambda t: min(1.0, t / 0.0015) * math.exp(-t / 0.030)))
    layers.append((list(body), lambda t: (0.5 - 0.5 * math.cos(math.pi * min(1.0, t / 0.026))) * math.exp(-t / 0.5)))
    layers.append(([(k, 0.07 * 5.0 / k) for k in range(5, 10) if f * k < 9000.0], lambda t: min(1.0, t / 0.008) * math.exp(-t / 0.14)))
    envr = [(1.0 if i / SR < dur else math.exp(-(i / SR - dur) / 0.09)) for i in range(n)]
    tw = 2 * math.pi
    for parts, fenv in layers:
        env = [fenv(i / SR) * envr[i] for i in range(n)]
        for k, a in parts:
            w = tw * f * k / SR
            for i in range(n):
                out[i] += a * env[i] * math.sin(w * i)
    fin = n_of(0.02)
    for j in range(min(fin, n)):
        out[n - 1 - j] *= 0.5 - 0.5 * math.cos(math.pi * j / fin)
    return [v * 0.35 * vel for v in out]


# --- Muster ---------------------------------------------------------------------------------------------------------

def drum_events():
    ev = []
    fills = {3, 5, 9, 13}
    for b in range(BARS):
        t0 = b * BAR
        if b == 0:
            continue
        if b == 1:
            for s, g in ((0, 0.35), (4, 0.5), (8, 0.65), (12, 0.8), (14, 0.9), (15, 1.0)):
                ev.append((t0 + s * STEP, "tomB", g))
            continue
        ev.append((t0, "kick", 1.0))
        if b != 15:
            ev.append((t0 + 10 * STEP, "kick", 0.85))
        if b != 15:
            for s in (4, 12):
                ev.append((t0 + s * STEP, "snare", 1.0))
        else:
            ev.append((t0 + 4 * STEP, "snare", 1.0))
        if b in fills:
            ev.append((t0 + 7 * STEP, "kick", 0.7))
            ev.append((t0 + 13 * STEP, "tomE", 0.6))
            ev.append((t0 + 14 * STEP, "tomE", 0.8))
        elif b != 15:
            ev.append((t0 + 7 * STEP, "ghost", 0.5))
            ev.append((t0 + 15 * STEP, "ghost", 0.4))
        if b == 15:
            for s, g in ((8, 0.5), (10, 0.6), (12, 0.7), (13, 0.8), (14, 0.9), (15, 1.0)):
                ev.append((t0 + s * STEP, "tomE", g))
        if 6 <= b <= 14:
            for s in range(16):
                ev.append((t0 + s * STEP, "hat", 0.55 if s % 2 == 0 else 0.28))
    return ev


def bass_events():
    ev = []
    t = 0
    for ch, nb in PLAN:
        for b in range(t, t + nb):
            if b == 0:
                ev.append((0.0, "stossA%d" % ch, 0.7))
                continue
            ev.append((b * BAR, "stossA%d" % ch, 1.0))
            if b != 1:
                ev.append((b * BAR + 3 * STEP, "stossA%d" % ch, 0.6))
            ev.append((b * BAR + 10 * STEP, "stossB%d" % ch, 0.9))
        t += nb
    return ev


def motiv_notes():
    return [((b * 16 + s) * STEP, l * STEP, m, v) for b, s, m, l, v in MOTIV]


# --- Spuren ---------------------------------------------------------------------------------------------------------

def bett_roh(cache):
    if cache and Path(cache).exists():
        return pickle.loads(Path(cache).read_bytes())
    choir_notes = []
    t = 0
    for ch, nb in PLAN:
        for m in CHORDS[ch]:
            choir_notes.append((t * BAR, nb * BAR + 0.3, m, 0.9))
        t += nb
    choir = render_loop(choir_notes, lambda m, d, v, k: K.choir_raw(m, d, v, attack=1.6, release=1.8, seed=k), N)
    bell_notes = [(b * BAR, 8.0, m, v) for b, m, v in ((0, 40, 0.6), (8, 45, 0.5), (14, 47, 0.5))]
    bell = render_loop(bell_notes, lambda m, d, v, k: K.bell(m, max(d, 7.0), v, seed=k), N)
    raw = dict(choir=choir, bell=bell)
    if cache:
        Path(cache).write_bytes(pickle.dumps(raw))
    return raw


def hits(events, smp, seed, jitter_ms):
    rng = random.Random(seed)
    buf = zeros(N)
    for t, name, g in events:
        if jitter_ms:
            t += rng.uniform(-jitter_ms, jitter_ms) / 1000.0
        add_wrapped(buf, smp[name], n_of(max(0.0, t)) % N, g)
    return buf


def rohschichten(cache):
    """Mono-Rohspuren: bell, choir (geformt), bass, drums, hats, motiv; ausserdem die Beschreibung der Schlagwerk-Gewichte."""
    raw = bett_roh(cache)
    pad = 4.0
    choir = choir_post(raw["choir"][-n_of(pad):] + raw["choir"], FORMANT, LOW, pad)
    smp = kit()
    gains = {"kick": 1.0, "snare": 0.8, "ghost": 0.8, "tomE": 0.9, "tomB": 0.9, "hat": 0.22}
    ev = [(t, nm, g * gains[nm]) for t, nm, g in drum_events()]
    hat_ev = [e for e in ev if e[1] == "hat"]
    rest = [e for e in ev if e[1] != "hat"]
    drums = hits(rest, smp, 101, 1.5)
    hats = hits(hat_ev, smp, 201, 1.5)
    bass = hits(bass_events(), smp, 301, 0.0)
    motiv = render_loop(motiv_notes(), lambda m, d, v, k: hohe_stimme(m, d, v, k), N)
    return dict(bell=raw["bell"], choir=choir, bass=bass, drums=drums, hats=hats, motiv=motiv)


def rms_db(x):
    return 10 * math.log10(max(1e-20, sum(v * v for v in x) / len(x)))


def stereo(x, db, p, haas=False):
    g = lin(db)
    l, r = pan([v * g for v in normalize(x, 1.0)], p)
    if haas:
        d = n_of(0.013)
        r = [r[(i - d) % N] for i in range(N)]
    return [l, r]


def add2(a, b):
    return [[x + y for x, y in zip(a[0], b[0])], [x + y for x, y in zip(a[1], b[1])]]


def hall(chans, send):
    rev = dict(K.REVERB)
    rev.pop("seed")
    out = []
    for c, seed in zip(chans, (6, 7)):
        out.append(fold(reverb([v * send for v in c], tail=TAIL, seed=seed, **rev), N))
    return out


def kein_gleichanteil(chans):
    p = n_of(8.0)
    return [hp1(c[-p:] + c, 20.0)[p:] for c in chans]


def schichten(rs):
    """Gibt je Schicht zwei Kanaele (mit eigenem Hall ausser dem Bass) zurueck: bett, schlag, bass, motiv (vor der Kette)."""
    bett_dry = add2(stereo(rs["bell"], MIX["bell"], PANS["bell"]), stereo(rs["choir"], MIX["choir"], 0.0, haas=True))
    both = [a + b for a, b in zip(rs["drums"], rs["hats"])]
    g = lin(MIX["drums"]) / max(abs(v) for v in both)
    dl, dr = pan([v * g for v in rs["drums"]], PANS["drums"])
    hl, hr = pan([v * g for v in rs["hats"]], PANS["hat"])
    schlag_dry = [[a + b for a, b in zip(dl, hl)], [a + b for a, b in zip(dr, hr)]]
    bass_dry = stereo(rs["bass"], MIX["bass"], 0.0)
    motiv_dry = stereo(rs["motiv"], MIX["motiv"], PANS["motiv"])

    def mit_hall(dry, send):
        wet = hall(dry, send)
        return [[a + K.WET * w for a, w in zip(d, ww)] for d, ww in zip(dry, wet)]
    return dict(bett=kein_gleichanteil(mit_hall(bett_dry, K.SEND)), schlag=kein_gleichanteil(mit_hall(schlag_dry, DRUM_SEND)),
                bass=kein_gleichanteil(bass_dry), motiv=kein_gleichanteil(mit_hall(motiv_dry, MOTIV_SEND)))


def pegel_ausgabe(sch, titel):
    zeilen = ["%s" % titel]
    for k, c in sch.items():
        zeilen.append("  %-6s RMS %.1f dBFS, Spitze %.1f dBFS" % (k, 10 * math.log10(sum(v * v for ch in c for v in ch) / (2 * N) + 1e-20),
                                                                  20 * math.log10(max(abs(v) for ch in c for v in ch) + 1e-9)))
    return "\n".join(zeilen)


def bauen(sch):
    """Kette und Endpegel. Rueckgabe: (Mischung, Stems, Faktor g, Skalierung sc)."""
    kern = ["bett", "schlag", "bass"]
    mix_pre = sch["bett"]
    for k in kern[1:]:
        mix_pre = add2(mix_pre, sch[k])
    peak = max(max(abs(v) for v in c) for c in mix_pre)
    sc = lin(K.PEAK_DB) / peak
    ketten = {}
    for k in kern:
        ketten[k] = AMB.ps1_loop([[v * sc for v in c] for c in sch[k]])
    kern_mix = ketten["bett"]
    for k in kern[1:]:
        kern_mix = add2(kern_mix, ketten[k])
    motiv_pre = [[v * sc for v in c] for c in sch["motiv"]]
    ketten["motiv"] = motiv_pre if MOTIV_NACH_KETTE else AMB.ps1_loop(motiv_pre)
    # Bei Motiv nach der Kette: die Kette lief einmal ueber die Summe der drei Schichten (naeher an Runde 1); hier fuer die Summe neu.
    kern_sum = AMB.ps1_loop([[v * sc for v in c] for c in mix_pre])
    total = add2(kern_sum, ketten["motiv"]) if MOTIV_NACH_KETTE else AMB.ps1_loop([[v * sc for v in c] for c in add2(mix_pre, sch["motiv"])])
    mean_db = 10.0 * math.log10(sum(v * v for c in total for v in c) / (2 * N))
    pk = max(max(abs(v) for v in c) for c in total)
    g = min(lin(TARGET_MEAN_DB - mean_db), lin(PEAK_LIMIT_DB) / pk)
    res = [[v * g for v in c] for c in total]
    stems = {k: [[v * g for v in c] for c in ketten[k]] for k in ketten}
    return res, stems, g, sc


def naht(chans):
    """Sprung vom letzten zum ersten Sample gegen das 99,9-%-Nachbarsample, je Kanal; auch an der Doppelung (Datei zweimal hintereinander)."""
    teile = []
    for c in chans:
        d = sorted(abs(c[i] - c[i - 1]) for i in range(1, len(c)))
        p999 = d[int(0.999 * (len(d) - 1))]
        doppelt = c + c
        sprung = abs(doppelt[len(c)] - doppelt[len(c) - 1])
        teile.append("Sprung %.5f gegen 99,9-%%-Nachbar %.5f: %s" % (sprung, p999, "ok" if sprung <= p999 else "NICHT ok"))
    return "; ".join(teile)


def ogg(wav, path):
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", str(wav), "-c:a", "libvorbis", "-q:a", "5",
                    "-map_metadata", "-1", "-fflags", "+bitexact", "-flags:a", "+bitexact", str(path)], check=True)


def schreiben(out, name, chans, sha_zeilen):
    wav = out / (name + ".wav")
    write_wav(wav, chans)
    sha = hashlib.sha256(wav.read_bytes()).hexdigest()
    ogg(wav, out / (name + ".ogg"))
    wav.unlink()
    sha_zeilen.append("%s  %s.wav" % (sha, name))
    print(name, sha[:12], flush=True)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--aus", required=True)
    ap.add_argument("--pegel", action="store_true")
    a = ap.parse_args()
    cache = os.environ.get("SILVERASH_MUSIK_CACHE")
    cpath = Path(cache) / "b907-r3-bett.pkl" if cache else None
    rs = rohschichten(cpath)
    sch = schichten(rs)
    print(pegel_ausgabe(sch, "Schichten vor der Kette (mit Hall, ohne Endpegel)"), flush=True)
    if a.pegel:
        return
    out = Path(a.aus)
    (out / "stems").mkdir(parents=True, exist_ok=True)
    res, stems, g, sc = bauen(sch)
    print(pegel_ausgabe(stems, "Schichten im Endpegel (Stems)"), flush=True)
    print("Faktor sc %.3f g %.3f" % (sc, g))
    print("Naht:", naht(res))
    sha = []
    schreiben(out, "kampf-r3-a", res, sha)
    for k, nm in (("bett", "bett"), ("schlag", "schlagwerk"), ("bass", "bass"), ("motiv", "motiv")):
        schreiben(out / "stems", "kampf-r3-a-" + nm, stems[k], sha)
    with open(out / "wav.sha256", "w", encoding="utf-8", newline="\n") as h:
        h.write("\n".join(sha) + "\n")


if __name__ == "__main__":
    main()
