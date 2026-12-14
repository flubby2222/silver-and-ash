"""Fledermaeuse vor dem Himmel (Issue #937, Runden 7 und 9q): jede mit eigener Haltung (Fluegelschlag links und rechts,
Handgelenk, Fingerspreizung, Neigung), in zwei Schwaermen um die Tuerme, einige vor dem Mond, Einzelne weiter weg.

Aus design/proben/steam/key-art-9/szene.py herausgeloest, unveraendert. bats_layer() liefert Abdeckung und Staerke als Bild
(H, W); die Szene mischt sie in der Nachbearbeitung nur vor dem Himmel ein. P braucht moon_az, moon_el, moon_r (Grad) und
optional fled_dx, fled_dy (Verschiebung des Schwarms als Anteil von Bildbreite und -hoehe).
"""
import math

import numpy as np


def bat_triangles(flap_l, flap_r, bend, sweep, pitch):
    """Eine Fledermaus als Dreiecke, Spannweite 1, Mitte im Ursprung, u rechts, v oben.
    flap_l/flap_r: Fluegelschlag links/rechts (-1 unten .. +1 oben, stufenlos), bend: Handgelenk vor/zurueck (0.7..1.3),
    sweep: Fingerspreizung (0.8..1.2), pitch: Kopf-Rumpf-Neigung (Verkuerzung des Rumpfes)."""
    tris = []
    ln = 1.0 - 0.25 * abs(pitch)
    body = [(-0.045, 0.0), (0.0, 0.085 * ln + 0.01), (0.045, 0.0), (0.0, -0.12 * ln)]
    tris += [(body[0], body[1], body[2]), (body[0], body[2], body[3])]
    tris += [((-0.045, 0.07 * ln), (-0.03, 0.14 * ln), (-0.012, 0.075 * ln)), ((0.045, 0.07 * ln), (0.03, 0.14 * ln), (0.012, 0.075 * ln))]
    for sg, fl in ((-1.0, flap_l), (1.0, flap_r)):
        sh = (sg * 0.035, 0.03)
        k = 1.0 - 0.2 * abs(fl)                                          # Verkuerzung beim Schlagen
        wr = (sg * 0.24 * k, 0.05 + 0.16 * fl * bend + 0.03 * (bend - 1.0))
        tip = (sg * 0.50 * k, -0.02 + 0.25 * fl)
        f1 = (sg * 0.41 * k * sweep, -0.045 + 0.12 * fl - 0.02 * (sweep - 1.0))
        f2 = (sg * 0.30 * k * sweep, -0.075 + 0.05 * fl - 0.02 * (sweep - 1.0))
        f3 = (sg * 0.17 * k, -0.078 + 0.01 * fl)
        bt = (sg * 0.035, -0.07 * ln)

        def mid(p, q, f=0.14):                                           # Flughaut zwischen den Fingern haengt durch
            return ((p[0] + q[0]) / 2 + (sh[0] - (p[0] + q[0]) / 2) * f, (p[1] + q[1]) / 2 + (sh[1] - (p[1] + q[1]) / 2) * f)

        poly = [wr, tip, mid(tip, f1), f1, mid(f1, f2), f2, mid(f2, f3), f3, bt]
        for a_, b_ in zip(poly[:-1], poly[1:]):
            tris.append((sh, a_, b_))
    return np.array(tris, float)


def _bat_liste(P, seed):
    """Bat-Liste: Schwaerme um die Tuerme, Einzelne weiter weg, einige vor dem Mond; jede mit eigenen Parametern.
    Rueckgabe: (az, el, spanne_grad, roll, flap_l, flap_r, bend, sweep, pitch, yaw, staerke)."""
    rng = np.random.default_rng(seed)
    m_az, m_el, m_r = P["moon_az"], P["moon_el"], P["moon_r"]
    L = []

    def frei(az, el, sp):
        for q in L:
            if math.hypot(q[0] - az, q[1] - el) < 0.75 * max(q[2], sp) + 0.35 * (q[2] + sp):
                return False
        return True

    def verschieden(az, el, sp, fl):
        for q in L:                                                       # keine zwei aehnliche Haltungen nahe beieinander
            if math.hypot(q[0] - az, q[1] - el) < 3.2 * max(q[2], sp) and abs(q[4] - fl) < 0.38 and abs(q[2] - sp) < 0.5 * sp:
                return False
        return True

    def neu(az, el, tiefe, extra=0.0):
        sp = (2.7 - 2.25 * tiefe ** 0.8) * rng.uniform(0.85, 1.15)
        for _ in range(40):
            fl = rng.uniform(-1, 1)
            if frei(az, el, sp) and verschieden(az, el, sp, fl):
                asym = rng.normal(0, 0.28)
                L.append((az, el, sp, rng.uniform(-0.9, 0.9), float(np.clip(fl + asym, -1.05, 1.05)), float(np.clip(fl - asym, -1.05, 1.05)),
                          rng.uniform(0.7, 1.3), rng.uniform(0.85, 1.15), rng.uniform(-1, 1), rng.uniform(-0.7, 0.7),
                          float(np.clip(0.98 - 0.45 * tiefe ** 1.2, 0.5, 1.0))))
                return True
            az += rng.normal(0, 0.25)
            el += rng.normal(0, 0.25)
        return False

    for cx, cy, sg, n in ((m_az - 4.6, m_el + 5.6, 1.7, 8), (m_az + 5.2, m_el + 8.8, 2.0, 9)):    # zwei lockere Schwaerme um die Tuerme
        for _ in range(n):
            neu(rng.normal(cx, sg * 1.15), rng.normal(cy, sg * 0.8), rng.uniform(0.05, 0.55))
    for _ in range(7):                                                                        # vor dem Mond
        a, r = rng.uniform(0, 2 * math.pi), m_r * 0.85 * math.sqrt(rng.uniform())
        neu(m_az + r * math.cos(a), m_el + r * math.sin(a), rng.uniform(0.0, 0.4))
    for _ in range(14):                                                                       # Einzelne, weiter weg und kleiner
        neu(rng.normal(m_az + 2.0, 12.0), rng.uniform(m_el - 7.0, m_el + 13.0), rng.uniform(0.55, 1.0))
    return L


