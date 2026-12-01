"""Hoerprobe Soundtrack mit Beat, Runde 6 (Issue #907): Hub-Stueck aus r5-a, ausgebaut, in zwei Tempi.

Aufruf:  python bauen_r6.py --bpm 108 --aus <ordner> [--stems] [--ablauf] [--pegel]
  --bpm     Tempo (108 oder 112); nur die Ereigniszeiten aendern sich, kein Strecken, kein Resampling, Tonhoehen bleiben
  --stems   zusaetzlich Bett-, Schlagwerk-, Bass- und Motiv-Stem (nur fuer 108 gedacht)
  --ablauf  schreibt `ablauf-r6.md` (Teile, Takte, Sekunden, Schichten) fuer das gewaehlte Tempo und beendet
  --pegel   nur Pegel je Schicht vor dem Bauen
Umgebungsvariable SILVERASH_MUSIK_CACHE: Ordner fuer das zwischengespeicherte Chorbett (je Tempo eine Datei).

Klaenge unveraendert aus r5-a (bauen_r5.py: Chorbett, Chorstimme als Motiv, zurueckgenommene Snare, Kick, Toms, Hats, Bass). Neu ist nur
die Form: 48 Takte (drei Akkordrunden zu je 16 Takten) in sechs Teilen. Die Schichten werden kreisfoermig gerendert und mit Hellkurven
(Ein-/Ausblenden ueber Takte) gesteuert, so dass der Loop an der Naht stetig bleibt.

Schichten: "Ambiance" = die liegenden Flaechen des Betts (Chorflaeche und Glocke, mit ihrem Raum); "Chor" = die singende Motivstimme;
"Beat" = Schlagwerk und Bass.
"""
import argparse
import math
import os
import sys
from multiprocessing import Pool
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

import bauen_r3 as R  # noqa: E402,I001  (setzt den Suchpfad auf tools/audio)
import ambiente_hp3 as AMB  # noqa: E402
import bauen_r5 as B5  # noqa: E402
import musik_klang as K  # noqa: E402
from musik_erzeugen import choir_post  # noqa: E402,F401  (nur zur Kenntlichmachung; eigene Fassung unten)
from synth import SR, add_wrapped, n_of, svf, zeros  # noqa: E402

BARS = 48
CYCLE = 16
PIECES = [  # (Name, erster Takt, letzter Takt + 1, Schichten, Beschreibung)
    ("A Raum", 0, 8, "Ambiance + Chor", "nur Bett (Flaeche, Glocke) und die Motivstimme (Frage, Antwort); kein Beat, kein Bass"),
    ("B Einsatz", 8, 16, "Ambiance + Chor + Beat", "Tom-Wirbel in Takt 8 (7), Beat und Bass setzen ein, Huete ab Takt 12, Wendung in Takt 15"),
    ("C Chor und Beat", 16, 24, "Chor + Beat", "die Ambiance blendet in Takt 17-20 aus (Cosinus), nur Motivstimme, Schlagwerk und Bass"),
    ("D Bass und Beat", 24, 32, "Beat", "nur Schlagwerk und Bass, keine Stimme; ab Takt 29 kehrt das Bett leise zurueck"),
    ("E Solo", 32, 40, "Ambiance (leise) + Chor", "Motivstimme als Solo (Frage, Antwort, Frage) ueber leiserem Bett, kein Beat; Tom-Wirbel in Takt 40 (39)"),
    ("F Voll", 40, 48, "Ambiance + Chor + Beat", "wie r5-a: alles, Bett kehrt in Takt 41-42 auf voll zurueck; Takt 48 endet im Wirbel, dann Takt 1 wieder leer"),
]
BED_GAIN = [(0, 1.0), (16, 1.0), (20, 0.0), (28, 0.0), (32, 0.55), (40, 0.55), (42, 1.0), (48, 1.0)]    # (Takt, Faktor); Cosinus dazwischen
MOTIV_PLAN = [("frage", 2), ("antwort", 4),
              ("frage", 10), ("wendung", 14),
              ("frage", 18), ("antwort", 20),
              ("frage", 32), ("antwort", 34), ("frage", 38),
              ("antwort", 40), ("frage", 43), ("wendung", 46)]
BEAT_BARS = set(range(8, 32)) | set(range(40, 48))
HAT_BARS = set(range(11, 15)) | set(range(16, 31)) | set(range(40, 47))
ROLL_BARS = (7, 39)                  # Tom-Wirbel vor dem Einsatz des Beats
FILLS = {3, 5, 9, 13}               # Takt innerhalb der Runde (wie r5)
BASS_FIRST = {8, 40}
BELLS = ((0, 40, 0.6), (8, 45, 0.5), (14, 47, 0.5))


