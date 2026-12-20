"""Probestueck #1262: Levelaufstieg (Erhalt, Werte, Auswahl) - drei Entwuerfe A, B, C neben dem heutigen Fenster.

Aufruf (Blender dient nur als Python mit numpy und PNG-Lesen/-Schreiben; nichts wird installiert):
  "D:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python levelaufstieg.py -- <Ausgabeordner>

Alles wird im 854 x 480 grossen Pixelraster des HUD gezeichnet (Schrift "Kapitell", Silberfassung wie Stat-Tafel C1 aus #1311)
und fuer 1920 x 1080 mit Punktfilter hochgerechnet; als Grund dient das echte Foto des Spiels (`basis/`, Szenen hud-calm und
hud-skillpoint, Debug-Fassung, `--photo ... --window ...`). Das heutige Fenster ist ein Nachbau von BoonWindow.cs (es gibt
keine Foto-Szene dafuer), in Fensterpixeln wie im Spiel.
Werte: assets/balance.json (blade 40, pistol 35, player 100 Leben, 6 m/s, boons 5 / 5 % / 5 % / 2,5 %, levelsPerPoint 3),
Zeilen aus CharacterSheet.cs, Namen aus BoonTexts.cs.
Bausteine (Schrift, Rahmen, Pfeile, PNG): tools/design/hud_blatt.py.
"""
import sys, os
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(REPO, "tools", "design"))
import hud_blatt as hb
hb.init(REPO)
from hud_blatt import (px, rect, hline, vline, text, text_r, text_m, text_width, wrap, icon, icon_size, maske, rahmen, erode,
                       niete, up, load, save, hochrechnen, GOLD, SILBER, DUNKEL, SCHATTEN, MAIN, SECOND, MUTED, TEILER)

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = argv[0] if argv else os.path.join(HERE, "bilder")
os.makedirs(OUT, exist_ok=True)
BASIS = os.path.join(HERE, "basis")

# ------------------------------------------------------------------ Grundbilder
def foto(pfad):
    a = load(os.path.join(BASIS, pfad)); a[..., 3] = 255
    return a

CALM854 = foto("calm-854x480/hud-calm-screen.png"); SKILL854 = foto("f854x480/hud-skillpoint-screen.png")
CALM1920 = foto("calm-1920x1080/hud-calm-screen.png"); SKILL1920 = foto("f1920x1080/hud-skillpoint-screen.png")

def abdunkeln(a, alpha):
    """Leichter Schleier (heute 10,6,12 mit Alpha 60 von 255); harte Pixel, nur gerundet."""
    b = a.copy()
    f = alpha / 255.0
    b[..., :3] = np.rint(a[..., :3] * (1 - f) + np.array([10, 6, 12]) * f).astype(np.uint8)
    return b

# ------------------------------------------------------------------ Farben und Kleinteile
GOLDRAMP = [GOLD[2], GOLD[3], GOLD[4], GOLD[5], GOLD[7]]
SILBERRAMP = [SILBER[0], SILBER[1], SILBER[2], SILBER[3], SILBER[5]]
KARTE = (28, 21, 33)        # Grund einer Auswahlkarte, leicht heller als DUNKEL
KARTE_ZIEL = (46, 34, 38)   # Grund der Karte, auf die gezielt wird
BLUT = [(64, 17, 28), (105, 20, 34), (175, 25, 35), (225, 58, 48), (231, 110, 85)]   # Blutrot der Palette (nur fuer Leben)

def pfeil(c, x, y, col=None, k=1):
    """7 x 5 Pfeil nach rechts, oben links bei x, y."""
    col = col or GOLD[6]
    muster = ["....X..", ".....X.", "XXXXXXX", ".....X.", "....X.."]
    for j, z in enumerate(muster):
        for i, ch in enumerate(z):
            if ch == "X":
                rect(c, x + i * k, y + j * k, k, k, col)

def raute(c, cx, cy, r, col, fill=True):
    for dy in range(-r, r + 1):
        for dx in range(-r, r + 1):
            d = abs(dx) + abs(dy)
            if d == r or (fill and d < r):
                px(c, cx + dx, cy + dy, col)

def herz(c, x, y):
    m = [".XX...XX.", "XXXX.XXXX", "XXXXXXXXX", "XXXXXXXXX", ".XXXXXXX.", "..XXXXX..", "...XXX...", "....X...."]
    for j, z in enumerate(m):
        for i, ch in enumerate(z):
            if ch == "X":
                col = BLUT[3] if (i + j) < 5 else (BLUT[1] if (i + j) > 9 else BLUT[2])
                if (i, j) == (1, 1) or (i, j) == (2, 1):
                    col = BLUT[4]
                px(c, x + i, y + j, col)
    for i in range(9):   # dunkle Unterkante
        pass

def ausdauer(c, x, y):
    for i in range(5):
        h = 3 + i
        rect(c, x + i * 3, y + 9 - h, 2, h, SILBER[4]); rect(c, x + i * 3, y + 9 - h, 2, 1, SILBER[5])

