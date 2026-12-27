"""Kohlebecken der Effekt-Probe, Runde 2 (#1524): Kohlen, die aufliegen, und die Glut-Texturen dazu.

Aufruf: blender --background --python kohlen.py -- --quelle <Ordner mit dem Stand 59d0be7f> --aus <Ordner>
Schale und Gestell sind die Funktion kohlebecken() aus Props-Paket 2, Runde 2 (#1465), unveraendert. Ersetzt wird nur die
Gruppe "coals": ein Glutbett in der Schale und Brocken, die von oben herabgelassen werden, bis sie auf Bett, Schale oder
einem anderen Brocken aufsetzen, und dann ein Stueck einsinken. Schreibt kohlebecken.glb/.png, glut_a_00..15.png,
punkte.txt (Fuesse der Flammen, Startpunkte der Funken) und stats.json.
"""
import importlib.util
import json
import math
import os
import random
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

HIER = os.path.dirname(os.path.abspath(__file__))
sys.dont_write_bytecode = True
sys.path.insert(0, HIER)
import glut  # noqa: E402

PPM_KOHLE = 1.5            # die Kohlen bekommen 96 px/m statt 64 (Regel 36: Requisit hoechstens 128)
# (Winkel Grad, Abstand zur Mitte, Radius) in der Reihenfolge, in der sie aufgelegt werden: aussen, innen, obenauf
ORTE = ((8, 0.275, 0.074), (59, 0.285, 0.088), (112, 0.270, 0.064), (160, 0.280, 0.084), (212, 0.270, 0.072),
        (262, 0.285, 0.090), (316, 0.275, 0.068),
        (30, 0.135, 0.082), (125, 0.150, 0.094), (222, 0.140, 0.078), (318, 0.125, 0.090),
        (75, 0.045, 0.072), (255, 0.075, 0.056))
# Flammen: in einer Luecke in der Naehe dieser Stelle (Orte der Fassung A aus Runde 1)
FLAMMEN = ((-0.09, 0.12), (0.11, 0.00), (-0.01, -0.12))
SINKEN = 0.30              # so viel des Radius sinkt ein Brocken nach dem ersten Beruehren ein


def lade(quelle):
    pfad = os.path.join(quelle, "design", "proben", "grafik", "props-paket2-1465", "runde2", "props.py")
    spec = importlib.util.spec_from_file_location("props1465r2", pfad)
    modul = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(modul)
    return modul


def dreiecke(flaechen):
    aus = []
    for f in flaechen:
        p = f["pts"]
        aus += [(p[0], p[i], p[i + 1]) for i in range(1, len(p) - 1)]
    return aus


def baum(tris):
    ecken = [p for t in tris for p in t]
    return BVHTree.FromPolygons(ecken, [(3 * i, 3 * i + 1, 3 * i + 2) for i in range(len(tris))])


def proben(tris, schritt=0.010):
    """Punkte auf den Dreiecken, etwa alle `schritt` Meter."""
    aus = []
    for a, b, c in tris:
        n = max(2, int(math.ceil(max((b - a).length, (c - a).length, (c - b).length) / schritt)))
        for i in range(n + 1):
            for j in range(n + 1 - i):
                aus.append(a + (b - a) * (i / n) + (c - a) * (j / n))
    return aus


def brocken(netz, F, r, m, ecken, rnd, daten):
    """Eckiger Kohlebrocken: zwei verdrehte, verbeulte Ringe mit Deckeln."""
    ringe = []
    dreh = rnd.uniform(0.0, 0.6)
    for y, breite, versatz in ((-0.46, 0.90, 0.0), (0.46, 0.64, dreh)):
        ring = []
        for i in range(ecken):
            a = 2 * math.pi * i / ecken + versatz + rnd.uniform(-0.36, 0.36)
            f = breite * rnd.uniform(0.68, 1.34)
            ring.append((r * f * math.cos(a), r * (y + rnd.uniform(-0.24, 0.24)), r * f * rnd.uniform(0.75, 1.0) * math.sin(a)))
        ringe.append(ring)
    F.loft(netz, ringe, "brocken", F.neu("kohle"), m=m, daten=daten)


