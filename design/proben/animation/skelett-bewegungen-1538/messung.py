"""Messung der Bewegungen #1538 an denselben Matrizen, die das Spiel zeichnet - mit Gegenprobe.

  python messung.py <repo>               alle Szenen
  python messung.py <repo> gegenprobe    drei absichtlich kaputte Faelle: jede Messgroesse muss dabei rot werden

Braucht numpy (Python von Blender).

Gleiten:  solange ein Fuss den Boden beruehrt, Weg des ruhigsten Beruehrpunkts je Tick (mm).
Boden:    tiefster Punkt der Figur unter dem Boden (mm). Wand: Punkte ausserhalb der Halle (mm).
Durch:    Tiefe, mit der Punkte der Armbrust bzw. der Unterschenkel in Schaedel, Brust, Becken, Oberschenkeln stecken (mm).
Ruck:     groesste Aenderung der Bewegung eines Punkts von Tick zu Tick (mm), getrennt nach
          ruck   = ausserhalb der benannten Aufschlaege (Grenze 150),
          schlag = in den Fenstern aus SCHLAEGE (Tritt in den Buegel, Rasten, Schuss, Treffer, Absprung, Landung);
                   dort ist ein harter Wechsel gewollt, aber begrenzt (400).
"""
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import rig                        # noqa: E402
import bewegung                   # noqa: E402
from rig import NR, NAMEN         # noqa: E402

GRENZEN = dict(gleiten=8.0, boden=10.0, wand=1.0, durch=25.0, ruck=150.0, schlag=400.0)
# gewollte Aufschlaege: Marke -> Fenster (von, bis) in Ticks nach der Marke
SCHLAEGE = {"Ansage": [(11, 15)], "Sehne rastet": [(-1, 4)], "SCHUSS": [(-1, 6)], "Treffer": [(-1, 6)],
            "ABBRUCH": [(-1, 9)], "Sprung": [(7, 12), (26, 33)], "Flucht": [(-1, 3)], "Blick": [(-1, 4)]}
STARR = [n for n in NAMEN if n not in ("bolzen", "sehne_mitte")]
KOERPER = ["schaedel", "brust", "becken", "oberschenkel_l", "oberschenkel_r"]
STRAHLEN = np.array([[0.577, 0.577, 0.577], [-0.211, 0.789, -0.577], [0.707, -0.707, 0.0123]])


def punkte_von(g, name):
    ecken = []
    for teil, tris in g.inseln_je[name]:
        e = g.teile[teil][0]
        ecken.append(e[np.unique(tris)])
    if name == "armbrust":                      # die Sehnen-Spitzen gehoeren dazu
        e = g.teile["sehne"][0]
        ecken.append(e[g.zuordnung["sehne"] == NR["armbrust"]])
    return np.vstack(ecken)


def proben_von(g, name):
    """Ecken, Kantenmitten und Flaechenmitten - damit auch duenne Teile gefunden werden."""
    p = []
    for teil, tris in g.inseln_je[name]:
        d = g.teile[teil][0][tris]
        p += [d.reshape(-1, 3), d.mean(1), (d + np.roll(d, 1, axis=1)).reshape(-1, 3) / 2]
    return np.unique(np.round(np.vstack(p), 4), axis=0)


def tragen(M, p):
    return p @ M[:3, :3].T + M[:3, 3]


def abstand(p, tri):
    """Abstand je Punkt zum naechsten Dreieck."""
    a, b, c = tri[:, 0], tri[:, 1], tri[:, 2]
    beste = np.full(len(p), np.inf)
    ab, ac = b - a, c - a
    n = np.cross(ab, ac)
    n /= np.maximum(np.linalg.norm(n, axis=1)[:, None], 1e-12)
    for i, x in enumerate(p):
        ap = x - a
        d = (ap * n).sum(1)
        q = x - d[:, None] * n
        aq = q - a
        d00, d01, d11 = (ab * ab).sum(1), (ab * ac).sum(1), (ac * ac).sum(1)
        d20, d21 = (aq * ab).sum(1), (aq * ac).sum(1)
        den = np.maximum(d00 * d11 - d01 * d01, 1e-18)
        v = (d11 * d20 - d01 * d21) / den
        w = (d00 * d21 - d01 * d20) / den
        innen = (v >= 0) & (w >= 0) & (v + w <= 1)
        best = np.where(innen, np.abs(d), np.inf)
        for u, s in ((a, ab), (b, c - b), (c, a - c)):
            t = np.clip(((x - u) * s).sum(1) / np.maximum((s * s).sum(1), 1e-18), 0, 1)
            best = np.minimum(best, np.linalg.norm(x - (u + t[:, None] * s), axis=1))
        beste[i] = best.min()
    return beste


