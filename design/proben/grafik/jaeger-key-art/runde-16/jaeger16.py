"""Jaeger Runde 16 (Issue #938): Texturen. Die Form aus Runde 15 ist abgenommen (mit und ohne Hut); hier kommen UVs und ein
prozedural gemalter Texturatlas dazu. An der Geometrie aendert sich nichts.

Ablauf: Runde 15 baut alle Teile wie bisher. Vor dem Export (J9.export) bekommt jedes Teil der Figur (ohne Pistole) UVs in
einem gemeinsamen Atlas, dann wird der Atlas gemalt (textur_bausteine: Texel -> Ort auf der Figur -> Malfunktion) und als
einzige Textur eingebettet. Die Pistole behaelt Textur und UVs der Spielwaffe assets/models/pistol.glb.

Zwei Groessen aus demselben Lauf, beide nur mit Farben der Hauptpalette (Haut als eigene Reihe, siehe unten):
- 128 x 128 (Spiel, Art Bible: eine Textur je Figur, hoechstens 32 Farben), Linien mindestens einen Texel breit;
- 1024 x 1024 (Key-Art, ADR 0012), dieselben Malfunktionen, Linien in Millimetern, ganze Palettenreihen.

Farbreihen (Hauptpalette): Mantel Stoff, Weste/Hose/Leder/Hut Stein, Haar und Guertel Holz, Schnalle und Mantelknoepfe Eisen,
Westenknoepfe Messing, Hutband Blutrot, Jabot und Rueschen Weiss (Stoff 6-7 als kuehler Schatten, Knochen 7 als Weiss).
Die Haut liegt nicht in der Palette (Haut/Knochen ist Ghul-Haut, gruenlich); sie bleibt als eigene Reihe um den bisherigen
Hautton, nach Regel 4 der Farben (Spielfigur bleibt unveraendert, bis der Mensch anderes entscheidet).

Aufruf:  blender --background --python jaeger16.py
Umgebung: JAEGER_HUT=an|aus, JAEGER_GESICHT=A|B|C, JAEGER_AUFL=128,1024, JAEGER_AUS=pfad.glb (128er-Fassung; die Key-Art-
Fassung bekommt _keyart im Namen), JAEGER_ATLAS=pfad-ohne-endung fuer die Atlas-Bilder.
"""
import math
import os
import sys
import types

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", "..", "..", ".."))
HUT = os.environ.get("JAEGER_HUT", "an")
SUFFIX = "_ohne_hut" if HUT == "aus" else "_mit_hut"
os.environ.setdefault("JAEGER_AUS", os.path.join(HERE, "jaeger16%s.glb" % SUFFIX))
GESICHT = os.environ.get("JAEGER_GESICHT", "B")
AUFL = [int(a) for a in os.environ.get("JAEGER_AUFL", "128,1024").split(",")]
ATLAS = os.environ.get("JAEGER_ATLAS", os.path.join(HERE, "texturatlas%s" % SUFFIX))
UV_BILD = os.environ.get("JAEGER_UV", os.path.join(HERE, "uv_layout%s.png" % SUFFIX))

sys.path.insert(0, os.path.join(ROOT, "tools", "models"))
import textur_bausteine as TB  # noqa: E402


def load_r15():
    path = os.path.abspath(os.path.join(HERE, "..", "runde-15", "jaeger15.py"))
    src = open(path, encoding="utf-8").read()
    src = src[:src.rstrip().rfind("\nJ14.main14()")]
    mod = types.ModuleType("jaeger15")
    mod.__file__ = path
    exec(compile(src, path, "exec"), mod.__dict__)
    return mod


J15 = load_r15()
J14, J13, J12, J11, J9 = J15.J14, J15.J13, J15.J12, J15.J11, J15.J9
J12.HERE = HERE
PISTOLE = {"barrel", "cock", "fittings", "stock"}

