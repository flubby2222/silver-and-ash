"""Hoerprobe Soundtrack mit Beat, Runde 10 (Issue #907): hub-r9-b unveraendert, nur das Schlagwerk dumpfer (weniger Hoehen, nicht leiser eingestellt).

Aufruf:  python bauen_r10.py --aus <ordner> --tmp <ordner> [--pegel]
Umgebungsvariable SILVERASH_MUSIK_CACHE: Ordner fuer das zwischengespeicherte Chorbett.

Grundlage ist Stufe b aus Runde 9 (`bauen_r9.STUFEN["b"]`). Aenderung: ein Tiefpass zweiter Ordnung (12 dB/Okt, Guete 0,707) auf der ganzen
Schlagwerk-Schicht (Kick, Snare, Hi-Hat, Toms mit ihrem Hall), vor der PS1-Kette. Stufe a 6 kHz, Stufe b 4,5 kHz.
Der Pegel des Schlagwerks wird nicht angehoben (sonst stuende die Kick vor der Flaeche); danach regelt eine gemeinsame Verstaerkung die Lautheit auf die von r9-b.
"""
import argparse
import math
import os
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
from synth import svf  # noqa: E402

GRENZEN = {"a": 6000.0, "b": 4500.0}
B_R9B = dict(B9.STUFEN["b"])
TROMMELN = ("Kick", "Snare", "Toms", "Hi-Hat")


def _tief(a):
    x, fc = a
    return svf(x, fc, 0.707, "lp")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--aus", required=True)
    ap.add_argument("--tmp", required=True)
    ap.add_argument("--pegel", action="store_true")
    a = ap.parse_args()
    out = Path(a.aus)
    B7.setup()
    B8.MIX0.update(R.MIX)
    ziel = B9._lufs_datei(["-i", str(HERE / "runde9" / "hub-r9-b-2x.ogg")])
    print("Ziel-Lautheit (r9-b, Datei):", ziel, "LUFS", flush=True)
    cache = os.environ.get("SILVERASH_MUSIK_CACHE")
    cpath = Path(cache) / ("b907-r7-bett-%d.pkl" % B7.BPM) if cache else None
    with Pool(8) as pool:
        import pickle
        rp = Path(cache) / "roh-r8.pkl" if cache else None
        if rp and rp.exists():
            rs, motiv_b = pickle.loads(rp.read_bytes())
        else:
            rs, motiv_b = B7.rohschichten7(pool, cpath)
            if rp:
                rp.write_bytes(pickle.dumps((rs, motiv_b)))
        pk_a = max(abs(v) for v in rs["motiv"])
        roh = B8.trocken_roh(rs, motiv_b, pk_a, R.kit())
        mix = B8.mit_stufe(B_R9B)
        unit0 = B8.einheiten(pool, roh)
        tab = {}
        if a.pegel:  # Messfehler aus Runde 8 und 9 (Schlagwerk einzeln auf Spitze 1) behoben: die frueheren Stufen mit dem richtigen Verfahren neu messen
            tab["r7-b"] = B8.trocken_pegel(roh, unit0, dict(B8.MIX0))
            for k, st in (("r8-a", B8.STUFEN["a"]), ("r8-b", B8.STUFEN["b"]), ("r9-a", B9.STUFEN["a"])):
                tab[k] = B8.trocken_pegel(roh, unit0, B8.mit_stufe(st))
            mix = B8.mit_stufe(B_R9B)
        tab["r9-b"] = B8.trocken_pegel(roh, unit0, mix)
        for nm, fc in GRENZEN.items():
            gef = pool.map(_tief, [(roh[t][1], fc) for t in TROMMELN], chunksize=1)
            roh_f = dict(roh)
            for t, x in zip(TROMMELN, gef):
                roh_f[t] = (roh[t][0], x) + tuple(roh[t][2:])
            tab["r10-" + nm] = B8.trocken_pegel(roh_f, B8.einheiten(pool, roh_f), mix)
        for k, v in tab.items():
            print(k, " | ".join("%s %.1f (Abstand %+.1f)" % (i, d, d - v["Chorfläche"]) for i, d in v.items()), flush=True)
        if a.pegel:
            return
        rs["motiv"] = motiv_b
        sha = []
        for nm, fc in GRENZEN.items():
            B8.mit_stufe(B_R9B)
            sch = R.schichten(rs)
            sch["motiv"] = B7.motiv_schicht(motiv_b, pk_a)
            sch["schlag"] = [x for x in pool.map(_tief, [(c, fc) for c in sch["schlag"]], chunksize=1)]
            res, stems, g, sc, kern = B7.bauen_par7(pool, sch)
            l0 = B9.lufs([c + c for c in res], a.tmp, "m-" + nm)
            dg = ziel - l0
            f = 10 ** (dg / 20.0)
            print("Stufe %s (Tiefpass %.0f Hz): Lautheit vor Nachregelung %.2f LUFS, Ziel %.2f, Nachregelung %+.2f dB" % (nm, fc, l0, ziel, dg), flush=True)
            res = [[v * f for v in c] for c in res]
            stems = {k: [[v * f for v in c] for c in s] for k, s in stems.items()}
            doppelt = [c + c for c in res]
            print("Lautheit danach %.2f LUFS" % B9.lufs(doppelt, a.tmp, "n-" + nm), flush=True)
            mean_db = 10 * math.log10(sum(v * v for c in res for v in c) / (2 * R.N))
            print("Stufe %s: Mittel %.2f dBFS, Spitze %.2f dBFS, Faktor g %.3f" % (nm, mean_db, 20 * math.log10(max(abs(v) for c in res for v in c)), g), flush=True)
            print(R.pegel_ausgabe(stems, "Stems im Endpegel (Stufe %s)" % nm), flush=True)
            print("Naht %s:" % nm, R.naht(res), flush=True)
            (out / "stems").mkdir(parents=True, exist_ok=True)
            for k in stems:
                print("Naht %s %s:" % (nm, k), R.naht(stems[k]), flush=True)
                R.schreiben(out / "stems", "hub-r10-%s-%s" % (nm, k), stems[k], sha)
            print(B6.pegel_je_teil(res, "Pegel je Teil (Mischung %s)" % nm), flush=True)
            R.schreiben(out, "hub-r10-%s-2x" % nm, doppelt, sha)
            del sch, res, stems, kern
        with open(out / "wav-r10.sha256", "w", encoding="utf-8", newline="\n") as h:
            h.write("\n".join(sha) + "\n")
    print("FERTIG", flush=True)


if __name__ == "__main__":
    main()
