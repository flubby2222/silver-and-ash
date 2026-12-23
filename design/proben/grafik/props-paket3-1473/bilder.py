"""Beurteilungsbilder Props Paket 3, die Kerkerzelle (#1473). Kein Spielbild: Blender-Nachbau (psx) von Licht,
Nebel und 15-Bit-Punktmuster.

Aufruf: blender --background --python bilder.py [-- --nur abnahme,gitter,neun,groessen,kneif,ansichten,spiel,
                                                     bestand,texturen,ohne_motiv,abdeckung]      Ziel: ./ (blaetter/)
Braucht die Modelle in modell/ (props.py). TEMP/TMP auf einen freien Ordner setzen.
Raum: Katakomben-Texturen aus design/proben/grafik/texturen-paket2-1400; Tuerrahmen: assets/models.
Hauptbilder: abnahme.png, groessen.png, blick_durchs_gitter.png, neun_meter.png, kneiftest.png; der Rest in blaetter/.
"""
import importlib.util
import json
import math
import os
import shutil
import sys
import tempfile

import bpy
import numpy as np
from bpy_extras.object_utils import world_to_camera_view

HIER = os.path.dirname(os.path.abspath(__file__))
WURZEL = os.path.abspath(os.path.join(HIER, "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(WURZEL, "tools", "models"))
sys.path.insert(0, HIER)
sys.dont_write_bytecode = True
import psx  # noqa: E402
import props as P  # noqa: E402
from psx import G, V, MATS  # noqa: E402

_spec = importlib.util.spec_from_file_location("bilder1399", os.path.join(HIER, "..", "props-paket1-1399", "bilder.py"))
B = importlib.util.module_from_spec(_spec)          # sein "import props" findet die oben geladenen Stuecke (Paket 3)
_spec.loader.exec_module(B)

BLATT = os.path.join(HIER, "blaetter")
MODELL = os.path.join(HIER, "modell")
TMP = os.path.join(tempfile.gettempdir(), "props1473")
FLACH = os.path.join(TMP, "flach")
ASSETS = os.path.join(WURZEL, "assets", "models")
TEXTUR = os.path.join(HIER, "..", "texturen-paket2-1400", "texturen")
NAMEN = {"wand_ketten": "Wand mit Ketten", "wand_ketten_gorm": "Wand mit Ketten (Gorm)", "kerkerkette": "Kerkerkette",
         "teller": "Teller und Krug", "strohbett": "Strohbett", "eisenkaefig": "Eisenkaefig",
         "haengekette": "Haengekette", "gittertuer": "Gittertuer"}
ALLE = list(P.STUECKE)
B.MODELL, B.TMP, B.FLACH, B.NAMEN = MODELL, TMP, FLACH, NAMEN
B.ZIEL = BLATT
text, titel, raster, aufnahme, laden = B.text, B.titel, B.raster, B.aufnahme, B.laden
DECKE = 4.0                                   # Raumhoehe der Zelle (Nebenraum 3,5 bis 4,5 m)


def speichern(img, name, haupt=False):
    B.ZIEL = HIER if haupt else BLATT
    B.speichern(img, name)
    B.ZIEL = BLATT


def stein(name):
    return bpy.data.images.load(os.path.join(os.path.abspath(TEXTUR), name + ".png"), check_existing=True)


B.stein = stein


def zahlen():
    with open(os.path.join(MODELL, "kennzahlen.json"), encoding="utf-8") as f:
        return {z["name"]: z for z in json.load(f)}


def stueck(name, x=0.0, z=0.0, gier=0.0, y=0.0, ordner=MODELL):
    if name == "haengekette" and y == 0.0:
        y = DECKE
    return laden(os.path.join(ordner, name + ".glb"), x, z, gier, y, weich=False)


def figur(welche, x, z, gier):
    vorher = set(bpy.data.objects)
    ergebnis = laden(os.path.join(ASSETS, welche + ".glb"), x, z, gier)
    for o in set(bpy.data.objects) - vorher:          # Gorms Wurfkette und Haken blendet das Spiel aus
        if o.name.split(".")[0] in ("chain_link", "hook"):
            bpy.data.objects.remove(o)
    return ergebnis


def leer():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    MATS.clear()


def wandflaeche(x0, x1, y0, y1, z, textur, schritt=0.25, boden=False):
    """Stueck Stirnwand (Blickrichtung +z) als Raster, damit das Licht je Flaeche wie im Spiel faellt."""
    n = max(1, int(math.ceil((x1 - x0) / schritt)))
    m = max(1, int(math.ceil((y1 - y0) / schritt)))
    verts, uvs, faces = [], [], []
    for i in range(n):
        for j in range(m):
            o = len(verts)
            for a, b in ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)):
                x, y = x0 + (x1 - x0) * a / n, y0 + (y1 - y0) * b / m
                verts.append(G(V(x, 0.0, -y) if boden else V(x, y, z)))     # boden: y zaehlt als -z
                uvs.append((x, y))
            faces.append((o, o + 1, o + 2, o + 3))
    me = bpy.data.meshes.new("wandstueck")
    me.from_pydata(verts, [], faces)
    uv = me.uv_layers.new(name="UVMap")
    for li, q in enumerate(uvs):
        uv.data[li].uv = q
    ob = bpy.data.objects.new("wandstueck", me)
    bpy.context.scene.collection.objects.link(ob)
    me.materials.append(psx.pass_material("wandstueck_%d" % len(MATS), stein(textur)))
    ob["smooth"] = False
    bpy.context.view_layer.update()
    psx.write_light(ob)


