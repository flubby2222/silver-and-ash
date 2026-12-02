"""Hoerprobe Runde 24 (Issue #907): die drei Ambience-Flaechen aus r23 mit mehr Bewegung und mehr Klangfarben (Konfiguration stuecke_r24.py).

Aufruf:  python bauen_r24.py --stueck N --tmp <ordner> --aus <ordner> [--ziel -26]
Gleiche Kette wie r23 (Chor-Ensemble, Hochpass/Senken, Seite schmal, Hall, PS1-Kette, Lautheit auf --ziel), dazu:
  Bewegung: vier Akkorde je Schleife; jede Chorstimme schwillt eigenstaendig (ganze Zyklen je Schleife); die Formanten wandern (zweite, langsamere Welle);
            das Stereobild pendelt (L/R-Verstaerkung gegenlaeufig).
  Klangfarben: Bordun (Sinus-Gruppe auf dem Grundton), Saegezahn-Pad (verstimmte Saegen, Tiefpass mit wanderndem Grenzwert, keine Vokalformanten),
            Schimmer (hohe, leise Sinuspaare). Pegel je Schicht in dB zum Chor (Effektivwert vor der Kette).
Ohne Schlagwerk, Tick, Motiv und Glocke.
"""
import argparse
import math
import os
import random
import sys
import time
from multiprocessing import Pool
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
nr0 = None
for i, a in enumerate(sys.argv):
    if a == "--stueck":
        nr0 = sys.argv[i + 1]
if nr0:
    os.environ["SILVERASH_STUECK"] = nr0
    os.environ["SILVERASH_MODUL"] = "stuecke_r24"

import bauen_r17  # noqa: E402,F401,I001
import bauen_r14 as B14  # noqa: E402
import bauen_r9 as B9  # noqa: E402
import bauen_r7 as B7  # noqa: E402
import bauen_r6 as B6  # noqa: E402
import bauen_r3 as R  # noqa: E402
import stuecke_r24 as S  # noqa: E402
import musik_klang as K  # noqa: E402
from synth import SR, add_wrapped, n_of, svf, write_wav, zeros  # noqa: E402

TWO_PI = 2.0 * math.pi
SAEGE_ATT, SAEGE_REL = 1.6, 1.8
SHIM_ATT, SHIM_REL = 2.5, 3.0


def senken(P):
    m = K.hz(P["roots"][0] + 24)
    B14.SENKEN["choir"] = [(241, 1.2, -1.5), (round(m * 1.025, 1), 0.9, -2.0)]


def schwell_hv(n, k, phase, depth):
    """Huellkurve ueber die Schleife: k ganze Zyklen, Faktor zwischen 1 - depth und 1."""
    return [1.0 - depth * (0.5 - 0.5 * math.cos(TWO_PI * (k * i / n + phase))) for i in range(n)]


def _fade(n, d, att, rel):
    """Einsatz (Cosinus) und Ausklang (Cosinus ab d Sekunden) als Faktorliste der Laenge n."""
    e = [1.0] * n
    na, nd, nr = n_of(att), n_of(d), n_of(rel)
    for i in range(min(na, n)):
        e[i] = 0.5 - 0.5 * math.cos(math.pi * i / na)
    for i in range(nd, min(nd + nr, n)):
        e[i] *= 0.5 + 0.5 * math.cos(math.pi * (i - nd) / nr)
    for i in range(nd + nr, n):
        e[i] = 0.0
    return e


def _saege_note(a):
    """Bogenartiges Pad ohne Vokalformanten: drei leicht verstimmte Saegezaehne, Einsatz und Ausklang weich."""
    m, d, v, k = a
    rnd = random.Random(1000 + k)
    f = K.hz(m)
    n = n_of(d + SAEGE_REL)
    cop = [(f * 2.0 ** (c / 1200.0) / SR, rnd.random()) for c in (-7.0, 0.0, 6.0)]
    (i1, p1), (i2, p2), (i3, p3) = cop
    e = _fade(n, d, SAEGE_ATT, SAEGE_REL)
    return [v * ((2.0 * (((j * i1 + p1) % 1.0) + ((j * i2 + p2) % 1.0) + ((j * i3 + p3) % 1.0)) - 3.0) / 3.0) * e[j] for j in range(n)]


