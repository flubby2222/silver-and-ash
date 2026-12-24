"""Jaeger, Ueberholung (Issue #1411). Erster Punkt: der Uebergang von Hals zu Kinn. Danach die Schwaechen aus kurzauftrag.md.

Laedt runde-27-mantel-schatten/jaeger27_mantel_schatten.py ohne dessen Hauptaufruf und ersetzt einzelne Teile:
- hals:  Kieferlinie, Kinnunterseite, schmaler Hals (tools/models/hals_bausteine.py). Gesicht ab Mundwinkel unveraendert.
- binde: Tuch mit Knoten um den Hals, an dem das Jabot haengt (Zusatz im Netz jabot_0, kein neuer Netzname).
- stoff: Bemalung von Rumpf, Aermeln, Aufschlaegen, Kragen und Pelerine im Spielatlas: gesetzte Formen statt Schattenflecken.
- ellbogen: Spitze am rechten Ellbogen gerundet.
- weiss: Ruesschen und Jabot: Lagen klar getrennt, Falten als Kanten.
- haende: beide Haende neu (tools/models/schlauchhand.py), die rechte am Griff der Reiterpistole aus assets/models/pistol.glb.

Seit #1447 ist jaeger_1411.glb byte-gleich assets/models/hunter.glb. Neu bauen und vergleichen:
  python tools/models/jaeger_bauen.py <zielordner>
Dieses Skript allein ist nur der erste von drei Schritten (wie in #1134: tools/models/mantel_spiegeln.py <aus.glb> <sp.glb>, dann
tools/models/mantel_ausweichen.py -- <sp.glb> <fertig.glb>):
  JAEGER_AUFL=128 blender --background --python jaeger_1411.py
  Ohne JAEGER_AUS und JAEGER_ATLAS landen Zwischenstand und Atlas im Temp-Ordner (jaeger_1411_roh.glb, texturatlas_1411*);
  die eingecheckten Dateien werden nie ueberschrieben. JAEGER_AUFL=128,1024 baut die Key-Art-Fassung mit.
  Uebrige Umgebung wie Runde 27, dazu die Schalter JAEGER_1411 und JAEGER_SCHATTIERUNG (unten).
  JAEGER_1411=hals,...   nur diese Teile ersetzen ("" = Ausgangsfassung, Vorgabe: alle)
  JAEGER_SCHATTIERUNG=aus   ohne gebackene Schattierung (nur fuers Vergleichsbild, Regel 33)
"""
import math
import os
import sys
import tempfile
import types

import bmesh
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "tools", "models"))
import gesicht_bausteine as GB  # noqa: E402
import hals_bausteine as HAB  # noqa: E402
import schlauchhand as SH  # noqa: E402
import textur_bausteine as TB  # noqa: E402

TEILE = [t for t in os.environ.get("JAEGER_1411", "hals,binde,stoff,weiss,ellbogen,haende").split(",") if t]
os.environ.setdefault("JAEGER_AUS", os.path.join(tempfile.gettempdir(), "jaeger_1411_roh.glb"))
os.environ.setdefault("JAEGER_ATLAS", os.path.join(tempfile.gettempdir(), "texturatlas_1411"))
os.environ.setdefault("JAEGER_UV", os.path.join(tempfile.gettempdir(), "uv_1411.png"))


def load_r27():
    path = os.path.join(HERE, "..", "jaeger-key-art", "runde-27-mantel-schatten", "jaeger27_mantel_schatten.py")
    path = os.path.abspath(path)
    src = open(path, encoding="utf-8").read()
    src = src[:src.rfind("\nJ14.main14()")]
    mod = types.ModuleType("jaeger27")
    mod.__file__ = path
    exec(compile(src, path, "exec"), mod.__dict__)
    return mod


J27 = load_r27()
J26 = J27.J26
J14, J18 = J27.J14, J27.J18
J9, J11, J12, J16 = J14.J9, J14.J11, J14.J12, J18.J16
R = J16.R
G23 = J26.J25.J24.J23.G23

