"""Beute-Modelle der Waffen mit eigener Datei am Boden (Issue #999): Keule (club_drop), Jagdaxt (axe_drop), Peitsche
(whip_drop), Pistole (pistol_drop) und Pfahl-Armbrust (crossbow_drop). Ein Aufruf baut die fuenf Dateien aus
assets/models byte-gleich.

Pistole und Armbrust sind die Stuecke in der Hand (pistol.glb, stake_crossbow_loaded.glb) mit ihrer Textur: nur zu einem
Netz verbunden, fuer 5 m breiter bzw. dicker, die Armbrust dazu um ihre Laengsachse gekippt, damit der Bogen auch von der
Seite zu sehen ist. Aendert sich eines der Handmodelle, ist sein Beute-Modell neu zu bauen.

Herkunft: die Probestuecke unter design/proben/grafik/drop-modelle-999 - Keule aus Runde 1 (drop_modelle.py), Peitsche B
(vom Menschen gewaehlt) und Jagdaxt aus Runde 2 (runde2/drop_modelle_r2.py). Die Netze heissen weiter wie in der Probe
(club_drop, axe_drop, whip_drop_b); nur die Datei der Peitsche heisst im Spiel whip_drop.glb. Peitsche A ist abgelehnt,
bleibt aber als Variante waehlbar (whip_drop_a).

  - Peitsche: EINE durchgehende Schnur, die aus dem Griff kommt, stetig duenner wird und in der Silberspitze der
    Spielpeitsche endet. Die Lage ist ausgerechnet (Funktion fallen): eine Punktkette mit Dicke, Gewicht und Steifigkeit
    faellt auf den Boden. Das Geflecht ist je Texel gemalt; dafuer braucht sie 128 x 128.
  - Jagdaxt: Aufbau und Masse der angenommenen Jagdaxt A (Issue #1448), fuer 5 m kraeftiger. 64 x 64.
  - Keule: 64 x 64.
  - Farben: nur aus der Waffenpalette (Keule und Peitsche Issue #1379, die Axt Issue #1742).

Achsen der Datei wie alle Waffendateien: Laenge +z, y oben, Breitseite nach +-x. Das Spiel legt sie mit der Spitze nach
rechts und hebt sie um 35 Grad an (WeaponLoot.Frames); die Peitsche ist so gebaut, dass ihre Schnur dann waagerecht liegt.

Aufruf (Wurzelverzeichnis, TEMP auf einen Ordner auf D:):
  blender --background --python-exit-code 1 --python tools/models/drop_waffen.py -- <absoluter Ausgabeordner> [--flach] [name ...]
  name: club_drop, axe_drop, whip_drop, pistol_drop, crossbow_drop (Vorgabe: alle fuenf) oder whip_drop_a. --flach: Axt
  und Peitschen ohne gebackene Schattierung. Je Modell entsteht <name>.glb; Keule, Axt und Peitschen legen ihre Textur
  zusaetzlich als .png unter dem Namen der Probe daneben (sie steckt auch in der .glb; das Spiel braucht nur diese).
"""
import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
sys.path.insert(0, HERE)
import bmesh  # noqa: E402
import bpy  # noqa: E402
from mathutils import Matrix  # noqa: E402
import textur_bausteine as TB  # noqa: E402
from psx import V, G, Part, rects_from_pixels, save_image, export_material, export_glb, to_game  # noqa: E402

TILT = math.radians(35.0)                                # WeaponPicture.TiltDegrees
# Waffenpalette (Art Bible, Farben, Regel 10): Keule und Peitsche seit #1379, die Axt seit #1742.
WAF = {name: np.array(farben, float) for name, farben in TB.palette_laden(os.path.join(ROOT, "assets", "palette", "waffenpalette.json")).items()}
# Fuer die Peitsche so gereiht, dass jede Stufe die Rolle ihrer Vorgaengerin aus der Hauptpalette (Holz, Eisen) behaelt.
LEDER, SILBER = WAF["Waffe Holz"][[0, 1, 3, 4, 5, 6]], WAF["Waffe Silber"][[0, 0, 1, 2, 3, 4, 5, 6]]
# Axt: dieselben beiden Reihen wie das Handmodell (hunters_axe.py): Kopf Stahl, Schneide (Stufen 6 und 7) Klingensilber.
EISEN = np.array([WAF["Waffe Schwarz"][0], *WAF["Waffe Stahl"][[0, 1, 3, 4, 5]], *WAF["Klingensilber"][[4, 7]]])
HOLZ = WAF["Waffe Holz"][[0, 1, 3, 6, 6, 6]]


# --- Schnur fallen lassen -------------------------------------------------------------------------------------------

def catmull(pts, ds):
    """Glatte Kurve durch pts, in gleichen Abstaenden ds abgetastet."""
    P = np.array(pts, float)
    P = np.vstack([2 * P[0] - P[1], P, 2 * P[-1] - P[-2]])
    out = []
    for i in range(1, len(P) - 2):
        t = np.linspace(0, 1, 60, endpoint=False)[:, None]
        a, b, c, d = P[i - 1:i + 3]
        out.append(0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t ** 2 + (3 * b - a - 3 * c + d) * t ** 3))
    C = np.vstack(out + [P[-2][None]])
    s = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(C, axis=0), axis=1))])
    n = int(s[-1] / ds) + 1
    q = np.arange(n) * ds
    return np.stack([np.interp(q, s, C[:, k]) for k in range(3)], 1)


def seg_abstand(p, a, b):
    """Naechster Punkt auf der Strecke a-b zu den Punkten p."""
    d = b - a
    t = np.clip(((p - a) @ d) / (d @ d), 0, 1)
    return a + t[:, None] * d


