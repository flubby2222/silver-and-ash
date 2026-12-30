"""Runde 6 (#1581): nur das Ansetzen (Tick 0 bis 42) und die Haltung im Flug neu. Urteil zu Runde 5: "Sprung passt", aber die Art, wie er in die Hocke geht,
"sieht eher wie ein stolpern aus". Ursache im Bild: Der ganze Koerper sackt gleichmaessig ab, die Haende trippeln dicht unter der Brust, der Rumpf liegt
waagerecht ueber den Haenden, das Becken laedt nie. Hier sinkt das Becken hinter die Haende, die Fuesse kommen unter den Koerper, die Knie stehen hoch, und die
Hinterbeine strecken sich beim Abstoss ueber einen langen Weg. Ab Tick 60 gelten Haltungen und Regeln der angenommenen Landung aus runde5.py."""
import numpy as np

from figur import ARME, AT
from runde5 import AB, PHI0, V_LAUF, Sprung, glatt


def _ab60(k5, neu):
    """Neue Schluessel bis Tick 59, danach die der Runde 5."""
    return {n: neu[n] + [s for s in k5[n] if s[0] >= 60] for n in k5}


class _Neu(Sprung):
    """Was beide Fassungen teilen: gestreckter Absprung und Haende, deren Stelle quer so gewaehlt ist, dass sie am wenigsten rutschen."""
    H_AB, BLICK = .20, 3.
    LUFT = {"L": [(42, -92, 8, 50), (49, -92, 10, 18), (55, -87, 13, 36), (59, -91, 10, 25)] + Sprung.LUFT["L"][3:],
            "R": [(41, -92, 8, 46), (46, -96, 8, 20), (52, -85, 10, 38), (59, -83, 5, 25)] + Sprung.LUFT["R"][2:]}
    LUFT_BEIN = {"l": [(47, -58, 34), (53, -42, 68), (59, -22.4, 61.5), (60, -16.5, 61.2)] + Sprung.LUFT_BEIN["l"][2:],
                 "r": [(45, -56, 30), (50, -60, 48), (56, -46, 76), (59, -38.5, 71.6), (60, -35.9, 72.4)] + Sprung.LUFT_BEIN["r"][2:]}

    def _koerper(self):
        super()._koerper()
        for t in range(1, 48):              # der Blick bleibt ruhig auf dem Jaeger, was auch immer der Rumpf tut
            n = self.mod.rahmen(self.w[t])[1][2, :3]
            self.w[t, AT["HeadPitch"]] += (self.BLICK - np.degrees(np.arctan2(n[1], n[2]))) * glatt(t / 12) * (1 - glatt((t - 40) / 8))

    def _x(self, g, t, z, start):
        erst = super()._x(g, t, z, start)
        if g not in ARME or t > AB:
            return erst
        bis = next(b for a, b, _ in self.AUFLAGEN[g] if a == t)
        s = 1 if g == "R" else -1

        def rutscht(x):
            ort, v, p, tief = self._welt([x, z], t), start, [], 0.
            for u in range(t, bis + 1):
                v, _ = self._setze(u, g, self._lokal(ort, u), 0., v)
                p.append(self._welt(self.stelle(self.w[u], g)[0], u))
                tief = max(tief, -self.mod.rahmen(self.w[u])[ARME[g][1]][3, 1] + .03)      # der Ellbogen bleibt ueber dem Boden
            return np.linalg.norm(np.diff(p, axis=0), axis=1).max() + 5 * tief

        return min([erst] + [s * q for q in np.arange(.18, .47, .04)], key=rutscht)


