"""Hoerprobe Soundtrack mit Beat, Runde 13 (Issue #907): hub-r9-b, nur Snare und Geisterschlag durch einen elektronischen Klang ersetzt.

Aufruf:  python bauen_r13.py --aus <ordner> --tmp <ordner> [--pegel] [--stufen ab]
Umgebungsvariable SILVERASH_MUSIK_CACHE: Ordner mit dem zwischengespeicherten Chorbett und roh-r8.pkl (entsteht bei `bauen_r10.py --pegel`).

Urteil des Menschen zu den Einzelproben von r9-b: "snare und geisterschlag sinds. Versuch die durch was synthetisches zu ersetzen." Dazu frueher:
"nicht mit einem literal instrument. Einfach ein anderes synthetisches sample", "selber pitch", "das rasseln des schlagwerks gefaellt mir nicht".
Messung (messen_r11.py): Snare und Geisterschlag rauschen (Teppich 1,4 bis 6,5 kHz, Stockanschlag). Also: Kick, Toms, Hi-Hat und alles andere bleiben
bitgleich wie in r9-b; nur Snare und Geisterschlag sind neue Klaenge, gleiche Einsaetze, Anschlagstaerken, Samen und Jitter (`bauen_r11.drums_neu`).
Grundton ist der Koerperton der alten Snare (235 Hz). Keine Rauschquelle, kein Zufall, kein Nachbau eines echten Instruments.
  a: Tonaler Synth-Schlag: Sinus-/Dreieck-Koerper mit schnellem Tonhoehenabfall (+35 % am Anfang, 10 ms) und einem kurzen oberen Teilton (2,14 x,
     wie der dritte Fell-Modus der alten Snare); Huellkurve ohne Rauschen, leichte Saettigung.
  b: Elektronischer FM-/Rim-Schlag: Traeger auf dem Koerperton, Modulator im unganzzahligen Verhaeltnis 3,41, der Modulationsindex faellt in wenigen
     Millisekunden von 6 auf 0,2 (heller metallischer Anschlag, danach fast ein reiner Sinus), dazu ein kurzer Klick (Sinus 2,9 kHz, 1 ms).
Geisterschlag = dieselbe Bauart mit den kuerzeren Ausklingzeiten des alten Geisterschlags (Koerper 22 statt 30 ms) und Pegel 0,9.
Pegel: jede Ersatzstimme wird auf den Effektivwert der ersetzten Stimme (ganze Spur, trocken) gebracht; danach regelt eine gemeinsame Verstaerkung die
Lautheit auf die von r9-b.
"""
import argparse
import math
import os
import pickle
import sys
from multiprocessing import Pool
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

import bauen_r11 as B11  # noqa: E402,I001
import bauen_r9 as B9  # noqa: E402
import bauen_r8 as B8  # noqa: E402
import bauen_r7 as B7  # noqa: E402
import bauen_r3 as R  # noqa: E402
import bauen_r6 as B6  # noqa: E402
from synth import SR, n_of  # noqa: E402

B_R9B = B11.B_R9B
F_KOERPER = 235.0           # Koerperton der alten Snare (bauen_r5.kit5a, gemessene Spitze 235,5 Hz)
STIMMEN = ("snare", "ghost")
DROP_A, DROP_A_TAU = 0.35, 0.010       # Tonhoehenabfall Fassung a
DROP_B, DROP_B_TAU = 0.15, 0.012       # Tonhoehenabfall Fassung b
# Feinabgleich nach der Abstandsmessung (dB)
TRIM_DB = {"a": 0.0, "b": 0.0}
# Zeitkonstanten (s): (Fassung, Stimme) -> tau des Koerpers; nach messen_r13.py auf die Ausklingzeit der alten Stimme abgeglichen
TAU = {("a", "snare"): 0.030, ("a", "ghost"): 0.021, ("b", "snare"): 0.026, ("b", "ghost"): 0.019}
PEGEL = {"snare": 1.0, "ghost": 0.9}
DAUER = {"snare": 0.4, "ghost": 0.2}