def raum(half, back, front, hoehe=DECKE):
    psx.build_room({"floor": stein("catacomb_floor_i"), "wall": stein("catacomb_wall_e"),
                    "ceiling": stein("catacomb_ceiling_g")}, half=half, height=hoehe, back=back, front=front)


def tuer(cx, z, halb, flur=False):
    """Wand bei z (Vorderseite) mit dem Rahmen der verschlossenen Tuer (2 m tief) und dem Gitter als Fluegel darin.
    halb: halbe Breite der Wand."""
    mitte = z - 1.0
    laden(os.path.join(ASSETS, "door_frame_locked_a.glb"), cx, mitte, 0.0, weich=False)
    stueck("gittertuer", cx, mitte, 0.0)
    if flur:                                          # Gangwand hinter der Tuer: davor zeichnen sich die Staebe ab
        wandflaeche(cx - 1.4, cx + 1.4, 0.0, 3.6, mitte - 1.6, "catacomb_wall_f")
        wandflaeche(cx - 1.4, cx + 1.4, -z, -(mitte - 1.6), 0.0, "catacomb_floor_i", boden=True)
    for x0, x1, y0, y1 in ((-halb, cx - 1.0, 0.0, DECKE), (cx + 1.0, halb, 0.0, DECKE), (cx - 1.0, cx + 1.0, 3.5, DECKE)):
        if x1 > x0 + 0.01:
            wandflaeche(x0, x1, y0, y1, z, "catacomb_wall_f")


# ================================================================================================================ Abnahme
# Rueckwand: Gorms Ketten links, Menschen-Ketten in der Mitte, rechts die Gittertuer; davor die losen Stuecke
HALB = 5.2
WAND_Z = -4.5
STELLUNG = (("wand_ketten_gorm", -3.45, WAND_Z, 0), ("wand_ketten", -0.75, WAND_Z, 0), ("strohbett", -3.35, -1.65, 16),
            ("kerkerkette", -0.75, -1.55, -8), ("teller", 0.85, -0.55, 10), ("eisenkaefig", 3.95, -2.75, -20),
            ("haengekette", 2.8, -2.7, 70))
TUER_X = 1.75
FIGUR = ("hunter", -1.9, -0.7, 20)     # nur auf Wunsch (--mit-figur); der Massstab steht in groessen.png
KAMERA = ((0.0, 2.75, 3.3), (0.0, 1.15, -3.0), 56)


