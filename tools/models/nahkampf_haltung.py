"""Haltung der Nahkampfwaffen mit Aermel (Keule, Peitsche) in der Ich-Sicht, aus dem Spielcode nachgerechnet.

Zeilenvektoren wie System.Numerics (4 x 4, A @ B = erst A, dann B), Datei-Achsen = Spiel-Achsen, Kamera: x rechts, y oben,
z vorn (das Bild wird wie im Spiel waagerecht gespiegelt). Alle Zahlen werden beim Laden aus
src/SilverAndAsh.Core/Presentation/WeaponPose.cs und WhipPose.cs gelesen, nicht abgeschrieben. Fuer Probestuecke
ausserhalb des Spiels (Issue #1379); der Spielcode bleibt unberuehrt.

    import nahkampf_haltung as NH
    W = NH.waffe("club", progress=1.0, wind=0.0)      # Waffen-Datei -> Kamera (wie MeleeBend * MeleeGrip)
    G = NH.griff_heute("club", progress=1.0)          # Aermel-Datei -> Kamera (wie MeleeSleeve)
    T = NH.unterarm(G_aktuell, G_ruhe, pivot)         # Unterarm-Drehung zur Schulter (wie ForearmTurn)
"""
import math
import os
import re

import numpy as np

WURZEL = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))


def _lies(name):
    return open(os.path.join(WURZEL, "src", "SilverAndAsh.Core", "Presentation", name), encoding="utf-8").read()


_POSE = _lies("WeaponPose.cs")
_PEITSCHE = _lies("WhipPose.cs")


def zahl(name, text=None):
    text = _POSE if text is None else text
    m = re.search(r"const float %s = (-?[0-9.]+)f" % name, text)
    assert m, name
    return float(m.group(1))


def vektor(name):
    m = re.search(r"Vector3 %s\b[^=]*=\s*new(?: Vector3)?\s*\((-?[0-9.]+)f,\s*(-?[0-9.]+)f,\s*(-?[0-9.]+)f\)" % name, _POSE)
    assert m, name
    return np.array([float(v) for v in m.groups()])


def datei_werte(art):
    """GripLift, GripYaw und Scale aus den WeaponFiles der Art ("club" oder "whip")."""
    name = {"club": "Club", "whip": "Whip"}[art]
    m = re.search(r"\[WeaponKind\.%s\] = new\(.*?\{(.*?)\}" % name, _POSE, re.S)
    assert m, art
    t = m.group(1)

    def wert(feld, sonst):
        g = re.search(r"%s = ([A-Za-z0-9_.]+?)f?\s*(,|$)" % feld, t.strip())
        if not g:
            return sonst
        v = g.group(1)
        if re.fullmatch(r"-?[0-9.]+", v):
            return float(v)
        return zahl(v.split(".")[-1], _PEITSCHE if v.startswith("WhipPose.") else _POSE)

    return wert("GripLiftDegrees", 0.0), wert("GripYawDegrees", 0.0), wert("Scale", 1.0)


def _rx(a):
    c, s = math.cos(math.radians(a)), math.sin(math.radians(a))
    return np.array([[1, 0, 0, 0], [0, c, s, 0], [0, -s, c, 0], [0, 0, 0, 1.0]])


def _ry(a):
    c, s = math.cos(math.radians(a)), math.sin(math.radians(a))
    return np.array([[c, 0, -s, 0], [0, 1, 0, 0], [s, 0, c, 0], [0, 0, 0, 1.0]])


def _rz(a):
    c, s = math.cos(math.radians(a)), math.sin(math.radians(a))
    return np.array([[c, s, 0, 0], [-s, c, 0, 0], [0, 0, 1, 0], [0, 0, 0, 1.0]])


def _t(v):
    m = np.eye(4)
    m[3, :3] = v
    return m


def _sc(a, b=None, c=None):
    return np.diag([a, a if b is None else b, a if c is None else c, 1.0])


def punkt(M, p):
    return (np.append(np.asarray(p, float), 1.0) @ M)[:3]


def richtung(M, d):
    return (np.append(np.asarray(d, float), 0.0) @ M)[:3]


def schlagkurve(s):
    """WeaponPose.SwingCurve (progress 1 = Ruhe)."""
    s = min(max(s, 0.0), 1.0)
    se, he, ov = zahl("StrikeEnd"), zahl("HoldEnd"), zahl("SwingOvershoot")
    if s < se:
        u = s / se
        return 1 - (1 - u) ** 3
    if s < he:
        return 1 + ov * math.sin(math.pi * (s - se) / (he - se))
    b = (s - he) / (1 - he)
    e = b * b * (3 - 2 * b)
    settle = 0.04 * math.sin(math.pi * (b - 0.55) / 0.45) if b > 0.55 else 0.0
    return 1 - e - settle


