"""Runde 46 (Issue #907): Vorher/Nachher-Messung der Einbettung. Misst (messraum_r46) die Basis, die Stuecke r45 und r46 und die einzelnen Elemente (Stems aus den
Zwischendateien im Temp-Ordner) und rechnet die Nachhallzeit der Hall-Kette der Basis aus ihrer Impulsantwort (Schroeder-Rueckwaertsintegration).
Aufruf: python messen_r46.py --tmp <ordner mit r46-Stems> --tmp45 <ordner mit r45-Stems> --aus <ausgabe.json>
"""
import argparse
import array
import json
import math
import pickle
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent))
sys.path.insert(0, str(HERE.parent / "runde45"))
sys.path.insert(0, str(HERE.parents[4] / "tools" / "audio"))
import messraum_r46 as M  # noqa: E402
import musik_klang as MK  # noqa: E402
from synth import SR, reverb  # noqa: E402

REPO = HERE.parents[4]
BASIS = REPO / "assets" / "audio" / "musik-katakomben.ogg"


def impuls_rt():
    """Nachhallzeit der Kette der Basis: Impuls -> Send 0,5 -> Hall (REVERB, Seed 6) -> trocken + 0,7 * Hall. Schroeder-Rueckwaertsintegration, T20 und T30 auf 60 dB hochgerechnet,
    je Oktavband-frei (Breitband) und auf das Band 200-3000 Hz (Biquad-frei: Einfach-Tief/Hochpass) beschraenkt."""
    rev = dict(MK.REVERB)
    seed = rev.pop("seed")
    x = [0.0] * n(1.0)
    x[0] = 1.0
    w = reverb([v * MK.SEND for v in x], tail=9.0, seed=seed, **rev)
    return rueckwaerts(w)


def n(s):
    return int(round(s * SR))


def rueckwaerts(w):
    e = [v * v for v in w]
    tot = 0.0
    cum = []
    for v in reversed(e):
        tot += v
        cum.append(tot)
    cum.reverse()
    db = [10 * math.log10(max(c, 1e-30) / cum[0]) for c in cum]

    def zeit(lo, hi):
        i0 = next(i for i, d in enumerate(db) if d <= lo)
        i1 = next(i for i, d in enumerate(db) if d <= hi)
        return (i1 - i0) / SR * 60.0 / (lo - hi)
    return dict(t20_s=round(zeit(-5, -25), 2), t30_s=round(zeit(-5, -35), 2))


def stem_laden(pfad):
    d = pickle.loads(Path(pfad).read_bytes())
    return d["stems"]


def als_liste(st):
    return [list(st[0]), list(st[1])]


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--tmp", required=True)
    ap.add_argument("--tmp45", required=True)
    ap.add_argument("--aus", required=True)
    a = ap.parse_args()
    res = {}
    print("Impulsantwort ...", flush=True)
    res["impuls_basis_kette"] = impuls_rt()
    print(res["impuls_basis_kette"], flush=True)
    dateien = {"basis": BASIS, "kampf-r45-a": HERE.parent / "runde45" / "kampf-r45-a.ogg", "kampf-r45-b": HERE.parent / "runde45" / "kampf-r45-b.ogg",
               "kampf-r46-a": HERE / "kampf-r46-a.ogg", "kampf-r46-b": HERE / "kampf-r46-b.ogg"}
    for k, p in dateien.items():
        res[k] = M.messen(p)
        print(k, res[k], flush=True)
    stems = {}
    for v in ("a", "b"):
        for name, st in stem_laden(Path(a.tmp45) / ("stems45-%s.pkl" % v)).items():
            stems["r45-%s-%s" % (v, name)] = st
        for name, st in stem_laden(Path(a.tmp) / ("stems46-%s.pkl" % v)).items():
            stems["r46-%s-%s" % (v, name)] = st
    for k, st in stems.items():
        res[k] = M.messen(None, stereo=als_liste(st), blind=False)
        print(k, res[k], flush=True)
    Path(a.aus).write_text(json.dumps(res, indent=1), encoding="utf-8")
    print("FERTIG", flush=True)


if __name__ == "__main__":
    main()
