"""Runde 2 (#1379): Ruhehaltung fuer die unveraenderte Axt-Faust (faust.py --axt) suchen.

Die Verschiebung D dreht Waffe, Faust und Arm um die Mitte des Waffenkopfs (Punkt im Waffenraum). Dadurch steht der Kopf in
jeder Phase an derselben Stelle und in derselben Entfernung wie heute; nur die Neigung des Griffs, das Schieben um wenige
Zentimeter, die Drehung des Arms um den Griff (phi) und die Stelle der Faust (griff) sind frei. Bewertet werden alle vier
Phasen:
  Ruhe      Blick auf die Hand wie bei der Axt (Auge in Handachsen), Kragen links unterhalb der Hand, Kopf wie heute
  Ausholen  die Hand ganz im Bild
  Treffer   Hand und Manschettenmund im Bild
  alle      nichts naeher als 8 cm am Auge, Fadenkreuz frei

  blender -b -t 2 --factory-startup --python lage_suchen_r2.py -- <club|whip> <aus.json> [starts] [schritte]
Die abgegebenen lage_*_r2.json: W_DREH=0.5 W_LAENGE=0, 12 Starts, 800 Schritte; danach D[3][0] um -0,003 m verschoben,
damit der Kopf in Ruhe nicht naeher am Fadenkreuz steht als heute. Bau: faust.py <art> <ordner> --lage <datei>:0 --axt --schulter
"""
import contextlib
import io
import json
import math
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import faust as F  # noqa: E402

NH, HB = F.NH, F.HB
FP = 240 / math.tan(math.radians(35))
AUGE_AXT = np.array((0.37, -0.93, 0.05))      # Richtung Hand -> Auge in Handachsen bei der Axt-Faust (Runde 14, Ruhe)
NEIGUNG = 15.0                                # Stiel gegen die Querachse der Hand, wie bei der Axt
ZS = {"club": (0.13, 0.2, 0.274), "whip": (0.15, 0.22, 0.30)}      # Kopfansatz, Kopfmitte (Drehpunkt), oberes Ende
W_DREH = float(os.environ.get("W_DREH", "0.4"))       # Drehung der Ruhehaltung: je kleiner, desto naeher an heute
W_LAENGE = float(os.environ.get("W_LAENGE", "0.5"))   # Gewicht "Waffe so lang wie heute"
AERMEL_R, HAND_PX = 0.040, 35.0     # Manschette (m, Dateimass); Halbmesser der Faust, die frei bleiben muss (px)
GRIFF = {"club": (0.015, 0.065), "whip": (0.03, 0.095)}


def u(v):
    return np.asarray(v, float) / np.linalg.norm(v)


def scr(P):
    P = np.atleast_2d(P)
    return np.stack([427 + P[:, 0] / P[:, 2] * FP, 240 - P[:, 1] / P[:, 2] * FP], 1)


def nach(P, M):
    P = np.atleast_2d(P)
    return (np.c_[P, np.ones(len(P))] @ M)[:, :3]


def rot(rx, ry, rz):
    cx, sx, cy, sy, cz, sz = (math.cos(rx), math.sin(rx), math.cos(ry), math.sin(ry), math.cos(rz), math.sin(rz))
    Rx = np.array(((1, 0, 0), (0, cx, sx), (0, -sx, cx)))
    Ry = np.array(((cy, 0, -sy), (0, 1, 0), (sy, 0, cy)))
    Rz = np.array(((cz, sz, 0), (-sz, cz, 0), (0, 0, 1)))
    return Rx @ Ry @ Rz


def handpunkte():
    """Stuetzpunkte der Faust in natuerlichen Handachsen: Gelenke aller Finger, Daumen der Axt, Stulpenrand."""
    H = HB.haltung("faust")
    for n in HB.FINGERNAMEN:                  # Beugung wie bei der Axt angelegt
        H[n] = (H[n][0], 57.0, 62.0, 35.0)
    P = [q for n in HB.FINGERNAMEN for q in HB.finger_kette(n, H)[0]]
    P += list(F.DAUMEN_AXT[:3])
    P += [np.array((x, -F.STULPE, z)) for x in (-0.032, 0.032) for z in (-0.025, 0.025)]
    return np.array(P)


