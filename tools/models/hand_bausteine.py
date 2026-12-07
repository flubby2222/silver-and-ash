"""Hand als Baustein: Handschuhhand mit Stulpe, je Fingerglied ein Gelenkwinkel, benannte Haltungen und Anlegen an einen
gehaltenen Gegenstand. Entstanden am Jaeger (Runde 20, Issue #938), gedacht fuer jede Figur, die etwas haelt.

Lokale Achsen einer Hand (Meter): x zur Daumenseite (radial), y zu den Fingern (distal), z zur Handflaeche (palmar),
Ursprung in der Mitte des Handgelenks. In diesen Achsen ist das Netz eine rechte Hand im mathematischen Sinn;
`netz(..., spiegeln=True)` liefert die andere Hand. Welche Seite im Spiel welche ist, haengt an der Darstellung (die
Spielansicht ist gespiegelt): am Jaeger ist die Pistolenhand bei +x die gespiegelte.

Aufbau (anatomisch, aber sparsam):
- Mittelhand aus Querschnitten (Handgelenk, Mitte mit Daumen- und Kleinfingerballen, Knoechelreihe als Bogen).
- Vier Finger mit je drei Gliedern; Ringe an den Gelenken mit Knoechelhoecker oben (waechst mit der Beugung), schmalere
  Ringe in der Gliedmitte (nur Fassung "key"), Fingerkuppe als Spitze. Mittelfinger am laengsten, kleiner Finger deutlich
  kuerzer, Ringfinger etwas laenger als Zeigefinger.
- Daumen aus dem Handballen schraeg heraus: Sattelgelenk (CMC) mit zwei Winkeln (Abspreizen zur Handflaeche, Gegenueber-
  stellen ueber die Handflaeche) und einer Drehung um die eigene Achse; dann Grund- und Endgelenk.
- Stulpe: kurzer, ausgestellter Handschuhschaft ueber dem Handgelenk.

Fassungen: "key" (Key-Art, um 450 Dreiecke) und "spiel" (um 210 Dreiecke); `dreiecke(netz)` zaehlt.

Haltung: dict Fingername -> (Spreizung, MCP, PIP, DIP) in Grad, "daumen" -> (Abspreizen, Gegenueber, Drehung, MCP, IP),
"woelbung" 0..1 (Hohlhand: Ring- und Kleinfinger-Grundgelenke zur Handflaeche). Benannte Haltungen in HALTUNGEN.

Anlegen: `anlegen(haltung, abstand, nach_welt, ...)` beugt je Finger alle freien Gelenke zugleich, bis ein Glied den
Gegenstand bis auf `luft` erreicht; dieses Glied und die Gelenke davor bleiben stehen, die weiter aussen beugen weiter
(Greifen wie eine echte Hand). `abstand(P)` ist ein vorzeichenbehafteter Abstand in Weltachsen (innen negativ), z. B. aus
`abstand_aus_objekten` (Blender) oder einem eigenen Distanzfeld.

Beispiel (Jaeger, design/proben/grafik/jaeger-key-art/runde-20/jaeger20.py):
    H = HB.haltung("pistole")
    welt = HB.rahmen(handgelenk, distal, palmar, spiegeln=True)       # lokale Hand -> Welt
    H = HB.anlegen(H, abstand, welt, finger=("mittel", "ring", "klein", "daumen"), luft=0.0025)
    netz = HB.netz(H, "key", spiegeln=True); V = welt(np.array(netz.v))
"""
import copy
import math

import numpy as np


def _n(v):
    v = np.asarray(v, float)
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)


def _dreh(v, k, w):
    """v um die Achse k (Einheitsvektor) um w (Bogenmass) drehen (Rodrigues)."""
    c, s = math.cos(w), math.sin(w)
    return v * c + np.cross(k, v) * s + k * (k @ v) * (1 - c)


