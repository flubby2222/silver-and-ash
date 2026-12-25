"""Silberklinge, ueberholt (Issue #1583, Runde 2): die ganze Waffe ohne Hand als klinge_ganz.glb samt Textur klinge.png.

Jagddolch aus derselben Schmiede wie die Jagdaxt (#1448): blattfoermige Klinge mit Fehlschaerfe, breite geschliffene Fase, dunkler
Hohlschliff, der wie ein gotisches Lanzettfenster spitz zulaeuft, Parierstange als geschwungener Bogen mit Tatzenenden, flacher
Scheibenknauf mit eingeschlagenem Kreuz.
Fest wie blade_whole.glb: Ursprung, Achse +z zur Spitze, Klingenspitze bei 304 mm, Griff (8 Ecken, Radien, Laenge) und Rueckseite der
Parierstange. So bleiben Hand, Drehpunkte und Haltungen gueltig. Masse hier in Millimetern der fertigen Datei.
Farben: nur Hauptpalette (Eisen, Holz); dazu eine Zeile mit den acht Lederstufen der Hand (aus blade_fist.glb uebernommen).
Aufruf: blender --background --python klinge.py -- <Ausgabeordner> [--ohne-schattierung]"""
import math, os, sys
sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__)); WURZEL = os.path.abspath(os.path.join(HERE, *[".."] * 5))
sys.path.insert(0, os.path.join(WURZEL, "tools", "models"))
import bmesh, bpy, numpy as np
import textur_bausteine as TB
from psx import V, G, Part, tube, rects_from_pixels, save_image, export_material, export_glb

TEX, MM = 128, 0.001
PAL = TB.palette_laden(os.path.join(WURZEL, "assets", "palette", "hauptpalette.json"))
EISEN, HOLZ = np.array(PAL["Eisen"], float), np.array(PAL["Holz"], float)
# Atlas (Pixel, y von unten). Vorder- und Rueckseite, links und rechts teilen sich je eine Flaeche.
RECTS = {"klinge": (0, 0, 128, 44), "stange": (0, 44, 72, 70), "hinten": (0, 70, 72, 84), "vorn": (0, 84, 72, 98),
         "scheibe": (72, 44, 104, 76), "rand": (72, 76, 128, 92), "griff": (72, 92, 128, 122), "klein": (104, 44, 128, 76)}
HANDZEILE = 124                                                 # y der acht Lederfelder zu je 8 Texeln, x 0..63
UV = rects_from_pixels(RECTS, TEX)

#          z,   halbe Breite, halbe Breite der flachen Mitte, halbe Dicke
BLATT = [(10, 12.0, 7.0, 4.6), (36, 12.0, 7.0, 4.6), (46, 17.0, 8.0, 4.6), (98, 15.6, 7.4, 4.3), (178, 20.0, 7.6, 3.8), (236, 15.0, 5.2, 3.0),
         (278, 6.6, 2.0, 2.0)]
SPITZE, KLINGE_Z, KLINGE_X = 304.2, (8.0, 306.0), 21.0
HOHL = (52.0, 220.0)                                            # Hohlschliff von .. bis (Spitzbogen)
#          x, z hinten, z vorn, halbe Tiefe y
STANGE = [(0, -7.0, 17.0, 10.5), (13, -7.0, 14.0, 9.5), (30, -4.0, 6.5, 6.2), (47, 1.5, 9.5, 5.0), (58, 5.0, 17.5, 6.6), (66, 14.0, 24.0, 5.4)]
STANGE_X = 66.0
KNAUF_Z, KNAUF_R, KNAUF_H, KNAUF_D = -87.5, 25.0, 12.0, 10.0          # Mitte, halbe Breite, halbe Hoehe, halbe Dicke


def uv_in(rect, u, v):
    u0, v0, u1, v1 = UV[rect]
    return u0 + (u1 - u0) * min(max(u, 0), 1), v0 + (v1 - v0) * min(max(v, 0), 1)


def uv_klinge(x, z): return uv_in("klinge", (z - KLINGE_Z[0]) / (KLINGE_Z[1] - KLINGE_Z[0]), 0.5 + 0.5 * x / KLINGE_X)


def halb(z):
    """Halbe Breite der Klinge auf Hoehe z."""
    return np.interp(z, [b[0] for b in BLATT] + [SPITZE], [b[1] for b in BLATT] + [0.0])


def flach(z): return np.interp(z, [b[0] for b in BLATT] + [SPITZE], [b[2] for b in BLATT] + [0.0])


