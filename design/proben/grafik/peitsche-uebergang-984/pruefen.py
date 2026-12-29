"""Messwerte und Rundum-Bilder zum Probestueck #984, immer heute (assets/models) gegen neu (dieser Ordner).

Aufruf (Wurzelverzeichnis, TEMP/TMP auf einen Zwischenordner):
    blender --background --python-exit-code 1 --python design/proben/grafik/peitsche-uebergang-984/pruefen.py
Schreibt rundum.png (vier Blickwinkel, heute oben, neu unten, Seil in der Lage der Ruhehaltung im Spiel) und bestand.png (neben
Axt und Keule im selben Massstab) und gibt die Messwerte als Zeilen "MASS ..." aus.
"""
import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import uebergang as u  # noqa: E402

p = u.p
bpy, V, G, Matrix, Vector = p["bpy"], p["V"], p["G"], p["Matrix"], p["Vector"]
MODELS = p["MODELS"]
# Lage von Glied 1 im System des Griffs bei voller Ladung (gemessen wie RUHE_IM_SPIEL, Bild 85 des Lade-Films)
GELADEN = ((0.16197506, -1.0247034, -0.079474635), (0.5782326, 0.024340069, 0.8646524), (-0.8496942, -0.17877284, 0.5732619))


def lade(ordner, name, tag):
    p["OUT"] = p["load"].__globals__["OUT"] = ordner
    return p["load"](name, tag)


def teil(objs, name):
    return next(o for o in objs if o.name.split(".")[0] == name)


def dreh(zeilen):
    """Drehung des Seils um den Drehpunkt am Griffende (Spielachsen -> Blender)."""
    def bild(v):
        s = V(0, 0, 0)
        for x, z in zip(v, zeilen):
            s += V(*z) * x
        return s
    cols = []
    inv = Matrix([G(V(*e)) for e in ((1, 0, 0), (0, 1, 0), (0, 0, 1))]).transposed().inverted()
    for e in ((1, 0, 0), (0, 1, 0), (0, 0, 1)):
        cols.append(G(bild(inv @ Vector(e))))
    r = Matrix(cols).transposed()
    if r.determinant() < 0 or abs(r.determinant()) > 1.2:
        raise SystemExit("Drehung falsch")
    r = r.to_4x4()
    q = G(V(0, 0, p["HANDLE_TOP"] * p["SCALE"]))
    return Matrix.Translation(q) @ r @ Matrix.Translation(-q)


def netz(o):
    o.data.calc_loop_triangles()
    return np.array([o.matrix_world @ v.co for v in o.data.vertices]), len(o.data.loop_triangles)


def messen(name, objs):
    s = p["SCALE"]
    tris = sum(netz(o)[1] for o in objs)
    drehpunkte = [np.array(teil(objs, f"seg{i:02d}").matrix_world.translation) for i in range(1, 15)]
    achse = np.array(G(V(0, 0, 1)))
    griff = netz(teil(objs, "handle"))[0]
    entlang = griff @ achse
    quer = np.linalg.norm(griff - np.outer(entlang, achse), axis=1)
    hals = quer[(entlang > 0.171 * s) & (entlang < 0.205 * s)]
    radien = []
    for i in range(13):
        a, b = drehpunkte[i], drehpunkte[i + 1]
        t = (b - a) / np.linalg.norm(b - a)
        pts = netz(teil(objs, f"seg{i + 1:02d}"))[0] - a
        l = pts @ t
        innen = (l > -0.02 * s) & (l < np.linalg.norm(b - a) + 0.02 * s)
        radien.append(np.linalg.norm(pts - np.outer(l, t), axis=1)[innen].max() / s)
    print(f"MASS {name}: {tris} Dreiecke, Hals bis {hals.max() / s * 1000 if len(hals) else 0:.1f} mm, Glied 1-13 groesster Radius mm "
          + " ".join(f"{r * 1000:.1f}" for r in radien))
    return drehpunkte


