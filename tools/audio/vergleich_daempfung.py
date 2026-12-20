#!/usr/bin/env python3
"""Vergleich gedaempfter Fassungen: Hoehenanteil, Anstieg und Pegel je Datei plus eine Hoerdatei mit Pause dazwischen.

Aufruf:
    python tools/audio/vergleich_daempfung.py <ordner> --praefixe a aa ab ac --teile 1-ankuendigung 2-ausloesung 3-heilung folge \
        --hoer folge --ausgabe vergleich-a-aa-ab-ac.wav [--tabelle messwerte.md] [--grenze 3000] [--fenster 200] [--pause 1.0]

Dateien heissen <praefix>-<teil>.wav. Je Datei: Anteil der Energie ueber der Grenze in % (drei Stellen), Pegel dort in dBFS,
Anstieg (Zeit bis die 1-ms-Huellkurve 90 % ihres Maximums im Fenster erreicht), Spitze und Effektivwert dBFS.
--hoer waehlt den Teil, der in der Hoerdatei steht (je Praefix einmal, getrennt durch Stille). Nur Standardbibliothek.
"""
import argparse
import sys
import wave
from pathlib import Path

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
import messen_ordner as m  # noqa: E402


def anstieg_ms(x, sr, fenster_ms):
    n = sr // 1000
    env = [max(abs(v) for v in x[i:i + n]) for i in range(0, min(len(x), fenster_ms * n), n)]
    spitze = max(env)
    return next(i for i, v in enumerate(env) if v >= 0.9 * spitze)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("ordner")
    ap.add_argument("--praefixe", nargs="+", required=True)
    ap.add_argument("--teile", nargs="+", required=True)
    ap.add_argument("--hoer", required=True)
    ap.add_argument("--ausgabe", required=True)
    ap.add_argument("--tabelle")
    ap.add_argument("--grenze", type=float, default=3000.0)
    ap.add_argument("--fenster", type=int, default=200)
    ap.add_argument("--pause", type=float, default=1.0)
    a = ap.parse_args()
    ordner = Path(a.ordner)
    zeilen = ["| Datei | Anteil >%d Hz in %% der Energie | >%d Hz dBFS | Anstieg bis 90 %% ms (Fenster %d ms) | RMS dBFS | Spitze dBFS |" % (a.grenze, a.grenze, a.fenster),
              "|---|---|---|---|---|---|"]
    daten, sr = {}, 44100
    for p in a.praefixe:
        for t in a.teile:
            pfad = ordner / ("%s-%s.wav" % (p, t))
            x, sr = m.lesen(pfad)
            ges = m.rms(x) ** 2
            hoch = m.rms(m.biquad(x, sr, a.grenze, True)) ** 2
            zeilen.append("| `%s` | %.3f | %.1f | %d | %.1f | %.1f |" % (
                pfad.name, 100 * hoch / ges, m.dbfs(hoch ** 0.5), anstieg_ms(x, sr, a.fenster), m.dbfs(ges ** 0.5),
                m.dbfs(max(abs(v) for v in x))))
            if t == a.hoer:
                with wave.open(str(pfad)) as w:
                    daten[p] = w.readframes(w.getnframes())
    stille = bytes(2 * int(sr * a.pause))
    with wave.open(str(ordner / a.ausgabe), "wb") as w:
        w.setparams((1, 2, sr, 0, "NONE", "NONE"))
        w.writeframes(stille.join(daten[p] for p in a.praefixe))
    text = "\n".join(zeilen) + "\n"
    print(text)
    if a.tabelle:
        with open(a.tabelle, "a", encoding="utf-8") as f:
            f.write("\n" + text)


if __name__ == "__main__":
    main()
