"""Gorms Halle, Loch in der Decke ueber der Wendeltreppe (Issue #1813, Fassung B; Urteil des Menschen am 29.12.2026).

Erzeugt nach assets/models/ (Bild jeweils in der Datei):
  gewoelbe_loch_ring.glb         Keilsteinring mit Schacht bis 9,6 m und vier Kragsteinen, auf denen die Grate aufliegen
  gewoelbe_loch_1.glb .. _4.glb  die vier Gewoelbeviertel um den Schlussstein (16; 12), achteckig ausgeschnitten; den Schnitt
                                 verdeckt der Ring
  stairs_spiral_hoch_a.glb .. _d die Wendeltreppe bis in den Schacht (8 m statt 6 m), Lampe oben auf 7,75 bis 8 m. Loest
                                 stairs_spiral_<v> ab (design/archiv/modelle/wendeltreppe-vor-1813/).

Lage in Metern der Vorlage great-hall.txt: Ring bei (16; 0; 12); die Viertel stehen mit ihrem Ursprung bei
(8; 4,25; 8), (8; 4,25; 16), (24; 4,25; 16) und (24; 4,25; 8), alle ungedreht.

Aufruf (aus dem Repository-Wurzelverzeichnis), danach python tools/models/checksums.py:
    python tools/blender-start.py --temp tmp/t tools/models/gorms_halle/loch_bauen.py
Aendert sich eine Wand- oder Boden-Kachel in assets/textures/, muss dieses Skript neu laufen: Es schreibt die gelesenen Kacheln
nach tools/models/stairs_sources.sha256, und StairsLookTests vergleicht sie mit denen im Spiel.
Mit "-- --png" kommen die Atlanten der hohen Treppe auch als .png nach assets/models/ (EnvironmentPaletteTests prueft sie).
"""
import json
import math
import os
import shutil
import sys
import tempfile

import numpy as np

HIER = os.path.dirname(os.path.abspath(__file__))
TOOLS = os.path.dirname(HIER)
ROOT = os.path.dirname(os.path.dirname(TOOLS))
sys.path.insert(0, TOOLS)
sys.dont_write_bytecode = True
import bmesh  # noqa: E402
import bpy  # noqa: E402
from mathutils import Matrix  # noqa: E402
import stairs  # noqa: E402
from psx import V, G, Part, save_image, export_material, export_glb  # noqa: E402

MODELLE = os.path.join(ROOT, "assets", "models")
MITTE = (16.0, 12.0)                     # das Loch ersetzt den Schlussstein dieses Jochs
Y_GEWOELBE = 4.25
# (Quelle, x, z, Drehung in Grad) wie in great-hall.fittings: die vier Viertel, die an die Jochmitte stossen
VIERTEL = (("gewoelbe_16_8", 8, 8, 0), ("gewoelbe_16_8_l", 8, 16, 0), ("gewoelbe_16_8", 24, 16, 180), ("gewoelbe_16_8_l", 24, 8, 180))
GRATE = tuple(math.degrees(math.atan2(dz, dx)) for dx in (-8, 8) for dz in (-4, 4))    # die vier Diagonalen zu den Saeulen

SEITEN = 16
R_INNEN, R_AUSSEN = 1.40, 1.92           # lichte Weite 2,80 m (die Stufen reichen bis 1,06 m), Ring 0,52 m breit
R_SCHNITT, ECKEN = 1.66, 8               # hier endet das Gewoelbe: ein Achteck, ganz im Ring versteckt
UNTEN, SCHEITEL, OBEN = 5.32, 9.40, 9.60  # Unterkante des Rings, Deckel im Schacht, Aussenkante


def stein():
    with open(os.path.join(ROOT, "assets", "palette", "hauptpalette.json"), encoding="utf-8") as f:
        data = json.load(f)
    return np.array(next(r["farben"] for r in data["grund"] if r["name"] == "Stein"), float)


def frisch(name):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    coll = bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(coll)
    return coll


def dreiecke(obj):
    return sum(len(p.vertices) - 2 for p in obj.data.polygons)


