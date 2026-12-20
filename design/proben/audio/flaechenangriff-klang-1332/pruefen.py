#!/usr/bin/env python3
"""Pruefung der Hoerprobe #1332 (Regel 2: ein Einsatz je Ankuendigung; Folge: Einsatzzeiten; Spitze, Clipping).

Aufruf: python pruefen.py [Ordner]. Pegel kommen aus tools/audio/messen_ordner.py; hier nur, was dort fehlt:
Einsaetze (Pegel steigt innerhalb von 50 ms um mehr als 8 dB, 10-ms-RMS-Fenster, nur ueber -60 dBFS) und
Clipping (Samples bei Vollaussteuerung).
"""
import sys
from pathlib import Path
HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parents[3] / "tools" / "audio"))
import messen_ordner as m  # noqa: E402


def einsaetze(x, sr=44100, schwelle=8.0, boden=-60.0):
    w = sr // 100
    pegel = [m.dbfs(m.rms(x[i:i + w])) for i in range(0, len(x) - w, w)]
    zeiten, letzte = [], -99
    if pegel and pegel[0] > boden:
        zeiten.append(0.0)
        letzte = 0
    for i in range(len(pegel)):
        j = i + 5
        if j < len(pegel) and pegel[j] > boden and pegel[j] - pegel[i] > schwelle and i > letzte + 5:
            zeiten.append(round(j * 0.01, 2))
            letzte = i
    return zeiten


def main():
    ordner = Path(sys.argv[1]) if len(sys.argv) > 1 else HERE
    for f in sorted(ordner.glob("*.wav")):
        x, sr = m.lesen(f)
        clip = sum(1 for v in x if abs(v) >= 0.9999)
        spitze = m.dbfs(max(abs(v) for v in x))
        ende = m.dbfs(max(abs(v) for v in x[-sr // 20:]))
        print("%-26s Einsaetze %-28s Spitze %6.1f  Clipping %d  letzte50ms %6.1f %s" % (
            f.name, einsaetze(x, sr), spitze, clip, ende, "OK" if spitze <= -6 and clip == 0 and ende <= -50 else "FEHLER"))


if __name__ == "__main__":
    main()
