"""Runde 2: Fassungen A1, A2, A3 (gerader Stoss aus der Huefte) mit Anatomie-Grenzen.
Zeitgeruest wie Runde 1 (entwurf.py), Summe 16,8 Ticks. Schreibt tabellen/tabelle-A1..A3.csv und messung-A1..A3.txt.
Grenzen (Messwerte des heutigen Hiebs als Massstab): Handgelenk <= 56 Grad (heute 50), Unterarm <= 20 Grad (heute 39),
Manschettenmund >= 50 % im Bild, Manschette nie naeher als 0,02 m an der Nahebene, Spitze <= 0,30 m.
Aufruf: python entwurf2.py [ausgabeordner]
"""
import math
import os
import sys

import anatomie as a
import entwurf as e
import haltung as h

KEYS = e.KEYS
FADENKREUZ = (427, 238)


def fassungen():
    ruhe = h.RUHE
    # A1: geringster Eingriff: wie Runde 1, aber die Hand bleibt vorn (z >= 0,03) und im Bild.
    A1 = (ruhe, e.ziel(-0.06, -0.04, 0.03, 26, 320, 295), e.ziel(0.02, -0.03, 0.10, 22, *FADENKREUZ))
    # A2: wie A1, dazu Unterarmdrehung (Roll 34 -> 6, Handruecken dreht nach oben) und mehr Handweg.
    A2 = (ruhe, e.ziel(-0.08, -0.04, 0.03, 34, 320, 295), e.ziel(0.03, -0.03, 0.105, 6, *FADENKREUZ))
    # A3: Bewegungskette: Hand schiebt zuerst, Drehung (Roll, Zielen) folgt verzoegert; kurzes Eintauchen vor dem Stoss.
    A3 = (ruhe, e.ziel(-0.07, -0.05, 0.03, 32, 320, 295), e.ziel(0.03, -0.03, 0.105, 8, *FADENKREUZ))
    return {"A1": A1, "A2": A2, "A3": A3}


def _mische_kanaele(a_, b_, w_hand, w_dreh):
    out = {}
    for k in KEYS:
        w = w_hand if k in ("sx", "sy", "sz") else w_dreh
        out[k] = a_[k] + (b_[k] - a_[k]) * w
    return out


def pose(name, fass, k):
    ruhe, aus, stoss = fass
    if name != "A3":
        return e.pose(fass, k)
    # A3: Hand mit u^1,8, Drehung mit u^3 (kommt spaeter an); Eintauchen: Hand sinkt kurz 1,2 cm vor dem Stoss
    if k < 4.2:
        return e.pose(fass, k)
    if k < 6.8:
        u = (k - 4.2) / 2.6
        start = e.mische(ruhe, aus, 1.03)
        p = _mische_kanaele(start, stoss, u ** 1.8, u ** 3.0)
        p["sy"] += -0.012 * math.sin(math.pi * min(1.0, u * 1.6)) * (1 - u) ** 1.5
        return p
    return e.pose(fass, k)


def pfadlaenge_px(name, fass):
    tot, last = 0.0, None
    for i in range(42, 69):
        s = h.messen(pose(name, fass, i / 10.0))["spitze_px"]
        if last:
            tot += math.hypot(s[0] - last[0], s[1] - last[1])
        last = s
    return tot


def schreiben(aus):
    os.makedirs(aus, exist_ok=True)
    for name, fass in fassungen().items():
        tab = [pose(name, fass, i / 10.0) for i in range(169)] + [h.RUHE]
        with open(os.path.join(aus, "tabelle-%s.csv" % name), "w", newline="\n") as f:
            for p in tab:
                f.write(",".join("%.5f" % p[k] for k in KEYS) + "\n")
        mx = dict(w=0, t=0, mz=9, ein=9, ab=0)
        zeilen = ["Tick  Spitze(px)   Abstand  Handgelenk  Unterarm  Mund-im-Bild  minZ(m)   Hand(x,y,z)  Roll"]
        for i in range(0, 169):
            p = tab[i]
            m = a.messen(p)
            mx["w"] = max(mx["w"], m["handgelenk"]); mx["t"] = max(mx["t"], m["unterarm"])
            mx["mz"] = min(mx["mz"], a.min_z(p)); mx["ein"] = min(mx["ein"], m["hand_im_bild"])
            mx["ab"] = max(mx["ab"], h.messen(p)["spitze_abstand"])
        for t in range(18):
            p = tab[min(t * 10, 168)] if t < 17 else tab[-1]
            m = a.messen(p)
            zeilen.append("%4d  (%4.0f,%4.0f)   %.3f   %6.1f   %6.1f      %.2f      %.3f   (%.3f,%.3f,%.3f)  %5.1f" % (
                t, m["spitze"][0], m["spitze"][1], h.messen(p)["spitze_abstand"], m["handgelenk"], m["unterarm"],
                m["hand_im_bild"], a.min_z(p), p["sx"], p["sy"], p["sz"], p["roll"]))
        pf = pfadlaenge_px(name, fass)
        zeilen.append("\nSpitzenweg beim Stoss (Tick 4,2 bis 6,8): %.0f px" % pf)
        zeilen.append("Maxima ueber alle 0,1-Ticks: Handgelenk %.1f, Unterarm %.1f, Mund-im-Bild min %.2f, minZ %.3f, Spitzenabstand %.3f (Grenze 0,30)" % (
            mx["w"], mx["t"], mx["ein"], mx["mz"], mx["ab"]))
        with open(os.path.join(aus, "messung-%s.txt" % name), "w", newline="\n", encoding="utf8") as f:
            f.write("\n".join(zeilen) + "\n")
        print(name, zeilen[-2], "|", zeilen[-1])


if __name__ == "__main__":
    schreiben(sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(__file__), "..", "tabellen"))
