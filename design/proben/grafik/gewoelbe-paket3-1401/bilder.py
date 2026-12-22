"""Bilder zum Probestueck #1401. In Blender nachgestellt, KEINE Spielbilder: gleiche Helligkeit je Flaeche, Laterne, Nebel,
15 Bit und 4x4-Punktmuster wie im Spiel (tools/models/psx.py), aber ohne Fackeln, Effekte und HUD.

Aufruf wie modelle_bauen.py: ... --python bilder.py -- <Zielordner> <Bild> [<Bild> ...]; ohne Bild werden alle gebaut.
"""

import importlib.util
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix

HIER = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HIER, "..", "..", "..", ".."))
sys.path[:0] = [os.path.join(ROOT, "tools", "models"), HIER]

import column_base as cb  # noqa: E402
import psx  # noqa: E402
import szenen  # noqa: E402

MODELLE = os.path.join(HIER, "modelle")
BESTAND = os.path.join(ROOT, "assets", "models")
TEX = os.path.join(ROOT, "assets", "textures")
VORLAGE = {}
ZAEHLER = [0]


def leer():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    psx.MATS.clear()
    VORLAGE.clear()


def vorlage(name, ordner):
    if (name, ordner) not in VORLAGE:
        vorher = set(bpy.data.objects)
        bpy.ops.import_scene.gltf(filepath=os.path.join(ordner, name + ".glb"))
        neu = [o for o in bpy.data.objects if o not in vorher]
        teile = []
        bpy.context.view_layer.update()
        for o in neu:
            if o.type != "MESH":
                continue
            bild = [n.image for m in o.data.materials for n in m.node_tree.nodes if n.type == "TEX_IMAGE"][0]
            me = o.data.copy()
            me.transform(o.matrix_world)
            me.materials.clear()
            me.materials.append(psx.pass_material("m_" + name + o.name, bild))
            teile.append(me)
        for o in neu:
            bpy.data.objects.remove(o)
        VORLAGE[(name, ordner)] = teile
    return VORLAGE[(name, ordner)]


def stelle(name, ort, grad=0, ordner=MODELLE):
    out = []
    for me in vorlage(name, ordner):
        o = bpy.data.objects.new(name, me.copy())
        o.matrix_world = Matrix.Translation(psx.G(ort)) @ Matrix.Rotation(math.radians(grad), 4, "Z")
        o["smooth"] = False
        bpy.context.scene.collection.objects.link(o)
        bpy.context.view_layer.update()
        psx.write_light(o)
        out.append(o)
    return out


def flaeche(datei, a, b, c, d, uv):
    """Rechteck mit einer Kachel des Spiels, 1 m je Wiederholung."""
    schluessel = ("tex", datei)
    if schluessel not in VORLAGE:
        VORLAGE[schluessel] = psx.pass_material("t_" + datei, bpy.data.images.load(os.path.join(TEX, datei)))
    me = bpy.data.meshes.new("flaeche")
    me.from_pydata([psx.G(p) for p in (a, b, c, d)], [], [(0, 1, 2, 3)])
    lage = me.uv_layers.new()
    for l, q in zip(lage.data, uv):
        l.uv = q
    me.materials.append(VORLAGE[schluessel])
    o = bpy.data.objects.new("flaeche", me)
    o["smooth"] = False
    bpy.context.scene.collection.objects.link(o)
    bpy.context.view_layer.update()
    psx.write_light(o)


