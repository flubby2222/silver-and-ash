"""Ausholen mit moeglichst viel Handweg zur Stossstellung, unter Anatomie-Grenzen."""
import itertools
import anatomie as a, entwurf as e
stoss = (0.02, -0.03, 0.10)
res = []
for sx, sy, sz in itertools.product((-0.10, -0.08, -0.06, -0.04), (-0.12, -0.10, -0.08, -0.06, -0.04), (0.0, 0.01, 0.02, 0.03)):
    for tp in ((300, 300), (330, 290), (360, 270), (280, 280)):
        p = e.ziel(sx, sy, sz, 26, tp[0], tp[1])
        m = a.messen(p)
        mz = a.min_z(p)
        if m["handgelenk"] > 56 or m["unterarm"] > 20 or m["hand_im_bild"] < 0.5 or mz < 0.02:
            continue
        weg = ((sx - stoss[0]) ** 2 + (sy - stoss[1]) ** 2 + (sz - stoss[2]) ** 2) ** 0.5
        res.append((-weg, m["handgelenk"], m["unterarm"], m["hand_im_bild"], mz, (sx, sy, sz), tp, round(p["kipp"], 1), round(p["gier"], 1)))
res.sort()
for r in res[:12]:
    print("weg %.3f wrist %.1f turn %.1f view %.2f minz %.3f hand %s tip %s kipp %s gier %s" % ((-r[0],) + r[1:]))
print(len(res))