def kohlen_legen(netz, F, lage):
    """Ersetzt die Gruppe "coals"; liefert je Brocken (Mitte, Radius)."""
    netz.flaechen = [f for f in netz.flaechen if f["node"] != "coals"]
    netz.gruppe("coals", (0.0, 0.93, 0.0))
    schale = [f for f in netz.flaechen if f["node"] == "bowl"]
    rnd = random.Random(1524)
    anfang = len(netz.flaechen)
    ringe = []
    for r, y in ((0.382, 1.030), (0.24, 1.078)):
        ringe.append([(r * f * math.cos(2 * math.pi * i / 8), y + rnd.uniform(-0.010, 0.010),
                       r * f * math.sin(2 * math.pi * i / 8))
                      for i, f in enumerate([rnd.uniform(0.97, 1.03) for _ in range(8)])])
    F.loft(netz, ringe, "glut", "glut", spitze=(0.02, 1.105, -0.01), unten_flach=("Tiefe", 0), daten=-1)

    mitten = []
    for k, (winkel, abstand, r) in enumerate(ORTE):
        x = abstand * math.cos(math.radians(winkel)) + rnd.uniform(-0.012, 0.012)
        z = abstand * math.sin(math.radians(winkel)) + rnd.uniform(-0.012, 0.012)
        vorher = len(netz.flaechen)
        m = lage(x, 1.8, z, gier=rnd.uniform(0, 90), nick=rnd.uniform(-20, 20), roll=rnd.uniform(-20, 20))
        brocken(netz, F, r, m, 5 if r > 0.080 else 4, rnd, k)
        neu = netz.flaechen[vorher:]
        unterlage = dreiecke(schale + netz.flaechen[anfang:vorher])
        eigen = dreiecke(neu)
        oben, unten = baum(unterlage), baum(eigen)
        spalt = min(h[3] for h in (oben.ray_cast(p, Vector((0, -1, 0))) for p in proben(eigen)) if h[0] is not None)
        nah = [p for p in proben(unterlage) if math.hypot(p.x - x, p.z - z) < 1.6 * r]
        for p in nah:
            h = unten.ray_cast(p, Vector((0, 1, 0)))
            if h[0] is not None:
                spalt = min(spalt, h[3])
        fall = Vector((0, spalt + SINKEN * r, 0))
        for f in neu:
            f["pts"] = [p - fall for p in f["pts"]]
        ys = [p.y for f in neu for p in f["pts"]]
        mitten.append(((x, (min(ys) + max(ys)) / 2, z), r))
    for f in netz.flaechen[anfang:]:
        f["uv"] = [(u * PPM_KOHLE, v * PPM_KOHLE) for u, v in f["uv"]]
    return mitten


class Umgebung:
    """Punktwolke aller Koerper, an denen eine Ritze entstehen kann: Bett (-1), Brocken (0..), Innenwand der Schale (-2)."""

    def __init__(self, netz):
        punkte, ids = [], []
        for f in netz.flaechen:
            if f["node"] == "coals" and f["tag"] in ("glut", "brocken"):
                k = int(f["daten"])
            elif f["node"] == "bowl" and f["tag"] == "innen":
                k = -2
            else:
                continue
            p = proben(dreiecke([f]), 0.008)
            punkte += [tuple(q) for q in p]
            ids += [k] * len(p)
        self.punkte, self.ids = np.array(punkte), np.array(ids)


def stufen_fuer(ort, normal, ids, mitten, umgebung, bild, nah=None):
    ids = ids.astype(int)
    nahe, zahl = nah if nah is not None else glut.neighbours(ort, ids, umgebung.punkte, umgebung.ids)
    mitte_y = np.array([mitten[i][0][1] if i >= 0 else 0.0 for i in ids])
    return glut.steps(ort, normal, ids, mitte_y, nahe, zahl, bild), (nahe, zahl)


