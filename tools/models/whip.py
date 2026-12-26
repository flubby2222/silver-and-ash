"""Peitsche des Jaegers (Whip), Entwurf B "Leder" (Issue #202) mit glattem Uebergang vom Griff zum Seil (Issue #984)

Erzeuger fuer das Spiel (Issues #786 und #1379): zwei Haltungen derselben Peitsche, je ein Knoten "handle" (Griff, Drehpunkt am
Ursprung der Hand, Griff entlang +z) und 14 starre Glieder "seg01" ... "seg14" mit Drehpunkt am Gliedanfang, jedes am
vorigen haengend. whip_rest.glb ist die Ruhe (Glieder kurz, zur Schlaufe gelegt), whip_strike.glb der Schlag (Glieder
lang, gerade entlang +z). Massstab 1,8 eingebacken, Textur 128 x 128 ohne Filterung, flach schattiert. Kein Aermel: das
Spiel haelt sie in der Faust der Jagdaxt (melee_fist.glb, 528 Dreiecke) mit dem Aermel der Keule (club_hand.glb).

Das Skript kopiert die Formen nicht, es laedt sie aus den abgenommenen Probestuecken: den Griff und den Dolch aus
design/proben/grafik/whip-202/runde-1/peitsche.py (Entwurf B), Hals und Seil aus
design/proben/grafik/peitsche-uebergang-984/uebergang.py. Bevor es etwas schreibt, baut es beide Haltungen genau so wie die
Probe und vergleicht sie Byte fuer Byte mit deren whip_rest.glb und whip_strike.glb; weicht eine ab, bricht es ab. Erst
danach entstehen die Spieldateien. Sie unterscheiden sich von der Probe in zwei Dingen:
  - Farben: jede Stufe der Hauptpalette ist durch eine Stufe der Waffenpalette ersetzt (REIHEN; Art Bible, Farben, Regel 10).
  - Dreiecke (Issue #1379, Urteil des Menschen "Kuerzen"): hoechstens GRENZE je Datei, damit die Peitsche mit der Faust unter
    1 500 bleibt. Gespart wird, was man nicht sieht (siehe schlank); Glieder, Drehpunkte, Dicken und Muster sind dieselben.

Aufruf (aus dem Repository-Wurzelverzeichnis, TEMP und TMP auf einen Zwischenordner setzen):
    "D:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python-exit-code 1 --python tools/models/whip.py

Schreibt assets/models/whip_rest.glb, assets/models/whip_strike.glb und assets/models/whip.png (das gemeinsame Bild
beider Haltungen; in den glb steckt es eingebettet). Danach: python tools/models/checksums.py.
Herkunft: alles per Skript, nichts heruntergeladen.
"""

import os as _os, sys as _sys; _sys.path.append(_os.path.join(_os.path.dirname(_os.path.abspath(__file__)), ".."))
import arbeitsordner  # noqa: E402,F401  temporary files go to tmp/t of this worktree (#1563)
import hashlib
import importlib.util
import json
import math
import os
import sys
import tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
PROBE = os.path.join(ROOT, "design", "proben", "grafik", "whip-202", "runde-1")
UEBERGANG = os.path.join(ROOT, "design", "proben", "grafik", "peitsche-uebergang-984")
WAFFENPALETTE = os.path.join(ROOT, "assets", "palette", "waffenpalette.json")
OUT_DIR = os.path.join(ROOT, "assets", "models")
NAME = "whip"
FILES = {True: "whip_rest.glb", False: "whip_strike.glb"}

# Farben der Probe -> Reihe und Stufen der Waffenpalette, Stufe fuer Stufe. LEATHER malt Seil, Hals und Griffwicklung.
REIHEN = {"WOOD": ("Waffe Holz", (0, 2, 4, 6)), "LEATHER": ("Waffe Holz", (0, 2, 4, 6)), "SILVER": ("Waffe Silber", (2, 4, 5)),
          "GOLD": ("Waffe Messing", (3, 4, 5)), "DARKSTEEL": ("Waffe Stahl", (0, 1, 2))}

