"""Baut die Wurfhand als glb fuer das Spiel (Issue #1452): je Fassung eine Datei mit den Haltungen hand0..handN (gleiche Ecken in gleicher
Reihenfolge, das Spiel ueberblendet), der Manschette und dem Unterarm; dazu die Lage der Messer in der Hand als C#-Zeilen (messer_<fassung>.txt).
Schattierung nach Regel 33: je Dreieck eine Stufe aus Licht, Verdeckung (Hand, Messer) und Rolle, Farben = Lederstufen der Pistolenhand.
Aufruf: blender --background --python bauen.py -- <Ausgabeordner> [a] [b]"""
import math, os, struct, json, sys
sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import bpy, numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
import wurfhand as WH, haltungen as HL, aermel
sys.path.insert(0, os.path.join(WH.WURZEL, "tools", "models"))
import psx

MODELLE = os.path.join(WH.WURZEL, "assets", "models")
LICHT = WH.n_((0.38, 0.62, -0.68))
B = lambda p: (p[0], -p[2], p[1])


def messer_netz():
    """Ecken im Skriptmass (mm, Spitze +z) und Flaechen des Wurfmessers aus dem Spiel."""
    vorher = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=os.path.join(MODELLE, "throwing_knife.glb"))
    neu = [o for o in bpy.data.objects if o not in vorher]
    m = [o for o in neu if o.type == "MESH"][0]
    V = np.array([(lambda v: (v.x, v.z, -v.y))(m.matrix_world @ v.co) for v in m.data.vertices]) / 1.8 * 1000
    F = [tuple(p.vertices) for p in m.data.polygons]
    for o in neu: bpy.data.objects.remove(o)
    return V, F


def in_hand(V, lage):
    """Messer-Ecken (Skriptmass) -> Handachsen (mm). lage = (Rahmen, Ort)."""
    M, ort = lage
    return (V - (0, 0, WH.GRIFFPUNKT)) * HL.MESSER / HL.K @ M.T + ort


def dreiecke(netz):
    """Feste Zerlegung, in allen Haltungen gleich."""
    D, von = [], []
    for i, f in enumerate(netz["f"]):
        for k in range(1, len(f) - 1):
            D.append((f[0], f[k], f[k + 1])); von.append(i)
    return D, von


KUGEL = [Vector((math.cos(a) * math.sqrt(1 - z * z), math.sin(a) * math.sqrt(1 - z * z), z))
         for i in range(48) for z in [1 - (2 * i + 1) / 48] for a in [i * 2.39996]]


def verdeckung(P, D, N, mehr, weite=26.0):
    """0 frei .. 1 zu, je Dreieck, mit Hand und Messern als Hindernis."""
    V, F = [tuple(p) for p in P], list(D)
    for W, G in mehr:
        n = len(V); V += [tuple(p) for p in W]; F += [tuple(n + i for i in g) for g in G]
    baum, aus = BVHTree.FromPolygons(V, F), []
    for d, nn in zip(D, N):
        n, summe, zu = Vector(nn), 0.0, 0.0
        for g in (P[list(d)].mean(0), P[d[0]] * .6 + P[list(d)].mean(0) * .4, P[d[1]] * .6 + P[list(d)].mean(0) * .4, P[d[2]] * .6 + P[list(d)].mean(0) * .4):
            start = Vector(g) + n * 0.5
            for r in KUGEL:
                c = r.dot(n)
                if c <= 0.05: continue
                summe += c
                treffer = baum.ray_cast(start, r, weite)
                if treffer[0] is not None: zu += c * (1 - 0.5 * treffer[3] / weite)
        aus.append(zu / summe)
    return np.array(aus)


