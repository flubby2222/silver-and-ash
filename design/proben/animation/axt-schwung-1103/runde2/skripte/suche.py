"""Sucht Haltungen: suche.py ziele.json ergebnis.json <Startwerte, z. B. 0,1,2> <Name ...>

Eine Haltung ist (Nicken, Rollen, Gieren, x, y, z, Massstab, Drall des Unterarms um den Stiel). Ziele je Haltung: Lage des
Kopfs und Winkel des Stiels im Bild, Schneide voraus, Stulpe sichtbar, Unterarm Richtung Schulter (Knick), Luft zur
Pistole, Reichweite, tiefster Punkt; "faust" (höchstes y der Faust, also über der HUD-Leiste), "stx" (Stulpe nicht
in der Bildecke), "arm" (Winkel Stulpe -> Faust über der Waagrechten, klein = Arm liegt flach), "gross" (Stulpe nicht
als Klotz); "biss" prüft dazu die Nachschlag-Haltung.
"""
import json
import sys

sys.dont_write_bytecode = True
from bahn import *  # noqa: F401,F403

cv = cuff[0]

def stulpe_bild(S, stufe=10):
    b = raster([(wende(cv, S @ M), cuff[1], 2)], stufe)
    ys, xs = np.nonzero(b == 2)
    o = ys * stufe < 440
    return int(o.sum()) * stufe * stufe, (float(xs[o].mean() * stufe) if o.any() else 0.0)

def stulpe_px(S, stufe=10):
    return stulpe_bild(S, stufe)[0]

def faust_xy(S):
    q = projiziere(wende(wende(np.array([[0, 0, -0.02], [0, 0, 0.02]]), FAUST_IM_AERMEL), S @ M))
    return q.mean(0)

def faust_y(S):
    return float(faust_xy(S)[1])

def arm_bild(S, stufe=10):
    """Screen angle of the line cuff -> fist above the horizontal (degrees) and the cuff's picture area."""
    b = raster([(wende(cv, S @ M), cuff[1], 2)], stufe)
    ys, xs = np.nonzero(b == 2)
    if len(ys) == 0:
        return -90.0, 0
    c = np.array([xs.mean() * stufe, ys.mean() * stufe])
    d = faust_xy(S) - c
    return float(np.degrees(np.arctan2(-d[1], d[0]))), len(ys) * stufe * stufe

