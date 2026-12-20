# -*- coding: utf-8 -*-
"""Messwerte der Kisten-Klaenge (#1310). Aufruf: python messen.py <Ordner mit WAV> [Ausgabe.md]
Schreibt Tabelle (Laenge, Spitze, mittlere Lautstaerke, LUFS, Ende, Baender), Spektrogramme und die Raster-Pruefung."""
import array
import math
import os
import re
import subprocess
import sys
import wave

TICK = 1.0 / 60.0
SCHLAG = [74, 128, 182, 236, 290]
NAMEN = ["common", "rare", "epic", "legendary", "vampiric"]


def ff(args):
    r = subprocess.run(["ffmpeg", "-hide_banner", "-nostats"] + args, capture_output=True, text=True)
    return r.stderr


def vol(pfad, af=""):
    t = ff(["-i", pfad, "-af", (af + "," if af else "") + "volumedetect", "-f", "null", "-"])
    m = re.search(r"mean_volume: (-?[\d.inf]+) dB", t)
    p = re.search(r"max_volume: (-?[\d.inf]+) dB", t)
    return (float(m.group(1)) if m else -99.0, float(p.group(1)) if p else -99.0)


def lufs(pfad):
    t = ff(["-i", pfad, "-af", "ebur128=peak=true", "-f", "null", "-"])
    t = t.split("Summary:")[-1]
    m = re.search(r"I:\s+(-?[\d.]+) LUFS", t)
    return float(m.group(1)) if m else -70.0


def lade(pfad):
    with wave.open(pfad) as w:
        a = array.array("h")
        a.frombytes(w.readframes(w.getnframes()))
        return [v / 32768.0 for v in a], w.getframerate()


def dbf(x):
    return 20 * math.log10(x) if x > 1e-9 else -99.0


def rms_db(x, a, b, sr):
    seg = x[int(a * sr):int(b * sr)]
    return dbf(math.sqrt(sum(v * v for v in seg) / max(1, len(seg))))


def maxdb(x, a, b, sr):
    seg = x[int(a * sr):int(b * sr)]
    return dbf(max((abs(v) for v in seg), default=0.0))


def energie_laenge(x, sr, anteil=0.99):
    """Zeit, bis `anteil` der Gesamtenergie erreicht ist."""
    e = [v * v for v in x]
    ges = sum(e)
    s = 0.0
    for i, v in enumerate(e):
        s += v
        if s >= anteil * ges:
            return i / sr
    return len(x) / sr


def baender(pfad):
    ges = vol(pfad)[0]
    lo = vol(pfad, "lowpass=f=300,lowpass=f=300")[0]
    hi = vol(pfad, "highpass=f=3000,highpass=f=3000")[0]
    mid = vol(pfad, "highpass=f=300,highpass=f=300,lowpass=f=3000,lowpass=f=3000")[0]
    return lo - ges, mid - ges, hi - ges


def spektrogramm(pfad, png):
    ff(["-y", "-i", pfad, "-lavfi", "showspectrumpic=s=900x300:legend=0:scale=log:fscale=log", png])


def main():
    ordner = sys.argv[1]
    ziel = sys.argv[2] if len(sys.argv) > 2 else os.path.join(ordner, "messwerte.md")
    bild = os.path.join(ordner, "spektrogramme")
    os.makedirs(bild, exist_ok=True)
    dateien = sorted(f for f in os.listdir(ordner) if f.endswith(".wav"))
    z = ["# Messwerte (gemessen, nicht gehoert)", "",
         "Spitze = max_volume, Mittel = mean_volume (volumedetect), LUFS = integriert, Ende = Spitze der letzten 50 ms,",
         "Baender = Energie unter 300 Hz / 300-3000 Hz / ueber 3000 Hz in dB relativ zum Gesamtmittel.", "",
         "| Datei | Laenge s | Spitze dBFS | Mittel dB | LUFS | Ende dBFS | <300 | 300-3k | >3k | 99 % Energie bis s |",
         "|---|---|---|---|---|---|---|---|---|---|"]
    for f in dateien:
        p = os.path.join(ordner, f)
        x, sr = lade(p)
        mean, peak = vol(p)
        lo, mid, hi = baender(p)
        z.append("| %s | %.3f | %.1f | %.1f | %.1f | %.1f | %.1f | %.1f | %.1f | %.2f |" % (
            f, len(x) / sr, peak, mean, lufs(p), maxdb(x, len(x) / sr - 0.05, len(x) / sr, sr), lo, mid, hi, energie_laenge(x, sr)))
        spektrogramm(p, os.path.join(bild, f.replace(".wav", ".png")))
    # Raster-Pruefung: Rest des Vorgaengers beim Einsatz des naechsten Schlags (0,9 s Abstand)
    z += ["", "## Raster-Pruefung der Schlaege (54 Ticks = 0,9 s)", "",
          "Rest = Spitze des Vorgaengers im Fenster 0,85-0,90 s nach seinem Einsatz, relativ zu seiner Spitze. Rueckgang auf -30 dB oder tiefer gilt als nicht verschmierend (Messgrenze der Leitung, kein Hoerurteil).", "",
          "| Schlag | Spitze dBFS | RMS erste 300 ms | Rest bei 0,9 s rel. Spitze dB | 99 % Energie bis s |", "|---|---|---|---|---|"]
    for i, n in enumerate(NAMEN):
        x, sr = lade(os.path.join(ordner, "schlag-%d-%s.wav" % (i + 1, n)))
        pk = maxdb(x, 0, len(x) / sr, sr)
        rest = maxdb(x, 0.85, 0.90, sr) - pk if len(x) / sr > 0.9 else -99.0
        z.append("| %d %s | %.1f | %.1f | %.1f | %.2f |" % (i + 1, n, pk, rms_db(x, 0, 0.3, sr), rest, energie_laenge(x, sr)))
    # Ablaeufe: Lautheit je Schlag im Zusammenhang
    z += ["", "## Steigerung im Zusammenhang (Ablauf Fund Vampiric)", "",
          "Spitze in 0,3 s ab dem Schlag-Tick und RMS 0-0,6 s ab Schlag, gemessen in `ablauf-5-fund-vampiric.wav`.", "",
          "| Schlag | Tick | Spitze dBFS | RMS 0-0,6 s dBFS |", "|---|---|---|---|"]
    pa = os.path.join(ordner, "ablauf-5-fund-vampiric.wav")
    if os.path.exists(pa):
        x, sr = lade(pa)
        for i, t in enumerate(SCHLAG):
            a = t * TICK
            z.append("| %d %s | %d | %.1f | %.1f |" % (i + 1, NAMEN[i], t, maxdb(x, a, a + 0.3, sr), rms_db(x, a, a + 0.6, sr)))
    with open(ziel, "w", encoding="utf-8", newline="\n") as fh:
        fh.write("\n".join(z) + "\n")
    print("\n".join(z))


if __name__ == "__main__":
    main()
