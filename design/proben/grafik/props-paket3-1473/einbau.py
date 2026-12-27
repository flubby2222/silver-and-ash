"""Props Paket 3 (#1473), Einbau ins Spiel (#1475): die abgenommenen Stuecke mit hoechstens 400 Dreiecken.

Aufruf aus der Wurzel des Repositorys:
    blender -b -t 2 --python-exit-code 1 --python design/proben/grafik/props-paket3-1473/einbau.py [-- --nur gittertuer --ordner ZIEL]
Schreibt prop_<name>.glb und .png nach assets/models/.

Vorlage (Urteil vom 2026-12-23): Kerkerkette, Gittertuer, Kaefig und Haengekette aus props.py (Runde 1), Strohbett und
Kettenwand aus runde2/props.py. Der Teller mit Krug kommt erst mit seinem zerbrochenen Zustand ins Spiel. Beide Skripte
bleiben unveraendert; hier werden nur ihre Bausteine gegen schlankere getauscht (prop_formen: dreikantiges Eisen).
Ausserdem liegt der Ursprung unten in der Mitte des Trefferkoerpers, und was kein Trefferkoerper ist, steht in einem
eigenen Knoten.
"""
import contextlib
import importlib.util
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

HIER = os.path.dirname(os.path.abspath(__file__))
WURZEL = os.path.abspath(os.path.join(HIER, "..", "..", "..", ".."))
sys.dont_write_bytecode = True
_spec = importlib.util.spec_from_file_location("props_r2", os.path.join(HIER, "runde2", "props.py"))
R2 = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(R2)
R1, PB, F, M, PX, lage = R2.R1, R2.PB, R2.F, R2.M, R2.PX, R2.lage


# ============================================================================================================ Bausteine
class Schlank(PB.Netz):
    """Wie Netz, aber flache Enden sind ein Vieleck statt eines Faechers (2 Dreiecke weniger) und ein Rohr mit Endradius 0
    laeuft spitz aus."""

    def drehkoerper(self, profil, seg, m, tag, feld, start=-90.0, **rest):
        deckel = []
        profil = list(profil)
        for ende, naechster in ((0, 1), (-1, -2)):
            if profil[ende][0] == 0 and abs(profil[ende][1] - profil[naechster][1]) < 0.004:
                deckel.append((ende, profil[naechster]))
        for ende, _ in deckel:
            profil.pop(ende)
        k = super().drehkoerper(profil, seg, m, tag, feld, start=start, **rest)
        for ende, (r, y) in deckel:
            w = [math.radians(start) + i * 2 * math.pi / seg for i in range(seg)]
            uv = [(r * math.cos(a), r * math.sin(a)) for a in w]
            pts = [m @ Vector((x, y, z)) for x, z in uv]
            if ende == 0:
                pts, uv = pts[::-1], uv[::-1]
            self.flaeche(k, pts, tag, "%s_deckel%d" % (feld, ende), uv, rest.get("daten", 0))
        return k

    def rohr(self, punkte, radien, seg, tag, feld, **rest):
        ab = len(self.flaechen)
        super().rohr(punkte, radien, seg, tag, feld, **rest)
        if isinstance(radien, list) and radien[-1] < 0.01:
            spitze = Vector(punkte[-1])
            self.flaechen.pop()                                          # Deckel am Ende
            for f in self.flaechen[ab:]:
                behalten = [i for i, p in enumerate(f["pts"]) if (p - spitze).length > 0.01]
                if len(behalten) < len(f["pts"]):
                    f["pts"] = [f["pts"][i] for i in behalten] + [spitze]
                    f["uv"] = [f["uv"][i] for i in behalten] + [f["uv"][next(i for i in range(4) if i not in behalten)]]


@contextlib.contextmanager
def getauscht(*paare):
    """Tauscht fuer die Dauer des Blocks (Modul, Name, Ersatz); danach steht alles wieder wie zuvor."""
    alt = [(modul, name, getattr(modul, name)) for modul, name, _ in paare]
    for modul, name, ersatz in paare:
        setattr(modul, name, ersatz)
    try:
        yield
    finally:
        for modul, name, wert in alt:
            setattr(modul, name, wert)


def eisenring(seg):
    return lambda n, m, R, s, tag, feld, **_: F.eisenring_schlank(n, m, R, s, tag, feld, seg)