def bats_layer(cam, W_, H_, P, seed=11):
    """Fledermaeuse vor dem Himmel; Abdeckung (H, W) und Staerke (0..1: ferne sind blasser). Jede mit eigener Haltung."""
    L = _bat_liste(P, seed)
    t = math.tan(cam.data.angle_x / 2)
    fdx, fdy = P.get("fled_dx", 0.0), P.get("fled_dy", 0.0)     # Runde 9q: Schwarm als Anteil der Bildbreite nach links (dx) und der Bildhoehe nach oben (dy) schieben
    if fdx or fdy:
        hf = math.degrees(2 * math.atan(t))
        L = [(q[0] - fdx * hf, q[1] + fdy * hf * H_ / W_) + tuple(q[2:]) for q in L]
    pxdeg = W_ / (2 * t) * math.pi / 180
    R = np.array(cam.matrix_world.to_3x3())
    cov = np.zeros((H_, W_))
    stk = np.zeros((H_, W_))
    ss = 3
    for az, el, span, roll, fl, fr, bend, sweep, pitch, yaw, st in L:
        azr, elr = math.radians(az), math.radians(el)
        d = np.array((math.sin(azr) * math.cos(elr), math.cos(azr) * math.cos(elr), math.sin(elr)))
        dc = R.T @ d
        if dc[2] >= -0.05:
            continue
        cx = (dc[0] / -dc[2] / t + 1) / 2 * W_
        cy = (1 - (dc[1] / -dc[2]) / (t * H_ / W_)) / 2 * H_
        sc = span * pxdeg
        if cx < -sc or cx > W_ + sc or cy < -sc or cy > H_ + sc:
            continue
        tr = bat_triangles(fl, fr, bend, sweep, pitch)
        tr = tr * np.array([math.cos(yaw) * 0.35 + 0.65, 1.0]) + np.array([0.0, 0.0])      # Drehung um die Hochachse: schmaler
        tr[..., 1] += tr[..., 0] * math.sin(yaw) * 0.12                                    # und leicht schief
        tr = tr * sc
        cr, sr = math.cos(roll), math.sin(roll)
        tr = tr @ np.array([[cr, sr], [-sr, cr]])
        px = np.stack([tr[..., 0] + cx, -tr[..., 1] + cy], -1)
        x0, x1 = int(max(px[..., 0].min() - 1, 0)), int(min(px[..., 0].max() + 2, W_))
        y0, y1 = int(max(px[..., 1].min() - 1, 0)), int(min(px[..., 1].max() + 2, H_))
        if x1 <= x0 or y1 <= y0:
            continue
        gx, gy = np.meshgrid((np.arange(x0 * ss, x1 * ss) + 0.5) / ss, (np.arange(y0 * ss, y1 * ss) + 0.5) / ss)
        inside = np.zeros(gx.shape, bool)
        for a_, b_, c_ in px:
            d1 = (gx - b_[0]) * (a_[1] - b_[1]) - (a_[0] - b_[0]) * (gy - b_[1])
            d2 = (gx - c_[0]) * (b_[1] - c_[1]) - (b_[0] - c_[0]) * (gy - c_[1])
            d3 = (gx - a_[0]) * (c_[1] - a_[1]) - (c_[0] - a_[0]) * (gy - a_[1])
            neg = (d1 < 0) | (d2 < 0) | (d3 < 0)
            pos = (d1 > 0) | (d2 > 0) | (d3 > 0)
            inside |= ~(neg & pos)
        c = inside.reshape(y1 - y0, ss, x1 - x0, ss).mean((1, 3))
        cov[y0:y1, x0:x1] = np.maximum(cov[y0:y1, x0:x1], c)
        stk[y0:y1, x0:x1] = np.maximum(stk[y0:y1, x0:x1], c * st)
    return cov, stk