# ---------------------------------------------------------------------------------------------------------------------------
# Masse (Handschuhhand eines erwachsenen Mannes, etwa 19 cm vom Handgelenk zur Mittelfingerspitze)
# ---------------------------------------------------------------------------------------------------------------------------
FINGER = {  # Grundgelenk (MCP), Gliedlaengen P1 P2 P3, Radien MCP PIP DIP Kuppe, Spreizung in Ruhe (Grad, + zum Daumen)
    "zeige": ((0.030, 0.093, -0.001), (0.042, 0.025, 0.021), (0.0112, 0.0103, 0.0094, 0.0081), 2.0),
    "mittel": ((0.010, 0.097, -0.002), (0.046, 0.029, 0.022), (0.0117, 0.0107, 0.0097, 0.0083), 0.0),
    "ring": ((-0.010, 0.093, -0.001), (0.043, 0.027, 0.021), (0.0110, 0.0101, 0.0093, 0.0080), -2.0),
    "klein": ((-0.028, 0.084, 0.001), (0.034, 0.020, 0.018), (0.0098, 0.0090, 0.0082, 0.0071), -5.0),
}
FINGERNAMEN = ("zeige", "mittel", "ring", "klein")
DAUMEN_CMC = np.array((0.017, 0.018, 0.006))          # Sattelgelenk im Handballen, Daumenseite
DAUMEN_L = (0.044, 0.032, 0.027)                      # Mittelhandknochen, Grund-, Endglied
DAUMEN_R = (0.0170, 0.0132, 0.0119, 0.0101)           # CMC (Daumenballen), MCP, IP, Kuppe
DAUMEN_RICHTUNG = _n((0.48, 0.85, 0.22))              # Mittelhandknochen in Ruhe: schraeg aus dem Ballen
DAUMEN_PALMAR = _n((-0.50, 0.08, 0.86))               # Daumenballen-Seite des Daumens in Ruhe

MAX = {"finger": (90.0, 105.0, 80.0), "daumen": (60.0, 75.0)}     # Beugegrenzen MCP PIP DIP bzw. Daumen MCP IP
VERHAELTNIS = {"finger": (1.0, 1.25, 0.8), "daumen": (0.8, 1.0)}   # gemeinsames Beugen beim Anlegen

HALTUNGEN = {
    # Finger: (Spreizung, MCP, PIP, DIP); Daumen: (Abspreizen, Gegenueber, Drehung, MCP, IP)
    "offen": {"zeige": (4, 4, 4, 2), "mittel": (0, 4, 4, 2), "ring": (-4, 5, 5, 3), "klein": (-10, 6, 6, 3),
              "daumen": (8, -22, 0, 4, 4), "woelbung": 0.0},
    "faust": {"zeige": (-3, 85, 100, 60), "mittel": (-1, 88, 102, 62), "ring": (1, 90, 102, 60), "klein": (4, 92, 100, 58),
              "daumen": (35, 50, 55, 30, 30), "woelbung": 1.0},
    "pistole": {"zeige": (-14, 10, 8, 4), "mittel": (0, 30, 40, 25), "ring": (1, 30, 40, 25), "klein": (3, 30, 40, 25),
                "daumen": (40, 30, 45, 10, 10), "woelbung": 0.6},
    "pistole_abzug": {"zeige": (-10, 32, 48, 28), "mittel": (0, 30, 40, 25), "ring": (1, 30, 40, 25),
                      "klein": (3, 30, 40, 25), "daumen": (40, 30, 45, 10, 10), "woelbung": 0.6},
    "klinge": {"zeige": (-2, 55, 85, 50), "mittel": (-1, 70, 95, 55), "ring": (1, 75, 95, 55), "klein": (3, 80, 95, 55),
               "daumen": (40, 42, 50, 22, 18), "woelbung": 0.8},
    "haengend": {"zeige": (2, 14, 22, 12), "mittel": (0, 20, 30, 16), "ring": (-2, 26, 36, 18), "klein": (-5, 32, 42, 20),
                 "daumen": (18, 6, 15, 12, 10), "woelbung": 0.3},
}


