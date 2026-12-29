"""Bausteine fuer Modell-Kacheln mit echter Tiefe (Issue #1517): Wand- und Bodenstuecke, die eine Flaeche der Zelle
ersetzen und in die Wand bzw. den Boden hinein gehen. Blender noetig (bpy), baut auf prop_bausteine auf.

Ablauf je Stueck:
    k = Kachel()
    k.platte("wand", (a0, b0, a1, b1), [Tasche(...), ...])     geschlossene Platte mit Taschen
    k.quader(...), prop_formen.knochen(k, ...)                 Beiwerk, jeweils eigene geschlossene Koerper
    bauen(k, "name", palette, maler, ordner, wand="catacomb_wall_f.png")

Koordinaten wie im Spiel: x seitlich, y oben, z vorn, Meter.
  Wandstueck:  Wandflaeche z = 0, y = 0 Boden, x = 0 Mitte der Zellwand (die Zelle reicht von -1 bis 1). a = x, b = y.
  Bodenstueck: Boden y = 0, x/z = 0 Mitte des Ausschnitts, a = x, b = -z, Tiefe nach unten.

Naht: Die Vorderflaeche eines Wandstuecks ist Texel fuer Texel die Wandkachel in Weltphase (64 Pixel je Meter, die Zelle
beginnt auf geraden Metern) und bekommt keine Schattierung, die bis an den Rand reicht (kein Deckenlicht, kein Schmutz am
Boden, Verdeckung und Schlagschatten erst ab RAND vom Aussenrand). Der Atlas wird nie verkleinert gepackt (immer 64
px/m), sonst staenden die Fugen am Rand versetzt. Wandvariante = Parameter: dieselbe Geometrie je Wandtextur neu bauen
(wie cracked_wall.py und wall_niche_deep.py).
"""
import math
import os

import numpy as np
from mathutils import Vector
from mathutils.geometry import tessellate_polygon

import bpy

import prop_bausteine as PB
import psx
import textur_bausteine as TB

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
PX = 1 / 64.0
RAND = 3 * PX                       # so nah am Aussenrand bleibt die Vorderflaeche exakt die Wand
GROESSEN = ((64, 64), (128, 64), (128, 128), (256, 128), (256, 256), (256, 512))


class Tasche:
    """Eine Vertiefung. rand: Umriss [(a, b)] gegen den Uhrzeigersinn. Beginnt und endet er auf der Unterkante der
    Platte (b == b0), ist er eine Einkerbung bis zum Boden; liegen Anfang und Ende auf der Oberkante (b == b1), ist er
    nach oben offen (fuer Stuecke, die im Modul darueber weitergehen). tiefe in Metern. laib: Tag der Laibung, grund: Tag der
    Rueckwand."""

    def __init__(self, rand, tiefe, laib="laib", grund="grund"):
        self.rand, self.tiefe, self.laib, self.grund = [tuple(map(float, p)) for p in rand], tiefe, laib, grund


def rechteck(a0, b0, a1, b1):
    return [(a0, b0), (a1, b0), (a1, b1), (a0, b1)]


