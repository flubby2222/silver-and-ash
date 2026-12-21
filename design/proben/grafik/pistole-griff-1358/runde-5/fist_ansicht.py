"""Blendet blade_fist.glb (quelle) in vier Ansichten. Umgebung: F5_AUS."""
import os
PAR = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
exec(compile(open(os.path.join(PAR, "blatt2_kopf.py"), encoding="utf-8").read().replace("HERE = os.path.dirname(os.path.abspath(__file__))", "HERE = PAR"), "kopf", "exec"))
Q = os.path.join(os.path.dirname(os.path.abspath(__file__)), "quelle")
AUS = os.environ.get("F5_AUS", os.path.join(os.path.dirname(os.path.abspath(__file__)), "fist_ansicht.png"))
C = V(-0.03, -0.06, 0.02)
clear(); cam = camera()
a = load(Q, "blade_fist.glb", "m"); b = load(Q, "blade_fist_hand.glb", "h")
allo = a + b
for t in ("m", "h"): place([o for o in allo if o["tag"] == t], Matrix(), t)
tiles = []
for d in (V(-1, 0.1, 0), V(1, 0.1, 0), V(0, 0.2, -1), V(0, 1, 0), V(-0.6, 0.3, -0.8), V(0.6, 0.3, -0.8)):
    tiles.append(up(render(allo, cam, G(C + d.normalized() * 0.9), G(C), 22, (210, 210)), 2))
sheet = np.zeros((840, 1260, 3)) + FOG_COLOR
for k, t in enumerate(tiles): sheet[(k // 3) * 420:(k // 3) * 420 + 420, (k % 3) * 420:(k % 3) * 420 + 420] = t[:420, :420]
save_png(sheet[::-1], AUS)
