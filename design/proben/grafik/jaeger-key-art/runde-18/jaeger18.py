"""Jaeger Runde 18 (Issue #938): Haarbraun, Gesicht unter dem Hut heller, oberer Mantel in drei Varianten, Dolch am Ruecken,
bewegter und verschmutzter Saum.

Laedt jaeger17.py ohne dessen Hauptaufruf. Vor dem Export (J9.export) wird
1. der Mantelsaum verformt (linke Haelfte nach hinten geweht, rechte kuerzer, Saumlinie gewellt und unruhig),
2. je nach JAEGER_VARIANTE ein Teil am oberen Mantel gebaut:
     A  Bandelier: Lederriemen von der linken Schulter zur rechten Huefte, vorn vier Pulverladungen, an der Huefte ein Beutel
     B  Pelerine: kurzer Schulterumhang nur ueber der linken Schulter, Saum schraeg, mit Spange
     C  Revers: rechte Brust umgeschlagen (Futter sichtbar), Taschenklappe links, Flicken am linken Ellbogen, Abnutzung
3. der Dolch in seiner Scheide quer am Ruecken angebracht (Griff links, an zwei Lederschlaufen am Guertel; fuer alle Varianten).
Dann malt export16 wie bisher, mit den Malfunktionen von hier (Haarbraun mit Glanzband, rotes Hutband, Saum, neue Teile).

Aufruf:  blender --background --python jaeger18.py
Umgebung wie Runde 17, dazu JAEGER_VARIANTE=A|B|C (Vorgabe A) und JAEGER_DOLCH=an|aus.
"""
import math
import os
import sys
import types

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", "..", "..", ".."))
VARIANTE = os.environ.get("JAEGER_VARIANTE", "A")
DOLCH = os.environ.get("JAEGER_DOLCH", "an") == "an"
SUFFIX = ("_ohne_hut" if os.environ.get("JAEGER_HUT", "an") == "aus" else "_mit_hut")
os.environ.setdefault("JAEGER_AUS", os.path.join(HERE, "jaeger18%s_%s.glb" % (SUFFIX, VARIANTE.lower())))
os.environ.setdefault("JAEGER_ATLAS", os.path.join(HERE, "texturatlas%s_%s" % (SUFFIX, VARIANTE.lower())))
os.environ.setdefault("JAEGER_UV", os.path.join(HERE, "uv_layout%s_%s.png" % (SUFFIX, VARIANTE.lower())))
os.environ.setdefault("JAEGER_BAND", "rot")             # Leitung (vorlaeufig): wieder Rot, einziger warmer Akzent

sys.path.insert(0, os.path.join(ROOT, "tools", "models"))
import ausruestung_bausteine as AB  # noqa: E402
import figur_bausteine as FB  # noqa: E402


def load_r17():
    path = os.path.abspath(os.path.join(HERE, "..", "runde-17", "jaeger17.py"))
    src = open(path, encoding="utf-8").read()
    src = src[:src.rfind("\nJ9.export = J16.export16")]
    mod = types.ModuleType("jaeger17")
    mod.__file__ = path
    exec(compile(src, path, "exec"), mod.__dict__)
    return mod


J17 = load_r17()
J16, TB, J11, J9, J14 = J17.J16, J17.TB, J17.J11, J17.J9, J17.J14
R, RN, REIHEN = J16.R, J16.RN, J16.REIHEN
gross, breite = J16.gross, J16.breite

# =================================================================================================================================
# FARBEN: Haarbraun (vom Menschen am 2026-12-07 angenommen, Art Bible Palette Regel 8)
# =================================================================================================================================
REIHEN["Haarbraun"] = [(34, 27, 26), (50, 40, 36), (68, 54, 46), (90, 72, 58), (114, 92, 72)]
RN.append("Haarbraun")
R["Haarbraun"] = len(RN) - 1
J16.ERLAUBT_SPIEL["Haarbraun"] = [1, 2, 3]                    # 128: drei Stufen, Farbgrenze 32
J17.SCHATTIERUNG["Haarbraun"] = (1.2, 0.8)
J17.BAND = os.environ["JAEGER_BAND"]

NEU = {}            # Objektname -> Malart der neuen Teile
GLOBAL = {}         # Lage des Dolches u. a. fuer die Malfunktionen


def art18(name, col):
    if name in NEU:
        return NEU[name]
    for k, v in NEU.items():
        if k.endswith("*") and name.startswith(k[:-1]):
            return v
    return ART16(name, col)


ART16 = J16.art_von
J16.art_von = art18


# =================================================================================================================================
# HILFEN
# =================================================================================================================================
def spiel_ecken(ob):
    return J16.b2g(np.array([tuple(ob.matrix_world @ v.co) for v in ob.data.vertices]))


def ecken_setzen(ob, G):
    from mathutils import Vector
    Mi = ob.matrix_world.inverted()
    B = FB.spiel_zu_blender(G)
    for v, p in zip(ob.data.vertices, B):
        v.co = Mi @ Vector(tuple(p))
    ob.data.update()


def baum_aus(fig, namen):
    objs = [o for o in fig if any(o.name == n or (n.endswith("*") and o.name.startswith(n[:-1])) for n in namen)]
    return TB.bvh_aus(objs)[0]


def _n(v):
    v = np.asarray(v, float)
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)


def neu(name, netz, art, farbe=(0.2, 0.2, 0.2)):
    NEU[name] = art
    return AB.objekt_aus_netz(name, netz, farbe)