# Richtwert der Art Bible (W1) fuer Waffe mit Faust, abzueglich der Faust.
GRENZE = 1500 - 528

sys.path.insert(0, HERE)


def load_probe():
    """Die Bausteine der Probe (peitsche.py ohne ihren main-Teil) in einem eigenen Namensraum."""
    path = os.path.join(PROBE, "peitsche.py")
    with open(path, encoding="utf-8") as f:
        source = f.read().rpartition('if __name__ == "__main__":')[0]
    space = {"__file__": path, "__name__": "whip_probe"}
    exec(compile(source, path, "exec"), space)
    return space


def design_b(p):
    return next(d for d in p["DESIGNS"] if d.key == "b")


def waffenpalette():
    with open(WAFFENPALETTE, encoding="utf-8") as f:
        return {row["name"]: row["farben"] for row in json.load(f)["reihen"]}


def load_uebergang():
    """Das Probestueck #984; es importiert dieses Skript und haelt in p die Probe #202, in die sein main Hals und Seil einsetzt."""
    spec = importlib.util.spec_from_file_location("uebergang", os.path.join(UEBERGANG, "uebergang.py"))
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def export_game(p, rest, image_path, glb_path, palette=None, grenze=None):
    """Baut B wie export_design der Probe (gleiche Teile, gleiche Pruefung) und schreibt das Modell nach glb_path.
    palette: die erlaubten Farben; ohne Angabe die Akzentreihen der Hauptpalette wie in den Proben.
    grenze: so viele Dreiecke darf die Datei hoechstens haben."""
    d = design_b(p)
    p["bpy"].ops.wm.read_factory_settings(use_empty=True)
    parts = p["build_whip"](d, rest)
    for part in parts:
        edges, open_e, multi, loose = p["closed_report"](part)
        assert open_e == 0 and multi == 0 and loose == 0, (part.name, open_e, multi, loose)
    tex = p["make_atlas"](d.painters)
    colors = {tuple(int(v) for v in c) for c in tex.reshape(-1, 3)}
    palette = {tuple(int(v) for v in c) for c in (palette or [c for row in p["_PAL"]["akzent"] for c in row["farben"]])}
    assert len(colors) <= 16 and colors <= palette, (len(colors), colors - palette)
    image = p["save_image"](NAME, tex, image_path)
    coll = p["bpy"].data.collections.new("Peitsche")
    p["bpy"].context.scene.collection.children.link(coll)
    mat = p["export_material"](NAME, image)
    objs = [part.build(coll, mat, smooth=False) for part in parts]
    tris = sum(len(o.data.polygons) for o in objs)
    assert tris <= (grenze or tris), f"{tris} Dreiecke, erlaubt sind {grenze}"
    p["pose"](objs, {}, root=p["Matrix"].Scale(p["SCALE"], 4))
    p["bake_scale"](objs)
    p["export_glb"](objs, glb_path)
    print(f"MODELL {os.path.basename(glb_path)}: {len(objs)} Teile, {tris} Dreiecke, {len(colors)} Farben, alle Teile geschlossen")


