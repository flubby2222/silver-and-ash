import itertools
import anatomie as a, entwurf as e, haltung as h
print("sx sy sz  tip -> kipp gier  handgelenk unterarm hand_im_bild minz")
for sx, sy, sz in itertools.product((-0.06, -0.03), (-0.10, -0.05, 0.0), (-0.01, 0.02, 0.05)):
    for tip in ((300, 300), (250, 320)):
        p = e.ziel(sx, sy, sz, 24, tip[0], tip[1])
        m = a.messen(p)
        print("%.2f %.2f %.2f %s -> %5.1f %5.1f  %5.1f %5.1f %.2f %.3f" % (sx, sy, sz, tip, p["kipp"], p["gier"], m["handgelenk"], m["unterarm"], m["hand_im_bild"], a.min_z(p)))