def setup(bpm):
    R.BPM = bpm
    R.BAR = 240.0 / bpm
    R.BARS = BARS
    R.STEP = R.BAR / 16.0
    R.N = n_of(BARS * R.BAR)
    B5.einrichten(B5.MOTIV_DB if False else -11.0)
    R.kit = B5.kit5a


def phrases():
    m = R.MOTIV
    return {"frage": [(b - 2, s, mi, ln, v) for b, s, mi, ln, v in m[0:5]],
            "antwort": [(b - 4, s, mi, ln, v) for b, s, mi, ln, v in m[5:10]],
            "wendung": [(b - 14, s, mi, ln, v) for b, s, mi, ln, v in m[10:13]]}


def motiv_notes6():
    ph = phrases()
    out = []
    for name, start in MOTIV_PLAN:
        for b, s, mi, ln, v in ph[name]:
            out.append((((start + b) * 16 + s) * R.STEP, ln * R.STEP, mi, v))
    return out


def chord_of(bar):
    cb = bar % CYCLE
    t = 0
    for ch, nb in R.PLAN:
        if cb < t + nb:
            return ch
        t += nb
    raise ValueError(bar)


def drum_events6():
    ev = []
    for b in ROLL_BARS:
        for s, g in ((0, 0.35), (4, 0.5), (8, 0.65), (12, 0.8), (14, 0.9), (15, 1.0)):
            ev.append((b * R.BAR + s * R.STEP, "tomB", g))
    for b in sorted(BEAT_BARS):
        t0 = b * R.BAR
        cb = b % CYCLE
        ev.append((t0, "kick", 1.0))
        if cb != 15:
            ev.append((t0 + 10 * R.STEP, "kick", 0.85))
            for s in (4, 12):
                ev.append((t0 + s * R.STEP, "snare", 1.0))
        else:
            ev.append((t0 + 4 * R.STEP, "snare", 1.0))
        if cb in FILLS:
            ev.append((t0 + 7 * R.STEP, "kick", 0.7))
            ev.append((t0 + 13 * R.STEP, "tomE", 0.6))
            ev.append((t0 + 14 * R.STEP, "tomE", 0.8))
        elif cb != 15:
            ev.append((t0 + 7 * R.STEP, "ghost", 0.5))
            ev.append((t0 + 15 * R.STEP, "ghost", 0.4))
        if cb == 15:
            for s, g in ((8, 0.5), (10, 0.6), (12, 0.7), (13, 0.8), (14, 0.9), (15, 1.0)):
                ev.append((t0 + s * R.STEP, "tomE", g))
        if b in HAT_BARS:
            for s in range(16):
                ev.append((t0 + s * R.STEP, "hat", 0.55 if s % 2 == 0 else 0.28))
    return ev


def bass_events6():
    ev = []
    for b in sorted(BEAT_BARS):
        ch = chord_of(b)
        t0 = b * R.BAR
        if b in BASS_FIRST:
            ev.append((t0, "stossA%d" % ch, 0.7))
        else:
            ev.append((t0, "stossA%d" % ch, 1.0))
            ev.append((t0 + 3 * R.STEP, "stossA%d" % ch, 0.6))
        ev.append((t0 + 10 * R.STEP, "stossB%d" % ch, 0.9))
    return ev


# --- Rendern (Prozesspool fuer die langsamen Teile) -------------------------------------------------------------------

def _chor_note(a):
    m, d, v, k = a
    return K.choir_raw(m, d, v, attack=1.6, release=1.8, seed=k)


def _bell_note(a):
    m, d, v, k = a
    return K.bell(m, max(d, 7.0), v, seed=k)


MOTIV_ATT, MOTIV_REL = 0.06, 0.18    # Runde 6: haerterer Tonwechsel (r5-a: Einsatz 0,16 s, Ausklang 0,5 s)
ALT_ATT, ALT_REL = 0.16, 0.5


def chor_stimme6(m, d, v, k, att=MOTIV_ATT, rel=MOTIV_REL):
    """Wie B5.chor_stimme (gleicher Erzeuger, gleiche Samen), nur mit kuerzerem Einsatz und Ausklang."""
    return K.choir_raw(m, d, v, attack=att, release=rel, seed=k + 40)


def _motiv_note(a):
    m, d, v, k = a
    return chor_stimme6(m, d, v, k)


