"""Harter Durchdringungs-Check fuer bewegte Netze gegen die ECHTEN Netze aller uebrigen Teile einer Figur (kein Ersatzkoerper).

Allgemein gehalten: Mantel, Umhang, Haare, Riemen, jedes Teil, das nach dem Bau bewegt wird. Er prueft Bild fuer Bild und endet mit
Exit-Code 1, sobald ein bewegtes Teil ein anderes durchdringt. Drei Arten von Treffern (alle gegen die gerade posierten Netze):

  UEBERLAPP   Dreiecke des bewegten Teils schneiden Dreiecke eines anderen Teils (BVH-Ueberlappung).
  INNEN       ein Stuetzpunkt (Ecke oder Dreiecksmitte) des bewegten Teils liegt im anderen Teil, ohne dass sich Dreiecke schneiden;
              das passiert, wenn Stoff durch eine offene Kante hineinrutscht (Stiefelrand, Manschette). Gemessen wird der Strahl
              vom Mittelpunkt des Querschnitts (Ecken des Teils in gleicher Hoehe) durch den Punkt nach aussen: trifft er das Teil
              hinter dem Punkt, liegt der Punkt innen. Gilt fuer Teile mit Hohlraum (Schaft, Rand, Manschette), die kein
              geschlossenes Volumen sind.
  ABSTAND     ein Stuetzpunkt liegt naeher als --toleranz an der Oberflaeche eines anderen Teils (Z-Fighting, Durchscheinen).

Aufruf allein (Bewegung aus einer .npz: je Teil ein Feld (Bilder, Ecken, 3) in Spielkoordinaten, gleiche Ecken-Reihenfolge wie im glb):
  blender --background --python tools/models/durchdringung_check.py -- <glb> <bewegung.npz> --bewegt coat_l,coat_r
      [--gegen a,b,...] [--ausser a,b] [--ruhe-ausnahme hand_l,cuff_-1] [--toleranz 0.002] [--jeden 1] [--bild ordner]

Aus Python (die Bewegungs-Werkzeuge rufen es nach jeder Erzeugung auf): pruefe(...). Alles unter --gegen/--ausser sind Teile des glb; Teile,
die auch in der Bewegung vorkommen, nehmen die bewegte Lage, die anderen bleiben, wie sie im glb stehen.
--ruhe-ausnahme: Zielteile (oder * fuer alle), deren Treffer schon in der Ruhelage bestehen (Modellbestand, etwa die Hand im Mantel,
der Guertel ueber dem Mantel): diese Dreiecke des bewegten Teils samt zwei Ringen Nachbarn zaehlen nicht, aber nur ab der Hoehe
ausnahme_ab_y (Kommandozeile: --ausnahme-ab-y); darunter (Stiefel, Knie) gibt es keine Ausnahme. Der Bestand wird gedruckt.
"""
import argparse
import os
import sys
import time

import numpy as np


def _bvh(v, t):
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree
    return BVHTree.FromPolygons([Vector(p) for p in np.asarray(v, float).tolist()], [tuple(x) for x in np.asarray(t).tolist()], epsilon=0.0)


def _stuetzpunkte(v, t):
    """Ecken, Dreiecksmitten, Kantenmitten; dazu je Punkt das Dreieck, zu dem er gehoert."""
    a, b, c = v[t[:, 0]], v[t[:, 1]], v[t[:, 2]]
    pts = np.concatenate([v, (a + b + c) / 3, (a + b) / 2, (b + c) / 2, (c + a) / 2])
    tri = np.concatenate([np.zeros(len(v), np.int64) - 1, np.tile(np.arange(len(t)), 4)])
    # Ecken gehoeren zu mehreren Dreiecken: erstes Dreieck der Ecke
    erste = np.zeros(len(v), np.int64) - 1
    for k in range(3):
        idx = t[:, k]
        neu = erste[idx] < 0
        erste[idx[neu]] = np.arange(len(t))[neu]
    tri[:len(v)] = erste
    return pts, tri


