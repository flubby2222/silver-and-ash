"""Tonkrug aus Gorms Halle, zerbrochen (Issue #1867): das angenommene Bruchmodell aus Props Paket 5 (#1521, Runde 2), auf den
Richtwert fuer Bruchmodelle (600 Dreiecke) gekuerzt. Dazu das Bild des heilen Krugs als Datei neben seinem Modell.

Aufruf (aus der Wurzel des Repositorys):
    python tools/blender-start.py --temp tmp/t tools/models/prop_tonkrug.py [-- --ordner ZIEL --voll]
--voll baut das angenommene Netz ungekuerzt (846 Dreiecke, zum Vergleich); ZIEL ist sonst assets/models.

Gekuerzt ist nur, was man nicht am Umriss sieht: die Scherben haben innen weniger Reihen (wie in #1443), die drei kleinen
aussen zwei statt drei Streifen, der Boden ist ein Kegel. Jedes Stueck liegt genau dort, wo das angenommene liegt: Es wird
erst voll gebaut und hingelegt und dann durch das schlanke an denselben Punkten ersetzt.
Form und Maler stammen aus design/proben/grafik/props-paket5-1521 (Commit 73995565, Zweig chore/props-paket5-1521).
"""
import json
import math
import os
import struct
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

HIER = os.path.dirname(os.path.abspath(__file__))
WURZEL = os.path.normpath(os.path.join(HIER, "..", ".."))
sys.path.insert(0, HIER)
sys.dont_write_bytecode = True
import psx  # noqa: E402
import prop_bausteine as PB  # noqa: E402
import prop_formen as F  # noqa: E402
import bruch_bausteine as BB  # noqa: E402
from prop_bausteine import Netz, lage, flach  # noqa: E402

MODELLE = os.path.join(WURZEL, "assets", "models")
PALETTE = PB.palette_laden(os.path.join(WURZEL, "design", "proben", "grafik", "props-paket1-1399", "palette.json"))
PX = 1.0 / 64.0

# Der heile Krug (Profil von unten nach oben) und die Drehung seiner Naht.
KRUG = [(0.0, 0.0), (0.112, 0.0), (0.168, 0.075), (0.190, 0.170), (0.165, 0.270), (0.095, 0.345), (0.062, 0.385),
        (0.058, 0.430), (0.088, 0.475), (0.066, 0.478), (0.048, 0.440), (0.0, 0.440)]
KRUG_START = -108.0
KRUG_GROSS = 1.15       # am Ende vergroessert, damit die Teile aus 6 m lesen


# ================================================================================================================ Maler
def krug_maler(t):
    """Irdenware: unten roher Ton, oben dunkle Glasur mit Tropfrand; innen dunkel."""
    r = np.hypot(t.x, t.z)
    s = np.full(t.n, 3.8)
    a = t.rauschen(13.0, 6)
    s += 0.9 * (a > 0.3) - 0.9 * (a < -0.3)
    s -= 1.0 * (t.rauschen(27.0, 8) > 0.55)
    t.setzen(None, "Ton", s)
    rille = (np.abs(t.y - 0.105) < PX * 0.8) | (np.abs(t.y - 0.125) < PX * 0.8)
    t.setzen(rille, "Ton", 1.6)
    grenze = 0.232 + 0.030 * PB.TB.rauschen3(np.stack([np.arctan2(t.z, t.x) * 2.3, t.z * 0, t.x * 0], 1) + 5.0, 1.6, 12)
    glasur = t.y > grenze
    g = np.full(t.n, 1.9)
    g += 0.9 * (t.rauschen(9.0, 14, streck=(1.0, 2.5, 1.0)) > 0.3)
    t.setzen(glasur, "Altholz", g)
    t.setzen(glasur & (t.y < grenze + 1.6 * PX), "Altholz", 0.6)
    glanz = glasur & (np.mod(np.arctan2(t.z, t.x) - 2.25, math.tau) < 0.34) & (t.y > 0.245) & (t.y < 0.33)
    t.setzen(glanz, "Altholz", 5.2)
    t.setzen(t.y > 0.462, "Ton", 5.0)                                                    # abgestossener Rand
    t.setzen((t.y > 0.43) & (r < 0.058) & (t.ny > -0.2), "Tiefe", 0.0)


