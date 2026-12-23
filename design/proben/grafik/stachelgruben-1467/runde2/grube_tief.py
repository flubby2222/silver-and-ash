"""Runde 2 der Probe #1467: dieselbe Stachelgrube, 2,25 m statt 1,0 m tief, Stacheln auch unter den Bruecken.

Der Look ist angenommen. Die Stachelboeden kommen unveraendert aus Runde 1 (../grube_bausteine.py), die Bruecken auch - sie
sind hier um die zusaetzliche Tiefe angehoben. Neu gebaut sind nur die Waende: hoehere Mauer in fuenf Fassungen, damit sich
nichts sichtbar wiederholt (`_d`, `_e` schlicht und haeufig; selten `_a` mit ausgebrochener Ecke und Riss, `_b` mit
Schaedelnische, `_c` mit Wasserabfluss), dazu dieselbe Mauer ohne Randstein fuer die Brueckenenden (`grube_wand_*`). Tiefe: Umgebungsvariable GRUBE_TIEF (Standard 2,25). Wird importiert.
"""

import os
import sys

import numpy as np

HIER = os.path.dirname(os.path.abspath(__file__))
sys.path.append(os.path.dirname(HIER))

import bauteil_kit as kit  # noqa: E402
import grube_bausteine as alt  # noqa: E402
from bauteil_kit import Stueck, flecken, v3, zufall  # noqa: E402

TIEF = float(os.environ.get("GRUBE_TIEF", "2.25"))
ALT_TIEF = alt.TIEF
HUB = TIEF - ALT_TIEF                           # so weit ruecken Randsteine und Bruecken nach oben
NASE, HINTEN = alt.NASE, alt.HINTEN
# Die Bausteine der Runde 1 lesen diese beiden beim Aufruf: Randstein, Schwellen und Belag sitzen damit auf der neuen Hoehe
alt.OBEN += HUB
alt.UNTER += HUB
OBEN, UNTER = alt.OBEN, alt.UNTER
WAND_OBEN = UNTER + 1 / 32
LAGE, LAENGE = 0.25, 0.5
VERSATZ_V = UNTER % LAGE                       # die oberste Steinlage endet buendig unter dem Randstein


# --- Mauer --------------------------------------------------------------------------------------------------------------

def mauerwerk(samen, merkmal=None):
    """Mauer der Grube. In U alle 2 m periodisch; der Stein, der ueber die Modulkante reicht, ist in allen Fassungen gleich,
    damit sich die Fassungen beliebig aneinanderreihen lassen. Nach unten je Steinlage dunkler (Tiefe liest sich an der
    Helligkeit), nie mitten im Stein."""
    def m(U, V, P, N, d):
        um = np.mod(U + 1.0, 2.0)
        v = V - VERSATZ_V
        reihe = np.floor(v / LAGE + 1e-6)
        ver = np.mod(reihe, 2) * 0.5 * LAENGE + np.round(zufall(reihe, samen=11) * 3 - 1.5) / 16
        x = (U + ver) / LAENGE
        stein = np.floor(x + 1e-6)
        mod = np.mod(stein, 4)
        kantenstein = np.mod(np.floor((1.0 + ver) / LAENGE + 1e-6), 4)
        z = np.where(mod == kantenstein, zufall(reihe, mod, samen=16), zufall(reihe, mod, samen=samen + 5))
        fu, fv = (x - stein) * LAENGE * d, (v / LAGE - reihe) * LAGE * d
        basis = 7
        s = basis + np.where(z < 0.25, -1, np.where(z > 0.75, 1, 0)) + flecken(um, v, d, 20)
        s = np.where(fv > LAGE * d - 1.01, s + 2, s)
        s = np.where((fv >= 1) & (fv < 2), s - 1, s)
        s = np.where((fu >= 1) & (fu < 2), s + 1, s)
        offen = zufall(np.floor(um * d / 6), reihe, samen=14)
        s = np.where((fv < 1) | (fu < 1), np.where(offen > 0.12, basis - 5, basis - 2), s)
        if merkmal is not None:
            s = merkmal(s, U, V, d, reihe, stein, fu, fv)
        mitte = (reihe + 0.5) * LAGE + VERSATZ_V
        return s - np.round(np.clip((UNTER - mitte) / UNTER, 0, 1) * 5)
    return m


