"""Kennzahlen eines Musikstuecks (Audiodesigner): macht Fassungen untereinander vergleichbar, ohne dass jemand hoeren muss.

Aufruf:  python messen_kennzahlen.py --ffmpeg <ffmpeg.exe> --bpm <plan-bpm> [--aus kennzahlen.json] datei1.ogg [datei2.ogg ...]
         (--bpm gilt fuer alle Dateien; je Datei abweichend: datei.ogg:157.5)
Kennzahlen je Datei:
  bpm_plan            aus dem Aufruf (Viertel je Minute)
  onsets_je_takt      Zahl der Onsets (Spitzen des spektralen Flusses, Mindestabstand 35 ms) je Takt (4 Viertel nach bpm_plan)
  anteil_unter_150    Anteil der Leistung unter 150 Hz an der Gesamtleistung (Prozent)
  anteil_ueber_4k     Anteil der Leistung ueber 4 kHz (Prozent)
  lufs, lra           integrierte Lautheit und Lautheitsbereich (ffmpeg ebur128, Stereo)
  fluss_je_s          spektraler Fluss je Sekunde: Summe der positiven Zunahmen der log-gestauchten Betraege (log1p(60*|X|)) je Frame, geteilt durch die Betragssumme des Frames, aufsummiert und durch die Dauer geteilt
Messung auf Mono 22,05 kHz (Frame 1024, Schritt 512, Hann); nur Standardbibliothek plus ffmpeg.
"""
import argparse
import cmath
import json
import math
import re
import statistics
import subprocess
import sys

SR = 22050
N = 1024
HOP = 512


def fft(x):
    """Iterative Radix-2-FFT (Laenge Zweierpotenz)."""
    n = len(x)
    j = 0
    x = list(x)
    for i in range(1, n):
        bit = n >> 1
        while j & bit:
            j ^= bit
            bit >>= 1
        j ^= bit
        if i < j:
            x[i], x[j] = x[j], x[i]
    ln = 2
    while ln <= n:
        w = cmath.exp(-2j * math.pi / ln)
        for s in range(0, n, ln):
            wk = 1.0 + 0j
            h = ln // 2
            for k in range(h):
                a = x[s + k]
                b = x[s + k + h] * wk
                x[s + k] = a + b
                x[s + k + h] = a - b
                wk *= w
        ln <<= 1
    return x


def mono_lesen(ffmpeg, pfad):
    p = subprocess.run([ffmpeg, "-v", "error", "-i", pfad, "-ac", "1", "-ar", str(SR), "-f", "s16le", "-"], capture_output=True, check=True)
    d = p.stdout
    return [int.from_bytes(d[i:i + 2], "little", signed=True) / 32768.0 for i in range(0, len(d) - 1, 2)]


def lufs(ffmpeg, pfad):
    p = subprocess.run([ffmpeg, "-hide_banner", "-nostats", "-i", pfad, "-af", "ebur128", "-f", "null", "-"], capture_output=True, text=True)
    t = p.stderr.split("Summary:")[-1]
    return float(re.search(r"I:\s+(-?[\d.]+) LUFS", t).group(1)), float(re.search(r"LRA:\s+(-?[\d.]+) LU", t).group(1))


def spektren(x):
    win = [0.5 - 0.5 * math.cos(2 * math.pi * i / N) for i in range(N)]
    half = N // 2
    frames = []
    for s in range(0, len(x) - N, HOP):
        X = fft([x[s + i] * win[i] for i in range(N)])
        frames.append([abs(X[k]) for k in range(half)])
    return frames


def komprimiert(frames):
    """Log-Stauchung der Betraege (leise Einsaetze neben lauten werden sichtbar)."""
    return [[math.log1p(60.0 * v) for v in fr] for fr in frames]


def onsets_und_fluss(frames, dauer):
    fl = [0.0]
    rel = 0.0
    for t in range(1, len(frames)):
        a, b = frames[t - 1], frames[t]
        pos = sum(max(0.0, b[k] - a[k]) for k in range(len(b)))
        tot = sum(b) + 1e-12
        fl.append(pos / tot)
        rel += pos / tot
    mw = statistics.mean(fl)
    sd = statistics.pstdev(fl)
    schwelle = mw + 0.4 * sd
    abstand = max(1, int(0.035 * SR / HOP))
    spitzen = []
    for t in range(1, len(fl) - 1):
        if fl[t] > schwelle and fl[t] >= fl[t - 1] and fl[t] > fl[t + 1] and (not spitzen or t - spitzen[-1] >= abstand):
            spitzen.append(t)
    return spitzen, fl, rel / dauer



def messen(ffmpeg, pfad, bpm_plan):
    x = mono_lesen(ffmpeg, pfad)
    dauer = len(x) / SR
    frames = spektren(x)
    half = N // 2
    bin_hz = SR / N
    leistung = [sum(fr[k] ** 2 for fr in frames) for k in range(half)]
    ges = sum(leistung)
    unten = sum(leistung[k] for k in range(half) if k * bin_hz < 150.0)
    oben = sum(leistung[k] for k in range(half) if k * bin_hz >= 4000.0)
    spitzen, fl, fluss = onsets_und_fluss(komprimiert(frames), dauer)
    takte = dauer * bpm_plan / 240.0
    lu, lra = lufs(ffmpeg, pfad)
    return {
        "datei": pfad, "dauer_s": round(dauer, 3), "bpm_plan": bpm_plan, 
        "onsets": len(spitzen), "onsets_je_s": round(len(spitzen) / dauer, 2), "onsets_je_takt": round(len(spitzen) / takte, 2),
        "anteil_unter_150": round(100 * unten / ges, 2), "anteil_ueber_4k": round(100 * oben / ges, 3),
        "lufs": lu, "lra": lra, "fluss_je_s": round(fluss, 2),
    }


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--ffmpeg", default="ffmpeg")
    ap.add_argument("--bpm", type=float, required=True)
    ap.add_argument("--aus")
    ap.add_argument("dateien", nargs="+")
    a = ap.parse_args()
    res = []
    for d in a.dateien:
        pfad, bpm = (d.rsplit(":", 1) if re.search(r":[\d.]+$", d) and not re.search(r"^[A-Za-z]:[\\/][^:]*$", d) else (d, a.bpm))
        r = messen(a.ffmpeg, pfad, float(bpm))
        print(json.dumps(r, ensure_ascii=False), flush=True)
        res.append(r)
    if a.aus:
        with open(a.aus, "w", encoding="utf-8") as f:
            json.dump(res, f, ensure_ascii=False, indent=1)
    return 0


if __name__ == "__main__":
    sys.exit(main())
