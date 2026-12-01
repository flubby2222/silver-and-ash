"""Misst die Hoerproben aus #907 (nur Standardbibliothek und ffmpeg) und schreibt messwerte.md plus Spektrogramme.

Aufruf: python messen.py <ordner mit den Dateien> [--spektrogramme]
Je Datei: Laenge, Spitze, Mittel (RMS ueber die ganze Datei), Lautheit (LUFS), Anteil der Baender (< 300 Hz, 300-3 000 Hz,
> 3 000 Hz, in dB gegen das Gesamtmittel), Ende (Spitze der letzten 50 ms), bei Schleifen die Naht (Sprung vom letzten zum ersten
Sample gegen das 99,9-%-Nachbarsample, je Kanal; Pegel der 200 ms um die Naht gegen das Mittel) und die staerkste Wiederholung
der tiefen Huellkurve zwischen 0,3 und 1,0 s (als BPM-Gegenprobe zum gebauten Tempo).
"""
import math
import re
import struct
import subprocess
import sys
import tempfile
import wave
from pathlib import Path


def ff(path, af):
    r = subprocess.run(["ffmpeg", "-hide_banner", "-nostats", "-i", str(path), "-af", af, "-f", "null", "-"],
                       capture_output=True, text=True, check=True)
    return r.stderr


def vol(path, pre=""):
    e = ff(path, pre + "volumedetect")
    return float(re.search(r"max_volume:\s*(-?[\d.]+)", e).group(1)), float(re.search(r"mean_volume:\s*(-?[\d.]+)", e).group(1))


def read(path):
    with wave.open(str(path), "rb") as w:
        ch, n, sr = w.getnchannels(), w.getnframes(), w.getframerate()
        d = struct.unpack("<%dh" % (n * ch), w.readframes(n))
    return [[v / 32768 for v in d[c::ch]] for c in range(ch)], sr


def db(x):
    return 20 * math.log10(max(x, 1e-9))


def rms(x):
    return 10 * math.log10(max(1e-20, sum(v * v for v in x) / max(1, len(x))))


def tempo(path, td):
    low = Path(td) / "t.wav"
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", str(path), "-ac", "1", "-af", "lowpass=f=150,lowpass=f=150,aresample=2000",
                    "-c:a", "pcm_s16le", str(low)], check=True)
    (x,), sr = read(low)
    hop = 20       # 10 ms
    env = [sum(abs(v) for v in x[i:i + hop]) / hop for i in range(0, len(x) - hop, hop)]
    m = sum(env) / len(env)
    env = [v - m for v in env]
    best, lag_best = -1e9, 0
    n = len(env)
    for lag in range(30, 101):         # 0,3 .. 1,0 s
        c = sum(env[i] * env[(i + lag) % n] for i in range(n)) / sum(v * v for v in env)   # kreisfoermig (Schleife)
        if c > best:
            best, lag_best = c, lag
    return lag_best / 100.0, best


def messen(path, schleife, td):
    dec = Path(td) / "d.wav"
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", str(path), "-c:a", "pcm_s16le", str(dec)], check=True)
    chs, sr = read(dec)
    n = len(chs[0])
    mx, mean = vol(dec)
    lufs = float(re.findall(r"I:\s*(-?[\d.]+) LUFS", ff(dec, "ebur128"))[-1])
    mono = "pan=mono|c0=" + "+".join(f"{1 / len(chs):.3f}*c{i}" for i in range(len(chs)))
    lo = vol(dec, mono + ",lowpass=f=300,lowpass=f=300,")[1]
    mid = vol(dec, mono + ",highpass=f=300,highpass=f=300,lowpass=f=3000,lowpass=f=3000,")[1]
    hi = vol(dec, mono + ",highpass=f=3000,highpass=f=3000,")[1]
    end = db(max(abs(v) for c in chs for v in c[-int(0.05 * sr):]))
    row = dict(len=n / sr, peak=mx, mean=mean, lufs=lufs, lo=lo - mean, mid=mid - mean, hi=hi - mean, end=end, seam="–", seamlvl="–", tempo="–")
    if schleife:
        seam, ok = [], True
        for c in chs:
            d = sorted(abs(c[i] - c[i - 1]) for i in range(1, n))
            p999, jump = d[int(0.999 * (len(d) - 1))], abs(c[0] - c[-1])
            ok &= jump <= p999
            seam.append(f"{jump:.5f} ≤ {p999:.5f}")
        k = int(0.1 * sr)
        win = [v for c in chs for v in (c[-k:] + c[:k])]
        row["seam"] = "; ".join(seam) + (" ok" if ok else " NICHT ok")
        row["seamlvl"] = f"{rms(win) - (10 * math.log10(sum(v * v for c in chs for v in c) / (len(chs) * n))):+.1f} dB"
        lag, c = tempo(path, td)
        row["tempo"] = f"{lag:.2f} s = {60 / lag:.0f} BPM (r {c:.2f})"
    return row


def main():
    ordner = Path(sys.argv[1])
    spec = "--spektrogramme" in sys.argv
    files = sorted(list(ordner.glob("*.ogg")) + list(ordner.glob("jingle-*.wav")))
    lines = ["| Datei | Länge | Spitze | Mittel | Lautheit | < 300 Hz | 300–3 000 Hz | > 3 000 Hz | Ende (letzte 50 ms) | Naht (Sprung ≤ 99,9 %) | Pegel an der Naht | stärkste Wiederholung 0,3–1,0 s |",
             "|---|---|---|---|---|---|---|---|---|---|---|---|"]
    if spec:
        (ordner / "spektrogramme").mkdir(exist_ok=True)
    for p in files:
        schleife = p.suffix == ".ogg" and p.name.startswith(("kampf", "ruhig", "uebergang"))
        with tempfile.TemporaryDirectory() as td:
            r = messen(p, schleife, td)
        lines.append(f"| `{p.name}` | {r['len']:.2f} s | {r['peak']:.1f} dBFS | {r['mean']:.1f} dBFS | {r['lufs']:.1f} LUFS | {r['lo']:+.0f} dB | {r['mid']:+.0f} dB | "
                     f"{r['hi']:+.0f} dB | {r['end']:.0f} dBFS | {r['seam']} | {r['seamlvl']} | {r['tempo']} |")
        if spec:
            subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", str(p), "-lavfi", "showspectrumpic=s=1000x360:legend=0:color=intensity,format=rgb24",
                            str(ordner / "spektrogramme" / (p.stem + ".png"))], check=True)
        print(p.name, flush=True)
    sys.stdout.reconfigure(encoding="utf-8")
    (ordner / "tabelle.md").write_text("\n".join(lines) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