def _fehlstein(s, U, V, d, reihe, stein, fu, fv):
    """Fassung a: ein Stein mit ausgebrochener Ecke (schraeger dunkler Bruch mit heller Kante) und ein Riss darunter."""
    ym = (reihe + 0.5) * LAGE + VERSATZ_V
    ziel = (np.abs(ym - 1.25) < 0.13) & (stein == np.floor((0.15 + np.mod(reihe, 2) * 0.25) / LAENGE))
    hoehe = LAGE * d
    zacke = np.floor(zufall(np.floor(U * d / 3), samen=93) * 3)
    schraeg = fu * 0.6 + (hoehe - fv) + zacke          # Abstand von der linken oberen Ecke des Steins
    s = np.where(ziel & (schraeg < 13) & (fu >= 1) & (fv >= 1), 2, s)
    s = np.where(ziel & (schraeg >= 13) & (schraeg < 15) & (fu >= 1) & (fv >= 1), 11, s)
    u_riss = -0.55 + np.round(kit.welle(V * 9, V * 0 + 0.5, samen=94) * 3) / 64 - (V - 0.9) * 0.18
    riss = (np.abs(U - u_riss) < 0.9 / d) & (V > 0.45) & (V < 1.05)
    return np.where(riss, 2, s)


def _abfluss(s, U, V, d, reihe, stein, fu, fv):
    """Fassung c: ein kleiner Wasserabfluss mit Rahmen und darunter die dunkle Feuchtfahne."""
    x0, y0 = 0.375, 1.5
    rahmen = (np.abs(U - x0) < 0.125) & (np.abs(V - y0) < 0.09375)
    loch = (np.abs(U - x0) < 0.078) & (np.abs(V - y0) < 0.047)
    breite = 0.07 + 0.03 * np.clip((y0 - V), 0, 1)
    fahne = (np.abs(U - x0 - np.round(kit.welle(V * 5, V * 0 + 0.3, samen=95) * 2) / 64) < breite) & (V < y0 - 0.09)
    s = np.where(fahne, s - 2, s)
    s = np.where(rahmen, np.where(V > y0, 12, 9), s)
    return np.where(loch, 1, s)


NISCHE = dict(x0=-0.1875, x1=0.3125, y0=VERSATZ_V + 3 * LAGE, kaempfer=VERSATZ_V + 4.5 * LAGE, spitze=VERSATZ_V + 5.25 * LAGE,
              z=-0.25)

kit.ARTEN.update({
    "tief_a": ("Stein", 1, 13, 4.0, 2, mauerwerk(100, _fehlstein)),
    "tief_b": ("Stein", 1, 13, 4.0, 2, mauerwerk(200)),
    "tief_c": ("Stein", 1, 13, 4.0, 2, mauerwerk(300, _abfluss)),
    "tief_d": ("Stein", 1, 13, 4.0, 2, mauerwerk(500)),
    "tief_e": ("Stein", 1, 13, 4.0, 2, mauerwerk(600)),
    "tief_k": ("Stein", 1, 13, 4.0, 2, mauerwerk(400)),
    "nische": ("Stein", 1, 4, 3.0, 0, lambda U, V, P, N, d: 2 + flecken(U, V, d, 33) + (np.abs(N[..., 1]) > 0.5)),
})


def wandflaeche(st, art, x0, x1, z0, z1, insel="wand"):
    alt.quer_prisma(st, [(z0, 0.0), (z1, 0.0), (z1, WAND_OBEN), (z0, WAND_OBEN)], x0, x1, art,
                    seiten=["verdeckt", art, "verdeckt", "verdeckt"], insel=insel)