def schlitze(x, y, z):
    """Die Glutschlitze der Schale wie in schale_maler (#1465): (Schlitz, Kern)."""
    rippe = np.mod(np.arctan2(z, x) - math.radians(-90), math.radians(36))
    mitte = np.abs(rippe - math.radians(18))
    schlitz = (np.hypot(x, z) > 0.2) & (y < 0.975) & (mitte < math.radians(5.5)) & (y > 0.825) & (y < 0.940)
    return schlitz, schlitz & (mitte < math.radians(2.8)) & (y > 0.840) & (y < 0.915)


def schlitz_stufen(x, y, z, bild):
    schlitz, kern = schlitze(x, y, z)
    sektor = np.floor((np.arctan2(z, x) + math.pi / 2) / (math.pi / 5)).astype(int) % 10
    w = 2 * math.pi * bild / glut.FRAMES
    flackern = 0.6 * np.sin(w * 2 + 1.7 * sektor) + 0.4 * np.sin(w * 3 + 4.1 * sektor)
    stufe = np.where(kern, 8, 6) + np.rint(flackern).astype(int)        # Glut G1 bis G6
    return schlitz, np.clip(stufe, 5, 10)


def bauen(R2, aus):
    PB, F, lage = R2.PB, R2.F, R2.lage
    netz, maler = R2.kohlebecken()
    mitten = kohlen_legen(netz, F, lage)
    umgebung = Umgebung(netz)
    palette = dict(R2.PALETTE)
    palette["Glut"] = [list(c) for c in glut.RAMP]

    def kohle(t):
        ort = np.stack([t.x, t.y, t.z], 1)
        normal = np.stack([t.nx, t.ny, t.nz], 1)
        stufe, _ = stufen_fuer(ort, normal, t.daten, mitten, umgebung, 0)
        t.setzen(None, "Glut", stufe)

    schale_alt = maler["schale"]

    def schale(t):
        schale_alt(t)
        schlitz, stufe = schlitz_stufen(t.x, t.y, t.z, 0)
        t.setzen(schlitz, "Glut", stufe)

    maler = dict(maler, glut=kohle, brocken=kohle, schale=schale,
                 innen=lambda t: t.setzen(None, "Glut", np.where(t.y > 1.0, 5, 4)))
    z = PB.bauen(netz, "kohlebecken", palette, maler, aus, max_farben=48, leuchtend=("glut", "brocken"))
    return netz, mitten, umgebung, z


def texturen(R2, netz, mitten, umgebung, aus):
    """16 Bilder: die Kohle-Texel und die Schlitze neu gefaerbt, alles andere wie in kohlebecken.png."""
    PB, TB = R2.PB, R2.PB.TB
    probe = bpy.data.collections.new("normalen")
    bpy.context.scene.collection.children.link(probe)
    paare, normalen = PB.netz_objekte(netz, probe)
    for ob, bm in paare:
        bm.free()
    felder, info, lage_, W, H, _ = PB.atlas_legen(netz, 64.0)
    d, tag, belegt, _, _ = PB._raster(netz, felder, info, lage_, W, H, normalen)
    bild = bpy.data.images.load(os.path.join(aus, "kohlebecken.png"))
    assert tuple(bild.size) == (W, H), (tuple(bild.size), W, H)
    flach = np.empty(W * H * 4, np.float32)
    bild.pixels.foreach_get(flach)
    grund = np.rint(flach.reshape(H, W, 4)[..., :3] * 255.0)               # Zeile 0 unten
    kohle = np.nonzero(belegt & np.isin(tag.astype(str), ["glut", "brocken"]))[0]
    wand = np.nonzero(belegt & (tag == "schale"))[0]
    ort = np.stack([d["x"][kohle], d["y"][kohle], d["z"][kohle]], 1)
    normal = np.stack([d["nx"][kohle], d["ny"][kohle], d["nz"][kohle]], 1)
    rampe = np.array(glut.RAMP, float)
    nah, anteile = None, []
    for k in range(glut.FRAMES):
        stufe, nah = stufen_fuer(ort, normal, d["daten"][kohle], mitten, umgebung, k, nah)
        rgb = grund.reshape(-1, 3).copy()
        rgb[kohle] = rampe[stufe]
        schlitz, s = schlitz_stufen(d["x"][wand], d["y"][wand], d["z"][wand], k)
        rgb[wand[schlitz]] = rampe[s[schlitz]]
        fertig = TB.ausbluten(rgb.reshape(H, W, 3), belegt.reshape(H, W), schritte=2)
        leer = fertig.sum(2) == 0
        fertig[leer] = R2.PALETTE["Tiefe"][0]
        TB.bild_speichern(fertig, os.path.join(aus, "glut_a_%02d.png" % k), "glut%02d" % k)
        glueht = stufe >= len(glut.CRUST)
        anteile.append((float((~glueht).mean()), float((stufe >= len(glut.CRUST) + 5).mean())))
    dunkel = [a for a, _ in anteile]
    kern = [b for _, b in anteile]
    return dict(atlas=[W, H], kohle_texel=int(len(kohle)),
                anteil_dunkel=[round(min(dunkel), 3), round(max(dunkel), 3)],
                anteil_glut5_und_6=[round(min(kern), 3), round(max(kern), 3)])