def innen_maler(t):
    s = np.full(t.n, 4.2)
    s += 0.9 * (t.rauschen(17.0, 3) > 0.3) - 0.9 * (t.rauschen(11.0, 5) > 0.35)
    t.setzen(None, "Ton", s)


def henkel_maler(t):
    t.setzen(None, "Altholz", 2.8 + 0.9 * (t.rauschen(19.0, 14) > 0.3))
    t.setzen(t.ny > 0.45, "Altholz", 5.4)


# ================================================================================================================ Netz
def zone_heil():
    """Die Ausdehnung des heilen Krugs (x0, x1, z0, z1, hoehe), aus dem Modell im Spiel gerechnet wie beim Bau."""
    n = Netz()
    n.gruppe("body")
    n.drehkoerper(KRUG, 10, lage(), "krug", "bauch", start=KRUG_START, r_ref=0.19)
    n.rohr([(-0.062, 0.455, 0), (-0.150, 0.468, 0), (-0.208, 0.392, 0), (-0.205, 0.300, 0), (-0.150, 0.250, 0)],
           [0.022, 0.026, 0.026, 0.024, 0.026], 5, "henkel", "henkel")
    # Der Ausgussschnabel: nur seine Ecken zaehlen fuer die Zone.
    n.flaeche(n.neu(), [(0.050, 0.428, 0.0), (0.126, 0.488, 0.0), (0.068, 0.476, -0.045)], "henkel", "schnabel")
    return BB.zone_von(n)


def wand(grad0, grad1, unten, oben, teile, dicke=0.028):
    """Punkte einer dicken Scherbe aus der Krugwand, je Spalte vier Reihen."""
    winkel = [grad0 + (grad1 - grad0) * k / teile for k in range(teile + 1)]
    ys = [y for _, y in KRUG[1:9]]
    rs = [r for r, _ in KRUG[1:9]]
    return BB.mantel(lambda y: float(np.interp(y, ys, rs)), winkel, unten, oben, dicke, (0.0, 0.4, 0.7, 1.0), None,
                     0.19, KRUG_START)


def _punkt(p):
    return tuple(round(float(c), 5) for c in p)


def ersetzen(n, von, bis, bauen):
    """Ersetzt die hingelegten Flaechen von..bis durch die, die bauen() an ungelegten Punkten setzt: Jeder Punkt kommt
    dorthin, wohin derselbe Punkt der vollen Fassung gelegt wurde, und wird an seinem alten Ort bemalt."""
    karte = {}
    for f in n.flaechen[von:bis]:
        for alt, neu_ in zip(f.get("mal", f["pts"]), f["pts"]):
            karte[_punkt(alt)] = neu_
    rest = n.flaechen[bis:]
    del n.flaechen[von:]
    bauen()
    for f in n.flaechen[von:]:
        f["mal"] = f["pts"]
        f["pts"] = [karte[_punkt(p)] for p in f["pts"]]
    n.flaechen.extend(rest)


