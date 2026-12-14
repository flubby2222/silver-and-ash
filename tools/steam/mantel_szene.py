"""Mantel-Bewegung in der Key-Art-Szene rendern (Issue #937, Runde 9s): baut die Szene aus key-art-9/szene.py unveraendert auf, setzt
je Bild die Mantelecken aus tools/steam/mantel_wind.py ein und schreibt nur die Aenderung gegen die Ruhelage (Delta) des fertig
nachbearbeiteten Bildes. Das Standbild der Runde bleibt so Bild fuer Bild erhalten; funkenflug.py legt das Delta mit --delta darauf.

Aufruf (Argumente nach -- gehen an szene.py, die eigenen kommen als Umgebungsvariablen):
  MANTEL_NPY=<mantel_funkenwind.npy> MANTEL_RUHE=<mantel_ruhe.npy> MANTEL_AUS=<ordner> [MANTEL_BILDER=0:360] [MANTEL_RAND=0.12] \
  blender --background --python tools/steam/mantel_szene.py -- --szene <key-art-9/szene.py> --variante n9qh --ansichten kopf \
      --breite 1920 --samples 40 --aus <tmp> --jaeger <hunter.glb> --schloss <schloss.glb>
  (--szene wird hier herausgenommen, alles andere liest szene.py selbst.)

Ablauf je Ansicht: (1) einmal voll rendern (alle Durchgaenge in den Zwischenspeicher), (2) Ruhelage nur im Mantelfenster neu rendern
und nachbearbeiten = Bezug, (3) je Bild Mantel setzen, Schoenbild, Entfernung, Jaeger- und Pfuetzenmaske nur im Fenster rendern (der
Rest kommt aus dem Zwischenspeicher, der Mantel beruehrt ihn nicht), die volle Nachbearbeitung von szene.py rechnen und
(Bild - Bezug) im Fenster plus Rand fuer das Bluehen als float16 ablegen.
Ausgabe <MANTEL_AUS>/<ansicht>/: meta.json (Fenster in Bildpunkten dieser Breite), f000.npy ..., bezug.png (nachbearbeitete Ruhelage).
Das Fenster ergibt sich aus der Projektion aller Mantelstaende ins Bild plus MANTEL_RAND (Anteil der Breite) seitlich, bis zum
unteren Bildrand. Die Eckenfolge wird gegen MANTEL_RUHE geprueft (gleiche Datei, gleiche Reihenfolge, sonst Abbruch).
"""
import json
import math
import os
import sys
import time

import numpy as np

import bpy
from bpy_extras.object_utils import world_to_camera_view
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
i = argv.index("--szene")
SZENE = os.path.abspath(argv[i + 1])
del argv[i:i + 2]
sys.argv = sys.argv[:sys.argv.index("--") + 1] + argv
sys.path.insert(0, os.path.dirname(SZENE))
import szene  # noqa: E402

NPY = np.load(os.environ["MANTEL_NPY"]).astype(np.float64)
RUHE = np.load(os.environ["MANTEL_RUHE"]).astype(np.float64)
AUS = os.environ["MANTEL_AUS"]
RAND = float(os.environ.get("MANTEL_RAND", "0.12"))
b = os.environ.get("MANTEL_BILDER", "0:%d" % len(NPY)).split(":")
BILDER = list(range(int(b[0]), int(b[1]), int(b[2]) if len(b) > 2 else 1))
BLUEHEN = 48                                  # Rand (Bildpunkte) um das Fenster, in dem sich das Bluehen noch aendert
FENSTER_NAMEN = ("beauty", "dist", "hunter", "pfuetze")

orig_rta = szene.render_to_array
orig_save = szene.bh.save_png
orig_render_ansicht = szene.render_ansicht
ZUSTAND = dict(modus="voll", cache={}, fenster=None, bild=None)