def boon_icon(c, boon, cx, cy):
    """Zeichen der Segen, mittig bei cx, cy. Schwert und Auge stammen aus dem HUD-Atlas, Herz und Balken sind Vorschlaege."""
    if boon == "Damage":
        w, h = icon_size("icon_blade", 1); icon(c, "icon_blade", cx - w // 2, cy - h // 2, 1)
    elif boon == "Experience":
        w, h = icon_size("icon_eye", 1); icon(c, "icon_eye", cx - w // 2, cy - h // 2, 1)
    elif boon == "Health":
        herz(c, cx - 4, cy - 4)
    else:
        ausdauer(c, cx - 7, cy - 5)

def boon_icon_gross(c, boon, cx, cy, k=2):
    if boon == "Damage":
        w, h = icon_size("icon_blade", k); icon(c, "icon_blade", cx - w // 2, cy - h // 2, k)
    elif boon == "Experience":
        w, h = icon_size("icon_eye", k); icon(c, "icon_eye", cx - w // 2, cy - h // 2, k)
    elif boon == "Health":
        tmp = np.zeros((8, 9, 4), np.uint8); herz(tmp, 0, 0)
        for j in range(8):
            for i in range(9):
                if tmp[j, i, 3]:
                    rect(c, cx - 9 * k // 2 + i * k, cy - 4 * k + j * k, k, k, tuple(tmp[j, i, :3]))
    else:
        for i in range(5):
            h = (3 + i) * k
            rect(c, cx - 7 * k + i * 3 * k, cy + 5 * k - h, 2 * k, h, SILBER[4]); rect(c, cx - 7 * k + i * 3 * k, cy + 5 * k - h, 2 * k, k, SILBER[5])

# ------------------------------------------------------------------ Spielstand und Werte
NAMEN = {"StaminaRegen": "STAMINA", "Health": "VITALITY", "Damage": "STRENGTH", "Experience": "WISDOM"}
WAS = {"StaminaRegen": "stamina regen", "Health": "max health", "Damage": "damage", "Experience": "experience"}
KURZ = {"StaminaRegen": "+5 %", "Health": "+5", "Damage": "+5 %", "Experience": "+2.5 %"}

def prozent(v):
    s = f"{v:.1f}".rstrip("0").rstrip(".")
    return s + " %"

def werte(S, boon=None):
    """Zeilen der Werte-Tafel: (Schluessel, Name, vorher, nachher oder None). Die Stufe aendert sich immer (der Aufstieg),
    der Rest nur, wenn `boon` (Vorschau der gewaehlten oder anvisierten Auswahl) ihn aendert."""
    b = S["boons"]
    mx, hp = S["hpmax"], S["hp"]
    def melee(n): return str(int(round(40 * (1 + 0.05 * n))))
    def ranged(n): return str(int(round(35 * (1 + 0.05 * n))))
    def regen(n): return prozent(100 + 5 * n)
    def exp(n): return prozent(100 + 2.5 * n)
    rows = [("Level", "Level", str(S["level"][0]), str(S["level"][1]))]
    rows.append(("Health", "Health", f"{hp} / {mx}", f"{hp + 5} / {mx + 5}" if boon == "Health" else None))
    rows.append(("Stamina", "Stamina", "5 / 5", None))
    rows.append(("StaminaRegen", "Stamina regen", regen(b["StaminaRegen"]), regen(b["StaminaRegen"] + 1) if boon == "StaminaRegen" else None))
    rows.append(("Melee", "Melee", melee(b["Damage"]), melee(b["Damage"] + 1) if boon == "Damage" else None))
    rows.append(("Ranged", "Ranged", ranged(b["Damage"]), ranged(b["Damage"] + 1) if boon == "Damage" else None))
    rows.append(("Speed", "Speed", "6 m/s", None))
    rows.append(("Experience", "Experience", exp(b["Experience"]), exp(b["Experience"] + 1) if boon == "Experience" else None))
    if S["sp"][0] != S["sp"][1]:
        rows.append(("Skill", "Skill points", str(S["sp"][0]), str(S["sp"][1])))
    return rows

def wirkt_auf(boon):
    return {"Health": ("Health",), "StaminaRegen": ("StaminaRegen",), "Damage": ("Melee", "Ranged"), "Experience": ("Experience",), None: ()}[boon]

# Fall 1: das Foto (Stufe 0 -> 1, 75 von 100 Leben, noch kein Segen). Fall 2: spaet (Stufe 5 -> 6, ein Skillpunkt kommt dazu).
S1 = dict(level=(0, 1), hp=75, hpmax=100, boons=dict(StaminaRegen=0, Health=0, Damage=0, Experience=0), sp=(0, 0),
          offer=["Health", "Damage", "Experience"], hover=1, naechster_punkt=3)
S2 = dict(level=(5, 6), hp=96, hpmax=110, boons=dict(StaminaRegen=1, Health=2, Damage=0, Experience=1), sp=(1, 2),
          offer=["StaminaRegen", "Health", "Damage"], hover=1, naechster_punkt=9)

def effekt_zeilen(boon):
    return KURZ[boon], WAS[boon]

# ------------------------------------------------------------------ Bausteine im Stil C1 (Silberfassung)
def fassung(c, x, y, W, H, ramp=SILBERRAMP, dicke=4, niet=True, fase=3, grund=DUNKEL):
    m = maske(W, H, 0, fase)
    rahmen(c, x, y, m, ramp, dicke, grund=grund)
    if niet:
        for (cx_, cy_) in ((x + 3, y + 3), (x + W - 4, y + 3), (x + 3, y + H - 4), (x + W - 4, y + H - 4)):
            px(c, cx_, cy_, ramp[4])
    if dicke >= 4:
        ix, iy, iw, ih = x + 5, y + 5, W - 10, H - 10
        hline(c, ix, iy, iw, SILBER[2]); hline(c, ix, iy + ih - 1, iw, SILBER[0])
        vline(c, ix, iy, ih, SILBER[2]); vline(c, ix + iw - 1, iy, ih, SILBER[0])

def kopfzeile(c, x, W, y, titel, xl, col=MAIN):
    """Ueberschrift mit goldenen Strichen und Raute, wie die Stat-Tafel C1."""
    text_m(c, titel, x + W // 2, y, col)
    mid = x + W // 2
    tw = text_width(titel) // 2
    hline(c, xl, y + 10, max(mid - xl - tw - 6, 0), GOLD[3]); hline(c, mid + tw + 6, y + 10, max(x + W - (xl - x) - mid - tw - 6, 0), GOLD[3])
    for (dx, dy) in ((0, 0), (-1, 0), (1, 0), (0, -1), (0, 1)):
        pass

def wert_zeile(c, xl, xr, y, lab, vor, nach, stark=False):
    """Name ..... vorher > nachher; geaenderte Zeilen liegen auf einem dunkelgoldenen Band."""
    if nach is not None:
        rect(c, xl - 3, y - 1, xr - xl + 6, 9, GOLD[1])
    text(c, lab, xl, y, SECOND if nach is None else MAIN)
    if nach is None:
        text_r(c, vor, xr, y, MAIN)
        ende = xr - text_width(vor)
    else:
        text_r(c, nach, xr, y, GOLD[8] if stark else GOLD[7])
        ax = xr - text_width(nach) - 4 - 7
        pfeil(c, ax, y + 1, GOLD[6])
        text_r(c, vor, ax - 4, y, MUTED)
        ende = ax - 4 - text_width(vor)
    for xx in range(xl + text_width(lab) + 3, ende - 3, 3):
        px(c, xx, y + 6, SILBER[1] if nach is None else GOLD[3])

def werte_tafel(c, x, y, W, S, boon, titel="STATS"):
    """Alle Werte des Spielers; `boon` = Vorschau. Gibt die Hoehe zurueck."""
    rows = werte(S, boon)
    H = 9 + 12 + 5 + len(rows) * 10 + 4 + 10 + 6
    fassung(c, x, y, W, H)
    xl, xr = x + 8, x + W - 8
    ty = y + 9
    kopfzeile(c, titel, x, W, ty - 1, xl) if False else None
    text_m(c, titel, x + W // 2, ty, MAIN)
    ty += 9
    hline(c, xl, ty + 1, W // 2 - 8 - 4, GOLD[3]); hline(c, x + W // 2 + 5, ty + 1, W // 2 - 8 - 4, GOLD[3])
    for (dx, dy) in ((0, 0), (-1, 0), (1, 0), (0, -1), (0, 1)):
        px(c, x + W // 2 + dx, ty + 1 + dy, GOLD[6] if (dx, dy) != (0, 0) else GOLD[8])
    ty += 5
    for key, lab, vor, nach in rows:
        wert_zeile(c, xl, xr, ty, lab, vor, nach, stark=(key in ("Level", "Skill")))
        ty += 10
    ty += 1
    hline(c, xl, ty, xr - xl, GOLD[3]); ty += 4
    if S["sp"][0] == S["sp"][1]:
        text_m(c, f"Next skill point: level {S['naechster_punkt']}", x + W // 2, ty, MUTED)
    else:
        text_m(c, "New skill point", x + W // 2, ty, GOLD[7])
    return H

def pips(c, x, y, n, neu):
    """Rauten fuer die Zahl der bisherigen Wahlen (golden) und die neue (hohl, golden umrandet)."""
    for i in range(n):
        raute(c, x + i * 7, y, 3, GOLD[6]); px(c, x + i * 7 - 1, y - 1, GOLD[8])
    if neu:
        raute(c, x + n * 7, y, 3, GOLD[4], fill=False)

def auswahl_karte(c, x, y, W, H, S, i, hover, k_name=1):
    """Karte der Auswahl i im Stil der Fassungen: Taste, Zeichen, Name, Wirkung."""
    boon = S["offer"][i]
    ziel = (i == hover)
    ramp = GOLDRAMP if ziel else SILBERRAMP
    fassung(c, x, y, W, H, ramp, 3 if H > 40 else 2, niet=False, fase=2, grund=KARTE_ZIEL if ziel else KARTE)
    return boon, ziel

# ------------------------------------------------------------------ Entwurf A: Werte als Spalte neben der Auswahl
def entwurf_a(c, S, hover=None):
    hover = S["hover"] if hover is None else hover
    boon_h = S["offer"][hover] if hover is not None else None
    PW, KW, GAP = 150, 214, 8
    gesamt = PW + GAP + KW
    x0 = (854 - gesamt) // 2
    y0 = 78
    # Kopf: Plakette mit Stufe
    kopf_w, kopf_h = gesamt, 34
    fassung(c, x0, y0 - 42, kopf_w, kopf_h, GOLDRAMP, 3, niet=False, fase=2)
    text(c, "LEVEL UP", x0 + 14, y0 - 42 + 10, GOLD[7], 2)
    lv0, lv1 = str(S["level"][0]), str(S["level"][1])
    sx = x0 + kopf_w - 14
    text_r(c, lv1, sx, y0 - 42 + 8, GOLD[8], 2)
    pfeil(c, sx - text_width(lv1, 2) - 10 - 7 * 2, y0 - 42 + 11, GOLD[6], 2)
    text_r(c, lv0, sx - text_width(lv1, 2) - 20 - 7 * 2, y0 - 42 + 8, MUTED, 2)
    text_m(c, "choose a boon", x0 + kopf_w // 2 + 22, y0 - 42 + 20, SECOND) if False else None
    # Spalte links: Werte
    h = werte_tafel(c, x0, y0, PW, S, boon_h)
    # rechts: drei Karten
    n = len(S["offer"])
    gap = 6
    kh = (h - gap * (n - 1)) // n
    for i, boon in enumerate(S["offer"]):
        ky = y0 + i * (kh + gap)
        kx = x0 + PW + GAP
        ziel = (i == hover)
        fassung(c, kx, ky, KW, kh, GOLDRAMP if ziel else SILBERRAMP, 3, niet=False, fase=2, grund=KARTE_ZIEL if ziel else KARTE)
        # Taste
        text(c, f"[{i + 1}]", kx + 8, ky + 8, GOLD[7] if ziel else MUTED)
        boon_icon(c, boon, kx + 40, ky + kh // 2 - 1)
        text(c, NAMEN[boon], kx + 62, ky + 7, MAIN, 2)
        a, b = effekt_zeilen(boon)
        text(c, f"{a} {b}", kx + 62, ky + 7 + 17, GOLD[7] if ziel else SECOND)
        # Zaehler: bisher -> neu
        bis = S["boons"][boon]
        pips(c, kx + KW - 10 - 7 * 3, ky + 12, bis, True) if False else None
        zs = f"x{bis} > x{bis + 1}"
        text_r(c, f"{bis} > {bis + 1}", kx + KW - 9, ky + 8, MUTED if not ziel else GOLD[6])
        if ziel:
            # Zeiger zur Werte-Tafel: kleine Raute am linken Rand der Karte
            raute(c, kx - 2, ky + kh // 2, 3, GOLD[7])
    # Fusszeile
    text_m(c, "[1] [2] [3] or click to choose    [X] later", 427, y0 + h + 8, MUTED)
    return (x0 - 6, y0 - 46, gesamt + 12, h + 46 + 22)

# ------------------------------------------------------------------ Entwurf B: Werte als Karte im Stil C1, Auswahl darunter in der Karte
def entwurf_b(c, S, hover=None):
    hover = S["hover"] if hover is None else hover
    boon_h = S["offer"][hover] if hover is not None else None
    W = 262
    rows = werte(S, boon_h)
    TW = 100   # Kachelbreite
    kopf = 34
    tabelle = len(rows) * 10 + 8
    kach = 52
    H = 9 + kopf + tabelle + 12 + kach + 22
    x, y = (854 - W) // 2, 46
    fassung(c, x, y, W, H, GOLDRAMP if False else SILBERRAMP)
    xl, xr = x + 10, x + W - 10
    ty = y + 9
    # Kopfband: gold
    rect(c, xl - 2, ty, xr - xl + 4, kopf - 4, GOLD[1])
    hline(c, xl - 2, ty, xr - xl + 4, GOLD[5]); hline(c, xl - 2, ty + kopf - 5, xr - xl + 4, SCHATTEN)
    text(c, "LEVEL UP", xl + 6, ty + 9, GOLD[7], 2)
    lv0, lv1 = str(S["level"][0]), str(S["level"][1])
    text_r(c, lv1, xr - 6, ty + 5, GOLD[8], 3)
    pfeil(c, xr - 6 - text_width(lv1, 3) - 10 - 14, ty + 11, GOLD[6], 2)
    text_r(c, lv0, xr - 6 - text_width(lv1, 3) - 20 - 14, ty + 8, MUTED, 2)
    ty += kopf
    # Tabelle: Name .... jetzt | danach
    text_r(c, "NOW", xr - 74, ty - 1, MUTED); text_r(c, "AFTER", xr, ty - 1, MUTED)
    ty += 8
    hline(c, xl, ty, xr - xl, GOLD[3]); ty += 3
    for key, lab, vor, nach in rows:
        wert_zeile(c, xl, xr, ty, lab, vor, nach, stark=(key in ("Level", "Skill")))
        ty += 10
    ty += 2
    # Auswahl: drei Kacheln
    gap = 6
    tw = (xr - xl - gap * (len(S["offer"]) - 1)) // len(S["offer"])
    for i, boon in enumerate(S["offer"]):
        kx = xl + i * (tw + gap)
        ziel = (i == hover)
        fassung(c, kx, ty, tw, kach, GOLDRAMP if ziel else SILBERRAMP, 2, niet=False, fase=1, grund=KARTE_ZIEL if ziel else KARTE)
        text(c, f"[{i + 1}]", kx + 5, ty + 5, GOLD[7] if ziel else MUTED)
        boon_icon(c, boon, kx + tw - 17, ty + 10)
        text_m(c, NAMEN[boon], kx + tw // 2, ty + 20, MAIN)
        a, b = effekt_zeilen(boon)
        text_m(c, a + " " + b if text_width(a + " " + b) <= tw - 6 else a, kx + tw // 2, ty + 30, GOLD[7] if ziel else SECOND)
        if text_width(a + " " + b) > tw - 6:
            text_m(c, b, kx + tw // 2, ty + 39, SECOND if not ziel else GOLD[6])
    ty += kach + 8
    text_m(c, "[1] [2] [3] or click    [X] later", x + W // 2, ty, MUTED)
    return (x - 6, y - 6, W + 12, H + 12)

# ------------------------------------------------------------------ Entwurf C: Karten oben, Werte als Streifen darunter, Pfeile erst beim Zielen
def entwurf_c(c, S, hover=None, zielen=True):
    hover = S["hover"] if hover is None else hover
    if not zielen:
        hover = None
    boon_h = S["offer"][hover] if hover is not None else None
    n = len(S["offer"])
    KB, KH, GAP = 142, 82, 8
    W = n * KB + (n - 1) * GAP
    x0 = (854 - W) // 2
    y0 = 78
    # Kopf: freistehend, ohne Fassung: grosse Schrift mit goldenen Strichen
    text_m(c, "LEVEL UP", 427, y0 - 52, GOLD[7], 3)
    lv0, lv1 = str(S["level"][0]), str(S["level"][1])
    tw_total = text_width(f"{lv0}", 2) + 8 + 7 * 2 + 8 + text_width(f"{lv1}", 2)
    sx = 427 - tw_total // 2
    text(c, lv0, sx, y0 - 27, MUTED, 2)
    pfeil(c, sx + text_width(lv0, 2) + 8, y0 - 24, GOLD[6], 2)
    text(c, lv1, sx + text_width(lv0, 2) + 8 + 14 + 8, y0 - 27, GOLD[8], 2)
    hline(c, x0, y0 - 31, 180, GOLD[3]); hline(c, x0 + W - 180, y0 - 31, 180, GOLD[3]) if False else None
    for i, boon in enumerate(S["offer"]):
        kx = x0 + i * (KB + GAP)
        ziel = (i == hover)
        ky = y0 - (4 if ziel else 0)
        fassung(c, kx, ky, KB, KH, GOLDRAMP if ziel else SILBERRAMP, 3, niet=ziel, fase=2, grund=KARTE_ZIEL if ziel else KARTE)
        text(c, f"[{i + 1}]", kx + 7, ky + 7, GOLD[7] if ziel else MUTED)
        boon_icon_gross(c, boon, kx + KB // 2, ky + 26, 2)
        text_m(c, NAMEN[boon], kx + KB // 2, ky + 44, MAIN, 1)
        a, b = effekt_zeilen(boon)
        text_m(c, a, kx + KB // 2, ky + 55, GOLD[7] if ziel else SECOND, 2 if False else 1)
        text_m(c, b, kx + KB // 2, ky + 65, GOLD[6] if ziel else MUTED)
    # Streifen mit allen Werten
    rows = werte(S, boon_h)
    sy = y0 + KH + 22
    SW = W
    cols = 3
    zh = 30
    nz = (len(rows) + cols - 1) // cols
    H = 9 + 12 + nz * zh + 6
    fassung(c, x0, sy, SW, H)
    text(c, "STATS", x0 + 10, sy + 8, MAIN)
    pfeile_aus = boon_h is None
    if pfeile_aus:
        text_r(c, "aim at a boon to see what it does", x0 + SW - 10, sy + 8, MUTED)
    cw = (SW - 20) // cols
    for idx, (key, lab, vor, nach) in enumerate(rows):
        cx_ = x0 + 10 + (idx % cols) * cw
        cy_ = sy + 22 + (idx // cols) * zh
        geaendert = nach is not None
        if geaendert:
            rect(c, cx_ - 3, cy_ - 2, cw - 4, zh - 3, GOLD[1])
            hline(c, cx_ - 3, cy_ - 2, cw - 4, GOLD[4]); hline(c, cx_ - 3, cy_ + zh - 6, cw - 4, GOLD[2])
        text(c, lab, cx_, cy_, SECOND if not geaendert else MAIN)
        if not geaendert:
            text(c, vor, cx_, cy_ + 12, MAIN)
        else:
            text(c, vor, cx_, cy_ + 12, MUTED)
            ax = cx_ + text_width(vor) + 4
            pfeil(c, ax, cy_ + 13, GOLD[6])
            text(c, nach, ax + 11, cy_ + 12, GOLD[8] if key in ("Level", "Skill") else GOLD[7])
    # Leitfaden vom Ziel zu den geaenderten Feldern: gestrichelte Linie von der Karte zum Streifen
    if hover is not None:
        kx = x0 + hover * (KB + GAP) + KB // 2
        for yy in range(y0 + KH, sy, 3):
            px(c, kx, yy, GOLD[6])
        raute(c, kx, sy - 1, 3, GOLD[7])
    return (x0 - 6, y0 - 58, W + 12, KH + 22 + H + 60)

ENTWUERFE = {"A": entwurf_a, "B": entwurf_b, "C": entwurf_c}
NAMEN_E = {"A": "A  Spalte", "B": "B  Karte", "C": "C  Zielen"}

# ------------------------------------------------------------------ Heute (Nachbau von BoonWindow.cs, Fensterpixel)
def heute(base, S, hover=None):
    """Das Fenster von heute: Schleier, Titel in Groesse 32, drei Kaesten 220 x 120, Schrift Groesse 20/18/16 (Kapitell, Faktor
    Groesse/10 gerundet). Alle Masse in Fensterpixeln wie im Spiel - bei 1920 x 1080 bleibt das Fenster also gleich gross."""
    h, w = base.shape[:2]
    c = abdunkeln(base, 60)
    hover = S["hover"] if hover is None else hover
    def sk(size): return max(1, int(size / 10.0 + 0.5))
    def t(s, x, y, size, col, shadow=False):
        k = sk(size)
        text(c, s, x, y + max(0, (size - 7 * k) // 2), col, k, shadow)
    def tw(s, size): return text_width(s, sk(size))
    BW, BH, GAP = 220, 120, 24
    pending = 1
    title = "LEVEL UP - choose a boon"
    t(title, (w - tw(title, 32)) // 2, h // 2 - BH // 2 - 70, 32, (232, 196, 96))
    close = "[X] or [Esc] close it - the boon keeps waiting"
    t(close, (w - tw(close, 16)) // 2, h // 2 + BH // 2 + 24, 16, (150, 150, 165))
    n = len(S["offer"])
    total = n * BW + (n - 1) * GAP
    left = (w - total) // 2
    top = h // 2 - BH // 2
    for i, boon in enumerate(S["offer"]):
        x = left + i * (BW + GAP)
        ziel = (i == hover)
        col = (58, 44, 52) if ziel else (32, 26, 36)
        outline = (232, 196, 96) if ziel else (150, 150, 165)
        rect(c, x, top, BW, BH, col)
        rect(c, x, top, BW, 2, outline); rect(c, x, top + BH - 2, BW, 2, outline); rect(c, x, top, 2, BH, outline); rect(c, x + BW - 2, top, 2, BH, outline)
        t(f"[{i + 1}]", x + 16, top + 14, 20, (150, 150, 165))
        t(NAMEN[boon], x + 56, top + 14, 20, (232, 196, 96))
        a, b = effekt_zeilen(boon)
        t(f"{a} {b}", x + 16, top + 58, 18, (220, 220, 230))
        bis = S["boons"][boon]
        t("not chosen yet" if bis == 0 else f"now +{bis * (5 if boon != 'Experience' else 2.5)}", x + 16, top + 86, 16, (150, 150, 165))
    return c

# ------------------------------------------------------------------ Erhalt: der Moment "Punkt erhalten"
SHINE = (214, 170, 64)
BAYER = [[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]

def rand_schein(c, staerke, w=854, h=480):
    """Goldener Schein am Bildrand wie ScreenEffects.IsSkillPointPixelOn (halbe Staerke, Band 6 % der Hoehe), harte Pixel."""
    band = max(1, int(round(h * 0.06)))
    ys, xs = np.mgrid[0:h, 0:w]
    d = np.minimum(np.minimum(xs, w - 1 - xs), np.minimum(ys, h - 1 - ys))
    lin = np.clip(1 - d / band, 0, 1)
    cover = lin * lin
    thr = (np.array(BAYER)[ys % 4, xs % 4] + 0.5) / 16.0
    m = (staerke * 0.5 * cover > thr) & (d < band)
    c[m, :3] = SHINE

def hud_erhalt(c, t, S):
    """Was am HUD blitzt: Erfahrungsbalken fuellt sich und blitzt weiss, das Stufenfeld blitzt golden und zaehlt hoch."""
    # Erfahrungsbalken (innen x 43..95, y 34..40)
    ix, iy, iw, ih = 43, 34, 53, 7
    if t < 0.12:
        p = 0.55 + 0.45 * (t / 0.12)
    elif t < 0.3:
        p = 1.0
    else:
        p = 0.0
    if p > 0:
        n = int(round(iw * p))
        rect(c, ix, iy, n, ih, GOLD[5]); hline(c, ix, iy, n, GOLD[7]); hline(c, ix, iy + ih - 1, n, GOLD[3])
        if 0.12 <= t < 0.3:
            rect(c, ix, iy, n, ih, GOLD[8])
            if t >= 0.2:
                rect(c, ix, iy + 2, n, 3, GOLD[7])
    # Stufenfeld (x 6..31, y 11..38)
    bx, by, bw, bh = 6, 11, 26, 28
    if 0.12 <= t < 1.0:
        a = 1.0 if t < 0.5 else max(0.0, (1.0 - t) / 0.5)
        col = GOLD[8] if t < 0.3 else GOLD[6]
        for (xx, yy, ww, hh) in ((bx - 1, by - 1, bw + 2, 1), (bx - 1, by + bh, bw + 2, 1), (bx - 1, by - 1, 1, bh + 2), (bx + bw, by - 1, 1, bh + 2)):
            if a > 0.1:
                rect(c, xx, yy, ww, hh, col)
    if t >= 0.3:
        # neue Stufe, kurz gross und golden
        rect(c, bx + 2, by + 2, bw - 4, bh - 4, DUNKEL)
        k = 3 if t < 0.55 else 2
        txt = str(S["level"][1])
        text_m(c, txt, bx + bw // 2, by + bh // 2 - (7 * k) // 2, GOLD[8] if t < 0.8 else MAIN, k)
    # Funken: 8 Punkte, laufen vom Stufenfeld nach aussen
    if 0.3 <= t < 1.0:
        u = (t - 0.3) / 0.7
        for ang in range(8):
            dx = [1, 1, 0, -1, -1, -1, 0, 1][ang]; dy = [0, 1, 1, 1, 0, -1, -1, -1][ang]
            r = 16 + 26 * u
            cx_, cy_ = bx + bw // 2 + int(dx * r), by + bh // 2 + int(dy * r)
            if u < 0.8:
                px(c, cx_, cy_, GOLD[7]);
                if u < 0.5:
                    px(c, cx_ + 1, cy_, GOLD[5])

def erhalt_a(c, t, S):
    """Wappenband: Plakette faellt oben in die Mitte, ein heller Streifen laeuft ueber sie."""
    if t < 0.3:
        return
    u = min(1.0, (t - 0.3) / 0.2)
    W, H = 176, 38
    x = (854 - W) // 2
    y = int(round(-H + (14 + H) * (1 - (1 - u) ** 2)))
    if t > 1.7:
        return
    fassung(c, x, y, W, H, GOLDRAMP, 3, niet=True, fase=2)
    text_m(c, "LEVEL UP", 427, y + 8, GOLD[7], 2)
    text_m(c, f"Level {S['level'][1]}", 427, y + 25, SECOND)
    # Glanz: heller Schraegstreifen, einmal von links nach rechts
    if 0.5 <= t < 0.8:
        v = (t - 0.5) / 0.3
        gx = int(x + 6 + v * (W - 12))
        for j in range(H - 6):
            xx = gx - j // 3
            if x + 5 <= xx < x + W - 5:
                px(c, xx, y + 3 + j, GOLD[8]);
                if x + 5 <= xx + 1 < x + W - 5: px(c, xx + 1, y + 3 + j, GOLD[7])

def erhalt_b(c, t, S):
    """Taschenkarte: unter dem Stufenfeld schiebt sich eine kleine Karte vom Rand ein und zeigt, was sich aendert."""
    if t < 0.3 or t > 2.0:
        return
    u = min(1.0, (t - 0.3) / 0.25)
    W, H = 126, 52
    x = int(round(-W + (6 + W) * (1 - (1 - u) ** 2)))
    y = 48
    fassung(c, x, y, W, H, GOLDRAMP, 3, niet=True, fase=2)
    text(c, "LEVEL UP", x + 9, y + 8, GOLD[7])
    text_r(c, f"{S['level'][0]}", x + W - 40, y + 8, MUTED)
    pfeil(c, x + W - 36, y + 9, GOLD[6]); text_r(c, f"{S['level'][1]}", x + W - 9, y + 8, GOLD[8])
    hline(c, x + 9, y + 19, W - 18, GOLD[3])
    text(c, "5 boons to learn", x + 9, y + 24, SECOND) if False else text(c, "Pick a boon", x + 9, y + 24, SECOND)
    wipp = 1 if int(t * 5) % 2 == 0 else 0
    text(c, "[X]", x + 9, y + 36 - wipp, GOLD[7]); text(c, "open", x + 30, y + 36, MAIN)
    # Skillpunkt: dem Stufenfeld folgt ein Plus
    if t >= 0.55:
        for yy in range(5):
            px(c, 38 + 0, 14 + yy, GOLD[7])
        for xx in range(5):
            px(c, 36 + xx, 16, GOLD[7])

def erhalt_c(c, t, S):
    """Schrift-Blitz: gross mitten im Bild, kurz, mit Strahlen aus Rasterpunkten, ohne Fassung."""
    if t < 0.3 or t > 1.6:
        return
    u = (t - 0.3) / 0.5
    a = min(1.0, u) if t < 1.1 else max(0.0, (1.6 - t) / 0.5)
    cx_, cy_ = 427, 150
    # Strahlen: dithered goldene Linien in 8 Richtungen
    ys, xs = np.mgrid[max(0, cy_ - 90):cy_ + 90, 0:854]
    dx, dy = xs - cx_, ys - cy_
    dist = np.sqrt(dx * dx + dy * dy) + 1e-6
    ang = np.arctan2(dy, dx)
    strahl = np.abs(np.sin(ang * 8 / 2 * 2)) ** 14     # 16 Strahlen
    reichweite = 40 + 120 * min(1.0, u)
    st = np.clip(1 - dist / reichweite, 0, 1) * strahl * a
    thr = (np.array(BAYER)[ys % 4, xs % 4] + 0.5) / 16.0
    m = (st > thr) & (dist > 34)
    sub = c[max(0, cy_ - 90):cy_ + 90]
    sub[m, :3] = GOLD[6]
    text_m(c, "LEVEL", cx_, cy_ - 24, GOLD[7], 3)
    k = 5 if t < 0.5 else 4
    text_m(c, str(S["level"][1]), cx_, cy_ + 6 - (0 if k == 4 else 3), GOLD[8], k)
    if a < 0.5:
        pass

ERHALT = {"A": erhalt_a, "B": erhalt_b, "C": erhalt_c}

def erhalt_bild(v, t, S):
    """Ein Bild des Moments bei t Sekunden nach dem erfuellten Erfahrungsbalken (Grund: ruhig vor, Foto mit Hinweis nach t = 0,3)."""
    c = SKILL854.copy()
    if t < 0.3:   # gleiche Waffenhaltung wie danach: nur der HUD-Teil oben links stammt vom ruhigen Foto
        c[0:110, 0:150] = CALM854[0:110, 0:150]
    if 0.3 <= t < 1.1:
        rand_schein(c, max(0.0, 1 - (t - 0.3) / 0.8))
    hud_erhalt(c, t, S)
    ERHALT[v](c, t, S)
    return c

# ------------------------------------------------------------------ Fenster oeffnen (Uebergang nach X)
def einblenden(base, win, u, dx, dy):
    """Setzt die Pixel von `win`, die sich vom Grund unterscheiden, um (dx, dy) verschoben auf `base`, nach Rasterstaerke u (harte Pixel)."""
    m = (np.abs(win[..., :3].astype(int) - base[..., :3].astype(int)).sum(2) > 0)
    ys, xs = np.nonzero(m)
    thr = (np.array(BAYER)[ys % 4, xs % 4] + 0.5) / 16.0
    keep = u > thr
    ys2, xs2 = ys[keep] + dy, xs[keep] + dx
    ok = (ys2 >= 0) & (ys2 < base.shape[0]) & (xs2 >= 0) & (xs2 < base.shape[1])
    out = base.copy()
    out[ys2[ok], xs2[ok]] = win[ys[keep][ok], xs[keep][ok]]
    return out

def fenster_bild(v, S, hover=None, zielen=True):
    c = abdunkeln(SKILL854, 40)
    b0 = c.copy()
    if v == "C":
        box = entwurf_c(c, S, hover, zielen)
    else:
        box = ENTWUERFE[v](c, S, hover)
    return c, b0, box

def verdeckt(a, b):
    return float((np.abs(a[..., :3].astype(int) - b[..., :3].astype(int)).sum(2) > 0).mean() * 100)

def auf1920(c, b0, real_basis, schleier):
    """Echtes 1920er Foto als Grund (mit demselben Schleier); die gezeichneten Pixel darueber, Punktfilter."""
    real = abdunkeln(real_basis, schleier)
    m = (np.abs(c[..., :3].astype(int) - b0[..., :3].astype(int)).sum(2) > 0)
    cu, mu = hochrechnen(c), hochrechnen(m[..., None].astype(np.uint8))[..., 0] > 0
    out = real.copy()
    out[mu] = cu[mu]
    return out

# ------------------------------------------------------------------ Erzeugen
def ausschnitt(a, x0, y0, x1, y1, k=1):
    return up(a[y0:y1, x0:x1], k) if k > 1 else a[y0:y1, x0:x1]

def kachel(bilder, spalten, abstand=8, bg=(255, 255, 255)):
    h, w = bilder[0].shape[:2]
    zeilen = (len(bilder) + spalten - 1) // spalten
    blatt = np.full((zeilen * h + (zeilen - 1) * abstand, spalten * w + (spalten - 1) * abstand, 4), 255, np.uint8)
    for i, b in enumerate(bilder):
        r, k = divmod(i, spalten)
        blatt[r * (h + abstand):r * (h + abstand) + h, k * (w + abstand):k * (w + abstand) + w] = b
    return blatt

def beschriften(a, s):
    """Kleine Beschriftung oben links (Spielschrift, 1-fach) auf dunklem Grund, nur fuer die Blaetter."""
    b = a.copy()
    rect(b, 0, 0, text_width(s) + 8, 12, (0, 0, 0))
    text(b, s, 4, 2, (255, 255, 255), 1, False)
    return b

def main():
    bericht = []
    bilder854 = {}
    # heute
    for res, base, S in (("854", SKILL854, S1), ("1920", SKILL1920, S1)):
        h = heute(base, S)
        save(h, os.path.join(OUT, f"heute-{res}.png"))
        if res == "854":
            bilder854["heute"] = h
            bericht.append(f"heute (Nachbau) 854: verdeckt {verdeckt(h, base):.1f} %")
    save(heute(SKILL854, S2), os.path.join(OUT, "heute-spaet-854.png"))
    # Entwuerfe
    for v in "ABC":
        for fall, S in (("", S1), ("-spaet", S2)):
            c, b0, box = fenster_bild(v, S)
            bilder854[v + fall] = c
            save(c, os.path.join(OUT, f"{v}{fall}-854.png"))
            if fall == "":
                save(auf1920(c, b0, SKILL1920, 40), os.path.join(OUT, f"{v}-1920.png"))
            bericht.append(f"{v}{fall}: Fenster {box[2]}x{box[3]}, verdeckt (gegen Schleierbild) {verdeckt(c, b0):.1f} %")
    c, b0, box = fenster_bild("C", S1, zielen=False)
    save(c, os.path.join(OUT, "C-ohne-zielen-854.png"))
    bilder854["C0"] = c
    # Streifen "Punkt erhalten"
    ZEITEN = [0.0, 0.12, 0.3, 0.5, 0.9, 1.4]
    for v in "ABC":
        fr = []
        for i, t in enumerate(ZEITEN):
            fr.append(beschriften(erhalt_bild(v, t, S1), f"{v} {i + 1}  t = {t:.2f} s"))
        # Bild 7: kurz nach X (Fenster geht auf), halb eingeblendet
        c, b0, box = fenster_bild(v, S1)
        sicht = einblenden(abdunkeln(SKILL854, 40), c, 0.55, 0, 14)
        fr.append(beschriften(sicht, f"{v} 7  X gedrueckt, 0.1 s"))
        fr.append(beschriften(c, f"{v} 8  Auswahl offen"))
        save(kachel(fr[:6], 2), os.path.join(OUT, f"streifen-{v}-erhalt.png"))
        save(kachel(fr[6:8], 2), os.path.join(OUT, f"streifen-{v}-fenster.png"))
        for i, f in enumerate(fr):
            save(f, os.path.join(OUT, f"einzel-{v}-{i + 1}.png"))
    # Vergleichsblatt: heute und A, B, C (je 854)
    folge = [beschriften(bilder854["heute"], "HEUTE (Nachbau)"), beschriften(bilder854["A"], NAMEN_E["A"]),
             beschriften(bilder854["B"], NAMEN_E["B"]), beschriften(bilder854["C"], NAMEN_E["C"])]
    save(kachel(folge, 2), os.path.join(OUT, "vergleichsblatt.png"))
    folge2 = [beschriften(bilder854["heute"] if False else heute(SKILL854, S2), "HEUTE spaet"), beschriften(bilder854["A-spaet"], "A spaet"),
              beschriften(bilder854["B-spaet"], "B spaet"), beschriften(bilder854["C-spaet"], "C spaet")]
    save(kachel(folge2, 2), os.path.join(OUT, "vergleichsblatt-spaet.png"))
    open(os.path.join(OUT, "verdeckt.txt"), "w", encoding="utf-8").write("\n".join(bericht) + "\n")
    print("\n".join(bericht))

main()