def koerper(u, part, rings, baender, anfang=None, ende=None):
    """Geschlossener Koerper aus Ringen; baender = (Rechteck, v unten, v oben) je Ringpaar, so traegt eine Haut mehrere Muster.
    anfang/ende: Polpunkt der Kappe; ohne ihn schliesst eine ebene Flaeche ohne zusaetzliche Ecke."""
    n = len(rings[0])
    bmv = [[part.bm.verts.new(u.G(q - part.pivot)) for q in r] for r in rings]

    def uv(band, k, oben):
        u0, v0, u1, v1 = part.rects[band[0]]
        return u0 + (u1 - u0) * k / n, v0 + (v1 - v0) * band[1 + oben]

    faces = []
    for a, b, band in zip(bmv, bmv[1:], baender):
        for k in range(n):
            m = (k + 1) % n
            faces.append(part._face((a[k], a[m], b[m], b[k]), (uv(band, k, 0), uv(band, k + 1, 0), uv(band, k + 1, 1), uv(band, k, 1))))
    for row, ecken, band, oben, pol in ((bmv[0], rings[0], baender[0], 0, anfang), (bmv[-1], rings[-1], baender[-1], 1, ende)):
        if pol is None:
            # Das Muster liegt flach auf der Kappe, so dicht wie rundum; vom Rand her gezogen stuende dort ein Wirbel.
            u0, v0, u1, v1 = part.rects[band[0]]
            mitte = sum(ecken, u.V(0, 0, 0)) / n
            quer = (ecken[0] - mitte).normalized()
            laengs = quer.cross((ecken[1] - mitte).cross(quer)).normalized()
            je = (u1 - u0) / (2 * math.pi * (ecken[0] - mitte).length)
            flach = [((u0 + u1) / 2 + (q - mitte).dot(quer) * je, (v0 + v1) / 2 + (q - mitte).dot(laengs) * je) for q in ecken]
            faces += [part._face((row[0], row[k], row[k + 1]), (flach[0], flach[k], flach[k + 1])) for k in range(1, n - 1)]
            continue
        # Auf einer Spitze laeuft das Muster gespiegelt weiter, wie in der Probe #984.
        v = band[1 + oben]
        spitze, vs = part.bm.verts.new(u.G(pol - part.pivot)), (band[0], *[min(1.0, max(0.0, 2 * v - band[2 - oben]))] * 2)
        faces += [part._face((row[k], row[(k + 1) % n], spitze), (uv(band, k, oben), uv(band, k + 1, oben), uv(vs, k + 0.5, 0)))
                  for k in range(n)]
    u.p["bmesh"].ops.recalc_face_normals(part.bm, faces=faces)