def innen(p, tri):
    """Punkt im geschlossenen Koerper: Mehrheit aus drei Strahlen mit ungerader Trefferzahl."""
    a, e1, e2 = tri[:, 0], tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0]
    stimmen = np.zeros(len(p), int)
    for r in STRAHLEN:
        h = np.cross(r, e2)
        det = (e1 * h).sum(1)
        gut = np.abs(det) > 1e-10
        f = np.where(gut, 1.0 / np.where(gut, det, 1.0), 0.0)
        s = p[:, None, :] - a[None]
        u = (s * h[None]).sum(2) * f
        q = np.cross(s, e1[None])
        v = (q * r).sum(2) * f
        t = (q * e2[None]).sum(2) * f
        treffer = gut[None] & (u >= 0) & (v >= 0) & (u + v <= 1) & (t > 1e-6)
        stimmen += treffer.sum(1) % 2
    return stimmen >= 2


class Koerper:
    def __init__(self, g):
        self.punkte = {n: punkte_von(g, n) for n in STARR}
        self.pruef = {n: proben_von(g, n) for n in ("armbrust", "schienbein_l", "schienbein_r")}
        self.inseln = {n: [g.teile[t][0][tr] for t, tr in g.inseln_je[n]] for n in KOERPER}

    def durch(self, M, was):
        tiefe = 0.0
        wo = ""
        for quelle in was:
            p = tragen(M[NR[quelle]], self.pruef[quelle])
            for ziel in KOERPER:
                if quelle.startswith("schienbein") and ziel.startswith("oberschenkel") and quelle[-1] == ziel[-1]:
                    continue                    # Kniegelenk: dort greifen die Knochen auch in Ruhe ineinander
                for tri0 in self.inseln[ziel]:
                    tri = tragen(M[NR[ziel]], tri0.reshape(-1, 3)).reshape(-1, 3, 3)
                    lo, hi = tri.reshape(-1, 3).min(0), tri.reshape(-1, 3).max(0)
                    drin = p[((p > lo) & (p < hi)).all(1)]
                    if len(drin) == 0:
                        continue
                    drin = drin[innen(drin, tri)]
                    if len(drin):
                        d = abstand(drin, tri).max()
                        if d > tiefe:
                            tiefe, wo = d, f"{quelle}>{ziel}"
        return tiefe * 1000, wo


def messe(g, k, s, jeder=2, stoer=None):
    n = len(s.ticks)
    werte = dict(gleiten=(0.0, 0, ""), boden=(0.0, 0, ""), wand=(0.0, 0, ""), durch=(0.0, 0, ""), ruck=(0.0, 0, ""),
                 schlag=(0.0, 0, ""))
    fenster = [(t0 + a, t0 + b) for t0, wort in s.marken for schluessel, spannen in SCHLAEGE.items()
               if wort.startswith(schluessel) for a, b in spannen]
    gleit_summe = 0.0

    def merke(art, w, t, wo=""):
        if w > werte[art][0]:
            werte[art] = (w, t, wo)

    welt = []
    for t, (M, info) in enumerate(s.ticks):
        M = list(M)
        if stoer:
            stoer(M, t, info)
        welt.append(M)
    alle = [np.vstack([tragen(M[NR[b]], k.punkte[b]) for b in STARR]) for M in welt]
    fuesse = {f: [tragen(M[NR[f]], k.punkte[f]) for M in welt] for f in ("fuss_l", "fuss_r")}
    for t in range(n):
        p = alle[t]
        merke("boden", -p[:, 1].min() * 1000, t)
        aus = max(bewegung.BODEN_X[0] - p[:, 0].min(), p[:, 0].max() - bewegung.BODEN_X[1],
                  bewegung.BODEN_Z[0] - p[:, 2].min(), p[:, 2].max() - bewegung.BODEN_Z[1])
        merke("wand", aus * 1000, t)
        if t >= 1:
            for f, bahn in fuesse.items():
                a, b = bahn[t - 1], bahn[t]
                liegt = (a[:, 1] < 0.022) & (b[:, 1] < 0.022)
                if liegt.any():
                    weg = np.linalg.norm((b - a)[liegt][:, [0, 2]], axis=1).min() * 1000
                    gleit_summe += weg
                    merke("gleiten", weg, t, f)
        if 1 <= t < n - 1:
            ruck = np.linalg.norm(alle[t + 1] - 2 * p + alle[t - 1], axis=1)
            i = int(ruck.argmax())
            grenze = 0
            for b in STARR:
                grenze += len(k.punkte[b])
                if i < grenze:
                    break
            knochen = b
            merke("schlag" if any(von <= t <= bis for von, bis in fenster) else "ruck", ruck[i] * 1000, t, knochen)
        if t % jeder == 0:
            d, wo = k.durch(welt[t], ("armbrust", "schienbein_l", "schienbein_r"))
            merke("durch", d, t, wo)
    return werte, gleit_summe


