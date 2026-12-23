"""Prueft zerbrochene Zustaende: Liegen die Truemmer auf, ragt nichts aus der Zone des heilen Stuecks? (Issue #1418)

Aufruf: blender --background --python tools/models/truemmer_pruefen.py -- --heil ORDNER --kaputt ORDNER
        [--anhang _zerbrochen] [--kontakt 0.005] [--gegenprobe] [--teile]

Je Paar <name>.glb / <name><anhang>.glb, gemessen in Spielkoordinaten (y nach oben):
- Zone: kein Eckpunkt ragt waagrecht aus der Huelle (x, z) des heilen Stuecks, nichts ist hoeher als es (1 mm Spiel).
- Boden: kein Eckpunkt liegt tiefer als -1 mm.
- Auflage: jedes zusammenhaengende Teil (Ecken gleicher Lage verschmolzen) liegt am Boden (tiefster Punkt <= Kontakt)
  oder beruehrt/durchdringt ein Teil, das seinerseits aufliegt. Seitliches Anlehnen zaehlt als Beruehrung.
--gegenprobe verstellt im Speicher drei Teile (hochheben, hinausschieben, versenken) und erwartet, dass jede Pruefung
anschlaegt. --teile listet je Teil Lage und Beruehrungen (zum Suchen, was schwebt). Ergebnis: letzte Zeile "ERGEBNIS OK" oder "ERGEBNIS FEHLER", Ende mit Code 0 oder 1.
"""
import glob
import os
import sys

import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree

SPIEL = 0.001