def fessel(seg):
    return lambda n, m, r, hoehe, dicke, oeffnung, tag, feld, **_: \
        F.manschette_schlank(n, m, r, hoehe, dicke, oeffnung, tag, feld, seg)


def knoten(n, name, wahl):
    """Alle Koerper, deren erste Flaeche `wahl` erfuellt, kommen in den Knoten `name`."""
    koerper = {}
    for f in n.flaechen:
        koerper.setdefault(f["k"], f)
    treffer = {k for k, f in koerper.items() if wahl(f)}
    assert treffer, "kein Koerper fuer Knoten " + name
    for f in n.flaechen:
        if f["k"] in treffer:
            f["node"] = name


def verschieben(n, x=0.0, y=0.0, z=0.0, streckung=1.0):
    """Setzt den Ursprung um; die Maler sehen weiter die alten Orte."""
    m = Matrix.Translation((x, y, z)) @ Matrix.Diagonal((streckung, 1, 1, 1))
    for f in n.flaechen:
        f["pts"] = [m @ p for p in f["pts"]]
    F.lokal(n, 0, m)


# ================================================================================================================ Stuecke
def kerkerkette():
    """560 -> 400: dreikantige Glieder, Ringe mit fuenf Ecken, Kugel unten flach. Ursprung unter der Kugel."""
    glied = F.glied_schlank

    def glieder(n, m, L, W, s, tag, feld, ecken=6, daten=0):
        glied(n, m, L, W, s, tag, feld, 4 if feld.startswith("kh") else ecken, daten)

    class Kugel(Schlank):
        def drehkoerper(self, profil, *a, **k):
            return super().drehkoerper([(0.0, 0.0), (profil[1][0], 0.0)] + list(profil[2:]), *a, **k)
    with getauscht((R1, "Netz", Kugel), (F, "glied", glieder), (F, "eisenring", eisenring(5)), (F, "manschette", fessel(5))):
        n, maler = R1.kerkerkette()
    knoten(n, "chain", lambda f: f["tag"] != "kugel")
    verschieben(n, x=0.46, z=0.1)
    return n, maler


def gittertuer():
    """428 -> 396: Schlosskasten geht durch statt aus zwei Haelften, Buegel dreikantig, Angelrollen mit flachen Enden."""
    block = F.block

    class Tuer(Schlank):
        def rohr(self, punkte, radien, seg, tag, feld, **rest):
            super().rohr(punkte, radien, 3 if feld == "bu" else seg, tag, feld, **rest)

    def kasten(n, x0, x1, y0, y1, z0, z1, tag, feld, **rest):
        if feld == "kh":
            return
        block(n, x0, x1, y0, y1, -z1 if feld == "kv" else z0, z1, tag, feld, **rest)
    with getauscht((R1, "Netz", Tuer), (F, "block", kasten)):
        n, maler = R1.gittertuer()
    for f in n.flaechen:
        f["node"] = "body"
    n.drehpunkte = {"body": Vector()}
    verschieben(n)
    return n, maler


def eisenkaefig():
    """668 -> 396: Stab und Haubenrippe sind ein dreikantiger Zug, der im Knauf spitz auslaeuft; Reifen, Tuer und Angeln
    dreikantig, das mittlere Tuerband (dicht ueber dem Reif) entfaellt, der Knauf ist eine Pyramide."""
    _, maler = R1.eisenkaefig()
    n = Schlank()
    n.gruppe("body")
    R = 0.50
    winkel = [math.radians(22.5 + 45 * i) for i in range(8)]
    n.drehkoerper([(0.0, 0.0), (R + 0.06, 0.0), (R + 0.025, 0.085), (0.0, 0.085)], 8, lage(), "platte", "boden", start=22.5)
    for w in winkel:
        x, z = math.cos(w), math.sin(w)
        zug = [(R * a * x, y, R * a * z) for a, y in ((1.0, 0.07), (1.0, 1.72), (0.82, 1.99), (0.46, 2.17), (0.0, 2.30))]
        F.dreikantzug(n, zug, 0.062, 0.058, (x, 0, z), "stab", "st", spitz=True)
    for k, y in enumerate((0.86, 1.70)):                                              # breite Seite nach aussen
        n.ring([(R - 0.042, y), (R + 0.042, y - 0.032), (R + 0.042, y + 0.032)], 8, lage(), "reif", "reif%d" % k, start=22.5,
               spiegeln=False)
    F.loft(n, [[(x, 2.215, z) for x, z in ((0.075, 0.075), (0.075, -0.075), (-0.075, -0.075), (-0.075, 0.075))]], "platte",
           "knauf", spitze=(0.0, 2.40, 0.0), unten=True)
    F.eisenring_schlank(n, lage(0, 2.39, 0), 0.072, 0.036, "stab", "oese", 5)
    za, b = R * math.cos(math.radians(22.5)), R * math.sin(math.radians(22.5))
    zt = za + 0.03
    for y in (0.20, 1.60):
        F.dreikantzug(n, [(-b - 0.01, y, zt), (b + 0.01, y, zt)], 0.06, 0.046, (0, 0, -1), "reif", "tuer")
    for x in (-0.063, 0.063):
        F.dreikantzug(n, [(x, 0.2, za), (x, 1.6, za)], 0.046, 0.04, (0, 0, 1), "stab", "tuerstab")
    for y in (0.42, 1.38):
        F.dreikantzug(n, [(-b, y - 0.075, zt + 0.005), (-b, y + 0.075, zt + 0.005)], 0.075, 0.08, (0, 0, -1), "platte", "angel")
    F.block(n, b - 0.12, b + 0.035, 0.86, 1.10, zt - 0.02, zt + 0.07, "platte", "schloss")
    return n, maler


