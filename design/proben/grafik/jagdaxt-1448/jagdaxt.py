"""Jagdaxt, ueberholt (Issue #1448, Probestueck). Eine geschmiedete Bartaxt: Auge um den Stiel, Wange, die zur Schneide hin
duenner wird, geschliffene helle Fase. Fassung a: kurzer Zughaken am Nacken. Fassung b: kleiner Hammernacken (Pfaehle einschlagen).

Fest wie die Axt im Spiel (tools/models/hunters_axe.py): Ursprung, Stielachse +z, Schneide nach -x, Massstab 1,8 eingebacken,
Stiel (haft) und Griffwicklung (grip) masshaltig, damit Aermel und Faust (#1064) unveraendert sitzen.
Farbe: je Texel gemalt aus Ort, Normale und gebackener Verdeckung (textur_bausteine: backen, ao_ecken, schlagschatten_ecken,
schattieren); nur Stufen der Hauptpalette, kein Dithering.

Kurzauftrag (docs/design/kurzauftrag.md):
  1. Eine einhaendige Jagdaxt mit geschmiedetem Kopf und breiter, frisch geschliffener Schneide.
  2. In der Hand des Jaegers (Ich-Sicht), als Beute am Boden, als Bild im Inventar.
  3. Von einem Dorfschmied fuer die Vampirjagd gemacht; das eingeschlagene Kreuz ist seine Marke.
  4. Jahre alt, aber gepflegt: Wange dunkel angelaufen, Leder abgegriffen, Schneide blank.
  5. Schwer und verlaesslich, ein Werkzeug, kein Prunkstueck.
  6. Schwungbahn, Hand (#1064) und Klang bleiben, wie sie sind.

Aufruf (Wurzelverzeichnis):
  "D:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python-exit-code 1 \
      --python design/proben/grafik/jagdaxt-1448/jagdaxt.py -- <Ausgabeordner> [a|b] [--ohne-schattierung]
"""
import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "tools", "models"))
import bmesh  # noqa: E402
import bpy  # noqa: E402
from mathutils import Matrix  # noqa: E402
import textur_bausteine as TB  # noqa: E402
from psx import V, G, Part, tube, rects_from_pixels, save_image, export_material, pose, bake_scale, export_glb  # noqa: E402

TEX = 128
SCALE = 1.8
SIDE = -1.0                                  # Schneide nach -x
STIEL_R, GRIFF_R = 0.0105, 0.0112            # wie hunters_axe.py - nicht aendern (Hand!)
STIEL_Z = (-0.060, 0.179)
GRIFF_Z = (-0.052, 0.052)

PAL = TB.palette_laden(os.path.join(ROOT, "assets", "palette", "hauptpalette.json"))
EISEN, HOLZ = np.array(PAL["Eisen"], float), np.array(PAL["Holz"], float)

# Atlas (Pixel, y von unten). Beide Breitseiten teilen sich eine Flaeche.
RECTS = {
    "seite": (0, 0, 96, 74),
    "auge": (96, 0, 128, 44),
    "oben": (96, 44, 128, 54),
    "unten": (96, 54, 128, 64),
    "nacken": (96, 64, 112, 74),
    "klein": (112, 64, 128, 74),
    "holz": (0, 74, 88, 116),
    "griff": (88, 74, 128, 128),
    "handfarben": (0, 117, 60, 128),         # frei fuer die Farben der Faust (#1064)
    "feder": (60, 117, 88, 123),
    "schnur": (60, 123, 88, 128),
}
UV = rects_from_pixels(RECTS, TEX)
SEITE_E, SEITE_Z = (-0.0545, 0.0940), (0.0585, 0.1930)

# --- Umriss des Blatts -----------------------------------------------------------------------------------------------
ZEILEN = (0.0, 0.06, 0.20, 0.36, 0.52, 0.68, 0.82, 0.94, 1.0)
#          e in der Mitte, z unten, z oben, halbe Dicke, Bogen unten, Bogen oben
SPALTEN = [
    (0.000, 0.1090, 0.1570, 0.0128, 0.0, 0.0),
    (0.012, 0.1095, 0.1565, 0.0116, 0.0, 0.0),
    (0.024, 0.1100, 0.1565, 0.0086, 0.0, 0.0),
    (0.038, 0.1050, 0.1605, 0.0066, 0.001, 0.0),
    (0.052, 0.0915, 0.1690, 0.0054, 0.005, 0.002),
    (0.0665, 0.0755, 0.1800, 0.0042, 0.0085, 0.005),
    (0.0915, 0.0600, 0.1915, 0.0, 0.0185, 0.0110),
]


