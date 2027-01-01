"""Beurteilungsbilder Props Paket 4 (#1516). Kein Spielbild: Blender-Nachbau (psx) von Licht, Nebel und 15-Bit-Punktmuster.

Aufruf: blender --background --python-exit-code 1 --python bilder.py [-- --nur abnahme,groessen,kneif,neun,ansichten,
                                                     spiel,bestand,texturen,varianten,abdeckung --modell ORDNER]
Braucht die Modelle in modell/ (props.py) oder im Ordner hinter --modell; auf main liegen nur die drei eingebauten.
TEMP/TMP auf einen freien Ordner setzen. Hauptbilder: abnahme.png, groessen.png, neun_meter.png, kneiftest.png; der Rest in blaetter/.
Raum: tools/models/probe_raum.py mit den Katakomben-Texturen des Spiels (assets/textures).
"""
import json
import math
import os
import shutil
import sys
import tempfile

import bpy
import numpy as np

HIER = os.path.dirname(os.path.abspath(__file__))
WURZEL = os.path.abspath(os.path.join(HIER, "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(WURZEL, "tools", "models"))
sys.path.insert(0, HIER)
sys.dont_write_bytecode = True
import probe_raum as R  # noqa: E402
import props as P  # noqa: E402
import psx  # noqa: E402

MODELL = os.path.join(HIER, "modell")
BLATT = os.path.join(HIER, "blaetter")
TMP = os.path.join(tempfile.gettempdir(), "props1516")
FLACH = os.path.join(TMP, "flach")
NAMEN = {"kamin": "Kamin", "karren": "Karren", "kronleuchter": "Kronleuchter", "teppich": "Alter Teppich",
         "regal": "Regal", "betbank": "Betbank", "buecherstapel": "Buecherstapel", "grabkreuz": "Grabkreuz"}
ALLE = list(P.STUECKE)
HOCH = 4.25                                           # Raumhoehe im Nachbau (Nebenraum: 3,5 bis 4,5 m)
HALB, HINTEN = 4.5, -4.5            # Vielfache von 0,25 (psx.build_room)

# (Stueck, x, z, Gier): Kamin an der Rueckwand, links Regal und Buecher, rechts Grabkreuz und Karren, vorn Betbank
STELLUNG = (("kamin", 0.0, HINTEN, 0), ("teppich", -0.10, -2.25, 4), ("regal", -2.75, -4.24, 0),
            ("buecherstapel", -1.50, -3.10, -28), ("betbank", -2.70, -1.75, 58), ("grabkreuz", 1.90, -3.35, -22),
            ("karren", 3.00, -1.55, -58), ("kronleuchter", 2.20, -3.05, 0))
KAMERA = ((0.0, 2.15, 2.5), (0.0, 1.30, -3.0), 62)


def zahlen():
    with open(os.path.join(MODELL, "kennzahlen.json"), encoding="utf-8") as f:
        return {z["name"]: z for z in json.load(f)}


def stueck(name, x=0.0, z=0.0, gier=0.0, y=0.0, ordner=None, hoehe=HOCH):
    if name == "kronleuchter" and y == 0.0:
        y = hoehe
    return R.laden(os.path.join(ordner or MODELL, name + ".glb"), x, z, gier, y)


def zimmer(stellung=STELLUNG):
    R.leer()
    R.raum(HALB, HINTEN, 4.0, HOCH)
    return {n: stueck(n, x, z, g) for n, x, z, g in stellung}


def abnahmebild():
    zimmer()
    return R.aufnahme(KAMERA[0], KAMERA[1], KAMERA[2], (854, 480))


def abnahme():
    R.speichern(abnahmebild(), HIER, "abnahme")


def abdeckung():
    netze = zimmer()
    kaesten, meldungen = R.abdeckung(netze, *KAMERA)
    for name, k in kaesten.items():
        print("KASTEN %-14s x %4.0f..%4.0f  y %4.0f..%4.0f" % ((name,) + (k[0], k[2], k[1], k[3])))
    print("ABDECKUNG", meldungen or "keine")


# ============================================================================================================= Neun Meter
REIHE = ("kamin", "regal", "buecherstapel", "grabkreuz", "teppich", "betbank", "karren")
DREH = {"karren": -62, "betbank": 48, "buecherstapel": -25, "grabkreuz": -14, "teppich": 0, "regal": 12, "kamin": 0}
BREITE = {"kamin": 2.3, "regal": 1.6, "buecherstapel": 0.95, "grabkreuz": 1.1, "teppich": 2.8, "betbank": 1.8,
          "karren": 2.5}


def neunbild():
    """Spielkamera: 854 x 480, 70 Grad senkrecht, Augen 1,6 m, 9 m Abstand. Alle acht vor einer Wand."""
    R.leer()
    R.raum(9.0, -1.0, 11.5, HOCH)
    x = -(sum(BREITE.values()) + 0.25 * (len(REIHE) - 1)) / 2
    for name in REIHE:
        mx = x + BREITE[name] / 2
        stueck(name, mx, -1.0 if name == "kamin" else 0.0, DREH[name])
        x += BREITE[name] + 0.25
    stueck("kronleuchter", -1.2, 1.6, 0)
    return R.aufnahme((0.0, 1.6, 9.0), (0.0, 1.25, 0.0), 70, (854, 480))


def neun():
    img = neunbild()
    R.speichern(img, HIER, "neun_meter")
    lupe = np.repeat(np.repeat(img[110:350, 60:794], 2, 0), 2, 1)
    R.speichern(R.titel(lupe, "Ausschnitt x2 aus neun_meter.png (854 x 480, 70 Grad, Augen 1,6 m)", 22), BLATT,
                "neun_meter_lupe")


# ================================================================================================================ Groessen
def groessen():
    z = zahlen()
    reihen = [["kamin", "regal", "betbank", "buecherstapel"], ["karren", "teppich", "grabkreuz", "kronleuchter"]]
    W, H = 1500, 560
    gesamt = 12.4
    sicht_h = gesamt / (W / H)
    fov = 14.0
    d = sicht_h / 2 / math.tan(math.radians(fov / 2))
    mitte_y = sicht_h / 2 - 0.45
    bilder = []
    for reihe in reihen:
        R.leer()
        x = -gesamt / 2 + 0.3
        R.laden(os.path.join(R.ASSETS, "hunter.glb"), x + 0.4, 0.0, 0.0)
        stellen = [("Jaeger 1,80", x + 0.4)]
        x += 1.15
        for n in reihe:
            gier = -90 if n == "karren" else 0
            breite = z[n]["masse"][2] if n == "karren" else z[n]["masse"][0]
            if n == "kronleuchter":
                stueck(n, x + breite / 2, 0.0, 0.0, y=HOCH)
                stellen.append(("%s %.2f m, unten %.2f m" % (NAMEN[n], z[n]["masse"][1], HOCH + z[n]["unten"]),
                                x + breite / 2))
            elif n == "teppich":
                stueck(n, x + breite / 2, 0.0, 0.0)
                stellen.append(("%s %.1f x %.1f" % (NAMEN[n], z[n]["masse"][0], z[n]["masse"][2]), x + breite / 2))
            else:
                stueck(n, x + breite / 2, 0.0, gier)
                stellen.append(("%s %.2f" % (NAMEN[n], z[n]["masse"][1]), x + breite / 2))
            x += breite + 0.40
        img = R.aufnahme((0.0, mitte_y + 1.0, d), (0.0, mitte_y, 0.0), fov, (W, H), "hell", grund=(1, 2, 3),
                         heller=1.35)
        leer = np.all(np.abs(img - (1, 2, 3)) < 2, axis=2)
        img = np.where(leer[..., None], np.tile(np.array((58, 52, 66), float), (H, W, 1)), img)
        for y in (0.0, 1.8):
            zeile = int(round(H / 2 - (y - mitte_y) / sicht_h * H))
            img[zeile:zeile + 1, 0:int(W * 0.04)] = (215, 195, 120)
            R.text(img, "%.1f m" % y, 4, zeile - 20, 13)
        for k, (s, mx) in enumerate(stellen):
            px = int(W / 2 + mx / gesamt * W)
            R.text(img, s, max(0, px - len(s) * 4), H - 24 - 18 * (k % 2), 14)
        bilder.append([R.titel(img, "Selber Massstab (Hoehe in m); Jaeger aus assets/models/hunter.glb")])
    R.speichern(R.raster(bilder), HIER, "groessen")


# ================================================================================================================ Kneif
NAH = {"kamin": (3.9, 1.6), "karren": (3.4, 0.6), "kronleuchter": (3.6, 2.9), "teppich": (3.0, 0.1),
       "regal": (3.4, 1.2), "betbank": (2.8, 0.55), "buecherstapel": (1.8, 0.3), "grabkreuz": (2.6, 0.8)}


def nah(name, groesse=(424, 312), ordner=None, dist=None, ziel_y=None):
    """Ein Stueck unter Spielbedingungen (Augen 1,6 m), fuer Nahblatt und Kneif-Test."""
    R.leer()
    d, ty = NAH[name]
    d = dist or d
    wand = -1.5
    R.raum(3.5, wand, math.ceil(d + 1.5), HOCH)
    if name == "kamin":
        stueck(name, 0.0, wand, 0, ordner=ordner)
    elif name == "regal":
        stueck(name, 0.0, wand + 0.25, 14, ordner=ordner)
    else:
        stueck(name, 0.0, 0.0, DREH.get(name, 20), ordner=ordner)
    return R.aufnahme((0.0, 1.6, d), (0.0, ziel_y if ziel_y is not None else ty, 0.0), 58, groesse)


def kneif():
    ab = abnahmebild()
    zellen = [R.titel(R.verkleinert(nah(n)), NAMEN[n], 14) for n in ALLE]
    R.speichern(R.raster([[R.titel(R.verkleinert(ab), "Kneif-Test 1/8 der Szene (abnahme.png)")],
                          [R.raster([zellen[0:4], zellen[4:8]])]]), HIER, "kneiftest")
    R.speichern(R.raster([[R.titel(nah(n), NAMEN[n], 16) for n in ALLE[0:4]],
                          [R.titel(nah(n), NAMEN[n], 16) for n in ALLE[4:8]]]), BLATT, "nahblatt")


# ================================================================================================================= Ansichten
def ansichten():
    z = zahlen()
    for name in ALLE:
        R.leer()
        P.bauen(name, FLACH, schattiert=False)
    for name in ALLE:
        w, h, t = z[name]["masse"]
        r = 0.5 * math.sqrt(w * w + h * h + t * t)
        fov, groesse = 30, (330, 310)
        d = r / math.sin(math.radians(fov / 2)) * 1.12
        unten = z[name]["unten"]
        mitte = (0.0, unten + h / 2, t / 2 if name == "kamin" else 0.0)

        def blick(az, hoch, ordner=None):
            R.leer()
            R.laden(os.path.join(ordner or MODELL, name + ".glb"))
            a, e = math.radians(az), math.radians(hoch)
            ort = (mitte[0] + math.sin(a) * math.cos(e) * d, mitte[1] + math.sin(e) * d,
                   mitte[2] + math.cos(a) * math.cos(e) * d)
            return R.aufnahme(ort, mitte, fov, groesse, "hell", grund=(46, 40, 52))

        hoch_blick = -14 if name == "kronleuchter" else 8
        oben = [R.titel(blick(0, hoch_blick), "%s: vorn" % NAMEN[name]), R.titel(blick(90, hoch_blick), "Seite"),
                R.titel(blick(180, hoch_blick), "hinten"), R.titel(blick(35, 33), "schraeg oben")]
        lo = [R.titel(blick(35, 20, FLACH), "ohne gebackene Schattierung"), R.titel(blick(35, 20), "mit Schattierung")]
        R.speichern(R.raster([oben, lo]), BLATT, "ansicht_" + name)


# ================================================================================================================= Spiel
def spiel():
    for name in ALLE:
        bilder = []
        for dist in (3.0, 9.0):
            R.leer()
            wand = -1.0
            R.raum(3.5, wand, dist + 2.0, HOCH)
            if name == "kamin":
                stueck(name, 0.0, wand, 0)
            elif name == "regal":
                stueck(name, 0.0, wand + 0.25, 14)
            else:
                stueck(name, 0.0, 0.0, DREH.get(name, 20))
            ziel = {"kronleuchter": 2.4, "kamin": 1.4, "regal": 1.1, "teppich": 0.0}.get(name, 0.6)
            ziel = ziel if dist == 3.0 else 1.2
            img = R.aufnahme((0.0, 1.6, dist), (0.0, ziel, 0.0), 70, (854, 480))
            bilder.append(R.titel(img, "%s, %d m, Augen 1,6 m - Nachbau, kein Spielbild" % (NAMEN[name], dist), 15))
        R.speichern(R.raster([[b] for b in bilder]), BLATT, "spiel_" + name)


# ================================================================================================================= Bestand
def bestand():
    """Neue Stuecke neben Modellen aus dem Spiel: Kamin neben Tuerrahmen und Wandnische, Karren/Regal neben Truhe
    und Saeule - gleiche Kamera, gleiches Licht."""
    A = R.ASSETS
    zeilen = []
    for modus in ("hell", "spiel"):
        R.leer()
        if modus == "spiel":
            R.raum(6.5, -1.0, 8.0, HOCH)
        R.laden(os.path.join(A, "door_frame_locked_a.glb"), -4.3, -1.0, 0)
        stueck("kamin", -1.9, -1.0, 0)
        R.laden(os.path.join(A, "wall_niche_room_a.glb"), 0.2, -1.0, 0)
        stueck("regal", 1.9, -0.7, 10)
        R.laden(os.path.join(A, "chest.glb"), 3.3, 0.0, 0)
        stueck("karren", 5.0, 0.0, -62)
        if modus == "hell":
            img = R.aufnahme((0.3, 2.3, 18.0), (0.3, 1.5, 0.0), 22, (1600, 560), "hell", grund=(46, 40, 52))
            img = R.titel(img, "Bestand: Tuerrahmen | Kamin NEU | Wandnische | Regal NEU | Truhe | Karren NEU", 17)
        else:
            img = R.aufnahme((0.3, 1.6, 6.2), (0.3, 1.3, 0.0), 70, (854, 480))
            img = R.titel(img, "dasselbe unter Spielbedingungen - kein Spielbild")
        zeilen.append([img])
    R.speichern(R.raster(zeilen), BLATT, "bestand")


def texturen():
    zellen = []
    for name in ALLE:
        a = psx.load_png(os.path.join(MODELL, name + ".png"))[::-1]
        h, w = a.shape[:2]
        k = 2 if w >= 256 else 3
        a = np.repeat(np.repeat(a, k, 0), k, 1)
        a = np.concatenate([np.full((24, a.shape[1], 3), 24.0), a], 0)
        R.text(a, "%s %dx%d (x%d)" % (NAMEN[name], w, h, k), 2, 0, 14)
        zellen.append(a)
    R.speichern(R.raster([zellen[0:3], zellen[3:6], zellen[6:8]], 10, (24, 24, 24)), BLATT, "texturen")


def varianten():
    """Art Bible Regel 37: Grabkreuz traegt ein Motiv - daneben die Stele ohne Kreuz."""
    ordner = os.path.join(TMP, "stele")
    R.leer()
    P.MOTIV[0] = False
    P.bauen("grabkreuz", ordner)
    P.MOTIV[0] = True
    zeilen = []
    for dist in (2.6, 9.0):
        a = nah("grabkreuz", (424, 312), dist=dist, ziel_y=0.8)
        b = nah("grabkreuz", (424, 312), ordner=ordner, dist=dist, ziel_y=0.8)
        zeilen.append([R.titel(a, "Kreuz (Empfehlung), %.1f m" % dist, 15),
                       R.titel(b, "Stele ohne Kreuz, %.1f m" % dist, 15)])
    R.speichern(R.raster(zeilen), BLATT, "variante_grabkreuz")


def main():
    global MODELL
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if "--modell" in argv:
        MODELL = os.path.abspath(argv[argv.index("--modell") + 1])
    nur = argv[argv.index("--nur") + 1].split(",") if "--nur" in argv else None
    os.makedirs(TMP, exist_ok=True)
    R.einrichten(TMP)
    for key, fn in (("abnahme", abnahme), ("abdeckung", abdeckung), ("neun", neun), ("groessen", groessen),
                    ("kneif", kneif), ("ansichten", ansichten), ("spiel", spiel), ("bestand", bestand),
                    ("texturen", texturen), ("varianten", varianten)):
        if nur is None or key in nur:
            fn()
    shutil.rmtree(TMP, ignore_errors=True)


if __name__ == "__main__":
    main()
