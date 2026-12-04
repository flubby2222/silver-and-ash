"""Runde 35 (Issue #907): Fassung r34-b ohne Lead-Stem und ohne Bass-Stem. Sonst unveraendert (Basis, Kick, Hi-Hat, Orgel b mit Hall 3,5 s / 55 %).
Die Pegel der Orgel werden wie in r34 gegen den Kick-Stem gesetzt (5,5 LU darunter); nur die Gesamtlautheit wird neu auf -23 LUFS normiert.
Aufruf: python bauen_r35.py --tmp <ordner> --aus <ordner> --basis <basis120.pkl> [--stems]
"""
import argparse
import json
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent / "runde34"))
import bauen_r34 as R  # noqa: E402  (benutzt bauen_r31, klang_r34)

B = R.B
from synth import lin, n_of, write_wav  # noqa: E402

_stueck34 = B.stueck_ereignisse


def stueck35(f):
    ev = _stueck34(f)
    ev["bass"] = []          # Bass entfaellt
    return ev


B.stueck_ereignisse = stueck35


def kampf_bauen35(basis, aus, tmp, stems):
    v = "b"
    R.VAR["v"] = v
    c = R.CFG[v]
    n = n_of(B.BARS * B.BAR)
    L, Rr, st, ev = B.kampf_mischen(1, basis)
    assert not ev["bass"] and not any(ev[k] for k in ("snare", "gitarre", "lead"))
    kl = B.Klaenge()
    ev_o = R.orgel_ereignisse(v)
    mo = B.stem_rendern(ev_o, kl, n)
    ol, orr, dol, dor, wol, wor = R.mit_hall(mo, c["o_rt"], c["o_share"], c["damp"], -0.3)
    kick_l = R.stem_lufs(list(st["kick"]), tmp, "kick35")
    lo = R.stem_lufs([ol, orr], tmp, "o35")
    go = lin(kick_l + c["o_kick"] - lo)
    for X in (ol, orr):
        X[:] = [x * go for x in X]
    so_l, so_r = list(ol), list(orr)
    R.blende_ende(so_l, so_r)
    Lo = [a + b for a, b in zip(L, so_l)]
    Ro = [a + b for a, b in zip(Rr, so_r)]
    (Lo, Ro), i, pk, g = B.normieren([Lo, Ro], -23.0, tmp, "kampf35")
    print("r35: roh %.1f LUFS, Spitze %.1f dBFS, Verstaerkung %.1f dB" % (i, pk, g), flush=True)
    B.ogg_schreiben([Lo, Ro], Path(aus) / "kampf-r35.ogg", tmp, sha=True)
    res = {"g": g, "kick_roh": kick_l, "orgel_roh": R.stem_lufs([ol, orr], tmp, "o35b"),
           "basis_roh": R.stem_lufs([(basis[0] * 3)[:n], (basis[1] * 3)[:n]], tmp, "basis35"),
           "hat_roh": R.stem_lufs(list(st["hat"]), tmp, "hat35")}
    print(json.dumps(res, indent=1), flush=True)
    json.dump(res, open(Path(tmp) / "stems35.json", "w"), indent=1)
    rd = lambda l: [(round(t, 4), k, round(gg, 3)) for t, k, gg in l]
    json.dump({"orgel": rd(ev_o), "kick": rd(ev["kick"]), "hat": rd(ev["hat"]), "lead": [], "bass": []}, open(Path(aus) / "ereignisse35.json", "w"))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--tmp", required=True)
    ap.add_argument("--aus", required=True)
    ap.add_argument("--basis", required=True)
    a = ap.parse_args()
    Path(a.aus).mkdir(parents=True, exist_ok=True)
    Path(a.tmp).mkdir(parents=True, exist_ok=True)
    kampf_bauen35(B.basis_laden(a.basis), a.aus, a.tmp, False)


if __name__ == "__main__":
    main()