def fallen(P, r, ds, griff, schritte=900, fest=3, steif=0.10, biege=4.5):
    """Punktkette P (n x 3) mit Halbmessern r faellt auf den Boden y = 0 (positionsbasierte Dynamik, ohne Zufall).
    griff: (a, b, Halbmesser) - fester Stab, auf dem die Schnur liegen kann. fest: die ersten Punkte haengen am Griff."""
    P = P.copy()
    n = len(P)
    fix = P[:fest].copy()
    alt = P.copy()
    I, J = np.triu_indices(n, 1)
    weit = (J - I) * ds > 2.6 * (r[I] + r[J])
    I, J = I[weit], J[weit]
    soll = r[I] + r[J]
    k = 4
    R = np.maximum(biege * r[:-k], 0.045)
    kurz = 2 * R * np.sin(np.minimum(k * ds / (2 * R), math.pi / 2))       # kleinster Abstand bei engster Biegung
    for step in range(schritte):
        v = (P - alt) * 0.96
        boden = P[:, 1] < r + 0.003
        v[boden, 0] *= 0.55
        v[boden, 2] *= 0.55
        alt = P.copy()
        P = P + np.clip(v, -0.01, 0.01)
        P[:, 1] -= 0.00045
        haft = np.zeros(n, bool)
        for _ in range(14):
            for o in (0, 1):
                d = P[o + 1::2] - P[o:-1:2][:len(P[o + 1::2])]
                L = np.linalg.norm(d, axis=1, keepdims=True)
                c = 0.5 * d * (1 - ds / np.maximum(L, 1e-9))
                P[o:-1:2][:len(c)] += c
                P[o + 1::2] -= c
            d = P[k:] - P[:-k]
            L = np.linalg.norm(d, axis=1)
            ziel = np.where(L < kurz, kurz, L + steif * (k * ds - L) * 0.05)
            c = 0.25 * d * (1 - ziel / np.maximum(L, 1e-9))[:, None]
            P[:-k] += c
            P[k:] -= c
            d = P[J] - P[I]
            L = np.linalg.norm(d, axis=1)
            m = L < soll
            if m.any():
                c = 0.5 * d[m] * (1 - soll[m] / np.maximum(L[m], 1e-9))[:, None]
                z = np.ones(n)
                np.add.at(z, I[m], 1.0)
                np.add.at(z, J[m], 1.0)
                z = np.sqrt(z)
                np.add.at(P, I[m], c / z[I[m]][:, None])
                np.add.at(P, J[m], -c / z[J[m]][:, None])
            a, b, rg = griff
            q = seg_abstand(P, a, b)
            d = P - q
            L = np.linalg.norm(d, axis=1)
            m = (L < r + rg) & (np.arange(n) > fest + 4)
            P[m] = q[m] + d[m] * ((r[m] + rg) / np.maximum(L[m], 1e-9))[:, None]
            haft |= m
            P[:, 1] = np.maximum(P[:, 1], r)
            P[:fest] = fix
        P[haft] = alt[haft] + 0.15 * (P[haft] - alt[haft])               # Leder auf Leder rutscht kaum
    rest = float(np.abs(P - alt).max())
    d = np.linalg.norm(P[J] - P[I], axis=1) - soll
    return P, rest, float(d.min())


# --- Netz -----------------------------------------------------------------------------------------------------------

def ringe_waehlen(P, r, winkel, laengst):
    """Punkte der Kette, an denen ein Ring sitzt: dicht in engen Bogen, weit auf geraden Stuecken."""
    t = np.gradient(P, axis=0)
    t /= np.linalg.norm(t, axis=1, keepdims=True)
    ds = np.linalg.norm(np.diff(P, axis=0), axis=1)
    w = np.degrees(np.arccos(np.clip((t[1:] * t[:-1]).sum(1), -1, 1)))
    mass = np.concatenate([[0], np.cumsum(np.maximum(w / winkel, ds / laengst))])
    n = int(math.ceil(mass[-1]))
    q = np.linspace(0, mass[-1], n + 1)
    return np.stack([np.interp(q, mass, P[:, k]) for k in range(3)], 1), np.interp(q, mass, r)


def querringe(C, r, n, start):
    """n-eckige Ringe um die Kurve C. Ecke 0 zeigt anfangs nach start und wird ohne Verdrehung weitergereicht; wo die
    Schnur liegt, dreht sie sich um hoechstens 20 Grad je Ring nach unten, damit der Grat des Zopfs oben zu sehen ist."""
    T = np.gradient(C, axis=0)
    T /= np.linalg.norm(T, axis=1, keepdims=True)
    u = np.array(start, float)
    out = []
    for i in range(len(C)):
        u = u - T[i] * (u @ T[i])
        u /= np.linalg.norm(u)
        s = np.cross(T[i], u)
        flach = 1.0 - abs(T[i][1])
        if flach > 0.35:
            w = math.atan2(np.array((0, -1.0, 0)) @ s, np.array((0, -1.0, 0)) @ u)
            w = max(-0.35, min(0.35, w))
            u = math.cos(w) * u + math.sin(w) * s
            s = np.cross(T[i], u)
        a = 2 * np.pi * np.arange(n) / n
        out.append(C[i] + r[i] * (np.cos(a)[:, None] * u + np.sin(a)[:, None] * s))
    return out, u


def rohr(part, ringe, uv, spitz=(0.25, 0.25)):
    """Ringe zu einem geschlossenen Rohr verbinden. uv(i, k, ende) -> (u, v) in Texeln / Kantenlaenge, je Segment eigen."""
    n = len(ringe[0])
    vs = [[part.bm.verts.new(G(V(*p))) for p in ring] for ring in ringe]
    faces = []
    for i in range(len(ringe) - 1):
        for k in range(n):
            m = (k + 1) % n
            faces.append(part._face((vs[i][k], vs[i][m], vs[i + 1][m], vs[i + 1][k]),
                                    (uv(i, k, 0), uv(i, k + 1, 0), uv(i, k + 1, 1), uv(i, k, 1))))
    for i, j, seg, ende, s in ((0, 1, 0, 0, spitz[0]), (-1, -2, len(ringe) - 2, 1, spitz[1])):
        mitte, innen = np.mean(ringe[i], 0), np.mean(ringe[j], 0)
        pol = part.bm.verts.new(G(V(*(mitte + (mitte - innen) * s))))
        for k in range(n):
            a, b = uv(seg, k, ende), uv(seg, k + 1, ende)
            faces.append(part._face((vs[i][k], vs[i][(k + 1) % n], pol), (a, b, ((a[0] + b[0]) / 2, a[1]))))
    bmesh.ops.recalc_face_normals(part.bm, faces=faces)


class Streifen:
    """Legt die Segmente eines Rohrs nacheinander in senkrechte Streifen des Atlas; ganze Texel, damit Schraegen sauber
    treppen. merk: je Segment (Streifen-x, y0, y1, Phase) fuer den Maler."""

    def __init__(self, spalten, breite, hoehe, tex):
        self.spalten, self.breite, self.hoehe, self.tex = spalten, breite, hoehe, tex
        self.merk = []

    def verteilen(self, laengen, dichte):
        sp, y, phase = 0, 0, 0
        for L, q in zip(laengen, dichte):
            h = max(2, int(round(L * q)))
            if y + h > self.hoehe:
                sp, y = sp + 1, 0
                assert sp < len(self.spalten), "Streifen voll: Dichte senken"
            self.merk.append((self.spalten[sp], y, y + h, phase))
            y, phase = y + h, phase + h
        return phase

    def uv(self, n):
        def f(i, k, ende):
            x, y0, y1, _ = self.merk[i]
            return ((x + self.breite * k / n) / self.tex, (y1 if ende else y0) / self.tex)
        return f


