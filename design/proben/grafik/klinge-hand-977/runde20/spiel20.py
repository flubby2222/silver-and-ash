# Spiel-Pose der Ruhe (BladeThrust.Pose(0) mit Stufe E1), nachgerechnet wie BladeThrust.cs; Kamera 70 Grad hoch wie das Spiel
import re as _re
_src = (BASE.parents[3] / 'src/SilverAndAsh.Core/Presentation/BladeThrust.cs').read_text(encoding='utf-8')
_tab = _re.search(r'Table =\s*\[\s*(.*?)\];', _src, _re.S).group(1)
_row = [float(x.rstrip('f')) for x in _re.findall(r'-?\d+\.\d+f?', _tab)[:17]]
_sl = np.array(_row[:16]).reshape(4, 4)
def stage_matrix(w, st=(6.0, 0.0, 0.0, 0.10, -0.03, 1.0, 25.0, 0.06)):
    rad = math.pi / 180
    Sh = np.array([-0.40, -0.65, -0.20]); H0 = np.array([-0.18699, -0.14752, 0.13271])
    piv = H0 + st[5] * (Sh - H0)
    sy, cy = math.sin(st[0] * w * rad), math.cos(st[0] * w * rad)
    yaw = np.array([[cy, 0, sy, 0], [0, 1, 0, 0], [-sy, 0, cy, 0], [0, 0, 0, 1]])
    rot = T4(np.eye(3), -piv) @ yaw @ T4(np.eye(3), piv)
    d = nrm(H0 - Sh)
    b = rot @ T4(np.eye(3), d * st[3] * w + np.array([0, st[4] * w, 0]))
    hB = (np.append(H0, 1) @ b)[:3]
    se, ce = math.sin(st[6] * w * rad), math.cos(st[6] * w * rad)
    ex = np.array([[ce, 0, se, 0], [0, 1, 0, 0], [-se, 0, ce, 0], [0, 0, 0, 1]])
    return b @ T4(np.eye(3), -hB) @ ex @ T4(np.eye(3), hB + np.array([st[7] * w, 0, 0]))
G_GAME = _sl @ stage_matrix(1.0)
print('MESS G_GAME', np.round(G_GAME, 4).tolist())
print('MESS G_GAME - G_SPIEL (max)', float(np.abs(G_GAME - Sl[0]).max()))
