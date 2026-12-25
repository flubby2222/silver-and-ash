"""Tuerrahmen (Issue #1574): Spitzbogen (Holztuer), Schultersturz (Eisen- und verschlossene Tuer), Bossportal.

Aufbau einer Haelfte, von der Tuerebene nach vorn (z = 0 .. 1):
  0 .. S      Anschlagbogen: der alte innerste Lauf (R 1,4375, Oeffnung 1,75 m), unveraendert
  S .. P      Fluegelnische: hier liegen die offenen Fluegel
  P .. 1      Vorderbogen: NEU. Seine Stirn liegt genau in der Wandebene (z = 1), dort treffen auch die Schuesse
Die hintere Haelfte ist die vordere, um die Hochachse gedreht; beide teilen ihre Felder im Atlas."""
import math

import numpy as np

from tuer_werkzeug import PB, PX, TB, Vector, flach, heilen  # noqa: F401

XC, R_IN, ANSATZ, FUSS = -0.5625, 1.4375, 2.0, 0.875        # Lauf wie in tools/models/door.py
HOCH, STURZ = 3.5, 3.36
FASE = 3 * PX
BREIT = 0.125                                                # Bogensteine und Gewaende bis zur Zellgrenze
VERDECKT = flach("Stein", 2)


def bogen(R, n=6, xc=XC, ansatz=ANSATZ):
    ende = math.atan2(math.sqrt(R * R - xc * xc), -xc)
    return [(xc + R * math.cos(ende * i / n), ansatz + R * math.sin(ende * i / n)) for i in range(n + 1)]


def zufall(x):
    return np.mod(np.sin(np.asarray(x, float) * 12.9898 + 4.137) * 43758.5453, 1.0)


class Haelften:
    """Traegt jede Flaeche viermal ein: links/rechts und vorn/hinten. Geteilte Felder werden zuletzt von vorn rechts
    beschrieben; uv kommt aus der Lage in der rechten vorderen Haelfte."""

    def __init__(self, netz):
        self.n, self.liste = netz, []

    def fl(self, pts, tag, feld, uv, je_seite=False, daten=0):
        self.liste.append((pts, tag, feld, uv, je_seite, daten))

    def bauen(self):
        n = self.n
        for dreh, name in ((-1, "portal_back"), (1, "portal_front")):
            n.gruppe(name)
            k = n.neu()
            for sx in (-1, 1):
                for pts, tag, feld, uv, je_seite, daten in self.liste:
                    P = [(dreh * sx * x, y, dreh * z) for x, y, z in pts]
                    q = [(sx * u, v) for u, v in uv] if je_seite else uv
                    n.flaeche(k, P, tag, feld, q, daten)
            heilen(n, k)


def sauber(P):
    out = []
    for p in P:
        if not out or math.dist(p, out[-1]) > 1e-7:
            out.append(p)
    return out[:-1] if len(out) > 1 and math.dist(out[0], out[-1]) < 1e-7 else out