def raum(h, w=6.0, decke=False, wand="_b"):
    """Vier Waende (nach innen), Boden, auf Wunsch flache Decke; Kacheln der Katakomben.
    Eine Wandkachel je Raum wie im Spiel; _b hat die groessten, ruhigsten Quader und passt zu den Trommeln."""
    B, D = "catacomb_floor.png", "catacomb_ceiling.png"
    flaeche(B, (-w, 0, w), (w, 0, w), (w, 0, -w), (-w, 0, -w), [(-w, -w), (w, -w), (w, w), (-w, w)])
    if decke:
        flaeche(D, (-w, h, -w), (w, h, -w), (w, h, w), (-w, h, w), [(-w, -w), (w, -w), (w, w), (-w, w)])
    for s in range(4):
        c, n = [(1, 0), (0, 1), (-1, 0), (0, -1)][s]
        p = lambda u, y: (u * c + w * n, y, u * n - w * c)           # noqa: E731
        flaeche("catacomb_wall%s.png" % wand, p(-w, 0), p(w, 0), p(w, h), p(-w, h), [(-w, 0), (w, 0), (w, h), (-w, h)])


def boden(gr=8):
    flaeche("catacomb_floor.png", (-gr, 0, gr), (gr, 0, gr), (gr, 0, -gr), (-gr, 0, -gr), [(-gr, -gr), (gr, -gr), (gr, gr), (-gr, gr)])


def foto(ort, ziel, groesse=(854, 480), art="spiel", winkel=70, ortho=None, hell=1.0):
    ZAEHLER[0] += 1
    psx.setup_render(*groesse)
    cam = psx.camera()
    if ortho:
        cam.data.type = "ORTHO"
        cam.data.ortho_scale = ortho
    else:
        cam.data.angle = math.radians(winkel)
    psx.aim(cam, psx.G(ort), psx.G(ziel))
    p = psx.render_passes("g1401")
    bpy.data.objects.remove(cam)
    if art == "spiel":
        return psx.compose(p, "spiel")[::-1]
    basis = p["base"][..., :3] * 255 * p["light"][..., :1] * hell
    return np.where(p["base"][..., 3:4] > 0.5, np.clip(basis, 0, 255), cb.BG)[::-1]


def szene(liste, ordner=MODELLE):
    for name, ort, grad in liste:
        stelle(name, ort, grad, ordner)


def mit_text(bild, zeile):
    bild = np.array(bild, float)
    cb.text(bild, zeile, 6, 4, 16)
    return bild


def ansichten(name, zelle=250, ordner=MODELLE, richtungen=None):
    """Vorn, Seite, hinten, schraeg oben, schraeg unten; gleicher Abstand, Helligkeit je Flaeche wie im Spiel, ohne Nebel."""
    leer()
    teile = stelle(name, (0, 0, 0), 0, ordner)
    P = np.array([psx.to_game(o.matrix_world @ v.co) for o in teile for v in o.data.vertices])
    mitte = (P.min(0) + P.max(0)) / 2
    gross = np.linalg.norm(P.max(0) - P.min(0))
    out = []
    for r in richtungen or ((0, 0.12, 1), (1, 0.12, 0), (0, 0.12, -1), (0.75, 0.7, 0.75), (0.6, -0.75, 0.8)):
        r = np.array(r, float) / np.linalg.norm(r)
        out.append(foto(mitte + r * gross * 1.75, mitte, (zelle, zelle), art="hell", winkel=36, hell=1.35))
    return out


def blatt(namen, zelle=250, spalten=None):
    reihen = []
    for n in namen:
        z = np.concatenate(ansichten(n, zelle, richtungen=spalten), axis=1)
        reihen.append(leiste(z, "%s, %d Dreiecke      vorn / Seite / hinten / schräg oben / schräg unten" % (n.replace("_", " "), dreiecke(n))))
    return np.concatenate(reihen, axis=0)


def leiste(bild, zeile, hoch=24):
    """Textstreifen ueber dem Bild, damit keine Schrift auf dem Stueck liegt."""
    oben = np.empty((hoch, bild.shape[1], 3))
    oben[:] = cb.BG
    cb.text(oben, zeile, 6, 1, 15)
    return np.concatenate([oben, np.asarray(bild, float)[..., :3]], axis=0)


def dreiecke(name, ordner=MODELLE):
    return sum(len(p.vertices) - 2 for me in vorlage(name, ordner) for p in me.polygons)


