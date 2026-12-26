"""Schlanke Steinrahmen (#1574): hoechstens 400 Dreiecke je Datei (Richtwert der Art Bible), sonst wie tuer_rahmen.py.

Gegenueber tuer_rahmen.py: Die Fase der Vorderkante ist gemalt statt gebaut, der Anschlagbogen ist so tief wie der Fluegel (TIEF).
Das Bossportal behaelt Gewaendestufen, Strebepfeiler und den vorderen Bogenlauf als Koerper; die drei inneren Laeufe sind
eine Schraege bis zur Tuerebene, auf der Stufen, Rundstaebe und Keilsteine gemalt sind, und Deckplatte und Fiale sitzen als
ein Koerper auf dem Pfeiler. Tiefe des Anschlagbogens und Lauf der Schraege sind so gewaehlt, dass der Kopf der Fluegel beim
Schwenk nicht darunter weggeschnitten werden muss: sonst scheint oben Licht durch."""
import math

import numpy as np

import tuer_rahmen as RA
from tuer_rahmen import (ANSATZ, B_ANSATZ, B_HALB, B_HOCH, B_R, B_TIEFE, B_XC, FASE, FUSS, HOCH, R_IN, STURZ, VERDECKT, Haelften,
                    bogen, flecken, keile, sauber, winkel, zufall)
from tuer_werkzeug import PX, flach

N_BOSS = 6                                                   # Bogenstuecke je Seite (bisher 8)
B_AUSSEN, B_INNEN, B_RUECK = B_R[0], B_R[3], 0.35
B_SCHEITEL = 5.075                                           # hoeher reicht der offene Fluegel unter dem vorderen Lauf nicht
TIEF, ABSATZ = 0.07, 0.10                                    # halbe Tiefe des Anschlagbogens; des Absatzes neben ihm


def innenbogen():
    return bogen(B_INNEN, N_BOSS, B_XC, B_ANSATZ)[:-1] + [(0.0, B_SCHEITEL)]


def einzelrahmen(netz, vorn, P, pfosten, nische):
    """vorn: Folge (x, y) der Vorderoeffnung vom Boden zur Mitte x = 0; der Punkt (FUSS, 2) gehoert dazu."""
    h, S = Haelften(netz), TIEF
    innen = bogen(R_IN)
    s = 0.0
    for a, b in zip(innen, innen[1:]):
        l = math.dist(a, b)
        h.fl([(*a, 0), (*b, 0), (*b, S), (*a, S)], "anschlag", "anschlag", [(s, 0), (s + l, 0), (s + l, S), (s, S)])
        s += l
    h.fl([(pfosten, 0, 0), (pfosten, 0, S), (pfosten, 2, S), (pfosten, 2, 0)], "pfosten", "pfosten",
         [(0, 0), (S, 0), (S, 2), (0, 2)])
    h.fl([(pfosten, 2, 0), (FUSS, 2, 0), (FUSS, 2, S), (pfosten, 2, S)], "anschlag", VERDECKT, [(0, 0)] * 4)
    stirn = sauber([(nische, 2.0), (FUSS, 2.0)] + innen[1:] + [(0, STURZ), (nische, STURZ)])
    h.fl([(x, y, S) for x, y in stirn], "stirn", "stirn", stirn)
    if nische - pfosten > 1e-6:
        q = [(pfosten, 0), (nische, 0), (nische, 2), (pfosten, 2)]
        h.fl([(x, y, S) for x, y in q], "stirn", flach("Stein", 7), [(0, 0)] * 4)
    h.fl([(nische, 0, S), (nische, 0, P), (nische, STURZ, P), (nische, STURZ, S)], "nische", "nische",
         [(S, 0), (P, 0), (P, STURZ), (S, STURZ)])
    h.fl([(0, STURZ, S), (nische, STURZ, S), (nische, STURZ, P), (0, STURZ, P)], "nischendecke", "nischendecke",
         [(0, S), (nische, S), (nische, P), (0, P)])
    rueck = sauber([(nische, 0)] + vorn + [(0, STURZ), (nische, STURZ)])
    h.fl([(x, y, P) for x, y in rueck], "stirn", "rueck", rueck)
    s = 0.0
    for a, b in zip(vorn, vorn[1:]):
        l = math.dist(a, b)
        h.fl([(*a, P), (*b, P), (*b, 1.0), (*a, 1.0)], "leibung", "leibung", [(s, P), (s + l, P), (s + l, 1.0), (s, 1.0)])
        s += l
    teil = next(i for i, c in enumerate(vorn) if abs(c[1] - 2.0) < 1e-6)
    unten, oben = [(1, 0)] + vorn[:teil + 1] + [(1, 2.0)], vorn[teil:] + [(0, HOCH), (1, HOCH), (1, 2.0)]
    h.fl([(x, y, 1.0) for x, y in unten], "gewaende", "gewaende", unten)
    h.fl([(x, y, 1.0) for x, y in oben], "front", "front", oben, je_seite=True)
    kappe = sauber([(pfosten, 0), (1, 0), (1, HOCH), (0, HOCH)] + innen[::-1] + [(pfosten, 2.0)])
    h.fl([(x, y, 0.0) for x, y in kappe], "kappe", VERDECKT, [(0, 0)] * len(kappe))
    h.fl([(1, 0, 0), (1, 0, 1), (1, HOCH, 1), (1, HOCH, 0)], "kappe", VERDECKT, [(0, 0)] * 4)
    h.fl([(0, HOCH, 0), (1, HOCH, 0), (1, HOCH, 1), (0, HOCH, 1)], "kappe", VERDECKT, [(0, 0)] * 4)
    grund = sauber([(pfosten, 0), (1, 0), (1, 1), (FUSS, 1), (FUSS, P), (nische, P), (nische, S), (pfosten, S)])
    h.fl([(x, 0, z) for x, z in grund], "kappe", VERDECKT, [(0, 0)] * len(grund))
    h.bauen()