# =================================================================================================================================
# FARBREIHEN
# =================================================================================================================================
PAL = TB.palette_laden(os.path.join(ROOT, "assets", "palette", "hauptpalette.json"))
HAUT = [(58, 36, 40), (98, 64, 60), (138, 100, 88), (176, 138, 120), (200, 166, 146), (222, 194, 174)]   # 3 = bisheriger Ton
REIHEN = {
    "Stoff": PAL["Stoff"], "Stein": PAL["Stein"], "Holz": PAL["Holz"], "Eisen": PAL["Eisen"],
    "Messing": PAL["Messing/Gold"], "Blutrot": PAL["Blutrot"], "Knochen": PAL["Haut/Knochen"],
    "Weiss": [PAL["Stoff"][6], PAL["Stoff"][7], PAL["Haut/Knochen"][7]],
    "Haut": HAUT,
}
RN = list(REIHEN)
R = {n: i for i, n in enumerate(RN)}
# Spiel (128): erlaubte Stufen je Reihe, zusammen hoechstens 32 Farben
ERLAUBT_SPIEL = {"Stoff": [2, 3, 4], "Stein": [0, 1, 2, 3, 5, 7, 9], "Holz": [1, 2, 3, 4], "Eisen": [3, 4, 6, 7],
                 "Messing": [3, 5], "Blutrot": [1, 2], "Knochen": [6], "Weiss": [0, 1, 2], "Haut": [1, 2, 3, 4]}
LEER = ("Stein", 0)                                   # Farbe der unbelegten Texel (Nebelfarbe)


def erlaubt(res):
    if res <= 128:
        return ERLAUBT_SPIEL
    return {n: list(range(len(REIHEN[n]))) for n in RN}


# =================================================================================================================================
# TEILE: welche Malfunktion fuer welches Objekt und welche Flaeche (nach der bisherigen Flaechenfarbe)
# =================================================================================================================================
def art_von(name, col):
    def naechste(tab):
        return min(tab, key=lambda k: sum((a - b) ** 2 for a, b in zip(tab[k], col)))
    if name.startswith(("coat_", "arm_")):
        return "mantel"
    if name == "collar":
        return "kragen"
    if name.startswith("cuff_"):
        return "aufschlag"
    if name == "body":
        return naechste({"mantel": (47, 51, 74), "hose": (50, 47, 62), "weste": (87, 77, 71)})
    if name.startswith("leg_"):
        return "hose"
    if name.startswith("boot_"):
        return naechste({"stiefel": (54, 48, 54), "sohle": (33, 30, 33)})
    if name.startswith("hand_"):
        return "handschuh"
    if name == "belt":
        return "guertel"
    if name == "buckle":
        return "schnalle"
    if name == "hair_part":
        return "scheitel"
    if name.startswith("hair_"):
        return "haar"
    if name == "head":
        return "kopf"
    if name == "hat_band":
        return "hutband"
    if name.startswith("hat_"):
        return "hut"
    if name.startswith(("jabot_", "ruffle_")):
        return "weiss"
    raise ValueError("unbekanntes Teil %s" % name)


def mat_farbe(m):
    c = m.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value
    return tuple(int(round((max(x, 0.0) ** (1 / 2.2)) * 255)) for x in c[:3])


def b2g(a):
    """Blender (x, y, z) -> Spiel (x, y=z, z=-y)."""
    a = np.asarray(a, float)
    return np.stack([a[..., 0], a[..., 2], -a[..., 1]], -1)


def erfassen(objs):
    """Vor dem Tausch der Materialien: Art je Flaeche, Kanten fuer Naehte, Knopfleiste, Kenngroessen je Teil."""
    info = {}
    for ob in objs:
        me = ob.data
        farben = [mat_farbe(m) for m in me.materials]
        arten = [art_von(ob.name, farben[p.material_index]) for p in me.polygons]
        k = TB.kanten(ob, material_wechsel=not ob.name.startswith("hair_"))
        d = {"arten": np.array(arten), "kanten": b2g(k) if len(k) else np.zeros((0, 2, 3))}
        V = b2g(np.array([tuple(ob.matrix_world @ v.co) for v in me.vertices]))
        d["V"] = V
        if ob.name == "body":
            mi = {a: farben.index(min(farben, key=lambda c: sum((x - y) ** 2 for x, y in zip(c, ref))))
                  for a, ref in (("mantel", (47, 51, 74)), ("weste", (87, 77, 71)))}
            kv = TB.kanten(ob, paar=(mi["mantel"], mi["weste"]))
            d["leiste"] = b2g(kv)
            ys = d["leiste"][..., 1].ravel()
            d["leiste_y"] = (float(ys.min()), float(ys.max()))
            wv = [p for p in me.polygons if arten[p.index] == "weste"]
            yw = [V[i][1] for p in wv for i in p.vertices]
            d["weste_y"] = (min(yw), max(yw))
        if ob.name.startswith("boot_"):
            fuss = V[V[:, 1] < 0.06]
            knoechel = V[(V[:, 1] > 0.10) & (V[:, 1] < 0.16)][:, [0, 2]].mean(0)
            h = np.hypot(fuss[:, 0] - knoechel[0], fuss[:, 2] - knoechel[1])
            d["spitze"] = fuss[h.argmax()]
        if ob.name.startswith("ruffle_"):
            c = V.mean(0)
            w, vec = np.linalg.eigh(np.cov((V - c).T))
            d["achse"] = (c, vec[:, 0])                  # kleinste Streuung = Achse des Rings um das Handgelenk
        info[ob.name] = d
    return info


