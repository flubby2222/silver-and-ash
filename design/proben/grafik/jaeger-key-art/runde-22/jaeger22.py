"""Jaeger Runde 22 (Issue #938): Hose mit Schritt und Stiefel mit mehr Einzelheiten.

Urteil des Menschen zu Runde 21: "Hose und schuhe wuerde ich gerne noch ueberarbeiten. Die Stifel sind nicht schlecht,
aber noch etwas bare. [...] Die Hose liegt mir zu weit oben an. Es sieht aus, als haette der charakter keinen schritt."

Laedt jaeger21.py ohne dessen Hauptaufruf und ersetzt nur Unterkoerper, Beine und Stiefel:
1. Hose (tools/models/kleidung_bausteine.py, hose_mit_schritt): ein geschlossenes Netz fuer Becken und beide Beine. Die
   Beine trennen sich am Schrittpunkt (y 0.862, gut 10 cm unter dem Hueftgelenk) statt als zwei Roehren aus dem Rumpf zu
   kommen; Sitz und Vorderteil voller, Reithose aussen am Oberschenkel ausgestellt, Zugfalten vom Schritt schraeg zur
   Innenseite, Stoffstau ueber dem Stiefelrand. Der Rumpf endet jetzt bei y 0.99 in der Hose (TORSO_Y).
2. Stiefel (tools/models/stiefel_bausteine.py): eigene Sohle mit Rahmen und Absatz mit Kante, Knoechelfalten, Rueckennaht,
   Riemen mit Schnallen, straff um den fertigen Schaft gelegt. Varianten (JAEGER_STIEFEL):
   A umgeschlagene braune Stulpe mit Kerbe aussen und Spornriemen ueber den Rist (Empfehlung),
   B gerollter Rand, Riemen unter dem Knie und am Knoechel, C hoher Rand vorn (Kniekachel), Riemen oben und Spornriemen.
3. Bemalung (Regel 33): Hose mit Zugfalten aus dem Schritt, Sitz- und Leistenfalten, Stau-Falten ueber dem Rand,
   Seitennaht; Stiefel mit Kappen- und Fersennaehten, Rueckennaht, Staub unten, Abrieb an Spitze und Ferse; Sohle mit
   hellem Rahmen und geschichtetem Absatz; Stulpe heller Rollrand und dunkler Saum mit Steppnaht.
4. Hose bleibt im Mantel: nach dem Saum-Verformen werden Hosenpunkte, die den Mantel beruehren, entlang des Strahls von der
   Bein- bzw. Koerperachse knapp nach innen gezogen (Ausgabe HOSE22 Mantel).
5. Lichtkanten auf den Handschuhknoecheln eine Stufe staerker (Nachtrag aus Runde 21).
Alles andere wie Runde 21.

Aufruf:  blender --background --python jaeger22.py
Umgebung: JAEGER_HUT=an|aus, JAEGER_STIEFEL=A|B|C (Vorgabe A), JAEGER_HOSE=21 (Beine und Stiefel aus Runde 21 zur
Gegenprobe), JAEGER_AUS / JAEGER_ATLAS / JAEGER_UV wie Runde 21 (Vorgabe in diesem Ordner).
"""
import math
import os
import sys
import types

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "tools", "models"))
import kleidung_bausteine as KB  # noqa: E402
import stiefel_bausteine as SB  # noqa: E402

VARIANTE = os.environ.get("JAEGER_STIEFEL", "A")
ALT = os.environ.get("JAEGER_HOSE") == "21"
os.environ["JAEGER_GURT"] = "unter"
SUFFIX = "_gurt_unter" + ("_ohne_hut" if os.environ.get("JAEGER_HUT", "an") == "aus" else "_mit_hut")
os.environ.setdefault("JAEGER_AUS", os.path.join(HERE, "jaeger_final%s.glb" % SUFFIX))
os.environ.setdefault("JAEGER_ATLAS", os.path.join(HERE, "texturatlas%s" % SUFFIX))
os.environ.setdefault("JAEGER_UV", os.path.join(HERE, "uv_layout%s.png" % SUFFIX))


def load_r21():
    path = os.path.abspath(os.path.join(HERE, "..", "runde-21", "jaeger21.py"))
    src = open(path, encoding="utf-8").read()
    src = src[:src.rfind("\nJ20.HAENDE20_ALT")]
    mod = types.ModuleType("jaeger21")
    mod.__file__ = path
    exec(compile(src, path, "exec"), mod.__dict__)
    return mod


