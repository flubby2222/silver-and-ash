"""Runde 4 (#1581): drei Armhaltungen zur Wahl, Kennungen "X" (A), "Y" (B), "Z" (C). Urteil zu Runde 3: "Immer noch Arme".
Regel fuer alle: Von der Ansage bis kurz vor dem Zuschlagen ragt keine Klaue und kein Unterarm vor das Gesicht (laengs der Sprungrichtung); am Boden
stehen die Klauen unter oder hinter den Schultern. Dafuer darf der Oberarm weiter nach hinten als bisher (Ellbogen ueber dem Ruecken).
Zeiten, Flugbahn und Beine wie in Runde 3. Nur Treffer; das Auslaufen nach dem Danebenspringen folgt mit der gewaehlten Fassung."""
import numpy as np

import runde3
from figur import ARME, Modell
from runde2 import AN, HL, HR
from runde3 import Bewegung3


def dazu(basis, **neu):
    return {**basis, **neu}


def treffer(koerper, l, r):
    return dazu(runde3.TREFFER, koerper=dazu(runde3.TREFFER["koerper"], **koerper),
                L=[("F", *l[:2], (*l[2], "N")), ("F", 29, 40, (HL[0], HL[1] - .12, "N"))], R=[("F", *r[:2], (*r[2], "N")), ("F", 32, 40, (HR[0], HR[1] - .12, "N"))])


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
        [("F", 13, 37, (-.28, -.18, "V")), ("W", 42, -122, 20, 45), ("W", 50, -146, 22, 52), ("W", 58, -151, 24, 54), ("W", 61, -164, 28, 64), ("W", 65, -262, 32, 74), ("W", 67, -322, 26, 84), ("W", 69, -362, 14, 58), ("W", 70, -372, 10, 48)],
        [("F", 10, 37, (.28, -.20, "V")), ("W", 42, -130, 20, 45), ("W", 50, -160, 22, 50), ("W", 58, -166, 24, 52), ("W", 61, -176, 28, 62), ("W", 65, -268, 32, 74), ("W", 67, -328, 26, 84), ("W", 69, -368, 14, 58), ("W", 70, -378, 10, 48)])
    NACH_AN = {"treffer": treffer({}, (4, 17, (-.28, -.16)), (4, 18, (.28, -.18)))}


class B(Bewegung4):
    """Rammstoss: Arme am Koerper angelegt, Kopf und eine Schulter voran; die Klauen klappen erst beim Aufprall kurz auf."""
    f = dazu(Bewegung3.f, titel="B: Arme angelegt, Rammstoss")
    ANSAGE = dazu(runde3.ANSAGE, TorsoPitch=[(4, -10), (9, -4), (13, -2), (22, -4), (30, -6), (35, -8), (38, -8), (42, -10, "k")],
                  HeadPitch=[(5, 6), (10, 2), (14, 4), (22, 2), (30, 0), (35, 0), (38, 0), (42, 2, "k")])
    IM_FLUG = dazu(runde3.IM_FLUG, TorsoPitch=[(42, -10, "k"), (50, -20), (60, -22), (66, -14), (70, -7, "k")], HeadPitch=[(42, 2, "k"), (50, 2), (60, 2), (70, 8, "k")],
                   TorsoYaw=[(42, 0), (50, 14), (60, 14), (70, 0)], HeadYaw=[(42, 0), (50, -8), (60, -8), (70, 0)])
    GLIEDER = glieder(
        [("F", 13, 37, (-.28, -.20, "V")), ("W", 42, -88, 4, 20), ("W", 50, -86, 2, 18), ("W", 62, -86, 2, 20), ("W", 66, -80, 18, 66), ("W", 69, -64, 24, 74)],
        [("F", 10, 37, (.28, -.22, "V")), ("W", 42, -88, 4, 20), ("W", 50, -86, 2, 18), ("W", 62, -86, 2, 20), ("W", 66, -80, 18, 66), ("W", 69, -64, 24, 74)])
    NACH_AN = {"treffer": treffer({}, (3, 17, (-.28, -.16)), (3, 18, (.28, -.18)))}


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
