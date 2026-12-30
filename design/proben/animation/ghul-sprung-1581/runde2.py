"""Runde 2 (#1581): Fassung A neu gebaut, Kennung "N". Laengen in Ghul-Metern (Spiel: mal 1,3), Zeiten in Ticks, 0 = Beginn der Ansage.

Anders als in Runde 1 beginnt und endet die Bewegung in einer Haltung des Kriechens, und Haende und Fuesse werden im Raum gefuehrt: Was traegt, steht
fest, auch waehrend sich der Ghul dreht; ein Schritt geht nur, waehrend Hand oder Fuss in der Luft ist. Beim Drehen steht er auf einem Fuss und dreht
sich um dessen Zehen. winkel: so weit muss er sich nach dem Danebenspringen drehen (Grad, + = zu seiner px-Seite)."""
import numpy as np

import kriechen
from figur import ARME, AT, BEINE, Modell, arm, bein, schwung, spur

AB, FLUG = 42, 28
AN = AB + FLUG
BOGEN = .40
HL, HR, Z = (-.28, .698), (.28, .642), -.425   # Auflagen der Ruhehaltung
KOERPER = ["RootLift", "RootYaw", "TorsoPitch", "TorsoYaw", "TorsoRoll", "HeadPitch", "HeadYaw", "HeadRoll", "Jaw"]
TITEL = "tiefes Kauern, flacher Satz, überarbeitet"

