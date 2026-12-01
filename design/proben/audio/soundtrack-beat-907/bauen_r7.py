"""Hoerprobe Soundtrack mit Beat, Runde 7 (Issue #907): Hub-Stueck aus r5-a, 120 BPM, jeder Teil hoechstens zwei Instrumente weniger.

Aufruf:  python bauen_r7.py --aus <ordner> [--ablauf] [--pegel]
Umgebungsvariable SILVERASH_MUSIK_CACHE: Ordner fuer das zwischengespeicherte Chorbett.

Zwei Fassungen in einem Lauf, die sich NUR im Tonwechsel der Motivstimme unterscheiden (gleiche Samen, gleiche Spuren, gleiche Skalierung: beide Motivspuren werden durch dieselbe Spitze, die von a, geteilt):
  a = Einsatz 0,06 s / Ausklang 0,18 s (der haertere Wechsel aus Runde 6)
  b = Einsatz 0,11 s / Ausklang 0,34 s (Mitte zwischen r5-a, 0,16 s / 0,5 s, und Runde 6)

Klaenge unveraendert aus r5-a (Kick, Snare, Hats, Toms, Bass, Chorbett, Chorstimme als Motiv). Neu ist die Form: 48 Takte zu 2,0 s in sechs
Teilen; jedes Instrument hat eine eigene Gewichtskurve (Kosinus zwischen Stuetzpunkten, in Takten), Ereignisse werden mit dem Gewicht
skaliert und unter 0,08 weggelassen. So gibt es keine harten Schnitte, und der Loop bleibt an der Naht stetig (alle Kurven beginnen
und enden auf dem Wert, mit dem sie wieder einsetzen).

Instrumente (acht): Kick, Snare, Hi-Hat, Toms, Bass, Chorflaeche, Glocke, Chor-Motiv.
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
import bauen_r5 as B5  # noqa: E402
import bauen_r6 as B6  # noqa: E402
import musik_klang as K  # noqa: E402
from musik_erzeugen import pan  # noqa: E402
from synth import SR, add_wrapped, n_of, zeros  # noqa: E402

BPM = 120
BARS = 48
CYCLE = 16
ATT_A, REL_A = 0.06, 0.18
ATT_B, REL_B = 0.11, 0.34
SCHWELLE = 0.08          # unter diesem Gewicht wird ein Ereignis weggelassen

# Gewichtskurven (Takt 0-basiert, Gewicht 0..1); Kosinus dazwischen, davor und danach der erste bzw. letzte Wert
KURVEN = {
    "kick":    [(0, 0.0), (3, 1.0), (45, 1.0), (48, 0.0)],
    "snare":   [(0, 0.0), (6, 0.0), (10, 1.0), (44, 1.0), (48, 0.0)],
    "hat":     [(0, 0.0), (9, 0.0), (13, 1.0), (30, 1.0), (34, 0.0), (39, 0.0), (43, 1.0), (45, 1.0), (48, 0.0)],
    "bass":    [(0, 0.0), (3, 1.0), (30, 1.0), (34, 0.0), (37, 0.0), (41, 1.0), (45, 1.0), (48, 0.0)],
    "flaeche": [(0, 1.0), (15, 1.0), (21, 0.0), (23, 0.0), (29, 1.0), (48, 1.0)],
}
BELL_SKIP = {(1, 0)}     # (Runde, Takt in der Runde): die Glocke in Takt 17 entfaellt
MOTIV_PLAN = B6.MOTIV_PLAN
ROLL_BARS = (7, 39)      # Tom-Wirbel vor dem Einsatz von Snare bzw. Bass
FILLS = {3, 5, 9, 13}
BASS_FIRST = {1, 39}
BELLS = B6.BELLS

PIECES = [  # (Name, erster Takt, letzter Takt + 1, Schichten, Beschreibung); Zahlen 0-basiert, Ausgabe 1-basiert
    ("A Raum", 0, 8, "Fläche, Glocke, Motiv, Kick, Bass, Toms", "Fläche, Glocke und Motivstimme (Frage, Antwort); Kick und Bass blenden in Takt 1-4 ein; Toms in Takt 4 und 6, Wirbel in Takt 8"),
    ("B Einsatz", 8, 16, "alle acht", "Snare blendet in Takt 7-11 ein, Hi-Hat in Takt 10-14; Motiv (Frage, Wendung), Glocke in Takt 9 und 15, Wirbel in Takt 16"),
    ("C Chor und Beat", 16, 24, "Motiv, Kick, Snare, Hi-Hat, Bass, Toms", "die Fläche blendet in Takt 16-22 aus (Cosinus), die Glocke setzt in diesem Teil nicht ein (Takt 17 entfällt, nur Ausklang von Takt 15); Motiv (Frage, Antwort)"),
    ("D Beat und Bass", 24, 32, "Kick, Snare, Hi-Hat, Bass, Toms, Fläche, Glocke", "keine Stimme (kein Motiv); die Fläche blendet in Takt 24-30 wieder ein, Glocke in Takt 25 und 31"),
    ("E Solo", 32, 40, "Motiv, Kick, Snare, Toms, Fläche, Glocke", "Motiv als Solo (Frage, Antwort, Frage); Bass und Hi-Hat blenden in Takt 31-35 aus, der Bass kommt in Takt 38-42 und die Hi-Hat in Takt 40-44 zurück; Wirbel in Takt 40"),
    ("F Voll", 40, 48, "alle acht", "Kick, Snare, Hi-Hat, Bass, Toms, Fläche, Glocke, Motiv (Antwort, Frage, Wendung); Kick, Snare, Hi-Hat und Bass blenden in Takt 45-48 aus (Snare ab Takt 45), Takt 48 endet im Wirbel, dann Takt 1 wieder leer"),
]


def kurve(pts):
    """Gewicht an der Stelle `pos` (Takte): Kosinus zwischen den Stuetzpunkten, ausserhalb der erste/letzte Wert."""
    def f(pos):
        if pos <= pts[0][0]:
            return pts[0][1]
        for (x0, g0), (x1, g1) in zip(pts, pts[1:]):
            if pos < x1:
                u = (pos - x0) / (x1 - x0)
                return g0 + (g1 - g0) * (0.5 - 0.5 * math.cos(math.pi * u))
        return pts[-1][1]
    return f


W = {k: kurve(v) for k, v in KURVEN.items()}


def setup():
    if os.environ.get("SILVERASH_STUECK"):    # Runde 19: Stueckkonfiguration (auch in den Pool-Prozessen)
        import importlib      # Runde 20: Modul waehlbar (Standard stuecke_r19, r20 setzt SILVERASH_MODUL=stuecke_r20)
        importlib.import_module(os.environ.get("SILVERASH_MODUL", "stuecke_r19")).anwenden(int(os.environ["SILVERASH_STUECK"]))
    B6.setup(BPM)
    B6.PIECES = PIECES
    B6.BED_GAIN = KURVEN["flaeche"]


def drum_events7():
    ev = []
    for b in ROLL_BARS:
        for s, g in ((0, 0.35), (4, 0.5), (8, 0.65), (12, 0.8), (14, 0.9), (15, 1.0)):
            ev.append((b * R.BAR + s * R.STEP, "tomB", g))

    def add(t, name, g, kurve_name):
        w = W[kurve_name](t / R.BAR)
        if w >= SCHWELLE:
            ev.append((t, name, g * w))

    for b in range(BARS):
        t0 = b * R.BAR
        cb = b % CYCLE
        add(t0, "kick", 1.0, "kick")
        if cb != 15:
            add(t0 + 10 * R.STEP, "kick", 0.85, "kick")
            for s in (4, 12):
                add(t0 + s * R.STEP, "snare", 1.0, "snare")
        else:
            add(t0 + 4 * R.STEP, "snare", 1.0, "snare")
        if cb in FILLS:
            add(t0 + 7 * R.STEP, "kick", 0.7, "kick")
            ev.append((t0 + 13 * R.STEP, "tomE", 0.6))
            ev.append((t0 + 14 * R.STEP, "tomE", 0.8))
        elif cb != 15:
            add(t0 + 7 * R.STEP, "ghost", 0.5, "snare")
            add(t0 + 15 * R.STEP, "ghost", 0.4, "snare")
        if cb == 15:
            for s, g in ((8, 0.5), (10, 0.6), (12, 0.7), (13, 0.8), (14, 0.9), (15, 1.0)):
                ev.append((t0 + s * R.STEP, "tomE", g))
        for s in range(16):
            add(t0 + s * R.STEP, "hat", 0.55 if s % 2 == 0 else 0.28, "hat")
    return ev


def bass_events7():
    ev = []
    for b in range(BARS):
        ch = B6.chord_of(b)
        t0 = b * R.BAR

        def add(t, name, g):
            w = W["bass"](t / R.BAR)
            if w >= SCHWELLE:
                ev.append((t, name, g * w))
        if b in BASS_FIRST:
            add(t0, "stossA%d" % ch, 0.7)
        else:
            add(t0, "stossA%d" % ch, 1.0)
            add(t0 + 3 * R.STEP, "stossA%d" % ch, 0.6)
        add(t0 + 10 * R.STEP, "stossB%d" % ch, 0.9)
    return ev


# --- Rendern ---------------------------------------------------------------------------------------------------------

def _motiv_a(a):
    m, d, v, k = a
    return B6.chor_stimme6(m, d, v, k, ATT_A, REL_A)


def _motiv_b(a):
    m, d, v, k = a
    return B6.chor_stimme6(m, d, v, k, ATT_B, REL_B)


def rohschichten7(pool, cache):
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
        bell_notes = [((c * CYCLE + b) * R.BAR, 8.0, m, v) for c in range(BARS // CYCLE) for b, m, v in BELLS if (c, b) not in BELL_SKIP]
        raw = dict(choir=B6.render_par(pool, choir_notes, B6._chor_note), bell=B6.render_par(pool, bell_notes, B6._bell_note))
        if cache:
            Path(cache).write_bytes(pickle.dumps(raw))
    pad = 4.0
    gain = B6.bett_gain()
    choir = B6.choir_post6(raw["choir"][-n_of(pad):] + raw["choir"], R.FORMANT, R.LOW, pad)
    choir = [v * g for v, g in zip(choir, gain)]
    bell = raw["bell"]
    smp = R.kit()
    gains = {"kick": 1.0, "snare": 0.8, "ghost": 0.8, "tomE": 0.9, "tomB": 0.9, "hat": 0.22}
    ev = [(t, nm, g * gains[nm]) for t, nm, g in drum_events7()]
    hat_ev = [e for e in ev if e[1] == "hat"]
    rest = [e for e in ev if e[1] != "hat"]
    drums = R.hits(rest, smp, 101, 1.5)
    hats = R.hits(hat_ev, smp, 201, 1.5)
    bass = R.hits(bass_events7(), smp, 301, 0.0)
    notes = B6.motiv_notes6()
    motive = {}
    for nm, fn in (("a", _motiv_a), ("b", _motiv_b)):
        m_raw = B6.render_par(pool, notes, fn)
        motive[nm] = B6.choir_post6(m_raw[-n_of(pad):] + m_raw, R.FORMANT, B5.LOW_MOTIV, pad)
    rs = dict(bell=bell, choir=choir, bass=bass, drums=drums, hats=hats, motiv=motive["a"])
    return rs, motive["b"]


def motiv_schicht(x, peak=None):
    """Dieselbe Kette wie `R.schichten` fuer die Motivspur (Stereo, Hall, kein Gleichanteil).
    peak: Spitze, durch die geteilt wird (Fassung a: ihre eigene; Fassung b bekommt die von a, damit beide denselben Faktor haben)."""
    if peak is None:
        dry = R.stereo(x, R.MIX["motiv"], R.PANS["motiv"])
    else:
        l, r = pan([v / peak * R.lin(R.MIX["motiv"]) for v in x], R.PANS["motiv"])
        dry = [l, r]
    wet = R.hall(dry, R.MOTIV_SEND)
    return R.kein_gleichanteil([[a + K.WET * w for a, w in zip(d, ww)] for d, ww in zip(dry, wet)])


def bauen_par7(pool, sch):
    """Wie `B6.bauen_par`, gibt zusaetzlich die Kern-Kette (Bett, Schlagwerk, Bass ohne Motiv) im Endpegel zurueck."""
    kern = ["bett", "schlag", "bass"]
    mix_pre = sch["bett"]
    for k in kern[1:]:
        mix_pre = R.add2(mix_pre, sch[k])
    peak = max(max(abs(v) for v in c) for c in mix_pre)
    sc = R.lin(K.PEAK_DB) / peak
    jobs = [[[v * sc for v in c] for c in sch[k]] for k in kern] + [[[v * sc for v in c] for c in mix_pre]]
    res = pool.map(B6._kette, jobs, chunksize=1)
    ketten = dict(zip(kern, res[:3]))
    kern_sum = res[3]
    ketten["motiv"] = [[v * sc for v in c] for c in sch["motiv"]]
    total = R.add2(kern_sum, ketten["motiv"])
    mean_db = 10.0 * math.log10(sum(v * v for c in total for v in c) / (2 * R.N))
    pk = max(max(abs(v) for v in c) for c in total)
    g = min(R.lin(R.TARGET_MEAN_DB - mean_db), R.lin(R.PEAK_LIMIT_DB) / pk)
    scale = lambda ch: [[v * g for v in c] for c in ch]  # noqa: E731
    return scale(total), {k: scale(ketten[k]) for k in ketten}, g, sc, scale(kern_sum)


# --- Ablauf ------------------------------------------------------------------------------------------------------------

def teil_gewichte():
    """Mittleres Gewicht je Teil und Instrument (Kurven je 1/16 Takt abgetastet); Glocke und Motiv ueber Einsaetze im Teil."""
    bar = 2.0
    zeilen = []
    for name, a, b, _, _ in PIECES:
        row = {}
        for k in ("kick", "snare", "hat", "bass", "flaeche"):
            row[k] = sum(W[k](a + (i + 0.5) / 16) for i in range((b - a) * 16)) / ((b - a) * 16)
        row["tom"] = 1.0
        row["glocke"] = sum(1 for c in range(BARS // CYCLE) for bb, _, _ in BELLS if (c, bb) not in BELL_SKIP and a <= c * CYCLE + bb < b)
        row["motiv"] = sum(1 for n, s in MOTIV_PLAN if a <= s < b)
        zeilen.append((name, a, b, row))
    return zeilen, bar


def status(k, v):
    if k in ("glocke", "motiv"):
        return "fehlt" if v == 0 else "da (%d Einsätze)" % v
    if k == "tom":
        return "da"
    return "fehlt (%.2f)" % v if v < 0.5 else ("da (%.2f)" % v if v >= 0.9 else "teils (%.2f)" % v)


NAMEN = (("kick", "Kick"), ("snare", "Snare"), ("hat", "Hi-Hat"), ("tom", "Toms"), ("bass", "Bass"),
         ("flaeche", "Chorfläche"), ("glocke", "Glocke"), ("motiv", "Chor-Motiv"))


def ablauf(pfad):
    bar = 240.0 / BPM
    z = ["# Ablaufplan Hub-Stück, Runde 7 (#907)", "",
         "%d BPM, 4/4, %d Takte = %.0f s, ein Loop; Takt 1 folgt nahtlos auf Takt %d. Tonhöhe, Kick, Snare und alle Klänge wie r5-a." % (BPM, BARS, BARS * bar, BARS),
         "Acht Instrumente: Kick, Snare, Hi-Hat, Toms, Bass, Chorfläche, Glocke, Chor-Motiv. Jedes hat eine eigene Gewichtskurve (Kosinus, in Takten), kein Instrument schaltet hart.",
         "", "| Teil | Takte | Sekunden | Was passiert |", "|---|---|---|---|"]
    for name, a, b, _, txt in PIECES:
        z.append("| %s | %d-%d | %.0f-%.0f | %s |" % (name, a + 1, b, a * bar, b * bar, txt))
    z += ["", "## Was in jedem Teil fehlt", "",
          "Gezählt wird je Instrument das mittlere Gewicht über den Teil (0 = stumm, 1 = voll): unter 0,5 gilt es als fehlend, 0,5 bis 0,9 als teils da (ein- oder ausblendend). Glocke und Chor-Motiv zählen nach ihren Einsätzen im Teil. Toms kommen in jedem Teil (Fills und Wirbel).", "",
          "| Teil | " + " | ".join(n for _, n in NAMEN) + " | fehlt |", "|---|" + "---|" * (len(NAMEN) + 1)]
    zeilen, _ = teil_gewichte()
    for name, a, b, row in zeilen:
        fehlt = [n for k, n in NAMEN if (row[k] == 0 if k in ("glocke", "motiv") else row[k] < 0.5)]
        z.append("| %s | " % name + " | ".join(status(k, row[k]) for k, _ in NAMEN) + " | **%s** (%d) |" % (", ".join(fehlt) or "nichts", len(fehlt)))
    z += ["", "## Gewichtskurven (Takt, Gewicht; Kosinus dazwischen)", ""]
    for k, pts in KURVEN.items():
        z.append("- %s: " % k + ", ".join("Takt %d: %.0f" % (x + 1, g) if x < BARS else "Takt 49: %.0f" % g for x, g in pts))
    z += ["- Glocke: Einsätze in Takt " + ", ".join(str(c * CYCLE + b + 1) for c in range(BARS // CYCLE) for b, _, _ in BELLS if (c, b) not in BELL_SKIP) + " (Takt 17 entfällt).",
          "- Chor-Motiv: " + ", ".join("%s ab Takt %d" % (n, s + 1) for n, s in MOTIV_PLAN) + ".",
          "- Tom-Wirbel in Takt 8 und 40, Fills in Takt 4, 6, 10, 14 (und 20, 22, 26, 30, 36, 38, 42, 46), Wirbel am Rundenende in Takt 16, 32, 48.", ""]
    Path(pfad).write_text("\n".join(z), encoding="utf-8")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--aus", required=True)
    ap.add_argument("--ablauf", action="store_true")
    ap.add_argument("--pegel", action="store_true")
    a = ap.parse_args()
    out = Path(a.aus)
    setup()
    if a.ablauf:
        ablauf(out / "ablauf-r7.md")
        return
    cache = os.environ.get("SILVERASH_MUSIK_CACHE")
    cpath = Path(cache) / ("b907-r7-bett-%d.pkl" % BPM) if cache else None
    (out / "stems").mkdir(parents=True, exist_ok=True)
    with Pool(8) as pool:
        rs, motiv_b = rohschichten7(pool, cpath)
        pk_a = max(abs(v) for v in rs["motiv"])
        pk_b = max(abs(v) for v in motiv_b)
        print("Motiv roh: Spitze a %.4f, Spitze b %.4f (Verhaeltnis b/a %.4f)" % (pk_a, pk_b, pk_b / pk_a), flush=True)
        sch = R.schichten(rs)
        print(R.pegel_ausgabe(sch, "Schichten vor der Kette"), flush=True)
        if a.pegel:
            return
        chk = motiv_schicht(rs["motiv"], pk_a)
        print("Pruefung Motivkette gegen R.schichten: max Abweichung %.3g" % max(abs(x - y) for c, d in zip(chk, sch["motiv"]) for x, y in zip(c, d)), flush=True)
        del chk
        sch_b = motiv_schicht(motiv_b, pk_a)
        del rs
        res_a, stems, g, sc, kern = bauen_par7(pool, sch)
    del sch
    mot_b = [[v * sc * g for v in c] for c in sch_b]
    res_b = R.add2(kern, mot_b)
    print(R.pegel_ausgabe(stems, "Stems im Endpegel (a)"), flush=True)
    print("Faktor sc %.3f g %.3f" % (sc, g), flush=True)
    for nm, res in (("a", res_a), ("b", res_b)):
        mean_db = 10 * math.log10(sum(v * v for c in res for v in c) / (2 * R.N))
        pk = max(abs(v) for c in res for v in c)
        print("Fassung %s: Mittel %.2f dBFS, Spitze %.2f dBFS" % (nm, mean_db, 20 * math.log10(pk)), flush=True)
        print(B6.pegel_je_teil(res, "Pegel je Teil (Mischung %s)" % nm), flush=True)
    for k in stems:
        print(B6.pegel_je_teil(stems[k], "Pegel je Teil (Stem %s)" % k), flush=True)
    print(B6.pegel_je_teil(mot_b, "Pegel je Teil (Stem motiv b)"), flush=True)
    diff = max(abs((x - y) - (m1 - m2)) for c1, c2, c3, c4 in zip(res_a, res_b, stems["motiv"], mot_b)
               for x, y, m1, m2 in zip(c1, c2, c3, c4))
    print("Pruefung gleiche Spuren: max |(a - b) - (Motiv a - Motiv b)| = %.3g" % diff, flush=True)
    print("Naht a:", R.naht(res_a), flush=True)
    print("Naht b:", R.naht(res_b), flush=True)
    sha = []
    R.schreiben(out, "hub-r7-a", res_a, sha)
    R.schreiben(out, "hub-r7-b", res_b, sha)
    for k, nm in (("bett", "bett"), ("schlag", "schlagwerk"), ("bass", "bass"), ("motiv", "motiv")):
        print("Naht %s:" % nm, R.naht(stems[k]), flush=True)
        R.schreiben(out / "stems", "hub-r7-a-" + nm, stems[k], sha)
    print("Naht motiv b:", R.naht(mot_b), flush=True)
    R.schreiben(out / "stems", "hub-r7-b-motiv", mot_b, sha)
    with open(out / "wav-r7.sha256", "w", encoding="utf-8", newline="\n") as h:
        h.write("\n".join(sha) + "\n")
    print("FERTIG", flush=True)


if __name__ == "__main__":
    main()
