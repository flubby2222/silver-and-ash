"""Hoerprobe Soundtrack mit Beat, Runde 9 (Issue #907): hub-r8-b unveraendert, nur das Chor-Motiv leiser (a: 1 dB, b: 2 dB).

Aufruf:  python bauen_r9.py --aus <ordner> --tmp <ordner>
Umgebungsvariable SILVERASH_MUSIK_CACHE: Ordner fuer das zwischengespeicherte Chorbett.

Grundlage ist die Stufe b aus Runde 8 (`bauen_r8.STUFEN["b"]`: Schlagwerk +1, Bass -6, Glocke +4, Motiv +3 dB gegenueber r7-b).
Einzige Aenderung: Motiv um 1 dB (a) bzw. 2 dB (b) leiser als in r8-b. Danach wird die Lautheit (LUFS, ganzes Stueck) auf die von r8-b nachgeregelt.
"""
import argparse
import array
import json
import math
import os
import re
import subprocess
import sys
from multiprocessing import Pool
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

import bauen_r8 as B8  # noqa: E402,I001
import bauen_r7 as B7  # noqa: E402
import bauen_r3 as R  # noqa: E402
import bauen_r6 as B6  # noqa: E402

B_R8 = dict(B8.STUFEN["b"])
STUFEN = {
    "a": dict(B_R8, motiv=B_R8["motiv"] + 1.0),  # positiv = leiser: Motiv +3 -> +2 dB gegenueber r7-b
    "b": dict(B_R8, motiv=B_R8["motiv"] + 2.0),
}


def lufs(res, tmp, name):
    """Integrierte Lautheit (loudnorm, 2 Nachkommastellen) einer Stereo-Mischung."""
    pcm = array.array("h")
    n = len(res[0])
    inter = [0] * (2 * n)
    for c in (0, 1):
        inter[c::2] = [max(-32768, min(32767, int(round(v * 32767.0)))) for v in res[c]]
    pcm.fromlist(inter)
    p = Path(tmp) / (name + ".raw")
    p.write_bytes(pcm.tobytes())
    return _lufs_datei(["-f", "s16le", "-ar", "44100", "-ac", "2", "-i", str(p)])


def _lufs_datei(eingabe):
    r = subprocess.run(["ffmpeg", "-hide_banner", "-nostats"] + eingabe + ["-af", "loudnorm=print_format=json", "-f", "null", "-"],
                       capture_output=True, text=True)
    m = re.search(r"\{.*\}", r.stderr, re.S)
    return float(json.loads(m.group(0))["input_i"])


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--aus", required=True)
    ap.add_argument("--tmp", required=True)
    ap.add_argument("--pegel", action="store_true")
    a = ap.parse_args()
    out = Path(a.aus)
    B7.setup()
    B8.MIX0.update(R.MIX)
    ziel = _lufs_datei(["-i", str(HERE / "runde8" / "hub-r8-b-2x.ogg")])
    print("Ziel-Lautheit (r8-b, Datei):", ziel, "LUFS", flush=True)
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
        unit = B8.einheiten(pool, roh)
        tab = {"r8-b": B8.trocken_pegel(roh, unit, B8.mit_stufe(B_R8))}
        for nm in STUFEN:
            tab["r9-" + nm] = B8.trocken_pegel(roh, unit, B8.mit_stufe(STUFEN[nm]))
        for k, v in tab.items():
            print(k, " | ".join("%s %.1f (Abstand %+.1f)" % (i, d, d - v["Chorfläche"]) for i, d in v.items()), flush=True)
        if a.pegel:
            return
        rs["motiv"] = motiv_b
        sha = []
        for nm in STUFEN:
            B8.mit_stufe(STUFEN[nm])
            sch = R.schichten(rs)
            sch["motiv"] = B7.motiv_schicht(motiv_b, pk_a)
            res, stems, g, sc, kern = B7.bauen_par7(pool, sch)
            doppelt = [c + c for c in res]
            l0 = lufs(doppelt, a.tmp, "m-" + nm)
            dg = ziel - l0
            f = 10 ** (dg / 20.0)
            print("Stufe %s: Lautheit vor Nachregelung %.2f LUFS, Ziel %.2f, Nachregelung %+.2f dB" % (nm, l0, ziel, dg), flush=True)
            res = [[v * f for v in c] for c in res]
            stems = {k: [[v * f for v in c] for c in s] for k, s in stems.items()}
            doppelt = [c + c for c in res]
            print("Lautheit danach %.2f LUFS" % lufs(doppelt, a.tmp, "n-" + nm), flush=True)
            mean_db = 10 * math.log10(sum(v * v for c in res for v in c) / (2 * R.N))
            print("Stufe %s: Mittel %.2f dBFS, Spitze %.2f dBFS, Faktor g %.3f" % (nm, mean_db, 20 * math.log10(max(abs(v) for c in res for v in c)), g), flush=True)
            print(R.pegel_ausgabe(stems, "Stems im Endpegel (Stufe %s)" % nm), flush=True)
            print("Naht %s:" % nm, R.naht(res), flush=True)
            (out / "stems").mkdir(parents=True, exist_ok=True)
            for k in stems:
                print("Naht %s %s:" % (nm, k), R.naht(stems[k]), flush=True)
                R.schreiben(out / "stems", "hub-r9-%s-%s" % (nm, k), stems[k], sha)
            print(B6.pegel_je_teil(res, "Pegel je Teil (Mischung %s)" % nm), flush=True)
            R.schreiben(out, "hub-r9-%s-2x" % nm, doppelt, sha)
            del sch, res, stems, kern
        with open(out / "wav-r9.sha256", "w", encoding="utf-8", newline="\n") as h:
            h.write("\n".join(sha) + "\n")
    print("FERTIG", flush=True)


if __name__ == "__main__":
    main()
