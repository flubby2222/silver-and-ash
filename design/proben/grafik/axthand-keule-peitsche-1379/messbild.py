"""Runde 3 (#1379): Messbild der Ich-Sicht ohne Blender-Render -- Netze als Punktwolke in einen Tiefenpuffer gestreut,
jedes Dreieck mit einer Marke (Finger, Daumen, Stulpe, Kragen, Waffenkopf, Griffende ...). Halbe Aufloesung (427 x 240),
Flaechen werden auf 854 x 480 umgerechnet. Gleiche Kamera wie ansicht.py (FOV 70 senkrecht).

Als Modul fuer lage_suchen_r3.py; als Werkzeug misst es je Phase heute und eine Probe (Ordner mit <art>.npz und
haltung_<art>.json):
  blender -b -t 2 --factory-startup --python messbild.py -- <club|whip> heute <name>=<ordner> ...
"""
import contextlib
import io
import json
import math
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import faust as F  # noqa: E402

NH, bpy = F.NH, F.bpy
FP = 240 / math.tan(math.radians(35))
W2, H2 = 427, 240
KOPF_AB = {"club": 0.112, "whip": 0.15}              # Waffenkopf ab hier (Achse, Waffenraum)
ENDE_BIS = {"club": -0.050, "whip": -0.040}          # "Griffende": Knauf samt ~15 mm darueber
KNAUF_OBEN = {"club": -0.064, "whip": -0.056}        # oberes Ende des Knaufs
WICKEL_OBEN = {"club": 0.064, "whip": 0.168}         # Ende der dunklen Wicklung bzw. Unterkante des hellen Rings
KOPF, STIEL, ENDE = 20, 21, 22
PHASEN = NH.PHASEN


def u(v):
    return np.asarray(v, float) / np.linalg.norm(v)


def nach(P, M):
    return P @ M[:3, :3] + M[3, :3]


def scr(P):
    P = np.atleast_2d(P)
    z = np.maximum(P[:, 2], 0.02)
    return np.stack([427 + P[:, 0] / z * FP, 240 - P[:, 1] / z * FP], 1)


class Waffe:
    def __init__(self, art):
        bpy.ops.wm.read_factory_settings(use_empty=True)
        wn, teil = F.WAFFEN[art]
        ob = F.laden(F.modelle(wn))[teil]
        ob.data.calc_loop_triangles()
        self.art = art
        self.V = F.ecken(ob) * NH.datei_werte(art)[2]
        self.T = np.array([t.vertices[:] for t in ob.data.loop_triangles])
        z = self.V[self.T][:, :, 2].mean(1)
        self.L = np.where(z >= KOPF_AB[art], KOPF, np.where(z < ENDE_BIS[art], ENDE, STIEL))


class Netze:
    """Mehrere Netze zu einer Dreiecksliste mit fest vorgestreuten Proben (baryzentrisch)."""

    def __init__(self, teile, probe_V, dichte=1.3, seed=1, deckel=1500):
        """teile = [(T, L)] mit Indizes in die gemeinsame Eckenliste; probe_V = Ecken in Kamera (Ruhe) fuer die Dichte."""
        self.T = np.concatenate([t for t, _ in teile])
        self.L = np.concatenate([l for _, l in teile])
        P = probe_V[self.T]
        flaeche = 0.5 * np.linalg.norm(np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]), axis=1)
        z = np.maximum(P[:, :, 2].mean(1), 0.1)
        n = np.clip((flaeche * (FP / 2 / z) ** 2 * dichte).astype(int), 4, deckel)
        rng = np.random.default_rng(seed)
        idx = np.repeat(np.arange(len(self.T)), n)
        r1, r2 = np.sqrt(rng.random(len(idx))), rng.random(len(idx))
        self.b = np.stack([1 - r1, r1 * (1 - r2), r1 * r2], 1)
        self.sp = [np.ascontiguousarray(self.T[idx, k], np.intp) for k in range(3)]
        self.bp = [np.ascontiguousarray(self.b[:, k], np.float32) for k in range(3)]
        self.l = self.L[idx].astype(np.int16)

    def bild(self, V, nur=None):
        """Markenbild (H2 x W2, -1 = leer) fuer die Ecken V in Kamera-Koordinaten."""
        if nur is None:
            (i0, i1, i2), (b0, b1, b2), l = self.sp, self.bp, self.l
        else:
            m = np.flatnonzero(nur(self.l))
            (i0, i1, i2), (b0, b1, b2) = [k.take(m) for k in self.sp], [k.take(m) for k in self.bp]
            l = self.l.take(m)
        x, y, z = (b0 * S.take(i0) + b1 * S.take(i1) + b2 * S.take(i2) for S in np.ascontiguousarray(V.T, np.float32))
        zi = 1.0 / np.maximum(z, 0.02)
        x = (213.5 + x * zi * np.float32(FP * 0.5)).astype(np.int32)
        y = (120.0 - y * zi * np.float32(FP * 0.5)).astype(np.int32)
        m = np.flatnonzero((z > 0.02) & (x >= 0) & (x < W2) & (y >= 0) & (y < H2))
        key, z = y.take(m) * W2 + x.take(m), z.take(m)
        o = np.argsort(np.clip((3.0 - z) * 21800, 0, 65535).astype(np.uint16), kind="stable")    # Radix, weit zuerst
        img = np.full(W2 * H2, -1, np.int16)
        img[key.take(o)] = l.take(m).take(o)
        return img.reshape(H2, W2)


