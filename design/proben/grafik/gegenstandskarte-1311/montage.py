"""Probestueck #1311: Gegenstandskarte (links) und Stat-Tafel (rechts) fuers HUD, drei Varianten A, B, C.

Aufruf (Blender dient nur als Python mit numpy und PNG-Lesen/-Schreiben; nichts wird installiert):  (Runde 2: am Ende zusaetzlich "r2" anhaengen)
  "D:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python montage.py -- <Ausgabeordner>

Alles wird in Pixeln des 854 x 480 grossen Spielbilds gezeichnet (wie das HUD; Schrift "Kapitell" aus assets/fonts) und dann
mit Punktfilter auf 1920 x 1080 hochgerechnet (Faktor 2,248, wie das Spiel sein Bild aufs Fenster legt).
Grundbilder: design/proben/grafik/hud-im-spiel/ruhe-854.png und boss-854.png (echte Spielbilder mit HUD).
Werte: assets/balance.json (blade, huntersAxe, items, boons), Stats-Zeilen aus CharacterSheet.cs, Namen aus Items.cs/Weapons.cs.
"""
import sys, os, json
import numpy as np
import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", "..", "..", ".."))
argv = sys.argv[sys.argv.index("--") + 1:]
OUT = argv[0] if argv and argv[0] != "r2" else os.path.join(HERE, "bilder")
os.makedirs(OUT, exist_ok=True)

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

def base(name):
    a = load(os.path.join(REPO, "design", "proben", "grafik", "hud-im-spiel", name + "-854.png"))
    a[..., 3] = 255
    return a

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

FONT = json.load(open(os.path.join(REPO, "assets", "fonts", "kapitell.json"), encoding="utf-8"))
ATLAS = load(os.path.join(REPO, "assets", "fonts", "kapitell.png"))
GLYPH = {g["char"]: g for g in FONT["glyphs"]}
LH = FONT["lineHeight"]
GLYPH["\u00b0"] = dict(char="\u00b0", w=3, special="deg")   # Gradzeichen fehlt in der Schrift: 3 x 3 Ring (Vorschlag)

def glyph_w(ch): return 3 if ch == " " else GLYPH[ch]["w"]

def text_width(s, k=1):
    return sum((glyph_w(ch) if ch == " " else GLYPH[ch]["w"]) + (0 if ch == " " else 1) for ch in s if ch == " " or ch in GLYPH) * k - k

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
PARTS = {p["name"]: p for p in json.load(open(os.path.join(REPO, "assets", "hud", "hud_parts.json"), encoding="utf-8"))["parts"]}
PARTS_IMG = load(os.path.join(REPO, "assets", "hud", "hud_parts.png"))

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

# ------------------------------------------------------------------ Inhalte (aus Code und balance.json)
# Waffe: Hunting Axe (Royal -> Epic) gegen die getragene Silver Blade. Werte: balance.json "huntersAxe" und "blade".
WAFFE = dict(
    art="weapon", name="Hunting Axe", tier="Epic", hand="Melee", icon="icon_axe", icon_k=2, vs="Silver Blade",
    zeilen=[("Damage", "80", "+40", "up"), ("Swing", "0.8s", "+0.4s", "down"), ("Reach", "2.5m", "", "eq"), ("Arc", "150\u00b0", "+60\u00b0", "up")],
    text="Slow, wide and heavy. It cleaves through whole groups.")
# Gegenstand: Hunter's Eye (Royal -> Epic), Wert aus balance.json items.huntersEyeHeadshot = 0.5
ITEM = dict(
    art="item", name="Hunter's Eye", tier="Epic", hand="Item", icon="icon_eye", icon_k=3, vs=None,
    zeilen=[("Headshots", "+50%", "", "")],
    text="Headshots deal 50% more damage. Passive, for the whole run.")
# Stat-Tafel: Zeilen aus CharacterSheet.Stats, Werte eines Jaegers Stufe 4 mit je einer Segens-Wahl (Health x2, Damage, Stamina, Experience)
STATS = [("Level", "4", None), ("Health", "110 / 110", None), ("Stamina", "5 / 5", None), ("Stamina regen", "105 %", None),
         ("Melee", "42", "icon_blade"), ("Ranged", "37", "icon_pistol"), ("Speed", "6 m/s", None), ("Experience", "102.5 %", None)]
BOONS = [("Vitality x2", "+10"), ("Strength x1", "+5 %"), ("Stamina x1", "+5 %"), ("Wisdom x1", "+2.5 %")]

def tierword(d): return f"{d['tier']} {d['hand'].lower() if d['art'] == 'weapon' else 'item'}" if d["art"] == "weapon" else f"{d['tier']} item"

