"""Runde 36 (Issue #907): r35 mit Fuellung der Stellen 32-40 s und 48-52 s; Orgel leiser (9 LU unter dem Kick), ferner (Hall 75 %, 4 s, Hoehen stark
gedaempft, Einsatz 1,2 s) und erst ab 32 s (r35: ab 24 s).
  a  Orgel fuellt: gehaltene Akkorde mit Lagenwechsel, in den Stellen 2 LU angehoben; Schlagwerk wie r35.
  b  Schlagwerk laeuft durch: Kick auf halber Dichte (jede Sekunde), Hi-Hat durch (32-40 s), Orgel wie a, aber nicht angehoben.
Aufruf: python bauen_r36.py --tmp <ordner> --aus <ordner> --basis <basis120.pkl>
"""
import argparse, json, sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent / "runde34"))
import bauen_r34 as R  # noqa: E402
B = R.B
from synth import lin, n_of  # noqa: E402

FENSTER = ((32.0, 40.0), (48.0, 52.0))
LIFT_A = 2.0
R.CFG["b"].update(o_rt=4.0, o_share=0.75, o_kick=-9.0, oh=(1.2, 0.5), o_lp=1800.0, damp=1800.0)
VARIANTE = {"v": "a"}
_st34 = B.stueck_ereignisse


def im_fenster(t):
    return any(a <= t < b for a, b in FENSTER)


def orgel36(v):
    ev = [e for e in R.orgel_ereignisse("b") if e[0] >= 32.0 and not im_fenster(e[0])]
    gk = lambda t: B.grundton(int(round(t / B.BAR)))
    fuell = [(32.0, "oh:%d:32" % gk(32), 0.9), (34.0, "oh:%d:16" % (gk(34) + 12), 0.8),
             (36.0, "oh:%d:32" % gk(36), 0.9), (38.0, "oh:%d:16" % (gk(38) + 12), 0.8),
             (48.0, "oh:%d:32" % gk(48), 0.9), (50.0, "oh:%d:16" % (gk(50) + 12), 0.8)]
    if v == "a":
        fuell = [(t, k, g * lin(LIFT_A)) for t, k, g in fuell]
    return sorted(ev + fuell)


def stueck36(f):
    ev = _st34(f)
    ev["bass"] = []
    if VARIANTE["v"] == "b":
        hg = [g for t, k, g in ev["hat"] if abs(t - 40.25) < 1e-6][0]
        ev["kick"] = sorted(ev["kick"] + [(float(t), "kick", 1.0) for t in list(range(32, 40)) + list(range(48, 52))])
        ev["hat"] = sorted(ev["hat"] + [(32.25 + 0.5 * i, "hat", hg) for i in range(16)])
    return ev


B.stueck_ereignisse = stueck36


def bauen(v, basis, aus, tmp, kick_ref):
    VARIANTE["v"] = v
    R.VAR["v"] = "b"
    c = R.CFG["b"]
    n = n_of(B.BARS * B.BAR)
    L, Rr, st, ev = B.kampf_mischen(1, basis)
    kl = B.Klaenge()
    ev_o = orgel36(v)
    mo = B.stem_rendern(ev_o, kl, n)
    ol, orr, *_ = R.mit_hall(mo, c["o_rt"], c["o_share"], c["damp"], -0.3)
    kick_l = R.stem_lufs(list(st["kick"]), tmp, "kick36" + v)
    if kick_ref is None:
        kick_ref = kick_l
    lo = R.stem_lufs([ol, orr], tmp, "o36" + v)
    go = lin(kick_ref + c["o_kick"] - lo)
    for X in (ol, orr):
        X[:] = [x * go for x in X]
    R.blende_ende(ol, orr)
    Lo = [a + b for a, b in zip(L, ol)]
    Ro = [a + b for a, b in zip(Rr, orr)]
    (Lo, Ro), i, pk, g = B.normieren([Lo, Ro], -23.0, tmp, "kampf36" + v)
    print("r36-%s: roh %.1f LUFS, Spitze %.1f, Verstaerkung %.2f dB, kick %.1f, orgel %.1f" % (v, i, pk, g, kick_l, R.stem_lufs([ol, orr], tmp, "o36x" + v)), flush=True)
    B.ogg_schreiben([Lo, Ro], Path(aus) / ("kampf-r36-%s.ogg" % v), tmp, sha=True)
    rd = lambda l: [(round(t, 4), k, round(gg, 3)) for t, k, gg in l]
    json.dump({"orgel": rd(ev_o), "kick": rd(ev["kick"]), "hat": rd(ev["hat"])}, open(Path(aus) / ("ereignisse36%s.json" % v), "w"))
    return kick_ref


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--tmp", required=True)
    ap.add_argument("--aus", required=True)
    ap.add_argument("--basis", required=True)
    a = ap.parse_args()
    basis = B.basis_laden(a.basis)
    ref = bauen("a", basis, a.aus, a.tmp, None)
    bauen("b", basis, a.aus, a.tmp, ref)


if __name__ == "__main__":
    main()