# --- Peitsche -------------------------------------------------------------------------------------------------------

TEX_P = 128
SCHNUR = [0, 24, 48, 72]                                  # bis zu vier Streifen, je 24 Texel rund um die Schnur
ENDE = [96]                                               # duennes Ende: 12 Texel rundum
RECHTS = {"griff": (108, 0, 128, 50), "knauf": (108, 50, 128, 66), "zwinge": (108, 66, 128, 80),
          "kopf": (108, 80, 128, 92), "spitze": (108, 92, 128, 116), "bund": (108, 116, 128, 128)}
DS = 0.018


def drehkoerper(part, a, d, profil, rect, n=8, spitz=(0.0, 0.0)):
    """Drehkoerper um die Achse a + t d; profil: (t, Halbmesser)."""
    C = np.array([a + d * t for t, _ in profil])
    u = np.array((0, -1.0, 0))
    u = u - d * (u @ d)
    u /= np.linalg.norm(u)
    s = np.cross(d, u)
    w = 2 * np.pi * np.arange(n) / n
    ringe = [C[i] + r * (np.cos(w)[:, None] * u + np.sin(w)[:, None] * s) for i, (_, r) in enumerate(profil)]
    x0, y0, x1, y1 = part.rects[rect]
    t0, t1 = profil[0][0], profil[-1][0]
    rohr(part, ringe, lambda i, k, e: (x0 + (x1 - x0) * k / n, y0 + (y1 - y0) * (profil[i + e][0] - t0) / (t1 - t0)), spitz)


LAGEN = {
    # a: vom Arm gerutscht - flache, verschobene Schlaufen; der Griff liegt schraeg obenauf, das Ende rollt nach vorn aus
    "a": dict(knauf=(-0.40, 0.055, 0.12), richtung=(0.90, 0.42, -0.16), schnur=[
        (0.04, 0.225, 0.04), (0.13, 0.16, 0.035), (0.20, 0.07, 0.07), (0.20, 0.045, 0.16), (0.11, 0.045, 0.25),
        (-0.03, 0.045, 0.27), (-0.16, 0.045, 0.20), (-0.20, 0.045, 0.05), (-0.13, 0.045, -0.09), (0.02, 0.045, -0.15),
        (0.19, 0.045, -0.13), (0.31, 0.045, -0.02), (0.32, 0.05, 0.13), (0.22, 0.11, 0.20), (0.08, 0.06, 0.13),
        (-0.05, 0.05, 0.06), (-0.10, 0.06, 0.13), (-0.06, 0.10, 0.25), (0.03, 0.03, 0.36), (0.16, 0.03, 0.40),
        (0.27, 0.03, 0.36)]),
    # b: ueber den Griff geworfen - der Griff steckt schraeg in den Schlaufen, sie lehnen oben auf ihm und liegen unten auf
    "b": dict(knauf=(-0.30, 0.055, 0.0), richtung=(math.cos(math.radians(46)), math.sin(math.radians(46)), 0.0), schnur=[
        (0.03, 0.33, 0.01), (0.12, 0.26, 0.05), (0.13, 0.12, 0.14), (0.02, 0.05, 0.20), (-0.12, 0.13, 0.16),
        (-0.17, 0.27, 0.02), (-0.14, 0.17, -0.12), (-0.02, 0.05, -0.20), (0.15, 0.05, -0.18), (0.25, 0.06, -0.02),
        (0.18, 0.08, 0.13), (0.03, 0.14, 0.20), (-0.09, 0.27, 0.13), (-0.105, 0.36, 0.01), (-0.08, 0.26, -0.11),
        (0.04, 0.08, -0.17), (0.20, 0.04, -0.11), (0.34, 0.03, 0.02), (0.33, 0.03, 0.17), (0.23, 0.03, 0.26)]),
}


def peitsche(lage):
    L = LAGEN[lage]
    part = Part(f"whip_drop_{lage}", (0, 0, 0), rects_from_pixels(RECHTS, TEX_P))
    a = np.array(L["knauf"])
    d = np.array(L["richtung"], float)
    d /= np.linalg.norm(d)
    GL = 0.36                                             # Griff: Knauf 0 bis Kopf GL
    drehkoerper(part, a, d, [(-0.030, 0.014), (-0.016, 0.042), (0.014, 0.050), (0.042, 0.031)], "knauf")
    drehkoerper(part, a, d, [(0.030, 0.031), (0.25, 0.030)], "griff")
    drehkoerper(part, a, d, [(0.240, 0.034), (0.250, 0.041), (0.294, 0.041), (0.304, 0.034)], "zwinge")
    drehkoerper(part, a, d, [(0.298, 0.036), (0.325, 0.046), (GL, 0.040)], "kopf")
    # Schnur: beginnt im Kopf des Griffs
    start = [a + d * (GL - 0.03), a + d * (GL + 0.03)]
    P = catmull(start + [np.array(p) for p in L["schnur"]], DS)
    n = len(P)
    s = np.arange(n) * DS
    ges = s[-1]
    r = 0.0400 - 0.0275 * (s / ges) ** 0.80
    P, rest, spalt = fallen(P, r, DS, (a, a + d * GL, 0.036))
    print(f"FALLEN {lage}: Laenge {ges:.2f} m, letzte Bewegung {rest * 1000:.2f} mm, kleinster Spalt {spalt * 1000:.1f} mm")
    # Aufteilen: dicke Schnur (6 Kanten), duennes Ende (4 Kanten), Silberspitze
    teil = int(n * 0.80)
    C, R = ringe_waehlen(P[:teil + 1], r[:teil + 1], 27.0, 0.17)
    ringe, u = querringe(C, R, 6, (0, 0, -1.0))
    st = Streifen(SCHNUR, 24, 128, TEX_P)
    len1 = np.linalg.norm(np.diff(C, axis=0), axis=1)
    st.verteilen(len1, 1.15 * 24 / (2 * np.pi * (R[1:] + R[:-1]) / 2))
    rohr(part, ringe, st.uv(6), (0.05, 0.05))
    zug = n - 5                                           # die letzten Punkte gehoeren der Spitze
    C2, R2 = ringe_waehlen(P[teil - 1:zug + 1], r[teil - 1:zug + 1] * 1.0, 30.0, 0.13)
    ringe2, _ = querringe(C2, R2, 4, u)
    se = Streifen(ENDE, 12, 128, TEX_P)
    len2 = np.linalg.norm(np.diff(C2, axis=0), axis=1)
    se.verteilen(len2, 1.15 * 12 / (2 * np.pi * (R2[1:] + R2[:-1]) / 2))
    rohr(part, ringe2, se.uv(4), (0.05, 0.05))
    e, f = P[zug], P[zug] - P[zug - 3]
    f[1] = max(f[1], 0.0)
    f /= np.linalg.norm(f)
    e = e.copy()
    e[1] = max(e[1], 0.020)
    dk = P[teil] - P[teil - 2]
    dk /= np.linalg.norm(dk)
    drehkoerper(part, P[teil], dk, [(-0.022, r[teil] + 0.002), (-0.010, r[teil] + 0.0085), (0.010, r[teil] + 0.0075), (0.022, r[teil] - 0.001)], "bund", 6)
    drehkoerper(part, e, f, [(-0.024, 0.014), (0.006, 0.0270), (0.044, 0.0215), (0.150, 0.0015)], "spitze", 4, (0.0, 0.02))
    print(f"STREIFEN {lage}: {len(set(m[0] for m in st.merk))} von {len(SCHNUR)}; MODELL-Schnur {len(C)} Ringe")
    return part, dict(schnur=st, ende=se)


