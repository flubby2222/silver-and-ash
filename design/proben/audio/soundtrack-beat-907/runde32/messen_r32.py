"""Messen fuer Runde 32: Lautheit (ebur128) und Bandpegel (ffmpeg-Bandpass + volumedetect, RMS in dBFS), optional nur ein Zeitfenster.
Aufruf: python messen_r32.py [--von S --bis S] datei ...      Vergleich zweier Dateien: python messen_r32.py --diff a b [--von S --bis S]
"""
import argparse
import re
import subprocess

BAENDER = [(20, 120), (120, 250), (250, 500), (500, 1000), (1000, 2000), (2000, 4000), (4000, 8000)]


def _ff(pfad, af, von, bis):
    cmd = ["ffmpeg", "-nostdin", "-hide_banner"]
    if von is not None:
        cmd += ["-ss", str(von)]
    if bis is not None:
        cmd += ["-to", str(bis)]
    cmd += ["-i", pfad, "-af", af, "-f", "null", "-"]
    return subprocess.run(cmd, capture_output=True, text=True).stderr


def lufs(pfad, von=None, bis=None):
    t = _ff(pfad, "ebur128=peak=true", von, bis).split("Summary:")[-1]
    i = re.search(r"I:\s*(-?[\d.]+) LUFS", t)
    pk = re.search(r"Peak:\s*(-?[\d.]+) dBFS", t)
    return float(i.group(1)) if i else None, float(pk.group(1)) if pk else None


def baender(pfad, von=None, bis=None):
    out = []
    for lo, hi in BAENDER:
        t = _ff(pfad, "aformat=channel_layouts=mono,highpass=f=%d,lowpass=f=%d,volumedetect" % (lo, hi), von, bis)
        m = re.search(r"mean_volume:\s*(-?[\d.]+) dB", t)
        out.append(float(m.group(1)) if m else float("nan"))
    return out


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("dateien", nargs="+")
    ap.add_argument("--von", type=float)
    ap.add_argument("--bis", type=float)
    ap.add_argument("--diff", action="store_true")
    a = ap.parse_args()
    res = {}
    for p in a.dateien:
        i, pk = lufs(p, a.von, a.bis)
        b = baender(p, a.von, a.bis)
        res[p] = b
        print("%s: %.1f LUFS, Spitze %.1f dBFS" % (p, i, pk))
        print("  Baender " + " | ".join("%d-%d: %.1f" % (lo, hi, v) for (lo, hi), v in zip(BAENDER, b)))
    if a.diff and len(a.dateien) == 2:
        x, y = (res[p] for p in a.dateien)
        print("  a minus b: " + " | ".join("%d-%d: %+.1f" % (lo, hi, p - q) for (lo, hi), p, q in zip(BAENDER, x, y)))