def einzelrahmen(netz, vorn, S, P, pfosten, nische):
    """vorn: Folge ((x, y), Fase aussen oder None) der Vorderoeffnung vom Boden zur Mitte x = 0."""
    h = Haelften(netz)
    innen = bogen(R_IN)
    # Anschlagbogen: Leibung mit der Naht bei 0,07 (so tief wie der Fluegel), Pfosten, Absatz
    s = 0.0
    for a, b in zip(innen, innen[1:]):
        l = math.dist(a, b)
        for z0, z1 in ((0, 0.07), (0.07, S)):
            h.fl([(*a, z0), (*b, z0), (*b, z1), (*a, z1)], "anschlag", "anschlag", [(s, z0), (s + l, z0), (s + l, z1), (s, z1)])
        s += l
    h.fl([(pfosten, 0, 0), (pfosten, 0, S), (pfosten, 2, S), (pfosten, 2, 0)], "pfosten", "pfosten",
         [(0, 0), (S, 0), (S, 2), (0, 2)])
    # Absatz am Bogenfuss: faechert von der hinteren Ecke, damit kein Dreieck ganz im Leibungsstreifen |z| < 0,07 liegt
    # (DoorFrameLookTests zaehlt dort nur die Leibung selbst)
    k = [(pfosten, 2, S), (pfosten, 2, 0), (FUSS, 2, 0), (FUSS, 2, 0.07), (FUSS, 2, S)]
    for i in (1, 2, 3):
        h.fl([k[0], k[i], k[i + 1]], "anschlag", VERDECKT, [(0, 0)] * 3)
    # Stirn des Anschlagbogens in der Nische
    stirn = [(nische, 2.0), (FUSS, 2.0)] + innen[1:] + [(0, STURZ), (nische, STURZ)]
    h.fl([(x, y, S) for x, y in sauber(stirn)], "stirn", "stirn", sauber(stirn))
    if nische - pfosten > 1e-6:
        q = [(pfosten, 0), (nische, 0), (nische, 2), (pfosten, 2)]
        h.fl([(x, y, S) for x, y in q], "stirn", flach("Stein", 7), [(0, 0)] * 4)
    # Nische
    h.fl([(nische, 0, S), (nische, 0, P), (nische, STURZ, P), (nische, STURZ, S)], "nische", "nische",
         [(S, 0), (P, 0), (P, STURZ), (S, STURZ)])
    h.fl([(0, STURZ, S), (nische, STURZ, S), (nische, STURZ, P), (0, STURZ, P)], "nischendecke", "nischendecke",
         [(0, S), (nische, S), (nische, P), (0, P)])
    # Vorderbogen: Rueckseite, Leibung, Fase, Stirn
    C = [c for c, _ in vorn]
    O = [o or c for c, o in vorn]
    rueck = [(nische, 0)] + C + [(0, STURZ), (nische, STURZ)]
    h.fl([(x, y, P) for x, y in sauber(rueck)], "stirn", "rueck", sauber(rueck))
    s = 0.0
    zf = 1.0 - FASE
    for i in range(len(C) - 1):
        a, b, oa, ob = C[i], C[i + 1], O[i], O[i + 1]
        l = math.dist(a, b)
        if l > 1e-6:
            h.fl([(*a, P), (*b, P), (*b, zf), (*a, zf)], "leibung", "leibung", [(s, P), (s + l, P), (s + l, zf), (s, zf)])
            h.fl([(*a, zf), (*b, zf), (*ob, 1.0), (*oa, 1.0)], "fase", "leibung",
                 [(s, zf), (s + l, zf), (s + l, 1.0), (s, 1.0)])
        elif math.dist(oa, ob) > 1e-6:                        # Fasenanlauf
            aussen = ob if vorn[i + 1][1] else oa
            h.fl([(*a, zf), (*a, 1.0), (*aussen, 1.0)], "fase", flach("Stein", 12 if vorn[i + 1][1] else 8), [(0, 0)] * 3)
        s += l
    teil = next(i for i, c in enumerate(C) if abs(c[1] - 2.0) < 1e-6 and vorn[i][1])
    unten = sauber([(1, 0)] + O[:teil + 1] + [(1, 2.0)])
    oben = sauber(O[teil:] + [(0, HOCH), (1, HOCH), (1, 2.0)])
    h.fl([(x, y, 1.0) for x, y in unten], "gewaende", "gewaende", unten)
    h.fl([(x, y, 1.0) for x, y in oben], "front", "front", oben, je_seite=True)
    # Kappen (nie zu sehen): Tuerebene, Zellgrenze, Decke, Boden
    kappe = sauber([(pfosten, 0), (1, 0), (1, HOCH), (0, HOCH)] + innen[::-1] + [(pfosten, 2.0)])
    h.fl([(x, y, 0.0) for x, y in kappe], "kappe", VERDECKT, [(0, 0)] * len(kappe))
    h.fl([(1, 0, 0), (1, 0, 1), (1, HOCH, 1), (1, HOCH, 0)], "kappe", VERDECKT, [(0, 0)] * 4)
    h.fl([(0, HOCH, 0), (1, HOCH, 0), (1, HOCH, 1), (0, HOCH, 1)], "kappe", VERDECKT, [(0, 0)] * 4)
    grund = sauber([(pfosten, 0), (1, 0), (1, 1), (FUSS, 1), (FUSS, P), (nische, P), (nische, S), (pfosten, S)])
    h.fl([(x, 0, z) for x, z in grund], "kappe", VERDECKT, [(0, 0)] * len(grund))
    h.bauen()


