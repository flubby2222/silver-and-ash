"""Probestueck #1308: Lebensbalken ueber Gegnern mit Klassen (Normal, Elite, Elite+), drei Varianten A, B, C.

Aufruf (Blender dient nur als Python mit numpy und PNG-Lesen/-Schreiben; nichts wird installiert):
  "D:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python montage.py -- <Fotoordner> <Ausgabeordner>

Fotoordner: je Szene ein Unterordner mit <szene>.png aus `--photo` (ghoul-4m, ghoul-10m, ghoul-strong-4m, ghoul-strong-10m,
crypt-warden-enemy-4m). Alles Weitere zeichnet dieses Skript in das 854 x 480 grosse Spielbild, in Pixeln des Spielbilds (wie
StatusView.DrawTimers die Zeit ueber dem Kopf), ausgegeben in doppelter Groesse (Punktfilter).

Die "dichten" Bilder sind Montagen: das Foto hat keine Szene mit drei Gegnern dicht an dicht; der Ghul wird per Unterschied zweier
Fotos ausgeschnitten und mehrfach, leicht versetzt, auf den leeren Teil der Halle gesetzt. Die Waffen liegen NICHT darueber.
"""
import sys, os, json
import numpy as np
import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", "..", "..", ".."))
argv = sys.argv[sys.argv.index("--") + 1:]
FOTOS, OUT = argv[0], argv[1]
os.makedirs(OUT, exist_ok=True)

# ------------------------------------------------------------------ Farben (Hauptpalette, Reihe und Stufe 1 bis 8)
def C(r, g, b): return (r, g, b)
GOLD = {1: C(38, 21, 13), 2: C(74, 44, 23), 3: C(111, 70, 31), 4: C(149, 100, 39), 5: C(188, 135, 45),
        6: C(214, 170, 64), 7: C(227, 202, 111), 8: C(238, 228, 160)}
BLUT = {1: C(27, 9, 15), 2: C(64, 17, 28), 3: C(105, 20, 34), 4: C(150, 20, 30), 5: C(175, 25, 35), 6: C(200, 30, 40),
        7: C(225, 58, 48), 8: C(231, 110, 85)}
EISEN = {1: C(20, 18, 28), 2: C(38, 36, 56), 3: C(55, 57, 84), 4: C(73, 83, 112), 5: C(92, 112, 140), 6: C(126, 144, 165),
         7: C(163, 175, 187), 8: C(198, 205, 210)}
STEIN = {1: C(16, 11, 20), 2: C(38, 34, 40), 3: C(45, 40, 47), 5: C(61, 52, 56)}
KNOCHEN = C(216, 210, 192)
DUNKEL = C(20, 14, 24)         # wie im HUD
SCHATTEN = C(10, 8, 12)        # wie StatusView.Shadow

# Edelsteine: (dunkel, mittel, hell, Glanzpunkt)
BLAU_PALETTE = (C(60, 75, 116), C(86, 107, 154), C(126, 145, 178), C(168, 181, 199))      # Reihe Stoff 5 bis 8
BLAU_SATT = (C(24, 48, 140), C(48, 96, 224), C(120, 168, 255), C(200, 224, 255))        # VORSCHLAG, nicht in der Palette
ORANGE = (C(150, 60, 16), C(224, 104, 24), C(250, 160, 48), C(252, 214, 128))            # VORSCHLAG, nicht in der Palette

# ------------------------------------------------------------------ PNG
def load(path):
    img = bpy.data.images.load(path)
    img.colorspace_settings.name = "Non-Color"
    w, h = img.size
    a = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)[::-1]
    bpy.data.images.remove(img)
    # Blender liefert linear; PNG ist sRGB ohne Farbverwaltung: Werte bleiben so, wie sie in der Datei stehen (Rohwerte)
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

def foto(name):
    a = load(os.path.join(FOTOS, name, name + ".png"))
    a[..., 3] = 255
    return a

def up(a, k=2):
    return np.repeat(np.repeat(a, k, 0), k, 1)

