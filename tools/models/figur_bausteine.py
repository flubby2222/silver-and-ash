"""Bausteine fuer Figuren (Haarstraehne mit Welle und Locke, Guertel und Taille, Hand mit Griff-Pose, Scheitel-Streifen).

Entstanden aus dem Jaeger (Runde 14, Issue #938), gedacht fuer jede weitere Figur. Alle Funktionen arbeiten mit numpy-Arrays
in Spielachsen (x rechts, y oben, z vorn; Meter) und kennen keine Figur: Koerperform, Masse und Farben kommen als Parameter.
Nur `streifen_per_strahl` braucht Blender (bpy, mathutils); alles andere laeuft auch in normalem Python.

Netze: Die Funktionen schreiben in ein Objekt mit `add(p)`, `grid(rows, wrap, cap0, cap1)`, `v` und `f` – entweder `Netz`
aus diesem Modul oder ein gleich gebautes (z. B. `M` aus den Jaeger-Skripten).

Einbinden aus einem Erzeuger-Skript (Blender laedt keine Module aus tools/ von selbst):
    import sys; sys.path.insert(0, "<repo>/tools/models"); import figur_bausteine as FB

Uebersicht und Ablauf fuer eine neue Figur: tools/models/README.md
"""
import math

import numpy as np

# ---------------------------------------------------------------------------------------------------------------------------
# Grundlagen
# ---------------------------------------------------------------------------------------------------------------------------


