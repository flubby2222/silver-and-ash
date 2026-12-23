"""Runde 4 (#1379): Manschette mit Pelzring um das Handgelenk statt Deckelplatte.

Der Mund von club_hand.glb steht 48 Grad schief zur Handachse und sitzt neben dem Handgelenk; sein Deckel lag deshalb als
flache Platte neben der Hand. Hier wird die Manschette der Probe neu gedreht: Pelzwulst mit sichtbarer Dicke um das
Handgelenk, dahinter eine dunkle Kehle mit Boden (kein Loch), dann Tuch, das sich im Bogen zum Unterarm kruemmt, sodass
in Ruhe kein Knick am Drehpunkt bleibt. Textur: dieselben Felder wie vorher (Tuch 64..128 x 0..40, Pelzstreifen 40..48).

Aufgerufen von faust.py (--ring); Masse in Aermeldatei-Einheiten (1,8 x natuerlich, im Spiel halb so gross gezeichnet).
"""
import math

import bpy
import numpy as np

N = 12
LAENGE = 0.215                     # Bogenlaenge vom Mund bis zum Drehpunkt (vorher 0,171): weiter Bogen, kein Ellbogen
GERADE_VORN, GERADE_HINTEN = 0.042, 0.030
ENGE = 0.86                        # Halbachse quer zum Handruecken (das Handgelenk ist flach)
# (s entlang der Achse nach hinten, Radius, Bild-y, Art); Art: t Tuch, p Pelz, k Kehle (dunkel), b Boden (Deckel)
PROFIL = (
    (LAENGE + 0.048, 0.028, 22.0, "t"),   # Kugelgelenk: deckt den Spalt, wenn das Spiel den Unterarm dreht
    (LAENGE + 0.028, 0.046, 23.0, "t"),
    (LAENGE, 0.055, 24.0, "t"),
    (0.160, 0.055, 27.0, "t"),
    (0.115, 0.055, 30.0, "t"),
    (0.075, 0.055, 35.0, "t"),
    (0.036, 0.057, 39.5, "t"),
    (0.036, 0.063, 40.5, "p"),     # Rueckkante des Wulstes: die Stufe zeigt seine Dicke
    (0.005, 0.066, 45.5, "p"),
    (-0.009, 0.058, 47.5, "p"),    # Scheitel, nach vorn gewoelbt
    (-0.002, 0.050, 42.0, "p"),    # Innenlippe
    (0.007, 0.048, 1.0, "k"),
    (0.034, 0.044, 1.0, "k"),      # Boden
)
ZACKEN = {7: 0.91, 8: 0.87, 9: 0.91}   # Ring -> Radius jeder zweiten Ecke (Pelzbueschel)


def n_(v):
    return np.asarray(v, float) / np.linalg.norm(v)


def weich(x):
    x = min(max(x, 0.0), 1.0)
    return x * x * (3 - 2 * x)


def slerp(a, b, t):
    w = math.acos(float(np.clip(a @ b, -1, 1)))
    if w < 1e-6:
        return a
    return (math.sin((1 - t) * w) * a + math.sin(t * w) * b) / math.sin(w)


def mittellinie(mund, a_c, e, s):
    """Punkt und Richtung (nach hinten) im Abstand s vom Mund; vorn gerade in der Handachse, hinten in Richtung e."""
    hinten = -n_(a_c)

    def richtung(x):
        return n_(slerp(hinten, n_(e), weich((x - GERADE_VORN) / (LAENGE - GERADE_HINTEN - GERADE_VORN))))

    if s <= GERADE_VORN:
        return mund + hinten * s, hinten
    schritte = 200
    h = (s - GERADE_VORN) / schritte
    p = mund + hinten * GERADE_VORN
    for i in range(schritte):
        p = p + richtung(GERADE_VORN + (i + 0.5) * h) * h
    return p, richtung(s)