def versetzt(zug, f):
    """Linienzug (vom Boden zur Mitte) um f von der Oeffnung weg versetzt; endet er auf x = 0, bleibt er dort."""
    P = [np.array(p, float) for p in zug]
    N = []
    for a, b in zip(P, P[1:]):
        d = (b - a) / np.linalg.norm(b - a)
        N.append(np.array((d[1], -d[0])))
    if P[-1][0] < 1e-9:
        N.append(N[-1] * np.array((-1, 1)))
    out = []
    for i, p in enumerate(P):
        n1, n2 = N[max(i - 1, 0)], N[min(i, len(N) - 1)]
        m = (n1 + n2) / np.linalg.norm(n1 + n2)
        out.append(tuple(float(c) for c in p + m * f / (m @ n1)))
    return out


def spitz_vorn():
    a = FUSS + FASE
    return [((FUSS, 0), None), ((FUSS, .25), None), ((FUSS, .25), (a, .25)), ((FUSS, 1.8125), (a, 1.8125)),
            ((FUSS, 1.8125), None), ((FUSS, 2.0), None)] + list(zip(bogen(R_IN), bogen(R_IN + FASE)))


def schulter_vorn():
    k = [(FUSS, .25), (FUSS, 2.0), (FUSS, 2.5625), (0.855, 2.655), (0.81, 2.735), (0.75, 2.78), (0.75, 3.3125), (0.0, 3.3125)]
    return [((FUSS, 0), None), ((FUSS, .25), None)] + list(zip(k, versetzt(k, FASE)))


# ================================================================================================= Maler
def flecken(t, basis, reihe="Stein"):
    """Behauener Stein der Kacheln: ruhige grosse Flecken, wenige Ausbrueche, nichts unter 2 x 2 Texeln."""
    s = np.full(t.n, float(basis))
    s += 0.8 * (t.rauschen(7.0, 61) > 0.28) - 0.9 * (t.rauschen(12.0, 62) > 0.4)
    s -= 0.8 * (t.rauschen(4.0, 63) > 0.35)
    return s


SCHICHTEN = np.array([0.0, 0.25, 0.75, 1.0, 1.5, 1.8125, 2.0])


def schichten(y, grenzen=SCHICHTEN):
    """(Nummer der Steinschicht, Abstand zur Lagerfuge unten, oben)."""
    i = np.clip(np.searchsorted(grenzen, y, side="right") - 1, 0, len(grenzen) - 2)
    return i, y - grenzen[i], grenzen[i + 1] - y


def steinschicht(t, s, y, grenzen=SCHICHTEN, tiefe=3.2):
    i, u, o = schichten(y, grenzen)
    s += (zufall(i * 3.0 + 1) - 0.5) * 1.5
    s[u < PX] -= tiefe
    s[(o < PX)] += 1.0
    return s


def winkel(t, xc=XC, ansatz=ANSATZ):
    return np.arctan2(t.y - ansatz, np.abs(t.x) - xc), np.hypot(np.abs(t.x) - xc, t.y - ansatz)


def keile(w, ende, n):
    """Bogensteine: Nummer und Abstand (rad) zur naechsten Fuge; der Schlussstein sitzt mittig auf dem Scheitel."""
    f = w / ende * n
    i = np.floor(f)
    return i, np.minimum(f - i, i + 1 - f) * ende / n


ENDE = math.atan2(math.sqrt(1.5 ** 2 - XC ** 2), -XC)
N_KEIL = 6.5                                                  # 6 Steine je Seite und der halbe Schlussstein