def wand_mit_nische(st, art, z0, z1):
    """Ein geschlossener Koerper mit spitzbogiger Nische in der Vorderseite."""
    n = NISCHE
    a, b, y0, ys, yt, t, zn = n["x0"], n["x1"], n["y0"], n["kaempfer"], n["spitze"], WAND_OBEN, n["z"]
    m = (a + b) / 2
    st.koerper()

    def vorn(pts):
        st.f([(x, y, z1) for x, y in pts], art, uv=[(x, y) for x, y in pts], insel="front", dichte=1.0)

    vorn([(-1, 0), (a, 0), (a, y0), (a, ys), (a, t), (-1, t)])
    vorn([(b, 0), (1, 0), (1, t), (b, t), (b, ys), (b, y0)])
    vorn([(a, 0), (b, 0), (b, y0), (a, y0)])
    vorn([(a, ys), (m, yt), (m, t), (a, t)])
    vorn([(m, yt), (b, ys), (b, t), (m, t)])
    for p in ([(a, y0, z1), (b, y0, z1), (b, y0, zn), (a, y0, zn)], [(a, y0, z1), (a, y0, zn), (a, ys, zn), (a, ys, z1)],
              [(b, y0, z1), (b, ys, z1), (b, ys, zn), (b, y0, zn)], [(a, ys, z1), (a, ys, zn), (m, yt, zn), (m, yt, z1)],
              [(m, yt, z1), (m, yt, zn), (b, ys, zn), (b, ys, z1)],
              [(a, y0, zn), (b, y0, zn), (b, ys, zn), (m, yt, zn), (a, ys, zn)]):
        st.f(p, "nische", insel=None, dichte=1.0)
    st.f([(-1, t, z0), (1, t, z0), (1, t, z1), (b, t, z1), (m, t, z1), (a, t, z1), (-1, t, z1)], "verdeckt")
    st.f([(-1, 0, z0), (1, 0, z0), (1, 0, z1), (b, 0, z1), (a, 0, z1), (-1, 0, z1)], "verdeckt")
    st.f([(-1, 0, z0), (1, 0, z0), (1, t, z0), (-1, t, z0)], "verdeckt")
    for x in (-1, 1):
        st.f([(x, 0, z0), (x, 0, z1), (x, t, z1), (x, t, z0)], "verdeckt")


def sockelreihe(st, breiten, z=NASE):
    """Fussschicht wie in Runde 1, je Fassung andere Blockbreiten."""
    x = -1.0
    for i, b in enumerate(breiten):
        h = (0.1875, 0.15625, 0.1875)[i]
        alt.quer_prisma(st, [(z - 1 / 32, 0.0), (z + 1 / 32, 0.0), (z + 1 / 32, h - 1 / 32), (z, h), (z - 1 / 32, h)],
                        x + 1 / 128, x + b - 1 / 128, "stirn",
                        seiten=["verdeckt", "stirn", "stirn", "stirn", "verdeckt"], deckel="stirn", insel=("sockel", i))
        x += b


FASSUNGEN = {"a": (0.625, 0.75, 0.625), "b": (0.75, 0.5, 0.75), "c": (0.5, 0.875, 0.625), "d": (0.875, 0.625, 0.5),
             "e": (0.5625, 0.875, 0.5625)}


def _mauer_teil(st, f):
    st.naht += [(0, -1.0), (0, 1.0)]
    if f == "b":
        wand_mit_nische(st, "tief_b", HINTEN + 1 / 64, NASE)
        alt._schaedel(st, ((NISCHE["x0"] + NISCHE["x1"]) / 2, NISCHE["y0"], -0.155), 8, insel="nischenschaedel")
    else:
        wandflaeche(st, "tief_" + f, -1.0, 1.0, HINTEN + 1 / 64, NASE)
    alt._sohlstreifen(st, -1.0, 1.0, NASE, 0.0)
    sockelreihe(st, FASSUNGEN[f])


def grube_rand(f):
    st = Stueck("grube_rand_" + f)
    _mauer_teil(st, f)
    alt.randreihe(st)
    return st


def grube_wand(f):
    """Mauer ohne Randstein: unter den Brueckenenden, die Schwellsteine liegen im Brueckenmodell."""
    st = Stueck("grube_wand_" + f)
    _mauer_teil(st, f)
    return st


