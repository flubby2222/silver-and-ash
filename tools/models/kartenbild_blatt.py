"""Probeblatt zu den Kartenbildern (Issue #1345): je Stueck heutiges HUD-Zeichen | neues Kartenbild | neues Bild in der Karte.

Aufruf (reines Python mit numpy; Blenders Python genuegt):
  python tools/models/kartenbild_blatt.py --bilder <ordner mit <name>.png> --foto <equipment-rifle-screen.png> --out blatt.png
      [--stuecke axe:icon_axe,rifle:icon_rifle,crossbow:icon_crossbow] [--stufe 64,112,190] [--zoom 4]

Die Karte ist ein Foto der Fotoszene `equipment-rifle` (docs/foto-skript.md); ihr Bildfenster wird am Umriss erkannt und mit dem
Stueck neu gefuellt: Untergrund wie GearView.PictureOf (Stufenfarbe, nach unten in Dunkel gerastert mit 4 x 4 Bayer), das Bild
darueber, auf die Fenstergroesse des Fotos gestreckt (Nachbarpunkt, wie das Spiel). Das heutige Zeichen entsteht wie in
GearView.DrawPicture: das helle HUD-Zeichen (`<teil>_active`), ganzzahlig so gross wie das Fenster erlaubt (2 bis 5), mit Schatten.
"""
import argparse, importlib.util, json, os
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", ".."))


def laden(name, pfad):
    spec = importlib.util.spec_from_file_location(name, pfad)
    m = importlib.util.module_from_spec(spec); spec.loader.exec_module(m)
    return m


LB = laden("lb", os.path.join(REPO, "tools", "hud", "hud_lebensbalken.py"))
import sys
sys.path.insert(0, os.path.join(REPO, "design", "proben", "grafik", "schrift"))
SCHRIFT = laden("schrift", os.path.join(REPO, "design", "proben", "grafik", "schrift", "schrift.py"))
FONT = SCHRIFT.font_a()
DARK, SHADOW, BONE = (20, 14, 24), (10, 8, 12), (216, 210, 192)
BAYER = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]])


def mischen(a, b, t):
    return tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(3))


def grund(w, h, stufe):
    top = mischen(stufe, DARK, 0.25)
    out = np.zeros((h, w, 4), np.uint8); out[..., :3] = DARK; out[..., 3] = 255
    for y in range(h):
        amount = 1 - y / (h - 1)
        for x in range(w):
            if amount * amount * 16 > BAYER[y % 4, x % 4] + 0.5:
                out[y, x, :3] = top
    return out


def drauf(dst, src, x, y):
    h, w = src.shape[:2]
    a = src[..., 3:4].astype(np.float32) / 255
    reg = dst[y:y + h, x:x + w, :3].astype(np.float32)
    dst[y:y + h, x:x + w, :3] = (reg * (1 - a) + src[..., :3] * a).astype(np.uint8)


def hoch(a, f):
    return np.kron(a, np.ones((f, f, 1), np.uint8))


def strecken(a, w, h):
    ys = (np.arange(h) * a.shape[0] / h).astype(int); xs = (np.arange(w) * a.shape[1] / w).astype(int)
    return a[ys][:, xs]


def text(img, s, x, y, col=BONE, f=2):
    for px, py in FONT.layout(s):
        img[y + py * f:y + py * f + f, x + px * f:x + px * f + f, :3] = col
        img[y + py * f:y + py * f + f, x + px * f:x + px * f + f, 3] = 255


def fenster_im_foto(foto):
    """Umriss (10,8,12) des Bildfensters: Zeilen und Spalten mit langem Strich im Kartenbereich."""
    m = (np.abs(foto[..., :3].astype(int) - np.array(SHADOW)).sum(-1) <= 2)
    lang = [y for y in range(155, 270) if m[y, 10:225].sum() > 150]
    oben = lang[0]
    unten = next(y for y in lang if y >= oben + 50)
    xs = np.nonzero(m[oben, 10:225])[0] + 10
    return xs.min() + 2, oben + 1, xs.min() + 2 + round(126 * foto.shape[1] / 854), unten  # Innenflaeche: x0, y0, x1, y1 (ausschliesslich)