def _innen(bvh, ziel_v, pts, nah=0.06, umkreis=0.15):
    """(innen[bool], abstand) je Punkt: Strahl vom Querschnittsmittelpunkt des Ziels nach aussen durch den Punkt.
    Der Mittelpunkt kommt aus den Zielpunkten der Scheibe (|dy| < 3 cm) im Umkreis von 15 cm um den Punkt, nicht aus der ganzen Scheibe
    (Runde 4: beim zweibeinigen Hosennetz lag der Gesamtmittelpunkt zwischen den Beinen, und ein nach vorn schwingendes Bein traf den
    Strahl eines Punktes davor: Fehltreffer). Ein reiner Normalentest an der naechsten Flaeche wurde probiert und verworfen (Fehltreffer ueberall):
    dort, wo Teile dicht aneinander liegen, ist die naechste Flaeche oft die falsche. Der Strahl muss die Flaeche von innen treffen."""
    from mathutils import Vector
    innen = np.zeros(len(pts), bool)
    abst = np.full(len(pts), np.inf)
    for k, p in enumerate(pts):
        r = bvh.find_nearest(Vector(p.tolist()), nah)
        if r[0] is None:
            continue
        abst[k] = r[3]
        sl = ziel_v[np.abs(ziel_v[:, 1] - p[1]) < 0.03]
        if len(sl) == 0:
            continue
        nahe = sl[np.hypot(sl[:, 0] - p[0], sl[:, 2] - p[2]) < umkreis]
        c = (nahe if len(nahe) >= 3 else sl)[:, [0, 2]].mean(axis=0)
        d = np.array([p[0] - c[0], 0.0, p[2] - c[1]])
        n = np.linalg.norm(d)
        if n < 1e-6:
            innen[k] = True
            continue
        d /= n
        h = bvh.ray_cast(Vector(p.tolist()), Vector(d.tolist()), 1.0)
        # innen nur, wenn der Strahl die Flaeche von innen trifft (Rueckseite); ein Treffer von aussen ist ein anderes Stueck Netz davor
        innen[k] = h[0] is not None and float(np.array(h[1]) @ d) > 0.0
    return innen, abst


def _flaeche(v, t):
    """Dreiecke dicht mit Punkten fuellen (Ecken, Kantenmitten, Mitte, Viertelpunkte), damit Netze im Bild als Flaeche erscheinen."""
    a, b, c = v[t[:, 0]], v[t[:, 1]], v[t[:, 2]]
    return np.concatenate([a, b, c, (a + b) / 2, (b + c) / 2, (c + a) / 2, (a + b + c) / 3,
                           (a + (a + b) / 2 + (c + a) / 2) / 3, (b + (a + b) / 2 + (b + c) / 2) / 3, (c + (b + c) / 2 + (c + a) / 2) / 3])


def _treffer_bild(i, v_bew, hits, ziel, pfad, t_bew=None, t_ziel=None, titel=""):
    """Zwei Ansichten um den Trefferort (links von vorn, x-y; rechts von der Seite, z-y), 0,4 m Ausschnitt:
    Ziel dunkelgrau, bewegtes Teil blau, Treffer rot und gross."""
    import bpy
    if not len(hits):
        return
    mitte = (hits.min(axis=0) + hits.max(axis=0)) / 2
    B, H, S = 480, 480, 0.20
    img = np.full((H, 2 * B, 4), 0.95, np.float32)
    img[:, :, 3] = 1.0
    zp = _flaeche(ziel, t_ziel) if t_ziel is not None else ziel
    bp = _flaeche(v_bew, t_bew) if t_bew is not None else v_bew
    for ax, off in ((0, 0), (2, B)):
        for pts, farbe, gr in ((zp, (0.25, 0.25, 0.25, 1), 1), (bp, (0.35, 0.5, 0.95, 1), 1), (hits, (0.95, 0.05, 0.05, 1), 3)):
            u = np.round((pts[:, ax] - mitte[ax]) / S * B / 2 + B / 2).astype(int)
            w = np.round((pts[:, 1] - mitte[1]) / S * H / 2 + H / 2).astype(int)
            for dx in range(-gr + 1, gr):
                for dy in range(-gr + 1, gr):
                    ok = (u + dx >= 0) & (u + dx < B) & (w + dy >= 0) & (w + dy < H)
                    img[(w + dy)[ok], (u + dx)[ok] + off] = farbe
    img[:, B - 1:B + 1] = (0, 0, 0, 1)
    im = bpy.data.images.new("hit", 2 * B, H)
    im.pixels = img.ravel()
    os.makedirs(os.path.dirname(pfad), exist_ok=True)
    im.filepath_raw = pfad
    im.file_format = "PNG"
    im.save()
    bpy.data.images.remove(im)


