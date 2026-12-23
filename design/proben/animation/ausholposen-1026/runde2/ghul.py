"""Ghul, Erholung nach dem Hieb (#1026 Runde 2): Haltung je Tick auf den ueberholten Modellen.

Werte je Tick kommen aus dem echten Ablauf (lauf.json, geschrieben von ablauf/Program.cs aus Core). "heute" ist
GhoulPose + Sway + der Ruck nach vorn (0,25 m * Lunge) aus GhoulViews.

Neu:
  Ausholen 0..25/30  volle Ausholpose schon bei 25/30 (Core-Winkel mit windUp*30/25)
  Ausholen 26..29    Schlag nach unten, beschleunigt; Aufschlag genau im Schadenstick (r = 0)
  Erholung r 0..35   Aufschlag, Nachfedern, offen liegen und keuchen, ueber die Beine zurueckdruecken,
                     Haende einzeln zuruecksetzen; r = 36 ist die Ruhehaltung (Anschluss an Kriechen und Ausholen)
Haende und Zehen stehen, solange sie tragen, fest in der Welt (2- bzw. 3-Gelenk-Rechnung je Tick).

Drehung je Teil wie GhoulPose.Turns: Heben (um -x), Gieren (um y), Rollen (um z); bei den Oberarmen ist das
Rollen die Spreizung (nach aussen positiv) - die hat GhoulPose heute nicht.
"""
import json
import math
import os

import numpy as np

import rig

TEILE = [n for n, _ in rig.GHUL_TEILE]
JAW_REST = -12.0
ERHOLUNG = 36
AUSHOLEN = 30
VOLL_BEI = 25          # Ausholtick, an dem die volle Pose erreicht ist
ZIEHT = 26             # ab diesem Ausholtick geht der Schlag nach unten
KOPFMITTE = np.array([0.0, 0.81, 0.34])


def modell(pfad):
    m = rig.Modell(pfad, rig.GHUL_TEILE)
    m.hand, m.zeh = {}, {}
    for s in ("nx", "px"):
        v = m.ecken["forearm_" + s]
        y = v[:, 1] + m.piv["forearm_" + s][1]
        m.hand[s] = v[y < y.min() + 0.02].mean(0)        # Finger und Ballen in Ruhe
        v = m.ecken["shin_" + s]
        m.zeh[s] = v[v[:, 1] < v[:, 1].min() + 0.02].mean(0)           # Auflage der Zehen
    return m


# ---------------------------------------------------------------------------------------------- Pose -> Rahmen
def ruhe():
    p = {n: [0.0, 0.0, 0.0] for n in TEILE}
    p["jaw"][0] = JAW_REST
    return p


def drehung(name, w):
    heben, gier, roll = w
    if name.startswith("upper_arm"):
        roll = roll if name.endswith("px") else -roll        # Spreizung: nach aussen
    return rig.lift(heben) @ rig.Ry(gier) @ rig.Rz(roll)


def rahmen(m, pose, figur=np.eye(4)):
    return m.rahmen(figur, {n: drehung(n, pose[n]) for n in TEILE})


def figurmatrix(lift=0.0, vor=0.0, gier=0.0):
    return rig.T([0.0, lift, vor]) @ rig.Ry(gier)


# ---------------------------------------------------------------------------------------------- heute
def aus_core(degrees, sway, lunge):
    """Die Core-Ausgabe eines Ticks als Pose + Figur (GhoulViews)."""
    p = {n: [float(d), 0.0, 0.0] for n, d in zip(TEILE, degrees)}
    lift, root_yaw, t_yaw, t_roll, h_yaw, h_roll = sway
    p["torso"][1], p["torso"][2] = t_yaw, t_roll
    p["head"][1], p["head"][2] = h_yaw, h_roll
    figur = rig.T([0.0, 0.0, 0.25 * lunge]) @ rig.T([0.0, lift, 0.0]) @ rig.Ry(root_yaw)
    return p, figur


# ---------------------------------------------------------------------------------------------- Rechnung Haende/Fuesse
def _gauss_newton(f, start, grenzen=None, n=40):
    a = np.array(start, float)
    for _ in range(n):
        r = f(a)
        if np.abs(r).max() < 2e-4:
            break
        J = np.zeros((len(r), len(a)))
        for i in range(len(a)):
            b = a.copy()
            b[i] += 0.5
            J[:, i] = (f(b) - r) / 0.5
        da = np.linalg.solve(J.T @ J + 2e-6 * np.eye(len(a)), -J.T @ r)
        a = a + np.clip(da, -15, 15)
        if grenzen is not None:
            a = np.clip(a, grenzen[0], grenzen[1])
    return a


