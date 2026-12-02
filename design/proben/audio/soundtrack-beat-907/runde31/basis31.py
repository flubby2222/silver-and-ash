"""Basis fuer Runde 31 (Issue #907): das Stueck aus dem Spiel, assets/audio/musik-boss.ogg ("b - Basspuls"), auf 120 BPM gerechnet.

Unveraendert gegenueber tools/audio/musik_boss_haendler.py: Noten (Grundtoene, Akkorde), Klangerzeuger (Basspuls, Glocke, Chor), Hall, PS1-Kette, Mischung.
Geaendert ist nur das Tempo: 96 -> 120 Schlaege/min, ein Takt dauert 2,0 s statt 2,5 s, die Schleife 32 s statt 40 s. Die Tonhoehen bleiben.
Aufruf: python basis31.py <ausgabe.pkl>   (schreibt die Schleife als Pickle {"l": [...], "r": [...]}, 44,1 kHz)
"""
import pickle
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[5] / "tools" / "audio"))

import musik_boss_haendler as MB  # noqa: E402
from synth import n_of  # noqa: E402

BPM = 120
BARS = 16
PLAN = [(4, [52, 55, 59, 64], 40), (2, [48, 55, 52, 60], 36), (2, [50, 54, 57, 62], 38),
        (4, [52, 55, 59, 64], 40), (2, [45, 52, 57, 60], 45), (2, [50, 54, 57, 62], 38)]
WURZELN = [w for nb, _ch, w in PLAN for _ in range(nb)]          # Grundton je Takt (MIDI), 16 Eintraege


def spec(bpm=BPM):
    beat, bar = 60.0 / bpm, 240.0 / bpm
    chords, pulses, bell, t = [], [], [], 0
    acc = [1.0, 0.5, 0.7, 0.5, 0.9, 0.5, 0.7, 0.5]
    for nb, ch, root in PLAN:
        chords.append((t * bar, nb * bar, ch + [root]))
        for b in range(t, t + nb):
            for i, a in enumerate(acc):
                pulses.append((b * bar + i * beat / 2.0, 0.5, root, a))
        t += nb
    for b, m in ((0, 40), (8, 40), (12, 45)):
        bell.append((b * bar, 8.0, m, 0.8))
    return dict(n=n_of(BARS * bar), choir=MB.chords_to_notes(chords), bell=bell, pulse=pulses,
                mix=dict(bell=-9.0, choir=0.0, pulse=-5.0), pan=dict(bell=-0.25, choir=0.0, pulse=0.0),
                formant=(0.3, 0.15, 0.06), low=0.5)


def rendern(bpm=BPM):
    s = spec(bpm)
    return MB.mischen(s, MB.rohspuren(s, None))


if __name__ == "__main__":
    l, r = rendern()
    Path(sys.argv[1]).write_bytes(pickle.dumps({"l": l, "r": r}))
    print("fertig", len(l))