J21 = load_r21()
J20 = J21.J20
J9, J11, J12, J14, J16, J18, TB = J21.J9, J21.J11, J21.J12, J21.J14, J21.J16, J21.J18, J21.TB
R = J16.R
gross, breite = J16.gross, J16.breite
G22 = {}

# ---------------------------------------------------------------------------------------------------------------------------
# Hand: Lichtkante auf den Knoecheln eine Stufe staerker (Runde 21: 1.2)
# ---------------------------------------------------------------------------------------------------------------------------
J21.KNOECHEL_HELL21 = 2.2

# ---------------------------------------------------------------------------------------------------------------------------
# Geometrie
# ---------------------------------------------------------------------------------------------------------------------------
# Rumpf endet in der Hose (vorher 0.90: der Rumpf war unten eine Kuppel in Hosenfarbe, die Beine kamen als Roehren heraus)
TORSO_Y22 = [0.99, 1.05, 1.12, 1.20, 1.28, 1.36, 1.42, 1.465, 1.495, 1.515]
# Stiefelfarben je Teil (nur zum Wiedererkennen der Flaechen beim Bemalen; die Endfarbe kommt aus dem Atlas)
STIEFEL_FARBEN = [(34, 30, 34), (18, 16, 18), (74, 50, 36), (96, 66, 44), (120, 120, 128)]
STIEFEL_ARTEN = ["stiefel22", "sohle22", "stulpe22", "riemen", "eisen"]
STIEFEL_HELL = 1.5


def stiefel_daten():
    if "stiefel" not in G22:
        G22["stiefel"] = {
            name: SB.stiefel(ank, toe, knee, hip, seite=s, variante=VARIANTE)
            for name, s, ank, toe, knee, hip in (("boot_r", 1, J11.ANK_R, J11.TOE_R, J11.KNEE_R, J11.HIP_R),
                                                 ("boot_l", -1, J11.ANK_L, J11.TOE_L, J11.KNEE_L, J11.HIP_L))}
    return G22["stiefel"]


def rumpf(y, alpha):
    alpha = np.asarray(alpha, float)
    O = np.tile((0.0, y, 0.0), (len(alpha), 1))
    D = np.stack([np.sin(alpha), np.zeros_like(alpha), np.cos(alpha)], 1)
    P = J11.radial_hit(J11.torso_sdf, O, D, 0.4)
    return np.hypot(P[:, 0], P[:, 2])


def build_legs22():
    st = stiefel_daten()
    h = KB.hose_mit_schritt(J11.HIP_R, J11.HIP_L, J11.KNEE_R, J11.KNEE_L, rumpf,
                            rand_r=st["boot_r"]["rand"], rand_l=st["boot_l"]["rand"])
    G22["hose"] = h
    J12.finish_multi("leg_hose", h["v"], h["f"], [0] * len(h["f"]), [J12.TROUSER], [J12.BRIGHT])
    print("HOSE22 Ecken %d, Dreiecke %d, Schrittpunkt y %.3f" % (len(h["v"]), sum(len(f) - 2 for f in h["f"]),
                                                                h["schritt"][1]))


def build_boots22():
    for name, st in stiefel_daten().items():
        J12.finish_multi(name, st["v"], st["f"], st["mat"], STIEFEL_FARBEN, [STIEFEL_HELL] * 5)
        print("STIEFEL22 %s Variante %s: Dreiecke %d" % (name, VARIANTE, sum(len(f) - 2 for f in st["f"])))


if not ALT:
    J12.TORSO_Y = TORSO_Y22
    J12.build_legs = build_legs22
    J12.build_boots12 = build_boots22

# ---------------------------------------------------------------------------------------------------------------------------
# Hose bleibt im Mantel und im Stiefel, Stulpe bleibt unter dem Mantel: Strahl von der Achse durch den Punkt; trifft er
# eine fremde Flaeche vor dem Punkt (+ Luft), wird der Punkt knapp davor gezogen (nie weiter als auf 55 % des Abstands)
# ---------------------------------------------------------------------------------------------------------------------------
MANTEL_LUFT = 0.008
STULPE_LUFT = 0.016        # die Vorderkante des Mantels laeuft schraeg ueber die Stulpe: Strahlen zwischen den Ecken
_SAUM18 = J18.saum_verformen