# ------------------------------------------------------------------ Zeichnen
def px(c, x, y, col):
    if 0 <= y < c.shape[0] and 0 <= x < c.shape[1]:
        c[y, x, :3] = col
        c[y, x, 3] = 255

def rect(c, x, y, w, h, col):
    for j in range(h):
        for i in range(w):
            px(c, x + i, y + j, col)

FONT = json.load(open(os.path.join(REPO, "assets", "fonts", "kapitell.json"), encoding="utf-8"))
ATLAS = load(os.path.join(REPO, "assets", "fonts", "kapitell.png"))
GLYPH = {g["char"]: g for g in FONT["glyphs"]}
LH = FONT["lineHeight"]

def text_width(s, k=1):
    return sum(GLYPH[ch]["w"] + 1 for ch in s if ch in GLYPH) * k - k

def text(c, s, x, y, col, k=1, shadow=True):
    """Kapitaell-Schrift wie PixelText: weiss deckend, eingefaerbt, Schatten +1/+1."""
    for sh in ((1, 1), (0, 0)) if shadow else ((0, 0),):
        cx = x
        for ch in s:
            g = GLYPH.get(ch)
            if not g:
                continue
            for j in range(LH):
                for i in range(g["w"]):
                    if ATLAS[g["y"] + j, g["x"] + i, 3] > 128 and ATLAS[g["y"] + j, g["x"] + i, 0] > 128:
                        for dj in range(k):
                            for di in range(k):
                                px(c, cx + i * k + di + sh[0] * k, y + j * k + dj + sh[1] * k, SCHATTEN if sh != (0, 0) else col)
            cx += (g["w"] + 1) * k
    return text_width(s, k)

def mask_shape(w, h, spitz):
    """Koerpermaske der Leiste: Rechteck oder an beiden Enden zugespitzt (Spitzbogen-Enden)."""
    m = np.zeros((h, w), bool)
    mid = h // 2
    for x in range(w):
        d = min(x, w - 1 - x)
        half = mid if not spitz else min(mid, d)
        m[mid - half:mid + half + 1, x] = True
    return m

def erode(m):
    p = np.pad(m, 1)
    return m & p[:-2, 1:-1] & p[2:, 1:-1] & p[1:-1, :-2] & p[1:-1, 2:]

def edelstein(c, cx, cy, r, bezel, farben, spec=True):
    """Raute mit Radius r um (cx, cy): aussen dunkle Kontur, optional goldene Fassung, innen Stein in drei Stufen."""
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
                col = hi if (dx + dy) < -0 and (dx <= 0 and dy <= 0) else (dk if (dx + dy) > 0 else mi)
                if (dx + dy) == 0:
                    col = mi
            px(c, cx + dx, cy + dy, col)
    if spec:
        k = r - (3 if bezel else 2)
        px(c, cx - max(k, 0) + (0 if bezel else 0), cy - max(k, 0), sp)

# ------------------------------------------------------------------ Leiste
STIL = {
    # Stil: Enden (spitz), Rahmenstaerke Elite, Edelstein (Radius, Fassung, Lage), Zahl-Lage
    "A": dict(spitz=False, gem="mitte", rg=4, bezel=False),
    "B": dict(spitz=True, gem="haengt", rg=4, bezel=True),
    "C": dict(spitz=False, gem="ecke", rg=3, bezel=False),
}
BLAU = {"A": BLAU_PALETTE, "B": BLAU_PALETTE, "C": BLAU_SATT}

