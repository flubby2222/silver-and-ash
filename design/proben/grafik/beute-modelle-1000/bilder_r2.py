"""Blaetter der Runde 2 fuer Issue #1000: einzelne Patronen (munition_c/d/e) und Blutphiole (phiole_a/b).

Erzeugt r2_blatt_alle.png, r2_blatt_munition.png, r2_blatt_phiole.png und die Einzelbilder r2_spiel_*.png in
<Ausgabeordner>. Baut auf den Hilfen aus bilder.py auf (Jaeger, Raum, Beschriftung).

Aufruf (Wurzel des Repositorys, TEMP auf einen eigenen Ordner setzen):
    blender --background --python design/proben/grafik/beute-modelle-1000/bilder_r2.py -- <Ausgabeordner absolut>
"""
import math
import os
import sys
import tempfile

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(HERE))))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(ROOT, "tools", "models"))
import bpy  # noqa: E402
from psx import V, G, FOG_COLOR, save_png, camera, build_room, stone_textures, MATS  # noqa: E402
import beute_modelle as bm  # noqa: E402
import bilder as b  # noqa: E402

NEUE = ["munition_c", "munition_d", "munition_e", "phiole_a", "phiole_b"]
BESTAND = ["schluessel_a", "silber_a", "blutphiole"]
ALLE = NEUE + BESTAND
LABEL = {"munition_c": "c: eine Patrone schräg", "munition_d": "d: drei lose Patronen", "munition_e": "e: drei aufgefächert",
         "phiole_a": "a: bauchig, Korken", "phiole_b": "b: schlank, Fassung", "schluessel_a": "Schlüssel A (angenommen)",
         "silber_a": "Silber A (angenommen)", "blutphiole": "alte Phiole (Spiel)"}
KURZ = {"munition_c": "c", "munition_d": "d", "munition_e": "e", "phiole_a": "a", "phiole_b": "b",
        "schluessel_a": "S", "silber_a": "$", "blutphiole": "alt"}


def px_x(x, dist, w=854):
    """Bildspalte eines Punktes bei Weltabstand x (Kamera 70 Grad hoch, Seitenverhaeltnis w : 480)."""
    return w / 2 + x / (dist * math.tan(math.radians(35)) * (w / 480)) * (w / 2)


