"""Probestueck #1311 (Zusatzauftrag): Farben der fuenf Seltenheitsstufen, zwei Variantensaetze A und B.

Aufruf (Blender dient nur als Python mit numpy und PNG-Schreiben; nichts wird installiert):
  "D:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python stufenfarben.py -- <Ausgabeordner>

Erzeugt je Satz tafel-A.png / tafel-B.png (Kartenrahmen, Leuchtflaeche, Gem am Balken, auf dunklem und hellem Grund, dazu
1:1-Streifen wie im Spiel bei 854 x 480, nah und aus 10 m), dazu reihen.json (die Farbreihen) und messwerte.json
(Delta E 2000 und Farbsehschwaeche-Pruefung, Rechnung in tools/palette/farbabstand.py).
Nichts davon steht in der Hauptpalette; erst nach der Abnahme durch den Menschen.
"""
import sys, os, json
import numpy as np
import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(REPO, "tools", "palette"))
import farbabstand as FA

OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else HERE
os.makedirs(OUT, exist_ok=True)

PAL = json.load(open(os.path.join(REPO, "assets", "palette", "hauptpalette.json"), encoding="utf-8"))
def reihe(name):
    for k in ("grund", "akzent"):
        for r in PAL[k]:
            if r["name"] == name:
                return [tuple(c) for c in r["farben"]]
    raise KeyError(name)

STEIN, GOLD, BLUT, VIOLETT = reihe("Stein"), reihe("Messing/Gold"), reihe("Blutrot"), reihe("Violett")
DUNKEL = (20, 14, 24)       # Grund wie im HUD
SCHATTEN = (10, 8, 12)
KNOCHEN = (216, 210, 192)
GRUND = {"dunkel": STEIN[1], "hell": STEIN[14]}    # dunkel: Stein 2 (38, 34, 40); hell: Stein 15 (151, 127, 137)

# ------------------------------------------------------------------ Farbreihen
TINT_DUNKEL = (14, 8, 22)

def mix(a, b, t):
    return tuple(int(round(x + (y - x) * t)) for x, y in zip(a, b))

PAL5_BASIS = {}
PAL5 = {}
for _k in ("grund", "akzent"):
    for _r in PAL[_k]:
        for _c in _r["farben"]:
            PAL5_BASIS.setdefault(tuple(v >> 3 for v in _c), tuple(_c))
PAL5.update(PAL5_BASIS)

def frei(col, dunkel):
    """Stoesst eine Farbe um 8 an, solange sie nach 5 Bit auf eine andere Palettenfarbe faellt (hauptpalette.py duldet keine Kollision)."""
    col = tuple(col)
    while PAL5.get(tuple(v >> 3 for v in col), col) != col:
        col = (col[0], col[1], min(255, col[2] + 8)) if dunkel else (max(0, col[0] - 8), col[1], col[2])
    PAL5[tuple(v >> 3 for v in col)] = col
    return col

def rampe(main, hell):
    """8 Stufen dunkel nach hell, Hauptfarbe auf Stufe 6 (Index 5), dunkle Stufen zum violett-schwarzen Ton, helle zum Aufheller."""
    r = [frei(mix(TINT_DUNKEL, main, f), True) for f in (0.06, 0.22, 0.42, 0.62, 0.82)]
    return r + [tuple(main), frei(mix(main, hell, 0.42), False), frei(mix(main, hell, 0.80), False)]

# Saetze: je Stufe (Reihe, Index der Hauptfarbe, Herkunft)
SAETZE = {}
PAL5.clear(); PAL5.update(PAL5_BASIS)
SAETZE["A"] = dict(
        titel="A  gedeckt: Moosgruen, heller Azur, Palette-Violett, Brandorange",
        Common=(rampe((100, 150, 80), (232, 240, 168)), 5, "neu: Moosgruen"),
        Rare=(rampe((104, 162, 222), (226, 240, 255)), 5, "neu: heller Azur"),
        Epic=(VIOLETT, 4, "Palette: Violett Stufe 5, unveraendert"),
        Legendary=(rampe((224, 114, 30), (255, 232, 168)), 5, "neu: Brandorange"),
        Vampiric=(BLUT, 5, "Palette: Blutrot Stufe 6, unveraendert"),
    )