def _kette(chans):
    return AMB.ps1_loop(chans)


def render_par(pool, notes, fn):
    buf = zeros(R.N)
    args = [(m, d, v, k) for k, (s, d, m, v) in enumerate(notes)]
    for (s, d, m, v), x in zip(notes, pool.map(fn, args, chunksize=1)):
        add_wrapped(buf, x, n_of(s), 1.0)
    return buf


def choir_post6(x, formant, low_w, pad, zyklen=3, L=None, off=0):
    """Wie `musik_erzeugen.choir_post`, aber die Vokalformung u -> o -> u laeuft `zyklen`-mal ueber die Schleife (je Akkordrunde einmal).
    L: Laenge der ganzen Schleife in Samples, off: Verschiebung eines Ausschnitts darin (fuer das Vergleichsstueck)."""
    n = len(x)
    p = n_of(pad)
    L = L or (n - p)
    ramp = [0.5 - 0.5 * math.cos(2.0 * math.pi * zyklen * (i - p + off) / L) for i in range(n)]
    out = [0.0] * n
    for (a, b), q, g in (((310.0, 450.0), 5.0, formant[0]), ((870.0, 800.0), 6.0, formant[1]), ((2250.0, 2830.0), 8.0, formant[2])):
        y = svf(x, [a + (b - a) * r for r in ramp], q, "bp")
        for i, v in enumerate(y):
            out[i] += g * v
    low = svf(x, 160.0, 1.0, "lp")
    return [o + low_w * lo for o, lo in zip(out, low)][p:]


def bett_gain():
    """Faktor je Sample: Cosinus zwischen den Stuetzpunkten von BED_GAIN (in Takten)."""
    pts = BED_GAIN
    out = [0.0] * R.N
    bar_n = R.BAR * SR
    k = 0
    for i in range(R.N):
        pos = i / bar_n
        while k + 2 < len(pts) and pos >= pts[k + 1][0]:
            k += 1
        (x0, g0), (x1, g1) = pts[k], pts[k + 1]
        u = min(1.0, max(0.0, (pos - x0) / (x1 - x0)))
        out[i] = g0 + (g1 - g0) * (0.5 - 0.5 * math.cos(math.pi * u))
    return out


