"""Messung Runde 36: Anschlaege je Stem und Fenster (r35/a/b), Gleichheit ausserhalb der Fenster, Orgel-Ersteinsatz."""
import json
import sys
from pathlib import Path
H = Path(__file__).resolve().parent
E = {"r35": json.load(open(H.parent / "runde35" / "ereignisse35.json")),
     "a": json.load(open(H / "ereignisse36a.json")), "b": json.load(open(H / "ereignisse36b.json"))}
FEN = ((32, 40), (48, 52))
for k, e in E.items():
    print(k, "Orgel erster Einsatz %.1f s" % min(t for t, _, _ in e["orgel"]))
    for s in ("orgel", "kick", "hat"):
        print("  ", s, [sum(1 for t, _, _ in e[s] if a <= t < b) for a, b in FEN], "gesamt", len(e[s]))
im = lambda t: any(a <= t < b for a, b in FEN)
for v in ("a", "b"):
    for s in ("kick", "hat"):
        x = [tuple(e) for e in E[v][s] if not im(e[0])]
        y = [tuple(e) for e in E["r35"][s] if not im(e[0])]
        print(v, s, "ausserhalb gleich:", x == y)
    print(v, "orgel 40-48 und >=52 gleich zu r35:", [e for e in E[v]["orgel"] if not im(e[0])] == [e for e in E["r35"]["orgel"] if e[0] >= 40 and not im(e[0])] or [e for e in E[v]["orgel"] if not im(e[0])])
print("orgel a", E["a"]["orgel"]); print("orgel b == a ohne Lift:", [(t, k) for t, k, _ in E["a"]["orgel"]] == [(t, k) for t, k, _ in E["b"]["orgel"]])