class Suche:
    def __init__(self, art):
        self.art = art
        self.cache = F.aermelachsen()
        F.aermelachsen = lambda: self.cache
        self.a_c, self.mund, self.gelenk = self.cache[0], self.cache[1], self.cache[2]
        self.lang = float((self.mund - self.gelenk) @ self.a_c)      # Manschette: Mund -> Unterarmgelenk
        self.BG = NH.biegung() @ NH.griff_heute(art)
        self.phasen = {n: NH.biegung(p, w) @ NH.griff_heute(art, p, w) for n, p, w in NH.PHASEN}
        self.kopf = np.array([(0, 0, z) for z in ZS[art]], float)
        self.kopf_heute = {n: nach(self.kopf, G) for n, G in self.phasen.items()}
        self.hp = handpunkte()
        self.lagen = {}

    @staticmethod
    def griffpunkt_heute(griff):
        return np.array(((0.0, 0.0, griff),))

    def aermel(self, phi, griff):
        k = (round(phi), round(griff, 3))
        if k not in self.lagen:
            with contextlib.redirect_stdout(io.StringIO()):
                welt, o2, d, X = F.lage(self.art, NEIGUNG, k[0], k[1], axt=True)[:4]
            mitte = welt(F.GRIFF_LOKAL)
            self.lagen[k] = (welt, X, welt(self.hp) * F.S, mitte * F.S)
        return self.lagen[k]

    def D(self, v):
        rx, ry, rz, tx, ty, tz = v
        R = rot(rx, ry, rz)
        c = NH.punkt(self.BG, self.kopf[1])
        T = np.eye(4)
        T[:3, :3], T[3, :3] = R, c - c @ R + np.array((tx, ty, tz))
        return T

    def werte(self, p):
        phi, griff = p[:2]
        welt, X, hp, mitte = self.aermel(phi, griff)
        D = self.D(p[2:])
        Dw = self.BG @ D @ np.linalg.inv(self.BG)
        aus = {}
        for n, G in self.phasen.items():
            M = X @ Dw @ G
            hand = nach(hp, M)
            mund = nach(self.mund, M)[0]
            g = nach(self.gelenk, M)[0]
            so = u(NH.vektor("BladeShoulder") - g)          # der Unterarm zeigt wie im Spiel zur Schulter
            aus[n] = {"hand": hand, "s": scr(np.where(hand[:, 2:] < 0.02, hand * 0 + (0, 0, 1), hand)), "mund": mund,
                      "gelenk": g, "so": so, "achse": u(NH.richtung(M, self.a_c)),
                      "mitte": nach(mitte, M)[0], "kopf": nach(self.kopf, Dw @ G), "M": M}
        M = aus["ruhe"]["M"]
        p_ = aus["ruhe"]["mitte"]
        e = np.append(-p_, 0.0) @ np.linalg.inv(M)
        l = e[:3] @ welt.R * np.array((-1.0, 1.0, 1.0))
        aus["auge"] = u(l)
        aus["arm"] = u(NH.richtung(M, self.a_c))
        return aus

    def kosten(self, p, teile=False):
        phi, griff = p[:2]
        g0, g1 = GRIFF[self.art]
        if not g0 <= griff <= g1:
            return 1e9
        w = self.werte(p)
        for n in self.phasen:
            if w[n]["hand"][:, 2].min() < 0.08 or w[n]["mund"][2] < 0.08:
                return 1e9
        t = {}
        r = w["ruhe"]
        r_ = r
        # Kopf wie heute (Bildlage und Laenge)
        a, b = scr(r["kopf"]), scr(self.kopf_heute["ruhe"])
        t["kopf"] = float(np.sum(((a - b) / 30.0) ** 2))
        la, lb = np.linalg.norm(a[2] - a[0]), np.linalg.norm(b[2] - b[0])
        ha, hb = np.linalg.norm(a[2] - a[0]), np.linalg.norm(b[2] - b[0])      # Kopfhoehe (Verkuerzung)
        lg = [np.linalg.norm(scr(x)[0] - scr(k[0])[0]) for x, k in ((r["mitte"], r["kopf"]), (nach(self.griffpunkt_heute(griff), self.phasen["ruhe"]), self.kopf_heute["ruhe"]))]
        t["laenge"] = W_LAENGE * sum((max(0.0, abs(q - 1.0) - 0.03) / 0.06) ** 2 for q in (ha / hb, lg[0] / lg[1]))
        t["arm"] = sum(f * self.verdeckt(w[n]) for n, f in (("ruhe", 1.0), ("ausholen", 0.5), ("hieb", 0.5), ("treffer", 0.7)))
        knick = math.degrees(math.acos(float(np.clip(-r["so"] @ w["arm"], -1, 1))))     # Manschette gegen Unterarm
        t["knick"] = (max(0.0, knick - 30) / 25) ** 2
        t["auge"] = (math.degrees(math.acos(float(np.clip(w["auge"] @ u(AUGE_AXT), -1, 1)))) / 60.0) ** 2
        s = r["s"]
        hm = scr(r["mitte"])[0]
        mm = scr(r["mund"])[0]
        t["kragen"] = (max(0.0, mm[0] - (hm[0] - 80)) / 30) ** 2 + (max(0.0, (hm[1] + 30) - mm[1]) / 30) ** 2
        t["kragen"] += (max(0.0, mm[1] - 420) / 40) ** 2 + (max(0.0, 70 - mm[0]) / 40) ** 2
        t["hand_ruhe"] = self.draussen(s, 30, 440) * 2 + (max(0.0, s[:, 0].max() - 370) / 25) ** 2
        t["hand_aus"] = self.draussen(w["ausholen"]["s"], 8, 474) * 4
        tr = w["treffer"]
        t["hand_treffer"] = self.draussen(tr["s"], 10, 470) * 5
        m = scr(tr["mund"])[0]
        t["mund_treffer"] = (max(0.0, m[1] - 450) / 30) ** 2 + (max(0.0, 20 - m[0]) / 30) ** 2 + (max(0.0, m[0] - 834) / 30) ** 2
        for n in ("hieb", "treffer"):
            neu = np.linalg.norm(scr(w[n]["kopf"]) - (427, 240), axis=1).min()
            alt = np.linalg.norm(scr(self.kopf_heute[n]) - (427, 240), axis=1).min()
            t["kopf_" + n] = (max(0.0, neu - alt) / 10) ** 2
        t["tiefe"] = (max(0.0, abs(r["mitte"][2] - 0.22) - 0.04) / 0.02) ** 2
        t["dreh"] = float(np.sum(np.asarray(p[2:5]) ** 2)) / W_DREH ** 2 * 0.5
        t["schub"] = float(np.sum(np.asarray(p[5:]) ** 2)) / 0.02 ** 2 * 0.5
        c = float(sum(t.values()))
        return (c, t) if teile else c

    def verdeckt(self, ph):
        """Aermel im Bild: Stuetzstellen der Manschette (Mund -> Gelenk) und des Unterarms (Gelenk -> Schulter) mit ihrem
        Halbmesser. Gestraft wird, was naeher als 9 cm am Auge liegt, die Hand verdeckt oder dem Fadenkreuz naeher als
        70 px kommt."""
        M = ph["M"]
        cuff = nach(self.mund - self.a_c * np.linspace(0.0, self.lang, 9)[:, None], M)
        arm = ph["gelenk"] + np.linspace(0.02, 0.30, 8)[:, None] * ph["so"]
        P = np.vstack([cuff, arm])
        nah = np.maximum(0, 0.09 - np.linalg.norm(P, axis=1))
        c = float((nah.max() / 0.02) ** 2)
        vorn = P[:, 2] > 0.02
        if not vorn.any():
            return c
        P = P[vorn]
        radius = AERMEL_R / P[:, 2] * FP
        s = scr(P)
        kreuz = np.maximum(0, radius + 70 - np.linalg.norm(s - (427, 240), axis=1))
        c += float((kreuz.max() / 60.0) ** 2)
        hand = scr(ph["mitte"])[0]
        davor = P[:, 2] < ph["mitte"][2] - 0.01
        if davor.any():
            ueber = np.maximum(0, radius[davor] + HAND_PX - np.linalg.norm(s[davor] - hand, axis=1))
            c += float((ueber.max() / 60.0) ** 2)
        return c

    @staticmethod
    def draussen(s, unten_rand, unten):
        """Mittlere quadratische Strafe der Punkte ausserhalb [unten_rand, 854 - unten_rand] x [.., unten]."""
        x = np.maximum(0, unten_rand - s[:, 0]) + np.maximum(0, s[:, 0] - (854 - unten_rand))
        y = np.maximum(0, s[:, 1] - unten)
        return float(np.mean((x / 25) ** 2 + (y / 25) ** 2)) + float((x.max() / 40) ** 2 + (y.max() / 40) ** 2) * 0.3