# ---------------------------------------------------------------------------------------------------------------------------
# 1) Hals und Kinn
# ---------------------------------------------------------------------------------------------------------------------------
HALS = HAB.HALS["hager"]


def build_head_1411(var):
    ringe = HAB.kopf_mit_hals(var["rows"], "hager", HALS)
    m = J9.M()
    m.grid(ringe, wrap=True, cap1=True)
    x, _, z = m.v[-1]
    m.v[-1] = (x, J12.HEAD_TOP, z - 0.012)
    for s in (-1, 1):
        J12.ear_mesh(m, s)
    m.v = [tuple(p) for p in J11.head_to_game(np.array(m.v))]
    ob = J9.finish("head", m, J12.SKIN, bright=1.0)
    k = GB.scharfe_kanten(ob, grad=38.0, nur_vorn=False, kopf_lokal=J16.kopf_lokal)
    print("HALS1411 Ecken=%d harte Kanten=%d" % (len(m.v), k))
    return ob


_KOPF = J18.kopf18


PX_ALT = []                                                              # (m je Texel) * Aufloesung des alten Kopfes


def meter_mal_res(ob):
    """Wie TB.backen: Wurzel aus Flaeche im Raum durch Flaeche im Atlas, ohne die Aufloesung."""
    me = ob.data
    me.calc_loop_triangles()
    lay = me.uv_layers.active.data
    raum = auv = 0.0
    for t in me.loop_triangles:
        p = [ob.matrix_world @ me.vertices[i].co for i in t.vertices]
        a, b, c = [lay[i].uv for i in t.loops]
        raum += (p[1] - p[0]).cross(p[2] - p[0]).length * 0.5
        auv += abs((b[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b[1] - a[1])) * 0.5
    return math.sqrt(raum / auv)


def kopf_1411(c, variante):
    # Der Pinsel des Gesichts misst in m je Texel, gemittelt ueber den ganzen Kopf. Mit dem neuen Hals verschoebe sich der
    # Mittelwert, und einzelne Texel an den Augenwinkeln kippten: fuer das Gesicht gilt der Wert des alten Kopfes.
    reihe, v = _KOPF(dict(c, px=PX_ALT[0] / c["res"]), variante)
    return HAB.hals_malen(J16.kopf_lokal(c["G"]), c["px"], J16.gross(c), R["Haut"], reihe, v, HALS)


# Tausch nach dem Packen: Gebaut und in den Atlas gelegt wird zuerst die alte Figur, Punkt fuer Punkt wie bisher. Erst danach
# bekommen einzelne Teile ihr neues Netz. So behaelt jedes unveraenderte Teil seine Texel, und der Vergleich zeigt nur die Form.
_HEAD, _ERFASSEN, _UVS = J12.build_head, J16.erfassen, J16.uvs
_VAR = {}


def build_head_merken(var):
    _VAR["var"] = var
    return _HEAD(var)


def tausche_kopf(fig):
    alt = [o for o in fig if o.name == "head"][0]
    PX_ALT[:] = [meter_mal_res(alt)]
    neu = build_head_1411(_VAR["var"])
    hc = J11.head_to_game(np.zeros((1, 3)))[0]
    f = J11.head_to_game(np.array([(0.0, 0.0, 1.0)]))[0] - hc
    band = tuple(J11.head_to_game(np.array([(0.0, y, 0.0)]))[0][1] for y in (-0.085, 0.045)) + (0.35,)      # wie J16.uvs
    e = HAB.uv_uebertragen(alt, neu, (hc[0], -hc[2], hc[1]), math.atan2(f[0], f[2]), 0.65, band, HALS)
    print("UV1411 groesste Abweichung der Abbildung %.6f" % e)
    alt.data = neu.data
    bpy.data.objects.remove(neu, do_unlink=True)


# ---------------------------------------------------------------------------------------------------------------------------
# 2) Halsbinde
# ---------------------------------------------------------------------------------------------------------------------------
BINDE_FARBE = (0.30, 0.34, 0.42)
BINDE_UV = (5.0, 6.0, 16.0, 5.0)                                         # freie Texel im Spielatlas: x, y, Breite, Hoehe


# Knoten der Halsbinde: deckt die gezackte Oberkante des Jabots, passt zwischen die Kragenenden (x -0.028 bis 0.019)
KNOTEN = (-0.0045, 1.506, 0.071)


def tausche_binde(fig):
    jab = [o for o in fig if o.name == "jabot_0"][0]
    V, F, UV = HAB.halsbinde(HALS)
    K, KF, hell = HAB.halsknoten(KNOTEN, breite=0.0225)
    n, m = len(V), len(F)
    V = np.concatenate([J11.head_to_game(np.array(V)), np.array(K)])
    F = F + [tuple(n + i for i in f) for f in KF]
    me = bpy.data.meshes.new("binde")
    me.from_pydata([(x, -z, y) for x, y, z in V], [], F)
    lay = me.uv_layers.new(name=jab.data.uv_layers.active.name)
    x0, y0, b, h = BINDE_UV
    for p in me.polygons:
        p.use_smooth = p.index < m
        for li in p.loop_indices:
            u, t = UV[me.loops[li].vertex_index] if p.index < m else (0.3, 0.75 if hell[p.index - m] else 0.25)   # Knoten: ein Texel
            lay.data[li].uv = ((x0 + 0.02 + (b - 0.04) * u) / 128.0, (y0 + 0.02 + (h - 0.04) * t) / 128.0)
    mat = jab.data.materials[0].copy()
    mat.name = "binde"
    f = [c ** 2.2 for c in BINDE_FARBE]
    mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (*f, 1.0)
    me.materials.append(mat)
    ob = bpy.data.objects.new("binde", me)
    bpy.context.scene.collection.objects.link(ob)
    bpy.ops.object.select_all(action="DESELECT")
    ob.select_set(True)
    jab.select_set(True)
    bpy.context.view_layer.objects.active = jab
    bpy.ops.object.join()
    print("BINDE1411 Dreiecke %d" % sum(len(f) - 2 for f in F))


def binde_malen(c):
    """Fuenf Texel hoch: oben hell, unten im Schatten des Kragens. Nach hinten unter dem Haar dunkler."""
    L = J16.kopf_lokal(c["G"])
    t = (L[:, 1] - (-0.186)) / 0.040
    w = HAB.winkel(L)
    v = np.where((t > 0.42) & (w < 100), 2.0, 1.0)
    v = np.where(w > 125, 0.0, v)
    return np.full(len(L), R["Weiss"]), v


_ART = J16.art_von
if "binde" in TEILE:
    J16.art_von = lambda name, col: "binde" if name == "jabot_0" and max(col) < 160 else _ART(name, col)
    J18.MAL["binde"] = binde_malen


# ---------------------------------------------------------------------------------------------------------------------------
# 3) Stoff und Weisszeug im Spielatlas. Ein Texel ist hier 4 cm gross: Eine Verdeckung, die auf Stufen gerundet wird, gibt
#    Flecken wie auf einem Tarnanzug. Statt dessen gesetzte Formen: Grundton, Kante, Naht, Achsel, unter dem Guertel.
# ---------------------------------------------------------------------------------------------------------------------------
_SCH27 = J18.schattierung
OBERTEIL = ("body", "arm_r", "arm_l", "collar", "cuff_1", "cuff_-1", "pelerine")


def _setze(v, wo, wert):
    return np.where(wo, wert, v)


def stoff_rumpf(c, w):
    G, N = c["G"], c["N"]
    ax, y, z = np.abs(G[:, 0]), G[:, 1], G[:, 2]
    v = np.full(len(G), 2.0)
    v = _setze(v, (N[:, 1] > 0.62), 3.0)                                   # Schulter oben
    v = _setze(v, (z < -0.03) & (ax < 0.020) & (y < 1.40), 1.0)            # Rueckennaht
    v = _setze(v, (z < -0.03) & (y > 1.385) & (y < 1.425), 1.0)            # Schatten unter der Passe
    for a, *_ in G23["arme"]:
        d = np.linalg.norm(G - np.asarray(a["achsel"]), axis=1)
        v = _setze(v, d < 0.085, 1.0)
        v = _setze(v, d < 0.045, 0.0)
    v = _setze(v, (y > 1.485) & (ax < 0.085), 1.0)                         # unter dem Kragen
    return _setze(v, y < c["belt_y"] + 0.095, 1.0)                         # Schatten ueber dem Guertel


def stoff_arm(c, w):
    G, N = c["G"], c["N"]
    a, seite = [(a, s) for a, s, _, nm in G23["arme"] if nm == c["name"]][0]
    L = np.array((0.55 * seite, 0.75, 0.35))
    u = N @ (L / np.linalg.norm(L))
    v = np.where(u > 0.72, 3.0, np.where(u > -0.72, 2.0, 1.0))
    d = np.linalg.norm(G - np.asarray(a["achsel"]), axis=1)
    v = _setze(v, d < 0.075, 1.0)
    v = _setze(v, d < 0.040, 0.0)
    return v


def stoff_klein(c, w):
    """Kragen, Aufschlaege, Pelerine: Grundton, helle Kante, innen dunkel."""
    v = np.full(len(c["G"]), 2.0)
    if c["name"] == "pelerine":
        v = _setze(v, c["N"][:, 1] > 0.72, 3.0)
        v = _setze(v, w[:, 0] > 0.55, 1.0)
        d = np.min(np.linalg.norm(c["G"][:, None, :] - J18.GLOBAL["pelerine_saum"][None], axis=-1), axis=1)
        return _setze(v, d < 1.0 * c["px"], 3.0)
    v = _setze(v, c["dk"] < 0.6 * c["px"], 3.0)
    v = _setze(v, w[:, 0] > 0.45, 1.0)
    return _setze(v, w[:, 0] > 0.75, 0.0)


def weste_1411(c, v):
    y = c["G"][:, 1]
    return np.where((y > 1.36) | (y < c["belt_y"] + 0.095), 3.0, 5.0)


def schattierung_1411(c, reihe, v, w):
    if "binde" in set(np.asarray(c["arten"]).ravel()):                     # schon fertig gesetzt (Zusatz im Netz jabot_0)
        b = np.asarray(c["arten"]) == "binde"
        return np.where(b, v, _SCH27(c, reihe, v, w))
    if c["name"] == "head" and "hals" in TEILE:     # Lichtkanten gaben auf dem Kehlkopf helle Flecken
        L = J16.kopf_lokal(c["G"])
        out = _SCH27(c, reihe, v, w)
        return np.where(L[:, 1] < HAB.linie(HAB.winkel(L), HALS) - 0.0003, np.minimum(np.minimum(out, v), 1.0), out)
    if J16.gross(c) or "stoff" not in TEILE or c["name"] not in OBERTEIL:
        return _SCH27(c, reihe, v, w)
    out = _SCH27(c, reihe, v, w)
    f = {"body": stoff_rumpf, "arm_r": stoff_arm, "arm_l": stoff_arm}.get(c["name"], stoff_klein)
    out = np.where(reihe == R["Stoff"], f(c, w), out)
    if c["name"] == "body":
        out = np.where(c["arten"] == "weste", weste_1411(c, out), out)
    return out


J18.schattierung = schattierung_1411 if os.environ.get("JAEGER_SCHATTIERUNG", "an") == "an" else lambda c, reihe, v, w: v
_WEISS = J16.weiss


def weiss_1411(c):
    if J16.gross(c) or "weiss" not in TEILE:
        return _WEISS(c)
    G, name = c["G"], c["name"]
    if name.startswith("ruffle_"):                                         # aeussere Lage hell, innere eine Stufe tiefer
        v = np.full(len(G), 2.0 if name.endswith("_1") else 1.0)
    else:
        v = np.where(G[:, 1] < c["info"]["V"][:, 1].min() + 0.032, 1.0, 2.0)
        if name != "jabot_2":
            v = v - 1.0
    return np.full(len(G), R["Weiss"]), v


J16.weiss = weiss_1411


def tausche_weiss(fig):
    """Falten als Kanten: ohne geglaettete Normalen zeigt der Zickzack, was im Atlas (2,5 bis 6 cm je Texel) nicht Platz hat."""
    for o in fig:
        if o.name.startswith(("ruffle_", "jabot_")):
            for p in o.data.polygons:
                p.use_smooth = p.use_smooth and o.data.materials[p.material_index].name.startswith("binde")


def tausche_ellbogen(fig):
    """Rechter Aermel: Die Spitze am Ellbogen wird zur Rundung (Mittel mit den Nachbarn), gleiche Ecken, gleiche UVs."""
    ob = [o for o in fig if o.name == "arm_r"][0]
    G = J18.spiel_ecken(ob)
    el = np.asarray(J11.POSE["el_r"], float)
    nb = [set() for _ in G]
    for e in ob.data.edges:
        i, j = e.vertices
        nb[i].add(j)
        nb[j].add(i)
    d = np.linalg.norm(G - el, axis=1)
    g = np.exp(-0.5 * (d / 0.050) ** 2)[:, None]
    alt = G.copy()
    for _ in range(ELLBOGEN):
        M = np.array([G[list(n)].mean(0) if n else G[i] for i, n in enumerate(nb)])
        G = G + 0.5 * g * (M - G)
    G = G + 0.06 * g * (G - el)                                            # etwas Weite zurueckgeben, das Mitteln zieht zusammen
    J18.ecken_setzen(ob, G)
    print("ELLBOGEN1411 Ecken %d, bewegt bis %.1f mm" % ((d < 0.07).sum(), 1000 * np.linalg.norm(G - alt, axis=1).max()))


# ---------------------------------------------------------------------------------------------------------------------------
# 4) Haende. Ein Texel waere auf der Hand 2 cm gross. Statt dessen bekommt jede Flaeche eine von fuenf Stufen des
#    Handschuhleders; die Stufen liegen in freien Feldern des Atlas.
# ---------------------------------------------------------------------------------------------------------------------------
LEDER = [(38, 34, 40), (45, 40, 47), (52, 46, 54), (61, 52, 56), (71, 61, 66)]      # Farben, die schon im Atlas stehen
LEDER_FELD = []                                          # linke untere Ecke je Stufe, siehe lederfelder()
HAND_LICHT = {"hand_r": (0.35, 0.85, 0.35), "hand_l": (-0.55, 0.75, 0.35)}


def _hand_setzen(ob, netz, P, baum):
    """Neues Netz in das alte Objekt, Aussenseite pruefen, Stufe je Flaeche als UV auf ein Lederfeld."""
    me = bpy.data.meshes.new(ob.name)
    me.from_pydata([(x, -z, y) for x, y, z in P], [], netz["f"])
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    me.update()
    lay = me.uv_layers.new(name=ob.data.uv_layers.active.name)
    me.materials.append(ob.data.materials[0])
    N = np.array([(p.normal.x, p.normal.z, -p.normal.y) for p in me.polygons])
    if os.environ.get("JAEGER_SCHATTIERUNG", "an") == "an":
        halb, ao = TB._halbkugel(40), []
        for p in me.polygons:
            n = np.array(p.normal)
            t = SH._n(np.cross(n, (1.0, 0, 0) if abs(n[0]) < 0.9 else (0, 1.0, 0)))
            b = np.cross(n, t)
            o = p.center + p.normal * 0.0015
            tr = [baum(ob, me).ray_cast(o, Vector(h[0] * t + h[1] * b + h[2] * n), AO_WEITE)[3] for h in halb]
            ao.append(np.mean([0.0 if d is None else 1 - d / AO_WEITE for d in tr]))
        st = SH.stufen(netz, P, np.array(ao), N, HAND_LICHT[ob.name])
    else:
        st = np.full(len(N), 2)
    for p in me.polygons:
        x, y = LEDER_FELD[st[p.index]]
        p.use_smooth = GLATT
        for k, li in enumerate(p.loop_indices):
            a = 2 * math.pi * k / len(p.loop_indices)
            lay.data[li].uv = ((x + 1.5 + 0.9 * math.cos(a)) / 128.0, (y + 1.5 + 0.9 * math.sin(a)) / 128.0)
    ob.data = me
    print("HAENDE1411 %s Dreiecke %d, Stufen %s" % (ob.name, sum(len(f) - 2 for f in netz["f"]), np.bincount(st, minlength=5).tolist()))


GLATT = True
AO_WEITE = 0.032
HAND_L_ABGESPREIZT = 8.0                                 # Grad vom Koerper weg: sonst stecken die Fingerspitzen im Mantelschoss
HAND_L_TIEFER = 0.022                                    # entlang des Unterarms: der Handruecken schaut unter den Rueschen hervor


def tausche_haende(fig):
    pm = J18.GLOBAL["pistolen_karte"]
    alle = list(bpy.data.objects)
    pist = [o for o in alle if o.type == "MESH" and o.name in J16.PISTOLE]
    ob = {o.name: o for o in fig if o.name in ("hand_r", "hand_l")}

    def in_pistole(p):                                   # Spielwelt -> Achsen der pistol.glb
        q = (np.array((p[0], -p[2], p[1])) - pm.Wb) @ pm.R + pm.WL
        return np.array((q[0], q[2], -q[1]))
    cache = {}

    def baum(o, me):
        """Strahlenbaum aus der neuen Hand, der Pistole und den Ruesschen."""
        if o.name not in cache:
            V, F = [tuple(v.co) for v in me.vertices], [tuple(p.vertices) for p in me.polygons]
            for x in pist + [f for f in fig if f.name.startswith("ruffle_")]:
                n = len(V)
                V += [tuple(x.matrix_world @ v.co) for v in x.data.vertices]
                F += [tuple(n + i for i in p.vertices) for p in x.data.polygons]
            cache[o.name] = BVHTree.FromPolygons(V, F)
        return cache[o.name]
    # rechts: im Rahmen der Pistole gebaut, vor den Griff geschoben
    netz = SH.pistolenhand(in_pistole(np.asarray(J11.POSE["wr_r"])), in_pistole(np.asarray(J11.POSE["el_r"])))
    P = pm(np.stack([netz["v"][:, 0], -netz["v"][:, 2], netz["v"][:, 1]], -1))
    abstand = J26.J25.J24.J23.J22.J21.HB.abstand_aus_objekten(pist)
    unten = pm(np.array([(0.0, 0.0, -1.0)]))[0] - pm(np.array([(0.0, 0.0, 0.0)]))[0]        # der Mittelfinger weicht unter den Buegel aus
    Q = SH.entschneiden(netz, SH.freischieben(netz, P, abstand), pist, {"fittings": unten})
    d = abstand(Q)
    print("HAENDE1411 rechts verschoben bis %.1f mm, kleinster Abstand %.2f mm" % (1000 * np.linalg.norm(Q - P, axis=1).max(), 1000 * d.min()))
    for t in ("Daumen", "Zeige", "Mittel", "Ring", "Klein", "Hand", "Ballen"):
        i = sorted({e for f, n in zip(netz["f"], netz["teil"]) if n == t for e in f})
        print("  %-7s naechster Punkt %.1f mm" % (t, 1000 * d[i].min()))
    _hand_setzen(ob["hand_r"], netz, Q, baum)
    # links: Rahmen der alten Hand
    netz = SH.haengende_hand()
    F, w = J11.free_hand_frame(), math.radians(HAND_L_ABGESPREIZT)
    F = np.stack([F[:, 0], F[:, 1] * math.cos(w) - F[:, 2] * math.sin(w), F[:, 2] * math.cos(w) + F[:, 1] * math.sin(w)], -1)
    _hand_setzen(ob["hand_l"], netz, (netz["v"] + (0, HAND_L_TIEFER, 0)) @ F.T + J11.WR_L, baum)


_MALEN = J16.malen


def malen_1411(fig, info, res):
    rgb = _MALEN(fig, info, res)
    if "haende" in TEILE:
        s = res // 128
        for (x, y), farbe in zip(LEDER_FELD, LEDER):
            rgb[y * s:(y + 3) * s, x * s:(x + 3) * s] = farbe
    return rgb


J16.malen = malen_1411
ELLBOGEN = 3
TAUSCH = {"ellbogen": tausche_ellbogen, "hals": tausche_kopf, "binde": tausche_binde, "stoff": lambda fig: None, "weiss": tausche_weiss,
          "haende": tausche_haende}


# Atlaslage der angenommenen Runde 1. Das Packen haengt von der Form der alten Pistolenhand ab und die von der Pistole: Mit der
# Reiterpistole laegen alle Inseln anders, und die angenommene Kleidung bekaeme neue Texel.
LAGE = np.load(os.path.join(HERE, "atlas_lage.npz"))


def lage_setzen(fig):
    for o in fig:
        if o.name in LAGE.files:
            o.data.uv_layers.active.data.foreach_set("uv", LAGE[o.name])


def lederfelder(fig):
    """Freie Felder von 3 x 3 Texeln fuer die Stufen des Handschuhleders (kein Dreieck eines anderen Teils beruehrt sie)."""
    voll = np.zeros((130, 130), bool)
    voll[0], voll[-1], voll[:, 0], voll[:, -1] = True, True, True, True
    for o in fig:
        if o.name.startswith("hand_"):
            continue
        o.data.calc_loop_triangles()
        uv = np.array([l.uv[:] for l in o.data.uv_layers.active.data]) * 128
        for t in o.data.loop_triangles:
            q = uv[list(t.loops)]
            lo, hi = np.floor(q.min(0)).astype(int), np.ceil(q.max(0)).astype(int)
            if (q[1] - q[0])[0] * (q[2] - q[0])[1] - (q[1] - q[0])[1] * (q[2] - q[0])[0] < 0:
                q = q[::-1]
            for y in range(max(lo[1], 0), min(hi[1], 128)):
                for x in range(max(lo[0], 0), min(hi[0], 128)):
                    e = np.roll(q, -1, 0) - q
                    c = np.array((x + 0.5, y + 0.5)) - q
                    if np.all(e[:, 0] * c[:, 1] - e[:, 1] * c[:, 0] >= -0.75 * np.linalg.norm(e, axis=1)):
                        voll[y + 1, x + 1] = True
    felder = []
    for y in range(128, 2, -1):
        for x in range(1, 127):
            if len(felder) < len(LEDER) and not voll[y - 2:y + 1, x:x + 3].any():
                felder.append((x - 1, y - 3))
                voll[y - 2:y + 1, x:x + 3] = True
    assert len(felder) == len(LEDER), "kein freier Platz im Atlas"
    return felder


def erfassen_1411(fig):
    _UVS(fig)
    lage_setzen(fig)
    LEDER_FELD[:] = lederfelder(fig)
    print("LEDER1411 Felder", LEDER_FELD)
    for t in TEILE:
        TAUSCH[t](fig)
    return _ERFASSEN(fig)


if "hals" in TEILE:
    J12.build_head = build_head_merken
    J18.kopf18 = kopf_1411
J16.erfassen = erfassen_1411
J16.uvs = lambda fig: None

J14.main14()
