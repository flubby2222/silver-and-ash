"""Mantelhaelfte ueber Oberschenkel und Stiefelrand ortlich nach aussen ausweichen lassen (Issue #1134).

Das reine Spiegelbild von coat_r passt nicht ueber das linke Bein, wenn das Bein im Modell weiter vorn/aussen steht als das rechte:
Hose und roter Stiefelrand stechen durch die Vorderbahn. Dieser Schritt laesst sich mit Parametern auf die gespiegelte Haelfte an:
Der Stoff bleibt das Spiegelbild und weicht nur dort nach aussen aus, wo er in der Ruhelage IM Bein steckt oder naeher als --abstand am
Bein liegt. Die Hose/der Stiefel werden NICHT veraendert (kein Ausblenden, kein Umfaerben). Die Verschiebung klingt ueber --radius weich ab
(Kegel ueber die Netzentfernung, dann geglaettet) und wird so oft nachgerechnet, bis kein Treffer bleibt. Normalen, UV, Dreiecke bleiben.

Aufruf (Blender noetig fuer BVH/Strahltest):
  blender --background --python tools/models/mantel_ausweichen.py -- <ein.glb> <aus.glb> [--teil coat_l] [--gegen leg_hose,boot_l,boot_r]
      [--abstand 0.006] [--radius 0.08] [--glaetten 3] [--bis-y 1.05] [--lauf 10]
Druckt die groesste und die mittlere Abweichung vom Eingang (in mm), gesamt und nur ueber die verschobenen Ecken.
"""
import argparse
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import durchdringung_check as dc  # noqa: E402
import mantel_spiegeln as ms  # noqa: E402


def _tiefe(bvh, ziel_v, pts, umkreis=0.15, nah=0.06):
    """Je Punkt: (noetig, Richtung). noetig = Weg nach aussen (m, horizontal vom Querschnittsmittelpunkt weg), bis der Punkt ausserhalb
    liegt; negativ, wenn schon ausserhalb (dann steht der Abstand zur Flaeche in `abst`). Gleicher Strahl wie dc._innen."""
    from mathutils import Vector
    n = len(pts)
    wie_weit = np.zeros(n)
    richt = np.zeros((n, 3))
    abst = np.full(n, np.inf)
    innen = np.zeros(n, bool)
    for k, p in enumerate(pts):
        r = bvh.find_nearest(Vector(p.tolist()), nah)
        if r[0] is None:
            continue
        abst[k] = r[3]
        sl = ziel_v[np.abs(ziel_v[:, 1] - p[1]) < 0.03]
        if len(sl) == 0:
            continue
        nahe = sl[np.hypot(sl[:, 0] - p[0], sl[:, 2] - p[2]) < umkreis]
        c = (nahe if len(nahe) >= 3 else sl)[:, [0, 2]].mean(axis=0)
        d = np.array([p[0] - c[0], 0.0, p[2] - c[1]])
        L = np.linalg.norm(d)
        if L < 1e-6:
            continue
        d /= L
        richt[k] = d
        h = bvh.ray_cast(Vector(p.tolist()), Vector(d.tolist()), 1.0)
        if h[0] is not None and float(np.array(h[1]) @ d) > 0.0:
            innen[k] = True
            wie_weit[k] = float(h[3])
    return innen, wie_weit, richt, abst


def _knoten(v, stellen=5):
    """Ecken am selben Ort (UV-/Normalen-Naht) zu einem Knoten: (Knotenpunkte, Knoten je Ecke)."""
    schluessel = np.round(np.asarray(v, float), stellen)
    _, erste, inv = np.unique(schluessel, axis=0, return_index=True, return_inverse=True)
    return np.asarray(v, float)[erste], inv.ravel()


def ausweichen(v, ziele, abstand=0.006, radius=0.08, glaetten=3, bis_y=1.05, laeufe=10, tris=None, glaetten_richtung=3):
    """v: Ecken (n,3) des Mantels, tris (m,3); ziele: Liste (Ecken, Dreiecke). Gibt die verschobenen Ecken zurueck.
    Gerechnet wird je KNOTEN (Ecken am selben Ort verschweisst), das Ergebnis geht auf alle Ecken des Ortes: Nahtecken bleiben zusammen."""
    kv, inv = _knoten(v)
    kt = inv[np.asarray(tris)]
    kt = kt[(kt[:, 0] != kt[:, 1]) & (kt[:, 1] != kt[:, 2]) & (kt[:, 0] != kt[:, 2])]
    neu = _ausweichen_knoten(kv, ziele, abstand, radius, glaetten, bis_y, laeufe, kt, glaetten_richtung)
    return np.asarray(v, float) + (neu - kv)[inv]