class Netz:
    """Kleines Netz ueber Part: Ecken in mm, Flaechen mit eigenen UVs, am Ende Normalen nach aussen."""
    def __init__(self, name): self.part, self.f = Part(name, (0, 0, 0), UV), []
    def ecke(self, x, y, z): return self.part.bm.verts.new(G(V(x * MM, y * MM, z * MM)))
    def flaeche(self, vs, uvs): self.f.append(self.part._face(vs, uvs))
    def fertig(self):
        bmesh.ops.recalc_face_normals(self.part.bm, faces=self.f)
        offen = sum(1 for k in self.part.bm.edges if len(k.link_faces) != 2)
        assert offen == 0, f"{offen} Kanten nicht geschlossen"
        self.f = []


def klinge(n):
    ringe = []
    for z, w, b, d in BLATT:
        pts = [(w, 0), (b, d), (-b, d), (-w, 0), (-b, -d), (b, -d)]
        ringe.append([(n.ecke(x, y, z), uv_klinge(x, z)) for x, y in pts])
    for a, b in zip(ringe, ringe[1:]):
        for k in range(6):
            q = [a[k], a[(k + 1) % 6], b[(k + 1) % 6], b[k]]
            n.flaeche([p[0] for p in q], [p[1] for p in q])
    s = (n.ecke(0, 0, SPITZE), uv_klinge(0, SPITZE))
    for k in range(6): q = [ringe[-1][k], ringe[-1][(k + 1) % 6], s]; n.flaeche([p[0] for p in q], [p[1] for p in q])
    n.flaeche([p[0] for p in ringe[0]], [p[1] for p in ringe[0]])
    n.fertig()


def halbe_tiefe(x): return np.interp(np.abs(x), [s[0] for s in STANGE], [s[3] for s in STANGE])


def stange(n):
    reihe = [(-x, *r) for x, *r in STANGE[:0:-1]] + STANGE
    ringe = [[n.ecke(x, y, z) for y, z in ((-t, z0), (t, z0), (t, z1), (-t, z1))] for x, z0, z1, t in reihe]
    u = lambda x: abs(x) / STANGE_X
    s = lambda x, oben: uv_in("stange", u(x), oben)              # quer entlang der Form: Kantenlinien laufen mit der Biegung
    o = lambda r, x, y: uv_in(r, u(x), 0.5 + 0.5 * y / halbe_tiefe(x))
    for i in range(len(reihe) - 1):
        (xa, a0, a1, at), (xb, b0, b1, bt), A, C = reihe[i], reihe[i + 1], ringe[i], ringe[i + 1]
        n.flaeche([A[0], C[0], C[1], A[1]], [o("hinten", xa, -at), o("hinten", xb, -bt), o("hinten", xb, bt), o("hinten", xa, at)])
        n.flaeche([A[3], C[3], C[2], A[2]], [o("vorn", xa, -at), o("vorn", xb, -bt), o("vorn", xb, bt), o("vorn", xa, at)])
        for j, k in ((1, 2), (0, 3)): n.flaeche([A[j], C[j], C[k], A[k]], [s(xa, 0), s(xb, 0), s(xb, 1), s(xa, 1)])
    for i in (0, -1): n.flaeche(ringe[i], [uv_in("klein", *p) for p in ((0, 0), (1, 0), (1, 1), (0, 1))])
    n.fertig()


def griff(n):
    zs, rs = (-75.6, -37.8, 0.0), (17.1, 18.9, 17.1)            # genau wie blade_whole.glb
    ringe = [[n.part.bm.verts.new(G(p)) for p in r] for r in tube([V(0, 0, z * MM) for z in zs], [(r * MM,) * 3 for r in rs], 8)]
    for i in range(2):
        for k in range(8):
            m = (k + 1) % 8
            n.flaeche([ringe[i][k], ringe[i][m], ringe[i + 1][m], ringe[i + 1][k]],
                      [uv_in("griff", a / 8, -v / 75.6) for a, v in ((k, zs[i]), (k + 1, zs[i]), (k + 1, zs[i + 1]), (k, zs[i + 1]))])
    for r in (ringe[0], ringe[-1]): n.flaeche(r, [uv_in("griff", 0.5, 0.02)] * 8)
    n.fertig()