def zeile(name, werte, summe, marken):
    teile = []
    rot = []
    for art, (w, t, wo) in werte.items():
        schlecht = w > GRENZEN[art]
        if schlecht:
            rot.append(art)
        wort = max((m for m in marken if m[0] <= t), key=lambda m: m[0], default=(0, "Start"))
        teile.append(f"{art} {w:6.1f}{'!' if schlecht else ' '} (T{t} {wo} {wort[1]}+{t - wort[0]})")
    print(f"{name:14s} " + " | ".join(teile) + f" | Gleitweg gesamt {summe:.0f} mm")
    return rot


def main():
    repo = sys.argv[1]
    g = rig.Gerippe(repo)
    k = Koerper(g)
    # Grundwert: die Ruhehaltung des Modells selbst
    M, _ = g.stelle(rig.ruhe_haltung(), {s: (rig.KNOECHEL[s], 0.0, 0.0) for s in "lr"})
    print("Ruhe des Modells: Durchdringung %.1f mm %s" % k.durch(M, ("armbrust", "schienbein_l", "schienbein_r")))
    if len(sys.argv) > 2 and sys.argv[2] == "gegenprobe":
        s = bewegung.SZENEN["gehen"](g)

        def rutschen(M, t, info):              # Fuesse gehen mit der Wurzel statt liegen zu bleiben
            for f in ("fuss_l", "fuss_r"):
                M[NR[f]] = rig.m4(t=(0, 0, -0.02 * (t % 20))) @ M[NR[f]]

        def stecken(M, t, info):               # Mitte der Armbrust in den Schaedel gesetzt
            mitte = M[NR["armbrust"]] @ np.append(rig.BUTT0 + np.array([0.0, 0.0, 0.4]), 1.0)
            kopf = M[NR["schaedel"]] @ np.array([0.0, 1.76, 0.04, 1.0])
            M[NR["armbrust"]] = rig.m4(t=(kopf - mitte)[:3]) @ M[NR["armbrust"]]

        def sinken(M, t, info):                # ganze Figur 6 cm tiefer, nach 8 m in die Wand, jeder 30. Tick ein Sprung
            for i in range(len(M)):
                M[i] = rig.m4(t=(6.0 if t > 100 else 0.0, -0.06, 0.2 if t % 30 == 0 else 0)) @ M[i]

        for name, stoer, erwartet in (("Fuss rutscht", rutschen, ["gleiten"]), ("Armbrust steckt", stecken, ["durch"]),
                                      ("sinkt/Wand/Ruck", sinken, ["boden", "wand", "ruck"])):
            werte, summe = messe(g, k, s, jeder=6, stoer=stoer)
            rot = zeile(name, werte, summe, s.marken)
            print("   erwartet rot:", erwartet, "->", "OK" if all(e in rot for e in erwartet) else "NICHT ERKANNT")
        return
    for name in (sys.argv[2:] or bewegung.SZENEN):
        s = bewegung.SZENEN[name](g)
        werte, summe = messe(g, k, s)
        zeile(name, werte, summe, s.marken)


if __name__ == "__main__":
    main()
