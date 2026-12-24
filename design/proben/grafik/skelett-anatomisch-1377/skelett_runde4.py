"""Probestueck zu Issue #1377, Runde 4: vordere Hand und Brustkorb des Armbrust-Skeletts (ausserhalb des Spiels).

Urteil des Menschen zu Runde 3 (2026-12-23): so lassen, bis auf Hand und Brustkorb ("Ja, beides nachbessern").
Alles andere kommt unveraendert aus skelett_runde3.py; dieses Skript ersetzt nur zwei Bausteine:
  - rippen(): schmalere, gerundete Rippen mit Luecken; oben eng, in der Mitte weit, unten freie Rippen.
  - haende(): die vordere Hand hat vier einzelne Finger, die um den Schaft greifen, und den Daumen gegenueber.

Aufruf:
  "D:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python-exit-code 1 --python <dieses Skript>
Ausgabe nach modelle/ (oder SKELETT_OUT): runde4_rest und runde4_announce, je .glb und .png.
"""

import os

MYDIR = os.path.dirname(os.path.abspath(__file__))
R3 = os.path.join(MYDIR, "skelett_runde3.py")
_src3 = open(R3, encoding="utf-8").read().rstrip()
assert _src3.endswith("main3()")
exec(compile(_src3[:-len("main3()")], R3, "exec"), globals())


def spitz(p, a, rings, b, rect, us, vs):
    """Wie haut, aber beide Enden laufen in einem Punkt zusammen (a vor dem ersten, b nach dem letzten Ring).
    a oder b = None: dort schliesst eine ebene Kappe. vs: je Ring eine Stelle; die Punkte nehmen die ihres Rings."""
    n, m = len(rings[0]), len(rings)
    x0, y0, x1, y1 = p.rects[rect]
    uv = lambda k, i: (x0 + (x1 - x0) * us[k], y0 + (y1 - y0) * vs[i])       # noqa: E731
    vert = [[p.bm.verts.new(G(q - p.pivot)) for q in ring] for ring in rings]
    faces = []
    for i in range(m - 1):
        for k in range(n):
            l = (k + 1) % n
            faces.append(p._face((vert[i][k], vert[i][l], vert[i + 1][l], vert[i + 1][k]), [uv(k, i), uv(k + 1, i), uv(k + 1, i + 1), uv(k, i + 1)]))
    for o, i in ((a, 0), (b, m - 1)):
        if o is None:
            faces.append(p._face(vert[i], [uv(k, i) for k in range(n)]))
            continue
        s = p.bm.verts.new(G(V(*o) - p.pivot))
        for k in range(n):
            faces.append(p._face((vert[i][k], vert[i][(k + 1) % n], s), [uv(k, i), uv(k + 1, i), uv(k, i)]))
    bmesh.ops.recalc_face_normals(p.bm, faces=faces)


# --- Brustkorb --------------------------------------------------------------------------------------------------------

# Je Paar: Hoehe hinten, halbe Breite, Tiefe vorn, halbe Hoehe der Rippe, Winkel (0 = vorn, 180 = Wirbelsaeule), Knorpelende.
# Die Knorpelenden stecken im Brustbein oder in der Rippe darueber, das letzte Paar endet frei.
RIPPEN4 = [
    (1.492, 0.100, 0.062, 0.017, (58, 146), (0.004, 1.462, 0.106)),
    (1.426, 0.142, 0.080, 0.020, (36, 92, 148), (-0.006, 1.396, 0.108)),
    (1.356, 0.167, 0.090, 0.021, (36, 92, 148), (-0.006, 1.328, 0.109)),
    (1.284, 0.175, 0.092, 0.021, (38, 93, 148), (-0.004, 1.264, 0.109)),
    (1.214, 0.164, 0.086, 0.020, (46, 95, 148), (0.004, 1.238, 0.107)),
    (1.150, 0.134, 0.070, 0.018, (92, 148), (0.098, 1.106, 0.072)),
]
MITTE_Z = 0.018


def rippen(p):
    for y, w, tief, d, winkel, ende in RIPPEN4:
        halb = []
        for g in winkel:
            r = math.radians(g)
            z = MITTE_Z + (tief if g < 90 else 0.078) * math.cos(r)
            fall = 0.030 * min(1.0, (148 - g) / 56) + 0.010 * max(0.0, (92 - g) / 56)   # hinten steil, vorn flach abfallend
            halb.append(V(w * math.sin(r), y + 0.004 - fall, z))
        pts = halb + [V(-q.x, q.y, q.z) for q in reversed(halb)]
        ringe = []
        weg = [V(*ende)] + pts + [V(-ende[0], ende[1], ende[2])]
        for i, q in enumerate(pts):
            t = (weg[i + 2] - weg[i + 1]).normalized() + (weg[i + 1] - weg[i]).normalized()
            aus = V(-t.z, 0, t.x).normalized()
            if aus.dot(V(q.x, 0, q.z - MITTE_Z)) < 0:
                aus = -aus
            hoch = V(0, d, 0) - aus * (0.30 * d)                               # Aussenflaeche leicht nach oben geneigt: faengt Licht
            ringe.append([q + hoch + aus * 0.011, q - hoch + aus * 0.011, q - aus * 0.013])
        n = len(halb)
        v = {3: [0.20, 0.42, 0.62], 2: [0.28, 0.62]}[n]
        spitz(p, weg[0], ringe, weg[-1], "bone", [0.66, 0.34, 0.02, 0.66], v + v[::-1])


_rumpf3 = rumpf


def rumpf(p):                                                                  # noqa: F811
    global RIPPEN
    RIPPEN = []
    _rumpf3(p)
    rippen(p)