def netz(mund, a_c, quer, e, drehen):
    """Ecken, Flaechen, Bildkoordinaten (Texel, je Flaechenecke), Art je Flaeche und der Drehpunkt am Ende."""
    uk = n_(np.cross(n_(a_c), quer))
    vk = n_(np.cross(n_(a_c), uk))
    V, ringe = [], []
    for i, (s, r, y, art) in enumerate(PROFIL):
        p, d = mittellinie(mund, a_c, e, s)
        R = drehen(-n_(a_c), d)                         # Zeilenvektoren
        ru, rv = uk @ R, vk @ R
        idx = []
        for k in range(N):
            w = 2 * math.pi * (k + 0.5) / N
            rr = r * (ZACKEN.get(i, 1.0) if k % 2 else 1.0)
            idx.append(len(V))
            V.append(p + ru * rr * math.cos(w) + rv * rr * ENGE * math.sin(w))
        ringe.append(idx)
    pivot, _ = mittellinie(mund, a_c, e, LAENGE)
    mitte_h = len(V)
    V.append(pivot)
    mitte_v = len(V)
    V.append(mittellinie(mund, a_c, e, PROFIL[-1][0])[0])
    F, UV, arten = [], [], []

    def u(k):
        return 64.5 + k * 63.0 / N

    for i in range(len(PROFIL) - 1):
        a, b = ringe[i], ringe[i + 1]
        ya, yb, art = PROFIL[i][2], PROFIL[i + 1][2], PROFIL[i + 1][3]
        for k in range(N):
            j = (k + 1) % N
            F.append((a[k], a[j], b[j], b[k]))
            if art == "k":
                UV.append(((97.0, 1.0),) * 4)
            else:
                UV.append(((u(k), ya), (u(k + 1), ya), (u(k + 1), yb), (u(k), yb)))
            arten.append(art)
    for k in range(N):
        j = (k + 1) % N
        F.append((mitte_h, ringe[0][j], ringe[0][k]))
        UV.append(((97.0, 1.0),) * 3)
        arten.append("t")
        F.append((ringe[-1][k], ringe[-1][j], mitte_v))
        UV.append(((97.0, 1.0),) * 3)
        arten.append("b")
    V = np.array(V)
    vol = sum(np.dot(V[f[0]], np.cross(V[f[i]], V[f[i + 1]])) for f in F for i in range(1, len(f) - 1))
    if vol < 0:
        F = [tuple(reversed(f)) for f in F]
        UV = [tuple(reversed(t)) for t in UV]
    return V, F, UV, arten, pivot


def pelz_malen(neu):
    """neu: Bild als Feld (y von unten). Buescheliger Pelz nach neu[84:92, 0:64] (Licht) und neu[104:112, 0:64] (Schatten):
    Straehnen laengs des Wulstes, helle Spitzen vorn, unregelmaessige Grenze statt des Flechtmusters des alten Streifens.
    Nur die drei hellsten Toene des alten Pelzstreifens und ihre Schattenstufe."""
    alt = neu[40:48, 64:128].reshape(-1, neu.shape[-1])
    farben = np.unique(alt, axis=0)
    dunkel, mittel, hell = farben[np.argsort(farben[:, :3].sum(1))][-3:]
    grenze = (4, 6, 3, 7, 5, 4, 6, 3, 5, 7, 4)          # Reihe, ab der die helle Spitze beginnt
    for x in range(64):
        g = grenze[x % len(grenze)]
        for y in range(8):
            f = hell if y >= g else mittel
            if y < 3 and x % 5 == 3 or y == 0 and x % 3 == 1:
                f = dunkel
            neu[84 + y, x] = f
            neu[104 + y, x] = np.clip(f * 0.70, 0, 255).round()


def objekt(alt, mund, a_c, quer, e, drehen, uv_name, licht):
    """Ersetzt das Manschetten-Objekt `alt`. licht: Richtung zum Licht in Aermeldatei-Achsen; abgewandte Pelzflaechen
    bekommen den dunklen Streifen. Liefert (Objekt, Drehpunkt, Indizes der Bodenflaechen)."""
    V, F, UV, arten, pivot = netz(mund, a_c, quer, e, drehen)
    mat = alt.material_slots[0].material
    bpy.data.objects.remove(alt)
    me = bpy.data.meshes.new("arm_cuff")
    me.from_pydata([(p[0], -p[2], p[1]) for p in V], [], F)
    layer = me.uv_layers.new(name=uv_name)
    h, w = 128, 128                                 # Bildgroesse der Aermel-Familie
    boden = set()
    for poly, ecken_uv, art in zip(me.polygons, UV, arten):
        dunkel = False
        if art == "p":
            q = V[list(F[poly.index])]
            normale = n_(np.cross(q[2] - q[0], q[3] - q[1]))
            dunkel = float(normale @ licht) < 0.35
        if art == "b":
            boden.add(poly.index)
        for li, (x, y) in zip(poly.loop_indices, ecken_uv):
            if art == "p":                              # eigener Pelz (pelz_malen) statt des alten Streifens
                x, y = x - 64.0, y + (64.0 if dunkel else 44.0)
            layer.data[li].uv = (x / w, y / h)
    me.materials.append(mat)
    ob = bpy.data.objects.new("arm_cuff", me)
    bpy.context.scene.collection.objects.link(ob)
    bpy.context.view_layer.update()
    return ob, pivot, boden


def unterarm_anfang(fore, pivot_alt, zum_ellbogen):
    """Den Anfang des Unterarms (Ring und Deckel 3 cm vor dem Drehpunkt) bis an den Drehpunkt zurueckziehen und verjuengen:
    sonst sticht er aus der Manschette, sobald er im Schlag dreht. Vor dem Drehen um R_g aufrufen (Datei-Achsen)."""
    a = n_(zum_ellbogen)
    for v in fore.data.vertices:
        p = fore.matrix_world @ v.co
        q = np.array((p.x, p.z, -p.y)) - pivot_alt
        t = float(q @ a)
        if t < -0.005:
            q = a * -0.004 + (q - a * t) * 0.6
            z = q + pivot_alt
            v.co = fore.matrix_world.inverted() @ type(p)((z[0], -z[2], z[1]))
    fore.data.update()