def spitz_vorn():
    return [(FUSS, 0)] + bogen(R_IN)


def schulter_vorn():
    return [(FUSS, 0), (FUSS, 2.0), (FUSS, 2.5625), (0.855, 2.655), (0.81, 2.735), (0.75, 2.78), (0.75, 3.3125), (0.0, 3.3125)]


def maler_einzel(kachel, art):
    m = RA.maler_einzel(kachel, art)
    alt_front, alt_leibung, alt_gew = m["front"], m["leibung"], m["gewaende"]
    vorn = np.array(spitz_vorn() if art == "spitz" else schulter_vorn(), float)

    def abstand(t):
        """Abstand zur Kante der Vorderoeffnung."""
        p, d = np.stack([np.abs(t.x), t.y], 1), np.full(t.n, 9.0)
        for a, b in zip(vorn, vorn[1:]):
            f = np.clip(((p - a) @ (b - a)) / ((b - a) @ (b - a)), 0, 1)
            d = np.minimum(d, np.linalg.norm(p - a - f[:, None] * (b - a), axis=1))
        return d

    def fase(t, d):
        """Gemalte Fase: heller Streifen, dahinter eine dunkle Linie; unten laeuft sie aus wie vorher."""
        an = t.y > 0.25
        if art == "spitz":
            an &= (t.y < 1.8125) | (t.y > 2.0)
        t.stufe[an & (d < FASE)] += 1.6
        t.stufe[an & (d >= FASE) & (d < FASE + PX)] -= 1.4

    def front(t):
        alt_front(t)
        fase(t, abstand(t))

    def gewaende(t):
        alt_gew(t)
        fase(t, abstand(t))

    def leibung(t):
        alt_leibung(t)
        fase(t, 1.0 - np.abs(t.z))

    m.update(front=front, leibung=leibung, gewaende=gewaende)
    return m