def blattpunkt(spalte, t):
    e, z0, z1, d, b0, b1 = spalte
    k = 2 * t - 1
    return e - (b0 if k < 0 else b1) * k * k, z0 + (z1 - z0) * t


def kante_e(z):
    """e der Schneide auf Hoehe z."""
    s = SPALTEN[-1]
    t = np.clip((np.asarray(z) - s[1]) / (s[2] - s[1]), 0, 1)
    k = 2 * t - 1
    return s[0] - np.where(k < 0, s[4], s[5]) * k * k


def uv_seite(e, z):
    u0, v0, u1, v1 = UV["seite"]
    return (u0 + (u1 - u0) * (e - SEITE_E[0]) / (SEITE_E[1] - SEITE_E[0]),
            v0 + (v1 - v0) * (z - SEITE_Z[0]) / (SEITE_Z[1] - SEITE_Z[0]))


def uv_in(rect, u, v):
    u0, v0, u1, v1 = UV[rect]
    return u0 + (u1 - u0) * min(max(u, 0), 1), v0 + (v1 - v0) * min(max(v, 0), 1)


def punkt(part, e, y, z):
    return part.bm.verts.new(G(V(SIDE * e, y, z)))


def blatt(part):
    """Wange und Schneide als Netz aus Spalten (Auge -> Schneide) und Zeilen (Bart -> Horn); die Schneide ist eine Linie."""
    seiten = {1: [], -1: []}
    for s, sp in enumerate(SPALTEN):
        for sg in (1, -1):
            reihe = []
            for i, t in enumerate(ZEILEN):
                e, z = blattpunkt(sp, t)
                d = sp[3] * (0.50 if t in (0.0, 1.0) else 1.0)       # oben und unten gebrochene Kante
                if s == len(SPALTEN) - 1 and sg == -1:
                    reihe.append(seiten[1][-1][i])
                else:
                    reihe.append((punkt(part, e, sg * d, z), e, z))
            seiten[sg].append(reihe)
    faces = []
    for sg in (1, -1):
        g = seiten[sg]
        for s in range(len(g) - 1):
            for i in range(len(ZEILEN) - 1):
                q = [g[s][i], g[s + 1][i], g[s + 1][i + 1], g[s][i + 1]]
                faces.append(part._face([p[0] for p in q], [uv_seite(p[1], p[2]) for p in q]))
    a, b = seiten[1], seiten[-1]
    n = len(SPALTEN) - 1
    for i, rect in ((0, "unten"), (len(ZEILEN) - 1, "oben")):
        for s in range(n):
            q, w = [a[s][i], a[s + 1][i], b[s + 1][i], b[s][i]], [(s / n, 0), ((s + 1) / n, 0), ((s + 1) / n, 1), (s / n, 1)]
            if s == n - 1:
                q, w = [q[0], q[1], q[3]], [w[0], (1, 0.5), w[3]]
            faces.append(part._face([p[0] for p in q], [uv_in(rect, *x) for x in w]))
    for i in range(len(ZEILEN) - 1):                                 # Rueckwand, steckt im Auge
        q = [a[0][i], a[0][i + 1], b[0][i + 1], b[0][i]]
        faces.append(part._face([p[0] for p in q], [uv_in("klein", 0.1, 0.1)] * 4))
    bmesh.ops.recalc_face_normals(part.bm, faces=faces)


def loft(part, ringe, uvs, polrect=None, spitz=0.0):
    """Ringe verbinden; uvs[i][k] je Ringpunkt (k = n: Naht). Kappen als Faecher, um spitz (Spielachse, Vektor) nach aussen."""
    n = len(ringe[0])
    vs = [[part.bm.verts.new(G(p)) for p in r] for r in ringe]
    faces = []
    for i in range(len(ringe) - 1):
        for k in range(n):
            m = (k + 1) % n
            faces.append(part._face((vs[i][k], vs[i][m], vs[i + 1][m], vs[i + 1][k]),
                                    (uvs[i][k], uvs[i][k + 1], uvs[i + 1][k + 1], uvs[i + 1][k])))
    for i, j in ((0, 1), (-1, -2)):
        mitte = sum(ringe[i], V(0, 0, 0)) / n
        innen = sum(ringe[j], V(0, 0, 0)) / n
        pol = part.bm.verts.new(G(mitte + (mitte - innen).normalized() * spitz))
        for k in range(n):
            m = (k + 1) % n
            if polrect:
                w = [uv_in(polrect, 0.5 + 0.5 * math.cos(2 * math.pi * x / n), 0.5 + 0.5 * math.sin(2 * math.pi * x / n)) for x in (k, k + 1)]
                w.append(uv_in(polrect, 0.5, 0.5))
            else:
                w = [uvs[i][k], uvs[i][k + 1], uvs[i][k]]
            faces.append(part._face((vs[i][k], vs[i][m], pol), w))
    bmesh.ops.recalc_face_normals(part.bm, faces=faces)