def kost(key, t, teile=False):
    S = pose(key)
    p = projiziere(wende(head_v, S @ M))
    c, lo, hi = p.mean(0), p.min(0), p.max(0)
    reich = np.linalg.norm(wende(verts, S @ M), axis=1).max()
    q = projiziere(wende(wende(np.array([[0, 0, 0.0], [0, 0, 0.28]]), FAUST_IM_AERMEL), S @ M))
    d = q[1] - q[0]
    wink = np.degrees(np.arctan2(d[0], -d[1]))
    f = {}
    f["mitte"] = np.sum(((c - t["mitte"]) / t.get("tol", 22.0)) ** 2)
    f["winkel"] = ((wink - t["winkel"]) / t.get("wtol", 6.0)) ** 2
    f["rand"] = np.sum(np.maximum(0, t.get("rand", 0) - lo) / 6.0) ** 2
    f["flaeche"] = (np.log(np.prod(hi - lo) / t["flaeche"]) / 0.2) ** 2
    pr = projiziere(wende(verts, S @ M))[FLACH]
    a, b = pr[:, 1] - pr[:, 0], pr[:, 2] - pr[:, 0]
    fl = float(np.abs(a[:, 0] * b[:, 1] - a[:, 1] * b[:, 0]).sum() / 4)
    f["flach"] = (max(0, t.get("flach", 0) - fl) / 450.0) ** 2
    f["reich"] = (max(0, reich - t.get("reich", 0.28)) / 0.006) ** 2
    f["tief"] = (max(0, hi[1] - t.get("tief", 400)) / 6.0) ** 2
    f["knick"] = (max(0, knick(S) - t.get("knick", 12)) / 7.0) ** 2
    if "luft" in t:
        luft = np.sqrt(((p[::max(1, len(p) // 100), None, :] - PP[None]) ** 2).sum(2)).min()
        f["luft"] = (max(0, t["luft"] - luft) / 5.0) ** 2
    if "stulpe" in t:
        f["stulpe"] = (max(0, t["stulpe"] - stulpe_px(S)) / (t["stulpe"] * 0.2)) ** 2
    cz = wende(cv, S @ M)
    if "faust" in t:
        f["faust"] = (max(0, faust_y(S) - t["faust"]) / 8.0) ** 2
        f["st_x"] = (max(0, t.get("stx", 90) - stulpe_bild(S)[1]) / 15.0) ** 2
    if "arm" in t:
        aw, fl_ = arm_bild(S)
        f["arm"] = (max(0, t["arm"] - aw) / 5.0) ** 2
        f["gross"] = (max(0, fl_ - t.get("gross", 20000)) / 3000.0) ** 2
    if "biss" in t:
        dp, dr, dy = t["biss"]
        b = np.array(key, float)
        b[0] += dp; b[1] -= dr; b[4] -= dy
        Sb = pose(b)
        pb = projiziere(wende(head_v, Sb @ M))
        rb = np.linalg.norm(wende(verts, Sb @ M), axis=1).max()
        f["b_tief"] = (max(0, pb[:, 1].max() - 390) / 6.0) ** 2
        f["b_reich"] = (max(0, rb - 0.28) / 0.006) ** 2
        f["b_knick"] = (max(0, knick(Sb) - t.get("knick", 12) - 8) / 7.0) ** 2
        f["b_stulpe"] = (max(0, 0.7 * t["stulpe"] - stulpe_px(Sb)) / (t["stulpe"] * 0.2)) ** 2
        if "arm" in t:
            aw, fl_ = arm_bild(Sb)
            f["b_arm"] = (max(0, t["arm"] - 8 - aw) / 5.0) ** 2
        if "faust" in t:
            f["b_faust"] = (max(0, faust_y(Sb) - t["faust"] - 18) / 8.0) ** 2
    if "schneide" in t:
        w, dz, _ = schneide(key)
        dw = (w - t["schneide"] + 180) % 360 - 180
        f["schneide"] = (max(0, abs(dw) - 20) / 12.0) ** 2 + (max(0, 0.45 - dz) / 0.12) ** 2
    f["cz"] = (max(0, t.get("cz", 0.06) - cz[:, 2].max()) / 0.01) ** 2
    pitch, roll, yaw, x, y, z, k, tw = key
    f["reg"] = (pitch / 60) ** 2 + (roll / 90) ** 2 + (yaw / 60) ** 2 + (x / 0.15) ** 2 + (y / 0.12) ** 2 \
        + (z / 0.10) ** 2 + ((k - 1) / 0.05) ** 2 + (tw / 90) ** 2
    if teile:
        return {n: round(float(v), 1) for n, v in f.items() if v > 0.05}
    return sum(f.values())

def suche(t, start, seed, n=2500):
    rng = np.random.default_rng(seed)
    best = np.array(start, float) + (rng.normal(0, 1, 8) * np.array([15, 20, 15, 0.03, 0.03, 0.02, 0.0, 35]) if seed else 0)
    fb = kost(best, t)
    sig = np.array([10, 10, 10, 0.025, 0.025, 0.025, 0.02, 25])
    for i in range(n):
        frac = 1 - i / n
        c = best + rng.normal(0, 1, 8) * sig * (0.1 + frac) * (rng.random(8) < 0.5)
        fc = kost(c, t)
        if fc < fb:
            best, fb = c, fc
    return best, fb

if __name__ == "__main__":
    ziele = json.load(open(sys.argv[1]))
    ergebnis = {}
    seeds = [int(x) for x in sys.argv[3].split(",")]
    for name in sys.argv[4:]:
        t = dict(ziele[name])
        t["mitte"] = np.array(t["mitte"])
        start = t["start"] if "start" in t else list(OLD[t.get("von", name)]) + [0]
        res = [suche(t, start, s) for s in seeds]
        res.sort(key=lambda r: r[1])
        key = res[0][0]
        ergebnis[name] = [round(float(v), 3) for v in key]
        print(name, ergebnis[name], "cost", round(float(res[0][1]), 1), kost(key, t, True))
        print("   ", werte(pose(key)))
        for k2, c2 in res[1:2]:
            print("    second", [round(float(v), 2) for v in k2], round(float(c2), 1), kost(k2, t, True))
    json.dump(ergebnis, open(sys.argv[2], "w"))