def uv_feld(stufe, nr):
    """Mitte des Lederfelds, je Ecke um einen Bruchteil versetzt: So legt der Export keine Ecken zusammen."""
    return ((8 * stufe + 4 + (nr % 60 - 30) * 0.05) / 128, 1 - (96 + (nr // 60 - 25) * 0.05) / 128)


def objekt(name, V, F, uv, ort, mat):
    m = bpy.data.meshes.new(name)
    m.from_pydata([B(p) for p in V], [], F)
    lage = m.uv_layers.new(name="UVMap")
    for p, u in zip(m.polygons, uv):
        for l, k in zip(p.loop_indices, u): lage.data[l].uv = k
    m.materials.append(mat)
    o = bpy.data.objects.new(name, m); o.location = B(ort)
    bpy.context.scene.collection.objects.link(o)
    return o


def handteil(nr, h, lagen, mat, messer):
    netz, _, _ = WH.bauen(h)
    D, von = dreiecke(netz)
    P = netz["v"]
    N = np.array([WH.n_(np.cross(P[d[1]] - P[d[0]], P[d[2]] - P[d[0]]) + 1e-12) for d in D])
    ao = verdeckung(P, D, N, [(in_hand(messer[0], l), messer[1]) for l in lagen])
    R = HL.rahmen()
    rolle = np.array(netz["rolle"])[von]
    licht = (N @ R.T) @ LICHT
    stufe = 3.3 + 2.5 * licht - 3.4 * np.clip(ao - 0.10, 0, 1) + 0.8 * ((rolle == "knoechel") & (ao < 0.35)) - 1.2 * (rolle == "saum")
    stufe = np.clip(np.round(stufe), 0, 7).astype(int)
    welt = P @ R.T * HL.K * 0.001                              # um das Handgelenk
    ecken, flaechen, uv = [], [], []
    for i, d in enumerate(D):
        n = len(ecken); ecken += [welt[e] for e in d]; flaechen.append((n, n + 1, n + 2))
        uv.append([uv_feld(stufe[i], n + k) for k in range(3)])
    print("STUFEN hand%d" % nr, np.bincount(stufe, minlength=8).tolist(), "Dreiecke", len(D))
    return objekt("hand%d" % nr, ecken, flaechen, uv, HL.GELENK, mat)


def csharp(lage):
    """Zeilen-Matrix: Datei des Messers (Meter) -> Datei der Hand, um das Handgelenk."""
    M, ort = lage
    R = HL.rahmen()
    A = R @ M * (HL.MESSER / 1.8)                              # Spalten = Bilder der Messerachsen
    t = (ort - M @ np.array((0, 0, WH.GRIFFPUNKT)) * HL.MESSER / HL.K) @ R.T * HL.K * 0.001
    z = ["%.5ff" % x for i in range(3) for x in (*A[:, i], 0)] + ["%.5ff" % x for x in (*t, 1)]
    return "new(" + ", ".join(z) + ")"


def pruefe_reihenfolge(pfad):
    """Alle Haltungen muessen im glb dieselben Indizes und dieselbe Eckenfolge haben (an den Bruchteilen der uv erkannt)."""
    b = open(pfad, "rb").read(); l = struct.unpack("<I", b[12:16])[0]; j = json.loads(b[20:20 + l]); roh = b[20 + l + 8:]
    def lies(i, t, k):
        a = j["accessors"][i]; v = j["bufferViews"][a["bufferView"]]
        return np.frombuffer(roh, t, a["count"] * k, v.get("byteOffset", 0) + a.get("byteOffset", 0)).reshape(-1, k)
    erste = None
    for m in j["meshes"]:
        if not m["name"].startswith("hand"): continue
        p = m["primitives"][0]
        idx, uv = lies(p["indices"], "<u2", 1), lies(p["attributes"]["TEXCOORD_0"], "<f4", 2)
        nr = np.round(((uv * 128 - (4, 96)) / 0.05)); nr[:, 0] = (nr[:, 0] + 30) % 160; nr = nr[:, 0] + 60 * (nr[:, 1] + 25)
        if erste is None: erste = (idx, nr)
        elif len(idx) != len(erste[0]) or (idx != erste[0]).any() or (nr != erste[1]).any(): raise SystemExit("REIHENFOLGE falsch: " + m["name"])
        if len(np.unique(nr)) != len(nr): raise SystemExit("REIHENFOLGE: Ecken nicht eindeutig")
    print("REIHENFOLGE gleich,", len(erste[1]), "Ecken je Haltung")


def main():
    a = sys.argv[sys.argv.index("--") + 1:]
    aus, fassungen = a[0], a[1:] or ["a", "b"]
    os.makedirs(aus, exist_ok=True)
    for fassung in fassungen:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        messer = messer_netz()
        bpy.ops.import_scene.gltf(filepath=os.path.join(MODELLE, "pistol_hand.glb"))
        bild = [i for i in bpy.data.images if i.size[0] == 128][0]
        quelle = os.path.join(aus, "textur.png")
        bild.filepath_raw = quelle; bild.file_format = "PNG"; bild.save()
        for o in list(bpy.data.objects): bpy.data.objects.remove(o)
        for m in list(bpy.data.materials): bpy.data.materials.remove(m)
        mat = psx.export_material("wurfhand", bpy.data.images.load(quelle))
        teile, zeilen = [], []
        for nr, h in enumerate(HL.HALTUNGEN[fassung]):
            h, lagen = HL.fertig(h)
            teile.append(handteil(nr, h, lagen if nr == 0 else lagen[1:], mat, messer))
            if nr == 0: zeilen = [csharp(l) for l in lagen]
        for name, V, F, uv in aermel.teile(HL.GELENK, HL.ARM):
            ort = np.asarray(HL.GELENK) if name == "arm_cuff" else aermel.drehpunkt(HL.GELENK, HL.ARM)
            teile.append(objekt(name, V - ort, F, uv, ort, mat))
        bpy.context.view_layer.update()
        pfad = os.path.join(aus, "knife_throw_hand_%s.glb" % fassung)
        psx.export_glb(teile, pfad)
        pruefe_reihenfolge(pfad)
        with open(os.path.join(aus, "messer_%s.txt" % fassung), "w") as f: f.write("\n".join(zeilen) + "\n")
        print("\n".join(zeilen))


if __name__ == "__main__":
    main()
