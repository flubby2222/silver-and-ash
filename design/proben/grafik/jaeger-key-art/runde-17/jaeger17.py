"""Jaeger Runde 17 (Issue #938): Texturen in Ordnung bringen und schattieren. Form und UVs wie Runde 16 (unveraendert).

Laedt jaeger16.py ohne dessen Hauptaufruf und ersetzt einzelne Malfunktionen:
- Gesicht B (Key-Art): Oberlid als eigener Bogen am oberen Rand des Weiss, Iris ganz frei mit etwas Weiss darueber.
- Haar und Brauen: Stein statt Holz (kuehler, dunkler; die Palette hat kein kuehles Braun, siehe Bericht).
- Mantel: Grundton Stoff 2 (30,34,62) statt Stoff 3, naechster Ton zur Form (30,33,48); Koernung als ruhiger Koeper
  (durchgehende feine Schraeglinien, eine Stufe dunkler) statt unterbrochener Striche.
- Hutband: dunkles Leder (Holz 1, Kante Holz 2) mit kleiner matter Schnalle (Eisen); JAEGER_BAND=rot zeigt das alte Band.
- Schattierung (Nachtrag des Menschen): Verdunkelung (AO) und Krempenschatten je Ecke gebacken, dazu gemalte Schatten unter
  dem Guertel, Lichtkanten oben (Schultern, Kragen, Aufschlaege, Krempe) und an den Haarspitzen; alles in Palettenstufen.

Aufruf:  blender --background --python jaeger17.py
Umgebung wie Runde 16 (JAEGER_HUT, JAEGER_GESICHT, JAEGER_AUFL, JAEGER_AUS, JAEGER_ATLAS, JAEGER_UV), dazu
JAEGER_BAND=leder|rot und JAEGER_SCHATTEN=an|aus.
"""
import math
import os
import types

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
SUFFIX = "_ohne_hut" if os.environ.get("JAEGER_HUT", "an") == "aus" else "_mit_hut"
os.environ.setdefault("JAEGER_AUS", os.path.join(HERE, "jaeger17%s.glb" % SUFFIX))
BAND = os.environ.get("JAEGER_BAND", "leder")
SCHATTEN = os.environ.get("JAEGER_SCHATTEN", "an") == "an"


def load_r16():
    path = os.path.abspath(os.path.join(HERE, "..", "runde-16", "jaeger16.py"))
    src = open(path, encoding="utf-8").read()
    src = src[:src.rstrip().rfind("\nJ9.export = export16")]
    mod = types.ModuleType("jaeger16")
    mod.__file__ = os.path.join(HERE, "jaeger16.py")      # Atlas und Layout landen in runde-17
    exec(compile(src, path, "exec"), mod.__dict__)
    return mod


J16 = load_r16()
TB, R, RN, REIHEN, J11, J9, J14 = J16.TB, J16.R, J16.RN, J16.REIHEN, J16.J11, J16.J9, J16.J14
gross, breite = J16.gross, J16.breite

# Spiel (128): mehr Stufen je Reihe fuer den Kontrast (mindestens drei getrennte Helligkeiten je Teil), hoechstens 32 Farben
J16.ERLAUBT_SPIEL = {"Stoff": [0, 1, 2, 3, 4], "Stein": [0, 1, 2, 3, 4, 5, 7, 9, 11], "Holz": [1, 2, 3, 4], "Eisen": [2, 3, 4, 6],
                     "Messing": [3, 5], "Blutrot": [1, 2, 3], "Knochen": [6], "Weiss": [0, 1, 2], "Haut": [0, 1, 2, 3, 4]}

# Schattierung je Reihe in deren Stufen: (tief, hell). Stein hat 15 feine Stufen, die anderen 8.
SCHATTIERUNG = {"Stoff": (2.0, 1.1), "Stein": (3.6, 2.4), "Holz": (1.6, 1.0), "Eisen": (1.6, 1.0), "Haut": (1.3, 0.6),
                "Weiss": (1.2, 0.0), "Blutrot": (1.4, 0.8)}

M16, H16, HUT16 = J16.mantel, J16.haar, J16.hut


# =================================================================================================================================
# MALFUNKTIONEN (Ersatz)
# =================================================================================================================================
def koernung(c, v, staerke=0.6, seed=1):
    """Keine Koernung mehr. Ein feiner Koeper (Schraeglinien, 3 px Abstand) wurde auf den gekruemmten Mantelflaechen zu
    Wellen und Moiré statt zu ruhigem Stoff; nach dem Auftrag ("oder lass sie weg, wenn sie nicht ruhig wird") entfaellt sie.
    Die Flaeche lebt jetzt von der gebackenen Schattierung."""
    return v


def mantel(c, art):
    reihe, v = M16(c, art)
    return reihe, np.where(reihe == R["Stoff"], v - 1.0, v)            # Stoff 3 -> Stoff 2: dunkles Nachtblau der Form


def haar(c):
    _, v = H16(c)
    return np.full(len(v), R["Stein"]), 1.4 * v + 1.2                  # Holz 0..4 -> Stein 1..7 (kuehl, dunkel; eine Stufe ueber Hutfilz)


