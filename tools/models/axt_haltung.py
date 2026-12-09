"""Rechnet die Haltung der Jagdaxt aus WeaponPose.cs nach (Zeilenvektoren wie System.Numerics, 4 x 4, A @ B = erst A, dann B).
Hilfsrechnung fuer Probestuecke (Issue #1064), keine Spielcode-Aenderung. Die Zahlen stehen unten und sind aus
src/SilverAndAsh.Core/Presentation/WeaponPose.cs abgeschrieben (Stand 2026-12-09); `pruefe_gegen_code()` liest sie dort
wieder aus und bricht ab, wenn sie abweichen.

    from axt_haltung import axt_nach_kamera, huelle_nach_kamera, axt_im_huellenraum
    M = axt_nach_kamera(swing=0.0, wind=0.0)     # Axt-Datei (Meter, Massstab 1,8 eingebacken) -> Kamera
    G = huelle_nach_kamera(0.0, 0.0)             # Aermel-Datei (club_hand.glb) -> Kamera
"""
import math
import os
import re

import numpy as np

K = dict(
    BladeRestRollDegrees=20.0, SwingRollDegrees=8.0, SwingYawDegrees=50.0, SwingDipDegrees=12.0,
    WindUpYawDegrees=35.0, WindUpLiftDegrees=40.0,
    ClubBendRestDegrees=35.0, ClubBendRestOutwardDegrees=10.0, ClubBendWindUpDegrees=20.0, ClubBendWindUpOutwardDegrees=-10.0,
    AxeRestTurnDegrees=55.0, AxeRestLowerDegrees=25.0, AxeRestOutwardDegrees=10.0, AxeRestRaiseDegrees=90.0,
    AxeRestForwardMetres=0.20, AxeRestSideMetres=0.05, AxeRestGripRollDegrees=-12.0, AxeRestGripPitchDegrees=0.0,
)
SCALE_AXT = 0.835
BLADE_GRIP = (-0.11, -0.095, 0.19)
WINDUP_SHIFT = (-0.03, -0.01, -0.03)
SWING_SHIFT = (0.09, 0.0, 0.03)
BEND_PIVOT = (0.0, 0.0, -0.06)
SHOULDER = (-0.40, -0.65, -0.20)
S = 1.8            # Massstab, in den Aermel- und Axtdatei schon eingebacken
TV = math.tan(math.radians(35.0))   # Bildhoehe 70 Grad senkrecht
TH = TV * 854 / 480


def pruefe_gegen_code(wurzel):
    text = open(os.path.join(wurzel, "src", "SilverAndAsh.Core", "Presentation", "WeaponPose.cs"), encoding="utf-8").read()
    for name, wert in K.items():
        m = re.search(r"const float %s = (-?[0-9.]+)f;" % name, text)
        assert m and abs(float(m.group(1)) - wert) < 1e-6, (name, m and m.group(1), wert)
    return True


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


def griff(swing, wind, tremble=0.0):
    """Blade(...) fuer die Axt (kein Anheben, kein Gieren)."""
    k = K
    return (_sc(-1, 1, 1) @ _rz(-(k["BladeRestRollDegrees"] + k["SwingRollDegrees"] * swing))
            @ _rx(-k["WindUpLiftDegrees"] * wind + k["SwingDipDegrees"] * swing)
            @ _ry(k["SwingYawDegrees"] * swing - k["WindUpYawDegrees"] * wind)
            @ _t(np.array(BLADE_GRIP) + np.array(WINDUP_SHIFT) * wind + np.array((tremble, 0, 0)) + np.array(SWING_SHIFT) * swing))


def biegung(swing, wind):
    k = K
    left = 1 - min(swing, 1.0)
    pitch = left * (k["ClubBendRestDegrees"] + (k["ClubBendWindUpDegrees"] - k["ClubBendRestDegrees"]) * wind)
    out = left * (k["ClubBendRestOutwardDegrees"] + (k["ClubBendWindUpOutwardDegrees"] - k["ClubBendRestOutwardDegrees"]) * wind)
    p = np.array(BEND_PIVOT)
    return _t(-p) @ _rx(-pitch) @ _ry(out) @ _t(p)


def ruhedrehung(swing):
    k = K
    left = 1 - min(swing, 1.0)
    p = np.array(BEND_PIVOT)
    return (_t(-p) @ _rx(k["AxeRestLowerDegrees"] * left) @ _ry(k["AxeRestOutwardDegrees"] * left) @ _rz(k["AxeRestTurnDegrees"] * left) @ _t(p)
            @ _rx(-k["AxeRestRaiseDegrees"] * left)
            @ _rz(k["AxeRestGripRollDegrees"] * left) @ _rx(k["AxeRestGripPitchDegrees"] * left)
            @ _t((k["AxeRestSideMetres"] * left,
                  -k["AxeRestSideMetres"] * left * math.tan(math.radians(k["BladeRestRollDegrees"])),
                  k["AxeRestForwardMetres"] * left)))


def axt_nach_kamera(swing, wind=0.0):
    """Axt-Datei -> Kamera: Massstab, Biegung am Griff, Ruhedrehung, Griffhaltung."""
    return _sc(SCALE_AXT) @ biegung(swing, wind) @ ruhedrehung(swing) @ griff(swing, wind)


def huelle_nach_kamera(swing, wind=0.0):
    """Aermel-Datei -> Kamera: seit #1097 folgt die Manschette Biegung und Ruhedrehung der Axt (WeaponPose.MeleeSleeve)."""
    return biegung(swing, wind) @ ruhedrehung(swing) @ griff(swing, wind)


def axt_im_huellenraum(swing, wind=0.0):
    """Axt-Datei -> Aermel-Datei (beides Dateiachsen): wo die Axt relativ zur Manschette steht."""
    return axt_nach_kamera(swing, wind) @ np.linalg.inv(huelle_nach_kamera(swing, wind))


if __name__ == "__main__":
    wurzel = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
    pruefe_gegen_code(wurzel)
    for sw in (0.0, 0.5, 1.0):
        M = axt_im_huellenraum(sw)
        print("swing", sw, "Axtursprung im Huellenraum", np.round(punkt(M, (0, 0, 0)), 3),
              "Stiel +z ->", np.round(richtung(M, (0, 0, 1)), 3), "Schneide -x ->", np.round(richtung(M, (-1, 0, 0)), 3))
        C = axt_nach_kamera(sw)
        print("   Kamera: Griff", np.round(punkt(C, (0, 0, 0)), 3), "Stiel", np.round(richtung(C, (0, 0, 1)), 3),
              "Manschettenmund", np.round(punkt(huelle_nach_kamera(sw), (0, 0, -0.005)), 3))
