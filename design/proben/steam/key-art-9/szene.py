"""Key-Art B2 fuer Steam: Jaeger auf einer Huegelkuppe, Blick ueber Wald und Tal auf Schloss und Blutmond (Issue #937).

Aufbau auf der Skizze B "Titan" aus Issue #934. Alles entsteht hier per Skript: Gelaende mit Huegel, Waelder, Schloss,
grobe Figur des Jaegers (Platzhalter), Himmel, Mond. Aermel und Pistole sind die Spielmodelle (assets/models/pistol.glb,
pistol_hand.glb); der Aermel wird hinter dem Ellbogen gekappt und von der groben Figur fortgesetzt. Auf dem Ruecken
traegt der Jaeger nichts, was wie eine Waffe aussieht.

Aufruf (aus dem Repository-Wurzelverzeichnis):
    blender --background --python
        design/proben/steam/key-art-2/szene.py -- --variante b1 --ansichten breit,lib,hero [--breite 3840]
        [--samples 48] [--aus design/proben/steam/key-art-2/b1]

--variante   b1, b2 oder b3 (drei Kamerahoehen und Brennweiten, siehe VARIANTEN)
--ansichten  breit (16:9, Main, Hintergrund), lib (2:3, Vertikal und Bibliothek, eigene Kamera),
             hero (3,1:1, Library Hero, Header, kleine Kapsel, eigene Kamera); Groessen siehe ANSICHTEN
Ausgabe je Ansicht: key-art-<ansicht>.png (Bild), maske-<ansicht>.png (R Jaeger, G Schloss, B Mond),
szene-<ansicht>.json (Lage im Bild)
"""

import json
import math
import os
import sys

import numpy as np

import bmesh
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "tools", "steam"))
import bildhilfe as bh  # noqa: E402
import nachbearbeitung as nb  # noqa: E402
import wald  # noqa: E402
from fledermaeuse import _bat_liste, bat_triangles, bats_layer  # noqa: E402,F401  (Runde 9: nach tools/steam ausgelagert, PR zu #937)
from kreuze import (EISEN, MOOS, STEIN, STEIN_D, _aussen, _kopf, _rot_buf, _sockel, _truemmer, _vierteln, _volute,  # noqa: E402,F401
                    altern, dreipass, fbox, kreuz_eisen, kreuz_kleeblatt, kreuz_rad, kreuz_stele, lappen, prisma)
from puffer import Buf, _hash, fbm, smooth, vnoise  # noqa: E402,F401


# ---------------------------------------------------------------------------------------------------------------
# Varianten: Kamera, Huegel, Jaeger, Schloss, Mond (Meter, Grad). Alle Lagen stehen hier, nichts ist im Code verstreut.
# Koordinaten: x rechts, y vorwaerts (Richtung Schloss), z oben. Der Jaeger steht bei (0, 0) auf der Huegelkuppe.
# "ansichten" ueberschreibt je Ansicht (lib, hero) Kamera-Werte; die Landschaft bleibt dieselbe.
# ---------------------------------------------------------------------------------------------------------------
BASIS = dict(
    name="", seed=23, hfov=50.0,
    cam_offset=(0.9, -5.2, 0.55), cam_az=11.0, cam_pitch=11.0,
    hz=40.0, valley=3.0, amp=16.0, castle_az=17.0, castle_dist=620.0, crag_h=42.0, crag_r=190.0,
    castle_yaw=-22.0, castle_scale=1.6, clear_az=5.0, near_free=260.0, free_az0=22.0, free_az1=70.0,
    moon_az=17.5, moon_el=15.5, moon_r=8.6,
    hill_h=22.0, hill_r=110.0,
    hunter_yaw=4.0, pistol_pitch=30.0, pistol_yaw=18.0, elbow=(0.58, 0.20, 1.18), shoulder=(0.27, 0.0, 1.45),
    left_hand=(-0.34, 0.02, 0.76), exposure=1.0, fog_dist=6000.0, fog_height=0.003, fog_h=30.0,
    castle_lift=40.0, hut=True, spiegeln=True, kreuze=7, sterne_hell=1.0, kontrast=1.0, weg_vorn=2.6, fledermaeuse=True,
    coat_sat=1.0, coat_val=1.0, rim_col=(1.0, 0.40, 0.16), rim_str=0.0, rim_blend=0.12,
    back_col=(1.0, 0.38, 0.14), back_energy=14.0, back_dir=(-1.0, -0.30, -0.30),
    ansichten={},
    # Runde 9: Licht, Glanz, Asche, Vordergrund (0 / False = Stand von Runde 8c)
    licht=0.0, strahl=0.0, glut=0.0, stimmung=0.0, vig=0.28, vig_unten=0.0, asche=False, vorder=False,
    pfuetze=(1.2, 2.0, 1.8, 1.2), titel_rand=1.25,
)

VARIANTEN = {
    # t1: Kamera nah hinter dem Jaeger auf der Kuppe, Jaeger gross links (Komposition B "Titan", genau).
    "t1": dict(name="Titan nah", hfov=58.0, cam_offset=(0.9, -6.5, 0.9), cam_pitch=8.0, castle_dist=690.0, castle_scale=1.0,
               crag_h=0.0, crag_r=30.0,
               ansichten={"lib": dict(hfov=46.0, cam_az=8.0, cam_pitch=14.0), "hero": dict(hfov=88.0, cam_pitch=9.0),
                         "kapsel": dict(hfov=70.0, cam_pitch=8.5)}),
    # Runde 6: Jaeger groesser. s1 ca. 6-7 %, s2 ca. 9-10 % Bildanteil; Schloss und Mond bleiben (gleiche hfov, Kamera naeher).
    "s1": dict(name="Titan s1", hfov=58.0, cam_offset=(1.1, -5.1, 0.85), cam_pitch=7.0, castle_dist=690.0, castle_scale=1.0,
               crag_h=0.0, crag_r=30.0,
               ansichten={"lib": dict(hfov=46.0, cam_az=8.0, cam_pitch=14.0), "hero": dict(hfov=88.0, cam_pitch=9.0),
                         "kapsel": dict(hfov=70.0, cam_pitch=8.5)}),
    "s2": dict(name="Titan s2", moon_el=13.5, hfov=58.0, cam_offset=(1.25, -4.7, 0.8), cam_az=5.0, cam_pitch=4.5, castle_dist=690.0, castle_scale=1.0,
               crag_h=0.0, crag_r=30.0,
               ansichten={"lib": dict(hfov=46.0, cam_az=8.0, cam_pitch=14.0), "hero": dict(hfov=88.0, cam_pitch=9.0),
                         "kapsel": dict(hfov=70.0, cam_pitch=8.5)}),
    "s3": dict(name="Titan s3", moon_el=11.0, hfov=58.0, cam_offset=(1.3, -4.0, 0.75), cam_az=0.8, cam_pitch=4.4, castle_dist=690.0,
               castle_scale=1.0, crag_h=0.0, crag_r=30.0,
               ansichten={"lib": dict(hfov=56.0, cam_az=-2.0, cam_pitch=8.0, cam_offset=(1.5, -3.6, 0.75)),
                         "hero": dict(hfov=80.0, cam_az=-3.0, cam_pitch=6.0, cam_offset=(2.0, -4.6, 0.75)),
                         "kapsel": dict(hfov=74.0, cam_az=-4.0, cam_pitch=6.0, cam_offset=(2.0, -3.7, 0.8))}),
    # t2: hoehere Kamera ueber der Schulter, mehr Huegel und Wald im Bild, Jaeger mittelgross.
    "t2": dict(name="Titan hoch", hfov=58.0, cam_offset=(0.9, -6.8, 1.3), cam_pitch=9.0, hill_h=26.0, castle_dist=640.0,
               castle_scale=1.0, crag_h=0.0, crag_r=30.0,
               ansichten={"lib": dict(hfov=48.0, cam_az=8.0, cam_pitch=15.0), "hero": dict(hfov=94.0, cam_pitch=10.0),
                         "kapsel": dict(hfov=70.0, cam_pitch=9.5)}),
    # t3: tiefe Kamera dicht am Jaeger: gross, monumental, das Schloss steht ueber dem Kamm.
    "t3": dict(name="Titan tief", moon_el=13.0, hfov=54.0, cam_offset=(0.8, -4.6, 0.25), cam_pitch=7.0, hill_h=30.0, castle_dist=720.0,
               castle_scale=1.0, crag_h=0.0, crag_r=30.0,
               ansichten={"lib": dict(hfov=44.0, cam_az=8.0, cam_pitch=12.0), "hero": dict(hfov=82.0, cam_pitch=8.0),
                         "kapsel": dict(hfov=62.0, cam_pitch=10.5)}),
}

# Runde 9: gemeinsame Verbesserungen (Licht, Asche, Stimmung, Vordergrund) und zwei Himmels-Varianten.
R9 = dict(licht=1.0, strahl=0.30, glut=0.30, stimmung=0.8, vig=0.42, vig_unten=0.45, asche=True, vorder=True)
VARIANTEN["n9a"] = {**VARIANTEN["s3"], **R9, "name": "Runde 9a", "castle_dist": 600.0, "cam_pitch": 6.0, "moon_r": 11.0, "moon_el": 11.0, "moon_az": 17.5}
VARIANTEN["n9b"] = {**VARIANTEN["s3"], **R9, "name": "Runde 9b", "castle_dist": 600.0, "cam_pitch": 6.0, "moon_r": 9.5, "moon_el": 16.0, "moon_az": 5.5}
# Runde 9c: wie 9b, aber Baum nur angeschnitten am rechten Rand (nur Aeste nach rechts), staerkere Strahlen, Lichtsaum an den Beinen
# schwaecher, ruhigere Pfuetze (kleinere Wellen, weichere Spiegelung).
VARIANTEN["n9c"] = {**VARIANTEN["n9b"], "name": "Runde 9c", "baum_rechts": True, "baum_rand": 1.2, "baum_abstand": 8.0, "stamm_r": 0.8,
                    "strahl": 0.50, "licht_beine": 0.8,
                    "ansichten": {**VARIANTEN["s3"]["ansichten"], "lib": {**VARIANTEN["s3"]["ansichten"]["lib"], "baum_rand": None}}, "wellen": 0.004, "spiegel_weich": 1.0}
# Runde 9d: Schloss, Mond und Fledermaeuse (die folgen moon_az) ruecken um 6 Grad nach links; neuer Wald (wald.py) mit Luftperspektive
# und Bodennebel zwischen den Reihen. Alles andere wie 9c.
VARIANTEN["n9d"] = {**VARIANTEN["n9c"], "name": "Runde 9d", "castle_az": 11.0, "moon_az": -0.5,
                    "wald_neu": True, "wald_rim": 0.9, "wald_dunst": 0.42, "boden_nebel": 0.6, "boden_h": 7.0, "boden_skala": 6.0}

# Runde 9e: wie 9d; der Header kommt aus der Ansicht "kopf" (Kamera wie hero), in der der tote Baum weiter links im Bild steht, so dass er im
# Header-Ausschnitt (hero 0,17 bis 0,86) am rechten Rand zu sehen ist, ohne das Schloss zu beruehren. Alles andere wie 9d.
_A9D = VARIANTEN["n9d"]["ansichten"]
VARIANTEN["n9e"] = {**VARIANTEN["n9d"], "name": "Runde 9e", "ansichten": {**_A9D, "kopf": {**_A9D["hero"], "baum_rand": 13.5}}}

# Runde 9g: Baum und Jaeger tauschen die Plaetze. Die Kamera steht links vom Jaeger (Versatz x negativ), er steht rechts im Bild und
# blickt in die Richtung des Schlosses (hunter_yaw); das Modell wird nicht gespiegelt (Pistole, Guertel, Riemen bleiben auf ihren Seiten).
# Der kahle Baum steht links, seine Aeste greifen nach links (baum_seite -1); baum_rand = Grad vom linken Bildrand nach innen.
_A9E = VARIANTEN["n9e"]["ansichten"]
VARIANTEN["n9g"] = {**VARIANTEN["n9e"], "name": "Runde 9g", "baum_seite": -1.0, "baum_rand": 15.5, "baum_abstand": 8.0,
                    "hunter_yaw": -5.0, "cam_offset": (-1.3, -4.0, 0.75), "cam_az": -0.8, "castle_az": 6.0, "moon_az": 0.5,
                    "ansichten": {
                        "lib": dict(hfov=56.0, cam_az=5.0, cam_pitch=8.0, cam_offset=(-1.5, -3.6, 0.75), baum_rand=None),
                        "hero": dict(hfov=80.0, cam_az=1.1, cam_pitch=6.0, cam_offset=(-2.0, -4.6, 0.75), baum_rand=27.0),
                        "kopf": dict(hfov=80.0, cam_az=1.1, cam_pitch=6.0, cam_offset=(-2.0, -4.6, 0.75), baum_rand=27.0),
                        "kapsel": dict(hfov=74.0, cam_az=4.0, cam_pitch=6.0, cam_offset=(-2.0, -3.7, 0.8), baum_rand=22.0)}}

VARIANTEN["n9h"] = {**VARIANTEN["n9g"], "name": "Runde 9h (ohne Asche, Funken kommen animiert)", "asche": False}

# Ansichten: (Breite, Hoehe) als Faktor der Master-Breite; Hoehe in Pixeln bei breite=3840
ANSICHTEN = {
    "breit": (1.0, 0.5625),
    "lib": (0.5, 0.75),
    "hero": (1.0, 1240 / 3840),
    "kopf": (1.0, 1240 / 3840),
    "kapsel": (1.0, 174 / 462),
}


BREITE_REF = 1920


def lin(c):
    c = np.asarray(c, np.float64) / 255.0
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def srgb(c):
    c = np.clip(c, 0, 1)
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - 0.055)


# --- Mesh und Material ----------------------------------------------------------------------------------------

def vertex_color_material(name, rough=0.95, spec=0.0):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    col = nt.nodes.new("ShaderNodeAttribute")
    col.attribute_name = "Col"
    em = nt.nodes.new("ShaderNodeAttribute")
    em.attribute_name = "Em"
    nt.links.new(col.outputs["Color"], bsdf.inputs["Base Color"])
    nt.links.new(em.outputs["Color"], bsdf.inputs["Emission Color"])
    bsdf.inputs["Emission Strength"].default_value = 1.0
    bsdf.inputs["Roughness"].default_value = rough
    if "Specular IOR Level" in bsdf.inputs:
        bsdf.inputs["Specular IOR Level"].default_value = spec
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return mat


