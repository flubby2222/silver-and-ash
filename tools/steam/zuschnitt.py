"""Schneidet aus den Ansichten einer Variante alle Steam-Formate zu (ein Motiv, viele Formate) und prueft den Platz fuers Logo.

Aufruf (innerhalb von Blender-Python, weil Laden und Speichern ueber bpy laufen):
  blender --background --python tools/steam/zuschnitt.py -- --dir <ordner mit key-art-<ansicht>.png und maske-<ansicht>.png> \
      --tabelle <ausschnitte.json> --variante b1 --aus <ordner> [--ohne-logo]

Die Tabelle (JSON) ist die einzige Stelle mit Ausschnitten und Logo-Lagen (siehe "hinweis" darin): je Format Ansicht,
Ausschnitt (Anteile der Ansichts-Breite) und Logo (Mitte, Breite); je Variante koennen Eintraege ueberschrieben werden.
Das Hero-Format bekommt nie ein Logo (Steam: kein Text). Die Maske (R Jaeger, G Schloss, B Mond) liefert den Pruefwert:
Ueberdeckung des Logo-Rechtecks durch Motivteile und Anteil der Motivteile, die im Ausschnitt noch zu sehen sind.
Ergebnis: <aus>/pruefung.txt, <aus>/<format>.png, das Bibliotheks-Logo (transparent), <aus>/uebersicht.png (alle Formate in
Originalgroesse, ohne Hero) und <aus>/liste.png (kleine Kapsel in nachgestellter Liste).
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

MOTIV = ("Jaeger", "Schloss", "Mond")


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    a = dict(dir=None, tabelle=None, variante="b1", aus=None, ohne_logo=False)
    i = 0
    while i < len(argv):
        k = argv[i].lstrip("-").replace("-", "_")
        if k == "ohne_logo":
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


def lade_ansicht(ordner, name):
    """Bild und Maske einer Ansicht aus <ordner>/key-art-<name>.png und maske-<name>.png."""
    bild = bh.load_png(os.path.join(ordner, f"key-art-{name}.png"))[..., :3]
    maske = bh.load_png(os.path.join(ordner, f"maske-{name}.png"))[..., :3] > 127
    return bild, maske


def main():
    a = parse_args()
    out_dir = a["aus"]
    os.makedirs(out_dir, exist_ok=True)
    tab = json.load(open(a["tabelle"], encoding="utf-8"))
    ansichten = {}
    zeilen, bilder = [], []
    kapsel_klein = None
    for fname, (fw, fh) in tab["formate"].items():
        eintrag = {**tab["standard"].get(fname, {}), **tab.get("varianten", {}).get(a["variante"], {}).get(fname, {})}
        if not eintrag:
            continue
        if eintrag["ansicht"] not in ansichten:
            bild, maske = lade_ansicht(a["dir"], eintrag["ansicht"])
            ansichten[eintrag["ansicht"]] = (bild, maske, {k: dilate(maske[..., i]) for i, k in enumerate(MOTIV)},
                                             {k: int(maske[..., i].sum()) for i, k in enumerate(MOTIV)})
        master, maske, cover_all, eig = ansichten[eintrag["ansicht"]]
        H, W = master.shape[:2]
        fx, fy, fbreit = [float(v) for v in eintrag["ausschnitt"]]
        x0, y0, cw = fx * W, fy * W, fbreit * W
        ch = cw * fh / fw
        if x0 < -0.5 or y0 < -0.5 or x0 + cw > W + 0.5 or y0 + ch > H + 0.5:
            raise SystemExit(f"Ausschnitt {fname} ragt aus dem Master: {x0:.0f},{y0:.0f},{cw:.0f},{ch:.1f} in {W}x{H}")
        x0, y0 = max(x0, 0.0), max(y0, 0.0)
        im = bh.resize_region(master, x0, y0, cw, ch, fw, fh)
        zeile = f"{fname:12s} {fw}x{fh}  Ansicht {eintrag['ansicht']:5s} Ausschnitt x={x0:.0f} y={y0:.0f} b={cw:.0f} h={ch:.0f}"
        lg = eintrag.get("logo")
        if lg and not a["ohne_logo"] and fname != "hero":
            lx, ly, lw = lg
            logo = pl.logo_rgba(int(round(lw * fw)))
            lh_px, lw_px = logo.shape[:2]
            px = int(round(lx * fw - lw_px / 2))
            py = int(round(ly * fh - lh_px / 2))
            # Pruefung im Master: Logo-Rechteck gegen aufgeweitete Motivmasken
            sc = cw / fw
            rx0, ry0 = int(x0 + px * sc), int(y0 + py * sc)
            rx1, ry1 = int(x0 + (px + lw_px) * sc), int(y0 + (py + lh_px) * sc)
            rx0, ry0, rx1, ry1 = max(rx0, 0), max(ry0, 0), min(rx1, W), min(ry1, H)
            area = max((rx1 - rx0) * (ry1 - ry0), 1)
            ueber = {k: 100.0 * cover_all[k][ry0:ry1, rx0:rx1].sum() / area for k in cover_all}
            zeile += "  Logo %dx%d bei (%d,%d)" % (lw_px, lh_px, px, py)
            zeile += "  Ueberdeckung Jaeger %.1f %% Schloss %.1f %% Mond %.1f %%" % tuple(ueber[k] for k in MOTIV)
            if px < 0 or py < 0 or px + lw_px > fw or py + lh_px > fh:
                zeile += "  [LOGO RAGT AUS DEM BILD]"
            if max(ueber["Jaeger"], ueber["Schloss"]) > 0.5:
                zeile += "  [LOGO UEBER MOTIV]"
            im = bh.paste(im, logo, px, py)
        x1i, y1i = int(x0 + cw), int(y0 + ch)
        sicht = {k: 100.0 * maske[int(y0):y1i, int(x0):x1i, i].sum() / eig[k] for i, k in enumerate(MOTIV) if eig[k]}
        zeile += "  sichtbar: " + " ".join(f"{k} {v:.0f} %" for k, v in sicht.items())
        zeilen.append(zeile)
        bh.save_png(im, os.path.join(out_dir, f"{fname}.png"))
        if fname != "hero":
            bilder.append((fname, im))
        if fname == "kapsel_klein":
            kapsel_klein = im
    bl = tab.get("bibliotheks_logo")
    if bl:
        bh.save_png(pl.logo_rgba(int(bl["breite"])), os.path.join(out_dir, bl["datei"]))
    with open(os.path.join(out_dir, "pruefung.txt"), "w", encoding="utf-8") as f:
        f.write("\n".join(zeilen) + "\n")
    print("\n".join(zeilen))
    bh.save_png(uebersicht(bilder), os.path.join(out_dir, "uebersicht.png"))
    if kapsel_klein is not None:
        bh.save_png(li.liste_bild(kapsel_klein), os.path.join(out_dir, "liste.png"))


if __name__ == "__main__":
    main()