def _shim_note(a):
    """Schimmer: zwei Sinus-Toene mit kleinem Abstand (langsames Schweben), sehr weicher Einsatz und Ausklang."""
    m, d, v, k = a
    rnd = random.Random(2000 + k)
    f = K.hz(m)
    n = n_of(d + SHIM_REL)
    w1, w2 = TWO_PI * f / SR, TWO_PI * (f + 0.17) / SR
    p1, p2 = rnd.random() * TWO_PI, rnd.random() * TWO_PI
    e = _fade(n, d, SHIM_ATT, SHIM_REL)
    return [v * 0.5 * (math.sin(w1 * j + p1) + math.sin(w2 * j + p2)) * e[j] for j in range(n)]


def _rms(x):
    return math.sqrt(sum(v * v for v in x) / len(x))


def _render_sum(pool, items, fn):
    """items: (start, dur, midi, vel); Summe der Toene in eine Schleife (kreisfoermig). Liefert nur den Puffer."""
    buf = zeros(R.N)
    args = [(m, d, v, k) for k, (s, d, m, v) in enumerate(items)]
    for (s, d, m, v), x in zip(items, pool.map(fn, args, chunksize=1)):
        add_wrapped(buf, x, n_of(s), 1.0)
    return buf


def segmente(P, wahl):
    """Akkord-Abschnitte laut plan: (Start in s, Dauer in s, Akkord-Index); wahl = Positionen im Akkord."""
    out, t = [], 0
    for ch, nb in P["plan"]:
        for j in wahl:
            out.append((t * R.BAR, nb * R.BAR + 0.3, P["chords"][ch][j], ch))
        t += nb
    return out


def chor_ensemble(pool, P, pad, t0):
    """Vier Stimmen getrennt rendern, jede mit eigener Schwellung, dann summieren und Vokalformung mit wanderndem Formanten."""
    n = R.N
    stimmen = [zeros(n) for _ in range(4)]
    items, idx = [], []
    t = 0
    for ch, nb in P["plan"]:
        for j, m in enumerate(P["chords"][ch]):
            items.append((t * R.BAR, nb * R.BAR + 0.3, m, 0.9))
            idx.append(j)
        t += nb
    args = [(m, d, v, k) for k, (s, d, m, v) in enumerate(items)]
    for (s, d, m, v), j, x in zip(items, idx, pool.map(B6._chor_note, args, chunksize=1)):
        add_wrapped(stimmen[j], x, n_of(s), 1.0)
    print("Chor gerendert (%.0f s), %d Toene" % (time.time() - t0, len(items)), flush=True)
    raw = zeros(n)
    for j in range(4):
        k, ph, dp = P["schwell"][j]
        e = schwell_hv(n, k, ph, dp)
        raw = [r + s * f for r, s, f in zip(raw, stimmen[j], e)]
    del stimmen
    return choir_post24(raw[-n_of(pad):] + raw, P, pad)


def choir_post24(x, P, pad):
    """Wie B6.choir_post6, nur wandern die Formanten auf zwei Wellen: die Hauptwelle (zyklen je Schleife) und eine zweite, langsamere (wob = (k, Anteil))."""
    n = len(x)
    p = n_of(pad)
    L = n - p
    z = P["zyklen"]
    wk, wd = P["wob"]
    ramp = []
    for i in range(n):
        a = 0.5 - 0.5 * math.cos(TWO_PI * z * (i - p) / L)
        b = 0.5 - 0.5 * math.cos(TWO_PI * (wk * (i - p) / L + 0.37))
        ramp.append((1.0 - wd) * a + wd * b)
    formant = P["formant"]
    out = [0.0] * n
    for (a0, b0), q, g in (((310.0, 450.0), 5.0, formant[0]), ((870.0, 800.0), 6.0, formant[1]), ((2250.0, 2830.0), 8.0, formant[2])):
        y = svf(x, [a0 + (b0 - a0) * r for r in ramp], q, "bp")
        for i, v in enumerate(y):
            out[i] += g * v
    low = svf(x, 160.0, 1.0, "lp")
    return [o + P["low"] * lo for o, lo in zip(out, low)][p:]


