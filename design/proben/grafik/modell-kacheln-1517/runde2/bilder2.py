"""Bilder zu Runde 2 der Modell-Kacheln (#1517): hohe Wandstuecke. Nachbau des Spielbilds (tools/models/raumbild.py).

Aufruf (Blenders Python):
  "D:/Program Files/Blender Foundation/Blender 5.3/5.3/python/bin/python.exe" design/proben/grafik/modell-kacheln-1517/runde2/bilder2.py [was,...]
was: abnahme, gang, stuecke, kneif (Vorgabe: alle), dazu naht (Randpruefung, nur Ausgabe). Ausgabe in runde2/ansichten/.
"""
import json
import math
import os
import sys

import numpy as np

HIER = os.path.dirname(os.path.abspath(__file__))
RUNDE1 = os.path.dirname(HIER)
sys.path.insert(0, RUNDE1)
sys.dont_write_bytecode = True

import bilder as B  # noqa: E402

R = B.R
ZIEL = os.path.join(HIER, "ansichten")
ORDNER = {n: os.path.join(HIER, "modell") for n in ()}
with open(os.path.join(HIER, "modell", "kennzahlen.json"), encoding="utf-8") as f:
    ZAHL = {z["name"]: z for z in json.load(f)}
NEU = set(ZAHL)
ZAHL.update(B.ZAHL)

STUECKE = {
    "turm": ("FAECHERTURM 5,25 M", ("faecher_unten", "faecher_mitte", "faecher_krone")),
    "turm_gang": ("FAECHERSTAPEL GANG 3 M", ("faecher_unten", "faecher_krone_gang")),
    "grab": ("HOHES WANDGRAB 5,25 M", ("wandgrab_unten", "wandgrab_oben")),
    "riss": ("EINSTURZ BIS 5 M", ("einsturz_unten", "einsturz_oben")),
    "speier": ("SPEIER HOCH (3,0-5,5 M)", ("speier_hoch",)),
    "fenster": ("VERMAUERTES FENSTER (2,75-5,5 M)", ("blendfenster",)),
    "fries": ("SCHAEDELFRIES (3,25-4,4 M)", ("schaedelfries",)),
}
RUNDE1_NAMEN = {"grabfaecher", "wandgrab", "einsturz", "wasserspeier", "schaedelreihe"}


def datei(name, wand):
    return "%s_%s" % (name, wand)


def pfad(name, wand):
    d = datei(name, wand)
    return os.path.join(HIER if d in NEU else RUNDE1, "modell", d + ".glb")


def haenge(s, was, wand, i, j, seite, nur_vorn=False, ohne_loch=False):
    """Stueck (Liste von Modulen oder Einzelname) an die Wandflaeche 'seite' der Zelle (i, j)."""
    namen = STUECKE[was][1] if was in STUECKE else (was,)
    pos = np.array(B.wandmitte(i, j, seite))
    gier = B.GIER[seite]
    for name in namen:
        s.modell(pfad(name, wand), tuple(pos), gier, nur_vorn=nur_vorn)
        if not ohne_loch:
            a = ZAHL[datei(name, wand)]["ausschnitt"]
            r = R.dreh(gier)
            s.loch_wand(*(r @ np.array((a["a0"], a["b0"], 0.0)) + pos), *(r @ np.array((a["a1"], a["b1"], 0.0)) + pos))


def saal(belegung, wand="f", hoehe=6.0):
    """Raum 10 x 10 m, Nordwand in fuenf Feldern belegt."""
    s = R.Szene()
    B.raum(s, 0, 0, 5, 5, hoehe, B.texturen(wand, "g", "g"))
    for i, was in enumerate(belegung):
        if was:
            haenge(s, was, wand, i, 0, "nord")
    return s


WAND_A = ("turm", None, "grab", None, "speier")
WAND_B = ("fries", "riss", None, "fenster", "turm")
WAND_ALT = ("grabfaecher", None, "wandgrab", None, "wasserspeier")


