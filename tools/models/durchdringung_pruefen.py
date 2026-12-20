"""Prueft, ob Teile eines Modells einander durchstossen (Dreieck schneidet Dreieck), und meldet je Paar die Zahl der
Schnittstellen und ihre Lage. Anders als abstand_pruefen.py (Eckenabstand) findet es auch Flaechen, die sich kreuzen,
ohne dass sich Ecken nahekommen - etwa Haar, das durch einen Kragen sticht.

Aufruf:
    blender --background --python tools/models/durchdringung_pruefen.py -- <modell.glb> <muster_a> <muster_b>

muster_a / muster_b sind Teile von Objektnamen (mehrere mit Komma), z. B. "hair" und "collar,body,coat".
Ausgabe je Paar: DURCHDRINGUNG <a> <b> <anzahl> (Schwerpunkt der Schnitte in Blender-Achsen), am Ende ERGEBNIS frei|durchdringt.
Erstellt fuer den Jaeger der Key-Art (Issue #938, Haar und Zopf duerfen nicht durch Kragen oder Mantel stossen).

Gehaltene Gegenstaende (Hand am Pistolengriff):
    ... -- <modell.glb> hand_r stock,barrel --kontakt <modell.kontakt.json> [--einzeln]
Die Kontakt-Datei kennzeichnet die Innenflaeche: {"hand_r": [[x, y, z, radius], ...]} in Blender-Weltachsen. Ein Schnitt,
dessen Dreieck des gehaltenen Teils (A) mit seinem Schwerpunkt in einer dieser Kugeln liegt, ist Beruehrung und wird als
KONTAKT <a> <b> <anzahl> (erlaubt) gemeldet; jeder andere Schnitt zaehlt als Durchdringung (der Griff sticht dann durch
Handruecken oder Finger). Ohne Kontakt-Datei zaehlt jeder Schnitt. --einzeln listet jeden Schnitt mit Lage (zum Suchen).
"""
import json
import sys

import bpy
from mathutils.bvhtree import BVHTree


def objs(pats):
    return [o for o in bpy.data.objects if o.type == "MESH" and any(p in o.name for p in pats)]


def tree(o, dg):
    ev = o.evaluated_get(dg)
    m = ev.to_mesh()
    mw = o.matrix_world
    verts = [mw @ v.co for v in m.vertices]
    polys = [tuple(p.vertices) for p in m.polygons]
    ev.to_mesh_clear()
    return BVHTree.FromPolygons(verts, polys), verts, polys


def main():
    a = sys.argv[sys.argv.index("--") + 1:]
    einzeln = "--einzeln" in a
    kontakt = {}
    if "--kontakt" in a:
        with open(a[a.index("--kontakt") + 1], encoding="utf-8") as f:
            kontakt = {k: v for k, v in json.load(f).items() if isinstance(v, list)}
    a = [x for i, x in enumerate(a) if not x.startswith("--") and not (i > 0 and a[i - 1] == "--kontakt")]
    path, pa, pb = a[0], a[1].split(","), a[2].split(",")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=path)
    dg = bpy.context.evaluated_depsgraph_get()
    A, B = objs(pa), objs(pb)
    if not A or not B:
        print("PRUEFUNG FEHLT: Teile nicht gefunden", len(A), len(B))
        return
    total = 0
    for oa in A:
        ta, va, fa = tree(oa, dg)
        for ob in B:
            if ob is oa:
                continue
            tb, _, _ = tree(ob, dg)
            hits = ta.overlap(tb)
            if hits:
                kugeln = [k for name, ks in kontakt.items() if name in oa.name for k in ks]
                cs = [sum((va[i] for i in fa[h[0]]), va[0] * 0) / len(fa[h[0]]) for h in hits]
                erlaubt = [any((c.x - k[0]) ** 2 + (c.y - k[1]) ** 2 + (c.z - k[2]) ** 2 <= k[3] ** 2 for k in kugeln)
                           for c in cs]
                ck = [c for c, e in zip(cs, erlaubt) if e]
                cs = [c for c, e in zip(cs, erlaubt) if not e]
                if ck:
                    print("KONTAKT %s %s %d (erlaubt)" % (oa.name, ob.name, len(ck)))
                if cs:
                    c = sum(cs, cs[0] * 0) / len(cs)
                    print("DURCHDRINGUNG %s %s %d (%.3f, %.3f, %.3f)" % (oa.name, ob.name, len(cs), c.x, c.y, c.z))
                    if einzeln:
                        for q in cs:
                            print("  SCHNITT %.4f %.4f %.4f" % (q.x, q.y, q.z))
                    total += len(cs)
    print("ERGEBNIS", "frei" if total == 0 else "durchdringt (%d Dreieckspaare)" % total)


if __name__ == '__main__':
    main()