def punkte(netz, aus):
    """Flammenfuesse in Luecken (oberste Flaeche von oben gesehen ist das Bett) und Funken-Starts auf sichtbarer Glut."""
    kohlen = [f for f in netz.flaechen if f["node"] == "coals"]
    alle = baum(dreiecke(kohlen))
    nur_bett = baum(dreiecke([f for f in kohlen if f["tag"] == "glut"]))

    def oben(x, z):
        h = alle.ray_cast(Vector((x, 2.0, z)), Vector((0, -1, 0)))
        b = nur_bett.ray_cast(Vector((x, 2.0, z)), Vector((0, -1, 0)))
        if h[0] is None or b[0] is None:
            return None, False
        return h[0].y, abs(h[0].y - b[0].y) < 0.004

    zeilen = []
    for fx, fz in FLAMMEN:
        kandidaten = []
        for i in range(-9, 10):
            for j in range(-9, 10):
                x, z = fx + i * 0.01, fz + j * 0.01
                y, frei = oben(x, z)
                if frei:
                    kandidaten.append((math.hypot(i, j), x, y, z))
        _, x, y, z = min(kandidaten)
        zeilen.append("flame %.3f %.3f %.3f" % (x, y - 0.012, z))
    rnd = random.Random(77)
    funken = []
    while len(funken) < 16:
        a, r = rnd.uniform(0, 2 * math.pi), 0.24 * math.sqrt(rnd.random())
        x, z = r * math.cos(a), r * math.sin(a)
        y, frei = oben(x, z)
        if frei:
            funken.append("spark %.3f %.3f %.3f" % (x, y, z))
    with open(os.path.join(aus, "punkte.txt"), "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(zeilen + funken) + "\n")
    return zeilen


def main():
    argv = sys.argv[sys.argv.index("--") + 1:]
    quelle, aus = argv[argv.index("--quelle") + 1], argv[argv.index("--aus") + 1]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    R2 = lade(quelle)
    netz, mitten, umgebung, z = bauen(R2, aus)
    stats = dict(dreiecke=z["dreiecke"], knoten=z["knoten"], ppm=round(z["ppm"], 1), farben=z["farben"],
                 masse=z["masse"], brocken=len(mitten))
    stats.update(texturen(R2, netz, mitten, umgebung, aus))
    stats["flammen"] = punkte(netz, aus)
    with open(os.path.join(aus, "stats.json"), "w", encoding="utf-8", newline="\n") as f:
        json.dump(stats, f, indent=1)
        f.write("\n")
    print("STATS " + json.dumps(stats))


if __name__ == "__main__":
    main()