def heutiges_zeichen(atlas, teile, name, w, h, stufe):
    t = next(p for p in teile if p["name"] in (name + "_active", name))   # Gegenstaende haben nur das einfache Zeichen
    ic = atlas[t["y"]:t["y"] + t["h"], t["x"]:t["x"] + t["w"]].copy()
    sc = int(np.clip(min((w - 12) // t["w"], (h - 8) // t["h"]), 2, 5))
    ic = hoch(ic, sc)
    out = grund(w, h, stufe)
    mx, my = w // 2 - ic.shape[1] // 2, h // 2 - ic.shape[0] // 2
    sh = ic.copy(); sh[..., :3] = SHADOW
    drauf(out, sh, mx + 1, my + 1); drauf(out, ic, mx, my)
    return out


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--bilder", required=True); ap.add_argument("--foto", required=True); ap.add_argument("--out", required=True)
    ap.add_argument("--stuecke", default="axe:icon_axe,rifle:icon_rifle,crossbow:icon_crossbow")
    ap.add_argument("--stufe", default="64,112,190"); ap.add_argument("--zoom", type=int, default=4)
    ap.add_argument("--alt", default="", help="name:ordner,... frueheres Bild des Stuecks; kommt als vierte Spalte ALT daneben")
    ap.add_argument("--hud", default=os.path.join(REPO, "assets", "hud", "hud_parts"))
    A = ap.parse_args()
    stufe = tuple(int(v) for v in A.stufe.split(","))
    foto = LB.read_png(A.foto)
    atlas = LB.read_png(A.hud + ".png"); teile = json.load(open(A.hud + ".json"))["parts"]
    x0, y0, x1, y1 = fenster_im_foto(foto)
    fw, fh = x1 - x0, y1 - y0
    W, H, Z = 126, 44, A.zoom
    spalte = [W * Z, W * Z, 215 * 2, W * Z]
    alt = dict(a.split(":", 1) for a in A.alt.split(",") if a)
    zeile_h = max(H * Z, 118 * 2) + 26
    liste = [s.split(":") for s in A.stuecke.split(",")]
    sheet = np.zeros((len(liste) * zeile_h + 32, sum(spalte) + 6 * 14, 4), np.uint8); sheet[..., :3] = (22, 19, 30); sheet[..., 3] = 255
    for i, (name, teil) in enumerate(liste):
        y = 32 + i * zeile_h
        neu = LB.read_png(os.path.join(A.bilder, name + ".png"))
        fenster = grund(W, H, stufe); drauf(fenster, neu, (W - neu.shape[1]) // 2, (H - neu.shape[0]) // 2)
        heute = heutiges_zeichen(atlas, teile, teil, W, H, stufe)
        karte = foto[152:270, 10:225].copy()
        karte[y0 - 152:y1 - 152, x0 - 10:x1 - 10] = strecken(fenster, fw, fh)
        x = 14
        reihe = [(hoch(heute, Z), "HEUTE: HUD-ZEICHEN"), (hoch(fenster, Z), "NEU: " + name.upper()), (hoch(karte, 2), "NEU IN DER KARTE")]
        if name in alt:
            fa = grund(W, H, stufe); b0 = LB.read_png(os.path.join(alt[name], name + ".png"))
            drauf(fa, b0, (W - b0.shape[1]) // 2, (H - b0.shape[0]) // 2)
            reihe.append((hoch(fa, Z), "ALT: RUNDE 1"))
        for k, (bild, titel) in enumerate(reihe):
            text(sheet, titel, x, y - 18, BONE, 2)
            sheet[y:y + bild.shape[0], x:x + bild.shape[1]] = bild
            x += spalte[k] + 14
    LB.write_png(A.out, sheet)
    print("Blatt", A.out, sheet.shape[1], "x", sheet.shape[0], "Fenster im Foto", (x0, y0, x1, y1))


if __name__ == "__main__":
    main()
