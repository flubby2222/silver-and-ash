"""Was am Bass trommelartig sein kann (Runde 29): Huellkurve und Einsatz der Bass-Toene von r28, r29-a und r29-b.

Aufruf: python messen_bass29.py     (120 BPM)
Je Ton: Anstiegszeit (10 % bis 90 % der Spitze der 2-ms-Huellkurve), Abfall von der Spitze auf -20 dB, Dauer ueber -20 dB, Tonhoehe in den ersten 30 ms gegen 300 bis 400 ms
(Nulldurchgaenge), Schwerpunkt; dazu der Anteil der Bass-Ereignisse, die auf einen Kick-Schlag fallen (innerhalb 5 ms), und die Anzahl je Minute.
"""
import math
import os
import sys
from pathlib import Path

os.environ["SILVERASH_STUECK"] = "120"
os.environ["SILVERASH_MODUL"] = "stuecke_r28"
HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
sys.argv = [sys.argv[0], "--bpm", "120"]

import bauen_r28 as B28  # noqa: E402
import klang_r28 as K28  # noqa: E402
import klang_r29 as K29  # noqa: E402
import stuecke_r29 as S29  # noqa: E402
from synth import SR  # noqa: E402

R, B7, S = B28.R, B28.B7, B28.S


def huell(x, hop=0.002):
    h = int(hop * SR)
    return [max(abs(v) for v in x[i:i + h]) for i in range(0, len(x) - h, h)]


def kennzahlen(x):
    e = huell(x)
    pk = max(e)
    ip = e.index(pk)
    t10 = next(i for i, v in enumerate(e) if v >= 0.1 * pk)
    t90 = next(i for i, v in enumerate(e) if v >= 0.9 * pk)
    # Ausklingen: letzter Block, der noch ueber -20 dB der Spitze liegt (ohne die Endblende)
    ueber = [i for i, v in enumerate(e) if v >= 0.1 * pk]
    abf = next((i for i in range(ip, len(e)) if e[i] < 0.1 * pk), len(e) - 1)

    def f0(a, b):
        seg = x[int(a * SR):int(b * SR)]
        z = sum(1 for i in range(1, len(seg)) if seg[i - 1] < 0 <= seg[i])
        return z / (b - a)
    # Schwerpunkt ueber DFT grob: Mittel der Nulldurchgangsrate ersetzt ihn nicht; hier ueber die Differenz (hohe Anteile)
    d = sum(abs(x[i] - x[i - 1]) for i in range(1, len(x))) / max(1e-9, sum(abs(v) for v in x))
    return dict(anstieg_ms=(t90 - t10) * 2, abfall20_ms=(abf - ip) * 2, ueber20_ms=(ueber[-1] - ueber[0]) * 2, spitze_ms=ip * 2,
                f_anfang=f0(0.005, 0.035), f_spaeter=f0(0.30, 0.40) if len(x) > 0.42 * SR else float("nan"), rauheit=d)


def main():
    B7.setup()
    P = S.STUECKE[120]
    kick_t = sorted(e[0] for e in B28.ev_kit(P) if e[1] == "kick")
    for name, ev in (("r28", S.bass_events(P)), ("r29", S29.bass_events(P))):
        sam = sum(1 for e in ev if any(abs(e[0] - k) < 0.005 for k in kick_t))
        print("%s: %d Bass-Ereignisse, %d je Minute, %.0f %% fallen auf einen Kick-Schlag (r28-Kicks), laengster Ton %.2f s" % (
            name, len(ev), len(ev) * 60.0 / (R.BAR * 32), 100.0 * sam / len(ev), 0.35 if name == "r28" else R.BAR))
    proben = [("r28 bm36 (Schlag, Abfall 0,10 s, 0,35 s lang)", K28.bass_ton(36, 0.10, 0.35)),
              ("r28 bl36 (lang, Abfall 0,45 s, 1,4 s)", K28.bass_ton(36, 0.45, 1.4)),
              ("r29-a bh36 (gehalten, 2,04 s)", K29.bass_halten(36, R.BAR + 0.04)),
              ("r29-b bh36 (808, 2,04 s)", K29.bass_808(36, R.BAR + 0.04))]
    for nm, x in proben:
        k = kennzahlen(x)
        print("%-46s Anstieg %.0f ms, Spitze bei %.0f ms, Abfall auf -20 dB %.0f ms, ueber -20 dB %.0f ms, Tonhoehe 5-35 ms %.0f Hz / 300-400 ms %.0f Hz, Rauheit %.3f"
              % (nm, k["anstieg_ms"], k["spitze_ms"], k["abfall20_ms"], k["ueber20_ms"], k["f_anfang"], k["f_spaeter"], k["rauheit"]))


if __name__ == "__main__":
    main()
