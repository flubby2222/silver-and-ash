"""Formen fuer Stachelgrube und Bruecke (Issue #1467) auf dem Bausatz `tools/models/bauteil_kit.py`.

Ein System in Metern, Raster 2 x 2 m je Zelle (Level.CellSize):
  * Die Grube ist 1,0 m tief, wie das Zeichen '_' im Level-Format (LevelParser.PitFloorHeight = -1).
  * Jedes Stueck hat seinen Ursprung auf der Grubensohle; der Levelboden liegt darum bei y = 1,0.
  * `grube_rand` ist ein 2 m langes Stueck Kante (Grube auf der +z-Seite), `grube_ecke` die aeussere Ecke (Grube nach
    -x und +z), `grube_boden_*` eine Zellenflaeche mit Stacheln (`_leer`: unter Bruecken), `bruecke_*_4` eine Bruecke ueber zwei Grubenzellen.
Achsen wie im Spiel (x seitlich, y oben, z vorn). Wird importiert, erzeugt selbst nichts.
"""

import math

import numpy as np

import bauteil_kit as kit
from bauteil_kit import Stueck, mauer, v3

TIEF = 1.0                      # Grubentiefe
OBEN = 1.0625                   # Oberkante der Randsteine: 6 cm ueber dem Boden - als Kante sichtbar, noch begehbar
UNTER = 0.875                   # Unterkante der Randsteine und des Brueckenbelags
NASE = -0.0625                  # so weit hinter der Kante steht die Grubenwand (Schattenfuge unter dem Randstein)
HINTEN = -0.3125                # so weit reichen Wand und Randstein in die Nachbarzelle


# --- Farben und Arten (Ergaenzung zum Bausatz) --------------------------------------------------------------------------

R = kit.REIHEN
# Farben aus der Hauptpalette und den beiden in #1401 angenommenen Reihen "Tür Holz" (Tuerfluegel, Farbregel 7) und
# "Eisen mitte" (Schmiedeeisen der Gelaender). Neu sind nur die zwei Schnittholz-Toene HELLHOLZ (vor einem Einbau in die
# Palette aufzunehmen).
# Spiess: Schaft wie das Eisen der Gelaender. Die angeschliffene Spitze glaenzt auf zwei Seiten in den hellen, kuehlen Stufen
# Silber (klein, mit Zweck: Gefahr); die rosigen Stein-Stufen lasen sich wie Knochen, das Eisen 6 blau wie Eis.
def silber(c):
    """Silber wie im HUD (Art Bible, "Silber"): Stufe der Reihe Eisen, zu 80 % nach Grau entsaettigt."""
    grau = 0.299 * c[0] + 0.587 * c[1] + 0.114 * c[2]
    return tuple(int(round(0.2 * k + 0.8 * grau)) for k in c)


R["Spiess"] = R["Eisen mitte"][:6] + [silber(R["Eisen"][5]), silber(R["Eisen"][6])]
# Pfahl: dunkle Rinde aus dem Tuerholz, die frische Schnittflaeche oben blass und entsaettigt. Die hellen Stufen der Reihe
# Holz sahen im Licht golden aus, also wie Beute.
HELLHOLZ = [(129, 107, 87), (157, 136, 111)]
R["Spitzholz"] = R["Tür Holz"][:6] + HELLHOLZ
# Knochen: Stufen der Reihe Stein, nur das Licht aus der Reihe Haut/Knochen (deren mittlere Stufen sind gruen wie die
# Beutestufe Common; Knochen liegen im Dreck und leuchten nicht)
R["Knochen"] = [R["Stein"][0], R["Stein"][3], R["Stein"][8], R["Stein"][11], R["Stein"][14], R["Haut/Knochen"][6]]


def _wand(U, V, P, N, d):
    """Grubenwand: Mauerwerk wie im Level, nach unten dunkler (der Blick liest die Tiefe an der Helligkeit)."""
    s = mauer(U, V, d, 7, lage=0.25, laenge=0.5, samen=11)
    return s - np.round(np.clip((0.875 - P[..., 1]) / 0.875, 0, 1) * 4)


