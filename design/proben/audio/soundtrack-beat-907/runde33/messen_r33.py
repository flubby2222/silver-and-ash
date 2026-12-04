"""Messen Runde 33: Anschlaege je Takt (Lead in a, Orgel in b) und Sekunden-Stellen, an denen sie allein ueber der Basis stehen (aus ereignisse33a/b.json).
Aufruf: python messen_r33.py <ordner mit ereignisse33a.json und ereignisse33b.json>
Bandvergleich und Lautheit: python ../runde32/messen_r32.py --diff kampf-r33-a.ogg kampf-r33-b.ogg [--von S --bis S]
"""
import json
import sys
from pathlib import Path

BAR = 2.0


def takte(ev):
    d = {}
    for t, _k, _g in ev:
        d[int(t // BAR)] = d.get(int(t // BAR), 0) + 1
    return d


def luecken(namen, ev):
    """Takte (0-basiert), in denen `namen` (Stimmen) spielen und sonst nur Stimmen aus `mit` ausser der Basis."""
    return {s: sorted({int(t // BAR) for t, _k, _g in ev[s]}) for s in namen}


def main(ordner):
    for v, st in (("a", "lead"), ("b", "gitarre")):
        ev = json.load(open(Path(ordner) / ("ereignisse33%s.json" % v)))
        aktiv = {s: {int(t // BAR) for t, _k, _g in ev[s]} for s in ("kick", "hat", "bass", "lead", "gitarre")}
        t = takte([e for e in ev[st] if e[0] < 32 * BAR])
        print("Fassung %s (%s): %d Anschlaege in %d Takten, %.1f je Takt; Takte %s" % (v, "Lead" if v == "a" else "Orgel", sum(t.values()), len(t), sum(t.values()) / len(t), dict(sorted(t.items()))))
        for lab, bed in (("nur Basis (kein Kick, Hi-Hat, Bass)", ("kick", "hat", "bass")), ("Basis plus Bass (kein Kick, Hi-Hat)", ("kick", "hat")), ("mit Kick und Hi-Hat, ohne Lead/Orgel-Pause", ())):
            if not bed:
                continue
            ks = sorted(k for k in aktiv[st] if k < 32 and all(k not in aktiv[b] for b in bed))
            print("  %s: Takte %s = Sekunden %s" % (lab, ks, ["%d-%d" % (k * 2, k * 2 + 2) for k in ks]))
        # Takte ohne den Solisten, aber sonst Spiel (Pausen)
        print("  Takte ohne Solist zwischen 12 und 31: %s" % sorted(k for k in range(12, 32) if k not in aktiv[st]))


if __name__ == "__main__":
    main(sys.argv[1])