def bordun(P, spec):
    """Sinus-Gruppe auf dem Grundton des ersten Akkords: Grundton, Oktave (leiser), zwei leicht verstimmte Grundtoene (Schweben) und Schwellung."""
    n = R.N
    Ls = n / SR
    f = round(K.hz(P["roots"][0]) * Ls) / Ls
    db, k, ph = spec
    teile = [(f, 1.0, 0.0), (2.0 * f, 0.45, 1.1), (f + 3.0 / Ls, 0.8, 2.3), (f - 2.0 / Ls, 0.6, 0.7), (3.0 * f, 0.12, 0.4)]
    ws = [(TWO_PI * fr / SR, a, p0) for fr, a, p0 in teile]
    sig = [sum(a * math.sin(w * i + p0) for w, a, p0 in ws) for i in range(n)]
    e = schwell_hv(n, k, ph, 0.85)
    return [s * g for s, g in zip(sig, e)]


def saege(pool, P, spec):
    """Saegezahn-Pad auf den Akkordtoenen 2 und 3 (Position 1 und 2), Tiefpass mit wanderndem Grenzwert (geometrisch zwischen low und high), Schwellung."""
    n = R.N
    db, k, ph = spec
    items = [(s, d, m, 0.9) for s, d, m, ch in segmente(P, (1, 2))]
    buf = _render_sum(pool_global, items, _saege_note)
    pad = 4.0
    pn = n_of(pad)
    lo, hi, fk = P["saege_filter"]
    cut = [lo * (hi / lo) ** (0.5 - 0.5 * math.cos(TWO_PI * (fk * (i - pn) / n + ph))) for i in range(n + pn)]
    y = svf(buf[-pn:] + buf, cut, 0.9, "lp")[pn:]
    e = schwell_hv(n, k, ph, 0.80)
    return [s * g for s, g in zip(y, e)]


def schimmer(P, spec):
    """Schimmer: hohe Sinuspaare (Akkordtoene 2 und 3, okt Halbtoene hoeher), Schwellung zwischen fast still und voll."""
    n = R.N
    db, k, ph = spec
    items = [(s, d, m + P["schimmer_okt"], 0.9) for s, d, m, ch in segmente(P, (1, 2))]
    buf = _render_sum(pool_global, items, _shim_note)
    e = schwell_hv(n, k, ph, 0.90)
    return [s * g for s, g in zip(buf, e)]


pool_global = None