def hut(c, art):
    if art != "hutband" or BAND == "rot":
        return HUT16(c, art)
    G, n = c["G"], len(c["G"])
    v = np.full(n, 1.0) + 0.9 * (c["dk"] < breite(c, 0.0015, 0.8))     # Leder Holz 1, Kanten Holz 2
    reihe = np.full(n, R["Holz"])
    V = c["info"]["V"]
    m = V.mean(0)
    f = J11.head_to_game(np.array([(0.0, 0.0, 1.0)]))[0] - J11.head_to_game(np.zeros((1, 3)))[0]
    af = math.atan2(f[0], f[2]) - 0.35                                   # Schnalle leicht seitlich vorn
    r = np.hypot(V[:, 0] - m[0], V[:, 2] - m[2]).mean()
    az = np.arctan2(G[:, 0] - m[0], G[:, 2] - m[2])
    du = np.abs(np.angle(np.exp(1j * (az - af)))) * r                  # Abstand entlang des Bandes (m)
    h = np.abs(G[:, 1] - V[:, 1].mean())
    hb = 0.5 * (V[:, 1].max() - V[:, 1].min())
    rahmen = (du < max(0.011, 1.0 * c["px"])) & (h < hb * 0.95)
    innen = (du < 0.011 - breite(c, 0.0022, 0.0)) & (h < hb * 0.95 - breite(c, 0.0022, 0.0)) & gross(c)
    reihe = np.where(rahmen & ~innen, R["Eisen"], reihe)
    v = np.where(rahmen & ~innen, 3.0, v)                                # matt: mittlere Eisenstufe, kein Glanz
    return reihe, v


def kopf(c, variante):
    """Wie Runde 16, Gesicht B mit neuem Oberlid (nur Key-Art) und Brauen in Stein."""
    G, n, px = c["G"], len(c["G"]), c["px"]
    L = J16.kopf_lokal(G)
    ax, y, z = np.abs(L[:, 0]), L[:, 1], L[:, 2]
    vorn = z > 0.025
    reihe = np.full(n, R["Haut"])
    v = np.full(n, 3.0)
    v = v - 0.8 * (y < -0.092) - 0.4 * ((y < -0.080) & (y >= -0.092))
    v = v + 0.3 * ((y > 0.035) & vorn)
    ex, ey = 0.033, 0.003
    dx, dy = ax - ex, y - ey
    if gross(c):
        falte = (np.abs(dx + 0.001) < 0.0130) & (dy > 0.0085) & (dy < 0.0122 - 0.004 * (dx / 0.0130) ** 2) & vorn
        v = v - 0.5 * falte
    else:
        v = v - 0.7 * (((dx / 0.021) ** 2 + ((dy - 0.002) / 0.012) ** 2 < 1) & vorn)
    v = v - 0.8 * ((ax < 0.010) & (y > -0.035) & (y < -0.027) & vorn)
    ym = -0.047 - 0.0022 * (ax / 0.019) ** 2
    v = np.where((np.abs(y - ym) < breite(c, 0.0013, 0.5)) & (ax < 0.019) & vorn, 1.0, v)
    v = v + 0.5 * ((y < ym - 0.002) & (y > ym - 0.006) & (ax < 0.012) & vorn)
    v = v - 0.5 * ((y < ym - 0.008) & (y > ym - 0.012) & (ax < 0.010) & vorn)
    if variante == "C":
        r = TB.rauschen3(L, 1.0 / max(0.005, 1.5 * px), 61) * (0.004 if gross(c) else 0.0)
        bart = (y < -0.030 + r) & (y > -0.094) & (z > -0.03 + r) & ~((np.abs(y - ym) < 0.005 + 0.5 * r) & (ax < 0.020))
        bart &= ~((ax < 0.011 + r) & (y > -0.038 + r))
        v = v - 0.75 * bart
    t = np.clip((ax - 0.012) / 0.037, 0, 1)
    yb = 0.0175 + 0.0075 * t - 0.0045 * t * t
    hb = breite(c, 0.0055 if variante == "A" else 0.0044, 1.0)
    brau = (np.abs(y - yb) < hb / 2) & (ax > 0.011) & (ax < 0.049) & vorn
    reihe = np.where(brau, R["Stein"], reihe)
    v = np.where(brau, 1.0, v)
    if variante == "A":
        auge = ((dx / 0.0115) ** 2 + (dy / breite(c, 0.0028, 0.55)) ** 2 < 1) & vorn
        reihe = np.where(auge, R["Stein"], reihe)
        v = np.where(auge, 0.0, v)
    else:
        ew = 0.0112
        eh = breite(c, 0.0050, 0.6)
        weiss_ = ((dx / ew) ** 2 + (dy / eh) ** 2 < 1) & vorn
        pup = (np.hypot(dx + 0.0010, dy + 0.0004) < breite(c, 0.0030, 0.55)) & vorn
        # Oberlid als Bogen: folgt dem oberen Rand des Weiss, zur Nase hin minimal tiefer (ernst). Es liegt ueber dem Rand,
        # nicht im Weiss, damit oberhalb der Iris ein Streifen Weiss bleibt (wach statt verhangen).
        dicke = breite(c, 0.0012, 0.0)
        bogen = eh * np.sqrt(np.clip(1 - (dx / (ew * 1.06)) ** 2, 0, 1)) - 0.0006 * np.clip(-dx / ew, 0, 1)
        lid = (np.abs(dx) < ew * 1.06) & (dy > bogen - 0.35 * dicke) & (dy < bogen + 0.65 * dicke) & vorn & gross(c)
        reihe = np.where(weiss_, R["Knochen"], reihe)
        v = np.where(weiss_, 6.0, v)
        dunkel = (pup & weiss_) | lid
        reihe = np.where(dunkel, R["Stein"], reihe)
        v = np.where(dunkel, 0.0, v)
    return reihe, v