def maler_einzel(kachel, art):
    def wand(t):
        sp = np.floor((t.x + 1.0) * 64 + 1e-6).astype(int) % 64
        ze = 63 - np.floor(t.y * 64 + 1e-6).astype(int) % 64
        t.setzen(None, "Stein", kachel[ze, sp].astype(float))

    def front(t):
        wand(t)
        s = flecken(t, 11.4)
        x, y = np.abs(t.x), t.y
        if art == "spitz":
            w, r = winkel(t)
            i, d = keile(w, ENDE, N_KEIL)
            aussen = R_IN + BREIT + 3 * PX * (np.mod(i, 2) == 1) * (x < 0.90)
            stein = (r < aussen) & (w > 0)
            s += (zufall(i * 5 + 2) - 0.5) * 1.5
            s[(d * r < 0.6 * PX)] = 6.6
            s[(r > aussen - PX) & (d * r >= 0.6 * PX)] -= 1.6
            s[(r < R_IN + FASE + 1.2 * PX) & (d * r >= 0.6 * PX)] += 1.2
            t.setzen(stein, "Stein", s)
            fuge = (r >= aussen) & (r < aussen + 1.1 * PX) & (w > 0) & (x < 1 - PX)
            t.setzen(fuge, "Stein", 5.0)
        else:
            sturz = (y >= 3.3125 - PX) & (x < 0.75 + 0.125)
            schulter = (y < 3.3125) & (x > 0.70)
            g = np.array([1.75, 2.25, 2.5625, 3.0, 3.3125, 3.5])
            q = steinschicht(t, s.copy(), y, g)
            t.setzen(schulter, "Stein", q)
            t.setzen(schulter & (x > 1 - PX), "Stein", 6.0)
            l = s.copy()
            l[y < 3.3125 + FASE + PX] += 1.2
            l[y > 3.5 - PX] -= 1.0
            # drei Balkensteine, der mittlere als Keil: so traegt ein scheitrechter Sturz
            schraeg = 0.27 + (y - 3.3125) * 0.45
            l += (zufall(np.floor(t.x * 1.7 + 9)) - 0.5) * 0.8
            l[np.abs(x - schraeg) < 0.6 * PX] = 6.4
            l[np.abs(x - 0.75 - 0.125 + PX / 2) < 0.6 * PX] = 6.0
            t.setzen(sturz, "Stein", l)
            t.setzen((y >= 3.3125) & (x >= 0.875), "Stein", q)

    def gewaende(t):
        g = SCHICHTEN if art == "spitz" else np.array([0, 0.25, 0.75, 1.25, 1.75, 2.25])
        s = steinschicht(t, flecken(t, 11.4), t.y, g)
        s[t.y < 0.25] -= 0.8                                  # Sockelstein
        if art == "spitz":
            s[(t.y > 1.8125 + PX)] += 1.0                      # Kaempfer, darunter sein Schatten
            s[(t.y < 1.8125) & (t.y > 1.8125 - 3 * PX)] -= 1.6
        s[np.abs(t.x) > 1 - PX] = 6.0                           # Stossfuge zur Wandkachel
        t.setzen(None, "Stein", s)

    def leibung(t, plus=0.0):
        w, r = winkel(t)
        s = flecken(t, 10.2 + plus)
        s[t.ny < -0.2] = 10.0 + plus                          # Konsole und Unterseite ruhig: dort sitzt schon der Schatten
        s[(t.ny < -0.5) & (t.ny > -0.95)] += 1.8                # Schraege der Konsole: sonst steht sie als dunkler Fleck da
        g = SCHICHTEN if art == "spitz" else np.array([0, .25, .75, 1.25, 1.75, 2.25, 2.5625, 3.0, 3.3125, 3.6])
        unten = (t.y <= 2.0) | (art != "spitz")
        q = steinschicht(t, s.copy(), t.y, g)
        s[unten] = q[unten]
        if art == "spitz":
            i, d = keile(w, ENDE, N_KEIL)
            s[~unten] += ((zufall(i * 5 + 2) - 0.5) * 1.5)[~unten]
            s[~unten & (d * r < 0.6 * PX)] -= 3.2
        elif art == "schulter":
            decke = t.ny < -0.8
            s[decke & (np.abs(np.abs(t.x) - 0.27) < 0.6 * PX)] -= 3.0
        t.setzen(None, "Stein", s)

    def fase(t):
        leibung(t, 2.4)

    def nische(t):
        """Seitenwand der Fluegelnische: Mauerwerk im Fugenmass der Wand (Lagen 0,25), nach hinten dunkler."""
        z = np.floor(t.y / 0.25)
        u = np.mod(np.abs(t.z) + np.mod(z, 2) * 0.23 + zufall(z) * 0.1, 0.46)
        s = flecken(t, 9.2) + (zufall(z * 7 + np.floor((np.abs(t.z) + np.mod(z, 2) * 0.23) / 0.46)) - 0.5) * 1.6
        s[(np.mod(t.y, 0.25) < PX) | (u < PX)] -= 2.8
        s -= 2.2 * np.clip(1.0 - np.abs(t.z), 0, 1)
        t.setzen(None, "Stein", s)

    def stirn(t):
        """Stirn des Anschlagbogens und Rueckseite des Vorderbogens (im Schatten der Nische)."""
        w, r = winkel(t)
        i, d = keile(w, ENDE, N_KEIL)
        s = flecken(t, 7.6)
        ring = (r < R_IN + 0.14) & (r > R_IN) & (w > 0)
        s[ring] += 1.6
        s[ring & (d * r < 0.6 * PX)] -= 2.6
        s[(r >= R_IN + 0.14) & (r < R_IN + 0.14 + PX) & (w > 0)] -= 2.4
        t.setzen(None, "Stein", s)

    def anschlag(t):
        w, r = winkel(t)
        i, d = keile(w, ENDE, N_KEIL)
        s = flecken(t, 9.0) + (zufall(i * 5 + 2) - 0.5) * 1.2
        s[d * r < 0.6 * PX] -= 2.6
        t.setzen(None, "Stein", s)

    def pfosten(t):
        t.setzen(None, "Stein", steinschicht(t, flecken(t, 8.6), t.y))

    def decke(t):
        t.setzen(None, "Stein", flecken(t, 6.6) - 1.0 * (np.mod(np.abs(t.x) + 0.1, 0.4) < PX))

    return {"front": front, "gewaende": gewaende, "leibung": leibung, "fase": fase, "nische": nische, "stirn": stirn,
            "anschlag": anschlag, "pfosten": pfosten, "nischendecke": decke, "kappe": decke}


