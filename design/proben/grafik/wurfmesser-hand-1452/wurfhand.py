"""Wurfhand (Issue #1452): rechte Handschuh-Hand, die ein Wurfmesser an der Klinge zwischen Daumenkuppe und Zeigefinger haelt.

Handachsen in Millimetern wie in tools/models/schlauchhand.py: x zur Daumenseite, y zu den Fingern, z zur Handflaeche, Ursprung im
Handgelenk. Das Handgelenk endet in einer Kugel um den Ursprung: Die Hand laesst sich im Aermel drehen, ohne dass etwas aufreisst.

Eine Haltung ist ein dict (Winkel der Finger, Ziel der Daumenkuppe); HALTUNGEN nennt je Fassung (a, b) die Folge von "haelt" bis "offen".
Alle Haltungen haben dieselben Ecken in derselben Reihenfolge, das Spiel darf also zwischen ihnen ueberblenden.
"""
import math
import os
import sys

import numpy as np

WURZEL = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(WURZEL, "tools", "models"))
import schlauchhand as SH                                                              # noqa: E402

n_ = SH._n
FINGER = {"Zeige": ((28.0, 80, -1), 10.6, (43, 26, 19)), "Mittel": ((9.0, 86, -2.5), 10.9, (46, 30, 20)),
          "Ring": ((-9.8, 82, -2), 10.4, (43, 28, 19)), "Klein": ((-27.0, 73, -0.5), 9.2, (34, 21, 17))}
CMC, META, DAUMENGLIEDER = np.array((17.0, 16.0, 9.0)), 44.0, (33.0, 25.0)


def drehen(v, achse, grad):
    a, k = math.radians(grad), n_(achse)
    v = np.asarray(v, float)
    return v * math.cos(a) + np.cross(k, v) * math.sin(a) + k * (k @ v) * (1 - math.cos(a))


def finger(name, spreiz, beugen, rolle=0.0):
    """Gelenke, Richtungen und Handflaechenseite je Glied. rolle: dreht die Beugeebene um die Fingerachse (Grad, + zum Daumen)."""
    k, r, glieder = FINGER[name]
    s = math.radians(spreiz)
    d = np.array((math.sin(s), math.cos(s), 0.0))
    p = drehen((0, 0, 1), d, rolle)
    achse = np.cross(d, p)
    q, gel, ds, ps = np.array(k, float), [np.array(k, float)], [], []
    for g, b in zip(glieder, beugen):
        d, p = drehen(d, achse, b), drehen(p, achse, b)
        q = q + d * g
        gel.append(q)
        ds.append(d)
        ps.append(p)
    return dict(gel=gel, d=ds, p=ps, achse=achse, r=r)


def kuppe(f, zurueck=9.0):
    """Mitte der Fingerbeere: Punkt auf der Handflaechenseite des letzten Glieds."""
    return f["gel"][3] - f["d"][2] * zurueck + f["p"][2] * f["r"] * 0.9


def daumen(ziel, seite, hoch):
    """Daumen bis zur Beere bei `ziel`: Mittelhand, zwei Glieder. seite: Richtung vom Knochen zur Beere, hoch: wohin sich das Gelenk beugt."""
    ziel, seite, hoch = np.asarray(ziel, float), n_(seite), np.asarray(hoch, float)
    a, b = DAUMENGLIEDER
    knochen = ziel - seite * 8.6
    m = CMC + META * n_(0.60 * n_(knochen - CMC) + 0.40 * n_((0.75, 0.62, 0.35)))
    v = knochen - m
    l = min(np.linalg.norm(v), 0.985 * (a + b - 5))
    v = n_(v)
    b2 = b - 5
    c = (a * a + l * l - b2 * b2) / (2 * a * l)
    c = max(-1.0, min(1.0, c))
    q = n_(hoch - v * (hoch @ v))
    j = m + a * (v * c + q * math.sqrt(1 - c * c))
    return dict(cmc=CMC, m=m, j=j, kuppe=m + v * l, d=n_(m + v * l - j), seite=seite)


