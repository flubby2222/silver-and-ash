"""Bilder der angeglichenen Tueren (#1574), ohne Blender: Nachbau des Spielbilds mit tools/models/raumbild.py.

  <Python mit numpy, etwa das von Blender> bilder.py <Modellordner> <Bildordner> <was> [<Ordner der alten Modelle>]

was: vorn | schraeg | acht | winkel | entriegeln | vier | werte (nur Zahlen), mehrere mit Komma"""
import math
import os
import sys

import numpy as np

HIER = os.path.dirname(os.path.abspath(__file__))
WURZEL = os.path.abspath(os.path.join(HIER, "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(WURZEL, "tools", "models"))
import check_closed as CC  # noqa: E402
import raumbild as R  # noqa: E402
import texeldichte  # noqa: E402

TEX = os.path.join(WURZEL, "assets", "textures")
FLAECHEN = dict(wand=os.path.join(TEX, "catacomb_wall.png"), boden=os.path.join(TEX, "catacomb_floor.png"),
                decke=os.path.join(TEX, "catacomb_ceiling.png"))
N, L = "door_frame_normal_a", "door_frame_locked_a"
# Name -> (Datei, Rahmen, Drehachse des rechten Fluegels)
NEU = {"holz": ("door_normal", N, 0.77), "eisen": ("door_locked", L, 0.73), "haendler": ("door_merchant", N, 0.77),
       "beute": ("door_loot", N, 0.77), "gitter": ("door_gate", L, 0.835), "boss": ("door_boss", "door_frame_boss_a", 0.90)}
ALT = {"haendler": ("door_A1_astra2", N, 0.895), "beute": ("door_V1_a_astra2", N, 0.895), "gitter": ("gittertuer", L, 0.835)}
FALLEN = ("padlock", "shackle", "bail", "lock")


def um_y(g):
    a = math.radians(g)
    return np.array(((math.cos(a), 0, math.sin(a)), (0, 1, 0), (-math.sin(a), 0, math.cos(a))))


def um_z(g):
    a = math.radians(g)
    return np.array(((math.cos(a), -math.sin(a), 0), (math.sin(a), math.cos(a), 0), (0, 0, 1)))


def stellen(s, pfad, ort=(0, 0, 0), grad=0.0, riegel=0.0, achse=0.77, fall=0.0, ohne=()):
    """Setzt eine Tuer in die Szene. grad < 0 oeffnet nach -z; riegel 0..1; fall: so tief ist das Schloss gefallen (m)."""
    js, _ = CC.read_glb(pfad)
    namen = [n.get("name", "") for n in js["nodes"] if "mesh" in n]
    M = [np.array(texeldichte.node_matrix(n), float)[:3, 3] for n in js["nodes"] if "mesh" in n]
    teile, _ = R.glb_teile(pfad)
    assert len(teile) == len(namen)
    gitter = "pintle" in namen
    az = M[namen.index("leaf")][2] if "leaf" in namen else 0.0
    for name, T, (pos, nrm, uv, idx, bild) in zip(namen, M, teile):
        basis = name.split(".")[0]
        if basis in ohne or (basis in FALLEN and grad and not fall):
            continue
        p, n = pos.copy(), nrm.copy()
        if basis == "bolt":
            if gitter:
                p = p + np.array((0.13 * riegel, 0, 0))
            else:
                p, n = (p - T) @ um_z(90 * riegel).T + T, n @ um_z(90 * riegel).T
        if basis in FALLEN:
            p = p + np.array((0, -fall, 0.16 if fall else 0))
        elif basis != "pintle" and grad:
            links = basis == "leaf_b"
            A = np.array((-achse if links else achse, 0, az))
            r = um_y(-grad if links else grad)
            p, n = (p - A) @ r.T + A, n @ r.T
        h = R.helligkeit(n)
        p = p + np.array(ort, float)
        for t in idx:
            s.modelle.append((p[t], uv[t], h[t], bild, True))


class Szene(R.Szene):
    """Tuerwand in den Zellen j = 0 (z 0..2), davor und dahinter Gang; die Tuer der Zelle i = 0 steht bei x = 1, z = 1."""

    def tuerwand(self, stellen_x, von=-3, bis=3, hoch=3.5, vorn=5, hinten=3):
        for i in range(von, bis + 1):
            for j in range(1, vorn + 1):
                self.zelle(i, j, hoch, **FLAECHEN)
            for j in range(1, hinten + 1):
                self.zelle(i, -j, hoch, **FLAECHEN)
        self.zelle(0, 0, hoch, boden=FLAECHEN["boden"], decke=None)      # Boden im Durchgang, ohne Waende
        for x in stellen_x:
            for z in (0.0, 2.0):                             # der Rahmen bringt seine Wandflaeche selbst mit
                self.loch_wand(x, 0, z, x + 2, 3.5, z)


def tuer(s, was, tab, ordner, x=0.0, mit_rahmen=True, ordner_rahmen=None, **kw):
    d, r, achse = tab[was]
    stellen(s, os.path.join(ordner, d + ".glb"), (x, 0, 0), achse=achse, **kw)
    if mit_rahmen:
        stellen(s, os.path.join(ordner_rahmen or ordner, r + ".glb"), (x, 0, 0))


FLACH_BG = (38, 35, 42)


def ortho(s, breite_m, hoehe_m, ppm, mitte, richtung=(0, 0, 1), bg=FLACH_BG):
    """Fast ohne Perspektive aus 300 m, ohne Laterne und Nebel: gleiches Licht fuer alle."""
    d = 300.0
    w, h = int(breite_m * ppm), int(hoehe_m * ppm)
    r = np.array(richtung, float)
    r /= np.linalg.norm(r)
    return s.bild(np.array(mitte) + r * d, mitte, w, h, math.degrees(2 * math.atan(hoehe_m / 2 / d)), licht=False, hintergrund=bg)


def plan(ordner, t, hoehe, weit, ppm=160):
    """Schnitt in der Draufsicht: Stein grau, Fluegel in vier Stellungen (geschlossen hell, offen golden). Unten der Spieler."""
    b = np.full((int(3.0 * ppm), int(2.0 * ppm), 3), FLACH_BG, np.uint8)

    def linien(modelle, farbe, dick):
        for p, *_ in modelle:
            d = p[:, 1] - hoehe
            q = [p[i] + (p[(i + 1) % 3] - p[i]) * d[i] / (d[i] - d[(i + 1) % 3]) for i in range(3) if d[i] * d[(i + 1) % 3] < 0]
            if len(q) == 2:
                for w in np.linspace(0, 1, int(np.linalg.norm(q[1] - q[0]) * ppm * 2) + 2):
                    x, z = (q[0] + (q[1] - q[0]) * w)[[0, 2]]
                    i, j = int((z + 1.85) * ppm), int((x + 1.0) * ppm)
                    if i >= 0 and j >= 0:
                        b[i:i + dick, j:j + dick] = farbe
    s = R.Szene()
    stellen(s, os.path.join(ordner, NEU[t][1] + ".glb"))
    linien(s.modelle, (150, 125, 135), 2)
    for grad, farbe, dick in ((-weit / 3, (96, 92, 100), 1), (-2 * weit / 3, (126, 120, 124), 1), (0, (225, 225, 230), 2), (-weit, (225, 175, 80), 2)):
        s = R.Szene()
        tuer(s, t, NEU, ordner, mit_rahmen=False, grad=grad, riegel=1.0 if grad else 0.0)
        linien(s.modelle, farbe, dick)
    return b


def messwerte(ordner, tab, t):
    """Helligkeit und Buntheit (CIELAB) der von vorn sichtbaren Texel ohne Licht, dazu Farbzahl."""
    s = R.Szene()
    tuer(s, t, tab, ordner, mit_rahmen=False)
    s.modelle = [(p, uv, np.ones(3), b, v) for p, uv, h, b, v in s.modelle]
    q = ortho(s, 2.0, 3.5, 128, (0, 1.75, 0), bg=(255, 0, 255)).reshape(-1, 3)
    q = q[~np.all(q == (255, 0, 255), 1)]
    lab = als_lab(q)
    return lab[:, 0].mean(), np.hypot(lab[:, 1], lab[:, 2]).mean(), len(np.unique(q, axis=0))


def als_lab(q):
    c = q / 255.0
    c = np.where(c > 0.04045, ((c + 0.055) / 1.055) ** 2.4, c / 12.92)
    x = c @ np.array(((0.4124, 0.3576, 0.1805), (0.2126, 0.7152, 0.0722), (0.0193, 0.1192, 0.9505))).T / (0.9505, 1.0, 1.089)
    f = np.where(x > 0.008856, np.cbrt(x), 7.787 * x + 16 / 116)
    return np.stack([116 * f[..., 1] - 16, 500 * (f[..., 0] - f[..., 1]), 200 * (f[..., 1] - f[..., 2])], -1)


def main():
    neu, ziel, was = os.path.abspath(sys.argv[1]), os.path.abspath(sys.argv[2]), sys.argv[3].split(",")
    alt = os.path.abspath(sys.argv[4]) if len(sys.argv) > 4 else None
    os.makedirs(ziel, exist_ok=True)
    sp = lambda n, b: (R.speichern(os.path.join(ziel, n + ".png"), b), print(n, b.shape, flush=True))      # noqa: E731
    R_VORN = [("neu", NEU, neu)] + ([("alt", ALT, alt)] if alt else [])

    if "vorn" in was:                                        # Vorderansicht, 1:1 und in einem Licht
        for art, tab, ordner in R_VORN:
            for t in tab:
                s = R.Szene()
                gross = t == "boss"
                tuer(s, t, tab, ordner, ordner_rahmen=neu)
                sp("vorn_%s_%s" % (art, t), ortho(s, 4.0 if gross else 2.0, 6.0 if gross else 3.5, 192, (0, 3.0 if gross else 1.75, 0)))
    if "schraeg" in was:
        for art, tab, ordner in R_VORN:
            for t in tab:
                if t == "boss":
                    continue
                s = R.Szene()
                tuer(s, t, tab, ordner, mit_rahmen=False)
                sp("schraeg_%s_%s" % (art, t), ortho(s, 2.4, 3.6, 160, (0, 1.65, 0), (0.75, 0.45, 1)))
    if "vier" in was:
        for t in ("haendler", "beute", "gitter"):
            for name, r, rahmen, kw in (("1vorn", (0, 0, 1), True, {}), ("2seite", (1, 0.0, 0.35), False, {}), ("3hinten", (0, 0, -1), True, {}),
                                        ("4oben", (0.75, 0.75, 1), False, {})):
                s = R.Szene()
                tuer(s, t, NEU, neu, mit_rahmen=rahmen, **kw)
                sp("%s_%s" % (t, name), ortho(s, 2.4, 3.7, 128, (0, 1.72, 0), r))
    if "winkel" in was:
        for t in ("haendler", "beute", "gitter"):
            g = 85 if t == "gitter" else 90
            for i, grad in enumerate((0, -g / 3, -2 * g / 3, -g)):
                s = Szene()
                s.tuerwand([0], -1, 1)
                stelle_mitte(s, t, NEU, neu, grad)
                sp("winkel_%s_%d" % (t, i), s.bild((1.0 + 0.35, 1.6, 1 + 3.0), (1.0, 1.5, 1.0), 380, 480))
            sp("plan_" + t, plan(neu, t, {"haendler": 1.13, "beute": 1.25, "gitter": 1.68}[t], g))
    if "acht" in was:
        for art, tab, ordner in R_VORN:
            for t in tab:
                if t == "boss":
                    continue
                s = Szene()
                s.tuerwand([0], -1, 1)
                stelle_mitte(s, t, tab, ordner, 0, neu)
                sp("acht_%s_%s" % (art, t), s.bild((1.0, 1.6, 2.0 + 8.0), (1.0, 1.6, 1.0)))
                sp("drei_%s_%s" % (art, t), s.bild((1.0, 1.6, 2.0 + 2.6), (1.0, 1.5, 1.0)))
    if "werte" in was:
        for art, tab, ordner in R_VORN:
            for t in tab:
                print("%s %-9s Helligkeit %.0f Buntheit %.0f sichtbare Farben %d" % ((art, t) + messwerte(ordner, tab, t)))
        for m in (5, 8, 12):                                 # Abstand der Tuerflaeche zur Holztuer, wie sie im Spielbild steht
            bild = {}
            for t in ("holz", "haendler", "beute", "gitter", "eisen"):
                s = Szene()
                s.tuerwand([0], -1, 1, vorn=7)
                stelle_mitte(s, t, NEU, neu, 0)
                bild[t] = als_lab(s.bild((1.0, 1.6, 2.0 + m), (1.0, 1.6, 1.0)).astype(float))
            f = 240 / math.tan(math.radians(35)) / (m + 1)
            a = np.s_[int(240 - 1.2 * f):int(240 + 1.5 * f), int(427 - 0.8 * f):int(427 + 0.8 * f)]
            print("%2d m, dE je Bildpunkt:" % m, " ".join("%s-%s %.1f" % (x, y, np.linalg.norm(bild[x][a] - bild[y][a], axis=-1).mean())
                  for x, y in (("holz", "haendler"), ("holz", "beute"), ("haendler", "beute"), ("beute", "eisen"))))
    if "entriegeln" in was:
        for i, (r, f, g) in enumerate(((0, 0, 0), (0.12, 0.25, 0), (0.6, 0.80, 0), (1, 0.80, 0), (1, 0.80, -45), (1, 0.80, -90))):
            s = Szene()
            s.tuerwand([0], -1, 1)
            stelle_mitte(s, "beute", NEU, neu, g, riegel=r, fall=f)
            sp("entriegeln_%d" % i, s.bild((1.0 + 0.2, 1.6, 1 + 3.2), (1.0, 1.45, 1.0), 320, 480))


def stelle_mitte(s, t, tab, ordner, grad, ordner_rahmen=None, riegel=None, fall=0.0):
    """Tuer in die Tuerwand der Szene: deren Mitte liegt bei x = 1, z = 1."""
    d, r, achse = tab[t]
    stellen(s, os.path.join(ordner, d + ".glb"), (1, 0, 1), grad, (1.0 if grad else 0.0) if riegel is None else riegel, achse, fall)
    stellen(s, os.path.join(ordner_rahmen or ordner, r + ".glb"), (1, 0, 1))


if __name__ == "__main__":
    main()