# ================================================================================================= Bossportal
B_XC, B_ANSATZ, B_R = -1.5, 3.2, [3.1, 2.9, 2.7, 2.5]         # Masse aus boss_portal.py und Core/World/BossPortal.cs
B_TIEFE = [1.0, 0.85, 0.6, 0.35, 0.0]                         # Gewaende: Tiefen der Laeufe
B_BOGEN = [1.0, 0.50, 0.30, 0.095, 0.0]                       # darueber: zurueckgesetzte Boegen
B_HOCH, B_HALB = 6.0, 2.0


def bossportal(netz):
    h = Haelften(netz)
    hw = [r + B_XC for r in B_R]
    boegen = [bogen(r, 8, B_XC, B_ANSATZ) for r in B_R]
    # Wandebene: nur sie traegt die Wandkachel (an den Metergrenzen geteilt, ein gemeinsames 64er Feld)
    kachelflaeche(h, [(hw[0], 0), (B_HALB, 0), (B_HALB, B_ANSATZ), (hw[0], B_ANSATZ)])
    ring = [(B_HALB, B_ANSATZ)] + boegen[0] + [(0.0, B_HOCH)]
    for p, q in zip(ring, ring[1:]):
        kachelflaeche(h, [(B_HALB, B_HOCH), p, q])
    for k in range(3):
        a, b = boegen[k], boegen[k + 1]
        z = B_BOGEN[k + 1]
        s = 0.0
        for j in range(8):
            la = math.dist(a[j], a[j + 1])
            h.fl([(*a[j], z), (*a[j + 1], z), (*b[j + 1], z), (*b[j], z)], "ring", "ring%d" % k,
                 [(s, 0.2), (s + la, 0.2), (s + la, 0), (s, 0)], daten=k)
            s += la
        zg = B_TIEFE[k + 1]
        h.fl([(hw[k], B_ANSATZ, zg), (hw[k + 1], B_ANSATZ, zg), (hw[k + 1], B_ANSATZ, z), (hw[k], B_ANSATZ, z)], "absatz",
             "absatz%d" % k, [(0, zg), (0.2, zg), (0.2, z), (0, z)], daten=k)
        h.fl([(hw[k + 1], 0, zg), (hw[k], 0, zg), (hw[k], B_ANSATZ, zg), (hw[k + 1], B_ANSATZ, zg)], "dienst", "dienst%d" % k,
             [(0, 0), (0.2, 0), (0.2, B_ANSATZ), (0, B_ANSATZ)], daten=k)
    for k in range(4):
        a, s = boegen[k], 0.0
        z0, z1 = B_BOGEN[k], B_BOGEN[k + 1]
        for j in range(8):
            la = math.dist(a[j], a[j + 1])
            h.fl([(*a[j], z0), (*a[j + 1], z0), (*a[j + 1], z1), (*a[j], z1)], "bogenleibung", "bl%d" % k,
                 [(s, z0), (s + la, z0), (s + la, z1), (s, z1)], daten=k)
            s += la
        z0, z1 = B_TIEFE[k], B_TIEFE[k + 1]
        h.fl([(hw[k], 0, z0), (hw[k], 0, z1), (hw[k], B_ANSATZ, z1), (hw[k], B_ANSATZ, z0)], "pfostenleibung", "pl%d" % k,
             [(z0, 0), (z1, 0), (z1, B_ANSATZ), (z0, B_ANSATZ)], daten=k)
    # Kappen
    V = VERDECKT
    kappe = [(1.0, 0), (B_HALB, 0), (B_HALB, B_HOCH), (0, B_HOCH)] + boegen[3][::-1]
    h.fl([(x, y, 0.0) for x, y in kappe], "kappe", V, [(0, 0)] * len(kappe))
    h.fl([(B_HALB, 0, 0), (B_HALB, 0, 1), (B_HALB, B_HOCH, 1), (B_HALB, B_HOCH, 0)], "kappe", V, [(0, 0)] * 4)
    h.fl([(0, B_HOCH, 0), (B_HALB, B_HOCH, 0), (B_HALB, B_HOCH, 1), (0, B_HOCH, 1)], "kappe", V, [(0, 0)] * 4)
    grund = [(1.0, 0), (B_HALB, 0), (B_HALB, 1.0)]
    for k in range(3):
        grund += [(hw[k], B_TIEFE[k]), (hw[k], B_TIEFE[k + 1])]
    grund += [(hw[3], B_TIEFE[3])]
    h.fl([(x, 0, z) for x, z in grund], "kappe", V, [(0, 0)] * len(grund))
    h.bauen()
    # Strebepfeiler, Deckplatte, Fiale (eigene Koerper, gleiche Masse wie bisher)
    for dreh, name in ((-1, "portal_back"), (1, "portal_front")):
        netz.gruppe(name)
        for sx in (-1, 1):
            quader(netz, dreh, sx, 1.72, 2.0, 0.0, 5.3, 1.0, 1.24, "pfeiler")
            quader(netz, dreh, sx, 1.66, 2.0, 5.3, 5.45, 1.0, 1.3, "platte")
            spitze(netz, dreh, sx, 1.86, 5.45, 1.15, 0.12, 5.95)