def main():
    out = sys.argv[sys.argv.index("--") + 1]
    os.makedirs(out, exist_ok=True)
    tmpdir = tempfile.mkdtemp(prefix="beute2_")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    MATS.clear()
    sets = {n: b.make(n, tmpdir) for n in ALLE}
    figure = b.hunter(tmpdir)
    cam = camera()
    room = build_room(stone_textures(tempfile.mkdtemp(prefix="beute2_stein_")))
    lift = lambda n: bm.LIFT[n.split("_")[0]]
    vis = lambda *ns: [o for n in ns for o in sets[n]]

    def hide_all():
        b.place(figure, (50, 0, 50))
        for i, n in enumerate(ALLE):
            b.place(sets[n], (50 + i, 0, 50))

    def closeup(n, view, size=(300, 300)):
        hide_all()
        o = sets[n]
        b.place(o, (0, 0, 0), 0)
        lo, hi = bm.extent(o)
        c = V(0, (hi[1] + lo[1]) / 2, 0)
        d = {"vorn": V(0, .1, 1), "Seite": V(1, .1, 0), "hinten": V(0, .1, -1), "schräg oben": V(.6, .9, .7)}[view]
        return b.render(o, cam, G(c + d.normalized() * max(hi[1] - lo[1], hi[0] - lo[0], hi[2] - lo[2]) * 2.4), G(c), 30,
                        size, "ansicht")

    def ingame(ns, dist, xs, yaw=35, size=(854, 480), eye_y=1.6, tgt_y=0.9):
        hide_all()
        for n, x in zip(ns, xs):
            b.place(sets[n], (x, lift(n), 0), yaw)
        return b.render(vis(*ns) + room, cam, G(V(0, eye_y, dist)), G(V(0, tgt_y, 0)), 70, size, "spiel")

    def lineup(ns, xs, w, h, fov, dist, yaw=25, tgt_y=0.2, figure_at=None):
        hide_all()
        for n, x in zip(ns, xs):
            b.place(sets[n], (x, 0, 0), yaw)
        objs = [o for n in ns for o in sets[n]]
        if figure_at is not None:
            b.place(figure, (figure_at, 0, 0), 0)
            objs += list(figure)
        cx = (min(xs) + max(xs)) / 2 if figure_at is None else (figure_at + max(xs)) / 2
        return b.render(objs, cam, G(V(cx, tgt_y, dist)), G(V(cx, tgt_y, 0)), fov, (w, h), "ansicht"), cx

    def lineup_x(x, cx, dist, fov, w):
        return w / 2 + (x - cx) / (dist * math.tan(math.radians(fov / 2)) * (w / (w / 1.0))) * 0  # nicht benutzt

    def label_row(sheet, ns, xs, cx, dist, fov, w, h, x0, y, names=True, size=16):
        """Beschriftung unter den Stuecken: Spalte aus der Kamera gerechnet (Bild w x h, vertikaler Blick fov)."""
        t = math.tan(math.radians(fov / 2))
        for n, x in zip(ns, xs):
            col = w / 2 + (x - cx) / (dist * t * (w / h)) * (w / 2)
            s = LABEL[n].split(":")[0] if names else KURZ[n]
            b.text(sheet, s, int(x0 + col - 6 * len(s)), y, size, bold=True)

    # ---- Blatt Munition / Phiole: je Variante vier Blickwinkel, dazu Spielansicht ------------------------------------
    views = ("vorn", "Seite", "hinten", "schräg oben")
    tile = 300

    def art_sheet(art, label, ns, ref):
        rows = len(ns)
        H = 60 + rows * (tile + 40) + 40 + 480 + 260 + 20
        sheet = np.zeros((H, 4 * tile + 20, 3)) + FOG_COLOR
        b.text(sheet, f"SILVER & ASH - {label}, Probestück Issue 1000, Runde 2", 10, 8, 28, bold=True)
        for r, n in enumerate(ns):
            y0 = 60 + r * (tile + 40)
            b.text(sheet, f"{LABEL[n]} ({n}): vorn, Seite, hinten, schräg oben (ohne Nebel)", 10, y0, 22, bold=True)
            for k, v in enumerate(views):
                b.blit(sheet, closeup(n, v), 10 + k * tile, y0 + 38)
        y0 = 60 + rows * (tile + 40)
        order = list(ns) + [ref]
        xs = [(-0.3 * (len(order) - 1) / 2 + 0.3 * i) * 1.5 for i in range(len(order))]
        b.text(sheet, "Im Spiel (Augen 1,6 m, 70 Grad, Nebel), links 5 m, rechts 3 m: " +
               ", ".join(KURZ[n] for n in ns) + ", alte Phiole; unten 5 m vergrößert", 10, y0, 20, bold=True)
        s5 = ingame(order, 5.0, xs)
        s3 = ingame(order, 3.0, xs)
        save_png(s5[::-1], os.path.join(out, f"r2_spiel_{art}_5m.png"))
        save_png(s3[::-1], os.path.join(out, f"r2_spiel_{art}_3m.png"))
        b.blit(sheet, s5[::2, ::2], 10, y0 + 38)
        b.blit(sheet, s3[::2, ::2], 20 + 427, y0 + 38)
        crop = s5[150:330, 227:627]
        big = np.repeat(np.repeat(crop, 3, axis=0), 3, axis=1)
        b.blit(sheet, big[:480, :4 * tile], 10, y0 + 38 + 250)
        save_png(sheet[:y0 + 38 + 250 + 480 + 10][::-1], os.path.join(out, f"r2_blatt_{art}.png"))

    art_sheet("munition", "Einzelne Patronen", ["munition_c", "munition_d", "munition_e"], "blutphiole")
    art_sheet("phiole", "Blutphiole", ["phiole_a", "phiole_b"], "blutphiole")

    # ---- Gesamtblatt ---------------------------------------------------------------------------------------------------
    W = 1740
    pos = lambda n: 0.34 * (ALLE.index(n))
    sheet = np.zeros((60 + 440 + 40 + 500 + 40 + 500 + 40 + 330 + 20, W, 3)) + FOG_COLOR
    b.text(sheet, "SILVER & ASH - Beute-Modelle Issue 1000, Runde 2: einzelne Patronen und Blutphiole (Schlüssel A, Silber A gelten)",
           10, 8, 28, bold=True)
    # oben: neue Varianten gross, daneben Bestand
    h = 400
    xs_new = [(-2 + i) * 0.34 for i in range(5)]
    img, cx = lineup(NEUE, xs_new, 1060, h, 17, 3.6, yaw=25, tgt_y=0.17)
    b.text(sheet, "Neue Varianten (Nahaufnahme, ohne Nebel, ohne Schwebehöhe)", 10, 52, 22, bold=True)
    b.blit(sheet, img, 10, 90)
    label_row(sheet, NEUE, xs_new, cx, 3.6, 17, 1060, h, 10, 90 + h + 2, names=False, size=20)
    xs_old = [(-1 + i) * 0.34 for i in range(3)]
    img, cx = lineup(BESTAND, xs_old, 660, h, 17, 3.6, yaw=25, tgt_y=0.17)
    b.text(sheet, "Zum Vergleich: angenommen und alt", 1090, 52, 22, bold=True)
    b.blit(sheet, img, 1070, 90)
    label_row(sheet, BESTAND, xs_old, cx, 3.6, 17, 660, h, 1070, 90 + h + 2, names=False, size=20)
    b.text(sheet, "Beschriftung: c, d, e = Munition | a, b = Phiole | S = Schlüssel A | $ = Silber A | alt = Phiole aus dem Spiel",
           10, 90 + h + 28, 20)
    # Mitte: Massstab neben dem Jaeger | 5 m
    y1 = 90 + h + 62
    xs_sc = [-0.3 + i * 0.36 for i in range(len(ALLE))]
    hh = 480
    img, cx = lineup(ALLE, xs_sc, 860, hh, 24, 5.2, yaw=0, tgt_y=0.95, figure_at=-1.2)
    b.text(sheet, "Maßstab: Jäger 1,8 m neben allen Stücken (ohne Schwebehöhe)", 10, y1, 22, bold=True)
    b.blit(sheet, img, 10, y1 + 40)
    label_row(sheet, ALLE, xs_sc, cx, 5.2, 24, 860, hh, 10, y1 + 40 + hh - 34, names=False, size=18)
    spacing = 0.75
    xs_g = [(i - 3.5) * spacing for i in range(len(ALLE))]
    s5 = ingame(ALLE, 5.0, xs_g)
    s8 = ingame(ALLE, 8.0, xs_g)
    save_png(s5[::-1], os.path.join(out, "r2_spiel_alle_5m.png"))
    save_png(s8[::-1], os.path.join(out, "r2_spiel_alle_8m.png"))
    s5l, s8l = s5.copy(), s8.copy()
    for n, x in zip(ALLE, xs_g):
        b.text(s5l, KURZ[n], int(px_x(x, 5.0) - 5 * len(KURZ[n])), 150, 18, bold=True)
        b.text(s8l, KURZ[n], int(px_x(x, 8.0) - 5 * len(KURZ[n])), 190, 18, bold=True)
    b.text(sheet, "Im Spiel aus 5 m (Augen 1,6 m, 70 Grad, Nebel, Körnung), Reihenfolge wie oben", 880, y1, 22, bold=True)
    b.blit(sheet, s5l, 880, y1 + 40)
    # unten: 8 m | 5-m-Ausschnitt
    y2 = y1 + 40 + 480 + 40
    b.text(sheet, "Im Spiel aus 8 m", 10, y2, 22, bold=True)
    b.blit(sheet, s8l, 10, y2 + 40)
    b.text(sheet, "5 m: Ausschnitt dreifach vergrößert (Pixel unverändert)", 880, y2, 22, bold=True)
    zoom = np.repeat(np.repeat(s5[245:325, 250:535], 3, axis=0), 3, axis=1)
    b.blit(sheet, zoom, 880, y2 + 40)
    zoom2 = np.repeat(np.repeat(s5[245:325, 320:600], 3, axis=0), 3, axis=1)
    save_png(sheet[:y2 + 40 + 480 + 10][::-1], os.path.join(out, "r2_blatt_alle.png"))


main()
