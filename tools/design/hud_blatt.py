"""Bausteine fuer Mock-up-Blaetter im Stil des HUD (854 x 480 Pixelraster, Schrift "Kapitell", Silberfassung, Palette).

Entstanden aus den Probestuecken #1308, #1311 und #1262 (dort jeweils kopiert); jetzt zum Einbinden:
  import sys; sys.path.insert(0, "<repo>/tools/design"); import hud_blatt as hb
  hb.init("<repo>")        # liest Schrift (assets/fonts) und HUD-Atlas (assets/hud)
Blender dient nur als Python mit numpy und PNG-Lesen/-Schreiben (bpy.data.images); nichts wird installiert.
Zeilen von Bildern: Zeile 0 oben (hier intern gedreht, load/save sind dazu symmetrisch).
"""
import os, json
import numpy as np
import bpy

REPO = None
FONT = ATLAS = GLYPH = LH = PARTS = PARTS_IMG = None

def init(repo):
    """Laedt Schrift und HUD-Atlas aus dem Repository `repo` (Ordner mit assets/)."""
    global REPO, FONT, ATLAS, GLYPH, LH, PARTS, PARTS_IMG
    REPO = repo
    FONT = json.load(open(os.path.join(REPO, "assets", "fonts", "kapitell.json"), encoding="utf-8"))
    ATLAS = load(os.path.join(REPO, "assets", "fonts", "kapitell.png"))
    GLYPH = {g["char"]: g for g in FONT["glyphs"]}
    LH = FONT["lineHeight"]
    GLYPH["\u00b0"] = dict(char="\u00b0", w=3, special="deg")   # Gradzeichen fehlt in der Schrift: 3 x 3 Ring (Vorschlag)
    PARTS = {p["name"]: p for p in json.load(open(os.path.join(REPO, "assets", "hud", "hud_parts.json"), encoding="utf-8"))["parts"]}
    PARTS_IMG = load(os.path.join(REPO, "assets", "hud", "hud_parts.png"))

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

def hochrechnen(a, w=1920, h=1080):
    """Punktfilter auf Fenstergroesse (das Spiel legt sein 854 x 480 Bild so aufs Fenster)."""
    ys = np.minimum((np.arange(h) + 0.5) * a.shape[0] / h, a.shape[0] - 1).astype(int)
    xs = np.minimum((np.arange(w) + 0.5) * a.shape[1] / w, a.shape[1] - 1).astype(int)
    return a[ys][:, xs]

def up(a, k=2):
    return np.repeat(np.repeat(a, k, 0), k, 1)

# ------------------------------------------------------------------ Farben (Hauptpalette)
def C(r, g, b): return (r, g, b)
GOLD = {1: C(38, 21, 13), 2: C(74, 44, 23), 3: C(111, 70, 31), 4: C(149, 100, 39), 5: C(188, 135, 45),
        6: C(214, 170, 64), 7: C(227, 202, 111), 8: C(238, 228, 160)}
EISEN = {1: C(20, 18, 28), 2: C(38, 36, 56), 3: C(55, 57, 84), 4: C(73, 83, 112), 5: C(92, 112, 140), 6: C(126, 144, 165),
         7: C(163, 175, 187), 8: C(198, 205, 210)}
def entsaettigt(c, f=0.2):
    g = sum(c) / 3
    return tuple(int(round(g + (v - g) * f)) for v in c)
# HUD-Silber: Eisen 3 bis 7 und helles Silber, zu 80 % zu Grau entsaettigt (Art Bible, HUD)
SILBER = [entsaettigt(EISEN[3]), entsaettigt(EISEN[4]), entsaettigt(EISEN[5]), entsaettigt(EISEN[6]), entsaettigt(EISEN[7]),
          entsaettigt((226, 228, 230))]
DUNKEL = C(20, 14, 24)       # Grund wie im HUD
SCHATTEN = C(10, 8, 12)      # wie PixelText-Schatten
MAIN = C(216, 210, 192)      # Text wie im HUD
SECOND = C(195, 192, 164)
MUTED = C(140, 138, 126)
TEILER = C(52, 46, 58)
BESSER = C(120, 192, 104)    # VORSCHLAG, nicht in der Palette
SCHLECHTER = C(225, 58, 48)  # Blutrot 7 (Palette) - Rot ist sonst nur fuers Leben, darum immer mit Pfeilform
GLEICH = C(123, 105, 113)

