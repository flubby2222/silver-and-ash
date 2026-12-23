"""Runde 3 (#1379): Lagensuche nach dem Bild (messbild.py) statt nach Ecken-Abstaenden. Gesucht: phi (Drehung des Arms um
den Stiel), griff (eng am Knauf) und eine kleine starre Verschiebung D der ganzen Einheit. Ziele in dieser Gewichtung:
Daumen sichtbar vor dem Stiel und auf dem Zeigefinger, Hand in allen Phasen im Bild, Kopf groesser als Griffende,
Kragen, Keule so lang wie heute, Kopf nicht naeher ans Fadenkreuz, gerades Handgelenk.

  blender -b -t 2 --factory-startup --python lage_suchen_r3.py -- <club|whip> <ordner mit .npz> <ausgabe.json> [seed]
"""
import json
import math
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import messbild as M  # noqa: E402

F, NH = M.F, M.NH
GRIFF = {"club": (-0.016, -0.002), "whip": (-0.002, 0.014)}
HART = bool(os.environ.get("R3_HART"))        # Probelauf: Bildrand zuerst, Laenge darf nachgeben
TREFFER_WEICH = bool(os.environ.get("R3_TREFFER_WEICH"))  # Rand beim Treffer nur klein halten (mit der Bewegung nicht loesbar)


def rot(rx, ry, rz):
    a, b, c = np.radians((rx, ry, rz))
    X = np.array(((1, 0, 0), (0, math.cos(a), math.sin(a)), (0, -math.sin(a), math.cos(a))))
    Y = np.array(((math.cos(b), 0, -math.sin(b)), (0, 1, 0), (math.sin(b), 0, math.cos(b))))
    Z = np.array(((math.cos(c), math.sin(c), 0), (-math.sin(c), math.cos(c), 0), (0, 0, 1)))
    return X @ Y @ Z


