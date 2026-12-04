"""Messen Runde 34: Hall-Impulsantwort (Nachhallzeit, Anteil unter 200 Hz), Anschlaege je Orgel-Stem und Sekunden-Stellen (aus ereignisse34a/b.json).
Aufruf: python messen_r34.py <ordner mit ereignisse34a.json und ereignisse34b.json>
Lautheit und Baender: python ../runde32/messen_r32.py --diff kampf-r34-a.ogg kampf-r34-b.ogg [--von S --bis S]
"""
import json
import math
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import klang_r34 as O  # noqa: E402
from synth import SR, n_of, svf  # noqa: E402

BAR = 2.0


def ir_baender(rt, damp):
    n = n_of(1.0)
    ir = O.hall([1.0] + [0.0] * (n - 1), rt, damp, tail=rt * 1.5)
    gesamt = sum(v * v for v in ir)
    out = {}
    for lo, hi in ((20, 120), (120, 200), (200, 500), (500, 2000), (2000, 8000)):
        x = svf(svf(ir, hi, 0.707, "lp"), lo, 0.707, "hp") if lo > 20 else svf(ir, hi, 0.707, "lp")
        out[(lo, hi)] = 10 * math.log10(sum(v * v for v in x) / gesamt + 1e-20)
    return out


def main(ordner):
    for v, rt in (("a", 1.8), ("b", 3.5)):
        print("Hall %s (Soll %.1f s): Anteil der Hall-Energie je Band an der gesamten Impulsantwort (dB): %s" % (v, rt, "  ".join("%d-%d Hz: %.1f" % (lo, hi, d) for (lo, hi), d in ir_baender(rt, 3500.0 if v == "a" else 3000.0).items())))
    for v in ("a", "b"):
        ev = json.load(open(Path(ordner) / ("ereignisse34%s.json" % v)))
        o = [e for e in ev["orgel"] if e[0] < 32 * BAR]
        ln = [int(e[1].split(":")[2]) for e in o]
        art = {}
        for e in o:
            art[e[1].split(":")[0]] = art.get(e[1].split(":")[0], 0) + 1
        takte_o = sorted({int(e[0] // BAR) for e in o})
        takte_l = sorted({int(e[0] // BAR) for e in ev["lead"] if e[0] < 32 * BAR})
        print("Fassung %s: Orgel %d Anschlaege (%s), mittlere Laenge %.2f s, Takte %s" % (v, len(o), art, sum(ln) / len(ln) * 0.125, takte_o))
        aktiv = {s: {int(t // BAR) for t, _k, _g in ev[s]} for s in ("kick", "hat", "bass")}
        for lab, takte in (("Orgel", takte_o), ("Lead", takte_l)):
            for bed, name in ((("kick", "hat", "bass"), "nur Basis"), (("kick", "hat"), "Basis plus Bass")):
                ks = [k for k in takte if all(k not in aktiv[b] for b in bed)]
                print("  %s %s: Sekunden %s" % (lab, name, ["%d-%d" % (k * 2, k * 2 + 2) for k in ks]))
        print("  Lead: %d Anschlaege in %d Takten" % (len([e for e in ev["lead"] if e[0] < 32 * BAR]), len(takte_l)))


if __name__ == "__main__":
    main(sys.argv[1])