# Stufenfarben, je 5 Stufen: dunkel, schattig, mittel, hell, Glanz.
# Common/Rare/Epic/Legendary sind VORSCHLAEGE (Wunsch des Menschen: gruen, blau, lila, orange); Palette hat dafuer nur
# Haut/Knochen-Gruen, Stoff-Blau; Violett und Orange fehlen. Vampiric = Blutrot der Palette.
TIERS = {
    "Common":    dict(name="Common", ramp=[C(22, 48, 28), C(40, 92, 48), C(64, 140, 72), C(110, 184, 100), C(170, 224, 150)]),
    "Rare":      dict(name="Rare", ramp=[C(20, 34, 84), C(36, 64, 150), C(60, 104, 214), C(110, 150, 250), C(178, 206, 255)]),
    "Epic":      dict(name="Epic", ramp=[C(40, 22, 84), C(80, 44, 150), C(128, 72, 204), C(176, 120, 240), C(222, 176, 255)]),
    "Legendary": dict(name="Legendary", ramp=[C(86, 36, 10), C(150, 64, 16), C(224, 104, 24), C(250, 160, 48), C(252, 214, 128)]),
    "Vampiric":  dict(name="Vampiric", ramp=[C(64, 17, 28), C(105, 20, 34), C(175, 25, 35), C(225, 58, 48), C(231, 110, 85)]),
}

# ------------------------------------------------------------------ Zeichnen
def px(c, x, y, col):
    if 0 <= y < c.shape[0] and 0 <= x < c.shape[1]:
        c[y, x, :3] = col
        c[y, x, 3] = 255

def rect(c, x, y, w, h, col):
    c[max(y, 0):max(y + h, 0), max(x, 0):max(x + w, 0), :3] = col
    c[max(y, 0):max(y + h, 0), max(x, 0):max(x + w, 0), 3] = 255

def hline(c, x, y, w, col): rect(c, x, y, w, 1, col)
def vline(c, x, y, h, col): rect(c, x, y, 1, h, col)


def glyph_w(ch): return 3 if ch == " " else GLYPH[ch]["w"]

def text_width(s, k=1):
    w = 0
    for ch in s:
        if ch == " ":
            w += 3 + 1
        elif ch in GLYPH:
            w += GLYPH[ch]["w"] + 1
    return w * k - k

def text(c, s, x, y, col, k=1, shadow=True):
    for sh in ((1, 1), (0, 0)) if shadow else ((0, 0),):
        cx = x
        for ch in s:
            if ch == " ":
                cx += 4 * k
                continue
            g = GLYPH.get(ch)
            if not g:
                continue
            colr = SCHATTEN if sh != (0, 0) else col
            if g.get("special") == "deg":
                for (i, j) in ((1, 0), (0, 1), (2, 1), (1, 2)):
                    for dj in range(k):
                        for di in range(k):
                            px(c, cx + i * k + di + sh[0] * k, y + j * k + dj + sh[1] * k, colr)
            else:
                for j in range(LH):
                    for i in range(g["w"]):
                        if ATLAS[g["y"] + j, g["x"] + i, 3] > 128 and ATLAS[g["y"] + j, g["x"] + i, 0] > 128:
                            for dj in range(k):
                                for di in range(k):
                                    px(c, cx + i * k + di + sh[0] * k, y + j * k + dj + sh[1] * k, colr)
            cx += (g["w"] + 1) * k
    return text_width(s, k)

def text_r(c, s, xr, y, col, k=1, shadow=True):
    text(c, s, xr - text_width(s, k), y, col, k, shadow)

