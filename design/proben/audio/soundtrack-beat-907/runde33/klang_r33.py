"""Runde 33 (Issue #907): synthetisch angedeutete Orgel fuer die Rolle der gestrichenen Gitarre. Alles per Synthese-Skript, nichts aufgenommen.

orgel  Additive Teiltoene nach Art von Pfeifenregistern (Bezeichnungen wie bei Orgeln: 16' = halbe Frequenz, 8' = Grundton, 4' = Oktave, 2 2/3' = Quinte
       darueber, 2' = zwei Oktaven, 1 3/5' = Terz darueber): Gewichte 0,25 / 1,0 / 0,6 / 0,4 / 0,3 / 0,12, dazu 6. und 8. Teilton leise. Je Ton zwei Stimmen
       (+-3 Cent) und ein langsames Tremulant (5 Hz, 3,5 Prozent); ein kurzer Anblas-Hauch (Rauschband um das Doppelte des Grundtons, 25 ms). Danach ein
       leichtes tanh (1,25-fach, damit die Teiltoene etwas rauer werden) und ein Tiefpass bei 3,4 kHz. Bewusst kein Plaetschern von Kirchenorgel-Hall und
       keine Verzerrung wie beim Zerr-Synth aus Runde 32: Klang bleibt sauber, aber klar synthetisch.
  oh   gehalten: Einsatz 0,22 s (weich), langsames Anschwellen ueber die Dauer, Ausklang 0,35 s. Akkord: Grundton, Quinte, Oktave, Terz in der Oktave darueber,
       Quinte darueber, zwei Oktaven.
  os   gestossen: Einsatz 10 ms, Ausklang 70 ms, Dauer = Notenlaenge. Akkord: Grundton, Quinte, Oktave, Quinte darueber (offener Kraftakkord ohne Terz: haerter, dunkler).
Tonlage: Grundton der Basis (MIDI 36 bis 45) als tiefster Ton; die Bass-Figur liegt eine Oktave tiefer.
"""
import math
import random
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent))
sys.path.insert(0, str(HERE.parents[4] / "tools" / "audio"))

import bauen_musik as M  # noqa: E402
import musik_klang as K  # noqa: E402
from synth import SR, n_of, svf, white  # noqa: E402

TW = 2.0 * math.pi
# (Vielfaches des Grundtons, Gewicht): 16', 8', 4', 2 2/3', 2', 1 3/5', 6., 8. Teilton
REGISTER = ((0.5, 0.25), (1, 1.0), (2, 0.6), (3, 0.4), (4, 0.3), (5, 0.12), (6, 0.08), (8, 0.05))


def _terz(r):
    return 3 if r in (40, 45) else 4


def akkord(root, art):
    if art == "oh":
        return [root, root + 7, root + 12, root + 12 + _terz(root), root + 19, root + 24]
    return [root, root + 7, root + 12, root + 19]


def orgel(root, dauer, art, seed=0):
    rng = random.Random(seed * 17 + root)
    halten = art == "oh"
    a, r = (0.22, 0.35) if halten else (0.010, 0.07)
    n = n_of(dauer + r)
    out = [0.0] * n
    notes = akkord(root, art)
    for m in notes:
        f0 = K.hz(m)
        gw = 1.0 if m < root + 12 else 0.8                      # hoeher liegende Toene etwas leiser
        for det in (-3.0, 3.0):
            f = f0 * 2 ** (det / 1200.0)
            p0 = rng.uniform(0, TW)
            for k, w in REGISTER:
                fk = f * k
                if fk > 7000.0:
                    continue
                wk = TW * fk / SR
                am = 0.5 * w * gw
                for i in range(n):
                    out[i] += am * math.sin(wk * i + p0)
    wt = TW * 5.0 / SR
    dn, rn, an = n_of(dauer), n_of(r), n_of(a)
    for i in range(n):
        g = 1.0 + 0.035 * math.sin(wt * i)
        if halten:
            g *= 0.80 + 0.20 * min(1.0, i / max(1.0, 0.8 * dn))
        if i < an:
            g *= 0.5 - 0.5 * math.cos(math.pi * i / an)
        if i >= dn:
            g *= 0.5 + 0.5 * math.cos(math.pi * min(1.0, (i - dn) / rn))
        out[i] *= g
    cn = n_of(0.025)
    ch = svf(white(cn, rng), min(K.hz(root) * 2.0, 3500.0), 4.0, "bp")
    ref = max(abs(v) for v in out)
    for i in range(min(cn, n)):
        out[i] += (0.25 if not halten else 0.12) * ch[i] * math.exp(-i / (0.008 * SR)) * ref
    p = max(abs(v) for v in out)
    out = [math.tanh(1.25 * v / p) for v in out]
    out = svf(svf(out, 3400.0, 0.707, "lp"), 60.0, 0.707, "hp")
    p = max(abs(v) for v in out)
    return M._tail_fade([0.9 * v / p for v in out], 8.0)
