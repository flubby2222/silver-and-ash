"""Hoerprobe Runde 29 (Issue #907): Kampf-Stueck 120 BPM, Nacharbeit nach dem berichtigten Urteil zu Runde 28.

Aufruf:  python bauen_r29.py --bass a|b --tmp <ordner> --aus <ordner> [--cache <ordner>] [--flaeche-db X] [--hat-gain X] [--pegel]
Ausgangspunkt ist r28-120 (bauen_r28.py, klang_r28.py): Gitarre, Kick, Snare, Toms, Chorflaeche, Kalibrierung und Lautheit unveraendert.
Neu: Bass als gehaltene Toene (a: Synth-Bass, b: 808; klang_r29.py), dichtere Schlagwerk-Stellen (stuecke_r29.py), Hi-Hat angehoben.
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
import klang_r29 as KL  # noqa: E402
import stuecke_r29 as S29  # noqa: E402

B7, B8, B9, B11, B14, B15, B17, R, S = B28.B7, B28.B8, B28.B9, B28.B11, B28.B14, B28.B15, B28.B17, B28.R, B28.S



def trocken_roh29(rs, motiv_b, pk_a, smp):
    """Wie B8.trocken_roh, aber mit den Gewichten B11.GAINS (B8 hat fuer die Hi-Hat 0,22 fest eingetragen und misst sie sonst mit dem alten Gewicht)."""
    ev = [(t, nm, g * B11.GAINS[nm]) for t, nm, g in B7.drum_events7()]
    both = [a + b for a, b in zip(rs["drums"], rs["hats"])]
    gn = 1.0 / max(abs(v) for v in both)
    roh = {}
    for nm, namen in (("Kick", ("kick",)), ("Snare", ("snare", "ghost")), ("Toms", ("tomE", "tomB"))):
        roh[nm] = ("schlag", [v * gn for v in R.hits([e for e in ev if e[1] in namen], smp, 101, 1.5)], R.PANS["drums"], False, R.DRUM_SEND)
    roh["Hi-Hat"] = ("schlag", [v * gn for v in R.hits([e for e in ev if e[1] == "hat"], smp, 201, 1.5)], R.PANS["hat"], False, R.DRUM_SEND)
    for nm, key, x, pn, haas, send in (("Chorfläche", "choir", rs["choir"], 0.0, True, B7.K.SEND), ("Bass", "bass", rs["bass"], 0.0, False, 0.0),
                                       ("Glocke", "bell", rs["bell"], R.PANS["bell"], False, B7.K.SEND)):
        pk = max(abs(v) for v in x)
        roh[nm] = (key, [v / pk for v in x], pn, haas, send)
    roh["Chor-Motiv"] = ("motiv", [v / pk_a for v in motiv_b], R.PANS["motiv"], False, R.MOTIV_SEND)
    return roh


BASS_DAUER = {"h": R.BAR + 0.04, "k": 8 * R.STEP + 0.04}


def kit_bauen(P, ev_g, ev_b, var):
    """Kit von r28 (Gitarre, Kick, Snare, Toms), dazu die Bass-Toene der gewaehlten Fassung."""
    kit0 = B28.kit_bauen(P, ev_g, [])
    bauen = KL.bass_halten if var == "a" else KL.bass_808
    for pre in ("bh", "bk"):
        for m in S.namen(ev_b, pre):
            kit0["%s%d" % (pre, m)] = bauen(m, BASS_DAUER[pre[1]])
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
    a = ap.parse_args()
    bpm = a.bpm
    B7.setup()
    P = S.STUECKE[bpm]
    B7.drum_events7 = lambda: S29.drum_events(P)          # nach setup(): die dichteren Stellen
    B11.GAINS["hat"] = a.hat_gain
    B8.trocken_roh = trocken_roh29
    out, tmp, cache = Path(a.aus), Path(a.tmp), a.cache
    out.mkdir(parents=True, exist_ok=True)
    tmp.mkdir(parents=True, exist_ok=True)
    B15.NAME = "kampf-r29-%s-2x%%.0s" % a.bass
    B28.senken_anpassen(P)
    B14.HP["motiv"] = 90
    t0 = time.time()
    print("Kampf-Stueck r29-%s: %d BPM (%s, %d Takte = %.1f s je Durchlauf), Hi-Hat-Gewicht %.2f" % (a.bass, bpm, P["tonart"], P["bars"], P["bars"] * R.BAR, a.hat_gain), flush=True)
    ev_g, ev_b = S.gitarre_events(P), S29.bass_events(P)
    kit0 = kit_bauen(P, ev_g, ev_b, a.bass)
    ev = B28.ev_kit(P)
    print("Ereignisse: Schlagwerk %s, Gitarre %d, Bass %d (gehaltene Toene)" % ({n: sum(1 for e in ev if e[1] == n) for n in sorted({e[1] for e in ev})}, len(ev_g), len(ev_b)), flush=True)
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
        print("=== Kampf-Stueck r29-%s fertig (%.0f s)" % (a.bass, time.time() - t0), flush=True)
    with open(out / ("wav-kampf-r29-%s.sha256" % a.bass), "w", encoding="utf-8", newline="\n") as h:
        h.write("\n".join(sha) + "\n")
    print("FERTIG", flush=True)


if __name__ == "__main__":
    main()