# =================================================================================================================================
# MALFUNKTIONEN: jede liefert (Reihe, Wert in Stufen) je Texel. c = dict mit G (Ort, Spiel), N (Normale), px (m je Texel),
# dk (Abstand zur naechsten Naht/Kante), sk (Lage entlang dieser Kante), name, info, res.
# =================================================================================================================================
def gross(c):
    return c["res"] > 256


def breite(c, m, f=1.0):
    """Linienbreite: m Meter, aber mindestens f Texel."""
    return max(m, f * c["px"])


def naht(c, v, abstand=0.010, hell=0.7, dunkel=0.9, punktiert=True):
    """Helle Kante am Stoffrand, eine Steppnaht parallel dazu (in der Key-Art als Stiche)."""
    dk, px = c["dk"], c["px"]
    v = v + hell * (dk < breite(c, 0.0015, 0.8))
    s0 = max(abstand, 2.0 * px)
    ln = np.abs(dk - s0) < breite(c, 0.0012, 0.5)
    if punktiert and gross(c):
        per = max(0.007, 3 * px)
        ln = ln & (TB.streifen(c["sk"], per, 0.6 * per) > 0.5)
    return v - dunkel * ln


def koernung(c, v, staerke=0.6, seed=1):
    """Leise Stoffkoernung: in der Key-Art feiner Koeper (schraege Rippen, unterbrochen), im Spiel nur vereinzelte Texel."""
    G, px = c["G"], c["px"]
    if gross(c):
        s = (G[:, 0] + G[:, 1]) * 0.7071 + 0.5 * G[:, 2]
        rippe = TB.streifen(s, 3.2 * px, 1.0 * px) > 0.5
        luecke = TB.rauschen3(G, 1.0 / (7 * px), seed) > 0.45
        return v - staerke * (rippe & luecke)
    return v                                             # Spiel: ein Texel ist ~4 cm, Koernung wuerde zu Flecken