def schlank(u):
    """Setzt Griff, Glieder und Dolch der Spieldateien in die Probe #984 ein: dieselbe Gestalt mit weniger Dreiecken.

    - Griff: Knauf, Wicklung und Zwinge sind eine Haut statt ineinandergesteckter Rohre. Der Holzstab steckte ganz in der
      Wicklung, dazu fielen die verdeckten Kappen weg und in der Wicklung zwei Ringe, die einen halben Millimeter ausmachten.
    - Glied: seine Kappen enden eben statt in einer Spitze, sie stecken im Nachbarn. In der Ruhe hat nur noch das Ende eine
      runde Kappe, sie fuellt die Beuge zum naechsten Glied allein. Ein gerades Glied (Schlag) braucht keinen Ring in der Mitte.
    - Umfang: acht Ecken wie bisher; nur in der Ruhe, wo die Glieder den mittleren Ring behalten, haben Glied 6 und 7 sieben."""
    p, V, ring = u.p, u.V, u.ring
    c45 = math.cos(math.radians(45))

    def griff(part, ende, ref):
        oben, a, b = V(0, 0, 1), V(0, 0, 0.166), V(0, 0, p["HANDLE_TOP"])
        # Knauf, Wicklung und Silberzwinge in einer Haut; je Stelle Hoehe, Dicke und das Muster bis dorthin.
        stab = ((-0.070, 0.0120, None), (-0.056, 0.0240, ("grip", 0.33, 0.67)), (-0.044, 0.0160, ("grip", 0.67, 1.0)),
                (0.0, 0.0140, ("grip", 0.0, 0.5)), (0.126, 0.0150, ("grip", 0.5, 1.0)), (0.134, 0.0165, ("silver", 0.0, 0.33)),
                (0.152, 0.0165, ("silver", 0.33, 0.67)), (0.170, 0.0140, ("silver", 0.67, 1.0)))
        koerper(u, part, [ring(V(0, 0, z), oben, ref, r, u.SEITEN) for z, r, _ in stab], [m for _, _, m in stab[1:]],
                anfang=V(0, 0, -0.079))
        # Der Hals bleibt ein eigener Koerper: an ihm und am Griff misst achsen.py die gemeinsame Achse (Art Bible W4).
        hals = ((0.0, 0.0134, 0.0), (0.28, 0.0146, 0.0), (0.62, 0.0166, u.HALS_MITTE), (1.0, u.R_HALS, 1.0))
        rings = [ring(a.lerp(b, s), (oben * (1 - schraeg) + ende * schraeg).normalized(), ref, r, u.SEITEN) for s, r, schraeg in hals]
        rings.append(ring(b + ende * (u.R_HALS * u.KUGEL * c45), ende, ref, u.R_HALS * u.KUGEL * c45, u.SEITEN))
        vs = [s for s, _, _ in hals] + [0.8]
        koerper(u, part, rings, [("hals", v0, v1) for v0, v1 in zip(vs, vs[1:])], ende=b + ende * (u.R_HALS * u.KUGEL))

    def glied(part, i, a, b, ta, tb, ref, f, kappe):
        r0, r1 = u.dicke(i) * f, u.dicke(i + 1) * f
        ruhe = f == 1.0
        sides = 6 if i >= 7 else 7 if ruhe and i >= 5 else u.SEITEN
        stellen = [0.0, 1.0] if ta.angle(tb) < 0.001 and not ruhe else [0.0, 0.33, 0.67, 1.0] if i < 2 and ruhe else [0.0, 0.5, 1.0]
        rings, vs = [], []
        if not ruhe:
            rings.append(ring(a - ta * (r0 * u.KUGEL * c45 * kappe), ta, ref, r0 * u.KUGEL * c45, sides))
            vs.append(0.2)
        for s in stellen:
            c, t = u.hermite(a, b, ta, tb, s)
            rings.append(ring(c, t, ref, r0 + (r1 - r0) * s, sides))
            vs.append(s)
        rings.append(ring(b + tb * (r1 * u.KUGEL * c45 * kappe), tb, ref, r1 * u.KUGEL * c45, sides))
        vs.append(0.8)
        koerper(u, part, rings, [("grip", v0, v1) for v0, v1 in zip(vs, vs[1:])])

    def dolch(part, fr, i, n, L, rest):
        """Letztes Glied wie seg_b der Probe: Lederschaft und Silberspitze; die Kappen dazwischen stecken ineinander."""
        r0 = (0.0215 - 0.0150 * i / n) * (1.0 if rest else u.SCHLAG)
        for zs, radii, rect, sides, spitz in (([-0.012, min(0.022, 0.15 * L), 0.30 * L], [0.85 * r0, 1.25 * r0, 0.9 * r0], "grip", 6, None),
                                              ([0.28 * L, 0.34 * L, 0.55 * L, L + 0.03], [0.0085, 0.0165, 0.0125, 0.0006], "silver", 4, 0.25)):
            rings = p["tube"](fr.line(zs), [(r, r, r) for r in radii], sides, ref_up=fr.u)
            m = len(zs) - 1
            ende = fr.line([zs[-1] + (zs[-1] - zs[-2]) * spitz])[0] if spitz else None
            koerper(u, part, rings, [(rect, k / m, (k + 1) / m) for k in range(m)], ende=ende)

    u.griff, u.glied = griff, glied
    design_b(p).seg = dolch


def sha256(path):
    with open(path, "rb") as f:
        return hashlib.sha256(f.read()).hexdigest()


def main():
    u = load_uebergang()
    p = u.p
    with tempfile.TemporaryDirectory() as folder:
        sys.argv = [sys.argv[0], "--", folder]
        u.main()
        for name in FILES.values():
            if sha256(os.path.join(folder, name)) != sha256(os.path.join(UEBERGANG, name)):
                raise SystemExit(f"FEHLER: {name} weicht von der abgenommenen Probe peitsche-uebergang-984/{name} ab")
            print(f"{name} Byte-gleich zur abgenommenen Probe:", sha256(os.path.join(UEBERGANG, name)))
    reihen = waffenpalette()
    for ramp, (row, steps) in REIHEN.items():
        p[ramp] = p["np"].array([reihen[row][i] for i in steps], float)
    schlank(u)
    os.makedirs(OUT_DIR, exist_ok=True)
    for rest in (True, False):
        export_game(p, rest, os.path.join(OUT_DIR, NAME + ".png"), os.path.join(OUT_DIR, FILES[rest]),
                    [c for row in reihen.values() for c in row], GRENZE)


if __name__ == "__main__":
    main()