def haltung(name, **aenderungen):
    """Kopie einer benannten Haltung, einzelne Eintraege ersetzt (z. B. zeige=(0, 20, 10, 5))."""
    h = copy.deepcopy(HALTUNGEN[name])
    h.update(aenderungen)
    return h


# ---------------------------------------------------------------------------------------------------------------------------
# Skelett
# ---------------------------------------------------------------------------------------------------------------------------
def finger_kette(name, h):
    """Gelenkpunkte [MCP, PIP, DIP, Kuppe] und je Glied (Richtung t, Handflaechenseite n)."""
    mcp, L, _, sp0 = FINGER[name]
    sp, *beuge = h[name]
    w = h.get("woelbung", 0.0)
    mcp = np.array(mcp, float) + np.array((0.0, -0.003, 0.010)) * w * {"zeige": 0.1, "mittel": 0.0, "ring": 0.5,
                                                                        "klein": 1.0}[name]
    a = math.radians(sp0 + sp)
    t, n = np.array((math.sin(a), math.cos(a), 0.0)), np.array((0.0, 0.0, 1.0))
    pts, glieder = [mcp], []
    for b, l in zip(beuge, L):
        b = math.radians(b)
        t, n = t * math.cos(b) + n * math.sin(b), n * math.cos(b) - t * math.sin(b)
        glieder.append((t.copy(), n.copy()))
        pts.append(pts[-1] + t * l)
    return pts, glieder


def daumen_kette(h):
    """Gelenkpunkte [CMC, MCP, IP, Kuppe] und je Glied (t, n)."""
    ab, geg, dr, m, i = h["daumen"]
    t, n = DAUMEN_RICHTUNG.copy(), _n(DAUMEN_PALMAR - DAUMEN_RICHTUNG * (DAUMEN_PALMAR @ DAUMEN_RICHTUNG))
    for k, w in ((np.array((0.0, -1.0, 0.0)), ab), (np.array((0.0, 0.0, 1.0)), geg)):   # Sattelgelenk: zwei Achsen
        t, n = _dreh(t, k, math.radians(w)), _dreh(n, k, math.radians(w))
    n = _dreh(n, t, math.radians(dr))                                                    # Drehung des Daumens
    pts, glieder = [DAUMEN_CMC.copy()], [(t.copy(), n.copy())]
    pts.append(pts[0] + t * DAUMEN_L[0])
    for b, l in zip((m, i), DAUMEN_L[1:]):
        b = math.radians(b)
        t, n = t * math.cos(b) + n * math.sin(b), n * math.cos(b) - t * math.sin(b)
        glieder.append((t.copy(), n.copy()))
        pts.append(pts[-1] + t * l)
    return pts, glieder


# ---------------------------------------------------------------------------------------------------------------------------
# Netz
# ---------------------------------------------------------------------------------------------------------------------------
class Netz:
    def __init__(self):
        self.v, self.f = [], []


def dreiecke(netz):
    return sum(len(f) - 2 for f in netz.f)


def _ring(p, t, n, r, seiten, hoecker=0.0, polster=0.0, quer=1.08, tief=0.94):
    """Ring um p; Ecke 0 liegt oben (Handruecken, -n). hoecker hebt Ecke 0 (Knoechel), polster die Ecke gegenueber."""
    b = _n(np.cross(t, n))
    n = _n(np.cross(b, t))
    R = []
    for k in range(seiten):
        f = 2 * math.pi * k / seiten
        c, s = math.cos(f), math.sin(f)
        rr = r + (hoecker if k == 0 else 0.0) + (polster if abs(c + 1) < 1e-6 else 0.0)
        R.append(p + (-n) * c * rr * tief + b * s * rr * quer)
    return np.array(R)


