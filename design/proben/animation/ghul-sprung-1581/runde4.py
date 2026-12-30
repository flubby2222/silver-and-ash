"""Runde 4 (#1581): drei Armhaltungen zur Wahl, Kennungen "X" (A), "Y" (B), "Z" (C). Urteil zu Runde 3: "Immer noch Arme".
Regel fuer alle: Von der Ansage bis kurz vor dem Zuschlagen ragt keine Klaue und kein Unterarm vor das Gesicht (laengs der Sprungrichtung); am Boden
stehen die Klauen unter oder hinter den Schultern. Dafuer darf der Oberarm weiter nach hinten als bisher (Ellbogen ueber dem Ruecken).
Zeiten, Flugbahn und Beine wie in Runde 3. A und C gibt es nur als Treffer und nur fuer Standbilder; B ist eine ganze Bewegung mit Danebenspringen."""
import numpy as np

import runde3
from figur import ARME, Modell, _hand, _loese
from runde2 import AN, HL, HR
from runde3 import Bewegung3


def dazu(basis, **neu):
    return {**basis, **neu}


def treffer(koerper, l, r):
    return dazu(runde3.TREFFER, koerper=dazu(runde3.TREFFER["koerper"], **koerper),
                L=[("F", *l[:2], (*l[2], "N")), ("F", 29, 40, (HL[0], HL[1] - .12, "N"))], R=[("F", *r[:2], (*r[2], "N")), ("W", 29, -76, 10, 96), ("W", 34, -34, 4, 66), ("F", 37, 40, (HR[0], HR[1] - .12, "N"))])


class Bewegung4(Bewegung3):
    ZUSCHLAG = 63          # ab hier darf die Klaue nach vorn
    STUETZ = (-105., 15., 60.)

    def __init__(self, ende, **mehr):
        mod = mehr.pop("mod", None) or Modell()
        mod.arm_von = np.array([-165., 15., -33.])   # Spreizung hoechstens 48 Grad: die Ellbogen gehen nach hinten, nicht zur Seite
        mod.arm_bis = np.array([140., 48., 110.])
        super().__init__(ende, mod=mod, **mehr)

    def knick(self, t):
        return -20.

    def _frisch(self, g, t, w):
        return np.array(self.STUETZ) if g in ARME else w

    def _anflug(self, g, *a):
        if g not in ARME:
            super()._anflug(g, *a)


def glieder(l, r):
    return dazu(runde3.GLIEDER, L=[("F", 0, 0, "kriechen"), *l], R=[("F", 0, 0, "kriechen"), *r])


class A(Bewegung4):
    """Raubtier: beide Ellbogen hoch hinter dem Ruecken, Klauen dahinter; reisst von oben aussen nach vorn unten."""
    f = dazu(Bewegung3.f, titel="A: beide Klauen hinten hochgezogen")
    IM_FLUG = dazu(runde3.IM_FLUG, TorsoPitch=[(42, 8, "k"), (50, 6), (60, 4), (65, 0), (70, -7, "k")], HeadPitch=[(42, 0, "k"), (50, -2), (60, 0), (70, 8, "k")])
    GLIEDER = glieder(
        [("W", 2, 15, -5, 12), ("W", 4, -28, -7, 54), ("W", 7, -100, -14, 84), ("W", 10, -132, -14, 74), ("F", 13, 37, (-.28, -.18, "V")), ("W", 42, -122, 20, 45), ("W", 50, -146, 22, 52), ("W", 58, -151, 24, 54), ("W", 61, -164, 28, 64), ("W", 65, -262, 32, 74), ("W", 67, -322, 26, 84), ("W", 69, -362, 14, 58), ("W", 70, -372, 10, 48)],
        [("F", 10, 37, (.28, -.20, "V")), ("W", 42, -130, 20, 45), ("W", 50, -160, 22, 50), ("W", 58, -166, 24, 52), ("W", 61, -176, 28, 62), ("W", 65, -268, 32, 74), ("W", 67, -328, 26, 84), ("W", 69, -368, 14, 58), ("W", 70, -378, 10, 48)])
    NACH_AN = {"treffer": treffer({}, (4, 17, (-.28, -.16)), (4, 18, (.28, -.18)))}


