"""Runde 5 zu #1103: wie runde4/skripte/hieb.py, aber mit Axt A, der Hand aus Runde 14 und dem geraden Ärmel aus ../modell.
Aufruf wie dort: python -X utf8 -I hieb5.py haltungen.json <zielordner> [varianten] [schnell|geladen]"""
import os
import sys

import numpy as np

sys.dont_write_bytecode = True
HIER = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HIER, "..", "..", "runde4", "skripte"))
import hieb as h  # noqa: E402

MODELL = os.path.join(HIER, "..", "modell")
h.ax = h.lade(os.path.join(MODELL, "axt_faust_probe.glb"))[0]["axe"]
h.verts = h.wende(h.ax[0], h.FAUST_IM_AERMEL)
h.kopf = h.ax[0][:, 2] > 0.15
h.kf = np.all(h.kopf[h.ax[1]], axis=1)
teile, punkte = h.lade(os.path.join(MODELL, "aermel_gerade.glb"))
h.cuff, h.fore, h.PIV = teile["arm_cuff"], teile["arm_forearm"], punkte["arm_forearm"]
h.cv = h.cuff[0]
h.FDIR = np.array([0.0, 0.0, -1.0])
_v = h.fore[0]
h.ENDE = _v[_v[:, 2] < _v[:, 2].min() + 0.25].mean(0)          # Mitte des offenen Endes am Oberarm
h.FARBE = h.farben()


# Der Deckel in der Mündung der Stulpe: sieht man ihn, sieht man in die Stulpe hinein.
DECKEL = np.any(np.linalg.norm(h.cuff[0][h.cuff[1]] - [0, 0, 0.0005], axis=2) < 0.003, axis=1)


def einblick(key, stufe=2):
    """Bildpunkte (854x480), an denen man in die Stulpe sieht; Handschuh, Axt und Pistole verdecken."""
    axe, cu, fo = h.netze4(key)
    netze = [(axe, h.ax[1], 1), (cu, h.cuff[1], np.where(DECKEL, 2, 3)), (fo, h.fore[1], 4)]
    teile_ = [(v[f], np.broadcast_to(np.asarray(m), len(f))) for v, f, m in netze]
    teile_.append((np.concatenate([v[f] for v, f in h.pm]), np.full(sum(len(f) for _, f in h.pm), 5)))
    return int((h.bild_schnell(teile_, stufe)[0] == 2).sum()) * stufe * stufe


def lies(pfad):
    """Wie h.lies, dazu die Grenzen der Gelenke, die in Runde 5 in der Datei stehen."""
    import json
    d = json.load(open(pfad, encoding="utf-8"))
    g = next(iter(d.values())).get("gelenk")
    if g:
        h.KNICK, h.ARM_BIEGUNG, h.SCHULTER = tuple(g["knick"]), tuple(g["arm"]), np.array(g["schulter"])
    return h.lies(pfad)


if __name__ == "__main__":
    alle = lies(sys.argv[1])
    ziel = sys.argv[2]
    os.makedirs(ziel, exist_ok=True)
    for name in (sys.argv[3].split(",") if len(sys.argv) > 3 else alle):
        v = alle[name]
        for art, g in (("schnell", 0.0), ("geladen", 1.0)):
            if len(sys.argv) > 4 and art not in sys.argv[4]:
                continue
            start = v["halten"] if g else h.RUHE
            h.blatt(os.path.join(ziel, f"{name}-{art}.png"), v, [0, 1, 2, 4, 5, 6, 7, 7.7, 8.4, 10, 12, 14, 15.5, 16, 16.5, 17.3, 20, 24], g)
            for t in [*range(0, 9), 8.4, *range(9, 34)]:
                w = h.werte4(h.bahn(v, t, start, g))
                print(f"{name} {art} {t:4} kopf {w['kopf']} {w['lo']}..{w['hi']} faust {w['faust']} reich {w['reich']:.3f} "
                      f"nah {w['nah']:.3f} mund {w['mund'][0]:.0f}@{w['mund'][1].round().astype(int).tolist()} "
                      f"knick {w['knick']:.0f} stoss {w['stoss']}{' ENDE' if w['ende'] else ''}")