J16.koernung, J16.mantel, J16.haar, J16.hut, J16.kopf = koernung, mantel, haar, hut, kopf


# =================================================================================================================================
# SCHATTIERUNG: je Ecke gebacken (AO, Krempenschatten), dann je Texel in Palettenstufen gemalt
# =================================================================================================================================
_WERTE = {}


def werte_backen(fig):
    if "w" in _WERTE:
        return _WERTE["w"]
    ao = TB.ao_ecken(fig, strahlen=40, weite=0.14)
    hut = [o for o in fig if o.name.startswith("hat_")]
    if hut:
        # Licht von oben vorn (Blender: vorn = -y): Krempe wirft einen Schatten auf Stirn und Augen
        f = J11.head_to_game(np.array([(0.0, 0.0, 1.0)]))[0] - J11.head_to_game(np.zeros((1, 3)))[0]
        richtung = (0.35 * f[0], -0.35 * f[2], 1.0)
        kr = TB.schlagschatten_ecken(fig, hut, richtung, weite=0.35, nur={"head"} | {o.name for o in fig
                                                                                   if o.name.startswith("hair_")})
    else:
        kr = {o.name: np.zeros(len(o.data.vertices)) for o in fig}
    _WERTE["w"] = {o.name: np.stack([ao[o.name], kr[o.name]], 1) for o in fig}
    return _WERTE["w"]


def schattierung(c, reihe, v, w):
    """w: (Texel, 2) = Verdunkelung, Krempenschatten. Liefert v mit Schatten und Lichtkanten."""
    G, N, name = c["G"], c["N"], c["name"]
    dunkel = w[:, 0].copy()
    licht = TB.verlauf(N[:, 1], 0.45, 0.85)                            # obere Flaechen: Schultern, Kragen, Krempe
    if name.startswith(("coat_", "arm_")) or name == "body":
        by = c["belt_y"]
        dunkel = dunkel + 0.55 * ((G[:, 1] < by) & (G[:, 1] > by - 0.045)) * TB.verlauf(G[:, 1], by - 0.045, by)
    if name.startswith("hair_"):
        y0 = c["info"]["V"][:, 1].min()
        licht = np.maximum(licht, TB.verlauf(G[:, 1], y0 + 0.035, y0 + 0.008) * 0.8)   # Haarspitzen
    if name == "head":
        haut = reihe == R["Haut"]
        dunkel = dunkel + 0.30 * w[:, 1] * haut                         # Krempe: nur angedeutet, Gesicht bleibt lesbar
        licht = licht * 0.5
    out = v.copy()
    for rn, (tief, hell) in SCHATTIERUNG.items():
        m = reihe == R[rn]
        if name == "head" and rn != "Haut":
            continue                                                     # Augen, Brauen: unveraendert
        if name.startswith("hat_") and not gross(c):
            tief = tief * 0.6                                            # 128: Kronen-AO auf der Krempe sonst als Bloecke
        out[m] = TB.schattieren(v[m], dunkel[m], licht[m], tief, hell)
    return out


def malen(fig, info, res):
    W = werte_backen(fig) if SCHATTEN else None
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
        c = {"G": G_all[ys, xs], "N": N_all[ys, xs], "px": B["px"][oi], "name": ob.name, "info": d, "res": res,
             "haar_mitte": hc, "krone": krone, "belt_y": belt_y}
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
                r_, v_ = J16.weste(cc)
            elif art in ("hose", "stiefel", "sohle", "handschuh"):
                r_, v_ = J16.leder(cc, art)
            elif art == "guertel":
                r_, v_ = J16.guertel(cc)
            elif art == "schnalle":
                r_, v_ = J16.schnalle(cc)
            elif art == "haar":
                r_, v_ = haar(cc)
            elif art in ("hut", "hutband"):
                r_, v_ = hut(cc, art)
            elif art == "weiss":
                r_, v_ = J16.weiss(cc)
            elif art == "kopf":
                r_, v_ = kopf(cc, J16.GESICHT)
            elif art == "scheitel":
                r_, v_ = np.full(m.sum(), R["Haut"]), np.full(m.sum(), 2.4)
            reihe[m] = r_
            v[m] = v_
        if SCHATTEN:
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
J9.export = J16.export16
J14.main14()