class Scherben:
    """Die Scherben eines Baus: erst alle voll, am Ende (gekuerzt) durch die schlanken an denselben Punkten ersetzt."""

    def __init__(self, n, voll):
        self.n, self.voll, self.tausch = n, voll, []

    def neu(self, grad0, grad1, unten, oben, daten, reihen, teile=3, teile_schlank=None):
        """reihen: welche der vier Innenreihen die schlanke behaelt. teile_schlank: weniger Streifen ueber den Bogen."""
        aussen, innen, uv = wand(grad0, grad1, unten, oben, teile)
        von = len(self.n.flaechen)
        BB.schale(self.n, aussen, innen, "krug", F.neu("scherbe"), F.neu("innen"), flach("Ton", 6), uv, daten=daten,
                  tag_i="innen")
        bis = len(self.n.flaechen)
        if self.voll:
            return
        spalten = [round(k * teile / teile_schlank) for k in range(teile_schlank + 1)] if teile_schlank else range(teile + 1)
        a = [aussen[j] for j in spalten]
        i = [[innen[j][r] for r in reihen] for j in spalten]
        u = [uv[j] for j in spalten] + [uv[teile + 1]]
        ui = [[u[j][r] for r in reihen] for j in range(len(a))] + [[uv[teile + 1][r] for r in reihen]]
        self.tausch.append((von, bis, lambda: BB.schale_schlank(
            self.n, a, i, "krug", F.neu("scherbe"), flach("Ton", 6), u, F.neu("innen"), uv_i=ui, daten=daten,
            tag_i="innen")))

    def boden(self):
        von = len(self.n.flaechen)
        self.n.drehkoerper([(0.0, 0.0), (0.110, 0.0), (0.118, 0.014), (0.0, 0.022)], 10, lage(), "innen", "boden",
                           start=KRUG_START, r_ref=0.12)
        if self.voll:
            return
        # Gekuerzt: ein Kegel auf derselben Randlinie (10 Boden- und 10 Oberseiten statt 40 Dreiecken).
        self.tausch.append((von, len(self.n.flaechen), lambda: self.n.drehkoerper(
            [(0.0, 0.0), (0.118, 0.014), (0.0, 0.022)], 10, lage(), "innen", "boden", start=KRUG_START, r_ref=0.12)))

    def kuerzen(self):
        for von, bis, bauen in reversed(self.tausch):       # von hinten: die Indizes davor bleiben gueltig
            ersetzen(self.n, von, bis, bauen)


