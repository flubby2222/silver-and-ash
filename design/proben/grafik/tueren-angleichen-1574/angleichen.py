"""Haendlertuer, Beuteraumtuer und Gittertuer im Stil der schlanken Tueren (#1574): hoechstens 400 Dreiecke je Datei.

Aufruf: blender --background --python-exit-code 1 --python angleichen.py -- <Ausgabeordner> [--nur name,...] [--ohne-schatten]

Bausteine, Farben und Rahmen kommen aus ../tueren-1574. Knoten:
  door_merchant  leaf_a (rechts, mit Luke und Schieber), leaf_b
  door_loot      leaf_a, leaf_b, bolt (Drehpunkt = rechter Zapfen), padlock, shackle
  door_gate      leaf, pintle (steht fest), lockcase, bolt, bail, padlock - Drehpunkte wie gittertuer-angeln-1547

Masse, die den Schwenk bestimmen: Vor dem Blatt darf nichts weiter als 0,895 - 0,77 = 0,125 m stehen, sonst stoesst es bei
90 Grad an die Nische. Teile links und rechts der Mittelfuge brauchen bei Hoehe z zusammen z*z/0,77 Abstand (die
Vorderkanten laufen zu Beginn des Schwenks aufeinander zu); deshalb ist die Muenze geteilt und jede Haelfte sitzt am
eigenen Fluegel."""
import math
import os
import sys

import numpy as np

HIER = os.path.dirname(os.path.abspath(__file__))
sys.dont_write_bytecode = True
sys.path.insert(0, os.path.abspath(os.path.join(HIER, "..", "tueren-1574")))
import bpy  # noqa: E402

import fluegel as FL  # noqa: E402
import fluegel_schlank as FS  # noqa: E402
import rahmen as RA  # noqa: E402
import werkzeug as WZ  # noqa: E402
from fluegel_schlank import BODEN, FUGE, LX, auf, durch, tafel  # noqa: E402
from werkzeug import PB, flach, kasten, profil  # noqa: E402

PX_H, R_H = 0.77, 0.103                                      # Drehachse und Saeule wie die schlanke Holztuer
BAENDER = (0.42, 1.98)                                       # unten und am Kaempfer; dazwischen ist Platz fuer das Erkennungszeichen
LUKE = (0.125, 0.420, 1.460, 1.740)                          # Loch im rechten Fluegel
SCHIENE = 0.056
SCHIEBER = (0.375, 0.680)                                    # 25 cm frei; ganz zugeschoben deckt er das Loch genau
MUENZE_Y, MUENZE_R = 1.12, 0.145
RIEGEL_Y = 1.24


# ========================================================================================================= Holzblaetter
def fuellung_mit_loch(n, innen, loch, tief, feld, daten):
    """Ersetzt die beiden zuletzt gebauten Fuellungen (tag brett) durch solche mit Loch und setzt die Laibung ein."""
    x0, x1, y0, y1 = loch
    bl, br, tr, tl = (x0, y0), (x1, y0), (x1, y1), (x0, y1)
    k = n.koerper
    n.flaechen = [f for f in n.flaechen if not (f["k"] == k and f["tag"] == "brett")]
    A = innen[0:3] + [tl, bl, br]                            # innen: unten rechts, unten links, oben links, ..., oben rechts
    B = innen[2:] + [innen[0], br, tr, tl]
    for v in (-1, 1):
        for P in (A, B):
            for tri in WZ._ohr(P):
                q = [P[i] for i in tri]
                n.flaeche(k, [(x, y, v * tief) for x, y in q], "brett", feld, q, daten)
    for a, b in ((bl, br), (br, tr), (tr, tl), (tl, bl)):
        ax = 1 if a[0] == b[0] else 0
        n.flaeche(k, [(*a, -tief), (*b, -tief), (*b, tief), (*a, tief)], "laibung", "laibung",
                  [(a[ax], 0), (b[ax], 0), (b[ax], 2 * tief), (a[ax], 2 * tief)], daten)


