"""Entwurf HUD, Inventar und Pausenmenue (Issue #1577). Setzt gezeichnete Entwuerfe auf echte Spielbilder.

Aufruf (Blenders Python hat numpy; nichts wird heruntergeladen):
  "<Blender>/5.3/python/bin/python.exe" -I design/proben/grafik/hud-entwurf-1577/entwurf.py [--nur hud_a,inv_b] [--gross] [--aus <ordner>]
Grundbilder: grund/kampf.png (Foto-Szene ghouls-lifebars-4m, 854 x 480, ohne HUD), grund/karte.png (Ausschnitt der gewaehlten Minimap C, #992).
Ohne --gross entstehen nur die Bilder in 854 x 480, mit --gross auch die in 1920 x 1080.
"""
import os, sys
import numpy as np

HIER = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HIER, "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(REPO, "tools", "design"))
from glb_bild import Modell, png_lesen, png_schreiben
from metall import *

MODELLE = os.path.join(REPO, "assets", "models")
# name: (Datei, Roll, Kopien, Stufe, Anzeigename)
WAFFEN = {
    "blade": ("blade_whole", 90, 1, "Common", "Silver Blade"), "axe": ("hunters_axe", -90, 1, "Rare", "Hunter's Axe"),
    "club": ("club", 0, 1, "Common", "Club"), "whip": ("whip_rest", 0, 1, "Epic", "Whip"),
    "pistol": ("pistol", 0, 1, "Common", "Pistol"), "rifle": ("rifle", 0, 1, "Rare", "Rifle"),
    "blunder": ("blunderbuss", 0, 1, "Rare", "Blunderbuss"), "cross": ("stake_crossbow_loaded", 0, 1, "Epic", "Stake Crossbow"),
    "knives": ("throwing_knife", 0, 3, "Common", "Throwing Knives"),
}
STUECKE = {
    "boots": ("item_hunters_boots", 1.35, "Common", "Hunter's Boots", "You run 10% faster."),
    "flask": ("item_iron_flask", 1.1, "Common", "Iron Flask", "Blood vials heal 50% more."),
    "rosary": ("item_silver_rosary", 1.35, "Rare", "Silver Rosary", "Every kill heals 3."),
    "holster": ("item_quickdraw_holster", 1.4, "Rare", "Quickdraw Holster", "Ranged weapons reload 30% faster."),
    "shield": ("item_parry_shield", 1.2, "Epic", "Parry Shield", "Melee strikes shatter blood bolts."),
    "eye": ("item_hunters_eye", 1.1, "Epic", "Hunter's Eye", "Headshots deal 50% more damage."),
    "leech": ("item_leech", 2.1, "Vampiric", "Leech", "5% of the damage you deal heals you."),
    "heart": ("item_ashen_heart", 1.6, "Vampiric", "Ashen Heart", "Once: instead of dying, go on with 30 health. Then it breaks."),
}
_merk = {}


def modell(datei):
    if datei not in _merk:
        _merk[datei] = Modell(os.path.join(MODELLE, datei + ".glb"), ("flash", "muzzle"))
    return _merk[datei]


def stueck(f, name, x, y, w, h, dreh=25, korn=None, glanz=0.0, neig=35):
    """Ein drehendes Modell mit seiner Mitte bei x, y in einem Feld w x h (Einheiten). Korn: im 1080er Fenster 1 (feiner als die Welt)."""
    k = korn or 1
    W, H = int(w * f.s / k), int(h * f.s / k)
    if name in WAFFEN:
        d, roll, kopien, stufe, _ = WAFFEN[name]
        b = modell(d).bild(W, H, dreh=dreh, neig=neig if kopien == 1 else 90, roll=roll, spitze_rechts=True, kopien=kopien, hell=1.25,
                           stufe=STUFE_TEXT[stufe], glanz=glanz)
    elif name in STUECKE:
        d, hell, stufe = STUECKE[name][:3]
        b = modell(d).bild(W, H, dreh=dreh, neig=-90 if name == "rosary" else 0, hell=hell, stufe=STUFE_TEXT[stufe], glanz=glanz)
    else:
        b = modell({"coin": "silber_a", "key": "schluessel_a"}[name]).bild(W, H, dreh=dreh, neig=0 if name == "coin" else 18, hell=1.2, fuell=1)
    f.bild(b, x, y, k)


def stufe_von(name):
    return WAFFEN[name][3] if name in WAFFEN else STUECKE[name][2]


