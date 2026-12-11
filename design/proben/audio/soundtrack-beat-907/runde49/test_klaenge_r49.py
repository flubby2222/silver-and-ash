"""Runde 49: Vorversuch der Einzelklaenge (vor dem Bauen): Spitze, Dauer, Zeit bis -20 dB, Schwerpunkt, Anstieg am Anfang,
Kreuzkorrelation (+-20 ms) gegen die Boss-Klaenge (Kick, Snare, Hi-Hat aus klang_r31, wie im Boss-Track benutzt). Grenze < 0,30.
Aufruf: python test_klaenge_r49.py"""
import math
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
for p in ("runde31", "runde45", "runde44", "runde32"):
    sys.path.insert(0, str(HERE.parent / p))
sys.path.insert(0, str(HERE.parents[4] / "tools" / "audio"))
sys.path.insert(0, str(HERE.parent))
import klang_r49 as K  # noqa: E402
import klang_r31 as KL  # noqa: E402
import messen_vorlagen_r49 as MV  # noqa: E402
from korr_r49 import kreuz  # noqa: E402
from synth import SR  # noqa: E402


def main():
    boss = {"kick": KL.kick(), "snare": KL.snare(), "hat": KL.hihat()}
    worst = 0.0
    for v in "abc":
        for nm, x in K.stimmen(v).items():
            m = MV.messen(x)
            r = {b: round(kreuz(x, y), 3) for b, y in boss.items()}
            ramp = next((i for i, a in enumerate(x) if abs(a) > 0.05), -1) / SR * 1000
            worst = max(worst, max(r.values()))
            print(v, nm, "Spitze %.2f" % max(abs(a) for a in x), "-20dB(ms) %d" % m["t_minus20db_ms"], "Schwerpunkt %d Hz" % m["schwerpunkt_hz"],
                  "erster Wert >0,05 nach %.2f ms" % ramp, "Kreuz", r, "erstes Sample %.4f" % x[0], flush=True)
    print("groesste Kreuzkorrelation", round(worst, 3))


if __name__ == "__main__":
    main()