def nah(s):
    return s.bild((5.0, 1.6, 5.2), (5.0, 2.75, 0.0))


def fern(s):
    return s.bild((5.6, 1.6, 9.4), (5.0, 2.4, 0.0))


def bogen_ab(a, b):
    return np.concatenate([B.trenner(a), B.trenner(b)], 1)


def abnahme():
    zeilen = []
    for bel, titel in ((WAND_A, "WAND A: FAECHERTURM, LEER, WANDGRAB, LEER, SPEIER"),
                       (WAND_B, "WAND B: FRIES, EINSTURZ, LEER, FENSTER, FAECHERTURM")):
        s = saal(bel)
        a, b = nah(s), fern(s)
        B.marke(a, titel)
        B.marke(b, "AUS 9 M  854X480  NACHBAU, WAND F")
        zeilen.append(bogen_ab(a, b))
    alt, neu = saal(WAND_ALT), saal(WAND_A)
    a, b = fern(alt), fern(neu)
    B.marke(a, "VERGLEICH: RUNDE 1 AUS 9 M")
    B.marke(b, "VERGLEICH: RUNDE 2 AUS 9 M")
    zeilen.append(bogen_ab(a, b))
    R.speichern(os.path.join(ZIEL, "abnahme.png"), np.concatenate(zeilen, 0))
    print("BLATT abnahme")


def gang():
    s = R.Szene()
    B.raum(s, 0, 0, 1, 8, 3.5, B.texturen("e", "i", "h"))
    haenge(s, "turm_gang", "e", 0, 3, "west")
    haenge(s, "wandgrab", "e", 0, 5, "west")
    haenge(s, "einsturz", "e", 0, 4, "ost")
    haenge(s, "turm_gang", "e", 0, 2, "ost")
    a = s.bild((1.5, 1.6, 14.6), (0.4, 1.45, 8.0))
    b = s.bild((0.5, 1.6, 13.2), (1.7, 1.35, 8.0))
    c = s.bild((1.0, 1.6, 15.6), (1.0, 1.5, 5.0))
    d = s.bild((1.75, 1.6, 9.2), (0.0, 1.5, 6.9))
    B.marke(a, "GANG 3,5 M, WAND E: WANDGRAB (R1), FAECHERSTAPEL")
    B.marke(b, "GEGENSEITE: EINSTURZ (R1), FAECHERSTAPEL")
    B.marke(c, "GANG AUS CA. 9 M")
    B.marke(d, "NAH: STAPEL 3 M")
    R.speichern(os.path.join(ZIEL, "gang.png"), np.concatenate([bogen_ab(a, b), bogen_ab(c, d)], 0))
    print("BLATT gang")


def allein(namen, az, el, breite=427, hoehe=640, wand="f"):
    s = R.Szene()
    lo, hi = np.full(3, 1e9), np.full(3, -1e9)
    for name in namen:
        s.modell(pfad(name, wand))
        z = ZAHL[datei(name, wand)]
        lo, hi = np.minimum(lo, z["min"]), np.maximum(hi, z["max"])
    mitte = (lo + hi) / 2
    a, e = math.radians(az), math.radians(el)
    blick = np.array((math.sin(a) * math.cos(e), math.sin(e), math.cos(a) * math.cos(e)))
    # Abstand so, dass die acht Ecken des Umquaders ins Bild passen
    vor = -blick
    rechts = np.cross(vor, (0.0, 1.0, 0.0))
    rechts /= np.linalg.norm(rechts)
    oben = np.cross(rechts, vor)
    ty = math.tan(math.radians(20.0)) * 0.9
    tx = ty * breite / hoehe
    d = 0.0
    for ecke in np.array(np.meshgrid(*zip(lo, hi))).reshape(3, -1).T - mitte:
        d = max(d, abs(ecke @ rechts) / tx - ecke @ vor, abs(ecke @ oben) / ty - ecke @ vor)
    return s.bild(mitte + d * blick, mitte, breite=breite, hoehe=hoehe, fov=40.0, licht=False, hintergrund=(104, 112, 108))