def mesh_from_tris(name, tris, cols, ems, mat, smooth_shading=False):
    n_t = len(tris)
    verts = tris.reshape(-1, 3)
    nv = len(verts)
    mesh = bpy.data.meshes.new(name)
    mesh.vertices.add(nv)
    mesh.vertices.foreach_set("co", verts.astype(np.float32).ravel())
    mesh.loops.add(nv)
    mesh.loops.foreach_set("vertex_index", np.arange(nv, dtype=np.int32))
    mesh.polygons.add(n_t)
    mesh.polygons.foreach_set("loop_start", (np.arange(n_t) * 3).astype(np.int32))
    mesh.polygons.foreach_set("loop_total", np.full(n_t, 3, np.int32))
    mesh.polygons.foreach_set("use_smooth", np.full(n_t, smooth_shading, bool))
    mesh.update()
    for attr, data in (("Col", np.repeat(lin(cols), 3, axis=0)), ("Em", np.repeat(ems, 3, axis=0))):
        ca = mesh.color_attributes.new(attr, "FLOAT_COLOR", "POINT")
        rgba = np.concatenate([data, np.ones((nv, 1))], axis=1).astype(np.float32)
        ca.data.foreach_set("color", rgba.ravel())
    obj = bpy.data.objects.new(name, mesh)
    obj.data.materials.append(mat)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def mesh_from_grid(name, X, Y, Z, colors, mat):
    """Gelaende: geteiltes Netz mit weichen Normalen; X, Y 1D-Achsen, Z (ny, nx), colors (ny, nx, 3) sRGB."""
    ny, nx = Z.shape
    gx, gy = np.meshgrid(X, Y)
    verts = np.stack([gx, gy, Z], axis=-1).reshape(-1, 3)
    idx = np.arange(nx * ny).reshape(ny, nx)
    a, b, c, d = idx[:-1, :-1].ravel(), idx[:-1, 1:].ravel(), idx[1:, 1:].ravel(), idx[1:, :-1].ravel()
    tris = np.concatenate([np.stack([a, b, c], 1), np.stack([a, c, d], 1)])
    mesh = bpy.data.meshes.new(name)
    mesh.vertices.add(len(verts))
    mesh.vertices.foreach_set("co", verts.astype(np.float32).ravel())
    nt_ = len(tris)
    mesh.loops.add(nt_ * 3)
    mesh.loops.foreach_set("vertex_index", tris.astype(np.int32).ravel())
    mesh.polygons.add(nt_)
    mesh.polygons.foreach_set("loop_start", (np.arange(nt_) * 3).astype(np.int32))
    mesh.polygons.foreach_set("loop_total", np.full(nt_, 3, np.int32))
    mesh.polygons.foreach_set("use_smooth", np.ones(nt_, bool))
    mesh.update()
    for attr, data in (("Col", lin(colors.reshape(-1, 3))), ("Em", np.zeros((len(verts), 3)))):
        ca = mesh.color_attributes.new(attr, "FLOAT_COLOR", "POINT")
        rgba = np.concatenate([data, np.ones((len(verts), 1))], axis=1).astype(np.float32)
        ca.data.foreach_set("color", rgba.ravel())
    obj = bpy.data.objects.new(name, mesh)
    obj.data.materials.append(mat)
    bpy.context.scene.collection.objects.link(obj)
    return obj


# --- Gelaende -------------------------------------------------------------------------------------------------

class Welt:
    def __init__(self, P):
        self.P = P
        az = math.radians(P["castle_az"])
        self.cx = P["castle_dist"] * math.sin(az)
        self.cy = P["castle_dist"] * math.cos(az)
        s = P["seed"]
        self.seed = s

    def path_x(self, y):
        """Weg vom Fuss des Jaegers zum Schlosstor: ruhiger Schwung."""
        s = np.clip(y / self.cy, 0, 1.2)
        base = self.cx * s + 26.0 * np.sin(s * math.pi * 3.0 + 0.6) * (1 - 0.6 * s) * smooth(s * 4)
        # Vordergrund: der Weg beginnt rechts neben den Fuessen des Jaegers und schwenkt nach 70 m auf den alten Lauf ein
        yy = np.maximum(y, -20.0)
        return base + self.P["weg_vorn"] * (1 - smooth(yy / 70.0)) + 1.6 * np.sin(yy / 9.0) * (1 - smooth(yy / 90.0))

    def weg_breite(self, y):
        return 0.8 + 0.0030 * np.maximum(y, 0) + 0.55 * (1 - smooth(np.maximum(y, 0) / 60.0))

    def height(self, x, y):
        P = self.P
        cy, cx, s = self.cy, self.cx, self.seed
        t = np.clip(y / cy, 0, 1.6)
        valley = P["valley"] * smooth(t / 0.35) * (1 - 0.92 * smooth((t - 0.55) / 0.35))
        grow = 0.12 + np.minimum(np.maximum(y, 0), 1600) / 1600
        rolling = (fbm(x / 340, y / 280, s, 5) - 0.5) * 2 * P["amp"] * grow
        ridge = (1 - np.abs(2 * fbm(x / 600, y / 420, s + 5, 4) - 1)) ** 2 * P["amp"] * 1.1 * smooth(y / 500)
        base = P["hz"] - valley + rolling + ridge
        if not hasattr(self, "_b_ref"):
            self._b_ref = 0.0
            self._b_ref = float(self.height_base(np.array(0.0), np.array(0.0))) - P["hz"]
        base = base - self._b_ref * (1 - smooth(np.hypot(x, y) / 450.0))
        # Huegel des Jaegers: flaches Plateau, davor fallend
        d = np.hypot(x - 0.0, y - 0.0)
        w = 1 - smooth((d - 6) / 44)
        hill = P["hz"] + 0.15 * (fbm(x * 0.4, y * 0.4, s + 9, 3) - 0.5)
        h = base * (1 - w) + hill * w
        # Huegelkuppe: breite Kuppe, die mit der Entfernung ins Gelaende ausläuft (kein Plateau mit Absturz)
        dome = 1 - smooth(d / P["hill_r"])
        h = h + P["hill_h"] * dome * (1 + 0.22 * (fbm(x / 22 + 3, y / 22 - 5, s + 13, 4) - 0.5) * (1 - dome ** 6))
        # Felsen des Schlosses
        dc = np.hypot(x - cx, y - cy)
        R = P["crag_r"]
        plat = 63.0 * P["castle_scale"]                      # flache Kuppe unter den Mauern, damit nichts schwebt
        body = smooth((R - dc) / max(R - plat, 25.0))
        rough = 1 + 0.18 * (fbm(x / 36, y / 36, s + 3, 4) - 0.5) * (1 - body ** 4)
        base_c = P["hz"] - P["valley"] * 0.15
        h = h * (1 - body) + (base_c + P["crag_h"] * (body ** 0.85) * rough) * body
        return h

    def height_base(self, x, y):
        P = self.P
        cy, s = self.cy, self.seed
        t = np.clip(y / cy, 0, 1.6)
        valley = P["valley"] * smooth(t / 0.35) * (1 - 0.92 * smooth((t - 0.55) / 0.35))
        grow = 0.12 + np.minimum(np.maximum(y, 0), 1600) / 1600
        rolling = (fbm(x / 340, y / 280, s, 5) - 0.5) * 2 * P["amp"] * grow
        ridge = (1 - np.abs(2 * fbm(x / 600, y / 420, s + 5, 4) - 1)) ** 2 * P["amp"] * 1.1 * smooth(y / 500)
        return P["hz"] - valley + rolling + ridge

    def forest(self, x, y):
        d = np.hypot(x, y)
        bare = smooth((d - self.P["hill_r"] * 0.55) / (self.P["hill_r"] * 0.40))      # Kuppe bleibt baumfrei
        return smooth((fbm(x / 120 + 7, y / 120 - 3, self.seed + 21, 4) - 0.30) * 6.0) * bare


def build_terrain(W, mat):
    def axis(lo_hi, d0, g, sym):
        reach = lo_hi
        n = int(math.log(1 + reach * (g - 1) / d0) / math.log(g)) + 1
        pos = d0 * (g ** np.arange(n + 1) - 1) / (g - 1)
        return pos
    pos_x = axis(1300.0, 0.55, 1.016, True)
    X = np.concatenate([-pos_x[:0:-1], pos_x])
    pos_y = axis(2900.0, 0.55, 1.016, False)
    Y = -40.0 + pos_y
    gx, gy = np.meshgrid(X, Y)
    Z = W.height(gx, gy)
    fm = W.forest(gx, gy)
    # Farben (sRGB): Gras/Moos, Wald, Fels, Weg
    n1 = fbm(gx / 9.0, gy / 9.0, W.seed + 31, 3)
    grass = np.array((32, 40, 44))[None, None, :] * (0.75 + 0.5 * n1[..., None])
    wood = np.array((12, 19, 22))[None, None, :] * (0.7 + 0.6 * n1[..., None])
    col = grass * (1 - fm[..., None]) + wood * fm[..., None]
    # Hang: steil = Fels
    dzdx = np.gradient(Z, axis=1) / np.gradient(gx, axis=1)
    dzdy = np.gradient(Z, axis=0) / np.gradient(gy, axis=0)
    slope = np.hypot(dzdx, dzdy)
    rock = smooth((slope - 0.55) / 0.5) * (0.55 + 0.45 * n1)
    dcrag = np.hypot(gx - W.cx, gy - W.cy)
    crag = smooth((W.P["crag_r"] * 0.92 - dcrag) / (W.P["crag_r"] * 0.35))
    rock = np.maximum(rock, crag * (0.8 + 0.2 * n1))
    rockc = np.array((70, 62, 70))[None, None, :] * (0.7 + 0.5 * n1[..., None])
    col = col * (1 - rock[..., None]) + rockc * rock[..., None]
    # Weg: ferner Verlauf als Farbe (grob); der Vordergrund bekommt ein eigenes feines Band (build_path)
    dp = np.abs(gx - W.path_x(gy))
    wid = 1.7 + 0.0045 * np.maximum(gy, 0)
    onp = 1 - smooth((dp - wid) / (wid * 0.5 + 0.2))
    onp = onp * (gy > 40) * (1 - smooth((gy - W.cy * 0.97) / 30)) * smooth((gy - 40) / 60)
    pathc = np.array((92, 82, 86))[None, None, :] * (0.8 + 0.4 * n1[..., None])
    col = col * (1 - onp[..., None] * 0.8) + pathc * onp[..., None] * 0.8
    obj = mesh_from_grid("Gelaende", X, Y, Z, col, mat)
    return obj, (X, Y, Z)


def _blades(x, y, z, hgt, ang, lean, width, bend, col):
    """Gebogene Klingen (zwei Segmente) als Dreiecke: Fuss, Knick bei 55 %, Spitze."""
    n = len(x)
    dx, dy = np.cos(ang), np.sin(ang)
    px, py = -dy * width, dx * width
    base0 = np.stack([x - px, y - py, z - 0.03], 1)
    base1 = np.stack([x + px, y + py, z - 0.03], 1)
    mx, my, mz = x + dx * lean * hgt * 0.5, y + dy * lean * hgt * 0.5, z + hgt * 0.55
    mid0 = np.stack([mx - px * 0.65, my - py * 0.65, mz], 1)
    mid1 = np.stack([mx + px * 0.65, my + py * 0.65, mz], 1)
    tip = np.stack([x + dx * (lean + bend) * hgt, y + dy * (lean + bend) * hgt, z + hgt], 1)
    tris = np.concatenate([np.stack([base0, base1, mid1], 1), np.stack([base0, mid1, mid0], 1), np.stack([mid0, mid1, tip], 1)])
    cols = np.concatenate([col, col, col * 1.12])
    return tris, cols


def build_hill_details(W, mat, rng):
    """Grasbueschel, duerres Gestruepp und runde Felsbrocken auf der Kuppe: Oberflaeche und Silhouette des Vordergrunds."""
    P = W.P
    R = P["hill_r"]
    tris_all, cols_all = [], []

    def frei(x, y):                                  # nicht in die Stiefel des Jaegers, nicht hinter/unter die Kamera, nicht auf den Weg
        dpa = np.abs(x - W.path_x(y))
        weg = dpa > W.weg_breite(y) * (0.78 + 0.5 * vnoise(x * 1.3, y * 1.3, 77)) * (y < 100) + 0.0 * dpa
        weg = weg | (y >= 100)
        return (np.hypot(x - 0.1, y - 0.0) > 0.85) & (y > -3.5) & weg

    # Grasbueschel: je Horst 7 gebogene Klingen, dicht um den Standort, bis an die Huegelkante lichter
    nc = 16000
    r = R * 0.95 * rng.uniform(0, 1, nc) ** 0.7
    a = rng.uniform(0, 2 * np.pi, nc)
    cx, cy = r * np.cos(a) + 0.5, r * np.sin(a) - 4.0
    ok = frei(cx, cy) & (rng.uniform(0, 1, nc) < 1.0 - 0.75 * smooth((r - R * 0.35) / (R * 0.6)))
    cx, cy = cx[ok], cy[ok]
    k = 7
    x, y = np.repeat(cx, k), np.repeat(cy, k)
    x = x + rng.normal(0, 0.10, len(x))
    y = y + rng.normal(0, 0.10, len(y))
    z = W.height(x, y)
    n = len(x)
    clump_h = np.repeat(rng.uniform(0.22, 0.5, len(cx)), k) * (1.0 + 0.8 * rng.uniform(0, 1, n) ** 5)
    hgt = clump_h * rng.uniform(0.6, 1.1, n)
    hgt = hgt * np.clip((np.hypot(x - 0.9, y + 6.5) - 4.0) / 14.0, 0.45, 1.0) * np.clip((np.hypot(x, y) - 0.8) / 3.0, 0.3, 1.0)
    ang = rng.uniform(0, 2 * np.pi, n)
    # trockenes Gras: ocker bis olivgrau, mondrot angehaucht; je Horst eine Grundfarbe
    tone = np.repeat(rng.uniform(0, 1, len(cx)), k)[:, None]
    col = (np.array((96, 78, 52))[None] * (1 - tone) + np.array((70, 78, 58))[None] * tone) * rng.uniform(0.75, 1.15, n)[:, None]
    t, c = _blades(x, y, z, hgt, ang, rng.uniform(0.15, 0.45, n), 0.035, rng.uniform(0.10, 0.35, n), col)
    tris_all.append(t)
    cols_all.append(c)

    # Duerres Gestruepp: dornige Aeste, die sich aus einem Punkt fiedern
    ns = 60
    r = rng.uniform(28.0, R * 0.8, ns)
    a = rng.uniform(0, 2 * np.pi, ns)
    sx, sy = r * np.cos(a) + 0.5, r * np.sin(a) - 4.0
    ok = frei(sx, sy) & ~((np.abs(sx) < 3.0) & (sy < 6.0))
    sx, sy = sx[ok], sy[ok]
    m = 14
    x, y = np.repeat(sx, m), np.repeat(sy, m)
    z = W.height(x, y)
    n = len(x)
    size = np.repeat(rng.uniform(0.5, 1.0, len(sx)), m)
    ang = rng.uniform(0, 2 * np.pi, n)
    hgt = size * rng.uniform(0.5, 1.0, n)
    col = np.array((70, 52, 46))[None] * rng.uniform(0.7, 1.2, n)[:, None]
    t, c = _blades(x, y, z, hgt, ang, rng.uniform(0.35, 0.8, n), 0.022, rng.uniform(-0.2, 0.2, n), col)
    tris_all.append(t)
    cols_all.append(c)
    # Nebenaeste: kurze Gabeln auf halber Hoehe
    ang2 = ang + rng.uniform(-1.0, 1.0, n)
    hz2 = hgt * 0.5
    x2 = x + np.cos(ang) * 0.4 * hgt * 0.5
    y2 = y + np.sin(ang) * 0.4 * hgt * 0.5
    t, c = _blades(x2, y2, z + hgt * 0.45, hz2, ang2, rng.uniform(0.5, 1.0, n), 0.015, rng.uniform(0.0, 0.3, n), col * 0.9)
    tris_all.append(t)
    cols_all.append(c)

    # Felsbrocken: abgerundete, flache Facettenkoerper, kuehl-violett, mit etwas Moos
    mrocks = 30
    r = rng.uniform(5.0, R * 0.8, mrocks)
    a = rng.uniform(0, 2 * np.pi, mrocks)
    for i in range(mrocks):
        cx_, cy_ = r[i] * math.cos(a[i]) + 0.5, r[i] * math.sin(a[i]) - 4.0
        if abs(cx_) < 14.0 and -14 < cy_ < 30:
            continue
        sz = rng.uniform(0.5, 1.9)
        cz_ = float(W.height(np.array(cx_), np.array(cy_))) - 0.2 * sz
        b = Buf()
        b.sphere((cx_, cy_, cz_ + 0.25 * sz), sz * rng.uniform(0.8, 1.2), sz * rng.uniform(0.7, 1.1), sz * rng.uniform(0.4, 0.6),
                 np.array((78, 70, 84)) * rng.uniform(0.8, 1.2), n=6, m=4)
        t, c, _ = b.arrays()
        tris_all.append(t)
        cols_all.append(c)
    tris = np.concatenate(tris_all)
    cols = np.concatenate(cols_all)
    return mesh_from_tris("Kuppe", tris, cols, np.zeros_like(cols), mat)