def grube_ecke():
    st = Stueck("grube_ecke")
    alt._randstein(st, 1 / 128, -HINTEN, "eck")
    wandflaeche(st, "tief_k", 0.0, -HINTEN - 1 / 64, HINTEN + 1 / 64, NASE, insel="eckwand")
    x0, x1 = -NASE, -HINTEN - 1 / 32
    alt.kasten(st, ((x0 + x1) / 2, WAND_OBEN / 2, NASE / 2 - 1 / 64), ((x1 - x0) / 2, WAND_OBEN / 2, -NASE / 2 + 1 / 128),
               "tief_k", insel="eckfuss")
    alt._sohlstreifen(st, 0.0, -NASE, NASE, 0.0)
    return st


# --- Bruecken: Form und Bemalung aus Runde 1, um HUB angehoben ----------------------------------------------------------

def _schwellen(st, ende, sill_von):
    """Von `alt._widerlager` bleiben nur die Schwellsteine; die Mauer darunter ist jetzt `grube_wand_*`."""
    s0, s1 = sorted((ende * sill_von, ende * (2.0 - HINTEN)))
    for i in range(4):
        x = -1.0 + 0.5 * i
        schwellen.append(((x + 0.25, (UNTER + OBEN) / 2, (s0 + s1) / 2), (0.25 - 1 / 128, (OBEN - UNTER) / 2, (s1 - s0) / 2), i))


schwellen = []
kit.ARTEN["brwand"] = ("Stein", 1, 13, 4.0, 2, lambda U, V, P, N, d: alt._wand(U, V, P - np.array((0, HUB, 0)), N, d))


def _bruecke(bauen, z_max=None):
    alt._widerlager, echt = _schwellen, alt._widerlager
    schwellen.clear()
    # Die Bruecke entsteht auf der Hoehe der Runde 1 und wird danach angehoben
    alt.OBEN, alt.UNTER = OBEN - HUB, UNTER - HUB
    try:
        st = bauen()
    finally:
        alt._widerlager, alt.OBEN, alt.UNTER = echt, OBEN, UNTER
    hub = v3((0, HUB, 0))
    for f in st.flaechen:
        f["p"] = [p + hub for p in f["p"]]
        if z_max is not None:                            # Holz: die Laengstraeger kuerzen, bevor die Schwellen dazukommen
            f["p"] = [v3((p[0], p[1], np.clip(p[2], -z_max, z_max))) for p in f["p"]]
        if f["art"] == "grubenwand":
            f["art"] = "brwand"
    for mitte, halb, i in schwellen:                     # Schwellen sind schon auf der neuen Hoehe gerechnet
        m = (mitte[0], (UNTER + OBEN) / 2, mitte[2])
        alt.kasten(st, m, (halb[0], (OBEN - UNTER) / 2, halb[2]), "rand", insel="sill%d" % (i % 2))
    return st


def bruecke_stein():
    return _bruecke(alt.bruecke_stein)


def bruecke_holz():
    """Die Laengstraeger reichten 0,19 m ueber die Grubenkante hinaus und damit durch die ganze Mauer; hier enden sie knapp
    0,12 m dahinter, im Stein eingelassen (nicht genau an der Ebene des Kragsteins, sonst flimmern die Stirnflaechen)."""
    return _bruecke(alt.bruecke_holz, z_max=2.1171875)


def alle():
    teile = {}
    for f in "abcde":
        teile["grube_rand_" + f] = lambda f=f: grube_rand(f)
    for f in "de":
        teile["grube_wand_" + f] = lambda f=f: grube_wand(f)
    teile.update({"grube_ecke": grube_ecke, "grube_boden_eisen": alt.grube_boden_eisen,
                  "grube_boden_pfaehle": alt.grube_boden_pfaehle, "grube_boden_pfaehle_ohne": alt.grube_boden_pfaehle_ohne,
                  "bruecke_stein_4": bruecke_stein, "bruecke_holz_4": bruecke_holz})
    return teile


def umfeld(name):
    """Nachbarteile, die beim Backen Schatten werfen."""
    if name.startswith(("grube_rand", "grube_wand")):
        f = name[-1]
        bauen = grube_rand if "rand" in name else grube_wand
        return [bauen(f).dreiecke((x, 0, 0)) for x in (-2, 2)]
    return []