# ================================================================================================= Bossportal
def bossportal(netz):
    h = Haelften(netz)
    hw = [r + B_XC for r in B_R]
    A, I = bogen(B_AUSSEN, N_BOSS, B_XC, B_ANSATZ), innenbogen()
    unten = [(hw[0], 0), (B_HALB, 0), (B_HALB, B_ANSATZ), (hw[0], B_ANSATZ)]
    oben = A + [(0, B_HOCH), (B_HALB, B_HOCH), (B_HALB, B_ANSATZ)]
    h.fl([(x, y, 1.0) for x, y in unten], "kachel", "kachelu", unten)
    h.fl([(x, y, 1.0) for x, y in oben], "kachel", "kachelo", oben)
    s = 0.0
    for j in range(N_BOSS):                                   # vorderer Lauf, dann die Schraege
        l = math.dist(A[j], A[j + 1])
        for P, z0, Q, z1, tag, br in ((A, 1.0, A, B_RUECK, "bogenleibung", 1 - B_RUECK),
                                      (A, B_RUECK, I, 0.0, "schraege", math.hypot(0.6, B_RUECK))):
            h.fl([(*P[j], z0), (*P[j + 1], z0), (*Q[j + 1], z1), (*Q[j], z1)], tag, tag,
                 [(s, br), (s + l, br), (s + l, 0), (s, 0)])
        s += l
    for k in range(4):
        z0, z1 = B_TIEFE[k], B_TIEFE[k + 1]
        h.fl([(hw[k], 0, z0), (hw[k], 0, z1), (hw[k], B_ANSATZ, z1), (hw[k], B_ANSATZ, z0)], "pfostenleibung", "pl%d" % k,
             [(z0, 0), (z1, 0), (z1, B_ANSATZ), (z0, B_ANSATZ)], daten=k)
        if k < 3:
            h.fl([(hw[k + 1], 0, z1), (hw[k], 0, z1), (hw[k], B_ANSATZ, z1), (hw[k + 1], B_ANSATZ, z1)], "dienst", "dienst%d" % k,
                 [(0, 0), (0.2, 0), (0.2, B_ANSATZ), (0, B_ANSATZ)], daten=k)
    q = [(hw[0], .85), (hw[1], .85), (hw[1], .6), (hw[2], .6), (hw[2], .35), (hw[3], .35), (hw[3], 0), (hw[0], B_RUECK)]
    h.fl([(x, B_ANSATZ, z) for x, z in q], "absatz", flach("Portal", 12), [(0, 0)] * len(q))
    # verdeckte Flaechen: Tuerebene und Zellgrenze zusammengezogen, Decke, Boden
    V = VERDECKT
    kappe = [(hw[3], B_ANSATZ), (B_HALB, B_HOCH), (0, B_HOCH)] + I[::-1][:-1]
    h.fl([(x, y, 0.0) for x, y in kappe], "kappe", V, [(0, 0)] * len(kappe))
    a, a2, b, c, d, e = ((B_HALB, 0, 1), (B_HALB, B_ANSATZ, 1), (B_HALB, B_HOCH, 1), (B_HALB, B_HOCH, 0), (hw[3], B_ANSATZ, 0),
                         (hw[3], 0, 0))
    for tri in ((a, a2, c), (a2, b, c), (a, c, d), (a, d, e)):      # keine Kante a2-d: sie staende vor der Schraege
        h.fl(list(tri), "kappe", V, [(0, 0)] * 3)
    h.fl([(0, B_HOCH, 0), (B_HALB, B_HOCH, 0), (B_HALB, B_HOCH, 1), (0, B_HOCH, 1)], "kappe", V, [(0, 0)] * 4)
    grund = [(B_HALB, 1.0)]
    for k in range(4):
        grund += [(hw[k], B_TIEFE[k]), (hw[k], B_TIEFE[k + 1])]
    h.fl([(x, 0, z) for x, z in grund], "kappe", V, [(0, 0)] * len(grund))
    h.bauen()
    for dreh, name in ((-1, "portal_back"), (1, "portal_front")):
        netz.gruppe(name)
        for sx in (-1, 1):
            pfeiler(netz, dreh, sx)


