"""Messung Runde 13 (#907): Snare / Geisterschlag, r9-b (kit5a) gegen die elektronischen Ersatzklaenge (nur Messung, trockene Einzelklaenge).
Je Klang: Grundton (staerkste Spitze 30-1000 Hz), Verlauf der Spitze nahe f0, Abfall auf -20 dB (Huellkurve 1 ms RMS), Rauschanteil (messen_r11),
Obertonanteil (Energie ausserhalb f0 +- 12 %, 40 Hz - 16 kHz), Schwerpunkt, Anschlag/RMS, Anteil der Energie oberhalb 1,4 kHz (Teppich-Band).

Aufruf: python messen_r13.py alt | neu"""
import math
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

import messen_r11 as M  # noqa: E402
import messen_r12_toms as T  # noqa: E402

SR = 44100


def hoehenanteil(x, fa=1400.0, N=65536):
    P = M.leistung(x, N)
    df = SR / N
    tot = sum(P[int(40 / df):int(16000 / df)])
    return 100.0 * sum(P[int(fa / df):int(16000 / df)]) / max(tot, 1e-30)


def klang(x, name, f0):
    k = T.klang(x, name, f0)
    k["hoehen"] = hoehenanteil(x)
    return k


def zeile(k):
    return T.zeile(k) + " | Energie ueber 1,4 kHz %.1f %%" % k["hoehen"]


if __name__ == "__main__":
    import bauen_r7 as B7
    import bauen_r3 as R
    B7.setup()
    kit = R.kit()
    which = sys.argv[1:] or ["alt"]
    f0s = (("snare", 235.5), ("ghost", 236.2))
    if "alt" in which:
        for nm, f0 in f0s:
            print(zeile(klang(kit[nm], nm + " r9-b", f0)), flush=True)
    if "neu" in which:
        import bauen_r13 as B13
        for st in "ab":
            for nm, f0 in f0s:
                print(zeile(klang(B13.ersatz(nm, st), nm + " r13-" + st, f0)), flush=True)