# ------------------------------------------------------------------ Variante A: Silberfassung im Stil des HUD
def karte_A(c, x, y, d, W=148):
    t = TIERS[d["tier"]]["ramp"]
    pad = 6
    vergleich = d["vs"] is not None
    desc = wrap(d["text"], W - 2 * pad - 2)
    H = 3 + 4 + 32 + 4 + (10 if vergleich else 0) + len(d["zeilen"]) * 11 + 4 + len(desc) * 9 + 3 + 9 + 4 + 3
    m = maske(W, H, 0, 2)
    rahmen(c, x, y, m, t, 3)
    # Silberkante aussen (1 px) und Nieten in den Ecken
    for (cx_, cy_) in ((x + 5, y + 5), (x + W - 6, y + 5), (x + 5, y + H - 6), (x + W - 6, y + H - 6)):
        niete(c, cx_, cy_)
    ty = y + 3 + 4
    # Kopf: Bildplatte links, Name und Art rechts
    pw, ph = 50, 32
    rect(c, x + pad, ty, pw, ph, SCHATTEN)
    rect(c, x + pad + 1, ty + 1, pw - 2, ph - 2, TEILER if False else (30, 24, 34))
    hline(c, x + pad + 1, ty + ph - 2, pw - 2, t[0]); hline(c, x + pad + 1, ty + 1, pw - 2, SILBER[1])
    iw, ih = icon_size(d["icon"], d["icon_k"])
    icon(c, d["icon"], x + pad + (pw - iw) // 2, ty + (ph - ih) // 2 + 1, d["icon_k"])
    nx = x + pad + pw + 5
    nm = d["name"]
    k = 1
    text(c, nm, nx, ty + 2, t[3], k)
    text(c, tierword(d), nx, ty + 13, t[2] if False else t[3] if False else SECOND)
    # kleine Stufenmarke: Raute in Stufenfarbe vor der Art
    text(c, "", nx, ty + 13, SECOND)
    rect(c, nx, ty + 25, 8, 3, t[2]); hline(c, nx, ty + 25, 8, t[3]); hline(c, nx, ty + 27, 8, t[1])
    text(c, d["tier"].upper() if False else "", nx + 11, ty + 24, t[3])
    y2 = ty + ph + 4
    hline(c, x + pad, y2 - 2, W - 2 * pad, TEILER)
    if vergleich:
        text_r(c, "vs " + d["vs"], x + W - pad, y2, MUTED, 1, False)
        y2 += 10
    for (lab, val, dl, zs) in d["zeilen"]:
        text(c, lab, x + pad, y2, SECOND)
        if vergleich:
            text_r(c, val, x + W - pad - 36, y2, MAIN)
            delta(c, x + W - pad, y2, dl, zs)
        else:
            text_r(c, val, x + W - pad, y2, t[4])
        y2 += 11
    y2 += 1
    hline(c, x + pad, y2 - 2, W - 2 * pad, TEILER)
    for ln in desc:
        text(c, ln, x + pad, y2 + 1, SECOND if False else (170, 172, 139))
        y2 += 9
    y2 += 3
    text(c, "[F]", x + pad, y2, GOLD[7]); text(c, "Take", x + pad + 17, y2, MAIN)
    return W, H

def tafel_A(c, xr, y, boons=False, W=124):
    t = SILBER[:]
    ramp = [SILBER[0], SILBER[1], SILBER[2], SILBER[3], SILBER[5]]
    pad = 6
    H = 3 + 4 + 12 + len(STATS) * 11 + 4 + 3 + (6 + len(BOONS) * 10 if boons else 0)
    x = xr - W
    m = maske(W, H, 0, 2)
    rahmen(c, x, y, m, ramp, 3)
    for (cx_, cy_) in ((x + 5, y + 5), (x + W - 6, y + 5), (x + 5, y + H - 6), (x + W - 6, y + H - 6)):
        niete(c, cx_, cy_)
    ty = y + 7
    text_m(c, "STATS", x + W // 2, ty, MAIN)
    hline(c, x + pad, ty + 9, W - 2 * pad, TEILER)
    ty += 13
    for lab, val, ic in STATS:
        text(c, lab, x + pad, ty, SECOND)
        vr = x + W - pad
        if ic:
            iw, ih = icon_size(ic)
            text_r(c, val, vr, ty, MAIN)
            icon(c, ic, vr - text_width(val) - 4 - iw, ty + 1, 1)
            # Symbol statt Wortlaut; Beschriftung bleibt klein
        else:
            text_r(c, val, vr, ty, MAIN)
        ty += 11
    if boons:
        hline(c, x + pad, ty, W - 2 * pad, TEILER)
        ty += 4
        for lab, val in BOONS:
            text(c, lab, x + pad, ty, MUTED); text_r(c, val, x + W - pad, ty, GOLD[7]); ty += 10
    return W, H

# ------------------------------------------------------------------ Variante B: Gotisch, passend zum Lebensbalken B (Spitzen, Goldfassung, haengender Stein)
def karte_B(c, x, y, d, W=146):
    t = TIERS[d["tier"]]["ramp"]
    pad = 8
    vergleich = d["vs"] is not None
    desc = wrap(d["text"], W - 2 * pad - 2)
    GI = 12
    H = GI + 3 + 5 + 8 + 4 + 28 + 5 + (9 if vergleich else 0) + len(d["zeilen"]) * 10 + 4 + len(desc) * 9 + 24
    m = maske(W, H, GI, 1)
    rahmen(c, x, y, m, t, 2)
    # Goldfassung innen (1 px Linie), folgt der Form
    inner = erode(erode(erode(m)))
    ring = inner & ~erode(inner)
    for j in range(H):
        for i in range(W):
            if ring[j, i]:
                ob = (j == 0) or not inner[j - 1, i]
                li = (i == 0) or not inner[j, i - 1]
                px(c, x + i, y + j, GOLD[6] if (li or (ob and i < W / 2)) else GOLD[3])
    # Giebelspitze: kleine Fiale mit Stein
    cxm = x + W // 2
    for k in range(4):
        px(c, cxm, y - 1 - k, GOLD[7] if k == 3 else GOLD[5]); px(c, cxm + 1, y - 1 - k, GOLD[3]); px(c, cxm - 1, y - 1 - k, GOLD[6] if k < 3 else DUNKEL)
    px(c, cxm, y - 5, GOLD[8])
    ty = y + GI + 6
    text_m(c, d["name"], cxm, ty, t[3])
    ty += 10
    text_m(c, tierword(d), cxm, ty, SECOND)
    ty += 11
    # Zierlinie mit Raute
    hline(c, x + pad, ty + 2, W // 2 - pad - 4, GOLD[3]); hline(c, cxm + 5, ty + 2, W // 2 - pad - 4, GOLD[3])
    for (dx, dy) in ((0, 0), (-1, 0), (1, 0), (0, -1), (0, 1)):
        px(c, cxm + dx, ty + 2 + dy, GOLD[6] if (dx, dy) != (0, 0) else GOLD[8])
    ty += 7
    iw, ih = icon_size(d["icon"], d["icon_k"])
    # Bildfeld: dunkel, mit Stufenfarben-Schein (Verlauf)
    fw, fh = W - 2 * pad - 20, 26
    verlauf_punkte(c, x + pad + 10, ty, fw, fh, (30, 24, 34), t[0])
    rect(c, x + pad + 10, ty, fw, 1, GOLD[3]); rect(c, x + pad + 10, ty + fh - 1, fw, 1, GOLD[2])
    icon(c, d["icon"], cxm - iw // 2, ty + (fh - ih) // 2, d["icon_k"])
    ty += fh + 5
    if vergleich:
        text_r(c, "vs " + d["vs"], x + W - pad, ty - 1, MUTED, 1, False)
        ty += 9
    for (lab, val, dl, zs) in d["zeilen"]:
        text(c, lab, x + pad, ty, SECOND)
        # Punktlinie
        lw = text_width(lab)
        vw = text_width(val)
        endx = x + W - pad - (36 if vergleich else 0) - vw - 3
        for xx in range(x + pad + lw + 3, endx, 3):
            px(c, xx, ty + 6, GOLD[2])
        if vergleich:
            text_r(c, val, x + W - pad - 36, ty, MAIN)
            delta(c, x + W - pad, ty, dl, zs)
        else:
            text_r(c, val, x + W - pad, ty, t[4])
        ty += 10
    ty += 2
    for ln in desc:
        text(c, ln, x + pad, ty, (170, 172, 139))
        ty += 9
    # haengender Stein unten, Fluegel in Gold (wie Lebensbalken B)
    gy = y + H - 1
    for dx in (-1, 1):
        for k in range(1, 5):
            px(c, cxm + dx * (4 + k), gy, GOLD[7] if k == 1 else GOLD[5])
    edelstein(c, cxm, gy + 1, 4, True, gem_farben(d["tier"]))
    text(c, "[F]", x + pad, y + H - 11, GOLD[7]); text_r(c, "Take", x + W - pad, y + H - 11, MAIN)
    return W, H + 6

def tafel_B(c, xr, y, boons=False, W=128, title="THE HUNTER"):
    ramp = [SILBER[0], SILBER[1], SILBER[2], SILBER[3], SILBER[5]]
    pad = 8
    GI = 10
    H = GI + 3 + 13 + len(STATS) * 10 + 6 + (8 + len(BOONS) * 10 if boons else 0) + 6
    x = xr - W
    m = maske(W, H, GI, 1)
    rahmen(c, x, y, m, ramp, 2)
    inner = erode(erode(erode(m)))
    ring = inner & ~erode(inner)
    for j in range(H):
        for i in range(W):
            if ring[j, i]:
                ob = (j == 0) or not inner[j - 1, i]
                li = (i == 0) or not inner[j, i - 1]
                px(c, x + i, y + j, GOLD[6] if (li or (ob and i < W / 2)) else GOLD[3])
    cxm = x + W // 2
    for k in range(4):
        px(c, cxm, y - 1 - k, GOLD[7] if k == 3 else GOLD[5]); px(c, cxm + 1, y - 1 - k, GOLD[3]); px(c, cxm - 1, y - 1 - k, GOLD[6] if k < 3 else DUNKEL)
    px(c, cxm, y - 5, GOLD[8])
    ty = y + GI + 5
    text_m(c, title, cxm, ty, MAIN)
    ty += 9
    hline(c, x + pad, ty + 1, W // 2 - pad - 4, GOLD[3]); hline(c, cxm + 5, ty + 1, W // 2 - pad - 4, GOLD[3])
    for (dx, dy) in ((0, 0), (-1, 0), (1, 0), (0, -1), (0, 1)):
        px(c, cxm + dx, ty + 1 + dy, GOLD[6] if (dx, dy) != (0, 0) else GOLD[8])
    ty += 5
    for lab, val, ic in STATS:
        text(c, lab, x + pad, ty, SECOND)
        vr = x + W - pad
        text_r(c, val, vr, ty, MAIN)
        lw = text_width(lab); vw = text_width(val) + (iconw(ic) + 3 if ic else 0)
        for xx in range(x + pad + lw + 3, vr - vw - 3, 3):
            px(c, xx, ty + 6, GOLD[2])
        if ic:
            icon(c, ic, vr - text_width(val) - 3 - icon_size(ic)[0], ty + 1, 1)
        ty += 10
    if boons:
        ty += 1
        hline(c, x + pad, ty, W - 2 * pad, GOLD[3]); ty += 4
        for lab, val in BOONS:
            text(c, lab, x + pad, ty, MUTED); text_r(c, val, x + W - pad, ty, GOLD[7]); ty += 10
    # Stein unten (Silber/neutral)
    gy = y + H - 1
    edelstein(c, cxm, gy + 1, 3, True, (SILBER[1], SILBER[2], SILBER[4], SILBER[5]), True)
    return W, H + 5

def iconw(ic): return icon_size(ic)[0] if ic else 0

# ------------------------------------------------------------------ Variante C: Sammelkarte (hochformat, Bildfenster, Wert-Kacheln)
def karte_C(c, x, y, d, W=116):
    t = TIERS[d["tier"]]["ramp"]
    pad = 5
    vergleich = d["vs"] is not None
    desc = wrap(d["text"], W - 2 * pad - 2)
    nz = len(d["zeilen"])
    rows = (nz + 1) // 2 if vergleich else 1
    tile_h = 22 if vergleich else 14
    H = 4 + 5 + 44 + 2 + 12 + 4 + rows * (tile_h + 2) + 2 + len(desc) * 9 + 14 + 4
    m = maske(W, H, 0, 3)
    rahmen(c, x, y, m, t, 4)
    # Ecken: helle Eckquadrate in der Stufenfarbe
    for (ex, ey) in ((x, y), (x + W - 6, y), (x, y + H - 6), (x + W - 6, y + H - 6)):
        pass
    for (cx_, cy_) in ((x + 3, y + 3), (x + W - 4, y + 3), (x + 3, y + H - 4), (x + W - 4, y + H - 4)):
        px(c, cx_, cy_, t[4])
    # silberne Innenlinie
    ix, iy, iw_, ih_ = x + 5, y + 5, W - 10, H - 10
    hline(c, ix, iy, iw_, SILBER[2]); hline(c, ix, iy + ih_ - 1, iw_, SILBER[0])
    vline(c, ix, iy, ih_, SILBER[2]); vline(c, ix + iw_ - 1, iy, ih_, SILBER[0])
    # Bildfenster
    wx, wy, ww, wh = x + pad + 2, y + pad + 2, W - 2 * pad - 4, 44
    verlauf_punkte(c, wx, wy, ww, wh, t[1], (20, 14, 24))
    # kleine Funken (Stufenfarbe) im Fenster
    for (sx, sy) in ((6, 6), (ww - 9, 10), (12, wh - 8), (ww - 16, wh - 12), (ww // 2 + 18, 5)):
        px(c, wx + sx, wy + sy, t[4]); px(c, wx + sx + 1, wy + sy, t[3]); px(c, wx + sx, wy + sy + 1, t[3])
    iw, ih = icon_size(d["icon"], d["icon_k"] + (1 if d["art"] == "weapon" else 0))
    icon(c, d["icon"], wx + (ww - iw) // 2, wy + (wh - ih) // 2, d["icon_k"] + (1 if d["art"] == "weapon" else 0))
    hline(c, wx - 1, wy - 1, ww + 2, SCHATTEN); hline(c, wx - 1, wy + wh, ww + 2, SCHATTEN)
    vline(c, wx - 1, wy - 1, wh + 2, SCHATTEN); vline(c, wx + ww, wy - 1, wh + 2, SCHATTEN)
    # Namensband (Stufenfarbe, dunkler Text auf mittlerem Grund waere zu leise: dunkler Streifen mit heller Schrift)
    by = wy + wh + 2
    rect(c, wx - 1, by, ww + 2, 12, t[0])
    hline(c, wx - 1, by, ww + 2, t[3]); hline(c, wx - 1, by + 11, ww + 2, SCHATTEN)
    text_m(c, d["name"], x + W // 2, by + 2, MAIN)
    # Art-Zeile (Stufe in Farbe)
    ty = by + 14
    text_m(c, tierword(d), x + W // 2, ty - 1, t[3], 1, True)
    ty += 8
    if vergleich:
        tw_ = (ww - 2) // 2
        for n, (lab, val, dl, zs) in enumerate(d["zeilen"]):
            tx = wx + (n % 2) * (tw_ + 2)
            tyy = ty + (n // 2) * (tile_h + 2)
            rect(c, tx, tyy, tw_, tile_h, (30, 24, 34)); hline(c, tx, tyy, tw_, SILBER[1]); hline(c, tx, tyy + tile_h - 1, tw_, SCHATTEN)
            text(c, lab, tx + 3, tyy + 3, MUTED, 1, False)
            text(c, val, tx + 3, tyy + 11, MAIN, 1)
            col = {"up": BESSER, "down": SCHLECHTER, "eq": GLEICH}[zs]
            if zs == "eq":
                gleich(c, tx + tw_ - 8, tyy + 5, col)
            else:
                dreieck(c, tx + tw_ - 8, tyy + 3, zs == "up", col)
                text_r(c, dl, tx + tw_ - 3, tyy + 11, col, 1, False)
        ty += rows * (tile_h + 2)
    else:
        for (lab, val, dl, zs) in d["zeilen"]:
            rect(c, wx, ty, ww, tile_h, (30, 24, 34)); hline(c, wx, ty, ww, SILBER[1]); hline(c, wx, ty + tile_h - 1, ww, SCHATTEN)
            text(c, lab, wx + 4, ty + 4, SECOND)
            text_r(c, val, wx + ww - 4, ty + 4, t[4])
        ty += tile_h + 2
    ty += 2
    for ln in desc:
        text(c, ln, x + pad + 2, ty, (170, 172, 139))
        ty += 9
    text_m(c, "[F] Take", x + W // 2, ty + 1, GOLD[7] if False else SECOND)
    return W, H

def tafel_C(c, xr, y, boons=False, W=120):
    ramp = [SILBER[0], SILBER[1], SILBER[2], SILBER[3], SILBER[5]]
    pad = 5
    tw_ = (W - 2 * pad - 2 - 2) // 2
    rows = (len(STATS) + 1) // 2
    th = 28
    H = 4 + 5 + 11 + rows * (th + 2) + 4 + (len(BOONS) * 9 + 6 if boons else 0)
    x = xr - W
    m = maske(W, H, 0, 3)
    rahmen(c, x, y, m, ramp, 4)
    for (cx_, cy_) in ((x + 3, y + 3), (x + W - 4, y + 3), (x + 3, y + H - 4), (x + W - 4, y + H - 4)):
        px(c, cx_, cy_, SILBER[5])
    ty = y + 8
    text_m(c, "STATS", x + W // 2, ty, MAIN)
    ty += 10
    short = {"Stamina regen": "Regen", "Experience": "XP"}
    for n, (lab, val, ic) in enumerate(STATS):
        tx = x + pad + 2 + (n % 2) * (tw_ + 2)
        tyy = ty + (n // 2) * (th + 2)
        rect(c, tx, tyy, tw_, th, (30, 24, 34)); hline(c, tx, tyy, tw_, SILBER[1]); hline(c, tx, tyy + th - 1, tw_, SCHATTEN)
        text(c, short.get(lab, lab), tx + 3, tyy + 3, MUTED, 1, False)
        if ic:
            icon(c, ic, tx + tw_ - 3 - icon_size(ic)[0], tyy + th - 11, 1)
        vv = val.replace(" / ", "/").replace(" m/s", "").replace(" %", "%")
        k = 2 if text_width(vv, 2) <= tw_ - 6 else 1
        text(c, vv, tx + 3, tyy + (15 if k == 1 else 12), MAIN, k)
    ty += rows * (th + 2) + 2
    if boons:
        hline(c, x + pad + 2, ty, W - 2 * pad - 4, TEILER); ty += 3
        for lab, val in BOONS:
            text(c, lab, x + pad + 3, ty, MUTED); text_r(c, val, x + W - pad - 3, ty, GOLD[7]); ty += 9
    return W, H

# ------------------------------------------------------------------ Runde 2: Karte C mit Zeilenliste, Tafel C1 (C-Rahmen, B-Liste), C2 (B-Tafel)
def zeile_punkte(c, x0, xr, y, lab, wert_x, col_val, lab_col=SECOND, extra_w=0):
    lw = text_width(lab)
    for xx in range(x0 + lw + 3, wert_x - extra_w - 3, 3):
        px(c, xx, y + 6, SILBER[1])

def karte_C2(c, x, y, d, W=140):
    t = TIERS[d["tier"]]["ramp"]
    pad = 5
    vergleich = d["vs"] is not None
    inw = W - 2 * pad - 4
    nl = wrap(d["name"], inw - 4)
    desc = wrap(d["text"], inw)
    bandh = 3 + 9 * len(nl)
    nz = len(d["zeilen"])
    H = 4 + 5 + 44 + 2 + bandh + 2 + 9 + 3 + (9 if vergleich else 0) + nz * 10 + 3 + len(desc) * 9 + 14 + 4
    m = maske(W, H, 0, 3)
    rahmen(c, x, y, m, t, 4)
    for (cx_, cy_) in ((x + 3, y + 3), (x + W - 4, y + 3), (x + 3, y + H - 4), (x + W - 4, y + H - 4)):
        px(c, cx_, cy_, t[4])
    ix, iy, iw_, ih_ = x + 5, y + 5, W - 10, H - 10
    hline(c, ix, iy, iw_, SILBER[2]); hline(c, ix, iy + ih_ - 1, iw_, SILBER[0])
    vline(c, ix, iy, ih_, SILBER[2]); vline(c, ix + iw_ - 1, iy, ih_, SILBER[0])
    wx, wy, ww, wh = x + pad + 2, y + pad + 2, inw, 44
    verlauf_punkte(c, wx, wy, ww, wh, t[1], (20, 14, 24))
    for (sx, sy) in ((6, 6), (ww - 9, 10), (12, wh - 8), (ww - 16, wh - 12), (ww // 2 + 18, 5)):
        px(c, wx + sx, wy + sy, t[4]); px(c, wx + sx + 1, wy + sy, t[3]); px(c, wx + sx, wy + sy + 1, t[3])
    k = d["icon_k"] + (1 if d["art"] == "weapon" else 0)
    iw, ih = icon_size(d["icon"], k)
    icon(c, d["icon"], wx + (ww - iw) // 2, wy + (wh - ih) // 2, k)
    hline(c, wx - 1, wy - 1, ww + 2, SCHATTEN); hline(c, wx - 1, wy + wh, ww + 2, SCHATTEN)
    vline(c, wx - 1, wy - 1, wh + 2, SCHATTEN); vline(c, wx + ww, wy - 1, wh + 2, SCHATTEN)
    by = wy + wh + 2
    rect(c, wx - 1, by, ww + 2, bandh, t[0])
    hline(c, wx - 1, by, ww + 2, t[3]); hline(c, wx - 1, by + bandh - 1, ww + 2, SCHATTEN)
    for n, ln in enumerate(nl):
        text_m(c, ln, x + W // 2, by + 2 + 9 * n, MAIN)
    ty = by + bandh + 2
    text_m(c, tierword(d), x + W // 2, ty, t[3])
    ty += 12
    xl, xrr = wx + 1, wx + ww - 1
    if vergleich:
        text_r(c, "vs " + d["vs"], xrr, ty - 1, MUTED, 1, False)
        ty += 9
    for (lab, val, dl, zs) in d["zeilen"]:
        text(c, lab, xl, ty, SECOND)
        vx = xrr - (38 if vergleich else 0)
        vw = text_width(val)
        for xx in range(xl + text_width(lab) + 3, vx - vw - 3, 3):
            px(c, xx, ty + 6, SILBER[1])
        if vergleich:
            text_r(c, val, vx, ty, MAIN)
            delta(c, xrr, ty, dl, zs)
        else:
            text_r(c, val, xrr, ty, t[4])
        ty += 10
    ty += 3
    for ln in desc:
        text(c, ln, xl, ty, (170, 172, 139))
        ty += 9
    text_m(c, "[F] Take", x + W // 2, ty + 2, SECOND)
    return W, H

def tafel_C1(c, xr, y, boons=True, W=128):
    ramp = [SILBER[0], SILBER[1], SILBER[2], SILBER[3], SILBER[5]]
    pad = 5
    xl_off = pad + 3
    H = 4 + 5 + 14 + len(STATS) * 10 + 4 + (4 + len(BOONS) * 10 if boons else 0) + 6
    x = xr - W
    m = maske(W, H, 0, 3)
    rahmen(c, x, y, m, ramp, 4)
    for (cx_, cy_) in ((x + 3, y + 3), (x + W - 4, y + 3), (x + 3, y + H - 4), (x + W - 4, y + H - 4)):
        px(c, cx_, cy_, SILBER[5])
    ix, iy, iw_, ih_ = x + 5, y + 5, W - 10, H - 10
    hline(c, ix, iy, iw_, SILBER[2]); hline(c, ix, iy + ih_ - 1, iw_, SILBER[0])
    vline(c, ix, iy, ih_, SILBER[2]); vline(c, ix + iw_ - 1, iy, ih_, SILBER[0])
    xl, vr = x + xl_off, x + W - xl_off
    ty = y + 9
    text_m(c, "STATS", x + W // 2, ty, MAIN)
    ty += 9
    hline(c, xl, ty + 1, W // 2 - xl_off - 4, GOLD[3]); hline(c, x + W // 2 + 5, ty + 1, W // 2 - xl_off - 4, GOLD[3])
    for (dx, dy) in ((0, 0), (-1, 0), (1, 0), (0, -1), (0, 1)):
        px(c, x + W // 2 + dx, ty + 1 + dy, GOLD[6] if (dx, dy) != (0, 0) else GOLD[8])
    ty += 5
    for lab, val, ic in STATS:
        text(c, lab, xl, ty, SECOND)
        text_r(c, val, vr, ty, MAIN)
        vw = text_width(val) + (iconw(ic) + 3 if ic else 0)
        for xx in range(xl + text_width(lab) + 3, vr - vw - 3, 3):
            px(c, xx, ty + 6, SILBER[1])
        if ic:
            icon(c, ic, vr - text_width(val) - 3 - icon_size(ic)[0], ty + 1, 1)
        ty += 10
    if boons:
        ty += 1
        hline(c, xl, ty, vr - xl, GOLD[3]); ty += 4
        for lab, val in BOONS:
            text(c, lab, xl, ty, MUTED); text_r(c, val, vr, ty, GOLD[7]); ty += 10
    return W, H

def tafel_C2(c, xr, y, boons=True):
    return tafel_B(c, xr, y, True, 128, "STATS")

LANG = dict(WAFFE, name="Executioner's Greataxe of the Pale Vigil", tier="Legendary",
            text="Forged for a hangman who never missed. Slow, wide and heavy, it cleaves through whole groups and leaves nothing standing behind the swing.")

def montage_r2(tf, basis, d, tier=None):
    c = basis.copy()
    d = dict(d)
    if tier: d["tier"] = tier
    kw, kh = karte_C2(c, RAND, TOP, d)
    tw, th = tf(c, 854 - RAND, TOP, True)
    return c, (kw, kh), (tw, th)

def streifen_von(c, kh, th):
    links = c[TOP - 8:TOP + 215, 0:RAND + 150]
    rechts = c[TOP - 8:TOP + 215, 854 - RAND - 140:854]
    return np.concatenate([up(links, 3), np.full((223 * 3, 12, 4), 255, np.uint8), up(rechts, 3)], 1)

def base2(name, res):
    a = load(os.path.join(HERE, "basis", f"{name}-{res}.png"))
    a[..., 3] = 255
    return a

def comp1920(c, b854, name):
    """Echtes 1920er Foto (Spiel mit --window 1920x1080) als Grund; Karte und Tafel (auf dem 854er Raster gezeichnet) darueber, Punktfilter."""
    real = base2(name, 1920)
    m = (np.abs(c[..., :3].astype(int) - b854[..., :3].astype(int)).sum(2) > 0)
    cu, mu = hochrechnen(c), hochrechnen(m[..., None].astype(np.uint8))[..., 0] > 0
    out = real.copy()
    out[mu] = cu[mu]
    return out

BASENAME = {}

def runde2():
    ruhe, boss = base2("ruhe", 854), base2("boss", 854)
    BASENAME[id(ruhe)] = "ruhe"; BASENAME[id(boss)] = "boss"
    rep = []
    for v, tf in (("C1", tafel_C1), ("C2", tafel_C2)):
        for bn, bs, dd in (("ruhe-waffe", ruhe, WAFFE), ("boss-gegenstand", boss, ITEM)):
            c, kk, tt = montage_r2(tf, bs, dd)
            rep.append(f"r2 {v} {bn}: Karte {kk[0]}x{kk[1]}, Tafel {tt[0]}x{tt[1]}, verdeckt {verdeckt(c, bs):.1f} %")
            save(c, os.path.join(OUT, f"r2_{v}-{bn}-854.png"))
            save(comp1920(c, bs, BASENAME[id(bs)]), os.path.join(OUT, f"r2_{v}-{bn}-1920.png"))
    # Lang-Fall
    for v, tf in (("C1", tafel_C1), ("C2", tafel_C2)):
        c, kk, tt = montage_r2(tf, ruhe, LANG)
        rep.append(f"r2 {v} lang: Karte {kk[0]}x{kk[1]}, Tafel {tt[0]}x{tt[1]}, verdeckt {verdeckt(c, ruhe):.1f} %")
        save(c, os.path.join(OUT, f"r2_{v}-lang-854.png"))
        save(comp1920(c, ruhe, "ruhe"), os.path.join(OUT, f"r2_{v}-lang-1920.png"))
    # Uebersicht: C Runde 1, C1, C2
    zs = []
    c, kk, tt = montage("C", ruhe, WAFFE)
    zs.append(streifen_von(c, 0, 0))
    for tf in (tafel_C1, tafel_C2):
        c, kk, tt = montage_r2(tf, ruhe, WAFFE)
        zs.append(streifen_von(c, 0, 0))
    blatt = np.full((sum(s.shape[0] for s in zs) + 24, max(s.shape[1] for s in zs), 4), 255, np.uint8)
    yy = 0
    for s in zs:
        blatt[yy:yy + s.shape[0], :s.shape[1]] = s
        yy += s.shape[0] + 12
    save(blatt, os.path.join(OUT, "r2_uebersicht-C-C1-C2.png"))
    # Fuenf Stufen
    wand = ruhe[60:300, 20:210]
    for nm, dd in (("waffe", WAFFE), ("gegenstand", ITEM)):
        sp = []
        for t in ("Common", "Rare", "Epic", "Legendary", "Vampiric"):
            bg = wand.copy()
            karte_C2(bg, 25, 6, dict(dd, tier=t))
            sp.append(up(bg, 2))
        save(np.concatenate(sp, 1), os.path.join(OUT, f"r2_fuenf-stufen-{nm}.png"))
    open(os.path.join(OUT, "verdeckt.txt"), "a", encoding="utf-8").write("\n".join(rep) + "\n")
    print("\n".join(rep))

VAR = {"A": (karte_A, tafel_A, False), "B": (karte_B, tafel_B, True), "C": (karte_C, tafel_C, True)}

# ------------------------------------------------------------------ Montage
RAND = 6
TOP = 46

def montage(variant, basis, d, tier=None, boons=None):
    kf, tf, bo = VAR[variant]
    c = basis.copy()
    d = dict(d)
    if tier:
        d["tier"] = tier
    karte_w, karte_h = kf(c, RAND, TOP, d)
    tafel_w, tafel_h = tf(c, 854 - RAND, TOP, bo if boons is None else boons)
    return c, (karte_w, karte_h), (tafel_w, tafel_h)

def verdeckt(a, b):
    return float((np.abs(a[..., :3].astype(int) - b[..., :3].astype(int)).sum(2) > 0).mean() * 100)

def ausschnitt(a, x0, y0, x1, y1, k):
    return up(a[y0:y1, x0:x1], k)

if __name__ == "__main__" and "r2" in argv:
    runde2()
elif __name__ == "__main__":
    ruhe, boss = base("ruhe"), base("boss")
    report = []
    for v in "ABC":
        for (bn, bs, dd) in (("ruhe-waffe", ruhe, WAFFE), ("boss-gegenstand", boss, ITEM)):
            c, kk, tt = montage(v, bs, dd)
            pct = verdeckt(c, bs)
            report.append(f"{v} {bn}: Karte {kk[0]}x{kk[1]}, Tafel {tt[0]}x{tt[1]}, verdeckt {pct:.1f} %")
            save(c, os.path.join(OUT, f"{v}-{bn}-854.png"))
            save(hochrechnen(c), os.path.join(OUT, f"{v}-{bn}-1920.png"))
    # Uebersicht A/B/C: ruhe-waffe, 854 untereinander in 2-facher Groesse, nur linke und rechte Streifen nebeneinander
    streifen = []
    for v in "ABC":
        c, kk, tt = montage(v, ruhe, WAFFE)
        links = c[TOP - 8:TOP + 210, 0:RAND + 160]
        rechts = c[TOP - 8:TOP + 210, 854 - RAND - 140:854]
        streifen.append(np.concatenate([up(links, 3), np.full((218 * 3, 12, 4), 255, np.uint8), up(rechts, 3)], 1))
    breite = max(s.shape[1] for s in streifen)
    blatt = np.full((sum(s.shape[0] for s in streifen) + 12 * 2, breite, 4), 255, np.uint8)
    yy = 0
    for s in streifen:
        blatt[yy:yy + s.shape[0], :s.shape[1]] = s
        yy += s.shape[0] + 12
    save(blatt, os.path.join(OUT, "uebersicht-A-B-C.png"))
    # Gegenstands- und Waffenkarte, alle drei Varianten auf einem Blatt (nur Karten, 3-fach)
    # Fuenf Rahmenfarben: Variante B (Empfehlung) mit der Gegenstandskarte, auf dem Mauerbild
    wand = ruhe[60:300, 200:660]
    for v in "ABC":
        zeilen = []
        for t in ("Common", "Rare", "Epic", "Legendary", "Vampiric"):
            bg = np.tile(wand[:, :170], (1, 1, 1)).copy()
            bg = np.concatenate([wand[:, 20:190]], 1)
            kf = VAR[v][0]
            kopf = bg.copy()
            kf(kopf, 12, 14 + (6 if v == "B" else 0), dict(ITEM, tier=t))
            zeilen.append(up(kopf, 2))
        save(np.concatenate(zeilen, 1), os.path.join(OUT, f"{v}-fuenf-stufen-gegenstand.png"))
    # Waffenkarte mit Vergleich in allen fuenf Stufen
    for v in "ABC":
        zeilen = []
        for t in ("Common", "Rare", "Epic", "Legendary", "Vampiric"):
            bg = wand[:, 20:190].copy()
            VAR[v][0](bg, 12, 14 + (6 if v == "B" else 0), dict(WAFFE, tier=t))
            zeilen.append(up(bg, 2))
        save(np.concatenate(zeilen, 1), os.path.join(OUT, f"{v}-fuenf-stufen-waffe.png"))
    # Stat-Tafeln
    for v in "ABC":
        bg = np.concatenate([ruhe[40:300, 560:854]], 1).copy()
        VAR[v][1](bg, 294 - 6, 8, VAR[v][2])
        save(up(bg, 3), os.path.join(OUT, f"{v}-tafel.png"))
    open(os.path.join(OUT, "verdeckt.txt"), "w", encoding="utf-8").write("\n".join(report) + "\n")
    print("\n".join(report))
