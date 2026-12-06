"""Schneidet aus einem Master-Bild alle Steam-Formate zu (ein Motiv, viele Formate) und prueft den Platz fuers Logo.

Aufruf (innerhalb von Blender-Python, weil Laden und Speichern ueber bpy laufen):
  blender --background --python tools/steam/zuschnitt.py -- \
      --master <key-art.png> --maske <maske.png> --tabelle <ausschnitte.json> --skizze a \
      --variante genau|nah --aus <ordner> [--ohne-logo] [--kapsel-liste]

Die Tabelle (JSON) ist die einzige Stelle mit Ausschnitten und Logo-Lagen:
  {"formate": {"header": [920, 430], ...},
   "skizzen": {"a": {"header": {"ausschnitt": [x, y, breite], "logo": [mitte_x, mitte_y, breite_anteil]}, ...}}}
  ausschnitt: linke obere Ecke und Breite in Master-Pixeln, die Hoehe folgt aus dem Seitenverhaeltnis des Formats.
  logo: Mitte (0..1 vom Ausschnitt) und Breite als Anteil der Ausschnittsbreite; fehlt "logo", bleibt das Format ohne Logo.
Die Maske (R Jaeger, G Schloss, B Mond) liefert den Pruefwert: Ueberdeckung des Logo-Rechtecks durch Motivteile und
Anteil der Motivteile, die im Ausschnitt noch zu sehen sind. Ergebnis: <aus>/pruefung.txt und <aus>/<format>.png.
Nach dem Zuschnitt entsteht ausserdem <aus>/uebersicht.png (alle Formate in Originalgroesse) und, mit --kapsel-liste,
<aus>/liste.png (kleine Kapsel in nachgestellter Liste).
"""

import json
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bildhilfe as bh            # noqa: E402
import platzhalter_logo as pl     # noqa: E402
import liste as li                # noqa: E402


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    a = dict(master=None, maske=None, tabelle=None, skizze="a", variante="genau", aus=None, ohne_logo=False, kapsel_liste=False)
    i = 0
    while i < len(argv):
        k = argv[i].lstrip("-").replace("-", "_")
        if k in ("ohne_logo", "kapsel_liste"):
            a[k] = True
            i += 1
        else:
            a[k] = argv[i + 1]
            i += 2
    return a


def dilate(mask, sigma=7.0):
    """Maske grob aufweiten (Weichzeichnen und Schwelle), damit das Logo einen Abstand zum Motiv behaelt."""
    return bh.gaussian_blur(mask[..., None].astype(np.float32), sigma)[..., 0] > 0.04


def uebersicht(bilder, breite=2400, rand=24):
    """Alle Formate in Originalgroesse nebeneinander (Regalpackung mit Zeilenumbruch)."""
    x, y, zeile_h, plaetze = rand, rand, 0, []
    for name, im in bilder:
        h, w = im.shape[:2]
        if x + w + rand > breite and x > rand:
            x, y, zeile_h = rand, y + zeile_h + rand, 0
        plaetze.append((name, im, x, y))
        x += w + rand
        zeile_h = max(zeile_h, h)
    gesamt_h = y + zeile_h + rand
    canvas = np.full((gesamt_h, breite, 3), 34.0, np.float32)
    for name, im, px, py in plaetze:
        canvas[py:py + im.shape[0], px:px + im.shape[1]] = im[..., :3]
    return canvas