def mantel(c, art):
    """Im Spiel (128) ist ein Texel am Mantel knapp 4 cm gross: dort nur Flaechen (Aufschlagkante, Staub am Saum, leise
    Koernung). Naehte, Steppung und Knoepfe malt nur die Key-Art-Fassung, sie wuerden im Spiel zu Balken."""
    G, n = c["G"], len(c["G"])
    v = np.full(n, {"mantel": 3.0, "kragen": 3.1, "aufschlag": 3.25}[art])
    v = koernung(c, v)
    if gross(c):
        if c["name"] == "body":
            v = naht(c, v, 0.012, hell=0.0)               # Steppnaht an der Kante zur Weste
        else:
            v = naht(c, v, 0.012 if art != "aufschlag" else 0.009, hell=0.8 if art == "aufschlag" else 0.6)
    elif art == "aufschlag":
        v = v + 0.9 * (c["dk"] < 0.6 * c["px"])           # Kante des Aufschlags, ein Texel
    reihe = np.full(n, R["Stoff"])
    if c["name"].startswith("coat_"):                    # Saum: Staub in Flecken, nach oben ausduennend
        y0 = c["info"]["V"][:, 1].min()
        hoehe = 0.10 if gross(c) else 0.12
        zone = TB.verlauf(G[:, 1], y0 + hoehe, y0 + 0.005)
        fl = TB.rauschen3(G, 1.0 / max(0.012, 1.2 * c["px"]), 7) * 0.5 + 0.5
        staub = zone * fl > (0.42 if gross(c) else 0.50)
        if gross(c):
            fein = TB.rauschen3(G, 1.0 / 0.004, 8) > 0.0
            reihe = np.where(staub & fein, R["Stein"], reihe)
            v = np.where(staub & fein, np.where(fl > 0.75, 5.0, 4.0), v)
        else:
            reihe = np.where(staub, R["Stein"], reihe)
            v = np.where(staub, 3.0, v)
    if c["name"] == "body" and "leiste" in c["info"] and gross(c):   # Knoepfe neben der Kante zur Weste, Silber
        lo, hi = c["info"]["leiste_y"]
        rb = breite(c, 0.0065, 0.6)
        off = max(0.017, 1.5 * c["px"] + rb)
        dl = c["dl"]
        for yb in np.linspace(lo + 0.05, hi - 0.09, 4):
            r = np.hypot(G[:, 1] - yb, dl - off)
            k = (r < rb) & (c["arten"] == "mantel")
            reihe = np.where(k, R["Eisen"], reihe)
            vk = np.where(G[:, 1] > yb + 0.25 * rb, 7.0, np.where(G[:, 1] < yb - 0.3 * rb, 3.6, 5.8))
            v = np.where(k, vk, v)
    return reihe, v


def weste(c):
    G, n = c["G"], len(c["G"])
    v = np.full(n, 7.0)
    reihe = np.full(n, R["Stein"])
    lo, hi = c["info"]["weste_y"]
    vorn = (G[:, 2] > 0) & (c["arten"] == "weste")
    if not gross(c):                                    # Spiel: Knoepfe waeren bei ~4 cm je Texel Kloetze; nur die Flaeche
        return reihe, v
    per = max(0.032, 4.5 * c["px"])
    w = breite(c, 0.0035, 1.0)
    s = G[:, 1] + 0.55 * np.abs(G[:, 0])                # Zugfalten schraeg von der Knopfleiste nach aussen-oben
    teil = TB.rauschen3(G, 1.0 / 0.05, 11) > -0.1
    dunkel = (TB.streifen(s, per, w) > 0.5) & teil
    hell = (TB.streifen(s - w * 1.1, per, w) > 0.5) & teil
    v = v - 2.0 * dunkel + 2.0 * hell
    v = v + 0.5 * (TB.rauschen3(G, 1.0 / (2.0 * c["px"]), 12) > 0.55)
    rb = breite(c, 0.0050, 0.6)
    for yb in np.arange(hi - 0.035, lo + 0.03, -max(0.034, 2.5 * rb)):
        r = np.hypot(G[:, 0] - 0.0, G[:, 1] - yb)
        k = (r < rb) & vorn
        reihe = np.where(k, R["Messing"], reihe)
        v = np.where(k, np.where(G[:, 1] > yb - 0.2 * rb, 5.0, 3.0), v)
    return reihe, v


def falten(c, v, y0, y1, per=0.024, welle=0.006, seite=None):
    """Lederfalten quer: dunkle Rille, darueber eine helle Kante (Licht von oben)."""
    G = c["G"]
    az = np.arctan2(G[:, 0] - c["mitte"][0], G[:, 2] - c["mitte"][1])
    s = G[:, 1] + welle * np.sin(az * 3.0 + G[:, 1] * 40.0)
    zone = (G[:, 1] > y0) & (G[:, 1] < y1)
    if seite is not None:
        zone &= np.cos(az - seite) > 0.1
    per = max(per, 3.5 * c["px"])
    w = breite(c, 0.0025, 1.0)
    d = TB.streifen(s, per, w) > 0.5
    h = TB.streifen(s - w * 1.1, per, w) > 0.5
    return v - 1.6 * (d & zone) + 1.2 * (h & zone & ~d)