def bauen(h):
    """h: Zeige, Mittel, Ring, Klein = (spreiz, (Grundgelenk, Mittelgelenk, Endgelenk)[, rolle]); Daumen = (ziel, seite, hoch)."""
    netz = SH.neu()
    kugel = [(0, -21.5, 0, 9.5, 8), (0, -15, 0, 18, 14.5), (0, -3, 0, 24.5, 18.5)]
    hand = kugel + [(0, 10, 0.5, 27.5, 19), (1, 34, 1.5, 34.5, 18.5), (1, 60, 0.5, 40.5, 15.5), (0.5, 75, 0, 38.5, 12.5), (0, 84, 0, 31, 8)]
    SH.schlauch(netz, "Hand", hand, (1, 0, 0), 10, {0: "saum", 1: "saum", 5: "knoechel"}, drehung=0.5)
    fs = {}
    for name in FINGER:
        f = fs[name] = finger(name, *h[name])
        g, d, p, r = f["gel"], f["d"], f["p"], f["r"]
        k = FINGER[name][0]
        d0 = n_(d[0] + np.array((0, 1.0, 0)))
        # Am gebeugten Gelenk wandert die Mitte nach aussen, sonst faellt der Knoechel in der Beuge zusammen.
        def ecke(i, dicke):
            b = h[name][1][i]
            aus = -n_(p[i] + p[i - 1]) if i else -p[0]
            return (*(g[i] + aus * r * 0.16 * math.sin(math.radians(b))), dicke)
        bahn = [(*(np.array(k) - 24 * d0 - (0, 0, 0.5)), r * 0.62), ecke(0, r + 1.4), (*(g[0] + d[0] * FINGER[name][2][0] * 0.52), r),
                ecke(1, r + 0.5), (*(g[1] + d[1] * FINGER[name][2][1] * 0.52), r - 0.5), ecke(2, r - 0.1),
                (*(g[3] - d[2] * 7.5 + p[2] * 0.4), r - 0.9), (*(g[3] - d[2] * 1.6), r * 0.68), (*(g[3] + d[2] * 0.4), r * 0.34)]
        SH.schlauch(netz, name, bahn, f["achse"], 8 if name == "Zeige" else 6, {1: "knoechel", 3: "knoechel"},
                    drehung=0.5)
    t = daumen(*h["Daumen"])
    q = n_(np.cross(t["d"], t["seite"]))
    m, j, e, dd = t["m"], t["j"], t["kuppe"], t["d"]
    bahn = [(6, -1, 7, 12.5), (*(CMC + (0, 1, 0)), 15.0), (*((CMC * 0.45 + m * 0.55)), 14.6), (*m, 12.4), (*((m + j) / 2), 10.4), (*(j - t["seite"] * 0.8), 11.0),
            (*((j + e) / 2 + t["seite"] * 0.2), 10.8), (*(e - dd * 1.0), 9.6), (*(e + dd * 6.0), 6.6), (*(e + dd * 8.6), 3.0)]
    SH.schlauch(netz, "Daumen", bahn, q, 8, {3: "knoechel", 5: "knoechel"}, drehung=0.5)
    netz["v"] = np.array(netz["v"])
    return netz, fs, t


# Messer in der Hand: Ansatz der Klinge, Griffrichtung, Flaeche. Der Griffpunkt liegt GRIFFPUNKT vor dem Ansatz auf der Klinge (Modell-mm).
GRIFFPUNKT = 90.0


def messerlage(fs, winkel, massstab, luft=0.4, zurueck=9.0, dicke=2.7):
    """Rahmen des Messers (Spalten x Dicke, y Schneide, z Spitze; Handachsen) auf der Beere des Zeigefingers. winkel: Griff gegen die
    Fingerrichtung (Grad, + zur Daumenseite). massstab: Messer-mm -> Hand-mm."""
    f = fs["Zeige"]
    n = f["p"][2]
    griff = drehen(f["d"][2], n, -winkel)
    ort = kuppe(f, zurueck) + n * (0.1 * f["r"] + dicke * massstab + luft)
    z = -griff
    x = n
    y = np.cross(z, x)
    return np.stack([x, y, z], 1), ort, n