def holzblaetter(n, band, loch=None):
    """Blatt, Saeule, Zwickel und Schlagleiste wie FS.holztuer, aber zwei Baender je Fluegel und ohne Ringgriff."""
    px, frei = PX_H, PX_H - FUGE
    kurve = FS.kopf(px, frei, FS.stufen_einzel("spitz"), 0.070, 90, (0.078, 0.134, 0.311, 0.525, frei))
    W = lambda d, y: (px - d, y)                              # noqa: E731
    aussen = [W(0.078, BODEN), W(frei, BODEN)] + [W(*p) for p in kurve[::-1]]
    innen = [W(0.09, 0.19), W(0.665, 0.19), W(0.665, auf(kurve, 0.665) - 0.10)] + \
            [W(d, auf(kurve, d) - (0.115 + 0.09 * max(0.6 - d, 0))) for d in (0.43, 0.09)]
    for s, name in ((-1, "leaf_b"), (1, "leaf_a")):
        n.gruppe(name, (s * px, 0, 0))
        dat = 1 if s > 0 else 2
        tafel(n, aussen, innen, 0.045, 0.070, ("rahm", "brett", "kante"), "blatt" + name, ("Altholz", 1), s, dat)
        if loch and s > 0:
            fuellung_mit_loch(n, innen, loch, 0.045, "blatt" + name, dat)
        for y in BAENDER:
            durch(n, FS.zungenband(px, y, FS.H_LANG, 0.055, 0.036), 0.082, "band", "band", (band, 1), s)
        FS.saeule(n, px, R_H, RA.bogen(RA.R_IN), "saeule", s)
        FS.zwickel(n, px, [(0, 2.500), (0.086, 2.25), (0.086, 2.500)], "kante", ("Altholz", 2), s)
        if s > 0:
            FS.schlagleiste(n, 0.070, auf(kurve, px - 0.028) - 0.012, "leiste", ("Altholz", 1))


def haendler(n):
    holzblaetter(n, "Rusteisen", LUKE)
    # Muenze: zwei Haelften, zugleich die Griffe. Den Streifen dazwischen malt die Schlagleiste weiter.
    for s, name, x0 in ((1, "leaf_a", 0.008), (-1, "leaf_b", 0.024)):
        n.gruppe(name, (s * PX_H, 0, 0))
        w = [math.radians(a) for a in (90, 45, 0, -45, -90)]
        P = [(max(x0, MUENZE_R * math.cos(a) - s * 0.006), MUENZE_Y + MUENZE_R * math.sin(a)) for a in w]
        durch(n, P, 0.096, "muenze", "muenze" + name, ("Messing", 1), s)
    n.gruppe("leaf_a", (PX_H, 0, 0))
    x0, x1, y0, y1 = LUKE
    for y in (y1, y0 - SCHIENE):                               # Fuehrungen: Messing, auf beiden Seiten
        durch(n, kasten(0.108, SCHIEBER[1], y, y + SCHIENE), 0.076, "schiene", "schiene", ("Messing", 1))
    # knapp in die Fuehrungen hinein: der Schieber sitzt fest
    profil(n, kasten(*SCHIEBER, y0 - 0.006, y1 + 0.006), 0.040, 0.062, "schieber", "schieber", flach("Rusteisen", 1))


def beute(n):
    holzblaetter(n, "Messing")
    n.gruppe("leaf_a", (PX_H, 0, 0))
    profil(n, kasten(0.465, 0.575, 1.08, 1.40), 0.040, 0.0895, "platte", "platte", flach("Rusteisen", 1), hinten=False)
    # Halter links: Haken, nach unten offen; das freie Ende des Riegels schwenkt nach unten heraus
    n.gruppe("leaf_b", (-PX_H, 0, 0))
    haken(n, -0.565, -0.475)
    n.gruppe("bolt", (0.52, RIEGEL_Y, 0.10))
    profil(n, kasten(-0.64, 0.64, RIEGEL_Y - 0.065, RIEGEL_Y + 0.065), 0.0898, 0.110, "riegel", "riegel", flach("Rusteisen", 2))
    n.gruppe("padlock", (0.0, 0.95, 0.14))
    profil(n, kasten(-0.17, 0.17, 0.81, 1.10), 0.0885, 0.185, "schloss", "schloss", flach("Messing", 1))
    n.gruppe("shackle", (-0.095, 1.10, 0.14))
    a, i = 0.120, 0.068
    profil(n, [(-a, 1.09), (-0.092, 1.375), (0.092, 1.375), (a, 1.09), (i, 1.09), (0.052, 1.325), (-0.052, 1.325), (-i, 1.09)], 0.1095, 0.150, "buegel", "buegel", flach("Rusteisen", 2))


