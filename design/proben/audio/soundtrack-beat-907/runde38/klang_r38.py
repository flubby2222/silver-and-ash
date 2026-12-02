"""Runde 38 (Issue #907): der gezupfte Synth (Arp) aus r37, dunkler und mit mehr Hall. Alles per Synthese.
Urteil zu r37: Gezupfter Synth passt, braucht Ueberarbeitung: mehr Hall, etwas dunkler.
Arp-Klang wie klang_r37.arp (Saegezahn+Saegezahn+Puls), nur die Tiefpass-Huellkurve wird mit k skaliert (r37: 4000 -> 700 Hz, Tau 30 ms, k = 1),
dazu ein fester Nachfilter (Tiefpass 2. Ordnung, nur Fassung b). Tonfolge und Muster kommen unveraendert aus bauen_r37.
"""
import math
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent / "runde37"))
import klang_r37 as KN  # noqa: E402
import bauen_musik as M  # noqa: E402
import musik_klang as K  # noqa: E402
from synth import SR, n_of, svf  # noqa: E402


def arp38(m, k=1.0, nach_hz=None):
    f = K.hz(m)
    n = n_of(0.34)
    x = [0.0] * n
    p1 = p2 = p3 = 0.0
    for i in range(n):
        p1 = (p1 + f * 2 ** (-6 / 1200.0) / SR) % 1.0
        p2 = (p2 + f * 2 ** (6 / 1200.0) / SR) % 1.0
        p3 = (p3 + f / SR) % 1.0
        x[i] = 0.5 * (2 * p1 - 1) + 0.5 * (2 * p2 - 1) + 0.3 * (1.0 if p3 < 0.3 else -1.0)
    fc = [k * (700.0 + 3300.0 * math.exp(-(i / SR) / 0.030)) for i in range(n)]
    y = svf(x, fc, 1.3, "lp")
    if nach_hz:
        y = svf(y, nach_hz, 0.707, "lp")
    y = [v * min(1.0, (i / SR) / 0.002) * math.exp(-(i / SR) / 0.11) for i, v in enumerate(y)]
    y = svf(y, 150.0, 0.707, "hp")
    return KN.M._tail_fade(KN._norm(y), 10.0)