# =================================================================================================================================
# SAUM: asymmetrisch, unruhig (Nachtrag des Menschen: "Fuehlt sich noch recht statisch an")
# =================================================================================================================================
OBEN, UNTEN = 1.09, 0.40


def saum_verformen(fig):
    for ob in fig:
        if not ob.name.startswith("coat_"):
            continue
        if ob.modifiers:
            print("WARNUNG Modifikatoren an", ob.name, [m.type for m in ob.modifiers])
        G = spiel_ecken(ob)
        t = np.clip((OBEN - G[:, 1]) / (OBEN - UNTEN), 0, 1)
        az = np.arctan2(G[:, 0], G[:, 2] + 0.06)
        H = G.copy()
        if ob.name == "coat_l":
            hinten = np.clip((0.03 - G[:, 2]) / 0.15, 0.0, 1.0)      # nur die Rueckseite weht; die Vorderkante bleibt (sonst Bein)
            H[:, 2] -= 0.10 * t ** 2 * hinten
            H[:, 0] -= 0.025 * t ** 2
            H[:, 1] += 0.012 * t ** 2 * hinten                       # vom Wind leicht angehoben
            welle = 0.022 * np.sin(3.0 * az + 0.7)
        else:
            H[:, 1] += 0.045 * t ** 2                                # rechter Schoss kuerzer
            H[:, 2] += 0.015 * t ** 2
            welle = 0.016 * np.sin(4.0 * az + 2.1)
        H[:, 1] += t ** 3 * welle
        # abgewetzte, ungleiche Kante: nur ganz unten, glattes Rauschen (Innen- und Aussenhaut bewegen sich gleich)
        H[:, 1] += t ** 8 * 0.012 * TB.rauschen3(G * np.array([1.0, 0.0, 1.0]), 1.0 / 0.045, 91)
        ecken_setzen(ob, H)


def saum_tabelle(ob):
    """Saumhoehe je Winkel (48 Faecher um die Mantelmitte) aus den Ecken; leere Faecher aus den Nachbarn."""
    G = spiel_ecken(ob)
    az = np.arctan2(G[:, 0], G[:, 2] + 0.06)
    k = ((az + math.pi) / (2 * math.pi) * 48).astype(int) % 48
    y = np.full(48, np.nan)
    for i in range(48):
        m = k == i
        if m.any():
            y[i] = G[m, 1].min()
    ok = ~np.isnan(y)
    xs = np.arange(48)
    y = np.interp(xs, xs[ok], y[ok], period=48)
    return y


def saum_abstand(G, tab):
    az = np.arctan2(G[:, 0], G[:, 2] + 0.06)
    f = (az + math.pi) / (2 * math.pi) * 48 - 0.5
    return G[:, 1] - np.interp(f, np.arange(48), tab, period=48)


# =================================================================================================================================
# DOLCH MIT SCHEIDE (alle Varianten)
# =================================================================================================================================
DOLCH_NEIGUNG = 30.0
DOLCH_BASIS = (-0.120, 1.082)


def dolch_bauen(fig):
    ziele = baum_aus(fig, ["body", "coat_*", "belt", "buckle", "arm_l", "bandolier", "pelerine", "pouch"])
    neig = math.radians(DOLCH_NEIGUNG)
    a = np.array([math.cos(neig), -math.sin(neig), 0.0])            # zur Spitze: nach rechts unten
    q = np.array([math.sin(neig), math.cos(neig), 0.0])
    b0 = np.array(DOLCH_BASIS + (0.0,))
    klinge, griff = 0.255, 0.098
    # Abstand nach hinten abtasten: entlang der Achse (Knauf bis Spitze) und quer ueber die Breite
    ss = np.linspace(-griff - 0.025, klinge + 0.012, 18)
    zs = []
    for s in ss:
        z = []
        for w in (-0.030, 0.0, 0.030):
            p = b0 + a * s + q * w
            P, _ = AB.auf_flaeche(ziele, [(p[0], p[1], -0.8)], (p[0], p[1], 0.3))
            z.append(P[0, 2])
        zs.append(min(z))
    zs = np.array(zs)
    luft = 0.019                                                      # halbe Dicke Scheide mit Beschlag + Schlaufe + Luft
    # Gerade z(s) = z0 + k s unter allen Treffern: k aus den Enden, dann so weit nach hinten, bis nichts mehr stoesst
    k = (zs[-3:].mean() - zs[:3].mean()) / (ss[-3:].mean() - ss[:3].mean())
    z0 = (zs - luft - k * ss).min()
    basis = b0 + np.array([0, 0, z0])
    spitze = b0 + a * klinge + np.array([0, 0, z0 + k * klinge])
    achse = _n(spitze - basis)
    quer = _n(q - (q @ achse) * achse)
    GLOBAL["dolch"] = (basis, achse, quer)
    t = AB.dolch_mit_scheide(basis, achse, quer, klinge=klinge, griff=griff, parier=0.092, scheide_breite=0.048,
                             scheide_dicke=0.019, knauf=0.024, schlaufen=(0.16, 0.56), schlaufe_breite=0.018)
    return [neu("sheath", t["scheide"], "scheide"), neu("sheath_fittings", t["beschlag"], "eisen"),
            neu("dagger_grip", t["griff"], "griff"), neu("dagger_guard", t["parier"], "eisen"),
            neu("dagger_straps", t["schlaufen"], "riemen")]


