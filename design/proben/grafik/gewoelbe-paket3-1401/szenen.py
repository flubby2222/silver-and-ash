"""Aufstellung der Teile in den zwei Pruefraeumen (Issue #1401): reine Daten fuer Bilder und Anschlusspruefung.

Eintrag: (Modell, (x, y, z), Drehung um y in Grad). Drehung 0: Vorderseite nach +z; 90: nach +x. Raum 12 x 12 m, Mitte 0,
3 x 3 Felder zu 4 m, freie Saeulen bei (+-2, +-2).
"""



def halbe_breite(szene):
    return 8.0 if szene.startswith("halle") else 6.0


def _wandstellen(i=(-2, 2), w=6.0):
    """(x, z, Drehung) der Halbsaeulen: Feldecken an den vier Waenden und in den Raumecken."""
    return ([(x, -w, 0) for x in i] + [(x, w, 180) for x in i] + [(-w, z, 90) for z in i] + [(w, z, 270) for z in i]
            + [(-w, -w, 45), (w, -w, 315), (-w, w, 135), (w, w, 225)])


def gewoelbe(k):
    out = [("gewoelbefeld_4", (x, k, z), 0) for x in (-4, 0, 4) for z in (-4, 0, 4)]
    for a in (-4, 0, 4):
        for b in (-6, -2, 2, 6):
            out += [("gurtbogen_4", (a, k, b), 0), ("gurtbogen_4", (b, k, a), 90)]
    return out


def raum6(saeule="saeule_rund"):
    return (gewoelbe(3) + [(saeule + "_3", (x, 0, z), 0) for x in (-2, 2) for z in (-2, 2)]
            + [("halbsaeule_3", (x, 0, z), w) for x, z, w in _wandstellen()])


def halle6():
    """16 x 16 m, 6 m hoch: vier Felder 8 x 8 m auf einer einzigen Mittelsaeule."""
    out = [("gewoelbefeld_8", (x, 3, z), 0) for x in (-4, 4) for z in (-4, 4)]
    for a in (-4, 4):
        for b in (-8, 0, 8):
            out += [("gurtbogen_8", (a, 3, b), 0), ("gurtbogen_8", (b, 3, a), 90)]
    return out + [("saeule_rund_3", (0, 0, 0), 0)] + [("halbsaeule_3", (x, 0, z), w) for x, z, w in _wandstellen((0,), 8.0)]


def gelaender_oben(art, mitte=True):
    """Bruestung auf z = -2 mit Endpfosten: Oeffnungen an den zwei Treppen und eine 2 m breite zum Herunterspringen."""
    out = [("gelaender_%s_1" % art, (x, 3, -2), 0) for x in (-3.5, -2.5, -1.5, 1.5, 2.5, 3.5)]
    return out + [("endpfosten_%s" % art, (x, 3, -2), 0) for x in (-1, 1)]


UNTEN = {("stein", "stein"): lambda x, z: ("treppenpfosten_stein", (x, 0.5625, z), 0),
         ("stein", "eisen"): lambda x, z: ("treppenpfosten_eisen", (x, 0.5625, z), 0),
         ("holz", "stein"): lambda x, z: ("treppenpfosten_stein_lang", (x, 0, z), 0),
         ("holz", "eisen"): lambda x, z: ("treppenpfosten_eisen_lang", (x, 0.25, z), 0)}


def einzeln(name):
    """Ein Teil allein: fuer Pruefungen innerhalb eines Modells (Flimmern)."""
    return [(name, (0, 0, 0), 0)]


def treppen(art_treppe, art, orte=(-5, 5), z=0, kopf="saeule", empore="stein"):
    """Gerade Treppen von z + 2 (Boden) nach z - 2 (3 m hoch), buendig an der Seitenwand: 2 m breit, also genau ein Rasterfeld.
    Gelaender und Pfosten nur auf der Wange zum Raum; die andere liegt an der Wand. Oben steht der Pfosten der Steintreppe auf dem
    Treppenkopf (kopf: saeule oder gesims), der Holzpfosten laeuft von unten durch; beide etwas vom Lauf abgerueckt.
    Der untere Pfosten steckt bei der Steintreppe in der Mauerwange. Die Wange der Holztreppe ist zu schlank und endet vor ihm: Dort
    steht der Eisenpfosten auf der Antrittsstufe (0,25), der breitere Steinpfosten auf dem Boden.
    An der Holzempore mit Unterzug steht die Saeule 1/64 m naeher an der Wand, sonst liegt ihr Block mit der Seite eines Deckenbalkens in einer Ebene."""
    out = []
    for m in orte:
        s = 1 if m > 0 else -1
        out.append(("treppe_" + art_treppe, (m, 0, z), 0))
        x, k = m - 0.875 * s, m - (0.953125 if art_treppe == "holz" else 0.96875) * s
        out += [("gelaender_%s_treppe" % art, (x, 0, z + 1.84375), 90), UNTEN[art_treppe, art](x, z + 1.84375)]
        if art_treppe == "holz":
            out.append(("treppenpfosten_holz", (k, 3, z - 2), 0))
        else:
            out.append(("endpfosten_" + art, (k, 3, z - 2), 0))
            ort = (m - (1.046875 if empore == "holz_unterzug" else 1.0625) * s, 0, z - 1.875) if kopf == "saeule" else (m - 0.9375 * s, 0, z - 2)
            out.append(("treppenkopf_%s_%s" % (kopf, "r" if s > 0 else "l"), ort, 0))
    return out