def main():
    a = sys.argv[sys.argv.index("--") + 1:]
    art, aus = a[0], a[1]
    starts, schritte = (int(a[2]), int(a[3])) if len(a) > 3 else (12, 1200)
    su = Suche(art)
    rng = np.random.default_rng(5)
    g0, g1 = GRIFF[art]
    best = []
    for nr in range(starts):
        p = np.array((360.0 * nr / starts + rng.uniform(-10, 10), rng.uniform(g0, g1), 0, 0, 0, 0, 0, 0), float)
        p[2:5] = rng.uniform(-0.6, 0.6, 3)
        c = su.kosten(p)
        step = np.array((20, 0.008, .2, .2, .2, .012, .012, .012))
        for it in range(schritte):
            q = p + step * rng.standard_normal(8) * (rng.random(8) < 0.4)
            cq = su.kosten(q)
            if cq < c:
                p, c = q, cq
            if it % 120 == 119:
                step = step * 0.75
        best.append((c, p))
        print("START", nr, round(c, 2), flush=True)
    best.sort(key=lambda r: r[0])
    res = []
    for c, p in best[:4]:
        if c < 1e9:
            r_ = su.werte(p)["ruhe"]
            print("KRAGEN sichtwinkel", round(math.degrees(math.acos(float(np.clip(-u(r_["mund"]) @ r_["achse"], -1, 1))))))
            print("GELENK ruhe", np.round(r_["gelenk"], 3).tolist(), "knick", round(math.degrees(math.acos(float(np.clip(-r_["so"] @ su.werte(p)["arm"], -1, 1))))))
        if c >= 1e9:
            continue
        w = su.werte(p)
        print("BEST", round(c, 2), "phi", round(p[0]), "griff", round(float(p[1]), 3), "D", np.round(p[2:5] * 57.3, 1).tolist(),
              np.round(p[5:], 3).tolist(), {k: round(v, 2) for k, v in su.kosten(p, True)[1].items()})
        for n in su.phasen:
            print("   ", n, "hand", np.round(w[n]["s"].min(0)).tolist(), np.round(w[n]["s"].max(0)).tolist(), "mund",
                  np.round(scr(w[n]["mund"])[0]).tolist(), "kopf", np.round(scr(w[n]["kopf"])[1]).tolist(),
                  "heute", np.round(scr(su.kopf_heute[n])[1]).tolist())
        print("    auge", np.round(w["auge"], 2).tolist(), "arm", np.round(w["arm"], 2).tolist())
        res.append({"neig": NEIGUNG, "axt": True, "phi": round(float(p[0]) % 360), "griff": round(float(p[1]), 3), "D": su.D(p[2:]).tolist()})
    json.dump(res, open(aus, "w"))


if __name__ == "__main__":
    main()