def ik_arm(m, seite, pose, figur, ziel, start):
    """(Hub Oberarm, Spreizung, Hub Unterarm), so dass die Hand bei ziel (Welt) liegt. Ellbogen bleibt hinten."""
    torso = figur @ rig.T(m.piv["torso"]) @ drehung("torso", pose["torso"])
    pa, pf, pt = m.piv["upper_arm_" + seite], m.piv["forearm_" + seite], m.piv["torso"]
    hand = np.r_[m.hand[seite], 1.0]

    def f(a):
        fa = torso @ rig.T(pa - pt) @ drehung("upper_arm_" + seite, [a[0], 0, a[1]])
        ff = fa @ rig.T(pf - pa) @ drehung("forearm_" + seite, [a[2], 0, 0])
        return (ff @ hand)[:3] - ziel

    # Unterarm: Ellbogen nur so weit strecken/beugen, wie es die Ruhebeugung erlaubt (Regel 34)
    return _gauss_newton(f, start, (np.array([-60.0, 0.0, -55.0]), np.array([140.0, 90.0, 65.0])))


def ik_bein(m, seite, figur, ziel_yz, start):
    pt, ps = m.piv["thigh_" + seite], m.piv["shin_" + seite]
    zeh = np.r_[m.zeh[seite], 1.0]

    def f(a):
        ft = figur @ rig.T(pt) @ drehung("thigh_" + seite, [a[0], 0, 0])
        fs = ft @ rig.T(ps - pt) @ drehung("shin_" + seite, [a[1], 0, 0])
        p = (fs @ zeh)[:3]
        return np.array([p[1] - ziel_yz[0], p[2] - ziel_yz[1]])

    return _gauss_newton(f, start, (np.array([-60.0, -60.0]), np.array([60.0, 60.0])))


def ruhe_punkte(m):
    """Hand- und Zehenlage in Ruhe (Welt, Figur im Ursprung)."""
    r = rahmen(m, ruhe())
    hand = {s: (r["forearm_" + s] @ np.r_[m.hand[s], 1])[:3] for s in ("nx", "px")}
    zeh = {s: (r["shin_" + s] @ np.r_[m.zeh[s], 1])[:3] for s in ("nx", "px")}
    return hand, zeh


def tiefster(m, r, name):
    return float(m.welt(r, name)[:, 1].min())


# ---------------------------------------------------------------------------------------------- Entwurf
def _lerp_tab(t, punkte):
    return rig.spur(t, punkte)


S, A, E = rig.smooth, rig.aus, rig.ein


def lin(x):
    return min(max(x, 0.0), 1.0)


# Rumpf und Figur je r: torso, head(heben), head(roll), jaw, figur-lift, figur-vor, atem
SPUR = [
    #  r  torso  kopf  kopfroll  kiefer  lift    vor
    (0, (-11.0, 14.0, 0.0, -34.0, 0.010, 0.09), lin),
    (3, (-18.0, 24.0, -4.0, -18.0, 0.000, 0.09), A),      # Nachfedern: Brust schlaegt durch, Kiefer klappt
    (7, (-13.0, 27.0, -9.0, -36.0, 0.035, 0.04), S),       # Huefte hoch, Kopf haengt schief: offen
    (11, (-17.0, 22.0, -11.0, -20.0, 0.040, 0.01), S),     # ausatmen
    (15, (-11.5, 30.0, -6.0, -38.0, 0.035, 0.00), S),      # einatmen (hebt sich)
    (19, (-17.0, 21.0, 8.0, -20.0, 0.035, 0.00), S),       # ausatmen, Kopf faellt zur anderen Seite
    (23, (-13.0, 27.0, 6.0, -34.0, 0.030, 0.00), S),
    (27, (-4.0, 10.0, 2.0, -22.0, -0.015, -0.03), S),      # aus den Beinen zurueckdruecken
    (31, (5.0, -5.0, 0.0, -14.0, 0.008, -0.01), S),        # kurz hoeher als Ruhe (Nachschwingen)
    (ERHOLUNG, (0.0, 0.0, 0.0, JAW_REST, 0.0, 0.0), S),
]