def pruefe(statisch_v, tris, bewegung, n, bewegt, gegen=None, ausser=(), ruhe=None, ruhe_ausnahme=(), toleranz=0.002, jeden=1,
           bild_ordner="", name="", ringe=2, ausnahme_ab_y=None):
    """statisch_v / tris: {Teil: Ecken / Dreiecke} aus dem glb. bewegung(i): {Teil: Ecken} im Bild i (nur bewegte Teile).
    bewegt: Namen der gepruefte bewegten Teile. ruhe: Bewegung der Ruhelage (zum Bestimmen der Ruhe-Ausnahme).
    Gibt (treffer_liste, bilder_mit_treffer, sekunden) zurueck; treffer_liste = Dicts (bild, teil, gegen, art, anzahl, ort, tiefe_mm)."""
    t0 = time.time()
    alle = set(statisch_v)
    ziele = [z for z in (gegen if gegen else sorted(alle)) if z not in bewegt and z not in ausser]
    erste = bewegung(0)
    wandern = {z for z in ziele if z in erste}
    fest_bvh = {z: _bvh(statisch_v[z], tris[z]) for z in ziele if z not in wandern}
    sp = {b: _stuetzpunkte(statisch_v[b], tris[b]) for b in bewegt}
    ausn = {}                                   # {bewegtes Teil: Menge seiner Dreiecke, die schon in Ruhe treffen}

    def lauf(frame):
        out = []
        pose = {z: frame.get(z, statisch_v[z]) for z in ziele}
        bvhs = {z: (fest_bvh[z] if z in fest_bvh else _bvh(pose[z], tris[z])) for z in ziele}
        for b in bewegt:
            vb = frame[b]
            mb = _bvh(vb, tris[b])
            pts = np.concatenate([vb, (vb[tris[b][:, 0]] + vb[tris[b][:, 1]] + vb[tris[b][:, 2]]) / 3,
                                  (vb[tris[b][:, 0]] + vb[tris[b][:, 1]]) / 2, (vb[tris[b][:, 1]] + vb[tris[b][:, 2]]) / 2,
                                  (vb[tris[b][:, 2]] + vb[tris[b][:, 0]]) / 2])
            tri_von = sp[b][1]
            lo, hi = vb.min(axis=0) - 0.06, vb.max(axis=0) + 0.06
            for z in ziele:
                zv = pose[z]
                if (zv.max(axis=0) < lo).any() or (zv.min(axis=0) > hi).any():
                    continue
                paare = {p[0] for p in mb.overlap(bvhs[z])}
                near = np.nonzero(((pts >= zv.min(axis=0) - 0.06) & (pts <= zv.max(axis=0) + 0.06)).all(axis=1))[0]
                innen, abst = _innen(bvhs[z], zv, pts[near]) if len(near) else (np.zeros(0, bool), np.zeros(0))
                idx_innen = near[innen]
                idx_nah = near[(abst < toleranz) & ~innen]
                arten = (("UEBERLAPP", paare, None), ("INNEN", {int(tri_von[k]) for k in idx_innen if tri_von[k] >= 0}, idx_innen),
                         ("ABSTAND", {int(tri_von[k]) for k in idx_nah if tri_von[k] >= 0}, idx_nah))
                for art, tris_hit, pidx in arten:
                    if b in ausn:
                        tris_hit = tris_hit - ausn[b]
                    if not tris_hit:
                        continue
                    ort_pts = (pts[pidx] if pidx is not None and len(pidx) else vb[tris[b][sorted(tris_hit)].ravel()])
                    ort_pts = ort_pts[[k for k in range(len(ort_pts))]] if pidx is None else ort_pts
                    tiefe = 0.0
                    if art == "INNEN":
                        d = abst[innen]
                        tiefe = float(d[np.isfinite(d)].max()) * 1000 if len(d) else 0.0
                    out.append(dict(teil=b, gegen=z, art=art, anzahl=len(tris_hit), ort=[round(float(x), 3) for x in ort_pts.mean(axis=0)],
                                    tiefe_mm=round(tiefe, 1), tris=tris_hit, punkte=ort_pts, ziel_v=zv, bew_v=vb))
        return out

    # Ruhe-Ausnahme: Treffer im Ruhebild fuer die genannten Ziele samt zwei Ringen Nachbarn
    if ruhe_ausnahme:
        r0 = lauf(ruhe if ruhe is not None else erste)
        for h in r0:
            if "*" in ruhe_ausnahme or h["gegen"] in ruhe_ausnahme:
                t = set(h["tris"])
                for _ in range(ringe):
                    ecken = np.unique(tris[h["teil"]][sorted(t)])
                    t |= set(np.nonzero(np.isin(tris[h["teil"]], ecken).any(axis=1))[0].tolist())
                if ausnahme_ab_y is not None:           # unterhalb dieser Hoehe (Stiefel, Knie) gibt es nie eine Ausnahme
                    vr = (ruhe if ruhe is not None else erste)[h["teil"]]
                    t = {k for k in t if vr[tris[h["teil"]][k]][:, 1].max() >= ausnahme_ab_y}
                ausn.setdefault(h["teil"], set()).update(t)
    if ausn:
        print("DURCHDRINGUNG %s ruhe-ausnahme (Modellbestand, nicht gezaehlt): %s" % (name, {b: len(t) for b, t in ausn.items()}))
    treffer, bilder, geschrieben = [], set(), set()
    for i in range(0, n, jeden):
        for h in lauf(bewegung(i)):
            h["bild"] = i
            treffer.append({k: v for k, v in h.items() if k not in ("punkte", "ziel_v", "bew_v")})
            bilder.add(i)
            sch = (h["teil"], h["gegen"], h["art"])
            if bild_ordner and sch not in geschrieben:
                geschrieben.add(sch)
                _treffer_bild(i, h["bew_v"], h["punkte"], h["ziel_v"], t_bew=tris[h["teil"]], t_ziel=tris[h["gegen"]], pfad=os.path.join(bild_ordner, "%s_%s_%s_%s_bild%d.png" % (
                    name or "treffer", h["teil"], h["gegen"], h["art"].lower(), i)))
    return treffer, sorted(bilder), time.time() - t0