def knauf(n):
    """Liegende, flache Scheibe: vier Ringe um die y-Achse, die Raender gebrochen. Niedrig, damit der Aermel frei bleibt."""
    ringe = []
    for y, r in ((-KNAUF_D, 0.72), (-KNAUF_D * 0.42, 1), (KNAUF_D * 0.42, 1), (KNAUF_D, 0.72)):
        ringe.append([(r * KNAUF_R * math.cos(a) / 0.924, y, KNAUF_Z + r * KNAUF_H * math.sin(a) / 0.924) for a in [math.radians(22.5 + 45 * k) for k in range(8)]])
    E = [[n.ecke(*p) for p in r] for r in ringe]
    s = lambda p: uv_in("scheibe", 0.5 + 0.5 * p[0] / 26, 0.5 + 0.5 * (p[2] - KNAUF_Z) / 26)
    for k in range(8):
        m = (k + 1) % 8
        for i in (0, 2): n.flaeche([E[i][k], E[i][m], E[i + 1][m], E[i + 1][k]], [s(ringe[i][k]), s(ringe[i][m]), s(ringe[i + 1][m]), s(ringe[i + 1][k])])
        n.flaeche([E[1][k], E[1][m], E[2][m], E[2][k]], [uv_in("rand", *p) for p in ((k / 8, 0), ((k + 1) / 8, 0), ((k + 1) / 8, 1), (k / 8, 1))])
    for i in (0, 3): n.flaeche(E[i], [s(p) for p in ringe[i]])
    n.fertig()


def malen(feld, ohne):
    P, N = feld["P"] / MM, feld["N"]
    x, y, z, nz = np.abs(P[..., 0]), P[..., 2], -P[..., 1], -N[..., 1]
    ao = np.zeros_like(x) if ohne else np.clip(feld["werte"][..., 0], 0, 1)
    belegt, rgb = feld["obj"] >= 0, np.zeros((TEX, TEX, 3))
    yy, xx = np.mgrid[0:TEX, 0:TEX]
    def maske(k): x0, y0, x1, y1 = RECTS[k]; return belegt & (xx >= x0) & (xx < x1) & (yy >= y0) & (yy < y1)
    def setzen(m, v, reihe, erlaubt): rgb[m] = reihe[TB.stufe_waehlen(np.broadcast_to(v, m.shape)[m], erlaubt)]
    fleck = TB.rauschen3((P * (1, 0, 0.45)).reshape(-1, 3), 0.055, seed=7).reshape(x.shape)

    # Klinge: angelaufene flache Mitte, helle Fase, blanke Schneide; dazwischen ein dunkler Absatz.
    m, w, b = maske("klinge"), halb(z), flach(z)
    setzen(m, 5.7 + 0.45 * fleck + 0.3 * TB.verlauf(z, 60, 200) - 2.2 * ao, EISEN, (3, 4, 5, 6))
    fase = m & (x > b) & (z > 44)
    rgb[fase] = EISEN[7]
    rgb[m & (z > 266)] = EISEN[7]
    rgb[m & (x > b - 0.2) & (x < b + 1.0) & (z > 46) & (z < 250)] = EISEN[5]
    rgb[m & (z <= 44) & (x > 8.5)] = EISEN[4]                    # Fehlschaerfe: matt, gebrochene Kante
    # Hohlschliff als Lanzettfenster: Spitzbogen vorn und hinten, im Schatten dunkel, Lichtkante am Rand.
    q = np.minimum(z - HOHL[0], (HOHL[1] - z) * 0.42)
    breit = np.where(q > 0, np.clip(4.6 * np.sqrt(np.clip(q / 15, 0, 1)), 0, 4.6), -1)
    hohl = m & (x < breit)
    setzen(hohl, 2.6 + 0.5 * fleck - (0 if ohne else 0.9) * TB.verlauf(z, 100, 52), EISEN, (1, 2, 3))
    rgb[hohl & (x > breit - 1.25)] = EISEN[3]
    rgb[m & ~hohl & (breit > 0) & (x < breit + 1.2)] = EISEN[6]
    # Parierstange: ruhiges dunkles Eisen, blanke Oberkante, Tatzen heller.
    alle = maske("stange") | maske("hinten") | maske("vorn") | maske("klein")
    grund = 4.8 + 0.5 * fleck + 0.9 * TB.verlauf(x, 44, 62) - 2.0 * ao
    setzen(alle, grund, EISEN, (2, 3, 4, 5, 6))
    z0 = np.interp(x, [s[0] for s in STANGE], [s[1] for s in STANGE]); z1 = np.interp(x, [s[0] for s in STANGE], [s[2] for s in STANGE])
    t = halbe_tiefe(x)
    st = maske("stange"); rgb[st & (z1 - z < 1.7)] = EISEN[7]; rgb[st & (z - z0 < 1.4)] = EISEN[3]
    for k in ("hinten", "vorn"): rgb[maske(k) & (t - np.abs(y) < 1.6)] = EISEN[7 if k == "vorn" else 6]
    rgb[st & (np.abs(x - 52) < 1.1)] = EISEN[2]; rgb[(maske("hinten") | maske("vorn")) & (np.abs(x - 52) < 1.1)] = EISEN[2]   # Kerbe vor der Tatze
    rgb[maske("klein")] = EISEN[5]
    # Knauf: Ring, vertiefte Mitte, eingeschlagenes Kreuz des Schmieds (wie auf der Axt).
    sch, r = maske("scheibe"), np.hypot(P[..., 0] / KNAUF_R, (z - KNAUF_Z) / KNAUF_H)
    setzen(sch, 5.0 + 0.9 * TB.verlauf(z - KNAUF_Z, -9, 9) - 1.4 * ao, EISEN, (3, 4, 5, 6))
    rgb[sch & (r > 0.70) & (r < 0.80)] = EISEN[7]
    cx, cy = [int(round(c * TEX - 0.5)) for c in uv_in("scheibe", 0.5, 0.5)]
    kreuz = {(i, d) for i in (0, 1) for d in range(-4, 5)} | {(d, j) for d in range(-3, 5) for j in (1,)}
    for i, j in kreuz:
        rgb[cy + j, cx + i] = EISEN[1]
        if (i + 1, j) not in kreuz: rgb[cy + j, cx + i + 1] = EISEN[6]
        if (i, j - 1) not in kreuz: rgb[cy + j - 1, cx + i] = EISEN[6]
    ra = maske("rand"); setzen(ra, 5.0 - 1.4 * ao, EISEN, (3, 4, 5)); rgb[ra & (np.abs(np.abs(y) - 3.2) < 0.9)] = EISEN[6]
    # Vernieteter Angelkopf hinten in der Mitte der Scheibe
    rgb[ra & (z < KNAUF_Z - 9) & (x < 5.5) & (np.abs(y) < 2.4)] = EISEN[7]; rgb[ra & (z < KNAUF_Z - 9) & (x > 5.5) & (x < 7.5) & (np.abs(y) < 2.8)] = EISEN[2]
    # Griff: schraege Lederwicklung
    g = maske("griff"); lage = np.mod(z / 13.0 + np.arctan2(y, P[..., 0]) / (2 * math.pi), 1.0)
    setzen(g, np.where(lage < 0.14, 0.0, np.where(lage > 0.80, 3.0, np.where(lage > 0.42, 2.0, 1.0))), HOLZ, (0, 1, 2, 3))
    rgb = TB.ausbluten(rgb, belegt, 6); rgb[rgb.sum(-1) == 0] = EISEN[1]
    return rgb