def leder(c, art):
    G, N, n = c["G"], c["N"], len(c["G"])
    basis = {"hose": 3.0, "stiefel": 3.0, "sohle": 1.0, "handschuh": 4.6}[art]
    v = np.full(n, basis) + 0.5 * N[:, 1]
    if gross(c):
        v = v + 0.6 * TB.rauschen3(G, 1.0 / 0.018, 21, oktaven=2)
    V = c["info"]["V"]
    c["mitte"] = V[:, [0, 2]].mean(0)
    if art == "stiefel":
        v = falten(c, v, 0.07, 0.17, 0.022, seite=0.0)                       # Knoechel vorn
        v = falten(c, v, 0.40, 0.56, 0.030, seite=math.pi)                   # Kniekehle
        v = v + 0.9 * (c["dk"] < breite(c, 0.002, 0.8))                       # Schaftkante
        sp = c["info"]["spitze"]
        dsp = np.linalg.norm(G - sp, axis=1)
        abrieb = TB.verlauf(dsp, 0.055, 0.015) * (0.6 + 0.4 * TB.rauschen3(G, 1.0 / 0.012, 23)) > 0.45
        v = np.where(abrieb, np.maximum(v, 0) + 2.0, v)
    if art == "hose":
        v = falten(c, v, 0.64, 0.76, 0.028)                                  # Bausch ueber dem Stiefelschaft
        v = falten(c, v, 0.92, 1.00, 0.030, seite=0.0)                       # Leiste
    if art == "handschuh":
        v = naht(c, v, 0.006, hell=0.0, dunkel=1.2)
    return np.full(n, R["Stein"]), v


def guertel(c):
    G, n = c["G"], len(c["G"])
    v = np.full(n, 3.0)
    dk = c["dk"]
    v = v - 1.3 * (dk < breite(c, 0.0018, 0.9))
    if gross(c):
        v = v + 1.0 * ((dk >= breite(c, 0.0018, 0.9)) & (dk < breite(c, 0.0018, 0.9) * 2))
        per = max(0.006, 3 * c["px"])
        st = (np.abs(dk - max(0.006, 3 * c["px"])) < 0.5 * c["px"]) & (TB.streifen(c["sk"], per, 0.6 * per) > 0.5)
        v = v - 1.0 * st
        v = v + 0.5 * TB.rauschen3(G, 1.0 / 0.015, 31)
    az = np.arctan2(G[:, 0], G[:, 2])                    # 0 = vorn (Schnalle)
    breite_h = c["info"]["halb"]
    abst = max(0.022, 2.6 * c["px"]) / 0.17
    rb = breite(c, 0.0032, 0.5)
    mitte = dk > breite_h * 0.55
    for k in range(5):
        a = 0.22 + k * abst
        ort = np.hypot((az - a) * 0.17, dk - breite_h)
        v = np.where((ort < rb) & mitte, 0.6, v)
    return np.full(n, R["Holz"]), v


def schnalle(c):
    N, n = c["N"], len(c["G"])
    v = 6.2 + 0.9 * N[:, 1]
    if gross(c):
        v = v - 2.0 * (c["dk"] < breite(c, 0.0010, 0.8))
    return np.full(n, R["Eisen"]), v


def haar(c):
    G, N, n = c["G"], c["N"], len(c["G"])
    hc = c["haar_mitte"]
    krone = c["krone"]
    v = np.full(n, 2.45)
    if c["name"] == "hair_back":
        v -= 0.5
    d = np.linalg.norm(G - krone, axis=1)
    wurzel = TB.verlauf(d, 0.10, 0.045)                 # 1 am Wirbel, weich auslaufend
    v = v - 1.1 * wurzel
    v = v - 0.5 * (N[:, 1] < -0.35)                     # Unterseiten (Licht von oben)
    az = np.arctan2(G[:, 0] - hc[0], G[:, 2] - hc[2])
    per = max(0.011, 3.2 * c["px"])
    phase = az * 0.09 / per + 0.38 * np.sin(2 * np.pi * G[:, 1] / 0.075 + az * 1.5)
    w = breite(c, 0.0022, 1.0) / per
    linie = TB.streifen(phase, 1.0, w) > 0.5
    licht = TB.streifen(phase + 0.5, 1.0, w) > 0.5
    v = v - 1.1 * linie * (1 - 0.6 * wurzel) + 1.0 * licht * wurzel   # am Ansatz helle Faeden im Dunkel: weicher Uebergang
    glanz = TB.verlauf(N[:, 1], 0.15, 0.6) * (1 - wurzel) * (TB.rauschen3(G, 1.0 / 0.03, 41) > 0.15)
    v = v + 1.0 * (licht & (glanz > 0.5))
    return np.full(n, R["Holz"]), v