def pfeiler(netz, dreh, sx, x0=1.72, x1=2.0, y1=5.45, y2=5.95, z0=1.0, z1=1.24):
    """Strebepfeiler mit aufgesetzter Spitze, ein Koerper; die Deckplatte ist gemalt."""
    k = netz.neu()
    f = lambda x, y, z: (dreh * sx * x, y, dreh * z)          # noqa: E731
    F = netz.flaeche
    F(k, [f(x0, 0, z1), f(x1, 0, z1), f(x1, y1, z1), f(x0, y1, z1)], "pfeiler", "pfeilerv", [(x0, 0), (x1, 0), (x1, y1), (x0, y1)])
    for x in (x0, x1):
        F(k, [f(x, 0, z0), f(x, 0, z1), f(x, y1, z1), f(x, y1, z0)], "pfeiler", "pfeileri", [(z0, 0), (z1, 0), (z1, y1), (z0, y1)])
    F(k, [f(x0, 0, z0), f(x1, 0, z0), f(x1, y1, z0), f(x0, y1, z0)], "pfeiler", VERDECKT, None)
    F(k, [f(x0, 0, z0), f(x1, 0, z0), f(x1, 0, z1), f(x0, 0, z1)], "pfeiler", VERDECKT, None)
    E = [(x0, z1), (x1, z1), (x1, z0), (x0, z0)]
    for i in range(4):
        (a, b), (c, d) = E[i], E[(i + 1) % 4]
        F(k, [f(a, y1, b), f(c, y1, d), f((x0 + x1) / 2, y2, (z0 + z1) / 2)], "fiale", "fiale", [(0, 0), (0.26, 0), (0.13, y2 - y1)])


def maler_boss(kachel):
    m = RA.maler_boss(kachel)
    ende = lambda r: math.atan2(math.sqrt(r * r - B_XC ** 2), -B_XC)      # noqa: E731
    alt_pfeiler, alt_leibung = m["pfeiler"], m["bogenleibung"]

    def lauf(t, aussen, innen, n, saat):
        """Bogensteine eines Laufs zwischen zwei Halbmessern: Rundstab an der Innenkante, Kehle, Fugen."""
        w, r = winkel(t, B_XC, B_ANSATZ)
        s = flecken(t, 11.0)
        i, d = keile(w, ende(aussen), n)
        s += (zufall(i * 5 + saat) - 0.5) * 1.4
        q = r - innen
        s[q < 4 * PX] += 1.8
        s[q < 1.2 * PX] += 0.8
        s[(q >= 4 * PX) & (q < 6 * PX)] -= 3.0
        s[(d * r < 0.6 * PX) & (q >= 4 * PX)] -= 3.0
        s[r > aussen - PX] -= 1.6
        return s

    def schraege(t):
        """Drei Stufen auf der Schraege: vorn je ein Lauf, dahinter der Schatten des Ruecksprungs."""
        _, r = winkel(t, B_XC, B_ANSATZ)
        s = lauf(t, B_R[0], B_R[1], 9.5, 0)
        for k, n in ((1, 8.5), (2, 7.5)):
            i = r < B_R[k]
            s[i] = lauf(t, B_R[k], B_R[k + 1], n, 17 * k)[i]
            s[i & (r > B_R[k] - 0.035)] -= 3.4                 # Schlagschatten unter dem Lauf davor
        s -= 1.6 * np.clip(0.35 - np.abs(t.z), 0, 1) / 0.35
        t.setzen(None, "Portal", s)

    def bogenleibung(t):
        t.daten[:] = 0
        alt_leibung(t)

    def pfeiler_(t):
        alt_pfeiler(t)
        t.stufe[t.y > 5.30] = 13.2                              # Deckplatte
        t.stufe[t.y > 5.45 - 1.2 * PX] += 1.4
        t.stufe[(t.y > 5.30) & (t.y < 5.30 + 2 * PX)] -= 2.6
        t.stufe[(t.y <= 5.30) & (t.y > 5.30 - 3 * PX)] -= 3.0

    m.update(schraege=schraege, bogenleibung=bogenleibung, pfeiler=pfeiler_)
    m["kachel"] = lambda t: t.setzen(None, "Stein", kachel[63 - np.floor(t.v * 64 + 1e-6).astype(int) % 64,
                                                           np.floor(t.u * 64 + 1e-6).astype(int) % 64].astype(float))
    return m