def geflecht(phase, winkel, breit, reihe):
    """Zopf aus zwei Bahnen: Stufe je Texel. phase: Texel entlang; winkel: Texel rundum (ganze Zahlen).
    Die Straenge laufen links und rechts schraeg aufeinander zu und tauchen in der Mitte wechselnd untereinander: ein V
    nach dem anderen. Breite Straenge (breit Texel lang) mit zwei Texeln Fuge haengen als Linie zusammen; mit vier
    schmalen Bahnen blieb es ein Wuerfelmuster wie in Runde 1."""
    n = len(reihe)
    b = (winkel // breit) % 2
    a = winkel % breit
    schraeg = np.where(b == 0, a, breit - 1 - a)
    t = np.mod(phase - schraeg + b * (n // 2), n)
    v = np.array(reihe)[t]
    return np.where((schraeg == breit - 1) & (t > 1), v - 1.2, v)


# ein Strang quer: Fuge, Koerper, abgegriffene Kante, Schattenseite
STRANG, STRANG_ENDE = [0.0, 0.0, 1.7, 2.0, 2.4, 3.7, 3.7, 2.4, 1.8, 1.4], [0.0, 0.3, 1.9, 3.6, 3.6, 2.0]


def male_peitsche(feld, strf, flach):
    tex = feld["res"]
    N = np.stack([feld["N"][..., 0], feld["N"][..., 2], -feld["N"][..., 1]], -1)
    ao, sch = feld["werte"][..., 0], feld["werte"][..., 1]
    belegt = feld["obj"] >= 0
    null = np.zeros_like(ao)
    dunkel = null if flach else np.clip(ao + 0.55 * sch, 0, 1)
    licht = null if flach else TB.verlauf(N[..., 1], 0.25, 0.95)
    unten = null if flach else TB.verlauf(-N[..., 1], 0.10, 0.9)
    yy, xx = np.mgrid[0:tex, 0:tex]
    rgb = np.zeros((tex, tex, 3))

    def setzen(m, v, reihe, erlaubt):
        rgb[m] = reihe[TB.stufe_waehlen(v[m], erlaubt)]

    def schatt(v, tief=2.0, hell=0.8):
        return TB.schattieren(v, dunkel, licht, tief=tief, hell=hell) - 1.0 * unten

    for st, breit, reihe in ((strf["schnur"], 12, STRANG), (strf["ende"], 6, STRANG_ENDE)):
        for x, y0, y1, phase in st.merk:
            m = belegt & (xx >= x) & (xx < x + st.breite) & (yy >= y0) & (yy < y1)
            v = geflecht(yy - y0 + phase, xx - x, breit, reihe)
            setzen(m, schatt(v, 1.6, 0.5), LEDER, (0, 1, 2, 3, 4, 5))

    def maske(name):
        x0, y0, x1, y1 = RECHTS[name]
        return belegt & (xx >= x0) & (xx < x1) & (yy >= y0) & (yy < y1), xx - x0, yy - y0
    m, u, v = maske("griff")                              # straffe schraege Lederwicklung, dunkler als die Schnur
    t = np.mod(v * 5 - u * 1.0, 30)
    w = np.where(t < 5, 0.3, np.where(t > 23, 3.2, np.where(t > 14, 2.4, 1.8)))
    setzen(m, schatt(w, 1.6, 0.7), LEDER, (0, 1, 2, 3))
    for name in ("knauf", "kopf", "bund"):                 # genaehtes Leder: ruhig, ein dunkler Saum
        m, u, v = maske(name)
        h = RECHTS[name][3] - RECHTS[name][1]
        w = np.where((v < 2) | (v >= h - 2), 1.0, 2.4)
        setzen(m, schatt(w, 1.6, 1.2), LEDER, (0, 1, 2, 3, 4))
    for name in ("zwinge", "spitze"):                      # Silber: helle Stufen
        m, u, v = maske(name)
        h = RECHTS[name][3] - RECHTS[name][1]
        w = np.full(ao.shape, 6.0)
        if name == "zwinge":
            w = np.where((v < 2) | (v >= h - 2), 4.6, w)
            w = np.where((v == 5) | (v == 8), 4.6, w)
        else:
            w = np.where(v < 5, 5.0, w)
        setzen(m, schatt(w, 1.8, 1.0) - 0.4 * unten, SILBER, (2, 3, 4, 5, 6, 7))
    rgb = TB.ausbluten(rgb, belegt, 4)
    rgb[rgb.sum(-1) == 0] = LEDER[1]
    return rgb


# --- Jagdaxt (nach jagdaxt.py, Fassung a, Issue #1448) -------------------------------------------------------------------
# Eigene Achsen wie dort: z entlang des Stiels, e zur Schneide, y Dicke. Fuer 5 m: Stiel und Kopf dicker (DICK), Haken
# groesser, Kopf etwas groesser, weniger Ecken; Umriss, Absatz, Fase, Schlagmarke und Farben sind dieselben.

TEX_A = 64
DICK = 1.38
RECT_A = {"seite": (0, 0, 40, 36), "auge": (40, 0, 56, 22), "oben": (40, 22, 56, 26), "unten": (40, 26, 56, 30),
          "nacken": (40, 30, 48, 36), "klein": (48, 30, 56, 36), "holz": (0, 36, 40, 48), "griff": (0, 48, 40, 64),
          "schnur": (40, 36, 56, 42), "feder": (40, 42, 48, 60), "ende": (48, 42, 56, 50)}
KOPF_Z, KOPF_F = 0.1330, 1.10                             # der Kopf ist um seine Mitte 10 % groesser
SEITE_E, SEITE_Z = (-0.068, 0.104), (0.050, 0.202)
ZEILEN = (0.0, 0.10, 0.36, 0.64, 0.90, 1.0)
SPALTEN = [(0.000, 0.1090, 0.1570, 0.0128, 0.0, 0.0), (0.024, 0.1100, 0.1565, 0.0092, 0.0, 0.0),
           (0.044, 0.0995, 0.1642, 0.0066, 0.003, 0.001), (0.0665, 0.0755, 0.1800, 0.0048, 0.0085, 0.005),
           (0.0915, 0.0600, 0.1915, 0.0, 0.0185, 0.0110)]
HAKEN = [(-0.006, 0.1360, 0.0165, 0.0098, 0), (-0.019, 0.1362, 0.0112, 0.0074, 0), (-0.0335, 0.1340, 0.0092, 0.0062, 16),
         (-0.0460, 0.1255, 0.0068, 0.0050, 42), (-0.0545, 0.1110, 0.0007, 0.0007, 66)]


def kopf(e, z):
    return e * KOPF_F, KOPF_Z + (z - KOPF_Z) * KOPF_F


def pt(e, y, z):
    """Axt -> gebaute Lage: Stiel entlang x, Schneide nach oben, Dicke zum Betrachter; schon um 35 Grad angehoben."""
    c, s = math.cos(TILT), math.sin(TILT)
    x, h = z - 0.06, e
    return np.array((c * x - s * h, s * x + c * h, y))


def axt():
    part = Part("axe_drop", (0, 0, 0), rects_from_pixels(RECT_A, TEX_A))
    R = part.rects

    def uvs(e, z):
        x0, y0, x1, y1 = R["seite"]
        return (x0 + (x1 - x0) * (e - SEITE_E[0]) / (SEITE_E[1] - SEITE_E[0]),
                y0 + (y1 - y0) * (z - SEITE_Z[0]) / (SEITE_Z[1] - SEITE_Z[0]))

    def uvi(rect, u, v):
        x0, y0, x1, y1 = R[rect]
        return x0 + (x1 - x0) * u, y0 + (y1 - y0) * v

    def stab(profil, rect, n=8, quer=False, spiegel=False, spitz=(0.0, 0.0), streck=1.0):
        ringe = [np.array([pt(r * streck * math.cos(w), r * math.sin(w), z) for w in 2 * np.pi * np.arange(n) / n]) for z, r in profil]
        z0, z1 = profil[0][0], profil[-1][0]

        def uv(i, k, e):
            a, b = k / n, (profil[i + e][0] - z0) / (z1 - z0)
            a = 1 - abs(2 * a - 1) if spiegel else a
            return uvi(rect, b, a) if quer else uvi(rect, a, b)
        rohr(part, ringe, uv, spitz)

    r = 0.0105 * DICK
    stab([(-0.060, r * 0.82), (-0.045, r), (0.172, r), (0.184, r * 0.88)], "holz", quer=True, spitz=(0.05, 0.05))
    g = 0.0112 * DICK
    stab([(-0.054, g * 1.10), (-0.042, g * 1.02), (0.052, g)], "griff", quer=True, spitz=(0.03, 0.0))
    stab([(0.0480, g), (0.0500, g * 1.16), (0.0560, g * 1.16), (0.0580, g)], "schnur", n=8, quer=True)
    q = 1.18
    stab([(kopf(0, z)[1], rr * q) for z, rr in ((0.1030, 0.0126), (0.1058, 0.0142), (0.1330, 0.0136), (0.1602, 0.0142), (0.1630, 0.0126))],
         "auge", n=8, spiegel=True, streck=1.10)
    # Blatt: Wange und Schneide
    seiten = {}
    for sg in (1, -1):
        g_ = []
        for si, (e, z0, z1, dd, b0, b1) in enumerate(SPALTEN):
            reihe = []
            for i, t in enumerate(ZEILEN):
                k = 2 * t - 1
                ee, zz = kopf(e - (b0 if k < 0 else b1) * k * k, z0 + (z1 - z0) * t)
                if si == len(SPALTEN) - 1 and sg == -1:
                    reihe.append(seiten[1][-1][i])
                    continue
                y = sg * dd * 1.45 * (0.55 if t in (0.0, 1.0) else 1.0)
                reihe.append((part.bm.verts.new(G(V(*pt(ee, y, zz)))), uvs(ee, zz)))
            g_.append(reihe)
        seiten[sg] = g_
    faces = []
    ns, nz = len(SPALTEN) - 1, len(ZEILEN) - 1
    for sg in (1, -1):
        g_ = seiten[sg]
        for s in range(ns):
            for i in range(nz):
                f = [g_[s][i], g_[s + 1][i], g_[s + 1][i + 1], g_[s][i + 1]]
                faces.append(part._face([p[0] for p in f], [p[1] for p in f]))
    a, b = seiten[1], seiten[-1]
    for i, rect in ((0, "unten"), (nz, "oben")):
        for s in range(ns):
            f, w = [a[s][i], a[s + 1][i], b[s + 1][i], b[s][i]], [(s / ns, 0), ((s + 1) / ns, 0), ((s + 1) / ns, 1), (s / ns, 1)]
            if s == ns - 1:
                f, w = [f[0], f[1], f[3]], [w[0], (1, 0.5), w[3]]
            faces.append(part._face([p[0] for p in f], [uvi(rect, *x) for x in w]))
    for i in range(nz):
        faces.append(part._face([p[0] for p in (a[0][i], a[0][i + 1], b[0][i + 1], b[0][i])], [uvi("klein", 0.5, 0.5)] * 4))
    bmesh.ops.recalc_face_normals(part.bm, faces=faces)
    # Haken: geschmiedeter Vierkant, laeuft in eine Spitze aus
    ringe, w = [], []
    for e, z, h, br, neig in HAKEN:
        c, s = math.cos(math.radians(neig)), math.sin(math.radians(neig))
        ring, u = [], []
        for y, x in ((-1, -0.55), (-1, 0.55), (-0.3, 1), (0.3, 1), (1, 0.55), (1, -0.55), (0.3, -1), (-0.3, -1))[::1]:
            ee, zz = kopf(e * 1.10 - s * x * h * 1.12, z + c * x * h * 1.12)
            ring.append(pt(ee, y * br * 1.5, zz))
            u.append(uvs(ee, zz))
        ringe.append(np.array(ring))
        w.append(u + [u[0]])
    rohr(part, ringe, lambda i, k, e: w[i + e][k], (0.0, 0.02))
    # Schaftfedern
    for sg in (1, -1):
        ringe = []
        for z, h in ((0.1060, 0.0066), (0.0790, 0.0052), (0.0690, 0.0016)):
            ringe.append(np.array([pt(-h, sg * 0.0115, z), pt(h, sg * 0.0115, z), pt(h * 0.8, sg * 0.0172, z), pt(-h * 0.8, sg * 0.0172, z)]))
        qv = [0.0, 1.0, 0.86, 0.14, 0.0]
        zz = [0.0, 0.72, 1.0]
        rohr(part, ringe, lambda i, k, e: uvi("feder", qv[k], zz[i + e]), (0.0, 0.0))
    return part, None


def male_axt(feld, _, flach):
    tex = feld["res"]
    c, s = math.cos(TILT), math.sin(TILT)
    wx, wy, wz = feld["P"][..., 0], feld["P"][..., 2], -feld["P"][..., 1]
    z, e, y = c * wx + s * wy + 0.06, -s * wx + c * wy, wz
    nx, ny, nz = feld["N"][..., 0], feld["N"][..., 2], -feld["N"][..., 1]
    ne = -s * nx + c * ny
    ao, sch = feld["werte"][..., 0], feld["werte"][..., 1]
    belegt = feld["obj"] >= 0
    null = np.zeros_like(ao)
    dunkel = null if flach else np.clip(ao + 0.4 * sch, 0, 1)
    licht = null if flach else TB.verlauf(ny, 0.35, 0.85)
    unten = null if flach else TB.verlauf(-ny, 0.25, 0.85)
    yy, xx = np.mgrid[0:tex, 0:tex]
    rgb = np.zeros((tex, tex, 3))

    def maske(*namen):
        m = np.zeros_like(belegt)
        for name in namen:
            x0, y0, x1, y1 = RECT_A[name]
            m |= belegt & (xx >= x0) & (xx < x1) & (yy >= y0) & (yy < y1)
        return m

    def setzen(m, v, reihe, erlaubt):
        rgb[m] = reihe[TB.stufe_waehlen(v[m], erlaubt)]
    ek, zk = e / KOPF_F, KOPF_Z + (z - KOPF_Z) / KOPF_F
    # Eisen: dunkle ruhige Wange, zur Schneide etwas heller
    eis = 2.2 + 0.8 * TB.verlauf(ek, 0.016, 0.060) + (0 if flach else 0.5) * TB.verlauf(zk, 0.10, 0.17)
    eis = np.where(maske("auge", "nacken"), 3.7, eis)             # Auge heller als die Wange, wie bei der Jagdaxt A
    eis = TB.schattieren(eis, dunkel, licht, tief=2.2, hell=1.3) - 1.0 * unten
    setzen(maske("seite", "auge", "nacken", "oben", "unten", "klein"), eis, EISEN, (1, 2, 3, 4, 5))
    setzen(maske("feder"), np.where(np.abs(z - 0.082) < 0.0022, 2.0, 4.4) - 1.2 * dunkel, EISEN, (2, 3, 4))
    # Haken heller als das Auge, Spitze blank: er muss vor dunklem Boden stehen
    hk = maske("seite") & (ek < -0.020)
    setzen(hk, 4.3 + 1.6 * TB.verlauf(-ek, 0.040, 0.056) - 1.2 * unten + 0.6 * licht, EISEN, (3, 4, 5, 6))
    # Schneide: geschliffene Fase, dunkler Absatz davor, hellste Linie aussen
    sp = SPALTEN[-1]
    t = np.clip((zk - sp[1]) / (sp[2] - sp[1]), 0, 1)
    k = 2 * t - 1
    ab = sp[0] - np.where(k < 0, sp[4], sp[5]) * k * k - ek
    fase = maske("seite") & (ek > 0.03) & (ab < 0.0250)
    v = 6.2 - (0 if flach else 1.0) * TB.verlauf(zk, 0.105, 0.080)
    v = np.where(ab < 0.0085, 7.0, v)
    setzen(fase, v, EISEN, (5, 6, 7))
    rgb[maske("seite") & (ek > 0.03) & (ab >= 0.0250) & (ab < 0.0305)] = EISEN[1 if not flach else 2]
    for name in ("oben", "unten"):
        rgb[maske(name) & (ek > 0.069)] = EISEN[6 if name == "oben" else 5]
    # Schlagmarke: kleines eingeschlagenes Kreuz
    x0, y0, x1, y1 = RECT_A["seite"]
    eh, zh = kopf(0.0405, 0.1335)
    cx = int(x0 + (x1 - x0) * (eh - SEITE_E[0]) / (SEITE_E[1] - SEITE_E[0]))
    cy = int(y0 + (y1 - y0) * (zh - SEITE_Z[0]) / (SEITE_Z[1] - SEITE_Z[0]))
    for dx, dy in [(0, j) for j in (-3, -2, -1, 0, 1)] + [(-1, 0), (1, 0)]:
        rgb[cy + dy, cx + dx] = EISEN[1]
        if (dx, dy) not in ((0, -1), (-1, 0)):
            rgb[cy + dy, cx + dx + (2 if dy == 0 and dx == 0 else 1)] = EISEN[5]      # helle Kante des Einschlags
    # Holz: Maserung laengs
    w = np.arctan2(y, e)
    m = maske("holz")
    bahn = np.floor((yy - RECT_A["holz"][1]))
    hv = np.array([1.6, 2.9, 2.2, 1.2, 2.8, 2.0, 3.0, 1.4, 2.4, 2.9, 1.6, 2.4])[np.clip(bahn, 0, 11).astype(int)]
    setzen(m, TB.schattieren(hv, dunkel, licht, tief=2.0, hell=0.9) - 0.8 * unten, HOLZ, (1, 2, 3, 4))
    # Griff: schraege Lederwicklung in Texeln
    m = maske("griff")
    gx, gy = xx - RECT_A["griff"][0], yy - RECT_A["griff"][1]
    lage = np.mod(gx + gy // 4, 5)
    gv = np.array([0.3, 1.4, 2.0, 2.6, 3.2])[lage]
    setzen(m, TB.schattieren(gv, dunkel, licht, tief=1.4, hell=0.9) - 0.7 * unten, HOLZ, (0, 1, 2, 3, 4))
    m = maske("schnur")
    setzen(m, 3.6 + 1.2 * licht - 1.2 * unten - dunkel, HOLZ, (1, 2, 3, 4))
    rgb = TB.ausbluten(rgb, belegt, 4)
    rgb[rgb.sum(-1) == 0] = EISEN[1]
    return rgb


# --- Keule (aus Runde 1) ------------------------------------------------------------------------------------------------

TEX_K = 64


LEATHER = WAF["Waffe Holz"][[0, 1, 3, 5]]
WOOD = WAF["Waffe Holz"][[1, 3, 4, 5, 6]]
IRON = WAF["Waffe Stahl"][[1, 2, 3, 5]]
BRASS = WAF["Waffe Messing"][[1, 2, 3, 4, 6]]


def stufen_maler(colors, fn, frame=None):
    """Maler: fn(U, V) -> Helligkeit 0..1 (wird auf Stufen der Reihe gerastert); frame=(Breite, Index) Rand in fester Stufe."""
    n = len(colors)

    def f(U, V_):
        t = fn(U, V_)
        idx = np.clip(np.floor(t * n), 0, n - 1).astype(int)
        if frame:
            w, ci = frame
            idx = np.where((U < w) | (U > 1 - w) | (V_ < w) | (V_ > 1 - w), ci, idx)
        return colors[idx]
    return f


def grid_rects(names):
    return {nm: ((i % 4) * 16, (i // 4) * 16, (i % 4) * 16 + 16, (i // 4) * 16 + 16) for i, nm in enumerate(names)}


def make_atlas(rects, painters):
    arr = np.zeros((TEX_K, TEX_K, 3))
    arr[:] = WAF["Waffe Schwarz"][0]
    for nm, (x0, y0, x1, y1) in rects.items():
        h, w = y1 - y0, x1 - x0
        U, V_ = np.meshgrid((np.arange(w) + .5) / w, (np.arange(h) + .5) / h)
        arr[y0:y1, x0:x1] = painters[nm](U, V_)
    return arr


def ring_x(x, r, n, cy=0.0, cz=0.0):
    """Ring um die x-Achse; Ecke k=n/4 liegt oben (u = 0,25 ist oben)."""
    return [V(x, cy + r * math.sin(2 * math.pi * k / n), cz + r * math.cos(2 * math.pi * k / n)) for k in range(n)]


def lathe_x(part, profile, n, rect, cy=0.0, cz=0.0):
    return part.loft([ring_x(x, r, n, cy, cz) for x, r in profile], rect)


def wood_r(profile, x):
    for (x0, r0), (x1, r1) in zip(profile, profile[1:]):
        if x0 <= x <= x1:
            return r0 + (r1 - r0) * (x - x0) / (x1 - x0)
    return profile[-1][1]


def to_file_axes(part):
    """liegend (x Laenge, y oben, z Betrachter) -> Datei (Laenge +z, y oben, breite Seite nach +-x)."""
    for v in part.bm.verts:
        g = to_game(v.co)
        v.co = G(V(-g.z, g.y, g.x))
    # Seitenwechsel dreht die Reihenfolge der Ecken nicht (Drehung um y um 90 Grad), Normalen bleiben richtig.


def recentre(part):
    pts = [to_game(v.co) for v in part.bm.verts]
    lo = V(min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts))
    hi = V(max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts))
    d = V(-(lo.x + hi.x) / 2, -lo.y, -(lo.z + hi.z) / 2)
    for v in part.bm.verts:
        g = to_game(v.co)
        v.co = G(V(g.x, g.y, g.z) + d)


CLUB_HEAD = [(-0.12, 0.036), (0.02, 0.064), (0.18, 0.098), (0.32, 0.118), (0.40, 0.092), (0.43, 0.04)]


def club_atlas():
    rects = grid_rects(["wood", "band", "grip", "pommel"])
    # Holzkopf: u Umfang (0,25 oben), v entlang. Oben hell, unten dunkel; zum Griff hin dunkler (Verdeckung), Maserung in u.
    wood = lambda U, V_: 0.5 + 0.34 * np.sin(2 * np.pi * U) - 0.2 * np.clip((0.25 - V_) / 0.25, 0, 1) \
        + 0.12 * (((U * 8) % 1.0) < 0.35) + 0.1 * (V_ > 0.9)
    band = lambda U, V_: 0.48 + 0.36 * np.sin(2 * np.pi * U) + 0.14 * (V_ > 0.8) - 0.16 * (V_ < 0.2)
    grip = lambda U, V_: 0.45 + 0.28 * np.sin(2 * np.pi * U) + 0.22 * (((V_ * 7 + U * 1.0) % 1.0) < 0.45) \
        - 0.2 * (V_ < 0.12)
    pommel = lambda U, V_: 0.5 + 0.3 * np.sin(2 * np.pi * U) + 0.2 * (V_ > 0.5) - 0.2 * (V_ < 0.15)
    p = {"wood": stufen_maler(WOOD, wood), "band": stufen_maler(IRON, band), "grip": stufen_maler(LEATHER, grip),
         "pommel": stufen_maler(BRASS, pommel)}
    return rects, make_atlas(rects, p)


def build_club():
    part = Part("club_drop", (0, 0, 0), rects_from_pixels(club_atlas()[0], TEX_K))
    lathe_x(part, [(-0.42, 0.03), (-0.40, 0.05), (-0.35, 0.054), (-0.31, 0.038)], 8, "pommel")
    lathe_x(part, [(-0.32, 0.034), (-0.12, 0.034)], 8, "grip")
    lathe_x(part, CLUB_HEAD, 8, "wood")
    for x0, x1 in ((0.0, 0.06), (0.15, 0.21), (0.29, 0.35)):
        for x in (x0,):
            r = max(wood_r(CLUB_HEAD, x0), wood_r(CLUB_HEAD, x1)) + 0.012
            lathe_x(part, [(x0, r), (x1, r)], 8, "band")
    to_file_axes(part)
    recentre(part)
    return [part]


def baue_keule(ordner):
    name = "club_drop"
    bpy.ops.wm.read_factory_settings(use_empty=True)
    rects, arr = club_atlas()
    bild = save_image(name, arr, os.path.join(ordner, name + ".png"))
    mat = export_material(name, bild)
    coll = bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(coll)
    objs = [p.build(coll, mat, smooth=False) for p in build_club()]
    bpy.context.view_layer.update()
    export_glb(objs, os.path.join(ordner, name + ".glb"))
    tris = sum(len(o.data.polygons) for o in objs)
    print(f"MODELL {name}: {tris} Dreiecke, {len({tuple(c) for c in arr.reshape(-1, 3).astype(int)})} Farben")


# --- Zusammenbauen ------------------------------------------------------------------------------------------------------

def in_datei(ob):
    """gesehene Lage (35 Grad angehoben) -> Dateiachsen (Laenge +z, y oben, Breitseite +-x), Fuss auf 0, sonst mittig."""
    c, s = math.cos(TILT), math.sin(TILT)
    pts = []
    for v in ob.data.vertices:
        g = to_game(v.co)
        pts.append((-g.z, -s * g.x + c * g.y, c * g.x + s * g.y))
    pts = np.array(pts)
    lo, hi = pts.min(0), pts.max(0)
    d = np.array((-(lo[0] + hi[0]) / 2, -lo[1], -(lo[2] + hi[2]) / 2))
    for v, p in zip(ob.data.vertices, pts + d):
        v.co = G(V(*p))
    ob.data.update()


# Name der Datei -> (Bauer, Maler, Texturgroesse, Weite der Verdeckung im Baumass, Massstab, Name von Netz und Textur)
MODELLE = {"axe_drop": (axt, male_axt, TEX_A, 0.030, 3.2, "axe_drop"),
           "whip_drop": (lambda: peitsche("b"), male_peitsche, TEX_P, 0.085, 1.0, "whip_drop_b"),
           "whip_drop_a": (lambda: peitsche("a"), male_peitsche, TEX_P, 0.085, 1.0, "whip_drop_a")}

# --- Pistole und Pfahl-Armbrust: die Stuecke in der Hand -----------------------------------------------------------------

# Name der Datei -> (Datei in der Hand, (Massstab quer, Massstab hoch), Kippung um die Laengsachse in Grad)
AUS_HAND = {"pistol_drop": ("pistol.glb", (1.8, 1.4), 0.0),
            "crossbow_drop": ("stake_crossbow_loaded.glb", (1.0, 1.35), 50.0)}

VORGABE = ("club_drop", "axe_drop", "whip_drop", "pistol_drop", "crossbow_drop")


def baue_aus_hand(datei, ordner):
    quelle, (quer, hoch), kippen = AUS_HAND[datei]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=os.path.join(ROOT, "assets", "models", quelle))
    teile = sorted((o for o in bpy.context.scene.objects if o.type == "MESH"), key=lambda o: o.name)
    bpy.ops.object.select_all(action="DESELECT")
    for o in teile:
        o.select_set(True)
    bpy.context.view_layer.objects.active = teile[0]
    bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    # In Blender ist die Laenge der Datei -y und oben +z (der Export dreht auf +Y oben).
    ob.scale = (quer, 1.0, hoch)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    ob.rotation_mode = "XYZ"                                # der Import stellt auf Quaternion
    ob.rotation_euler = (0.0, math.radians(kippen), 0.0)
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=False)
    ob.name = ob.data.name = datei
    bild, = [i for i in bpy.data.images if i.size[0] > 0]
    ob.data.materials.clear()                              # ein Material fuer alles, Textur ohne Filterung
    ob.data.materials.append(export_material(datei, bild))
    for f in ob.data.polygons:
        f.material_index = 0
    export_glb([ob], os.path.join(ordner, datei + ".glb"))
    p = np.array([tuple(to_game(v.co)) for v in ob.data.vertices])
    m = p.max(0) - p.min(0)
    print(f"MODELL {datei}: {len(ob.data.polygons)} Flaechen aus {quelle}, Masse x {m[0]:.3f} y {m[1]:.3f} z {m[2]:.3f}")


def baue(datei, ordner, flach=False):
    bauer, maler, tex, weite, mass, name = MODELLE[datei]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    part, extra = bauer()
    offen = sum(1 for k in part.bm.edges if len(k.link_faces) != 2)
    assert offen == 0, f"{offen} Kanten nicht geschlossen"
    ob = part.build(bpy.context.scene.collection, bpy.data.materials.new("leer"), smooth=False)
    bpy.context.view_layer.update()
    # Der Boden wirft keinen Schatten: Beute schwebt. Licht von oben wie im Bild.
    ao = TB.ao_ecken([ob], strahlen=64, weite=weite, versatz=0.0008)
    sch = TB.schlagschatten_ecken([ob], [ob], (0, 0, 1), weite=weite * 2, versatz=0.0008)
    feld = TB.backen([ob], tex, {ob.name: np.stack([ao[ob.name], sch[ob.name]], 1)})
    rgb = maler(feld, extra, flach)
    bild = save_image(name, rgb, os.path.join(ordner, name + ".png"))  # der Dateiname steht in der .glb
    ob.data.materials[0] = export_material(name, bild)
    in_datei(ob)
    for v in ob.data.vertices:
        v.co = v.co * mass
    export_glb([ob], os.path.join(ordner, datei + ".glb"))
    p = np.array([tuple(to_game(v.co)) for v in ob.data.vertices])
    m = p.max(0) - p.min(0)
    print(f"MODELL {datei}: {len(ob.data.polygons)} Dreiecke, Masse x {m[0]:.3f} y {m[1]:.3f} z {m[2]:.3f}, "
          f"Massstab im Spiel {0.8 / m.max():.3f}, {len({tuple(c) for c in rgb.reshape(-1, 3).astype(int)})} Farben")


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:]
    ziel = os.path.abspath(args[0])
    os.makedirs(ziel, exist_ok=True)
    namen = [a for a in args[1:] if a != "--flach"]
    unbekannt = [n for n in namen if n != "club_drop" and n not in MODELLE and n not in AUS_HAND]
    assert not unbekannt, f"unbekannte Modelle: {unbekannt}"
    for n in namen or VORGABE:
        if n == "club_drop":
            baue_keule(ziel)
        elif n in AUS_HAND:
            baue_aus_hand(n, ziel)
        else:
            baue(n, ziel, "--flach" in args)