# Weg des Koerpers: vor dem Absprung ab dem Start, nach dem Aufkommen ab dem Landepunkt.
WEG = [(0, 0, "k"), (4, .19), (8, .24), (12, .22), (20, .16), (28, .05), (35, .04), (38, .15), (42, .51, "k")]
ANSAGE = {   # der erste Schluessel (Tick 0) kommt aus dem Kriechen
    "RootLift": [(6, .08), (11, .09), (19, .03), (28, -.08), (34, -.09), (38, -.04), (42, .10, "k")],
    "RootYaw": [(8, 0), (42, 0)],
    "TorsoPitch": [(5, -6), (11, 20), (14, 8), (20, -44), (28, -37), (34, -38), (38, -20), (42, 16, "k")],
    "TorsoYaw": [(6, 4), (12, 0), (18, 0), (42, 0)],
    "TorsoRoll": [(6, 3), (12, -5), (19, 0), (28, 0), (30, 1.6), (32, -1.6), (34, 1.4), (36, 0), (42, 0)],
    "HeadPitch": [(5, 8), (11, 4), (15, 10), (21, 44), (28, 40), (34, 42), (38, 26), (42, 2, "k")],
    "HeadYaw": [(8, 0), (42, 0)],
    "HeadRoll": [(9, 10), (15, -4), (22, 0), (42, 0)],
    "Jaw": [(6, -14), (11, -44), (19, -12), (28, -34), (34, -44), (42, -30)],
}
IM_FLUG = {
    "RootLift": [(42, .10, "k"), (50, .10), (62, .08), (70, .07, "k")],
    "RootYaw": [(42, 0), (70, 0)],
    "TorsoPitch": [(42, 16, "k"), (47, 12), (56, -4), (64, -24), (70, -40, "k")],
    "TorsoYaw": [(42, 0), (70, 0)],
    "TorsoRoll": [(42, 0), (70, 0)],
    "HeadPitch": [(42, 2, "k"), (48, 0), (57, 12), (64, 26), (70, 36, "k")],
    "HeadYaw": [(42, 0), (70, 0)], "HeadRoll": [(42, 0), (56, 5), (70, 0)],
    "Jaw": [(42, -30), (52, -18), (64, -46), (70, -46)],
}
# Haende und Zehen vor dem Aufkommen: F(von, bis, Ort) traegt, Ort = (seitlich, laengs, Bezug); W(Tick, Winkel...) frei in der Luft.
GLIEDER = {
    "L": [("F", 0, 4, "kriechen"), ("W", 11, 26, 88, 26), ("W", 14, 38, 84, 18), ("F", 19, 38, (-.60, 1.01, "V")),
          ("W", 42, 20, 44, -14), ("W", 49, 76, 32, -4), ("W", 57, 108, 20, -10), ("W", 64, 96, 16, 0)],
    "R": [("F", 0, 0, "kriechen"), ("W", 10, 44, 62, 44), ("W", 13, 52, 66, 30), ("F", 18, 38, (.60, 1.02, "V")),
          ("W", 42, 14, 44, -12), ("W", 49, 68, 32, 0), ("W", 57, 102, 20, -6), ("W", 64, 100, 16, 4)],
    "l": [("F", 0, 2, "kriechen"), ("F", 10, 42, (0, -.30, "V")), ("W", 47, -88, 104), ("W", 53, -84, 90), ("W", 61, -20, 8), ("W", 71, 18, -34)],
    "r": [("F", 0, 0, "kriechen"), ("F", 4, 13, (0, .06, "V")), ("F", 20, 42, (0, -.20, "V")), ("W", 47, -82, 100), ("W", 54, -78, 82), ("W", 62, -12, 2), ("W", 72, 24, -42)],
}
TREFFER = {
    "dauer": 40,
    "weg": [(0, -.28, "k"), (5, -.24), (11, -.18), (20, -.14), (40, -.12)],
    "koerper": {
        "RootLift": [(0, .07, "k"), (5, .01), (11, -.08), (19, -.01), (28, .02), (40, 0)],
        "RootYaw": [(0, 0), (40, 0)],
        "TorsoPitch": [(0, -40, "k"), (5, -42), (11, -22), (18, -8), (27, -8), (40, 0)],
        "TorsoYaw": [(0, 0, "k"), (6, 3), (16, -4), (28, 0), (40, 0)], "TorsoRoll": [(0, 0, "k"), (6, 2), (15, -4), (28, 0), (40, 0)],
        "HeadPitch": [(0, 36, "k"), (5, 20), (13, 34), (22, 8), (31, 12), (40, 0)],
        "HeadYaw": [(0, 0), (9, -8), (20, 6), (32, 0), (40, 0)], "HeadRoll": [(0, 0), (8, -8), (18, 6), (30, 0), (40, 0)],
        "Jaw": [(0, -46, "k"), (5, -6), (14, -30), (28, -12), (40, 0)],
    },
    "L": [("F", 0, 22, (-.44, .63, "N")), ("F", 30, 40, (HL[0], HL[1] - .12, "N"))],
    "R": [("F", 1, 27, (.44, .61, "N")), ("F", 35, 40, (HR[0], HR[1] - .12, "N"))],
    "l": [("F", 7, 17, (0, -.35, "N")), ("F", 25, 40, (0, Z - .12, "N"))],
    "r": [("F", 8, 22, (0, -.40, "N")), ("F", 30, 40, (0, Z - .12, "N"))],
}
# Daneben: der Schwung traegt ihn ueber die Haende weiter, dann dreht er sich in zwei Schritten (r, dann l) und kriecht aus dem Stand los.
DREH = (29, 38, 39, 48)   # erster Schritt (r) von bis, zweiter Schritt (l) von bis
DANEBEN = {
    "dauer": 60,
    "weg": [(0, -.28, "k"), (5, -.24), (9, -.13), (14, .18), (21, .40), (29, .42)],
    "koerper": {
        "RootLift": [(0, .07, "k"), (5, .04), (9, .01), (13, .02), (19, -.01), (25, -.01), (33, .05), (38, .05), (43, .05), (49, .02)],
        "RootYaw": [(0, 0), (52, 0)],
        "TorsoPitch": [(0, -40, "k"), (4, -42), (8, -25), (12, -8), (18, -26), (25, -14), (33, -2), (39, -6), (46, -3), (53, -10)],
        "TorsoYaw": [(0, 0, "k"), (7, 3), (16, -8), (23, 0), (30, .12), (37, .04), (42, .10), (50, 0)],
        "TorsoRoll": [(0, 0, "k"), (7, 2), (16, -9), (23, 0), (32, 5), (43, -5), (50, 0)],
        "HeadPitch": [(0, 36, "k"), (6, 14), (14, 26), (20, 6), (27, 14), (36, 12), (50, 14)],
        "HeadYaw": [(0, 0), (17, 0), (20, -14), (24, 12), (30, .34), (37, .16), (43, .22), (51, 0)],
        "HeadRoll": [(0, 0), (12, -8), (18, 10), (22, -10), (27, 6), (34, 0), (50, 0)],
        "Jaw": [(0, -46, "k"), (6, -4), (16, -20), (26, -6), (38, -24), (50, -14)],
    },
    "L": [("F", 0, 8, (-.44, .63, "N")), ("F", 16, 34, (-.32, 1.12, "N")), ("F", 46, 52, (-.30, .64, 48)), ("F", 60, 60, "kriechen")],
    "R": [("F", 1, 9, (.44, .61, "N")), ("F", 18, 27, (.35, 1.12, "N")), ("F", 36, 46, (.74, .34, 38)), ("F", 60, 60, "kriechen")],
    "l": [("F", 8, 13, (0, -.08, "N")), ("F", 20, 39, (0, .16, "N")), ("F", 48, 60, "nach", -.30)],
    "r": [("F", 9, 14, (0, -.14, "N")), ("F", 24, 29, (0, .10, "N")), ("F", 38, 51, "nach", -.32), ("F", 60, 60, "kriechen")],
}
HUB = {"L": .17, "R": .17, "l": .08, "r": .08}
NACH_AN = {"treffer": TREFFER, "daneben": DANEBEN}


