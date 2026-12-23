"""Aufstellung der Teile fuer Bilder und Anschlusspruefung (Issue #1467): reine Daten.

Eintrag: (Modell, (x, y, z), Drehung um y in Grad). Grubensohle bei y = y0, der Levelboden 1 m darueber. Raster 2 x 2 m.
Anschlusspruefung (Sohle bei y = 0, Exit 1 bei Fehlern):
    blender -b --python-exit-code 1 --python tools/models/anschluss_pruefen.py -- design/proben/grafik/stachelgruben-1467/grube_szenen.py \
        design/proben/grafik/stachelgruben-1467/modelle halle [--gegenprobe]
"""


def halbe_breite(szene):
    return 8.0


def grube(x0, x1, z0, z1, boeden, bruecken=(), y0=0.0):
    """Rechteckige Grube im Raster: Raender, Ecken, Sohlen, Bruecken. boeden(x, z) -> Modellname;
    bruecken: {Zellenmitte x: Modellname}, jede ueber die ganze Breite z0..z1 (4 m)."""
    teile = []
    br = dict(bruecken)
    xs = [x0 + 1 + 2 * i for i in range(int((x1 - x0) / 2))]
    zs = [z0 + 1 + 2 * i for i in range(int((z1 - z0) / 2))]
    for x in xs:
        for z in zs:
            teile.append(("grube_boden_leer" if x in br else boeden(x, z), (x, y0, z), 0))
        if x not in br:
            teile += [("grube_rand", (x, y0, z0), 0), ("grube_rand", (x, y0, z1), 180)]
    for z in zs:
        teile += [("grube_rand", (x0, y0, z), 90), ("grube_rand", (x1, y0, z), -90)]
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
GEGENPROBE = [("grube_rand", (0, 1.5, 0)), ("grube_boden_leer", (0.1, 0, 0)), ("bruecke_stein", (0, -0.3, 0))]
WEGE = {}                      # der Weg-Pruefer setzt den Boden bei y = 0 voraus; hier liegt der Levelboden 1 m hoeher