def hut(c, art):
    G, N, n = c["G"], c["N"], len(c["G"])
    if art == "hutband":
        v = np.full(n, 1.8) - 0.9 * (c["dk"] < breite(c, 0.0015, 0.8))
        return np.full(n, R["Blutrot"]), v
    v = np.full(n, 2.0) + 0.45 * N[:, 1]
    if gross(c):
        v = v + 0.5 * TB.rauschen3(G, 1.0 / 0.010, 51, oktaven=2)
    v = v + 1.0 * (c["dk"] < breite(c, 0.0018, 0.8))   # Krempenkante
    return np.full(n, R["Stein"]), v


def weiss(c):
    G, n = c["G"], len(c["G"])
    if c["name"].startswith("ruffle_"):
        m, a = c["info"]["achse"]
        s = TB.ring_winkel(G, m, a) * 0.035
    else:
        s = G[:, 0] + 0.3 * G[:, 1]
    per = max(0.013, 3.0 * c["px"])
    w = breite(c, 0.0025, 1.0)
    v = np.full(n, 2.0)
    v = v - 1.0 * (TB.streifen(s, per, w) > 0.5)
    v = v - 1.0 * (c["dk"] < breite(c, 0.0012, 0.6)) * gross(c)
    return np.full(n, R["Weiss"]), v


# --- Gesicht ---------------------------------------------------------------------------------------------------------------------
def kopf_lokal(G):
    """Spiel -> Kopf-System (Ursprung Kopfmitte, Blick +z), Umkehrung von J11.head_to_game."""
    q = G - J11.NECK_PIV
    co, si = math.cos(J11.YAW), math.sin(J11.YAW)
    x = q[:, 0] * co - q[:, 2] * si
    z = q[:, 0] * si + q[:, 2] * co
    return np.stack([x, q[:, 1], z], 1) + J11.NECK_PIV - J11.HEAD_C