def haken(n, x0, x1):
    """Querschnitt (z, y) laengs x: Platte am Blatt, Dach ueber dem Riegel, Lippe davor."""
    Q = [(0.040, 1.08), (0.0895, 1.08), (0.0895, 1.310), (0.1105, 1.310), (0.1105, 1.20), (0.1215, 1.20), (0.1215, 1.40), (0.040, 1.40)]
    k = n.neu()
    for x in (x0, x1):
        for tri in WZ._ohr(Q):
            n.flaeche(k, [(x, Q[i][1], Q[i][0]) for i in tri], "haken", flach("Rusteisen", 1))
    for a, b in zip(Q, Q[1:] + Q[:1]):
        vorn = a[0] == b[0] and a[0] > 0.05
        uv = [(x0, a[1]), (x1, a[1]), (x1, b[1]), (x0, b[1])]
        n.flaeche(k, [(x0, a[1], a[0]), (x1, a[1], a[0]), (x1, b[1], b[0]), (x0, b[1], b[0])], "haken",
                  "haken" if vorn else flach("Rusteisen", 2), uv if vorn else None)


# ============================================================================================================ Gittertuer
G_HW, G_ANSATZ, G_SCHEITEL, G_BREIT = 0.835, 2.0, 3.22, 0.078
G_ACHSE = (0.835, -0.07)
G_STAEBE = (-0.5, -0.25, 0.0, 0.25, 0.5)
G_QUER = ((1.02, 1.12), (1.98, 2.07))
G_ANGELN = (0.42, 1.66)


def g_bogen(ein, winkel):
    c = ((G_SCHEITEL - G_ANSATZ) ** 2 - G_HW ** 2) / (2 * G_HW)
    r = G_HW + c - ein
    ende = math.acos(min(1, c / r))
    return [(-c + r * math.cos(ende * w), G_ANSATZ + r * math.sin(ende * w)) for w in winkel]


def sechskant(n, x, z, r, y0, y1, feld):
    k = n.neu()
    P = [(x + r * math.cos(math.radians(60 * i)), z + r * math.sin(math.radians(60 * i))) for i in range(6)]
    for y in (y0, y1):
        for q in ((0, 1, 2, 3), (0, 3, 4, 5)):
            n.flaeche(k, [(P[i][0], y, P[i][1]) for i in q], "zapfen", flach("Rusteisen", 4 if y == y1 else 1))
    for i in range(6):
        a, b = P[i], P[(i + 1) % 6]
        n.flaeche(k, [(a[0], y0, a[1]), (b[0], y0, b[1]), (b[0], y1, b[1]), (a[0], y1, a[1])], "zapfen", feld,
                  [(0, 0), (r, 0), (r, y1 - y0), (0, y1 - y0)])


