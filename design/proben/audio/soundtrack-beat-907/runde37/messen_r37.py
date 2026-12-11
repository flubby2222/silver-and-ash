"""Messung Runde 37: Anschlaege je Stimme (gesamt, je Takt), 4-s-Fenster ohne Ereignis, Lautheit, Baender je Zeitfenster (Paare), Spektrogramme.
Aufruf: python messen_r37.py [--png]
"""
import json
import subprocess
import sys
from pathlib import Path

H = Path(__file__).resolve().parent
sys.path.insert(0, str(H.parent / "runde32"))
import messen_r32 as M  # noqa: E402

BAR = 2.0
E = {f: json.load(open(H / ("ereignisse37-%d.json" % f))) for f in (1, 2, 3)}
D = {f: str(H / ("boss-r37-%d.ogg" % f)).replace("\\", "/") for f in (1, 2, 3)}


def dauer(p):
    return float(subprocess.run(["ffprobe", "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", p], capture_output=True, text=True).stdout)


def main():
    for f in (1, 2, 3):
        i, pk = M.lufs(D[f])
        print("Fassung %d: %.1f s, %.1f LUFS, Spitze %.1f dBFS" % (f, dauer(D[f]), i, pk))
        for v, ev in E[f].items():
            takte = sorted({int(t // BAR) for t, _, _ in ev if t < 32 * BAR})
            print("   %-7s gesamt %3d, Takte mit Stimme %2d, Anschlaege je Takt (Mittel dieser Takte) %.1f" % (v, len(ev), len(takte), len([1 for t, _, _ in ev if t < 32 * BAR]) / max(1, len(takte))))
        leer = []
        for a in range(4, 64, 4):
            n = sum(1 for v, ev in E[f].items() for t, k, _ in ev if a <= t < a + 4 or (v == "riser" and t < a + 4 and t + 4 > a))
            n_s = sum(1 for v, ev in E[f].items() if v in ("kick", "tom", "amboss", "kette", "hat") for t, _, _ in ev if a <= t < a + 4)
            if n == 0 or n_s == 0:
                leer.append((a, n, n_s))
        print("   4-s-Fenster ab 4 s ohne Ereignis oder ohne Schlagwerk:", leer or "keine")
    for fa, fb in ((1, 2), (1, 3), (2, 3)):
        for von, bis in ((8, 16), (16, 24), (24, 32), (40, 56)):
            xa, xb = M.baender(D[fa], von, bis), M.baender(D[fb], von, bis)
            print("%d-%d s  %d minus %d: " % (von, bis, fa, fb) + " | ".join("%d-%d: %+.1f" % (lo, hi, p - q) for (lo, hi), p, q in zip(M.BAENDER, xa, xb)))
    for f in (1, 2, 3):
        for von, bis in ((8, 16), (16, 24), (24, 32), (40, 56)):
            print("Fassung %d  %d-%d s: %.1f LUFS; " % (f, von, bis, M.lufs(D[f], von, bis)[0]) + " | ".join("%d-%d: %.1f" % (lo, hi, v) for (lo, hi), v in zip(M.BAENDER, M.baender(D[f], von, bis))))
    if "--png" in sys.argv:
        for p in sorted(H.glob("*.ogg")):
            subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", str(p), "-lavfi", "showspectrumpic=s=900x400:legend=0:scale=log", str(p.with_suffix(".png"))], check=True)


if __name__ == "__main__":
    main()
