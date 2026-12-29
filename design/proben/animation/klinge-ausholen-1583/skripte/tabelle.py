"""Heutiger Stoss der Silberklinge aus BladeThrust.cs: je Fortschritt die Lage der Klinge im Kameraraum (Zeilenvektoren)."""
import os
import re

import numpy as np

WURZEL = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), *[".."] * 5))
_t = open(os.path.join(WURZEL, "src/SilverAndAsh.Core/Presentation/BladeThrust.cs"), encoding="utf8").read()
T = np.array([float(x) for x in re.findall(r"(-?\d+\.\d+)f", _t[_t.index("float[] Table"):])]).reshape(-1, 17)
TICKS = 0.364 * 60
TREFFER = 0.42 * TICKS
SCHULTER, HAND0 = np.array([-0.40, -0.65, -0.20]), np.array([-0.18699, -0.14752, 0.13271])
# blade_whole.glb -> blade_fist.glb (starr, aus gleichen Texturpunkten der Klinge bestimmt, Restfehler 0,008 mm)
KL_R = np.array([[0.923943, 0.065605, 0.376862], [0.013093, 0.979235, -0.202567], [-0.382326, 0.192095, 0.903835]])
KL_T = np.array([-0.0234, 0.0127, 0.0558])


def ver(v):
    m = np.eye(4); m[3, :3] = v
    return m


def _yaw(g):
    a = np.radians(g); m = np.eye(4)
    m[0, 0] = m[2, 2] = np.cos(a); m[0, 2] = np.sin(a); m[2, 0] = -np.sin(a)
    return m


def griff(p):
    """Griff (Datei der Faust -> Kamera), ohne die Verkleinerung."""
    x = np.clip(p, 0, 1) * (len(T) - 1); i = min(int(x), len(T) - 2); r = T[i] + (T[i + 1] - T[i]) * (x - i)
    w = 1 - r[16]
    b = ver(-SCHULTER) @ _yaw(6 * w) @ ver(SCHULTER)
    d = HAND0 - SCHULTER; d /= np.linalg.norm(d)
    b = b @ ver(d * 0.10 * w + np.array([0, -0.03 * w, 0]))
    h = np.append(HAND0, 1) @ b
    return r[:16].reshape(4, 4) @ b @ ver(-h[:3]) @ _yaw(25 * w) @ ver(h[:3] + np.array([0.06 * w, 0, 0]))


def klinge(p):
    """blade_whole.glb (Klinge +z, Parierstange bei 0) -> Kamera."""
    m = np.eye(4); m[:3, :3] = KL_R; m[3, :3] = KL_T
    return m @ griff(p)


def px(p):
    p = np.asarray(p, float)
    return np.stack([427 + 342.75 * p[..., 0] / p[..., 2], 240 - 342.75 * p[..., 1] / p[..., 2]], -1)


if __name__ == "__main__":
    for tick in [0, 1, 2, 3, 4, 5, 5.46, 6, 7, 8, 9, 9.17, 10, 11, 12, 14, 16, 18, 20, TICKS]:
        M = klinge(tick / TICKS)
        q = np.array([[0, 0, 0, 1], [0, 0, 0.3042, 1]]) @ M
        print("%5.2f parier %s px %s spitze %s px %s achse %s breite %s reich %.3f" % (tick, q[0, :3].round(3), px(q[0, :3]).round(), q[1, :3].round(3),
              px(q[1, :3]).round(), M[2, :3].round(2), M[0, :3].round(2), np.linalg.norm(q[1, :3]) * 0.77 * 0.5))
    print("Aermelachse in Ruhe", (np.array([0.095, -0.05, -0.1746]) - [0.0314, -0.0162, -0.032]) @ griff(0)[:3, :3])