def griff_heute(art, progress=1.0, wind=0.0):
    """WeaponPose.MeleeGrip: Aermel-Datei -> Kamera, wie der Aermel heute steht."""
    swing = schlagkurve(progress)
    lift, yaw, _ = datei_werte(art)
    halten = 1 - min(max(swing, 0.0), 1.0)
    lift, yaw = lift * halten, yaw * halten
    ws, ss = vektor("WindUpShift"), vektor("SwingShift")
    return (_sc(-1, 1, 1)
            @ _rz(-(zahl("BladeRestRollDegrees") + zahl("SwingRollDegrees") * swing))
            @ _rx(-zahl("WindUpLiftDegrees") * wind + zahl("SwingDipDegrees") * swing - lift)
            @ _ry(zahl("SwingYawDegrees") * swing - zahl("WindUpYawDegrees") * wind + yaw)
            @ _t(vektor("BladeGrip") + ws * wind + ss * swing))


def biegung(progress=1.0, wind=0.0):
    """WeaponPose.ClubBend."""
    swing = schlagkurve(progress)
    links = 1 - min(swing, 1.0)
    r, w = zahl("ClubBendRestDegrees"), zahl("ClubBendWindUpDegrees")
    ro, wo = zahl("ClubBendRestOutwardDegrees"), zahl("ClubBendWindUpOutwardDegrees")
    p = vektor("ClubBendPivot")
    return _t(-p) @ _rx(-links * (r + (w - r) * wind)) @ _ry(links * (ro + (wo - ro) * wind)) @ _t(p)


def waffe(art, progress=1.0, wind=0.0):
    """Waffen-Datei -> Kamera (Massstab * ClubBend * MeleeGrip), wie heute und in der Probe unveraendert."""
    return _sc(datei_werte(art)[2]) @ biegung(progress, wind) @ griff_heute(art, progress, wind)


def _kuerzeste(von, nach):
    a = np.cross(von, nach)
    c = float(np.dot(von, nach))
    n = np.linalg.norm(a)
    if n < 1e-9:
        return np.eye(4)
    a = a / n
    x, y, z = a
    s = math.sqrt(max(0.0, 1 - c * c))
    K = np.array([[0, -z, y], [z, 0, -x], [-y, x, 0]])
    R = np.eye(3) + s * K + (1 - c) * K @ K          # Spaltenform: R @ von = nach
    M = np.eye(4)
    M[:3, :3] = R.T                                   # Zeilenform
    return M


def schulter_richtung(pose, pivot, schulter=None):
    """Richtung vom Drehpunkt (Aermel-Datei) zur Schulter (Kamera; ohne Angabe BladeShoulder) in der Haltung `pose`."""
    schulter = vektor("BladeShoulder") if schulter is None else np.asarray(schulter, float)
    return _n(punkt(np.linalg.inv(pose), schulter) - np.asarray(pivot, float))


def _n(v):
    v = np.asarray(v, float)
    return v / np.linalg.norm(v)


def unterarm(pose, ruhe, pivot, schulter=None):
    """WeaponPose.ForearmTurn als Matrix um den Drehpunkt `pivot` (Aermel-Datei)."""
    T = _kuerzeste(schulter_richtung(ruhe, pivot, schulter), schulter_richtung(pose, pivot, schulter))
    p = np.asarray(pivot, float)
    return _t(-p) @ T @ _t(p)


def peitsche_drehungen(progress):
    """WhipPose.LashTurns: Drehung je Teil (0 = Griff, 1..14 = Glieder) als 4 x 4."""
    p = min(max(progress, 0.0), 1.0)

    def glatt(u):
        u = min(max(u, 0.0), 1.0)
        return u * u * (3 - 2 * u)

    he = zahl("HoldEnd")
    n = int(re.search(r"SegmentCount = (\d+)", _PEITSCHE).group(1))
    w = lambda k: zahl(k, _PEITSCHE)
    aim = _ry(w("AimYawDegrees")) @ _rx(-w("AimLiftDegrees"))
    aus = [np.eye(4)]
    for link in range(1, n + 1):
        entlang = (link - 1) / (n - 1)
        links = 1 - glatt(p / he * (1 + w("RollLag")) - w("RollLag") * entlang)
        hang = glatt((p - he) / (1 - he)) * w("SagDegrees")
        d = _ry(w("TrailDegrees") * links) @ _rx(-(w("CurlDegrees") * links - hang))
        aus.append(_sc(w("LashScale")) @ d @ aim if link == 1 else d)
    return aus


PHASEN = (("ruhe", 1.0, 0.0), ("ausholen", 1.0, 1.0), ("hieb", 0.06, 0.0), ("treffer", 0.40, 0.0))
