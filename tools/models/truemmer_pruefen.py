"""Prueft zerbrochene Zustaende: Liegen die Truemmer auf, ragt nichts aus der Zone des heilen Stuecks? (Issue #1418)

Aufruf: blender --background --python tools/models/truemmer_pruefen.py -- --heil ORDNER --kaputt ORDNER
        [--anhang _zerbrochen] [--kontakt 0.005] [--stuetze-spiel 0.12] [--luft 0.30] [--gegenprobe] [--teile]

Je Paar <name>.glb / <name><anhang>.glb, gemessen in Spielkoordinaten (y nach oben):
- Zone: kein Eckpunkt ragt waagrecht aus der Huelle (x, z) des heilen Stuecks, nichts ist hoeher als es (1 mm Spiel).
- Boden: kein Eckpunkt liegt tiefer als -1 mm.
- Auflage: jedes zusammenhaengende Teil (Ecken gleicher Lage verschmolzen) liegt am Boden (tiefster Punkt <= Kontakt)
  oder beruehrt/durchdringt ein Teil, das seinerseits aufliegt. Seitliches Anlehnen zaehlt als Beruehrung.
- Stuetze (#1533): kein Teil ohne Stuetze unter dem Schwerpunkt. Die Beruehrungspunkte mit Boden und anderen Teilen
  muessen den Schwerpunkt (von oben gesehen) umschliessen, Abstand hoechstens --stuetze-spiel (0,12 m: festsitzende
  Splitter und Speichenstuecke duerfen so weit auskragen). Wer den Boden nicht
  beruehrt und nicht nur von oben gehalten haengt, hat hoechstens --luft Meter Luft senkrecht unter dem Schwerpunkt
  (kein Brueckenschlag auf zwei Kanten).
  Ein Gefuege gilt als ein Koerper: Teile, die mit derselben Abbildung (auch gemeinsam gekippt oder verzogen) aus dem
  heilen Stueck uebernommen sind oder Reste eines Teils an seinem alten Platz sind und sich beruehren.
--gegenprobe verstellt im Speicher vier Teile (hochheben, hinausschieben, versenken, nur mit dem Ende auf eine Spitze
legen) und erwartet, dass jede Pruefung anschlaegt. --teile listet je Teil Lage und Beruehrungen (zum Suchen, was schwebt). Ergebnis: letzte Zeile "ERGEBNIS OK" oder "ERGEBNIS FEHLER", Ende mit Code 0 oder 1.
"""
import glob
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.geometry import intersect_ray_tri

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


def baum(ecken, dreiecke):
    nr = {}
    punkte, flaechen = [], []
    for d in dreiecke:
        for v in d:
            if v not in nr:
                nr[v] = len(punkte)
                punkte.append(tuple(ecken[v]))
        flaechen.append([nr[v] for v in d])
    return BVHTree.FromPolygons(punkte, flaechen)


def schwerpunkt(ecken, dreiecke):
    """(Rauminhalt, Schwerpunkt) eines geschlossenen Koerpers."""
    v, s, fl, sf = 0.0, Vector(), 0.0, Vector()
    for a, b, c in dreiecke:
        pa, pb, pc = ecken[a], ecken[b], ecken[c]
        t = pa.dot(pb.cross(pc)) / 6
        v += t
        s += (pa + pb + pc) * (t / 4)
        f = (pb - pa).cross(pc - pa).length / 2
        fl += f
        sf += (pa + pb + pc) * (f / 3)
    if abs(v) < 1e-6:
        return 1e-6, sf / max(fl, 1e-9)
    return abs(v), s / v


def abdruck(teil):
    nr = {v: j for j, v in enumerate(teil[0])}
    return len(teil[0]), tuple(tuple(nr[v] for v in d) for d in teil[1])