def nach_innen(G, A, baum, luft, nur=None):
    from mathutils import Vector
    D = G - A
    L = np.linalg.norm(D, axis=1)
    D = D / np.maximum(L, 1e-9)[:, None]
    Ab, Db = J18.FB.spiel_zu_blender(A), J18.FB.spiel_zu_blender(D)
    H2 = G.copy()
    zahl, maxs = 0, 0.0
    for i in range(len(G)):
        if L[i] < 0.02 or (nur is not None and not nur[i]):
            continue
        loc, _, _, dist = baum.ray_cast(Vector(Ab[i]), Vector(Db[i]), float(L[i] + luft))
        if loc is None or dist < 0.55 * L[i]:
            continue
        neu = max(0.55 * L[i], dist - luft)
        if neu < L[i]:
            H2[i] = A[i] + D[i] * neu
            zahl += 1
            maxs = max(maxs, L[i] - neu)
    return H2, zahl, maxs


DELLE_FAECHER = 24


def delle_anwenden(G, c, d, delle, w):
    """Zieht Punkte radial zur Achse (c, d) um delle(Winkel) * w nach innen (gleiche Delle fuer Stiefel und Hose)."""
    hh = (G - c) @ d
    q = G - (c + hh[:, None] * d)
    r = np.linalg.norm(q, axis=1)
    f, a = SB.ring_rahmen(d, 1)
    phi = np.arctan2(q @ a, q @ f)
    k = (phi + math.pi) / (2 * math.pi) * DELLE_FAECHER - 0.5
    m = np.interp(k, np.arange(DELLE_FAECHER), delle, period=DELLE_FAECHER) * w
    m = np.minimum(m, 0.45 * r)
    return G - q / np.maximum(r, 1e-9)[:, None] * m[:, None]


def stulpe_unter_mantel(fig):
    """Wo der Mantel eng ueber der Stulpe liegt, drueckt er sie ein: Delle je Winkel aus den Strahl-Treffern, geglaettet,
    fuer die ganze Stulpe und den Schaftrand gleich (sonst stuende die Hose aus der eingedrueckten Stulpe heraus)."""
    mantel = [o for o in fig if o.name.startswith("coat_")]
    baum = TB.bvh_aus(mantel)[0]
    G22["delle"] = {}
    for ob in fig:
        if not ob.name.startswith("boot_"):
            continue
        rd = G22["stiefel"][ob.name]["rand"]
        c, d = np.asarray(rd["mitte"], float), SB._n(rd["achse"])
        G = J18.spiel_ecken(ob)
        hh = (G - c) @ d
        A = c + hh[:, None] * d
        oben = hh > -0.12
        H2, zahl, maxs = nach_innen(G, A, baum, STULPE_LUFT, nur=oben)
        mv = np.linalg.norm(H2 - G, axis=1)
        f, a = SB.ring_rahmen(d, 1)
        q = G - A
        k = (((np.arctan2(q @ a, q @ f) + math.pi) / (2 * math.pi) * DELLE_FAECHER).astype(int)) % DELLE_FAECHER
        delle = np.zeros(DELLE_FAECHER)
        np.maximum.at(delle, k[oben], mv[oben])
        for _ in range(2):                                          # weich auslaufen lassen
            delle = np.maximum(delle, 0.6 * np.maximum(np.roll(delle, 1), np.roll(delle, -1)))
        G22["delle"][ob.name] = (c, d, delle)
        w = TB.verlauf(hh, -0.16, -0.10)
        J18.ecken_setzen(ob, delle_anwenden(G, c, d, delle, w))
        print("STIEFEL22 %s Mantel: Delle bis %.4f m (%d Punkte trafen den Mantel)" % (ob.name, delle.max(), zahl))


def hose_im_mantel(fig):
    hose = [o for o in fig if o.name == "leg_hose"]
    huelle = [o for o in fig if o.name.startswith(("coat_", "boot_"))]
    if not hose or "hose" not in G22:
        return
    ob, h = hose[0], G22["hose"]
    G = J18.spiel_ecken(ob)
    teil = h["teil"]
    for s, name in ((1, "boot_r"), (-1, "boot_l")):
        if name in G22.get("delle", {}):
            c, d, delle = G22["delle"][name]
            m = teil == s
            hh = (G[m] - c) @ d
            G[m] = delle_anwenden(G[m], c, d, delle, TB.verlauf(hh, 0.08, 0.03))
    A = np.zeros_like(G)
    A[:, 1] = G[:, 1]
    for s in (1, -1):
        m = teil == s
        H, K = (np.asarray(p, float) for p in h["achsen"][s])
        t = np.clip((H[1] - G[m, 1]) / (H[1] - K[1]), 0, 1.2)
        A[m] = H + (K - H) * t[:, None]
        A[m, 1] = G[m, 1]
    H2, zahl, maxs = nach_innen(G, A, TB.bvh_aus(huelle)[0], MANTEL_LUFT)
    J18.ecken_setzen(ob, H2)
    print("HOSE22 Mantel und Stiefel: %d Punkte nach innen gezogen, hoechstens %.4f m" % (zahl, maxs))


