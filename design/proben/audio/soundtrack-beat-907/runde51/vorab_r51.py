"""Runde 51: schneller Vorab-Check ohne Bau: Ereignisplan je Fassung (Zahl je Takt, Raster) und Klaenge rendern (Spitze, Laenge, Renderzeit).
Aufruf: python vorab_r51.py [a|b|c ...]"""
import sys
import time
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import klang_r51 as K51  # noqa: E402
import klang_r49 as K  # noqa: E402

for v in (sys.argv[1:] or ["a", "b", "c"]):
    p = K51.anwenden(v)
    ev = K.ereignisse(v)
    n_takt = len(ev) / p["bars"]
    namen = sorted(set(n for _t, n, _g in ev))
    print(v, p["name"], "BPM", p["bpm"], "Takt %.4f s" % K.BAR, "Takte", p["bars"], "Ereignisse", len(ev), "je Takt %.1f" % n_takt, "Klaenge", len(namen))
    t0 = time.time()
    st = K.stimmen(v)
    print("  Render %.1f s" % (time.time() - t0))
    for nm in namen[:60]:
        x = st[nm]
        print("   %-16s %.3f s  Spitze %.2f  Anzahl %d" % (nm, len(x) / 44100, max(abs(a) for a in x), sum(1 for e in ev if e[1] == nm)))
    assert abs(K.BAR * K.BARS - 64.0) < 1e-6, K.BAR * K.BARS
    assert max(t for t, _n, _g in ev) < 64.0
