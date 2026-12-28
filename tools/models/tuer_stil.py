"""Weniger Comic-Look fuer die Tuerfluegel (#1574, Runde 3): ersetzt prop_bausteine.malen fuer die Fluegel, nicht fuer Stein.

Die Maler der Tueren bleiben, wie sie sind; hier wird ihr Bild vor der Farbwahl ueberarbeitet:
  1. Kontrast: jeder Texel rueckt an den Mittelwert seiner Umgebung heran (Fugen heller, Lichtkanten matter), daneben
     entsteht ein Zwischenton.
  2. Fugen und Umrisse laufen im dunklen Ton des Materials (Stufe 1 statt 0) und sind stellenweise zu.
  3. In die glatten Flaechen kommen Maserung (Holz) und Beize, Laufspuren, blanke Stellen (Eisen, Messing), nie einzelne Texel.
  4. Verdeckung und Schatten schwaecher; Stufe 0 nur noch in echten Loechern (Schluesselloch).
Farbreihen, Texelmass und Dreiecke bleiben. Staerke: A mild, B deutlich."""
import contextlib

import numpy as np

from tuer_werkzeug import PB, TB

#        Naehe zum Mittel, Fuge zu ab, Maserung/Beize, Verdeckung, Schatten, tiefste Stufe
STAERKEN = {"A": dict(naehe=0.30, zu=0.45, mal=0.65, ao=1.6, sch=0.7, tief=0.6),
            "B": dict(naehe=0.52, zu=0.12, mal=1.15, ao=1.1, sch=0.5, tief=1.0)}
LOCH_TAGS = ("schloss", "gschloss", "kasten")
KLEIN = ("griff", "schieber", "muenze", "riegel")            # Zeichen, die man aus 6 m erkennen muss: nur sanft
NIET_TAGS = ("platte", "rand", "randeisen", "klappe", "haken", "kasten", "quer", "gband")
NIET_STUFEN = (0.4, 3.6, 4.0, 4.4, 5.0, 5.4)                 # so malt FL.niet Schatten, Kopf und Glanzpunkt


def mittel(S, M, r):
    """Mittelwert ueber (2r+1)^2 Texel, nur ueber Texel mit gleicher Kennung M (0 = leer)."""
    Z, G = np.zeros_like(S), np.zeros_like(S)
    for dy in range(-r, r + 1):
        for dx in range(-r, r + 1):
            m = (np.roll(M, (dy, dx), (0, 1)) == M) & (M > 0)
            Z += np.where(m, np.roll(S, (dy, dx), (0, 1)), 0)
            G += m
    return Z / np.maximum(G, 1)


def laengs_quer(tag, d):
    """Laufrichtung der Maser je Texel: (laengs, quer) in Metern."""
    x, y = np.abs(d["mx"]), d["my"]
    l, q = y.copy(), x + 0.37 * d["mz"]
    liegt = (tag == "rahm") & (y < 0.19)
    l[liegt], q[liegt] = x[liegt], y[liegt]
    for name in ("kante", "laibung"):
        m = tag == name
        l[m], q[m] = d["u"][m], d["v"][m]
    m = tag == "saeule"
    l[m], q[m] = d["v"][m], d["u"][m]
    return l, q


def fleck(P, f, seed):
    return TB.rauschen3(P + 5.7, f, seed)


def maserung(l, q, dat):
    """Holz: lange Fasern von ein bis zwei Texeln Breite in drei Lagen, dazu ausgeblichene und dunkle Bahnen."""
    P = lambda a, b, c: np.stack([q * a, l * b, dat * 3.1 + c], 1)      # noqa: E731
    a, b = TB.rauschen3(P(34.0, 2.6, 0.5), 1.0, 71), TB.rauschen3(P(52.0, 5.0, 9.5), 1.0, 72)
    c = TB.rauschen3(P(11.0, 0.9, 4.5), 1.0, 73)
    return 0.95 * np.clip(a * 1.5, -1, 1) + 0.75 * (b > 0.30) - 1.05 * (b < -0.34) + 0.8 * c