class Kachel(PB.Netz):
    def __init__(self):
        super().__init__()
        self.ebene = "wand"
        self.aussen = None
        self.taschen = []

    def punkt(self, a, b, d):
        return (a, b, -d) if self.ebene == "wand" else (a, -d, -b)

    def _vieleck(self, k, loop, d, tag, feld, loecher=()):
        """Ebenes (auch nicht konvexes) Vieleck in der Tiefe d, in Dreiecke zerlegt."""
        ringe = [loop] + list(loecher)
        punkte = [p for r in ringe for p in r]
        for t in tessellate_polygon([[Vector((a, b, 0.0)) for a, b in r] for r in ringe]):
            ecken = [punkte[i] for i in t]
            (ax, ay), (bx, by), (cx, cy) = ecken
            if abs((bx - ax) * (cy - ay) - (by - ay) * (cx - ax)) < 1e-9:
                continue
            self.flaeche(k, [self.punkt(a, b, d) for a, b in ecken], tag, feld, ecken)

    def platte(self, ebene, aussen, taschen, front_tag="wand", laenge_extra=1.0 / 16.0, seite=("Stein", 2)):
        """Geschlossene Platte: Vorderflaeche (Loch je Tasche), Laibungen, Rueckwaende, Aussenseiten, Rueckseite."""
        self.ebene, self.aussen, self.taschen = ebene, aussen, taschen
        a0, b0, a1, b1 = aussen
        T = max((t.tiefe for t in taschen), default=0.0) + laenge_extra
        k = self.neu()
        kerben = sorted((t for t in taschen if abs(t.rand[0][1] - b0) < 1e-9 and abs(t.rand[-1][1] - b0) < 1e-9),
                        key=lambda t: t.rand[0][0])
        oben = sorted((t for t in taschen if t not in kerben and abs(t.rand[0][1] - b1) < 1e-9
                       and abs(t.rand[-1][1] - b1) < 1e-9), key=lambda t: -t.rand[0][0])     # von rechts nach links
        offen = kerben + oben
        loecher = [t for t in taschen if t not in offen]
        # Kerben laufen im Umriss gegen den Uhrzeigersinn: rechter Fuss zuerst, oben herum, linker Fuss zuletzt
        kerbform = []
        for t in kerben:
            r = t.rand
            if r[0][0] < r[-1][0]:
                r = r[::-1]
            kerbform.append((t, r))                               # r: rechts unten ... links unten
        umriss = [(a0, b0)]
        for t, r in kerbform:
            umriss.extend(r[::-1])                                # links unten ... rechts unten
        kerbform_oben = [(t, t.rand if t.rand[0][0] > t.rand[-1][0] else t.rand[::-1]) for t in oben]   # r: rechts ... links
        umriss += [(a1, b0), (a1, b1)]
        for t, r in kerbform_oben:
            umriss.extend(r)
        umriss += [(a0, b1)]
        self._vieleck(k, umriss, 0.0, front_tag, "front", [t.rand for t in loecher])
        for t in taschen:
            r = t.rand
            kante = len(r) - 1 if t in offen else len(r)
            s = 0.0
            for i in range(kante):
                p, q = r[i], r[(i + 1) % len(r)]
                ds = math.hypot(q[0] - p[0], q[1] - p[1])
                pts = [self.punkt(*p, 0.0), self.punkt(*q, 0.0), self.punkt(*q, t.tiefe), self.punkt(*p, t.tiefe)]
                self.flaeche(k, pts, t.laib, "laib%d_%d_%d" % (k, self.taschen.index(t), i),
                             [(s, 0.0), (s + ds, 0.0), (s + ds, t.tiefe), (s, t.tiefe)], daten=self.taschen.index(t))
                s += ds
            self._vieleck_tasche(k, t)
        if abs(b0) < 1e-9:
            for t, r in kerbform:                                 # hinter der Wandflucht liegt kein Boden des Levels
                self.sohle(t, r[-1][0], r[0][0], seite)
        # Aussenseiten (die Oberkante gesondert, wenn dort Taschen offen sind)
        kanten = [((a1, b0), (a1, b1)), ((a0, b1), (a0, b0))]
        if not oben:
            kanten.insert(1, ((a1, b1), (a0, b1)))
        for p, q in kanten:
            self.flaeche(k, [self.punkt(*p, 0.0), self.punkt(*q, 0.0), self.punkt(*q, T), self.punkt(*p, T)],
                         "verdeckt", PB.flach(*seite))
        # Unterkante (auf dem Boden): Vieleck in (a, Tiefe) um die Kerben herum
        unten = [(a0, 0.0)]
        for t, r in kerbform:
            rechts, links = r[0], r[-1]
            unten += [(links[0], 0.0), (links[0], t.tiefe), (rechts[0], t.tiefe), (rechts[0], 0.0)]
        unten += [(a1, 0.0), (a1, T), (a0, T)]
        deckel = [(unten, b0)]
        if oben:                                                   # Oberseite um die offenen Taschen herum
            o = [(a0, 0.0)]
            for t, r in kerbform_oben[::-1]:                       # von links nach rechts
                rechts, links = r[0], r[-1]
                o += [(links[0], 0.0), (links[0], t.tiefe), (rechts[0], t.tiefe), (rechts[0], 0.0)]
            deckel.append((o + [(a1, 0.0), (a1, T), (a0, T)], b1))
        for punkte, bk in deckel:
            for tri in tessellate_polygon([[Vector((a, d, 0.0)) for a, d in punkte]]):
                ecken = [punkte[i] for i in tri]
                (ax, ay), (bx, by), (cx, cy) = ecken
                if abs((bx - ax) * (cy - ay) - (by - ay) * (cx - ax)) < 1e-9:
                    continue
                self.flaeche(k, [self.punkt(a, bk, d) for a, d in ecken], "verdeckt", PB.flach(*seite))
        self._vieleck(k, [(a0, b0), (a1, b0), (a1, b1), (a0, b1)], T, "verdeckt", "rueck%d" % k)
        # die Rueckseite bekommt kein eigenes Feld (nie zu sehen)
        for f in self.flaechen:
            if f["feld"] == ("feld", "rueck%d" % k):
                f["feld"] = PB.flach(*seite)
        return self

    def sohle(self, t, x0, x1, seite):
        """Boden einer Kerbe als eigener geschlossener Koerper: oben die Laibung in Hoehe 0, der Rest liegt darunter."""
        k = self.neu()
        e = {(i, j, n): self.punkt((x0, x1)[i], (-1.0 / 16.0, 0.0)[j], (0.0, t.tiefe)[n])
             for i in (0, 1) for j in (0, 1) for n in (0, 1)}
        self.flaeche(k, [e[0, 1, 0], e[1, 1, 0], e[1, 1, 1], e[0, 1, 1]], t.laib, "sohle%d" % k,
                     [(0.0, 0.0), (x1 - x0, 0.0), (x1 - x0, t.tiefe), (0.0, t.tiefe)], daten=self.taschen.index(t))
        for ecken in ([(0, 0, 0), (1, 0, 0), (1, 0, 1), (0, 0, 1)], [(0, 0, 0), (1, 0, 0), (1, 1, 0), (0, 1, 0)],
                      [(0, 0, 1), (1, 0, 1), (1, 1, 1), (0, 1, 1)], [(0, 0, 0), (0, 0, 1), (0, 1, 1), (0, 1, 0)],
                      [(1, 0, 0), (1, 0, 1), (1, 1, 1), (1, 1, 0)]):
            self.flaeche(k, [e[i] for i in ecken], "verdeckt", PB.flach(*seite))

    def _vieleck_tasche(self, k, t):
        self._vieleck(k, t.rand, t.tiefe, t.grund, "grund%d_%d" % (k, self.taschen.index(t)))


