"""Diagnose: Pad-Synth 0-10 s trocken mit begrenzter Saegetabelle, durch die PS1-Kette, Knistern-Stellen zaehlen (fmax als Argument; 0 = Original)."""
import sys, json, pickle
from pathlib import Path
HERE = Path(__file__).resolve().parent
for r in ("runde47", "runde46", "runde45", "runde44"):
    sys.path.insert(0, str(HERE.parent / r))
sys.path.insert(0, str(HERE.parents[4] / "tools" / "audio"))
import bauen_r47 as B
import klang_r48 as K48
import diag_quelle_r48 as D
from synth import n_of, lin
fmax = float(sys.argv[1])
if fmax > 0:
    K48.einschalten(fmax)
n = n_of(10.0)
(dl, dr) = B.glatt_gate([(t, k, g) for t, k, g in B.ereignisse()["synth"] if t < 10.0], n, [(0.0, 10.0, B.PAD_NOTEN[0])])

wl, wr = B._hall1(dl, 6), B._hall1(dr, 7)
dl, dr = B.BA.einbetten([list(dl), list(dr)], [list(wl), list(wr)], B.EIN["dry_g"], B.EIN["wet_g"], B.EIN["lp_misch"], n)
print("Spitze roh", max(max(abs(v) for v in dl), max(abs(v) for v in dr)), flush=True)
info = {"stem_gewinn_db": {"synth": -23.041}, "verstaerkung_db": -3.0555}
pk0 = max(max(abs(v) for v in dl), max(abs(v) for v in dr))
vor = (0.5 / pk0) if len(sys.argv) > 2 else 1.0
x = B.BA.kette([[v * vor for v in dl], [v * vor for v in dr]])
sk = lin(info["stem_gewinn_db"]["synth"]) * lin(info["verstaerkung_db"]) / vor
for c in (0, 1):
    name, kn = D.mess(("x", [v * sk for v in x[c][:n]], 0.0, 10.0))
    print("vor", round(vor,3), "fmax", fmax, "kanal", c, "Knistern", len(kn), [round(s[0], 3) for s in kn])