def gefuege(ecken, alle, heil):
    """Je Teil die Nummer der Abbildung, mit der es aus dem heilen Stueck stammt (oder None: lose)."""
    h_ecken, h_alle = heil
    vorlagen = {}
    for t in h_alle:
        vorlagen.setdefault(abdruck(t), []).append(t)
    abbildungen = [np.vstack((np.eye(3), np.zeros(3)))]               # Zeile = (x, y, z, 1) @ M
    stimmen = [set()]
    wahl = [[] for _ in alle]
    for k, t in enumerate(alle):
        nach = np.array([ecken[v] for v in t[0]])
        for u in vorlagen.get(abdruck(t), ()):
            von = np.array([(*h_ecken[v], 1.0) for v in u[0]])
            m = np.linalg.lstsq(von, nach, rcond=None)[0]
            werte = np.linalg.svd(m[:3], compute_uv=False)
            if np.abs(von @ m - nach).max() > 0.002 or werte.min() < 0.8 or werte.max() > 1.25:
                continue
            for i, alt in enumerate(abbildungen):
                if np.abs(von @ alt - nach).max() < 0.004:
                    break
            else:
                i = len(abbildungen)
                abbildungen.append(m)
                stimmen.append(set())
            wahl[k].append(i)
            stimmen[i].add(k)
    aus = [max(w, key=lambda i: (len(stimmen[i]), i == 0)) if w else None for w in wahl]
    aus = [i if i is not None and (i == 0 or aus.count(i) > 1) else None for i in aus]
    kaesten = [huelle([h_ecken[v] for v in u[0]]) for u in h_alle]
    for k, t in enumerate(alle):                                      # Rest eines Teils an seinem alten Platz
        if aus[k] is not None:
            continue
        for i in [0] + sorted({j for j in aus if j}):
            m = abbildungen[i]
            zurueck = (np.array([ecken[v] for v in t[0]]) - m[3]) @ np.linalg.inv(m[:3])
            lo, hi = zurueck.min(axis=0), zurueck.max(axis=0)
            if any(all(lo[a] >= kasten[a][0] - 0.006 and hi[a] <= kasten[a][1] + 0.006 for a in range(3))
                   for kasten in kaesten):
                aus[k] = i
                break
    return aus


def proben(ecken, teil, raster=0.025):
    punkte = []
    for d in teil[1]:
        a, b, c = (ecken[v] for v in d)
        n = max(1, min(60, math.ceil(max((b - a).length, (c - a).length, (c - b).length) / raster)))
        punkte += [a + (b - a) * (i / n) + (c - a) * (j / n) for i in range(n + 1) for j in range(n + 1 - i)]
    return punkte


def beruehrpunkte(ecken, a, b, kontakt):
    """Punkte, an denen sich zwei Koerper (dict mit teil, baum, proben, huelle) beruehren oder schneiden."""
    if any(a["huelle"][i][0] > b["huelle"][i][1] + kontakt or b["huelle"][i][0] > a["huelle"][i][1] + kontakt
           for i in range(3)):
        return []
    aus = []
    for von, nach in ((a, b), (b, a)):
        h = nach["huelle"]
        for p in von["proben"]:
            if all(h[i][0] - kontakt <= p[i] <= h[i][1] + kontakt for i in range(3)) \
                    and nach["baum"].find_nearest(p, kontakt)[0] is not None:
                aus.append(p)
    for i, j in a["baum"].overlap(b["baum"]):
        for von, nr, nach, ziel in ((a, i, b, j), (b, j, a, i)):
            tri = [ecken[v] for v in nach["dreiecke"][ziel]]
            d = [ecken[v] for v in von["dreiecke"][nr]]
            for s in range(3):
                p, q = d[s], d[(s + 1) % 3]
                weg = q - p
                if weg.length < 1e-6:
                    continue
                treffer = intersect_ray_tri(*tri, weg, p, True)
                if treffer is not None and 0.0 <= (treffer - p).dot(weg) <= weg.length_squared:
                    aus.append(treffer)
    return aus


def umriss(punkte):
    """Konvexe Huelle in der Ebene (Andrew)."""
    p = sorted(set((round(x, 4), round(z, 4)) for x, z in punkte))
    if len(p) < 3:
        return p

    def halb(folge):
        h = []
        for q in folge:
            while len(h) > 1 and (h[-1][0] - h[-2][0]) * (q[1] - h[-2][1]) \
                    - (h[-1][1] - h[-2][1]) * (q[0] - h[-2][0]) <= 0:
                h.pop()
            h.append(q)
        return h[:-1]

    return halb(p) + halb(p[::-1])