def saum_verformen22(fig):
    _SAUM18(fig)
    stulpe_unter_mantel(fig)
    hose_im_mantel(fig)


if not ALT:
    J18.saum_verformen = saum_verformen22

# ---------------------------------------------------------------------------------------------------------------------------
# Arten der Flaechen und Kanten fuer die Bemalung
# ---------------------------------------------------------------------------------------------------------------------------
_ART16 = J18.ART16
_HELL = [tuple(min(255, k * STIEFEL_HELL) for k in c) for c in STIEFEL_FARBEN]


def art22(name, col):
    if ALT:
        return _ART16(name, col)
    if name == "leg_hose":
        return "hose22"
    if name.startswith("boot_"):
        i = min(range(5), key=lambda k: sum((a - b) ** 2 for a, b in zip(_HELL[k], col)))
        return STIEFEL_ARTEN[i]
    return _ART16(name, col)


J18.ART16 = art22
_ERF = J16.erfassen


def erfassen22(objs):
    info = _ERF(objs)
    for ob in objs:
        if ob.name.startswith("boot_") and not ALT:
            d = info[ob.name]
            sk = J18.scharfe_kanten(ob, grad=50.0)
            d["kanten"] = np.concatenate([d["kanten"], sk]) if len(d["kanten"]) else sk
            d["scharf"] = True
    return info


J16.erfassen = erfassen22


# ---------------------------------------------------------------------------------------------------------------------------
# Malfunktionen (Werte in Stufen der Reihe; Schattierung nach Regel 33 kommt danach aus J18.schattierung)
# ---------------------------------------------------------------------------------------------------------------------------
def rille(c, v, s, per, zone, tief=1.4, hell=1.0, w_m=0.0022):
    """Querfalten entlang der Koordinate s (Meter): dunkle Rille, daneben (zu groesserem s) eine helle Kante."""
    per = max(per, 3.5 * c["px"])
    w = breite(c, w_m, 1.0)
    d = TB.streifen(s, per, w) > 0.5
    h = TB.streifen(s - w * 1.1, per, w) > 0.5
    return v - tief * (d & zone) + hell * (h & zone & ~d)


def bein_lage(G, s, h):
    """Lage am Bein der Seite s: Hoehe y, Winkel phi (Grad; 0 vorn, 90 aussen, -90 innen) um die Achse Huefte-Knie."""
    H, K = (np.asarray(p, float) for p in h["achsen"][s])
    t = np.clip((H[1] - G[:, 1]) / (H[1] - K[1]), 0, 1.3)
    A = H + (K - H) * t[:, None]
    d = G - A
    phi = np.degrees(np.arctan2(s * d[:, 0], d[:, 2]))
    return phi, np.hypot(d[:, 0], d[:, 2])