def leiste(c, cx, bottom, klasse, stil, w, anteil, klein):
    """Zeichnet eine Leiste, Mitte cx, unterste Zeile des Rahmens 'bottom'. Gibt (oben, tiefste Zeile, links, rechts) zurueck.
    klein = Fernfassung (Edelstein-Radius 2 statt 3 bis 4)."""
    s = STIL[stil]
    elite = klasse in ("elite", "elite+")
    h = 7 if elite else 5
    top = bottom - h + 1
    x0 = cx - w // 2
    m = mask_shape(w, h, s["spitz"] and elite)
    inner1 = erode(m)
    inner2 = erode(inner1) if elite else inner1
    iw_rows = np.where(inner2.any(1))[0]
    # Fuellung
    cols = np.where(inner2.any(0))[0]
    cmin, cmax = cols.min(), cols.max()
    fillto = cmin + int(round((cmax - cmin + 1) * anteil))
    for y in range(h):
        for x in range(w):
            if not m[y, x]:
                continue
            gx, gy = x0 + x, top + y
            if not inner1[y, x]:
                px(c, gx, gy, GOLD[1] if elite else BLUT[1])
            elif elite and not inner2[y, x]:
                up_, dn, lf, rt = (not m[y - 1, x]) if y > 0 else True, False, False, False
                # Rahmen: oben hell, links hell, unten dunkel, rechts dunkel
                oben_aussen = (y - 1 < 0) or (not inner1[y - 1, x])
                unten_aussen = (y + 1 >= h) or (not inner1[y + 1, x])
                links_aussen = (x - 1 < 0) or (not inner1[y, x - 1])
                if oben_aussen and links_aussen: col = GOLD[8]
                elif oben_aussen: col = GOLD[7]
                elif links_aussen: col = GOLD[6]
                elif unten_aussen: col = GOLD[3]
                else: col = GOLD[4]
                px(c, gx, gy, col)
            else:
                rel_y = y - iw_rows.min()
                if x - cmin < fillto - cmin:
                    col = BLUT[7] if rel_y == 0 else BLUT[6]
                else:
                    col = STEIN[1] if rel_y == 0 else STEIN[2]
                px(c, gx, gy, col)
    # Teilstriche (Stil C): wie im HUD, dunkel ueber der Leiste
    if stil == "C":
        for q in (1, 2, 3):
            tx = cmin + int(round((cmax - cmin + 1) * q / 4))
            for y in iw_rows:
                px(c, x0 + tx, top + y, DUNKEL)
    # Normal im Stil B: duenner Eisenrahmen statt Kontur-Schwarz
    if stil == "B" and not elite:
        for y in range(h):
            for x in range(w):
                if m[y, x] and not inner1[y, x]:
                    px(c, x0 + x, top + y, EISEN[4] if y == 0 else EISEN[2])
    tiefste = bottom
    links, rechts = x0, x0 + w - 1
    oben = top
    if klasse == "elite+":
        if stil in ("A", "C"):
            for ex in (x0 + 1, x0 + w - 2):   # Fialen an beiden Enden
                for k in range(3):
                    px(c, ex, top - 1 - k, GOLD[6] if k < 2 else GOLD[8])
                px(c, ex - 1, top, GOLD[3]); px(c, ex + 1, top, GOLD[3])
            oben = top - 3
        else:
            for ex in (x0 + 4, x0 + w - 5):
                for k in range(2):
                    px(c, ex, top - 1 - k, GOLD[7] if k == 1 else GOLD[5])
            oben = top - 2
    if elite:
        farben = BLAU[stil] if klasse == "elite" else ORANGE
        gx = cx
        if klasse == "elite+" and stil == "B":
            r = 5 if not klein else 4
        else:
            r = s["rg"] if not klein else 2
            if stil == "B":
                r = 4 if not klein else 3
        bez = s["bezel"] and not klein or (s["bezel"] and klein and r >= 3)
        if s["gem"] == "mitte":
            cy = bottom - 1       # die obere Haelfte liegt im Rahmen und in der untersten Leistenzeile
        elif s["gem"] == "haengt":
            cy = bottom + r - 2
        else:  # Ecke: links, ueber die Ecke des unteren Rahmens
            gx = x0 + (3 if not klein else 2)
            cy = bottom - 1
        if klasse == "elite+" and stil == "B":
            for dx in (-1, 1):   # Fluegel der Fassung
                for k in range(1, 4):
                    px(c, gx + dx * (r + k), cy, GOLD[7] if k == 1 else GOLD[5])
                px(c, gx + dx * (r + 2), cy - 1, GOLD[6]); px(c, gx + dx * (r + 2), cy + 1, GOLD[3])
        edelstein(c, gx, cy, r, bez, farben)
        tiefste = cy + r
    return oben, tiefste, links, rechts