def gitter(n):
    n.gruppe("leaf", (G_ACHSE[0], 0.0, G_ACHSE[1]))
    # Alle Vorderseiten teilen ein Feld; was weiter vorn liegt, kommt spaeter: Staebe, Querbaender, Rahmen
    def stange(x0, x1, y0, y1, z, tag):
        profil(n, kasten(x0, x1, y0, y1), -z, z, tag, "gitter", "seite_" + tag, rund="gseite")
    for x in G_STAEBE:                                       # enden im Bogen, mitten im Rahmen
        stange(x - 0.035, x + 0.035, 0.07, g_hoehe(abs(x)) - 0.045, 0.034, "stab")
    for y0, y1 in G_QUER:
        stange(-G_HW + 0.04, G_HW - 0.04, y0, y1, 0.039, "quer")
    # Rahmen: ein geschlossener Ring aus Schwelle, Pfosten und Bogen
    A, I = g_ringe()
    k, N, t = n.neu(), len(A), 0.045
    for v in (-1, 1):
        for i in range(N):
            j = (i + 1) % N
            q = [A[i], A[j], I[j], I[i]]
            n.flaeche(k, [(*p, v * t) for p in q], "rand", "gitter", q)
    for R, tag in ((A, "aussen"), (I, "innen")):             # Kanten: Schwelle, Pfosten und Bogen je ein Feld, links = rechts
        for i in range(N):
            a, b = R[i], R[(i + 1) % N]
            if max(a[1], b[1]) <= G_ANSATZ + 1e-6:
                senkrecht = abs(a[0] - b[0]) < 1e-6
                art, u = ("pfosten", (a[1], b[1])) if senkrecht else ("schwelle", (a[0], b[0]))
            else:
                art, u = "bogen", tuple(math.hypot(abs(p[0]) - R[1][0], p[1] - G_ANSATZ) for p in (a, b))
            n.flaeche(k, [(*a, -t), (*b, -t), (*b, t), (*a, t)], "gseite", "rand_%s_%s" % (tag, art),
                      [(u[0], 0), (u[1], 0), (u[1], 2 * t), (u[0], 2 * t)])
    ax, az = G_ACHSE
    for y in G_ANGELN:
        # Band durch das Gitter, hinten bis ins Auge; das Auge dreht sich mit
        profil(n, kasten(0.44, ax + 0.012, y - 0.045, y + 0.045), -0.062, 0.062, "gband", "gband", flach("Rusteisen", 2))
        sechskant(n, ax, az, 0.028, y - 0.050, y + 0.050, "auge")
    n.gruppe("pintle", (ax, 0.0, az))
    for y in G_ANGELN:
        sechskant(n, ax, az, 0.019, y - 0.105, y + 0.085, "zapfen")
        z0, z1 = az - 0.016, az + 0.016                      # Arm unter dem Auge in die Laibung (0,865), endet im Stein
        profil(n, kasten(ax, 0.905, y - 0.100, y - 0.054), z0, z1, "zapfen", "arm", flach("Rusteisen", 2))
    n.gruppe("lockcase", (-0.60, 1.11, 0.0))
    durch(n, kasten(-0.62, -0.36, 0.92, 1.22), 0.084, "kasten", "kasten", ("Rusteisen", 1))
    for x in (-0.80, -0.55):                                 # Fuehrungen: eine am Pfosten, eine am Kasten
        profil(n, kasten(x - 0.024, x + 0.024, 1.185, 1.305), 0.030, 0.122, "fuehrung", "fuehrung", flach("Rusteisen", 1))
    n.gruppe("bolt", (-0.71, 1.245, 0.085))
    profil(n, kasten(-0.92, -0.50, 1.215, 1.275), 0.062, 0.108, "griegel", "griegel", flach("Rusteisen", 2))
    n.gruppe("bail", (-0.69, 1.19, 0.13))
    a, i, m = 0.086, 0.044, -0.69
    profil(n, [(m - a, 1.10), (m - 0.062, 1.279 + 0.03), (m + 0.062, 1.279 + 0.03), (m + a, 1.10), (m + i, 1.10), (m + 0.028, 1.265), (m - 0.028, 1.265),
               (m - i, 1.10)], 0.108, 0.150, "buegel", "gbuegel", flach("Rusteisen", 2))
    n.gruppe("padlock", (-0.69, 1.015, 0.13))
    profil(n, [(m - 0.10, 1.12), (m - 0.10, 0.97), (m - 0.05, 0.91), (m + 0.05, 0.91), (m + 0.10, 0.97), (m + 0.10, 1.12)],
           0.0838, 0.165, "gschloss", "gschloss", flach("Rusteisen", 2))


