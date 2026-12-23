"""Runde 1 (Stand 953769f1, Urteil: Haende und Pistole nachbessern). Angenommen ist ../jaeger_1411.py. Geaendert sind hier nur die
Pfade und die Namen der Ausgabe (jaeger_1411_r1.glb, texturatlas_1411_r1*, beide nicht eingecheckt).

Jaeger, Ueberholung (Issue #1411). Erster Punkt: der Uebergang von Hals zu Kinn. Danach die Schwaechen aus kurzauftrag.md.

Laedt runde-27-mantel-schatten/jaeger27_mantel_schatten.py ohne dessen Hauptaufruf und ersetzt einzelne Teile:
- hals:  Kieferlinie, Kinnunterseite, schmaler Hals (tools/models/hals_bausteine.py). Gesicht ab Mundwinkel unveraendert.
- binde: Tuch mit Knoten um den Hals, an dem das Jabot haengt (Zusatz im Netz jabot_0, kein neuer Netzname).
- stoff: Bemalung von Rumpf, Aermeln, Aufschlaegen, Kragen und Pelerine im Spielatlas: gesetzte Formen statt Schattenflecken.
- ellbogen: Spitze am rechten Ellbogen gerundet.
- weiss: Ruesschen und Jabot: Lagen klar getrennt, Falten als Kanten.

Aufruf:  JAEGER_AUFL=128 blender --background --python jaeger_1411_r1.py     (Umgebung wie Runde 27, dazu:)
  Danach wie in #1134: tools/models/mantel_spiegeln.py <aus.glb> <sp.glb>, dann tools/models/mantel_ausweichen.py -- <sp.glb>
  <fertig.glb>. Das Modell der Runde 1 ist das Ergebnis dieser drei Schritte. JAEGER_AUFL=128,1024 baut die Key-Art-Fassung mit.
  JAEGER_1411=hals,...   nur diese Teile ersetzen ("" = Ausgangsfassung, Vorgabe: alle)
  JAEGER_SCHATTIERUNG=aus   ohne gebackene Schattierung (nur fuers Vergleichsbild, Regel 33)
"""
import math
import os
import subprocess
import sys
import tempfile
import types

import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "tools", "models"))
import gesicht_bausteine as GB  # noqa: E402
import hals_bausteine as HAB  # noqa: E402

TEILE = [t for t in os.environ.get("JAEGER_1411", "hals,binde,stoff,weiss,ellbogen").split(",") if t]
os.environ.setdefault("JAEGER_AUS", os.path.join(HERE, "jaeger_1411_r1.glb"))
os.environ.setdefault("JAEGER_ATLAS", os.path.join(HERE, "texturatlas_1411_r1"))
os.environ.setdefault("JAEGER_UV", os.path.join(tempfile.gettempdir(), "uv_1411_r1.png"))


def load_r27():
    path = os.path.join(HERE, "..", "..", "jaeger-key-art", "runde-27-mantel-schatten", "jaeger27_mantel_schatten.py")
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

# Die Spielpistole ist seit #1358 eine andere. hunter.glb traegt noch die von Commit f6aa6e80; mit der neuen wuerden Hand und
# Pistole in diesem Vergleich mitwandern. Die alte Datei kommt aus der Git-Geschichte.
PISTOLE_STAND = "f6aa6e80"
_IMPORT = J9.pistol_objects


def pistol_objects_alt(wrist, aim):
    ziel = tempfile.mkdtemp(prefix="pistole_")
    os.makedirs(os.path.join(ziel, "assets", "models"))
    daten = subprocess.run(["git", "-C", ROOT, "show", PISTOLE_STAND + ":assets/models/pistol.glb"], check=True,
                           capture_output=True).stdout
    with open(os.path.join(ziel, "assets", "models", "pistol.glb"), "wb") as f:
        f.write(daten)
    alt, J9.ROOT = J9.ROOT, ziel
    try:
        return _IMPORT(wrist, aim)
    finally:
        J9.ROOT = alt


J9.pistol_objects = pistol_objects_alt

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


ELLBOGEN = 3
TAUSCH = {"ellbogen": tausche_ellbogen, "hals": tausche_kopf, "binde": tausche_binde, "stoff": lambda fig: None, "weiss": tausche_weiss}


def erfassen_1411(fig):
    _UVS(fig)
    for t in TEILE:
        TAUSCH[t](fig)
    return _ERFASSEN(fig)


if "hals" in TEILE:
    J12.build_head = build_head_merken
    J18.kopf18 = kopf_1411
J16.erfassen = erfassen_1411
J16.uvs = lambda fig: None

J14.main14()