def abstand(q, h):
    """Abstand des Punktes q = (x, z) von der konvexen Flaeche h (0 = darin)."""
    n = len(h)
    if n >= 3 and all((h[(i + 1) % n][0] - h[i][0]) * (q[1] - h[i][1])
                      - (h[(i + 1) % n][1] - h[i][1]) * (q[0] - h[i][0]) >= 0 for i in range(n)):
        return 0.0
    best = math.inf
    for i in range(n):
        ax, az = h[i]
        bx, bz = h[(i + 1) % n]
        lang = (bx - ax) ** 2 + (bz - az) ** 2
        t = 0.0 if lang == 0 else max(0.0, min(1.0, ((q[0] - ax) * (bx - ax) + (q[1] - az) * (bz - az)) / lang))
        best = min(best, math.hypot(q[0] - ax - t * (bx - ax), q[1] - az - t * (bz - az)))
    return best


def luft_darunter(koerper, andere, s):
    """Senkrechte Luft unter dem Schwerpunkt s: von der eigenen Unterseite bis zum naechsten Teil oder Boden."""
    runter = Vector((0, -1, 0))
    best = math.inf
    for dx, dz in ((0, 0), (0.04, 0), (-0.04, 0), (0, 0.04), (0, -0.04)):
        y = s.y
        von = Vector((s.x + dx, s.y, s.z + dz))
        while True:
            treffer = koerper["baum"].ray_cast(von, runter)[0]
            if treffer is None:
                break
            y = treffer.y
            von = Vector((von.x, y - 0.0005, von.z))
        boden = 0.0
        for t in andere:
            treffer = t["baum"].ray_cast(Vector((s.x + dx, y + 0.01, s.z + dz)), runter)[0]
            if treffer is not None:
                boden = max(boden, treffer.y)
        best = min(best, max(0.0, y - boden))
    return best


def stuetzen(ecken, alle, heil, kontakt, spiel, luft):
    """[(Teilnummern, Schwerpunkt, Grund)] aller Koerper, unter deren Schwerpunkt nichts traegt."""
    herkunft = gefuege(ecken, alle, heil) if heil else [None] * len(alle)
    gruppen = []
    offen = set(range(len(alle)))
    while offen:
        k = min(offen)
        offen.remove(k)
        gruppe, rand = [k], [k]
        while rand:
            j = rand.pop()
            for m in sorted(offen):
                if herkunft[j] is not None and herkunft[m] == herkunft[j] and beruehrt(ecken, alle[j], alle[m], kontakt):
                    offen.remove(m)
                    gruppe.append(m)
                    rand.append(m)
        gruppen.append(sorted(gruppe))
    koerper = []
    for g in gruppen:
        dreiecke = [d for k in g for d in alle[k][1]]
        ids = sorted({v for d in dreiecke for v in d})
        massen = [schwerpunkt(ecken, alle[k][1]) for k in g]
        koerper.append({"teile": g, "dreiecke": dreiecke, "baum": baum(ecken, dreiecke),
                        "huelle": huelle([ecken[v] for v in ids]),
                        "proben": proben(ecken, (ids, dreiecke)),
                        "s": sum((s * v for v, s in massen), Vector()) / sum(v for v, _ in massen),
                        "boden": [ecken[v] for v in ids if ecken[v].y <= kontakt]})
    aus = []
    for i, a in enumerate(koerper):
        andere = [b for j, b in enumerate(koerper) if j != i]
        punkte = list(a["boden"])
        for b in andere:
            punkte += beruehrpunkte(ecken, a, b, kontakt + 0.003)
        s = a["s"]
        if not punkte:
            aus.append((a["teile"], s, "nichts traegt es"))
            continue
        d = abstand((s.x, s.z), umriss([(p.x, p.z) for p in punkte]))
        if d > spiel:
            aus.append((a["teile"], s, "Schwerpunkt %.3f m neben der Auflage" % d))
        elif not a["boden"] and min(p.y for p in punkte) < s.y - 0.01:         # haengen darf, was von oben gehalten ist
            g = luft_darunter(a, andere, s)
            if g > luft:
                aus.append((a["teile"], s, "%.3f m Luft unter dem Schwerpunkt" % g))
    return aus


