"""Misst Neigung und Spiegelsymmetrie eines freigestellten Schild-PNGs (Silhouette und rote Innenlinie).

Aufruf (Blender-Python, weil dort numpy vorhanden ist):
  blender -b --python schild_messen.py -- <schild.png> [<weitere.png> ...]

Ausgabe je Bild (Pixel):
  Oberkante/Unterkante Neigung: Steigung der Ausgleichsgeraden durch den Kantenverlauf (Pixel Hoehe pro 1000 Pixel Breite)
    und Hoehenunterschied zwischen linker und rechter Aussenspitze.
  Symmetriefehler: Maske an der senkrechten Mitte der Umrandung spiegeln und vergleichen, je Zeile (Zeilenbreite links/rechts)
    und je Spalte (Ober- und Unterkante), Mittelwert und Maximum; ebenso fuer die rote Innenlinie.
"""
import sys
import numpy as np
import bpy


def laden(pfad):
    bild = bpy.data.images.load(pfad)
    w, h = bild.size
    a = np.array(bild.pixels[:], dtype=np.float32).reshape(h, w, 4)[::-1]   # Zeile 0 = oben
    return a


def kanten(maske):
    """Oberste und unterste gesetzte Zeile je Spalte (nan, wo die Spalte leer ist)."""
    h, w = maske.shape
    oben = np.full(w, np.nan)
    unten = np.full(w, np.nan)
    for x in range(w):
        ys = np.nonzero(maske[:, x])[0]
        if len(ys):
            oben[x], unten[x] = ys[0], ys[-1]
    return oben, unten


def zeilen(maske):
    h, w = maske.shape
    links = np.full(h, np.nan)
    rechts = np.full(h, np.nan)
    for y in range(h):
        xs = np.nonzero(maske[y])[0]
        if len(xs):
            links[y], rechts[y] = xs[0], xs[-1]
    return links, rechts


def steigung(kante):
    x = np.arange(len(kante), dtype=np.float64)
    ok = ~np.isnan(kante)
    k = np.polyfit(x[ok], kante[ok], 1)[0]
    return k * 1000.0


def symmetrie(maske):
    """Fehler beim Spiegeln an der Mitte der Umrandung: (Mittelwert, Maximum) der Kantenabweichung in Pixeln."""
    ys, xs = np.nonzero(maske)
    mitte = (xs.min() + xs.max()) / 2.0
    oben, unten = kanten(maske)
    w = maske.shape[1]
    fehl = []
    for kante in (oben, unten):
        for x in range(w):
            xs_sp = int(round(2 * mitte - x))
            if 0 <= xs_sp < w and not np.isnan(kante[x]) and not np.isnan(kante[xs_sp]):
                fehl.append(abs(kante[x] - kante[xs_sp]))
    links, rechts = zeilen(maske)
    for y in range(len(links)):
        if not np.isnan(links[y]):
            fehl.append(abs((mitte - links[y]) - (rechts[y] - mitte)))
    fehl = np.array(fehl)
    return float(fehl.mean()), float(fehl.max()), mitte


def messen(pfad):
    a = laden(pfad)
    sil = a[..., 3] > 0.5
    oben, unten = kanten(sil)
    ys, xs = np.nonzero(sil)
    x0, x1 = xs.min(), xs.max()
    print(f"== {pfad}  ({a.shape[1]}x{a.shape[0]})")
    print(f"  Silhouette: Breite {x1 - x0 + 1}, Mitte x={(x0 + x1) / 2:.1f} (Bildmitte {(a.shape[1] - 1) / 2:.1f})")
    print(f"  Oberkante: Steigung {steigung(oben):+.2f} px/1000 px; Unterkante: Steigung {steigung(unten):+.2f} px/1000 px")
    print(f"  Aussenspitzen: links oben y={oben[x0]:.0f}, rechts oben y={oben[x1]:.0f} (Unterschied {oben[x1] - oben[x0]:+.0f} px); "
          f"links unten y={unten[x0]:.0f}, rechts unten y={unten[x1]:.0f} (Unterschied {unten[x1] - unten[x0]:+.0f} px)")
    m, mx, _ = symmetrie(sil)
    print(f"  Symmetriefehler Silhouette: Mittel {m:.2f} px, Maximum {mx:.0f} px")
    rot = sil & (a[..., 0] > 0.45) & (a[..., 0] > 2.2 * a[..., 2]) & (a[..., 1] < 0.35)
    if rot.sum() > 100:
        m, mx, _ = symmetrie(rot)
        print(f"  Symmetriefehler rote Innenlinie: Mittel {m:.2f} px, Maximum {mx:.0f} px")


args = sys.argv[sys.argv.index("--") + 1:]
for p in args:
    messen(p)