def zelle(motiv_ordner=MODELL, mit_figur=False):
    leer()
    raum(HALB, -9.0, 4.5)
    tuer(TUER_X, WAND_Z, HALB, flur=True)
    wandflaeche(TUER_X - 2.0, TUER_X + 2.0, 0.0, DECKE, WAND_Z - 3.6, "catacomb_wall_e")   # Gang hinter dem Gitter
    for name, x, z, gier in STELLUNG:
        stueck(name, x, z, gier, ordner=motiv_ordner if name.startswith("wand") else MODELL)
    if mit_figur:
        figur(*FIGUR)


def abnahmebild(motiv_ordner=MODELL):
    zelle(motiv_ordner)
    return aufnahme(KAMERA[0], KAMERA[1], KAMERA[2], (854, 480), "spiel")


def abnahme():
    speichern(abnahmebild(), "abnahme", haupt=True)


def abdeckung():
    """Bildschirm-Kaesten der acht Stuecke; meldet Ueberschneidungen und Kaesten ausserhalb des Bildes."""
    augen, ziel, fov = KAMERA
    leer()
    cam = psx.camera()
    psx.setup_render(854, 480)
    cam.data.angle = math.radians(fov)
    psx.aim(cam, G(V(*augen)), G(V(*ziel)))
    liste = [(n, stueck(n, x, z, g)) for n, x, z, g in STELLUNG]
    liste += [("gittertuer", stueck("gittertuer", TUER_X, WAND_Z - 1.0, 0))]
    kaesten = {}
    for name, netze in liste:
        bpy.context.view_layer.update()
        p = [world_to_camera_view(bpy.context.scene, cam, o.matrix_world @ v.co) for o in netze for v in o.data.vertices]
        kaesten[name] = (min(a.x for a in p) * 854, (1 - max(a.y for a in p)) * 480, max(a.x for a in p) * 854,
                         (1 - min(a.y for a in p)) * 480)
    schlecht = []
    namen = list(kaesten)
    for i, a in enumerate(namen):
        x0, y0, x1, y1 = kaesten[a]
        print("KASTEN %-16s x %4.0f..%4.0f  y %4.0f..%4.0f" % (a, x0, x1, y0, y1))
        if x0 < 0 or y0 < 0 or x1 > 854 or y1 > 480:
            schlecht.append(a + " ragt aus dem Bild")
        for b in namen[i + 1:]:
            u0, v0, u1, v1 = kaesten[b]
            if min(x1, u1) > max(x0, u0) and min(y1, v1) > max(y0, v0):
                schlecht.append("%s / %s: %.0f x %.0f px" % (a, b, min(x1, u1) - max(x0, u0), min(y1, v1) - max(y0, v0)))
    print("ABDECKUNG", "keine" if not schlecht else schlecht)


# ========================================================================================================= Durchs Gitter
def gitterbild(dist=2.4):
    """Von aussen (Gang) durch die geschlossene Gittertuer in die Zelle: Augen 1,6 m, dist vor der Wandflucht."""
    leer()
    raum(3.6, -6.2, 6.0)
    wandflaeche(-3.6, 3.6, 0.0, DECKE, -6.2, "catacomb_wall_e")
    tuer(0.0, 1.0, 3.6)
    stueck("wand_ketten", 0.25, -6.2, 0)
    stueck("wand_ketten_gorm", -2.05, -6.2, 0)
    stueck("eisenkaefig", 1.35, -4.4, -18)
    stueck("strohbett", -0.85, -4.1, 26)
    stueck("kerkerkette", 0.25, -2.3, 14)
    stueck("teller", 0.6, -0.9, -15)
    stueck("haengekette", -0.55, -2.7, 40)
    return aufnahme((0.0, 1.6, 1.0 + dist), (0.0, 1.35, -3.0), 70, (854, 480), "spiel")


def gitter():
    speichern(gitterbild(), "blick_durchs_gitter", haupt=True)
    speichern(raster([[titel(gitterbild(5.0), "dasselbe aus 5 m vor der Wand (Gang) - kein Spielbild")]]),
              "gitter_5m")