# =================================================================================================================================
# VARIANTEN DES OBEREN MANTELS
# =================================================================================================================================
def variante_a(fig):
    """Bandelier: breiter Lederriemen von der linken Schulter zur rechten Huefte, vorn vier Pulverladungen an Schnueren,
    an der Huefte ein Kugelbeutel. Eine kraeftige Schraege vorn und hinten bricht die Symmetrie."""
    ziele = baum_aus(fig, ["body", "collar", "arm_l", "belt", "buckle", "coat_*", "jabot_*"])
    sch = np.array([-0.150, 1.515, 0.0])
    huefte = np.array([0.175, 1.035, 0.0])
    c = 0.5 * (sch + huefte) + np.array([0, 0, -0.004])
    u = _n(huefte - sch)
    w = np.array([0.0, 0.0, 1.0])
    nebene = _n(np.cross(u, w))
    th = np.linspace(0, 2 * math.pi, 56, endpoint=False)
    D = np.cos(th)[:, None] * u * 1.0 + np.sin(th)[:, None] * w
    P, N = AB.auf_flaeche(ziele, c + 0.8 * D, c)
    P, N = AB.ueberbruecken(P, N, c, achse=nebene, fenster=2)
    for _ in range(2):                                              # geschlossen glaetten
        P = 0.25 * np.roll(P, 1, 0) + 0.5 * P + 0.25 * np.roll(P, -1, 0)
    rad = P - c
    rad = _n(rad - np.outer(rad @ nebene, nebene))
    P = P + rad * 0.0045
    frei = [baum_aus(fig, [n]) for n in ("body", "collar", "arm_l", "belt", "coat_*", "jabot_*")]
    P = AB.band_frei(frei, P, rad, 0.044, 0.004, geschlossen=True)      # Kanten ueber Schulter und Jabot nicht einsinken
    for _ in range(2):
        P = 0.25 * np.roll(P, 1, 0) + 0.5 * P + 0.25 * np.roll(P, -1, 0)
    P = AB.band_frei(frei, P, rad, 0.044, 0.003, geschlossen=True)
    n = FB.Netz()
    AB.riemen(n, P, rad, breite=0.044, dicke=0.006, geschlossen=True)
    obs = [neu("bandolier", n, "riemen")]
    GLOBAL["bandelier"] = (P, rad)
    # Pulverladungen: vorn auf der Brust, senkrecht haengend, Abstand zur Brust per Strahl
    vorn = np.nonzero((P[:, 2] > 0.02) & (P[:, 1] > 1.22) & (P[:, 1] < 1.37))[0]
    vorn = vorn[np.argsort(P[vorn, 1])]
    bogen = np.concatenate([[0.0], np.cumsum(np.linalg.norm(np.diff(P[vorn], axis=0), axis=1))])
    wahl = vorn[[int(np.argmin(np.abs(bogen - z))) for z in np.linspace(0, bogen[-1], 4)]]   # gleich weit entlang des Riemens
    lad, kap = FB.Netz(), FB.Netz()
    for i in wahl:
        p, r = P[i], rad[i]
        unter = _n(np.array([-abs(u[1]), -abs(u[0]), 0.0]))          # senkrecht zum Riemen, nach unten aussen
        rand = p + unter * 0.024                                     # Unterkante des Riemens: dort haengt die Schnur
        p = p + unter * 0.030
        oben_y = p[1] - 0.006
        unten_y = oben_y - 0.058
        hz = _n(np.array([r[0], 0, r[2]]))
        tief = []
        qh = _n(np.cross(np.array([0, 1.0, 0]), hz))
        for y in np.linspace(oben_y + 0.012, unten_y, 4):
            for w in (-0.012, 0.0, 0.012):
                a0 = np.array([p[0], y, p[2]]) + qh * w
                Q, _ = AB.auf_flaeche(ziele, [a0 + hz * 0.4], a0 - hz * 0.3)
                tief.append(Q[0] @ hz)
        d = max(tief) + 0.0125 + 0.003
        m = np.array([p[0], 0, p[2]]) - hz * (np.array([p[0], 0, p[2]]) @ hz) + hz * d
        top = np.array([m[0], oben_y, m[2]])
        bot = np.array([m[0], unten_y, m[2]])
        y = np.array([0, -1.0, 0])
        qx = _n(np.cross(y, hz))
        AB.strang(lad, [top + y * 0.010, bot], y, qx, [(0.0115, 0.0115), (0.0115, 0.0115)], n_seiten=8)
        AB.strang(kap, [top - y * 0.001, top + y * 0.012], y, qx, [(0.0128, 0.0128), (0.0128, 0.0128)], n_seiten=8)
        # Schnur von der Kappe zum Riemen
        sch = AB.abstand_halten([baum_aus(fig, [n]) for n in ("body", "jabot_*")], np.array([top, rand + r * 0.004]),
                                np.tile(hz, (2, 1)), 0.004)
        AB.strang(kap, [sch[0], sch[1]], _n(sch[1] - sch[0]), qx, [(0.0018, 0.0018), (0.0018, 0.0018)], n_seiten=4)
    obs += [neu("charges", lad, "holzbuechse"), neu("charge_caps", kap, "eisen")]
    # Beutel an der rechten Huefte, unter dem tiefsten Punkt des Riemens
    tief = P[np.argmax(P[:, 0] - 2.0 * np.abs(P[:, 2]))]
    yb = tief[1] - 0.060
    Q, _ = AB.auf_flaeche(ziele, [(0.6, yb, 0.02)], (0.0, yb, 0.02))
    cb = Q[0] + np.array([0.020, 0, 0])
    nb = FB.Netz()
    AB.beutel(nb, cb, (1.0, 0.0, 0.12), (0.0, 1.0, 0.0), breite=0.085, hoehe=0.075, tiefe=0.034, klappe=0.040)
    AB.riemen(nb, np.array([tief + np.array([0.0, -0.015, 0]), cb + np.array([0.0, 0.036, 0])]),
              np.tile(np.array([1.0, 0, 0]), (2, 1)), breite=0.018, dicke=0.004)
    obs.append(neu("pouch", nb, "beutel"))
    return obs