def tafel(felder, spalten, luecke=8):
    """Gleich grosse Bilder als Tafel."""
    leer_ = np.empty_like(felder[0])
    leer_[:] = cb.BG
    felder = felder + [leer_] * (-len(felder) % spalten)
    quer = np.empty((felder[0].shape[0], luecke, 3))
    quer[:] = cb.BG
    reihen = []
    for i in range(0, len(felder), spalten):
        z = []
        for f in felder[i:i + spalten]:
            z += [f, quer]
        reihen.append(np.concatenate(z[:-1], axis=1))
    return np.concatenate(reihen, axis=0)



BILDER = {}


def bild(f):
    BILDER[f.__name__] = f
    return f


@bild
def abnahme_raum6():
    leer()
    raum(6)
    szene(szenen.raum6())
    return foto((-1.0, 1.6, 5.2), (0.6, 2.7, -2.0))


@bild
def abnahme_raum8():
    leer()
    raum(8)
    szene(szenen.raum8())
    return foto((0.3, 1.6, 3.4), (-0.2, 2.7, -4.0))


@bild
def raumbild_6():
    """Ganzer Raum aus rund 10 m, Blick aus der Ecke."""
    leer()
    raum(6)
    szene(szenen.raum6())
    return foto((-4.2, 1.6, 5.0), (1.2, 2.5, -4.0))


@bild
def raumbild_8():
    leer()
    raum(8)
    szene(szenen.raum8())
    return foto((-4.6, 1.6, 5.2), (0.6, 2.8, -3.0))


@bild
def raum6_feld8():
    leer()
    raum(6, 8.0)
    szene(szenen.halle6())
    return foto((3.4, 1.6, 7.2), (-1.0, 2.7, -3.0))


def _klein(liste, h, ort, ziel, zeile, groesse=(640, 360), w=6.0):
    leer()
    raum(h, w)
    szene(liste)
    return leiste(foto(ort, ziel, groesse), zeile)


@bild
def varianten_emporen():
    a, b = (0.3, 1.6, 3.4), (-0.2, 2.7, -4.0)
    f = [("Stein A: Lettnergewölbe auf Säulen (Empfehlung)", szenen.raum8("stein_gewoelbe", "stein", "stein")),
         ("Stein B: Laufgang auf Kragsteinen", szenen.laufgang8("stein_kragstein", "stein")),
         ("Holz A: Unterzug von Säule zu Säule (Empfehlung)", szenen.raum8("holz_unterzug", "eisen", "holz")),
         ("Holz B: Ständer mit Kopfbändern", szenen.raum8("holz_staender", "eisen", "holz")),
         ("Holz C: Laufgang auf Streben", szenen.laufgang8("holz_streben", "eisen", "holz"))]
    f = [_klein(l, 8, a, b, z) for z, l in f]
    f.append(_klein(szenen.raum8("holz_unterzug", "stein", "stein"), 8, a, b, "Mischung: Holz A mit Steintreppe und Steingeländer"))
    return tafel(f, 2)


@bild
def varianten_saeulen():
    a, b = (-1.0, 1.6, 5.2), (0.6, 2.7, -2.0)
    return tafel([_klein(szenen.raum6("saeule_rund"), 6, a, b, "Säule A: Rundsäule aus Trommeln (Empfehlung)"),
                  _klein(szenen.raum6("saeule_buendel"), 6, a, b, "Säule B: Bündelpfeiler")], 2)


@bild
def gelaender_im_licht():
    """Lesbarkeit der Luecken: Stein und Eisen von unten aus 10 m und oben aus 3 m."""
    f = []
    for art, tr, emp in (("stein", "stein", "stein_gewoelbe"), ("eisen", "holz", "holz_unterzug")):
        for ort, ziel, wo in (((0.3, 1.6, 3.4), (-1.6, 3.0, -4), "von unten"), ((0.6, 4.6, -5.0), (-3.2, 3.2, -1.6), "von der Empore")):
            f.append(_klein(szenen.raum8(emp, art, tr), 8, ort, ziel, "Geländer %s, %s" % ("Stein" if art == "stein" else "Eisen", wo)))
    return tafel(f, 2)