BREITE = {  # (4 m, 10 m)
    "normal": (40, 20), "elite": (48, 26), "elite+": (58, 32)}

def zahl(c, wert, x, y, krit=False, alt=0.0):
    s = str(wert)
    k = 2 if krit else 1
    col = GOLD[6] if krit else KNOCHEN
    if alt > 0.5:
        col = tuple(int(v * 0.65 + 25) for v in col)
    w = text_width(s, k)
    text(c, s, x - w // 2, y, col, k)

def gegner(c, stil, klasse, cx, kopf, anteil, fern, zahlen=(), timer=None, seite=None):
    """Setzt Leiste, Zeit und Zahlen ueber einen Kopf (kopf = oberste Zeile des Kopfs).
    Reihenfolge von unten: Kopf, 3 Pixel Luft, Leiste, Zeit, Zahlen (Stil A) / Zahlen neben der Leiste (B) / Zahlen auf Brusthoehe (C)."""
    w = BREITE[klasse][1 if fern else 0]
    s = STIL[stil]
    elite = klasse != "normal"
    # Leiste muss mit ihrer tiefsten Zeile 3 Pixel ueber dem Kopf enden
    drop = 0
    if elite:
        r = (4 if not fern else 3) if stil == "B" else ((4 if stil == "A" else 3) if not fern else 2)
        if klasse == "elite+" and stil == "B":
            r = 5 if not fern else 4
        drop = {"mitte": r - 1, "haengt": r + r - 2 - 0, "ecke": r - 1}[s["gem"]]
        drop = max(drop, 0)
    bottom = kopf - 3 - drop
    oben, tiefste, l, rr = leiste(c, cx, bottom, klasse, stil, w, anteil, fern)
    y = oben
    if timer:
        text(c, timer, cx - text_width(timer) // 2, y - LH, GOLD[7])
        y -= LH + 1
    for z in zahlen:
        wert, krit, alt = z
        if stil == "A":
            zahl(c, wert, cx + int(alt * 6 * (1 if wert % 2 else -1)), y - 9 - int(alt * 12) * 1 - (9 if krit else 0), krit, alt)
        elif stil == "B":
            zahl(c, wert, rr + 8 + int(alt * 8) + text_width(str(wert), 2 if krit else 1) // 2, oben - 2 - int(alt * 14) - (3 if krit else 0), krit, alt)
        else:
            sd = seite if seite is not None else (1 if wert % 2 else -1)
            zahl(c, wert, cx + sd * 34 + int(alt * 6) * sd, kopf + (28 if sd else 44) - int(alt * 14), krit, alt)
    return oben, tiefste, l, rr

# ------------------------------------------------------------------ Hintergruende
def ausschneiden(mit, ohne, box, schwelle=10, farbe=True):
    """Maske des Gegners im Rechteck box (x0, y0, x1, y1). Die Hintergruende zweier Fotos weichen von Bild zu Bild leicht ab
    (Licht), darum kein Unterschied-Bild: Ghul = gruenlicher als der Stein (g > r und g > b); Luecken (Augen, Zaehne) werden
    geschlossen. Mit farbe=False gilt das ganze Rechteck (10 m: der Ghul ist ein paar Pixel gross, der Grund gleichmaessig)."""
    x0, y0, x1, y1 = box
    a = mit[y0:y1, x0:x1, :3].astype(int)
    if not farbe:
        return np.ones(a.shape[:2], bool)
    d = (a[..., 1] >= a[..., 0] - 1) & (a[..., 1] > a[..., 2] + 2)
    for _ in range(3):  # schliessen
        p = np.pad(d, 1)
        d = d | (p[:-2, 1:-1] & p[2:, 1:-1]) | (p[1:-1, :-2] & p[1:-1, 2:])
    p = np.pad(d, 1)
    n = p[:-2, :-2].astype(int) + p[:-2, 1:-1] + p[:-2, 2:] + p[1:-1, :-2] + p[1:-1, 2:] + p[2:, :-2] + p[2:, 1:-1] + p[2:, 2:]
    return d & (n >= 3)

def einsetzen(bg, spr, m, box, ax, ay):
    x0, y0, x1, y1 = box
    ys, xs = np.where(m)
    for y, x in zip(ys, xs):
        px(bg, x0 + x + ax, y0 + y + ay, spr[y0 + y, x0 + x, :3])

G4, G10 = foto("ghoul-4m"), foto("ghoul-10m")
S4, S10 = foto("ghoul-strong-4m"), foto("ghoul-strong-10m")
W4 = foto("crypt-warden-enemy-4m")
BOX4 = (370, 200, 490, 312)
BOX10 = (412, 221, 442, 260)
M4 = ausschneiden(G4, S4, BOX4)
M10 = ausschneiden(G10, S10, BOX10, farbe=False)
ys, xs = np.where(M4); KOPF4 = BOX4[1] + ys.min(); MX4 = BOX4[0] + (xs.min() + xs.max()) // 2
ys, xs = np.where(M10); KOPF10 = BOX10[1] + ys.min(); MX10 = BOX10[0] + (xs.min() + xs.max()) // 2
save(up(np.dstack([M4*255]*3+[np.full(M4.shape,255)]).astype(np.uint8)), os.path.join(OUT, "maske4.png"))
print("Ghul 4 m: Kopf", KOPF4, "Mitte", MX4, " 10 m: Kopf", KOPF10, "Mitte", MX10, "Maske", M4.sum(), M10.sum())

def dicht4(stil):
    bg = S4.copy()
    # leerer Teil der Halle: die beiden Seitenghule stehen am Rand, wir setzen drei Ghule in die Mitte (Sicht auf Waffen frei bis ~ y 280)
    for gx, dy in ((498, -34), (420, -34), (459, -26)):   # hinten zuerst
        einsetzen(bg, G4, M4, BOX4, gx - MX4, dy)
    kopf = lambda dy: KOPF4 + dy
    # Reihenfolge der Leisten: hintere zuerst
    gegner(bg, stil, "normal", 498, kopf(-34), 0.45, False, zahlen=((18, False, 0.0),), seite=1)
    gegner(bg, stil, "normal", 420, kopf(-34), 0.8, False, zahlen=((7, False, 0.6), (31, False, 0.0)), seite=-1)
    gegner(bg, stil, "elite", 459, kopf(-26), 0.6, False, zahlen=((64, True, 0.0),), timer="2.0s", seite=0)
    return bg

def dicht10(stil):
    bg = S10.copy()
    for gx, dy in ((436, -1), (404, -1), (420, 3)):
        einsetzen(bg, G10, M10, BOX10, gx - MX10, dy)
    gegner(bg, stil, "normal", 436, KOPF10 - 1, 0.45, True, zahlen=((18, False, 0.0),), seite=1)
    gegner(bg, stil, "normal", 404, KOPF10 - 1, 0.8, True, zahlen=((31, False, 0.0),), seite=-1)
    gegner(bg, stil, "elite", 420, KOPF10 + 3, 0.6, True, zahlen=((64, True, 0.0),), timer="2.0s", seite=0)
    return bg

def zweier4(stil):
    bg = S4.copy()
    gegner(bg, stil, "normal", 91, 214, 0.65, False, zahlen=((23, False, 0.0), (9, False, 0.7)))
    gegner(bg, stil, "elite", 767, 188, 0.8, False, zahlen=((112, True, 0.0),), timer="3.0s")
    return bg

def warden4(stil):
    bg = W4.copy()
    gegner(bg, stil, "elite+", 424, 138, 0.9, False, zahlen=((47, False, 0.0), (210, True, 0.6)))
    return bg

def einzeln10(stil):
    bg = S10.copy()
    # beide Seitenghule des Fotos: der linke normal, der rechte Elite
    ys, xs = np.where(np.abs(S10[:, :, :3].astype(int) - G10[:, :, :3].astype(int)).sum(2) > 10)
    return bg

# Koepfe der Ghule in strong-10m bestimmen: Unterschied zu ghoul-10m reicht nicht, wir suchen sie per Hand (siehe unten)
HEAD10 = json.load(open(os.path.join(HERE, "koepfe10.json"))) if os.path.exists(os.path.join(HERE, "koepfe10.json")) else {"links": [290, 228], "rechts": [562, 217]}

def zweier10(stil):
    bg = S10.copy()
    gegner(bg, stil, "normal", HEAD10["links"][0], HEAD10["links"][1], 0.65, True, zahlen=((23, False, 0.0),))
    gegner(bg, stil, "elite", HEAD10["rechts"][0], HEAD10["rechts"][1], 0.8, True, zahlen=((112, True, 0.0),), timer="3.0s")
    return bg

# ------------------------------------------------------------------ Tafel
def tafel(stil):
    B = 10   # Vergroesserung
    H = 62; W = 3 * 100
    c = np.zeros((H * 2, W, 4), np.uint8); c[..., :3] = STEIN[3]; c[..., 3] = 255
    for r, fern in enumerate((False, True)):
        for i, kl in enumerate(("normal", "elite", "elite+")):
            cx = 50 + i * 100
            base = r * H
            # Kopf als dunkle Kuppe
            for dy in range(0, 8):
                hw = int((1 - ((dy - 8) / 8.0) ** 2) ** 0.5 * 7) if dy < 8 else 7
                rect(c, cx - hw, base + 50 + dy, hw * 2 + 1, 1, EISEN[3] if dy < 2 else (60, 72, 60))
            oben, tief, l, rr = gegner(c, stil, kl, cx, base + 50, 0.7, fern, zahlen=((38, False, 1.0), (112, True, 0.0)) if i == 1 else ((38, False, 0.0),), timer="2.0s" if i == 2 else None)
    out = up(c, B)
    return out

# ------------------------------------------------------------------ Ausgabe
def ausschnitt(a, x0, y0, x1, y1, k):
    return up(a[y0:y1, x0:x1], k)

zeilen = []
for stil in "ABC":
    z2, w4, d4, z10, d10 = zweier4(stil), warden4(stil), dicht4(stil), zweier10(stil), dicht10(stil)
    save(up(z2), os.path.join(OUT, f"{stil}-4m-normal-elite.png"))
    save(up(w4), os.path.join(OUT, f"{stil}-4m-elite-plus.png"))
    save(up(d4), os.path.join(OUT, f"{stil}-4m-dicht.png"))
    save(up(z10), os.path.join(OUT, f"{stil}-10m-normal-elite.png"))
    save(up(d10), os.path.join(OUT, f"{stil}-10m-dicht.png"))
    save(tafel(stil), os.path.join(OUT, f"{stil}-tafel.png"))
    teile = [ausschnitt(d4, 340, 140, 560, 250, 3), ausschnitt(w4, 354, 105, 494, 175, 3), ausschnitt(d10, 380, 190, 470, 270, 3)]
    hh = max(t.shape[0] for t in teile)
    zeilen.append(np.concatenate([np.pad(t, ((0, hh - t.shape[0]), (4, 4), (0, 0))) for t in teile], 1))
w = max(z.shape[1] for z in zeilen)
blatt = np.zeros((sum(z.shape[0] for z in zeilen), w, 4), np.uint8); blatt[..., 3] = 255
y = 0
for z in zeilen:
    h = z.shape[0]; blatt[y:y + h, :z.shape[1]] = z; y += h
save(blatt, os.path.join(OUT, "uebersicht-A-B-C.png"))
print("fertig")