class Suche:
    def __init__(self, art, ordner):
        self.art = art
        self.w = M.Waffe(art)
        h = M.Heute(art, self.w)
        V = h.ecken()
        h.netze = M.Netze(h.teile, V["ruhe"])
        self.heute = {}
        for n, p, wi in M.PHASEN:
            img = h.netze.bild(V[n])
            self.heute[n] = dict(M.flaechen(h.netze, V[n]), arm=int(((img >= 8) & (img < M.KOPF)).sum()) * 4,
                                 **M.waffen_masse(self.w, NH.biegung(p, wi) @ NH.griff_heute(art, p, wi)))
        self.p = M.Probe(art, ordner, self.w)
        self.kopfz = {"club": 0.2, "whip": 0.22}[art]
        self.c = NH.punkt(self.p.BG, (0, 0, self.kopfz))
        self.BGi = np.linalg.inv(self.p.BG)
        self.p.vorbereiten(330.0, sum(GRIFF[art]) / 2, np.eye(4))

    def D(self, v):
        D = np.eye(4)
        D[:3, :3] = rot(*v[2:5])
        D[3, :3] = self.c - self.c @ D[:3, :3] + v[5:8]
        return D

    def werte(self, v, voll=False):
        """v = (phi, griff, rx, ry, rz, tx, ty, tz)"""
        p = self.p
        D = self.D(v)
        Dw = p.BG @ D @ self.BGi
        V = p.ecken(v[0], v[1], Dw)
        X = p.X(v[0], v[1])
        M_r = X @ Dw @ p.BG
        so = M.u(NH.vektor("BladeShoulder") - (np.append(p.pivot, 1.0) @ M_r)[:3])
        ell = M.u(NH.richtung(np.linalg.inv(M_r), so))
        R_g = F.rot_zwischen(-p.f_datei, ell)
        knick = math.degrees(math.acos(float(np.clip((p.f_datei @ R_g) @ p.a_c, -1, 1))))
        heute = self.heute
        k, teil = 0.0, {}

        def plus(name, wert):
            nonlocal k
            k += wert
            teil[name] = teil.get(name, 0.0) + wert

        reich = 0.0
        for n in V:
            hv = V[n][p.hand_ecken]
            s = M.scr(hv)
            raus = (max(0.0, 3 - s[:, 0].min()) + max(0.0, s[:, 0].max() - 851)
                    + max(0.0, 3 - s[:, 1].min()) + max(0.0, s[:, 1].max() - 477))
            teil["raus_%s" % n] = int(raus)
            if raus > 0:
                weich = TREFFER_WEICH and n == "treffer"
                plus("rand", raus / 8.0 if weich else (40.0 + raus) if HART else (12.0 + raus / 3.0))
            if hv[:, 2].min() < 0.12:
                plus("nah", (0.12 - hv[:, 2].min()) * 300)
            m = M.waffen_masse(self.w, Dw @ p.G[n])
            reich = max(reich, float(np.linalg.norm(V[n][-p.nw:], axis=1).max()) * 0.5)
            soll_kreuz = heute[n]["kreuz"] - {"ruhe": 1, "ausholen": 8, "hieb": 0, "treffer": 4}[n]
            plus("kreuz", (max(0.0, soll_kreuz - m["kreuz"]) / 4.0) ** 2 * (1.0 if n == "ruhe" else 0.5))
            img = p.netze.bild(V[n])
            # Die Hand muss zu sehen sein (nicht hinter dem eigenen Aermel), der Arm nicht groesser als heute.
            sicht_hand = int(((img >= 0) & (img <= 5)).sum()) * 4
            soll_hand = {"ruhe": 17000, "ausholen": 17000, "hieb": 10000, "treffer": 10000}[n]
            plus("sicht", max(0, soll_hand - sicht_hand) / soll_hand * (12.0 if n == "ruhe" else 7.0))
            arm = int((img >= 8).sum() - ((img >= M.KOPF)).sum()) * 4
            plus("arm", max(0.0, arm - heute[n]["arm"] * 1.15) / 9000.0)
            teil["hand_%s" % n] = sicht_hand
            if n == "ausholen":
                continue
            kopf = int((img == M.KOPF).sum()) * 4
            ende = int((img == M.ENDE).sum()) * 4
            if n == "ruhe":                                  # Waffenkopf ganz im Bild, oben etwa wie heute
                sk = M.scr(V[n][-p.nw:][self.w.V[:, 2] >= M.KOPF_AB[self.art]])
                aussen = max(0.0, 30 - sk[:, 1].min()) + max(0.0, sk[:, 0].max() - 840) + max(0.0, 10 - sk[:, 0].min())
                plus("kopf_im_bild", (8.0 if aussen > 0 else 0.0) + aussen / 3.0)
                teil["kopf_oben_y"] = int(sk[:, 1].min())
                plus("laenge", (max(0.0, heute[n]["laenge"] - m["laenge"]) / (90.0 if HART else 30.0)) ** 2 + (max(0.0, m["laenge"] - heute[n]["laenge"]) / 12.0) ** 2)
                teil["laenge_px"] = int(m["laenge"])
                plus("kopfbreit", (max(0.0, m["kopf_breite"] - heute[n]["kopf_breite"] - 3) / 4.0) ** 2)
                plus("kopfflaeche", (max(0.0, kopf - heute[n][M.KOPF] * 1.06) / (heute[n][M.KOPF] * 0.05)) ** 2
                     + (max(0.0, heute[n][M.KOPF] * 0.75 - kopf) / (heute[n][M.KOPF] * 0.08)) ** 2)
                plus("kragen", max(0.0, 280 - int((img == 9).sum()) * 4) / 60.0)
                mitte = img[108:133, 201:226]
                plus("mitte", float((mitte >= 0).sum()) / 20.0)
                teil["hand_px"] = int(((img >= 0) & (img <= 7)).sum()) * 4
                plus("handgross", max(0, teil["hand_px"] - 42000) / 2500.0)
            if n in ("hieb", "treffer"):
                q = ende / max(1.0, float(kopf))
                plus("ende", max(0.0, q - 0.3) * 10.0)
                teil["ende_%s" % n] = ende
                teil["kopf_%s" % n] = kopf
                mitte = img[114:127, 207:220]
                plus("mitte", float(((mitte >= 0) & (mitte <= 9)).sum()) / 20.0)
            if n in ("ruhe", "treffer", "hieb"):
                daumen = img == 5
                hinten = p.netze.bild(V[n], nur=lambda l: l >= M.KOPF) >= 0
                vor = int((daumen & hinten).sum()) * 4
                an = int((M.weiten(img == 1, 2) & daumen).sum()) * 4
                sicht = int(daumen.sum()) * 4
                gew = 1.0 if n == "ruhe" else 0.45
                plus("daumen", gew * (10.0 - min(vor, 3500) / 500.0 - min(an, 300) / 100.0))
                plus("daumen", gew * max(0.0, 5000 - sicht) / 1500.0)
                if n == "ruhe":
                    plus("daumen", max(0.0, 120 - an) / 20.0)
                teil["vor_%s" % n] = vor
                teil["an_%s" % n] = an
        plus("knick", (max(0.0, knick - 61.0) / 3.0) ** 2)
        plus("reich", max(0.0, reich - 0.29) * 500)
        if voll:
            teil["knick"] = knick
            teil["reich"] = reich
            return k, teil, D
        return k