# ==================================================================== Welt: Grundbild und Gegnerbalken (Bildpunkte des 854er Bildes)
def normalbalken(a, mitte, unten, breite=40, anteil=1.0):
    """Schlichter Gegnerbalken: die Form von Elite (spitze Enden), aber duennes Eisen, kein Gold, kein Stein. 5 Zeilen hoch wie heute."""
    x0, y0 = mitte - breite // 2, unten - 4
    def p(x, y, c):
        a[y0 + y, x0 + x, :3] = c
    for x in range(breite):
        r = min(x, breite - 1 - x)
        halb = min(r, 2)
        for y in range(2 - halb, 3 + halb):
            rand = y in (2 - halb, 2 + halb)
            if rand:
                p(x, y, EISEN[6] if y <= 2 and x < breite // 2 + 8 else EISEN[5] if y <= 2 else EISEN[3])
            else:
                voll = x - 1 < round((breite - 2) * anteil)
                p(x, y, (BLUT[6] if y == 1 else BLUT[5] if y == 2 else BLUT[3]) if voll else ((16, 11, 20) if y == 1 else (38, 34, 40)))
    for x in range(2, breite - 2):   # dunkler Saum, damit er auf hellem Grund steht
        a[y0 + 5, x0 + x, :3] = TINTE


def welt(anteil_mitte=.55):
    a = png_lesen(os.path.join(HIER, "grund", "kampf.png"))[..., :3].copy()
    # die eingebrannten Normalbalken des Spiels ueberdecken (Mauer von darueber), dann die neuen setzen
    for x0, x1 in ((66, 107), (404, 450)):
        a[196:206, x0:x1] = a[184:194, x0:x1]
    normalbalken(a, 86, 202, 34, 1.0)
    normalbalken(a, 427, 203, 40, anteil_mitte)
    return a


# ==================================================================== gemeinsame Teile
def fadenkreuz(f, links=.8, rechts=.55):
    cx, cy, s = f.W / 2, f.H / 2, min(f.s, 2.5)
    k = max(1, int(s))
    n = int(16 * s / k)
    voll = {}
    for j in range(-n, n):
        for i in range(-n, n):
            x, y = (i + .5) * k / s, (j + .5) * k / s
            if x * x + y * y <= 1.6:
                voll[i, j] = HELL
            for seite, anteil in ((-1, links), (1, rechts)):
                if anteil:
                    sp = np.radians(max(9, 58 * anteil))
                    w = abs(np.arctan2(y, x * seite))
                    if w <= sp and abs(np.hypot(x, y) - 9.5) <= 1.3 * (1 - .55 * (w / sp) ** 2):
                        voll[i, j] = (240, 224, 164) if j < 0 else (206, 168, 84)
    rand = {(i + a, j + b) for i, j in voll for a in (-1, 0, 1) for b in (-1, 0, 1)} - set(voll)
    for (i, j), c in [(q, TINTE) for q in rand] + list(voll.items()):
        X, Y = int(cx) + i * k, int(cy) + j * k
        f.a[Y:Y + k, X:X + k] = c


def meldungen(f):
    f.text("Combo XP +25%", f.b / 2, 96, GOLD[6], 2, "m", rand=True)
    f.text("Level up!", f.b / 2, 66, GOLD[7], 3, "m", rand=True)


def karte(f):
    """Platz der gewaehlten Minimap C (#992, #1463): Ausschnitt der abgenommenen Vorlage."""
    b = png_lesen(os.path.join(HIER, "grund", "karte.png"))
    h, w = b.shape[:2]
    H, W = int(h * f.s), int(w * f.s)
    b = b[np.minimum((np.arange(H) / f.s).astype(int), h - 1)][:, np.minimum((np.arange(W) / f.s).astype(int), w - 1)]
    mx, my = 6 + 62, 480 - 6 - 62
    a, k = 62.5, 26
    ring = [(mx - k, my - a), (mx + k, my - a), (mx + a, my - k), (mx + a, my + k), (mx + k, my + a), (mx - k, my + a), (mx - a, my + k), (mx - a, my - k)]
    m, x0, y0 = f.maske(ring)
    X, Y = int(round(mx * f.s)) - b.shape[1] // 2 - x0, int(round(my * f.s)) - b.shape[0] // 2 - y0
    gross = np.zeros(m.shape + (3,), np.uint8) + np.array((18, 14, 24), np.uint8)
    gy, gx = np.mgrid[0:m.shape[0], 0:m.shape[1]]
    v = (gy >= Y) & (gy < Y + b.shape[0]) & (gx >= X) & (gx < X + b.shape[1])
    gross[v] = b[gy[v] - Y, gx[v] - X, :3]
    c = gross.astype(int)                                  # Ring und Nieten der Vorlage (graue Punkte am Rand) auf Kartengrund setzen
    sauber = gross.copy()
    sauber[m & ~f.schrumpfen(m, f.px(6)) & (c.max(2) - c.min(2) < 14) & (c.mean(2) > 40)] = (18, 14, 24)
    f.setzen(m, x0, y0, sauber)
    f.metall(ring, 2.8, grund=None)
    nord = f.maske([(mx - 62.5 + 14.8 + 5.4 * np.cos(q), my - 62.5 + 94.6 + 5.4 * np.sin(q)) for q in np.linspace(0, 2 * np.pi, 17)[:-1]])
    f.setzen(nord[0], nord[1], nord[2], gross[nord[2] - y0:, nord[1] - x0:][:nord[0].shape[0], :nord[0].shape[1]])


def laenge(hoechst, l100=126, l235=208):
    return l100 + (l235 - l100) * np.log(hoechst / 100) / np.log(2.35)


# ==================================================================== HUD Fassung A "Lanze"
def leben_a(f, hp, hoechst, stufe, ep, x=6, y=6):
    """Wappenschild mit grosser Zahl, daraus die Lanze: Blutglas mit Strich je 25 Leben, darunter die goldene Erfahrungsleiste."""
    L = laenge(hoechst)
    knapp = hp <= .25 * hoechst
    bx, by, bh = x + 38, y + 5, 19
    a, b = bx + 11, bx + L + 14
    lang = L + 20 - 13                                     # gerade Kante bis zum Knick
    mitten = [(a + (b - a) * q / hoechst - bx) / lang for q in range(50, int(hoechst), 100)]
    innen = f.metall(lanze(bx, by, L + 20, bh, links=False, tief=13), 3, dazu=[(1, q) for q in mitten] + [(4, 1 - q) for q in mitten])
    f.glas(innen, hp / hoechst, "x", a, b, blei=8, saat=2, fuge=2)
    m, x0, y0 = innen
    ys = np.nonzero(m.any(1))[0]
    ob, hh = (ys[0] + y0) / f.s, len(ys) / f.s
    for i in range(1, int(np.ceil(hoechst / 25))):
        X = a + (b - a) * i * 25 / hoechst
        lang = i % 4 == 0
        voll = i * 25 < hp
        ab = 2.2 if i % 4 == 2 else 0                      # unter der Niete beginnt der Strich erst nach ihrem Knoten
        f.fuellen(rechteck(X - .4, ob + ab, max(1 / f.s, 1.3), hh * (1 if lang else .55) - ab), TINTE if voll else (105, 91, 97))
    # Erfahrung: duenne goldene Leiste, am Ende die Stufe in einer Raute
    ey, el = by + bh + 2, 92
    gold = f.metall(lanze(bx, ey, el, 8, links=False, rechts=False), 1.5)
    f.glas(gold, ep, "x", bx + 8, bx + el - 7, reihe=[GOLD[1], GOLD[1], GOLD[2], GOLD[4], GOLD[5], GOLD[5], GOLD[7], GOLD[7]])
    f.metall(raute(bx + el, ey + 4, 11), 2, GOLD, deck=1)
    f.text(str(stufe), bx + el + .5, ey + .6, GOLD[7], 1, "m")
    # Schild
    w, h = 46, 50
    f.metall(schild(x, y, w, h), 3.5, grund=BLUT[2] if knapp else GRUND, deck=1)
    f.text(str(hp), x + w / 2 + .5, y + 10, HELL, 2, "m")
    f.fuellen(rechteck(x + 12, y + 28, w - 24, max(1 / f.s, .8)), SILBER[2])
    f.text(str(hoechst), x + w / 2 + .5, y + 32, ZWEIT, 1, "m")


def ausdauer(f, y, breite, teile=5, voll=3.6, hoehe=11):
    x = f.b / 2 - breite / 2
    innen = f.metall(lanze(x, y, breite, hoehe, tief=9), 2.4)
    a, b = x + 7, x + breite - 7
    f.glas(innen, voll / teile, "x", a, b, reihe=[SILBER[0], SILBER[0], SILBER[1], SILBER[2], SILBER[3], SILBER[4], SILBER[5], SILBER[5]])
    for i in range(1, teile):
        X = a + (b - a) * i / teile
        f.metall(rechteck(X - 1.5, y + .8, 3, hoehe - 1.6), 1, grund=SILBER[2], deck=1)


def beutel_a(f, silber, schluessel, dreh=(20, 28)):
    w, h = 122, 27
    x, y = f.b - 6 - w, 6
    f.metall(lanze(x, y, w, h, tief=11), 2.6)
    stueck(f, "coin", x + 24, y + h / 2, 26, 23, dreh[0])
    f.text(str(silber), x + 40, y + 7, HELL, 2)
    stueck(f, "key", x + 82, y + h / 2, 20, 24, dreh[1])
    f.text(str(schluessel), x + 95, y + 7, HELL, 2)


def arkade(f, x, y, felder, w=40, h=42, gewaehlt=None, tasten=None, ziel=None, dreh=0):
    """Reihe von Spitzbogen-Nischen unter einem Sims. felder: Namen oder None."""
    f.metall_reihe([bogen(x + i * (w - 2), y, w, h, 12) for i in range(len(felder))], 2.4,
                   [GOLD if i in (gewaehlt, ziel) else SILBER for i in range(len(felder))], deck=.86)
    for i, n in enumerate(felder):
        X = x + i * (w - 2)
        an = i == gewaehlt
        if n:
            f.fuellen(rechteck(X + 5, y + h - 5, w - 10, 1.4), STUFE_TEXT[stufe_von(n)])
            stueck(f, n, X + w / 2, y + h / 2 + .5, w - 5, h - 13, 25 + dreh + i * 9, glanz=.18 if an else 0)
        elif not an:
            f.fuellen(raute(X + w / 2, y + h / 2 + 2, 2.4), SILBER[0])
        if tasten:
            f.text(tasten[i], X + 5, y + h - 14, GOLD[6] if an else ZWEIT)


def munition(f, xr, y, jetzt, rest):
    w = f.text(str(rest), xr, y + 6, ZWEIT, 1, "r", rand=True)
    w += 2 + f.text("/", xr - w - 2, y + 6, ZWEIT, 1, "r", rand=True)
    f.text(str(jetzt), xr - w - 4, y, HELL, 2, "r", rand=True)


def hud_a(f, hp=75, hoechst=100, meldung=True, wechsel=False, dreh=0):
    leben_a(f, hp, hoechst, 3, .62)
    beutel_a(f, 85, 2, (20 + dreh, 28 + dreh))
    karte(f)
    ausdauer(f, 463, 250)
    x = f.b - 6 - (4 * 38 + 2)
    if wechsel:
        schnellwechsel(f, x)
    arkade(f, x, 432, ["blade", "pistol", "blunder", None], gewaehlt=1, tasten=["", "1", "2", "3"], dreh=dreh)
    munition(f, x + 2 * 38, 414 if not wechsel else 414, 5, 7)
    if meldung:
        meldungen(f)
        f.text("[X] to level up", 152, 33.5, GOLD[6], rand=True)
    fadenkreuz(f)


def schnellwechsel(f, x):
    """Q gehalten: die Tasche klappt ueber den Waffen auf; Ziffer tauscht sofort."""
    w, n = 40, 6
    bx = f.b - 6 - (n * (w - 2) + 2)
    y = 346
    f.text("Hold [Q]", bx + 2, y - 13, GOLD[6], 1, rand=True)
    f.text("Bag: press 1-6 to swap", f.b - 8, y - 13, HELL, 1, "r", rand=True)
    arkade(f, bx, y, ["axe", "rifle", "cross", None, None, None], w=w, h=42, tasten=list("123456"), ziel=1)
    # Leitlinie: das Stueck auf 2 kaeme in die gewaehlte Hand
    zx, qx = x + 38 + 20, bx + 38 + 20
    for p in ([(qx, 390), (qx, 397), (zx, 397), (zx, 408)],):
        for (ax, ay), (bx_, by) in zip(p, p[1:]):
            f.fuellen(rechteck(min(ax, bx_) - 1.6, min(ay, by) - 1.6, abs(ax - bx_) + 3.2, abs(ay - by) + 3.2), TINTE)
        for (ax, ay), (bx_, by) in zip(p, p[1:]):
            f.fuellen(rechteck(min(ax, bx_) - .8, min(ay, by) - .8, abs(ax - bx_) + 1.6, abs(ay - by) + 1.6), GOLD[5])


# ==================================================================== HUD Fassung B "Kirchenfenster"
def leben_b(f, hp, hoechst, stufe, ep):
    """Ein Glasfenster je 25 Leben, unten in der Mitte; die Zahl steht links daran auf einem eigenen Schild."""
    n = int(np.ceil(hoechst / 25))
    w = max(18, min(30, 210 / n))
    h, y = 34, 424
    B = n * (w - 2) + 2
    x = f.b / 2 - B / 2
    for i, innen in enumerate(f.metall_reihe([bogen(x + i * (w - 2), y, w, h, w * .72) for i in range(n)], 2.2)):
        f.glas(innen, float(np.clip((hp - i * 25) / 25, 0, 1)), "y", blei=7, saat=i)
    # Sockel: Ausdauer (Silber) ueber Erfahrung (Gold)
    ausdauer(f, y + h + 1, 236, hoehe=10)
    ex = f.b / 2 - 90
    gold = f.metall(lanze(ex, y + h + 12, 180, 6, tief=6), 1.2)
    f.glas(gold, ep, "x", ex + 4, ex + 176, reihe=[GOLD[1], GOLD[1], GOLD[2], GOLD[4], GOLD[5], GOLD[5], GOLD[7], GOLD[7]])
    # Zahl
    zb = 42
    zx = x - zb + 1
    f.metall(lanze(zx, y + 8, zb, h - 8, rechts=False, tief=9), 2.6)
    f.text(str(hp), zx + zb / 2 + 3, y + 14, BLUT[7] if hp <= .25 * hoechst else HELL, 2, "m")
    rx = x + B - 1
    f.metall(raute(rx + 13, y + 21, 17), 2.4, GOLD, deck=1)
    f.text(str(stufe), rx + 13.5, y + 14.5, GOLD[7], 2, "m")


def beutel_b(f, silber, schluessel, dreh=(20, 28)):
    x = f.b - 24
    stueck(f, "coin", x, 22, 34, 30, dreh[0])
    f.text(str(silber), x - 21, 14, HELL, 2, "r", rand=True)
    stueck(f, "key", x, 56, 28, 32, dreh[1])
    f.text(str(schluessel), x - 21, 49, HELL, 2, "r", rand=True)


def waffen_b(f, dreh=0):
    """Nur die Waffe in der Hand gross, die uebrigen klein darueber; Patronen als Zeichen statt als Bruch."""
    w, h = 104, 62
    x, y = f.b - 6 - w, 480 - 6 - h
    f.metall(rechteck(x, y, w, h, 8), 3)
    stueck(f, "pistol", x + w / 2, y + 24, w - 14, h - 21, 15 + dreh, glanz=.12, neig=12)
    f.fuellen(rechteck(x + 10, y + h - 6, w - 20, 1.4), STUFE_TEXT["Common"])
    for i in range(7):
        X = x + 18 + i * 10
        f.fuellen([(X, y + h - 16), (X + 2.5, y + h - 19), (X + 5, y + h - 16), (X + 5, y + h - 9), (X, y + h - 9)], GOLD[5] if i < 5 else SILBER[0])
    for i, (n, t) in enumerate((("blade", ""), ("blunder", "2"), (None, "3"))):
        X = x + 17 + i * 35
        f.metall(raute(X, y - 19, 18), 2.2, deck=.86)
        if n:
            stueck(f, n, X, y - 19, 27, 21, 25 + dreh + i * 9)
        if t:
            f.text(t, X - .5, y - 11, ZWEIT, 1, "m")


def hud_b(f, hp=75, hoechst=100, meldung=True, dreh=0):
    leben_b(f, hp, hoechst, 3, .62)
    beutel_b(f, 85, 2, (20 + dreh, 28 + dreh))
    karte(f)
    waffen_b(f, dreh)
    if meldung:
        meldungen(f)
        f.text("[X] to level up", f.b / 2, 411, GOLD[6], 1, "m", rand=True)
    fadenkreuz(f)


# ==================================================================== Inventar
def abdunkeln(f, anteil, y0=0, y1=480):
    a, b = int(y0 * f.s), int(y1 * f.s)
    f.a[a:b] = np.rint(f.a[a:b] * (1 - anteil) + np.array(GRUND) * anteil).astype(np.uint8)


def nische(f, name, x, y, w, h, spitze=None, an=False, taste="", zahl="", dreh=25):
    f.metall(bogen(x, y, w, h, spitze or min(14, w * .3)), 2.4, GOLD if an else SILBER, deck=.9)
    if name:
        if an:
            m, x0, y0 = f.maske(bogen(x + 4, y + 4, w - 8, h - 8, (spitze or min(14, w * .3)) * .85))
            f.setzen(m, x0, y0, STUFE[stufe_von(name)], .28)
        f.fuellen(rechteck(x + 5, y + h - 5.5, w - 10, 1.6), STUFE_TEXT[stufe_von(name)])
        tief = 9 if taste or zahl else 0
        stueck(f, name, x + w / 2, y + (h - tief) / 2 + 1, w - 7, h - 12 - tief, dreh)
    else:
        f.fuellen(raute(x + w / 2, y + h / 2 + 2, 2.4), SILBER[0])
    if taste:
        f.text(taste, x + 6, y + h - 14, GOLD[6] if an else ZWEIT)
    if zahl:
        f.text(zahl, x + w - 6, y + h - 14, HELL, 1, "r")


BESITZ = [("boots", ""), ("flask", "x3"), ("rosary", ""), ("holster", ""), ("shield", ""), ("eye", ""), ("leech", "x2"), ("heart", "")]
WERTE = [("Health", "75 / 100"), ("Stamina", "5 bars"), ("Melee", "40"), ("Ranged", "35"), ("Speed", "7.3 m/s"), ("Experience", "100%")]


def reiter(f, y, an=1, x=None):
    cx = x or f.b / 2
    for i, t in enumerate(("[Tab] Map", "[G] Equipment")):
        w = 104 if i == 0 else 124
        X = cx - 116 if i == 0 else cx - 8
        f.metall(Form([(X, y + 22), (X + 9, y), (X + w - 9, y), (X + w, y + 22)], [(1, 0), (2, 0)], [1]), 2.4, GOLD if i == an else SILBER, deck=.92)
        f.text(t, X + w / 2, y + 8, GOLD[6] if i == an else ZWEIT, 1, "m")


def inv_a(f):
    """Schrein: links Waffen und Tasche, in der Mitte das Stueck gross im Fenster, rechts die Gegenstaende."""
    abdunkeln(f, .55)
    leben_a(f, 75, 100, 3, .62)
    beutel_a(f, 85, 2)
    x, y, w, h = 28, 66, f.b - 56, 380
    reiter(f, y - 21)
    f.metall(rechteck(x, y, w, h, 10), 3.4, deck=.8)
    # links
    lx = x + 18
    f.text("In hand", lx, y + 14, HELL, 2)
    for i, (n, t) in enumerate((("blade", "LMB"), ("pistol", "1"), ("blunder", "2"), (None, "3"))):
        nische(f, n, lx + i * 60, y + 36, 58, 66, taste=t, dreh=25 + i * 9)
    f.text("Bag 3 / 6", lx, y + 120, HELL, 2)
    for i, n in enumerate(("axe", "rifle", "cross", None, None, None)):
        nische(f, n, lx + (i % 3) * 80, y + 142 + (i // 3) * 74, 78, 72, 14, an=i == 1, dreh=25 + i * 11)
    f.text("Click: equip", lx, y + 304, ZWEIT); f.text("Right click: drop", lx, y + 316, ZWEIT)
    f.text("[Q] swap in a fight", lx, y + 328, ZWEIT)
    # Mitte: Fenster mit dem Stueck
    mw = 210
    mx = f.b / 2 - mw / 2
    my = y + 18
    innen = f.metall(bogen(mx, my, mw, 206, 146), 4, deck=1)
    m, x0, y0 = innen
    gy, gx = np.mgrid[0:m.shape[0], 0:m.shape[1]]
    X, Y = (gx + x0) / f.s, (gy + y0) / f.s
    u, v = np.floor((X + Y * .6) / 21), np.floor((X - Y * .6) / 21)
    nah = np.hypot((X - f.b / 2) / 1.05, Y - (my + 118))
    st = np.array(STUFE["Rare"])
    ton = np.clip(3 - np.floor(nah / 34), 0, 3) * .085 + (((u * 7 + v * 13) % 4) - 1.5) * .02 + .05
    f.setzen(m, x0, y0, np.clip(np.array(GRUND) + st * ton[..., None], 0, 255))
    fug = (((X + Y * .6) % 21) < 1.2) | (((X - Y * .6) % 21) < 1.2)
    f.setzen(m & fug, x0, y0, TINTE)
    stueck(f, "rifle", f.b / 2, my + 116, 190, 150, 25, korn=max(1, int(f.s)))
    ty = my + 216
    f.text("Rifle", f.b / 2, ty, STUFE_TEXT["Rare"], 3, "m")
    f.text("Rare - Ranged", f.b / 2, ty + 28, ZWEIT, 1, "m")
    for i, (a, b, c, gut) in enumerate((("Damage", "70", "+35", 1), ("Shots", "1", "-6", 0), ("Reload", "1.8 s", "+0.4 s", 0))):
        Y = ty + 46 + i * 13
        f.text(a, mx + 18, Y, ZWEIT); f.text(b, mx + 118, Y, HELL, 1, "r")
        f.text(c, mx + mw - 18, Y, (120, 192, 104) if gut else BLUT[6], 1, "r")
    f.text("replaces Pistol [1]", f.b / 2, ty + 92, GOLD[6], 1, "m")
    # rechts
    rx = x + w - 18 - 238
    f.text("Items", rx, y + 14, HELL, 2)
    for i, (n, z) in enumerate(BESITZ):
        nische(f, n, rx + (i % 4) * 60, y + 36 + (i // 4) * 72, 58, 70, zahl=z, dreh=(25, 25, 15, 25, 25, 25, 20, 25)[i])
    f.text("Hunter", rx, y + 196, HELL, 2)
    for i, (a, b) in enumerate(WERTE):
        Y = y + 220 + i * 13
        f.text(a, rx, Y, ZWEIT); f.text(b, rx + 236, Y, HELL, 1, "r"); f.fuellen(rechteck(rx, Y + 9.5, 236, max(1 / f.s, .6)), SILBER[0])
    f.text("Boons", rx, y + 308, HELL, 2)
    f.text("No boons yet", rx, y + 330, ZWEIT)
    f.text("[G] or [Esc] close", x + w - 18, y + h - 20, ZWEIT, 1, "r")


def inv_b(f, dreh=0):
    """Guertel: alles in einer Reihe am unteren Rand, der Kampf darueber bleibt frei und hell."""
    y0 = 366
    leben_a(f, 75, 100, 3, .62)
    beutel_a(f, 85, 2, (20 + dreh, 28 + dreh))
    abdunkeln(f, .82, y0, 480)
    f.metall(Form(rechteck(-8, y0 - 3, f.b + 16, 6), []), 2.6, grund=SILBER[2], deck=1,      # laeuft ueber den Bildrand: Ecken ohne Niete
             dazu=[(0, (8 + q) / (f.b + 16)) for q in (8, f.b / 3, f.b * 2 / 3, f.b - 8)])
    w, h, y = 45, 58, y0 + 22
    gruppen = [("In hand", [("blade", "LMB", ""), ("pistol", "1", ""), ("blunder", "2", ""), (None, "3", "")]),
               ("Bag 3 / 6", [("axe", "1", ""), ("rifle", "2", ""), ("cross", "3", ""), (None, "4", ""), (None, "5", ""), (None, "6", "")]),
               ("Items 8", [(n, "", z) for n, z in BESITZ])]
    ges = 18 * (w - 1) + 2 * 16
    x = (f.b - ges) / 2
    ort = {}
    i = 0
    for t, reihe in gruppen:
        f.text(t, x + 2, y0 + 9, HELL, 1)
        for j, (n, k, z) in enumerate(reihe):
            nische(f, n, x, y, w, h, 13, an=(n == "rifle"), taste=k, zahl=z, dreh=(20, 25, 25, 0, 25, 25, 30, 0, 0, 0, 25, 25, 15, 25, 25, 25, 20, 25)[i] + dreh)
            if n:
                ort[n] = x + w / 2
            x += w - 1
            i += 1
        x += 16
    f.text("Press 1-6: swap     Right click: drop     [Tab] Map     [Esc] close", 14, 466, ZWEIT)
    f.text("Speed 7.3 m/s   Melee 40   Ranged 35", f.b - 14, 466, ZWEIT, 1, "r")
    # Karte zum Stueck
    kw, kh = 178, 122
    kx, ky = min(ort["rifle"] - 40, f.b / 2 - 26 - kw), y0 - kh - 12     # nie ueber das Fadenkreuz
    f.metall(bogen(kx, ky, kw, kh, 22), 3, GOLD, deck=.9)
    f.fuellen([(ort["rifle"] - 6, y0 - 13), (ort["rifle"] + 6, y0 - 13), (ort["rifle"], y0 - 4)], GOLD[5])
    stueck(f, "rifle", kx + 46, ky + 60, 76, 70, 25 + dreh)
    f.text("Rifle", kx + 88, ky + 25, STUFE_TEXT["Rare"], 2)
    f.text("Rare - Ranged", kx + 88, ky + 44, ZWEIT)
    for i, (a, b, c, gut) in enumerate((("Damage", "70", "+35", 1), ("Shots", "1", "-6", 0), ("Reload", "1.8", "+0.4", 0))):
        Y = ky + 58 + i * 12
        f.text(a, kx + 88, Y, ZWEIT); f.text(b, kx + 142, Y, HELL, 1, "r")
        f.text(c, kx + kw - 11, Y, (120, 192, 104) if gut else BLUT[6], 1, "r")
    f.text("[2] swap with Pistol", kx + kw / 2, ky + 103, GOLD[6], 1, "m")
    fadenkreuz(f, 0, 0)


# ==================================================================== Pause
def auswahl(f, t, x, y, an, breite=170):
    if an:
        f.metall(lanze(x - breite / 2, y - 9, breite, 32, tief=16), 2.6, GOLD, deck=.9)
    f.text(t, x, y, GOLD[6] if an else HELL, 2, "m")


NACHT = [(18, 17, 34), (18, 17, 34), (23, 24, 48), (30, 34, 62), (36, 45, 76), (60, 75, 116), (86, 107, 154), (126, 145, 178)]


def pause_a(f):
    """Schrein: schmale Tafel wie bisher, aber als Spitzbogen; oben ein Fenster aus Nachtglas (Rot bleibt dem Leben vorbehalten)."""
    abdunkeln(f, .55)
    w, h = 250, 372
    x, y = f.b / 2 - w / 2, 48
    f.metall(bogen(x, y, w, h, 160), 4, deck=.8)
    k = f.metall(bogen(x + 98, y + 24, 54, 76, 44), 3, deck=1)
    f.glas(k, 1, "y", blei=9, reihe=NACHT)
    f.text("Paused", f.b / 2, y + 108, HELL, 3, "m")
    f.linie([(x + 34, y + 142), (x + w - 34, y + 142)], 3)
    for i, t in enumerate(("Resume", "Settings", "Back to title", "Quit")):
        auswahl(f, t, f.b / 2, y + 170 + i * 46, i == 0, 196)
    f.text("[Esc] back to the game", f.b / 2, y + h + 14, ZWEIT, 1, "m")


def pause_b(f):
    """Seitenfenster: eine hohe Lanzette links ueber die ganze Bildhoehe, rechts bleibt das Spiel zu sehen.
    Die vier Scheiben sind die Lebensanzeige der Fassung B, je 25 Leben eine."""
    abdunkeln(f, .35)
    w = 236
    x, y = 30, 14
    f.metall(bogen(x, y, w, 452, 160), 4, deck=.8)
    scheiben = ((50, 82, 35, 62), (84, 54, 35, 90), (118, 54, 35, 90), (152, 82, 35, 62))
    for i, k in enumerate(f.metall_reihe([bogen(x + dx, y + dy, ww, hh, 26) for dx, dy, ww, hh in scheiben], 2.6, deck=1)):
        f.glas(k, float(np.clip((75 - i * 25) / 25, 0, 1)), "y", blei=8, saat=i)
    cx = x + w / 2
    f.text("Paused", cx, y + 160, HELL, 3, "m")
    f.linie([(x + 30, y + 194), (x + w - 30, y + 194)], 3)
    for i, t in enumerate(("Resume", "Settings", "Back to title", "Quit")):
        auswahl(f, t, cx, y + 222 + i * 48, i == 0, 196)
    f.text("[Esc] back to the game", cx, y + 424, ZWEIT, 1, "m")


BILDER = {
    "hud_a": hud_a, "hud_b": hud_b, "inventar_a": inv_a, "inventar_b": inv_b, "pause_a": pause_a, "pause_b": pause_b,
    "schnellwechsel": lambda f: hud_a(f, meldung=False, wechsel=True),
    "hud_a_knapp": lambda f: hud_a(f, 20, 100, False), "hud_a_235": lambda f: hud_a(f, 177, 235, False),
    "hud_b_knapp": lambda f: hud_b(f, 20, 100, False), "hud_b_235": lambda f: hud_b(f, 177, 235, False),
}

def lupe(q, k):
    return np.repeat(np.repeat(q, k, 0), k, 1)


def blatt_balken(aus):
    """Lebensbalken und Gegnerbalken gross: links heute (Spielbild), daneben die Fassungen, je fuer 75/100, 20/100 und 177/235."""
    grund = np.zeros((480, 854, 3), np.uint8) + np.array((52, 46, 54), np.uint8)
    felder = []
    for hp, hoechst in ((75, 100), (20, 100), (177, 235)):
        f = Flaeche(grund, 2.25); leben_a(f, hp, hoechst, 3, .62)
        g = Flaeche(grund, 2.25); leben_b(g, hp, hoechst, 3, .62)
        felder.append((f.a[0:140, 0:700], g.a[938:1080, 610:1310]))
    b = np.full((3 * 150 + 30, 1430, 3), (38, 34, 40), np.uint8)
    for i, (l, r) in enumerate(felder):
        b[15 + i * 150:15 + i * 150 + l.shape[0], 10:710] = l
        b[15 + i * 150:15 + i * 150 + r.shape[0], 720:1420] = r
    png_schreiben(os.path.join(aus, "blatt_lebensbalken.png"), b)
    alt = png_lesen(os.path.join(HIER, "grund", "kampf.png"))[..., :3]
    neu = welt()
    k = 6
    zeile = lambda q: np.concatenate([lupe(q[y:y + 22, x:x + 52], k) for y, x in ((189, 60), (190, 401), (160, 748))], 1)
    png_schreiben(os.path.join(aus, "blatt_gegnerbalken.png"), np.concatenate([zeile(alt), np.full((8, 3 * 52 * k, 3), 90, np.uint8), zeile(neu)], 0))


STELLEN = [("Schild", "hud_a", 0, 0), ("Lebensbalken, Stufe", "hud_a", 240, 10), ("Geldfeld", "hud_a", 1720, 0), ("Ausdauer", "hud_a", 670, 950),
           ("Waffenfelder", "hud_a", 1640, 950), ("Karte", "hud_a", 0, 780), ("Pause: Bogenansatz", "pause_b", 50, 290),
           ("Pause: Lebensscheiben", "pause_b", 170, 145), ("Pause: Auswahl", "pause_b", 100, 480), ("Inventar: Ecke, Feld", "inventar_a", 55, 140),
           ("Inventar: Fenster", "inventar_a", 700, 400), ("Inventar: Reiter", "inventar_a", 860, 90)]


def blatt_nieten(alt, neu, aus, b=200, h=130, k=3):
    """Vergleich der Nieten: je Stelle links Runde 1, rechts Runde 2, dreifach vergroessert aus den Bildern 1920 x 1080."""
    B, H = b * k, h * k
    f = Flaeche(np.full((480, 854, 3), (30, 26, 34), np.uint8), 1)
    f.H, f.W = 40 + 6 * (H + 34), 4 * B + 70
    f.a = np.full((f.H, f.W, 3), (30, 26, 34), np.uint8)
    for i, (t, n, x, y) in enumerate(STELLEN):
        X, Y = 10 + (i % 2) * (2 * B + 40), 40 + (i // 2) * (H + 34)
        for j, o in enumerate((alt, neu)):
            q = png_lesen(os.path.join(o, n + "_1920x1080.png"))[y:y + h, x:x + b, :3]
            f.a[Y:Y + H, X + j * (B + 10):X + j * (B + 10) + B] = lupe(q, k)
            f.text(("Runde 1: " if j == 0 else "Runde 2: ") + t, X + j * (B + 10), Y - 20, GOLD[6] if j else ZWEIT, 2)
    f.speichern(os.path.join(aus, "blatt_nieten.png"))


def film(ordner, name, bilder=130):
    """Eine volle Drehung (5,2 s bei 25 Bildern) als Einzelbilder; den Film baut ffmpeg (siehe README)."""
    os.makedirs(ordner, exist_ok=True)
    for i in range(bilder):
        f = Flaeche(welt(), 2.25)
        BILDER_DREH[name](f, 360 * i / bilder)
        f.speichern(os.path.join(ordner, f"b{i:03d}.png"))


BILDER_DREH = {"inventar_b": lambda f, d: inv_b(f, d), "hud_a": lambda f, d: hud_a(f, dreh=d)}


if __name__ == "__main__":
    a = sys.argv[1:]
    nur = a[a.index("--nur") + 1].split(",") if "--nur" in a else [n for n in BILDER if not n.startswith("hud_a_") and not n.startswith("hud_b_")]
    aus = a[a.index("--aus") + 1] if "--aus" in a else os.path.join(HIER, "ansichten")
    os.makedirs(aus, exist_ok=True)
    if "--nietenblatt" in a:                               # Ordner mit den Bildern der Runde 1
        blatt_nieten(a[a.index("--nietenblatt") + 1], aus, aus)
        sys.exit()
    if "--film" in a:
        film(aus, nur[0])
        sys.exit()
    if "--nur" not in a:
        blatt_balken(aus)
    for n in nur:
        for s in ((1, 2.25) if "--gross" in a else (1,)):
            f = Flaeche(welt(), s)
            BILDER[n](f)
            f.speichern(os.path.join(aus, f"{n}_{f.W}x{f.H}.png"))
            print(f"{n} {f.W}x{f.H} veraendert {f.verdeckung() * 100:.1f} %, {len(f.nieten)} Nieten", *f.nieten_pruefen(), sep="\n  ")