def _grund(ordner, zeile):
    """Eisengelaender quer vor der Wand: links dunkler Grund (Kachel der Decke), rechts heller Quader, Kamera 4 m und 9 m."""
    out = []
    for weit in (4.0, 9.0):
        leer()
        boden(12)
        z = -1.0
        flaeche("catacomb_ceiling.png", (-9, 0, z), (0, 0, z), (0, 5, z), (-9, 5, z), [(-9, 0), (0, 0), (0, 5), (-9, 5)])
        flaeche("catacomb_wall_b.png", (0, 0, z), (9, 0, z), (9, 5, z), (0, 5, z), [(0, 0), (9, 0), (9, 5), (0, 5)])
        for x in (-2, 0, 2):
            stelle("gelaender_eisen_1", (x - 0.5, 0, 0), 0, ordner)
            stelle("gelaender_eisen_1", (x + 0.5, 0, 0), 0, ordner)
        for x in (-3, -1, 1, 3):
            stelle("endpfosten_eisen", (x, 0, 0), 0, ordner)
        out.append(foto((0.4, 1.6, weit), (0, 0.8, 0), (640, 360), winkel=70 if weit < 5 else 40))
    return leiste(np.concatenate(out, axis=1), zeile)


@bild
def eisen_vor_grund():
    """Vorher und nachher vor dunklem und hellem Grund."""
    return np.concatenate([_grund(os.path.join(os.environ["VORHER"], "modelle"), "Vorher (Runde 1): 4 m, 9 m mit engerem Blickwinkel"), _grund(MODELLE, "Nachher (Runde 2)")], axis=0)


@bild
def holz_vorher_nachher():
    """Gleiche Kamera, Runde 1 oben, Runde 2 unten. VORHER = Kopie von szenen.py und modelle/ aus Commit 6a3dbca0."""
    alt = importlib.util.spec_from_file_location("szenen_alt", os.path.join(os.environ["VORHER"], "szenen.py"))
    modul = importlib.util.module_from_spec(alt)
    alt.loader.exec_module(modul)
    f = []
    for sz, ordner, t in ((modul, os.path.join(os.environ["VORHER"], "modelle"), "Vorher (Runde 1)"), (szenen, MODELLE, "Nachher (Runde 2)")):
        for ort, ziel, wo in (((0.3, 1.6, 3.4), (-1.6, 3.0, -4), "von unten"), ((0.6, 4.6, -5.0), (-3.2, 3.2, -1.6), "von der Empore")):
            leer()
            raum(8)
            szene(sz.raum8("holz_unterzug", "eisen", "holz"), ordner)
            f.append(leiste(foto(ort, ziel), "%s: Holz A mit Eisengeländer, %s" % (t, wo)))
    return tafel(f, 2)


@bild
def treppe_an_der_wand():
    """Buendig an der Seitenwand, um die Wandsaeulen herumgebaut: schraeg, von vorn und von oben."""
    f = []
    for t, wahl in (("Stein", ("stein_gewoelbe", "stein", "stein")), ("Holz", ("holz_unterzug", "eisen", "holz"))):
        leer()
        raum(8)
        szene(szenen.raum8(*wahl))
        for ort, ziel, wo in (((1.0, 1.6, 0.9), (5.6, 1.7, 0.1), "vom Raum"), ((4.8, 1.6, 4.6), (4.9, 1.7, -2), "vor dem Antritt"),
                              ((4.6, 4.6, -4.6), (5.2, 2.0, 1.5), "von der Empore")):
            f.append(leiste(foto(ort, ziel, (640, 360)), "Treppe %s, %s" % (t, wo)))
    return tafel(f, 3)


ALT = [("column_intact", BESTAND), ("wall_pillar_room_a", BESTAND), ("ceiling_arch_a", BESTAND), ("stairs_spiral_a", BESTAND), ("portcullis", BESTAND)]


