"""Misst WAV-Dateien und schreibt eine Markdown-Tabelle samt Spektrogrammen. Nur Standardbibliothek und ffmpeg.

Aufruf:
    python tools/audio/messen_ordner.py <wav-oder-ordner> [weitere ...] [--bilder <ordner>] [--tabelle <datei.md>]

Je Datei: Laenge, Spitze (dBFS), Effektivwert (dBFS), Lautheit (LUFS integriert, EBU R128), Anteil der Energie in
drei Baendern (<300 Hz, 300-3000 Hz, >3000 Hz, in % der Gesamtenergie), Zeit bis der 10-ms-Pegel dauerhaft unter
-40 dBFS liegt, Pegel der letzten 50 ms (Regel 7: hoechstens -50 dBFS). Mit --bilder ein Spektrogramm je Datei (PNG).
Die Baender kommen aus der Python-Rechnung (Biquad-Tief-/Hochpaesse), nicht aus ffmpeg, damit die Zahlen reproduzierbar sind.
"""
import argparse
import math
import re
import struct
import subprocess
import sys
import wave
from pathlib import Path


def lesen(pfad):
    with wave.open(str(pfad), "rb") as w:
        n, ch, sr = w.getnframes(), w.getnchannels(), w.getframerate()
        d = struct.unpack("<%dh" % (n * ch), w.readframes(n))
    return [sum(d[i * ch:(i + 1) * ch]) / ch / 32768.0 for i in range(n)], sr


def dbfs(lin):
    return -200.0 if lin <= 1e-10 else 20.0 * math.log10(lin)


def rms(x):
    return math.sqrt(sum(v * v for v in x) / len(x)) if x else 0.0


def biquad(x, sr, f, hoch):
    """Butterworth 2. Ordnung, zweimal hintereinander (4 Pole, 24 dB/Okt.)."""
    w0 = 2 * math.pi * f / sr
    al = math.sin(w0) / (2 * 0.7071)
    c = math.cos(w0)
    if hoch:
        b0, b1, b2 = (1 + c) / 2, -(1 + c), (1 + c) / 2
    else:
        b0, b1, b2 = (1 - c) / 2, 1 - c, (1 - c) / 2
    a0, a1, a2 = 1 + al, -2 * c, 1 - al
    b0, b1, b2, a1, a2 = b0 / a0, b1 / a0, b2 / a0, a1 / a0, a2 / a0
    for _ in range(2):
        y = [0.0] * len(x)
        x1 = x2 = y1 = y2 = 0.0
        for i, v in enumerate(x):
            o = b0 * v + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2
            x2, x1, y2, y1 = x1, v, y1, o
            y[i] = o
        x = y
    return x


def baender(x, sr):
    gesamt = sum(v * v for v in x) or 1e-12
    tief = biquad(x, sr, 300.0, False)
    hoch = biquad(x, sr, 3000.0, True)
    t = sum(v * v for v in tief) / gesamt * 100
    h = sum(v * v for v in hoch) / gesamt * 100
    return t, max(0.0, 100 - t - h), h


def lufs(pfad):
    r = subprocess.run(["ffmpeg", "-hide_banner", "-nostats", "-i", str(pfad), "-af", "ebur128=peak=true", "-f", "null", "-"],
                       capture_output=True, text=True)
    teil = r.stderr.split("Summary:")[-1]
    m = re.search(r"I:\s*(-?[\d.]+) LUFS", teil)
    return float(m.group(1)) if m else float("nan")


def bis_minus40(x, sr):
    fen = int(sr * 0.01)
    letzte = 0
    for i in range(0, len(x) - fen, fen):
        if dbfs(rms(x[i:i + fen])) > -40:
            letzte = i + fen
    return letzte / sr


def spektrogramm(pfad, bild):
    subprocess.run(["ffmpeg", "-y", "-hide_banner", "-loglevel", "error", "-i", str(pfad), "-lavfi",
                    "showspectrumpic=s=900x360:legend=1:scale=log", str(bild)], check=True)


def messe(pfad, bilder=None):
    x, sr = lesen(pfad)
    spitze = dbfs(max(abs(v) for v in x))
    t, m, h = baender(x, sr)
    ende = dbfs(rms(x[-int(sr * 0.05):]))
    if bilder:
        Path(bilder).mkdir(parents=True, exist_ok=True)
        spektrogramm(pfad, Path(bilder) / (Path(pfad).stem + ".png"))
    return {"datei": Path(pfad).name, "laenge": len(x) / sr, "spitze": spitze, "rms": dbfs(rms(x)), "lufs": lufs(pfad),
            "tief": t, "mitte": m, "hoch": h, "bis40": bis_minus40(x, sr), "ende": ende}


KOPF = ("| Datei | Länge s | Spitze dBFS | Mittel (RMS) dBFS | LUFS | <300 Hz % | 300–3000 Hz % | >3000 Hz % | unter −40 dBFS ab s | letzte 50 ms dBFS |\n"
        "|---|---|---|---|---|---|---|---|---|---|\n")


def zeile(r):
    return (f"| `{r['datei']}` | {r['laenge']:.2f} | {r['spitze']:.1f} | {r['rms']:.1f} | {r['lufs']:.1f} | "
            f"{r['tief']:.0f} | {r['mitte']:.0f} | {r['hoch']:.0f} | {r['bis40']:.2f} | {r['ende']:.0f} |\n")


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    ap = argparse.ArgumentParser()
    ap.add_argument("pfade", nargs="+")
    ap.add_argument("--bilder")
    ap.add_argument("--tabelle")
    a = ap.parse_args()
    dateien = []
    for p in a.pfade:
        p = Path(p)
        dateien += sorted(p.glob("*.wav")) if p.is_dir() else [p]
    text = KOPF + "".join(zeile(messe(d, a.bilder)) for d in dateien)
    print(text)
    if a.tabelle:
        Path(a.tabelle).write_text(text, encoding="utf-8")


if __name__ == "__main__":
    main()