PAL5.clear(); PAL5.update(PAL5_BASIS)
SAETZE["B"] = dict(
        titel="B  Edelstein: Smaragd, tiefes Saphirblau, helleres Lila, Bernstein-Orange, dunkleres Blutrot",
        Common=(rampe((96, 170, 104), (226, 244, 184)), 5, "neu: Smaragd"),
        Rare=(rampe((40, 82, 170), (206, 224, 255)), 5, "neu: Saphirblau"),
        Epic=(rampe((174, 119, 209), (240, 222, 252)), 5, "Vorschlag: Lila zwischen Violett 6 und 7"),
        Legendary=(rampe((234, 128, 38), (255, 236, 176)), 5, "neu: Bernstein-Orange"),
        Vampiric=(BLUT, 4, "Palette: Blutrot Stufe 5 (dunkler als bisher Stufe 6)"),
    )
STUFEN = ["Common", "Rare", "Epic", "Legendary", "Vampiric"]

def rollen(satz, stufe):
    """Farben einer Stufe nach Rolle: dk2, dk, lo, main, hi, spec."""
    r, m, _ = SAETZE[satz][stufe]
    return dict(dk2=r[m - 4], dk=r[m - 3], lo=r[m - 1], main=r[m], hi=r[min(7, m + 1)], spec=r[min(7, m + 2)])

# ------------------------------------------------------------------ PNG
def load(path):
    img = bpy.data.images.load(path)
    img.colorspace_settings.name = "Non-Color"
    w, h = img.size
    a = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)[::-1]
    bpy.data.images.remove(img)
    return np.rint(a * 255).astype(np.uint8)

def save(a, path):
    h, w = a.shape[:2]
    img = bpy.data.images.new("o", w, h, alpha=True)
    img.colorspace_settings.name = "Non-Color"
    img.pixels = (a[::-1].astype(np.float32) / 255).reshape(-1)
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)

def up(a, k):
    return np.repeat(np.repeat(a, k, 0), k, 1)

# ------------------------------------------------------------------ Zeichnen
def leinwand(w, h, col):
    c = np.zeros((h, w, 4), np.uint8)
    c[..., :3] = col
    c[..., 3] = 255
    return c

def px(c, x, y, col):
    if 0 <= y < c.shape[0] and 0 <= x < c.shape[1]:
        c[y, x, :3] = col
        c[y, x, 3] = 255

def rect(c, x, y, w, h, col):
    c[max(y, 0):max(y + h, 0), max(x, 0):max(x + w, 0), :3] = col
    c[max(y, 0):max(y + h, 0), max(x, 0):max(x + w, 0), 3] = 255

FONT = json.load(open(os.path.join(REPO, "assets", "fonts", "kapitell.json"), encoding="utf-8"))
ATLAS = load(os.path.join(REPO, "assets", "fonts", "kapitell.png"))
GLYPH = {g["char"]: g for g in FONT["glyphs"]}
LH = FONT["lineHeight"]

def text_width(s):
    return sum(GLYPH[ch]["w"] + 1 if ch in GLYPH else 4 for ch in s) - 1

def text(c, s, x, y, col, shadow=True):
    for sh in ((1, 1), (0, 0)) if shadow else ((0, 0),):
        cx = x
        for ch in s:
            g = GLYPH.get(ch)
            if not g:
                cx += 4                                  # Leerzeichen: die Schrift hat keins
                continue
            for j in range(LH):
                for i in range(g["w"]):
                    if ATLAS[g["y"] + j, g["x"] + i, 3] > 128 and ATLAS[g["y"] + j, g["x"] + i, 0] > 128:
                        px(c, cx + i + sh[0], y + j + sh[1], SCHATTEN if sh != (0, 0) else col)
            cx += g["w"] + 1