def variante_b(fig):
    """Pelerine: kurzer Schulterumhang nur ueber der linken Schulter, Saum schraeg (vorn hoeher als hinten), mit Spange."""
    ziele = baum_aus(fig, ["body", "collar", "arm_l", "jabot_*"])
    S = np.array([-0.085, 1.455, -0.012])
    phis = np.linspace(0.30, 2.95, 13)                       # 0 = vorn, pi/2 = links aussen, pi = hinten
    pols = np.linspace(0.42, 1.20, 5)
    saum = np.interp(phis, [0.30, 1.6, 2.95], [1.285, 1.195, 1.165])
    rows = []
    hdir = np.stack([-np.sin(phis), np.zeros_like(phis), np.cos(phis)], 1)
    up = np.array([0, 1.0, 0])
    for pol in pols:
        D = math.sin(pol) * hdir + math.cos(pol) * up
        P, _ = AB.auf_flaeche(ziele, S + 0.5 * D, S)
        rows.append(P)
    letzte = rows[-1]
    n_u = 4
    for j in range(1, n_u + 1):
        f = j / n_u
        y = letzte[:, 1] + (saum - letzte[:, 1]) * f
        A = np.stack([S[0] + 0.5 * hdir[:, 0], y, S[2] + 0.5 * hdir[:, 2]], 1)
        Z = np.stack([np.full_like(y, S[0]), y, np.full_like(y, S[2])], 1)
        P, _ = AB.auf_flaeche(ziele, A, Z)
        rows.append(P)
    P = np.array(rows)                                         # Zeilen (oben -> Saum) x Spalten
    # haengt: unterhalb der Schulter nie enger als die Zeile darueber, zum Saum hin etwas weiter
    achse_p = np.array([S[0], 0, S[2]])
    hr = P - achse_p
    hr[..., 1] = 0
    r = np.linalg.norm(hr, axis=-1)
    for i in range(len(pols), len(P)):
        r[i] = np.maximum(r[i], r[i - 1]) + 0.006
    hd = _n(hr)
    P[len(pols):] = (achse_p + hd * r[..., None])[len(pols):] * np.array([1, 0, 1]) + P[len(pols):] * np.array([0, 1, 0])
    P, _ = AB.ueberbruecken(P, None, S, fenster=1)
    P = AB.glaetten(P, 1)
    Nn = _n(P - S)
    P = P + Nn * 0.008
    P = AB.flaeche_frei([baum_aus(fig, [n]) for n in ("body", "collar", "arm_l", "jabot_*")], P, Nn, 0.011)
    n = FB.Netz()
    AB.ueberwurf(n, P, Nn, dicke=0.007, saum_dicke=0.013)
    obs = [neu("pelerine", n, "pelerine")]
    GLOBAL["pelerine_saum"] = P[-1]
    # Spange vorn an der Kante, auf Brusthoehe
    k = P[3, 0] + Nn[3, 0] * 0.012
    ns = FB.Netz()
    FB.quader(ns, k, np.array([0.010, 0, 0]), np.array([0, 0.012, 0]), Nn[3, 0] * 0.004)
    obs.append(neu("clasp", ns, "eisen"))
    return obs


