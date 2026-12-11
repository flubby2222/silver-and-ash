"""Runde 39: Nachweis. Ereignislisten (Kick, Hi-Hat, Arp) gegen r38-a / r37-3, Lautheit/Spitze/Laenge, Baender (jede Fassung gegen boss-r39-0),
Baender der schweren Stems, Pegelschwankung der Stems (50-ms-RMS), Spektrogramme.
Aufruf: python pruefen_r39.py <tmp-ordner> [--png]
"""
import json
import math
import pickle
import subprocess
import sys
from pathlib import Path

H = Path(__file__).resolve().parent
sys.path.insert(0, str(H.parent / "runde32"))
import messen_r32 as M  # noqa: E402

tmp = Path(sys.argv[1])
p = lambda x: str(x).replace("\\", "/")
alt37 = json.load(open(H.parent / "runde37" / "ereignisse37-3.json"))
alt38 = json.load(open(H.parent / "runde38" / "ereignisse38-a.json"))
for f in (0, 1, 2, 3):
    neu = json.load(open(H / ("ereignisse39-%d.json" % f)))
    print("Ereignisse %d: " % f + ", ".join("%s %d (r38-a: %s, r37-3: %s)" % (s, len(neu[s]), "gleich" if neu[s] == alt38[s] else "UNGLEICH", "gleich" if neu[s] == alt37[s] else "UNGLEICH") for s in ("kick", "hat", "arp")))
dur = lambda f: float(subprocess.run(["ffprobe", "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", p(f)], capture_output=True, text=True).stdout)
D = {i: H / ("boss-r39-%d.ogg" % i) for i in (0, 1, 2, 3)}
for k, f in D.items():
    i, pk = M.lufs(p(f))
    print("boss-r39-%d: %.1f s, %.1f LUFS, Spitze %.1f dBFS" % (k, dur(f), i, pk))
for n in ("reese", "falt", "pumpe"):
    f = H / ("klang-%s.ogg" % n)
    i, pk = M.lufs(p(f))
    print("klang-%s: %.1f s, %.1f LUFS, Spitze %.1f dBFS" % (n, dur(f), i, pk))
FENSTER = ((8, 16), (16, 24), (24, 32), (40, 56))
print("Baender " + " | ".join("%d-%d" % b for b in M.BAENDER))
for f in (1, 2, 3):
    for von, bis in FENSTER:
        bx, by = M.baender(p(D[f]), von, bis), M.baender(p(D[0]), von, bis)
        print("%d-%d s  r39-%d minus r39-0: " % (von, bis, f) + " | ".join("%+.1f" % (a - b) for a, b in zip(bx, by)))
print("Absolut r39-0 (8-16 s): " + " | ".join("%.1f" % v for v in M.baender(p(D[0]), 8, 16)))
# Schwankung der Stems
st = pickle.loads((tmp / "heavy39.pkl").read_bytes())
SR = 44100
for f, n in ((1, "reese"), (2, "falt"), (3, "pumpe")):
    x = st[f][0][10 * 2 * SR:14 * 2 * SR]
    w = int(0.05 * SR)
    r = [10 * math.log10(sum(v * v for v in x[i:i + w]) / w + 1e-12) for i in range(0, len(x) - w, w)]
    mx = max(r)
    minima = sum(1 for i in range(1, len(r) - 1) if r[i] < r[i - 1] and r[i] < r[i + 1] and r[i] < mx - 3)
    print("Stem %s (Takte 10-13): 50-ms-RMS Spanne %.1f dB, Standardabweichung %.1f dB, Einbrueche (>3 dB unter Maximum) je Sekunde %.1f" % (n, mx - min(r), (sum((v - sum(r) / len(r)) ** 2 for v in r) / len(r)) ** 0.5, minima / 8.0))
if "--png" in sys.argv:
    for f in list(H.glob("*.ogg")):
        subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", p(f), "-lavfi", "showspectrumpic=s=900x400:legend=0:scale=log", p(f.with_suffix(".png"))], check=True)