def pruefraum(was, wand="f"):
    s = R.Szene()
    B.raum(s, 0, 0, 5, 6, 3.5 if was == "turm_gang" else 6.0, B.texturen(wand))
    haenge(s, was, wand, 2, 0, "nord")
    return s


def nah_fern(was):
    s = pruefraum(was)
    lo = min(ZAHL[datei(n, "f")]["ausschnitt"]["b0"] for n in STUECKE[was][1])
    hi = max(ZAHL[datei(n, "f")]["ausschnitt"]["b1"] for n in STUECKE[was][1])
    mitte = (lo + hi) / 2
    abstand = {"turm": 4.4, "grab": 4.4, "riss": 4.4, "turm_gang": 3.0}.get(was, 3.8)
    n = s.bild((6.3, 1.6, abstand), (5.0, mitte + 0.15, 0.0))
    f = s.bild((6.4, 1.6, 9.0), (5.0, 2.2 if was != "turm_gang" else 1.6, 0.0))
    return n, f


def stuecke(namen=tuple(STUECKE)):
    for was in namen:
        titel, module = STUECKE[was]
        tris = sum(ZAHL[datei(n, "f")]["dreiecke"] for n in module)
        n, f = nah_fern(was)
        B.marke(n, "%s  %d DREIECKE  NACHBAU" % (titel, tris))
        B.marke(f, "9 M  854X480  NACHBAU")
        unten = [B.trenner(B.marke(allein(module, a, e), t))
                 for a, e, t in ((0, 4, "VORN"), (90, 4, "SEITE"), (180, 8, "HINTEN"), (35, 28, "SCHRAEG OBEN"))]
        oben = bogen_ab(n, f)
        leiste = np.concatenate(unten, 1)
        leiste = np.pad(leiste, ((0, 0), (0, oben.shape[1] - leiste.shape[1]), (0, 0)))
        R.speichern(os.path.join(ZIEL, "%s.png" % was), np.concatenate([oben, leiste], 0))
        print("BLATT", was)


def kneif():
    """Alle Stuecke aus 9 m, der Ausschnitt um das Stueck auf ein Viertel verkleinert: bleibt die Form lesbar?"""
    felder = []
    for was in STUECKE:
        _, f = nah_fern(was)
        klein = R.kneifen(f, 4)[40:440, 277:577]
        felder.append(B.trenner(B.marke(klein.copy(), was.upper().replace("_", " "))))
    felder.append(np.zeros_like(felder[0]))
    R.speichern(os.path.join(ZIEL, "kneiftest.png"),
                np.concatenate([np.concatenate(felder[i:i + 4], 1) for i in (0, 4)], 0))
    print("BLATT kneiftest")