def main():
    a = parse_args()
    out_dir = a["aus"]
    os.makedirs(out_dir, exist_ok=True)
    tab = json.load(open(a["tabelle"], encoding="utf-8"))
    master = bh.load_png(a["master"])[..., :3]
    maske = bh.load_png(a["maske"])[..., :3] > 127
    H, W = master.shape[:2]
    cover_all = {k: dilate(maske[..., i]) for i, k in enumerate(("Jaeger", "Schloss", "Mond"))}
    eig = {k: int(maske[..., i].sum()) for i, k in enumerate(("Jaeger", "Schloss", "Mond"))}
    zeilen = []
    bilder = []
    kapsel_klein = None
    for fname, (fw, fh) in tab["formate"].items():
        eintrag = tab["skizzen"][a["skizze"]].get(fname)
        if eintrag is None:
            continue
        x0, y0, cw = [float(v) for v in eintrag["ausschnitt"]]
        ch = cw * fh / fw
        if x0 < 0 or y0 < 0 or x0 + cw > W + 0.5 or y0 + ch > H + 0.5:
            raise SystemExit(f"Ausschnitt {fname} ragt aus dem Master: {x0},{y0},{cw},{ch:.1f} in {W}x{H}")
        im = bh.resize_region(master, x0, y0, cw, ch, fw, fh)
        if a["variante"] == "nah":
            im = bh.nah_am_spiel(im)
        zeile = f"{fname:12s} {fw}x{fh}  Ausschnitt x={x0:.0f} y={y0:.0f} b={cw:.0f} h={ch:.0f}"
        lg = eintrag.get("logo")
        if lg and not a["ohne_logo"]:
            lx, ly, lw = lg
            logo = pl.logo_rgba(int(round(lw * fw)))
            lh_px, lw_px = logo.shape[:2]
            px = int(round(lx * fw - lw_px / 2))
            py = int(round(ly * fh - lh_px / 2))
            # Pruefung im Master: Logo-Rechteck (nur dort, wo das Logo deckt) gegen aufgeweitete Motivmasken
            sc = cw / fw
            rx0, ry0 = int(x0 + px * sc), int(y0 + py * sc)
            rx1, ry1 = int(x0 + (px + lw_px) * sc), int(y0 + (py + lh_px) * sc)
            rx0, ry0, rx1, ry1 = max(rx0, 0), max(ry0, 0), min(rx1, W), min(ry1, H)
            area = max((rx1 - rx0) * (ry1 - ry0), 1)
            ueber = {k: 100.0 * cover_all[k][ry0:ry1, rx0:rx1].sum() / area for k in cover_all}
            aus_bild = px < 0 or py < 0 or px + lw_px > fw or py + lh_px > fh
            zeile += "  Logo %dx%d bei (%d,%d)" % (lw_px, lh_px, px, py)
            zeile += "  Ueberdeckung Jaeger %.1f %% Schloss %.1f %% Mond %.1f %%" % (ueber["Jaeger"], ueber["Schloss"], ueber["Mond"])
            if aus_bild:
                zeile += "  [LOGO RAGT AUS DEM BILD]"
            if max(ueber.values()) > 0.5:
                zeile += "  [LOGO UEBER MOTIV]"
            im = bh.paste(im, logo, px, py)
        # Sichtbarkeit der Motivteile im Ausschnitt
        x1i, y1i = int(x0 + cw), int(y0 + ch)
        sicht = {}
        for i, k in enumerate(("Jaeger", "Schloss", "Mond")):
            if eig[k]:
                sicht[k] = 100.0 * maske[int(y0):y1i, int(x0):x1i, i].sum() / eig[k]
        zeile += "  sichtbar: " + " ".join(f"{k} {v:.0f} %" for k, v in sicht.items())
        zeilen.append(zeile)
        bh.save_png(im, os.path.join(out_dir, f"{fname}.png"))
        bilder.append((fname, im))
        if fname == "kapsel_klein":
            kapsel_klein = im
    with open(os.path.join(out_dir, "pruefung.txt"), "w", encoding="utf-8") as f:
        f.write("\n".join(zeilen) + "\n")
    print("\n".join(zeilen))
    bh.save_png(uebersicht(bilder), os.path.join(out_dir, "uebersicht.png"))
    if a["kapsel_liste"] and kapsel_klein is not None:
        bh.save_png(li.liste_bild(kapsel_klein), os.path.join(out_dir, "liste.png"))


if __name__ == "__main__":
    main()
