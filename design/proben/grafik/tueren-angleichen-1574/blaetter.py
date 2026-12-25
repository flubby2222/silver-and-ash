"""Blaetter mit Beschriftung aus den Einzelbildern von bilder.py (#1574).

  blender --background --python blaetter.py -- <Bildordner> <Zielordner> [<Bildordner ohne Schattierung> <Modellordner>]"""
import os
import sys

import numpy as np

HIER = os.path.dirname(os.path.abspath(__file__))
WURZEL = os.path.abspath(os.path.join(HIER, "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(WURZEL, "tools", "models"))
sys.path.append(os.path.join(WURZEL, "tools"))
import blatt  # noqa: E402
import raumbild as R  # noqa: E402

A = sys.argv[sys.argv.index("--") + 1:]
QUELLE, ZIEL = os.path.abspath(A[0]), os.path.abspath(A[1])
OHNE, MODELLE = (os.path.abspath(A[2]), os.path.abspath(A[3])) if len(A) > 3 else (None, None)
BG, GRAU, GRUEN, ROT = (38, 35, 42), (175, 170, 178), (130, 215, 130), (245, 135, 105)
NAMEN = {"holz": "Holztür", "eisen": "Eisentür", "boss": "Bosstor", "haendler": "Händlertür", "beute": "Beuteraumtür", "gitter": "Gittertür"}
NEU = {"holz": 392, "eisen": 384, "boss": 400, "haendler": 392, "beute": 396, "gitter": 396}
ALT = {"haendler": 760, "beute": 740, "gitter": 692}


def lies(name, ordner=None):
    return R.bild_lesen(os.path.join(ordner or QUELLE, name + ".png")).astype(float)


def leer(h, b):
    return np.full((h, b, 3), BG, float)


def ab(name, blatt_):
    R.speichern(os.path.join(ZIEL, name + ".png"), np.clip(blatt_, 0, 255).astype(np.uint8))
    print(name, blatt_.shape)


def mal(b, f):
    return blatt.vergroessern(b, f)


def vorher_nachher():
    b = leer(1000, 6 * 400 + 80)
    blatt.text(b, "Vorher und nachher, gleicher Maßstab, gleiches Licht. Zahl = Dreiecke, Richtwert 400", 20, 14, 30, bold=True)
    x = 20
    for t in ALT:
        for art, z, farbe, wort in (("alt", ALT, ROT, "vorher"), ("neu", NEU, GRUEN, "nachher")):
            blatt.text(b, "%s %s" % (NAMEN[t], wort), x, 70, 24, bold=art == "neu")
            blatt.text(b, "%d" % z[t], x, 104, 24, farbe)
            k = lies("vorn_%s_%s" % (art, t))
            blatt.blit(b, k, x, 145)
            x += 400
        x += 20
    ab("1-vorher-nachher", b[:840])


def sechs():
    breit = 5 * (384 + 14) + 768 + 40
    b = leer(1350, breit)
    blatt.text(b, "Alle sechs Türen nebeneinander, gleicher Maßstab, gleiches Licht. Zahl = Dreiecke der Flügel, Richtwert 400", 20, 14, 30, bold=True)
    x, unten = 20, 1335
    for t in ("holz", "haendler", "beute", "eisen", "gitter", "boss"):
        k = lies("vorn_neu_" + t)
        y = unten - k.shape[0]
        blatt.blit(b, k, x, y)
        oben = y - 44 if t != "boss" else 78
        blatt.text(b, NAMEN[t], x, oben, 24, bold=True)
        blatt.text(b, "%d  %s" % (NEU[t], "neu" if t in ALT else "abgenommen"), x + 190, oben, 24, GRUEN if t in ALT else GRAU)
        x += k.shape[1] + 14
    # schraeg von oben, damit man die Tiefe der Beschlaege sieht
    for i, t in enumerate(("holz", "haendler", "beute", "eisen", "gitter")):
        k = lies("schraeg_neu_" + t)[20:566]
        blatt.blit(b, k[:, 40:344], 20 + i * 398 + 40, 56)
    ab("2-alle-sechs", b)


def oeffnen():
    b = leer(3 * 480 + 480 + 330, 4 * 388 + 320 + 200)
    blatt.text(b, "Öffnen: 0°, ein Drittel, zwei Drittel, ganz offen. Rechts der Schnitt von oben (hell = zu, golden = offen, unten steht der Spieler)",
               20, 14, 26, bold=True)
    y = 100
    for t, wort in (("haendler", "Händlertür, bis 90° in beide Richtungen: kein Anstoß"),
                    ("beute", "Beuteraumtür, bis 90° in beide Richtungen: kein Anstoß"),
                    ("gitter", "Gittertür, bis 85° vom Spieler weg, Rahmen der Eisentür: kein Anstoß")):
        blatt.text(b, wort, 20, y - 38, 24, GRAU)
        for i in range(4):
            blatt.blit(b, lies("winkel_%s_%d" % (t, i)), 20 + i * 388, y)
        p = lies("plan_" + t)
        blatt.blit(b, p[:480], 20 + 4 * 388, y)
        y += 480 + 50
    blatt.text(b, "Beuteraumtür entriegeln: Schloss fällt, Riegel schwenkt um den rechten Zapfen (Fassung A aus #1109)", 20, y - 38, 24, GRAU)
    for i in range(6):
        blatt.blit(b, lies("entriegeln_%d" % i), 20 + i * 334, y)
    ab("3-oeffnen", b[:y + 500])


def acht_meter():
    b = leer(1010, 5 * 400 + 30)
    blatt.text(b, "Aus 8 m im Nebel, Nachbau des Spielbilds (kein Foto aus dem Spiel). Oben in Spielauflösung, unten derselbe Ausschnitt dreifach", 20, 14, 26, bold=True)
    for i, t in enumerate(("holz", "haendler", "beute", "eisen", "gitter")):
        x = 20 + i * 400
        k = lies("acht_neu_" + t)
        blatt.text(b, NAMEN[t], x, 60, 26, bold=True)
        blatt.blit(b, k[90:390, 427 - 193:427 + 193], x, 100)
        blatt.blit(b, mal(k[150:345, 427 - 64:427 + 64], 3), x, 412)
    ab("4-aus-8-metern", b)


def probe():
    """Pflichtbilder der Probe: vier Ansichten, Spielaufloesung, ohne und mit Schattierung, Texturen."""
    b = leer(3 * 490 + 60, 4 * 320 + 20)
    blatt.text(b, "Vorn, Seite, hinten, schräg oben", 20, 10, 26, bold=True)
    for j, t in enumerate(ALT):
        for i, a in enumerate(("1vorn", "2seite", "3hinten", "4oben")):
            blatt.blit(b, lies("%s_%s" % (t, a)), 10 + i * 320, 56 + j * 488)
    ab("vier-ansichten", b)
    for t in ALT:
        ab("spiel_" + t, lies("drei_neu_" + t))
    if OHNE:
        b = leer(750, 6 * 392 + 20)
        for i, t in enumerate(ALT):
            for j, (o, wort) in enumerate(((OHNE, "ohne Schattierung"), (QUELLE, "mit Schattierung"))):
                blatt.text(b, "%s %s" % (NAMEN[t], wort), 10 + (2 * i + j) * 392, 14, 24)
                blatt.blit(b, lies("vorn_neu_" + t, o), 10 + (2 * i + j) * 392, 64)
        ab("schattierung", b)
        b = leer(570, 3 * 524 + 10)
        for i, (t, d) in enumerate((("haendler", "door_merchant"), ("beute", "door_loot"), ("gitter", "door_gate"))):
            blatt.text(b, "%s, 256 x 256" % NAMEN[t], 10 + i * 524, 8, 24)
            blatt.blit(b, mal(lies(d, MODELLE), 2), 10 + i * 524, 48)
        ab("texturen", b)


os.makedirs(ZIEL, exist_ok=True)
vorher_nachher()
sechs()
oeffnen()
acht_meter()
probe()