def build_path(W, mat, rng):
    """Feiner Weg ueber die Kuppe: Band mit Spurrillen, Mittelstreifen, ausgefransten Raendern, dazu Randsteine und Wegmarken."""
    ys = np.concatenate([np.linspace(-9.0, 12.0, 90), np.linspace(12.0, 130.0, 180)[1:]])
    nu = 97
    uu = np.linspace(-1.0, 1.0, nu)                    # Anteil der Wegbreite (Band reicht 1,9 x ueber die halbe Breite)
    Y = np.repeat(ys[:, None], nu, 1)
    wb = W.weg_breite(Y)
    ext = 1.9
    U = uu[None, :] * wb * ext
    X = W.path_x(Y) + U
    Z = W.height(X, Y) + 0.05
    rel = np.abs(U) / wb
    n1 = fbm(X / 3.0, Y / 3.0, W.seed + 51, 3)
    n2 = fbm(X * 1.6, Y * 1.6, W.seed + 52, 3)
    erde = np.array((150, 126, 118))[None, None, :] * (0.78 + 0.45 * n1[..., None])
    kies = np.array((182, 164, 160))[None, None, :] * (0.7 + 0.6 * n2[..., None])
    mix = smooth((n2 - 0.55) * 4)[..., None]
    col = erde * (1 - mix) + kies * mix
    fein = fbm(X * 7.0, Y * 7.0, W.seed + 54, 2)
    col = col * (0.72 + 0.55 * fein[..., None])
    # Spurrillen: dunkle Rinnen bei +-0,55 Breite, Mittelstreifen mit Gras
    rut = np.exp(-((rel - 0.52) / 0.10) ** 2)
    col = col * (1 - 0.85 * rut[..., None] * (0.7 + 0.3 * n1[..., None]))
    mitte = np.exp(-(rel / 0.22) ** 2) * smooth((n1 - 0.35) * 3) * (1 - smooth(Y / 90.0))
    gras = np.array((60, 62, 46))[None, None, :] * (0.8 + 0.4 * n2[..., None])
    col = col * (1 - 0.7 * mitte[..., None]) + gras * 0.7 * mitte[..., None]
    # Rand: Gras franst aus (Rauschen verschiebt die Kante), Kante geht in die Geländefarbe ueber
    kante = 1.0 + 0.45 * (fbm(X * 0.9, Y * 0.9, W.seed + 53, 3) - 0.5) * 2
    inn = 1 - smooth((rel / kante - 0.80) / 0.28)
    grund = np.array((34, 40, 40))[None, None, :] * (0.75 + 0.5 * n1[..., None])
    col = grund * (1 - inn[..., None]) + col * inn[..., None]
    # Band-Rand knapp ueber dem Gelaende absenken, damit nichts schwebt
    Z = Z - 0.04 * smooth((rel - 0.9) / 1.0)
    # Ferne: Farbe geht in die Gelaendefarbe zurueck
    far = smooth((Y - 90.0) / 40.0)[..., None]
    col = col * (1 - far) + grund * far
    obj = mesh_from_grid("Weg", X[0], ys, Z, col, mat) if False else _grid_2d("Weg", X, Y, Z, col, mat)
    return obj


def _grid_2d(name, X, Y, Z, colors, mat):
    ny, nx = Z.shape
    verts = np.stack([X, Y, Z], axis=-1).reshape(-1, 3)
    idx = np.arange(nx * ny).reshape(ny, nx)
    a, b, c, d = idx[:-1, :-1].ravel(), idx[:-1, 1:].ravel(), idx[1:, 1:].ravel(), idx[1:, :-1].ravel()
    tris = np.concatenate([np.stack([a, b, c], 1), np.stack([a, c, d], 1)])
    mesh = bpy.data.meshes.new(name)
    mesh.vertices.add(len(verts))
    mesh.vertices.foreach_set("co", verts.astype(np.float32).ravel())
    mesh.loops.add(len(tris) * 3)
    mesh.loops.foreach_set("vertex_index", tris.astype(np.int32).ravel())
    mesh.polygons.add(len(tris))
    mesh.polygons.foreach_set("loop_start", (np.arange(len(tris)) * 3).astype(np.int32))
    mesh.polygons.foreach_set("loop_total", np.full(len(tris), 3, np.int32))
    mesh.polygons.foreach_set("use_smooth", np.ones(len(tris), bool))
    mesh.update()
    for attr, data in (("Col", lin(colors.reshape(-1, 3))), ("Em", np.zeros((len(verts), 3)))):
        ca = mesh.color_attributes.new(attr, "FLOAT_COLOR", "POINT")
        rgba = np.concatenate([data, np.ones((len(verts), 1))], axis=1).astype(np.float32)
        ca.data.foreach_set("color", rgba.ravel())
    obj = bpy.data.objects.new(name, mesh)
    obj.data.materials.append(mat)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def build_path_props(W, mat, rng):
    """Randsteine am Weg und wenige Wegmarken: schiefes Schild ohne Schrift, alter Grenzstein, umgefallener Zaunpfosten."""
    tris_all, cols_all = [], []

    def add(b):
        t, c, _ = b.arrays()
        tris_all.append(t)
        cols_all.append(c)

    # Randsteine: flache, abgerundete Brocken in Gruppen links und rechts der Wegkante
    for i in range(70):
        y = rng.uniform(-3.0, 95.0) ** 1.0
        side = rng.choice([-1.0, 1.0])
        wb = float(W.weg_breite(np.array(y)))
        x = float(W.path_x(np.array(y))) + side * wb * rng.uniform(0.95, 1.35)
        if math.hypot(x - 0.1, y) < 1.4:
            continue
        sz = rng.uniform(0.16, 0.5) * (0.5 if y < 12 else 1.0)
        z = float(W.height(np.array(x), np.array(y)))
        b = Buf()
        b.sphere((x, y, z + 0.1 * sz), sz * rng.uniform(0.9, 1.6), sz * rng.uniform(0.8, 1.3), sz * rng.uniform(0.45, 0.65),
                 np.array((84, 76, 88)) * rng.uniform(0.8, 1.2), n=6, m=4)
        add(b)

    def stand(y, side, off):
        wb = float(W.weg_breite(np.array(y)))
        x = float(W.path_x(np.array(y))) + side * (wb * 1.45 + off)
        return x, float(W.height(np.array(x), np.array(y)))

    # Grenzstein: niedriger, verwitterter Block mit abgeschraegter Kuppe, leicht gekippt
    x, z = stand(21.0, 1.0, 0.3)
    b = Buf()
    b.box((x, 21.0, z - 0.15), (0.62, 0.5, 1.05), yaw=0.4, col=(88, 82, 92), taper=0.78)
    b.box((x + 0.02, 21.0, z + 0.78), (0.52, 0.42, 0.22), yaw=0.5, col=(76, 74, 82), taper=0.7)
    b.sphere((x + 0.18, 20.8, z + 1.02), 0.22, 0.2, 0.12, (66, 76, 58), n=6, m=3)         # Moos
    add(b)
    # Schiefes Schild ohne Schrift: Pfahl und ein Brett, Pfahl gekippt, zweites Brett abgebrochen
    x, z = stand(38.0, -1.0, 0.5)
    b = Buf()
    tilt = np.array([0.20, 0.06, 1.0])
    base = np.array([x, 38.0, z - 0.2])
    top = base + tilt / np.linalg.norm(tilt) * 2.5
    b.tube([base, top], [0.075, 0.06], n=5, col=(58, 46, 42))
    c = base + tilt / np.linalg.norm(tilt) * 2.05
    ax = np.array([1.0, 0.1, 0.18]); ax /= np.linalg.norm(ax)
    up = np.array([-0.16, 0, 1.0]); up /= np.linalg.norm(up)
    for lo, hi, ang in ((0.0, 0.5, 0.0), ):
        p0 = c - ax * 0.62 + up * 0.0
        p1 = c + ax * 0.62 + up * 0.05
        p2 = c + ax * 0.62 + up * 0.36
        p3 = c - ax * 0.62 + up * 0.30
        b.quad(p0, p1, p2, p3, (74, 60, 52))
        b.quad(p3, p2, p1, p0, (62, 50, 44))
    add(b)
    # Umgefallener Zaunpfosten mit abgebrochenem Stumpf, quer am Wegrand
    x, z = stand(12.0, -1.0, 0.9)
    b = Buf()
    a0 = np.array([x - 0.9, 11.3, z + 0.14]); a1 = np.array([x + 0.9, 12.7, z + 0.2])
    b.tube([a0, a1], [0.09, 0.08], n=5, col=(60, 48, 42))
    b.tube([[x + 1.4, 12.5, z - 0.05], [x + 1.4, 12.5, z + 0.5]], [0.09, 0.07], n=5, col=(56, 44, 40))
    add(b)
    # Kiesel auf dem Weg, dichter an den Spurrillen; wenige groessere Trittsteine in der Mitte
    npb = 1500
    y = -3.0 + 63.0 * rng.uniform(0, 1, npb) ** 1.8
    wb = W.weg_breite(y)
    x = W.path_x(y) + wb * rng.uniform(-1.1, 1.1, npb)
    ok = np.hypot(x - 0.1, y) > 1.0
    for xi, yi, wi in zip(x[ok], y[ok], wb[ok]):
        sz = rng.uniform(0.025, 0.07) * (1.0 + 0.012 * yi)
        if rng.uniform() < 0.04:
            sz *= 2.4
        z = float(W.height(np.array(xi), np.array(yi)))
        b = Buf()
        b.sphere((xi, yi, z + 0.02), sz * rng.uniform(1.0, 1.5), sz * rng.uniform(0.9, 1.3), sz * 0.45,
                 np.array((108, 100, 110)) * rng.uniform(0.75, 1.2), n=5, m=3)
        add(b)
    # Randgras: dichte, hohe Buschel, die den Wegrand ausfransen
    nc = 700
    y = rng.uniform(-3.0, 110.0, nc) ** 1.0
    side = rng.choice([-1.0, 1.0], nc)
    wb = W.weg_breite(y)
    x = W.path_x(y) + side * wb * rng.uniform(0.85, 1.7, nc)
    ok = np.hypot(x - 0.1, y) > 1.2
    x, y = x[ok], y[ok]
    k = 7
    xx, yy = np.repeat(x, k) + rng.normal(0, 0.12, len(x) * k), np.repeat(y, k) + rng.normal(0, 0.12, len(x) * k)
    n = len(xx)
    z = W.height(xx, yy)
    hg = np.repeat(rng.uniform(0.3, 0.7, len(x)), k) * rng.uniform(0.6, 1.1, n) * np.clip((yy + 3.0) / 22.0, 0.3, 1.0)
    tone = np.repeat(rng.uniform(0, 1, len(x)), k)[:, None]
    col = (np.array((104, 84, 56))[None] * (1 - tone) + np.array((74, 84, 60))[None] * tone) * rng.uniform(0.8, 1.2, n)[:, None]
    t, c = _blades(xx, yy, z, hg, rng.uniform(0, 2 * np.pi, n), rng.uniform(0.15, 0.5, n), 0.04, rng.uniform(0.1, 0.35, n), col)
    tris_all.append(t)
    cols_all.append(c)
    tris = np.concatenate(tris_all)
    cols = np.concatenate(cols_all)
    return mesh_from_tris("Wegmarken", tris, cols, np.zeros_like(cols), mat)