# ================================================================================================== Wandtextur
def wandkachel(datei, stein):
    """Stein-Stufen der Wandtextur [64][64], Zeile 0 oben. Jede Farbe muss genau in der Reihe Stein liegen."""
    im = bpy.data.images.load(datei)
    w, h = im.size
    a = np.round(np.array(im.pixels[:], float).reshape(h, w, 4)[..., :3] * 255.0).astype(int)[::-1]
    bpy.data.images.remove(im)
    d = ((a[:, :, None, :] - np.array(stein, int)[None, None, :, :]) ** 2).sum(-1)
    assert d.min(-1).max() <= 3, "%s: Farbe ausserhalb der Reihe Stein" % datei
    return d.argmin(-1)


def maler_wand(kachel, versatz=1.0):
    """Vorderflaeche: die Wandkachel in Weltphase (a = x, b = y; die Zelle beginnt bei x = -versatz)."""
    def maler(t):
        spalte = np.floor((t.x + versatz) * 64.0 + 1e-6).astype(int) % 64
        zeile = 63 - np.floor(t.y * 64.0 + 1e-6).astype(int) % 64
        t.setzen(None, "Stein", kachel[zeile, spalte].astype(float))
    return maler


# ================================================================================================== Atlas und Licht
def _legen(netz):
    felder, info = PB._felder(netz)
    for W, H in GROESSEN:
        lage = PB._packen(info, 64.0, W, H)
        if lage:
            return felder, info, lage, W, H
    raise RuntimeError("Atlas passt nicht bei 64 px/m (groesstes Format %dx%d)" % GROESSEN[-1])


def _randabstand(P, aussen, ebene):
    a = P[:, 0]
    b = P[:, 1] if ebene == "wand" else -P[:, 2]
    a0, b0, a1, b1 = aussen
    seiten = np.minimum(np.minimum(a - a0, a1 - a), b1 - b)
    # bei Wandstuecken am Boden (b0 == 0) ist die Unterkante keine Naht
    return np.minimum(seiten, b - b0) if ebene != "wand" or b0 > 1e-9 else seiten


def malen(netz, maler, palette, normalen, schatten=True):
    felder, info, lage_, W, H = _legen(netz)
    d, tag, belegt, fest, uvpx = PB._raster(netz, felder, info, lage_, W, H, normalen)
    ids = np.nonzero(belegt)[0]
    N = np.stack([d["nx"], d["ny"], d["nz"]], 1)
    P = np.stack([d["x"], d["y"], d["z"]], 1)
    ao, sch = PB.schattierung(P[ids], N[ids], netz, boden=False)
    stufen = np.zeros(W * H)
    reihen = np.full(W * H, "", dtype=object)
    dm = dict(d, x=d["mx"], y=d["my"], z=d["mz"])
    for t in sorted(set(tag[ids])):
        tid = ids[tag[ids] == t]
        tx = PB.Texel(tid, dm)
        maler[t](tx)
        reihen[tid] = tx.reihe
        stufen[tid] = tx.stufe
    s = stufen[ids]
    ny = d["ny"][ids]
    if not schatten:                                                   # Vergleichsbild ohne gebackene Schattierung
        ao, sch, ny = np.full(len(ids), 0.09), np.zeros(len(ids)), np.zeros(len(ids))
    wand = tag[ids] == "wand"
    innen = _randabstand(P[ids], netz.aussen, netz.ebene) >= RAND
    occ = np.clip((ao - 0.09) / 0.42, 0, 1)
    sonst = ~wand
    s[sonst] += 0.6 * TB.verlauf(ny[sonst], 0.6, 0.95) - 0.9 * TB.verlauf(-ny[sonst], 0.4, 0.8)
    s[sonst] -= 2.4 * occ[sonst] + 1.0 * sch[sonst]
    # Vorderflaeche: nur ganze Stufen (keine Zwischenwerte, die am Rundungspunkt flimmern), nie am Aussenrand
    s[wand & innen] -= np.round(1.8 * occ[wand & innen] + 1.2 * sch[wand & innen])
    stufen[ids] = s
    rgb = np.zeros((W * H, 3))
    for j in ids:
        ramp = palette[reihen[j]]
        rgb[j] = ramp[int(min(len(ramp) - 1, max(0, math.floor(stufen[j] + 0.5))))]
    for j, (reihe, stufe) in fest.items():
        rgb[j] = palette[reihe][stufe]
        belegt[j] = True
    bild = TB.ausbluten(rgb.reshape(H, W, 3), belegt.reshape(H, W), schritte=2)
    bild[bild.sum(2) == 0] = palette["Tiefe"][0]
    uv = {i: [(x / W, y / H) for x, y in q] for i, q in uvpx.items()}
    return bild, uv, (W, H)


