"""Messbild der Ich-Sicht ohne Render: Nahkampfwaffe samt Aermel in den Haltungen aus Core rechnen, in einen eigenen
Tiefenpuffer (854 x 480) zeichnen und je Phase messen (Issue #1379, vorher zweimal als Wegwerf-Skript gebaut).

  blender -b -t 2 --factory-startup --python tools/models/messbild.py -- --art club|whip [--gehalten]
      [--kopf-ab M] [--ende-bis M] [--hand-uv u0,v0,u1,v1] name=heute name=<ordner> ...

name=heute     Aermel assets/models/club_hand.glb und Waffe wie im Spiel.
name=<ordner>  <art>_faust.glb (arm_cuff mit Faust, arm_forearm) und haltung_<art>.json; liegt dort auch die
              Waffendatei (Probe-Variante, gleicher Name), gilt sie statt der aus assets/models.
               (ruhe_versatz_waffenraum, pivot): Manschette und Faust starr an der Waffe, Unterarm zur Schulter.
--gehalten     die Ruhebiegung bleibt im Schlag stehen (Vorschlag, nicht der Stand in Core).

Je Phase (Zeile MESSBILD): sichtbare Bildpunkte von Waffenkopf (Achse ab --kopf-ab, Waffenraum nach Massstab) und
Griffende (unter --ende-bis); kreuz_px = Abstand des naechsten gezeichneten Punkts zur Bildmitte; hand_px und
hand_im_bild (Anteil des sichtbaren Handschuhs, der im Bild liegt, 1 = nichts abgeschnitten; vom Aermel Verdecktes
zaehlt nicht) mit hand_y; Handschuh = Dreiecke der Manschette im Texturfeld --hand-uv. reich_waffe_m / reich_aermel_m wie tests/.../DrawnHands.cs: alles auf 0,5
verkleinert, Waffe mit allen Ecken, Aermel nur so weit er im Bild ist (an Nah-Ebene und Bildraendern gekappt).
Von der Peitsche wird nur der Griff gerechnet (die Schnur misst Core beim Schlag auch nicht).
"""
import argparse
import json
import math
import os
import sys

import bpy
import numpy as np

HIER = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HIER, "..", ".."))
sys.path.insert(0, HIER)
import nahkampf_haltung as NH  # noqa: E402

BREITE, HOEHE = 854, 480
HH = math.tan(math.radians(35))
HB = HH * BREITE / HOEHE
FP = HOEHE / 2 / HH
RAND, NAH, VERKLEINERT = 0.02, 0.005, 0.5        # WeaponPoseTests.EdgeMargin, WeaponPose.NearPlane, ShrinkTowardsEye
WAFFE = {"club": ("club.glb", None, 0.112, -0.050), "whip": ("whip_rest.glb", "handle", 0.15, -0.040)}


def netz(ob):
    """Objekt aus einer GLB: (Ecken in Datei-Achsen, Dreiecke, UV je Dreiecksecke)."""
    me = ob.data
    me.calc_loop_triangles()
    W = np.array(ob.matrix_world)
    v = np.array([p.co[:] for p in me.vertices])
    v = v @ W[:3, :3].T + W[:3, 3]
    V = np.stack([v[:, 0], v[:, 2], -v[:, 1]], 1)
    T = np.array([t.vertices[:] for t in me.loop_triangles])
    uv = me.uv_layers.active.data
    U = np.array([[uv[i].uv[:] for i in t.loops] for t in me.loop_triangles])
    return V, T, U


def laden(pfad):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=pfad)
    bpy.context.view_layer.update()
    return {o.name.split(".")[0]: netz(o) for o in bpy.data.objects if o.type == "MESH"}


def nach(V, M):
    return V @ M[:3, :3] + M[3, :3]


def kappen(poly, ebene):
    """Sutherland-Hodgman: der Teil des Vielecks mit ebene(p) >= 0."""
    aus = []
    for i, a in enumerate(poly):
        b = poly[(i + 1) % len(poly)]
        fa, fb = ebene(a), ebene(b)
        if fa >= 0:
            aus.append(a)
        if fa * fb < 0:
            aus.append(a + (b - a) * (fa / (fa - fb)))
    return aus


