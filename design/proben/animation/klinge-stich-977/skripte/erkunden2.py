import anatomie as a, haltung as h
base = dict(roll=24, kipp=0, gier=0, sx=-0.04, sy=-0.07, sz=0.03)
best = []
for k in range(-50, 31, 10):
    for g in range(-40, 21, 10):
        p = dict(base, kipp=k, gier=g)
        m = a.messen(p)
        best.append((m["handgelenk"], k, g, m["unterarm"], m["spitze"]))
best.sort()
for b in best[:8]: print("wrist %.1f kipp %d gier %d unterarm %.1f tip (%.0f,%.0f)" % (b[0], b[1], b[2], b[3], b[4][0], b[4][1]))