def _schlauch(netz, ringe, spitze=None, boden=True, deckel=False):
    """Ringe verbinden; Spitze als Faecher, Boden (erster Ring) und Deckel (letzter Ring) mit Mittelpunkt."""
    o = len(netz.v)
    S = len(ringe[0])
    for R in ringe:
        netz.v.extend(map(tuple, R))
    for i in range(len(ringe) - 1):
        for k in range(S):
            a, b = o + i * S + k, o + i * S + (k + 1) % S
            netz.f.append((a, b, b + S, a + S))
    if spitze is not None:
        c = len(netz.v)
        netz.v.append(tuple(spitze))
        e = o + (len(ringe) - 1) * S
        for k in range(S):
            netz.f.append((e + k, e + (k + 1) % S, c))
    if boden:
        c = len(netz.v)
        netz.v.append(tuple(np.mean(ringe[0], axis=0)))
        for k in range(S):
            netz.f.append((o + (k + 1) % S, o + k, c))
    if deckel and spitze is None:
        c = len(netz.v)
        netz.v.append(tuple(np.mean(ringe[-1], axis=0)))
        e = o + (len(ringe) - 1) * S
        for k in range(S):
            netz.f.append((e + k, e + (k + 1) % S, c))


def _gelenk(t0, n0, t1, n1):
    t = _n(t0 + t1)
    n = _n(n0 + n1)
    b = math.acos(np.clip(t0 @ t1, -1, 1))
    return t, n, b


FASSUNG = {  # Seiten Finger/Daumen, Mittelringe je Glied, Seiten Mittelhand, Stulpe
    "key": {"seiten": 6, "mitte": True, "hand": 8, "stulpe": 8},
    "spiel": {"seiten": 4, "mitte": False, "hand": 6, "stulpe": 6},
}


def finger_ringe(pts, glieder, radien, fassung, basis=0.010, daumen=False):
    """Ringe und Spitze eines Fingers (oder Daumens); dazu je Ring die Gliednummer (fuer das Anlegen)."""
    F = FASSUNG[fassung]
    S = F["seiten"]
    ringe, glied = [], []
    t0, n0 = glieder[0]
    if not daumen:                                       # Mittelhandknochen: in der Handebene nach distal
        t0, n0 = np.array((0.0, 1.0, 0.0)), np.array((0.0, 0.0, 1.0))
    ringe.append(_ring(pts[0] - t0 * basis, t0, n0, radien[0] * (1.05 if daumen else 0.96), S))
    glied.append(-1)                                     # -1: bewegt sich beim Beugen nicht (in der Mittelhand)
    for j in range(len(glieder)):
        t, n = glieder[j]
        if j == 0:
            if daumen:
                ringe.append(_ring(pts[0], t, n, radien[0], S))                 # Daumenballen
            else:
                tm, nm, b = _gelenk(t0, n0, t, n)
                r = radien[0] / max(math.cos(b / 2), 0.75) ** 0.5
                ringe.append(_ring(pts[0], tm, nm, r, S, hoecker=0.0025 + 0.005 * math.sin(b / 2)))
            glied.append(-1)
        else:
            tp, np_ = glieder[j - 1]
            tm, nm, b = _gelenk(tp, np_, t, n)
            hk = (0.0030 if (daumen and j == 1) else 0.0016) + 0.004 * math.sin(b / 2)
            r = radien[j] / max(math.cos(b / 2), 0.75) ** 0.5
            ringe.append(_ring(pts[j], tm, nm, r, S, hoecker=hk))
            glied.append(j - 1)                          # Gelenkring gehoert zum Ende des Glieds davor
        if F["mitte"]:
            l = np.linalg.norm(pts[j + 1] - pts[j])
            if l > 0.030:                              # nur lange Glieder bekommen einen Mittelring
                ringe.append(_ring(pts[j] + t * l * 0.5, t, n, 0.5 * (radien[j] + radien[j + 1]) * 0.93, S,
                                   polster=0.0012))
                glied.append(j)
    t, n = glieder[-1]
    r = radien[-1]
    ringe.append(_ring(pts[-1] - t * r * 0.7, t, n, r, S, polster=0.0008))
    glied.append(len(glieder) - 1)
    spitze = pts[-1] + n * r * 0.05
    return ringe, spitze, glied