def rohr(part, zs, rs, rect, n=8, spiegel=False, z_uv=None, spitz=0.0, streck=1.0, polrect=None):
    """Runder Koerper um die Stielachse. spiegel: halbe Abwicklung, beide Breitseiten teilen sie."""
    ringe = tube([V(0, 0, z) for z in zs], [(r * streck, r, r) for r in rs], n)
    lo, hi = z_uv or (zs[0], zs[-1])
    quer = rect in ("holz", "schnur")

    def w(i, k):
        a = k / n
        a = 1 - abs(2 * a - 1) if spiegel else a
        v = (zs[i] - lo) / (hi - lo)
        return uv_in(rect, v, a) if quer else uv_in(rect, a, v)

    loft(part, ringe, [[w(i, k) for k in range(n + 1)] for i in range(len(zs))], polrect, spitz)


def nacken(part, reihe):
    """Geschmiedeter Vierkant mit gebrochenen Kanten nach hinten: (e, z, halbe Hoehe, halbe Breite, Neigung Grad)."""
    ringe, uvs = [], []
    for e, z, h, b, neig in reihe:
        c, s = math.cos(math.radians(neig)), math.sin(math.radians(neig))
        ring, w = [], []
        for y, x in ((-1, -0.55), (-1, 0.55), (-0.45, 1), (0.45, 1), (1, 0.55), (1, -0.55), (0.45, -1), (-0.45, -1)):
            pe, pz = e - s * x * h, z + c * x * h
            ring.append(V(SIDE * pe, y * b, pz))
            w.append(uv_seite(pe, pz))
        ringe.append(ring)
        uvs.append(w + [w[0]])
    loft(part, ringe, uvs, polrect="nacken", spitz=0.0004)


HAKEN = [(-0.006, 0.1360, 0.0165, 0.0098, 0), (-0.018, 0.1362, 0.0104, 0.0068, 0), (-0.029, 0.1350, 0.0080, 0.0054, 12),
         (-0.0395, 0.1300, 0.0060, 0.0044, 32), (-0.0470, 0.1215, 0.0038, 0.0030, 54), (-0.0500, 0.1120, 0.0007, 0.0007, 72)]
HAMMER = [(-0.006, 0.1330, 0.0165, 0.0104, 0), (-0.018, 0.1330, 0.0104, 0.0080, 0), (-0.0250, 0.1330, 0.0104, 0.0080, 0),
          (-0.0280, 0.1330, 0.0126, 0.0100, 0), (-0.0345, 0.1330, 0.0126, 0.0100, 0), (-0.0362, 0.1330, 0.0110, 0.0086, 0)]


def bauen(fassung):
    part = Part("axe", (0, 0, 0), UV)
    z0, z1 = STIEL_Z
    r = STIEL_R
    rohr(part, [z0, z0 + 0.02, (z0 + z1) / 2, z1 - 0.01, z1], [r * 0.82, r, r + 0.0008, r, r * 0.9], "holz", z_uv=(0.046, z1), spitz=0.0008)
    g0, g1 = GRIFF_Z
    rohr(part, [g0, 0.0, g1], [GRIFF_R] * 3, "griff", z_uv=(-0.036, g1), spitz=0.0004)
    rohr(part, [0.0485, 0.0500, 0.0545, 0.0560], [0.0112, 0.0124, 0.0124, 0.0112], "schnur", spitz=0.0002)
    # Auge: Rohr um den Stiel, oben und unten leicht aufgeweitet
    rohr(part, [0.1030, 0.1052, 0.1100, 0.1330, 0.1560, 0.1608, 0.1630], [0.0122, 0.0136, 0.0140, 0.0133, 0.0140, 0.0136, 0.0122],
         "auge", n=12, spiegel=True, spitz=0.0, streck=1.10)
    blatt(part)
    nacken(part, HAKEN if fassung == "a" else HAMMER)
    # zwei Schaftfedern aus dem Auge, je ein Niet
    for sg in (1, -1):
        zs = [(0.1060, 0.0056), (0.0900, 0.0052), (0.0720, 0.0040), (0.0675, 0.0016)]
        ringe = [[V(-h, sg * 0.0092, z), V(h, sg * 0.0092, z), V(h * 0.8, sg * 0.0124, z), V(-h * 0.8, sg * 0.0124, z)] for z, h in zs]
        uvs = [[uv_in("feder", (0.106 - z) / 0.0385, q) for q in (0.0, 1.0, 0.86, 0.14, 0.0)] for z, _ in zs]
        loft(part, ringe, uvs, spitz=0.0)
        ringe = [[V(rr * math.cos(a), sg * y, 0.0780 + rr * math.sin(a)) for a in np.linspace(0, 2 * math.pi, 6, endpoint=False)]
                 for y, rr in ((0.0115, 0.0024), (0.0138, 0.0018))]
        loft(part, ringe, [[uv_in("klein", 0.8, 0.8)] * 7] * 2, spitz=0.0002)
    part.box((-0.0078, -0.0013, 0.1740), (0.0078, 0.0013, 0.1815), "klein")    # Keil im Stielende
    return part