def spiel_nach_lokal(v):
    """Spielachsen -> Netzkoordinaten in szene.py (Blender (x, -z, y), danach rot_z(180) wie beim Import)."""
    return np.stack([-v[:, 0], v[:, 2], v[:, 1]], axis=1)


def lokal_nach_spiel(c):
    return np.stack([-c[:, 0], c[:, 2], c[:, 1]], axis=1)


def rta(path, W, H):
    name = os.path.splitext(os.path.basename(path))[0]
    if ZUSTAND["modus"] == "voll":
        arr = orig_rta(path, W, H)
        ZUSTAND["cache"][name] = arr
        return arr
    if name not in FENSTER_NAMEN:
        return ZUSTAND["cache"][name]
    x0, y0, x1, y1 = ZUSTAND["fenster"]
    r = bpy.context.scene.render
    r.use_border, r.use_crop_to_border = True, True
    # Blender zaehlt von unten und schneidet Anteil*Breite ab (626.0 wird 625.999 -> 625): Kanten um 1/4 Bildpunkt verschieben
    q = lambda v, n: min(1.0, (v + 0.25) / n)
    r.border_min_x, r.border_max_x = q(x0, W), q(x1, W)
    r.border_min_y, r.border_max_y = q(H - y1, H), q(H - y0, H)
    r.filepath = path
    bpy.ops.render.render(write_still=True)
    img = bpy.data.images.load(path, check_existing=False)
    w, h = img.size
    teil = np.array(img.pixels[:], np.float32).reshape(h, w, 4)[::-1]
    bpy.data.images.remove(img)
    r.use_border = False
    if (h, w) != (y1 - y0, x1 - x0):
        raise SystemExit("Fenstergroesse %dx%d statt %dx%d" % (w, h, x1 - x0, y1 - y0))
    full = ZUSTAND["cache"][name].copy()
    full[y0:y1, x0:x1] = teil
    return full


def save(arr, path):
    if os.path.basename(path).startswith("key-art-"):
        ZUSTAND["bild"] = np.asarray(arr, np.float32).copy()
        if ZUSTAND["modus"] == "bezug":
            orig_save(arr, path)
        return
    if ZUSTAND["modus"] == "voll":
        orig_save(arr, path)


def fenster_bestimmen(scene, cam, gruppe, Wpx, Hpx):
    """Pixelfenster (x0, y0, x1, y1) um alle projizierten Mantelstaende, seitlich RAND * Breite, unten bis zum Bildrand."""
    mw = np.array(gruppe.matrix_world)
    xs, ys = [], []
    for k in list(range(0, len(NPY), 6)) + [None]:
        v = spiel_nach_lokal(RUHE if k is None else NPY[k])
        w = (mw[:3, :3] @ v.T).T + mw[:3, 3]
        for p in w[::7]:
            c = world_to_camera_view(scene, cam, Vector(p.tolist()))
            xs.append(c.x * Wpx)
            ys.append((1.0 - c.y) * Hpx)
    m = RAND * Wpx
    x0 = max(0, int(math.floor(min(xs) - m)))
    x1 = min(Wpx, int(math.ceil(max(xs) + m)))
    y0 = max(0, int(math.floor(min(ys) - 0.5 * m)))
    return x0 // 2 * 2, y0 // 2 * 2, min(Wpx, (x1 + 1) // 2 * 2), Hpx