EBENEN = (lambda p: p[2] - NAH, lambda p: p[2] * HH + RAND - p[1], lambda p: p[2] * HH + RAND + p[1],
          lambda p: p[2] * HB + RAND - p[0], lambda p: p[2] * HB + RAND + p[0])


def reichweite_aermel(dreiecke):
    weit = 0.0
    for tri in dreiecke * VERKLEINERT:
        poly = list(tri)
        for e in EBENEN:
            poly = kappen(poly, e)
            if not poly:
                break
        for p in poly:
            weit = max(weit, float(np.linalg.norm(p)))
    return weit


def zeichnen(dreiecke, marken, rand=(0, 0)):
    """Tiefenpuffer: dreiecke (n x 3 x 3, Kamera), marken je Dreieck; rand = Zugabe in Bildpunkten ringsum."""
    w, h = BREITE + 2 * rand[0], HOEHE + 2 * rand[1]
    tiefe = np.full((h, w), np.inf)
    bild = np.full((h, w), -1, np.int16)
    for tri, marke in zip(dreiecke, marken):
        poly = kappen(list(tri), lambda p: p[2] - NAH)
        for k in range(1, len(poly) - 1):
            P = np.array((poly[0], poly[k], poly[k + 1]))
            x = BREITE / 2 + rand[0] + P[:, 0] / P[:, 2] * FP
            y = HOEHE / 2 + rand[1] - P[:, 1] / P[:, 2] * FP
            x0, x1 = max(int(x.min()), 0), min(int(x.max()) + 2, w)
            y0, y1 = max(int(y.min()), 0), min(int(y.max()) + 2, h)
            if x0 >= x1 or y0 >= y1:
                continue
            d = (y[1] - y[2]) * (x[0] - x[2]) + (x[2] - x[1]) * (y[0] - y[2])
            if abs(d) < 1e-9:
                continue
            gx, gy = np.meshgrid(np.arange(x0, x1) + 0.5, np.arange(y0, y1) + 0.5)
            a = ((y[1] - y[2]) * (gx - x[2]) + (x[2] - x[1]) * (gy - y[2])) / d
            b = ((y[2] - y[0]) * (gx - x[2]) + (x[0] - x[2]) * (gy - y[2])) / d
            c = 1 - a - b
            z = 1 / (a / P[0, 2] + b / P[1, 2] + c / P[2, 2])
            m = (a >= -1e-9) & (b >= -1e-9) & (c >= -1e-9) & (z < tiefe[y0:y1, x0:x1])
            tiefe[y0:y1, x0:x1][m] = z[m]
            bild[y0:y1, x0:x1][m] = marke
    return bild


class Zustand:
    """Eine Haltung (heute oder ein Ordner): Netze laden, je Phase in Kamera-Koordinaten stellen."""

    def __init__(self, art, quelle, gehalten):
        self.art, self.gehalten = art, gehalten
        if quelle == "heute":
            arm = laden(os.path.join(ROOT, "assets", "models", "club_hand.glb"))
            o = bpy.data.objects["arm_forearm"].matrix_world.translation
            self.pivot, self.dw = np.array((o.x, o.z, -o.y)), None
        else:
            arm = laden(os.path.join(quelle, "%s_faust.glb" % art))
            with open(os.path.join(quelle, "haltung_%s.json" % art), encoding="utf-8") as f:
                h = json.load(f)
            self.pivot, self.dw = np.array(h["pivot"]), np.array(h["ruhe_versatz_waffenraum"])
        datei, teil = WAFFE[art][:2]
        eigen = None if quelle == "heute" else os.path.join(quelle, datei)
        waffen = laden(eigen if eigen and os.path.exists(eigen) else os.path.join(ROOT, "assets", "models", datei))
        self.waffe = waffen[teil] if teil else next(iter(waffen.values()))
        self.cuff, self.fore = arm["arm_cuff"], arm["arm_forearm"]

    def biegung(self, p, w):
        return NH.biegung(1.0 if self.gehalten else p, w)

    def stellen(self, p, w):
        """(Waffe, Manschette, Unterarm) als Dreiecke in Kamera-Koordinaten."""
        massstab = np.diag([NH.datei_werte(self.art)[2]] * 3 + [1.0])
        biegen = self.biegung(p, w)
        griff = NH.griff_heute(self.art, p, w)
        if self.dw is None:
            G, ruhe, M = griff, NH.griff_heute(self.art), massstab @ biegen @ griff
        else:
            G = self.dw @ biegen @ griff
            ruhe = self.dw @ self.biegung(1.0, 0.0) @ NH.griff_heute(self.art)
            M = massstab @ G
        T = NH.unterarm(G, ruhe, self.pivot)
        return (nach(self.waffe[0], M)[self.waffe[1]], nach(self.cuff[0], G)[self.cuff[1]],
                nach(self.fore[0], T @ G)[self.fore[1]])


