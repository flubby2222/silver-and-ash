"""Entwurf der Stich-Fassungen A und B. Schreibt je Fassung eine Tabelle (0,1-Tick-Schritte, 169 Zeilen) fuer das
Probe-Patch im Spiel (Umgebungsvariable STICH_TABELLE) und eine Messdatei je Tick.

Zeitgeruest (Ticks, 60 je Sekunde; Gesamtdauer 16,8 = 0,28 s wie der heutige Schlag):
  0,0 - 3,4   Ausholen   (sanft an, sanft aus)
  3,4 - 4,2   Anspannung (Hand kriecht noch 3 % weiter, Klinge steht)
  4,2 - 6,8   Stoss      (beschleunigt, bricht am Ende ab)
  6,8 - 8,4   Treffer    (Halt, kurzes Nachfedern 4 %)
  8,4 - 16,8  Rueckholen (langsamer Start, glatt in die Ruhe)
Aufruf: python entwurf.py [ausgabeordner]
"""
import math
import os
import sys

import haltung as h

KEYS = ("roll", "kipp", "gier", "sx", "sy", "sz")


def ziel(sx, sy, sz, roll, px, py, g=0.0, k=0.0):
    """Gier und Kipp so, dass die Klingenspitze auf Pixel (px, py) steht."""
    def f(g, k):
        return h.messen(dict(roll=roll, kipp=k, gier=g, sx=sx, sy=sy, sz=sz))["spitze_px"]
    for _ in range(40):
        a = f(g, k)
        e = 0.05
        b = f(g + e, k)
        c = f(g, k + e)
        J = [[(b[0] - a[0]) / e, (c[0] - a[0]) / e], [(b[1] - a[1]) / e, (c[1] - a[1]) / e]]
        r = [px - a[0], py - a[1]]
        det = J[0][0] * J[1][1] - J[0][1] * J[1][0]
        dg = (r[0] * J[1][1] - r[1] * J[0][1]) / det
        dk = (J[0][0] * r[1] - J[1][0] * r[0]) / det
        g += dg
        k += dk
        if abs(dg) + abs(dk) < 1e-4:
            break
    return dict(roll=roll, kipp=k, gier=g, sx=sx, sy=sy, sz=sz)


def mische(a, b, w):
    return {k: a[k] + (b[k] - a[k]) * w for k in KEYS}


def sanft(u):
    return u * u * (3 - 2 * u)


def an_aus(u):
    return 0.5 - 0.5 * math.cos(math.pi * u)


def beschleunigt(u):
    return u ** 2.4


def rueck(u):
    # langsamer Start (Hand haengt noch am Ziel), dann glatt in die Ruhe
    return sanft(u) * 0.75 + sanft(sanft(u)) * 0.25


def fassungen():
    ruhe = h.RUHE
    # A: gerader Stoss aus der Huefte. Hand sinkt zurueck zur Huefte (tiefer, links, nah am Koerper),
    # die Spitze bleibt auf die Mitte gerichtet; der Stoss fuehrt flach vor und leicht hoch ins Fadenkreuz.
    A_aus = ziel(-0.040, -0.012, -0.085, 24, 300, 300)
    A_stoss = ziel(0.010, -0.030, 0.095, 22, 427, 238)
    # B: Stoss von oben. Hand hoch ueber die Schulter, Spitze hoch und zurueck gekippt; der Stoss fuehrt
    # in einem Bogen nach vorn unten ins Fadenkreuz (Hand sinkt dabei).
    B_aus = ziel(-0.010, 0.085, -0.055, 24, 395, 95)
    B_stoss = ziel(0.010, -0.035, 0.095, 22, 427, 238)
    return {"A": (ruhe, A_aus, A_stoss), "B": (ruhe, B_aus, B_stoss)}


def pose(fass, k):
    ruhe, aus, stoss = fass
    nachfed = 0.0
    if k < 3.4:
        return mische(ruhe, aus, an_aus(k / 3.4))
    if k < 4.2:
        return mische(ruhe, aus, 1.0 + 0.03 * sanft((k - 3.4) / 0.8))
    if k < 6.8:
        return mische(mische(ruhe, aus, 1.03), stoss, beschleunigt((k - 4.2) / 2.6))
    if k < 8.4:
        u = (k - 6.8) / 1.6
        return mische(ruhe, stoss, 1.0 + 0.04 * math.sin(math.pi * u) * (1 - u))
    u = (k - 8.4) / (h.SWING_TICKS - 8.4)
    return mische(ruhe, stoss, 1.0 - rueck(min(1.0, u)))


def schreiben(aus):
    os.makedirs(aus, exist_ok=True)
    for name, fass in fassungen().items():
        with open(os.path.join(aus, "tabelle-%s.csv" % name), "w", newline="\n") as f:
            for i in range(0, 169):
                p = pose(fass, i / 10.0)
                f.write(",".join("%.5f" % p[k] for k in KEYS) + "\n")
            f.write(",".join("%.5f" % h.RUHE[k] for k in KEYS) + "\n")
        with open(os.path.join(aus, "messung-%s.txt" % name), "w", newline="\n") as f:
            f.write("Tick  Spitze(px)   Abstand  Klinge(px x0..x1, y0..y1)  Gier  Kipp  Roll  Hand(x,y,z)\n")
            worst = 0
            for t in range(0, 18):
                p = pose(fass, min(t, 16.8)) if t < 17 else h.RUHE
                m = h.messen(p)
                worst = max(worst, m["spitze_abstand"])
                f.write("%4d  (%4.0f,%4.0f)   %.3f   %s  %5.1f %5.1f %5.1f  (%.3f,%.3f,%.3f)\n" % (
                    t, m["spitze_px"][0], m["spitze_px"][1], m["spitze_abstand"],
                    "x %4.0f..%4.0f y %4.0f..%4.0f" % m["klinge_px"], p["gier"], p["kipp"], p["roll"], p["sx"], p["sy"], p["sz"]))
            f.write("\nGroesster Abstand der Spitze (nach Schrumpfen): %.3f m, Grenze %.2f m\n" % (worst, h.REACH))
        print(name, "fertig, groesster Spitzenabstand %.3f" % worst)


if __name__ == "__main__":
    schreiben(sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(__file__), "..", "arbeit", "tabellen"))