def haengekette():
    """542 -> 396: dreikantige Glieder und Ringe, Haken vier- statt fuenfkantig, Ankerplatte unter den Stein gemalt.
    Ursprung an der Hakenspitze unten; das Spiel haengt sie an die Decke."""
    block = F.block

    class Haken(Schlank):
        def rohr(self, punkte, radien, seg, tag, feld, **rest):
            super().rohr(punkte, radien[:-1] + [0.0], 4, tag, feld, **rest)

    def ohne_platte(n, x0, x1, y0, y1, z0, z1, tag, feld, **rest):
        if tag != "platte":
            block(n, x0, x1, y0, y1, z0, z1, tag, feld, **rest)

    def ring(n, m, R, s, tag, feld, **_):
        F.eisenring_schlank(n, m, R, s, tag, feld, 5 if feld == "wirbel" else 6)
    with getauscht((R1, "Netz", Haken), (F, "glied", F.glied_schlank), (F, "eisenring", ring), (F, "block", ohne_platte)):
        n, maler = R1.haengekette()
    grund, blech = maler["stein"], maler.pop("platte")
    del blech

    def stein(t):
        grund(t)
        a = np.maximum(np.abs(t.x), np.abs(t.z))
        unten = t.ny < -0.7
        t.setzen(unten & (a < 0.085 + 1.5 * PX), "Stein", 2.0)                       # Fuge um die Ankerplatte
        t.setzen(unten & (a < 0.085), "Eisen", 3.2)
        t.setzen(unten & (a < 0.085) & (a > 0.085 - 1.2 * PX), "Eisen", 5.4)
    maler["stein"] = stein
    knoten(n, "mount", lambda f: f["tag"] in ("stein", "haken"))
    verschieben(n, y=-min(p.y for f in n.flaechen for p in f["pts"]))
    return n, maler


def tuch(n, gitter, dicke, tag, feld, daten=0):
    """Stoffbahn wie R2.tuch: oben gleich; statt einer zweiten Haut schliesst ein Faecher vom Saum zu einem Punkt im Stroh.
    96 statt 192 Dreiecke. Damit davon nichts zu sehen ist, liegen die Kanten am Kopf- und am Fussende auf dem Stroh auf."""
    k = n.neu()
    NI, NJ = len(gitter), len(gitter[0])
    for i, hoehe in ((0, 0.40), (NI - 1, 0.40)):
        for j in range(1, 4):
            gitter[i][j] = Vector((gitter[i][j].x, hoehe, gitter[i][j].z))
    U, V = [gitter[i][0].x for i in range(NI)], [0.0]
    for j in range(NJ - 1):
        V.append(V[-1] + sum((gitter[i][j + 1] - gitter[i][j]).length for i in range(NI)) / NI)
    for i in range(NI - 1):
        for j in range(NJ - 1):
            ecken = ((i, j), (i, j + 1), (i + 1, j + 1), (i + 1, j))
            n.flaeche(k, [gitter[a][b] for a, b in ecken], tag, feld, [(U[a], V[b]) for a, b in ecken], daten)
    rand = [(i, 0) for i in range(NI)] + [(NI - 1, j) for j in range(1, NJ)] + \
        [(i, NJ - 1) for i in range(NI - 2, -1, -1)] + [(0, j) for j in range(NJ - 2, 0, -1)]
    kern = Vector((0.45, 0.30, 0.30))
    for a, b in zip(rand, rand[1:] + rand[:1]):
        n.flaeche(k, [gitter[b[0]][b[1]], gitter[a[0]][a[1]], kern], tag, PB.flach("Eisen", 2), None, daten)
    return V[-1]