def _phase(f0, drop, tau_drop, n):
    ph = 0.0
    out = []
    for i in range(n):
        t = i / SR
        ph += f0 * (1.0 + drop * math.exp(-t / tau_drop)) / SR
        out.append(ph)
    return out


def _dreieck(ph):
    """Dreieckwelle aus der Phase (Umdrehungen)."""
    x = ph - math.floor(ph + 0.5)
    return 4.0 * abs(x) - 1.0


def synth_schlag(tau, dur, level=1.0, f0=F_KOERPER, sat=1.4):
    """Fassung a: Sinus-/Dreieck-Koerper mit Tonhoehenabfall, kurzer oberer Teilton (2,14 x), kein Rauschen."""
    n = n_of(dur)
    ph = _phase(f0, DROP_A, DROP_A_TAU, n)
    ph2 = _phase(f0 * 2.14, DROP_A, DROP_A_TAU, n)
    out = []
    for i in range(n):
        t = i / SR
        a = min(1.0, t / 0.0015)
        k = (0.7 * math.sin(2 * math.pi * ph[i]) + 0.3 * _dreieck(ph[i])) * math.exp(-t / tau)
        o = 0.35 * math.sin(2 * math.pi * ph2[i]) * math.exp(-t / (tau * 0.5))
        out.append(math.tanh(sat * a * (k + o) * level))
    return R._fade(out)


def fm_schlag(tau, dur, level=1.0, f0=F_KOERPER, ratio=3.41, index0=6.0, index_tau=0.005, index_rest=0.2, klick=0.25, klick_f=2900.0, sat=1.3):
    """Fassung b: FM-Schlag (Traeger auf dem Koerperton, unganzzahliger Modulator, schnell fallender Index) und kurzer Sinus-Klick; kein Rauschen."""
    n = n_of(dur)
    ph = _phase(f0, DROP_B, DROP_B_TAU, n)
    out = []
    for i in range(n):
        t = i / SR
        a = min(1.0, t / 0.0008)
        idx = index_rest + index0 * math.exp(-t / index_tau)
        s = math.sin(2 * math.pi * ph[i] + idx * math.sin(2 * math.pi * ph[i] * ratio)) * math.exp(-t / tau)
        s += klick * math.sin(2 * math.pi * klick_f * t) * math.exp(-t / 0.001)
        out.append(math.tanh(sat * a * s * level))
    return R._fade(out)