def hose22(c):
    G, N, n = c["G"], c["N"], len(c["G"])
    h = G22["hose"]
    v = np.full(n, 3.3) + 0.5 * N[:, 1]
    if gross(c):
        v = v + 0.25 * TB.rauschen3(G, 1.0 / 0.030, 221)
    C = h["schritt"]
    for s in (1, -1):
        seite = (G[:, 0] * s) > 0
        phi, r = bein_lage(G, s, h)
        y = G[:, 1]
        # Zugfalten: vom Schritt schraeg nach vorn-unten zur Innenseite des Oberschenkels (Linien gleicher Koordinate u)
        u = np.radians(phi) * 0.085 - 0.55 * (y - 0.90)
        zone = seite & (y < 0.895) & (y > 0.70) & (phi > -125) & (phi < 25)
        zone &= TB.verlauf(y, 0.70, 0.80) * TB.verlauf(phi, 25, -10) > 0.3
        v = rille(c, v, u, 0.030, zone, tief=1.5, hell=0.9)
        # Leistenfalten: kurze Faecher vom Schritt nach oben-aussen (vorn)
        a = np.degrees(np.arctan2(s * (G[:, 0] - C[0]), G[:, 1] - C[1]))
        dist = np.hypot(G[:, 0] - C[0], G[:, 1] - C[1])
        zone = seite & (G[:, 2] > C[2]) & (dist > 0.015) & (dist < 0.075) & (a > 15) & (a < 80)
        v = rille(c, v, np.radians(a) * 0.05, 0.016, zone, tief=1.3, hell=0.8)
        # Sitzfalten: flache Boegen unter dem Gesaess (hinten)
        zone = seite & (G[:, 2] < C[2] - 0.02) & (y > 0.83) & (y < 0.905) & (np.abs(G[:, 0]) < 0.15)
        v = rille(c, v, y + 0.25 * (np.abs(G[:, 0]) - 0.07) ** 2 * 10, 0.020, zone, tief=1.2, hell=0.7)
        # Seitennaht aussen (Key-Art)
        if gross(c):
            naht = seite & (np.abs(phi - 90) * np.pi / 180 * r < breite(c, 0.0012, 0.8)) & (y < 0.93)
            v = v - 1.0 * naht
        # Stoffstau ueber dem Stiefelrand: dichte Querfalten mit Welle, unten dunkel (Rand wirft Schatten)
        if s in h["stau"]:
            rc, ra, rr, rk = h["stau"][s]
            hh = (G - rc) @ ra
            welle = 0.004 * np.sin(np.radians(phi) * 3.0 + (0.7 if s > 0 else 2.1))
            zone = seite & (hh > 0.0) & (hh < 0.07)
            v = rille(c, v, hh + welle, 0.014, zone, tief=1.4, hell=1.0)
            v = v - 1.2 * (seite & (hh < 0.008))
    return np.full(n, R["Stein"]), v


def fuss_lage(c):
    st = G22["stiefel"][c["name"]]
    O, xf, up, zf = st["fuss"]
    q = c["G"] - O
    return st, q @ xf, q @ up, q @ zf


def schaft_lage(st, G):
    """Abstand quer zur Rueckennaht und ob hinten (Schaft zwischen Knoechel und Knie)."""
    ank = np.asarray(st["schaft"][1][0], float)
    kn = np.asarray(st["schaft"][7][0], float)
    d = SB._n(kn - ank)
    t = np.clip((G - ank) @ d, 0, None)
    A = ank + t[:, None] * d
    f, a = SB.ring_rahmen(d, st["seite"])
    q = G - A
    return q @ a, q @ f, t


def stiefel22(c):
    G, N, n = c["G"], c["N"], len(c["G"])
    st, x, y, z = fuss_lage(c)
    # Grundton auf Stufenmitte (1.0), kein Rauschen: gewachstes Leder ist glatt, Koernung waere gegen Regel 33
    v = np.full(n, 1.0) + 0.3 * (N[:, 1] > 0.5)
    w = breite(c, 0.0016, 0.9)
    fuss = y < 0.11
    # Zehenkappe: Naht quer ueber den Vorfuss (leicht nach vorn gebogen), Kappe poliert eine halbe Stufe heller
    kz = 0.100 + 0.25 * (x / 0.05) ** 2 * 0.02
    v = v + 0.5 * (fuss & (z > kz))
    v = v - 1.4 * (fuss & (np.abs(z - kz) < w) & (y > 0.025))
    # Fersenkappe: Naht vorn und oben um die Ferse
    fk = (z < -0.030) & (y < 0.078) & (y > 0.030)
    v = v - 1.4 * (fk & ((z > -0.030 - w) | (y > 0.078 - w)))
    v = v + 0.4 * (fk & (z < -0.034) & (y < 0.074))
    # Rueckennaht den Schaft hinauf
    quer, vor, t = schaft_lage(st, G)
    v = v - 1.2 * ((np.abs(quer) < w * 0.7) & (vor < 0) & (y > 0.09))
    # Seitennaht aussen, vom Knoechel bis unter die Stulpe
    v = v - 1.2 * ((np.abs(vor) < w * 0.7) & (quer > 0) & (y > 0.10))
    if gross(c):
        stich = (np.abs(np.abs(quer) - 0.004) < 0.0007) & (vor < 0) & (y > 0.09) & (TB.streifen(y, 0.006, 0.003) > 0.5)
        v = v - 0.9 * stich
        stich = (np.abs(np.abs(vor) - 0.004) < 0.0007) & (quer > 0) & (y > 0.10) & (TB.streifen(y, 0.006, 0.003) > 0.5)
        v = v - 0.9 * stich
        stich = (np.abs(z - kz + 0.004) < 0.0007) & fuss & (y > 0.025) & (TB.streifen(x, 0.006, 0.003) > 0.5)
        v = v - 0.9 * stich
    # gewachstes Leder: Glanzstreifen vorn am Schaft (eine Lichtkante, die den Schaft rund macht)
    glanz = (vor > 0) & (np.abs(quer + 0.012 * st["seite"]) < 0.010) & (y > 0.16)
    v = v + 1.0 * glanz
    # Knoechelfalten: drei breite Falten vorn und seitlich (die Ziehharmonika steckt schon in der Form), Kniekehle hinten
    c["mitte"] = c["info"]["V"][:, [0, 2]].mean(0)
    zone = (y > 0.115) & (y < 0.195) & (vor > -0.01)
    v = rille(c, v, y + 0.004 * np.sin(np.arctan2(quer, vor) * 2.0), 0.026, zone, tief=1.0, hell=1.4, w_m=0.0030)
    zone = (vor < 0) & (t > 0.27) & (t < 0.34)
    v = rille(c, v, t, 0.032, zone, tief=0.9, hell=0.9, w_m=0.0030)
    # Abrieb an Spitze und Ferse, Staub unten (Regel 33: schmutzige Saeume)
    sp = c["info"]["spitze"]
    dsp = np.linalg.norm(G - sp, axis=1)
    abrieb = TB.verlauf(dsp, 0.045, 0.020) > 0.5
    abrieb |= (z < -0.062) & (y < 0.050) & (y > 0.015)
    v = np.where(abrieb, np.maximum(v, 0) + 1.5, v)
    # Staub als ein zusammenhaengender Saum unten, grob gewellt statt gesprenkelt
    staub = TB.verlauf(y, 0.050, 0.022) + 0.25 * TB.rauschen3(G, 1.0 / 0.040, 235)
    v = np.where(staub > 0.6, np.maximum(v, 2.5), v)
    return np.full(n, R["Stein"]), v


