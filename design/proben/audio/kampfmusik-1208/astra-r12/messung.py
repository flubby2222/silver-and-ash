"""Klangfarbe von Musikstuecken im Vergleich (Issue #1208): Schwerpunkt, Hoehen-Anteil, Einsaetze, Lautheit.

Aufruf (vom Repository aus):  python design/proben/audio/kampfmusik-1208/klangfarbe.py [datei.ogg ...]
Misst immer auch die Musik im Spiel. Nur Standardbibliothek und ffmpeg.
  Schwerpunkt  Mittel des spektralen Schwerpunkts (ffmpeg aspectralstats, Fenster 4096, mono)
  >2 kHz       mittlerer Pegel nach Hochpass 2 kHz minus mittlerer Pegel des Ganzen
  LUFS, Spitze ffmpeg ebur128 (Abtastspitze)
Exit 1, wenn eine angegebene Datei das Ziel verfehlt.
"""
import re
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[5]
SPIEL = ["musik-katakomben", "musik-boss", "musik-haendler", "musik-boss-r43"]
ZIEL_HZ = (300.0, 800.0)
ZIEL_HOCH = (-38.0, -30.0)


def ff(path, af):
    r = subprocess.run(["ffmpeg", "-hide_banner", "-nostats", "-i", str(path), "-af", af, "-f", "null", "-"],
                       capture_output=True, text=True, encoding="utf-8", errors="replace")
    if r.returncode:
        sys.exit(f"ffmpeg scheitert an {path}:\n{r.stderr[-400:]}")
    return r.stdout + r.stderr


def mittel(path, vor=""):
    return float(re.search(r"mean_volume: (-?[\d.]+)", ff(path, vor + "volumedetect"))[1])


def messen(path):
    txt = ff(path, "aformat=channel_layouts=mono,aspectralstats=win_size=4096:measure=centroid,"
                   "ametadata=print:key=lavfi.aspectralstats.1.centroid:file=-")
    c = [float(v) for v in re.findall(r"centroid=([\d.]+)", txt)]
    e = ff(path, "ebur128=peak=sample")
    ende = e[e.rindex("Summary:"):]
    return (sum(c) / len(c), mittel(path, "highpass=f=2000:p=2,") - mittel(path),
            float(re.search(r"I:\s+(-?[\d.]+)", ende)[1]), float(re.search(r"Peak:\s+(-?[\d.]+)", ende)[1]))


def main():
    print(f"{'Stueck':34}{'Schwerpunkt':>12}{'>2 kHz':>9}{'LUFS':>8}{'Spitze':>8}")
    for name in SPIEL:
        hz, hoch, lufs, sp = messen(ROOT / "assets/audio" / f"{name}.ogg")
        print(f"{name + ' (Spiel)':34}{hz:9.0f} Hz{hoch:6.0f} dB{lufs:8.1f}{sp:8.1f}")
    daneben = False
    for a in sys.argv[1:]:
        hz, hoch, lufs, sp = messen(Path(a))
        ok = ZIEL_HZ[0] <= hz <= ZIEL_HZ[1] and ZIEL_HOCH[0] <= hoch <= ZIEL_HOCH[1]
        daneben |= not ok
        print(f"{'/'.join(Path(a).parts[-2:]):34}{hz:9.0f} Hz{hoch:6.0f} dB{lufs:8.1f}{sp:8.1f}  {'im Ziel' if ok else 'NEBEN DEM ZIEL'}")
    print(f"Ziel: {ZIEL_HZ[0]:.0f}-{ZIEL_HZ[1]:.0f} Hz, {ZIEL_HOCH[0]:.0f} bis {ZIEL_HOCH[1]:.0f} dB")
    return 1 if daneben else 0


if __name__ == "__main__":
    sys.exit(main())

