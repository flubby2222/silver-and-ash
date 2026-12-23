"""Teile drehen wie das Spiel (Core/Presentation/Rig.cs) und wie im Spiel zeichnen (bild.py).

Koordinaten wie glTF: x seitlich, y oben, z vorn. Matrizen 4x4 fuer Spaltenvektoren: Welt = M @ lokale Ecke
(das Spiel rechnet mit Zeilenvektoren, die Reihenfolge ist hier darum gespiegelt). Drehpunkte aus der .glb-Datei.
"""
import os

import numpy as np

import bild

ROOT = bild.ROOT

GHUL_TEILE = [
    ("torso", None), ("head", "torso"), ("jaw", "head"),
    ("upper_arm_nx", "torso"), ("forearm_nx", "upper_arm_nx"),
    ("upper_arm_px", "torso"), ("forearm_px", "upper_arm_px"),
    ("thigh_nx", None), ("shin_nx", "thigh_nx"), ("thigh_px", None), ("shin_px", "thigh_px")]

BAT_TEILE = [
    ("body", None), ("head", "body"), ("jaw", "head"),
    ("wing_in_nx", "body"), ("wing_in_px", "body"),
    ("wing_out_nx", "wing_in_nx"), ("wing_out_px", "wing_in_px")]


def T(v):
    m = np.eye(4)
    m[:3, 3] = v
    return m


def _r(i, j, grad):
    a = np.radians(grad)
    m = np.eye(4)
    m[i, i] = m[j, j] = np.cos(a)
    m[i, j] = -np.sin(a)
    m[j, i] = np.sin(a)
    return m


def Rx(grad):
    return _r(1, 2, grad)


def Ry(grad):
    return _r(2, 0, grad)


def Rz(grad):
    return _r(0, 1, grad)


def lift(grad):
    """Rig.Lift: das vordere Ende geht nach oben (Drehung um -x)."""
    return Rx(-grad)


def S(f):
    return np.diag([f, f, f, 1.0])


class Modell:
    def __init__(self, pfad, teile):
        roh, self.tex = bild.glb_lesen(pfad)
        self.namen = [n for n, _ in teile]
        self.eltern = dict(teile)
        fehlt = [n for n in self.namen if n not in roh]
        assert not fehlt, fehlt
        self.piv = {n: roh[n][0] for n in self.namen}
        self.ecken = {n: roh[n][1] for n in self.namen}
        self.normalen = {n: roh[n][2] for n in self.namen}
        self.uv = {n: roh[n][3] for n in self.namen}
        self.tri = {n: roh[n][4] for n in self.namen}

    def rahmen(self, figur, drehung):
        """figur: Lage der ganzen Figur; drehung: Name -> 4x4 (fehlt ein Name: keine Drehung)."""
        m = {}
        for n in self.namen:
            e = self.eltern[n]
            basis = figur if e is None else m[e]
            versatz = self.piv[n] - (0 if e is None else self.piv[e])
            m[n] = basis @ T(versatz) @ drehung.get(n, np.eye(4))
        return m

    def welt(self, rahmen, name):
        m = rahmen[name]
        return self.ecken[name] @ m[:3, :3].T + m[:3, 3]

    def zeichnen(self, puffer, kam, rahmen, blitz=None, glut=0.0):
        for n in self.namen:
            m = rahmen[n]
            nrm = self.normalen[n] @ m[:3, :3].T
            puffer.dreiecke(kam, self.welt(rahmen, n), bild.helligkeit(nrm), self.uv[n], self.tri[n], tex=self.tex,
                            blitz=blitz, glut=glut)


def smooth(x):
    x = min(max(x, 0.0), 1.0)
    return x * x * (3 - 2 * x)


def ein(x):
    x = min(max(x, 0.0), 1.0)
    return x * x * x


def aus(x):
    x = min(max(x, 0.0), 1.0)
    return 1 - (1 - x) ** 3


def spur(t, punkte):
    """Werte ueber die Zeit: punkte = [(tick, wert, verlauf)], verlauf gilt fuer den Weg DORTHIN."""
    if t <= punkte[0][0]:
        return np.array(punkte[0][1], float)
    for (t0, a, _), (t1, b, v) in zip(punkte, punkte[1:]):
        if t <= t1:
            x = v((t - t0) / (t1 - t0))
            return np.array(a, float) + (np.array(b, float) - np.array(a, float)) * x
    return np.array(punkte[-1][1], float)


def umriss(puffer_figur):
    """Breite, Hoehe (Pixel) und Flaeche der Figur auf einem leeren Puffer."""
    ys, xs = np.nonzero(puffer_figur.iz > 0)
    if len(xs) == 0:
        return 0, 0, 0, None
    return int(xs.max() - xs.min() + 1), int(ys.max() - ys.min() + 1), int(len(xs)), (xs.min(), ys.min(), xs.max(), ys.max())
