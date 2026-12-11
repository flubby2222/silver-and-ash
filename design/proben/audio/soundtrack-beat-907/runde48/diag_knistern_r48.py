"""Runde 48 (Issue #907): Knistern-Ursache durch Messung. Misst die Knistern-Kennzahl (Klickzahl >= 7, Spitze im 4-kHz-Hochpass >= -75 dBFS, je Sekunde, klick_r47.py)
je Stem und je Mischungsstufe, jeweils mit der Endverstaerkung des Stuecks auf Ausgabepegel gebracht (damit der Schwellenpegel -75 dBFS vergleichbar ist).
Aufruf: python diag_knistern_r48.py --tmp <ordner mit stems47-a.pkl> --var a --ogg <datei.ogg> [--basis <musik-katakomben.ogg>] [--aus <json>]
Signale: basis (Datei), basis_duck, herz, synth, gegen, mix_roh (Summe), stueck (Gleitkomma vor Ogg), ogg (dekodiert).
Ausgabe je Signal und Kanal: Knistern je s, Zahl der Stellen, Stellen in den ersten 8 s und in den gemeldeten Fenstern (16, 18, 40, 62 s +-0,5 s).
"""
import argparse
import array
import json
import pickle
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent / "runde47"))
import klick_r47 as KL  # noqa: E402

PEGEL = -75.0
FENSTER = [(16.0, 0.5), (18.0, 0.5), (40.0, 0.5), (62.0, 0.5)]


def job(a):
    name, c, x = a
    r = KL.messen([x])[0]
    kn = [s for s in r["knisterstellen"] if s[2] >= PEGEL]
    return name, c, dict(
        je_s=round(len(kn) / (len(x) / KL.SR), 3), n=len(kn), klicks=len([s for s in r["stellen"] if s[2] >= PEGEL]),
        erste8=len([s for s in kn if s[0] < 8.0]),
        fenster={"%g" % t: len([s for s in kn if abs(s[0] - t) <= w]) for t, w in FENSTER},
        stellen=[(round(s[0], 4), round(s[1], 1), round(s[2], 1)) for s in kn])


def signale(a):
    sd = pickle.loads((Path(a.tmp) / ("%s-%s.pkl" % (a.praefix, a.var))).read_bytes())
    g = 10 ** (sd["g_db"] / 20.0)
    kv = sd["kurve"]
    out = {}
    out["basis"] = KL.lade(a.basis)
    out["basis_duck"] = [[v * g for v in c] for c in sd["basis_duck"]]
    for k, (l, r) in sd["stems"].items():
        out[k] = [[v * kv[i] * g for i, v in enumerate(l)], [v * kv[i] * g for i, v in enumerate(r)]]
    out["mix_roh"] = [[v * g for v in c] for c in sd["mix_roh"]]
    out["stueck"] = [list(c) for c in sd["stueck"]]
    out["ogg"] = KL.lade(a.ogg)
    return out


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--tmp", required=True)
    ap.add_argument("--var", default="a")
    ap.add_argument("--praefix", default="stems47")
    ap.add_argument("--ogg", required=True)
    ap.add_argument("--basis", default=str(HERE.parents[4] / "assets" / "audio" / "musik-katakomben.ogg"))
    ap.add_argument("--aus", default=None)
    a = ap.parse_args()
    sig = signale(a)
    jobs = [(n, c, array.array("f", x[c])) for n, x in sig.items() for c in (0, 1)]
    res = {}
    with ProcessPoolExecutor(max_workers=8) as ex:
        for n, c, r in ex.map(job, jobs):
            res.setdefault(n, [None, None])[c] = r
    for n in sig:
        for c in (0, 1):
            r = res[n][c]
            print("%-10s kanal %d: Knistern %.3f je s (%d Stellen), erste 8 s: %d, Fenster %s" % (n, c, r["je_s"], r["n"], r["erste8"], r["fenster"]))
    if a.aus:
        Path(a.aus).write_text(json.dumps(res, indent=1), encoding="utf-8")


if __name__ == "__main__":
    main()