def strohbett():
    """568 -> 400: Halme laufen spitz aus, Decke ohne zweite Haut. 6 % kuerzer, damit es in seine Zelle passt (2 m)."""
    strang = F.strang
    halme = [0]

    def halm(n, profil, x0, x1, tag, feld, m=None, daten=0, **rest):
        if tag != "halm":
            strang(n, profil, x0, x1, tag, feld, m=m, daten=daten, **rest)
            return
        # Jeder zweite laeuft nach beiden Seiten aus (6 Dreiecke), die uebrigen stecken mit dem dicken Ende im Stroh (4).
        halme[0] += 1
        k, beide = n.neu(), halme[0] % 2 == 0
        dick = x0 + (x1 - x0) * (0.45 if beide else 0.0)
        ring = [m @ Vector((dick, y * 1.15, z * 1.15)) for z, y in profil]
        f = F.neu(feld)
        for ende, umkehr in ((x1, False), (x0, True)) if beide else ((x1, False),):
            spitze = m @ Vector((ende, 0, 0))
            for i in range(3):
                pts = [ring[i], ring[(i + 1) % 3], spitze]
                uv = [(dick, 0.02 * i), (dick, 0.02 * (i + 1)), (ende, 0.02 * i + 0.01)]
                n.flaeche(k, pts[::-1] if umkehr else pts, tag, f, uv[::-1] if umkehr else uv, daten)
        if not beide:
            n.flaeche(k, ring[::-1], tag, PB.flach("Altholz", 3), None, daten)
    with getauscht((F, "strang", halm), (R2, "tuch", tuch)):
        n, maler = R2.strohbett()
    # Fest ist nur das Gestell: Der Saum der Decke haengt vorn darueber, sonst bliebe im Gang kein Weg fuer einen Ghul.
    knoten(n, "straw", lambda f: f["tag"] == "halm")
    knoten(n, "blanket", lambda f: f["tag"].startswith("decke"))
    verschieben(n, streckung=0.94)
    return n, maler


# ---------------------------------------------------------------------------------------------------- Kettenwand
# Bauweise wie bei der Wand in Gorms Groesse (tools/models/gorms_halle/kettenwand_bauen.py, #1585), Masse aus Runde 2.
HW, SPRING, APEX = 0.78, 1.85, 2.70
STUFE, B_UNTEN, B_OBEN, T, STEINE = 0.98, 0.16, 0.22, 0.17, 3        # oben 22 statt 25 cm: 2,00 m breit, eine Zelle
VORN, GRUND, HINTEN = 0.12, 0.012, -0.02
PLATTEN = [(-0.48, 2.02, 0.22), (0.48, 2.02, 0.22), (0.04, 0.42, 0.18)]