def _reihe(teile, hoch, massstab, luecke=0.5, blick=(0.5, 0.35, 1.0)):
    """Stuecke nebeneinander, alle im selben Massstab (orthografisch), auf einer Linie stehend."""
    leer()
    x, marken = 0.0, []
    for name, ordner, grad in teile:
        teil = stelle(name, (0, 0, 0), grad, ordner)
        P = np.array([psx.to_game(o.matrix_world @ v.co) for o in teil for v in o.data.vertices])
        r = np.array([blick[2], 0, -blick[0]]) / math.hypot(blick[0], blick[2])
        s = P @ r
        weg = r * (x - s.min()) + np.array([0, -P[:, 1].min(), 0])
        for o in teil:
            o.matrix_world = Matrix.Translation(psx.G(weg)) @ o.matrix_world
        marken.append((name, x + (s.max() - s.min()) / 2, ordner))
        x += s.max() - s.min() + luecke
    x -= luecke
    breite = 2 * int(x * massstab / 2 + 50)
    ziel = r * x / 2 + np.array([0, hoch / massstab / 2 - 0.9, 0])
    bild_ = foto(ziel + np.array(blick) / np.linalg.norm(blick) * 30, ziel, (breite, hoch), art="hell", ortho=hoch / massstab, hell=1.35)
    bild_ = np.array(bild_, float)
    for name, m, ordner in marken:
        t = name.replace("_", " ")
        cb.text(bild_, t, int(breite / 2 + (m - x / 2) * massstab - len(t) * 3.4), hoch - 24, 14)
    return bild_


@bild
def vergleich_bestand():
    """Oben Bestand aus assets/models, unten neu, alles im selben Massstab."""
    m = 72
    alt = _reihe([(n, o, 0) for n, o in ALT], 500, m, 1.3)
    neu = _reihe([(n, MODELLE, g) for n, g in (("saeule_rund_3", 0), ("saeule_buendel_3", 0), ("gewoelbefeld_4", 0), ("treppe_stein", 90), ("gelaender_eisen_2", 0))],
                 500, m, 0.8)
    voll = max(alt.shape[1], neu.shape[1])
    alt, neu = [np.concatenate([b, np.broadcast_to(np.array(cb.BG, float), (500, voll - b.shape[1], 3))], axis=1) for b in (alt, neu)]
    return np.concatenate([leiste(alt, "Im Spiel (Bestand), gleicher Maßstab"), leiste(neu, "Neu (#1401)")], axis=0)


UEBERSICHT = ["gewoelbefeld_4", "gewoelbefeld_8", "gurtbogen_4", "gurtbogen_8", "saeule_rund_3", "saeule_buendel_3", "halbsaeule_3", "trommel",
              "empore_stein_gewoelbe", "gurtbogen_empore", "empore_stein_kragstein", "treppe_stein", "empore_holz_unterzug", "empore_holz_staender",
              "empore_holz_streben", "treppe_holz", "gelaender_stein_2", "gelaender_stein_treppe", "endpfosten_stein", "treppenpfosten_stein",
              "gelaender_eisen_2", "gelaender_eisen_treppe", "endpfosten_eisen", "treppenpfosten_eisen"]


@bild
def uebersicht():
    f = []
    for n in UEBERSICHT:
        unten = n.startswith(("gewoelbefeld", "gurtbogen", "empore"))
        b = ansichten(n, 300, richtungen=[(0.6, -0.45, 0.8) if unten else (0.7, 0.45, 0.8)])[0]
        f.append(leiste(b, "%s: %d Dreiecke" % (n.replace("_", " "), dreiecke(n))))
    return tafel(f, 6)


def _gruppe(*namen):
    return lambda: blatt(namen)


