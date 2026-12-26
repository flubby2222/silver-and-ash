"""Bodenstuecke zu Gorms Halle, Runde 4 (#1585): flach (hoechstens 3 cm), alle unter 400 Dreiecken, liegen auf dem Boden auf.

  weg_1 .. weg_6      abgetretene Platten vom Tor (16, 2) zu Gorm (15, 25): heller, Fugen zugetreten, einzelne Risse
  boden_bruch(_b)     vor dem Einsturz: gesprungene, verkantete Platten ueber dunkler Erde
  pfuetze_*, boden_nass(_b)   Wasser: in der Mitte unter zwei tropfenden Schlusssteinen (liegt auf dem Weg, 7 mm), am Einsturz,
                      am steinernen Abfluss und unter dem Wasserlauf bei z 5
  schlussstein_nass   feuchte Haut ueber dem Schlussstein, von dem es tropft
  boden_grab(_b)      Grabplatte, Kopf nach -x: ein lesbares Kreuz / glatt getreten und gesprungen
  boden_splitter      Steinsplitter und zwei Knochensplitter
  boden_stroh         loses, zertretenes Stroh

Die Platten der Textur catacomb_floor_d liegen im Halbmeter-Raster. Jedes Stueck endet mitten in einer Fuge und gehoert auf
Boden D; dann stimmt der Anschluss auch, wenn die Vorlage gedreht oder gespiegelt wird.

Aufruf aus der Wurzel des Repositorys (Namen nach -- sind wahlfrei):
    blender -b -t 2 --python-exit-code 1 --python design/proben/grafik/bossraum-1585/boden_bauen.py -- [name ...]
"""
import importlib.util
import json
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Vector

HIER = os.path.dirname(os.path.abspath(__file__))
sys.dont_write_bytecode = True
_spec = importlib.util.spec_from_file_location("stuecke", os.path.join(HIER, "stuecke_bauen.py"))
ST = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(ST)
KB, PB, PF, PM, W, PROPS = ST.KB, ST.PB, ST.PF, ST.PM, ST.W, ST.PROPS
PALETTE = dict(PROPS.PALETTE, Stein=[tuple(c) for c in ST.PALETTE["Stein"]])
with open(os.path.join(ST.WURZEL, "assets", "palette", "hauptpalette.json"), encoding="utf-8") as _f:
    PALETTE["Eisen"] = [tuple(c) for r in json.load(_f)["akzent"] if r["name"] == "Eisen" for c in r["farben"]]
PX, FUGE = 1 / 64, 2 / 64                                                  # FUGE: so weit bleibt ein Stueck von der Fugenmitte weg
FLACH = 0.004
STOLLEN = ("Stein", 6)
BODEN = None


def boden(x, z):
    """Stufe der Bodentextur D am Weltort, genau in ihrem Texelraster."""
    return BODEN[np.floor(z * 64 + 1e-6).astype(int) % 64, np.floor(x * 64 + 1e-6).astype(int) % 64].astype(float)


def r2(x, z, frequenz, seed):
    return PB.TB.rauschen3(np.stack([x + 7.3, np.zeros_like(x), z + 3.1], 1), frequenz, seed)


def fuge(x, z):
    """Abstand in Metern zur naechsten Fuge des Halbmeter-Rasters."""
    a, b = np.mod(x, 0.5), np.mod(z, 0.5)
    return np.minimum(np.minimum(a, 0.5 - a), np.minimum(b, 0.5 - b))


def riss(x, z, punkte, seed):
    """Abstand zu einer gezackten Linie durch die Punkte."""
    d = np.full(len(x), 9.0)
    zx, zz = x + 0.035 * r2(x, z, 9.0, seed), z + 0.035 * r2(x, z, 9.0, seed + 1)
    for (ax, az), (bx, bz) in zip(punkte, punkte[1:]):
        L = (bx - ax) ** 2 + (bz - az) ** 2
        t = np.clip(((zx - ax) * (bx - ax) + (zz - az) * (bz - az)) / L, 0, 1)
        d = np.minimum(d, np.hypot(zx - ax - t * (bx - ax), zz - az - t * (bz - az)))
    return d


