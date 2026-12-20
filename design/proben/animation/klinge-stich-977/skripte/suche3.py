import itertools
import anatomie as a, entwurf as e
res = []
for sx, sy, sz in itertools.product((0.0, 0.02, 0.04), (-0.05, -0.03, -0.01), (0.09, 0.105)):
    for roll in (-20, -10, 0, 6, 14, 22, 30, 40):
        p = e.ziel(sx, sy, sz, roll, 427, 238)
        m = a.messen(p)
        from haltung import messen as hm
        ab = hm(p)["spitze_abstand"]
        if ab > 0.295: continue
        res.append((m["unterarm"], m["handgelenk"], (sx, sy, sz), roll, round(ab, 3), round(m["hand_im_bild"], 2)))
res.sort()
for r in res[:14]: print("turn %.1f wrist %.1f hand %s roll %s reach %s view %s" % r)