def kopf(c, variante):
    G, n, px = c["G"], len(c["G"]), c["px"]
    L = kopf_lokal(G)
    ax, y, z = np.abs(L[:, 0]), L[:, 1], L[:, 2]
    vorn = z > 0.025
    reihe = np.full(n, R["Haut"])
    v = np.full(n, 3.0)
    v = v - 0.8 * (y < -0.092) - 0.4 * ((y < -0.080) & (y >= -0.092))          # Hals im Schatten des Kinns
    v = v + 0.3 * ((y > 0.035) & vorn)                                           # Stirn
    ex, ey = 0.033, 0.003
    dx, dy = ax - ex, y - ey
    if gross(c):                                    # Key-Art: nur die Lidfalte unter der Braue liegt im Schatten
        # Abstand zum Lid lassen: direkt auf dem Weiss wirkte die Falte wie ein halb geschlossenes Auge
        falte = (np.abs(dx + 0.001) < 0.0130) & (dy > 0.0078) & (dy < 0.0118 - 0.004 * (dx / 0.0130) ** 2) & vorn
        v = v - 0.5 * falte
    else:                                           # Spiel: ganze Augenhoehle, sonst traegt das Auge nicht
        v = v - 0.7 * (((dx / 0.021) ** 2 + ((dy - 0.002) / 0.012) ** 2 < 1) & vorn)
    v = v - 0.8 * ((ax < 0.010) & (y > -0.035) & (y < -0.027) & vorn)           # unter der Nase
    # Mund: schmal, Winkel leicht nach unten (ernst)
    ym = -0.047 - 0.0022 * (ax / 0.019) ** 2
    v = np.where((np.abs(y - ym) < breite(c, 0.0013, 0.5)) & (ax < 0.019) & vorn, 1.0, v)
    v = v + 0.5 * ((y < ym - 0.002) & (y > ym - 0.006) & (ax < 0.012) & vorn)
    v = v - 0.5 * ((y < ym - 0.008) & (y > ym - 0.012) & (ax < 0.010) & vorn)
    if variante == "C":                                                          # Bartschatten
        # Flaeche bleibt innen einfarbig; Rauschen verschiebt nur die Grenzen, damit der Rand nicht wie eine Maske wirkt
        r = TB.rauschen3(L, 1.0 / max(0.005, 1.5 * px), 61) * (0.004 if gross(c) else 0.0)
        bart = (y < -0.030 + r) & (y > -0.094) & (z > -0.03 + r) & ~((np.abs(y - ym) < 0.005 + 0.5 * r) & (ax < 0.020))
        bart &= ~((ax < 0.011 + r) & (y > -0.038 + r))
        v = v - 0.75 * bart
    # Brauen: dunkelbraun, innen tiefer und naeher (ernst, wach)
    t = np.clip((ax - 0.012) / 0.037, 0, 1)
    yb = 0.0175 + 0.0075 * t - 0.0045 * t * t
    hb = breite(c, 0.0055 if variante == "A" else 0.0044, 1.0)
    brau = (np.abs(y - yb) < hb / 2) & (ax > 0.011) & (ax < 0.049) & vorn
    reihe = np.where(brau, R["Holz"], reihe)
    v = np.where(brau, 1.0, v)
    if variante == "A":
        auge = ((dx / 0.0115) ** 2 + (dy / breite(c, 0.0028, 0.55)) ** 2 < 1) & vorn
        reihe = np.where(auge, R["Stein"], reihe)
        v = np.where(auge, 0.0, v)
    else:
        eh = breite(c, 0.0046, 0.6)
        weiss_ = ((dx / 0.0110) ** 2 + (dy / eh) ** 2 < 1) & vorn
        pup = (np.hypot(dx + 0.0010, dy + 0.0002) < breite(c, 0.0031, 0.55)) & vorn   # Iris ganz unter dem Lid: wach statt verhangen
        # Oberlid: eine Linie, die das Weiss oben nur anschneidet (ernst, aber wach; tiefer wirkte es muede)
        lid = (dy > 0.86 * eh) & (dy < eh + breite(c, 0.0012, 0.0)) & (np.abs(dx) < 0.0118) & vorn & gross(c)
        reihe = np.where(weiss_, R["Knochen"], reihe)
        v = np.where(weiss_, 6.0, v)
        dunkel = pup | lid
        reihe = np.where(dunkel & (weiss_ | lid), R["Stein"], reihe)
        v = np.where(dunkel & (weiss_ | lid), 0.0, v)
    return reihe, v


# =================================================================================================================================
# ATLAS: UVs, Backen, Malen
# =================================================================================================================================
def uvs(fig):
    kopf_ob = [o for o in fig if o.name == "head"][0]
    hc = J11.head_to_game(np.zeros((1, 3)))[0]
    mitte_b = (hc[0], -hc[2], hc[1])
    f = J11.head_to_game(np.array([(0.0, 0.0, 1.0)]))[0] - hc
    blick = math.atan2(f[0], f[2])
    band = (J11.head_to_game(np.array([(0.0, -0.085, 0.0)]))[0][1], J11.head_to_game(np.array([(0.0, 0.045, 0.0)]))[0][1], 0.35)
    gew = {"head": 2.6}
    for o in fig:
        if o.name.startswith("hand_"):
            gew[o.name] = 1.35
        if o.name.startswith("hair_"):
            gew[o.name] = 1.25
        if o.name == "hat_brim":
            gew[o.name] = 0.75
        if o.name.startswith(("jabot_", "ruffle_")):
            gew[o.name] = 1.6
    for _ in range(4):
        anteil = TB.uv_atlas(fig, gewichte=gew, eigene={"head": lambda ob: TB.kugel_uv(ob, mitte_b, blick, 0.65, band)})
        print("ATLAS-Versuch", gew["head"], anteil["head"], sum(anteil.values()))
        if anteil["head"] >= 0.13:
            break
        gew["head"] *= math.sqrt(0.14 / anteil["head"])
    print("ATLAS Kopfanteil %.3f (Gewicht %.2f), belegt %.3f" % (anteil["head"], gew["head"], sum(anteil.values())))
    return anteil