# --- Textur des Rings, der Kragsteine und des Schachts: 128 x 128, nur Stufen der Reihe Stein ----------------------------------

W, H = 128, 128                          # rund 64 px je Meter (Regel 36 a: 56 bis 72)
BLOCK = 40                               # zwei Keilsteine nebeneinander (0..39, 40..79), hell wie die Rippen
KH = 84                                  # 1,3 m sichtbarer Weg ueber das Profil des Rings
SCHACHT = (80, 112)                      # Schachtmauer, ein Feld je Ringteil, oben dunkel
SCHWARZ = (112, 128)
ZEILEN = ((6.0, 0), (6.7, 45), (SCHEITEL, 128))                                # Hoehe im Schacht -> Zeile
# Kragsteine in den freien Zeilen ueber den Keilsteinen, 64 px je Meter: Stirn (quer t, Hoehe y) und Flanke (Radius r, Hoehe y)
STIRN, FLANKE = (0, KH, 40, H), (40, KH, 80, H)
Y_FUSS, R_FUSS = 5.15, 1.60              # Null der Textur der Kragsteine


def textur():
    """Zeile 0 unten. Keilstein: v = Weg ueber das Profil von aussen oben (0) ueber die Unterkante nach innen oben (KH)."""
    rng = np.random.RandomState(1813)
    stufen = np.zeros((H, W), int)
    for feld, grund in ((0, 10), (BLOCK, 9)):
        b = stufen[:, feld:feld + BLOCK]
        b[:] = grund
        for _ in range(14):                                                    # ruhige Flecken, keine Koernung
            y, x = rng.randint(0, KH - 8), rng.randint(3, BLOCK - 14)
            b[y:y + rng.randint(3, 7), x:x + rng.randint(5, 11)] = grund + rng.choice((-1, 1))
        b[:, :1] = 3                                                           # Fuge links (die rechte ist die des Nachbarn)
        b[:, 1:3] = grund + 2                                                  # Lichtkante an der Fuge
        b[:, -1:] = grund - 3
    for lo, hi, wert in ((0.00, 0.07, -5), (0.07, 0.20, -2), (0.36, 0.40, 3), (0.40, 0.56, 1), (0.56, 0.60, 3),
                         (0.60, 0.68, -4), (0.68, 0.84, -6), (0.84, 1.00, -8)):   # innen: ins Dunkle
        y0, y1 = int(lo * KH), int(hi * KH)
        stufen[y0:y1, :SCHACHT[0]] = np.clip(stufen[y0:y1, :SCHACHT[0]] + wert, 2, 14)
    # Kragsteine: oben die Deckplatte mit Lichtkante, darunter ihre Schattenfuge, der Kragstein nach unten dunkler
    for x0, x1 in ((STIRN[0], STIRN[2]), (FLANKE[0], FLANKE[2])):
        for row in range(KH, H):
            y = Y_FUSS + (row + 0.5 - KH) / 64.0
            s = 12 if y > 5.61 else 11 if y > 5.555 else 5 if y > 5.51 else 10 if y > 5.40 else 9 if y > 5.29 else 7
            stufen[row, x0:x1] = s
        for _ in range(9):
            y, x = rng.randint(KH, KH + 20), rng.randint(x0 + 2, x1 - 9)
            stufen[y:y + rng.randint(2, 5), x:x + rng.randint(3, 8)] -= 1
        stufen[KH:KH + 22, x0:x0 + 1] -= 3                                     # Kanten des Steins
        stufen[KH:KH + 22, x1 - 1:x1] -= 3
    fuge = int(FLANKE[0] + (R_AUSSEN - R_FUSS) * 64)                           # Verdeckung, wo der Stein aus dem Ring tritt
    stufen[KH:H, fuge - 2:fuge + 1] -= 3
    stufen[KH:H, FLANKE[0]:fuge - 2] -= 1
    stufen[KH:H, :FLANKE[2]] = np.clip(stufen[KH:H, :FLANKE[2]], 2, 14)
    # Schacht: Steinlagen 0,25 m, nach oben dunkler
    for y in range(H):
        hoehe = float(np.interp(y + 0.5, [z for _, z in ZEILEN], [h for h, _ in ZEILEN])) - 6.0
        grund = max(0.0, 3.0 - hoehe * 1.5)
        lage = int(hoehe / 0.25)
        lagerfuge = hoehe % 0.25 < 0.035
        for x in range(SCHACHT[0], SCHACHT[1]):
            stoss = (x - SCHACHT[0] + 8 * (lage % 2)) % 16 == 0
            wechsel = ((x - SCHACHT[0] + 8 * (lage % 2)) // 16 + lage * 3) % 3 - 1
            s = grund + wechsel * 0.6
            if lagerfuge or stoss:
                s = grund - 3
            elif (hoehe % 0.25) > 0.21:
                s = grund + 1.4
            stufen[y, x] = int(np.clip(round(s), 0, 14))
    stufen[:, SCHWARZ[0]:SCHWARZ[1]] = 0
    return stein()[stufen]


# --- Ring und Schacht als ein Drehkoerper, Kragsteine ----------------------------------------------------------------------------

# (Radius, Hoehe) von der Mitte des Deckels innen hinab, um die Unterkante, aussen hinauf; die Deckel schliessen beide Enden.
PROFIL = [(R_INNEN, SCHEITEL), (R_INNEN, 6.70), (R_INNEN, 6.00), (R_INNEN, 5.44),
          (1.50, UNTEN), (1.72, UNTEN), (1.84, 5.44), (R_AUSSEN, 5.62), (R_AUSSEN, OBEN)]
SCHACHTTEILE = 2                          # die ersten Abschnitte des Profils sind Schachtmauer


def punkt(k, r, y):
    a = 2 * math.pi * k / SEITEN
    return (r * math.cos(a), y, r * math.sin(a))


def flaeche(part, pts, uvs, hin):
    """Flaeche, deren Normale nach `hin` zeigt."""
    P = [V(*p) for p in pts]
    n = (P[1] - P[0]).cross(P[2] - P[0])
    if n.length < 1e-9:
        n = (P[2] - P[0]).cross(P[3] - P[0])
    if n.dot(V(*hin)) < 0:
        P, uvs = P[::-1], uvs[::-1]
    part._face([part.bm.verts.new(G(p)) for p in P], uvs)


def uv(x, y):
    return (x / W, y / H)


def ring(part):
    ring_teil = PROFIL[SCHACHTTEILE:]                                          # ab 6,0 m: die Keilsteine
    wege = [0.0]
    for (r0, y0), (r1, y1) in zip(ring_teil, ring_teil[1:]):
        wege.append(wege[-1] + math.hypot(r1 - r0, y1 - y0))
    sicht = wege[-2]                                                           # darueber aussen steckt alles im Gewoelbe
    for k in range(SEITEN):
        feld = BLOCK * (k % 2)
        for i in range(len(PROFIL) - 1):
            (r0, y0), (r1, y1) = PROFIL[i], PROFIL[i + 1]
            pts = [punkt(k, r0, y0), punkt(k + 1, r0, y0), punkt(k + 1, r1, y1), punkt(k, r1, y1)]
            mitte = 2 * math.pi * (k + 0.5) / SEITEN
            aus = (math.cos(mitte), 0, math.sin(mitte))
            nr, ny = y1 - y0, -(r1 - r0)                                       # Normale im Profil, aus dem Koerper heraus
            if i < SCHACHTTEILE:
                v0, v1 = (float(np.interp(y, [h for h, _ in ZEILEN], [z for _, z in ZEILEN])) for y in (y0, y1))
                uvs = [uv(SCHACHT[0] + 0.3, v0), uv(SCHACHT[1] - 0.3, v0), uv(SCHACHT[1] - 0.3, v1), uv(SCHACHT[0] + 0.3, v1)]
            else:                                                              # Keilsteine: v = KH innen oben, 0 aussen
                j = i - SCHACHTTEILE
                v0, v1 = (1 - min(wege[j] / sicht, 1)) * (KH - 0.4), (1 - min(wege[j + 1] / sicht, 1)) * (KH - 0.4)
                if i == len(PROFIL) - 2:                                       # aussen ins Gewoelbe: ruhige Schattenfuge
                    v0, v1 = 4.5, 1.5                                          # (auf der Kante v = 0 flimmerte es)
                uvs = [uv(feld + 0.3, v0), uv(feld + BLOCK - 0.3, v0), uv(feld + BLOCK - 0.3, v1), uv(feld + 0.3, v1)]
            flaeche(part, pts, uvs, (aus[0] * nr, ny, aus[2] * nr))
    for r, y, hin in ((R_INNEN, SCHEITEL, (0, -1, 0)), (R_AUSSEN, OBEN, (0, 1, 0))):    # Deckel als je ein Vieleck
        uvs = [uv(SCHWARZ[0] + 8 + 6 * math.cos(2 * math.pi * k / SEITEN), 8 + 6 * math.sin(2 * math.pi * k / SEITEN))
               for k in range(SEITEN)]
        flaeche(part, [punkt(k, r, y) for k in range(SEITEN)], uvs, hin)


def kragstein(part, grad):
    """Deckplatte und Kragstein unter einem Grat, beide geschlossen und im Ring verankert: der Grat liegt auf der Platte auf,
    der Stein darunter zieht sich nach innen zu einer Spitze (wie der Kaempfer an der Wand). 28 Dreiecke."""
    ca, sa = math.cos(math.radians(grad)), math.sin(math.radians(grad))
    welt = lambda r, y, t: (r * ca - t * sa, y, r * sa + t * ca)              # noqa: E731

    def stirn(r, y, t):
        return uv(min(max((STIRN[0] + STIRN[2]) / 2 + t * 64, STIRN[0] + 0.3), STIRN[2] - 0.3),
                  min(max(KH + (y - Y_FUSS) * 64, KH + 0.3), H - 0.3))

    def flanke(r, y, t):
        return uv(min(max(FLANKE[0] + (r - R_FUSS) * 64, FLANKE[0] + 0.3), FLANKE[2] - 0.3),
                  min(max(KH + (y - Y_FUSS) * 64, KH + 0.3), H - 0.3))

    def unten(r, y, t):                                                        # Unterseite der Platte: am Ring im Schatten
        return uv(min(max((STIRN[0] + STIRN[2]) / 2 + t * 64, STIRN[0] + 0.3), STIRN[2] - 0.3), KH + 1 + (r - 1.74) * 56)

    def lege(ecken, abbild, hin):
        flaeche(part, [welt(*e) for e in ecken], [abbild(*e) for e in ecken], welt(*hin))

    r0, r1, y0, y1, b = 1.74, 2.14, 5.54, 5.64, 0.26
    lege([(r1, y0, -b), (r1, y0, b), (r1, y1, b), (r1, y1, -b)], stirn, (1, 0, 0))
    lege([(r0, y0, b), (r0, y0, -b), (r0, y1, -b), (r0, y1, b)], stirn, (-1, 0, 0))
    for s in (-1, 1):
        lege([(r0, y0, s * b), (r1, y0, s * b), (r1, y1, s * b), (r0, y1, s * b)], flanke, (0, 0, s))
    lege([(r0, y0, -b), (r1, y0, -b), (r1, y0, b), (r0, y0, b)], unten, (0, -1, 0))
    lege([(r0, y1, -b), (r1, y1, -b), (r1, y1, b), (r0, y1, b)], stirn, (0, 1, 0))
    # Kragstein: (Radius, Hoehe, halbe Breite), Umriss von innen oben nach aussen, unten zurueck zur Spitze
    keil = [(1.66, 5.56, 0.21), (2.08, 5.56, 0.21), (2.02, 5.43, 0.18), (1.75, 5.18, 0.07), (1.62, 5.34, 0.11)]
    hin = [(0, 1, 0), (1, -0.3, 0), (0.7, -0.7, 0), (-0.7, -0.7, 0), (-1, 0.2, 0)]
    # Stirnseiten: die Textur laeuft am Umriss entlang (nicht mit der Hoehe, sonst zieht sie sich auf den Schraegen), oben
    # beginnt sie mit der Schattenfuge unter der Platte
    weg = {1: 0.0, 2: math.dist((2.08, 5.56), (2.02, 5.43)), 3: math.dist((2.08, 5.56), (2.02, 5.43)) + math.dist((2.02, 5.43), (1.75, 5.18))}
    for i, h in enumerate(hin):
        (ra, ya, ba), (rb, yb, bb) = keil[i], keil[(i + 1) % len(keil)]
        punkte = [(ra, ya, -ba), (ra, ya, ba), (rb, yb, bb), (rb, yb, -bb)]
        if i in (1, 2):
            uvs = [stirn(0, 5.55 - 0.8 * weg[i + (j > 1)], t) for j, (_, _, t) in enumerate(punkte)]
            flaeche(part, [welt(*e) for e in punkte], uvs, welt(*h))
        else:
            lege(punkte, stirn, h)
    for s in (-1, 1):
        lege([(r, y, s * w) for r, y, w in keil], flanke, (0, 0, s))


def baue_ring(arbeit):
    name = "gewoelbe_loch_ring"
    coll = frisch(name)
    part = Part("teil", (0, 0, 0), {})
    ring(part)
    for grad in GRATE:
        kragstein(part, grad)
    image = save_image(name, textur(), os.path.join(arbeit, name + ".png"))
    obj = part.build(coll, export_material(name, image), smooth=False)
    export_glb([obj], os.path.join(MODELLE, name + ".glb"))
    print("DREIECKE", name, dreiecke(obj))


# --- Die Treppe, hoeher -----------------------------------------------------------------------------------------------------------

HOCH = 8.0                                # Spindel 7,75 m, darauf die Lampe; die oberste Trittflaeche liegt auf 6,75 m
STUFEN = 26                               # bisher 20; was darueber liegt, ist ein schlichter Keil


def treppe_einrichten():
    """Ersetzt in tools/models/stairs.py Atlas, Spindel und Aufbau: ohne Kapitell und oberen Wulst, sechs Stufen mehr, der
    Handlauf laeuft mit in die Muendung, die Lampe sitzt oben im Schacht."""
    # Was in den Schacht faehrt, ist dunkler gebacken: die Wandkachel um zwei (Feld "werk", das ohne Kapitell frei ist) und
    # um fuenf Stufen der Reihe Stein dunkler (Feld "dunkel").
    stairs.REGIONS["dunkel"], stairs.TILES["dunkel"] = (128, 384, 256, 512), (64, 64)
    atlas_alt = stairs.atlas

    def atlas(variant, werkstein, messing, eisen):
        bild, _ = atlas_alt(variant, werkstein, messing, eisen)
        rampe = stein()
        kachel = bild[128:192, 0:64]                                           # eine Wandkachel aus dem Steinfeld
        stufe = np.argmin(((kachel[..., None, :] - rampe) ** 2).sum(-1), -1)
        for feld, runter in (("werk", 2), ("dunkel", 5)):
            x0, y0, x1, y1 = stairs.REGIONS[feld]
            bild[y0:y1, x0:x1] = np.tile(rampe[np.clip(stufe - runter, 0, 14)], ((y1 - y0) // 64, (x1 - x0) // 64, 1))
        return bild, len({tuple(p) for p in bild.reshape(-1, 3).astype(int)})

    def spindle(part):
        prof = [(0.0, 1.1875), (0.09, 1.1875), (0.125, 1.15), (0.125, 1.0625), (0.21, 1.0625), (0.25, 1.02),
                (0.25, 0.44), (0.31, 0.36), (0.40, 0.3125)]
        for yc in (1.30, 2.55, 3.80):                                          # der vierte Wulst saesse im Muendungsring
            prof += [(yc - 0.06, 0.3125), (yc, 0.355), (yc + 0.07, 0.355), (yc + 0.13, 0.3125)]
        prof += [(6.0, 0.3125), (HOCH - 0.25, 0.3125)]
        stairs.tube(part, [stairs.oct_ring(r, y) for y, r in prof], "stone",
                    fields=lambda y: "dunkel" if y > 6.0 else "stone", top_field="dunkel", fit_bottom=True)

    def kurze_stufe(part, i):
        a0, a1, t = 45.0 * i, 45.0 * (i + 1), 0.5 + 0.25 * i
        ecken = lambda y: [stairs.P3(0.2, a0, y), stairs.P3(1.0625, a0, y),  # noqa: E731
                           stairs.P3(1.0625, a1, y), stairs.P3(0.2, a1, y)]
        stairs.tube(part, [ecken(t - stairs.PLATE), ecken(t)], "werk" if i < 22 else "dunkel", fit_bottom=True)

    def spiral():
        st, gl = Part("stairs", (0, 0, 0), stairs.UV), Part("glow", (0, 0, 0), stairs.UV)
        spindle(st)
        for i in range(STUFEN):
            (stairs.tread if i < 20 else kurze_stufe)(st, i)
        stairs.rail_iron(st, last=19, end="return")
        # Lampe als kleine vierseitige Laterne auf der Spindel: leuchtet, sobald die Treppe steht, im dunklen Schacht
        laterne = lambda r, y: [(x, y, z) for x, z in ((r, 0), (0, r), (-r, 0), (0, -r))]  # noqa: E731
        stairs.tube(gl, [laterne(0.22, HOCH - 0.25), laterne(0.3125, HOCH)], "glow")
        return [st, gl]

    stairs.atlas = atlas
    stairs.spiral = spiral


def baue_treppen(arbeit):
    treppe_einrichten()
    stairs.OUT_DIR = arbeit
    werkstein, messing, eisen = stairs.palette_rows()
    for variant in "abcd":
        name = f"stairs_spiral_hoch_{variant}"
        stairs.build(variant, werkstein, messing, eisen, name)
        for endung in (".glb", ".png") if "--png" in sys.argv else (".glb",):
            shutil.copyfile(os.path.join(arbeit, name + endung), os.path.join(MODELLE, name + endung))
        print("DREIECKE", name, sum(dreiecke(o) for o in bpy.data.objects if o.type == "MESH"))
    stairs.write_sources()


# --- Gewoelbeviertel anschneiden --------------------------------------------------------------------------------------------------

def teile(poly, nx, nz, d):
    """Der Teil eines Vielecks diesseits der Ebene nx*x + nz*z = d."""
    innen = []
    for i, a in enumerate(poly):
        b = poly[(i + 1) % len(poly)]
        fa, fb = nx * a[0] + nz * a[1] - d, nx * b[0] + nz * b[1] - d
        if fa <= 0:
            innen.append(a)
        if fa * fb < 0:
            t = fa / (fa - fb)
            innen.append((a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t))
    return innen


def trifft(obj, mx, mz):
    """Liegt ein Teil eines Dreiecks im Achteck um (mx, mz)?"""
    obj.data.calc_loop_triangles()
    for tri in obj.data.loop_triangles:
        rest = [(v.x, -v.y) for v in (obj.data.vertices[i].co for i in tri.vertices)]
        for k in range(ECKEN):
            a = 2 * math.pi * (k + 0.5) / ECKEN
            nx, nz = math.cos(a), math.sin(a)
            rest = teile(rest, nx, nz, nx * mx + nz * mz + R_SCHNITT * math.cos(math.pi / ECKEN))
            if len(rest) < 3:
                break
        if len(rest) >= 3:
            return True
    return False


def viertel(nummer, quelle, x, z, grad, arbeit):
    """Schneidet aus dem gestellten Viertel ein achteckiges Prisma heraus (exakter Boolean, die Schnittflaechen schliessen die
    Koerper) und schreibt es um die Stelle des Viertels zentriert, ungedreht."""
    name = f"gewoelbe_loch_{nummer}"
    frisch(name)
    bpy.ops.import_scene.gltf(filepath=os.path.join(MODELLE, quelle + ".glb"))
    obj = next(o for o in bpy.context.scene.objects if o.type == "MESH")
    welt = obj.matrix_world.copy()
    obj.parent = None
    obj.data.transform(welt)
    # wie FittedModel.Placement: um die Hochachse drehen, dann verschieben
    obj.data.transform(Matrix.Translation(G(V(x, Y_GEWOELBE, z))) @ Matrix.Rotation(math.radians(grad), 4, "Z"))
    obj.matrix_world = Matrix.Identity(4)
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=1e-5)                 # der Import trennt jede Flaeche auf
    bm.to_mesh(obj.data)
    bm.free()
    bild = next(n.image for n in obj.data.materials[0].node_tree.nodes if n.type == "TEX_IMAGE")
    pixel = np.array(bild.pixels[:]).reshape(bild.size[1], bild.size[0], 4)[..., :3]
    bild.name = "quelle"                                                       # sonst heisst das neue Bild <name>.001
    obj.data.materials.clear()
    image = save_image(name, np.round(pixel * 255), os.path.join(arbeit, name + ".png"))
    obj.data.materials.append(export_material(name, image))
    mx, mz = MITTE
    ecken = [(mx + R_SCHNITT * math.cos(2 * math.pi * k / ECKEN), mz + R_SCHNITT * math.sin(2 * math.pi * k / ECKEN))
             for k in range(ECKEN)]
    prisma = bmesh.new()
    unten = [prisma.verts.new(G(V(ex, 0.0, ez))) for ex, ez in ecken]
    oben = [prisma.verts.new(G(V(ex, 12.0, ez))) for ex, ez in ecken]
    for k in range(ECKEN):
        n = (k + 1) % ECKEN
        prisma.faces.new((unten[k], unten[n], oben[n], oben[k]))
    prisma.faces.new(unten[::-1])
    prisma.faces.new(oben)
    bmesh.ops.recalc_face_normals(prisma, faces=prisma.faces[:])
    netz = bpy.data.meshes.new("prisma")
    prisma.to_mesh(netz)
    prisma.free()
    netz.uv_layers.new(name=obj.data.uv_layers.active.name)
    netz.materials.append(obj.data.materials[0])
    messer = bpy.data.objects.new("prisma", netz)
    bpy.context.scene.collection.objects.link(messer)
    # Jeden Koerper einzeln schneiden: auf dem ganzen Netz zerteilt der Boolean auch alle Durchdringungen (doppelt so viele
    # Dreiecke).
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.separate(type="LOOSE")
    bpy.ops.object.mode_set(mode="OBJECT")
    koerper = [o for o in bpy.context.scene.objects if o.type == "MESH" and o is not messer]
    for o in koerper:
        if trifft(o, mx, mz):
            mod = o.modifiers.new("loch", "BOOLEAN")
            mod.operation, mod.solver, mod.object = "DIFFERENCE", "EXACT", messer
            bpy.context.view_layer.objects.active = o
            bpy.ops.object.modifier_apply(modifier=mod.name)
    bpy.data.objects.remove(messer)
    bpy.ops.object.select_all(action="DESELECT")
    for o in koerper:
        o.select_set(True)
    bpy.context.view_layer.objects.active = koerper[0]
    bpy.ops.object.join()
    obj = koerper[0]
    obj.data.transform(Matrix.Translation(-G(V(x, Y_GEWOELBE, z))))
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    bm.to_mesh(obj.data)
    bm.free()
    for poly in obj.data.polygons:
        poly.use_smooth = False
    obj.name = "teil"
    export_glb([obj], os.path.join(MODELLE, name + ".glb"))
    print("DREIECKE", name, dreiecke(obj), "aus", quelle)


def main():
    with tempfile.TemporaryDirectory() as arbeit:
        baue_ring(arbeit)
        for nummer, (quelle, x, z, grad) in enumerate(VIERTEL, 1):
            viertel(nummer, quelle, x, z, grad, arbeit)
        baue_treppen(arbeit)


if __name__ == "__main__":
    main()
