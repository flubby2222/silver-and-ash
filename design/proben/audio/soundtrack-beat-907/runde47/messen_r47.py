"""Runde 47 (Issue #907): Helligkeits-Messung (Schwerpunkt, Schwerpunkt ab 200 Hz, Anteil ueber 3 kHz, Hoehenabfall) der Basis, der Stuecke r45/r46/r47 und der Elemente.
Die Werte von Basis, r45 und r46 kommen aus messung46.json (gleiche Messung, messraum_r46), neu gemessen werden die Stuecke r47 und die Stems von r47.
Aufruf: python messen_r47.py --tmp <ordner mit stems47-*.pkl> --aus <messung47.json> --dir47 <ordner mit kampf-r47-*.ogg>
"""
import argparse
import json
import pickle
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent / "runde46"))
sys.path.insert(0, str(HERE.parent))
import messraum_r46 as M  # noqa: E402


def job(args):
    key, kind, x = args
    if kind == "datei":
        return key, M.messen(x)
    return key, M.messen(None, stereo=[list(x[0]), list(x[1])], blind=False)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--tmp", required=True)
    ap.add_argument("--aus", required=True)
    ap.add_argument("--dir47", required=True)
    a = ap.parse_args()
    res = json.load(open(HERE.parent / "runde46" / "messung46.json"))
    jobs = []
    for v in ("a", "b"):
        jobs.append(("kampf-r47-%s" % v, "datei", str(Path(a.dir47) / ("kampf-r47-%s.ogg" % v))))
        sd = pickle.loads((Path(a.tmp) / ("stems47-%s.pkl" % v)).read_bytes())
        for k, st in sd["stems"].items():
            if v == "a" and k == "puls":
                continue
            jobs.append(("r47-%s-%s" % (v, k), "stem", st))
    with ProcessPoolExecutor(max_workers=8) as ex:
        for key, r in ex.map(job, jobs):
            res[key] = r
            print(key, r, flush=True)
    Path(a.aus).write_text(json.dumps(res, indent=1), encoding="utf-8")
    print("FERTIG", flush=True)


if __name__ == "__main__":
    main()
