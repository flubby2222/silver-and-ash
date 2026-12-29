"""Runde 3 (#1581), Kennung "D". Urteil zu Runde 2: "nachbessern. Dass er die arme so ausstreckt passt nicht."
Die Arme bleiben von der Ansage bis zum Ende gebeugt und nah am Koerper (KNICK: so weit muss der Ellbogen mindestens gebeugt sein).
Ansage: er sackt zusammen, Huefte nach hinten unten, Schultern und Stacheln hoch, Klauen unter der Brust; sie scharren nacheinander ueber den Boden,
dann haelt er bebend. Flug: geschlossener Satz, Klauen unter der Brust, erst kurz vor dem Boden gehen sie nach vorn unten. Zeiten, Weite, Bogen und
Weg bis zum Absprung wie in Runde 2. Laengen in Ghul-Metern, Zeiten in Ticks."""
import numpy as np

from figur import ARME, AT, BEINE, schwung, spur
from runde2 import AB, AN, HL, HR, Z, Bewegung2, glatt

WEG = [(0, 0, "k"), (4, .15), (7, .15), (10, .10), (15, .05), (22, .01), (30, -.05), (35, -.09), (38, .06), (42, .51, "k")]
ANSAGE = {
    "RootLift": [(4, .05), (7, 0), (11, -.14), (14, -.10), (20, -.15), (29, -.17), (35, -.19), (38, -.08), (42, .10, "k")],
    "RootYaw": [(8, 0), (42, 0)],
    "TorsoPitch": [(4, -6), (9, 6), (13, 10), (22, 12), (30, 14), (35, 16), (38, 10), (42, 8, "k")],
    "TorsoYaw": [(6, 2), (13, 0), (22, -5), (30, 5), (35, 0), (42, 0)],
    "TorsoRoll": [(6, 2), (13, 0), (21, -3), (27, 2), (30, 1.6), (31, -1.8), (32, 1.8), (33, -1.8), (34, 1.6), (35, -1.4), (36, 0), (42, 0)],
    "HeadPitch": [(5, 0), (10, -18), (14, -10), (22, -14), (30, -18), (35, -20), (38, -8), (42, 0, "k")],
    "HeadYaw": [(8, 0), (13, 0), (22, 7), (30, -7), (35, 0), (42, 0)],
    "HeadRoll": [(9, 6), (15, 0), (22, 8), (29, -8), (35, 0), (42, 0)],
    "Jaw": [(6, -10), (12, -6), (22, -20), (30, -40), (35, -46), (42, -30)],
}
IM_FLUG = {
    "RootLift": [(42, .10, "k"), (50, .10), (62, .08), (70, .05, "k")],
    "RootYaw": [(42, 0), (70, 0)],
    "TorsoPitch": [(42, 8, "k"), (48, 4), (56, -1), (64, -5), (70, -7, "k")],
    "TorsoYaw": [(42, 0), (70, 0)],
    "TorsoRoll": [(42, 0), (52, 3), (62, -2), (70, 0)],
    "HeadPitch": [(42, 0, "k"), (48, 0), (57, 6), (64, 8), (70, 8, "k")],
    "HeadYaw": [(42, 0), (70, 0)], "HeadRoll": [(42, 0), (56, 5), (70, 0)],
    "Jaw": [(42, -30), (52, -20), (64, -46), (70, -46)],
}
GLIEDER = {
    "L": [("F", 0, 3, "kriechen"), ("F", 13, 23, (-.36, .56, "V")), ("S", 27, 35, (-.36, .56, "V"), (-.38, .42, "V"), 34),
          ("W", 38, -26, 26, 62), ("W", 40, -42, 12, 72), ("W", 43, -64, 0, 78), ("W", 48, -72, -6, 85), ("W", 58, -70, -6, 84), ("W", 64, -45, 8, 72)],
    "R": [("F", 0, 0, "kriechen"), ("F", 10, 15, (.36, .52, "V")), ("S", 19, 35, (.36, .52, "V"), (.38, .37, "V"), 27),
          ("W", 38, -28, 26, 64), ("W", 40, -46, 12, 74), ("W", 43, -66, 0, 80), ("W", 48, -74, -4, 85), ("W", 58, -70, -4, 85), ("W", 64, -42, 8, 70)],
    "l": [("F", 0, 2, "kriechen"), ("F", 10, 42, (0, -.18, "V")), ("W", 47, -88, 104), ("W", 53, -84, 90), ("W", 61, -20, 8), ("W", 71, 18, -34)],
    "r": [("F", 0, 0, "kriechen"), ("F", 4, 14, (0, .04, "V")), ("F", 20, 42, (0, -.17, "V")), ("W", 47, -82, 100), ("W", 54, -78, 82), ("W", 62, -12, 2), ("W", 72, 24, -42)],
}
TREFFER = {
    "dauer": 40,
    "weg": [(0, -.24, "k"), (5, -.18), (11, -.13), (20, -.12), (40, -.12)],
    "koerper": {
        "RootLift": [(0, .05, "k"), (5, -.06), (11, -.11), (19, -.07), (28, .01), (40, 0)],
        "RootYaw": [(0, 0), (40, 0)],
        "TorsoPitch": [(0, -7, "k"), (5, 0), (11, 6), (18, 3), (27, -3), (40, 0)],
        "TorsoYaw": [(0, 0, "k"), (6, 3), (16, -4), (28, 0), (40, 0)], "TorsoRoll": [(0, 0, "k"), (6, 2), (15, -4), (28, 0), (40, 0)],
        "HeadPitch": [(0, 8, "k"), (5, -8), (13, 6), (22, -4), (31, 6), (40, 0)],
        "HeadYaw": [(0, 0), (9, -8), (20, 6), (32, 0), (40, 0)], "HeadRoll": [(0, 0), (8, -8), (18, 6), (30, 0), (40, 0)],
        "Jaw": [(0, -46, "k"), (5, -6), (14, -30), (28, -12), (40, 0)],
    },
    "L": [("F", 1, 15, (-.39, .385, "N")), ("F", 27, 40, (HL[0], HL[1] - .12, "N"))],
    "R": [("F", 2, 14, (.40, .36, "N")), ("F", 31, 40, (HR[0], HR[1] - .12, "N"))],
    "l": [("F", 7, 17, (0, -.35, "N")), ("F", 25, 40, (0, Z - .12, "N"))],
    "r": [("F", 8, 22, (0, -.40, "N")), ("F", 30, 40, (0, Z - .12, "N"))],
}
DANEBEN = {
    "dauer": 60,
    "weg": [(0, -.24, "k"), (5, -.18), (9, -.08), (14, .18), (21, .40), (29, .42)],
    "koerper": {
        "RootLift": [(0, .05, "k"), (5, -.05), (9, -.09), (13, -.05), (19, -.025), (25, -.01), (33, .06), (38, .08), (43, .08), (49, .03)],
        "RootYaw": [(0, 0), (52, 0)],
        "TorsoPitch": [(0, -7, "k"), (4, -2), (8, 5), (12, 6), (18, 0), (25, -2), (33, 0), (39, 0), (46, -2), (53, -10)],
        "TorsoYaw": [(0, 0, "k"), (7, 3), (16, -8), (23, 0), (30, .12), (37, .04), (42, .10), (50, 0)],
        "TorsoRoll": [(0, 0, "k"), (7, 2), (16, -9), (23, 0), (32, 5), (43, -5), (50, 0)],
        "HeadPitch": [(0, 8, "k"), (6, -8), (14, 6), (20, -4), (27, 8), (36, 12), (50, 14)],
        "HeadYaw": [(0, 0), (17, 0), (20, -14), (24, 12), (30, .34), (37, .16), (43, .22), (51, 0)],
        "HeadRoll": [(0, 0), (12, -8), (18, 10), (22, -10), (27, 6), (34, 0), (50, 0)],
        "Jaw": [(0, -46, "k"), (6, -4), (16, -20), (26, -6), (38, -24), (50, -14)],
    },
    "L": [("F", 1, 8, (-.39, .385, "N")), ("F", 19, 23, (-.46, .85, "N")), ("W", 25, -58, 56, 60), ("W", 28, -58, 52, 64), ("W", 35, -56, 42, 60), ("W", 40, -44, 8, 56), ("F", 46, 51, (-.34, .42, 48)), ("F", 60, 60, "kriechen")],
    "R": [("F", 2, 8, (.40, .35, "N")), ("F", 17, 23, (.46, .90, "N")), ("F", 37, 43, (.50, .22, 38)), ("W", 47, -60, 4, 64), ("W", 53, -48, 6, 72), ("F", 60, 60, "kriechen")],
    "l": [("F", 9, 13, (0, -.18, "N")), ("F", 20, 39, (0, .16, "N")), ("F", 48, 60, "nach", -.30)],
    "r": [("F", 9, 13, (0, -.14, "N")), ("F", 24, 29, (0, .10, "N")), ("F", 38, 51, "nach", -.32), ("F", 60, 60, "kriechen")],
}