def flicken(n, x0, z0, x1, z1, tag, hoch=FLACH):
    """Duenne Platte in Weltmassen um ihre Mitte (nur die Oberseite hat Textur)."""
    mx, mz = (x0 + x1) / 2, (z0 + z1) / 2
    n.quader((x1 - x0 - 2 * FUGE, hoch, z1 - z0 - 2 * FUGE), PB.lage(0, hoch / 2, 0), tag, tag, maser="z" if z1 - z0 > x1 - x0 else "x",
             verdeckt=("+x", "-x", "+z", "-z", "-y"), ersatz=STOLLEN)
    return mx, mz


# ----------------------------------------------------------------------------------------------------------------- der Weg
WEG = [(16.0, 1.0), (16.0, 7.0), (15.5, 14.0), (15.0, 22.0), (15.0, 27.0)]
RISSE = [[(15.05, 4.1), (15.5, 4.32), (16.02, 4.18)], [(16.5, 8.6), (16.8, 9.0), (16.75, 9.5)], [(14.5, 12.3), (15.0, 12.1), (15.3, 12.5)],
         [(15.5, 16.4), (15.9, 16.8), (16.5, 16.6)], [(14.05, 20.2), (14.4, 20.6), (15.0, 20.4), (15.4, 20.9)],
         [(14.6, 23.2), (15.1, 23.4), (15.4, 24.0)], [(15.6, 22.6), (16.0, 23.0)]]


def getreten(x, z):
    """0 .. 1: wie stark der Boden hier abgelaufen ist (Weltort)."""
    mitte = np.interp(z, [p[1] for p in WEG], [p[0] for p in WEG]) + 0.18 * np.sin(z * 0.9)
    d = np.abs(x - mitte) + 0.28 * r2(x, z, 1.3, 40) + 0.10 * r2(x, z, 5.0, 41)
    return np.clip((0.98 - d) / 0.55, 0, 1) * np.where(z > 21.5, np.clip((25.6 - z) / 2.0, 0, 1), 1.0)


def weg_stufe(x, z):
    """Stufe des abgetretenen Bodens am Weltort."""
    s, g = boden(x, z), getreten(x, z)
    f = fuge(x, z)
    platte = PM.zufall(np.floor(x * 2) * 7.0 + np.floor(z * 2) * 31.0)
    glatt = s + (1.1 + 0.9 * (platte - 0.3)) * (f > 0.045)               # blank getretene Flaeche, je Platte anders
    glatt = np.where((f > 0.045) & (glatt < 8.0), 8.0, glatt)             # Flecken sind weggelaufen
    glatt = np.where(f <= 0.045, np.maximum(s + 1.0, 5.6), glatt)         # Fugen voll Staub
    stark, mild = g > 0.62, (g > 0.2) & (g <= 0.62)
    s = np.where(stark, glatt, np.where(mild, np.round((s + glatt) / 2), s))
    for i, zug in enumerate(RISSE):
        d = riss(x, z, zug, 60 + i)
        s = np.where(d < 0.75 * PX, 3.6, np.where(d < 1.7 * PX, s + 0.9, s))
    return s


def weg_maler(mx, mz):
    def maler(t):
        t.setzen(None, "Stein", weg_stufe(t.x + mx, t.z + mz))
    return maler


def weg(i):
    n = PROPS.Netz()
    n.gruppe("body")
    x0 = 15.0 if i < 2 else (14.5 if i < 4 else 14.0)
    mx, mz = flicken(n, x0, 2 + 4 * i, x0 + 2, 6 + 4 * i, "weg")
    return n, {"weg": weg_maler(mx, mz)}


