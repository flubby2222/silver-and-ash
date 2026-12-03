"""Runde 48 (Issue #907): Helligkeits-Messung (wie messen_r47.py) fuer kampf-r48-a/b und die Stems von r48; Basiswerte (Basis, r45, r46, r47) aus messung47.json.
Aufruf: python messen_r48.py --tmp <ordner mit stems48-*.pkl> --aus <messung48.json> --dir48 <ordner mit kampf-r48-*.ogg>"""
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
    ap.add_argument("--dir48", required=True)
    a = ap.parse_args()
    res = json.load(open(HERE.parent / "runde47" / "messung47.json"))
    jobs = []
    for v in ("a", "b"):
        jobs.append(("kampf-r48-%s" % v, "datei", str(Path(a.dir48) / ("kampf-r48-%s.ogg" % v))))
        sd = pickle.loads((Path(a.tmp) / ("stems48-%s.pkl" % v)).read_bytes())
        for k, st in sd["stems"].items():
            jobs.append(("r48-%s-%s" % (v, k), "stem", st))
    with ProcessPoolExecutor(max_workers=8) as ex:
        for key, r in ex.map(job, jobs):
            res[key] = r
            print(key, r, flush=True)
    Path(a.aus).write_text(json.dumps(res, indent=1), encoding="utf-8")
    print("FERTIG", flush=True)


if __name__ == "__main__":
    main()