BILDER["ansichten_gewoelbe"] = _gruppe("gewoelbefeld_4", "gewoelbefeld_8", "gurtbogen_4", "gurtbogen_8")
BILDER["ansichten_saeulen"] = _gruppe("saeule_rund_3", "saeule_buendel_3", "halbsaeule_3", "trommel")
BILDER["ansichten_emporen_stein"] = _gruppe("empore_stein_gewoelbe", "gurtbogen_empore", "empore_stein_kragstein")
BILDER["ansichten_emporen_holz"] = _gruppe("empore_holz_unterzug", "empore_holz_staender", "empore_holz_streben")
BILDER["ansichten_treppen"] = _gruppe("treppe_stein", "treppe_holz")
BILDER["ansichten_gelaender_stein"] = _gruppe("gelaender_stein_2", "gelaender_stein_treppe", "endpfosten_stein", "treppenpfosten_stein")
BILDER["ansichten_gelaender_eisen"] = _gruppe("gelaender_eisen_2", "gelaender_eisen_treppe", "endpfosten_eisen", "treppenpfosten_eisen")


@bild
def schattierung():
    """Ohne / mit gebackener Schattierung, sonst gleich. Braucht den Ordner aus `modelle_bauen.py -- --ohne <Ordner>` in OHNE."""
    f = []
    for n, r_ in (("gewoelbefeld_4", (0.6, -0.45, 0.8)), ("treppe_stein", (0.9, 0.5, 0.7)), ("empore_holz_unterzug", (0.6, -0.5, 0.8)), ("gelaender_stein_2", (0.5, 0.3, 1))):
        for o, t in ((os.environ["OHNE"], "ohne"), (MODELLE, "mit")):
            f.append(leiste(ansichten(n, 320, o, [r_])[0], "%s, %s" % (n.replace("_", " "), t)))
    return tafel(f, 4)


@bild
def texturen():
    """Atlanten in doppelter Groesse."""
    out = np.empty((1100, 1500, 3))
    out[:] = cb.BG
    x = y = hoch = 0
    for n in ("gewoelbefeld_4", "empore_stein_gewoelbe", "treppe_stein", "empore_holz_unterzug", "saeule_rund_3", "gelaender_stein_2", "gelaender_eisen_2"):
        im = bpy.data.images.load(os.path.join(MODELLE, n + ".png"))
        im.colorspace_settings.name = "Non-Color"
        b, h = im.size
        a = np.array(im.pixels[:]).reshape(h, b, 4)[::-1, :, :3] * 255
        a = np.repeat(np.repeat(a, 2, 0), 2, 1)
        if x + a.shape[1] > out.shape[1]:
            x, y, hoch = 0, y + hoch + 8, 0
        if y + a.shape[0] + 24 > out.shape[0]:
            out = np.concatenate([out, np.full((y + a.shape[0] + 24 - out.shape[0], out.shape[1], 3), out[-1, -1])], axis=0)
        out[y + 24:y + 24 + a.shape[0], x:x + a.shape[1]] = a
        cb.text(out, "%s %d x %d" % (n.replace("_", " "), b, h), x, y + 1, 14)
        x, hoch = x + max(a.shape[1], 220) + 12, max(hoch, a.shape[0] + 24)
    return out[:y + hoch]


def main():
    argv = sys.argv[sys.argv.index("--") + 1:]
    ziel = os.path.abspath(argv[0])
    os.makedirs(ziel, exist_ok=True)
    for name in argv[1:] or BILDER:
        if ":" in name:                                  # <szene>:<hell|spiel>:x,y,z:x,y,z  Probeblick
            sz, art, a, b = name.split(":")
            leer()
            raum(8 if "8" in sz else 6, szenen.halbe_breite(sz))
            f = sz.split("+")
            szene(getattr(szenen, f[0])(*f[1:]))
            cb.png(foto([float(q) for q in a.split(",")], [float(q) for q in b.split(",")], art=art, hell=1.5), os.path.join(ziel, "probe.png"))
            continue
        if name.startswith("="):                         # =modell,modell  Ansichten
            cb.png(blatt(name[1:].split(",")), os.path.join(ziel, "blatt.png"))
            continue
        cb.png(BILDER[name](), os.path.join(ziel, name + ".png"))


if __name__ == "__main__":
    main()
