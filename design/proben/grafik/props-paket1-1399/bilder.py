"""Beurteilungsbilder Props Paket 1 (#1399). Kein Spielbild: Blender-Nachbau von Licht, Nebel und 15-Bit-Punktmuster (psx).

Aufruf: blender --background --python bilder.py [-- --nur abnahme,groessen,...]     Ziel: blaetter/
Braucht die fertigen Modelle in modell/ (props.py). TEMP/TMP auf einen freien Ordner setzen.
Blaetter: palette, texturen, ansicht_<stueck> (vorn, Seite, hinten, schraeg oben, ohne/mit Schattierung),
spiel_<stueck> (2 m, 4 m, 10 m je 854 x 480), abnahme (alle acht im Raum, 854 x 480), umriss_10m, groessen, bestand.
"""
import json
import math
import os
import sys
import tempfile

import blf
import bpy
import imbuf
import numpy as np

HIER = os.path.dirname(os.path.abspath(__file__))
WURZEL = os.path.abspath(os.path.join(HIER, "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(WURZEL, "tools", "models"))
sys.path.insert(0, HIER)
sys.dont_write_bytecode = True
import psx  # noqa: E402
import props as P  # noqa: E402
from psx import G, V, MATS  # noqa: E402

ZIEL = os.path.join(HIER, "blaetter")
MODELL = os.path.join(HIER, "modell")
TMP = os.path.join(tempfile.gettempdir(), "props1399")
FLACH = os.path.join(TMP, "flach")
NAMEN = {"fass": "Fass", "kuerbis": "Kuerbis", "kistenstapel": "Kistenstapel", "tisch": "Tisch mit Kram",
         "stuhl": "Stuhl", "eimer": "Eimer", "urne": "Urne", "kerzenstaender": "Kerzenstaender"}
NEBEL = np.array(psx.FOG_COLOR, float)


# ============================================================================================================== Werkzeuge
def speichern(img, name):
    psx.save_png(img[::-1], os.path.join(ZIEL, name + ".png"))


def text(img, s, x, y, size=16, farbe=(235, 230, 240)):
    f = blf.load("C:/Windows/Fonts/arial.ttf")
    blf.size(f, size)
    w, _ = blf.dimensions(f, s)
    bw, bh = int(w) + 8, int(size * 1.6)
    ib = imbuf.new((bw, bh))
    blf.color(f, 1, 1, 1, 1)
    blf.position(f, 4, int(size * 0.4), 0)
    with blf.bind_imbuf(f, ib):
        blf.draw_buffer(f, s)
    pfad = os.path.join(TMP, "txt.png")
    ib.filepath = pfad
    imbuf.write(ib)
    im = bpy.data.images.load(pfad)
    im.colorspace_settings.name = "Non-Color"
    a = np.array(im.pixels[:], np.float32).reshape(bh, bw, 4)[::-1, :, 3]
    bpy.data.images.remove(im)
    hh, ww = img.shape[:2]
    ye, xe = min(hh, y + bh), min(ww, x + bw)
    if ye <= y or xe <= x:
        return
    m = a[:ye - y, :xe - x][..., None]
    img[y:ye, x:xe] = img[y:ye, x:xe] * (1 - m) + np.array(farbe, float) * m


def titel(img, s, groesse=15):
    img = img.copy()
    img[0:int(groesse * 1.6), :] *= 0.4
    text(img, s, 3, 0, groesse)
    return img


def raster(zeilen, abstand=5, farbe=(70, 62, 78)):
    reihen = []
    for r in zeilen:
        h = max(a.shape[0] for a in r)
        teile = []
        for a in r:
            if a.shape[0] < h:
                a = np.concatenate([a, np.full((h - a.shape[0], a.shape[1], 3), farbe, float)], 0)
            teile += [a, np.full((h, abstand, 3), farbe, float)]
        reihen.append(np.concatenate(teile[:-1], 1))
    w = max(r.shape[1] for r in reihen)
    aus = []
    for r in reihen:
        r = np.concatenate([r, np.full((r.shape[0], w - r.shape[1], 3), farbe, float)], 1)
        aus += [r, np.full((abstand, w, 3), farbe, float)]
    return np.concatenate(aus[:-1], 0)


def bild_laden(pfad):
    im = bpy.data.images.load(pfad, check_existing=True)
    return im


def stein(name):
    return bpy.data.images.load(os.path.join(WURZEL, "assets", "textures", name + ".png"), check_existing=True)


def szene(raum=None, ende=None):
    """Leere Szene, wahlweise Raum: raum = (halbe Breite, Hoehe, back, front) wie psx.build_room; ende = z der Stirnwand."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    MATS.clear()
    if raum:
        half, hoehe, back, front = raum
        psx.build_room({"floor": stein("catacomb_floor"), "wall": stein("catacomb_wall"),
                        "ceiling": stein("catacomb_ceiling")}, half=half, height=hoehe, back=back, front=front)
        if ende is not None:
            stirnwand(half, hoehe, ende, "catacomb_wall_b")


def stirnwand(half, hoehe, z, textur):
    n = int(round(2 * half / 0.25))
    m = int(round(hoehe / 0.25))
    verts, uvs, faces = [], [], []
    for i in range(n):
        for j in range(m):
            o = len(verts)
            for a, b in ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)):
                x, y = -half + a * 0.25, b * 0.25
                verts.append(G(V(x, y, z)))
                uvs.append((a * 0.25, b * 0.25))
            faces.append((o, o + 1, o + 2, o + 3))
    me = bpy.data.meshes.new("stirn")
    me.from_pydata(verts, [], faces)
    uv = me.uv_layers.new(name="UVMap")
    for li, q in enumerate(uvs):
        uv.data[li].uv = q
    ob = bpy.data.objects.new("stirn", me)
    bpy.context.scene.collection.objects.link(ob)
    me.materials.append(psx.pass_material("stirn", stein(textur)))
    ob["smooth"] = False
    bpy.context.view_layer.update()
    psx.write_light(ob)


def laden(pfad, x=0.0, z=0.0, gier=0.0, y=0.0, weich=True):
    """glb in die Szene stellen, Materialien auf die Durchgangs-Materialien umstellen. Liefert die Netze."""
    vorher = set(bpy.context.scene.objects)
    bpy.ops.import_scene.gltf(filepath=pfad)
    neu = [o for o in bpy.context.scene.objects if o not in vorher]
    halter = bpy.data.objects.new("halter", None)
    bpy.context.scene.collection.objects.link(halter)
    for o in neu:
        if o.parent is None:
            o.parent = halter
    halter.location = G(V(x, y, z))
    halter.rotation_euler = (0, 0, math.radians(gier))
    bpy.context.view_layer.update()
    netze = [o for o in neu if o.type == "MESH"]
    for o in netze:
        for i, slot in enumerate(list(o.material_slots)):
            bild = next((n.image for n in slot.material.node_tree.nodes if n.type == "TEX_IMAGE"), None)
            if bild is None:
                c = slot.material.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value
                bild = bpy.data.images.new("farbe", 2, 2)
                bild.pixels = [v ** (1 / 2.2) if k % 4 != 3 else 1.0 for _ in range(4) for k, v in enumerate(c)]
            o.data.materials[i] = psx.pass_material("m_%s_%d_%d" % (o.name, i, len(MATS)), bild)
        o["smooth"] = weich
        psx.write_light(o)
    return netze


def stueck(name, x=0.0, z=0.0, gier=0.0, ordner=MODELL):
    return laden(os.path.join(ordner, name + ".glb"), x, z, gier)


def aufnahme(ort, ziel, fov, groesse, modus, grund=None, heller=1.3):
    cam = psx.camera()
    psx.setup_render(*groesse)
    cam.data.angle = math.radians(fov)
    psx.aim(cam, G(V(*ort)), G(V(*ziel)))
    p = psx.render_passes("p")
    if modus == "hell":
        base, light = p["base"][..., :3] * 255, p["light"][..., :1]
        deck = p["base"][..., 3:4] > 0.5
        img = np.where(deck, np.clip(base * light * heller, 0, 255), NEBEL if grund is None else np.asarray(grund, float))
    else:
        img = psx.compose(p, "spiel")
    bpy.data.objects.remove(cam)
    return np.round(img[::-1])


def kennzahlen():
    with open(os.path.join(MODELL, "kennzahlen.json"), encoding="utf-8") as f:
        return {z["name"]: z for z in json.load(f)}


# ================================================================================================================ Blaetter
def palette():
    d = json.load(open(os.path.join(HIER, "palette.json"), encoding="utf-8"))
    reihen = [(r["name"], r["farben"], "Grund") for r in d["grund"]] + [(r["name"], r["farben"], "Akzent") for r in d["akzent"]]
    tabu = [("Blut", (225, 58, 48)), ("Vampirisch", (175, 25, 35)), ("Legendaer", (214, 120, 40)),
            ("Episch", (128, 72, 176)), ("Selten", (64, 112, 190)), ("Gewoehnlich", (84, 140, 72))]
    bw, bh = 108, 62
    img = np.full((70 + (len(reihen) + 2) * (bh + 8), 150 + 8 * bw, 3), 24.0)
    text(img, "Prop-Palette, erste Fassung (RGB je Stufe). Unten: tabu, nur zum Vergleich.", 12, 8, 19)
    y = 44
    for name, farben, art in reihen:
        text(img, name, 12, y + 8, 18)
        text(img, art, 12, y + 34, 13, (160, 155, 170))
        for i, c in enumerate(farben):
            x = 150 + i * bw
            img[y:y + 40, x:x + bw - 4] = c
            text(img, "%d,%d,%d" % tuple(c), x, y + 40, 13, (210, 205, 220))
        y += bh + 8
    y += 24
    text(img, "Tabu", 12, y + 8, 18, (255, 150, 140))
    for i, (name, c) in enumerate(tabu):
        x = 150 + i * bw
        img[y:y + 40, x:x + bw - 4] = c
        text(img, name, x, y + 40, 13)
    speichern(img[:y + bh + 6], "palette")


def texturen():
    zeilen, z = [], []
    for name in P.STUECKE:
        a = psx.load_png(os.path.join(MODELL, name + ".png"))[::-1]
        k = 4
        a = np.repeat(np.repeat(a, k, 0), k, 1)
        a = np.concatenate([np.full((24, a.shape[1], 3), 24.0), a], 0)
        text(a, "%s  %d x %d (x4)" % (NAMEN[name], a.shape[1] // k, (a.shape[0] - 24) // k), 2, 0, 15)
        z.append((name, a))
    d = dict(z)
    zeilen = [[d["fass"], d["tisch"]], [d["kistenstapel"], d["kuerbis"], d["stuhl"]],
              [d["eimer"], d["urne"], d["kerzenstaender"]]]
    speichern(raster(zeilen, 10, (24, 24, 24)), "texturen")


def ansichten(name, zahl):
    w, h, t = zahl["masse"]
    r = 0.5 * math.sqrt(w * w + h * h + t * t)
    fov, groesse = 30, (330, 310)
    d = r / math.sin(math.radians(fov / 2)) * 1.12                          # Luft fuer Titel und Fuesse
    mitte = (0.0, h / 2, 0.0)

    def blick(az, hoch, ordner=MODELL):
        szene()
        stueck(name, ordner=ordner)
        a, e = math.radians(az), math.radians(hoch)
        ort = (math.sin(a) * math.cos(e) * d, h / 2 + math.sin(e) * d, math.cos(a) * math.cos(e) * d)
        return aufnahme(ort, mitte, fov, groesse, "hell")

    oben = [titel(blick(0, 8), "%s: vorn" % NAMEN[name]), titel(blick(90, 8), "Seite"),
            titel(blick(180, 8), "hinten"), titel(blick(35, 33), "schraeg oben")]
    unten = [titel(blick(35, 20, FLACH), "ohne gebackene Schattierung"), titel(blick(35, 20), "mit Schattierung")]
    speichern(raster([oben, unten]), "ansicht_" + name)


def spielbilder(name, zahl):
    h = zahl["masse"][1]
    bilder = []
    for dist in (2.0, 4.0, 10.0):
        szene((3.0, 3.5, -12.0, 3.0), ende=-3.0)
        stueck(name, 0.0, 0.0, 20.0)
        ziel = {2.0: h * 0.55, 4.0: h * 0.7, 10.0: 1.2}[dist]
        img = aufnahme((0.0, 1.6, dist), (0.0, ziel, 0.0), 70, (854, 480), "spiel")
        bilder.append([titel(img, "%s, %d m, Augen 1,6 m - Blender-Nachbau, kein Spielbild" % (NAMEN[name], dist))])
    speichern(raster(bilder), "spiel_" + name)


def abnahme():
    szene((3.5, 4.5, -7.0, 3.25), ende=-3.25)
    for name, x, z, gier in (("kistenstapel", -2.35, -2.3, 24), ("tisch", 0.15, -1.9, -6), ("stuhl", -1.0, -1.65, 62),
                             ("fass", 1.75, -2.25, 12), ("kerzenstaender", 2.55, -1.55, -15), ("urne", -1.55, -0.55, 0),
                             ("kuerbis", -0.45, -0.3, 25), ("eimer", 1.3, -0.45, -30)):
        stueck(name, x, z, gier)
    img = aufnahme((0.0, 1.6, 1.9), (0.0, 0.55, -1.4), 70, (854, 480), "spiel")
    speichern(img, "abnahme_spielaufloesung")
    gross = np.repeat(np.repeat(img, 2, 0), 2, 1)
    speichern(titel(gross, "Abnahmebild #1399, 854 x 480 (x2) - Blender-Nachbau mit Katakomben-Texturen, kein Spielbild", 18),
              "abnahme")


def umriss():
    szene((7.0, 4.5, -13.0, 2.0), ende=-2.0)
    for i, name in enumerate(P.STUECKE):
        stueck(name, -5.6 + i * 1.6, 0.0, 20.0)
    echt = aufnahme((0.0, 1.6, 10.0), (0.0, 0.7, 0.0), 70, (854, 480), "spiel")
    ausschnitt = echt[180:330, 180:674]
    lupe = np.repeat(np.repeat(ausschnitt, 3, 0), 3, 1)
    speichern(raster([[titel(echt, "Alle acht aus 10 m, 854 x 480, 70 Grad - kein Spielbild")],
                      [titel(lupe, "Ausschnitt x3")]]), "umriss_10m")


def groessen(zahlen):
    reihe = list(P.STUECKE)
    abstand = 0.28
    breiten = [zahlen[n]["masse"][0] for n in reihe]
    jaeger = 0.8
    gesamt = sum(breiten) + jaeger + abstand * len(reihe) + 0.6
    W, H = 1720, 430
    sicht_h = gesamt / (W / H)
    fov = 14.0
    d = sicht_h / 2 / math.tan(math.radians(fov / 2))
    mitte_y = sicht_h / 2 - 0.16
    szene()
    x = -gesamt / 2 + 0.3
    netze = laden(os.path.join(WURZEL, "assets", "models", "hunter.glb"), x + jaeger / 2, 0.0, 0.0)
    hoch = max((o.matrix_world @ v.co).z for o in netze for v in o.data.vertices)
    stellen = [("Jaeger %.2f m" % hoch, x + jaeger / 2)]
    x += jaeger + abstand
    for n, b in zip(reihe, breiten):
        stueck(n, x + b / 2, 0.0, 0.0)
        stellen.append(("%s %.2f" % (NAMEN[n], zahlen[n]["masse"][1]), x + b / 2))
        x += b + abstand
    grund = np.array((58, 52, 66), float)
    img = aufnahme((0.0, mitte_y, d), (0.0, mitte_y, 0.0), fov, (W, H), "hell", grund=(1, 2, 3))
    leer = np.all(np.abs(img - (1, 2, 3)) < 2, axis=2)
    hg = np.tile(grund, (H, W, 1))
    for y in (0.0, 0.5, 1.0, 1.5, 1.8):
        zeile = int(round(H / 2 - (y - mitte_y) / sicht_h * H))
        hg[zeile:zeile + 1, :] = (150, 140, 160) if y != 1.8 else (215, 195, 120)
        text(hg, "%.1f m" % y, 4, zeile - 20, 13)
    img = np.where(leer[..., None], hg, img)
    for s, mx in stellen:
        px = int(W / 2 + mx / gesamt * W)
        text(img, s, max(0, px - len(s) * 4), H - 24, 14)
    speichern(titel(img, "Groessenvergleich im selben Massstab (Hoehe in m) - Jaeger aus assets/models/hunter.glb"), "groessen")


def bestand():
    """Neue Stuecke neben Modellen aus dem Spiel: gleiche Kamera, gleiches Licht."""
    A = os.path.join(WURZEL, "assets", "models")

    def stellen():
        laden(os.path.join(A, "chest.glb"), -3.0, 0.0, 0.0, weich=False)
        stueck("kistenstapel", -1.45, 0.0, 0.0)
        stueck("fass", -0.15, 0.0, 0.0)
        stueck("tisch", 1.3, -0.1, 0.0)
        stueck("kerzenstaender", 2.5, 0.0, 0.0)
        laden(os.path.join(A, "well_of_sirius_bereit.glb"), 4.0, -0.3, 0.0, weich=False)

    szene()
    stellen()
    hell = aufnahme((0.45, 1.8, 7.6), (0.45, 0.65, 0.0), 30, (1600, 560), "hell", grund=(46, 40, 52))
    hell = titel(hell, "Bestand: Truhe (links) und Brunnen (rechts) - dazwischen Kistenstapel, Fass, Tisch, Kerzenstaender", 17)
    szene((4.5, 4.5, -8.0, 2.5), ende=-2.5)
    stellen()
    spiel = aufnahme((0.45, 1.6, 4.0), (0.45, 0.6, 0.0), 70, (854, 480), "spiel")
    speichern(raster([[hell], [titel(spiel, "dasselbe unter Spielbedingungen (4 m) - kein Spielbild")]]), "bestand")


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    nur = argv[argv.index("--nur") + 1].split(",") if "--nur" in argv else None
    os.makedirs(ZIEL, exist_ok=True)
    os.makedirs(TMP, exist_ok=True)
    psx.TMP = os.path.join(TMP, "passes")
    zahlen = kennzahlen()

    def dran(n):
        return nur is None or n in nur

    if dran("ansichten") or (nur and any(n.startswith("ansicht_") for n in nur)):
        for name in P.STUECKE:                                    # Vergleichsstand ohne gebackene Schattierung
            if dran("ansichten") or "ansicht_" + name in nur:
                szene()
                P.bauen(name, FLACH, schattiert=False)
    if dran("palette"):
        szene()
        palette()
    if dran("texturen"):
        szene()
        texturen()
    for name in P.STUECKE:
        if dran("ansichten") or (nur and "ansicht_" + name in nur):
            ansichten(name, zahlen[name])
        if dran("spiel") or (nur and "spiel_" + name in nur):
            spielbilder(name, zahlen[name])
    if dran("abnahme"):
        abnahme()
    if dran("umriss"):
        umriss()
    if dran("groessen"):
        groessen(zahlen)
    if dran("bestand"):
        bestand()


if __name__ == "__main__":
    main()
