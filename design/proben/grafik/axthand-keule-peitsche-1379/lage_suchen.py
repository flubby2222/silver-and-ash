"""Sucht Ruhehaltungen fuer faust.py: neig, phi, griff und eine starre Verschiebung D (Kameraraum) von Waffe, Faust und
Aermel. Kosten: die Waffe (Griffmitte, Kopfansatz, oberes Ende) bleibt im Bild nahe am heutigen Stand, der Manschettenmund
liegt nahe (mundX, mundY) und seine Achse nahe f. Zufallssuche mit festem Seed.

  blender -b -t 2 --factory-startup --python lage_suchen.py -- <club|whip> <aus.json> <mundX> <mundY> <fx,fy,fz> <w_schirm>
  Umgebung: TIEFE_MUND (Meter, Standard 0.18), F_GEWICHT (Standard 12), W_DREH (Strafe je (Rad/0,35)^2 Drehung, Standard 0).
  Ausgabe: die vier besten Lagen als JSON.
"""
import os, sys, math, numpy as np, io, contextlib, json
sys.path.insert(0, "D:/Game/.claude/worktrees/agent-a865207e075ca7674/design/proben/grafik/axthand-keule-peitsche-1379")
import faust as F
NH = F.NH
FP = 240 / math.tan(math.radians(35))
def scr(p): return np.array((427 + p[0] / p[2] * FP, 240 - p[1] / p[2] * FP))
u = lambda v: v / np.linalg.norm(v)
cache = F.aermelachsen(); F.aermelachsen = lambda: cache
a_c, mund, pivot, f_datei = cache
art = sys.argv[sys.argv.index("--")+1]
BG = NH.biegung() @ NH.griff_heute(art)
ga = (0.0, 0.022) if art == "club" else (0.03, 0.09)
ZS = (0.0, 0.13, 0.274) if art == "club" else (0.0, 0.17, 0.30)   # Griffmitte, Kopfansatz, oberes Ende
TOLERANZ = (80.0, 40.0, 25.0)                                      # Pixel je Punkt: oben am strengsten
P = [NH.punkt(BG, (0, 0, z)) for z in ZS]
SP = [scr(q) for q in P]
rest = {}
def X_(n, ph, gr):
    k = (round(n), round(ph), round(gr, 3))
    if k not in rest:
        with contextlib.redirect_stdout(io.StringIO()):
            rest[k] = F.lage(art, k[0], k[1], k[2])[3]
    return rest[k]
def rot(rx, ry, rz):
    cx, sx, cy, sy, cz, sz = math.cos(rx), math.sin(rx), math.cos(ry), math.sin(ry), math.cos(rz), math.sin(rz)
    Rx = np.array(((1,0,0),(0,cx,sx),(0,-sx,cx))); Ry = np.array(((cy,0,-sy),(0,1,0),(sy,0,cy))); Rz = np.array(((cz,sz,0),(-sz,cz,0),(0,0,1)))
    return Rx @ Ry @ Rz
def D_(v):
    rx, ry, rz, tx, ty, tz = v
    R = rot(rx, ry, rz)
    c = NH.punkt(BG, (0, 0, 0.04))
    T = np.eye(4); T[:3, :3] = R; T[3, :3] = c - c @ R + np.array((tx, ty, tz))
    return T
ZIEL = np.array((float(sys.argv[-4]), float(sys.argv[-3])))
TIEFE_MUND = float(os.environ.get("TIEFE_MUND", "0.18"))
F_GEWICHT = float(os.environ.get("F_GEWICHT", "12"))
F_ZIEL = u(np.array([float(x) for x in sys.argv[-2].split(",")]))
W_SCHIRM = float(sys.argv[-1])
W_DREH = float(os.environ.get("W_DREH", "0"))
def werte(p):
    n, ph, gr = p[:3]
    X = X_(n, ph, gr)
    D = D_(p[3:])
    G = X @ BG @ D
    M = NH.punkt(G, mund); f = u(NH.richtung(G, a_c))
    H = BG @ D
    return M, f, [NH.punkt(H, (0, 0, z)) for z in ZS]
def kosten(p, out=False):
    n, ph, gr = p[:3]
    if not (10 <= n <= 30 and ga[0] <= gr <= ga[1]): return 1e9
    M, f, Q = werte(p)
    if M[2] < 0.11 or min(q[2] for q in Q) < 0.1: return 1e9
    e = [np.linalg.norm(scr(q) - s_) for q, s_ in zip(Q, SP)]
    sm = scr(M)
    c = W_SCHIRM * sum((e_ / t) ** 2 for e_, t in zip(e, TOLERANZ))
    c += ((sm[0] - ZIEL[0]) / 60) ** 2 + ((sm[1] - ZIEL[1]) / 40) ** 2
    c += F_GEWICHT * (1 - float(f @ F_ZIEL))
    c += 20 * ((Q[2][2] / P[2][2] - 1) ** 2) * 4
    c += ((M[2] - TIEFE_MUND) / 0.04) ** 2
    c += W_DREH * float(np.sum(np.asarray(p[3:6]) ** 2)) / 0.35 ** 2
    return float(c)
rng = np.random.default_rng(3)
best = []
for start in range(14):
    p = np.array((rng.uniform(12, 28), rng.uniform(-180, 180), rng.uniform(*ga), 0, 0, 0, 0, 0, 0), float)
    c = kosten(p); step = np.array((5, 40, 0.01, .25, .25, .25, .03, .03, .03))
    for it in range(1500):
        q = p + step * rng.standard_normal(9) * (rng.random(9) < 0.45)
        cq = kosten(q)
        if cq < c: p, c = q, cq
        if it % 150 == 149: step = step * 0.75
    best.append((c, p))
best.sort(key=lambda r: r[0])
res = []
for c, p in best[:4]:
    M, f, Q = werte(p)
    print("BEST", round(c, 2), "neig/phi/griff", round(p[0]), round(p[1]), round(p[2], 3), "D", np.round(p[3:6]*57.3, 1).tolist(), np.round(p[6:], 3).tolist(),
          "mund", scr(M).round().tolist(), round(float(M[2]), 3), "f", np.round(f, 2).tolist(),
          "weg_px_griff/ansatz/oben", [round(float(np.linalg.norm(scr(q) - s_))) for q, s_ in zip(Q, SP)],
          "tiefe", round(float(Q[2][2] / P[2][2]), 2))
    res.append({"neig": round(p[0]), "phi": round(p[1]), "griff": round(float(p[2]), 3), "D": D_(p[3:]).tolist()})
json.dump(res, open(sys.argv[sys.argv.index("--")+2], "w"))