def mein_render_ansicht(scene, cam, P, ansicht, Wpx, Hpx, tmp, out_dir, *rest, **kw):
    body = rest[2]
    teile = {o.name.split(".")[0]: o for o in body}
    cl, cr = teile["coat_l"], teile["coat_r"]
    gruppe = cl.parent
    nl = len(cl.data.vertices)
    if nl + len(cr.data.vertices) != RUHE.shape[0]:
        raise SystemExit("Eckenzahl des Mantels passt nicht: %d + %d gegen %d" % (nl, len(cr.data.vertices), RUHE.shape[0]))
    co = np.empty((RUHE.shape[0], 3))
    tmpc = np.empty(nl * 3)
    cl.data.vertices.foreach_get("co", tmpc)
    co[:nl] = tmpc.reshape(-1, 3)
    tmpc = np.empty(len(cr.data.vertices) * 3)
    cr.data.vertices.foreach_get("co", tmpc)
    co[nl:] = tmpc.reshape(-1, 3)
    abw = float(np.abs(lokal_nach_spiel(co) - RUHE).max())
    print("MANTEL Eckenfolge: groesste Abweichung Szene gegen Ruhelage %.6f m" % abw, flush=True)
    if abw > 1e-4:
        raise SystemExit("Mantel der Szene passt nicht zur Ruhelage der Simulation")

    def setzen(v):
        lv = spiel_nach_lokal(v).astype(np.float32)
        cl.data.vertices.foreach_set("co", lv[:nl].ravel())
        cr.data.vertices.foreach_set("co", lv[nl:].ravel())
        cl.data.update()
        cr.data.update()
        bpy.context.view_layer.update()

    ordner = os.path.join(AUS, ansicht)
    os.makedirs(ordner, exist_ok=True)
    scene.render.use_persistent_data = True
    t0 = time.time()
    ZUSTAND["modus"] = "voll"
    orig_render_ansicht(scene, cam, P, ansicht, Wpx, Hpx, tmp, out_dir, *rest, **kw)
    print("MANTEL voll gerendert in %.0f s" % (time.time() - t0), flush=True)
    x0, y0, x1, y1 = fenster_bestimmen(scene, cam, gruppe, Wpx, Hpx)
    ZUSTAND["fenster"] = (x0, y0, x1, y1)
    bx0, by0 = max(0, x0 - BLUEHEN), max(0, y0 - BLUEHEN)
    bx1, by1 = min(Wpx, x1 + BLUEHEN), Hpx
    meta = dict(ansicht=ansicht, breite=Wpx, hoehe=Hpx, fenster=[x0, y0, x1, y1], delta=[bx0, by0, bx1, by1], bilder=BILDER,
                bilder_gesamt=len(NPY), npy=os.environ["MANTEL_NPY"])
    with open(os.path.join(ordner, "meta.json"), "w", encoding="utf-8") as f:
        json.dump(meta, f, indent=1)
    print("MANTEL Fenster", meta["fenster"], "Delta", meta["delta"], flush=True)

    ZUSTAND["modus"] = "bezug"
    t0 = time.time()
    orig_render_ansicht(scene, cam, P, ansicht, Wpx, Hpx, tmp, ordner, *rest, **kw)
    os.replace(os.path.join(ordner, "key-art-%s.png" % ansicht), os.path.join(ordner, "bezug.png"))
    bezug = ZUSTAND["bild"][by0:by1, bx0:bx1].copy()
    print("MANTEL Bezug in %.0f s" % (time.time() - t0), flush=True)
    ZUSTAND["modus"] = "bild"
    tmp_aus = os.path.join(tmp, "mantel_bilder")
    os.makedirs(tmp_aus, exist_ok=True)
    for k in BILDER:
        pfad = os.path.join(ordner, "f%03d.npy" % k)
        if os.path.exists(pfad):
            continue
        t0 = time.time()
        setzen(NPY[k])
        orig_render_ansicht(scene, cam, P, ansicht, Wpx, Hpx, tmp, tmp_aus, *rest, **kw)
        d = ZUSTAND["bild"][by0:by1, bx0:bx1] - bezug
        np.save(pfad, d.astype(np.float16))
        print("MANTEL Bild %d: %.1f s, Delta max %.1f" % (k, time.time() - t0, float(np.abs(d).max())), flush=True)
    setzen(RUHE)
    print("MANTEL_SZENE_FERTIG", ansicht, flush=True)


szene.render_to_array = rta
szene.bh.save_png = save
szene.render_ansicht = mein_render_ansicht
szene.main()