def weiten(m, n):
    for _ in range(n):
        m = m | np.roll(m, 1, 0) | np.roll(m, -1, 0) | np.roll(m, 1, 1) | np.roll(m, -1, 1)
    return m


class Probe:
    """Faust-Netze (Aermel-Koordinaten, aus faust.py --label) an der Waffe mit Lage phi, griff, D."""

    def __init__(self, art, ordner, waffe=None):
        self.art = art
        d = np.load(os.path.join(ordner, "%s.npz" % art))
        self.cache = F.aermelachsen()
        F.aermelachsen = lambda: self.cache
        self.a_c, self.mund, self.pivot, self.f_datei = self.cache
        self.w = waffe or Waffe(art)
        self.BG = NH.biegung() @ NH.griff_heute(art)
        self.G = {n: NH.biegung(p, wi) @ NH.griff_heute(art, p, wi) for n, p, wi in PHASEN}
        teile, V, versatz = [], [], 0
        for k in ("h", "b", "c", "f"):
            teile.append((d["T" + k] + versatz, d["L" + k]))
            V.append(d["V" + k])
            versatz += len(d["V" + k])
        self.V = np.concatenate(V)                        # Aermel-Koordinaten
        self.nf = len(d["Vf"])                            # die letzten nf Ecken gehoeren zum Oberarm
        self.n_hand = len(d["Vh"]) + len(d["Vb"])         # die ersten n_hand Ecken: Faust und Handgelenk
        self.hand_ecken = np.unique(np.concatenate([d["Th"].ravel(), d["Tb"].ravel() + len(d["Vh"])]))
        self.finger_ecken = np.unique(d["Th"][d["Lh"] <= 4].ravel())
        self.zeige_ecken = np.unique(d["Th"][d["Lh"] == 1].ravel())
        self.nw = len(self.w.V)
        self.teile = teile + [(self.w.T + versatz, self.w.L)]
        self.lagen = {}
        self.netze = None

    def X(self, phi, griff):
        k = (round(phi, 1), round(griff, 4))
        if k not in self.lagen:
            with contextlib.redirect_stdout(io.StringIO()):
                self.lagen[k] = F.lage(self.art, 15.0, k[0], k[1], axt=True)[3]
        return self.lagen[k]

    def ecken(self, phi, griff, Dw, phasen=None):
        """Je Phase alle Ecken in Kamera-Koordinaten: Faust, Bruecke, Manschette, Oberarm, Waffe."""
        X = self.X(phi, griff)
        Gr = Dw @ self.G["ruhe"]
        M_r = X @ Gr
        so = u(NH.vektor("BladeShoulder") - (np.append(self.pivot, 1.0) @ M_r)[:3])
        ell = u(NH.richtung(np.linalg.inv(M_r), so))
        R_g = F.rot_zwischen(-self.f_datei, ell)
        fest = self.V[:-self.nf]
        arm = (self.V[-self.nf:] - self.pivot) @ R_g + self.pivot
        fest_w, arm_w = nach(fest, X), nach(arm, X)
        pivot_w = (np.append(self.pivot, 1.0) @ X)[:3]
        aus = {}
        for n in phasen or self.G:
            G = Dw @ self.G[n]
            T = NH.unterarm(G, Gr, pivot_w)
            aus[n] = np.concatenate([nach(fest_w, G), nach(nach(arm_w, T), G), nach(self.w.V, G)])
        return aus

    def vorbereiten(self, phi, griff, Dw):
        V = self.ecken(phi, griff, Dw, ["ruhe"])["ruhe"]
        self.netze = Netze(self.teile, V)


class Heute:
    """Heutige Haltung: club_hand.glb ohne Hand, Waffe wie im Spiel."""

    def __init__(self, art, waffe=None):
        self.w = waffe or Waffe(art)
        bpy.ops.wm.read_factory_settings(use_empty=True)
        arm = F.laden(F.modelle("club_hand.glb"))
        bpy.context.view_layer.update()
        self.pivot = F.von_blender(np.array(arm["arm_forearm"].matrix_world.translation))
        self.art = art
        cuff, fore = arm["arm_cuff"], arm["arm_forearm"]
        teile, V, versatz = [], [], 0
        for ob, lab in ((cuff, 8), (fore, 11)):
            ob.data.calc_loop_triangles()
            T = np.array([t.vertices[:] for t in ob.data.loop_triangles])
            teile.append((T + versatz, np.full(len(T), lab)))
            V.append(F.ecken(ob))
            versatz += len(ob.data.vertices)
        self.cv, self.fv = V
        self.teile = teile + [(self.w.T + versatz, self.w.L)]
        self.netze = None

    def ecken(self):
        aus = {}
        for n, p, wi in PHASEN:
            G = NH.griff_heute(self.art, p, wi)
            T = NH.unterarm(G, NH.griff_heute(self.art), self.pivot)
            aus[n] = np.concatenate([nach(self.cv, G), nach(nach(self.fv, T), G),
                                     nach(self.w.V, NH.biegung(p, wi) @ G)])
        return aus