def raum8(empore="stein_gewoelbe", gelaender="stein", treppe="stein", saeule="saeule_rund", kopf="saeule"):
    out = gewoelbe(5)
    gestapelt = empore == "stein_gewoelbe"
    for x in (-2, 2):
        out.append((saeule + "_5", (x, 0, 2), 0))
        if gestapelt:
            out += [(saeule + "_2", (x, 0, -2), 0), ("trommel", (x, 2, -2), 0), (saeule + "_2", (x, 3, -2), 0)]
        else:
            out.append((saeule + "_5", (x, 0, -2), 0))
    for x, z, w in _wandstellen():
        if gestapelt and z <= -2:
            out += [("halbsaeule_2", (x, 0, z), w), ("trommel_halb", (x, 2, z), w), ("halbsaeule_2", (x, 3, z), w)]
        else:
            out.append(("halbsaeule_5", (x, 0, z), w))
    out += [("empore_" + empore, (x, 0, -4), 0) for x in (-4, 0, 4)]
    if gestapelt:
        out += [("gurtbogen_empore", (x, 2, z), 0) for x in (-4, 0, 4) for z in (-6, -2)]
        out += [("gurtbogen_empore", (x, 2, -4), 90) for x in (-6, -2, 2, 6)]
    return out + gelaender_oben(gelaender) + treppen(treppe, gelaender, kopf=kopf, empore=empore)


def laufgang8(empore="stein_kragstein", gelaender="stein", treppe="stein", kopf="saeule"):
    """8-m-Raum mit 2 m tiefem Laufgang an der Rueckwand, dort ohne Saeulen darunter."""
    out = gewoelbe(5) + [("saeule_rund_5", (x, 0, z), 0) for x in (-2, 2) for z in (-2, 2)]
    out += [("halbsaeule_5", (x, 0, z), w) for x, z, w in _wandstellen()]
    out += [("empore_" + empore, (x, 0, -6), 0) for x in (-4, 0, 4)]
    out += [("gelaender_%s_2" % gelaender, (x, 3, -4), 0) for x in (-5, -3, 1, 3)]
    return (out + [("endpfosten_" + gelaender, (x, 3, -4), 0) for x in (-4, -2, 0, 2)] + treppen(treppe, gelaender, (5,), -2, kopf, empore))


# Welche Teile Last abgeben: (Teil, y-Band des Fusses im Teil, moegliche Traeger). Prueft anschluss_pruefen.py.
AUFLAGER = [
    ("gewoelbefeld_4", (0, 0.001), ("saeule", "halbsaeule")),
    ("gurtbogen_4", (-0.04, -0.03), ("saeule", "halbsaeule")),
    ("gewoelbefeld_8", (0, 0.001), ("saeule", "halbsaeule")),
    ("gurtbogen_8", (-0.04, -0.03), ("saeule", "halbsaeule")),
    ("gurtbogen_empore", (-0.04, -0.03), ("saeule", "halbsaeule")),
    ("empore_stein_gewoelbe", (1.96, 2.001), ("saeule", "halbsaeule")),
    ("trommel", (-0.04, -0.03), ("saeule", "halbsaeule")),
    ("gelaender_stein_1", (-0.05, -0.04), ("empore",)),
    ("gelaender_stein_2", (-0.05, -0.04), ("empore",)),
    ("gelaender_eisen_1", (-0.04, -0.03), ("empore",)),
    ("gelaender_eisen_2", (-0.04, -0.03), ("empore",)),
    ("endpfosten", (-0.04, -0.03), ("empore",)),
]

# Pfosten, deren Fuss neben der Wange ueberstehen darf: (Teil, moegliche Traeger, Mindestanteil der Fussflaeche, der aufliegt)
STEHT = [("treppenpfosten_holz", ("empore", "treppe_"), 0.75), ("treppenpfosten_eisen", ("treppe_",), 0.9), ("treppenpfosten_stein", ("treppe_",), 0.6)]

