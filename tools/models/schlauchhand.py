"""Schlauchhand (Issue #1411): Handschuh-Haende aus wenigen Schlaeuchen, fuer Figuren im Spielmassstab.

Jeder Finger, der Daumen, der Ballen und die Mittelhand sind je ein geschlossener Schlauch entlang einer Bahn aus Ringen. Die
Bahnen der Pistolenhand stammen aus der angenommenen Ich-Sicht-Hand zur Reiterpistole (#1358, pistole-griff-1358/astra-2), mit
weniger Ringen und Seiten; das Handgelenk ist frei, damit die Hand an jeden Unterarm passt. Die haengende Hand hat dieselben
Masse (Handbreite, Fingerdicke, Daumen), damit beide Haende einer Figur ein Paar sind.

    netz = pistolenhand(handgelenk, ellbogen)   # Meter, Achsen der pistol.glb (x, y hoch, z Lauf)
    netz = haengende_hand()                      # Meter, Handachsen: x Daumenseite, y zu den Fingern, z Handflaeche
    P = freischieben(netz, P, abstand)           # P = Ecken in der Welt, abstand = hand_bausteine.abstand_aus_objekten(...)
    P = entschneiden(netz, P, objekte)           # bis kein Dreieck mehr eines des Gegenstands schneidet (braucht Blender)

Ein Netz ist ein dict: v (Ecken), f (Vierecke, an den Enden Deckel), teil (Name je Flaeche), ring (Lage 0..1 je Flaeche),
rolle (Zusatz je Flaeche fuer die Bemalung: "", "wurzel", "knoechel", "saum"). Ausser entschneiden() reines numpy.
"""
import math

import numpy as np

E = 0.0018                                               # Entwurfsmass der Reiterpistole -> Meter


def _n(a):
    a = np.asarray(a, float)
    return a / np.linalg.norm(a)


def neu():
    return dict(v=[], f=[], teil=[], ring=[], rolle=[])


def schlauch(netz, teil, bahn, ref, seiten, rollen=None, drehung=0.0):
    """bahn: Zeilen (x, y, z, halbe Weite entlang ref[, halbe Weite quer]). rollen: {Index des Rings: Rolle der Flaechen ab dort}."""
    pts = np.array([b[:3] for b in bahn], float)
    u = np.asarray(ref, float)
    n0, rollen = len(netz["v"]), rollen or {}
    for i, b in enumerate(bahn):
        t = _n(pts[min(i + 1, len(pts) - 1)] - pts[max(0, i - 1)])
        u = _n(u - t * (u @ t))
        w = np.cross(t, u)
        for k in range(seiten):
            a = 2 * math.pi * (k + drehung) / seiten
            netz["v"].append(pts[i] + b[3] * math.cos(a) * u + b[-1] * math.sin(a) * w)
    def flaeche(ecken, lage, rolle):
        netz["f"].append(tuple(n0 + e for e in ecken))
        netz["teil"].append(teil)
        netz["ring"].append(lage)
        netz["rolle"].append(rolle)
    m = len(bahn)
    for i in range(m - 1):
        for k in range(seiten):
            j = (k + 1) % seiten
            flaeche((i * seiten + k, i * seiten + j, (i + 1) * seiten + j, (i + 1) * seiten + k), (i + 0.5) / (m - 1), rollen.get(i, ""))
    flaeche(tuple(range(seiten))[::-1], 0.0, rollen.get(0, ""))
    flaeche(tuple((m - 1) * seiten + k for k in range(seiten)), 1.0, rollen.get(m - 2, ""))


# Bahnen der Pistolenhand im Entwurfsmass (x zur Handflaechenseite des Griffs, y hoch, z Lauf)
ZEIGE = [(16, -13, -31, 5.0), (18, -10, -15, 8.2), (18, -12, -4, 6.6), (18, -14, 7, 6.2), (17, -17, 17, 6.4), (13, -19, 22, 5.8),
         (6, -20, 22, 5.2), (0, -20, 20.5, 5.0), (-4, -20, 19, 3.2)]
GRIFFFINGER = (("Mittel", -34, -10, 6.3), ("Ring", -43, -14.5, 6.1), ("Klein", -51.5, -19.5, 5.5))
DAUMEN = [(1, -12, -39, 9), (-7, -7, -32, 9), (-13, -6, -25, 8), (-17, -7.5, -16, 6.4), (-17, -12, -9, 6.8), (-15.5, -17, -4, 5.6),
          (-13, -20, -2, 3.0)]
BALLEN = [(15, -22, -50, 10, 9), (3, -16, -41, 13, 11), (-2, -11, -32, 12, 10), (-7, -7, -22, 8, 7)]


