"""Hoerprobe Soundtrack mit Beat, Runde 11 (Issue #907): hub-r9-b, das rasselnde Schlagwerk durch tonale Instrumente ersetzt.

Aufruf:  python bauen_r11.py --aus <ordner> --tmp <ordner> [--pegel] [--proben]
Umgebungsvariable SILVERASH_MUSIK_CACHE: Ordner mit dem zwischengespeicherten Chorbett und roh-r8.pkl.

Ausgang ist `bauen_r9.STUFEN["b"]` (r9-b). Ton fuer Ton, Rhythmus, Gewichtskurven, Samen und Jitter bleiben: Die Schlagwerk-Spuren werden mit
denselben Ereignissen und denselben Zufallsstreuungen (Samen 101 / 201, 1,5 ms) neu gerendert, nur die Klangdatei der ersetzten Stimmen ist eine andere.
Nach Messung (messen_r11.py) rasseln Snare, Geisterschlag (Teppich, Stockanschlag) und Hi-Hat (reines Rauschen); Kick und Toms sind tonal.
  a: Snare und Geisterschlag -> gedaempftes Pizzicato einer tiefen Saite (235,5 Hz), Hi-Hat -> Holzstab. Kick und Toms bleiben.
  b: zusaetzlich Kick -> Pauke (41,7 Hz), Toms -> Pizzicato (82,4 und 61,8 Hz).
Keine Klangquelle der Ersatzstimmen ist Rauschen (alles additiv aus Sinus-Teiltoenen, Huellkurven ohne Zufall).
Pegel: Jede Ersatzstimme wird auf den Effektivwert der ersetzten Stimme (ganze Spur, trocken) gebracht; die Schicht behaelt den gemeinsamen Faktor von r9-b.
Danach regelt eine gemeinsame Verstaerkung die Lautheit auf die von r9-b (Ziel gemessen an runde9/hub-r9-b-2x.ogg).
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

import bauen_r9 as B9  # noqa: E402,I001
import bauen_r8 as B8  # noqa: E402
import bauen_r7 as B7  # noqa: E402
import bauen_r3 as R  # noqa: E402
import bauen_r6 as B6  # noqa: E402
from synth import SR, n_of  # noqa: E402

B_R9B = dict(B9.STUFEN["b"])
GAINS = {"kick": 1.0, "snare": 0.8, "ghost": 0.8, "tomE": 0.9, "tomB": 0.9, "hat": 0.22}
# Gemessene Grundtonhoehen (messen_r11.py, Spektralspitze): Snare 235,5 Hz, Geisterschlag 236,2 Hz, Kick 41,7 Hz, tomE 82,4 Hz, tomB 61,8 Hz
F_SNARE, F_GHOST, F_KICK, F_TOME, F_TOMB = 235.5, 236.2, 41.7, 82.4, 61.8
F_HAT = 3951.1  # H7: die Hi-Hat hat keine Grundtonhoehe (Schwerpunkt 8182 Hz); naechstes H eine Oktave unter dem Schwerpunkt
STIMMEN = {"a": ("snare", "ghost", "hat"), "b": ("snare", "ghost", "hat", "kick", "tomE", "tomB")}


def zupf(f0, tau1, dur, pos=0.18, b_inharm=1.5e-4, hmax=9000.0, anschlag=0.0008):
    """Gedaempftes Pizzicato einer tiefen Saite: additive Teiltoene (leicht gespreizt), Anzupfstelle bei `pos` der Saitenlaenge (fehlende Teiltoene),
    hoehere Teiltoene klingen schneller ab. Keine Zufallswerte, kein Rauschen."""
    n = n_of(dur)
    out = [0.0] * n
    k = 1
    while k <= 20:
        fk = f0 * k * math.sqrt(1.0 + b_inharm * k * k)
        if fk > hmax:
            break
        a = (1.0 / k ** 1.1) * abs(math.sin(math.pi * k * pos))
        tau = tau1 / (1.0 + 0.45 * (k - 1))
        w = 2 * math.pi * fk / SR
        for i in range(n):
            t = i / SR
            e = math.exp(-t / tau)
            if e < 1e-4:
                break
            out[i] += a * e * math.sin(w * i)
        k += 1
    return [v * min(1.0, (i / SR) / anschlag) for i, v in enumerate(out)]


def holzstab(f, tau=0.007, dur=0.08):
    """Kurzer Holzstab-Ton: Grundton und ein zweiter, gestimmter Teilton (3,99 x), schneller Abfall. Reine Sinus-Teiltoene."""
    n = n_of(dur)
    out = [0.0] * n
    for ratio, amp, tk in ((1.0, 1.0, tau), (3.99, 0.3, tau * 0.45)):
        w = 2 * math.pi * f * ratio / SR
        for i in range(n):
            t = i / SR
            out[i] += amp * math.exp(-t / tk) * math.sin(w * i)
    return [v * min(1.0, (i / SR) / 0.0003) for i, v in enumerate(out)]


def pauke(f0, dur=0.9):
    """Pauke: Grundton f0 (faellt in den ersten 40 ms um 30 % auf f0), dazu die Fell-Moden 1,5 / 1,99 / 2,44 x leiser und kuerzer, weicher Einsatz (2 ms),
    leichte Saettigung. Kein Klick, kein Rauschen."""
    n = n_of(dur)
    out = [0.0] * n
    for ratio, amp, tk in ((1.0, 1.0, 0.16), (1.5, 0.30, 0.09), (1.99, 0.22, 0.06), (2.44, 0.10, 0.04)):
        ph = 0.0
        for i in range(n):
            t = i / SR
            e = math.exp(-t / tk)
            if e < 1e-4:
                break
            ph += f0 * ratio * (1.0 + 0.30 * math.exp(-t / 0.014)) / SR
            out[i] += amp * e * math.sin(2 * math.pi * ph)
    out = [math.tanh(1.2 * v * min(1.0, (i / SR) / 0.002)) for i, v in enumerate(out)]
    return R._fade(out)


def ersatz(name):
    if name == "snare":
        return zupf(F_SNARE, 0.10, 0.4)
    if name == "ghost":
        return zupf(F_GHOST, 0.06, 0.2)
    if name == "hat":
        return holzstab(F_HAT)
    if name == "kick":
        return pauke(F_KICK)
    if name == "tomE":
        return zupf(F_TOME, 0.17, 0.8, pos=0.16)
    if name == "tomB":
        return zupf(F_TOMB, 0.17, 0.8, pos=0.16)
    raise KeyError(name)


def rms(x):
    return math.sqrt(sum(v * v for v in x) / len(x))


def kit_neu(kit0, namen, ev):
    """Kopie des Kits mit den Ersatzstimmen; jede auf den Effektivwert der ersetzten Stimme (ganze Spur, trocken, ohne Streuung) gebracht."""
    kit = dict(kit0)
    faktor = {}
    for nm in namen:
        e = [x for x in ev if x[1] == nm]
        neu = ersatz(nm)
        r0 = rms(R.hits(e, kit0, 5, 0.0))
        r1 = rms(R.hits(e, dict(kit0, **{nm: neu}), 5, 0.0))
        f = r0 / r1
        faktor[nm] = f
        kit[nm] = [v * f for v in neu]
    return kit, faktor


def drums_neu(rs0, kit, ev):
    """Schlagwerk-Spuren wie `B7.rohschichten7`, aber mit dem neuen Kit; danach so skaliert, dass der gemeinsame Faktor in `R.schichten` derselbe bleibt wie in r9-b."""
    hat_ev = [e for e in ev if e[1] == "hat"]
    rest = [e for e in ev if e[1] != "hat"]
    drums = R.hits(rest, kit, 101, 1.5)
    hats = R.hits(hat_ev, kit, 201, 1.5)
    pk0 = max(abs(a + b) for a, b in zip(rs0["drums"], rs0["hats"]))
    pk1 = max(abs(a + b) for a, b in zip(drums, hats))
    rs = dict(rs0)
    rs["drums"] = drums
    rs["hats"] = hats
    return rs, pk1 / pk0, pk0, pk1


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
    ev = [(t, nm, g * GAINS[nm]) for t, nm, g in B7.drum_events7()]
    with Pool(8) as pool:
        rss = {}
        for st in a.stufen:
            kit, faktor = kit_neu(kit0, STIMMEN[st], ev)
            rs, k, pk0, pk1 = drums_neu(rs0, kit, ev)
            # `R.schichten` teilt durch die Spitze des Schlagwerks: R.MIX["drums"] um deren Aenderung anheben, damit der gemeinsame Faktor der von r9-b bleibt
            korr = 20 * math.log10(k)
            rss[st] = (rs, kit, korr)
            print("Stufe %s: Abgleich je Stimme (Faktor auf den Effektivwert der ersetzten Stimme): %s; Spitze Schlagwerk r9-b %.4f, neu %.4f (Korrektur MIX drums %+.2f dB)"
                  % (st, {n: round(v, 3) for n, v in faktor.items()}, pk0, pk1, korr), flush=True)
        unit0 = B8.einheiten(pool, B8.trocken_roh(rs0, motiv_b, pk_a, kit0))
        mix = B8.mit_stufe(B_R9B)
        tab = {"r9-b": B8.trocken_pegel(B8.trocken_roh(rs0, motiv_b, pk_a, kit0), unit0, mix)}
        for st, (rs, kit, korr) in rss.items():
            roh = B8.trocken_roh(rs, motiv_b, pk_a, kit)
            tab["r11-" + st] = B8.trocken_pegel(roh, B8.einheiten(pool, roh), dict(mix, drums=mix["drums"] + korr))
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
                R.schreiben(out / "stems", "hub-r11-%s-%s" % (st, k), stems[k], sha)
            print(B6.pegel_je_teil(res, "Pegel je Teil (Mischung %s)" % st), flush=True)
            R.schreiben(out, "hub-r11-%s-2x" % st, doppelt, sha)
            del sch, res, stems, kern
        with open(out / "wav-r11.sha256", "w", encoding="utf-8", newline="\n") as h:
            h.write("\n".join(sha) + "\n")
    print("FERTIG", flush=True)


if __name__ == "__main__":
    main()