def zerbrochen(voll=False):
    x0, x1, z0, z1, hoch = zone_heil()
    n = Netz()
    # breiter verteilt als der heile Krug und am Ende um KRUG_GROSS vergroessert
    n.zone = tuple(v / KRUG_GROSS for v in (x0 - 0.25, x1 + 0.25, z0 - 0.22, z1 + 0.22)) + (hoch,)
    n.gruppe("body")
    s = Scherben(n, voll)
    # Boden mit gezacktem Rand: hinten hoch, vorn niedrig, damit man hineinsieht. Die niedrigste Wand (72..144) braucht
    # innen nur die oberste Reihe; ihr Fuss steht am Boden.
    v = len(n.flaechen)
    for a0, a1, o, reihen in ((216, 288, (0.19, 0.12, 0.16, 0.10), (0, 3)), (288, 360, (0.09, 0.12, 0.05, 0.07), (0, 3)),
                              (0, 72, (0.07, 0.035, 0.06, 0.04), (0, 3)), (72, 144, (0.04, 0.065, 0.04, 0.08), (3,)),
                              (144, 216, (0.09, 0.07, 0.13, 0.18), (0, 3))):
        s.neu(a0, a1, 0.0, list(o), a0, reihen)
    s.boden()
    BB.bewegen(n, v, Matrix.Translation((-0.13, 0, 0.09)))
    # Grosse Bauchscherbe mit Glasurrand, Aussenseite oben
    v = len(n.flaechen)
    s.neu(30, 140, [0.06, 0.035, 0.085, 0.05], [0.37, 0.40, 0.33, 0.36], 11, (3,))
    BB.legen(n, v, x=0.17, z=-0.11, gier=150, nick=-52, hoch=0.4, kippen=12.0, ruhen=False)
    # Zweite Scherbe liegt hohl nach oben: helles Inneres, seine Dicke bleibt oben und unten
    v = len(n.flaechen)
    s.neu(150, 240, [0.05, 0.085, 0.045, 0.075], [0.30, 0.27, 0.33, 0.26], 12, (0, 3))
    BB.legen(n, v, x=-0.23, z=-0.11, gier=-20, nick=92, hoch=0.4)
    # Hals mit Henkel: liegt flach, die Muendung zeigt nach vorn (unveraendert)
    v = len(n.flaechen)
    n.drehkoerper([(0.0, 0.392), (0.052, 0.362), (0.100, 0.330), (0.092, 0.350), (0.064, 0.386), (0.060, 0.430),
                   (0.094, 0.478), (0.070, 0.484), (0.046, 0.440), (0.0, 0.440)], 10, lage(), "krug", "hals",
                  start=KRUG_START, r_ref=0.19)
    for i, f in enumerate(n.flaechen[v:]):
        if i < 20:
            f["feld"] = flach("Tiefe", 0) if i < 10 else flach("Ton", 5)
    n.rohr([(-0.062, 0.458, 0), (-0.158, 0.474, 0), (-0.220, 0.394, 0), (-0.216, 0.300, 0), (-0.150, 0.262, 0)],
           [0.026, 0.031, 0.031, 0.029, 0.027], 5, "henkel", "henkel")
    BB.legen(n, v, x=0.17, z=0.13, gier=35, nick=84, roll=0, hoch=0.4)
    # Drei kleine Scherben
    for i, (gx, gz, w, g) in enumerate(((0.34, 0.02, 200, 20), (-0.32, 0.12, 310, 130), (0.02, -0.19, 80, -70))):
        v = len(n.flaechen)
        s.neu(w, w + 46, [0.15, 0.17, 0.15, 0.18], [0.25, 0.24, 0.27, 0.23], 20 + i, (3,), teile_schlank=2)
        BB.legen(n, v, x=gx, z=gz, gier=g, nick=88 if i % 2 else -86, hoch=0.35)
    s.kuerzen()
    BB.bewegen(n, 0, Matrix.Scale(KRUG_GROSS, 4))
    n.zone = tuple(v * KRUG_GROSS for v in n.zone[:4]) + (hoch,)
    return n, {"krug": krug_maler, "innen": innen_maler, "henkel": henkel_maler}


# ================================================================================================================ Bauen
def bild_aus_glb(glb, png):
    """Das eine Bild einer .glb unveraendert als .png daneben (die Farbpruefung der Props liest die Datei)."""
    with open(glb, "rb") as datei:
        roh = datei.read()
    n = struct.unpack("<I", roh[12:16])[0]
    j = json.loads(roh[20:20 + n])
    (bild,) = j["images"]
    ansicht = j["bufferViews"][bild["bufferView"]]
    anfang = 20 + n + 8 + ansicht.get("byteOffset", 0)
    with open(png, "wb") as datei:
        datei.write(roh[anfang:anfang + ansicht["byteLength"]])


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    ordner = os.path.abspath(argv[argv.index("--ordner") + 1]) if "--ordner" in argv else MODELLE
    voll = "--voll" in argv
    name = "prop_tonkrug_broken"
    os.makedirs(ordner, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    netz, maler = zerbrochen(voll)
    ueber = BB.ausserhalb(netz)
    if ueber > 0.0005:
        print("WARNUNG %s ragt %.3f m aus der Zone" % (name, ueber))
    z = PB.bauen(netz, name, PALETTE, maler, ordner, boden=True, exportieren=False)
    psx.export_glb(z["objekte"], os.path.join(ordner, name + ".glb"))
    bild_aus_glb(os.path.join(MODELLE, "prop_tonkrug.glb"), os.path.join(ordner, "prop_tonkrug.png"))
    print("MODELL %s masse=%s unten=%s dreiecke=%d atlas=%s ppm=%.1f farben=%d" % (
        name, z["masse"], z["unten"], z["dreiecke"], z["atlas"], z["ppm"], z["farben"]))


main()