# --- Vordere Hand -----------------------------------------------------------------------------------------------------

_haende3 = haende
_band3, _rohr3 = band, rohr


def finger(p, X, pts, breit, dick=0.012):
    """Ein Finger als Dreikant um den Schaft: flache Seite aussen, Grat zum Holz, Kuppe laeuft zusammen.
    pts in Armbrust-Koordinaten (Aussenlinie), der letzte ist die Kuppe. breit: halbe Breite entlang des Schafts je Ring."""
    c = [V(*q) for q in pts]
    ringe = []
    for i, q in enumerate(c[:-1]):
        t = (c[i + 1] - q).normalized() + ((q - c[i - 1]).normalized() if i else V(0, 0, 0))
        innen = V(t.y, -t.x, 0).normalized()                                   # Schaftachse z: die Drehung in der Querebene genuegt
        if innen.dot(V(0, -0.006, 0) - V(q.x, q.y, 0)) < 0:
            innen = -innen
        b = breit[i]
        ringe.append([X.p(q + V(0, 0, b)), X.p(q - V(0, 0, b)), X.p(q + innen * dick)])
    spitz(p, None, ringe, X.p(c[-1]), "bone", [0.66, 0.34, 0.02, 0.66], [0.02, 0.10, 0.60])


def haende(p, X, zl):                                                          # noqa: F811
    """Hintere Hand wie in Runde 3. Vordere Hand: Mittelhand unter dem Schaft, vier Finger rechts hoch und ueber die
    Kante, der Daumen gegenueber links hoch. Der Bolzen liegt frei: keine Kuppe naeher als 16 mm an der Mitte."""
    zahl = {"band": 0, "rohr": 0}

    def nur_erste(name, f):
        def g(*a, **k):
            zahl[name] += 1
            if zahl[name] == 1:
                f(*a, **k)
        return g
    n0 = len(p.bm.faces)
    globals()["band"], globals()["rohr"] = nur_erste("band", _band3), nur_erste("rohr", _rohr3)
    try:
        gelenke = _haende3(p, X, zl)
    finally:
        globals()["band"], globals()["rohr"] = _band3, _rohr3
    assert zahl == {"band": 2, "rohr": 2}

    # Mittelhand: vom Handgelenk schraeg unter den Schaft, am Knoechel breit
    band(p, [(X.p(c), X.d(w), X.d(t)) for c, w, t in (
        ((-0.062, -0.092, zl - 0.070), (-0.012, 0, 0.016), (0, -0.012, 0)),
        ((-0.020, -0.053, zl - 0.010), (-0.008, 0, 0.034), (0, -0.010, 0)),
        ((0.028, -0.048, zl + 0.004), (0, 0, 0.037), (0.004, -0.008, 0)))])
    for k, (dz, hoch, rein) in enumerate(((0.030, 0.000, 0.018), (0.010, 0.002, 0.016), (-0.010, 0.000, 0.018), (-0.029, -0.003, 0.021))):
        z = zl + 0.004 + dz
        finger(p, X, [(0.018, -0.052, z), (0.040, -0.043, z), (0.039, 0.027 + hoch, z + 0.002), (rein, 0.031 + hoch, z + 0.003)], (0.0080, 0.0080, 0.0072), 0.010)
    finger(p, X, [(-0.028, -0.062, zl - 0.020), (-0.042, -0.040, zl - 0.010), (-0.040, 0.026, zl + 0.012), (-0.016, 0.031, zl + 0.018)], (0.021, 0.0150, 0.0110), 0.011)
    # Gegenprobe: kein Punkt einer Flaeche der vorderen Hand liegt im Holz (Schaft x +-0.028, y -0.034..0.020)
    p.bm.faces.ensure_lookup_table()
    tief, MT = 0.0, X.M.transposed()
    for f in list(p.bm.faces)[n0:]:
        q = [MT @ (V(v.co.x, v.co.z, -v.co.y) + p.pivot - X.t) for v in f.verts]
        if min(c.z for c in q) < zl - 0.075:
            continue
        for i, k, j in ((i, k, j) for i in range(11) for k in range(11 - i) for j in range(1, len(q) - 1)):
            c = q[0] + (q[j] - q[0]) * (i / 10) + (q[j + 1] - q[0]) * (k / 10)
            tief = max(tief, min(0.028 - abs(c.x), c.y + 0.034, 0.020 - c.y))
    print("Error " if tief > 0.001 else "Summe ", "vordere Hand im Schaft: %.1f mm" % (tief * 1000))
    return gelenke


def main4():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    MATS.clear()
    os.makedirs(OUT, exist_ok=True)
    report = []
    for stance in STANCES:
        key = "runde4_" + stance
        atlas = make_atlas(stance == "announce")
        assert len({tuple(q) for q in atlas.reshape(-1, 3).round().astype(int)}) <= 32
        image = save_image("sk_" + key, atlas, os.path.join(OUT, key + ".png"))
        objs = put_in_scene(build3(stance, report), export_material("sk_" + key, image), "exp_" + key)
        export_glb(objs, os.path.join(OUT, key + ".glb"))
        tris = {o.name: len(o.data.polygons) for o in objs}
        lo, hi = extent(objs)
        report.append("%s Dreiecke %s Summe %d  x %.2f..%.2f y %.3f..%.3f z %.2f..%.2f" % (
            key, tris, sum(tris.values()), lo[0], hi[0], lo[1], hi[1], lo[2], hi[2]))
        for o in objs:
            bpy.data.objects.remove(o, do_unlink=True)
    print("\n".join(report))


main4()