def variante_c(fig):
    """Revers rechts umgeschlagen (Futter sichtbar), Taschenklappe links auf dem Schoss; Flicken und Abnutzung malt die
    Textur (linker Ellbogen, rechte Schulter)."""
    ziele = baum_aus(fig, ["body", "collar", "jabot_*"])
    A, B, C, D = (np.array(p) for p in ((0.052, 1.505), (0.050, 1.300), (0.152, 1.430), (0.112, 1.512)))
    rows = []
    for v in np.linspace(0, 1, 7):
        innen = A + (B - A) * v
        aussen = D + (C - D) * min(1.0, v * 1.6)
        if v > 0.62:
            aussen = C + (B - C) * ((v - 0.62) / 0.38) * 0.92
        rows.append([innen + (aussen - innen) * u for u in np.linspace(0, 1, 5)])
    Q = np.array(rows)
    Av = np.concatenate([Q, np.full(Q.shape[:2] + (1,), 0.5)], -1)
    Zv = np.concatenate([Q, np.full(Q.shape[:2] + (1,), -0.05)], -1)
    P, N = AB.auf_flaeche(ziele, Av.reshape(-1, 3), Zv.reshape(-1, 3))
    P, N = P.reshape(Av.shape), N.reshape(Av.shape)
    hebe = np.linspace(0.010, 0.004, 5)[None, :, None]               # innen (Bruchkante) dicker aufgeworfen
    P = P + N * hebe
    P = AB.glaetten(P, 1)
    P = AB.flaeche_frei([baum_aus(fig, [n]) for n in ("body", "collar", "arm_r", "jabot_*")], P, N, 0.005)
    n = FB.Netz()
    AB.ueberwurf(n, P, N, dicke=0.005)
    obs = [neu("lapel", n, "futter")]
    # Taschenklappe links auf dem Schoss, Unterkante in drei Bogen
    ziele2 = baum_aus(fig, ["coat_l"])
    xs = np.linspace(-0.215, -0.075, 7)
    ys = np.linspace(0.985, 0.925, 3)
    Q = np.array([[(x, y) for x in xs] for y in ys])
    Q[-1, :, 1] -= 0.012 * np.abs(np.sin((xs - xs[0]) / (xs[-1] - xs[0]) * 3 * math.pi))
    Av = np.concatenate([Q, np.full(Q.shape[:2] + (1,), 0.6)], -1)
    Zv = np.concatenate([Q, np.full(Q.shape[:2] + (1,), -0.1)], -1)
    P, N = AB.auf_flaeche(ziele2, Av.reshape(-1, 3), Zv.reshape(-1, 3))
    P, N = P.reshape(Av.shape) , N.reshape(Av.shape)
    P = P + N * 0.004
    n = FB.Netz()
    AB.ueberwurf(n, P, N, dicke=0.005, saum_dicke=0.008)
    obs.append(neu("pocket_flap", n, "klappe"))
    GLOBAL["klappe"] = (xs, ys)
    return obs


VARIANTEN = {"A": variante_a, "B": variante_b, "C": variante_c}


# =================================================================================================================================
# MALFUNKTIONEN
# =================================================================================================================================
def mantel18(c, art):
    """Mantel wie Runde 17, aber ohne die feine Staubkoernung am Saum (las sich in Runde 16 wie Kratzer); der Saum kommt
    neu aus saum_malen."""
    cc = dict(c)
    cc["name"] = "teil" if c["name"].startswith("coat_") else c["name"]
    reihe, v = J17.mantel(cc, art)
    if "saum" in c:
        reihe, v = saum_malen(c, reihe, v)
    if VARIANTE == "C" and c["name"] in ("arm_l", "body") and art == "mantel":
        reihe, v = flicken_malen(c, reihe, v)
    return reihe, v


def saum_malen(c, reihe, v):
    """Zum Saum hin dichter: Staubflecken (Stein hell), Erdflecken (Stein dunkel), vereinzelte Spritzer, ein dunkler, ungleicher Rand.
    Flecken sind grosse, weiche Formen (Rauschen ~5 cm), keine Koernung."""
    G, d, px = c["G"], c["saum"], c["px"]
    zone = TB.verlauf(d, 0.26, 0.0)
    f1 = TB.rauschen3(G, 1.0 / 0.055, 101) * 0.5 + 0.5
    f2 = TB.rauschen3(G, 1.0 / 0.022, 102) * 0.5 + 0.5 if gross(c) else 0.5
    fl = 0.7 * f1 + 0.3 * f2
    staub = zone * (0.55 + 0.9 * fl) > 0.78
    erde = zone * (0.45 + 1.0 * (TB.rauschen3(G, 1.0 / 0.045, 103) * 0.5 + 0.5)) > 1.02
    v = np.where(staub, 3.0 + 1.0 * (fl > 0.62), v)
    reihe = np.where(staub, R["Stein"], reihe)
    reihe = np.where(erde, R["Stein"], reihe)                       # Erde: dunkles Grau-Braun, kein Rot (sonst Blut)
    v = np.where(erde, 1.0 + 0.8 * (fl > 0.6), v)
    if gross(c):                                                    # Spritzer: wenige runde Tupfer bis 30 cm hoch
        sp = (TB.rauschen3(G, 1.0 / 0.010, 104) > 0.62) & (TB.rauschen3(G, 1.0 / 0.08, 105) > 0.15) & (d < 0.30) & ~erde
        reihe = np.where(sp, R["Stein"], reihe)
        v = np.where(sp, 4.5, v)
    rand = breite(c, 0.012, 1.0) * (0.6 + 0.9 * (TB.rauschen3(G, 1.0 / 0.03, 106) * 0.5 + 0.5))
    r = d < rand
    reihe = np.where(r, R["Stoff"], reihe)
    v = np.where(r, 0.2, v)
    return reihe, v


def flicken_malen(c, reihe, v):
    """Variante C: Flicken am linken Ellbogen (heller Stoff, dunkle Stiche), abgewetzte rechte Schulter."""
    G = c["G"]
    if c["name"] == "arm_l":
        ell = np.array([-0.225, 1.215, -0.045])
        d = np.abs(G - ell)
        fl = (d[:, 0] < 0.065) & (d[:, 1] < 0.045) & (G[:, 2] < 0.0)
        rand = fl & ((d[:, 1] > 0.045 - breite(c, 0.004, 1.0)) | (d[:, 0] > 0.065 - breite(c, 0.004, 1.0)))
        v = np.where(fl, 3.3, v)
        if gross(c):
            stich = rand & (TB.streifen(G[:, 0] + G[:, 1], 0.008, 0.004) > 0.5)
            v = np.where(stich, 1.0, v)
        else:
            v = np.where(rand, 2.0, v)
    if c["name"] == "body":
        sh = np.array([0.16, 1.47, 0.0])
        abn = (np.linalg.norm(G - sh, axis=1) < 0.075) & (TB.rauschen3(G, 1.0 / 0.03, 107) > -0.05) & (G[:, 1] > 1.40)
        v = np.where(abn & (reihe == R["Stoff"]), v + 1.0, v)
    return reihe, v