def flaechen(netze, V):
    """Sichtbare Flaechen (Bildpunkte bei 854 x 480) und Daumenmasse einer Phase."""
    img = netze.bild(V)
    z = {k: int((img == k).sum()) * 4 for k in (KOPF, STIEL, ENDE, 5, 9, 10)}
    hinten = netze.bild(V, nur=lambda l: (l == STIEL) | (l == KOPF) | (l == ENDE)) >= 0
    daumen = img == 5
    z["daumen_vor_stiel"] = int((daumen & hinten).sum()) * 4
    z["daumen_an_zeige"] = int((weiten(img == 1, 2) & daumen).sum()) * 4
    z["finger"] = int(((img >= 1) & (img <= 4)).sum()) * 4
    mitte = img[120 - 12:120 + 13, 213 - 12:213 + 13]
    z["kreuz_belegt"] = int((mitte >= 0).sum()) * 4
    return z


def waffen_masse(w, G):
    """Wie groesse.py: Laenge z = 0 bis Spitze, Kopfbreite quer zur Achse, naechste Kopf-Ecke zum Fadenkreuz."""
    a = scr(nach(np.array(((0, 0, 0), (0, 0, w.V[:, 2].max())), float), G))
    achse = (a[1] - a[0]) / np.linalg.norm(a[1] - a[0])
    quer = np.array((-achse[1], achse[0]))
    kopf = scr(nach(w.V[w.V[:, 2] >= (0.13 if w.art == "club" else 0.15)], G))
    return {"laenge": float(np.linalg.norm(a[1] - a[0])), "kopf_breite": float(np.ptp(kopf @ quer)),
            "kreuz": float(np.linalg.norm(kopf - (427, 240), axis=1).min()), "kopfmitte": kopf.mean(0)}


def main():
    a = sys.argv[sys.argv.index("--") + 1:]
    art = a[0]
    w = Waffe(art)
    saetze = []
    for s in a[1:]:
        if s == "heute":
            h = Heute(art, w)
            V = h.ecken()
            h.netze = Netze(h.teile, V["ruhe"], dichte=6, deckel=6000)
            saetze.append(("heute", h.netze, V, {n: NH.biegung(p, wi) @ NH.griff_heute(art, p, wi) for n, p, wi in PHASEN}, None))
            continue
        name, ordner = s.split("=", 1)
        p = Probe(art, ordner, w)
        e = json.load(open(os.path.join(ordner, "haltung_%s.json" % art)))
        Dw = np.array(e["ruhe_versatz_waffenraum"])
        V = p.ecken(e["phi"], e["griff"], Dw)
        p.netze = Netze(p.teile, V["ruhe"], dichte=6, deckel=6000)
        saetze.append((name, p.netze, V, {n: Dw @ G for n, G in p.G.items()}, (p, e, Dw)))
    for name, netze, V, G, probe in saetze:
        for n, *_ in PHASEN:
            f = flaechen(netze, V[n])
            m = waffen_masse(w, G[n])
            zeile = ("BILDMASS %s %s %s kopf_px %d griffende_px %d laenge_px %.0f kopf_breite_px %.0f kreuz_px %.0f"
                     % (art, name, n, f[KOPF], f[ENDE], m["laenge"], m["kopf_breite"], m["kreuz"]))
            if probe:
                p = probe[0]
                s = scr(V[n][p.hand_ecken])
                zeile += (" daumen_px %d daumen_vor_stiel_px %d daumen_an_zeige_px %d finger_px %d kragen_px %d"
                          " hand_x %.0f..%.0f hand_y %.0f..%.0f" % (f[5], f["daumen_vor_stiel"], f["daumen_an_zeige"],
                          f["finger"], f[9], s[:, 0].min(), s[:, 0].max(), s[:, 1].min(), s[:, 1].max()))
            print(zeile)
        if probe:
            p, e, Dw = probe
            X = p.X(e["phi"], e["griff"])
            Vw = nach(p.V, X)
            unten = Vw[p.finger_ecken][:, 2].min()
            oben_zeige = Vw[p.zeige_ecken][:, 2].max()
            reich = 0.5 * max(np.linalg.norm(V[n][-p.nw:], axis=1).max() for n, *_ in PHASEN)    # Zeichenmassstab 0,5
            print("BILDMASS %s %s griff %.3f knauf_bis_hand_mm %.0f zeige_bis_wicklungsende_mm %.0f reichweite_waffe_m %.3f"
                  % (art, name, e["griff"], (unten - KNAUF_OBEN[art]) * 1000, (WICKEL_OBEN[art] - oben_zeige) * 1000, reich))


if __name__ == "__main__":
    main()
