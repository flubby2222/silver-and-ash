"""Hoerprobe Runde 30 (Issue #907): Kampf-Stueck 120 BPM, Nacharbeit nach dem berichtigten Urteil zu Runde 28.

Aufruf:  python bauen_r30.py --bass a|b --tmp <ordner> --aus <ordner> [--cache <ordner>] [--flaeche-db X] [--hat-gain X] [--bass-db X] [--pegel]
Ausgangspunkt ist r28-120 (bauen_r28.py, klang_r28.py): Gitarre, Kick, Snare, Toms, Chorflaeche, Kalibrierung und Lautheit unveraendert.
Neu: Bass a rau und hell, durchgehend; Bass b 808 mit Saettigung, Gleiten und eigenem Rhythmus (klang_r30.py); dichteres Schlagwerk (stuecke_r30.py); Hi-Hat deutlich lauter.
"""
import argparse
import os
import sys
import time
from multiprocessing import Pool
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

import bauen_r28 as B28  # noqa: E402  (setzt SILVERASH_MODUL=stuecke_r28 und liest --bpm)
import bauen_r29 as B29  # noqa: E402
import klang_r30 as KL  # noqa: E402
import stuecke_r30 as S30  # noqa: E402

B7, B8, B9, B11, B14, B15, B17, R, S = B28.B7, B28.B8, B28.B9, B28.B11, B28.B14, B28.B15, B28.B17, B28.R, B28.S



def kit_bauen(P, ev_g, ev_b, var, pool):
    """Kit von r28 (Gitarre, Kick, Snare, Toms), dazu die Bass-Toene der gewaehlten Fassung (im Pool gebaut)."""
    kit0 = B28.kit_bauen(P, ev_g, [])
    for nm, y in pool.map(KL.bauen, S30.spezifikationen(ev_b, var)):
        kit0[nm] = y
    return kit0


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--bpm", type=int, default=120)
    ap.add_argument("--bass", choices=("a", "b"), required=True)
    ap.add_argument("--aus", required=True)
    ap.add_argument("--tmp", required=True)
    ap.add_argument("--cache", default=os.environ.get("SILVERASH_MUSIK_CACHE"))
    ap.add_argument("--pegel", action="store_true")
    ap.add_argument("--flaeche-db", type=float, default=5.7, help="Chorflaeche nach der Kalibrierung um so viele dB leiser (r28: 5,7)")
    ap.add_argument("--hat-gain", type=float, default=0.88, help="Gewicht der Hi-Hat (r28: 0,22)")
    ap.add_argument("--bass-db", type=float, default=0.0, help="Bass-Abstand zur Chorflaeche im Fenster um so viele dB anheben (r28: -0,7)")
    a = ap.parse_args()
    bpm = a.bpm
    B28.ZIELE["Bass"] += a.bass_db
    B7.setup()
    P = S.STUECKE[bpm]
    B7.drum_events7 = lambda: S30.drum_events(P)          # nach setup(): die dichteren Stellen
    B11.GAINS["hat"] = a.hat_gain
    B8.trocken_roh = B29.trocken_roh29
    out, tmp, cache = Path(a.aus), Path(a.tmp), a.cache
    out.mkdir(parents=True, exist_ok=True)
    tmp.mkdir(parents=True, exist_ok=True)
    B15.NAME = "kampf-r30-%s-2x%%.0s" % a.bass
    B28.senken_anpassen(P)
    B14.HP["motiv"] = 90
    t0 = time.time()
    print("Kampf-Stueck r30-%s: %d BPM (%s, %d Takte = %.1f s je Durchlauf), Hi-Hat-Gewicht %.2f" % (a.bass, bpm, P["tonart"], P["bars"], P["bars"] * R.BAR, a.hat_gain), flush=True)
    ev_g, ev_b = S.gitarre_events(P), (S30.bass_events_a(P) if a.bass == "a" else S30.bass_events_b(P))
    with Pool(8) as p0:
        kit0 = kit_bauen(P, ev_g, ev_b, a.bass, p0)
    print("Bass-Toene gebaut (%d Samples, %.0f s)" % (len({e[1] for e in ev_b}), time.time() - t0), flush=True)
    ev = B28.ev_kit(P)
    print("Ereignisse: Schlagwerk %s, Gitarre %d, Bass %d " % ({n: sum(1 for e in ev if e[1] == n) for n in sorted({e[1] for e in ev})}, len(ev_g), len(ev_b)), flush=True)
    B14.schlagwerk_bus = B17._orig_bus
    B15.STIMMEN = ()
    with Pool(8) as pool:
        B8.MIX0.update(R.MIX)
        rs0, motiv_b = B28.rohbau(pool, P, cache, kit0, ev, ev_g, ev_b)
        print("Rohspuren fertig (%.0f s)" % (time.time() - t0), flush=True)
        pk_a = max(abs(v) for v in motiv_b)
        tab = B28.kalibrieren(pool, rs0, motiv_b, pk_a, kit0, ev)
        B8.MIX0["choir"] -= a.flaeche_db
        print("Chorflaeche %+.1f dB gegenueber der Kalibrierung (MIX choir %.2f)" % (-a.flaeche_db, B8.MIX0["choir"]), flush=True)
        print("Abstaende im Endmix (Flaeche %.1f dB leiser): %s" % (a.flaeche_db, {i: round(d + a.flaeche_db, 1) for i, d in tab.items() if i != "Chorfläche"}), flush=True)
        rs0 = dict(rs0, bell=[0.0] * R.N)
        print("Mischpegel (dB): %s" % {k: round(v, 2) for k, v in dict(B8.mit_stufe(B14.B_R9B)).items()}, flush=True)
        if a.pegel:
            return
        ziel = B9._lufs_datei(["-i", str(B28.REF)])
        print("Ziel-Lautheit (%s) %.2f LUFS" % (B28.REF.name, ziel), flush=True)
        sha = []
        B17._ev.clear()
        B17._ev.extend(ev)
        B15.stueck("a", rs0, motiv_b, pk_a, kit0, ev, tmp, out, ziel, sha, pool)
        print("=== Kampf-Stueck r30-%s fertig (%.0f s)" % (a.bass, time.time() - t0), flush=True)
    with open(out / ("wav-kampf-r30-%s.sha256" % a.bass), "w", encoding="utf-8", newline="\n") as h:
        h.write("\n".join(sha) + "\n")
    print("FERTIG", flush=True)


if __name__ == "__main__":
    main()