# ------------------------------------------------------------------------------------------------------ Bruch am Einsturz
def teilen(poly, p, r):
    """Vieleck an der Geraden durch p mit Richtung r in zwei Teile schneiden."""
    seite = [(q[0] - p[0]) * r[1] - (q[1] - p[1]) * r[0] for q in poly]
    a, b = [], []
    for i, q in enumerate(poly):
        j = (i + 1) % len(poly)
        (a if seite[i] >= 0 else b).append(q)
        if seite[i] * seite[j] < 0:
            t = seite[i] / (seite[i] - seite[j])
            s = (q[0] + t * (poly[j][0] - q[0]), q[1] + t * (poly[j][1] - q[1]))
            a.append(s)
            b.append(s)
    return [q for q in (a, b) if len(q) > 2]


def bruch(platten, seed):
    """platten: {(Spalte, Zeile): Zahl der Schnitte} im 4 x 4-Feld; die uebrigen Platten bleiben heil und eben."""
    rng = np.random.default_rng(seed)
    n = PROPS.Netz()
    n.gruppe("body")
    flicken(n, 0, 0, 2, 2, "grund", FLACH)
    neigung = {}
    for (sp, ze), schnitte in platten.items():
        x0, z0 = sp * 0.5 - 1, ze * 0.5 - 1
        teile = [[(x0, z0), (x0, z0 + 0.5), (x0 + 0.5, z0 + 0.5), (x0 + 0.5, z0)]]
        for c in range(schnitte):
            w = rng.uniform(0, math.pi) if c == 0 else w + rng.uniform(1.0, 1.9)
            p = (x0 + 0.25 + rng.uniform(-0.09, 0.09), z0 + 0.25 + rng.uniform(-0.09, 0.09))
            teile = teilen(teile[0], p, (math.cos(w), math.sin(w))) + teile[1:]
            teile.sort(key=lambda q: -len(q))
        for q in teile:
            c = np.mean(q, axis=0)
            gx, gz = rng.uniform(-0.05, 0.05, 2)
            gz -= 0.015
            rand = 0.022
            ecken = [c + (np.array(e) - c) * max(0.4, 1 - rand / max(0.05, np.linalg.norm(np.array(e) - c))) for e in q]
            hoehen = np.array([(e - c)[0] * gx + (e - c)[1] * gz for e in ecken])
            hoehen = np.clip(hoehen - hoehen.min() + rng.uniform(0.008, 0.013), 0, 0.028)
            k = n.neu()
            nr = len(neigung)
            neigung[nr] = (gx, gz)
            oben = [(e[0], h, e[1]) for e, h in zip(ecken, hoehen)]
            unten = [(e[0], 0.002, e[1]) for e in ecken]
            n.flaeche(k, oben, "scherbe", "s%d" % nr, [tuple(e) for e in ecken], nr)
            n.flaeche(k, unten[::-1], "scherbe", PB.flach("Stein", 3), None, nr)
            for i in range(len(q)):
                j = (i + 1) % len(q)
                n.flaeche(k, [oben[j], oben[i], unten[i], unten[j]], "scherbe", PB.flach("Stein", 6 if ecken[i][0] > ecken[j][0] else 4), None, nr)

    def grund(t):
        s = boden(t.x, t.z)
        los = np.isin(np.floor((t.x + 1) * 2) * 10 + np.floor((t.z + 1) * 2), [a * 10 + b for a, b in platten])
        t.setzen(None, "Stein", s)
        t.setzen(los, "Altholz", 1.6 + 0.9 * (r2(t.x, t.z, 11.0, 5) > 0.1))

    def scherbe(t):
        s = boden(t.x, t.z)
        gx = np.array([neigung[int(d)][0] for d in t.daten])
        gz = np.array([neigung[int(d)][1] for d in t.daten])
        s = np.maximum(s, 6.4) + np.clip((-gx * 0.6 - gz) * 26, -1.5, 1.3)
        s += 0.8 * (r2(t.x, t.z, 10.0, 21) > 0.4) - 0.9 * (r2(t.x, t.z, 8.0, 22) > 0.4)
        t.setzen(None, "Stein", s)
    return n, {"grund": grund, "scherbe": scherbe}


