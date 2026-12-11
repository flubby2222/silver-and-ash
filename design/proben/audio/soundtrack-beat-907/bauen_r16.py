"""Hoerprobe Soundtrack mit Beat, Runde 16 (Issue #907): Fassung r15-c (Kurzer Tick) etwas lauter, zwei Stufen.

Aufruf:  python bauen_r16.py --aus <ordner> --tmp <ordner> --stufen a,b,c0 [--pegel]     (braucht SILVERASH_MUSIK_CACHE)
Urteil des Menschen zu Runde 15: "c ist es, aber bitte ein ticken lauter". Lesart der Leitung: nur der Ersatzklang (Snare und Geisterschlag) wird lauter.
Der Klang ist der von r15-c (gleiche Funktion, Laenge, Grundton); nur der Abgleich-Trimm (r15: -6 dB gegen den Effektivwert der alten Stimme) wird kleiner:
  a: -4 dB (= +2 dB gegenueber r15-c), b: -2 dB (= +4 dB); c0: -6 dB, Nachbau von r15-c als Gegenprobe (wird nicht abgegeben).
Alles andere (Kit, Noten, Mischkette) wie Runde 15; Lautheit der Stuecke auf die von `runde15/hub-r15-c-2x.ogg` gestellt.
Mit --pegel nur die Pegeltabelle je Instrument (Fensterpegel vor der Kette, Abstand zur Chorflaeche), ohne Bau.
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

import bauen_r15 as B15  # noqa: E402,I001
import bauen_r11 as B11  # noqa: E402
import bauen_r9 as B9  # noqa: E402
import bauen_r8 as B8  # noqa: E402
import bauen_r7 as B7  # noqa: E402
import bauen_r3 as R  # noqa: E402

TRIM = {"a": -4.0, "b": -2.0, "c0": -6.0}
for k, v in TRIM.items():
    B15.BAUER[k] = B15.klang_c
    B15.PAR[k] = B15.PAR["c"]
    B15.TRIM_DB[k] = v
B15.NAME = "hub-r16-%s-2x"
REF = HERE / "runde15" / "hub-r15-c-2x.ogg"


def pegel(pool, rs0, motiv_b, pk_a, kit0, ev, stufen):
    mix = B8.mit_stufe(B15.B14.B_R9B)
    roh0 = B8.trocken_roh(rs0, motiv_b, pk_a, kit0)
    tab = {"r9-b": B8.trocken_pegel(roh0, B8.einheiten(pool, roh0), mix)}
    for st in stufen:
        kit, faktor = B15.kit_fassung(kit0, ev, st)
        rs, k, pk0, pk1 = B11.drums_neu(rs0, kit, ev)
        roh = B8.trocken_roh(rs, motiv_b, pk_a, kit)
        tab["r16-" + st] = B8.trocken_pegel(roh, B8.einheiten(pool, roh), dict(mix, drums=mix["drums"] + 20 * math.log10(k)))
    for k, v in tab.items():
        print(k, " | ".join("%s %.1f (Abstand zur Chorflaeche %+.1f)" % (i, d, d - v["Chorfläche"]) for i, d in v.items()), flush=True)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--aus", required=True)
    ap.add_argument("--tmp", required=True)
    ap.add_argument("--stufen", default="a,b")
    ap.add_argument("--pegel", action="store_true")
    a = ap.parse_args()
    out, tmp = Path(a.aus), Path(a.tmp)
    B7.setup()
    cache = os.environ["SILVERASH_MUSIK_CACHE"]
    rs0, motiv_b = pickle.loads((Path(cache) / "roh-r8.pkl").read_bytes())
    pk_a = max(abs(v) for v in rs0["motiv"])
    kit0 = R.kit()
    ev = [(t, nm, g * B11.GAINS[nm]) for t, nm, g in B7.drum_events7()]
    ziel = B9._lufs_datei(["-i", str(REF)])
    print("Ziel-Lautheit (%s) %.2f LUFS" % (REF.name, ziel), flush=True)
    stufen = a.stufen.split(",")
    sha = []
    with Pool(8) as pool:
        B8.MIX0.update(R.MIX)
        if a.pegel:
            pegel(pool, rs0, motiv_b, pk_a, kit0, ev, stufen)
            return
        for st in stufen:
            B15.stueck(st, rs0, motiv_b, pk_a, kit0, ev, tmp, out, ziel, sha, pool)
            print("=== %s fertig" % st, flush=True)
    with open(out / ("wav-r16-%s.sha256" % a.stufen.replace(",", "-")), "w", encoding="utf-8", newline="\n") as h:
        h.write("\n".join(sha) + "\n")
    print("FERTIG", flush=True)


if __name__ == "__main__":
    main()