class B(Bewegung4):
    """Rammstoss, als ganze Bewegung: Arme am Koerper angelegt, Kopf und eine Schulter voran. Kurz vor dem Aufprall klappen die Ellbogen nach aussen, die
    Klauen schlagen von den Seiten zu. Der Koerper laeuft auf den Kopf auf, prallt zurueck, sackt auf die Haende unter den Schultern und federt nach.
    Daneben: Er schnappt ins Leere, kommt flach auf und schlittert auf Haenden und Fuessen aus."""
    ZUSCHLAG = 66
    LAENGE = False         # die Haende bleiben auf beiden Seiten unter den Schultern

    def __init__(self, ende, **mehr):
        mod = mehr.pop("mod", None) or Modell()
        super().__init__(ende, mod=mod, **mehr)

    BEGINN = {}            # mit welchen Armwinkeln die Rechnung einer Auflage beginnt: (Arm, Tick)

    def _frisch(self, g, t, w):
        return np.array(self.BEGINN.get((g, t - AN if t >= AN else t), self.STUETZ)) if g in ARME else w

    def _haltungen(self):
        self.mod.arm_von, self.mod.arm_bis = np.array([-180., 0., -33.]), np.array([140., 60., 125.])
        return super()._haltungen()

    def _rechne(self, g, w, t, ort, hoehe, start, frisch):
        """Der Arm hat fuer dieselbe Stelle am Boden mehrere Haltungen: nahe an der des vorigen Ticks bleiben, sonst springt der Ellbogen."""
        if g not in ARME:
            return super()._rechne(g, w, t, ort, hoehe, start, frisch)
        rest = _hand(self.mod, w, g, self._figur(ort, t), hoehe)
        x = _loese(lambda v: np.concatenate([rest(v), (v - start) / (3e4 if frisch else 3e3)]), start, self.mod.arm_von + [0, -25, 0], self.mod.arm_bis, start)
        return x, np.linalg.norm(rest(x))

    f = dazu(Bewegung3.f, titel="B: Arme angelegt, Rammstoss")
    ANSAGE = dazu(runde3.ANSAGE, HeadRoll=[(9, 6), (15, 0), (22, 8), (28, -2), (30, 1.6), (31, -1.8), (32, 1.8), (33, -1.8), (34, 1.6), (35, -1.4), (36, 0), (42, 0)], TorsoYaw=[(0, 0), (5, 3), (10, 0), (42, 0)], TorsoRoll=[(0, 0), (5, 3), (10, 0), (42, 0)], TorsoPitch=[(4, -10), (9, -4), (13, -2), (22, -4), (30, -6), (35, -8), (38, -8), (42, -10, "k")],
                  HeadPitch=[(5, 6), (10, 2), (14, 4), (22, 2), (30, 0), (35, 0), (38, 0), (42, 2, "k")])
    IM_FLUG = dazu(runde3.IM_FLUG, RootLift=[(42, .10, "k"), (50, .10), (60, .14), (70, .30, "k")], TorsoPitch=[(42, -10, "k"), (50, -20), (60, -22), (70, -27, "k")], HeadPitch=[(42, 2, "k"), (50, 2), (60, 2), (70, -2, "k")],
                   TorsoYaw=[(42, 0), (50, 14), (60, 14), (70, 14, "k")], HeadYaw=[(42, 0), (50, -8), (60, -8), (70, -8, "k")],
                   Jaw=[(42, -30), (52, -20), (63, -44), (70, -14, "k")])
    GLIEDER = glieder(
        [("W", 2, 15, -5, 12), ("W", 4, -28, -7, 54), ("W", 7, -100, -14, 84), ("W", 10, -132, -14, 74), ("F", 13, 37, (-.28, -.22, "V")), ("W", 42, -88, 4, 20), ("W", 50, -86, 2, 18), ("W", 61, -86, 4, 20), ("W", 65, -90, 38, 58), ("W", 68, -86, 58, 94)],
        [("W", 5, -100, -4, 96), ("W", 8, -122, -16, 82), ("F", 11, 37, (.28, -.22, "V")), ("W", 42, -88, 4, 20), ("W", 50, -86, 2, 18), ("W", 61, -86, 4, 20), ("W", 65, -90, 38, 58), ("W", 68, -86, 58, 94)])
    TREFFER = {
        "dauer": 40,
        "weg": [(0, -.24, "k"), (2, -.03), (4, .01), (9, -.08), (14, -.13), (22, -.11), (40, -.12)],
        "koerper": {
            "RootLift": [(0, .30, "k"), (3, .32), (7, .15), (12, -.08), (17, -.01), (22, -.01), (28, .01), (40, 0)],
            "RootYaw": [(0, 0), (40, 0)],
            "TorsoPitch": [(0, -27, "k"), (3, -8), (7, 4), (12, -13), (18, -8), (24, -4), (40, 0)],
            "TorsoYaw": [(0, 14, "k"), (3, -2), (6, -3), (9, 0), (40, 0)], "TorsoRoll": [(0, 0, "k"), (3, 6), (9, 0), (40, 0)],
            "HeadPitch": [(0, -2, "k"), (2, -10), (6, 14), (12, -12), (18, 4), (26, -2), (40, 0)],
            "HeadYaw": [(0, -8, "k"), (4, 0), (10, 10), (17, -4), (26, 0), (40, 0)], "HeadRoll": [(0, 0), (4, -8), (11, 7), (20, 0), (40, 0)],
            "Jaw": [(0, -14, "k"), (3, -4), (8, -38), (15, -14), (28, -10), (40, 0)],
        },
        "L": [("W", 2, -76, 42, 122), ("W", 4, -84, 34, 118), ("W", 7, -98, 6, 84), ("F", 10, 22, (-.28, .02, "N")), ("W", 26, -70, 10, 92), ("W", 29, -36, 4, 50), ("F", 32, 40, (HL[0], HL[1] - .12, "N"))],
        "R": [("W", 2, -76, 42, 122), ("W", 4, -84, 34, 118), ("W", 7, -98, 6, 84), ("F", 10, 30, (.28, .02, "N")), ("W", 34, -70, 10, 92), ("W", 36, -44, 6, 74), ("F", 39, 40, (HR[0], HR[1] - .12, "N"))],
        "l": [("F", 7, 17, (0, -.48, "N")), runde3.TREFFER["l"][1]], "r": [("F", 8, 22, (0, -.49, "N")), runde3.TREFFER["r"][1]],
    }
    DANEBEN = {
        "dauer": 60,
        "weg": [(0, -.24, "k"), (4, -.10), (9, .10), (14, .27), (20, .40), (26, .435), (29, .435)],
        "koerper": dazu(runde3.DANEBEN["koerper"],
            RootLift=[(0, .30, "k"), (5, .075), (9, -.032), (14, -.05), (20, -.02), (26, 0), (33, .06), (38, .08), (43, .08), (49, .03)],
            TorsoPitch=[(0, -27, "k"), (4, -18), (8, -13), (13, -14), (19, -10), (25, -4), (33, 0), (39, 0), (46, -2), (53, -10)],
            TorsoRoll=[(0, 0, "k"), (3, 4), (7, 0), (25, 0), (32, 5), (43, -5), (50, 0)],
            TorsoYaw=[(0, 14, "k"), (4, 1), (7, 0), (24, 0), (30, .12), (37, .04), (42, .10), (50, 0)],
            HeadPitch=[(0, -2, "k"), (5, 6), (12, 10), (20, 4), (27, 8), (36, 12), (50, 14)],
            HeadYaw=[(0, -8, "k"), (8, 0), (17, 0), (20, -14), (24, 12), (30, .34), (37, .16), (43, .22), (51, 0)],
            Jaw=[(0, -14, "k"), (3, -2), (10, -24), (20, -10), (26, -6), (38, -24), (50, -14)]),
        "L": [("W", 2, -78, 40, 122), ("W", 4, -92, 20, 104), ("S", 8, 24, (-.28, .249, "N"), (-.28, .58, "N"), 20), ("W", 28, -80, 30, 60), ("W", 36, -74, 30, 58), ("F", 46, 51, (-.30, .20, 48)), ("F", 60, 60, "kriechen")],
        "R": [("W", 2, -78, 40, 122), ("W", 4, -92, 20, 104), ("S", 8, 22, (.28, .245, "N"), (.28, .575, "N"), 20), ("F", 37, 43, (.42, .10, 38)), ("W", 47, -60, 4, 64), ("W", 53, -48, 6, 72), ("F", 60, 60, "kriechen")],
        "l": [("S", 9, 19, (0, -.28, "N"), (0, .06, "N"), 19), ("F", 20, 39, (0, .06, "N")), ("F", 48, 60, "nach", -.30)],
        "r": [("S", 9, 19, (0, -.28, "N"), (0, .04, "N"), 19), ("F", 20, 29, (0, .04, "N")), ("F", 38, 51, "nach", -.32), ("F", 60, 60, "kriechen")],
    }
    NACH_AN = {"treffer": TREFFER, "daneben": DANEBEN}