def _sohle(U, V, P, N, d):
    """Grubensohle: die Bodenkachel des Spiels, fuenf Stufen dunkler, mit groben Dreckflecken."""
    t = kit.m_boden(U, V, P, N, d)
    dreck = kit.zufall(np.floor(U * d / 9), np.floor(V * d / 7), samen=41)
    return t - 5 - (dreck > 0.72) - (dreck > 0.9)


def _schaft(U, V, P, N, d):
    """Spiess-Schaft: dunkles Eisen, die zum Licht gedrehten Seiten eine Stufe heller, unten Rost."""
    fleck = kit.zufall(np.floor(U * d / 4), np.floor(V * d / 6), samen=51)
    s = 3 + (np.abs(N[..., 0]) > 0.5).astype(int)
    return np.where((P[..., 1] < 0.3) & (fleck > 0.55), 2, s)


def _klinge(U, V, P, N, d):
    """Angeschliffene Spitze: zwei Seiten blank und kuehl, zwei dunkel - der harte Sprung liest sich als Metall."""
    hell = (N[..., 0] > 0.0) == (N[..., 2] > 0.0)
    return np.where(hell, 7 - (P[..., 1] < 0.7).astype(int), 5)


def _rinde(U, V, P, N, d):
    """Entrindeter Stamm: senkrechte Faserstreifen in zwei bis drei Stufen."""
    f = kit.welle(U * d / 3.0, V * d / 22.0, samen=61)
    return 2.4 + np.round(f * 1.3)


def _spitz(U, V, P, N, d):
    """Frisch angespitzt: helle Schnittflaechen, die oberste Spitze dunkler (feuergehaertet)."""
    f = kit.zufall(np.floor(U * d / 2), np.floor(V * d / 7), samen=63)
    return 5 + (f > 0.55).astype(int) + (P[..., 1] > 0.82).astype(int) - (f < 0.2).astype(int)


def _knochen(U, V, P, N, d):
    f = kit.zufall(np.floor(U * d / 3), np.floor(V * d / 3), samen=67)
    return 3 + (f > 0.75).astype(int) - (f < 0.2).astype(int)


def _keil(grund, samen):
    def m(U, V, P, N, d):
        return grund + kit.flecken(U, V, d, samen)
    return m


kit.ARTEN.update({
    "grubenwand": ("Stein", 1, 13, 4.0, 2, _wand),
    "sohle": ("Stein", 1, 9, 3.0, 0, _sohle),
    "rand": ("Stein", 2, 14, 4.0, 3, lambda U, V, P, N, d: mauer(U, V, d, 13, lage=9, laenge=0.5, fuge=-8, samen=12,
                                                                versatz=False)),
    # Aussenkante des Randsteins (6 cm ueber dem Boden): hell, sie ist aus flachem Blickwinkel die Linie, die den Rand zeigt
    "kante": ("Stein", 11, 14, 0.5, 0, lambda U, V, P, N, d: mauer(U, V, d, 14, lage=9, laenge=0.5, fuge=-3, samen=14,
                                                                   versatz=False)),
    "keil_h": ("Stein", 2, 14, 4.0, 3, _keil(11, 71)),
    "keil_d": ("Stein", 2, 14, 4.0, 3, _keil(9, 73)),
    "schaft": ("Spiess", 1, 5, 1.6, 0, _schaft),
    "klinge": ("Spiess", 4, 7, 0.6, 1, _klinge),
    "rinde": ("Spitzholz", 1, 4, 2.0, 0, _rinde, 1),
    "spitz": ("Spitzholz", 3, 7, 1.2, 0, _spitz, 3),
    "knochen": ("Knochen", 1, 5, 2.6, 1, _knochen),
    # Stirnseite der Bohlen: ruhig und dunkel; Jahresringe auf 6 x 16 Pixeln lasen sich als Schnitzfries
    "brettende": ("Tür Holz", 0, 3, 1.0, 1, lambda U, V, P, N, d: 2 + 0 * U),
    "loch": ("Knochen", 0, 1, 0.0, 0, lambda U, V, P, N, d: 0 * U + 1),
})


# --- Hilfskoerper -------------------------------------------------------------------------------------------------------

def rot_y(grad):
    a = math.radians(grad)
    return np.array(((math.cos(a), 0, math.sin(a)), (0, 1, 0), (-math.sin(a), 0, math.cos(a))))


