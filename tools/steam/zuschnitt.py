"""Schneidet aus den Ansichten einer Variante alle Steam-Formate zu (ein Motiv, viele Formate) und prueft den Platz fuers Logo.

Aufruf (innerhalb von Blender-Python, weil Laden und Speichern ueber bpy laufen):
  blender --background --python tools/steam/zuschnitt.py -- --dir <ordner mit key-art-<ansicht>.png und maske-<ansicht>.png> \
      --tabelle <ausschnitte.json> --variante b1 --aus <ordner> [--ohne-logo] [--logo-stil A|B|C] [--nur-schrift (nur Schriftzug mit Halo, mit --logo-modul schild)] [--nur format,format]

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
import logo as neues_logo         # noqa: E402
import liste as li                # noqa: E402

MOTIV = ("Jaeger", "Schloss", "Mond")


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    a = dict(dir=None, tabelle=None, variante="b1", aus=None, ohne_logo=False, logo_stil=None, nur=None, logo_modul="logo", nur_schrift=False, metall="gold", schrift_faktor="1")
    i = 0
    while i < len(argv):
        k = argv[i].lstrip("-").replace("-", "_")
        if k in ("ohne_logo", "nur_schrift"):
            a[k] = True
            i += 1
        else:
            a[k] = argv[i + 1]
            i += 2
    return a


def hole_logo(a, breite):
    """Logo in der verlangten Breite: neuer Baukasten (--logo-stil) oder der Platzhalter."""
    if a["logo_stil"] and a["logo_modul"] == "schild":
        import schild                  # 3D-Schild (Blender-Render, zwischengespeichert)
        return schild.logo_rgba(breite, a["logo_stil"], nur_schrift=a["nur_schrift"], metall=a["metall"])
    return neues_logo.logo_rgba(breite, a["logo_stil"]) if a["logo_stil"] else pl.logo_rgba(breite)


def bibliotheks_logo(a, breite):
    """Library Logo genau `breite` Pixel breit (Steam: 1280 breit und/oder 720 hoch, transparent).
    Der Schriftzug allein ist schmaler als die verlangte Schildbreite; deshalb wird mit der passend
    vergroesserten Breite neu gerendert (kein Hochrechnen der Pixel) und auf den letzten Pixel genau
    mit durchsichtigen Spalten aufgefuellt oder beschnitten."""
    soll = breite
    img = hole_logo(a, soll)
    for _ in range(3):
        if img.shape[1] == breite:
            break
        soll = int(round(soll * breite / img.shape[1]))
        img = hole_logo(a, soll)
    d = breite - img.shape[1]
    if d > 0:
        rand = np.zeros((img.shape[0], d, img.shape[2]), img.dtype)
        img = np.concatenate([rand[:, :d // 2], img, rand[:, d // 2:]], axis=1)
    elif d < 0:
        img = img[:, (-d) // 2:(-d) // 2 + breite]
    return img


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
        if not eintrag or (a["nur"] and fname not in a["nur"].split(",")):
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
            b0 = int(round(lw * fw))
            logo = hole_logo(a, b0)
            lh_px, lw_px = logo.shape[:2]
            px = int(round(lx * fw - lw_px / 2))
            py = int(round(ly * fh - lh_px / 2))
            k_soll = float(a["schrift_faktor"])
            k_ist = 1.0
            if k_soll != 1.0:   # Runde 9p: groesserer Schriftzug, links-unten-Anker bleibt; so gross wie moeglich, ohne Jaeger oder Sicherheitsrand zu verletzen
                links, unten = px, py + lh_px
                sr_x, sr_y = int(round(fw * 0.03)), int(round(fh * 0.03))   # Sicherheitsrand 3 % je Seite
                sperre = [[int(fw * r[0]), int(fh * r[1]), int(fw * r[2]), int(fh * r[3])] for r in eintrag.get("sperre", [])]   # Runde 9q: Baumstamm u. a. (Anteile des Formats)
                sc_ = cw / fw

                def frei_(x2, y2, w2_, h2_):
                    if x2 < sr_x or y2 < sr_y or x2 + w2_ > fw - sr_x or y2 + h2_ > fh - sr_y:
                        return False
                    for sx0, sy0, sx1, sy1 in sperre:
                        if x2 < sx1 and x2 + w2_ > sx0 and y2 < sy1 and y2 + h2_ > sy0:
                            return False
                    rx0, ry0 = max(int(x0 + x2 * sc_), 0), max(int(y0 + y2 * sc_), 0)
                    rx1, ry1 = min(int(x0 + (x2 + w2_) * sc_), W), min(int(y0 + (y2 + h2_) * sc_), H)
                    return 100.0 * cover_all["Jaeger"][ry0:ry1, rx0:rx1].sum() / max((rx1 - rx0) * (ry1 - ry0), 1) <= 0.5

                ziel = eintrag.get("ziel")           # freie Lage: Logo-Mitte moeglichst nah an ziel = [x, y] (Anteile), sonst Anker links-unten
                k = k_soll
                while True:
                    h2_, w2_ = int(round(lh_px * k)), int(round(lw_px * k))      # nur Mass fuer die Suche; gerendert wird einmal am Ende
                    x2, y2 = links, unten - h2_
                    if ziel:
                        best = None
                        for yy in range(int(fh - sr_y - h2_), int(fh * 0.4), -max(fh // 80, 1)):
                            for xx in range(sr_x, int(fw - sr_x - w2_) + 1, max(fw // 80, 1)):
                                if frei_(xx, yy, w2_, h2_):
                                    d = (xx + w2_ / 2 - ziel[0] * fw) ** 2 + (yy + h2_ / 2 - ziel[1] * fh) ** 2
                                    if best is None or d < best[0]:
                                        best = (d, xx, yy)
                        if best:
                            x2, y2 = best[1], best[2]
                            break
                    elif frei_(x2, y2, w2_, h2_):
                        break
                    if k <= 1.0:
                        break
                    k = round(k - 0.02, 2)
                lg2 = hole_logo(a, int(round(b0 * k)))
                h2_, w2_ = lg2.shape[:2]
                logo, px, py, k_ist = lg2, x2, y2, k
                lh_px, lw_px = h2_, w2_
                zeile += "Faktor %.2f (verlangt %.2f)  " % (k_ist, k_soll)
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
        bh.save_png(bibliotheks_logo(a, int(bl["breite"])), os.path.join(out_dir, bl["datei"]))
    with open(os.path.join(out_dir, "pruefung.txt"), "w", encoding="utf-8") as f:
        f.write("\n".join(zeilen) + "\n")
    print("\n".join(zeilen))
    bh.save_png(uebersicht(bilder), os.path.join(out_dir, "uebersicht.png"))
    if kapsel_klein is not None:
        bh.save_png(li.liste_bild(kapsel_klein), os.path.join(out_dir, "liste.png"))


if __name__ == "__main__":
    main()
