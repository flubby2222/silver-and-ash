"""Sucht eine Haltung zu einem Ziel aus ziele.json, von einer Startdatei aus:
suchen.py <startzahl> <zielname> <start.json> <aus.json>

start.json: {"hit": [10 Werte], ...} wie haltungen.json (es zählt der Eintrag <zielname>) oder [[10 Werte], ...].
"""
import json
import os
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from haltung import *  # noqa: E402,F401,F403

seed, name = int(sys.argv[1]), sys.argv[2]
t = json.load(open(__file__.replace("suchen.py", "ziele.json"), encoding="utf-8"))[name]
start = json.load(open(sys.argv[3]))
start = voll(start[name] if isinstance(start, dict) else start[0])
t.setdefault("von", start.tolist())
best, fb = suche(t, start, 0, n=2500)
rng = np.random.default_rng(seed)
for _ in range(3):
    k, f = suche(t, best + rng.normal(0, 1, 10) * np.array([6, 6, 6, .015, .015, .015, .02, 10, 8, 8]), 0, n=1200)
    if f < fb:
        best, fb = k, f
best, fb = suche(t, best, 100 + seed, n=1500, streu=np.array([1, 1, 1, .003, .003, .003, .003, 2, 1, 1]))
json.dump([best.round(3).tolist(), fb], open(sys.argv[4], "w"))
print(sys.argv[4], round(fb, 1), best.round(3).tolist(), kosten(best, t, True))
print("  ", zeile(messen(best, 3)))