def mittelhand(h, fassung):
    """Querschnitte der Mittelhand: Handgelenk, Ballen, Mitte, Knoechelreihe (folgt dem Bogen der Grundgelenke)."""
    S = FASSUNG[fassung]["hand"]
    w = h.get("woelbung", 0.0)
    mx = np.array([FINGER[f][0][0] for f in FINGERNAMEN])
    my = np.array([finger_kette(f, h)[0][0][1] for f in FINGERNAMEN])
    mz = np.array([finger_kette(f, h)[0][0][2] for f in FINGERNAMEN])
    # (y, Mitte x, halbe Breite, Dicke Handflaeche, Dicke Handruecken, Daumenballen, Kleinfingerballen)
    schnitte = [(0.000, 0.000, 0.029, 0.017, 0.016, 0.000, 0.000),
                (0.030, 0.002, 0.037, 0.019, 0.016, 0.007, 0.004),
                (0.062, 0.001, 0.041, 0.014, 0.0145, 0.002, 0.003),
                (None, 0.001, 0.0415, 0.0105, 0.0125, 0.000, 0.000)]
    ringe = []
    for y, cx, hw, tp, td, th, hy in schnitte:
        R = []
        for k in range(S):
            f = 2 * math.pi * (k + 0.5) / S
            c, s = math.cos(f), math.sin(f)
            x = cx + hw * c
            z = (tp if s > 0 else td) * s
            if s > 0 and c > 0.2:
                z += th * s * c
                x += th * 0.4 * c
            if s > 0 and c < -0.2:
                z += hy * s * (-c)
            if y is None:
                yy = float(np.interp(x, mx[::-1], my[::-1])) - 0.004
                zz = float(np.interp(x, mx[::-1], mz[::-1]))
                R.append((x, yy, z + zz))
            else:
                hohl = -0.004 * w if (s > 0.5 and abs(c) < 0.6 and y > 0.02) else 0.0
                R.append((x, y, z + hohl))
        ringe.append(np.array(R))
    return ringe


def stulpe(fassung, laenge=0.034, weite=(0.030, 0.034), dicke=(0.021, 0.026)):
    """Handschuhschaft: vom Handgelenk zum Arm hin (-y) ausgestellt, mit Kante am Ende."""
    S = FASSUNG[fassung]["stulpe"]
    ringe = []
    for y, hw, ht in ((0.006, weite[0], dicke[0]), (-laenge * 0.55, 0.5 * (weite[0] + weite[1]), 0.5 * (dicke[0] + dicke[1])),
                      (-laenge, weite[1], dicke[1])):
        ringe.append(np.array([(hw * math.cos(2 * math.pi * (k + 0.5) / S), y, ht * math.sin(2 * math.pi * (k + 0.5) / S))
                               for k in range(S)]))
    if fassung == "spiel":
        ringe = [ringe[0], ringe[2]]
    return ringe


def schwimmhaut(m, h, dp):
    """Keil zwischen Daumen und Zeigefinger: vom Daumen-Grundgelenk und der Mitte des Mittelhandknochens zum
    Zeigefinger-Grundgelenk; so waechst der Daumen aus dem Ballen statt frei neben der Hand zu stehen."""
    zp = finger_kette("zeige", h)[0][0] + np.array((-0.004, -0.010, 0.0))
    A = [dp[1] * 0.8 + dp[0] * 0.2, dp[0] * 0.45 + dp[1] * 0.55, zp]
    nrm = _n(np.cross(A[1] - A[0], A[2] - A[0]))
    o = len(m.v)
    for d in (0.0065, -0.0065):
        m.v.extend(tuple(p + nrm * d) for p in A)
    m.f += [(o, o + 1, o + 2), (o + 5, o + 4, o + 3), (o, o + 3, o + 4, o + 1), (o + 1, o + 4, o + 5, o + 2),
            (o + 2, o + 5, o + 3, o)]


