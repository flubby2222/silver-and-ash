"""Messung Runde 14 (Issue #907): Lautheit, Spitze, Pegel je Stem, Energie je Frequenzband, Stereo-Korrelation, Mono-Summe.

Aufruf:  python messen_r14.py <datei.ogg> [<datei.ogg> ...]   (Doppellauf-Dateien; gemessen wird die ganze Datei)
         python messen_r14.py --stems <ordner> <praefix>    (Pegel je Stem: <praefix>-{bett,bass,motiv,schlag}.ogg)
Nur Messung, nichts wird geschrieben.
"""
import array
import math
import re
import subprocess
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

BAENDER = (("unter 60 Hz", 20, 60), ("60-150 Hz", 60, 150), ("150-500 Hz", 150, 500), ("500-2000 Hz", 500, 2000),
           ("2-6 kHz", 2000, 6000), ("ueber 6 kHz", 6000, 20000))


def _ff(eingabe, af, extra=()):
    return subprocess.run(["ffmpeg", "-hide_banner", "-nostats", "-i", str(eingabe)] + list(extra) + ["-af", af, "-f", "null", "-"],
                          capture_output=True, text=True).stderr


def lufs(datei, af="anull"):
    s = _ff(datei, af + ",loudnorm=print_format=json")
    return float(re.search(r'"input_i"\s*:\s*"(-?[\d.]+)"', s).group(1))


def rms_peak(datei, af="anull"):
    s = _ff(datei, af + ",astats=metadata=0:measure_perchannel=none")
    ov = s[s.rfind("Overall"):]
    rms = float(re.search(r"RMS level dB:\s*(-?[\d.inf]+)", ov).group(1))
    pk = float(re.search(r"Peak level dB:\s*(-?[\d.inf]+)", ov).group(1))
    return rms, pk


def kanaele(datei, af="anull"):
    r = subprocess.run(["ffmpeg", "-hide_banner", "-loglevel", "error", "-i", str(datei), "-af", af, "-f", "f32le", "-ac", "2", "-ar", "44100", "-"],
                       capture_output=True)
    a = array.array("f")
    a.frombytes(r.stdout)
    return a[0::2], a[1::2]


def korrelation(l, r):
    sl = sum(map(lambda x: x * x, l))
    sr = sum(map(lambda x: x * x, r))
    slr = sum(map(lambda x, y: x * y, l, r))
    return slr / math.sqrt(sl * sr + 1e-30)


def messen(datei):
    d = {}
    d["lufs"] = lufs(datei)
    d["rms"], d["peak"] = rms_peak(datei)
    d["baender"] = {n: rms_peak(datei, "highpass=f=%d:poles=2,lowpass=f=%d:poles=2" % (a, b) if a > 20 else "lowpass=f=%d:poles=2" % b)[0]
                    for n, a, b in BAENDER}
    l, r = kanaele(datei)
    d["korr"] = korrelation(l, r)
    lt, rt = kanaele(datei, "lowpass=f=150:poles=2")
    d["korr_tief"] = korrelation(lt, rt)
    d["lufs_mono"] = lufs(datei, "pan=stereo|c0=0.5*c0+0.5*c1|c1=0.5*c0+0.5*c1")
    d["mono_diff"] = d["lufs_mono"] - d["lufs"]
    # Seiten-/Mittenanteil: Seite = (L-R)/2, Mitte = (L+R)/2 (Effektivwert, dB)
    m = sum((x + y) ** 2 for x, y in zip(l, r)) / 4.0
    s = sum((x - y) ** 2 for x, y in zip(l, r)) / 4.0
    d["seite_mitte"] = 10 * math.log10((s + 1e-20) / (m + 1e-20))
    return d


def zeile(name, d):
    b = " | ".join("%s %.1f" % (n, v) for n, v in d["baender"].items())
    return ("%s: %.2f LUFS, Mono-Summe %.2f LUFS (%+.2f dB), Spitze %.2f dBFS, RMS %.2f dBFS, Korrelation %.3f (unter 150 Hz %.3f), Seite/Mitte %.1f dB\n  Baender (RMS dBFS): %s"
            % (name, d["lufs"], d["lufs_mono"], d["mono_diff"], d["peak"], d["rms"], d["korr"], d["korr_tief"], d["seite_mitte"], b))


def main():
    a = sys.argv[1:]
    if a and a[0] == "--stems":
        for k in ("bett", "bass", "motiv", "schlag", "raum"):
            p = Path(a[1]) / ("%s-%s.ogg" % (a[2], k))
            if p.exists():
                rms, pk = rms_peak(p)
                b = {n: rms_peak(p, "highpass=f=%d:poles=2,lowpass=f=%d:poles=2" % (lo, hi) if lo > 20 else "lowpass=f=%d:poles=2" % hi)[0]
                     for n, lo, hi in BAENDER}
                l, r = kanaele(p)
                print("%s: RMS %.1f dBFS, Spitze %.1f dBFS, Korrelation %.2f, Baender %s" % (k, rms, pk, korrelation(l, r),
                                                                                       " | ".join("%s %.1f" % kv for kv in b.items())))
        return
    for p in a:
        print(zeile(Path(p).name, messen(p)), flush=True)


if __name__ == "__main__":
    main()