# Erlaubte Einbindung in Metern, wo ein Teil absichtlich im anderen steckt (alles andere: hoechstens 0,07)
TIEFE = [
    ("gurtbogen", "gewoelbefeld", 0.16), ("gurtbogen_empore", "empore_stein_gewoelbe", 0.11),     # gemeinsamer Anfaengerstein
    ("gurtbogen", "gurtbogen", 0.26), ("trommel", "gurtbogen_empore", 0.26), ("trommel", "empore_stein_gewoelbe", 0.45),
    ("saeule_", "empore_holz", 0.44), ("halbsaeule", "empore", 0.28),              # Balken und Platte laufen bis zur Saeulenachse
    ("saeule_", "gelaender", 0.44), ("halbsaeule", "gelaender", 0.28),             # Handlauf ebenso
    ("gelaender", "endpfosten", 0.19), ("gelaender", "treppenpfosten", 0.19),
    ("treppe_", "halbsaeule", 0.31), ("treppe_", "trommel_halb", 0.18),    # die Treppe ist um die Wandsaeule herumgebaut, dahinter bleibt nichts offen
    ("treppe_holz", "halbsaeule", 0.33), ("treppe_holz", "empore_holz", 0.14),     # Kopfpfosten und Wange im Randbalken
    ("treppenkopf_saeule", "empore_holz_unterzug", 0.21),                                   # der Unterzug liegt im Kapitell auf, wie an den Raumsaeulen
    ("treppenkopf_", "empore", 0.14), ("treppenkopf_", "gurtbogen_empore", 0.20), ("treppenkopf_", "treppe_stein", 0.16),
    ("gelaender_stein_treppe", "empore", 0.15), ("gelaender_stein_treppe", "treppenkopf_", 0.13),      # Sohlbank laeuft in den Kaempferblock
    ("treppe_", "gelaender", 0.13), ("treppe_holz", "gelaender_stein_treppe", 0.14), ("treppe_holz", "treppenpfosten_stein_lang", 0.19), ("treppe_", "treppenpfosten", 0.17),           # in die Wange eingelassen
]
# Mitte zwischen Gelaender und Wandsaeule
WEGE = {"raum8": [((m, 2.6), (m, -3.5), 3.0) for m in (-4.85, 4.85)], "laufgang8": [((4.85, 0.6), (4.85, -5.5), 3.0)]}
TREPPENKOPF = {"raum8": [((4 * i, -1.75), i, 3.0) for i in (-1, 1)], "laufgang8": [((4, -3.75), 1, 3.0)]}
FUGE = [("empore_holz", 0.03125)]                   # Dielenspalt
STUETZE = [("empore_holz", (0.2, 0.3))]             # der Kopfpfosten steht unter dem Randbalken auf der Rasterlinie, die Dielen kragen 0,25 vor
# Die Saeule am Treppenkopf tritt 0,1875 vor die Plattenkante. Sitzt sie tiefer unter der Empore, merken KOPF, HAELT und TIEFE
# davon bis 6 cm nichts (Issue #1454), darum das eigene Mass mit 1 cm Spiel
VORSTAND = [("treppenkopf_saeule", 0.1775)]
# Ihr Kopf endet 1/64 unter dem Boden. Im Holz-Unterzug liegt der Balken im Kapitell: Eine 30 cm zu tief sitzende Saeule beruehrt
# ihn noch (HAELT) und bleibt in der erlaubten TIEFE
OBEN = [("treppenkopf_saeule", 0.02)]
HAELT = [("treppenkopf_", ("empore",))]           # in raum8 traegt der Gurtbogen dieselbe Ecke mit, KOPF allein merkt eine zu kurze Saeule dort nicht
ANWAND = ("treppe_",)                               # stehen buendig an der Aussenwand (Urteil zu Runde 1: rund 1 m Streifen)
# Kaempferblock und Kragstein stecken 0,23 m in der Platte und reichen 0,3 m hinter die Ecke: Erst wenn sie weiter wegruecken, traegt nichts mehr
GEGENPROBE = [("saeule_rund_5", (0.4, 0, 0)), ("gurtbogen_4", (0, 0.1, 0)), ("gewoelbefeld_4", (0, 0.05, 0)), ("treppe", (0, 0, 0.12)),
              ("treppe", (0, 0.3, 0)), ("treppe_", (0.4, 0, 0)), ("treppe_", (1, 0, 0)), ("halbsaeule_5", (0.6, 0, 0)), ("empore", (0, 0.1, 0)), ("gelaender", (0, 0.1, 0)),
              ("treppenkopf_saeule", (0, -0.3, 0)),
              ("treppenkopf_saeule", (0, 0, -0.06)), ("treppenkopf_gesims", (0, 0, 0.6)), ("gelaender_stein_treppe", (0, 0.03, 0)), ("gelaender_eisen_treppe", (0, 0.03, 0)),
              ("treppe_", (0, 0, 0.05)), ("treppe_", (0, -0.01, 0)),
              ("treppenpfosten_eisen", (0, 0.09375, 0)), ("treppenpfosten_stein", (0, 0.4, 0)), ("treppenpfosten_holz", (0, 0.09375, 0))]