def netz(h, fassung="key", spiegeln=False, stulpe_laenge=0.034, stulpe_weite=(0.030, 0.034), mit_stulpe=True):
    """Ganze Hand als Netz in lokalen Achsen (Vierecke und Dreiecke)."""
    m = Netz()
    _schlauch(m, mittelhand(h, fassung), None, boden=True, deckel=True)
    for f in FINGERNAMEN:
        pts, gl = finger_kette(f, h)
        ringe, sp, _ = finger_ringe(pts, gl, FINGER[f][2], fassung)
        _schlauch(m, ringe, sp)
    pts, gl = daumen_kette(h)
    ringe, sp, _ = finger_ringe(pts, gl, DAUMEN_R, fassung, basis=0.012, daumen=True)
    _schlauch(m, ringe, sp)
    schwimmhaut(m, h, pts)
    if mit_stulpe:
        _schlauch(m, stulpe(fassung, stulpe_laenge, stulpe_weite), None, boden=True, deckel=True)
    if spiegeln:
        m.v = [(-x, y, z) for x, y, z in m.v]
        m.f = [tuple(reversed(f)) for f in m.f]
    return m


# ---------------------------------------------------------------------------------------------------------------------------
# Platzieren und Anlegen
# ---------------------------------------------------------------------------------------------------------------------------
def rahmen(ursprung, distal, palmar, spiegeln=False):
    """Abbildung lokale Hand -> Welt: Handgelenk bei `ursprung`, Finger nach `distal`, Handflaeche nach `palmar`.
    Mit spiegeln=True ist lokales x die Kleinfingerseite (gespiegelte Hand), sonst die Daumenseite."""
    y = _n(distal)
    z = _n(np.asarray(palmar, float) - y * (y @ np.asarray(palmar, float)))
    x = np.cross(y, z)
    R = np.stack([x, y, z], 1)
    o = np.asarray(ursprung, float)

    def welt(P):
        P = np.asarray(P, float)
        if spiegeln:
            P = P * np.array((-1.0, 1.0, 1.0))
        return P @ R.T + o
    def zurueck(P):
        P = (np.asarray(P, float) - o) @ R
        return P * np.array((-1.0, 1.0, 1.0)) if spiegeln else P
    welt.R, welt.o, welt.spiegeln, welt.zurueck = R, o, spiegeln, zurueck
    return welt


