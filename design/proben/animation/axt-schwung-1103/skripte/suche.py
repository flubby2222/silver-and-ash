"""Sucht Schlüsselposen (Nicken, Rollen, Gieren, x, y, z, Massstab) nach Zielen auf dem Bildschirm.

Aufruf (Blenders Python): python -u -I suche.py suche-ziele.json ergebnis.json [<Posenname> ...]
Ziele je Pose: Kopfmitte in Pixeln (854x480), Stielwinkel zur Senkrechten, Hüllfläche des Kopfs, sichtbare Fläche der
Blattseiten (flach), Abstand zum Bildrand (rand), Luft zur Pistole auf dem Bildschirm (luft). Reichweite höchstens 0,28 m.
Dazu je Ergebnis die Messung aus Raster und Netz (Kopfpixel, Verdeckung, Ärmelanteil, Durchstiche, Abstand).
"""
import json
import os
import sys

import numpy as np

HIER = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HIER)
from netze import lade  # noqa: E402
from raum import (FAUST_IM_AERMEL, SCHRUMPF, abstand, bewegung, durchstiche, pistole, projiziere, raster,  # noqa: E402
                  ruhe_aermel, skaliere, wende)

WURZEL = os.path.abspath(os.path.join(HIER, "../../../../.."))
MODELLE = os.path.join(WURZEL, "assets/models")

ax = lade(os.path.join(HIER, "../modell/axt_faust_probe.glb"))[0]["axe"]
hand = lade(os.path.join(MODELLE, "club_hand.glb"))[0]
pist = lade(os.path.join(MODELLE, "pistol.glb"))[0]
ph = lade(os.path.join(MODELLE, "pistol_hand.glb"))[0]
M = skaliere(SCHRUMPF)
R = ruhe_aermel()
pm = [(wende(v, pistole() @ M), f) for v, f in list(pist.values()) + list(ph.values())]