def lade(pfad):
    """[(x, y, z)] in Spielkoordinaten und Dreiecke als Eckindizes; Ecken gleicher Lage verschmolzen."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=pfad)
    ecken, index, dreiecke = [], {}, []
    for o in bpy.context.scene.objects:
        if o.type != "MESH":
            continue
        o.data.calc_loop_triangles()
        for t in o.data.loop_triangles:
            d = []
            for v in t.vertices:
                w = o.matrix_world @ o.data.vertices[v].co
                p = Vector((w.x, w.z, -w.y))
                k = (round(p.x, 4), round(p.y, 4), round(p.z, 4))
                if k not in index:
                    index[k] = len(ecken)
                    ecken.append(p)
                d.append(index[k])
            if len(set(d)) == 3:
                dreiecke.append(d)
    return ecken, dreiecke


def teile(ecken, dreiecke):
    """Zusammenhaengende Teile: [(Eckindizes, Dreiecke)], in der Reihenfolge des ersten Dreiecks."""
    wurzel = list(range(len(ecken)))

    def finde(a):
        while wurzel[a] != a:
            wurzel[a] = wurzel[wurzel[a]]
            a = wurzel[a]
        return a

    for a, b, c in dreiecke:
        wurzel[finde(b)] = finde(a)
        wurzel[finde(c)] = finde(a)
    gruppen = {}
    for d in dreiecke:
        gruppen.setdefault(finde(d[0]), []).append(d)
    return [(sorted({v for d in g for v in d}), g) for g in gruppen.values()]


def huelle(ecken):
    return [(min(p[i] for p in ecken), max(p[i] for p in ecken)) for i in range(3)]


def beruehrt(ecken, a, b, kontakt):
    """True, wenn sich zwei Teile schneiden oder ein Eckpunkt/Dreiecksmittelpunkt naeher als kontakt liegt."""
    ha, hb = huelle([ecken[v] for v in a[0]]), huelle([ecken[v] for v in b[0]])
    if any(ha[i][0] > hb[i][1] + kontakt or hb[i][0] > ha[i][1] + kontakt for i in range(3)):
        return False

    def baum(t):
        nr = {v: j for j, v in enumerate(t[0])}
        return BVHTree.FromPolygons([tuple(ecken[v]) for v in t[0]], [[nr[v] for v in d] for d in t[1]])

    ba, bb = baum(a), baum(b)
    if ba.overlap(bb):
        return True
    for von, nach in ((a, bb), (b, ba)):
        punkte = [ecken[v] for v in von[0]] + [(ecken[x] + ecken[y] + ecken[z]) / 3 for x, y, z in von[1]]
        punkte += [(ecken[d[i]] + ecken[d[(i + 1) % 3]]) / 2 for d in von[1] for i in range(3)]
        for p in punkte:
            if nach.find_nearest(p, kontakt)[0] is not None:
                return True
    return False


def messen(ecken, alle, zone, kontakt):
    """Kennzahlen und Verstoesse eines Truemmerhaufens."""
    h = huelle(ecken)
    ueber_x = max(0.0, zone[0][0] - h[0][0], h[0][1] - zone[0][1])
    ueber_z = max(0.0, zone[2][0] - h[2][0], h[2][1] - zone[2][1])
    ueber_y = max(0.0, h[1][1] - zone[1][1])
    tiefst = [min(ecken[v].y for v in t[0]) for t in alle]
    getragen = {j for j, y in enumerate(tiefst) if y <= kontakt}
    am_boden = len(getragen)
    rand = list(getragen)
    while rand:
        j = rand.pop()
        for k in range(len(alle)):
            if k not in getragen and beruehrt(ecken, alle[j], alle[k], kontakt):
                getragen.add(k)
                rand.append(k)
    schwebend = [(k, tiefst[k]) for k in range(len(alle)) if k not in getragen]
    fehler = []
    if ueber_x > SPIEL or ueber_z > SPIEL or ueber_y > SPIEL:
        fehler.append("Zone")
    if h[1][0] < -SPIEL:
        fehler.append("Boden")
    if schwebend:
        fehler.append("Auflage")
    return {"teile": len(alle), "am_boden": am_boden, "schwebend": schwebend, "unten": h[1][0], "hoehe": h[1][1],
            "ueber": (ueber_x, ueber_y, ueber_z), "fehler": fehler}


def zeile(name, m, zone):
    return ("%-13s Teile %3d, am Boden %3d, schwebend %d | unten %+.3f m, Hoehe %.2f von %.2f m | ueber die Zone "
            "x %.3f y %.3f z %.3f m | %s" % (name, m["teile"], m["am_boden"], len(m["schwebend"]), m["unten"],
                                             m["hoehe"], zone[1][1], m["ueber"][0], m["ueber"][1], m["ueber"][2],
                                             "FEHLER " + "+".join(m["fehler"]) if m["fehler"] else "ok"))


def auflisten(ecken, alle, kontakt):
    """Je Teil eine Zeile: Lage (x, y, z) und die Teile, die es beruehrt."""
    for k, t in enumerate(alle):
        h = huelle([ecken[v] for v in t[0]])
        an = [j for j, u in enumerate(alle) if j != k and beruehrt(ecken, t, u, kontakt)]
        print("  TEIL %2d x %+.2f..%+.2f y %.3f..%.3f z %+.2f..%+.2f beruehrt %s" % (k, *h[0], *h[1], *h[2], an))


def verschoben(ecken, teil, weg):
    neu = list(ecken)
    for v in teil[0]:
        neu[v] = ecken[v] + Vector(weg)
    return neu


def gegenprobe(name, ecken, alle, zone, kontakt):
    """Verstellt Teile und verlangt, dass die passende Pruefung anschlaegt."""
    y_min = lambda t: min(ecken[v].y for v in t[0])
    oben = max(alle, key=y_min)
    faelle = (("hochgehoben 0,30 m", "Auflage", verschoben(ecken, oben, (0, 0.30, 0))),
              ("0,05 m hinausgeschoben", "Zone",
               verschoben(ecken, oben, (zone[0][1] + 0.05 - max(ecken[v].x for v in oben[0]), 0, 0))),
              ("0,05 m versenkt", "Boden", verschoben(ecken, min(alle, key=y_min), (0, -0.05, 0))))
    gut = True
    for wie, soll, e in faelle:
        m = messen(e, alle, zone, kontakt)
        erkannt = soll in m["fehler"]
        gut = gut and erkannt
        print("GEGENPROBE %-10s Teil %-24s erwartet %-8s gemeldet %s -> %s" % (
            name, wie, soll, "+".join(m["fehler"]) or "nichts", "erkannt" if erkannt else "NICHT ERKANNT"))
    return gut


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    wert = lambda name, sonst=None: argv[argv.index(name) + 1] if name in argv else sonst
    heil, kaputt = wert("--heil"), wert("--kaputt")
    anhang, kontakt = wert("--anhang", "_zerbrochen"), float(wert("--kontakt", 0.005))
    pfade = sorted(glob.glob(os.path.join(kaputt, "*" + anhang + ".glb")))
    gut = bool(pfade)
    for pfad in pfade:
        name = os.path.basename(pfad)[:-len(anhang + ".glb")]
        h_ecken, _ = lade(os.path.join(heil, name + ".glb"))
        zone = huelle(h_ecken)
        ecken, dreiecke = lade(pfad)
        alle = teile(ecken, dreiecke)
        m = messen(ecken, alle, zone, kontakt)
        print("MESSUNG " + zeile(name, m, zone))
        if "--teile" in argv:
            auflisten(ecken, alle, kontakt)
        for k, y in m["schwebend"]:
            h = huelle([ecken[v] for v in alle[k][0]])
            print("  schwebt: Teil %d, tiefster Punkt %.3f m, x %.2f..%.2f z %.2f..%.2f" % (k, y, *h[0], *h[2]))
        gut = gut and not m["fehler"]
        if "--gegenprobe" in argv:
            gut = gegenprobe(name, ecken, alle, zone, kontakt) and gut
    print("ERGEBNIS OK" if gut else "ERGEBNIS FEHLER")
    sys.exit(0 if gut else 1)


if __name__ == "__main__":
    main()
