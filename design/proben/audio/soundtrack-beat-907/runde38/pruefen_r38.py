"""Runde 38: Nachweis. Ereignislisten (Kick, Hi-Hat, Arp) gegen r37-3, Lautheit/Spitze/Laenge, Baender (a gegen r37-3 ohne Gong, b gegen a), Spektrogramme.
Aufruf: python pruefen_r38.py <tmp-ordner>   (dort liegt ref-r37-3-ohne-gong.ogg)
"""
import json
import subprocess
import sys
from pathlib import Path

H = Path(__file__).resolve().parent
sys.path.insert(0, str(H.parent / "runde32"))
import messen_r32 as M  # noqa: E402

tmp = Path(sys.argv[1])
p = lambda x: str(x).replace("\\", "/")
alt = json.load(open(H.parent / "runde37" / "ereignisse37-3.json"))
for v in ("a", "b"):
    neu = json.load(open(H / ("ereignisse38-%s.json" % v)))
    print("Ereignisse %s: " % v + ", ".join("%s %d (r37-3: %d) %s" % (s, len(neu[s]), len(alt[s]), "gleich" if neu[s] == alt[s] else "UNGLEICH") for s in ("kick", "hat", "arp")))
ref = tmp / "ref-r37-3-ohne-gong.ogg"
neu = json.load(open(tmp / "ereignisse38-ref.json"))
print("Ereignisse ref: " + ", ".join("%s %s" % (s, "gleich" if neu[s] == alt[s] else "UNGLEICH") for s in ("kick", "hat", "arp")))
dur = lambda f: float(subprocess.run(["ffprobe", "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", p(f)], capture_output=True, text=True).stdout)
D = {"ref": ref, "a": H / "boss-r38-a.ogg", "b": H / "boss-r38-b.ogg"}
for k, f in D.items():
    i, pk = M.lufs(p(f))
    print("%s: %.1f s, %.1f LUFS, Spitze %.1f dBFS" % (k, dur(f), i, pk))
for k in ("a", "b"):
    f = H / ("klang-arp-%s.ogg" % k)
    i, pk = M.lufs(p(f))
    print("klang-arp-%s: %.1f s, %.1f LUFS, Spitze %.1f dBFS" % (k, dur(f), i, pk))
for (x, y, nx, ny) in (("a", "ref", "a", "r37-3 ohne Gong"), ("b", "a", "b", "a")):
    for von, bis in ((8, 16), (16, 24), (24, 32), (40, 56)):
        bx, by = M.baender(p(D[x]), von, bis), M.baender(p(D[y]), von, bis)
        print("%d-%d s  %s minus %s: " % (von, bis, nx, ny) + " | ".join("%d-%d: %+.1f" % (lo, hi, a - b) for (lo, hi), a, b in zip(M.BAENDER, bx, by)))
if "--png" in sys.argv:
    for f in list(H.glob("*.ogg")):
        subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", p(f), "-lavfi", "showspectrumpic=s=900x400:legend=0:scale=log", p(f.with_suffix(".png"))], check=True)