class Bewegung3(Bewegung2):
    f = {**Bewegung2.f, "titel": "geducktes Lauern, geschlossener Satz"}
    WEG, ANSAGE, IM_FLUG, GLIEDER, NACH_AN = WEG, ANSAGE, IM_FLUG, GLIEDER, {"treffer": TREFFER, "daneben": DANEBEN}
    KNICK = 23.     # Winkel des Unterarms, das sind je nach Spreizung hoechstens rund 115 Grad am Ellbogen
    ANFLUG = 6      # so viele Ticks vor dem Aufsetzen folgt der Fuss einer Bahn, die ueber der Stelle endet und dann nur noch sinkt

    def knick(self, t):
        aus = self.dauer - (10 if self.daneben else 19)
        return -33. + (self.KNICK + 33.) * min(glatt(t / 8), 1 - glatt((t - aus) / (self.dauer - aus)))

    def _anflug(self, g, k, winkel, frei, von, ort, h, los):
        for t in range(los + 1, los + 4) if g in ARME else ():   # die Klaue hebt erst ab, dann geht sie nach hinten
            w = k[t].copy()
            w[[AT[x] for x in ARME[g][2:5]]] = winkel[t]
            x, z, hoch = self._punkt(g, w)
            if hoch < .09 * (t - los) ** .6:
                alt = next(a[4] if len(a) > 4 else a[2] for a in self.auflagen[g] if a[1] == los)
                wo = np.array([x, z]) + (self._figur(alt, t) - [x, z]) * (1 - (t - los) / 4)
                winkel[t] = schwung(self.mod, k[t], g, wo, winkel[t], .09 * (t - los) ** .6, self.knick(t))
        n = min(self.ANFLUG if g in BEINE else 5, von - frei + 3)
        a = von - n
        spalten = [AT[x] for x in ((ARME[g][2], ARME[g][3], ARME[g][4]) if g in ARME else BEINE[g][2:4])]
        w = k[a].copy()
        w[spalten] = winkel[a]
        x, z, hoch = self._punkt(g, w)
        hoch += self.hoehe(a)      # ueber dem Boden, also mit dem Bogen des Flugs
        if g in ARME:              # die Hand sinkt mit dem Koerper: Bahn in der Figur, bis zuletzt mindestens 5 cm hoch
            da, hin = np.array([x, z]), self._figur(ort, von)
        else:                      # der Fuss ist ueber seiner Stelle, bevor er sinkt: Bahn im Raum
            da, hin = self._welt((x, z), a), ort
        for t in range(a + 1, von):
            u = (t - a) / n
            wo = da + (hin - da) * glatt(u / (1 if g in ARME else .8))
            oben = max(hoch + (h - hoch) * u ** (1.2 if g in ARME else 1.8), .045 if g in ARME else 0)
            if g in ARME:
                winkel[t] = schwung(self.mod, k[t], g, wo, winkel[a] + (winkel[von] - winkel[a]) * glatt(u), oben - self.hoehe(t), self.knick(t))
            else:
                winkel[t], _ = self._rechne(g, k[t], t, wo, oben - self.hoehe(t), winkel[t - 1], False)
