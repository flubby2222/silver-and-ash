"""Misst Durchstiche der Wurfhand (Issue #1452): Dreieckspaare, die sich schneiden, je Fassung und Haltung (auch zwischen den Haltungen).
  Dazu je Zeile der Tabellen Abstand zum Fadenkreuz (854 x 480, 70 Grad) und Reichweite vor dem Auge.
  Messer gegen Hand, Finger gegen Finger, Messer gegen Messer; dazu die Hand gegen die Manschette in den Stellungen des Wurfs.
--gegenprobe schiebt das Messer 3 mm in den Zeigefinger: Dann muss die Messung Schnitte melden.
Aufruf: blender --background --python messen.py -- [--gegenprobe]"""
import math, os, re, sys
sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import bpy, numpy as np
from mathutils.bvhtree import BVHTree
import wurfhand as WH, haltungen as HL, aermel, bauen

GEGEN = "--gegenprobe" in sys.argv
baum = lambda V, F: BVHTree.FromPolygons([tuple(p) for p in V], [tuple(f) for f in F])
bpy.ops.wm.read_factory_settings(use_empty=True)
MV, MF = bauen.messer_netz()
MIT = 0.35
FINGER = ("Zeige", "Mittel", "Ring", "Klein", "Daumen")


def teile(netz, P):
    D, von = bauen.dreiecke(netz)
    return {n: [d for d, i in zip(D, von) if netz["teil"][i] == n] for n in ("Hand",) + FINGER}


def drehung(vor, links, rollen, anteil=1 - MIT):
    """Drehung der Hand wie im Einbau: Rollen, dann nach vorn, dann nach links; Dateiachsen (x links)."""
    r = lambda a: math.radians(a)
    def X(a): c, s = math.cos(a), math.sin(a); return np.array(((1, 0, 0), (0, c, -s), (0, s, c)))
    def Y(a): c, s = math.cos(a), math.sin(a); return np.array(((c, 0, s), (0, 1, 0), (-s, 0, c)))
    def Z(a): c, s = math.cos(a), math.sin(a); return np.array(((c, -s, 0), (s, c, 0), (0, 0, 1)))
    # Der Unterarm dreht den Anteil MIT um dieselbe Achse mit; uebrig bleibt der Rest gegen die Manschette.
    # Kamera ist an x gespiegelt: Drehungen um y und z laufen in Dateiachsen andersherum
    M = Y(r(links)) @ X(r(vor)) @ Z(r(rollen))
    w = math.acos(max(-1.0, min(1.0, (np.trace(M) - 1) / 2)))
    if w < 1e-6: return M
    achse = np.array((M[2, 1] - M[1, 2], M[0, 2] - M[2, 0], M[1, 0] - M[0, 1])) / (2 * math.sin(w))
    return np.stack([WH.drehen(e, achse, math.degrees(w) * anteil) for e in np.eye(3)], 1)


summe = 0
for fassung, folge in HL.HALTUNGEN.items():
    netze = [(WH.bauen(HL.fertig(h)[0])[0], HL.fertig(h)[1]) for h in folge]
    lagen0 = netze[0][1]
    for offen in (0.0, 0.5, 1.0, 1.5, 2.0):
        i = min(int(offen), 1); u = offen - i
        P = netze[i][0]["v"] * (1 - u) + netze[i + 1][0]["v"] * u
        T = teile(netze[0][0], P)
        messer = lagen0 if offen == 0 else lagen0[1:]          # ab dem Loslassen ist das geworfene Messer weg
        bm = []
        for M, ort in messer:
            if GEGEN: ort = ort - M[:, 0] * 3 / HL.K
            bm.append(baum(bauen.in_hand(MV, (M, ort)), MF))
        if offen == 0:                                          # Auflage: naechster Abstand jeder Kuppe zur Klinge und die Seite der flachen Klinge
            M, ort = messer[0]; flach = int(np.argmin(np.ptp(MV[MV[:, 2] > 5], axis=0)[:2]))
            for n in ("Daumen", "Zeige"):
                G = [P[d[0]] * a + P[d[1]] * b + P[d[2]] * (1 - a - b) for d in T[n] for a in np.linspace(0, 1, 9) for b in np.linspace(0, 1 - a, 9)]
                weit, q = min(((bm[0].find_nearest(tuple(g))[3], tuple(g)) for g in G), key=lambda x: x[0])
                nah = [((g - ort) @ M[:, flach]) for g in G if bm[0].find_nearest(tuple(g))[3] < 1.5]
                print("AUFLAGE", fassung, n, "Abstand %.2f mm, Flaeche unter 1,5 mm: %d Punkte, Seite %+.1f..%+.1f mm" % (weit * HL.K, len(nah), min(nah, default=0), max(nah, default=0)))
        z = {}
        for n, F in T.items():
            b = baum(P, F)
            for k, m in enumerate(bm):
                c = len(b.overlap(m))
                if c: z["Messer%d-%s" % (k + 1 + (offen > 0), n)] = c
            for n2, F2 in T.items():
                if n in FINGER and n2 in FINGER and FINGER.index(n) < FINGER.index(n2):
                    # Schwimmhaut: Die Wurzeln der Finger liegen in der Hand aneinander. Gezaehlt wird erst ab etwa 16 mm hinter den Grundgelenken.
                    c = sum(1 for x, y in b.overlap(baum(P, F2)) if max(P[list(F[x])].mean(0)[1], P[list(F2[y])].mean(0)[1]) > 102
                            or P[list(F[x])].mean(0)[2] > 24)
                    if c: z["%s-%s" % (n, n2)] = c
        for a in range(len(bm)):
            for b in range(a + 1, len(bm)):
                c = len(bm[a].overlap(bm[b]))
                if c: z["Messer-Messer"] = c
        summe += sum(z.values())
        print("SCHNITT", fassung, "offen %.1f" % offen, z or "0")

