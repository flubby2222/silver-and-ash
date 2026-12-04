"""Hoehenanteil einer Datei: Energie oberhalb einer Grenzfrequenz in dB gegen die Gesamtenergie (#907 Runde 10).

Aufruf: python messen_hoehenanteil.py datei.ogg [datei2.ogg ...]   (Grenzen 2, 4, 6 und 8 kHz)
Das Hochpass-Filter ist ffmpeg `highpass` mit zwei Stufen hintereinander (je 12 dB/Okt, zusammen 24 dB/Okt, Grenzfrequenz = -6 dB-Punkt je Stufe);
gemessen wird der Effektivwert des gefilterten Signals gegen den des ungefilterten (Stereo-Leistung). Ein Wert von -20 dB heisst: 1 % der Energie.
"""
import array
import math
import subprocess
import sys

GRENZEN = (2000, 4000, 6000, 8000)


def _pcm(datei, filt=None):
    cmd = ["ffmpeg", "-v", "quiet", "-i", datei]
    if filt:
        cmd += ["-af", filt]
    cmd += ["-f", "s16le", "-ac", "2", "-ar", "44100", "-"]
    a = array.array("h")
    a.frombytes(subprocess.run(cmd, capture_output=True).stdout)
    return a


def _energie(a):
    return sum(v * v for v in a) / max(1, len(a))


def hoehen(datei, grenzen=GRENZEN):
    e0 = _energie(_pcm(datei))
    return {fc: 10 * math.log10(_energie(_pcm(datei, "highpass=f=%d,highpass=f=%d" % (fc, fc))) / e0 + 1e-20) for fc in grenzen}


if __name__ == "__main__":
    for d in sys.argv[1:]:
        print(d, " | ".join("ueber %.0f kHz %.1f dB" % (fc / 1000, v) for fc, v in hoehen(d).items()))