def haar18(c):
    """Haarbraun. Glanzband quer ueber die Straehnen (zwei Hoehen, gewellt): liest sich als flache Locken, nicht als
    einzelne Schnuere (Dreadlocks)."""
    _, v = J16.haar(c)
    G, N = c["G"], c["N"]
    hc = c["haar_mitte"]
    az = np.arctan2(G[:, 0] - hc[0], G[:, 2] - hc[2])
    w = breite(c, 0.0065, 0.75)
    band = np.zeros(len(G), bool)
    for yb in (1.652, 1.588):
        y = yb + 0.007 * np.sin(az * 5.0 + yb * 40) + 0.004 * TB.rauschen3(G, 1.0 / 0.03, 111)
        band |= np.abs(G[:, 1] - y) < w
    band &= N[:, 1] > -0.35
    v = v + 1.1 * band
    return np.full(len(v), R["Haarbraun"]), np.clip(v, 0.0, 4.4)


def kopf18(c, variante):
    reihe, v = J17.kopf(c, variante)
    brau = (reihe == R["Stein"]) & (v == 1.0)                       # Brauen (Augen sind Stein 0)
    reihe = np.where(brau, R["Haarbraun"], reihe)
    return reihe, np.where(brau, 0.8, v)


def riemen_malen(c):
    G, N, n = c["G"], c["N"], len(c["G"])
    v = np.full(n, 2.1) + 0.5 * N[:, 1]
    rk = c["dk"] < breite(c, 0.0018, 0.8)
    v = v + 0.9 * rk
    if gross(c):
        v = v + 0.5 * TB.rauschen3(G, 1.0 / 0.012, 121)
        st = (np.abs(c["dk"] - 0.0045) < 0.0008) & (TB.streifen(c["sk"], 0.006, 0.0035) > 0.5)
        v = v - 1.0 * st
    return np.full(n, R["Holz"]), v


def scheide_malen(c):
    """Dunkles Leder (Holz 1), Mittelgrat als Lichtlinie, eingepraegte Querlinien nahe dem Mundblech (nur Key-Art)."""
    G, N, n = c["G"], c["N"], len(c["G"])
    basis, achse, quer = GLOBAL["dolch"]
    s = (G - basis) @ achse
    qq = (G - basis) @ quer
    v = np.full(n, 0.6) + 0.5 * N[:, 1]
    v = v + 0.9 * (np.abs(qq) < breite(c, 0.0018, 0.5))
    if gross(c):
        v = v + 0.4 * TB.rauschen3(G, 1.0 / 0.010, 131)
        v = v - 0.8 * (((np.abs(s - 0.045) < 0.0012) | (np.abs(s - 0.052) < 0.0012)) & (np.abs(qq) > 0.004))
    return np.full(n, R["Holz"]), v


def griff_malen(c):
    """Holzgriff mit Drahtwicklung (Eisen) in schraegen Windungen; im Spiel nur zwei Baender."""
    G, N, n = c["G"], c["N"], len(c["G"])
    basis, achse, quer = GLOBAL["dolch"]
    s = -((G - basis) @ achse)
    reihe = np.full(n, R["Holz"])
    v = np.full(n, 2.2) + 0.6 * N[:, 1]
    if gross(c):
        qq = (G - basis) @ quer
        draht = TB.streifen(s + 0.25 * qq, 0.0055, 0.0028) > 0.5
        draht &= (s > 0.016) & (s < 0.074)
    else:
        draht = (np.abs(s - 0.020) < 0.006) | (np.abs(s - 0.072) < 0.006)
    reihe = np.where(draht, R["Eisen"], reihe)
    v = np.where(draht, 4.0 + 1.0 * (N[:, 1] > 0.2), v)
    return reihe, v


def eisen_malen(c):
    N, n = c["N"], len(c["G"])
    v = 3.6 + 1.2 * N[:, 1]
    v = v + 1.5 * (N[:, 1] > 0.75)
    if gross(c):
        v = v + 0.4 * TB.rauschen3(c["G"], 1.0 / 0.006, 141)
    return np.full(n, R["Eisen"]), v


def holzbuechse_malen(c):
    G, N, n = c["G"], c["N"], len(c["G"])
    v = np.full(n, 3.0) + 0.5 * N[:, 1]
    if gross(c):
        v = v + 0.6 * (TB.streifen(G[:, 1], 0.014, 0.0015) > 0.5)        # Drechselrille
        v = v + 0.4 * TB.rauschen3(G * np.array([3.0, 0.3, 3.0]), 1.0 / 0.01, 151)
    return np.full(n, R["Holz"]), v


def beutel_malen(c):
    G, N, n = c["G"], c["N"], len(c["G"])
    v = np.full(n, 3.2) + 0.8 * N[:, 1]
    if gross(c):
        v = v + 0.7 * TB.rauschen3(G, 1.0 / 0.012, 161, oktaven=2)
    return np.full(n, R["Stein"]), v