class C(Bewegung4):
    """Einseitiger Prankenhieb: ein Arm weit hinten oben ausgeholt, der andere unter den Rippen angelegt."""
    f = dazu(Bewegung3.f, titel="C: ein Arm ausgeholt")
    ANSAGE = dazu(runde3.ANSAGE, TorsoYaw=[(6, 0), (13, -14), (22, -18), (30, -20), (42, -20)], HeadYaw=[(8, 0), (13, 10), (22, 14), (30, 16), (42, 16)])
    IM_FLUG = dazu(runde3.IM_FLUG, TorsoYaw=[(42, -20), (52, -24), (62, -24), (69, 20), (70, 20)], HeadYaw=[(42, 16), (52, 18), (62, 18), (69, -10), (70, -10)])
    GLIEDER = glieder(
        [("W", 6, -40, 18, 60), ("W", 13, -150, 25, 80), ("W", 24, -170, 26, 84), ("W", 35, -178, 26, 86), ("W", 42, -206, 28, 72), ("W", 50, -226, 32, 66), ("W", 61, -232, 32, 68),
         ("W", 65, -290, 18, 96), ("W", 67, -336, 6, 90), ("W", 69, -362, -4, 62), ("W", 70, -372, -8, 52)],
        [("F", 10, 37, (.28, -.10, "V")), ("W", 42, -128, 6, 80), ("W", 50, -138, 0, 95), ("W", 62, -138, 0, 95), ("W", 68, -122, 8, 80)])
    NACH_AN = {"treffer": treffer({"TorsoYaw": [(0, 20), (5, 12), (14, -2), (28, 0), (40, 0)], "HeadYaw": [(0, -10), (9, -8), (20, 6), (32, 0), (40, 0)]}, (5, 17, (-.28, -.16)), (2, 18, (.28, -.18)))}


FASSUNGEN = {"X": A, "Y": B, "Z": C}
