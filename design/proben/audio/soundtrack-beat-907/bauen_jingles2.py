"""Hoerprobe Soundtrack mit Beat (Issue #907), Runde 2: Jingles je Seltenheitsstufe, zwei neue Reihen.

Aufruf:
  python bauen_jingles2.py --aus <ordner>

Regeln dieser Runde: nur gesetzte Toene (kein Gleiten der Tonhoehe, kein Anschwellen aus Rauschen), mehrstimmig, auch hohe Lagen.
Die Stufen unterscheiden sich in dreierlei: Laenge (1,0 / 1,3 / 1,7 / 2,0 s), Stimmenzahl (1 / 2 / 3-4 / 5-6) und hoechster Ton.
Alle Toene aus e-Moll (E F# G A H C D), Klang aus denselben Instrumenten wie die Stuecke (bauen_musik2.py).

  c  "glas-und-harfe"     Glas (Glocke), gezupfte Harfe, Orgel, Stimme: Worn ein Glaston, Forged zwei, Royal aufsteigender
                           Dreiklang mit Orgel, Vampiric tiefe Orgel (E2) mit Stimme und Glasglanz bis e6.
  d  "stimmen-und-orgel"  Stimmen (hoher Chor), Harfe, Orgel: Worn eine Stimme, Forged Terz-Quinte-Paar mit Harfe, Royal
                           Dreiklang mit zwei Harfentoenen darueber, Vampiric tiefer Orgelgrund, vier Stimmen, Glas und Harfe.
"""
import argparse
import hashlib
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

import bauen_jingles as J  # noqa: E402
import bauen_musik2 as R  # noqa: E402
from synth import add_into, n_of, normalize, write_wav, zeros  # noqa: E402

TIERS = J.TIERS
INST_GAIN = dict(stimme=0.5, harfe=0.6, orgel=0.35, glas=0.6)


def spielen(score, total):
    """score: (Beginn s, Instrument, MIDI, Dauer s, Anschlag)."""
    out = zeros(n_of(total))
    for s, inst, m, d, v in score:
        x = normalize(R.VOICES[inst](m, d, 1.0, 5), 1.0)
        add_into(out, [a * INST_GAIN[inst] * v for a in x], n_of(s), 1.0)
    return out


SCORES = {
    "c": [
        # 1 worn: ein Glaston
        [(0.0, "glas", 64, 1.0, 0.8)],
        # 2 forged: zwei Toene (E4, H4), Harfe darueber
        [(0.0, "glas", 64, 1.3, 0.8), (0.18, "glas", 71, 1.2, 0.8), (0.18, "harfe", 83, 1.0, 0.5)],
        # 3 royal: Dreiklang aufwaerts E4 H4 E5, Orgel E3+H3 tragend, Harfe G5
        [(0.0, "glas", 64, 1.7, 0.8), (0.15, "glas", 71, 1.5, 0.8), (0.30, "glas", 76, 1.4, 0.8),
         (0.0, "orgel", 52, 1.2, 0.9), (0.0, "orgel", 59, 1.2, 0.7), (0.45, "harfe", 79, 1.0, 0.6), (0.60, "harfe", 83, 1.0, 0.6)],
        # 4 vampiric: Orgel E2 E3 H3 als Grund, Glas E4 G4 H4 E5 aufwaerts, Stimme H5 und e6-Glas darueber, Harfe fuellt
        [(0.0, "orgel", 40, 1.7, 1.0), (0.0, "orgel", 52, 1.7, 0.8), (0.0, "orgel", 59, 1.6, 0.6),
         (0.0, "glas", 64, 2.0, 0.8), (0.12, "glas", 67, 1.9, 0.7), (0.24, "glas", 71, 1.8, 0.7), (0.36, "glas", 76, 1.7, 0.7),
         (0.55, "stimme", 83, 1.2, 1.0), (0.55, "glas", 88, 1.4, 0.7), (0.75, "harfe", 91, 0.8, 0.4), (0.95, "harfe", 88, 0.8, 0.4)],
    ],
    "d": [
        # 1 worn: eine Stimme H4
        [(0.0, "stimme", 71, 0.7, 1.0)],
        # 2 forged: Stimmenpaar E4+H4, Harfe E5 danach
        [(0.0, "stimme", 64, 0.9, 0.9), (0.0, "stimme", 71, 0.9, 1.0), (0.30, "harfe", 76, 0.9, 0.7)],
        # 3 royal: Dreiklang E4 H4 G5 als Stimmen, Harfe H5 und E6 darueber
        [(0.0, "stimme", 64, 1.2, 0.9), (0.0, "stimme", 71, 1.2, 0.9), (0.0, "stimme", 79, 1.2, 1.0),
         (0.30, "harfe", 83, 1.0, 0.7), (0.50, "harfe", 88, 1.0, 0.7)],
        # 4 vampiric: Orgel E2+E3, vier Stimmen E4 G4 H4 D5 (e7), dann H5, dazu Glas E6 und Harfe
        [(0.0, "orgel", 40, 1.7, 1.0), (0.0, "orgel", 52, 1.7, 0.8),
         (0.0, "stimme", 64, 1.5, 0.8), (0.0, "stimme", 67, 1.5, 0.8), (0.0, "stimme", 71, 1.5, 0.9), (0.0, "stimme", 74, 1.5, 0.9),
         (0.55, "stimme", 83, 1.2, 1.0), (0.55, "glas", 88, 1.4, 0.7), (0.80, "harfe", 86, 0.8, 0.5), (1.00, "harfe", 88, 0.8, 0.5)],
    ],
}
NAMES = {"c": "glas-und-harfe", "d": "stimmen-und-orgel"}


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--aus", required=True)
    a = ap.parse_args()
    out = Path(a.aus)
    out.mkdir(parents=True, exist_ok=True)
    for ver in ("c", "d"):
        series = []
        for score, (name, dur, target) in zip(SCORES[ver], TIERS):
            y = J.fertig(spielen(score, dur), dur, target)
            series.append(y)
            p = out / f"jingle2-{ver}-{name}-{NAMES[ver]}.wav"
            write_wav(p, [y])
            print(p.name, hashlib.sha256(p.read_bytes()).hexdigest()[:12], flush=True)
        gap = [0.0] * n_of(1.2)
        reihe = []
        for i, y in enumerate(series):
            reihe += y + (gap if i < len(series) - 1 else [])
        p = out / f"jingle2-{ver}-reihe-{NAMES[ver]}.wav"
        write_wav(p, [reihe])
        print(p.name, hashlib.sha256(p.read_bytes()).hexdigest()[:12], flush=True)


if __name__ == "__main__":
    main()