def flaeche(pool, nr, tmp, t0=None, stems=None):
    """Wiederverwendbare unterste Schicht: die Ambience-Flaeche von Stueck nr als Stereo-Schleife ([L, R], Laenge R.N).

    Setzt voraus, dass B7.setup() lief und stuecke_r24.anwenden(nr) die Konfiguration gesetzt hat (Umgebung SILVERASH_STUECK / SILVERASH_MODUL).
    Schichten sind eigene Spuren (bordun, saege, schimmer; je nach Stueck); stems = Ordner fuer Einzelspuren (Messung), sonst keine.
    Der Pegel entspricht der Kette (Spitze/Mittel nach der PS1-Kette, ohne Lautheits-Nachregelung).
    """
    global pool_global
    pool_global = pool
    P = S.STUECKE[nr]
    senken(P)
    t0 = t0 or time.time()
    pad = 4.0
    choir = chor_ensemble(pool, P, pad, t0)
    rc = _rms(choir)
    spuren = {"chor": choir}
    mix = list(choir)
    for name, fn in (("bordun", bordun), ("saege", lambda P_, s: saege(pool, P_, s)), ("schimmer", schimmer)):
        if name not in P["schichten"]:
            continue
        spec = P["schichten"][name]
        x = fn(P, spec)
        g = rc * R.lin(spec[0]) / _rms(x)
        x = [v * g for v in x]
        spuren[name] = x
        mix = [a + b for a, b in zip(mix, x)]
        print("Schicht %s: %+.1f dB zum Chor (Effektivwert), %.0f s" % (name, 20 * math.log10(_rms(x) / rc), time.time() - t0), flush=True)
    if stems:
        sp = max(max(abs(v) for v in x) for x in spuren.values())
        for name, x in spuren.items():
            write_wav(str(Path(stems) / ("stem-%d-%s.wav" % (nr, name))), [[v * 0.9 / sp for v in x]])
        print("Einzelspuren geschrieben (gemeinsamer Faktor %.4f)" % (0.9 / sp), flush=True)
    sp = R.stereo(mix, R.MIX["choir"], 0.0, haas=True)
    pk, pd = P["pan"]
    n = R.N
    d = 0.30 if pd is None else pd
    gm = [math.sin(TWO_PI * pk * i / n) for i in range(n)]
    sp = [[v * (1.0 + d * s) for v, s in zip(sp[0], gm)], [v * (1.0 - d * s) for v, s in zip(sp[1], gm)]]
    x = B14.ff(sp, str(tmp), af=B14.eq_kette(B14.HP["choir"], B14.SENKEN["choir"]))
    x = B14.seite_schmal(x, str(tmp), B14.BETT_SEITE_HP, B14.BETT_SEITE_DB)
    r = B14.raum(x, B7.K.SEND, str(tmp))
    bett = R.kein_gleichanteil(B14.summe(x, r))
    peak = max(max(abs(v) for v in c) for c in bett)
    sc = R.lin(K.PEAK_DB) / peak
    total = pool.map(B6._kette, [[[v * sc for v in c] for c in bett]], chunksize=1)[0]
    mean_db = 10.0 * math.log10(sum(v * v for c in total for v in c) / (2 * R.N))
    pkk = max(max(abs(v) for v in c) for c in total)
    g = min(R.lin(R.TARGET_MEAN_DB - mean_db), R.lin(R.PEAK_LIMIT_DB) / pkk)
    return [[v * g for v in c] for c in total]


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--stueck", type=int, required=True)
    ap.add_argument("--tmp", required=True)
    ap.add_argument("--aus", required=True)
    ap.add_argument("--ziel", type=float, default=-26.0)
    ap.add_argument("--stems", default=None)
    a = ap.parse_args()
    nr = a.stueck
    B7.setup()
    tmp, out = Path(a.tmp), Path(a.aus)
    tmp.mkdir(parents=True, exist_ok=True)
    out.mkdir(parents=True, exist_ok=True)
    if a.stems:
        Path(a.stems).mkdir(parents=True, exist_ok=True)
    t0 = time.time()
    with Pool(8) as pool:
        res = flaeche(pool, nr, str(tmp), t0, a.stems)
    l0 = B9.lufs([c + c for c in res], str(tmp), "m")
    f = 10 ** ((a.ziel - l0) / 20.0)
    print("Lautheit vor Nachregelung %.2f LUFS, Ziel %.2f, Nachregelung %+.2f dB" % (l0, a.ziel, a.ziel - l0), flush=True)
    res = [[v * f for v in c] for c in res]
    doppelt = [c + c for c in res]
    print("Lautheit danach %.2f LUFS" % B9.lufs(doppelt, str(tmp), "n"), flush=True)
    print("Mittel %.2f dBFS, Spitze %.2f dBFS" % (10 * math.log10(sum(v * v for c in res for v in c) / (2 * R.N)), 20 * math.log10(max(abs(v) for c in res for v in c))), flush=True)
    print("Naht:", R.naht(res), flush=True)
    print(B6.pegel_je_teil(res, "Pegel je Teil"), flush=True)
    sha = []
    R.schreiben(out, "ambience-r24-%d-2x" % nr, doppelt, sha)
    with open(out / ("wav-r24-%d.sha256" % nr), "w", encoding="utf-8", newline="\n") as h:
        h.write("\n".join(sha) + "\n")
    print("FERTIG (%.0f s)" % (time.time() - t0), flush=True)


if __name__ == "__main__":
    main()