def quer_prisma(st, punkte_zy, x0, x1, art, seiten=None, deckel="verdeckt", insel=None, dichte=1.0):
    """Profil in der z-y-Ebene entlang x ausgezogen."""
    st.prisma([(x0, y, z) for z, y in punkte_zy], (x1 - x0, 0, 0), art, deckel=deckel, seiten=seiten, insel=insel,
              dichte=dichte)


def balken(st, a, b, breit, hoch, art, ende="hirn", insel=None, seiten_frei=None):
    """Kantholz von a nach b, Querschnitt breit (x) x hoch, Faser entlang."""
    a, b = v3(a), v3(b)
    t = (b - a) / np.linalg.norm(b - a)
    s = np.cross(t, (0, 1, 0))
    if np.linalg.norm(s) < 1e-6:
        s = v3((1, 0, 0))
    s /= np.linalg.norm(s)
    u = np.cross(s, t)
    ecken = [a + s * breit / 2 * i + u * hoch / 2 * j for i, j in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    st.prisma(ecken, b - a, art, deckel=ende, faser=t, insel=insel, seiten=seiten_frei)


def kasten(st, mitte, halb, art, R_=None, insel=None, weg=()):
    """Quader um `mitte`, gedreht mit der Matrix R_. weg: nie sichtbare Seiten (0..5 = x-, x+, y-, y+, z-, z+)."""
    R_ = np.eye(3) if R_ is None else R_
    m, h = v3(mitte), v3(halb)
    e = {(i, j, k): m + R_ @ (h * (i, j, k)) for i in (-1, 1) for j in (-1, 1) for k in (-1, 1)}
    st.koerper()
    for n, (achse, wert) in enumerate(((0, -1), (0, 1), (1, -1), (1, 1), (2, -1), (2, 1))):
        rest = [x for x in range(3) if x != achse]
        pts = []
        for p, q in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
            k = [0, 0, 0]
            k[achse], k[rest[0]], k[rest[1]] = wert, p, q
            pts.append(e[tuple(k)])
        st.f(pts, "verdeckt" if n in weg else art, insel=None if insel is None else (insel, n))


def ring(mitte, r, n, achse=(0, 1, 0), dreh=0.0, rz=None):
    """Vieleck mit n Ecken um `mitte`, senkrecht zu `achse`; rz: zweiter Halbmesser (Ellipse)."""
    a = v3(achse) / np.linalg.norm(achse)
    s = np.cross(a, (0, 0, 1))
    s /= np.linalg.norm(s)
    t = np.cross(s, a)
    return [v3(mitte) + s * r * math.cos(dreh + 2 * math.pi * i / n) + t * (rz or r) * math.sin(dreh + 2 * math.pi * i / n)
            for i in range(n)]


def kegel(st, ringe, spitze, arten, insel, boden="verdeckt"):
    """Mantel aus Ringen, oben in eine Spitze; arten je Abschnitt (Ringe - 1) und eine fuer die Spitze."""
    st.koerper()
    n = len(ringe[0])
    st.f(ringe[0], boden)
    for s in range(len(ringe) - 1):
        for i in range(n):
            j = (i + 1) % n
            st.f([ringe[s][i], ringe[s][j], ringe[s + 1][j], ringe[s + 1][i]], arten[s],
                 insel=(insel, "r%d" % s, i), dichte=1.0)
    for i in range(n):
        st.f([ringe[-1][i], ringe[-1][(i + 1) % n], spitze], arten[-1], insel=(insel, "s", i))


# --- Rand, Ecke, Sohle --------------------------------------------------------------------------------------------------

def _randstein(st, x0, x1, insel):
    """Ein Deckstein der Kante, zur Grube angefast."""
    quer_prisma(st, [(HINTEN, UNTER), (0.0, UNTER), (0.0, OBEN - 0.03125), (-0.03125, OBEN), (HINTEN, OBEN)], x0, x1,
                "rand", seiten=["rand", "rand", "rand", "rand", "kante"], deckel="rand", insel=insel)


def randreihe(st, von=-1.0, bis=1.0, laenge=0.5):
    x = von
    while x < bis - 1e-6:
        _randstein(st, x + 1 / 128, x + laenge - 1 / 128, ("stein", round(x % 1.0, 2)))
        x += laenge


def wandflaeche(st, x0, x1, z0, z1, y1=UNTER + 1 / 32, insel="wand"):
    """Mauer unter dem Randstein; nur die Seite zur Grube bekommt Atlasplatz."""
    quer_prisma(st, [(z0, 0.0), (z1, 0.0), (z1, y1), (z0, y1)], x0, x1, "grubenwand",
                seiten=["verdeckt", "grubenwand", "verdeckt", "verdeckt"], insel=insel)


def sockelreihe(st, von=-1.0, bis=1.0, z=NASE):
    """Vorspringende Fussschicht aus groben Bloecken."""
    x = von
    for i, b in enumerate((0.625, 0.75, 0.625)):
        h = (0.1875, 0.15625, 0.1875)[i]
        quer_prisma(st, [(z - 1 / 32, 0.0), (z + 1 / 32, 0.0), (z + 1 / 32, h - 1 / 32), (z, h), (z - 1 / 32, h)],
                    x + 1 / 128, x + b - 1 / 128, "stirn",
                    seiten=["verdeckt", "stirn", "stirn", "stirn", "verdeckt"], deckel="stirn", insel=("sockel", i))
        x += b


def _sohlstreifen(st, x0, x1, z0, z1):
    """Sohle zwischen der Zellenkante und der zurueckgesetzten Wand, damit dort kein Schlitz ins Leere bleibt."""
    st.quader((x0, -0.0625, z0), (x1, 0.0, z1), "verdeckt", oben="sohle")


def grube_rand():
    st = Stueck("grube_rand")
    st.naht += [(0, -1.0), (0, 1.0)]
    wandflaeche(st, -1.0, 1.0, HINTEN + 1 / 64, NASE)          # Rueckseite nicht in der Ebene des Randsteins
    _sohlstreifen(st, -1.0, 1.0, NASE, 0.0)
    randreihe(st)
    sockelreihe(st)
    return st


def grube_ecke():
    """Aeussere Ecke einer rechteckigen Grube: Eckstein samt Mauer, Grube nach -x und +z."""
    st = Stueck("grube_ecke")
    _randstein(st, 1 / 128, -HINTEN, "eck")
    wandflaeche(st, 0.0, -HINTEN - 1 / 64, HINTEN + 1 / 64, NASE, insel="eckwand")
    x0, x1 = -NASE, -HINTEN - 1 / 32                # keine der Stirnflaechen liegt mit einer anderen in einer Ebene
    kasten(st, ((x0 + x1) / 2, (UNTER + 1 / 32) / 2, NASE / 2 - 1 / 64),
           ((x1 - x0) / 2, (UNTER + 1 / 32) / 2, -NASE / 2 + 1 / 128), "grubenwand", insel="eckfuss")
    _sohlstreifen(st, 0.0, -NASE, NASE, 0.0)
    return st


def _sohlplatte(st):
    st.quader((-1.0, -0.0625, -1.0), (1.0, 0.0, 1.0), "verdeckt", oben="sohle")
    st.naht += [(0, -1.0), (0, 1.0), (2, -1.0), (2, 1.0)]


def _zufall(i, k):
    return float(kit.zufall(np.array(i), np.array(k), samen=83))


def grube_boden_eisen():
    """Fassung A: Schmiedeeisen. Fuenf Flacheisen mit je fuenf vierkantigen Spiessen im geraden Raster - gebaut, nicht
    gewachsen (Gegenstueck zu den schiefen Pfaehlen). Die Vierkante stehen ueber Eck, so zeigt jeder Spiess eine helle und
    eine dunkle Seite; die lange angeschliffene Spitze bleibt auch 9 m entfernt ein heller Strich."""
    st = Stueck("grube_boden_eisen")
    _sohlplatte(st)
    for r in range(5):
        z = -0.8 + 0.4 * r
        kasten(st, (0, 0.012, z), (0.95, 0.012, 0.04), "eisen", insel="band", weg=(2,))
        for k in range(5):
            x = -0.8 + 0.4 * k
            h = 0.90 + 0.07 * _zufall(r, k)
            wurf = _zufall(r + 7, k + 3)
            schief = v3(((wurf - 0.5) * 0.07 if wurf > 0.8 or wurf < 0.2 else 0.0, 0, (_zufall(k, r) - 0.5) * 0.03))
            p = v3((x, 0, z))
            def q(y, rr):
                c = p + schief * (y / h) ** 2
                return ring((c[0], y, c[2]), rr, 4)
            kegel(st, [q(0.02, 0.052), q(0.62, 0.042)], p + schief + (0, h, 0), ["schaft", "klinge"],
                  ("spiess", (r + k) % 2))
    return st


def _schaedel(st, ort, dreh, neig=0.0, insel="schaedel"):
    """Kleiner Schaedel (0,2 m): Hirnschale aus Ringen, Kiefer, zwei dunkle Augenhoehlen. Blickt nach +z, gedreht um y."""
    R_ = rot_y(dreh)
    if neig:
        a = math.radians(neig)
        R_ = R_ @ np.array(((1, 0, 0), (0, math.cos(a), -math.sin(a)), (0, math.sin(a), math.cos(a))))
    o = v3(ort)
    T = lambda p: o + R_ @ v3(p)                                                                        # noqa: E731
    ringe = []
    for y, rx, rz, z in ((0.045, 0.055, 0.065, 0.0), (0.085, 0.092, 0.105, -0.008), (0.14, 0.095, 0.11, -0.012),
                         (0.185, 0.062, 0.075, -0.018)):
        ringe.append([T((rx * math.cos(math.pi / 8 + math.pi / 4 * i), y, z + rz * math.sin(math.pi / 8 + math.pi / 4 * i)))
                      for i in range(8)])
    st.ringe(ringe, "knochen", deckel=("knochen", "knochen"), insel=insel)
    kasten(st, T((0, 0.035, 0.048)), (0.048, 0.035, 0.04), "knochen", R_, insel=insel + "k")
    for s in (-1, 1):
        kasten(st, T((0.037 * s, 0.093, 0.092)), (0.024, 0.022, 0.012), "loch", R_, insel=insel + "a")
    kasten(st, T((0, 0.055, 0.092)), (0.008, 0.014, 0.006), "loch", R_, insel=insel + "n")


def _knochen_lang(st, a, b, r=0.022, insel="bein"):
    a, b = v3(a), v3(b)
    t = (b - a) / np.linalg.norm(b - a)
    st.ringe([ring(a, r, 4, t), ring(b, r * 0.85, 4, t)], "knochen", deckel=("knochen", "knochen"), insel=insel)
    for e, s in ((a, -1), (b, 1)):
        st.ringe([ring(e - t * 0.028, r * 1.15, 4, t), ring(e + t * 0.01 * s, r * 1.9, 4, t),
                  ring(e + t * 0.028, r * 1.15, 4, t)], "knochen", deckel=("knochen", "knochen"), insel=insel + "kopf")


def _rippen(st, ort, dreh):
    """Ein liegender Brustkorb-Rest: Wirbelsaeule und vier Rippenboegen."""
    R_ = rot_y(dreh)
    o = v3(ort)
    T = lambda p: o + R_ @ v3(p)                                                                        # noqa: E731
    _knochen_lang(st, T((0, 0.03, -0.24)), T((0, 0.05, 0.24)), 0.024, "wirbel")
    for i, z in enumerate((-0.17, -0.06, 0.05, 0.16)):
        gr = 1.0 - 0.12 * abs(i - 1.5)
        for s in ((-1, 1) if i != 3 else (1,)):
            pts = [(0, 0.04, z), (0.16 * s * gr, 0.14 * gr, z), (0.21 * s * gr, 0.02, z + 0.02)]
            for a, b in zip(pts, pts[1:]):
                t = v3(b) - v3(a)
                t /= np.linalg.norm(t)
                st.ringe([ring(T(v3(a) - t * 0.01), 0.015, 4, R_ @ t), ring(T(v3(b) + t * 0.01), 0.013, 4, R_ @ t)],
                         "knochen", deckel=("knochen", "knochen"), insel="rippe%d" % i)


def _pfahl(st, fuss, h, neig, richtung, rad, insel):
    """Angespitzter Pfahl: Rindenschaft, helle Spitze."""
    a = v3((math.cos(richtung) * math.sin(neig), math.cos(neig), math.sin(richtung) * math.sin(neig)))
    f = v3(fuss)
    q = lambda s, r: ring(f + a * s, r, 5, a)                                                            # noqa: E731
    lang = h / a[1]
    ringe = [q(-0.02, rad), q(lang * 0.66, rad * 0.9)]
    kegel(st, ringe, f + a * lang, ["rinde", "spitz"], insel)
    return f + a * lang


def _pfaehle(name, knochen):
    st = Stueck(name)
    _sohlplatte(st)
    n = 0
    frei = {(1, 2)} if knochen else set()
    for i in range(4):
        for k in range(4):
            if (i, k) in frei:
                continue
            x = -0.72 + 0.48 * i + (_zufall(i, k + 20) - 0.5) * 0.26
            z = -0.72 + 0.48 * k + (_zufall(i + 20, k) - 0.5) * 0.26
            h = 0.74 + 0.22 * _zufall(i + 40, k)
            neig = math.radians(4 + 14 * _zufall(i, k + 40))
            rad = 0.062 + 0.02 * _zufall(i + 60, k)
            _pfahl(st, (x, 0, z), h, neig, 2 * math.pi * _zufall(i, k + 60), rad, ("pfahl", n % 4))
            n += 1
    # zwei kurze Querholzer, die an den Fuessen verkeilt sind
    balken(st, (-0.9, 0.05, -0.28), (0.15, 0.07, -0.18), 0.09, 0.08, "rinde", ende="spitz", insel="quer")
    balken(st, (-0.1, 0.05, 0.56), (0.88, 0.06, 0.5), 0.09, 0.08, "rinde", ende="spitz", insel="quer2")
    if knochen:
        ox, oz = -0.24, 0.24
        _rippen(st, (ox, 0.0, oz), 55)
        _schaedel(st, (ox + 0.34, 0.0, oz + 0.16), 160, 0)
        _knochen_lang(st, (0.45, 0.03, -0.62), (0.78, 0.03, -0.30))
        _knochen_lang(st, (-0.82, 0.03, 0.72), (-0.50, 0.04, 0.86))
        _knochen_lang(st, (-0.62, 0.03, -0.66), (-0.40, 0.20, -0.56))
        spitze = _pfahl(st, (0.46, 0, 0.14), 0.90, math.radians(5), 1.0, 0.075, ("pfahl", "kopf"))
        _schaedel(st, (spitze[0] - 0.005, spitze[1] - 0.17, spitze[2]), 25, -22, insel="kopf")
    return st


def grube_boden_pfaehle():
    return _pfaehle("grube_boden_pfaehle", True)


def grube_boden_pfaehle_ohne():
    return _pfaehle("grube_boden_pfaehle_ohne", False)


def grube_boden_leer():
    """Zellenflaeche ohne Stacheln, fuer die Zellen unter einer Bruecke: Die Stacheln (bis 0,97 m) staeken sonst durch Bogen und
    Sprengwerk, und unter dem Deck (lichte Hoehe 0,87 m) kommt kein Spieler durch. Etwas Schutt und ein Knochen."""
    st = Stueck("grube_boden_leer")
    _sohlplatte(st)
    for x, z, b, h, t, dreh in ((-0.55, -0.35, 0.13, 0.07, 0.1, 25), (-0.3, -0.5, 0.07, 0.04, 0.06, -40),
                                (0.45, 0.5, 0.17, 0.08, 0.11, 70), (0.62, 0.24, 0.06, 0.035, 0.07, 10)):
        kasten(st, (x, h - 0.008, z), (b, h, t), "grubenwand", rot_y(dreh), insel="schutt%d" % (b > 0.1))
    _knochen_lang(st, (0.1, 0.03, -0.1), (0.42, 0.035, -0.28))
    return st


# --- Bruecken -----------------------------------------------------------------------------------------------------------

def _widerlager(st, ende, sill_von):
    """Mauer unter dem Bruckenende (buendig mit der Grubenwand der Nachbarzellen) und der Schwellstein obenauf.
    ende = +1 oder -1 (z = +-2)."""
    a, b = sorted((ende * (2.0 - NASE), ende * (2.0 - HINTEN - 1 / 64)))
    pts = [(a, 0.0), (b, 0.0), (b, UNTER + 1 / 32), (a, UNTER + 1 / 32)]
    seiten = ["verdeckt", "verdeckt", "verdeckt", "verdeckt"]
    seiten[1 if ende < 0 else 3] = "grubenwand"                 # die Seite zur Grube
    quer_prisma(st, pts, -1.0, 1.0, "grubenwand", seiten=seiten, insel="widerlager")
    _sohlstreifen(st, -1.0, 1.0, *sorted((ende * 2.0, ende * (2.0 - NASE))))
    s0, s1 = sorted((ende * sill_von, ende * (2.0 - HINTEN)))
    for i in range(4):
        x = -1.0 + 0.5 * i
        kasten(st, (x + 0.25, (UNTER + OBEN) / 2, (s0 + s1) / 2), (0.25 - 1 / 128, (OBEN - UNTER) / 2, (s1 - s0) / 2),
               "rand", insel="sill%d" % (i % 2))


def _keilstein(st, cy, r, aussen, t0, t1, x, art, insel):
    """Ein Keil des Bogens. Abwicklung je Flaeche: u laengs (x oder Bogen), v quer; die Fugenflaechen sieht niemand."""
    def p(px, t, rr):
        return v3((px, cy + math.cos(t) * rr, math.sin(t) * rr))
    w = (t1 - t0) * r
    dick = aussen - r
    st.koerper()
    st.f([p(-x, t0, r), p(x, t0, r), p(x, t1, r), p(-x, t1, r)], art, uv=[(0, 0), (2 * x, 0), (2 * x, w), (0, w)],
         insel=(insel, "unten"), dichte=1.0)
    st.f([p(-x, t0, aussen), p(x, t0, aussen), p(x, t1, aussen), p(-x, t1, aussen)], art,
         uv=[(0, 0), (2 * x, 0), (2 * x, w), (0, w)], insel=(insel, "oben"), dichte=0.35)
    for t in (t0, t1):
        st.f([p(-x, t, r), p(x, t, r), p(x, t, aussen), p(-x, t, aussen)], "verdeckt")
    w2 = (t1 - t0) * aussen
    for px in (-x, x):
        st.f([p(px, t0, r), p(px, t1, r), p(px, t1, aussen), p(px, t0, aussen)], art,
             uv=[((w2 - w) / 2, 0), ((w2 + w) / 2, 0), (w2, dick), (0, dick)], insel=(insel, "stirn"))


def bruecke_stein():
    """Steinbruecke, 4 m Spannweite, 2 m breit: flacher Segmentbogen auf Kaempfersteinen, Zwickel, Deckplatten, Bordsteine."""
    st = Stueck("bruecke_stein_4")
    a, h, dicke = 1.875, 0.5625, 0.1875
    y_kaempfer = 0.125
    scheitel = y_kaempfer + h
    r = (a * a + h * h) / (2 * h)
    cy = scheitel - r
    tmax = math.asin(a / r)
    for e in (-1, 1):
        _widerlager(st, e, 2.0)
        z0, z1 = sorted((e * (a - 0.0625), e * (2.0 - NASE + 1 / 16)))
        kasten(st, (0, 0.09, (z0 + z1) / 2), (1.0 - 1 / 128, 0.09, (z1 - z0) / 2), "rand", insel="kaempfer", weg=(2,))
        st.naht += [(2, e * 2.3125)]
    n = 13
    for i in range(n):
        t0 = -tmax + 2 * tmax * i / n + 0.0035
        t1 = -tmax + 2 * tmax * (i + 1) / n - 0.0035
        mitte = i == n // 2
        aussen = r + dicke + (0.03 if mitte else 0.0)
        _keilstein(st, cy, r, aussen, t0, t1, 1.0 + (1 / 64 if mitte else 0.0), "keil_h" if i % 2 else "keil_d",
                   "schluss" if mitte else ("keil", i % 2))
    # Zwickel: zwischen Bogenruecken und Belag, 1/16 hinter den Keilsteinen
    aussen = r + dicke - 0.02
    ruecken = [(math.sin(-tmax + 2 * tmax * i / 12) * aussen, cy + math.cos(-tmax + 2 * tmax * i / 12) * aussen)
               for i in range(13)]
    ys = ruecken[0][1]
    pts = [(-(2.0 - NASE + 1 / 16), ys)] + ruecken + [(2.0 - NASE + 1 / 16, ys), (2.0 - NASE + 1 / 16, UNTER + 1 / 32),
                                                      (-(2.0 - NASE + 1 / 16), UNTER + 1 / 32)]
    quer_prisma(st, pts, -0.9375, 0.9375, "grubenwand", seiten=["verdeckt"] * len(pts), deckel="grubenwand",
                insel="zwickel")
    # Deckplatten mit leichtem Ueberstand
    for i in range(8):
        z = -2.0 + 0.5 * i
        kasten(st, (0, (UNTER + OBEN - 1 / 128) / 2, z + 0.25), (1.03125, (OBEN - 1 / 128 - UNTER) / 2, 0.25 - 1 / 128),
               "platte", insel="platte%d" % (i % 2), weg=(2,))
    for s in (-1, 1):
        for i in range(8):
            z = -2.0 + 0.5 * i
            kasten(st, (s * 0.90625, 1.085, z + 0.25), (0.09375, 0.09, 0.25 - 1 / 96), "rand", insel="bord%d" % (i % 2), weg=(2,))
    return st


def bruecke_holz():
    """Holzbruecke, 4 m Spannweite, 2 m breit: zwei Laengstraeger auf Schwellsteinen, Sprengwerk mit Spannriegel,
    Bohlenbelag, Randbalken mit Holznaegeln."""
    st = Stueck("bruecke_holz_4")
    for e in (-1, 1):
        _widerlager(st, e, 1.875)
        for x in (-0.75, 0.75):
            z0, z1 = sorted((e * 1.8125, e * (2.0 - NASE + 1 / 16)))
            kasten(st, (x, 0.125, (z0 + z1) / 2), (0.15625, 0.125, (z1 - z0) / 2), "rand", insel="kragstein")
    for x in (-0.75, 0.75):
        balken(st, (x, 0.8125, -2.1875), (x, 0.8125, 2.1875), 0.1875, 0.25, "holz", insel=("traeger", 0))
        for e in (-1, 1):
            balken(st, (x, 0.19, e * 1.96), (x, 0.705, e * 1.03), 0.125, 0.14, "holz", insel=("strebe", 0))
            for s in (-1, 1):
                kasten(st, (x + s * 0.095, 0.755, e * 1.07), (0.008, 0.075, 0.03), "eisen", insel="band")
                for dy in (-0.04, 0.04):
                    kasten(st, (x + s * 0.106, 0.755 + dy, e * 1.07), (0.008, 0.012, 0.012), "eisen", insel="niet")
        balken(st, (x, 0.63, -1.12), (x, 0.63, 1.12), 0.14, 0.14, "holz", insel=("riegel", 0))
    n = 15
    for i in range(n):
        z = -1.875 + 0.25 * i + 0.125
        hub = (_zufall(i, 90) - 0.5) * 0.012
        links = -1.0 - (_zufall(i, 91) - 0.5) * 0.07
        rechts = 1.0 + (_zufall(i, 92) - 0.5) * 0.07
        balken(st, (links, 0.982 + hub, z), (rechts, 0.982 + hub, z), 0.25 - 1 / 64, 0.09375, "holz", ende="brettende",
               insel=("bohle", i % 4))
    for s in (-1, 1):
        balken(st, (s * 0.875, 1.09, -1.875), (s * 0.875, 1.09, 1.875), 0.125, 0.125, "holz", insel=("rand", 0))
        for i in range(8):
            kasten(st, (s * 0.875, 1.158, -1.64 + 0.47 * i), (0.024, 0.014, 0.024), "hirn", insel="nagel")
    return st


def alle():
    return {f.__name__ if f.__name__ not in ("bruecke_stein", "bruecke_holz") else f.__name__ + "_4": f
            for f in (grube_rand, grube_ecke, grube_boden_eisen, grube_boden_pfaehle, grube_boden_pfaehle_ohne,
                      grube_boden_leer, bruecke_stein, bruecke_holz)}