def _griffbahn(y, z, r):
    return [(16.5, y + 9, z - 24, r - 1.5), (18, y + 1, z - 10, r + 1.5), (17.4, y - 1.5, z - 1, r + 0.7), (11, y - 6, z + 6, r + 0.4),
            (3, y - 8, z + 8, r), (-6, y - 7.5, z + 6.8, r), (-12, y - 5.5, z + 2.5, r - 0.3), (-14.2, y - 3.5, z - 3.5, r * 0.62)]


def pistolenhand(handgelenk, ellbogen, seiten=6):
    """Rechte Hand um den Griff der Reiterpistole. handgelenk, ellbogen in Metern im Rahmen der Pistole; die Mittelhand laeuft
    vom Handgelenk in Verlaengerung des Unterarms in die Faust."""
    w = np.asarray(handgelenk, float) / E
    a = _n(np.asarray(ellbogen, float) / E - w)
    netz = neu()
    hand = [(*(w + 30 * a), 18, 15.5), (*(w + 24 * a), 18, 15.5), (*(w + 7 * a), 17, 13), (*(w - 5 * a), 17, 12), (17.5, -20, -39, 19.5, 11),
            (16.5, -23, -27, 23, 8.4), (17, -24, -17, 21, 7.5), (17, -21, -9, 14, 5.5)]
    schlauch(netz, "Hand", hand, (0, 1, 0), 10, {0: "saum", 5: "knoechel"})
    schlauch(netz, "Ballen", BALLEN, (0, 1, 0), 8)
    schlauch(netz, "Daumen", DAUMEN, (0, 1, 0), seiten + 1, {3: "knoechel"})
    schlauch(netz, "Zeige", ZEIGE, (0, 1, 0), seiten + 1, {1: "knoechel", 4: "knoechel"})
    for name, y, z, r in GRIFFFINGER:
        schlauch(netz, name, _griffbahn(y, z, r), (0, 1, 0.45), seiten, {1: "knoechel", 3: "knoechel"})
    netz["v"] = np.array(netz["v"]) * E
    return netz


# Haengende Hand in Millimetern (Handachsen). Finger: Lage des Knoechels, Dicke, Glieder, Spreizung, Beugung je Gelenk (Grad)
HAENGEND = (("Zeige", (27.5, 81, -1), 10.8, (42, 26, 20), 5, (16, 24, 14)), ("Mittel", (9.0, 87, -2.5), 11.0, (46, 30, 21), 1, (21, 31, 17)),
            ("Ring", (-9.5, 83, -2), 10.4, (43, 28, 20), -3, (27, 37, 20)), ("Klein", (-26.5, 74, -0.5), 9.2, (34, 21, 18), -8, (33, 42, 22)))
HAENGEND_DAUMEN = [(12, 2, 8, 13), (27, 24, 14, 15.5), (43, 47, 19, 12.6), (54, 66, 23, 11.2), (58, 79, 26, 11.6), (58, 95, 28, 9.8), (56, 107, 28, 5.0)]


def haengende_hand(seiten=6):
    """Entspannt haengende Hand: Finger leicht gekruemmt, zum kleinen Finger hin staerker, Daumen abgesetzt."""
    netz = neu()
    hand = [(0, -76, 0, 33, 28.5), (0, -66, 0, 33, 28.5), (0, -30, 0, 32, 24), (0, 8, 0, 31, 21.5), (1, 34, 2, 36.5, 20), (1, 60, 0.5, 41.5, 16.5),
            (0.5, 75, 0, 39.5, 13), (0, 85, 1, 31, 8)]
    schlauch(netz, "Hand", hand, (1, 0, 0), 10, {0: "saum", 5: "knoechel"}, drehung=0.5)
    schlauch(netz, "Daumen", HAENGEND_DAUMEN, (1, 0, 0), seiten + 1, {3: "knoechel"})
    for name, k, r, glieder, spreiz, beugen in HAENGEND:
        k, s = np.array(k, float), math.radians(spreiz)
        seite, p, w = np.array((math.sin(s), math.cos(s), 0.0)), k.copy(), 0.0
        d0 = seite * math.cos(math.radians(beugen[0] * 0.4)) + np.array((0, 0, 1)) * math.sin(math.radians(beugen[0] * 0.4))
        bahn = [(*(k - 26 * d0 - (0, 0, 0.5)), r * 0.62), (*k, r + 1.5)]      # der erste Ring steckt ganz in der Mittelhand
        for j, (g, b) in enumerate(zip(glieder, beugen)):
            w += math.radians(b)
            d = seite * math.cos(w) + np.array((0.0, 0.0, 1.0)) * math.sin(w)
            if j == 0:
                bahn.append((*(p + d * g * 0.55), r))
            p = p + d * g
            if j == 1:
                bahn.append((*(p - d * g * 0.5), r - 0.5))
            bahn.append((*(p if j < 2 else p - d * 7), r + (0.5, -0.2, -1.0)[j]))
        bahn.append((*(p + d * 1.0), r * 0.55))
        schlauch(netz, name, bahn, np.cross(seite, (0, 0, 1)), seiten, {1: "knoechel", 3: "knoechel"})
    netz["v"] = np.array(netz["v"]) * 0.001
    return netz