class Kauern(_Neu):
    """A: ein letzter langer Schritt, Haende fest, Fuesse unter den Koerper, Becken nach hinten unten, gespannt halten, Abstoss aus den Hinterbeinen."""
    NAME = "A"
    ABSTOSS = 30
    M_BIS = 1.6
    AUFLAGEN = {"R": [(0, 6, None), (15, 37, .50)], "L": [(9, 37, .68)], "l": [(1, 9, -.12), (18, 42, .18)], "r": [(13, 41, .22)]}
    HOCH = {"R": .08, "L": .07, "l": .07, "r": .07}
    WIEGEN = ([0, 9, 18, 22], [1, .8, .15, 0])
    SCHLEICH = ([0, 9, 42], [PHI0, 13 / 18, 30 / 18])
    SPREIZ = 8.
    K = _ab60(Sprung.K, {
        "RootLift": [(0, .11), (6, .09), (13, -.01), (20, -.12), (26, -.15), (30, -.165, "")],
        "TorsoPitch": [(0, -15), (8, -17), (16, -17), (24, -13), (31, -14), (37, -6), (42, 2), (47, 3), (54, -7)],
        "HeadPitch": [(0, 13), (8, 16), (16, 18), (24, 15), (31, 16), (37, 9), (42, 2), (47, 1), (54, 12)],
        "Jaw": [(0, -14), (10, -16), (20, -22), (30, -40), (36, -42), (44, -22), (52, -18)],
        "RootYaw": [(0, 0), (20, 0), (42, 0), (56, 0)], "TorsoYaw": [(0, 0), (42, 0), (54, -8)],
        "TorsoRoll": [(0, 0), (42, 0), (54, 5)], "HeadYaw": [(0, 0), (42, 0), (54, -5)], "HeadRoll": [(0, 0), (42, 0)],
    })

    def __init__(self, weit=5.5, treffer=True, mod=None):
        frueher = int(np.ceil(max(weit - 5.5, 0) / .75))      # je weiter, desto schneller ist das Bein gestreckt: dann hebt der Fuss eher ab
        self.AUFLAGEN = dict(self.AUFLAGEN, l=[(1, 9, -.12), (18, 42 - frueher, .18)], r=[(13, 41 - frueher, .22)])
        super().__init__(weit, treffer, mod)
        alt = Sprung(weit, treffer, self.mod)                 # gleicher Weg, gleicher Flug: ab Tick 68 ist es genau die angenommene Landung
        for t in range(60, self.ende + 1):
            self.w[t] = alt.w[t] + (self.w[t] - alt.w[t]) * (1 - glatt((t - 60) / 8))
        self.auflagen = {g: [a for a in self.auflagen[g] if a[0] < 60] + [a for a in alt.auflagen[g] if a[0] >= 60] for g in self.auflagen}

    def _koerper(self):
        super()._koerper()
        for t in range(20, 34):             # gespannt: Das Becken wackelt klein, Brust und Kopf bleiben stehen
            s = np.sin((t - 20) * 2 * np.pi / 7) * np.sin((t - 20) * np.pi / 14)
            self.w[t, AT["RootYaw"]] += 3.5 * s
            self.w[t, AT["TorsoYaw"]] -= 3.5 * s

    def _tempo(self, m, vf):
        return [(0, V_LAUF), (7, .75 * V_LAUF + .25 * m), (13, .62 * m), (20, .10 * V_LAUF), (25, -.012 * V_LAUF), (29, .01 * V_LAUF), (34, .50 * vf), (38, .86 * vf), (42, vf, "k"), (43, vf)]


class Galopp(_Neu):
    """B: zwei grosse, tiefer werdende Laufschritte, beide Hinterfuesse fast gleichzeitig unter den Koerper, Abstoss."""
    NAME = "B"
    WEG = ([4, 5.5, 7], [2.05, 2.75, 3.15])
    ABSTOSS = 33
    M_BIS = 2.
    AUFLAGEN = {"R": [(0, 6, None), (15, 22, .74), (28, 34, .60)], "L": [(7, 14, .78), (25, 32, .68)],
                "l": [(1, 8, -.10), (17, 24, .02), (32, 43, .16)], "r": [(10, 17, -.04), (30, 42, .20)]}
    HOCH = {"R": .08, "L": .08, "l": .08, "r": .08}
    WIEGEN = ([0, 20, 30], [1, .8, 0])
    SCHLEICH = ([0, 15, 28, 42], [PHI0, 21 / 18, 37 / 18, 50 / 18])
    K = _ab60(Sprung.K, {
        "RootLift": [(0, .11), (8, .07), (18, .0), (27, -.07), (33, -.13, "")],
        "TorsoPitch": [(0, -15), (10, -14), (20, -17), (28, -17), (34, -8), (42, 8), (47, 7), (54, -7)],
        "HeadPitch": [(0, 13), (10, 13), (20, 17), (28, 18), (34, 11), (42, -4), (47, -4), (54, 12)],
        "Jaw": [(0, -14), (10, -24), (24, -36), (36, -42), (44, -22), (52, -18)],
        "RootYaw": [(0, 0), (42, 0), (56, 0)], "TorsoYaw": [(0, 0), (42, 0), (54, -8)],
        "TorsoRoll": [(0, 0), (42, 0), (54, 5)], "HeadYaw": [(0, 0), (42, 0), (54, -5)], "HeadRoll": [(0, 0), (42, 0)],
    })

    def __init__(self, weit=5.5, treffer=True, mod=None):
        z = np.interp(weit, [4, 5.5, 7], [-.04, .14, .18])     # je kuerzer der Abstoss, desto weiter hinten setzen die Fuesse auf: sonst ist das Bein beim Absprung noch krumm
        self.AUFLAGEN = dict(self.AUFLAGEN, l=self.AUFLAGEN["l"][:2] + [(32, 42, z)], r=self.AUFLAGEN["r"][:1] + [(30, 41, z + .05)])
        super().__init__(weit, treffer, mod)

    def _tempo(self, m, vf):
        return [(0, V_LAUF), (8, .6 * V_LAUF + .4 * m), (18, m), (29, .92 * m), (34, .9 * m), (39, .62 * vf + .38 * m), (42, vf, "k"), (43, vf)]


FASSUNGEN = {"A": Kauern, "B": Galopp}