def pelerine_malen(c):
    """Stoff wie der Mantel, dazu eine Borte am Saum (eine Stufe heller) und Staub auf der Schulter."""
    reihe, v = J17.mantel(dict(c, name="teil"), "kragen")
    G = c["G"]
    sp = GLOBAL["pelerine_saum"]
    d = np.min(np.linalg.norm(G[:, None, :] - sp[None], axis=-1), axis=1)
    borte = (d < breite(c, 0.016, 1.0)) & (d > breite(c, 0.004, 0.0) * gross(c))
    v = np.where(borte, v + 1.3, v)
    return reihe, v


def futter_malen(c):
    """Umgeschlagenes Revers: Futter in hellem Stein (kein Rot: Rot bleibt dem Hutband), Kante dunkel."""
    G, N, n = c["G"], c["N"], len(c["G"])
    v = np.full(n, 6.8) + 1.0 * N[:, 1]
    v = v - 2.5 * (c["dk"] < breite(c, 0.0025, 0.8))
    if gross(c):
        v = v + 0.6 * TB.rauschen3(G, 1.0 / 0.012, 171)
    return np.full(n, R["Stein"]), v


def klappe_malen(c):
    reihe, v = J17.mantel(dict(c, name="teil"), "kragen")
    G = c["G"]
    xs, ys = GLOBAL["klappe"]
    if gross(c):
        for x in xs[[1, 3, 5]]:
            k = np.hypot(G[:, 0] - x, G[:, 1] - (ys[-1] + 0.012)) < 0.0058
            reihe = np.where(k, R["Eisen"], reihe)
            v = np.where(k, np.where(G[:, 1] > ys[-1] + 0.013, 6.5, 4.5), v)
    return reihe, v


MAL = {"riemen": riemen_malen, "scheide": scheide_malen, "griff": griff_malen, "eisen": eisen_malen,
       "holzbuechse": holzbuechse_malen, "beutel": beutel_malen, "pelerine": pelerine_malen, "futter": futter_malen,
       "klappe": klappe_malen}


def malart(cc, art, m):
    if art in ("mantel", "kragen", "aufschlag"):
        return mantel18(cc, art)
    if art == "weste":
        return J16.weste(cc)
    if art in ("hose", "stiefel", "sohle", "handschuh"):
        return J16.leder(cc, art)
    if art == "guertel":
        return J16.guertel(cc)
    if art == "schnalle":
        return J16.schnalle(cc)
    if art == "haar":
        return haar18(cc)
    if art in ("hut", "hutband"):
        return J17.hut(cc, art)
    if art == "weiss":
        return J16.weiss(cc)
    if art == "kopf":
        return kopf18(cc, J16.GESICHT)
    if art == "scheitel":
        return np.full(m, R["Haut"]), np.full(m, 2.4)
    return MAL[art](cc)


# =================================================================================================================================
# SCHATTIERUNG
# =================================================================================================================================
_WERTE = {}


def werte_backen(fig):
    if "w" in _WERTE:
        return _WERTE["w"]
    ao = TB.ao_ecken(fig, strahlen=40, weite=0.14)
    hut = [o for o in fig if o.name.startswith("hat_")]
    if hut:
        # Gesicht: Verdunkelung ohne den Hut. Krempen-AO und Renderschatten addierten sich, die Haut wirkte dunkelbraun
        ohne = TB.bvh_aus([o for o in fig if not o.name.startswith("hat_")])[0]
        ao.update({k: v for k, v in TB.ao_ecken(fig, strahlen=40, weite=0.14, baum=ohne, nur={"head"}).items()
                   if k == "head"})
        f = J11.head_to_game(np.array([(0.0, 0.0, 1.0)]))[0] - J11.head_to_game(np.zeros((1, 3)))[0]
        richtung = (0.35 * f[0], -0.35 * f[2], 1.0)
        kr = TB.schlagschatten_ecken(fig, hut, richtung, weite=0.35, nur={"head"} | {o.name for o in fig
                                                                                   if o.name.startswith("hair_")})
    else:
        kr = {o.name: np.zeros(len(o.data.vertices)) for o in fig}
    _WERTE["w"] = {o.name: np.stack([ao[o.name], kr[o.name]], 1) for o in fig}
    return _WERTE["w"]


def schattierung(c, reihe, v, w):
    G, N, name = c["G"], c["N"], c["name"]
    dunkel = w[:, 0].copy()
    licht = TB.verlauf(N[:, 1], 0.45, 0.85)
    if name.startswith(("coat_", "arm_")) or name == "body":
        by = c["belt_y"]
        dunkel = dunkel + 0.55 * ((G[:, 1] < by) & (G[:, 1] > by - 0.045)) * TB.verlauf(G[:, 1], by - 0.045, by)
    if "saum" in c:                                                    # Saum: Falten-AO kraeftiger, nach unten dunkler
        z = TB.verlauf(c["saum"], 0.40, 0.0)
        dunkel = dunkel * (1.0 + 1.2 * z) + 0.55 * z
        licht = licht * (1 - z)
    if name.startswith("hair_"):
        y0 = c["info"]["V"][:, 1].min()
        licht = np.maximum(licht, TB.verlauf(G[:, 1], y0 + 0.035, y0 + 0.008) * 0.8)
    if name == "head":
        haut = reihe == R["Haut"]
        dunkel = dunkel + 0.15 * w[:, 1] * haut                         # Krempe halb so stark wie in Runde 17
        licht = licht * 0.5
    out = v.copy()
    for rn, (tief, hell) in J17.SCHATTIERUNG.items():
        m = reihe == R[rn]
        if name == "head" and rn != "Haut":
            continue
        if name.startswith("hat_") and not gross(c):
            tief = tief * 0.6
        if name in NEU and rn in ("Eisen", "Holz"):
            tief = tief * 0.6                                            # kleine Teile: keine Schattenbloecke
        out[m] = TB.schattieren(v[m], dunkel[m], licht[m], tief, hell)
    return out