def g_ringe():
    """Umriss des Rahmens aussen und innen, mit gleicher Eckenzahl."""
    ringe = []
    for ein, unten in ((0.0, 0.02), (G_BREIT, 0.12)):
        halb = [(G_HW - ein, unten)] + g_bogen(ein, (0, 0.28, 0.54, 0.78, 1))
        ringe.append(halb + [(-x, y) for x, y in halb[-2::-1]])
    return ringe


def g_hoehe(x):
    P = g_bogen(0.0, np.linspace(0, 1, 60))
    return float(np.interp(x, [p[0] for p in P[::-1]], [p[1] for p in P[::-1]]))


# ================================================================================================================ Maler
def messing(basis, nieten=(), px=PX_H, quer=0.0):
    """Altes Messing: matt, zwei Toene in grossen Flecken, helle Ober-, dunkle Unterkante, dunkle Nietkoepfe."""
    def maler(t):
        s = np.full(t.n, float(basis))
        a = t.rauschen(9.0, 6)
        s += 1.0 * (a > 0.30) - 1.6 * (a < -0.40)
        s[t.v1 - t.v < 1.3 * LX] = 5.0
        s[t.v - t.v0 < 1.3 * LX] = 1.0
        for d in nieten:
            r = np.hypot(np.abs(t.x) - (px - d if px else d), t.y - np.round((t.y - t.v0) * 0, 0) - (t.v0 + t.v1) / 2)
            s[r < 0.024] = 1.0
            s[r < 0.012] = 5.0
        t.setzen(None, "Messing", s)
    return maler


def band_messing(t):
    messing(3.0)(t)
    d = PX_H - np.abs(t.x)
    ym = np.where(t.y > 1.2, BAENDER[1], BAENDER[0])
    for x in (0.16, 0.29, 0.42):
        r = np.hypot(d - x, t.y - ym)
        t.setzen(r < 0.026, "Messing", 1.0)
        t.setzen(r < 0.014, "Messing", 5.0)


def ziermaler(maler, reihe, hell, dunkel):
    """Gemalte Blaetter am Ende der Baender in der Farbe des Bandes."""
    def fn(t):
        maler(t)
        d = PX_H - np.abs(t.x)
        for y in BAENDER:
            v = np.abs(t.y - y)
            blatt = (np.abs(d - FS.H_LANG - 0.030) + 0.55 * np.abs(v - 0.048) < 0.036) & (v < 0.088)
            t.setzen(blatt & (t.y > y), reihe, hell)
            t.setzen(blatt & (t.y <= y), reihe, dunkel)
    return fn


def muenzmaler(t):
    """Altes Geldstueck: erhabener Rand, dunkle Kehle, in der Mitte ein Kreuz mit vier Punkten."""
    x, y = t.x + 0.006, t.y - MUENZE_Y
    x, y = x * 0.125 / MUENZE_R, y * 0.125 / MUENZE_R
    r = np.hypot(x, y)
    s = np.full(t.n, 3.0) + 1.0 * (t.rauschen(11.0, 8) > 0.30)
    s[r > 0.092] = np.where(y[r > 0.092] > -0.02, 4.6, 2.6)
    s[(r > 0.075) & (r <= 0.092)] = 1.0
    ax, ay = np.abs(x), np.abs(y)
    kreuz = ((ax < 0.014) | (ay < 0.014)) & (r <= 0.064)
    s[kreuz] = 5.0
    s[(np.abs(y + 0.020) < 0.6 * LX) & (r <= 0.064) & (ax >= 0.014)] = 1.0
    t.setzen(None, "Messing", s)