def bericht(treffer, bilder, sek, n, name=""):
    """Gibt die Ergebniszeilen aus und liefert True bei Treffern (rot)."""
    if not treffer:
        print("DURCHDRINGUNG %s bilder=%d treffer=0 (%.1fs) GRUEN" % (name, n, sek))
        return False
    je = {}
    for h in treffer:
        k = (h["teil"], h["gegen"], h["art"])
        e = je.setdefault(k, dict(bilder=0, summe=0, erstes=h["bild"], ort=h["ort"], tiefe=0.0))
        e["bilder"] += 1
        e["summe"] += h["anzahl"]
        e["tiefe"] = max(e["tiefe"], h["tiefe_mm"])
    for (teil, gegen, art), e in sorted(je.items(), key=lambda kv: -kv[1]["summe"])[:24]:
        print("DURCHDRINGUNG %s teil=%s gegen=%s art=%s bilder_mit_treffer=%d dreiecke_summe=%d erstes_bild=%d ort=%s tiefe_mm=%.1f" % (
            name, teil, gegen, art, e["bilder"], e["summe"], e["erstes"], e["ort"], e["tiefe"]))
    print("DURCHDRINGUNG %s bilder=%d mit_treffer=%d (%.1fs) ROT" % (name, n, len(bilder), sek))
    return True


def aus_npz(pfad):
    d = np.load(pfad)
    return {k: d[k].astype(float) for k in d.files}


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("glb")
    ap.add_argument("bewegung")
    ap.add_argument("--bewegt", required=True)
    ap.add_argument("--gegen", default="")
    ap.add_argument("--ausser", default="")
    ap.add_argument("--ruhe-ausnahme", default="")
    ap.add_argument("--ausnahme-ab-y", type=float, default=None)
    ap.add_argument("--toleranz", type=float, default=0.002)
    ap.add_argument("--jeden", type=int, default=1)
    ap.add_argument("--bild", default="")
    a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
    import bpy
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=os.path.abspath(a.glb))
    verts, tris = {}, {}
    for o in bpy.data.objects:
        if o.type != "MESH":
            continue
        nm = o.name.split(".")[0]
        co = np.empty(len(o.data.vertices) * 3)
        o.data.vertices.foreach_get("co", co)
        co = co.reshape(-1, 3)
        verts[nm] = np.stack([co[:, 0], co[:, 2], -co[:, 1]], axis=1)
        tris[nm] = np.array([tuple(p.vertices) for p in o.data.polygons], dtype=np.int64)
    bew = aus_npz(a.bewegung)
    n = min(len(v) for v in bew.values())
    liste = lambda s: tuple(x for x in s.split(",") if x)
    tr, bl, sek = pruefe(verts, tris, lambda i: {k: v[i] for k, v in bew.items()}, n, liste(a.bewegt), gegen=liste(a.gegen) or None,
                         ausser=liste(a.ausser), ruhe_ausnahme=liste(a.ruhe_ausnahme), toleranz=a.toleranz, jeden=a.jeden, ausnahme_ab_y=a.ausnahme_ab_y,
                         bild_ordner=a.bild, name=os.path.basename(a.bewegung))
    rot = bericht(tr, bl, sek, n, os.path.basename(a.bewegung))
    sys.exit(1 if rot else 0)