def _kanten(netz):
    k = set()
    for f in netz["f"]:
        if len(f) == 4:
            k.add((min(f[0], f[2]), max(f[0], f[2])))
            k.add((min(f[1], f[3]), max(f[1], f[3])))
        for a, b in zip(f, f[1:] + f[:1]):
            k.add((min(a, b), max(a, b)))
    return np.array(sorted(k))


def freischieben(netz, P, abstand, luft=0.0010, luft_kante=0.0006, runden=8):
    """Schiebt Ecken und Kantenmitten (auch der Diagonalen) aus dem Gegenstand, bis sie `luft` davor liegen."""
    P = np.array(P, float)
    K = _kanten(netz)
    h = 0.0002

    def schub(Q, gap):
        d = abstand(Q)
        S = np.zeros_like(Q)
        for i in np.nonzero(d < gap)[0]:
            g = np.array([abstand(Q[i:i + 1] + h * e)[0] - abstand(Q[i:i + 1] - h * e)[0] for e in np.eye(3)])
            if np.linalg.norm(g) > 1e-9:
                S[i] = _n(g) * (gap - d[i])
        return S
    for _ in range(runden):
        P = P + schub(P, luft)
        for t in (0.5, 0.25, 0.75):
            S = schub(P[K[:, 0]] * (1 - t) + P[K[:, 1]] * t, luft_kante)
            D, z = np.zeros_like(P), np.zeros(len(P))
            for (a, b), s in zip(K, S):
                if s.any():
                    D[a] += 0.7 * s
                    D[b] += 0.7 * s
                    z[a] += 1
                    z[b] += 1
            P = P + D / np.maximum(z, 1)[:, None]
    return P


def entschneiden(netz, P, dinge, richtung=None, schritt=0.0003, runden=120):
    """Freischieben misst nur Punkte; hier verschwinden die letzten Schnitte Dreieck gegen Dreieck. dinge: Blender-Objekte in
    Blender-Achsen, P in Spielachsen. Jede Handflaeche, die noch schneidet, weicht entlang der getroffenen Normalen aus,
    bei duennen Teilen (Abzugsbuegel) entlang richtung[Objektname]: Dort zeigen die Normalen beider Seiten gegeneinander."""
    from mathutils.bvhtree import BVHTree
    P, welt = np.array(P, float), []
    for o in dinge:
        V = np.array([o.matrix_world @ v.co for v in o.data.vertices])
        F = [tuple(p.vertices) for p in o.data.polygons]
        n = np.array([_n(np.cross(V[f[1]] - V[f[0]], V[f[2]] - V[f[0]]) + 1e-15) for f in F])
        if o.name in (richtung or {}):
            n[:] = _n(np.array(richtung[o.name])[[0, 2, 1]] * (1, -1, 1))
        welt.append((BVHTree.FromPolygons([tuple(v) for v in V], F), np.stack([n[:, 0], n[:, 2], -n[:, 1]], -1)))
    # Vierecke der Hand sind nicht eben: beide Diagonalen pruefen, der Export waehlt eine davon.
    D = [d for f in netz["f"] for d in (((f[0], f[1], f[2]), (f[0], f[2], f[3]), (f[0], f[1], f[3]), (f[1], f[2], f[3])) if len(f) == 4
                                        else [(f[0], f[k], f[k + 1]) for k in range(1, len(f) - 1)])]
    offen = 0
    for _ in range(runden):
        T = BVHTree.FromPolygons([(x, -z, y) for x, y, z in P], D)
        S = np.zeros_like(P)
        paare = [(i, N[j]) for baum, N in welt for i, j in T.overlap(baum)]
        offen = len(paare)
        if not paare:
            break
        for i, n in paare:
            S[list(D[i])] += n
        w = np.linalg.norm(S, axis=1)
        P[w > 1e-9] += schritt * S[w > 1e-9] / w[w > 1e-9][:, None]
    print("SCHLAUCHHAND Schnitte mit dem Gegenstand: %d" % offen)
    return P


def stufen(netz, P, ao, N, licht, grund=2.3, hub=1.3, tiefe=2.9):
    """Helligkeitsstufe 0..4 je Flaeche (Regel 33): Licht von oben, Verdeckung `ao` (0 frei, 1 zu) in Fugen und am Griff,
    helle Knoechel, dunkler Saum. N zeigt nach aussen."""
    rolle = np.array(netz["rolle"])
    v = grund + hub * (N @ _n(licht)) - tiefe * ao
    v = v + 0.7 * (rolle == "knoechel") * (ao < 0.30) - 1.0 * (rolle == "saum")
    return np.clip(np.round(v), 0, 4).astype(int)
