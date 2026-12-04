"""Hoerprobe Soundtrack mit Beat, Runde 12 (Issue #907): hub-r9-b, nur Tom E und Tom B durch einen anderen synthetischen Trommelklang ersetzt.

Aufruf:  python bauen_r12.py --aus <ordner> --tmp <ordner> [--pegel] [--stufen ab]
Umgebungsvariable SILVERASH_MUSIK_CACHE: Ordner mit dem zwischengespeicherten Chorbett und roh-r8.pkl (entsteht bei `bauen_r10.py --pegel`).

Urteil des Menschen zu Runde 11: "Sollte nur die Drum ersetzen" / "Nur die Toms"; dazu "nicht mit einem literal instrument. Einfach ein anderes
synthetisches sample" und "selber pitch". Also: Kick, Snare, Ghost, Hi-Hat und alles andere bleiben Ton fuer Ton wie in r9-b; Tom E (82,4 Hz) und
Tom B (61,8 Hz) werden durch elektronische Tom-Klaenge ersetzt, die keine Nachbildung eines echten Instruments sind. Rhythmus, Einsatzzeiten,
Anschlagstaerken, Samen und Jitter sind die von r9-b (`bauen_r11.drums_neu`).
  a: Sinus-Tom (Art Drumcomputer): ein Sinus mit demselben Tonhoehenabfall wie die r9-b-Toms (+8 % am Anfang, Zeitkonstante 30 ms), ein einziger Abfall,
     leichte Saettigung (tanh) fuer ungerade Obertoene; keine Fell-Moden, kein Klick.
  b: FM-Tom: Traeger auf dem Grundton (selber Tonhoehenabfall), Modulator im unganzzahligen Verhaeltnis, Modulationsindex faellt schnell: heller, metallischer
     Anschlag, der in einen fast reinen Sinus ausklingt.
In beiden gibt es keine Rauschquelle (alles Sinus, Huellkurven ohne Zufall). Die Ausklingzeit auf -20 dB ist auf die der r9-b-Toms eingestellt
(Tom E 120 ms, Tom B 100 ms, gemessen mit messen_r12_toms.py), die Lautstaerke je Stimme auf den Effektivwert der ersetzten Stimme.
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
F_TOME, F_TOMB = 82.4, 61.8
GLIDE, GLIDE_TAU = 0.08, 0.030   # Tonhoehenabfall der r9-b-Toms (bauen_r3.tom3)
STIMMEN = ("tomE", "tomB")
# Feinabgleich nach der Abstandsmessung (dB): b lag nach dem Effektivwert-Abgleich 0,2 dB ueber den r9-b-Toms (-11,5 statt -11,7), soll nicht davor liegen
TRIM_DB = {"a": 0.0, "b": -0.25}
# Zeitkonstanten (s), nach messen_r12_toms.py auf die Ausklingzeit der r9-b-Toms abgeglichen: (Fassung, Stimme) -> tau
TAU = {("a", "tomE"): 0.041, ("a", "tomB"): 0.035, ("b", "tomE"): 0.049, ("b", "tomB"): 0.043}


def _traeger(f0, n):
    """Phase des Traegers mit dem Tonhoehenabfall der r9-b-Toms."""
    ph = 0.0
    out = []
    for i in range(n):
        t = i / SR
        ph += 2 * math.pi * f0 * (1.0 + GLIDE * math.exp(-t / GLIDE_TAU)) / SR
        out.append(ph)
    return out


def sinus_tom(f0, tau, dur=0.8, sat=1.6):
    n = n_of(dur)
    ph = _traeger(f0, n)
    out = []
    for i in range(n):
        t = i / SR
        e = math.exp(-t / tau) * min(1.0, t / 0.002)
        out.append(math.tanh(sat * e * math.sin(ph[i])))
    return R._fade(out)


def fm_tom(f0, tau, dur=0.8, ratio=2.76, index0=3.0, index_tau=0.018, index_rest=0.15):
    n = n_of(dur)
    ph = _traeger(f0, n)
    out = []
    for i in range(n):
        t = i / SR
        e = math.exp(-t / tau) * min(1.0, t / 0.0015)
        idx = index_rest + index0 * math.exp(-t / index_tau)
        out.append(e * math.sin(ph[i] + idx * math.sin(ph[i] * ratio)))
    return R._fade(out)


def ersatz(nm, st):
    f0 = F_TOME if nm == "tomE" else F_TOMB
    if st == "a":
        return sinus_tom(f0, TAU[(st, nm)])
    return fm_tom(f0, TAU[(st, nm)])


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
            tab["r12-" + st] = B8.trocken_pegel(roh, B8.einheiten(pool, roh), dict(mix, drums=mix["drums"] + korr))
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
                R.schreiben(out / "stems", "hub-r12-%s-%s" % (st, k), stems[k], sha)
            print(B6.pegel_je_teil(res, "Pegel je Teil (Mischung %s)" % st), flush=True)
            R.schreiben(out, "hub-r12-%s-2x" % st, doppelt, sha)
            del sch, res, stems, kern
        with open(out / "wav-r12.sha256", "w", encoding="utf-8", newline="\n") as h:
            h.write("\n".join(sha) + "\n")
    print("FERTIG", flush=True)


if __name__ == "__main__":
    main()