def leiste_mit_muenze(maler):
    """Wo die Muenze ueber die Schlagleiste laeuft, ist die Leiste Teil der Muenze."""
    def fn(t):
        maler(t)
        r = np.abs(t.v - MUENZE_Y) * 0.125 / MUENZE_R
        m = (r < 0.125) & (t.u < 0.010)
        s = np.where(r > 0.092, 3.6, np.where(r > 0.075, 1.0, 4.4))
        t.setzen(m, "Messing", s)
        t.setzen(m & (t.v - MUENZE_Y < -0.092), "Messing", 2.4)
    return fn


def schiebermaler(t):
    FL.eisen(4.4, 0.9, kante=False)(t)
    x, y = t.x - SCHIEBER[0], t.y - 1.60
    t.dazu(x < 1.4 * LX, 1.4)
    for xx in (0.11, 0.27):                                  # Nieten in den Ecken
        for yy in (-0.10, 0.10):
            FL.niet(t, t.stufe, SCHIEBER[0] + xx, 1.60 + yy, 0.014)
    g = (np.abs(x - 0.052) < 0.017) & (np.abs(y) < 0.085)    # senkrechter Griff
    t.setzen((np.abs(x - 0.060) < 0.024) & (np.abs(y + 0.008) < 0.092), "Rusteisen", 0.6)
    t.setzen(g, "Messing", 3.0)
    t.setzen(g & (x < 0.052 - 0.004), "Messing", 5.0)
    t.setzen(g & (np.abs(np.abs(y) - 0.074) < 0.011), "Messing", 1.0)


def riegelmaler(t):
    """Flacheisen: Fase oben hell, unten dunkel, Zapfenkopf rechts, Oese in der Mitte."""
    FL.eisen(2.7, 0.9)(t)
    x, y = t.x, t.y - RIEGEL_Y
    t.setzen(np.abs(np.abs(x) - 0.605) < 0.7 * LX, "Rusteisen", 1.0)
    r = np.hypot(x - 0.52, y)
    t.setzen(r < 0.046, "Rusteisen", 0.6)
    t.setzen(r < 0.034, "Rusteisen", 4.4)
    t.setzen(np.hypot(x - 0.512, y - 0.010) < 0.014, "Rusteisen", 6.0)


def plattenmaler(t):
    FL.eisen(2.6, 0.62)(t)
    xm = (t.u0 + t.u1) / 2
    for y in (1.115, 1.365):
        FL.niet(t, t.stufe, xm, y, 0.020)


def schlossmaler(cx, cy, b, h, reihe="Messing"):
    """Schlosskoerper mit hellem Rand oben links und grossem Schluesselloch."""
    hell, mitte, dunkel, loch = (5.0, 3.2, 1.0, 0.0) if reihe == "Messing" else (5.4, 4.4, 2.0, 0.0)

    def fn(t):
        x, y = t.x - cx, t.y - cy
        s = np.full(t.n, mitte)
        a = t.rauschen(12.0, 51)
        s += 0.9 * (a > 0.25) - 1.0 * (a < -0.30)
        s[(h - y < 2 * LX) | (x + b < 1.5 * LX)] = hell
        s[(y + h < 2 * LX) | (b - x < 1.5 * LX)] = dunkel
        f = b / 0.17
        if reihe == "Messing":
            s[(np.abs(x) < 0.062) & (np.abs(y + 0.005) < 0.095)] = 2.0
        s[(np.hypot(x, y - 0.030 * f) < max(0.034 * f, 0.026)) |
          ((np.abs(x) < 0.016) & (y < 0.03 * f) & (y > -0.080 * f))] = loch
        t.setzen(None, reihe, s)
    return fn


def kettenloch(t):
    """Schlosskasten der Gittertuer: genietete Platte mit kleinem Schluesselloch."""
    FL.eisen(3.0, 0.66)(t)
    for x in (-0.595, -0.385):
        for y in (0.945, 1.19):
            FL.niet(t, t.stufe, x, y, 0.014)
    x, y = t.x + 0.445, t.y - 1.06
    t.setzen((np.hypot(x, y - 0.02) < 0.030) | ((np.abs(x) < 0.013) & (y < 0.02) & (y > -0.055)), "Rusteisen", 0.0)