# ============================================================================================================= Neun Meter
REIHE = ("wand_ketten_gorm", "wand_ketten", "gittertuer", "strohbett", "eisenkaefig", "haengekette", "kerkerkette",
         "teller")
DREH = {"strohbett": 22, "eisenkaefig": 18, "haengekette": 70, "kerkerkette": 10, "teller": 15}


def neunbild(figur_dazu=True):
    """Spielkamera: 854 x 480, 70 Grad senkrecht, Augen 1,6 m, 9 m Abstand. Stuecke in einer Reihe vor der Wand."""
    leer()
    raum(9.0, -13.0, 2.5, hoehe=DECKE)
    wandflaeche(-9.0, 9.0, 0.0, DECKE, -0.55, "catacomb_wall_f")
    z = zahlen()
    breiten = {n: (2.0 if n == "gittertuer" else z[n]["masse"][0]) for n in REIHE}
    x = -(sum(breiten.values()) + 0.32 * (len(REIHE) - 1)) / 2
    for name in REIHE:
        mx = x + breiten[name] / 2
        if name.startswith("wand"):
            stueck(name, mx, -0.55, 0)
        else:
            stueck(name, mx, 0.0 if name != "strohbett" else 0.2, DREH.get(name, 0))
        x += breiten[name] + 0.32
    if figur_dazu:
        figur("hunter", -8.2, 0.0, -10)
    return aufnahme((0.0, 1.6, 9.0), (0.0, 1.0, 0.0), 70, (854, 480), "spiel")


def neun():
    img = neunbild()
    speichern(img, "neun_meter", haupt=True)
    lupe = np.repeat(np.repeat(img[150:340, 100:754], 3, 0), 3, 1)
    speichern(raster([[titel(lupe, "Ausschnitt x3 aus neun_meter.png (854 x 480, 70 Grad, Augen 1,6 m)", 22)]]),
              "neun_meter_lupe")


# ================================================================================================================ Groessen
def groessen():
    """Alle acht im selben Massstab, je Reihe mit Jaeger und Gorm."""
    reihen = [["wand_ketten_gorm", "wand_ketten", "gittertuer", "haengekette"],
              ["strohbett", "eisenkaefig", "kerkerkette", "teller"]]
    W, H = 1500, 560
    gesamt = 14.0
    sicht_h = gesamt / (W / H)
    fov = 14.0
    d = sicht_h / 2 / math.tan(math.radians(fov / 2))
    mitte_y = sicht_h / 2 - 0.45
    z = zahlen()
    bilder = []
    for nr, reihe in enumerate(reihen):
        leer()
        x = -gesamt / 2 + 0.3
        figur("hunter", x + 0.4, 0.0, 0.0)
        stellen = [("Jaeger 1,80", x + 0.4)]
        x += 1.15
        figur("gorm", x + 1.3, 0.0, 0.0)
        stellen.append(("Gorm 3,12", x + 1.3))
        x += 2.85
        for n in reihe:
            breite = z[n]["masse"][0]
            stueck(n, x + breite / 2, 0.0, 0.0, y=(2.6 if n == "haengekette" else 0.0))
            stellen.append(("%s %.2f" % (NAMEN[n], z[n]["masse"][1]), x + breite / 2))
            x += breite + 0.45
        img = aufnahme((0.0, mitte_y + 1.6, d), (0.0, mitte_y, 0.0), fov, (W, H), "hell", grund=(1, 2, 3), heller=1.35)
        leer_ = np.all(np.abs(img - (1, 2, 3)) < 2, axis=2)
        img = np.where(leer_[..., None], np.tile(np.array((58, 52, 66), float), (H, W, 1)), img)
        for k, (s, mx) in enumerate(stellen):
            px = int(W / 2 + mx / gesamt * W)
            text(img, s, max(0, px - len(s) * 4), H - 24 - 18 * (k % 2), 14)
        bilder.append([titel(img, "Selber Massstab (Hoehe in m); Jaeger und Gorm aus assets/models")])
    speichern(raster(bilder), "groessen", haupt=True)