# --- Malerei -----------------------------------------------------------------------------------------------------------
def rauschen(feld, frequenz, seed, oktaven=1):
    return TB.rauschen3(feld.reshape(-1, 3), frequenz, seed=seed, oktaven=oktaven).reshape(feld.shape[:2])


def malen(feld, ohne=False):
    """rgb (128 x 128) aus den gebackenen Feldern."""
    P = np.stack([feld["P"][..., 0] * SIDE, feld["P"][..., 2], -feld["P"][..., 1]], -1)      # (e, y, z) Spielmass
    N = np.stack([feld["N"][..., 0] * SIDE, feld["N"][..., 2], -feld["N"][..., 1]], -1)
    e, y, z = P[..., 0], P[..., 1], P[..., 2]
    ao, sch = feld["werte"][..., 0], feld["werte"][..., 1]
    belegt = feld["obj"] >= 0
    rgb = np.zeros((TEX, TEX, 3))
    yy, xx = np.mgrid[0:TEX, 0:TEX]

    def maske(name):
        x0, y0, x1, y1 = RECTS[name]
        return belegt & (xx >= x0) & (xx < x1) & (yy >= y0) & (yy < y1)

    dunkel = np.zeros_like(ao) if ohne else np.clip(ao + 0.45 * sch, 0, 1)
    oben = np.zeros_like(ao) if ohne else TB.verlauf(N[..., 2], 0.35, 0.8)
    unten = np.zeros_like(ao) if ohne else TB.verlauf(-N[..., 2], 0.35, 0.8)

    def setzen(m, v, reihe, erlaubt):
        rgb[m] = reihe[TB.stufe_waehlen(v[m], erlaubt)]

    # Eisen: ruhige, dunkle Wange mit einem breiten Verlauf (oben heller), wenige grosse Hammerfacetten
    grob = rauschen(P * np.array((1.0, 0.0, 1.0)), 55.0, 5)
    eis = 3.45 + 1.0 * TB.verlauf(z, 0.095, 0.180) + 0.55 * (grob - 0.5)
    eis = TB.schattieren(eis, dunkel, oben, tief=2.4, hell=1.3) - 1.2 * unten
    m_eisen = maske("seite") | maske("auge") | maske("nacken") | maske("oben") | maske("unten") | maske("feder") | maske("klein")
    setzen(m_eisen, eis, EISEN, (1, 2, 3, 4, 5))
    # Hakenspitze: kurz angeschliffen, damit sie als Eisen und nicht als Horn gelesen wird
    setzen(maske("seite") & (e < -0.0405), np.where(P[..., 2] < 0.1165, 6.0, 5.0), EISEN, (5, 6))
    # Schaftfeder: eine ruhige Flaeche, nur unter dem Kopf dunkler
    setzen(maske("feder"), 4.0 - (0 if ohne else 1.3) * TB.verlauf(z, 0.094, 0.103), EISEN, (2, 3, 4))
    # Schneide: geschliffene Fase, Grenze folgt der Schneidenlinie; dunkler Absatz davor, hellste Linie ganz aussen
    ab = kante_e(z) - e
    fase = maske("seite") & (e > 0.03) & (ab < 0.0240)
    v = 6.0 + 0.9 * TB.verlauf(z, 0.120, 0.172) - 0.9 * TB.verlauf(z, 0.108, 0.084)
    v = np.where(ab < 0.0044, 7.0, v)
    v = np.where(ab > 0.0222, 5.0, v)
    setzen(fase, v, EISEN, (5, 6, 7))
    absatz = maske("seite") & (e > 0.03) & (ab >= 0.0240) & (ab < 0.0257)
    rgb[absatz] = EISEN[2]
    for r in ("oben", "unten"):
        rgb[maske(r) & (e > 0.069)] = EISEN[6 if r == "oben" else 5]
    # Schlagmarke des Schmieds: ein kleines Kreuz, eingeschlagen (dunkel), unten rechts eine helle Kante
    cx, cy = [int(round(c * TEX - 0.5)) for c in uv_seite(0.0400, 0.1335)]
    kreuz = [(0, d) for d in range(-4, 4)] + [(d, 1) for d in (-2, -1, 1, 2)]
    for dx, dy in kreuz:
        rgb[cy + dy, cx + dx] = EISEN[2]
    for dx, dy in kreuz:
        if (dx + 1, dy) not in kreuz:
            rgb[cy + dy, cx + dx + 1] = EISEN[5]
    # Holz: Maserung laengs, lange ruhige Streifen; dunkel unter Kopf und ueber der Wicklung
    wk = np.arctan2(y, e)
    m = maske("holz")
    faser = rauschen(np.stack([np.cos(wk) * 1.0, np.sin(wk) * 1.0, z * 5.5], -1), 3.4, 11, 2)
    hv = 3.75 + 3.0 * (faser - 0.5)
    hv = TB.schattieren(hv, dunkel, np.zeros_like(ao), tief=1.7) - (0 if ohne else 0.7) * TB.verlauf(z, 0.064, 0.054)
    setzen(m, hv, HOLZ, (1, 2, 3, 4, 5))
    # Griff: schraege Lederwicklung, Naht dunkel, obere Lage hell
    m = maske("griff")
    lage = np.mod(z / 0.0125 + wk / (2 * math.pi), 1.0)
    gv = np.where(lage < 0.17, 0.0, np.where(lage > 0.80, 3.0, 1.0))
    gv = np.where((lage > 0.42) & (lage < 0.80), 2.0, gv)
    setzen(m, gv, HOLZ, (0, 1, 2, 3))
    m = maske("schnur")
    setzen(m, np.where(np.mod(z / 0.0038, 1.0) < 0.35, 2.0, 4.0) - 0.8 * dunkel, HOLZ, (1, 2, 3, 4))
    rgb = TB.ausbluten(rgb, belegt, 6)
    rgb[rgb.sum(-1) == 0] = EISEN[1]                 # ungenutzte Texel: Palettenfarbe statt Schwarz
    return rgb