def rohschichten6(pool, cache):
    import pickle
    if cache and Path(cache).exists():
        raw = pickle.loads(Path(cache).read_bytes())
    else:
        choir_notes = []
        t = 0
        for cyc in range(BARS // CYCLE):
            for ch, nb in R.PLAN:
                for m in R.CHORDS[ch]:
                    choir_notes.append((t * R.BAR, nb * R.BAR + 0.3, m, 0.9))
                t += nb
        bell_notes = [((c * CYCLE + b) * R.BAR, 8.0, m, v) for c in range(BARS // CYCLE) for b, m, v in BELLS]
        raw = dict(choir=render_par(pool, choir_notes, _chor_note), bell=render_par(pool, bell_notes, _bell_note))
        if cache:
            Path(cache).write_bytes(pickle.dumps(raw))
    pad = 4.0
    gain = bett_gain()
    choir = choir_post6(raw["choir"][-n_of(pad):] + raw["choir"], R.FORMANT, R.LOW, pad)
    choir = [v * g for v, g in zip(choir, gain)]
    bell = [v * g for v, g in zip(raw["bell"], gain)]
    smp = R.kit()
    gains = {"kick": 1.0, "snare": 0.8, "ghost": 0.8, "tomE": 0.9, "tomB": 0.9, "hat": 0.22}
    ev = [(t, nm, g * gains[nm]) for t, nm, g in drum_events6()]
    hat_ev = [e for e in ev if e[1] == "hat"]
    rest = [e for e in ev if e[1] != "hat"]
    drums = R.hits(rest, smp, 101, 1.5)
    hats = R.hits(hat_ev, smp, 201, 1.5)
    bass = R.hits(bass_events6(), smp, 301, 0.0)
    m_raw = render_par(pool, motiv_notes6(), _motiv_note)
    motiv = choir_post6(m_raw[-n_of(pad):] + m_raw, R.FORMANT, B5.LOW_MOTIV, pad)
    global MOTIV_PEAK
    MOTIV_PEAK = max(abs(v) for v in motiv)
    return dict(bell=bell, choir=choir, bass=bass, drums=drums, hats=hats, motiv=motiv)


MOTIV_PEAK = 1.0


def vergleich(stems, sc, g, pfad, out):
    """Vergleichsstueck 108 BPM, ~16 s: dieselbe Frage zweimal, erst mit Einsatz/Ausklang wie r5-a, dann mit dem neuen; nur Bett und Motiv.
    Bett: Ausschnitt des Bett-Stems (Teil B, Takte 9-14); Motiv frisch gerendert (linear, Hallschwanz bleibt), gleiche Skalierung wie im Stueck."""
    from synth import reverb, hp1, write_wav
    from musik_erzeugen import TAIL, pan
    bar = R.BAR
    nb = 6
    tail = 2.7
    n_ex = n_of(nb * bar + tail)
    ph = phrases()["frage"]
    i_b = n_of(8 * bar)
    nbuf = n_of(nb * bar + 4.0)
    spuren = []
    for att, rel, start in ((ALT_ATT, ALT_REL, 0), (MOTIV_ATT, MOTIV_REL, 3)):
        buf = zeros(nbuf)
        for k, (b, s, mi, ln, v) in enumerate(ph):
            t = ((start + b) * 16 + s) * R.STEP
            add_wrapped(buf, chor_stimme6(mi, ln * R.STEP, v, k, att, rel), n_of(t), 1.0)
        spuren.append(buf)
    off = n_of(8 * bar)
    Lfull = n_of(BARS * bar)
    mg = R.lin(R.MIX["motiv"]) / MOTIV_PEAK
    pad = 4.0
    ges = [zeros(n_ex), zeros(n_ex)]
    for buf in spuren:
        x = choir_post6(buf[-n_of(pad):] + buf, R.FORMANT, B5.LOW_MOTIV, pad, 3, Lfull, off)
        l, r = pan([v * mg for v in x], R.PANS["motiv"])
        rev = dict(K.REVERB)
        rev.pop("seed")
        for c, (ch, seed) in enumerate(((l, 6), (r, 7))):
            w = reverb([v * R.MOTIV_SEND for v in ch], tail=TAIL, seed=seed, **rev)
            for i in range(n_ex):
                ges[c][i] += (ch[i] if i < len(ch) else 0.0) + K.WET * (w[i] if i < len(w) else 0.0)
    sk = sc * g
    ges = [[v * sk for v in hp1(c, 20.0)] for c in ges]
    bett = [c[i_b:i_b + n_ex] for c in stems["bett"]]
    fin, fout = n_of(0.4), n_of(2.5)
    res = []
    for bc, mc in zip(bett, ges):
        y = [a + b for a, b in zip(bc, mc)]
        for i in range(fin):
            y[i] *= 0.5 - 0.5 * math.cos(math.pi * i / fin)
        for j in range(fout):
            y[n_ex - 1 - j] *= 0.5 - 0.5 * math.cos(math.pi * j / fout)
        res.append(y)
    pk = max(abs(v) for c in res for v in c)
    sha = []
    R.schreiben(out, "motiv-uebergang-r6", res, sha)
    print("Vergleich: %.1f s, Spitze %.1f dBFS, Mittel %.1f dBFS" % (n_ex / SR, 20 * math.log10(pk),
          10 * math.log10(sum(v * v for c in res for v in c) / (2 * n_ex))), flush=True)
    return sha


def bauen_par(pool, sch):
    """Wie `bauen_r3.bauen`, aber die vier Ketten laufen parallel."""
    kern = ["bett", "schlag", "bass"]
    mix_pre = sch["bett"]
    for k in kern[1:]:
        mix_pre = R.add2(mix_pre, sch[k])
    peak = max(max(abs(v) for v in c) for c in mix_pre)
    sc = R.lin(K.PEAK_DB) / peak
    jobs = [[[v * sc for v in c] for c in sch[k]] for k in kern] + [[[v * sc for v in c] for c in mix_pre]]
    res = pool.map(_kette, jobs, chunksize=1)
    ketten = dict(zip(kern, res[:3]))
    kern_sum = res[3]
    ketten["motiv"] = [[v * sc for v in c] for c in sch["motiv"]]
    total = R.add2(kern_sum, ketten["motiv"])
    mean_db = 10.0 * math.log10(sum(v * v for c in total for v in c) / (2 * R.N))
    pk = max(max(abs(v) for v in c) for c in total)
    g = min(R.lin(R.TARGET_MEAN_DB - mean_db), R.lin(R.PEAK_LIMIT_DB) / pk)
    return [[v * g for v in c] for c in total], {k: [[v * g for v in c] for c in ketten[k]] for k in ketten}, g, sc


def pegel_je_teil(chans, titel):
    zeilen = [titel, "  | Teil | Takte | RMS dBFS | Spitze dBFS |", "  |---|---|---|---|"]
    for name, a, b, _, _ in PIECES:
        i0, i1 = n_of(a * R.BAR), min(R.N, n_of(b * R.BAR))
        s = sum(v * v for c in chans for v in c[i0:i1]) / (2 * (i1 - i0))
        pk = max(abs(v) for c in chans for v in c[i0:i1])
        zeilen.append("  | %s | %d-%d | %.1f | %.1f |" % (name, a + 1, b, 10 * math.log10(s + 1e-20), 20 * math.log10(pk + 1e-9)))
    return "\n".join(zeilen)


def ablauf(bpm, pfad):
    bar = 240.0 / bpm
    z = ["# Ablaufplan Hub-Stück, Runde 6 (#907)", "",
         "%d BPM, 4/4, %d Takte = %.1f s, ein Loop; Takt 1 folgt nahtlos auf Takt %d. Alle Zeiten gelten für dieses Tempo (%d BPM); bei 112 BPM ist jeder Takt 2,143 s statt 2,222 s lang, die Form ist dieselbe." % (bpm, BARS, BARS * bar, BARS, bpm),
         "",
         "| Teil | Takte | Sekunden | Schichten | Was passiert |", "|---|---|---|---|---|"]
    for name, a, b, lay, txt in PIECES:
        z.append("| %s | %d-%d | %.1f-%.1f | %s | %s |" % (name, a + 1, b, a * bar, b * bar, lay, txt))
    z += ["", "Ambiance = Chorfläche und Glocke des Betts (mit Raum); Chor = die singende Motivstimme; Beat = Schlagwerk und Bass.",
          "Bett-Lautstärke über die Takte (Cosinus zwischen den Punkten): " + ", ".join("Takt %d: %.2f" % (b + 1, g) for b, g in BED_GAIN) + ".",
          "Motivstimme: " + ", ".join("%s ab Takt %d" % (n, s + 1) for n, s in MOTIV_PLAN) + ".", ""]
    Path(pfad).write_text("\n".join(z), encoding="utf-8")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--bpm", type=int, default=108)
    ap.add_argument("--aus")
    ap.add_argument("--stems", action="store_true")
    ap.add_argument("--ablauf", action="store_true")
    ap.add_argument("--vergleich", action="store_true", help="Vergleichsstueck motiv-uebergang-r6 (nur sinnvoll bei 108 BPM)")
    ap.add_argument("--pegel", action="store_true")
    a = ap.parse_args()
    setup(a.bpm)
    out = Path(a.aus)
    if a.ablauf:
        ablauf(a.bpm, out / "ablauf-r6.md")
        return
    cache = os.environ.get("SILVERASH_MUSIK_CACHE")
    cpath = Path(cache) / ("b907-r6-bett-%d.pkl" % a.bpm) if cache else None
    (out / "stems").mkdir(parents=True, exist_ok=True)
    with Pool(8) as pool:
        rs = rohschichten6(pool, cpath)
        sch = R.schichten(rs)
        del rs
        print(R.pegel_ausgabe(sch, "Schichten vor der Kette (%d BPM)" % a.bpm), flush=True)
        if a.pegel:
            return
        res, stems, g, sc = bauen_par(pool, sch)
    del sch
    print(R.pegel_ausgabe(stems, "Stems im Endpegel"), flush=True)
    print("Faktor sc %.3f g %.3f" % (sc, g), flush=True)
    print(pegel_je_teil(res, "Pegel je Teil (Mischung)"), flush=True)
    for k in stems:
        print(pegel_je_teil(stems[k], "Pegel je Teil (Stem %s)" % k), flush=True)
    print("Naht Mischung:", R.naht(res), flush=True)
    sha = []
    R.schreiben(out, "hub-r6-%d" % a.bpm, res, sha)
    if a.stems:
        for k, nm in (("bett", "bett"), ("schlag", "schlagwerk"), ("bass", "bass"), ("motiv", "motiv")):
            print("Naht %s:" % nm, R.naht(stems[k]), flush=True)
            R.schreiben(out / "stems", "hub-r6-%d-%s" % (a.bpm, nm), stems[k], sha)
    if a.vergleich:
        sha += vergleich(stems, sc, g, None, out)
    with open(out / ("wav-%d.sha256" % a.bpm), "w", encoding="utf-8", newline="\n") as h:
        h.write("\n".join(sha) + "\n")


if __name__ == "__main__":
    main()