def g_eisen(basis, rost=0.50):
    """Rostiges Schmiedeeisen in grossen Flecken."""
    def fn(t):
        s = np.full(t.n, float(basis))
        a = t.rauschen(11.0, 2)
        s += 0.8 * (a > 0.32) - 0.8 * (a < -0.32)
        t.setzen(None, "Rusteisen", s)
        t.setzen(t.rauschen(8.0, 9) > rost, "Rost", 0.8 + 1.0 * (t.rauschen(19.0, 4) > 0.1))
    return fn


def stabmaler(t):
    """Vorderseite der Staebe: links eine helle, rechts eine dunkle Kante. Die Seiten sind dunkler (gseite)."""
    g_eisen(2.6)(t)
    d = t.x - np.array(G_STAEBE)[np.abs(t.x[:, None] - np.array(G_STAEBE)[None]).argmin(1)]
    t.dazu(d < -0.035 + 1.3 * LX, 1.2)
    t.dazu(d > 0.035 - 1.3 * LX, -1.2)


def quermaler(t):
    g_eisen(3.0)(t)
    for y0, y1 in G_QUER:
        t.dazu(np.abs(y1 - t.y) < 1.3 * LX, 1.6)
        t.dazu(np.abs(t.y - y0) < 1.3 * LX, -1.6)
        for x in G_STAEBE:                                   # Niet auf jeder Kreuzung
            FL.niet(t, t.stufe, x, (y0 + y1) / 2, 0.018)


def randmaler(t):
    """Rahmen: Kante zur Oeffnung hin hell, aussen dunkel."""
    g_eisen(2.8, 0.46)(t)
    aussen, innen = (abstand(t.x, t.y, R) for R in g_ringe())
    t.dazu(innen < 1.4 * LX, 1.4)
    t.dazu(aussen < 1.4 * LX, -1.2)


def abstand(x, y, R):
    """Abstand zum geschlossenen Linienzug R."""
    d = np.full(len(x), 9.0)
    for a, b in zip(R, R[1:] + R[:1]):
        ab = np.subtract(b, a)
        w = np.clip(((x - a[0]) * ab[0] + (y - a[1]) * ab[1]) / (ab @ ab), 0, 1)
        d = np.minimum(d, np.hypot(x - a[0] - w * ab[0], y - a[1] - w * ab[1]))
    return d


def g_band(t):
    FL.eisen(3.4, 0.62)(t)
    for y in G_ANGELN:
        for x in (0.50, 0.63, 0.79):
            FL.niet(t, t.stufe, x, y, 0.017)


def augen_messing(maler):
    """Die Bandaugen an der Saeule gehoeren zum Band: gleiches Metall."""
    def fn(t):
        maler(t)
        auge = np.min([np.abs(t.y - y) for y in BAENDER], 0) < 0.060
        stufe = np.select([t.stufe > 4.5, t.stufe < 2.0], [4.6, 1.0], 2.6)
        t.setzen(auge, "Messing", stufe)
    return fn


def maler_holz(band):
    m = FS.maler_holztuer()
    m["brett"] = ziermaler(FL.holz(3.7, 0.235, 0.77), band, 4.2 if band == "Rusteisen" else 4.0, 2.2)
    m["band"] = FL.eisen(3.4, 0.46) if band == "Rusteisen" else band_messing
    m["saeule"] = FS.saeule_mit_augen(FL.saeulenholz(3.3), BAENDER, 0.060)
    if band == "Messing":
        m["saeule"] = augen_messing(m["saeule"])
    m["laibung"] = FL.kantenholz(2.0)
    return m


def maler_haendler():
    m = maler_holz("Rusteisen")
    m.update(muenze=muenzmaler, schiene=messing(3.0), schieber=schiebermaler)
    m["leiste"] = leiste_mit_muenze(m["leiste"])
    return m


def maler_beute():
    m = maler_holz("Messing")
    m.update(platte=plattenmaler, haken=plattenmaler, riegel=riegelmaler, schloss=schlossmaler(0.0, 0.955, 0.17, 0.145),
             buegel=FL.eisen(5.2, 0.9, kante=False))
    return m