def nische(n):
    """Gewaende, Spitzbogen und Grund als ein geschlossener Koerper; die Fugen sind gemalt."""
    k = n.neu()
    c, R, a_max = R2.bogen(HW, SPRING, APEX)
    a_aussen = math.acos(min(1.0, c / (R + T)))
    innen = [(-c + R * math.cos(a_max * i / STEINE), SPRING + R * math.sin(a_max * i / STEINE)) for i in range(STEINE)]
    innen.append((0.0, APEX))
    aussen = [(-c + (R + T) * math.cos(a), SPRING + (R + T) * math.sin(a))
              for a in [a_max * i / STEINE for i in range(STEINE)] + [a_aussen]]
    aussen[-1] = (0.0, aussen[-1][1])
    o1, o2 = HW + B_UNTEN, HW + B_OBEN
    rand = [(o1, 0), (o1, STUFE), (o2, STUFE), (o2, SPRING)] + aussen

    def f(pts, tag, feld, uv, daten, sx):
        n.flaeche(k, pts if sx > 0 else pts[::-1], tag, feld, uv if sx > 0 else uv[::-1], daten)

    for sx in (1, -1):
        s = "r" if sx > 0 else "l"
        steine = [[(HW, 0), (o1, 0), (o1, STUFE), (HW, STUFE)],
                  [(HW, STUFE), (o1, STUFE), (o2, STUFE), (o2, SPRING), aussen[0], innen[0]]]
        steine += [[innen[i], aussen[i], aussen[i + 1], innen[i + 1]] for i in range(STEINE)]
        for i, st in enumerate(steine):
            f([(sx * x, y, VORN) for x, y in st], "stein", F.neu("stein" + s), [(sx * x, y) for x, y in st], i * 2 + (sx > 0), sx)
        for zug, z0, z1, name in ((rand, VORN, HINTEN, "kante"), ([(HW, 0), (HW, STUFE)] + innen, GRUND, VORN, "laibung")):
            for i, (a, b) in enumerate(zip(zug, zug[1:])):
                L = math.dist(a, b)
                f([(sx * a[0], a[1], z0), (sx * a[0], a[1], z1), (sx * b[0], b[1], z1), (sx * b[0], b[1], z0)], "stein",
                  F.neu(name + s), [(0, 0), (abs(z1 - z0), 0), (abs(z1 - z0), L), (0, L)], 21 + i, sx)
    g = [(HW, 0), (HW, STUFE)] + innen + [(-x, y) for x, y in innen[-2::-1]] + [(-HW, STUFE), (-HW, 0)]
    n.flaeche(k, [(x, y, GRUND) for x, y in g], "grund", "grund", g)
    h = rand + [(-x, y) for x, y in rand[-2::-1]]
    n.flaeche(k, [(x, y, HINTEN) for x, y in h][::-1], "stein", PB.flach("Stein", 4))
    unten = [(o1, HINTEN), (o1, VORN), (HW, VORN), (HW, GRUND), (-HW, GRUND), (-HW, VORN), (-o1, VORN), (-o1, HINTEN)]
    n.flaeche(k, [(x, 0, z) for x, z in unten], "stein", PB.flach("Stein", 4))


def grundmaler(alt):
    """Der abgenommene Nischengrund, dazu Ankerplatten mit Kloben, Nieten und Schlagschatten."""
    def maler(t):
        alt(t)
        for x, y, b in PLATTEN:
            du, dv = t.x - x + b / 2, t.y - y + b / 2
            innen = (du > 0) & (du < b) & (dv > 0) & (dv < b)
            t.setzen((du > PX) & (du < b + 2 * PX) & (dv > -2.5 * PX) & (dv < b - PX), "Stein", 1.0)
            t.setzen(innen, "Eisen", 2.2 + 0.6 * (t.rauschen(12.0, 5) > 0.2))
            t.setzen(innen & (t.rauschen(10.0, 9) > 0.45), "Rost", 1.0)
            t.setzen(innen & ((du < 1.3 * PX) | (du > b - 1.3 * PX) | (dv < 1.3 * PX)), "Eisen", 1.0)
            t.setzen(innen & (dv > b - 1.3 * PX), "Eisen", 4.6)
            eu, ev = np.minimum(du, b - du), np.minimum(dv, b - dv)
            t.setzen((eu > 1.5 * PX) & (eu < 4 * PX) & (ev > 1.5 * PX) & (ev < 4 * PX), "Eisen", 4.8)
            kloben = innen & (np.abs(t.x - x) < 0.028) & (np.abs(t.y - y) < 0.04)
            t.setzen(kloben, "Eisen", 1.0)
            t.setzen(kloben & (t.y - y > 0.04 - 1.2 * PX), "Eisen", 4.6)
    return maler


