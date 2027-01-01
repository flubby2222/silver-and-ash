"""Beurteilungsbilder Props Paket 5 (#1521). Kein Spielbild: Blender-Nachbau (psx) von Licht, Nebel und 15-Bit-Punktmuster.

Aufruf: blender --background --python-exit-code 1 --python bilder.py [-- --nur abnahme,spiel,ansichten,zerbrochen,
                                                                   bestand,kneif,texturen,abdeckung]
Braucht die Modelle in modell/ (props.py). TEMP/TMP auf einen freien Ordner setzen. Hauptbild: abnahme.png, der Rest in
blaetter/. Raum: tools/models/probe_raum.py mit den Katakomben-Texturen des Spiels (assets/textures).
Fuer den Vergleich (bestand) werden die angenommenen Stuecke aus Paket 1 und 2 geladen, soweit sie im Baum liegen.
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
PROBEN = os.path.dirname(HIER)
sys.path.insert(0, os.path.join(WURZEL, "tools", "models"))
sys.path.insert(0, HIER)
sys.dont_write_bytecode = True
import probe_raum as R  # noqa: E402
import props as P  # noqa: E402
import psx  # noqa: E402

MODELL = os.path.join(HIER, "modell")
BLATT = os.path.join(HIER, "blaetter")
TMP = os.path.join(tempfile.gettempdir(), "props1521")
FLACH = os.path.join(TMP, "flach")
NAMEN = {"fassstapel": "Fassstapel", "statue_kopflos": "Kopflose Statue", "kerzengruppe": "Kerzengruppe",
         "kerzenstaender_gross": "Kerzenstaender gross", "tonkrug": "Tonkrug", "schutthaufen": "Schutthaufen",
         "spinnweben": "Spinnweben", "laterne": "Laterne", "fassstapel_zerbrochen": "Fassstapel zerbrochen",
         "tonkrug_zerbrochen": "Tonkrug zerbrochen"}
ALLE = [n for n in P.STUECKE if not n.endswith("_zerbrochen")]
HOCH = 3.5                                                   # Nebenraum (3,5 bis 4,5 m)
HALB, HINTEN = 3.5, -4.0
HAENGEND = ("laterne", "spinnweben")
STELLUNG = (("spinnweben", -HALB, HINTEN, 0), ("fassstapel", -2.72, -3.38, 14), ("statue_kopflos", -0.42, -3.45, 0),
            ("kerzenstaender_gross", 0.95, -3.30, 0), ("schutthaufen", 2.45, -3.15, -24),
            ("kerzengruppe", -0.05, -2.30, 20), ("tonkrug", 1.10, -2.05, 25), ("laterne", 1.75, -2.45, 20))
JAEGER = (-1.26, -2.35, 12)
KAMERA = ((0.0, 2.0, 2.4), (0.0, 1.25, -3.0), 62)
DREH = {"fassstapel": 22, "statue_kopflos": -12, "kerzengruppe": 15, "kerzenstaender_gross": 10, "tonkrug": 25,
        "schutthaufen": -10, "laterne": 25, "fassstapel_zerbrochen": 22, "tonkrug_zerbrochen": 25}
ZIEL2 = {"fassstapel": 0.6, "statue_kopflos": 1.05, "kerzengruppe": 0.25, "kerzenstaender_gross": 1.15,
         "tonkrug": 0.3, "schutthaufen": 0.3, "laterne": 2.35}


def zahlen():
    with open(os.path.join(MODELL, "kennzahlen.json"), encoding="utf-8") as f:
        return {z["name"]: z for z in json.load(f)}


def stueck(name, x=0.0, z=0.0, gier=0.0, y=None, ordner=MODELL, hoehe=HOCH):
    if y is None:
        y = hoehe if name in HAENGEND else 0.0
    return R.laden(os.path.join(ordner, name + ".glb"), x, z, gier, y)


def zimmer():
    R.leer()
    R.raum(HALB, HINTEN, 3.0, HOCH)
    netze = {n: stueck(n, x, z, g) for n, x, z, g in STELLUNG}
    netze["jaeger"] = R.laden(os.path.join(R.ASSETS, "hunter.glb"), JAEGER[0], JAEGER[1], JAEGER[2])
    return netze


def raumbild():
    zimmer()
    return R.aufnahme(KAMERA[0], KAMERA[1], KAMERA[2], (854, 480))


def abdeckung():
    netze = zimmer()
    kaesten, meldungen = R.abdeckung(netze, *KAMERA)
    for name, k in kaesten.items():
        print("KASTEN %-22s x %4.0f..%4.0f  y %4.0f..%4.0f" % ((name,) + (k[0], k[2], k[1], k[3])))
    print("ABDECKUNG", meldungen or "keine")


# =============================================================================================================== Abnahme
def reihe_bild(reihe, z, hoch, breit=1708, gesamt=8.6):
    """Alle im selben Massstab neben dem Jaeger (1,8 m); Haengendes in echter Hoehe eines 3,5-m-Raums."""
    sicht_h = gesamt / (breit / hoch)
    fov = 14.0
    d = sicht_h / 2 / math.tan(math.radians(fov / 2))
    mitte_y = sicht_h / 2 - 0.42
    R.leer()
    x = -gesamt / 2 + 0.25
    R.laden(os.path.join(R.ASSETS, "hunter.glb"), x + 0.45, 0.0, 0.0)
    stellen = [("Jaeger 1,80 m", x + 0.45)]
    x += 1.25
    for n in reihe:
        b, h, t = z[n]["masse"]
        if n == "spinnweben":
            stueck(n, x, -0.6, 0.0)
            stellen.append(("%s %.1f x %.1f m, Ecke oben" % (NAMEN[n], b, h), x + b / 2))
        else:
            stueck(n, x + b / 2, 0.0, 0.0)
            unten = " (unten %.2f m)" % (HOCH + z[n]["unten"]) if n == "laterne" else ""
            stellen.append(("%s %.2f m%s" % (NAMEN[n], h, unten), x + b / 2))
        x += b + 0.55
    img = R.aufnahme((0.0, mitte_y + 1.2, d), (0.0, mitte_y, 0.0), fov, (breit, hoch), "hell", grund=(1, 2, 3),
                     heller=1.35)
    leer = np.all(np.abs(img - (1, 2, 3)) < 2, axis=2)
    img = np.where(leer[..., None], np.tile(np.array((58, 52, 66), float), (hoch, breit, 1)), img)
    for y in (0.0, 1.8):
        zeile = int(round(hoch / 2 - (y - mitte_y) / sicht_h * hoch))
        img[zeile:zeile + 1, 0:int(breit * 0.04)] = (215, 195, 120)
        R.text(img, "%.1f m" % y, 4, zeile - 22, 15)
    for k, (s, mx) in enumerate(stellen):
        px = int(breit / 2 + mx / gesamt * breit)
        R.text(img, s, max(0, px - len(s) * 4), hoch - 26 - 20 * (k % 2), 16)
    return img


def abnahme():
    ab = raumbild()
    R.speichern(ab, BLATT, "abnahme_spielaufloesung")
    z = zahlen()
    gross = np.repeat(np.repeat(ab, 2, 0), 2, 1)
    gross = R.titel(gross, "Raum 3,5 m, Spielkamera, Jaeger als Massfigur - Nachbau (854 x 480, x2), kein Spielbild", 20)
    r1 = reihe_bild(["fassstapel", "statue_kopflos", "kerzengruppe", "kerzenstaender_gross"], z, 540)
    r2 = reihe_bild(["tonkrug", "schutthaufen", "spinnweben", "laterne"], z, 830)
    R.speichern(R.raster([[gross], [R.titel(r1, "Gleicher Massstab (helles Licht ohne Nebel)", 20)], [r2]]), HIER,
                "abnahme")


# ================================================================================================================= Spiel
def blick_spiel(name, dist, groesse=(854, 480)):
    """Ein Stueck aus Spielersicht: Augen 1,6 m, 70 Grad senkrecht, Abstand dist, Nebel und Punktmuster."""
    R.leer()
    if name == "spinnweben":
        halb, wand = 2.0, -1.0
        R.raum(halb, wand, dist + 1.0, HOCH)
        stueck(name, -halb, wand, 0)
        auge = (-halb + 0.55 * dist, 1.6, wand + 0.835 * dist)
        ziel = (-halb + 0.45, 2.9 if dist < 4 else 2.3, wand + 0.45)
        return R.aufnahme(auge, ziel, 70, groesse)
    wand = -1.0
    R.raum(3.0, wand, dist + 1.75 if dist + 1.75 == math.floor(dist + 1.75) else math.ceil(dist + 1.75), HOCH)
    stueck(name, 0.0, 0.0, DREH.get(name, 20))
    ziel = ZIEL2[name.replace("_zerbrochen", "")] if dist < 4 else (1.6 if name == "laterne" else 1.0)
    return R.aufnahme((0.0, 1.6, dist), (0.0, ziel, 0.0), 70, groesse)


def spiel():
    for name in ALLE:
        bilder = [R.titel(blick_spiel(name, d), "%s, %d m, Augen 1,6 m - Nachbau, kein Spielbild" % (NAMEN[name], d), 15)
                  for d in (2.0, 6.0)]
        R.speichern(R.raster([[b] for b in bilder]), BLATT, "spiel_" + name)


# =============================================================================================================== Ansichten
def ansichten(namen=None):
    z = zahlen()
    namen = namen or ALLE
    for name in namen:
        R.leer()
        P.bauen(name, FLACH, schattiert=False)
    for name in namen:
        w, h, t = z[name]["masse"]
        r = 0.5 * math.sqrt(w * w + h * h + t * t)
        fov, groesse = 30, (340, 320)
        d = r / math.sin(math.radians(fov / 2)) * 1.08
        unten = z[name]["unten"]
        mitte = (w / 2, unten + h / 2, t / 2) if name == "spinnweben" else (0.0, unten + h / 2, 0.0)

        def blick(az, hoch, ordner=MODELL):
            R.leer()
            R.laden(os.path.join(ordner, name + ".glb"))
            a, e = math.radians(az), math.radians(hoch)
            ort = (mitte[0] + math.sin(a) * math.cos(e) * d, mitte[1] + math.sin(e) * d,
                   mitte[2] + math.cos(a) * math.cos(e) * d)
            return R.aufnahme(ort, mitte, fov, groesse, "hell", grund=(46, 40, 52))

        if name == "spinnweben":                                    # Eckstueck: nur von der offenen Seite sichtbar
            winkel = ((45, -12, "vorn (Raumecke)"), (15, -12, "links davon"), (75, -12, "rechts davon"),
                      (45, -40, "von unten"))
        else:
            hoch_blick = -12 if name == "laterne" else 8
            winkel = ((0, hoch_blick, "vorn"), (90, hoch_blick, "Seite"), (180, hoch_blick, "hinten"),
                      (35, 33, "schraeg oben"))
        oben = [R.titel(blick(a, e), "%s: %s" % (NAMEN[name], s) if i == 0 else s)
                for i, (a, e, s) in enumerate(winkel)]
        az, hoch = (45, -12) if name == "spinnweben" else (35, 20)
        lo = [R.titel(blick(az, hoch, FLACH), "ohne gebackene Schattierung"),
              R.titel(blick(az, hoch), "mit Schattierung")]
        R.speichern(R.raster([oben, lo]), BLATT, "ansicht_" + name)


# ============================================================================================================== Zerbrochen
def zerbrochen():
    zeilen = []
    for name in ("fassstapel", "tonkrug"):
        for dist in (2.0, 6.0):
            zeilen.append([R.titel(blick_spiel(name, dist, (560, 420)), "%s heil, %d m" % (NAMEN[name], dist), 15),
                           R.titel(blick_spiel(name + "_zerbrochen", dist, (560, 420)),
                                   "zerbrochen, %d m - Nachbau, kein Spielbild" % dist, 15)])
    R.speichern(R.raster(zeilen), BLATT, "zerbrochen")


# ================================================================================================================= Bestand
def bestand():
    """Neue Stuecke neben Modellen derselben Art: angenommene Proben (Paket 1 und 2) und Modelle aus dem Spiel."""
    A = R.ASSETS
    p1 = os.path.join(PROBEN, "props-paket1-1399", "modell")
    p2 = os.path.join(PROBEN, "props-paket2-1465", "runde2", "modell")

    def alt(ordner, datei, x, z=0.0, gier=0.0):
        pfad = os.path.join(ordner, datei + ".glb")
        if os.path.exists(pfad):
            R.laden(pfad, x, z, gier)

    reihen = (
        (("Truhe (Spiel)", A, "chest", -3.9, 0), ("Fass (angenommen)", p1, "fass", -2.75, 0),
         ("Fassstapel NEU", MODELL, "fassstapel", -1.45, 12), ("Statue (angenommen)", p2, "statue", 0.15, 0),
         ("Kopflose Statue NEU", MODELL, "statue_kopflos", 1.45, 0), ("Saeule gebrochen (Spiel)", A, "column_broken", 2.85, 0),
         ("Schutt NEU", MODELL, "schutthaufen", 4.15, -10)),
        (("Kerzenstaender (angenommen)", p1, "kerzenstaender", -2.4, 0), ("Staender gross NEU", MODELL, "kerzenstaender_gross", -1.35, 0),
         ("Kerzengruppe NEU", MODELL, "kerzengruppe", -0.25, 0), ("Urne (angenommen)", p1, "urne", 0.75, 0),
         ("Tonkrug NEU", MODELL, "tonkrug", 1.55, 25), ("Wandnische (Spiel)", A, "wall_niche_room_a", 2.9, 0)),
    )
    zeilen = []
    for k, reihe in enumerate(reihen):
        R.leer()
        R.raum(5.5, -1.0, 8.0, HOCH)
        for _, ordner, datei, x, gier in reihe:
            alt(ordner, datei, x, -1.0 if datei == "wall_niche_room_a" else 0.0, gier)
        breit = 12.0 if k == 0 else 8.6
        fov = 24.0
        d = breit / 2 / (math.tan(math.radians(fov / 2)) * 1600 / 620)
        img = R.aufnahme((0.0, 1.9, d), (0.0, 0.9, 0.0), fov, (1600, 620), "hell", grund=(46, 40, 52))
        img = R.titel(img, "   |   ".join(s for s, *_ in reihe), 18)
        zeilen.append([img])
        img = R.aufnahme((0.0, 1.6, 5.0 if k else 6.5), (0.0, 0.9, 0.0), 62 if k else 70, (1600, 620))
        zeilen.append([R.titel(img, "dasselbe mit Nebel und Punktmuster - Nachbau, kein Spielbild", 18)])
    R.speichern(R.raster(zeilen), BLATT, "bestand")


# ================================================================================================================ Kneif
def kneif():
    ab = raumbild()
    zellen = [R.titel(R.verkleinert(blick_spiel(n, 3.0, (424, 312))), NAMEN[n], 14) for n in ALLE]
    R.speichern(R.raster([[R.titel(R.verkleinert(ab), "Kneif-Test 1/8: Raum")],
                          [R.raster([zellen[0:4], zellen[4:8]])]]), BLATT, "kneiftest")


def texturen():
    zellen = []
    for name in list(P.STUECKE):
        a = psx.load_png(os.path.join(MODELL, name + ".png"))[::-1]
        h, w = a.shape[:2]
        k = 2 if w >= 256 else 3
        a = np.repeat(np.repeat(a, k, 0), k, 1)
        a = np.concatenate([np.full((24, a.shape[1], 3), 24.0), a], 0)
        R.text(a, "%s %dx%d (x%d)" % (NAMEN[name], w, h, k), 2, 0, 14)
        zellen.append(a)
    R.speichern(R.raster([zellen[0:4], zellen[4:8], zellen[8:]], 10, (24, 24, 24)), BLATT, "texturen")


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    nur = argv[argv.index("--nur") + 1].split(",") if "--nur" in argv else None
    os.makedirs(TMP, exist_ok=True)
    R.einrichten(TMP)
    for key, fn in (("abnahme", abnahme), ("abdeckung", abdeckung), ("spiel", spiel), ("ansichten", ansichten),
                    ("zerbrochen", zerbrochen), ("bestand", bestand), ("kneif", kneif), ("texturen", texturen)):
        if nur is None or key in nur:
            fn()
    shutil.rmtree(TMP, ignore_errors=True)


if __name__ == "__main__":
    main()