def scharfe_kanten(ob, grad=55.0):
    """Kanten mit Knick ueber `grad` (fuer Lichtkanten an Riemen und Klappen), Spielachsen."""
    me = ob.data
    nachbarn = {}
    for p in me.polygons:
        for ek in p.edge_keys:
            nachbarn.setdefault(ek, []).append(p.index)
    M = ob.matrix_world
    out = []
    grenze = math.cos(math.radians(grad))
    for ek, ps in nachbarn.items():
        if len(ps) == 2 and me.polygons[ps[0]].normal.dot(me.polygons[ps[1]].normal) < grenze:
            a, b = (M @ me.vertices[i].co for i in ek)
            out.append((tuple(a), tuple(b)))
    return J16.b2g(np.array(out, float).reshape(-1, 2, 3)) if out else np.zeros((0, 2, 3))


def malen(fig, info, res):
    W = werte_backen(fig)
    B = TB.backen(fig, res, werte=W)
    obj, fl = B["obj"], B["flaeche"]
    rgb = np.zeros((res, res, 3))
    G_all, N_all = J16.b2g(B["P"]), J16.b2g(B["N"])
    E = J16.erlaubt(res)
    hc = J11.head_to_game(np.array([(0.0, 0.02, -0.012)]))[0]
    krone = J11.head_to_game(np.array([(0.0, 0.112, -0.020)]))[0]
    belt_y = float(info["belt"]["V"][:, 1].min()) if "belt" in info else 1.04
    rgb[:] = REIHEN[J16.LEER[0]][J16.LEER[1]]
    for oi, ob in enumerate(fig):
        ys, xs = np.nonzero(obj == oi)
        if not len(ys):
            continue
        d = info[ob.name]
        if ob.name in NEU and "scharf" not in d:
            d["kanten"] = scharfe_kanten(ob)
            d["scharf"] = True
        c = {"G": G_all[ys, xs], "N": N_all[ys, xs], "px": B["px"][oi], "name": ob.name, "info": d, "res": res,
             "haar_mitte": hc, "krone": krone, "belt_y": belt_y}
        if ob.name.startswith("coat_"):
            c["saum"] = saum_abstand(c["G"], d["saum_tab"])
        c["arten"] = d["arten"][fl[ys, xs]]
        dk, ik = TB.abstand_zu_kanten(c["G"], d["kanten"])
        c["dk"] = dk
        if len(d["kanten"]):
            A = d["kanten"][ik, 0]
            D = d["kanten"][ik, 1] - A
            c["sk"] = ((c["G"] - A) * D).sum(1) / np.maximum(np.linalg.norm(D, axis=1), 1e-9)
        else:
            c["sk"] = np.zeros(len(ys))
        if "leiste" in d:
            c["dl"], _ = TB.abstand_zu_kanten(c["G"], d["leiste"])
        if ob.name == "belt":
            d["halb"] = float(np.percentile(dk, 98))
        reihe = np.zeros(len(ys), int)
        v = np.zeros(len(ys))
        for art in np.unique(c["arten"]):
            m = c["arten"] == art
            cc = {k: (val[m] if isinstance(val, np.ndarray) and len(val) == len(ys) and k not in ("haar_mitte", "krone")
                      else val) for k, val in c.items()}
            reihe[m], v[m] = malart(cc, art, int(m.sum()))
        v = schattierung(c, reihe, v, B["werte"][ys, xs])
        out = np.zeros((len(ys), 3))
        for ri in np.unique(reihe):
            m = reihe == ri
            rn = RN[ri]
            st = TB.stufe_waehlen(v[m], E[rn])
            out[m] = np.asarray(REIHEN[rn], float)[st]
        rgb[ys, xs] = out
    return TB.ausbluten(rgb, obj >= 0, 3 if res <= 128 else 6)


J16.malen = malen

ERF16 = J16.erfassen


def erfassen18(objs):
    info = ERF16(objs)
    for ob in objs:
        if ob.name.startswith("coat_"):
            info[ob.name]["saum_tab"] = saum_tabelle(ob)
    return info


J16.erfassen = erfassen18


# =================================================================================================================================
# EXPORT
# =================================================================================================================================
def export18(objs, path):
    fig = [o for o in objs if o.type == "MESH" and o.name not in J16.PISTOLE]
    saum_verformen(fig)
    neue = VARIANTEN[VARIANTE](fig) if VARIANTE in VARIANTEN else []
    if DOLCH:
        neue += dolch_bauen(fig + neue)
    alle = list(objs) + neue
    gesamt = 0
    for o in alle:
        if o.type != "MESH":
            continue
        o.data.calc_loop_triangles()
        gesamt += len(o.data.loop_triangles)
    teile = {o.name: len(o.data.loop_triangles) for o in neue}
    print("DREIECKE Variante %s: gesamt %d, neue Teile %d %s" % (VARIANTE, gesamt, sum(teile.values()), teile))
    J16.export16(alle, path)


J9.export = export18
J14.main14()