def wand_ketten():
    """868 -> 396: Nische als ein Koerper, Ankerplatten gemalt, dreikantiges Eisen; ein Glied, das man von der Kante sieht,
    ist ein Stab. Fusskette in eigenem Knoten."""
    def glied(n, m, L, W, s, tag, feld, ecken=6, daten=0):
        if ecken == 6:
            F.glied_schlank(n, m, L, W, s, tag, feld, 4, daten)
        else:
            oben, unten, breit = m @ Vector((0, L / 2, 0)), m @ Vector((0, -L / 2, 0)), m.to_3x3() @ Vector((1, 0, 0))
            F.dreikantzug(n, [unten, oben], s, W * 0.8, breit, tag, feld, daten=daten)
    _, maler = R2.wand_ketten()
    n = PB.Netz()
    n.gruppe("body")
    nische(n)
    L, W, s = R2.KETTE_WAND
    zr, sr, R = GRUND + 0.02 + 0.052 * 0.8, 0.052, 0.085
    for nr, (x, schwung) in enumerate(((-0.48, 0.14), (0.48, -0.1))):
        mitte = 2.02 - R + sr * 0.3
        F.eisenring_schlank(n, Matrix.Translation((x, mitte, zr)), R, sr, "eisen", "ring%d" % nr, 5)
        with getauscht((F, "glied", glied)):
            ende = F.kette_hang(n, x, mitte - R - sr / 2 + s * 1.7, zr, 2, L, W, s, "eisen", "a%dc" % nr, zuerst=1)
        dicke = 0.072
        m = Matrix.Translation((x, ende - R1.HAND_R - dicke + s * 0.9, zr + 0.004)) @ Matrix.Rotation(schwung, 4, "Z")
        F.manschette_schlank(n, m, R1.HAND_R, 0.13, dicke, 14, "fessel", "hand%d" % nr, 6)
    n.gruppe("chain")
    zf, sf, Rf = GRUND + 0.02 + 0.04 * 0.8, 0.04, 0.068
    mitte = 0.42 - Rf + sf * 0.3
    F.eisenring_schlank(n, Matrix.Translation((0.04, mitte, zf)), Rf, sf, "eisen", "fussring", 4)
    with getauscht((F, "glied", glied)):
        F.kette_hang(n, 0.04, mitte - Rf - sf / 2 + s * 1.6, GRUND + 0.07, 1, L, W, s, "eisen", "fc", zuerst=1)
        _, (p, d) = F.kette_boden(n, FUSSKETTE, L, W, s, "eisen", "fb")
    m = lage(p.x + d.x * 0.12, 0.034, p.z + d.z * 0.12) @ Matrix.Rotation(math.atan2(d.x, d.z), 4, "Y") \
        @ Matrix.Rotation(math.radians(90), 4, "X")
    F.manschette_schlank(n, m, 0.095, 0.066, 0.052, 60, "fessel", "ff", 5)
    maler["grund"] = grundmaler(maler["grund"])
    del maler["platte"]
    verschieben(n, z=-(HINTEN + WAND_TIEFE / 2))
    return n, maler


FUSSKETTE = [(0.05, GRUND + 0.1), (0.16, 0.24), (0.34, 0.36), (0.5, 0.38)]
WAND_TIEFE = 0.2                                                       # Trefferkoerper: Mauer und Handfesseln

STUECKE = {
    "wand_ketten": wand_ketten,
    "kerkerkette": kerkerkette,
    "strohbett": strohbett,
    "eisenkaefig": eisenkaefig,
    "haengekette": haengekette,
    "gittertuer": gittertuer,
}
GRENZE = 400


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    ordner = os.path.abspath(argv[argv.index("--ordner") + 1]) if "--ordner" in argv else \
        os.path.join(WURZEL, "assets", "models")
    nur = argv[argv.index("--nur") + 1].split(",") if "--nur" in argv else list(STUECKE)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    zu_viel = []
    for name in nur:
        netz, maler = STUECKE[name]()
        z = PB.bauen(netz, "prop_" + name, R1.PALETTE, maler, ordner, boden=name not in R1.OHNE_BODEN)
        print("MODELL %s masse=%s unten=%s dreiecke=%d atlas=%s ppm=%.1f farben=%d knoten=%s" % (
            name, z["masse"], z["unten"], z["dreiecke"], z["atlas"], z["ppm"], z["farben"], z["knoten"]))
        for knotenname in z["knoten"]:
            pts = np.array([tuple(p) for f in netz.flaechen if f["node"] == knotenname for p in f["pts"]])
            print("   %-7s min %s max %s" % (knotenname, pts.min(0).round(3), pts.max(0).round(3)))
        for o in z["objekte"]:
            bpy.data.objects.remove(o)
        if z["dreiecke"] > GRENZE:
            zu_viel.append((name, z["dreiecke"]))
    if zu_viel:
        raise SystemExit("ueber %d Dreiecke: %s" % (GRENZE, zu_viel))


if __name__ == "__main__":
    main()
