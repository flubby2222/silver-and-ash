"""Sucht Ausholen-Haltungen: kleiner Handgelenkwinkel, Hand im Bild, Manschette nicht an der Nahebene."""
import itertools, sys
import anatomie as a, entwurf as e
ziel_px = [(float(x), float(y)) for x, y in (t.split(",") for t in sys.argv[1:])] or [(330, 290)]
res = []
for sx, sy, sz in itertools.product((-0.07, -0.05, -0.03, -0.01), (-0.10, -0.08, -0.06, -0.04, -0.02), (0.0, 0.02, 0.04, 0.06)):
    for tp in ziel_px:
        p = e.ziel(sx, sy, sz, 26, tp[0], tp[1])
        m = a.messen(p)
        mz = a.min_z(p)
        if m["hand_im_bild"] < 0.6 or mz < 0.03:
            continue
        res.append((m["handgelenk"] + 0.5 * m["unterarm"], m["handgelenk"], m["unterarm"], m["hand_im_bild"], mz, (sx, sy, sz), tp, round(p["kipp"], 1), round(p["gier"], 1)))
res.sort()
for r in res[:10]:
    print("cost %.1f wrist %.1f turn %.1f view %.2f minz %.3f hand %s tip %s kipp %s gier %s" % r)
print(len(res), "gueltig")