# ================================================================================================================ Kneif
def kneif_bild(img, faktor=8):
    h, w = img.shape[0] // faktor * faktor, img.shape[1] // faktor * faktor
    a = img[:h, :w].reshape(h // faktor, faktor, w // faktor, faktor, 3).mean((1, 3))
    return np.round(np.repeat(np.repeat(a, faktor, 0), faktor, 1))


def nah(name, groesse=(600, 440), ordner=MODELL):
    """Ein Stueck unter Spielbedingungen aus 4 m (Augen 1,6 m), fuer Nahblatt und Kneif-Test."""
    leer()
    h = zahlen()[name]["masse"][1]
    raum(3.5, -9.0, 4.5)
    wandflaeche(-3.5, 3.5, 0.0, DECKE, -2.0, "catacomb_wall_f")
    wand = name.startswith("wand")
    stueck(name, 0.0, -2.0 if wand else 0.0, 0.0 if wand or name == "gittertuer" else DREH.get(name, 20), ordner=ordner)
    dist = {"wand_ketten_gorm": 4.6, "gittertuer": 4.4, "wand_ketten": 3.0, "strohbett": 2.6, "eisenkaefig": 3.6,
            "haengekette": 3.2, "kerkerkette": 2.0, "teller": 1.4}[name]
    zd = dist - 2.0 if wand else dist
    ziel_y = {"haengekette": DECKE - 1.0, "teller": 0.1, "kerkerkette": 0.1, "strohbett": 0.3}.get(name, h * 0.5)
    return aufnahme((0.0, 1.6, zd), (0.0, ziel_y, -2.0 if wand else 0.0), 58, groesse, "spiel")


def kneif():
    ab = abnahmebild()
    zellen = []
    for name in ALLE:
        zellen.append(titel(kneif_bild(nah(name, (424, 312))), NAMEN[name], 14))
    speichern(raster([[titel(kneif_bild(ab), "Kneif-Test 1/8 der Zelle (abnahme.png)")],
                      [raster([zellen[0:4], zellen[4:8]])]]), "kneiftest", haupt=True)


def nahblatt():
    zellen = [titel(nah(n), NAMEN[n], 17) for n in ALLE]
    speichern(raster([zellen[0:3], zellen[3:6], zellen[6:8]]), "nahblatt")


# ============================================================================================================== Uebrige
def ansichten():
    for name in ALLE:
        leer()
        P.bauen(name, FLACH, schattiert=False)
    for name in ALLE:
        def szene(raum_=None, ende=None):
            leer()
        B.szene = szene
        B.stueck = lambda n, x=0.0, z=0.0, gier=0.0, ordner=MODELL: stueck(n, x, z, gier, y=(2.05 if n == "haengekette"
                                                                                             else 0.0), ordner=ordner)
        B.ansichten(name, zahlen()[name])


def spiel():
    z = zahlen()
    for name in ALLE:
        h = z[name]["masse"][1]
        bilder = []
        for dist in (2.0, 4.0, 9.0):
            leer()
            raum(3.5, -12.0, 9.5)
            wandflaeche(-3.5, 3.5, 0.0, DECKE, -2.0, "catacomb_wall_f")
            wand = name.startswith("wand")
            stueck(name, 0.0, -2.0 if wand else 0.0, 0.0 if wand else DREH.get(name, 20))
            zd = dist - 2.0 if wand else dist
            ziel = 2.6 if name == "haengekette" else {2.0: h * 0.55, 4.0: h * 0.6, 9.0: 1.0}[dist]
            img = aufnahme((0.0, 1.6, zd), (0.0, min(ziel, 2.2), -2.0 if wand else 0.0), 70, (854, 480), "spiel")
            bilder.append(titel(img, "%s, %d m - Nachbau, kein Spielbild" % (NAMEN[name], dist), 15))
        speichern(raster([[b] for b in bilder]), "spiel_" + name)


def bestand():
    """Neue Stuecke neben Modellen aus dem Spiel: Gittertuer neben Fallgitter und verschlossener Tuer, Kaefig und
    Ketten neben Truhe und Fass-artigen Bestandsstuecken (Waechter-Haken von Gorm)."""
    def stellen():
        laden(os.path.join(ASSETS, "portcullis.glb"), -5.0, 0.0, 0.0, weich=False)
        stueck("gittertuer", -3.0, 0.0, 0.0)
        laden(os.path.join(ASSETS, "door_locked.glb"), -1.0, 0.0, 0.0, weich=False)
        stueck("wand_ketten", 1.3, -0.1, 0.0)
        laden(os.path.join(ASSETS, "chest.glb"), 3.2, 0.2, 0.0, weich=False)
        stueck("eisenkaefig", 4.8, 0.0, -15.0)

    leer()
    stellen()
    hell = aufnahme((0.0, 2.6, 17.0), (0.0, 1.55, 0.0), 24, (1600, 620), "hell", grund=(46, 40, 52))
    hell = titel(hell, "Bestand: Fallgitter (links) | Gittertuer NEU | verschlossene Tuer | Ketten NEU | Truhe | "
                       "Kaefig NEU", 17)
    leer()
    raum(6.6, -9.0, 7.5)
    wandflaeche(-6.6, 6.6, 0.0, DECKE, -0.2, "catacomb_wall_f")
    stellen()
    spiel_ = aufnahme((0.0, 1.6, 6.0), (0.0, 1.2, 0.0), 70, (854, 480), "spiel")
    speichern(raster([[hell], [titel(spiel_, "dasselbe unter Spielbedingungen - kein Spielbild")]]), "bestand")


def texturen():
    zellen = []
    for name in ALLE:
        a = psx.load_png(os.path.join(MODELL, name + ".png"))[::-1]
        h, w = a.shape[:2]
        k = 2 if w >= 256 else 3
        a = np.repeat(np.repeat(a, k, 0), k, 1)
        a = np.concatenate([np.full((24, a.shape[1], 3), 24.0), a], 0)
        text(a, "%s %dx%d (x%d)" % (NAMEN[name], w, h, k), 2, 0, 14)
        zellen.append(a)
    speichern(raster([zellen[0:3], zellen[3:6], zellen[6:8]], 10, (24, 24, 24)), "texturen")


def ohne_motiv():
    """Art Bible Regel 37: die Ketten-Waende auch ohne Strichliste, Kratzer und Risse."""
    ordner = os.path.join(TMP, "ohne_motiv")
    leer()
    P.MOTIV[0] = False
    for name in ("wand_ketten", "wand_ketten_gorm"):
        P.bauen(name, ordner)
    P.MOTIV[0] = True
    zellen = []
    for name in ("wand_ketten", "wand_ketten_gorm"):
        zellen.append([titel(nah(name), NAMEN[name] + " - mit Motiv (Empfehlung)", 16),
                       titel(nah(name, ordner=ordner), NAMEN[name] + " - ohne Motiv", 16)])
    speichern(raster(zellen), "motiv_varianten")


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    nur = argv[argv.index("--nur") + 1].split(",") if "--nur" in argv else None
    os.makedirs(BLATT, exist_ok=True)
    os.makedirs(TMP, exist_ok=True)
    psx.TMP = os.path.join(TMP, "passes")
    for key, fn in (("abnahme", abnahme), ("gitter", gitter), ("neun", neun), ("groessen", groessen),
                    ("kneif", kneif), ("nahblatt", nahblatt), ("ansichten", ansichten), ("spiel", spiel),
                    ("bestand", bestand), ("texturen", texturen), ("ohne_motiv", ohne_motiv)):
        if nur is None or key in nur:
            fn()
    if nur and "abdeckung" in nur:
        abdeckung()
    shutil.rmtree(TMP, ignore_errors=True)


if __name__ == "__main__":
    main()