def build_kreuze(W, mat, rng, n):
    """Gotische Grabkreuze am Wegrand, in der Tiefe gestaffelt: Stein mit Dreipass-Enden, Radkreuz, Eisenkreuz, Stelen; verwittert, schief, einzelne gebrochen oder versunken."""
    # (Bauform, y, Seite, Abstand vom Wegrand in m, Hoehe, Neigung x/y Grad, Gier, Versenkung m, gebrochen, Alter/Helligkeit, Moos)
    liste = [("stele", 11.0, -1, 2.4, 1.8, (3, 8), 0.45, 0.12, False, 1.05, 0.5),
             ("kleeblatt", 14.0, -1, 5.8, 2.1, (-4, -6), 0.15, 0.05, False, 0.85, 0.8),
             ("rad", 19.0, -1, 11.5, 2.5, (2, 9), -0.35, 0.15, False, 1.12, 0.5),
             ("kleeblatt", 19.0, -1, 2.2, 3.0, (-3, 10), 0.8, 0.1, True, 0.72, 1.0),
             ("eisen", 17.0, 1, 0.3, 2.8, (5, -7), 0.6, 0.0, False, 1.0, 0.0),
             ("kleeblatt", 24.0, 1, 0.6, 2.5, (3, -5), -0.5, 0.1, False, 1.18, 0.4),
             ("stele", 46.0, 1, 3.5, 2.1, (4, 6), -0.6, 0.1, False, 0.9, 0.7)]
    bau = dict(stele=kreuz_stele, kleeblatt=kreuz_kleeblatt, rad=kreuz_rad, eisen=kreuz_eisen)
    tris_all, cols_all, ems_all = [], [], []
    for idx, (art, y, side, off, h, lean, yaw, sink, brk, ton, moos) in enumerate(liste[:n]):
        wb = float(W.weg_breite(np.array(y)))
        x = float(W.path_x(np.array(y))) + side * (wb * 1.5 + off)
        z = float(W.height(np.array(x), np.array(y)))
        b = bau[art](rng, h, brk) if art == "kleeblatt" else bau[art](rng, h)
        tint = (1.0, 1.0, 1.0) if art == "eisen" else tuple(np.array((1.0, 1.0, 1.0)) * np.array((1.0 + rng.uniform(-0.04, 0.04), 1.0, 1.0 + rng.uniform(-0.05, 0.08))))
        b = altern(b, rng, ton=ton, moos=moos, tint=tint, stein=(art != "eisen"), seed=3 + idx)
        _rot_buf(b, yaw, lean, (x, y, z - sink))
        t, c, e = b.arrays()
        tris_all.append(t)
        cols_all.append(c)
        ems_all.append(e)
        # Gras um den Fuss, damit sie wie eingewachsen wirken
        k = 7
        xx, yy = x + rng.normal(0, 0.45, 14 * k), y + rng.normal(0, 0.4, 14 * k)
        zz = W.height(xx, yy)
        n_ = len(xx)
        col = np.array((96, 80, 56))[None] * rng.uniform(0.8, 1.2, n_)[:, None]
        t, c = _blades(xx, yy, zz, rng.uniform(0.3, 0.7, n_), rng.uniform(0, 6.28, n_), rng.uniform(0.15, 0.5, n_), 0.04,
                       rng.uniform(0.1, 0.35, n_), col)
        tris_all.append(t)
        cols_all.append(c)
        ems_all.append(np.zeros_like(c))
    if not tris_all:
        return None
    tris = np.concatenate(tris_all)
    cols = np.concatenate(cols_all)
    ems = np.concatenate(ems_all)
    return mesh_from_tris("Kreuze", tris, cols, ems, mat)


# --- Vordergrund (Runde 9): Pfuetze, Steine, toter Baum ------------------------------------------------------------

def zweig(b, rng, p0, richtung, laenge, r0, tiefe, col, xmin=None):
    """Toter Ast: leicht gebogener Zug aus Rohren, verzweigt sich in 2-3 duennere Aeste.
    xmin: kleinste erlaubte x-Richtung (Einheitsvektor); mit 0.1 wachsen Aeste nie nach links (zum Schloss hin)."""
    d = np.asarray(richtung, float)
    d = d / np.linalg.norm(d)
    n = 6
    pts = [np.asarray(p0, float)]
    for i in range(n):
        d = d + rng.normal(0, 0.17, 3) + np.array((0, 0, -0.03 if tiefe > 0 else 0.0))
        if xmin is not None:
            d[0] = max(d[0], xmin * np.linalg.norm(d)) if xmin > 0 else min(d[0], xmin * np.linalg.norm(d))
        d = d / np.linalg.norm(d)
        pts.append(pts[-1] + d * laenge / n)
    rr = np.linspace(r0, r0 * 0.25, n + 1)
    b.tube(pts, rr, n=5, col=col, caps=(False, True))
    if tiefe > 0:
        for _ in range(int(rng.integers(2, 4))):
            k = int(rng.integers(2, n + 1))
            ax = np.cross(d, rng.normal(0, 1, 3))
            nd = d + ax / (np.linalg.norm(ax) + 1e-9) * rng.uniform(0.7, 1.4)
            if xmin is not None:
                nd[0] = max(nd[0], xmin * np.linalg.norm(nd)) if xmin > 0 else min(nd[0], xmin * np.linalg.norm(nd))
            zweig(b, rng, pts[k], nd, laenge * rng.uniform(0.45, 0.7), rr[k] * 0.7, tiefe - 1, col, xmin)


def toter_baum(W, mat, rng, x, y, hoehe, neigung=(0.0, 0.0), nur_rechts=False, stamm_r=1.0, seite=1.0):
    """Kahler Baum: gedrehter Stamm mit wenigen weit ausgreifenden Aesten (Rahmen am Bildrand)."""
    z = float(W.height(np.array(x), np.array(y)))
    b = Buf()
    col = (34, 30, 40)
    stamm = [np.array((x, y, z - 0.3))]
    for i in range(7):
        dx_ = rng.normal(0, 0.12)
        stamm.append(stamm[-1] + np.array((neigung[0] + (seite * abs(dx_) if nur_rechts else dx_), neigung[1] + rng.normal(0, 0.12), hoehe / 7)))
    xmin = 0.1 * seite if nur_rechts else None
    b.tube(stamm, np.linspace(0.34, 0.10, 8) * stamm_r, n=7, col=col, caps=(False, True))
    for a in np.linspace(0, 2 * np.pi, 5, endpoint=False) + rng.uniform(0, 1):          # Wurzelanlauf
        d = np.array((math.cos(a), math.sin(a), -0.25))
        b.tube([stamm[0] + (0, 0, 0.5), stamm[0] + d * 0.8 + (0, 0, 0.1), stamm[0] + d * 1.5 - (0, 0, 0.1)], [0.2, 0.12, 0.04],
               n=5, col=col, caps=(False, True))
    for k in (3, 4, 5, 6, 7):
        for _ in range(2):
            a = rng.uniform(0, 2 * np.pi)
            d = np.array((math.cos(a) * 1.2, math.sin(a) * 0.6, rng.uniform(0.25, 0.9)))
            if nur_rechts:
                d[0] = seite * (abs(d[0]) + 0.3)
            zweig(b, rng, stamm[k], d, hoehe * rng.uniform(0.28, 0.45), 0.09 * (1.2 - k / 9.0), 2, col, xmin)
    zweig(b, rng, stamm[-1], (0.2, 0.0, 1.0), hoehe * 0.25, 0.08, 2, col, xmin)
    t, c, e = b.arrays()
    ob = mesh_from_tris("ToterBaum", t, c, e, mat)
    BAUM["objekt"], BAUM["pos"], BAUM["W"] = ob, (x, y), W
    return ob


BAUM = {}


def baum_platzieren(cam, P, Wpx, Hpx):
    """Setzt den toten Baum je Ansicht an den rechten Bildrand: Stammachse `baum_rand` Grad innerhalb (negativ: ausserhalb) der
    rechten Bildkante, in `baum_abstand` m Entfernung. So steht er in jedem Format nur angeschnitten da und weit vom Schloss weg.
    P["baum_rand"] = None blendet ihn in dieser Ansicht aus."""
    ob = BAUM.get("objekt")
    if ob is None:
        return
    rand = P.get("baum_rand", 0.5)
    if rand is None:                                    # in dieser Ansicht kein Baum: weit unter das Gelaende schieben
        ob.location = (0.0, 0.0, -500.0)
        bpy.context.view_layer.update()
        return
    d = P.get("baum_abstand", 7.0)
    halb = cam.data.angle_x / 2                                                   # horizontaler Halbwinkel der Ansicht
    if P.get("baum_seite", 1.0) < 0:                                              # Runde 9g: Baum am linken Rand, `rand` Grad innerhalb
        yaw = math.radians(P["cam_az"]) - halb + math.radians(rand)
    else:
        yaw = math.radians(P["cam_az"]) + halb - math.radians(rand)
    nx, ny = cam.location[0] + d * math.sin(yaw), cam.location[1] + d * math.cos(yaw)
    x0, y0 = BAUM["pos"]
    W = BAUM["W"]
    dz = float(W.height(np.array(nx), np.array(ny))) - float(W.height(np.array(x0), np.array(y0)))
    ob.location = (nx - x0, ny - y0, dz)
    bpy.context.view_layer.update()


def build_vorder(W, mat, rng, P):
    """Pfuetze (Maske, wird in der Nachbearbeitung zum Spiegel des Blutmonds), Steine und ein toter Baum am Bildrand."""
    px, py, rx, ry = P["pfuetze"]
    n_a, n_r = 56, 10
    ang = np.linspace(0, 2 * np.pi, n_a, endpoint=False)
    rad = 1 + 0.22 * (fbm(np.cos(ang) * 2 + 7, np.sin(ang) * 2 - 3, W.seed + 301, 3) - 0.5) * 2
    A, Rr = np.meshgrid(ang, np.linspace(0.0, 1.0, n_r), indexing="ij")
    X = px + np.cos(A) * Rr * rx * rad[:, None]
    Y = py + np.sin(A) * Rr * ry * rad[:, None]
    zc = float(W.height(np.array(px), np.array(py)))
    Z = np.maximum(np.full_like(X, zc + 0.04), W.height(X, Y) + 0.02)     # Wasserspiegel: eben, nie unter dem Gelaende
    verts = np.stack([X, Y, Z], -1).reshape(-1, 3)
    idx = np.arange(n_a * n_r).reshape(n_a, n_r)
    nxt = np.roll(idx, -1, axis=0)
    tris = []
    for i in range(n_a):
        for j in range(n_r - 1):
            tris.append([verts[idx[i, j]], verts[idx[i, j + 1]], verts[nxt[i, j + 1]]])
            tris.append([verts[idx[i, j]], verts[nxt[i, j + 1]], verts[nxt[i, j]]])
    tris = np.array(tris)
    cols = np.full((len(tris), 3), 18.0)
    pf = mesh_from_tris("Pfuetze", tris, cols, np.zeros_like(cols), mat)
    b = Buf()                                                                    # Steine am Pfuetzenrand und auf dem Weg
    for i in range(14):
        a = rng.uniform(0, 2 * np.pi)
        r = rng.uniform(1.0, 1.35)
        x, y = px + math.cos(a) * rx * r, py + math.sin(a) * ry * r
        sz = rng.uniform(0.07, 0.28)
        z = float(W.height(np.array(x), np.array(y)))
        b.sphere((x, y, z + 0.05 * sz), sz * rng.uniform(1.0, 1.7), sz * rng.uniform(0.9, 1.4), sz * rng.uniform(0.45, 0.7),
                 np.array((70, 66, 80)) * rng.uniform(0.8, 1.2), n=6, m=4)
    for (x, y, sz) in ((-2.6, -3.6, 0.38), (3.6, -2.3, 0.3), (-1.2, -2.2, 0.2), (0.9, -2.9, 0.16)):
        z = float(W.height(np.array(x), np.array(y)))
        b.sphere((x, y, z + 0.1 * sz), sz * 1.5, sz * 1.1, sz * 0.7, np.array((74, 70, 84)) * rng.uniform(0.85, 1.1), n=6, m=4)
    t, c, e = b.arrays()
    mesh_from_tris("VorderSteine", t, c, e, mat)
    for (x, y, h, nx, ny) in P.get("baeume_tot", ((5.0, 2.0, 4.6, 0.0, 0.0),)):
        toter_baum(W, mat, rng, x, y, h, (nx, ny), nur_rechts=P.get("baum_rechts", False), stamm_r=P.get("stamm_r", 1.0),
                   seite=P.get("baum_seite", 1.0))
    return pf


def build_trees(W, mat, rng):
    """Nadelbaeume als Kegelstapel; nah fein, fern groeber (Fernwald zusaetzlich als Gelaendefarbe)."""
    P = W.P
    tris_unit = []
    tiers = [(0.10, 0.30, 0.50), (0.34, 0.24, 0.78), (0.60, 0.16, 1.0)]
    sides = 7
    for z0, r, z1 in tiers:
        a = np.linspace(0, 2 * np.pi, sides, endpoint=False)
        ring = np.stack([r * np.cos(a), r * np.sin(a), np.full(sides, z0)], 1)
        top = np.array([0, 0, z1])
        for j in range(sides):
            tris_unit.append([ring[j], ring[(j + 1) % sides], top])
    tris_unit = np.array(tris_unit)        # (21, 3, 3)
    all_pos, all_scale = [], []
    fov = math.radians(P["hfov"]) * 0.75
    rings = [(8, 150, 4.2, 1.0), (150, 520, 7.0, 1.3), (520, 1500, 12.0, 2.0)]
    for r0, r1, spacing, grow in rings:
        # Fahrstrahl-Streifen vor der Kamera: y von r0 bis r1, x innerhalb Sichtkegel + Rand
        area = (r1 - r0) * (r1 + r0) * math.tan(fov) * 1.6
        count = int(min(area / spacing ** 2, 24000))
        y = rng.uniform(r0, r1, count)
        x = rng.uniform(-1, 1, count) * (y + 80) * math.tan(fov) * 1.5 + rng.uniform(-30, 30, count)
        ok = rng.uniform(0, 1, count) < W.forest(x, y) ** (0.45 if r1 <= 150 else 0.8)
        x, y = x[ok], y[ok]
        # Sichtachse zum Schloss und Platz fuer den Schriftzug freihalten
        co_ = P["cam_offset"]
        az_t = np.degrees(np.arctan2(x - co_[0], y - co_[1]))
        keep = ~((np.abs(az_t - P["castle_az"]) < P["clear_az"]) & (y < 700))
        keep &= ~((y < P["near_free"]) & (az_t > P["free_az0"]) & (az_t < P["free_az1"]))
        x, y = x[keep], y[keep]
        # nicht auf dem Weg und nicht auf dem Felsen
        ok = np.abs(x - W.path_x(y)) > (3.4 + 0.006 * y)
        ok &= np.hypot(x - W.cx, y - W.cy) > P["crag_r"] * 0.55
        x, y = x[ok], y[ok]
        z = W.height(x, y) - 0.3
        sc = rng.uniform(0.7, 1.35, len(x)) * grow
        all_pos.append(np.stack([x, y, z], 1))
        all_scale.append(sc)
    pos = np.concatenate(all_pos)
    sc = np.concatenate(all_scale)
    hgt = 11.0 * sc
    wid = 5.5 * sc
    tris = (tris_unit[None] * np.stack([wid, wid, hgt], 1)[:, None, None, :] + pos[:, None, None, :]).reshape(-1, 3, 3)
    shade = rng.uniform(0.7, 1.25, len(pos))
    base = np.array((16, 26, 25))
    cols = np.repeat((base[None] * shade[:, None]), len(tris_unit), axis=0)
    # oberste Stufe etwas heller (Mondlicht an den Spitzen, vom Licht ohnehin getragen)
    return mesh_from_tris("Waelder", tris, cols, np.zeros_like(cols), mat), len(pos)