def messen(z, kopf_ab, ende_bis, hand_uv, p, w):
    waffe, cuff, fore = z.stellen(p, w)
    achse = (z.waffe[0][:, 2] * NH.datei_werte(z.art)[2])[z.waffe[1]].mean(1)
    lw = np.where(achse >= kopf_ab, 0, np.where(achse < ende_bis, 1, 2))          # Kopf, Griffende, Stiel
    u0, v0, u1, v1 = hand_uv
    m = z.cuff[2].mean(1)
    hand = (m[:, 0] >= u0) & (m[:, 0] < u1) & (m[:, 1] >= v0) & (m[:, 1] < v1)
    lc = np.where(hand, 3, 4)                                                     # Handschuh, Manschette
    alle = np.concatenate([waffe, cuff, fore])
    marken = np.concatenate([lw, lc, np.full(len(fore), 5)])
    bild = zeichnen(alle, marken)
    ys, xs = np.nonzero(bild >= 0)
    kreuz = float(np.hypot(xs + 0.5 - BREITE / 2, ys + 0.5 - HOEHE / 2).min()) if len(xs) else -1.0
    rand = (BREITE, HOEHE)
    ganz = zeichnen(alle, marken, rand) == 3                   # sichtbarer Handschuh samt dem Teil ausserhalb des Bildes
    innen = int(ganz[rand[1]:rand[1] + HOEHE, rand[0]:rand[0] + BREITE].sum())
    hy = np.nonzero(ganz)[0] - rand[1]
    return {"kopf_px": int((bild == 0).sum()), "griffende_px": int((bild == 1).sum()), "kreuz_px": kreuz,
            "hand_px": int((bild == 3).sum()), "hand_im_bild": innen / max(int(ganz.sum()), 1),
            "hand_y": (int(hy.min()), int(hy.max())) if len(hy) else (0, 0),
            "reich_waffe_m": float(np.linalg.norm(waffe.reshape(-1, 3), axis=1).max()) * VERKLEINERT,
            "reich_aermel_m": reichweite_aermel(np.concatenate([cuff, fore]))}


def main():
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("--art", required=True, choices=sorted(WAFFE))
    ap.add_argument("--gehalten", action="store_true")
    ap.add_argument("--kopf-ab", type=float)
    ap.add_argument("--ende-bis", type=float)
    ap.add_argument("--hand-uv", default="0,0.5,0.5,0.625")
    ap.add_argument("zustaende", nargs="+", metavar="name=heute|ordner")
    a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
    kopf_ab = WAFFE[a.art][2] if a.kopf_ab is None else a.kopf_ab
    ende_bis = WAFFE[a.art][3] if a.ende_bis is None else a.ende_bis
    hand_uv = tuple(float(s) for s in a.hand_uv.split(","))
    for eintrag in a.zustaende:
        name, quelle = eintrag.split("=", 1)
        z = Zustand(a.art, quelle, a.gehalten)
        for phase, p, w in NH.PHASEN:
            r = messen(z, kopf_ab, ende_bis, hand_uv, p, w)
            print("MESSBILD %s %s %s kopf_px %d griffende_px %d kreuz_px %.0f hand_px %d hand_im_bild %.2f hand_y %d..%d"
                  " reich_waffe_m %.3f reich_aermel_m %.3f" % (a.art, name, phase, r["kopf_px"], r["griffende_px"],
                  r["kreuz_px"], r["hand_px"], r["hand_im_bild"], *r["hand_y"], r["reich_waffe_m"], r["reich_aermel_m"]))


if __name__ == "__main__":
    main()