def glatt(x):
    x = min(max(x, 0.), 1.)
    return x * x * (3 - 2 * x)


def rd(grad):
    a = np.radians(grad)
    return np.array([[np.cos(a), -np.sin(a)], [np.sin(a), np.cos(a)]])   # Zeile (x, z) @ rd = gedreht wie dreh("y")


class Bewegung2:
    ab, an = AB, AN
    WEG, ANSAGE, IM_FLUG, GLIEDER, HUB, NACH_AN, DREH = WEG, ANSAGE, IM_FLUG, GLIEDER, HUB, NACH_AN, DREH   # Runde 3 setzt hier andere ein
    f = {"titel": TITEL, "bogen": BOGEN, "ab": AB, "an": AN}

    LAENGE = True          # beim Spiegeln die verschieden langen Klauen ausgleichen

    def __init__(self, ende, weit=3.0, winkel=80., mod=None):
        self.ende, self.weit, self.winkel = self.NACH_AN[ende], weit, winkel
        self.mod = mod or Modell()
        self.dauer = AN + self.ende["dauer"]
        self.daneben = ende == "daneben"
        self.sgn = -1 if winkel < 0 else 1
        self.vor = spur(self.WEG, AB)
        self.null = self.vor + weit - self.ende["weg"][0][1]     # Landepunkt im Raum
        self.start = kriechen.HALTUNG
        self.schluss = self.start if self.sgn > 0 else kriechen.gespiegelt(self.start)
        self.fehler, self.auflagen = {}, {}
        self.orte = {}
        self._bahn()
        self.haltungen = self._haltungen()

    # --- Weg und Drehung der Figur: (x, z, Grad) je Tick
    def _bahn(self):
        self.pose = [None] * (self.dauer + 1)
        for t in range(self.dauer + 1):
            if t <= AB:
                self.pose[t] = (0., spur(self.WEG, t), 0.)
            elif t < AN:
                self.pose[t] = (0., self.vor + self.weit * (t - AB) / FLUG, 0.)
            else:
                self.pose[t] = (0., self.null + spur(self.ende["weg"], t - AN), 0.)
        if not self.daneben:
            return
        a0, a1, b0, b1 = self.DREH
        steh, geh = ("l", "r") if self.sgn > 0 else ("r", "l")   # steht im ersten Schritt, geht im ersten Schritt
        zeh = {g: self.mod.versatz[BEINE[g][0]][0] + self.mod.versatz[BEINE[g][1]][0] + self.mod.zeh[g][0] for g in "lr"}
        self.zehx = zeh
        fest = np.array([zeh[steh], self.null + self._fest(steh, a0)])
        z0 = fest[1] - self.pose[AN + a0][1]
        halb = self.winkel / 2
        for t in range(a0, a1 + 1):
            g = halb * glatt((t - a0) / (a1 - a0))
            self._stell(t, fest, (zeh[steh], z0 + (-.34 - z0) * glatt((t - a0) / (a1 - a0))), g)
        z1 = self._nachlauf(geh)
        fest = self._welt((zeh[geh], z1), AN + a1)
        self.orte[geh] = fest
        for t in range(b0, b1 + 1):
            u = glatt((t - b0) / (b1 - b0))
            self._stell(t, fest, (zeh[geh], z1 - .04 * u), halb + halb * u)
        self.orte[steh] = self._welt((zeh[steh], self._nachlauf(steh)), AN + b1)
        # Anlaufen bis zum vollen Kriechen; der stehende Fuss ist dann so weit hinten wie im Kriechen.
        p = np.array(self.pose[AN + b1][:2])
        rest = self._nachlauf(steh) - self._kriechpunkt(steh)[1]
        n = self.dauer - AN - b1
        for t in range(1, n + 1):
            u = t / n
            # monoton von Tempo 0 auf das Tempo des Kriechens ueber die Strecke rest
            v = kriechen.TEMPO * n
            s = rest * (3 * u**2 - 2 * u**3) + v * (u**3 - u**2)
            quer = (zeh[steh] - self._kriechpunkt(steh)[0]) * spur([(52, 0.), (60, 1.)], b1 + t)   # der Fuss steht im Kriechen etwas weiter innen
            self.pose[AN + b1 + t] = (*(p + np.array([quer, s]) @ rd(self.winkel)), self.winkel)

    def _fest(self, g, t):
        return next(e for e in self._ereignisse(g) if e[0] == "F" and e[1] <= t <= e[2])[3][1]

    def _nachlauf(self, g):
        return next(e for e in self._ereignisse(g) if e[0] == "F" and e[3] == "nach")[4]

    def _stell(self, t, fest, rel, grad):
        self.pose[AN + t] = (*(fest - np.array(rel) @ rd(grad)), grad)

    def _ereignisse(self, g):
        """Nach dem Aufkommen; dreht er sich zur anderen Seite, ist die ganze Bewegung ab dem Aufkommen gespiegelt."""
        if not self.daneben or self.sgn > 0:
            return self.ende[g]
        andere = self.ende[{"L": "R", "R": "L", "l": "r", "r": "l"}[g]]
        # Die linke Klaue ist laenger als die rechte: gleicher Arm heisst, sie setzt so viel weiter vorn auf.
        mehr = self.mod.hand[g][2] - self.mod.hand["R" if g == "L" else "L"][2] if g in ARME and self.LAENGE else 0.
        dreh = lambda p: (-p[0], p[1] + mehr, *p[2:]) if isinstance(p, tuple) else p
        return [(*x[:3], *map(dreh, x[3:])) for x in andere]

    def _welt(self, p, t):
        x, z, g = self.pose[t]
        return np.array(p, float) @ rd(g) + [x, z]

    def _figur(self, p, t):
        x, z, g = self.pose[t]
        return (np.asarray(p) - [x, z]) @ rd(-g)

    def _punkt(self, g, w):
        """Wo Hand oder Zehen einer Haltung sind (seitlich, laengs in der Figur) und wie hoch ihr tiefster Punkt liegt."""
        teil, k = (ARME[g][1], self.mod.hand[g]) if g in ARME else (BEINE[g][1], self.mod.zeh[g])
        f = self.mod.rahmen(w)[teil]
        p = self.mod.punkte[teil]
        p = p if g in ARME else p[p[:, 2] < -.2]
        q = k @ f[:3, :3] + f[3, :3]
        return q[0], q[2], (p @ f[:3, 1]).min() + f[3, 1]

    def _kriechpunkt(self, g):
        return self._punkt(g, self.schluss)

    # --- Hoehe, Ort, Ecken: gleiche Namen wie in Runde 1
    def weg(self, t):
        return self.pose[t][1]

    def ort(self, t):
        return self.pose[t]

    def hoehe(self, t):
        u = (t - AB) / FLUG
        return 4 * BOGEN * u * (1 - u) if 0 < u < 1 else 0.

    def ecken(self, t):
        x, z, g = self.pose[t]
        r = rd(g)
        aus = []
        for e in self.mod.ecken(self.haltungen[t]):
            q = e.copy()
            q[:, [0, 2]] = e[:, [0, 2]] @ r + [x, z]
            q[:, 1] += self.hoehe(t)
            aus.append(q)
        return aus

    # --- Haltung
    def _koerper(self, t):
        w = np.zeros(20)
        for n in KOERPER:
            i = AT[n]
            if t <= AB:
                w[i] = spur([(0, self.start[i])] + self.ANSAGE[n], t)
            elif t <= AN:
                w[i] = spur(self.IM_FLUG[n], t)
            else:
                s = self.ende["koerper"][n]
                if self.daneben:
                    # Werte unter 1 heissen beim Drehen: Anteil des Winkels, um den Rumpf und Kopf vorausgehen.
                    if n in ("TorsoYaw", "TorsoRoll", "HeadYaw", "HeadRoll"):
                        s = [(k[0], k[1] * (self.winkel if n.endswith("Yaw") and k[0] >= 28 else self.sgn if k[0] else 1), *k[2:]) for k in s]
                    s = s + [(self.dauer - AN, self.schluss[i])]
                w[i] = spur(s, t - AN)
        return w

    def _ort(self, g, e):
        """Ort eines Auflage-Ereignisses im Raum und die Hoehe des tiefsten Punkts."""
        if e[3] == "kriechen":
            x, z, h = self._punkt(g, self.start if e[1] == 0 else self.schluss)
            return self._welt((x, z), 0 if e[1] == 0 else self.dauer), h
        if e[3] == "nach":
            return self.orte[g], 0.
        x, z, bezug = e[3]
        if g in BEINE:
            x = self.mod.versatz[BEINE[g][0]][0] + self.mod.versatz[BEINE[g][1]][0] + self.mod.zeh[g][0]
        if bezug == "V":
            return np.array([x, z]), 0.
        if bezug == "N":
            return np.array([x, self.null + z]), 0.
        return self._welt((x, z), AN + bezug), 0.

    def knick(self, t):
        """So weit bleibt der Ellbogen in Tick t mindestens gebeugt (Winkel des Unterarms)."""
        return -33.

    def _frisch(self, g, t, w):
        """Womit die Rechnung nach freiem Schwung beginnt."""
        return w

    def _anflug(self, g, k, winkel, frei, von, ort, h, los):
        """Runde 3 laesst einen Fuss hier senkrecht aufsetzen."""

    def _rechne(self, g, w, t, ort, hoehe, start, frisch):
        x, z = self._figur(ort, t)
        return arm(self.mod, w, g, (x, z), start, hoehe, frisch, True, self.knick(t)) if g in ARME else bein(self.mod, w, g, z, start, hoehe, frisch)

    def _haltungen(self):
        n = self.dauer + 1
        k = [self._koerper(t) for t in range(n)]
        for g in "LRlr":
            spalten = [AT[x] for x in ((ARME[g][2], ARME[g][3], ARME[g][4]) if g in ARME else BEINE[g][2:4])]
            liste = [e for e in self.GLIEDER[g]] + [(e[0], e[1] + AN, e[2] if e[0] == "W" else e[2] + AN, *(e[3:] if e[0] != "S" else (e[3], e[4], e[5] + AN))) for e in self._ereignisse(g)]
            fest = []
            for e in liste:
                if e[0] == "F":
                    ab = (e[0], e[1] - AN, *e[2:]) if e[1] >= AN else e
                    fest.append((e[1], e[2], *self._ort(g, ab)))
                elif e[0] == "S":   # Klaue scharrt: S(von, bis, Ort, Ort danach, dort ab Tick)
                    fest.append((e[1], e[2], *self._ort(g, e), self._ort(g, (*e[:3], e[4]))[0], e[5]))
            frei = [e for e in liste if e[0] == "W"]
            self.auflagen[g] = fest
            winkel, fehler = [None] * n, {}
            start = self.start[spalten]
            for i, (von, bis, ort, h, *scharren) in enumerate(fest):
                for t in range(von, min(bis, n - 1) + 1):
                    # aus dem Kriechen traegt ein Glied nicht ganz am Boden: in vier Ticks dorthin
                    hier = h * (1 - glatt((t - von) / 4)) if t < AB else h
                    neu = t == von and i > 0 and any(fest[i - 1][1] < f[1] < von for f in frei)
                    wo = ort + (scharren[0] - ort) * glatt((t - von) / (scharren[1] - von)) if scharren else ort
                    x, r = self._rechne(g, k[t], t, wo, hier, start if not neu else self._frisch(g, t, np.array(frei[-1][2:], float)), neu)
                    winkel[t], fehler[t], start = x, r, x
                if i + 1 == len(fest):
                    break
                ort = scharren[0] if scharren else ort
                von2, _, ort2, h2 = fest[i + 1][:4]
                dazwischen = [f for f in frei if bis < f[1] < von2]
                if dazwischen:
                    continue
                if g in ARME:   # der Arm schwingt von Haltung zu Haltung; die Hand folgt dabei ungefaehr ihrer Bahn
                    ziel, _ = self._rechne(g, k[von2], von2, ort2, h2, start, True)
                for t in range(bis + 1, von2):
                    u = (t - bis) / (von2 - bis)
                    s = glatt((u - .12) / .76)
                    da, hoch = ort + (ort2 - ort) * s, h + (h2 - h) * glatt(u) + self.HUB[g] * np.sqrt(np.sin(np.pi * u))
                    if g in ARME:
                        winkel[t] = schwung(self.mod, k[t], g, self._figur(da, t), start + (ziel - start) * glatt(u), hoch, self.knick(t))
                    else:
                        winkel[t], fehler[t] = self._rechne(g, k[t], t, da, hoch, winkel[t - 1], False)
                start = ziel if g in ARME else winkel[von2 - 1]
            for a, b in zip(fest, fest[1:]):
                dazwischen = [f for f in frei if a[1] < f[1] < b[0]]
                if dazwischen:
                    # Holt der Arm oben herum aus, ist er eine volle Drehung weiter: naechsten gleichen Winkel nehmen.
                    rund = [360 * round((dazwischen[-1][2 + s] - winkel[b[0]][s]) / 360) for s in range(len(spalten))]
                    for s in range(len(spalten)):
                        s1 = [(a[1], winkel[a[1]][s], "k")] + [(f[1], f[2 + s]) for f in dazwischen] + [(b[0], winkel[b[0]][s] + rund[s], "k")]
                        for t in range(a[1] + 1, b[0]):
                            winkel[t] = np.zeros(len(spalten)) if winkel[t] is None else winkel[t]
                            winkel[t][s] = spur(s1, t)
                    if len(b) == 4:
                        self._anflug(g, k, winkel, max(a[1], dazwischen[-1][1]), b[0], b[2], b[3], a[1])
            for t in range(n):
                k[t][spalten] = winkel[t]
            self.fehler[g] = fehler
        return k


def bewegung(fassung, ende, **mehr):
    from rechnen import Bewegung
    if fassung in "XYZ":
        from runde4 import FASSUNGEN
        return FASSUNGEN[fassung](ende, **mehr)
    if fassung == "D":
        from runde3 import Bewegung3
        return Bewegung3(ende, **mehr)
    if fassung == "N":
        return Bewegung2(ende, **mehr)
    b = Bewegung(fassung, ende)
    b.ort = lambda t: (0., b.weg(t), 0.)
    return b