def ersatz(nm, st):
    tau = TAU[(st, nm)]
    if st == "a":
        return synth_schlag(tau, DAUER[nm], PEGEL[nm])
    return fm_schlag(tau, DAUER[nm], PEGEL[nm])


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--aus", required=True)
    ap.add_argument("--tmp", required=True)
    ap.add_argument("--pegel", action="store_true")
    ap.add_argument("--stufen", default="ab")
    a = ap.parse_args()
    out = Path(a.aus)
    B7.setup()
    B8.MIX0.update(R.MIX)
    ziel = B9._lufs_datei(["-i", str(HERE / "runde9" / "hub-r9-b-2x.ogg")])
    print("Ziel-Lautheit (r9-b, Datei):", ziel, "LUFS", flush=True)
    cache = os.environ["SILVERASH_MUSIK_CACHE"]
    rs0, motiv_b = pickle.loads((Path(cache) / "roh-r8.pkl").read_bytes())
    pk_a = max(abs(v) for v in rs0["motiv"])
    kit0 = R.kit()
    ev = [(t, nm, g * B11.GAINS[nm]) for t, nm, g in B7.drum_events7()]
    with Pool(8) as pool:
        rss = {}
        for st in a.stufen:
            kit = dict(kit0)
            faktor = {}
            for nm in STIMMEN:
                e = [x for x in ev if x[1] == nm]
                neu = ersatz(nm, st)
                r0 = B11.rms(R.hits(e, kit0, 5, 0.0))
                r1 = B11.rms(R.hits(e, dict(kit0, **{nm: neu}), 5, 0.0))
                faktor[nm] = r0 / r1 * 10 ** (TRIM_DB[st] / 20)
                kit[nm] = [v * faktor[nm] for v in neu]
            rs, k, pk0, pk1 = B11.drums_neu(rs0, kit, ev)
            korr = 20 * math.log10(k)
            rss[st] = (rs, kit, korr)
            print("Stufe %s: Abgleich je Stimme: %s; Spitze Schlagwerk r9-b %.4f, neu %.4f (Korrektur MIX drums %+.2f dB)"
                  % (st, {n: round(v, 3) for n, v in faktor.items()}, pk0, pk1, korr), flush=True)
        unit0 = B8.einheiten(pool, B8.trocken_roh(rs0, motiv_b, pk_a, kit0))
        mix = B8.mit_stufe(B_R9B)
        tab = {"r9-b": B8.trocken_pegel(B8.trocken_roh(rs0, motiv_b, pk_a, kit0), unit0, mix)}
        for st, (rs, kit, korr) in rss.items():
            roh = B8.trocken_roh(rs, motiv_b, pk_a, kit)
            tab["r13-" + st] = B8.trocken_pegel(roh, B8.einheiten(pool, roh), dict(mix, drums=mix["drums"] + korr))
        for k, v in tab.items():
            print(k, " | ".join("%s %.1f (Abstand %+.1f)" % (i, d, d - v["Chorfläche"]) for i, d in v.items()), flush=True)
        if a.pegel:
            return
        sha = []
        for st, (rs, kit, korr) in rss.items():
            rs = dict(rs)
            rs["motiv"] = motiv_b
            B8.mit_stufe(B_R9B)
            R.MIX["drums"] += korr
            sch = R.schichten(rs)
            sch["motiv"] = B7.motiv_schicht(motiv_b, pk_a)
            res, stems, g, sc, kern = B7.bauen_par7(pool, sch)
            l0 = B9.lufs([c + c for c in res], a.tmp, "m-" + st)
            dg = ziel - l0
            f = 10 ** (dg / 20.0)
            print("Stufe %s: Lautheit vor Nachregelung %.2f LUFS, Ziel %.2f, Nachregelung %+.2f dB" % (st, l0, ziel, dg), flush=True)
            res = [[v * f for v in c] for c in res]
            stems = {k: [[v * f for v in c] for c in s] for k, s in stems.items()}
            doppelt = [c + c for c in res]
            print("Lautheit danach %.2f LUFS" % B9.lufs(doppelt, a.tmp, "n-" + st), flush=True)
            mean_db = 10 * math.log10(sum(v * v for c in res for v in c) / (2 * R.N))
            print("Stufe %s: Mittel %.2f dBFS, Spitze %.2f dBFS, Faktor g %.3f, sc %.4f" % (st, mean_db, 20 * math.log10(max(abs(v) for c in res for v in c)), g, sc), flush=True)
            print(R.pegel_ausgabe(stems, "Stems im Endpegel (Stufe %s)" % st), flush=True)
            print("Naht %s:" % st, R.naht(res), flush=True)
            (out / "stems").mkdir(parents=True, exist_ok=True)
            for k in stems:
                print("Naht %s %s:" % (st, k), R.naht(stems[k]), flush=True)
                R.schreiben(out / "stems", "hub-r13-%s-%s" % (st, k), stems[k], sha)
            print(B6.pegel_je_teil(res, "Pegel je Teil (Mischung %s)" % st), flush=True)
            R.schreiben(out, "hub-r13-%s-2x" % st, doppelt, sha)
            del sch, res, stems, kern
        with open(out / "wav-r13.sha256", "w", encoding="utf-8", newline="\n") as h:
            h.write("\n".join(sha) + "\n")
    print("FERTIG", flush=True)


if __name__ == "__main__":
    main()