BAYER = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]) / 16.0

# --- Kartenrahmen 96 x 64
def karte(satz, stufe, bg):
    R = rollen(satz, stufe)
    w, h = 96, 64
    c = leinwand(w, h, bg)
    rect(c, 0, 0, w, h, DUNKEL)                                   # Aussenkontur
    rect(c, 1, 1, w - 2, h - 2, R["main"])                         # Rahmen
    rect(c, 1, 1, w - 2, 1, R["hi"]); rect(c, 1, 1, 1, h - 2, R["hi"])        # Lichtkante oben/links
    rect(c, 1, h - 2, w - 2, 1, R["lo"]); rect(c, w - 2, 1, 1, h - 2, R["lo"])  # Schattenkante unten/rechts
    rect(c, 3, 3, w - 6, h - 6, R["dk"])                           # innere Schattenlinie
    rect(c, 4, 4, w - 8, h - 8, (30, 24, 34))                      # Kartenflaeche
    for (x, y) in ((1, 1), (w - 4, 1), (1, h - 4), (w - 4, h - 4)):  # Nieten an den Ecken
        rect(c, x, y, 3, 3, R["hi"]); px(c, x + 1, y + 1, R["spec"]); px(c, x + 2, y + 2, R["lo"])
    rect(c, 5, 5, w - 10, 11, R["dk"])                             # Titelband
    rect(c, 5, 15, w - 10, 1, R["lo"])
    text(c, stufe.upper(), 8, 6, KNOCHEN)
    for i, ln in enumerate((50, 38, 44)):                          # Textzeilen als Balken
        rect(c, 8, 21 + i * 8, ln, 3, (170, 172, 139) if i else R["hi"])
    rect(c, 8, h - 14, 30, 4, R["lo"]); rect(c, 8, h - 14, 30, 1, R["main"])
    return c

# --- Leuchtflaeche 96 x 56 (harte Punkte im Bayer-Raster, wie der Schimmer in der Kiste; kein weiches Leuchten)
def leucht(satz, stufe, bg):
    R = rollen(satz, stufe)
    w, h = 96, 56
    c = leinwand(w, h, bg)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    dx = (xx - w / 2) / (w * 0.5)
    dy = (yy - (h - 5)) / (h * 0.95)
    f = 1.15 - np.sqrt(dx * dx + dy * dy * 1.1) * 1.25
    for bx, br in ((w * 0.30, 0.0), (w * 0.5, 0.12), (w * 0.72, 0.0)):   # drei Strahlen
        f += (0.28 + br) * np.exp(-(((xx - bx) + (h - yy) * (0.25 if bx < w / 2 else -0.25 if bx > w / 2 else 0)) / 2.6) ** 2) * (yy / h)
    f = f + (BAYER[yy.astype(int) % 4, xx.astype(int) % 4] - 0.5) * 0.30
    stufenfarben = [(0.78, R["hi"]), (0.52, R["main"]), (0.30, R["lo"]), (0.12, R["dk"])]
    for (s, col) in stufenfarben[::-1]:
        m = f > s
        c[m, :3] = col
    rect(c, 0, h - 3, w, 3, R["hi"]); rect(c, 0, h - 4, w, 1, R["main"]); rect(c, 0, h - 1, w, 1, R["lo"])   # Oeffnung
    rect(c, 0, 0, w, 1, DUNKEL); rect(c, 0, h - 1, w, 1, DUNKEL)
    return c