def main():
    a = sys.argv[sys.argv.index("--") + 1:]
    art, ordner, ziel = a[:3]
    rng = np.random.default_rng(int(a[3]) if len(a) > 3 else 1)
    s = Suche(art, ordner)
    g0, g1 = GRIFF[art]
    lo = np.array((0, g0, -55, -55, -55, -0.12, -0.06, -0.08))
    hi = np.array((360, g1, 55, 55, 55, 0.12, 0.14, 0.14))
    if HART:
        lo[2:5], hi[2:5] = -85, 85
    if os.environ.get("R3_PHI"):
        lo[0], hi[0] = [float(x) for x in os.environ["R3_PHI"].split(",")]
    kand = []
    import time
    t0 = time.time()
    for i in range(int(os.environ.get("R3_START", "600"))):
        v = lo + rng.random(8) * (hi - lo)
        if i % 2:
            v[2:] *= 0.45
        v[0], v[1] = round(v[0]), round(v[1], 3)
        kand.append((s.werte(v), i, v))
        if i in (19, 199):
            print("SUCHE", art, "sekunden je lage", round((time.time() - t0) / (i + 1), 3), flush=True)
    for i, saat in enumerate(filter(None, os.environ.get("R3_SAAT", "").split(";"))):    # "phi,griff,rx,ry,rz,tx,ty,tz;..."
        v = np.clip(np.array([float(x) for x in saat.split(",")]), lo, hi)
        kand.append((s.werte(v), -1 - i, v))
    kand.sort(key=lambda e: e[0])
    print("SUCHE", art, "start", [round(k, 1) for k, *_ in kand[:8]], "phi", [int(v[0]) for *_, v in kand[:8]])
    sg = np.array((12, 0.003, 6, 6, 6, 0.015, 0.015, 0.02))
    enden = []
    schritte = int(os.environ.get("R3_SCHRITTE", "240"))
    for rang, (k, _, v) in enumerate(kand[:int(os.environ.get("R3_LAEUFE", "5"))]):
        for it in range(schritte):
            f = 1.0 - 0.85 * it / schritte
            n = v.copy()
            j = rng.choice(8, size=rng.integers(1, 4), replace=False)
            n[j] += rng.normal(0, 1, len(j)) * sg[j] * f
            n = np.clip(n, lo, hi)
            n[0], n[1] = round(n[0] % 360), round(n[1], 3)
            kn = s.werte(n)
            if kn < k:
                k, v = kn, n
        enden.append((k, rang, v))
        print("SUCHE", art, "lauf", rang, round(k, 1), "phi", int(v[0]), "v", v.round(3).tolist(), flush=True)
    enden.sort(key=lambda e: e[0])
    aus = []
    for k, _, v in enden[:3]:
        k, teil, D = s.werte(v, voll=True)
        print("SUCHE", art, "ende kosten %.1f phi %d griff %.3f" % (k, v[0], v[1]), "v", v[2:].round(3).tolist())
        print("SUCHE", art, "teile", {n: (round(w, 1) if isinstance(w, float) else w) for n, w in teil.items()})
        aus.append({"neig": 15.0, "axt": True, "phi": int(v[0]), "griff": round(float(v[1]), 4), "D": D.tolist()})
    json.dump(aus, open(ziel, "w"))


if __name__ == "__main__":
    main()
