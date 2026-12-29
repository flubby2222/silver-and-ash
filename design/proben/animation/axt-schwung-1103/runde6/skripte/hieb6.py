"""Runde 6 zu #1103: liest haltungen.json samt dem Schlag ins Leere. Jede Fassung erscheint zweimal: name und name/leer."""
import json
import os
import sys

import numpy as np

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "runde5", "skripte"))
from hieb5 import einblick, h, lies  # noqa: E402,F401


def lies6(pfad):
    aus = {}
    with open(pfad, encoding="utf-8") as f:
        roh = json.load(f)
    for name, v in lies(pfad).items():
        aus[name] = v
        if "leer_schnell" in roh[name]:
            aus[name + "/leer"] = dict(v, **{a: [(s["bis"], s["ort"], s["winkel"], np.array([s[f] for f in h.FELDER], float))
                                               for s in roh[name]["leer_" + a]] for a in ("schnell", "geladen")})
    return aus
