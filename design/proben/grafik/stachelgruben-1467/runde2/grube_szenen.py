"""Aufstellung der Teile fuer Bilder und Anschlusspruefung (#1467, Runde 2): reine Daten.

Eintrag: (Modell, (x, y, z), Drehung um y in Grad). Grubensohle bei y = y0, der Levelboden TIEF darueber. Raster 2 x 2 m.
Welche Mauerfassung an welcher Zelle steht, legt hier eine feste Folge fest; im Spiel waehlt ein Hash der Zelle
(Gewichte: d, e je 30 %; a, c je 15 %; b 10 %; nie zweimal dieselbe nebeneinander).
Anschlusspruefung (Sohle bei y = 0, Exit 1 bei Fehlern):
    blender -b --python-exit-code 1 --python tools/models/anschluss_pruefen.py -- \
        design/proben/grafik/stachelgruben-1467/runde2/grube_szenen.py design/proben/grafik/stachelgruben-1467/runde2/modelle halle [--gegenprobe]
"""

TIEF = 2.25
FOLGE = {"hinten": "a.eb.c", "vorn": "c.ad.b", "links": "da", "rechts": "ec"}     # "." = unter der Bruecke (wand_d/e)


def halbe_breite(szene):
    return 8.0


def grube(x0, x1, z0, z1, boeden, bruecken=(), y0=0.0):
    """Rechteckige Grube im Raster: Raender, Ecken, Sohlen, Bruecken. boeden(x, z) -> Modellname (auch unter den Bruecken);
    bruecken: {Zellenmitte x: Modellname}, jede ueber die ganze Breite z0..z1 (4 m)."""
    teile = []
    br = dict(bruecken)
    xs = [x0 + 1 + 2 * i for i in range(int((x1 - x0) / 2))]
    zs = [z0 + 1 + 2 * i for i in range(int((z1 - z0) / 2))]
    for i, x in enumerate(xs):
        teile += [("%s" % boeden(x, z), (x, y0, z), 0) for z in zs]
        for z, grad, seite in ((z0, 0, "hinten"), (z1, 180, "vorn")):
            f = FOLGE[seite][i % len(FOLGE[seite])]
            if x in br:                                 # unter der Bruecke eine schlichte Mauer ohne Randstein
                teile.append(("grube_wand_" + ("d" if i % 2 else "e"), (x, y0, z), grad))
            else:
                teile.append(("grube_rand_" + f, (x, y0, z), grad))
    for k, z in enumerate(zs):
        teile += [("grube_rand_" + FOLGE["links"][k % 2], (x0, y0, z), 90),
                  ("grube_rand_" + FOLGE["rechts"][k % 2], (x1, y0, z), -90)]
    teile += [("grube_ecke", (x1, y0, z0), 0), ("grube_ecke", (x0, y0, z0), 90), ("grube_ecke", (x0, y0, z1), 180),
              ("grube_ecke", (x1, y0, z1), -90)]
    return teile + [(n, (x, y0, (z0 + z1) / 2), 0) for x, n in br.items()]


def eisen(x, z):
    return "grube_boden_eisen"


def pfahl(x, z):
    return "grube_boden_pfaehle" if (x + z) % 4 == 0 else "grube_boden_pfaehle_ohne"


def halle(y0=0.0, bruecken=((-3.0, "bruecke_stein_4"), (3.0, "bruecke_holz_4"))):
    """Ein Graben quer durch den Raum (12 x 4 m): links Eisenspiesse, rechts Pfaehle, zwei Bruecken."""
    return grube(-6.0, 6.0, -2.0, 2.0, lambda x, z: eisen(x, z) if x < 0 else pfahl(x, z), bruecken, y0)


AUFLAGER = []
TIEFE = []
GEGENPROBE = [("grube_rand_a", (0, 2.6, 0)), ("grube_boden_eisen", (0.1, 0, 0)), ("bruecke_stein", (0, -0.3, 0))]
WEGE = {}                      # der Weg-Pruefer setzt den Boden bei y = 0 voraus; hier liegt der Levelboden 2,25 m hoeher
