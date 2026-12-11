"""Rauschanteil und Tonhoehe der Ersatzstimmen (Runde 11) neben den ersetzten (nur Messung, trockene Einzelklaenge)."""
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

import messen_r11 as M  # noqa: E402
import bauen_r7 as B7  # noqa: E402
import bauen_r3 as R  # noqa: E402
import bauen_r11 as B11  # noqa: E402

if __name__ == "__main__":
    B7.setup()
    kit = R.kit()
    for nm in ("snare", "ghost", "hat", "kick", "tomE", "tomB"):
        print("alt  " + M.zeile(M.stimme(kit[nm], nm)), flush=True)
        print("neu  " + M.zeile(M.stimme(B11.ersatz(nm), nm)), flush=True)