# Manschette: die Hand sitzt mit der Kugel darin; gezaehlt werden Handdreiecke, die ihre Wand schneiden, je Tick des Wurfs.
text = open(os.path.join(WH.WURZEL, "src", "SilverAndAsh.Game", "Rendering", "KnifeThrowProbe.cs"), encoding="utf-8").read()
def tabelle(name):
    tab = re.search(name + r" =\s*\[(.*?)\];", text, re.S).group(1)
    return [[float(x.strip().rstrip("f")) for x in r.split(",")] for r in re.findall(r"\[([^\]]+)\]", tab)]


reihen = tabelle("Throw")
A = [t for t in aermel.teile(HL.GELENK, HL.ARM)]
ab = baum(np.vstack([np.asarray(t[1]) for t in A]), [tuple(np.add(f, sum(len(q[1]) for q in A[:i]))) for i, t in enumerate(A) for f in t[2] if len(f) == 4])
netz = WH.bauen(HL.fertig(HL.HALTUNGEN["a"][0])[0])[0]
R = HL.rahmen()
D, _ = bauen.dreiecke(netz)
for r in reihen:
    P = (netz["v"] @ R.T * HL.K * .001) @ drehung(r[4], r[5], r[6]).T + HL.GELENK
    print("MANSCHETTE Tick %2d Drehung %3d/%3d/%3d Schnitte mit der Wand %d" % (r[0], r[4], r[5], r[6], len(baum(P, D).overlap(ab))))
BREIT, HOCH = 854, 480
for fassung, folge in HL.HALTUNGEN.items():
    netze = [(WH.bauen(HL.fertig(h)[0])[0], HL.fertig(h)[1]) for h in folge]
    for name in ("Throw", "Load"):
        for r in tabelle(name):
            i = min(int(r[7]), 1); u = r[7] - i
            P = netze[i][0]["v"] * (1 - u) + netze[i + 1][0]["v"] * u
            haelt = r[0] >= 25 if name == "Throw" else r[0] >= 22
            haelt = haelt or r[0] == 0 and name == "Throw"
            lagen = netze[0][1] if haelt else netze[0][1][1:] if name == "Throw" else []
            T = [P] + [bauen.in_hand(MV, l) for l in lagen]
            Q = [(t @ R.T * HL.K * .001) @ drehung(r[4], r[5], r[6], 1.0).T + HL.GELENK + np.array((-r[1], r[2], r[3])) for t in T]
            f = HOCH / 2 / math.tan(math.radians(35))
            px = [np.stack([-q[:, 0] / q[:, 2] * f, -q[:, 1] / q[:, 2] * f], 1) for q in Q]
            fl = [bauen.dreiecke(netze[0][0])[0]] + [MF] * len(lagen)
            # Abstand der Flaechen, nicht nur der Ecken: Kanten in 12 Stufen abgetastet
            d = min(np.linalg.norm(np.array([q[a] * (1 - t) + q[b] * t for t in np.linspace(0, 1, 12)]), axis=1).min()
                    for q, F in zip(px, fl) for f_ in F for a, b in zip(f_, tuple(f_[1:]) + (f_[0],)))
            alle = np.vstack(Q)
            al = np.vstack(px); drin = ((alle[:, 2] > 0.01) & (abs(al[:, 0]) < BREIT / 2) & (abs(al[:, 1]) < HOCH / 2)).mean() * 100
            print("BILD %s %-5s %3d Fadenkreuz %5.1f px, im Bild %3.0f %%, Tiefe %.3f..%.3f m, Reichweite %.3f m" % (
                fassung, name, r[0], d, drin, alle[:, 2].min(), alle[:, 2].max(), np.linalg.norm(alle, axis=1).max()))
print("SUMME", summe)