kopf = ax[0][:, 2] > 0.15                                      # Ecken des Axtkopfs in der Datei
kf = np.all(kopf[ax[1]], axis=1)
HF = ax[1][kf]
_tr = ax[0][HF]
_n = np.cross(_tr[:, 1] - _tr[:, 0], _tr[:, 2] - _tr[:, 0])
_n /= np.maximum(np.linalg.norm(_n, axis=1)[:, None], 1e-12)
FLACH = HF[np.abs(_n[:, 1]) > 0.8]                             # Blattseiten (Normale entlang Modell-y)
verts = wende(ax[0], FAUST_IM_AERMEL)
head_v = verts[kopf]
cuff_v = hand["arm_cuff"][0]
pist_pts = np.vstack([projiziere(v[v[:, 2] > 0.02]) for v, _ in pm[:4]])
PP = pist_pts[pist_pts[:, 0] < np.percentile(pist_pts[:, 0], 45)]
PP = PP[::max(1, len(PP) // 150)]


def stielwinkel(S):
    q = projiziere(wende(wende(np.array([[0, 0, 0.0], [0, 0, 0.28]]), FAUST_IM_AERMEL), S @ M))
    d = q[1] - q[0]
    return float(np.degrees(np.arctan2(d[0], -d[1])))


def flach(S):
    p = projiziere(wende(verts, S @ M))[FLACH]
    a, b = p[:, 1] - p[:, 0], p[:, 2] - p[:, 0]
    return float(np.abs(a[:, 0] * b[:, 1] - a[:, 1] * b[:, 0]).sum() / 4)


def zeig(name, key, stufe=6):
    S = R @ bewegung(key)
    axe = wende(verts, S @ M)
    n = [(axe, ax[1], np.where(kf, 4, 1))] + [(wende(v, S @ M), f, 2) for v, f in hand.values()]
    n += [(v, f, 3) for v, f in pm]
    bild = raster(n, stufe)
    allein = raster([(axe, ax[1][kf], 4)], stufe)
    p = projiziere(axe[kopf])
    px = int((bild == 4).sum()) * stufe * stufe
    verdeckt = 1 - (bild == 4).sum() / max((allein == 4).sum(), 1)
    print(f"{name:6s} {np.round(key, 3).tolist()} Mitte {p.mean(0).round().astype(int).tolist()} "
          f"Stiel {stielwinkel(S):.0f} Grad, Kopf {px} px, verdeckt {verdeckt:.0%}, Ärmel {(bild == 2).mean():.1%}, "
          f"Reichweite {np.linalg.norm(axe, axis=1).max():.3f} m, Stiche {durchstiche([(axe, ax[1])], pm)}, "
          f"Abstand {abstand([(axe, ax[1])], pm) * 1000:.0f} mm")


def kost(key, t):
    S = R @ bewegung(key)
    p = projiziere(wende(head_v, S @ M))
    c, lo, hi = p.mean(0), p.min(0), p.max(0)
    reich = np.linalg.norm(wende(verts, S @ M), axis=1).max()
    f = np.sum(((c - t["mitte"]) / 22.0) ** 2)
    f += ((stielwinkel(S) - t["winkel"]) / 6.0) ** 2
    if "rand" in t:
        m = t["rand"]
        f += np.sum(np.maximum(0, m - lo) / 6.0) ** 2 + np.sum(np.maximum(0, hi - np.array([854 - m, 480 - m])) / 6.0) ** 2
    f += (np.log(np.prod(hi - lo) / t["flaeche"]) / 0.2) ** 2
    f += 40 * np.mean((p[:, 0] > 498) & (p[:, 1] > 258))
    f += (max(0, t.get("flach", 0) - flach(S)) / 450.0) ** 2
    f += (max(0, reich - t.get("reich", 0.28)) / 0.006) ** 2
    if "luft" in t:
        luft = np.sqrt(((p[::max(1, len(p) // 120), None, :] - PP[None]) ** 2).sum(2)).min()
        f += (max(0, t["luft"] - luft) / 5.0) ** 2
    cz = wende(cuff_v, S @ M)
    vorn = cz[:, 2] > 0.02
    cm = projiziere(cz[vorn]).mean(0) if vorn.any() else np.array([0, 480])
    f += (max(0, t.get("armhoch", 330) - cm[1]) / 15.0) ** 2
    f += (max(0, 0.045 - cz[:, 2].max()) / 0.01) ** 2          # die Stulpe nicht zu nah ans Auge
    nick, roll, gier, x, y, z, k = key
    return f + (nick / 60) ** 2 + (roll / 90) ** 2 + (gier / 60) ** 2 + (x / 0.15) ** 2 + (y / 0.12) ** 2 \
        + (z / 0.10) ** 2 + ((k - 1) / 0.08) ** 2


def suche(t, seed, n=5000):
    rng = np.random.default_rng(seed)
    best = np.array([0, 0, 0, 0, 0, 0, 1.0]) + rng.normal(0, 1, 7) * np.array([15, 20, 15, 0.03, 0.03, 0.02, 0.0])
    fb = kost(best, t)
    sig = np.array([10, 10, 10, 0.025, 0.025, 0.025, 0.03])
    for i in range(n):
        frac = 1 - i / n
        c = best + rng.normal(0, 1, 7) * sig * (0.1 + frac) * (rng.random(7) < 0.5)
        fc = kost(c, t)
        if fc < fb:
            best, fb = c, fc
    return best, fb


if __name__ == "__main__":
    ziele = json.load(open(sys.argv[1], encoding="utf-8"))
    ergebnis = {}
    for name in sys.argv[3:] or ziele:
        t = dict(ziele[name], mitte=np.array(ziele[name]["mitte"]))
        key, kosten = min((suche(t, s) for s in range(3)), key=lambda r: r[1])
        ergebnis[name] = [round(float(v), 3) for v in key]
        zeig(name, key)
    json.dump(ergebnis, open(sys.argv[2], "w", encoding="utf-8"))