# --- Gem am Balken 100 x 17
def gem(c, cx, cy, R, r=6):
    for dy in range(-r, r + 1):
        for dx in range(-r, r + 1):
            d = abs(dx) + abs(dy)
            if d > r:
                continue
            if d == r:
                col = DUNKEL
            elif d == r - 1:                                       # goldene Fassung
                col = GOLD[6] if dx + dy < 0 else (GOLD[4] if dx - dy <= 0 else GOLD[2])
            elif d == r - 2:
                col = DUNKEL                                       # Trennlinie Gold gegen Stein
            else:
                col = R["hi"] if (dx + dy < 0 and dx <= 0 and dy <= 0) else (R["dk"] if dx + dy > 0 else R["main"])
            px(c, cx + dx, cy + dy, col)
    px(c, cx - 1, cy - 1, R["spec"]); px(c, cx - 1, cy - 2, R["spec"])

def balken(satz, stufe, bg):
    R = rollen(satz, stufe)
    w, h = 100, 17
    c = leinwand(w, h, bg)
    bx, by, bw, bh = 10, 4, 86, 9
    rect(c, bx, by, bw, bh, DUNKEL)
    rect(c, bx, by, bw, 1, GOLD[5]); rect(c, bx, by, 1, bh, GOLD[5])
    rect(c, bx, by + bh - 1, bw, 1, GOLD[2]); rect(c, bx + bw - 1, by, 1, bh, GOLD[2])
    fx, fy, fw, fh = bx + 2, by + 2, bw - 4, bh - 4
    rect(c, fx, fy, fw, fh, (52, 12, 20))
    rect(c, fx, fy, int(fw * 0.7), fh, BLUT[5]); rect(c, fx, fy, int(fw * 0.7), 1, BLUT[6]); rect(c, fx, fy + fh - 1, int(fw * 0.7), 1, BLUT[3])
    gem(c, 9, by + bh // 2, R)
    return c

def lupe(satz, stufe, bg):
    """Derselbe Gem wie am Balken, 3x vergroessert (auf der 2x-Tafel also 6x), damit die Facetten und die Fassung lesbar sind."""
    R = rollen(satz, stufe)
    k = leinwand(13, 13, bg)
    gem(k, 6, 6, R)
    c = leinwand(100, 40, bg)
    c[0:39, 30:69] = up(k, 3)
    return c

ELEMENTE = (("Kartenrahmen", karte, 64), ("Leuchtflaeche", leucht, 56), ("Gem am Balken", balken, 17), ("Gem Lupe 6x", lupe, 40))

# ------------------------------------------------------------------ Messen
def haupt(satz, stufe):
    return rollen(satz, stufe)["main"]

def messen(satz):
    H = {s: haupt(satz, s) for s in STUFEN}
    M = {"hauptfarben": {s: list(H[s]) for s in STUFEN}, "nachbarn": {}, "weitere": {}, "nebel10m": {}, "grund": {}}
    for a, b in zip(STUFEN, STUFEN[1:]):
        M["nachbarn"][a + "-" + b] = FA.paar(H[a], H[b])
    M["weitere"]["Rare-Legendary (Elite blau / Elite+ orange)"] = FA.paar(H["Rare"], H["Legendary"])
    M["weitere"]["Common-Vampiric (gruen/rot)"] = FA.paar(H["Common"], H["Vampiric"])
    M["weitere"]["Common-Epic"] = FA.paar(H["Common"], H["Epic"])
    M["weitere"]["Rare-Vampiric"] = FA.paar(H["Rare"], H["Vampiric"])
    M["weitere"]["Legendary gegen Gold der Fassung (Messing 6)"] = FA.paar(H["Legendary"], GOLD[5])
    M["weitere"]["Legendary gegen Gold der Fassung (Messing 4)"] = FA.paar(H["Legendary"], GOLD[3])
    for a, b in zip(STUFEN, STUFEN[1:]):
        N = {s: FA.nebel(H[s], 0.43, 0.6) for s in (a, b)}
        M["nebel10m"][a + "-" + b] = FA.paar(N[a], N[b])
    for g, gc in GRUND.items():
        M["grund"][g] = {s: round(FA.de2000(H[s], gc), 1) for s in STUFEN}
    return M

def runden(d, n=1):
    if isinstance(d, dict):
        return {k: runden(v, n) for k, v in d.items()}
    if isinstance(d, (list, tuple)):
        return [runden(v, n) for v in d]
    return round(d, n) if isinstance(d, float) else d

# ------------------------------------------------------------------ Tafel
BG_TAFEL = (24, 18, 28)
CELL_W, LABEL_W, GAP = 104, 74, 4

def tafel(satz, M):
    S = SAETZE[satz]
    k = 2
    W = LABEL_W + CELL_W * 5 + 8
    # Zeilen vorab berechnen
    y = 4
    kopf_h = 26
    block_h = 6 + sum(h + GAP + 2 for _, _, h in ELEMENTE) + 4
    streifen_h = 3 * 22 + 150 + 10
    tab_h = 16 + 12 * (len(M["nachbarn"]) + len(M["weitere"]) + 3) + 12
    H = 4 + 14 + kopf_h + 2 * block_h + 2 * 4 + tab_h + streifen_h + 6
    c = leinwand(W, H, BG_TAFEL)
    text(c, "Stufenfarben #1311, Variante " + S["titel"], 4, 4, KNOCHEN)
    y = 20
    tags = {"Rare": "(Elite)", "Legendary": "(Elite+)"}
    # Kopf: Stufenname und Reihe mit 8 Stufen
    for i, s in enumerate(STUFEN):
        x = LABEL_W + i * CELL_W + 4
        text(c, s + (" " + tags[s] if s in tags else ""), x, y, rollen(satz, s)["hi"])
        r, m, herk = S[s]
        for j, col in enumerate(r):
            rect(c, x + j * 11, y + 11, 10, 5, col)
        rect(c, x + m * 11, y + 17, 10, 1, KNOCHEN)
        text(c, "(%d,%d,%d)" % rollen(satz, s)["main"], x, y + 18, (170, 172, 139), shadow=False)
    y += kopf_h
    for g, gc in GRUND.items():
        rect(c, 0, y, W, block_h, gc)
        text(c, "Grund " + g, 3, y + 2, KNOCHEN if g == "dunkel" else DUNKEL, shadow=(g == "dunkel"))
        yy = y + 6
        for (name, fn, h) in ELEMENTE:
            text(c, name.replace("Gem am Balken", "Gem Balken"), 3, yy + h // 2 - 4, KNOCHEN if g == "dunkel" else DUNKEL, shadow=(g == "dunkel"))
            for i, s in enumerate(STUFEN):
                el = fn(satz, s, gc)
                x = LABEL_W + i * CELL_W + 4
                c[yy:yy + el.shape[0], x:x + el.shape[1]] = el
            yy += h + GAP + 2
        y += block_h + 4
    # Messwerte
    text(c, "Delta E 2000: normal, schlechtester Wert bei Farbsehschwaeche (p Protan, d Deutan, t Tritan). KNAPP unter 10", 4, y, KNOCHEN)
    y += 12
    def zeile(name, d):
        nonlocal y
        worst = min(("p", d["protan"]), ("d", d["deutan"]), ("t", d["tritan"]), key=lambda t: t[1])
        flag = d["normal"] < 10 or d["min"] < 10
        col = (225, 58, 48) if flag else ((227, 202, 111) if d["min"] < 15 else (168, 205, 150))
        text(c, name, 4, y, col)
        text(c, "%5.1f  min %5.1f(%s)  p%5.1f d%5.1f t%5.1f  %s" % (d["normal"], d["min"], worst[0], d["protan"], d["deutan"], d["tritan"], "KNAPP" if flag else ""), 250, y, col)
        y += 11
    for n, d in M["nachbarn"].items():
        zeile(n, d)
    for n, d in M["weitere"].items():
        zeile(n, d)
    text(c, "Aus 10 m (Nebel 43 %, Licht 60 %), Nachbarn:", 4, y + 2, KNOCHEN)
    y += 13
    for n, d in M["nebel10m"].items():
        zeile(n + " 10m", d)
    y += 4
    # 1:1-Streifen: wie im Spiel bei 854 x 480, ungeskaliert (die Tafel selbst ist 2x)
    text(c, "1:1 wie im Spiel bei 854x480 (Tafel ist 2x, dieser Streifen nicht):  links nah, rechts aus 10 m", 4, y, KNOCHEN)
    y += 12
    return c, y

def streifen(satz, fern):
    """Ein Streifen 1:1: Karte, Leuchtflaeche, Balken je Stufe nebeneinander, auf dunklem Grund; fern = Nebel 43 %, Licht 60 %."""
    cw = 100
    c = leinwand(cw * 5 + 8, 150, GRUND["dunkel"])
    for i, s in enumerate(STUFEN):
        x = 4 + i * cw
        for fn, y0 in ((karte, 0), (leucht, 66), (balken, 126)):
            el = fn(satz, s, GRUND["dunkel"])
            if fern:
                el[..., :3] = np.rint(el[..., :3].astype(np.float32) * 0.6 * (1 - 0.43) + np.array(FA.NEBEL, np.float32) * 0.43).astype(np.uint8)
            c[y0 + 2:y0 + 2 + el.shape[0], x:x + el.shape[1]] = el
    return c

def baue(satz, M):
    c, y = tafel(satz, M)
    big = up(c[:y], 2)
    n, f = streifen(satz, False), streifen(satz, True)
    # zwei 1:1-Streifen untereinander, dazu ein 2x-Ausschnitt der Leuchtflaeche/Balken nicht noetig
    zeilen = [n, f]
    breite = max(big.shape[1], max(z.shape[1] for z in zeilen))
    hoch = big.shape[0] + sum(z.shape[0] + 4 for z in zeilen) + 6
    out = leinwand(breite, hoch, BG_TAFEL)
    out[:big.shape[0], :big.shape[1]] = big
    yy = big.shape[0] + 2
    for z in zeilen:
        out[yy:yy + z.shape[0], :z.shape[1]] = z
        yy += z.shape[0] + 4
    return out

# ------------------------------------------------------------------ Hauptteil
def snap_pruefen():
    """Pruefung wie hauptpalette.py: keine zwei Farben duerfen nach 5 Bit zusammenfallen (innerhalb der neuen Reihen und gegen die Palette)."""
    pal = {}
    for k in ("grund", "akzent"):
        for r in PAL[k]:
            for col in r["farben"]:
                pal.setdefault(tuple(v >> 3 for v in col), tuple(col))
    befund = []
    for satz, S in SAETZE.items():
        neu = {}
        for st in STUFEN:
            r, m, herk = S[st]
            if herk.startswith("Palette"):
                continue
            for i, col in enumerate(r):
                key = tuple(v >> 3 for v in col)
                if key in pal and pal[key] != tuple(col):
                    befund.append((satz, st, i, col, "faellt auf Palettenfarbe", pal[key]))
                if key in neu and neu[key] != (st, i):
                    befund.append((satz, st, i, col, "faellt auf eigene Stufe", neu[key]))
                neu[key] = (st, i)
    return befund

def main():
    reihen, messwerte = {}, {}
    for satz in SAETZE:
        M = messen(satz)
        messwerte[satz] = runden(M)
        reihen[satz] = {s: dict(reihe=[list(c) for c in SAETZE[satz][s][0]], hauptfarbe_index=SAETZE[satz][s][1],
                                herkunft=SAETZE[satz][s][2]) for s in STUFEN}
        save(baue(satz, M), os.path.join(OUT, "tafel-%s.png" % satz))
    json.dump(reihen, open(os.path.join(OUT, "reihen.json"), "w", encoding="utf-8", newline="\n"), indent=1)
    json.dump(messwerte, open(os.path.join(OUT, "messwerte.json"), "w", encoding="utf-8", newline="\n"), indent=1)
    print("Fuenf-Bit-Pruefung:", snap_pruefen() or "keine Kollision")
    for satz in SAETZE:
        print(satz, json.dumps(messwerte[satz]["nachbarn"]))

main()