def sohle22(c):
    G, N, n = c["G"], c["N"], len(c["G"])
    st, x, y, z = fuss_lage(c)
    v = np.full(n, 1.0) + 0.4 * N[:, 1]
    v = v + 1.4 * (N[:, 1] > 0.6)                                       # Rahmen oben: Lichtkante
    absatz = (z < -0.014) & (N[:, 1] < 0.5) & (N[:, 1] > -0.5)
    if gross(c):
        v = v - 0.8 * (absatz & (TB.streifen(y, 0.0075, 0.0018) > 0.5))  # geschichteter Absatz
        v = v - 0.7 * ((N[:, 1] > 0.6) & (TB.streifen(z, 0.005, 0.0022) > 0.5))   # Rahmennaht
    v = v + 1.2 * ((y < 0.004) & (N[:, 1] > -0.6) & (N[:, 1] < 0.6))   # abgelaufene Kante
    v = np.where((y < 0.012) & (TB.rauschen3(G, 1.0 / 0.030, 237) > 0.2), v + 0.8, v)  # Staub an der Kante
    return np.full(n, R["Stein"]), v


def stulpe22(c):
    G, N, n = c["G"], c["N"], len(c["G"])
    st = G22["stiefel"][c["name"]]
    rd = st["rand"]
    hh = (G - np.asarray(rd["mitte"])) @ SB._n(rd["achse"])
    v = np.full(n, 0.6) + 0.3 * (N[:, 1] > 0.5)
    v = v + 0.8 * (hh > -0.006)                                         # Rollrand im Licht
    saum = c["dk"] < breite(c, 0.0035, 1.0)
    v = v - 1.0 * saum
    if gross(c):
        v = v - 0.9 * ((np.abs(c["dk"] - 0.007) < 0.0008) & (TB.streifen(c["sk"], 0.006, 0.003) > 0.5))
    v = np.minimum(v, 1.6)                                              # dunkelbraun bleiben, die Lichtkante kommt aus der Schattierung
    return np.full(n, R["Holz"]), v


def riemen22(c):
    reihe, v = J18.MAL["riemen"](c)
    return reihe, v - 0.6


_MALART18 = J18.malart
MAL22 = {"hose22": hose22, "stiefel22": stiefel22, "sohle22": sohle22, "stulpe22": stulpe22}


def malart22(cc, art, m):
    if art in MAL22:
        return MAL22[art](cc)
    if art == "riemen" and cc["name"].startswith("boot_"):
        return riemen22(cc)
    return _MALART18(cc, art, m)


J18.malart = malart22

J20.HAENDE20_ALT = J20.haende20
J20.haende20 = J21.haende21
J9.export = J20.export20
J14.main14()