# --------------------------------------------------------------------------------------------------------------- Wasser
def gitter(t, x, z):
    """Steinerner Abfluss, 46 cm im Quadrat, um (x, z) = (0, 0)."""
    r = np.maximum(np.abs(x), np.abs(z))
    s = 7.0 + 0.8 * (r2(x, z, 9.0, 33) > 0.3) - 0.9 * (r2(x, z, 11.0, 34) > 0.35)
    s = np.where(r > 0.215, s + 1.2, s)
    s = np.where((r > 0.165) & (r < 0.18), s - 2.2, s)
    t.setzen(r < 0.235, "Stein", s)
    schlitz = (np.abs(z) < 0.135) & (np.mod(x + 0.15, 0.075) < 0.036) & (np.abs(x) < 0.15) & (np.abs(z) > 0.016)
    t.setzen(schlitz, "Tiefe", 0)


def wasser(x0, z0, x1, z1, flecken, seed, laeufe=(), abfluss=None, auf_weg=False, hoch=FLACH):
    """Pfuetze in Weltmassen. flecken: Ellipsen (x, z, Halbachse x, Halbachse z), laeufe: Rinnsale (x, z, x, z, halbe Breite).
    Nasser Stein mit ausgefranstem Rand, darin stehendes Wasser: dunkel und kuehl, Fugen scheinen durch, wenige Glanzstellen."""
    n = PROPS.Netz()
    n.gruppe("body")
    mx, mz = flicken(n, x0, z0, x1, z1, "wasser", hoch)

    def maler(t):
        x, z = t.x + mx, t.z + mz
        if auf_weg:
            i = np.clip(np.floor((z - 2) / 4), 0, 5)
            links = np.where(i < 2, 15.0, np.where(i < 4, 14.5, 14.0)) + FUGE
            s = np.where((x > links) & (x < links + 2 - 2 * FUGE), weg_stufe(x, z), boden(x, z))
        else:
            s = boden(x, z)
        f = fuge(x, z)
        e = np.full(t.n, 9.0)
        klein = np.full(t.n, 9.0)                                             # Spritzer: nur nasser Stein, kein stehendes Wasser
        for px, pz, a, b in flecken:
            ziel = klein if min(a, b) < 0.15 else e
            np.minimum(ziel, (np.hypot((x - px) / a, (z - pz) / b) - 1) * min(a, b), out=ziel)
        for ax, az, bx, bz, breite in laeufe:
            t01 = np.clip(((x - ax) * (bx - ax) + (z - az) * (bz - az)) / ((bx - ax) ** 2 + (bz - az) ** 2), 0, 1)
            e = np.minimum(e, np.hypot(x - ax - t01 * (bx - ax), z - az - t01 * (bz - az)) - breite)
        e = e + 0.13 * r2(x, z, 2.6, seed) + 0.05 * r2(x, z, 8.0, seed + 1) - 0.03 * (f < 0.045)
        frei = np.minimum(np.minimum(x - x0, 9.0 if x1 == 30 else x1 - x), np.minimum(z - z0, z1 - z)) - FUGE
        e = np.maximum(e, 0.17 - frei)
        nass, see = np.minimum(e, klein + 0.09) < 0.14, e < 0.0
        s = np.where(nass, s - 2.0 - 0.8 * (e < 0.06), s)
        t.setzen(None, "Stein", np.maximum(s, 2.0))
        mitte = np.clip(-e / 0.30, 0, 1)
        welle = r2(x * 0.42, z * 1.5, 3.4, seed + 2) + 0.35 * r2(x * 0.5, z * 1.6, 9.0, seed + 4) + 0.30 * mitte
        rang = np.zeros(t.n)                                                  # 0 .. 1: gleicher Anteil Spiegelung in jeder Pfuetze
        rang[see] = np.argsort(np.argsort(welle[see])) / max(1, see.sum())
        t.setzen(see, "Stein", np.where(f < 0.035, 1.0, np.where(e < -0.10, 2.0, 3.0)))      # der Stein scheint durch
        t.setzen(see & (e < -0.03) & (rang > 0.52), "Eisen", 1.0)
        t.setzen(see & (e < -0.03) & (rang > 0.68), "Eisen", 2.0)                              # Spiegelung: kuehl, nur in Baendern
        t.setzen(see & (e < -0.05) & (rang > 0.88), "Eisen", 3.0)
        saum = r2(x, z, 4.0, seed + 3)
        t.setzen((e < 0) & (e > -1.4 * PX) & (saum > -0.10), "Stein", 9.0 + 2.0 * (saum > 0.25))
        zeile, spalte = np.floor(z / PX), np.floor(x / PX)
        w = PM.zufall(zeile * 3.7 + np.floor((spalte + 5 * np.mod(zeile, 7)) / 6) * 11.3 + seed)
        strich = (e < -0.05) & (rang > 0.66) & (np.mod(zeile + (w > 0.5), 3) == 0) & (w > 0.74)
        t.setzen(strich, "Eisen", 4.0 + (w > 0.82) + (w > 0.91))
        print("Eisen-Anteil am Wasser: %.0f %%" % (100 * np.mean((t.reihe == "Eisen")[see])))
        if abfluss:
            gitter(t, x - abfluss[0], z - abfluss[1])
    return n, {"wasser": maler}