def kachelflaeche(h, poly):
    """Vieleck der Wandebene, je Meter geteilt; uv in der Wandkachel [0, 1)^2, links und rechts in Weltphase."""
    def schnitt(P, ax, grenze, ge):
        out = []
        for i, b in enumerate(P):
            a = P[i - 1]
            ia, ib = ((a[ax] >= grenze - 1e-9), (b[ax] >= grenze - 1e-9)) if ge else ((a[ax] <= grenze + 1e-9), (b[ax] <= grenze + 1e-9))
            if ia != ib:
                t = (grenze - a[ax]) / (b[ax] - a[ax])
                out.append((a[0] + t * (b[0] - a[0]), a[1] + t * (b[1] - a[1])))
            if ib:
                out.append(b)
        return out
    for i in range(0, 2):
        for j in range(0, 6):
            P = sauber(schnitt(schnitt(schnitt(schnitt(poly, 0, i, True), 0, i + 1, False), 1, j, True), 1, j + 1, False))
            if len(P) < 3 or abs(sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(P, P[1:] + P[:1]))) < 1e-6:
                continue
            h.fl([(x, y, 1.0) for x, y in P], "kachel", "kachel", [(x - i, y - j, i) [:2] for x, y in P], daten=-1)


def quader(netz, dreh, sx, x0, x1, y0, y1, z0, z1, tag):
    k = netz.neu()
    f = lambda x, y, z: (dreh * sx * x, y, dreh * z)          # noqa: E731
    F = netz.flaeche
    F(k, [f(x0, y0, z1), f(x1, y0, z1), f(x1, y1, z1), f(x0, y1, z1)], tag, tag + "v", [(x0, y0), (x1, y0), (x1, y1), (x0, y1)])
    for x, n in ((x0, "i"), (x1, "a")):
        F(k, [f(x, y0, z0), f(x, y0, z1), f(x, y1, z1), f(x, y1, z0)], tag, tag + n, [(z0, y0), (z1, y0), (z1, y1), (z0, y1)])
    F(k, [f(x0, y1, z0), f(x1, y1, z0), f(x1, y1, z1), f(x0, y1, z1)], tag, flach("Portal", 14), None)
    F(k, [f(x0, y0, z0), f(x1, y0, z0), f(x1, y0, z1), f(x0, y0, z1)], tag, flach("Portal", 5), None)
    F(k, [f(x0, y0, z0), f(x1, y0, z0), f(x1, y1, z0), f(x0, y1, z0)], tag, VERDECKT, None)