def _suchen(kosten, w, grenzen, raster=(), runden=60):
    """Kleine Koordinatensuche: erst ein grobes Raster ueber die ersten Winkel (`raster` = Wertelisten), dann jeden
    Winkel einzeln mit kleiner werdender Schrittweite verbessern."""
    import itertools
    w, best = list(w), kosten(w)
    for kombi in itertools.product(*raster):
        v = list(kombi) + w[len(kombi):]
        k = kosten(v)
        if k < best:
            w, best = v, k
    for st in (16.0, 8.0, 4.0, 2.0, 1.0):
        for _ in range(runden // 5):
            besser = False
            for i in range(len(w)):
                for sg in (1, -1):
                    v = list(w)
                    v[i] = float(np.clip(v[i] + sg * st, *grenzen[i]))
                    k = kosten(v)
                    if k < best - 1e-7:
                        w, best, besser = v, k, True
            if not besser:
                break
    return [float(x) for x in w], best


def _strafe(name, hh, nach_welt, abstand, luft, erstes, gewicht=4.0):
    if abstand is None:
        return 0.0
    G = _glied_punkte(name, hh, "key")
    return sum(gewicht * max(0.0, luft - float(np.min(abstand(nach_welt(g))))) for g in G[erstes:])


def daumen_zielen(h, ziele, nach_welt=None, abstand=None, luft=0.002, gewichte=None, strafe=4.0, grob=True,
                  mit_ballen=False):
    """Daumenwinkel (Abspreizen, Gegenueber, Drehung, MCP, IP) so suchen, dass die letzten Gelenke nahe an `ziele`
    liegen (2 Punkte: IP und Kuppe, 3 Punkte: MCP, IP und Kuppe; lokale Achsen); mit `abstand` zaehlt jedes Eindringen
    in den Gegenstand als Strafe (`strafe` je Meter Eindringen; hoeher = lieber am Ziel vorbei als hinein; Ziele sind
    Gelenk-Mitten, also um den Fingerradius plus Luft vor die Oberflaeche legen). grob=False: ohne Raster, nur von der
    Haltung h aus nachbessern (z. B. zweiter Lauf mit hoher Strafe, damit die Haltung nicht in eine andere springt).
    mit_ballen=True: auch der Mittelhandknochen des Daumens (Ballen) zaehlt zur Strafe.
    Liefert (Haltung, Restkosten)."""
    h = copy.deepcopy(h)
    ziele = np.asarray(ziele, float)
    gewichte = gewichte or [1.0] * len(ziele)
    erstes = 4 - len(ziele)

    def kosten(w):
        hh = dict(h)
        hh["daumen"] = tuple(w)
        pts, _ = daumen_kette(hh)
        k = sum(g * np.linalg.norm(pts[erstes + i] - ziele[i]) for i, g in enumerate(gewichte))
        return k + _strafe("daumen", hh, nach_welt, abstand, luft, 0 if mit_ballen else 1, strafe)
    grenzen = [(-30, 90), (-60, 80), (-30, 90), (-10, MAX["daumen"][0]), (-10, MAX["daumen"][1])]
    w, best = _suchen(kosten, h["daumen"], grenzen,
                      (range(-20, 91, 15), range(-45, 81, 15), range(-20, 91, 20)) if grob else ())
    h["daumen"] = tuple(w)
    return h, best


def finger_zielen(h, name, ziele, nach_welt=None, abstand=None, luft=0.002, gewichte=None, beuge_max=(90, 40, 30),
                  spreizen=(-30, 30), strafe=4.0):
    """Wie daumen_zielen fuer einen Finger: Spreizung und Beugung so, dass PIP-, DIP-Gelenk und Kuppe (die letzten
    len(ziele) Punkte) nahe an `ziele` liegen; z. B. ein gestreckter Zeigefinger am Abzugsbuegel entlang."""
    h = copy.deepcopy(h)
    ziele = np.asarray(ziele, float)
    gewichte = gewichte or [1.0] * len(ziele)
    erstes = 4 - len(ziele)

    def kosten(w):
        hh = dict(h)
        hh[name] = tuple(w)
        pts, _ = finger_kette(name, hh)
        k = sum(g * np.linalg.norm(pts[erstes + i] - ziele[i]) for i, g in enumerate(gewichte))
        return k + _strafe(name, hh, nach_welt, abstand, luft, 0, strafe)
    grenzen = [spreizen, (-15, beuge_max[0]), (0, beuge_max[1]), (0, beuge_max[2])]
    w, best = _suchen(kosten, h[name], grenzen, (range(spreizen[0], spreizen[1] + 1, 10), range(-15, beuge_max[0] + 1, 15)))
    h[name] = tuple(w)
    return h, best


def _glied_punkte(name, h, fassung):
    if name == "daumen":
        pts, gl = daumen_kette(h)
        ringe, sp, glied = finger_ringe(pts, gl, DAUMEN_R, fassung, basis=0.012, daumen=True)
    else:
        pts, gl = finger_kette(name, h)
        ringe, sp, glied = finger_ringe(pts, gl, FINGER[name][2], fassung)
    P = [np.vstack([ringe[i] for i in range(len(ringe)) if glied[i] == g]) for g in range(max(glied) + 1)]
    P[-1] = np.vstack([P[-1], sp[None]])
    return P


def anlegen(h, abstand, nach_welt, finger=("mittel", "ring", "klein"), luft=0.002, schritt=2.0, fassung="key",
            protokoll=None, nur_grund=()):
    """Beugt die genannten Finger (und "daumen") bis zur Beruehrung mit `luft` Abstand; liefert die neue Haltung.
    Je Schritt beugen alle freien Gelenke im Verhaeltnis VERHAELTNIS; beruehrt Glied g, bleiben Gelenke 0..g stehen.
    Fingernamen in `nur_grund` beugen nur im Grundgelenk (der Rest bleibt wie in der Haltung)."""
    h = copy.deepcopy(h)
    for name in finger:
        if name == "daumen":
            idx, grenze, verh = (3, 4), MAX["daumen"], VERHAELTNIS["daumen"]
            erstes = 1                                   # Glied 0 (Mittelhandknochen) haengt nicht an MCP/IP
        else:
            idx, grenze, verh = (1, 2, 3), MAX["finger"], VERHAELTNIS["finger"]
            erstes = 0
        fest = [False] * len(idx)
        # erst oeffnen, bis kein Glied mehr im Gegenstand steckt (die Grundhaltung darf zu weit geschlossen sein)
        for _ in range(60):
            G = _glied_punkte(name, h, fassung)
            if min(np.min(abstand(nach_welt(G[g]))) for g in range(erstes, len(G))) >= luft:
                break
            neu = list(h[name])
            for j, i in enumerate(idx):
                neu[i] = max(neu[i] - schritt * verh[j], -15.0 if j == 0 else 0.0)
            if neu == list(h[name]):
                break
            h[name] = tuple(neu)
        if name in nur_grund:                            # z. B. gestreckter Zeigefinger: nur das Grundgelenk legt an
            fest = [False] + [True] * (len(idx) - 1)
        for _ in range(200):
            if all(fest):
                break
            neu = list(h[name])
            for j, i in enumerate(idx):
                if not fest[j]:
                    neu[i] = min(neu[i] + schritt * verh[j], grenze[j])
            if neu == list(h[name]):
                break
            versuch = dict(h)
            versuch[name] = tuple(neu)
            G = _glied_punkte(name, versuch, fassung)
            treffer = None
            for g in range(erstes, len(G)):
                if np.min(abstand(nach_welt(G[g]))) < luft:
                    treffer = g
                    break
            if treffer is None:
                h[name] = tuple(neu)
                continue
            for j in range(min(treffer - erstes + 1, len(idx))):
                fest[j] = True
        if protokoll is not None:
            protokoll.append((name, tuple(round(float(a), 1) for a in h[name])))
    return h


def abstand_aus_objekten(objs):
    """Vorzeichenbehafteter Abstand (Spielachsen, innen negativ) zu Blender-Objekten: naechster Punkt per BVH, innen per
    Paritaet aus drei Strahlen."""
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree
    verts, tris = [], []
    for ob in objs:
        me = ob.data
        me.calc_loop_triangles()
        o = len(verts)
        verts.extend(tuple(ob.matrix_world @ v.co) for v in me.vertices)
        tris.extend(tuple(o + i for i in t.vertices) for t in me.loop_triangles)
    baum = BVHTree.FromPolygons(verts, tris)
    strahlen = [Vector(_n(d)) for d in ((0.31, 0.83, 0.47), (-0.72, 0.21, -0.66), (0.12, -0.55, 0.83))]

    def innen(p):
        st = 0
        for d in strahlen:
            o, k = p.copy(), 0
            for _ in range(30):
                hit = baum.ray_cast(o, d, 2.0)[0]
                if hit is None:
                    break
                k += 1
                o = hit + d * 1e-5
            st += k % 2
        return st >= 2

    def abstand(P):
        P = np.atleast_2d(np.asarray(P, float))
        out = np.empty(len(P))
        for i, q in enumerate(P):
            p = Vector((q[0], -q[2], q[1]))
            loc = baum.find_nearest(p)[0]
            d = (p - loc).length
            out[i] = -d if (d < 0.03 and innen(p)) else d
        return out
    return abstand