def anstrich(netz, name, palette, maler, ordner):
    """Nur das Bild <name>.png fuer dieselbe Geometrie auf einer anderen Wand (Issue #1543). Liefert die UVs; sie muessen
    denen von bauen() gleichen, sonst passt das Bild nicht auf das Modell."""
    sammlung = bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(sammlung)
    paare, normalen = PB.netz_objekte(netz, sammlung)
    bild, uv, _ = malen(netz, maler, palette, normalen)
    for _, bm in paare:
        bm.free()
    TB.bild_speichern(bild, os.path.join(ordner, name + ".png"), name)
    return uv


def bauen(netz, name, palette, maler, ordner, anker=None, schatten=True, versatz=(0, 0, 0)):
    """Objekte bauen, Atlas malen, <name>.png und <name>.glb schreiben. anker: {Name: (x, y, z)} leere Knoten
    (z. B. Ansatzpunkt fuer einen Effekt). versatz schiebt das fertige Stueck gegen seinen Ursprung, ohne dass sich die
    Bemalung aendert. Liefert Kennzahlen."""
    sammlung = bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(sammlung)
    paare, normalen = PB.netz_objekte(netz, sammlung)
    bild, uv, groesse = malen(netz, maler, palette, normalen, schatten)
    netz.uv = uv
    os.makedirs(ordner, exist_ok=True)
    img = TB.bild_speichern(bild, os.path.join(ordner, name + ".png"), name)
    mat = TB.atlas_material(name, img)
    objs = []
    for ob, bm in paare:
        me = ob.data
        uvl = me.uv_layers.new(name="UVMap")
        bm.faces.ensure_lookup_table()
        fid = bm.faces.layers.int["fid"]
        for poly, fc in zip(me.polygons, bm.faces):
            i = fc[fid]
            dp = netz.drehpunkte.get(netz.flaechen[i]["node"], Vector((0, 0, 0)))
            welt = [psx.G(p - dp) for p in netz.flaechen[i]["pts"]]
            for li in poly.loop_indices:
                co = me.vertices[me.loops[li].vertex_index].co
                k = min(range(len(welt)), key=lambda a: (welt[a] - co).length_squared)
                uvl.data[li].uv = uv[i][k]
        bm.free()
        me.materials.append(mat)
        me.shade_flat()                                                # Helligkeit je Flaeche wie die Wand selbst
        ob.location += psx.G(Vector(versatz))
        objs.append(ob)
    leere = []
    for aname, p in (anker or {}).items():
        e = bpy.data.objects.new(aname, None)
        e.location = psx.G(p)
        sammlung.objects.link(e)
        leere.append(e)
    bpy.context.view_layer.update()
    psx.export_glb(objs + leere, os.path.join(ordner, name + ".glb"))
    pts = np.array([tuple(p) for f in netz.flaechen for p in f["pts"]])
    lo, hi = pts.min(0), pts.max(0)
    return {"name": name, "atlas": list(groesse), "ppm": 64,
            "masse": [round(float(v), 3) for v in (hi - lo)], "min": [round(float(v), 3) for v in lo],
            "max": [round(float(v), 3) for v in hi],
            "dreiecke": sum(len(f["pts"]) - 2 for f in netz.flaechen),
            "farben": len(set(map(tuple, bild.reshape(-1, 3).astype(int).tolist()))),
            "ausschnitt": {"ebene": netz.ebene, "a0": netz.aussen[0], "b0": netz.aussen[1], "a1": netz.aussen[2],
                           "b1": netz.aussen[3]},
            "anker": {k: list(v) for k, v in (anker or {}).items()}}