def spitze(netz, dreh, sx, cx, y0, cz, halb, y1):
    k = netz.neu()
    c = [(cx - halb, cz + halb), (cx + halb, cz + halb), (cx + halb, cz - halb), (cx - halb, cz - halb)]
    P = [(dreh * sx * x, y0, dreh * z) for x, z in c]
    t = (dreh * sx * cx, y1, dreh * cz)
    for i in range(4):
        netz.flaeche(k, [P[i], P[(i + 1) % 4], t], "fiale", "fiale", [(0, 0), (2 * halb, 0), (halb, y1 - y0)])
    netz.flaeche(k, P, "fiale", VERDECKT, None)


def maler_boss(kachel):
    ENDEN = [math.atan2(math.sqrt(r * r - B_XC ** 2), -B_XC) for r in B_R]
    R_ = "Portal"
    HOEHEN = np.array([0, 0.3125, 0.8125, 1.3125, 1.8125, 2.3125, 2.875, 3.0, 3.2])

    def wand(t):
        t.setzen(None, "Stein", kachel[63 - np.floor(t.v * 64 + 1e-6).astype(int) % 64,
                                       np.floor(t.u * 64 + 1e-6).astype(int) % 64].astype(float))

    def ring(t):
        """Bogensteine: an der Innenkante ein Rundstab (hell, darunter eine Kehle), Fugen je Lauf versetzt."""
        w, r = winkel(t, B_XC, B_ANSATZ)
        k = t.daten.astype(int)
        innen = np.array(B_R)[k + 1]
        s = flecken(t, 11.0 + 0.0)
        n = np.array([9.5, 8.5, 7.5])[k]
        i, d = keile(w, np.array(ENDEN)[k], n)
        s += (zufall(i * 5 + k * 17) - 0.5) * 1.4
        q = r - innen
        s[(q < 4 * PX)] += 1.8
        s[(q < 1.2 * PX)] += 0.8
        s[(q >= 4 * PX) & (q < 6 * PX)] -= 3.0
        s[(d * r < 0.6 * PX) & (q >= 4 * PX)] -= 3.0
        s[q > 0.2 - PX] -= 1.6
        t.setzen(None, R_, s)

    def kapitell(t, s):
        """Kaempferzone 2,875 .. 3,2: Halsring, Kelch, Deckplatte; Sockel unten."""
        y = t.y
        s[(y > 3.0)] += 1.2
        s[(y > 3.2 - PX * 1.2)] += 1.2
        s[(y > 3.0) & (y < 3.0 + PX)] -= 4.0
        s[(y > 2.875) & (y < 3.0)] -= 2.4 - 16 * (y[(y > 2.875) & (y < 3.0)] - 2.875)
        s[(y > 2.8125) & (y <= 2.875)] += 1.4
        s[(y > 2.8125 - 2 * PX) & (y <= 2.8125)] -= 2.4
        s[(y > 0.3125 - 2 * PX) & (y < 0.3125)] += 1.6
        s[(y > 0.3125) & (y < 0.3125 + PX)] -= 3.0
        return s

    def dienst(t):
        """Gewaendestufe: ein Rundstab in der Mitte, Kehlen daneben, Steinschichten, Kapitell und Sockel."""
        s = flecken(t, 11.0) + (zufall(t.daten * 9 + schichten(t.y, HOEHEN)[0]) - 0.5) * 1.2
        u = t.u / 0.2
        schaft = (t.y > 0.3125) & (t.y < 2.8125)
        s[schaft & (np.abs(u - 0.5) < 0.24)] += 1.4
        s[schaft & (u > 0.5) & (u < 0.62)] += 0.8
        s[schaft & (np.abs(np.abs(u - 0.5) - 0.30) < 0.06)] -= 3.2
        i, lu, lo = schichten(t.y, HOEHEN)
        s[schaft & (lu < PX)] -= 2.2
        t.setzen(None, R_, kapitell(t, s))

    def pfostenleibung(t):
        i, lu, lo = schichten(t.y, HOEHEN)
        s = flecken(t, 9.6) + (zufall(t.daten * 11 + i) - 0.5) * 1.4
        s[lu < PX] -= 2.4
        s -= 1.8 * np.clip(0.9 - np.abs(t.z), 0, 1)
        t.setzen(None, R_, kapitell(t, s))

    def bogenleibung(t):
        w, r = winkel(t, B_XC, B_ANSATZ)
        i, d = keile(w, np.array(ENDEN)[t.daten.astype(int)], np.array([10.5, 9.5, 8.5, 7.5])[t.daten.astype(int)])
        s = flecken(t, 9.0) + (zufall(i * 3 + t.daten) - 0.5) * 1.2
        s[d * r < 0.6 * PX] -= 2.6
        s -= 1.8 * np.clip(0.9 - np.abs(t.z), 0, 1)
        t.setzen(None, R_, s)

    def absatz(t):
        t.setzen(None, R_, flecken(t, 12.0))

    def pfeiler(t):
        """Strebepfeiler: Quader im halben Meter, vorn drei schlanke Blendlanzetten uebereinander."""
        g = np.array([0, 0.3125, 0.8125, 1.3125, 1.8125, 2.3125, 2.8125, 3.3125, 3.8125, 4.3125, 4.8125, 5.31])
        s = steinschicht(t, flecken(t, 12.4), t.y, g, 2.8)
        s[t.y < 0.3125] -= 0.6
        vorn = np.abs(t.nz) > 0.5
        x = np.abs(t.x) - 1.86
        for y0, y1 in ((0.5, 1.75), (2.0, 3.25), (3.5, 4.75)):
            for plus, wert in ((2 * PX, 2.0), (0.0, None)):
                b, ys = 0.075, y1 - 0.13
                drin = (t.y >= y0 - plus) & (np.abs(x) <= b + plus) & (
                    (t.y <= ys) | ((np.hypot(x + b, t.y - ys) <= 2 * b + plus) & (np.hypot(x - b, t.y - ys) <= 2 * b + plus)))
                if wert is not None:
                    s[vorn & drin] = 13.6
                else:
                    s[vorn & drin] = 7.0 + 1.6 * np.clip((y1 - t.y[vorn & drin]) / 0.5, 0, 1)
        t.setzen(None, R_, s)

    def platte(t):
        s = flecken(t, 13.2)
        s[t.v1 - t.v < PX * 1.1] += 1.4
        s[t.v - t.v0 < PX * 2.1] -= 2.6
        t.setzen(None, R_, s)

    def fiale(t):
        s = flecken(t, 12.6)
        s[np.mod(t.y, 0.125) < PX] -= 2.4
        t.setzen(None, R_, s)

    return {"kachel": wand, "ring": ring, "dienst": dienst, "pfostenleibung": pfostenleibung, "bogenleibung": bogenleibung,
            "absatz": absatz, "pfeiler": pfeiler, "platte": platte, "fiale": fiale, "kappe": absatz}
