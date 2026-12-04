"""Runde 40 (Issue #907): boss-r39-3 (Basis, Kick, Hi-Hat, Arp a, schwerer Klang "Pumpe") mit dem gezupften Synth (Arp) weiter leiser.
Nur der Arp-Pegel aendert sich: a = 4 dB, b = 8 dB leiser als in r39-3 (dort -10 dB gegenueber r38-a, also hier -14 / -18 dB).
Alles andere kommt unveraendert aus bauen_r39 (Monkeypatch von ARP_DB): Muster, Pumpe, Kick, Hi-Hat, Basis, Laenge, Normierung auf -23 LUFS.
Zusaetzlich wird r39-3 neu gerendert (Referenz, Hash gegen runde39/wav-boss-r39-3.sha256) und je Fassung Stem-Pegel nach /info40-*.json geschrieben.
Aufruf (Pfade D:/...): python bauen_r40.py --tmp <ordner> --aus <ordner> --basis <basis120.pkl>
"""
import argparse
import hashlib
import json
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent / "runde39"))
import bauen_r39 as R39  # noqa: E402
from synth import n_of  # noqa: E402

B = R39.B
FASSUNGEN = {"ref": -10.0, "a": -14.0, "b": -18.0}   # ARP_DB je Fassung (ref = boss-r39-3)


def bauen(tag, arp_db, basis, heavy, aus, tmp):
    R39.ARP_DB = arp_db
    L, R, info, ev, stems = R39.mischen(basis, heavy, tmp, -24.2, "r40" + tag)
    (L, R), i, pk, g = B.normieren([L, R], -23.0, tmp, "kampf40-" + tag, spitze_max=-1.0)
    sl = lambda ch, nm: R39.stem_lufs(list(ch), tmp, nm)
    base = [(basis[0] * 3)[:len(L)], (basis[1] * 3)[:len(L)]]
    roh = {"kick": sl(stems["kick"], "k40"), "hat": sl(stems["hat"], "h40"), "arp": sl(stems["arp"], "a40"),
           "pumpe": sl(stems["heavy"], "p40"), "basis": sl(base, "b40")}
    info.update(arp_db_gegen_r38a=arp_db, roh_lufs=round(i, 2), verstaerkung_db=round(g, 4),
                stem_lufs_roh={k: round(v, 3) for k, v in roh.items()},
                stem_lufs_ausgabe={k: round(v + g, 3) for k, v in roh.items()})
    name = Path(aus) / ("boss-r40-%s.ogg" % tag if tag != "ref" else "ref39-3.ogg")
    w = B.ogg_schreiben([L, R], name, tmp, sha=False)
    info["wav_sha256"] = hashlib.sha256(Path(w).read_bytes()).hexdigest()
    json.dump(info, open(Path(tmp) / ("info40-%s.json" % tag), "w"), indent=1)
    print(tag, json.dumps(info), flush=True)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--tmp", required=True)
    ap.add_argument("--aus", required=True)
    ap.add_argument("--basis", required=True)
    ap.add_argument("--fassung", default="ref,a,b")
    a = ap.parse_args()
    Path(a.aus).mkdir(parents=True, exist_ok=True)
    basis = B.basis_laden(a.basis)
    heavy = R39.heavy_stems(a.tmp, R39.R38.ereignisse())[3]
    for t in a.fassung.split(","):
        bauen(t, FASSUNGEN[t], basis, heavy, a.aus if t != "ref" else a.tmp, a.tmp)
    R39.ARP_DB = -10.0


if __name__ == "__main__":
    main()
