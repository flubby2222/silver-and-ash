"""Mantelfolgen aus dem Cache vergleichen und auf Spruenge pruefen (Issue #1074, Runde 5). Reines Python + numpy, kein Blender.

Wozu:
  1. Sprung: groesste Bewegung einer Mantelecke von einem Tick zum naechsten (mm). Eine Grenze, die eine Ecke auf die andere
     Seite des Beins setzt, zeigt sich hier als Ausreisser (Ecke springt in einem Tick um Zentimeter); im Standbild sieht man das nicht.
  2. Abstand zu einer Bezugsfolge: groesste und mittlere Abweichung je Tick (mm). Damit belegt man, dass eine Aenderung eine
     abgenommene Bewegung (Ruhe, Wind) NICHT veraendert: Abweichung 0,0 mm = gleiches Bild.

Aufruf (numpy noetig; das Python von Blender hat es, das System-Python oft nicht):
  "<Blender>/5.3/python/bin/python.exe" tools/models/mantel_vergleich.py <folge.npy> [--bezug <alte_folge.npy>] [--top 5] [--ticks 60]
Die .npy-Dateien schreibt mantel_pruefen.py / mantel_film.py mit --cache <ordner> (Name: <szenario>_<symmetrie>_<hash>.npy;
der Hash steht in der Ausgabe des Pruefers als Fortschrittszeile, etwa "lauf_rechts_4eacab 0 / 264").
Ausgabe:
  SPRUNG  max_mm=.. bei_tick=.. ecke=..  mittel_der_tickmaxima_mm=..  ticks_ueber_<schwelle>=..
  BEZUG   max_mm=.. bei_tick=.. ecke=..  mittel_mm=..   (nur mit --bezug)
  dazu die --top groessten Einzelwerte. Bei 60 Ticks/s sind 10 mm je Tick 0,6 m/s; der Saum im Lauf erreicht etwa 20-30 mm.
"""
import argparse

import numpy as np


def spruenge(F):
    """Je Tick i (ab 1) und Ecke: Weg von Tick i-1 nach i in mm, Form (n-1, Ecken)."""
    return np.linalg.norm(np.diff(F, axis=0), axis=2) * 1000.0


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("folge")
    ap.add_argument("--bezug", default="")
    ap.add_argument("--top", type=int, default=5)
    ap.add_argument("--schwelle", type=float, default=30.0, help="Tick-Sprung in mm, ab dem ein Tick gezaehlt wird")
    a = ap.parse_args()
    F = np.load(a.folge).astype(float)
    d = spruenge(F)
    i, e = np.unravel_index(np.argmax(d), d.shape)
    print("SPRUNG max_mm=%.1f bei_tick=%d ecke=%d mittel_der_tickmaxima_mm=%.1f ticks_ueber_%.0fmm=%d" % (
        d[i, e], i + 1, e, d.max(axis=1).mean(), a.schwelle, int((d.max(axis=1) > a.schwelle).sum())))
    for k in np.argsort(d.max(axis=1))[::-1][:a.top]:
        print("  tick=%d max_mm=%.1f ecke=%d" % (k + 1, d[k].max(), int(np.argmax(d[k]))))
    if a.bezug:
        G = np.load(a.bezug).astype(float)
        n = min(len(F), len(G))
        b = np.linalg.norm(F[:n] - G[:n], axis=2) * 1000.0
        i, e = np.unravel_index(np.argmax(b), b.shape)
        print("BEZUG max_mm=%.1f bei_tick=%d ecke=%d mittel_mm=%.2f" % (b[i, e], i, e, b.mean()))
        for k in np.argsort(b.max(axis=1))[::-1][:a.top]:
            print("  tick=%d max_mm=%.1f ecke=%d" % (k, b[k].max(), int(np.argmax(b[k]))))


main()