def pruefen(part):
    bm = part.bm
    offen = sum(1 for k in bm.edges if len(k.link_faces) != 2)
    assert offen == 0, f"{offen} Kanten nicht geschlossen"


def objekt(fassung, ordner, ohne=False, name=None):
    """Baut Netz und Textur (Spielmass, noch ohne Massstab 1,8); liefert (Objekt, rgb)."""
    name = name or f"jagdaxt_{fassung}"
    part = bauen(fassung)
    pruefen(part)
    leer = bpy.data.materials.new("leer")
    ob = part.build(bpy.context.scene.collection, leer, smooth=False)
    bpy.context.view_layer.update()
    ao = TB.ao_ecken([ob], strahlen=64, weite=0.030, versatz=0.0006)
    hoch = tuple(G(V(0, 0.0, 1)))                                    # Licht von oben: die Axt steht aufrecht
    sch = TB.schlagschatten_ecken([ob], [ob], hoch, weite=0.05, versatz=0.0006)
    werte = {ob.name: np.stack([ao[ob.name], sch[ob.name]], 1)}
    feld = TB.backen([ob], TEX, werte)
    rgb = malen(feld, ohne)
    farben = {tuple(int(c) for c in f) for f in rgb.reshape(-1, 3)}
    bild = save_image(name, rgb, os.path.join(ordner, name + ".png"))
    ob.data.materials[0] = export_material(name, bild)
    print(f"MODELL {name}: {len(ob.data.polygons)} Dreiecke, {len(farben)} Farben")
    return ob, rgb


def ausgeben(fassung, ordner, ohne=False, name=None):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    ob, _ = objekt(fassung, ordner, ohne, name)
    pose([ob], {}, root=Matrix.Scale(SCALE, 4))
    bake_scale([ob])
    export_glb([ob], os.path.join(ordner, (name or f"jagdaxt_{fassung}") + ".glb"))


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:]
    ziel = os.path.abspath(args[0])
    os.makedirs(ziel, exist_ok=True)
    for f in [a for a in args[1:] if a in "ab"] or ["a", "b"]:
        ohne = "--ohne-schattierung" in args
        ausgeben(f, ziel, ohne, f"jagdaxt_{f}_flach" if ohne else None)