def schluss_nass():
    """Feuchter Schlussstein, eine duenne Haut ueber dem vorhandenen: von hier tropft es in die Pfuetze darunter."""
    bpy.ops.import_scene.gltf(filepath=os.path.join(ST.ZIEL, "schlussstein.glb"))
    obs = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    stein = np.array(PALETTE["Stein"], float)
    im = next(i for i in bpy.data.images if i.size[0] > 0)
    w, h = im.size
    a = np.array(im.pixels[:], float).reshape(h, w, 4)[..., :3] * 255.0
    stufe = ((a[:, :, None] - stein[None, None]) ** 2).sum(-1).argmin(-1)
    zz, xx = np.mgrid[0:h, 0:w] / 64.0
    r = r2(xx.ravel(), zz.ravel(), 3.0, 91).reshape(h, w) + 0.3 * r2(xx.ravel(), zz.ravel(), 9.0, 92).reshape(h, w)
    neu = np.where(r > -0.55, stufe - 4 - (r > 0.1), stufe)
    bild = stein[np.clip(neu, 1, 14)]
    img = PB.TB.bild_speichern(bild, os.path.join(ST.ZIEL, "schlussstein_nass.png"), "schlussstein_nass")
    mat = PB.TB.atlas_material("schlussstein_nass", img)
    tris = 0
    for o in obs:
        me = o.data
        mitte = sum((v.co for v in me.vertices), Vector()) / len(me.vertices)
        for v in me.vertices:
            v.co = mitte + (v.co - mitte) * 1.012
        me.materials.clear()
        me.materials.append(mat)
        tris += sum(len(p.vertices) - 2 for p in me.polygons)
    PB.psx.export_glb(obs, os.path.join(ST.ZIEL, "schlussstein_nass.glb"))
    print("Modell: schlussstein_nass %d Dreiecke, Atlas %s" % (tris, (w, h)))