def maler_gitter():
    return {"rand": randmaler, "stab": stabmaler, "quer": quermaler, "gseite": g_eisen(1.8, 9), "gband": g_band,
            "zapfen": FL.eisen(2.6, 0.70, kante=False), "kasten": kettenloch, "fuehrung": FL.eisen(3.0, 0.9),
            "griegel": FL.eisen(2.4, 0.9), "buegel": FL.eisen(5.6, 0.9, kante=False),
            "gschloss": schlossmaler(-0.69, 1.015, 0.10, 0.105, "Rusteisen")}


# ============================================================================================================== Ausgabe
LOSE = {"door_loot": ("bolt", "padlock", "shackle"), "door_gate": ("bolt", "padlock", "bail"), "door_merchant": ()}
STUECKE = {"door_merchant": (haendler, maler_haendler), "door_loot": (beute, maler_beute), "door_gate": (gitter, maler_gitter)}


NUR_VORN = ("schieber", "platte", "haken")


def malen(maler, schatten, lose):
    """Was beim Entriegeln abfaellt oder wegschwenkt, wirft keinen gebackenen Schatten auf das, was stehen bleibt. Ebenso die
    Beschlaege, die nur vorn sitzen: Vorder- und Rueckseite teilen ihr Feld, hinten stuende sonst ein dunkler Fleck."""
    def fn(netz, normalen):
        fest = PB.Netz()
        fest.flaechen = [f for f in netz.flaechen if f["node"] not in lose and f["tag"] not in NUR_VORN]
        riegel = PB.Netz()                                   # schwenkt frei: kein Schatten von Buegel und Haken
        riegel.flaechen = [f for f in netz.flaechen if f["node"] == "bolt"]
        kisten = []
        for art, name in [("node", x) for x in lose] + [("tag", x) for x in NUR_VORN]:
            Q = np.array([tuple(p) for f in netz.flaechen if f[art] == name for p in f["pts"]])
            if len(Q):
                lo = Q.min(0) - 1e-4
                lo[2] = max(lo[2], 0.046)                     # die Fuellung selbst liegt bei 0,045
                kisten.append((lo, Q.max(0) + 1e-4, riegel if name == "bolt" else netz))
        alt = PB.schattierung

        def neu(P, N, _netz, boden=True, **kw):
            ao, sch = alt(P, N, fest, boden, **kw)
            for lo, hi, um in reversed(kisten):              # der Riegel (zuerst eingetragen) gewinnt
                m = np.all((P >= lo) & (P <= hi), 1)
                if m.any():
                    ao[m], sch[m] = alt(P[m], N[m], um, boden, **kw)
            return ao, sch
        PB.schattierung = neu
        try:
            bild, uv, z = PB.malen(netz, maler, WZ.PALETTE, normalen, ppm=64.0, schattiert=schatten, boden=True, schmutz=0.10)
        finally:
            PB.schattierung = alt
        print("  %.0f px/m" % z["ppm"])
        return bild, uv, z["atlas"]
    return fn


def main():
    a = sys.argv[sys.argv.index("--") + 1:]
    ziel = os.path.abspath(a[0])
    nur = a[a.index("--nur") + 1].split(",") if "--nur" in a else list(STUECKE)
    os.makedirs(ziel, exist_ok=True)
    WZ.farben_setzen("heute")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for name in nur:
        bau, maler = STUECKE[name]
        n = PB.Netz()
        bau(n)
        z = WZ.ausgeben(n, name, ziel, malen(maler(), "--ohne-schatten" not in a, LOSE[name]))
        for netz in list(bpy.data.meshes):                    # Namen frei machen, sonst heisst der naechste Knoten bolt.001
            bpy.data.meshes.remove(netz)
        assert sum(z["dreiecke"].values()) <= 400, "%s ueber 400 Dreiecke" % name


if __name__ == "__main__":
    main()