def build_trees_neu(W, mat, rng):
    """Runde 9d: Wald aus vielen Baumformen (tools/steam/wald.py): Tannen in Bestaenden, breite Tannen, kahle Laubbaeume,
    Totholz, einzelne hoehere Baeume, Lichtungen; vordere Reihen mit Lichtsaum vom Mond an den Kronen."""
    P = W.P
    formen = wald.formen(np.random.default_rng(P["seed"] + 77))
    fov = math.radians(P["hfov"]) * 0.75
    rings = [(8, 150, 4.2, 1.0), (150, 520, 7.0, 1.3), (520, 1500, 12.0, 2.0)]
    Ts, Cs, Es = [], [], []
    md = moon_dir(P)
    for r0, r1, spacing, grow in rings:
        area = (r1 - r0) * (r1 + r0) * math.tan(fov) * 1.6
        count = int(min(area / spacing ** 2, 24000))
        y = rng.uniform(r0, r1, count)
        x = rng.uniform(-1, 1, count) * (y + 80) * math.tan(fov) * 1.5 + rng.uniform(-30, 30, count)
        ok = rng.uniform(0, 1, count) < W.forest(x, y) ** (0.45 if r1 <= 150 else 0.8)
        lichtung = smooth((fbm(x / 38 + 11, y / 38 - 7, W.seed + 41, 3) - 0.30) * 7.0)          # Lichtungen und Luecken
        ok &= rng.uniform(0, 1, count) < 0.25 + 0.75 * lichtung
        x, y = x[ok], y[ok]
        co_ = P["cam_offset"]
        az_t = np.degrees(np.arctan2(x - co_[0], y - co_[1]))
        keep = ~((np.abs(az_t - P["castle_az"]) < P["clear_az"]) & (y < 700))
        keep &= ~((y < P["near_free"]) & (az_t > P["free_az0"]) & (az_t < P["free_az1"]))
        x, y = x[keep], y[keep]
        ok = np.abs(x - W.path_x(y)) > (3.4 + 0.006 * y)
        ok &= np.hypot(x - W.cx, y - W.cy) > P["crag_r"] * 0.55
        x, y = x[ok], y[ok]
        z = W.height(x, y) - 0.3
        stand = fbm(x / 90 + 3, y / 90 + 5, W.seed + 51, 3)                                     # Bestaende gleicher Art
        art = wald.arten_waehlen(rng, np.clip((stand - 0.25) * 2.2, 0, 1))
        hoehe = 11.0 * grow * rng.uniform(0.6, 1.25, len(x)) * (0.85 + 0.45 * fbm(x / 60, y / 60 + 9, W.seed + 61, 3))
        hoehe = hoehe * np.where(rng.uniform(0, 1, len(x)) < 0.08, 1.35, 1.0)                  # einzelne hoehere Baeume
        hoehe = np.where(art == wald.LAUB, hoehe * 0.8, hoehe)
        breite = hoehe * rng.uniform(0.85, 1.25, len(x))
        rim = smooth((520.0 - y) / 360.0)                                                       # nur die vorderen Reihen
        t, c, e = wald.instanzen(rng, formen, np.stack([x, y, z], 1), hoehe, breite, art, rim_dir=tuple(md),
                                 rim=P.get("wald_rim", 0.35), rim_maske=rim)
        Ts.append(t); Cs.append(c); Es.append(e)
    tris, cols, ems = np.concatenate(Ts), np.concatenate(Cs), np.concatenate(Es)
    return mesh_from_tris("Waelder", tris, cols, ems, mat), len(tris) // 20


# --- Schloss --------------------------------------------------------------------------------------------------