def handfarben():
    """Die acht Lederstufen der Hand, aus der Textur der frueheren blade_fist.glb (Archiv) gelesen (dort Zeile 96 von oben, Felder zu 8 Texeln)."""
    alt = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=os.path.join(WURZEL, "design", "archiv", "modelle", "blade_fist.glb"))
    bild = [i for i in bpy.data.images if i.size[0] == 128][0]
    a = (np.array(bild.pixels[:]).reshape(128, 128, 4)[..., :3] * 255).round()
    for o in list(bpy.data.objects):
        if o not in alt: bpy.data.objects.remove(o)
    return [a[127 - 96, 8 * s + 4] for s in range(8)]


def main():
    a = sys.argv[sys.argv.index("--") + 1:]; aus = os.path.abspath(a[0]); os.makedirs(aus, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    leder = handfarben()
    bpy.ops.wm.read_factory_settings(use_empty=True)
    s, h = Netz("sword"), Netz("hilt")
    klinge(s); stange(s); griff(h); knauf(h)
    leer = bpy.data.materials.new("leer")
    obs = [n.part.build(bpy.context.scene.collection, leer, smooth=False) for n in (s, h)]
    bpy.context.view_layer.update()
    ao = TB.ao_ecken(obs, strahlen=64, weite=0.030, versatz=0.0006)
    feld = TB.backen(obs, TEX, {o.name: np.stack([ao[o.name]] * 2, 1) for o in obs})
    rgb = malen(feld, "--ohne-schattierung" in a)
    for k, f in enumerate(leder): rgb[122:128, 8 * k:8 * k + 8] = f
    bild = save_image("klinge", rgb, os.path.join(aus, "klinge.png")); mat = export_material("klinge", bild)
    for o in obs: o.data.materials[0] = mat
    export_glb(obs, os.path.join(aus, "klinge_ganz.glb"))
    print("MODELL klinge_ganz:", {o.name: sum(len(p.vertices) - 2 for p in o.data.polygons) for o in obs}, len({tuple(c) for c in rgb.reshape(-1, 3)}), "Farben")


if __name__ == "__main__": main()