def main():
    p["bpy"].ops.wm.read_factory_settings(use_empty=True)
    p["MATS"].clear()
    alt, neu = lade(MODELS, "whip_rest.glb", "alt"), lade(HERE, "whip_rest.glb", "neu")
    alt_s, neu_s = lade(MODELS, "whip_strike.glb", "alts"), lade(HERE, "whip_strike.glb", "neus")
    for n, a, b in (("Ruhe", alt, neu), ("Schlag", alt_s, neu_s)):
        da, db = messen(f"heute {n}", a), messen(f"neu   {n}", b)
        print(f"MASS {n}: groesste Abweichung der 14 Drehpunkte {max(np.linalg.norm(x - y) for x, y in zip(da, db)) * 1000:.4f} mm")

    neigung, seite = math.radians(u.HALS_NEIGUNG), math.radians(u.HALS_SEITE)
    hals = V(math.sin(neigung) * math.cos(seite), math.sin(neigung) * math.sin(seite), math.cos(neigung))
    dirs, _ = p["rest_dirs"](14, *(getattr(u.whip.design_b(p), k) for k in ("turn", "drift")))
    ansatz = V(*(hals.dot(V(*z)) for z in u.RUHE_IM_SPIEL)).normalized()
    for lage, z in (("Ruhe", u.RUHE_IM_SPIEL), ("voll geladen", GELADEN)):
        def im_griff(v):
            return (V(*z[0]) * v.x + V(*z[1]) * v.y + V(*z[2]) * v.z).normalized()
        heute = math.degrees(im_griff(dirs[0]).angle(V(0, 0, 1)))
        jetzt = math.degrees(im_griff(ansatz).angle(hals))
        print(f"MASS Knick am ersten Gelenk, {lage}: heute {heute:.0f} Grad, neu {jetzt:.0f} Grad")

    cam = p["camera"]()
    lage = dreh(u.RUHE_IM_SPIEL)
    held = p["held_matrix"]().to_3x3().to_4x4()
    T, gap, kopf = 400, 8, 26
    blicke = (("vorn", V(0, 0.15, 1)), ("Seite", V(1, 0.15, 0)), ("hinten", V(0, 0.15, -1)), ("schräg oben", V(0.45, 1, 0.55)))
    blatt = np.zeros((2 * (2 * T + kopf + gap), 4 * (T + gap), 3)) + p["FOG_COLOR"]
    for r, (name, objs) in enumerate((("heute", alt), ("neu", neu))):
        for o in objs:
            m = held if o.name.startswith("handle") else held @ lage
            o.matrix_world = m @ p["HOME"][o.name]
        p["bpy"].context.view_layer.update()
        for o in objs:
            p["write_light"](o)
        ziel = held @ G(V(0, 0, 0.205 * p["SCALE"]))
        for c, (wo, v) in enumerate(blicke):
            x, y = c * (T + gap), r * (2 * T + kopf + gap)
            ganz = p["around"](objs, cam, v, 30, (T, T), pad=0.58)
            nah = p["render_tile"](objs, cam, ziel + G(v.normalized()) * 0.75, ziel, 30, (T, T), "ansicht")
            blatt[y + kopf:y + kopf + T, x:x + T] = ganz
            blatt[y + kopf + T:y + kopf + 2 * T, x:x + T] = nah
            p["text"](blatt, f"{name}: {wo}, darunter der Übergang nah", x + 4, y, 16)
    p["save_png"](blatt[::-1], os.path.join(HERE, "rundum.png"))

    # Bestand: Axt, Keule, neue Peitsche im selben Massstab (Seitenansicht, gleiche Kamera)
    stuecke = [("Axt (Spiel)", lade(MODELS, "hunters_axe.glb", "axt"), Matrix.Identity(4)),
               ("Keule (Spiel)", lade(MODELS, "club.glb", "keule"), Matrix.Identity(4)), ("Peitsche neu", neu, lage)]
    reihe = np.zeros((560 + kopf, 3 * (460 + gap), 3)) + p["FOG_COLOR"]
    steh = p["raise_fwd"](90)
    for c, (name, objs, l) in enumerate(stuecke):
        for o in objs:
            m = steh @ l if name.startswith("Peitsche") and not o.name.startswith("handle") else steh
            o.matrix_world = m @ p["HOME"][o.name]
        p["bpy"].context.view_layer.update()
        for o in objs:
            p["write_light"](o)
        mitte, _ = p["extent"](objs)
        reihe[kopf:, c * (460 + gap):c * (460 + gap) + 460] = p["render_tile"](
            objs, cam, mitte + G(V(-0.7, 0.2, 0.7).normalized()) * 1.55, mitte, 26, (460, 560), "ansicht")
        p["text"](reihe, name, c * (460 + gap) + 4, 0, 16)
    p["save_png"](reihe[::-1], os.path.join(HERE, "bestand.png"))


if __name__ == "__main__":
    main()