def sst(a, b, x):
    """Glatter Uebergang 0 -> 1 zwischen a und b (a > b kehrt um). Arbeitet elementweise."""
    t = np.clip((np.asarray(x, float) - a) / (b - a), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def nrm(v):
    v = np.asarray(v, float)
    return v / np.linalg.norm(v)


def spiel_zu_blender(p):
    """Spielachsen (x, y oben, z vorn) -> Blender (x, -z, y)."""
    p = np.asarray(p, float)
    return np.stack([p[..., 0], -p[..., 2], p[..., 1]], axis=-1)


def blender_zu_spiel(p):
    p = np.asarray(p, float)
    return np.stack([p[..., 0], p[..., 2], -p[..., 1]], axis=-1)


class Netz:
    """Minimales Netz: Ecken und Vierecke/Dreiecke; grid() verbindet Reihen von Punkten."""

    def __init__(self):
        self.v = []
        self.f = []

    def add(self, p):
        self.v.append((float(p[0]), float(p[1]), float(p[2])))
        return len(self.v) - 1

    def grid(self, rows, wrap=False, wrapr=False, cap0=False, cap1=False, flip=False):
        idx = [[self.add(p) for p in row] for row in rows]
        nr, nc = len(idx), len(idx[0])
        for r in range(nr if wrapr else nr - 1):
            r2 = (r + 1) % nr
            for c in range(nc if wrap else nc - 1):
                c2 = (c + 1) % nc
                q = (idx[r][c], idx[r][c2], idx[r2][c2], idx[r2][c])
                self.f.append(q[::-1] if flip else q)
        for cap, row in ((cap0, idx[0]), (cap1, idx[-1])):
            if cap:
                ctr = self.add(np.mean([self.v[i] for i in row], axis=0))
                for c in range(nc):
                    t = (row[c], row[(c + 1) % nc], ctr)
                    self.f.append(t[::-1] if flip else t)


def quader(netz, c, ex, ey, ez):
    """Quader um die Mitte c mit den halben Kantenvektoren ex, ey, ez (duerfen schraeg stehen)."""
    c = np.asarray(c, float)
    idx = []
    for sx in (-1, 1):
        for sy in (-1, 1):
            for sz in (-1, 1):
                idx.append(netz.add(tuple(c + ex * sx + ey * sy + ez * sz)))
    for f in ((0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)):
        netz.f.append(tuple(idx[k] for k in f))


# ---------------------------------------------------------------------------------------------------------------------------
# Haar: Straehne als flaches Band, S-Welle mit eingedrehter oder ausgedrehter Spitze
# ---------------------------------------------------------------------------------------------------------------------------


def richtungen(phi_grad):
    """Fuer eine Straehne am Azimut phi (0 = vorn, Grad): (aussen, quer) als waagerechte Einheitsvektoren."""
    ph = math.radians(phi_grad)
    return np.array((math.sin(ph), 0.0, math.cos(ph))), np.array((math.cos(ph), 0.0, -math.sin(ph)))


def welle_mit_locke(P, aussen, quer, amp=1.0, phase=0.0, eindrehen=1, welle_quer=0.017, welle_aussen=0.007,
                    huelle=None, locke_aus=0.024, locke_ein=0.014, locke_hoch=0.009, locke_ab=0.45, perioden=1.0):
    """Biegt die Mittellinie P (n x 3) einer Straehne:
    - S-Welle quer (welle_quer) und leicht nach aussen (welle_aussen), `perioden` volle Wellen ueber die Laenge;
    - ab `locke_ab` (Anteil der Laenge) dreht sich die Spitze nach aussen (eindrehen=+1, um locke_aus) oder zum Kopf hin
      (eindrehen=-1, um locke_ein) und hebt sich um locke_hoch.
    huelle: Gewicht der Welle je Punkt (Standard: oben am Ansatz ruhig, ab 12 % voll)."""
    n = len(P)
    s = np.linspace(0.0, 1.0, n)
    env = sst(0.12, 0.45, s) if huelle is None else np.asarray(huelle, float)
    w = 2 * math.pi * perioden * s + phase
    P = P + quer[None, :] * (welle_quer * amp * env * np.sin(w))[:, None]
    P = P + aussen[None, :] * (welle_aussen * amp * env * np.cos(w))[:, None]
    tip = sst(locke_ab, 1.0, s)
    out = (locke_aus if eindrehen > 0 else -locke_ein) * amp
    return P + aussen[None, :] * (out * tip ** 1.6)[:, None] + np.array((0.0, 1.0, 0.0))[None, :] * (locke_hoch * amp * tip ** 1.8)[:, None]


def band_entlang(netz, P, aussen, breite, verdrehung=0.0, dicke=0.0050, spitze_min=0.16):
    """Straehne als Band mit Rautenquerschnitt entlang P; breite = halbe Breite am Ansatz, die Spitze verjuengt sich bis
    spitze_min (nicht spitz: eine Locke soll als Drehung lesbar bleiben, nicht als Stachel). verdrehung: Drehung des
    Bandes zur Spitze hin (Vorzeichen = Richtung). Liefert nichts, schreibt in netz (geschlossen mit Spitzenkappe)."""
    n = len(P)
    s = np.linspace(0.0, 1.0, n)
    T = np.gradient(P, axis=0)
    T /= np.linalg.norm(T, axis=1)[:, None]
    taper = np.maximum(1.0 - 0.82 * sst(0.50, 1.0, s) ** 1.3, spitze_min) * (0.5 + 0.5 * sst(0.0, 0.25, s))
    twist = verdrehung * 0.35 * sst(0.3, 1.0, s)
    rows = []
    for i in range(n):
        N = aussen - T[i] * (aussen @ T[i])
        N /= np.linalg.norm(N)
        B = np.cross(T[i], N)
        c, sn = math.cos(twist[i]), math.sin(twist[i])
        row = []
        for u0, v0 in ((1, 0), (0, 1), (-1, 0), (0, -1)):
            u, v = u0 * breite * taper[i], v0 * dicke * min(1.0, taper[i] * 1.6)
            row.append(tuple(P[i] + B * (u * c - v * sn) + N * (u * sn + v * c)))
        rows.append(row)
    netz.grid(rows, wrap=True, cap1=True)


def _abtasten(P, s):
    """Mittellinie P (n x 3, gleichmaessig ueber 0..1) an den Stellen s linear abtasten."""
    n = len(P)
    x = np.clip(np.asarray(s, float), 0.0, 1.0) * (n - 1)
    i = np.minimum(np.floor(x).astype(int), n - 2)
    f = (x - i)[..., None]
    return P[i] * (1 - f) + P[i + 1] * f


def band_flach(netz, P, aussen, breite, dicke=0.0022, woelbung=0.0035, neigung=0.0, hoch=None, zacken=2, kerbe=0.10,
               spitze=0.60, wurzel=0.55):
    """Straehne als flaches, quer gewoelbtes Band (Linsenquerschnitt: 5 Ecken oben, 3 unten), fuer Haar aus breiten
    Baendern, die sich wie Dachziegel ueberlappen. Anders als band_entlang keine runde Spitze: das Ende laeuft in
    `zacken` Spitzen aus (1 = schraeg abgeschnitten, 2 oder 3 Zacken), die Kerben sind `kerbe` der Laenge tief.
      breite    halbe Breite in voller Breite (Meter); an der Wurzel `wurzel`-fach, an der Spitze `spitze`-fach
      dicke     halbe Dicke in der Mitte; die Kanten laufen duenn aus
      woelbung  wie weit die Kanten zum Kopf hin zurueckliegen (Wölbung quer)
      neigung   Kippung quer in rad: die Kante in Richtung `hoch` (waagerechter Vektor) liegt hoeher – so legt sich
                ein Band ueber das naechste wie ein Dachziegel
    Schreibt in netz und gibt je neuer Flaeche die Lage entlang des Bandes zurueck (0 = Wurzel, 1 = Spitze), etwa fuer
    ein dunkleres Material am Ansatz. Die Wurzel bleibt offen (sie steckt in der Haarkappe), die Spitze ist geschlossen."""
    A = [(-1.0, 1), (-0.5, 1), (0.0, 1), (0.5, 1), (1.0, 1), (0.5, -1), (0.0, -1), (-0.5, -1)]
    if zacken == 1:
        L = {a: 1 - kerbe * (1 - a) / 2 for a in (-1.0, -0.5, 0.0, 0.5, 1.0)}
    elif zacken == 3:
        L = {-1.0: 0.97, -0.5: 1 - kerbe, 0.0: 1.0, 0.5: 1 - kerbe, 1.0: 0.97}
    else:
        L = {-1.0: 1 - 0.8 * kerbe, -0.5: 1.0, 0.0: 1 - kerbe, 0.5: 1.0, 1.0: 1 - 0.8 * kerbe}
    n = len(P)
    s = np.linspace(0.0, 1.0, n)
    T = np.gradient(P, axis=0)
    T /= np.linalg.norm(T, axis=1)[:, None]
    seite = 1.0
    rows = []
    for i in range(n):
        row = []
        for a, oben in A:
            sj = s[i] * (1 - (1 - L[a]) * s[i] ** 3)
            c = _abtasten(P, sj)
            t = _abtasten(T, sj)
            t = t / np.linalg.norm(t)
            N = aussen - t * (aussen @ t)
            N /= np.linalg.norm(N)
            B = np.cross(t, N)
            if hoch is not None and i == 0:
                seite = 1.0 if B @ hoch >= 0 else -1.0
            w = breite * (wurzel + (1 - wurzel) * sst(0.0, 0.25, sj)) * (1 - (1 - spitze) * sst(0.55, 1.0, sj))
            v = (dicke if oben > 0 else -0.5 * dicke) * (1 - a * a) - woelbung * a * a + math.tan(neigung) * w * a * seite
            row.append(tuple(c + B * (a * w) + N * v))
        rows.append(row)
    f0 = len(netz.f)
    netz.grid(rows, wrap=True, cap1=True)
    lage = []
    for k in range(len(netz.f) - f0):
        r = min(k // len(A), n - 2)
        lage.append(float((s[r] + s[r + 1]) / 2) if k < (n - 1) * len(A) else 1.0)
    return lage


def winkel_diff(a, b):
    """Kleinster Unterschied zweier Winkel in Grad (-180..180)."""
    return ((a - b + 180.0) % 360.0) - 180.0


def streifen_per_strahl(objekt, strahlen, breiten, abheben=0.0018):
    """Legt einen schmalen Streifen (z. B. Scheitel als Hautlinie) auf die Oberflaeche eines Blender-Objekts.
    strahlen: Liste (ursprung, richtung, quer) in Spielachsen; quer gibt grob die Richtung entlang des Streifens an,
    die Breite liegt senkrecht dazu. breiten: halbe Breite je Strahl. Strahlen ohne Treffer fallen weg.
    Rueckgabe: Reihen [[links, rechts], ...] fuer netz.grid (Spielachsen)."""
    import bpy
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree
    bvh = BVHTree.FromObject(objekt, bpy.context.evaluated_depsgraph_get())
    mw = objekt.matrix_world
    inv = mw.inverted()
    rows = []
    for (o_g, d_g, laengs), w in zip(strahlen, breiten):
        o_b, d_b = spiel_zu_blender(o_g), spiel_zu_blender(d_g)
        loc, n, _, _ = bvh.ray_cast(inv @ Vector(o_b), inv.to_3x3() @ Vector(d_b), 1.0)
        if loc is None:
            continue
        q = blender_zu_spiel(np.array(mw @ loc))
        n = nrm(blender_zu_spiel(np.array(mw.to_3x3() @ n)))
        if n @ nrm(d_g) > 0:
            n = -n
        side = nrm(np.cross(n, laengs))
        c = q + n * abheben
        rows.append([tuple(c + side * w), tuple(c - side * w)])
    return rows


# ---------------------------------------------------------------------------------------------------------------------------
# Taille: Guertel mit Senke vorn, Schnalle als Rahmen, Kleidung darunter eingeschnuert mit gezielten Faltenkanten
# ---------------------------------------------------------------------------------------------------------------------------


def senke_vorn(th, tiefe):
    """Absenkung einer waagerechten Linie (Guertel, Saum) zur Vorderseite hin; th = Azimut in rad, 0 = vorn."""
    return tiefe * (0.5 + 0.5 * np.cos(th)) ** 2


def radial_ziehen(P, gewicht, ziel_radius):
    """Zieht Punkte waagerecht zur Achse hin oder weg, bis auf ziel_radius(winkel, y) (Gewicht 0..1 je Punkt).
    Damit sitzt Kleidung unter dem Guertel eng an der Koerperform (Einschnueren)."""
    shp = P.shape
    Q = P.reshape(-1, 3).copy()
    ww = np.broadcast_to(gewicht, shp[:-1]).reshape(-1)
    k = ww > 1e-4
    if k.any():
        ang = np.arctan2(Q[k, 0], Q[k, 2])
        rt = ziel_radius(ang, Q[k, 1])
        rc = np.hypot(Q[k, 0], Q[k, 2])
        f = 1 + (rt / rc - 1) * ww[k]
        Q[k, 0] *= f
        Q[k, 2] *= f
    return Q.reshape(shp)


def faltenkanten(th, kanten, breite=0.13):
    """Gewicht 0..1 fuer Faltenkanten an den Azimuten `kanten` (rad, beidseitig gespiegelt), dreieckig ueber `breite`."""
    d = np.zeros_like(np.asarray(th, float))
    for c in kanten:
        d += np.maximum(0.0, 1 - np.abs(np.abs(th) - c) / breite)
    return d


def radial_heraus(P, weg, min_r=0.05):
    """Schiebt Punkte waagerecht um `weg` Meter nach aussen (Falten aufwerfen)."""
    r = np.hypot(P[..., 0], P[..., 2])
    f = 1 + weg / np.maximum(r, min_r)
    P = P.copy()
    P[..., 0] *= f
    P[..., 2] *= f
    return P


def guertel_ringe(spalten, y_mitte, halbe_hoehe, senke, radius, abstand, wulst=0.0025):
    """Drei Ringe (unten, Mitte, oben) eines Guertels um einen Koerper. radius(th, y) = Radius der Koerperoberflaeche,
    abstand = Luft zwischen Koerper und Guertel. Die Mitte steht um `wulst` vor (Leder wirkt gerundet).
    Rueckgabe: Liste von drei (spalten x 3)-Arrays; th = 0 (vorn) liegt bei spalten // 2."""
    th = np.linspace(-np.pi, np.pi, spalten, endpoint=False)
    rows = []
    for dy, dr in ((-halbe_hoehe, 0.0), (0.0, wulst), (halbe_hoehe, 0.0)):
        y = y_mitte + dy - senke_vorn(th, senke)
        rr = radius(th, y) + abstand + dr
        rows.append(np.stack([rr * np.sin(th), y, rr * np.cos(th)], axis=1))
    return rows


def guertel_anliegend(spalten, y_mitte, halbe_hoehe, senke, radius, luft_mantel, luft_front, offen_halb, weich=0.2):
    """Flach anliegender Guertel (Runde 26): wie guertel_ringe, aber ohne Wulst, und der Abstand zur Koerperoberflaeche
    haengt vom Azimut ab: hinter dem Mantelrand `luft_mantel` (Oberkante des Mantels), in der vorderen Mantelöffnung
    (|th| < offen_halb) nur `luft_front` (Weste/Koerper), dazwischen weich (Breite `weich` rad). So liegt der Guertel
    ueberall auf dem, was darunter ist, ohne Spalt und ohne Aufwerfen."""
    th = np.linspace(-np.pi, np.pi, spalten, endpoint=False)
    t = np.clip((np.abs(th) - offen_halb) / max(weich, 1e-6), 0.0, 1.0)
    luft = luft_front + (luft_mantel - luft_front) * (t * t * (3 - 2 * t))
    rows = []
    for dy in (-halbe_hoehe, 0.0, halbe_hoehe):
        y = y_mitte + dy - senke_vorn(th, senke)
        rr = radius(th, y) + luft
        rows.append(np.stack([rr * np.sin(th), y, rr * np.cos(th)], axis=1))
    return rows


def schnalle_rahmen(netz, ringe, guertel_dicke, halb_breite=0.022, halb_hoehe=0.020, dicke=0.0025, leiste=0.0055,
                    dorn=0.0135):
    """Flache Schnalle vorn auf den Ringen aus guertel_ringe: vier Leisten als Rahmen (+ Dorn), folgt der Neigung des
    Guertels und liegt knapp ueber dem Leder (guertel_dicke = Dicke des Lederbands nach aussen). dorn = halbe Laenge
    des Dorns (0 = ohne)."""
    k = len(ringe[1]) // 2
    c = ringe[1][k] * 1.0
    n = nrm(np.array((c[0], 0.0, c[2])))
    up = nrm(ringe[2][k] - ringe[0][k])
    side = nrm(np.cross(up, n))
    c = c + n * (guertel_dicke + 0.0025 + dicke * 1.2)
    hw, hh, t, b = halb_breite, halb_hoehe, dicke, leiste
    teile = [(c + up * (hh - b / 2), hw, b / 2), (c - up * (hh - b / 2), hw, b / 2),
             (c + side * (hw - b / 2), b / 2, hh - b), (c - side * (hw - b / 2), b / 2, hh - b)]
    if dorn:
        teile.append((c + side * 0.004, dorn, 0.0016))
    for cc, ex, ey in teile:
        quader(netz, cc, side * ex, up * ey, n * t)


# ---------------------------------------------------------------------------------------------------------------------------
# Hand mit Griff-Pose: Finger legen sich um einen Griff mit rechteckigem Querschnitt; Handgelenk fluchtet mit dem Arm
# ---------------------------------------------------------------------------------------------------------------------------


def finger_um_griff(gp, s, radius, rechts=0.031, vorn=0.032, links=-0.025, links_v=0.020, dicke_aus=0.0105):
    """Punkte eines Fingers, der sich um einen Griff legt. gp(s, u, v) = Punkt im Griff-Rahmen (s laengs, u Breite,
    v nach vorn). Der Finger setzt rechts an (u = rechts), laeuft ueber die Vorderseite (v = vorn) und endet links.
    Dickere Finger (radius > dicke_aus) liegen weiter aussen. Rueckgabe: (punkte, radien) fuer eine Roehre."""
    o = radius - dicke_aus
    pts = [gp(s, rechts + o, 0.000), gp(s + 0.002, rechts - 0.005 + o, vorn + o), gp(s + 0.004, -0.002, vorn + 0.002 + o),
           gp(s + 0.006, links - o * 0.5, links_v)]
    return pts, (radius * 1.05, radius, radius * 0.95, radius * 0.85)


def handgelenk_fluchten(knoechel, ellbogen_zu, handlaenge, schritte=8, start=None):
    """Sucht die Lage des Handgelenks, bei der Ellbogen, Handgelenk und Knoechel auf einer Linie liegen (gerades
    Handgelenk). ellbogen_zu(handgelenk) liefert den Ellbogen (z. B. per IK von der Schulter). Rueckgabe:
    (handgelenk, richtung ellbogen -> knoechel)."""
    wr = np.asarray(knoechel if start is None else start, float)
    d = None
    for _ in range(schritte):
        el = ellbogen_zu(wr)
        d = nrm(knoechel - el)
        wr = knoechel - d * handlaenge
    return wr, d