def _ausweichen_knoten(v, ziele, abstand, radius, glaetten, bis_y, laeufe, tris, glaetten_richtung):
    v0 = np.asarray(v, float)
    v = v0.copy()
    bvhs = [(dc._bvh(zv, zt), zv) for zv, zt in ziele]
    nb = [set() for _ in range(len(v))]
    for t in tris:
        for a in range(3):
            nb[t[a]].update((t[(a + 1) % 3], t[(a + 2) % 3]))
    dist = np.linalg.norm(v0[:, None, :] - v0[None, :, :], axis=2)
    for _ in range(laeufe):
        s = np.zeros(len(v))
        d = np.zeros((len(v), 3))
        pts, von = dc._stuetzpunkte(v, tris)
        for bvh, zv in bvhs:
            innen, weit, richt, abst = _tiefe(bvh, zv, pts)
            need_p = np.where(innen, weit + abstand, np.where(abst < abstand, abstand - abst, 0.0))
            need_p[pts[:, 1] > bis_y] = 0.0
            # Punkt auf dem Dreieck (Ecke, Mitte, Kantenmitte): alle drei Ecken des Dreiecks muessen mit
            need = np.zeros(len(v))
            rv = np.zeros((len(v), 3))
            for k in np.nonzero(need_p > 0)[0]:
                ecken = tris[von[k]] if k >= len(v) or von[k] >= 0 else []
                if k < len(v):
                    ecken = [k]
                for e in ecken:
                    if need_p[k] > need[e]:
                        need[e] = need_p[k]
                        rv[e] = richt[k]
            m = need > s
            s[m] = need[m]
            d[m] = rv[m]
        if s.max() < 1e-6:
            break
        # Kegel ueber die Entfernung (weicher Uebergang), Richtung vom staerksten Quellpunkt
        kegel = s[None, :] * np.clip(1.0 - dist / radius, 0.0, 1.0)
        quelle = kegel.argmax(axis=1)
        s_neu = np.maximum(kegel.max(axis=1), s)
        d_neu = d[quelle]
        d_neu[s > 0] = d[s > 0]
        for _g in range(glaetten):
            mit = np.array([(s_neu[i] + sum(s_neu[j] for j in nb[i])) / (1 + len(nb[i])) for i in range(len(v))])
            s_neu = np.maximum(mit, s)
        for _g in range(glaetten_richtung):     # Richtung zwischen Nachbarknoten glaetten, nur wo verschoben wird
            mit = np.array([(d_neu[i] + sum(d_neu[j] for j in nb[i])) / (1 + len(nb[i])) for i in range(len(v))])
            d_neu = np.where((s_neu > 1e-9)[:, None], mit, d_neu)
        L = np.linalg.norm(d_neu, axis=1)
        d_neu[L > 1e-9] /= L[L > 1e-9, None]
        v = v + s_neu[:, None] * d_neu
    return v


def main():
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("ein")
    ap.add_argument("aus")
    ap.add_argument("--teil", default="coat_l")
    ap.add_argument("--gegen", default="leg_hose,boot_l,boot_r")
    ap.add_argument("--abstand", type=float, default=0.006, help="Mindestabstand zum Bein (m)")
    ap.add_argument("--radius", type=float, default=0.08, help="Abklingradius der Verschiebung (m)")
    ap.add_argument("--glaetten", type=int, default=3)
    ap.add_argument("--bis-y", type=float, default=1.05, help="oberhalb dieser Hoehe (Guertel, Huefte) nicht verschieben")
    ap.add_argument("--lauf", type=int, default=10)
    a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:])
    j, b = ms.lesen(a.ein)
    q = ms.teil_daten(j, b, a.teil)
    v0 = np.array(q["pos"], float)
    tris = np.array(q["idx"], int).reshape(-1, 3)
    ziele = []
    for n in a.gegen.split(","):
        z = ms.teil_daten(j, b, n)
        ziele.append((np.array(z["pos"], float), np.array(z["idx"], int).reshape(-1, 3)))
    v1 = ausweichen(v0, ziele, a.abstand, a.radius, a.glaetten, a.bis_y, a.lauf, tris)
    flaeche = lambda w: np.linalg.norm(np.cross(w[tris[:, 1]] - w[tris[:, 0]], w[tris[:, 2]] - w[tris[:, 0]]), axis=1) / 2
    n0 = np.cross(v0[tris[:, 1]] - v0[tris[:, 0]], v0[tris[:, 2]] - v0[tris[:, 0]])
    n1 = np.cross(v1[tris[:, 1]] - v1[tris[:, 0]], v1[tris[:, 2]] - v1[tris[:, 0]])
    ok = (np.linalg.norm(n0, axis=1) > 1e-12)
    drehung = (n0 * n1).sum(axis=1)[ok] / (np.linalg.norm(n0, axis=1) * np.linalg.norm(n1, axis=1) + 1e-30)[ok]
    verh = (flaeche(v1)[ok] / flaeche(v0)[ok])
    print("AUSWEICHEN Dreiecke: umgeklappt (Normale > 90 Grad gedreht) %d, Normale max gedreht %.1f Grad, Flaeche kleinste %.2f groesste %.2f des Eingangs"
          % (int((drehung < 0).sum()), float(np.degrees(np.arccos(np.clip(drehung.min(), -1, 1)))), verh.min(), verh.max()))
    dd = np.linalg.norm(v1 - v0, axis=1) * 1000
    bew = dd > 0.01
    print("AUSWEICHEN %s: %d von %d Ecken verschoben; Abweichung vom Eingang gesamt max %.2f mm mittel %.3f mm; nur verschobene max %.2f mm mittel %.2f mm"
          % (a.teil, int(bew.sum()), len(v0), dd.max(), dd.mean(), dd.max(), dd[bew].mean() if bew.any() else 0.0))
    ms.ersetze_positionen(a.ein, a.aus, a.teil, [tuple(float(x) for x in p) for p in v1])


if __name__ == "__main__":
    main()