def messen(ecken, alle, zone, kontakt, heil=None, spiel=0.12, luft=0.30):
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
    ohne = stuetzen(ecken, alle, heil, kontakt, spiel, luft)
    if ohne:
        fehler.append("Stuetze")
    return {"teile": len(alle), "am_boden": am_boden, "schwebend": schwebend, "unten": h[1][0], "hoehe": h[1][1],
            "ohne": ohne,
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


def auf_die_spitze(ecken, alle):
    """Ein liegendes Teil (das breiteste) so verschieben, dass nur sein Ende auf dem hoechsten Punkt der anderen liegt:
    es beruehrt, aber sein Schwerpunkt haengt in der Luft."""
    h_alles = huelle(ecken)
    breite = lambda t: huelle([ecken[v] for v in t[0]])[0]
    unten = [t for t in alle if max(ecken[v].y for v in t[0]) < h_alles[1][1] / 2] or alle
    teil = max(unten, key=lambda t: breite(t)[1] - breite(t)[0])
    spitze = ecken[max((v for t in alle if t is not teil for v in t[0]), key=lambda v: ecken[v].y)]
    seite = max if spitze.x > 0 else min
    ende = seite(teil[0], key=lambda v: (ecken[v].x, -ecken[v].y))
    weg = spitze - ecken[ende] - Vector((0, 0.002, 0))
    return teil, verschoben(ecken, teil, weg)


def gegenprobe(name, ecken, alle, zone, kontakt, heil=None, spiel=0.12, luft=0.30):
    """Verstellt Teile und verlangt, dass die passende Pruefung anschlaegt."""
    y_min = lambda t: min(ecken[v].y for v in t[0])
    oben = max(alle, key=y_min)
    faelle = (("hochgehoben 0,30 m", "Auflage", verschoben(ecken, oben, (0, 0.30, 0))),
              ("0,05 m hinausgeschoben", "Zone",
               verschoben(ecken, oben, (zone[0][1] + 0.05 - max(ecken[v].x for v in oben[0]), 0, 0))),
              ("0,05 m versenkt", "Boden", verschoben(ecken, min(alle, key=y_min), (0, -0.05, 0))))
    teil, gekippt = auf_die_spitze(ecken, alle)
    faelle += (("nur mit dem Ende aufgelegt", "Stuetze", gekippt),)
    gut = True
    for wie, soll, e in faelle:
        m = messen(e, alle, zone, kontakt, heil, spiel, luft)
        erkannt = soll in m["fehler"]
        if soll == "Stuetze":
            erkannt = any(alle.index(teil) in g for g, _, _ in m["ohne"])
        gut = gut and erkannt
        print("GEGENPROBE %-10s Teil %-27s erwartet %-8s gemeldet %s -> %s" % (
            name, wie, soll, "+".join(m["fehler"]) or "nichts", "erkannt" if erkannt else "NICHT ERKANNT"))
    return gut


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    wert = lambda name, sonst=None: argv[argv.index(name) + 1] if name in argv else sonst
    heil, kaputt = wert("--heil"), wert("--kaputt")
    anhang, kontakt = wert("--anhang", "_zerbrochen"), float(wert("--kontakt", 0.005))
    spiel, luft = float(wert("--stuetze-spiel", 0.12)), float(wert("--luft", 0.30))
    pfade = sorted(glob.glob(os.path.join(kaputt, "*" + anhang + ".glb")))
    gut = bool(pfade)
    for pfad in pfade:
        name = os.path.basename(pfad)[:-len(anhang + ".glb")]
        h_ecken, h_dreiecke = lade(os.path.join(heil, name + ".glb"))
        zone = huelle(h_ecken)
        vorlage = (h_ecken, teile(h_ecken, h_dreiecke))
        ecken, dreiecke = lade(pfad)
        alle = teile(ecken, dreiecke)
        m = messen(ecken, alle, zone, kontakt, vorlage, spiel, luft)
        print("MESSUNG " + zeile(name, m, zone))
        if "--teile" in argv:
            auflisten(ecken, alle, kontakt)
        for k, y in m["schwebend"]:
            h = huelle([ecken[v] for v in alle[k][0]])
            print("  schwebt: Teil %d, tiefster Punkt %.3f m, x %.2f..%.2f z %.2f..%.2f" % (k, y, *h[0], *h[2]))
        for g, sp, warum in m["ohne"]:
            h = huelle([ecken[v] for k in g for v in alle[k][0]])
            print("  ohne Stuetze: Teile %s, x %.2f..%.2f y %.2f..%.2f z %.2f..%.2f: %s" % (g, *h[0], *h[1], *h[2], warum))
        gut = gut and not m["fehler"]
        if "--gegenprobe" in argv:
            gut = gegenprobe(name, ecken, alle, zone, kontakt, vorlage, spiel, luft) and gut
    print("ERGEBNIS OK" if gut else "ERGEBNIS FEHLER")
    sys.exit(0 if gut else 1)


if __name__ == "__main__":
    main()