def malen(fig, info, res):
    B = TB.backen(fig, res)
    obj = B["obj"]
    rgb = np.zeros((res, res, 3))
    fl = B["flaeche"]
    G_all = b2g(B["P"])
    N_all = b2g(B["N"])
    E = erlaubt(res)
    hc = J11.head_to_game(np.array([(0.0, 0.02, -0.012)]))[0]
    krone = J11.head_to_game(np.array([(0.0, 0.112, -0.020)]))[0]
    rgb[:] = REIHEN[LEER[0]][LEER[1]]
    for oi, ob in enumerate(fig):
        ys, xs = np.nonzero(obj == oi)
        if not len(ys):
            continue
        d = info[ob.name]
        if os.environ.get("TB_DEBUG"):
            print("PX %s %d: %.4f m/Texel" % (ob.name, res, B["px"][oi]))
        c = {"G": G_all[ys, xs], "N": N_all[ys, xs], "px": B["px"][oi], "name": ob.name, "info": d, "res": res,
             "haar_mitte": hc, "krone": krone}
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
            if art in ("mantel", "kragen", "aufschlag"):
                r_, v_ = mantel(cc, art)
            elif art == "weste":
                r_, v_ = weste(cc)
            elif art in ("hose", "stiefel", "sohle", "handschuh"):
                r_, v_ = leder(cc, art)
            elif art == "guertel":
                r_, v_ = guertel(cc)
            elif art == "schnalle":
                r_, v_ = schnalle(cc)
            elif art == "haar":
                r_, v_ = haar(cc)
            elif art in ("hut", "hutband"):
                r_, v_ = hut(cc, art)
            elif art == "weiss":
                r_, v_ = weiss(cc)
            elif art == "kopf":
                r_, v_ = kopf(cc, GESICHT)
            elif art == "scheitel":
                r_, v_ = np.full(m.sum(), R["Haut"]), np.full(m.sum(), 2.4)
            reihe[m] = r_
            v[m] = v_
        out = np.zeros((len(ys), 3))
        for ri in np.unique(reihe):
            m = reihe == ri
            name = RN[ri]
            st = TB.stufe_waehlen(v[m], E[name])
            out[m] = np.asarray(REIHEN[name], float)[st]
        rgb[ys, xs] = out
    rgb = TB.ausbluten(rgb, obj >= 0, 3 if res <= 128 else 6)
    return rgb


def export16(objs, path):
    import bpy
    fig = [o for o in objs if o.type == "MESH" and o.name not in PISTOLE]
    pist = [o for o in objs if o.name in PISTOLE]
    info = erfassen(fig)
    if os.environ.get("TB_DEBUG"):
        Lh = kopf_lokal(info["head"]["V"])
        i = Lh[:, 2].argmax()
        print("KOPF lokal min", Lh.min(0).round(3), "max", Lh.max(0).round(3), "vorderster", Lh[i].round(3))
        for o in fig:
            print("MOD", o.name, [m.type for m in o.modifiers], o.data.shape_keys is not None)
    uvs(fig)
    bilder = {}
    for res in AUFL:
        rgb = malen(fig, info, res)
        name = ATLAS + (".png" if res <= 128 else "_keyart_%d.png" % res)
        bilder[res] = TB.bild_speichern(rgb, name, "jaeger_atlas_%d" % res)
        farben = len(np.unique(rgb.reshape(-1, 3), axis=0))
        print("ATLAS %d x %d: %d Farben -> %s" % (res, res, farben, name))
        if res <= 128:
            lay = TB.uv_layout_zeichnen(fig, rgb, skala=8)
            TB.bild_speichern(lay, UV_BILD, "uv_layout")
    mat = TB.atlas_material("jaeger_atlas", bilder[AUFL[0]])
    TB.material_setzen(fig, mat)
    tex = [n for n in mat.node_tree.nodes if n.type == "TEX_IMAGE"][0]
    for res in AUFL:
        tex.image = bilder[res]
        p = path if res <= 128 else path.replace(".glb", "_keyart.glb")
        bpy.ops.object.select_all(action="DESELECT")
        for o in fig + pist:
            o.select_set(True)
        bpy.ops.export_scene.gltf(filepath=p, export_format="GLB", use_selection=True, export_yup=True, export_normals=True,
                                  export_materials="EXPORT", export_texcoords=True, export_image_format="AUTO")
        print("Modell:", p)


J9.export = export16
J14.main14()