def beize(P, l, q):
    """Metall: grosse matte Wolken, Hammerschlag, Laufspuren nach unten, blank geriebene Stellen."""
    gross, mitte = fleck(P, 4.5, 81), fleck(P, 15.0, 82)
    lauf = TB.rauschen3(np.stack([q * 30.0, l * 2.2, P[:, 2] * 4], 1) + 2.2, 1.0, 83)
    return 0.75 * gross + 0.8 * np.clip(mitte * 1.5, -1, 1) - 0.55 * (lauf > 0.38) + 0.55 * (lauf < -0.40) + 0.15


def malen_mit(staerke):
    k = STAERKEN[staerke]

    def malen(netz, maler, palette, normalen, ppm=64.0, schattiert=True, boden=True, schmutz=0.11):
        felder, info, lage_, W, H, p = PB.atlas_legen(netz, ppm)
        d, tag, belegt, fest, uvpx = PB._raster(netz, felder, info, lage_, W, H, normalen)
        ids = np.nonzero(belegt)[0]
        P, M = np.stack([d["x"], d["y"], d["z"]], 1), np.stack([d["mx"], d["my"], d["mz"]], 1)
        N = np.stack([d["nx"], d["ny"], d["nz"]], 1)
        S, R = np.zeros(H * W), np.full(H * W, "", dtype=object)
        dm = dict(d, x=d["mx"], y=d["my"], z=d["mz"])
        for t in sorted(set(tag[ids])):
            tid = ids[tag[ids] == t]
            tx = PB.Texel(tid, dm)
            maler[t](tx)
            R[tid], S[tid] = tx.reihe, tx.stufe
        S = np.clip(S, 0, 7)
        loch = belegt & np.isin(tag, LOCH_TAGS) & (S < 0.1)
        holz, metall = R == "Altholz", np.isin(R, ("Rusteisen", "Messing"))
        kenn = {}
        K = np.zeros(H * W, int)
        for j in ids:                                         # gleiches Teil, gleiche Farbreihe
            K[j] = kenn.setdefault((tag[j], R[j]), len(kenn) + 1)
        bild_ = lambda a: a.reshape(H, W)                     # noqa: E731
        nah, weit = mittel(bild_(S), bild_(K), 1).ravel(), mittel(bild_(S), bild_(K), 3).ravel()
        l, q = laengs_quer(tag, d)
        niete = belegt & np.isin(tag, NIET_TAGS) & np.isin(np.round(S, 6), NIET_STUFEN)
        niete |= (tag == "band") & (R == "Messing") & np.isin(S, (1.0, 5.0)) & (d["v1"] - d["v"] > 0.03) & (d["v"] - d["v0"] > 0.03)
        klein = belegt & np.isin(tag, KLEIN)
        strich = belegt & ~loch & (S < weit - 0.9)            # Fugen, Umrisse, Nagelschatten
        kante = belegt & (S > weit + 0.9)                     # Lichtkanten
        T = S + k["naehe"] * (0.5 * (nah - S) + 0.5 * (weit - S))
        zu = strich & (fleck(M, 9.0, 91) > k["zu"])           # hier ist die Fuge zugesetzt
        T[zu] = weit[zu] - 0.7
        matt = kante & (fleck(M, 12.0, 92) > k["zu"] - 0.35)  # die Lichtkante ist nicht durchgehend blank
        T[matt] = weit[matt] + 0.35
        T[niete] = (weit + (S - weit) * (1 - 0.55 * k["naehe"]))[niete]
        T[klein] = (S + np.where(tag == "muenze", 0.2, 0.45) * k["naehe"] * (weit - S))[klein]
        frei = ~loch
        dat = d["daten"] + np.where(tag == "brett", np.floor(np.abs(d["mx"]) / 0.235) * 1.7, 0)
        h, m = holz & frei & belegt, metall & frei & belegt
        ruhe = np.where(strich | klein, 0.45, 1.0)            # in der Fuge und auf Zeichen nur halb so viel
        ruhe[niete] = 0.0
        ruhe[R == "Messing"] *= 0.6
        ruhe[tag == "muenze"] = 0.0
        dunkel = 0.7 * k["mal"] * np.clip(1.9 - weit, 0, 0.8)  # sehr dunkles Holz (Bosstor): Platz fuer Fasern nach unten
        T[h] += (k["mal"] * ruhe * 0.85)[h] * maserung(l[h], q[h], dat[h]) + dunkel[h]
        T[m] += (k["mal"] * ruhe * 0.80)[m] * beize(M[m], l[m], q[m])
        T[loch] = 0.0
        rost = belegt & (R == "Rost")                         # Rost: ausgefranst und in drei Toenen statt als glatter Fleck
        n1, n2 = fleck(M, 17.0, 93), fleck(M, 26.0, 94)
        T[rost] = (S + k["mal"] * (1.0 * n1 + 0.5 * n2))[rost]
        weg = rost & (n1 + 0.7 * n2 < {"A": -0.62, "B": -0.38}[staerke])
        R[weg], T[weg] = "Rusteisen", 2.0 + n2[weg]
        if schattiert:
            ao, sch = PB.schattierung(P[ids], N[ids], netz, boden)
            ny = d["ny"][ids]
            s = T[ids]
            s += 0.6 * TB.verlauf(ny, 0.6, 0.95) - 0.9 * TB.verlauf(-ny, 0.4, 0.8)
            s -= k["ao"] * np.clip((ao - 0.09) / 0.42, 0, 1) + k["sch"] * sch
            if boden:
                Q = P[ids]
                s -= (0.5 + 0.7 * np.clip(TB.rauschen3(Q + 3.1, 14.0, 5), 0, 1)) * TB.verlauf(Q[:, 1], schmutz, 0.0)
            T[ids] = s
        unten = np.where(np.isin(R, ("Altholz", "Rusteisen", "Messing")) & frei, k["tief"], 0.0)
        G = np.floor(np.maximum(T, unten) + 0.5).astype(int)
        G = einzelne(bild_(G), bild_(K)).ravel()
        rgb = np.zeros((H * W, 3))
        for j in ids:
            ramp = palette[R[j]]
            rgb[j] = ramp[min(len(ramp) - 1, max(0, G[j]))]
        for j, (reihe, stufe) in fest.items():
            rgb[j] = palette[reihe][max(1, stufe) if reihe != "Tiefe" else stufe]
            belegt[j] = True
        bild = TB.ausbluten(rgb.reshape(H, W, 3), belegt.reshape(H, W), schritte=2)
        bild[bild.sum(2) == 0] = palette["Tiefe"][0]
        return bild, {i: [(x / W, y / H) for x, y in a] for i, a in uvpx.items()}, {"atlas": (W, H), "ppm": p}
    return malen


def einzelne(G, K):
    """Einzelne Texel ohne gleichen Nachbarn auf den Median der Umgebung setzen: Maserung, kein Griesel (Regel 33)."""
    for _ in range(2):
        V = np.full((8,) + G.shape, np.nan)
        for i, r in enumerate(((0, 1), (0, -1), (1, 0), (-1, 0), (1, 1), (-1, -1), (1, -1), (-1, 1))):
            V[i] = np.where(np.roll(K, r, (0, 1)) == K, np.roll(G, r, (0, 1)), np.nan)
        allein = (K > 0) & ((V == G).sum(0) == 0) & (np.isfinite(V).sum(0) >= 5) & (G > 0)
        G = G.copy()
        G[allein] = np.round(np.nanmedian(V[:, allein], 0)).astype(int)
    return G


@contextlib.contextmanager
def staerke(name):
    """Malt in diesem Block mit der Staerke name; "heute" = die Maler ohne Ueberarbeitung."""
    alt = PB.malen
    if name != "heute":
        PB.malen = malen_mit(name)
    try:
        yield
    finally:
        PB.malen = alt