def naht():
    """Randpruefung wie in Runde 1, hier auch an der Unterkante der oben haengenden Stuecke. Gestapelte Module werden
    als ein Stueck geprueft: Die Fugen zwischen den Modulen liegen im Inneren und werden eigens mitgeprueft."""
    bunt = (255, 0, 255)
    gesamt = geprueft = fugen_gesamt = fugen_anders = 0
    for was, (_, module) in STUECKE.items():
        for wand in ("a", "e", "f"):
            aus = [ZAHL[datei(n, wand)]["ausschnitt"] for n in module]
            x0, x1 = 5.0 + min(a["a0"] for a in aus), 5.0 + max(a["a1"] for a in aus)
            y0, y1 = min(a["b0"] for a in aus), max(a["b1"] for a in aus)
            hoehe = 3.5 if was == "turm_gang" else 6.0
            vorn, loch, glatt = R.Szene(), R.Szene(), R.Szene()
            for s in (vorn, loch, glatt):
                B.raum(s, 0, 0, 5, 6, hoehe, B.texturen(wand))
            haenge(vorn, was, wand, 2, 0, "nord", nur_vorn=True)
            haenge(loch, was, wand, 2, 0, "nord")
            loch.modelle = []
            rand = [((x0, max(y0, 0.03)), (x0, y1)), ((x1, max(y0, 0.03)), (x1, y1)), ((x0, y1), (x1, y1))]
            if y0 > 0:
                rand.append(((x0, y0), (x1, y0)))
            fugen = [((x0, a["b0"]), (x1, a["b0"])) for a in aus[1:]]
            if was == "riss":
                # an der Bruchkante dunkelt die Bresche die Wandflaeche absichtlich ab (6 Texel): dort nicht pruefen
                y = aus[1]["b0"]
                fugen = [((x0, y), (5.0 - 0.625 - 6 / 64, y)), ((5.0 + 0.5625 + 6 / 64, y), (x1, y))]
            mitte = (y0 + y1) / 2
            blicke = (((5.0, 1.6, 4.2), (5.0, mitte, 0.0)), ((8.0, 1.6, 2.4), (5.0, mitte, 0.0)),
                      ((1.6, 1.6, 6.5), (5.0, mitte - 0.3, 0.0)))
            zaehl = {"rand": [0, 0], "fuge": [0, 0]}
            for auge, ziel in blicke:
                mit = vorn.bild(auge, ziel, hintergrund=bunt)
                leer = loch.bild(auge, ziel, hintergrund=bunt)
                ohne = glatt.bild(auge, ziel)
                f = np.array(ziel, float) - np.array(auge, float)
                f /= np.linalg.norm(f)
                rechts = np.cross(f, (0.0, 1.0, 0.0))
                rechts /= np.linalg.norm(rechts)
                m = np.stack([rechts, np.cross(rechts, f), f])
                brenn = R.HOEHE / 2 / math.tan(math.radians(R.FOV / 2))
                for art, kanten in (("rand", rand), ("fuge", fugen)):
                    maske = np.zeros((R.HOEHE, R.BREITE), bool)
                    for p, q in kanten:
                        for t in np.linspace(0, 1, 1200):
                            v = m @ (np.array((p[0] + (q[0] - p[0]) * t, p[1] + (q[1] - p[1]) * t, 0.0)) - auge)
                            if v[2] < 0.1:
                                continue
                            px = int(R.BREITE / 2 + v[0] / v[2] * brenn)
                            py = int(R.HOEHE / 2 - v[1] / v[2] * brenn)
                            if 1 <= px < R.BREITE - 1 and 1 <= py < R.HOEHE - 1:
                                maske[py - 1:py + 1, px - 1:px + 1] = True
                    maske &= (mit != leer).any(2)
                    zaehl[art][0] += int(maske.sum())
                    zaehl[art][1] += int((mit[maske] != ohne[maske]).any(1).sum())
            geprueft += zaehl["rand"][0]
            gesamt += zaehl["rand"][1]
            fugen_gesamt += zaehl["fuge"][0]
            fugen_anders += zaehl["fuge"][1]
            print("NAHT %-10s Wand %s: Rand %5d Punkte, %d abweichend; Modulfugen %5d, %d abweichend"
                  % (was, wand, zaehl["rand"][0], zaehl["rand"][1], zaehl["fuge"][0], zaehl["fuge"][1]))
    print("NAHT gesamt: Rand %d geprueft, %d abweichend; Modulfugen %d, %d abweichend"
          % (geprueft, gesamt, fugen_gesamt, fugen_anders))


if __name__ == "__main__":
    os.makedirs(ZIEL, exist_ok=True)
    was = sys.argv[1].split(",") if len(sys.argv) > 1 else ["abnahme", "gang", "stuecke", "kneif"]
    for w in was:
        {"abnahme": abnahme, "gang": gang, "stuecke": stuecke, "kneif": kneif, "naht": naht}[w]()