# Wohin die Haende schlagen (Welt): weit aussen, flach, vor dem Koerper. x je Seite, z
HAND_OFFEN = {"nx": (-0.40, 0.60), "px": (0.42, 0.62)}
# Zuruecksetzen: (hebt ab, steht wieder) in Erholungsticks
ZURUECK = {"px": (23, 30), "nx": (27, 34)}
BOGEN = 0.075


def hand_ziel(s, r, ruhe_hand):
    a = np.array([HAND_OFFEN[s][0], ruhe_hand[1], HAND_OFFEN[s][1]])
    von, bis = ZURUECK[s]
    if r <= von:
        return a
    x = S((r - von) / (bis - von))
    p = a + (ruhe_hand - a) * x
    p[1] += BOGEN * math.sin(math.pi * lin((r - von) / (bis - von)))
    return p


def erholung_roh(m, r, warm):
    """Pose, Figur fuer Erholungstick r (0..35), r >= 36 ist Ruhe. warm: Startwerte der Rechnung (wird fortgeschrieben)."""
    if r >= ERHOLUNG:
        return ruhe(), np.eye(4)
    torso, kopf, roll, kiefer, lift, vor = rig.spur(r, SPUR)
    pose = ruhe()
    pose["torso"][0] = torso
    pose["head"] = [kopf, roll * 0.6, roll]
    pose["jaw"][0] = kiefer
    figur = figurmatrix(lift, vor)
    rh, rz = ruhe_punkte(m)
    for s in ("nx", "px"):
        ziel = hand_ziel(s, r, rh[s])
        # Kontakt: der tiefste Punkt des Unterarms soll knapp ueber dem Boden liegen
        start = warm.get("arm" + s, [20.0, 30.0, 0.0])
        z = ziel.copy()
        for _ in range(6):
            a = ik_arm(m, s, pose, figur, z, start)
            pose["upper_arm_" + s] = [a[0], 0.0, a[1]]
            pose["forearm_" + s] = [a[2], 0.0, 0.0]
            start = a
            tief = tiefster(m, rahmen(m, pose, figur), "forearm_" + s)
            soll = max(0.004, ziel[1] - rh[s][1])
            z[1] += soll - tief
        warm["arm" + s] = start
        b = ik_bein(m, s, figur, (rz[s][1], rz[s][2]), warm.get("bein" + s, [0.0, 0.0]))
        pose["thigh_" + s] = [b[0], 0.0, 0.0]
        pose["shin_" + s] = [b[1], 0.0, 0.0]
        warm["bein" + s] = b
    return pose, figur


def erholung_tabelle(m):
    warm, tab = {}, []
    for r in range(ERHOLUNG):
        tab.append(erholung_roh(m, r, warm))
    tab.append((ruhe(), np.eye(4)))
    return tab


def mische(a, b, w):
    pa, fa = a
    pb, fb = b
    p = {n: [x + (y - x) * w for x, y in zip(pa[n], pb[n])] for n in TEILE}
    f = fa + (fb - fa) * w
    return p, f


def neu(tab, x):
    """Neue Haltung fuer einen Tick des echten Ablaufs x (aus lauf.json), mit tick-Nummern seit dem Hieb in x['r']."""
    if x["state"] == "Recovering":
        return tab[min(x["r"], ERHOLUNG)]
    pose, figur = aus_core(x["degreesNew"], x["swayNew"], 0.0)
    if x["state"] == "WindingUp":
        k = round(x["windUp"] * AUSHOLEN)
        if k >= ZIEHT:
            w = ((k - (ZIEHT - 1)) / (AUSHOLEN - (ZIEHT - 1))) ** 1.5
            pose, figur = mische((pose, figur), tab[0], w)
    return pose, figur


def heute(x):
    return aus_core(x["degrees"], x["sway"], x["lunge"])


def lade_lauf(pfad):
    lauf = json.load(open(pfad, encoding="utf-8"))
    for name in ("ghul_bleibt", "ghul_weicht"):
        schlag = None
        for x in lauf[name]:
            if "GhoulStruck" in x["events"]:
                schlag = x["t"]
            x["r"] = x["t"] - schlag if schlag is not None else -1
    return lauf


def kopf(m, r):
    """Mitte des Kopfes (Welt) aus der Ruhelage der Kopfmitte."""
    lokal = KOPFMITTE - m.piv["head"]
    return (r["head"] @ np.r_[lokal, 1])[:3]