def text_m(c, s, xm, y, col, k=1, shadow=True):
    text(c, s, xm - text_width(s, k) // 2, y, col, k, shadow)

def wrap(s, maxw, k=1):
    lines, cur = [], ""
    for wd in s.split():
        t = (cur + " " + wd).strip()
        if text_width(t, k) <= maxw:
            cur = t
        else:
            lines.append(cur)
            cur = wd
    lines.append(cur)
    return lines

# Zeichen aus dem HUD-Atlas (harte Pixel, wie sie im Spiel liegen)

def icon(c, name, x, y, k=1, tint=None):
    p = PARTS[name]
    a = PARTS_IMG[p["y"]:p["y"] + p["h"], p["x"]:p["x"] + p["w"]]
    for j in range(p["h"]):
        for i in range(p["w"]):
            if a[j, i, 3] > 128:
                col = tint if tint else tuple(a[j, i, :3])
                for dj in range(k):
                    for di in range(k):
                        px(c, x + i * k + di, y + j * k + dj, col)
    return p["w"] * k, p["h"] * k

def icon_size(name, k=1):
    p = PARTS[name]
    return p["w"] * k, p["h"] * k

def dreieck(c, x, y, hoch, col):
    """5 x 3 Pfeil; x, y = linke obere Ecke."""
    if hoch:
        px(c, x + 2, y, col); rect(c, x + 1, y + 1, 3, 1, col); rect(c, x, y + 2, 5, 1, col)
    else:
        rect(c, x, y, 5, 1, col); rect(c, x + 1, y + 1, 3, 1, col); px(c, x + 2, y + 2, col)

def gleich(c, x, y, col):
    rect(c, x, y, 5, 1, col); rect(c, x, y + 2, 5, 1, col)

def delta(c, xr, y, d, zustand):
    """Rechtsbuendig bei xr: Pfeil und Zahl in Besser-/Schlechter-Farbe."""
    col = {"up": BESSER, "down": SCHLECHTER, "eq": GLEICH}[zustand]
    if zustand == "eq":
        gleich(c, xr - 4, y + 2, col)
        return
    w = text_width(d)
    text_r(c, d, xr, y, col)
    dreieck(c, xr - w - 7, y + 2, zustand == "up", col)

# ------------------------------------------------------------------ Formen und Rahmen
def erode(m):
    p = np.pad(m, 1)
    return m & p[:-2, 1:-1] & p[2:, 1:-1] & p[1:-1, :-2] & p[1:-1, 2:]

def maske(w, h, giebel=0, fase=1):
    """Rechteck mit abgeschraegten Ecken (fase) und optional Spitzgiebel (Steigung linear, giebel = Hoehe)."""
    m = np.zeros((h, w), bool)
    hw = (w - 1) / 2
    for x in range(w):
        d = abs(x - hw) / hw
        top = int(round(giebel * d))
        m[top:, x] = True
    if fase:
        for k in range(fase):
            for j in range(fase - k):
                for xx in (k, w - 1 - k):
                    yy = int(round(giebel)) + j   # Ecken unter dem Giebelansatz
                    m[yy, xx] = False
                    m[h - 1 - j, xx] = False
    return m

def rahmen(c, x0, y0, m, ramp, dicke, grund=DUNKEL, licht_mitte=None):
    """Zeichnet einen Rahmen mit Relief in 'dicke' Pixeln: aussen Schatten-Kontur, dann hell (oben/links), dunkel (unten/rechts),
    innen Grund. ramp: 5 Stufen. Gibt die Innenmaske zurueck."""
    h, w = m.shape
    cx = (w - 1) / 2 if licht_mitte is None else licht_mitte
    reg = m
    for i in range(dicke + 1):
        nxt = erode(reg)
        ring = reg & ~nxt
        pr = np.pad(reg, 1)
        for y in range(h):
            for x in range(w):
                if not ring[y, x]:
                    continue
                if i == 0:
                    col = SCHATTEN
                else:
                    ob = not nxt[y - 1, x] if y > 0 else True
                    un = not nxt[y + 1, x] if y + 1 < h else True
                    li = not nxt[y, x - 1] if x > 0 else True
                    re = not nxt[y, x + 1] if x + 1 < w else True
                    hell = li or (ob and x < cx)
                    dunk = re or un or (ob and x >= cx)
                    lvl = {1: (4, 2), 2: (3, 1), 3: (2, 1)}.get(i, (3, 1))
                    if hell and not dunk:
                        col = ramp[lvl[0]]
                    elif dunk and not hell:
                        col = ramp[lvl[1]]
                    else:
                        col = ramp[2]
                    if i == dicke:      # innerste Lage: Kante zum Grund dunkler
                        col = ramp[1] if not (hell and not dunk) else ramp[2]
                px(c, x0 + x, y0 + y, col)
        reg = nxt
    for y in range(h):
        for x in range(w):
            if reg[y, x]:
                px(c, x0 + x, y0 + y, grund)
    return reg

def niete(c, cx, cy, ramp=None):
    """3 x 3 Niete, Licht oben links (wie die HUD-Nieten, nur Silberstufen)."""
    s = SILBER
    pat = [[s[5], s[4], s[2]], [s[4], s[3], s[1]], [s[2], s[1], s[0]]]
    for j in range(3):
        for i in range(3):
            px(c, cx - 1 + i, cy - 1 + j, pat[j][i])

def edelstein(c, cx, cy, r, bezel, farben, spec=True):
    dk, mi, hi, sp = farben
    for dy in range(-r, r + 1):
        for dx in range(-r, r + 1):
            d = abs(dx) + abs(dy)
            if d > r:
                continue
            if d == r:
                col = DUNKEL
            elif bezel and d == r - 1:
                col = GOLD[7] if (dx + dy) < 0 else (GOLD[5] if dx - dy <= 0 else GOLD[3])
                if dy > 0 and dx >= 0:
                    col = GOLD[3]
            else:
                col = hi if (dx + dy) < 0 and (dx <= 0 and dy <= 0) else (dk if (dx + dy) > 0 else mi)
                if (dx + dy) == 0:
                    col = mi
            px(c, cx + dx, cy + dy, col)
    if spec:
        k = r - (3 if bezel else 2)
        px(c, cx - max(k, 0), cy - max(k, 0), sp)

def gem_farben(t):
    r = TIERS[t]["ramp"]
    return (r[1], r[2], r[3], r[4])

def verlauf_punkte(c, x, y, w, h, col_a, col_b):
    """Geraster-Verlauf (Bayer 4 x 4), von col_a oben nach col_b unten; harte Pixel (Regel 20)."""
    B = [[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]
    for j in range(h):
        t = j / max(h - 1, 1)
        for i in range(w):
            px(c, x + i, y + j, col_b if B[j % 4][i % 4] / 16 < t else col_a)