# ------------------------------------------------------------------------------------------------------------- Grabplatten
def grab(kreuz, tritt, zug):
    """Liegende Platte 2 x 1 m mit Fase, Kopf bei -x."""
    n = PROPS.Netz()
    n.gruppe("body")
    k = n.neu()
    a, b, f, h = 1 - FUGE, 0.5 - FUGE, 0.022, 0.016
    u = [(-a, 0, -b), (-a, 0, b), (a, 0, b), (a, 0, -b)]
    o = [(-a + f, h, -b + f), (-a + f, h, b - f), (a - f, h, b - f), (a - f, h, -b + f)]
    n.flaeche(k, o, "grab", "grab", [(p[0], p[2]) for p in o])
    n.flaeche(k, u[::-1], "grab", PB.flach("Stein", 3))
    for i, stufe in enumerate((9, 5, 5, 10)):
        j = (i + 1) % 4
        n.flaeche(k, [o[j], o[i], u[i], u[j]], "grab", PB.flach("Stein", stufe))

    def maler(t):
        x, z = t.x, t.z
        g = np.clip(tritt * (0.55 + 0.6 * r2(x, z, 2.0, 71)), 0, 1)
        s = 8.7 + 0.8 * (r2(x, z, 6.0, 72) > 0.25) - 0.9 * (r2(x, z, 9.0, 73) > 0.38) - 0.8 * (r2(x, z, 2.6, 74) > 0.3)
        rx, rz = 0.90 - np.abs(x), 0.405 - np.abs(z)
        rand = np.minimum(rx, rz)
        tief = np.zeros(t.n)
        tief[np.abs(rand) < 0.9 * PX] = 2.6                                   # umlaufende Rille
        tief[np.abs(rand - 0.045) < 0.8 * PX] = 1.7
        if kreuz:
            stamm = (np.abs(z) < 0.045) & (x > -0.74) & (x < 0.12)
            arm = (np.abs(x + 0.47) < 0.045) & (np.abs(z) < 0.215)
            tief[stamm | arm] = 4.4
        for i, xz in enumerate((0.27, 0.39, 0.51)):                           # drei Zeilen, nicht lesbar
            spalte = np.floor((z + 1) / PX)
            tief[(np.abs(x - xz) < 1.6 * PX) & (np.abs(z) < (0.25, 0.27, 0.15)[i]) & (PM.zufall(spalte + 17.3 * i) > 0.38)
                 & (np.mod(spalte + 3 * i, 8) < 6)] = 2.4
        s -= tief * (1 - 0.85 * g)
        d = riss(x, z, zug, 80)
        s = np.where(d < 0.55 * PX, 3.4, np.where(d < 1.6 * PX, s + 0.9, s))
        t.setzen(None, "Stein", s)
    return n, {"grab": maler}


# ------------------------------------------------------------------------------------------------------ Splitter und Stroh
def splitter():
    n = PROPS.Netz()
    n.gruppe("body")
    rng = np.random.default_rng(12)
    for i in range(13):
        r, w = 0.62 * rng.uniform(0.05, 1) ** 0.7, rng.uniform(0, 2 * math.pi)
        g = rng.uniform(0.04, 0.115)
        ST.R1.brocken(n, (r * math.cos(w), 0.009, 0.6 * r * math.sin(w)), (g, 0.020, g * rng.uniform(0.5, 0.9)), 500 + i, "fels", daten=i,
                      drehung=(rng.uniform(0, 180), 0, 0))
    PF.knochen(n, (-0.30, 0.012, 0.18), (-0.13, 0.012, 0.24), 0.010, "knochen", "kn", seg=3)
    PF.knochen(n, (0.20, 0.012, -0.20), (0.33, 0.012, -0.11), 0.009, "knochen", "kn", seg=3)

    def fels(t):
        t.setzen(None, "Stein", 6.6 + 2.2 * (PM.zufall(t.daten) - 0.5) + 1.3 * (t.ny > 0.5) - 1.6 * (t.ny < 0.2))
    return n, {"fels": fels, "knochen": PM.knochen(2.0)}


def stroh():
    n = PROPS.Netz()
    n.gruppe("body")
    rng = np.random.default_rng(7)
    for i in range(44):
        r, w = 0.85 * rng.uniform(0, 1) ** 0.65, rng.uniform(0, 2 * math.pi)
        c = Vector((r * math.cos(w), 0.0, 0.62 * r * math.sin(w)))
        a = rng.normal(0.35, 0.65)
        L, b = rng.uniform(0.09, 0.20), rng.uniform(0.008, 0.012)
        l, q = Vector((math.cos(a), 0, math.sin(a))), Vector((-math.sin(a), 0, math.cos(a)))
        y0, y1 = 0.002, 0.012 + 0.012 * (i % 3) / 2
        A = [c - l * L - q * b + Vector((0, y0, 0)), c - l * L + q * b + Vector((0, y0, 0)), c - l * L + Vector((0, y1, 0))]
        B = [p + 2 * L * l for p in A]
        k, st = n.neu(), 3 + (i * 7) % 3
        for pts, d in ((A[::-1], -1), (B, -1), ([A[0], A[1], B[1], B[0]], -2), ([A[1], A[2], B[2], B[1]], 0), ([A[2], A[0], B[0], B[2]], 1)):
            n.flaeche(k, pts, "halm", PB.flach("Altholz", max(1, st + d)))
    return n, {}