def build_castle(rng, scale=1.0):
    """Eigenes Schloss: Ringmauer mit Tuermen, grosse Halle mit Spitzbogenfenstern, hoher Bergfried mit Strebe-
    tuermchen, ein schiefer Turm, eine zerbrochene Ruine. Lokale Achsen: x rechts, y Tiefe, z oben, Front bei -y."""
    b = Buf()
    stone = np.array((66, 58, 68))
    dark = np.array((34, 30, 40))
    roof = np.array((28, 24, 34))
    glow = lin(np.array((255, 168, 70))) * 5.5

    def sc(col, j=0.12):
        return col * (1 + rng.uniform(-j, j))

    # Ringmauer: unregelmaessiges Vieleck
    nv = 11
    ang = np.linspace(0, 2 * np.pi, nv, endpoint=False) + rng.uniform(-0.12, 0.12, nv)
    rad = 52 + rng.uniform(-7, 8, nv)
    vx, vy = rad * np.cos(ang), rad * np.sin(ang) * 0.82
    for i in range(nv):
        j = (i + 1) % nv
        d = np.array((vx[j] - vx[i], vy[j] - vy[i], 0))
        L = np.linalg.norm(d)
        yaw = math.atan2(d[1], d[0])
        c = np.array(((vx[i] + vx[j]) / 2, (vy[i] + vy[j]) / 2, 0))
        b.box(c, (L, 4.8, 15 + rng.uniform(-1.5, 2.5)), yaw, sc(stone * 0.85))
        # Zinnen: Reihe kleiner Bloecke
        for k in range(int(L // 4)):
            t = (k + 0.5) / int(L // 4)
            cc = np.array((vx[i] + (vx[j] - vx[i]) * t, vy[i] + (vy[j] - vy[i]) * t, 15.5))
            b.box(cc, (2.2, 5.0, 2.2), yaw, sc(stone * 0.8), base=True)
        # Tuerme an den Ecken
        h = rng.uniform(24, 34)
        b.tube([(vx[i], vy[i], 0), (vx[i], vy[i], h)], 6.0, n=10, col=sc(stone * 0.9), caps=(False, False))
        b.tube([(vx[i], vy[i], h), (vx[i], vy[i], h + 1.6)], [7.0, 7.0], n=10, col=sc(dark), caps=(False, False))
        b.cone((vx[i], vy[i], h + 1.6), 7.2, rng.uniform(13, 20), n=10, col=sc(roof))

    # Grosse Halle (hinten links), Front zur Kamera mit Spitzbogenfenstern
    hall_c = np.array((-8.0, 12.0, 0.0))
    b.box(hall_c, (50, 17, 24), 0.0, sc(stone))
    b.gable(hall_c + np.array((0, 0, 24)), 52, 20, 15, 0.0, sc(roof))
    for k in range(6):
        x = hall_c[0] - 20 + k * 8
        # Strebepfeiler
        b.box((x + 4, hall_c[1] - 9.5, 0), (2.2, 3.4, 19), 0.0, sc(stone * 0.9), taper=0.6)
        b.cone((x + 4, hall_c[1] - 9.5, 19), 1.6, 5, n=4, col=sc(roof))
        # Spitzbogenfenster: Leuchtflaeche
        yy = hall_c[1] - 8.6
        w, h1, h2 = 2.6, 9.0, 12.6
        z0 = 6.0
        pts = [(x - w / 2, yy, z0), (x + w / 2, yy, z0), (x + w / 2, yy, z0 + h1), (x, yy, z0 + h2),
               (x - w / 2, yy, z0 + h1)]
        em = glow * rng.uniform(0.45, 1.1) * (1.0 if rng.uniform() < 0.82 else 0.0)
        b.add([[pts[0], pts[2], pts[1]], [pts[0], pts[4], pts[2]], [pts[4], pts[3], pts[2]]], np.array((120, 70, 30)), em)

    # Bergfried: hoch, mit Umlauf und Spitze; Eck-Tuermchen
    kc = np.array((16.0, 4.0, 0.0))
    b.box(kc, (22, 22, 66), 0.0, sc(stone), taper=0.86)
    b.tube([(kc[0], kc[1], 66), (kc[0], kc[1], 74)], [13, 13], n=8, col=sc(dark), caps=(False, False))   # Umlauf
    b.tube([(kc[0], kc[1], 74), (kc[0], kc[1], 96)], [9.5, 8.0], n=8, col=sc(stone * 0.9), caps=(False, False))
    b.cone((kc[0], kc[1], 96), 9.0, 46, n=8, col=sc(roof))
    for sx in (-1, 1):
        for sy in (-1, 1):
            c = (kc[0] + sx * 10.5, kc[1] + sy * 10.5, 0)
            hh = 70 + rng.uniform(-5, 6)
            b.tube([(c[0], c[1], 0), (c[0], c[1], hh)], 3.0, n=6, col=sc(stone), caps=(False, False))
            b.cone((c[0], c[1], hh), 3.6, 17, n=6, col=sc(roof))
    # Fenster am Bergfried (wenige)
    for z in (30, 44, 58):
        yy = kc[1] - 11.4 + (z - 30) * 0.0
        yy = kc[1] - 11.0 * (1 - 0.14 * z / 66) - 0.2
        w, h1, h2 = 2.0, 4.5, 6.4
        x = kc[0] + rng.uniform(-3, 3)
        pts = [(x - w / 2, yy, z), (x + w / 2, yy, z), (x + w / 2, yy, z + h1), (x, yy, z + h2), (x - w / 2, yy, z + h1)]
        em = glow * rng.uniform(0.5, 1.0)
        b.add([[pts[0], pts[2], pts[1]], [pts[0], pts[4], pts[2]], [pts[4], pts[3], pts[2]]], np.array((120, 70, 30)), em)

    # Schiefer Turm links, duenn und hoch
    tc = np.array((-34.0, -4.0, 0.0))
    path = [(tc[0] + 0.06 * z, tc[1], z) for z in (0, 30, 60, 85)]
    b.tube(path, [6.5, 5.6, 4.6, 4.0], n=8, col=sc(stone), caps=(False, False))
    b.cone((path[-1][0], path[-1][1], 85), 5.0, 36, n=8, col=sc(roof))
    # Ruine rechts: abgebrochener Turm mit zackiger Krone
    rc = np.array((46.0, -2.0, 0.0))
    b.tube([(rc[0], rc[1], 0), (rc[0], rc[1], 44)], 7.5, n=8, col=sc(stone * 0.9), caps=(False, False))
    for k in range(8):
        a = 2 * np.pi * k / 8
        hh = 44 + rng.uniform(0, 11)
        b.box((rc[0] + 6.2 * math.cos(a), rc[1] + 6.2 * math.sin(a), 0), (3.4, 3.4, hh), a, sc(stone * 0.85), taper=0.7)
    # Spitztuermchen auf der Halle
    for x in (-30, 12):
        b.cone((x, 6.0, 38), 2.0, 22, n=4, col=sc(roof))
        b.box((x, 6.0, 24), (3, 3, 14), 0.0, sc(stone))
    b.transform(0.0, (0, 0, 0), scale)
    return b


# --- Jaeger ---------------------------------------------------------------------------------------------------

def build_hunter_body(P, coat_col, rng):
    """Grobe Figur aus Grundkoerpern, Blick nach +y. Aermel und Pistole kommen als Modell dazu."""
    b = Buf()
    coat = np.array(coat_col, float)
    trousers = coat * 0.7
    leather = np.array((30, 24, 24))
    skin = np.array((92, 70, 62))
    # Stiefel und Beine
    for sx in (-1, 1):
        b.box((sx * 0.13, 0.05, 0.0), (0.15, 0.34, 0.30), 0.0, leather * 1.1)
        b.tube([(sx * 0.12, 0.0, 0.28), (sx * 0.12, 0.0, 1.0)], [0.075, 0.095], n=7, col=trousers, caps=(False, False))
    # Mantel: Schoesse mit Schlitz hinten, Taille, Brustkorb, Schultern
    rings = [(0.36, 0.40, 0.30), (0.62, 0.34, 0.25), (0.95, 0.28, 0.20), (1.18, 0.26, 0.19), (1.38, 0.31, 0.20),
             (1.50, 0.26, 0.17)]
    path = [(0, 0, r[0]) for r in rings]
    b.tube(path, [r[1] for r in rings], [r[2] for r in rings], n=12, col=coat, caps=(True, False), ref=(0, 1, 0))
    # Schlitz hinten: dunkle Keilflaeche, wirkt wie Mantelschoss
    b.add([[(0.0, -0.38, 0.38), (-0.16, -0.30, 0.70), (0.16, -0.30, 0.70)]], coat * 0.55)
    # flatternde Mantelzipfel (Wind von rechts), gibt der Silhouette Zug
    b.add([[(-0.18, -0.30, 0.39), (-0.46, -0.52, 0.31), (-0.06, -0.36, 0.76)],
           [(0.04, -0.34, 0.40), (-0.30, -0.62, 0.28), (-0.10, -0.40, 0.80)]], coat * 0.9)
    # Guertel mit Tasche
    b.tube([(0, 0, 0.99), (0, 0, 1.06)], [0.285, 0.285], [0.215, 0.215], n=12, col=leather, caps=(False, False))
    b.box((-0.2, -0.17, 0.92), (0.14, 0.09, 0.15), 0.0, leather * 1.2)
    # Kragen, Hals, Kopf, Haar
    b.tube([(0, 0, 1.46), (0, 0.0, 1.62)], [0.17, 0.15], [0.14, 0.12], n=10, col=coat * 1.1, caps=(False, False))
    b.tube([(0, 0.0, 1.56), (0, 0.0, 1.66)], 0.055, n=8, col=skin, caps=(False, False))
    b.sphere((0, 0.0, 1.76), 0.095, 0.11, 0.125, col=skin)
    b.sphere((0, -0.025, 1.785), 0.1, 0.115, 0.125, col=np.array((22, 18, 22)))
    # Schultern: weiche Kugeln, damit der Aermel anschliesst
    for sx in (-1, 1):
        b.sphere((sx * 0.29, 0.0, 1.42), 0.085, col=coat)
    # linker Arm haengt, Hand im Handschuh (leer)
    L = P["left_hand"]
    b.tube([(-0.29, 0.0, 1.42), (-0.33, 0.03, 1.08), L], [0.075, 0.07, 0.06], n=7, col=coat, caps=(False, True))
    b.sphere((L[0], L[1] + 0.02, L[2] - 0.07), 0.05, 0.045, 0.075, col=leather * 1.1)
    return b


def find_new(before):
    return [o for o in bpy.data.objects if o.name not in before]


def import_model(name):
    before = {o.name for o in bpy.data.objects}
    bpy.ops.import_scene.gltf(filepath=os.path.join(ROOT, "assets", "models", name))
    objs = find_new(before)
    for o in objs:
        if o.type == "MESH":
            me = o.data
            me.transform(o.matrix_world)
            o.parent = None
            o.matrix_world = Matrix.Identity(4)
    meshes = [o for o in objs if o.type == "MESH"]
    for o in [o for o in objs if o.type != "MESH"]:
        bpy.data.objects.remove(o)
    return meshes


def import_glb(pfad):
    """glb laden, Weltmatrizen einbacken, Hilfsobjekte entfernen; liefert die Netze."""
    before = {o.name for o in bpy.data.objects}
    bpy.ops.import_scene.gltf(filepath=pfad)
    objs = find_new(before)
    for o in objs:
        if o.type == "MESH":
            o.data.transform(o.matrix_world)
            o.parent = None
            o.matrix_world = Matrix.Identity(4)
    meshes = [o for o in objs if o.type == "MESH"]
    for o in [o for o in objs if o.type != "MESH"]:
        bpy.data.objects.remove(o)
    return meshes


def tausche_schoss(teile, pfad):
    """coat_l der Teile durch coat_l aus <pfad> ersetzen (gleiche Haltung, anderer Schnitt des Schosses)."""
    fremd = import_glb(pfad)
    neu = [o for o in fremd if o.name.split(".")[0] == "coat_l"]
    alt = [o for o in teile if o.name.split(".")[0] == "coat_l"]
    if len(neu) != 1 or len(alt) != 1:
        raise SystemExit("--schoss: coat_l fehlt oder ist doppelt")
    rest = [o for o in teile if o not in alt]
    for o in [o for o in fremd if o not in neu] + alt:
        bpy.data.objects.remove(o)
    print("SCHOSS coat_l aus", os.path.basename(pfad), flush=True)
    return rest + neu


def jaeger_silhouette(parts, P):
    """Mantel weniger blau-satt (Saettigung/Helligkeit gesenkt) und ein rot-orangenes Kantenlicht (Fresnel-Emission)."""
    for o in parts:
        for m in o.data.materials:
            nt = m.node_tree
            bsdf = [n for n in nt.nodes if n.type == "BSDF_PRINCIPLED"][0]
            out = [n for n in nt.nodes if n.type == "OUTPUT_MATERIAL"][0]
            links = bsdf.inputs["Base Color"].links
            if links and (P["coat_sat"] != 1.0 or P["coat_val"] != 1.0):
                src = links[0].from_socket
                hs = nt.nodes.new("ShaderNodeHueSaturation")
                hs.inputs["Saturation"].default_value = P["coat_sat"]
                hs.inputs["Value"].default_value = P["coat_val"]
                nt.links.new(src, hs.inputs["Color"])
                nt.links.new(hs.outputs["Color"], bsdf.inputs["Base Color"])
            if P["rim_str"] <= 0:
                continue
            lw = nt.nodes.new("ShaderNodeLayerWeight")
            lw.inputs["Blend"].default_value = P["rim_blend"]
            mul = nt.nodes.new("ShaderNodeMath")
            mul.operation = "MULTIPLY"
            mul.inputs[1].default_value = P["rim_str"]
            nt.links.new(lw.outputs["Fresnel"], mul.inputs[0])
            em = nt.nodes.new("ShaderNodeEmission")
            em.inputs["Color"].default_value = (*P["rim_col"], 1.0)
            nt.links.new(mul.outputs["Value"], em.inputs["Strength"])
            add = nt.nodes.new("ShaderNodeAddShader")
            nt.links.new(bsdf.outputs["BSDF"], add.inputs[0])
            nt.links.new(em.outputs["Emission"], add.inputs[1])
            nt.links.new(add.outputs["Shader"], out.inputs["Surface"])


def stil_modell(parts, spec, P):
    """Gemeinsame Materialeinstellungen der fertigen Modelle: matt, lineare Texturfilter."""
    for o in parts:
        for m in o.data.materials:
            m.use_nodes = True
            for n in m.node_tree.nodes:
                if n.type == "TEX_IMAGE":
                    n.interpolation = "Linear"
            bsdf = [n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"]
            if bsdf and "Specular IOR Level" in bsdf[0].inputs:
                bsdf[0].inputs["Specular IOR Level"].default_value = spec


def sample_texture_color(obj):
    """Mittlere Farbe des Aermels aus seiner Textur (UV-Abtastung)."""
    me = obj.data
    mat = me.materials[0]
    img = None
    for n in mat.node_tree.nodes:
        if n.type == "TEX_IMAGE":
            img = n.image
    w, h = img.size
    px = np.array(img.pixels[:]).reshape(h, w, 4)
    uv = np.zeros(len(me.loops) * 2)
    me.uv_layers[0].data.foreach_get("uv", uv)
    uv = uv.reshape(-1, 2)
    x = np.clip((uv[:, 0] * w).astype(int), 0, w - 1)
    y = np.clip((uv[:, 1] * h).astype(int), 0, h - 1)
    rgb = px[y, x, :3]
    c = rgb.mean(axis=0)
    out = srgb(c) * 255
    return out


def cut_sleeve(forearm, cuff, s_cut):
    """Aermel hinter dem Ellbogen kappen; liefert (Schnittmitte, Achse, Halbmesser am Schnitt) im Modellraum."""
    fv = np.array([v.co[:] for v in forearm.data.vertices])
    cv = np.array([v.co[:] for v in cuff.data.vertices])
    c0 = cv.mean(axis=0)
    u = fv.mean(axis=0) - c0
    # Achse: vom Stulpenzentrum zum Schwerpunkt der fernsten Punkte
    far = fv[np.argsort(-np.linalg.norm(fv - c0, axis=1))[:max(10, len(fv) // 12)]].mean(axis=0)
    u = far - c0
    u /= np.linalg.norm(u)
    s = (fv - c0) @ u
    cut = c0 + u * s_cut
    bm = bmesh.new()
    bm.from_mesh(forearm.data)
    geom = list(bm.verts) + list(bm.edges) + list(bm.faces)
    bmesh.ops.bisect_plane(bm, geom=geom, plane_co=Vector(cut), plane_no=Vector(u), clear_outer=True, clear_inner=False)
    bm.to_mesh(forearm.data)
    bm.free()
    nv = np.array([v.co[:] for v in forearm.data.vertices])
    sn = (nv - c0) @ u
    near = nv[np.abs(sn - s_cut) < 0.01]
    center = near.mean(axis=0) if len(near) else cut
    radius = float(np.linalg.norm((near - center) - np.outer((near - center) @ u, u), axis=1).max()) if len(near) else 0.08
    print("Aermel: Achse", np.round(u, 3), "Schnitt bei", s_cut, "Punkte", len(nv), "Halbmesser", round(radius, 3),
          "Max s", round(float(sn.max()), 3))
    return center, u, radius, c0


def rot_z(deg):
    return Matrix.Rotation(math.radians(deg), 4, "Z")


def rot_x(deg):
    return Matrix.Rotation(math.radians(deg), 4, "X")


# --- Himmel, Nebel, Nachbearbeitung ---------------------------------------------------------------------------

def moon_dir(P):
    az, el = math.radians(P["moon_az"]), math.radians(P["moon_el"])
    return np.array((math.sin(az) * math.cos(el), math.cos(az) * math.cos(el), math.sin(el)))


def cam_dirs(cam, W, H):
    hf = cam.data.angle_x
    t = math.tan(hf / 2)
    xs = (2 * (np.arange(W) + 0.5) / W - 1) * t
    ys = (1 - 2 * (np.arange(H) + 0.5) / H) * t * H / W
    gx, gy = np.meshgrid(xs, ys)
    d = np.stack([gx, gy, -np.ones_like(gx)], -1)
    R = np.array(cam.matrix_world.to_3x3())
    d = d @ R.T
    return d / np.linalg.norm(d, axis=-1, keepdims=True)


def moon_layer(dirs, P, hfov_rad, nah):
    """Blutmond: Scheibe mit Limbus, Maria, Kratern; liefert (Farbe linear, Deckung)."""
    m = moon_dir(P)
    cosang = np.clip(dirs @ m, -1, 1)
    theta = np.arccos(cosang)
    Rm = math.radians(P["moon_r"])
    pix = hfov_rad / dirs.shape[1]
    cover = np.clip((Rm - theta) / pix + 0.5, 0, 1)
    # Tangentialebene
    up = np.array((0, 0, 1.0))
    e1 = np.cross(m, up)
    e1 /= np.linalg.norm(e1)
    e2 = np.cross(e1, m)
    u = (dirs @ e1) / Rm
    v = (dirs @ e2) / Rm
    r2 = np.clip(u * u + v * v, 0, 1)
    limb = 0.72 + 0.28 * np.sqrt(1 - r2)
    seed = 4242
    maria = smooth((fbm(u * 1.7 + 3, v * 1.7 - 2, seed, 5) - 0.5) * 5 + 0.3)
    detail = fbm(u * 9 + 1, v * 9 + 5, seed + 3, 4)
    blotch = smooth((fbm(u * 3.1 - 4, v * 3.1 + 7, seed + 11, 4) - 0.5) * 3.0 + 0.5)
    shade = limb * (1.0 - 0.22 * maria - 0.10 * blotch) * (0.94 + 0.12 * detail)
    k = P.get('kontrast', 0.0)
    shade = shade + np.exp(-((Rm - theta) / (Rm * 0.07)) ** 2) * (theta < Rm) * 0.5 * k       # hellerer Mondrand
    shade = np.clip(shade, 0.05, 1.3)
    if nah:
        shade = np.floor(shade * 6) / 6
    low = smooth((-v + 0.2) / 1.2)
    base = lin((184, 40, 34))[None, None, :] * (1 - low[..., None]) + lin((222, 82, 44))[None, None, :] * low[..., None]
    col = base * shade[..., None] * 1.6
    return col, cover, theta


def sky_color(dirs, P, nah):
    z = dirs[..., 2]
    el = np.arcsin(np.clip(z, -1, 1))
    k = P.get("kontrast", 0.0)
    hor = lin((96, 38, 58)) * (1 + 0.32 * k)
    mid = lin((44, 16, 40)) * (1 - 0.30 * k)
    top = lin((9, 5, 17)) * (1 - 0.25 * k)
    t = np.clip(el / math.radians(30), 0, 1)
    t1 = smooth(t * 2.2)
    t2 = smooth((t - 0.25) / 0.75)
    col = hor[None, None, :] * (1 - t1[..., None]) * 1.0 + mid[None, None, :] * (t1 * (1 - t2))[..., None] + top[None, None, :] * (t1 * t2)[..., None]
    col = np.where(el[..., None] < 0, hor[None, None, :], col)
    # Horizontbaender (duenne, vom Mond rot beleuchtete Wolken): sehr dezent
    az = np.arctan2(dirs[..., 0], dirs[..., 1])
    st = fbm(az * 9.0 + 5.0, el * 85.0, P["seed"] + 77, 5)
    band = smooth((st - 0.52) * 4.0) * smooth(el / 0.06) * (1 - smooth((el - 0.42) / 0.25))
    col = col * (1 - band[..., None] * (0.5 + 0.25 * k)) + lin((120, 36, 48))[None, None, :] * (band * 0.28 * (1 + 0.9 * k))[..., None]
    return col


def stars(dirs, P, hfov_rad):
    """Sterne: Staerke (H, W) und Farbe (H, W, 3, linear). sterne_hell = 0: wie Runde 7; > 0: heller, zahlreicher, wenige grosse mit Schein,
    Farbe kuehl-weiss bis blassrosa."""
    H, W = dirs.shape[:2]
    hell = P.get("sterne_hell", 0.0)
    az = np.arctan2(dirs[..., 0], dirs[..., 1])
    el = np.arcsin(np.clip(dirs[..., 2], -1, 1))
    cell = hfov_rad / W * 11.0
    ix, iy = np.floor(az / cell), np.floor(el / cell)
    rnd = _hash(ix, iy, 99)
    rnd2 = _hash(ix, iy, 123)
    fx = (az / cell - ix) - 0.5
    fy = (el / cell - iy) - 0.5
    px = _hash(ix, iy, 5) - 0.5
    py = _hash(ix, iy, 6) - 0.5
    d = np.hypot(fx - px * 0.6, fy - py * 0.6) * 11.0
    fade = smooth(el / 0.18)
    if hell <= 0:
        st = np.exp(-d * d * 0.8) * (rnd < 0.012) * (0.25 + 0.75 * rnd2)
        return st * fade, np.broadcast_to(lin((230, 210, 220)), st.shape + (3,))
    dichte = 0.012 + 0.014 * hell
    gross = _hash(ix, iy, 321) < 0.10                                  # wenige grosse Sterne
    r = np.where(gross, 1.9, 1.0)
    core = np.exp(-d * d * 0.8 / (r * r))
    halo = np.where(gross, np.exp(-d * d * 0.09) * 0.14, 0.0)
    st = (core + halo) * (rnd < dichte) * (0.4 + 0.6 * rnd2) * (1.0 + 1.0 * hell)
    t = _hash(ix, iy, 777)[..., None]
    col = lin((205, 222, 255))[None, None, :] * (1 - t) + lin((255, 206, 222))[None, None, :] * t
    return st * fade, col


def bloom(img, sigma_px, strength, thr):
    hi = np.maximum(img - thr, 0)
    out = img.copy()
    acc = np.zeros_like(img)
    for k, w in ((1.0, 0.5), (2.6, 0.32), (6.5, 0.22)):
        acc += bh.gaussian_blur(hi, sigma_px * k) * w
    return out + acc * strength


def height_fog_tau(cam_pos, dirs, dist, P, ground_ref):
    """Optische Dicke fuer Dunst, der im Tal dichter liegt (exponentiell in der Hoehe)."""
    H = P["fog_h"]
    zc = cam_pos[2] - ground_ref
    zp = zc + dirs[..., 2] * dist
    dz = zp - zc
    safe = np.where(np.abs(dz) < 1e-3, 1e-3, dz)
    integ = np.where(np.abs(dz) < 1e-3, dist * np.exp(-zc / H),
                     dist * H * (np.exp(-zc / H) - np.exp(-zp / H)) / safe)
    return P["fog_height"] * np.maximum(integ, 0)


# --- Hauptablauf ----------------------------------------------------------------------------------------------

def render_to_array(path, W, H):
    bpy.context.scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    img = bpy.data.images.load(path, check_existing=False)
    arr = np.array(img.pixels[:], np.float32).reshape(H, W, 4)[::-1]
    bpy.data.images.remove(img)
    return arr


def setze_kamera(cam, P, hz):
    cam.data.angle = math.radians(P["hfov"])
    co = P["cam_offset"]
    cam.location = (co[0], co[1], hz + co[2])
    az, pt = math.radians(P["cam_az"]), math.radians(P["cam_pitch"])
    look = Vector((math.sin(az) * math.cos(pt), math.cos(az) * math.cos(pt), math.sin(pt)))
    cam.rotation_euler = look.to_track_quat("-Z", "Y").to_euler()
    bpy.context.view_layer.update()


# --- Runde 9: Nachbearbeitung mit den Bausteinen aus tools/steam/nachbearbeitung.py ------------------------------

def titel_sperre(ansicht, Wpx, Hpx, rand=1.25):
    """Rechtecke der Schriftzuege (aus ausschnitte.json) in Bildpunkten dieser Ansicht, mit Rand; 1 = frei halten."""
    sp = np.zeros((Hpx, Wpx), np.float32)
    with open(os.path.join(HERE, "ausschnitte.json"), encoding="utf-8") as f:
        tab = json.load(f)
    for name, e in tab["standard"].items():
        lg = e.get("logo")
        if e["ansicht"] != ansicht or not lg:
            continue
        fw, fh = tab["formate"][name]
        cx, cy, cw = e["ausschnitt"]
        crop_w = cw * Wpx
        crop_h = crop_w * fh / fw
        lx = (cx * Wpx) + lg[0] * crop_w
        ly = (e["ausschnitt"][1] * Wpx) + lg[1] * crop_h
        lw = lg[2] * crop_w * rand
        lh = lg[2] * crop_w / 4.2 * rand * 1.25
        x0, x1 = int(max(0, lx - lw / 2)), int(min(Wpx, lx + lw / 2))
        y0, y1 = int(max(0, ly - lh / 2)), int(min(Hpx, ly + lh / 2))
        sp[y0:y1, x0:x1] = 1.0
    return sp


def jaeger_kopfzone(hm, Wpx, Hpx):
    """Gesicht und Hutkrempe des Jaegers: oberes Drittel der Silhouette mit Rand, fuer die Asche gesperrt."""
    sp = np.zeros_like(hm, np.float32)
    ys, xs = np.where(hm > 0.5)
    if len(xs) == 0:
        return sp
    x0, x1, y0, y1 = xs.min(), xs.max(), ys.min(), ys.max()
    bw, bh_ = x1 - x0, y1 - y0
    sp[max(0, int(y0 - 0.05 * bh_)):int(y0 + 0.34 * bh_), max(0, int(x0 - 0.15 * bw)):int(x1 + 0.15 * bw)] = 1.0
    return sp


def himmel_spiegel(dirs, P, hfov_rad, nah, Wpx):
    """Himmel samt Mond in Blickrichtungen (fuer die Spiegelung in der Pfuetze), ohne Sterne und Fledermaeuse."""
    skyc = sky_color(dirs, P, nah)
    mcol, mcover, theta = moon_layer(dirs, P, hfov_rad * dirs.shape[1] / Wpx, nah)
    Rm = math.radians(P["moon_r"])
    glow = (np.exp(-theta / (Rm * 1.6)) * 0.55 + np.exp(-(theta / (Rm * 2.4)) ** 1.3) * 0.22)[..., None]
    skyc = skyc + lin((196, 48, 44))[None, None, :] * glow
    return skyc * (1 - mcover[..., None]) + mcol * mcover[..., None]


def pfuetze_einsetzen(img, pm, dirs, P, hfov_rad, nah, Wpx, Hpx, cam, dist):
    """Pfuetze: echte Spiegelung der Szene (Jaeger, Kreuze, Schloss, Mond) per Strahlverfolgung im Bildraum, ausserhalb des Bildes
    der gespiegelte Himmel. Dunkles Wasser, Wellen, flacher Blick = staerkere Spiegelung."""
    R = np.array(cam.matrix_world.to_3x3())
    ersatz = lambda dm_: himmel_spiegel(dm_[None, :, :], P, hfov_rad, nah, Wpx)[0]
    res = nb.spiegelung(img, dist, pm, np.array(cam.location[:]), R, hfov_rad, dirs, wellen=P.get("wellen", 0.012),
                        seed=P["seed"] + 5, ersatz=ersatz)
    if res is None:
        return img
    y0, y1, x0, x1, refl = res
    refl = bh.gaussian_blur(refl.astype(np.float32), max(1.0, Wpx / 1100.0) * P.get("spiegel_weich", 0.0) * 2.5 if P.get("spiegel_weich") else max(1.0, Wpx / 1100.0))        # Wasser: Spiegelbild weich (spiegel_weich = Vielfaches)
    el = -dirs[y0:y1, x0:x1, 2]
    fres = np.clip(0.25 + 1.5 * (1 - np.clip(el / 0.4, 0, 1)) ** 2, 0.25, 0.9)[..., None]
    m = bh.gaussian_blur(pm[y0:y1, x0:x1, None].astype(np.float32), max(0.8, Wpx / 2500.0))[..., 0:1]
    sub = img[y0:y1, x0:x1]
    img = img.copy()
    img[y0:y1, x0:x1] = sub * (1 - m) + (sub * 0.10 + refl * fres * P.get("spiegel", 0.75)) * m
    return img


def runde9_bild(img, P, ansicht, vname, Wpx, Hpx, dirs, md, hm, mcover, alpha, T_, masks, hfov, nah, cam, dist):
    """Pfuetze, Lichtsaum am Jaeger, Strahlen, Glut, Asche, Farbstimmung (linear, vor Belichtung)."""
    if "pfuetze" in masks:
        img = pfuetze_einsetzen(img, masks["pfuetze"], dirs, P, hfov, nah, Wpx, Hpx, cam, dist)
    mdot2 = (dirs @ md)
    my, mx = np.unravel_index(int(np.argmax(mdot2)), mdot2.shape)
    ys, xs = np.where(hm > 0.5)
    if P["licht"] > 0 and len(xs):
        hc = (xs.mean(), ys.mean())
        st = np.full(hm.shape, P["licht"], np.float32)
        if P.get("licht_beine"):                       # ab der Mitte des Jaegers nach unten auf licht_beine abschwaechen
            t = np.clip((np.arange(hm.shape[0], dtype=np.float32) - (ys.min() + 0.5 * (ys.max() - ys.min()))) / (0.5 * (ys.max() - ys.min())), 0, 1)
            st = st * (1 - t * (1 - P["licht_beine"] / P["licht"]))[:, None]
        if "hand" in masks:                            # Runde 10: an der haengenden Hand schwaecher, sonst leuchtet jeder Finger als Roehre
            h_ = np.clip(bh.gaussian_blur(masks["hand"][..., None], Wpx / 500.0)[..., 0] * 2.5, 0, 1)
            st = st * (1 - (1 - P["hand_saum"]) * h_)
        img, _ = nb.lichtsaum(img, hm, (mx - hc[0], my - hc[1]), st, lin((255, 92, 48)), Wpx / 300.0)
    if P["strahl"] > 0:
        hell = np.clip(mcover * 1.0, 0, 1)
        quelle = (float(mx), float(my))
        ray, acc = nb.strahlen(np.zeros_like(img), quelle, hell, np.clip(alpha[..., 0], 0, 1), 1.0, lin((255, 72, 50)))
        gewicht = (1 - alpha) + alpha * (1 - T_) * 0.9
        img = img + ray * P["strahl"] * 1.6 * gewicht
    if P["glut"] > 0:
        img = bloom(img, Wpx / 160.0, P["glut"], 0.75)
    if P["stimmung"] > 0:
        img = nb.farbstimmung(img, P["stimmung"])
    if P["asche"]:
        sperre = np.maximum(jaeger_kopfzone(hm, Wpx, Hpx), titel_sperre(ansicht, Wpx, Hpx, P["titel_rand"]))
        funken, flocken = nb.asche(Hpx, Wpx, P["seed"] + 700, sperre, lin((255, 120, 50)), lin((190, 150, 170)))
        img = img + funken * 0.9 + flocken * 0.8
    return img


def render_ansicht(scene, cam, P, ansicht, Wpx, Hpx, tmp, out_dir, nah, md, body_obj, pistol_parts, hand_parts, castle_obj, samples, pfuetze=None, vname=""):
    scene.view_layers[0].material_override = None
    scene.cycles.samples = samples
    scene.cycles.use_denoising = True
    scene.cycles.max_bounces = 3

    tiefe_nur = bool(os.environ.get("TIEFE_NUR"))               # Runde 9j: nur die Tiefenkarte (Kameraabstand) fuer den Funkenflug schreiben
    beauty = None if tiefe_nur else render_to_array(os.path.join(tmp, "beauty.exr"), Wpx, Hpx)

    # Entfernung: Material-Override mit Kameraabstand als Emission, ohne Entrauschen
    dm = bpy.data.materials.new("Entfernung")
    dm.use_nodes = True
    nt = dm.node_tree
    nt.nodes.clear()
    o_ = nt.nodes.new("ShaderNodeOutputMaterial")
    e_ = nt.nodes.new("ShaderNodeEmission")
    cd = nt.nodes.new("ShaderNodeCameraData")
    nt.links.new(cd.outputs["View Distance"], e_.inputs["Color"])
    nt.links.new(e_.outputs["Emission"], o_.inputs["Surface"])
    scene.view_layers[0].material_override = dm
    scene.cycles.samples = 4
    scene.cycles.use_denoising = False
    scene.cycles.max_bounces = 0
    dist_raw = render_to_array(os.path.join(tmp, "dist.exr"), Wpx, Hpx)
    if tiefe_nur:
        d_ = np.where(dist_raw[..., 3] > 1e-3, dist_raw[..., 0] / np.maximum(dist_raw[..., 3], 1e-3), 3000.0).astype(np.float32)
        im_ = bpy.data.images.new("tiefe", Wpx, Hpx, alpha=False, float_buffer=True)
        rgba_ = np.ones((Hpx, Wpx, 4), np.float32)
        rgba_[..., 0] = rgba_[..., 1] = rgba_[..., 2] = d_
        im_.pixels = rgba_[::-1].ravel()                      # Blender speichert von unten nach oben
        im_.filepath_raw = os.path.join(out_dir, f"tiefe-{ansicht}.exr")
        im_.file_format = "OPEN_EXR"
        im_.save()
        print("Fertig: Tiefenkarte", ansicht, "min", float(d_.min()), "median", float(np.median(d_)), flush=True)
        return
    # Masken: nur Jaeger bzw. nur Schloss sichtbar
    scene.view_layers[0].material_override = None
    masks = {}
    for nm, show in (("hunter", tuple(body_obj)), ("castle", tuple(castle_obj)),
                     ("gebaeude", tuple(o for o in castle_obj if not o.name.endswith("_fels")))):          # Gebaeude ohne Felsen (nur fuer die Pruefmaske)
        for o in scene.objects:
            if o.type == "MESH":
                o.hide_render = o not in show
        masks[nm] = render_to_array(os.path.join(tmp, nm + ".exr"), Wpx, Hpx)[..., 3]
        for o in scene.objects:
            o.hide_render = False
    if BAUM.get("objekt") is not None:
        # Pruefung: Baum und Schloss duerfen sich nicht beruehren (Schloss-Maske ohne Baum gerendert, Baum-Maske nur Baum)
        for o in scene.objects:
            if o.type == "MESH":
                o.hide_render = o is not BAUM["objekt"]
        mb = render_to_array(os.path.join(tmp, "baum.exr"), Wpx, Hpx)[..., 3]
        for o in scene.objects:
            o.hide_render = False
        bau = int(0.60 * Hpx)                                 # nur Gebaeude, ohne Schlosshuegel und Gelaende darunter
        schloss = (masks["castle"] > 0.02)[:bau]
        baum = (mb > 0.02)[:bau]
        luecken = []                                          # je Zeile: Abstand Baum links - Schloss rechts, in Bildbreiten
        for r in range(bau):
            sx, bx = np.nonzero(schloss[r])[0], np.nonzero(baum[r])[0]
            if len(sx) and len(bx):
                luecken.append((bx.min() - sx.max()) / Wpx)
        print("BAUMPRUEFUNG", ansicht, "Baumanteil %.1f %%" % (100.0 * (mb > 0.02).mean()),
              "Ueberdeckung Schloss (Gebaeude)", int((schloss & baum).sum()), "kleinster Abstand %.1f %% der Breite" % (100 * min(luecken)) if luecken else "kein Zeilenpaar", flush=True)
        masks["baum"] = mb
    if P.get("hand_saum", 1.0) != 1.0:
        # Maske der haengenden Hand, so wie sie zu sehen ist (alles andere als Holdout)
        for o in scene.objects:
            if o.type == "MESH" and o.name.split(".")[0] != "hand_l":
                o.is_holdout = True
        masks["hand"] = render_to_array(os.path.join(tmp, "hand.exr"), Wpx, Hpx)[..., 3]
        for o in scene.objects:
            o.is_holdout = False
        print("HANDMASKE Bildpunkte", int((masks["hand"] > 0.5).sum()), flush=True)
    if pfuetze is not None:
        # Pfuetze: alles andere als Holdout, so verdeckt der Jaeger sie richtig
        for o in scene.objects:
            if o.type == "MESH" and o is not pfuetze:
                o.is_holdout = True
        masks["pfuetze"] = render_to_array(os.path.join(tmp, "pfuetze.exr"), Wpx, Hpx)[..., 3]
        for o in scene.objects:
            o.is_holdout = False

    # ---- Nachbearbeitung (linear) ----
    hfov = cam.data.angle_x
    dirs = cam_dirs(cam, Wpx, Hpx)
    alpha = np.clip(beauty[..., 3:4], 0, 1)
    colr = np.where(alpha > 1e-3, beauty[..., :3] / np.maximum(alpha, 1e-3), 0)
    dist = np.where(dist_raw[..., 3:4] > 1e-3, dist_raw[..., 0:1] / np.maximum(dist_raw[..., 3:4], 1e-3), 3000.0)
    cam_pos = np.array(cam.location[:])
    ground_ref = P["hz"] - P["valley"]
    tau_d = dist / P["fog_dist"]
    tau_h = height_fog_tau(cam_pos, dirs, dist[..., 0], P, ground_ref)[..., None]
    k = P.get("kontrast", 0.0)
    if k > 0:
        cm, hm = masks["castle"][..., None], masks["hunter"][..., None]
        geo = (1 - cm) * (1 - hm)
        az_ = np.arctan2(dirs[..., 0], dirs[..., 1])[..., None]
        prox = np.exp(-((az_ - math.radians(P["castle_az"])) / math.radians(7.0)) ** 2)
        tau_h = tau_h * (1 - 0.5 * k * (1 - prox))                       # Nebel nur am Schlossfuss dicht, nicht flaechig
        reihe = smooth((dist - 70) / 25) * (1 - smooth((dist - 230) / 30))      # nahe Baumreihe: dunkler, kuehler
        fern = smooth((dist - 330) / 40)                                         # ferne Reihe: heller, roeter im Dunst
        colr = colr * (1 - geo * reihe * 0.42 * k * np.array((1.0, 0.9, 0.55))[None, None, :])
        colr = colr * (1 + geo * fern * 0.55 * k) + lin((120, 30, 34))[None, None, :] * (geo * fern * 0.10 * k)
        colr = colr * (1 - cm * 0.30 * k)                                        # Schloss dunkler gegen den Mond
        win = np.clip((colr[..., 0:1] - 0.30) * 3.0, 0, 1) * cm
        colr = colr * (1 + win * 0.9 * k)                                        # Fensterlichter staerker
    tau = tau_d + tau_h
    T_ = np.exp(-tau) * (1 - smooth((dist - 1700.0) / 1100.0))      # Gelaenderand geht ganz im Dunst auf
    mdot = np.clip(dirs @ md, 0, 1)[..., None]
    fogc = lin((98, 40, 62))[None, None, :] * 1.0 + lin((180, 56, 54))[None, None, :] * (mdot ** 6) * 0.55
    if nah:
        T_ = np.floor(T_ * 10 + 0.5) / 10
    scene_col = colr * T_ + fogc * (1 - T_)
    if P.get("wald_dunst", 0) > 0 or P.get("boden_nebel", 0) > 0:
        # Runde 9d: Luftperspektive (ferne Reihen heller und roeter) und Bodennebel in den Senken zwischen den Reihen; nicht auf Schloss und Jaeger
        geo2 = (1 - masks["castle"][..., None]) * (1 - masks["hunter"][..., None]) * alpha
        dunstc = fogc * 1.25 + lin((120, 36, 44))[None, None, :] * 0.25
        hw = P.get("wald_dunst", 0) * smooth((dist - 90) / 650) * geo2
        scene_col = scene_col * (1 - hw) + dunstc * hw
        zp = cam_pos[2] + dirs[..., 2:3] * dist - ground_ref
        bn = P.get("boden_nebel", 0) * np.exp(-np.maximum(zp - P.get("boden_h", 9.0), 0) / P.get("boden_skala", 7.0)) * smooth((dist - 110) / 260) * geo2
        bn = np.clip(bn, 0, 0.88)
        scene_col = scene_col * (1 - bn) + dunstc * 1.15 * bn

    skyc = sky_color(dirs, P, nah)
    mcol, mcover, theta = moon_layer(dirs, P, hfov, nah)
    glow = (np.exp(-theta / (math.radians(P["moon_r"]) * 1.6)) * 0.55 + np.exp(-(theta / (math.radians(P["moon_r"]) * 2.4)) ** 1.3) * 0.22)[..., None]
    skyc = skyc + lin((196, 48, 44))[None, None, :] * glow * (0.55 if nah else 1.0)
    kk = P.get('kontrast', 0.0)
    Rm_ = math.radians(P['moon_r'])
    skyc = skyc + lin((240, 100, 64))[None, None, :] * (np.exp(-((theta - Rm_) / (Rm_ * 0.07)) ** 2) * (theta > Rm_) * 0.40 * kk)[..., None]     # Halo am Mondrand
    st, stcol = stars(dirs, P, hfov)
    skyc = skyc + st[..., None] * stcol * 0.6 * (1 - np.clip(glow * 3, 0, 1))
    skyc = skyc * (1 - mcover[..., None]) + mcol * mcover[..., None]
    if P["fledermaeuse"]:
        bcov, bstr = bats_layer(cam, Wpx, Hpx, P)
        skyc = skyc * (1 - bstr[..., None]) + lin((10, 6, 12))[None, None, :] * bstr[..., None]
    img = scene_col * alpha + skyc * (1 - alpha)
    # Dunst vor dem Mond: ferne Raender nehmen etwas Mondschein auf
    if not nah:
        img = bloom(img, Wpx / 420.0, 0.55, 0.9)
    img = runde9_bild(img, P, ansicht, vname, Wpx, Hpx, dirs, md, masks["hunter"], mcover, alpha, T_, masks, hfov, nah, cam, dist)
    img = img * P["exposure"]
    # sanfte Kurve und Vignette
    img = img / (1 + 0.06 * img)
    out = srgb(img) * 255
    if not nah:
        yy, xx = np.mgrid[0:Hpx, 0:Wpx]
        out = nb.vignette(out, P["vig"], P["vig_unten"])
    out = np.clip(out, 0, 255)
    bh.save_png(out, os.path.join(out_dir, f"key-art-{ansicht}.png"))

    moon_mask = mcover
    mask_rgb = np.stack([masks["hunter"], masks["gebaeude"], moon_mask], -1) * 255
    bh.save_png(mask_rgb, os.path.join(out_dir, f"maske-{ansicht}.png"))
    # Lage der Teile im Bild (Pixel, Master) fuer den Zuschnitt
    def bbox(m, thr=0.5):
        ys, xs = np.where(m > thr)
        if len(xs) == 0:
            return None
        return [int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1]
    info = dict(ansicht=ansicht, name=P["name"], breite=Wpx, hoehe=Hpx, jaeger=bbox(masks["hunter"]),
                schloss=bbox(masks["gebaeude"]), mond=bbox(moon_mask))
    if "baum" in masks:                                                        # Runde 9g: Lage des Baums (Logo sitzt mittig ueber dem Stammfuss)
        mb_ = masks["baum"] > 0.5
        info["baum"] = bbox(masks["baum"])
        if info["baum"]:
            zeile_ = min(int(0.74 * Hpx), info["baum"][3] - 1)            # Hoehe des Logos: dort die Mitte des Stamms (breiteste zusammenhaengende Strecke)
            xs_ = np.where(mb_[zeile_])[0]
            if len(xs_):
                bruch = np.where(np.diff(xs_) > 1)[0]
                teile = np.split(xs_, bruch + 1)
                stamm_ = max(teile, key=len)
                info["baum_fuss_x"] = float((stamm_.min() + stamm_.max()) / 2.0)
            else:
                info["baum_fuss_x"] = None
            info["baum_ueber_mond"] = int((mb_ & (moon_mask > 0.5)).sum())
    with open(os.path.join(out_dir, f"szene-{ansicht}.json"), "w", encoding="utf-8") as f:
        json.dump(info, f, indent=1)
    print("Fertig:", json.dumps(info))


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    a = dict(kreuze=-1, spiegeln=-1, sterne=-1.0, kontrast=-1.0, variante="t1", ansichten="breit", breite=3840, samples=32, aus=None, schloss="", jaeger="", schoss="")
    i = 0
    while i < len(argv):
        k = argv[i].lstrip("-")
        a[k] = type(a[k])(argv[i + 1]) if a[k] is not None else argv[i + 1]
        i += 2
    return a


def main():
    args = parse_args()
    if not args["schloss"] or not args["jaeger"]:
        raise SystemExit("--schloss und --jaeger (glb-Pfade) angeben, siehe rendern.sh")
    key = args["variante"]
    P = {**BASIS, **VARIANTEN[key]}
    if args["kreuze"] >= 0:
        P["kreuze"] = args["kreuze"]
    if args["sterne"] >= 0:
        P["sterne_hell"] = args["sterne"]
    if args["kontrast"] >= 0:
        P["kontrast"] = args["kontrast"]
    if args["spiegeln"] >= 0:
        P["spiegeln"] = bool(args["spiegeln"])
    nah = False
    out_dir = args["aus"] or os.path.join(HERE, key)
    os.makedirs(out_dir, exist_ok=True)
    tmp = os.path.join(os.environ.get("TEMP", HERE), "steam_key_art_" + key)
    os.makedirs(tmp, exist_ok=True)
    rng = np.random.default_rng(P["seed"])

    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    mat = vertex_color_material("welt")
    W = Welt(P)
    terr, (X, Y, Z) = build_terrain(W, mat)
    trees, ntrees = (build_trees_neu if P.get("wald_neu") else build_trees)(W, mat, rng)
    build_hill_details(W, mat, rng)
    build_path(W, mat, rng)
    build_path_props(W, mat, rng)
    if P["kreuze"] > 0:
        build_kreuze(W, mat, np.random.default_rng(P["seed"] + 5), P["kreuze"])
    pfuetze = build_vorder(W, mat, np.random.default_rng(P["seed"] + 9), P) if P["vorder"] else None

    # Schloss G (Modell aus #939) auf eigenem Felsen
    cz = float(W.height(np.array(W.cx), np.array(W.cy)))
    castle_parts = import_glb(args["schloss"])
    schatten = [o for o in castle_parts if o.name.endswith("_schatten")]
    for o in schatten:
        bpy.data.objects.remove(o)
    castle_parts = [o for o in castle_parts if o not in schatten]
    cgroup = bpy.data.objects.new("SchlossGruppe", None)
    scene.collection.objects.link(cgroup)
    for o in castle_parts:
        o.parent = cgroup
    cs = P["castle_scale"]
    cgroup.scale = (cs, cs, cs)
    cgroup.rotation_euler = (0, 0, math.radians(P["castle_yaw"]))
    cgroup.location = (W.cx, W.cy, cz + P["castle_lift"] * cs)
    stil_modell(castle_parts, 0.0, P)

    # Jaeger (fertiges Modell aus #938), von hinten gesehen: Modell blickt nach -y, Szene nach +y
    hz = float(W.height(np.array(0.0), np.array(0.0)))
    hunter_parts = import_glb(args["jaeger"])
    if not P["hut"]:
        for o in [o for o in hunter_parts if o.name.startswith("hat_")]:
            bpy.data.objects.remove(o)
        hunter_parts = [o for o in hunter_parts if not o.name.startswith("hat_")]
    if args["schoss"]:                       # Runde 10, Fassung B: linker Mantelschoss aus einem anderen Modellstand (nur diese Szene)
        hunter_parts = tausche_schoss(hunter_parts, args["schoss"])
    for o in hunter_parts:
        o.data.transform(rot_z(180))
    hunter = bpy.data.objects.new("JaegerGruppe", None)
    scene.collection.objects.link(hunter)
    for o in hunter_parts:
        o.parent = hunter
    hunter.location = (0.0, 0.0, hz)
    hunter.rotation_euler = (0, 0, math.radians(-P["hunter_yaw"]))
    if P["spiegeln"]:
        hunter.scale = (-1.0, 1.0, 1.0)      # an der Laengsachse spiegeln: Pistole in die rechte Hand   # positiv = nach rechts drehen (Uhrzeiger)
    stil_modell(hunter_parts, 0.15, P)
    jaeger_silhouette(hunter_parts, P)
    body_obj = hunter_parts
    pistol_parts, hand_parts = [], []

    # Kamera (Lage je Ansicht in setze_kamera)
    cam = bpy.data.objects.new("Kamera", bpy.data.cameras.new("Kamera"))
    scene.collection.objects.link(cam)
    scene.camera = cam
    cam.data.sensor_fit = "HORIZONTAL"
    cam.data.clip_start = 0.05
    cam.data.clip_end = 6000

    # Licht: Mond (rotes Gegenlicht), kalte Kante von hinten rechts, schwaches kuehles Fuell
    md = moon_dir(P)
    sun = bpy.data.lights.new("Mond", "SUN")
    sun.color = (1.0, 0.30, 0.22)
    sun.energy = 3.4
    sun.angle = math.radians(2.0)
    so = bpy.data.objects.new("Mond", sun)
    scene.collection.objects.link(so)
    so.rotation_euler = (-Vector(md)).to_track_quat("-Z", "Y").to_euler()
    fill = bpy.data.lights.new("Fuell", "SUN")
    fill.color = (0.45, 0.55, 1.0)
    fill.energy = 0.35
    fill.angle = math.radians(18)
    fo = bpy.data.objects.new("Fuell", fill)
    scene.collection.objects.link(fo)
    fd = Vector((-0.45, 0.55, -0.55)).normalized()       # Licht kommt von links hinten oben auf die Szene zu
    fo.rotation_euler = fd.to_track_quat("-Z", "Y").to_euler()
    kick = bpy.data.lights.new("Kante", "SUN")
    kick.color = (0.55, 0.65, 1.0)
    kick.energy = 1.1
    kick.angle = math.radians(6)
    ko = bpy.data.objects.new("Kante", kick)
    scene.collection.objects.link(ko)
    kd = Vector((-0.55, 0.45, -0.45)).normalized()       # von rechts hinten (Kamera) nach vorn links
    kd = Vector((-0.6, 0.55, -0.35)).normalized()
    ko.rotation_euler = kd.to_track_quat("-Z", "Y").to_euler()
    # Gegenlicht vom Mond (hinten rechts oben, rot-orange): trifft nur Kanten, die dem Mond zugewandt sind; wirkt nur auf den Jaeger
    back = bpy.data.lights.new("Gegenlicht", "SUN")
    back.color = P["back_col"]
    back.energy = P["back_energy"]
    back.angle = math.radians(3.0)
    bo = bpy.data.objects.new("Gegenlicht", back)
    scene.collection.objects.link(bo)
    bo.rotation_euler = Vector(P["back_dir"]).normalized().to_track_quat("-Z", "Y").to_euler()
    jcoll = bpy.data.collections.new("JaegerLicht")
    scene.collection.children.link(jcoll)
    for o in hunter_parts:
        jcoll.objects.link(o)
    try:
        bo.light_linking.receiver_collection = jcoll
    except Exception as e:
        print("Lichtverknuepfung nicht moeglich:", e)
    scene.world = bpy.data.worlds.new("Himmel")
    scene.world.color = (0.012, 0.010, 0.03)

    # Render-Einstellungen
    r = scene.render
    r.film_transparent = True
    r.image_settings.file_format = "OPEN_EXR"
    r.image_settings.color_depth = "32"
    r.image_settings.color_mode = "RGBA"
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = int(args["samples"])
    scene.cycles.use_denoising = True
    scene.cycles.denoiser = "OPENIMAGEDENOISE"
    scene.cycles.max_bounces = 3
    scene.cycles.pixel_filter_type = "BLACKMAN_HARRIS"
    scene.view_settings.view_transform = "Standard"

    print("Gelaende, Baeume:", len(terr.data.polygons), ntrees)
    for ansicht in args["ansichten"].split(","):
        fx, fy = ANSICHTEN[ansicht]
        Wpx, Hpx = int(round(int(args["breite"]) * fx)), int(round(int(args["breite"]) * fy))
        scene.render.resolution_x, scene.render.resolution_y, scene.render.resolution_percentage = Wpx, Hpx, 100
        Pv = {**P, **P["ansichten"].get(ansicht, {})}
        setze_kamera(cam, Pv, hz)
        if P.get("baum_rechts"):
            baum_platzieren(cam, Pv, Wpx, Hpx)
        render_ansicht(scene, cam, Pv, ansicht, Wpx, Hpx, tmp, out_dir, nah, md, body_obj, pistol_parts, hand_parts, castle_parts,
                       int(args["samples"]), pfuetze, key)



# Runde 9q: Fledermaeuse etwa 6 % der Bildbreite nach links und 5 % der Bildhoehe nach oben (Wunsch des Menschen); sonst wie 9g (mit Asche) und 9h (ohne Asche)
VARIANTEN["n9q"] = {**VARIANTEN["n9g"], "name": "Runde 9q", "fled_dx": 0.06, "fled_dy": 0.05}
VARIANTEN["n9qh"] = {**VARIANTEN["n9h"], "name": "Runde 9q (ohne Asche)", "fled_dx": 0.06, "fled_dy": 0.05}


# Runde 10 (Issue #1447): ueberholter Jaeger (#1411), Komposition wie 9q; nur an der haengenden Hand ist der Lichtsaum schwaecher
VARIANTEN["n10"] = {**VARIANTEN["n9q"], "name": "Runde 10", "hand_saum": 0.25}


if __name__ == "__main__":
    main()