ZUG_A = [(0.18, -0.5), (0.26, -0.1), (0.16, 0.2), (0.24, 0.5)]
ZUG_B = [(-0.32, -0.5), (-0.18, -0.05), (0.12, 0.05), (0.42, 0.5)]
STUECKE = {"weg_%d" % (i + 1): (lambda i=i: weg(i)) for i in range(6)}
STUECKE.update({
    "boden_bruch": lambda: bruch({(1, 0): 1, (2, 0): 1, (3, 1): 2, (1, 1): 2, (2, 1): 2, (2, 2): 1, (0, 2): 1, (1, 3): 1}, 5),
    "boden_bruch_b": lambda: bruch({(2, 1): 2, (3, 2): 1, (1, 2): 1, (3, 0): 1, (2, 3): 1}, 9),
    "pfuetze_mitte": lambda: wasser(15, 10.5, 17, 13.5, [(16.02, 12.0, 0.60, 0.78), (15.62, 12.62, 0.28, 0.32), (16.5, 11.0, 0.12, 0.10)], 101, auf_weg=True, hoch=0.007),
    "pfuetze_vorn": lambda: wasser(15, 19, 17, 21, [(16.0, 20.0, 0.46, 0.34), (15.62, 19.72, 0.20, 0.15), (16.55, 20.35, 0.10, 0.08)], 131, auf_weg=True, hoch=0.007),
    "pfuetze_einsturz": lambda: wasser(26, 21, 28, 23, [(27.05, 21.9, 0.46, 0.60), (26.75, 22.3, 0.34, 0.26)], 212),
    "boden_nass": lambda: wasser(28, 21, 30, 25, [(29.0, 23.25, 0.55, 0.62), (29.4, 22.5, 0.32, 0.45)], 171,
                                 [(30.0, 21.6, 29.4, 22.4, 0.10), (30.0, 24.6, 29.1, 23.7, 0.08)], abfluss=(28.75, 23.25)),
    "boden_nass_b": lambda: wasser(28, 4, 30, 6, [(29.35, 4.95, 0.50, 0.36), (28.8, 5.2, 0.26, 0.20)], 191, [(30.0, 5.0, 29.4, 5.0, 0.16)]),
    "boden_grab": lambda: grab(True, 0.35, ZUG_A), "boden_grab_b": lambda: grab(False, 1.0, ZUG_B),
    "boden_splitter": splitter, "boden_stroh": stroh, "schlussstein_nass": None})


def main():
    global BODEN
    for name in sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else STUECKE:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        BODEN = KB.wandkachel(os.path.join(W.TEXTURES, "catacomb_floor_d.png"), PALETTE["Stein"])
        if name == "schlussstein_nass":
            schluss_nass()
            continue
        netz, maler = STUECKE[name]()
        z = PB.bauen(netz, name, PALETTE, maler, ST.ZIEL, schattiert=False, boden=False)
        hoch = max(p[1] for f in netz.flaechen for p in f["pts"])
        assert z["dreiecke"] <= 400 and hoch <= 0.0301 and z["ppm"] == 64.0, (name, z["dreiecke"], hoch, z["ppm"])
        print("Modell: %-15s %4d Dreiecke, Atlas %s, %d Farben, %.1f cm hoch" % (name, z["dreiecke"], z["atlas"], z["farben"], hoch * 100))


if __name__ == "__main__":
    main()
