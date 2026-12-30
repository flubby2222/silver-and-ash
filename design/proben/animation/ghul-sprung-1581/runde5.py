"""Runde 5 (#1581): Sprung aus dem Lauf in den Lauf. Urteil zu Runde 4 B: "besser, aber immernoch unnatuerlich. was wenn er so landet, dass er direkt
weiter laufen kann". Vor Tick 0 und nach dem letzten Tick laeuft die echte Bewegung des Spiels (lauf.py liest GhoulCrawlTable.cs).

Anlauf: Der Takt der Schritte bleibt der des Laufs, die Schritte werden kuerzer und tiefer; aus dem letzten springt er ab. Er zielt neben den Jaeger, streift
ihn mit Schulter und Klaue und setzt im Laufzyklus auf: Hand, Fuss gegenueber, andere Hand, anderer Fuss. Jede Hand und jeder Fuss bleibt beim Tragen auf
seiner Stelle der Welt. Koerperwerte gehen als gedaempfte Feder mit dem Schwung des Sprungs in den Lauf ueber, darum gibt es keinen Knick.
Laengen in Ghul-Metern (mal 1,3 = Meter im Spiel). Der Jaeger steht an der Seite von -x (Arm L)."""
import numpy as np

from figur import ARME, AT, BEINE, GROESSE, Modell, _hand, _loese, bein, spur
from lauf import TEMPO, lauf

AB, AN = 42, 70
PHI0, PHI_AN = 4 / 18, 4 / 18          # Phase des Laufs beim Beginn der Ansage und beim Aufsetzen der ersten Hand (R)
V_LAUF = TEMPO / GROESSE
SCHRITT = 1.425                        # so weit traegt eine Runde des Laufs den Koerper, wenn die Hand wirklich liegen bleibt
SEITE = .84 / GROESSE                  # so weit laeuft die Mitte am Jaeger vorbei
KOERPER = ["TorsoPitch", "HeadPitch", "Jaw", "RootLift", "RootYaw", "TorsoYaw", "TorsoRoll", "HeadYaw", "HeadRoll"]
# Traegt im Lauf (Phase in Achtzehnteln): R 3-9, l 5-12, L 12-18, r 14-21
TRAEGT = {"R": (3, 9), "l": (5, 12), "L": (12, 18), "r": (14, 21)}


QUER = np.array([.25, 1, 1])


def glatt(u):
    u = np.clip(u, 0, 1)
    return u * u * (3 - 2 * u)


class Sprung:
    # Auflagen vor dem Absprung: (von, bis, Stelle vor der Mitte beim Aufsetzen; None = wo der Lauf sie hingesetzt hat)
    AUFLAGEN = {"R": [(0, 6, None), (15, 27, .16), (31, 39, .10)], "L": [(8, 20, .20), (24, 36, .14)],
                "l": [(1, 12, -.12), (17, 29, -.20), (33, 43, -.16)], "r": [(9, 21, -.18), (26, 41, -.22)]}
    SPREIZ = 3.
    HOCH = {"R": .07, "L": .07, "l": .06, "r": .06}
    # Arme in der Luft: (Tick, Oberarm, Spreizung, Unterarm)
    LUFT = {"L": [(42, -88, 4, 30), (50, -88, 2, 20), (59, -92, 10, 24), (63, -88, 40, 40), (66, -52, 52, 62), (69, -74, 26, 76), (73, -82, 6, 90)],
            "R": [(44, -88, 4, 28), (52, -86, 2, 18), (62, -80, 6, 30), (66, -40, 8, 55)]}
    LUFT_BEIN = {"l": [(47, -52, 40), (55, -40, 62), (63, 0, 60), (68, 22, 30)], "r": [(46, -48, 44), (54, -46, 66), (64, -24, 74), (71, 14, 60), (75, 30, 34)]}
    AUF = {"R": .65, "L": .80, "l": -.10, "r": -.12}      # Stelle vor der Mitte beim ersten Aufsetzen nach dem Sprung
    K = {
        "RootLift": [(0, .11), (8, .04), (16, .02), (24, .0), (33, -.025, "")],
        "TorsoPitch": [(0, -15), (8, -14), (18, -12), (28, -13), (34, -11), (38, 1), (42, 6), (50, -8), (60, -20), (70, -26)],
        "HeadPitch": [(0, 13), (8, 14), (18, 14), (30, 12), (36, 8), (42, -2), (52, 6), (60, 22), (65, 27), (70, 16)],
        "Jaw": [(0, -14), (8, -20), (20, -30), (34, -36), (42, -24), (52, -18), (61, -44), (66, -46), (70, -18)],
        "RootYaw": [(0, 0), (42, 0), (56, 0), (64, -6), (70, -4)], "TorsoYaw": [(0, 0), (42, 0), (54, -8), (62, -14), (66, -10), (70, 4)],
        "TorsoRoll": [(0, 0), (42, 0), (54, 5), (64, 10), (70, 2)],
        "HeadYaw": [(0, 0), (42, 0), (54, -5), (61, -20), (66, -32), (70, -26)], "HeadRoll": [(0, 0), (20, 0), (34, 0), (42, 0), (60, 6), (70, 0)],
    }
    BOGEN, H_AB, H_AN = .27, .13, .15       # Bogen der Mitte im Flug, Hoehe beim Absprung und beim Aufsetzen
    AUSLAUF = 24
    # Stellschrauben, die Runde 6 anders setzt: Weg der Ansage (Meter bei 4 und 7 m), Tick des Abstosses, wie stark der Koerper mit den Schritten wiegt
    WEG, ABSTOSS, WIEGEN = ([4, 7], [1.75, 2.40]), 33, ([0, 12, 30, 38], [1, .8, .75, 0])
    SCHLEICH = ([0, 8, 16, 25, 32, 42], [PHI0, 12 / 18, 21 / 18, 30 / 18, 39 / 18, 48 / 18])
    EINZUG = 60            # ab hier zieht er die Beine unter den Koerper

    def __init__(self, weit=5.5, treffer=True, mod=None):
        self.weit, self.treffer = weit, treffer
        self.mod = mod or Modell()
        self.mod.arm_von, self.mod.arm_bis = np.array([-180., -25., -33.]), np.array([140., 62., 125.])
        self.ende = AN + self.AUSLAUF
        self._weg()
        self._takt()
        self._koerper()
        self._glieder()

    # -- Weg der Mitte in der Welt: z in Sprungrichtung, x quer; Tick 0 bis ende
    def _weg(self):
        d = self.weit / GROESSE
        anlauf = np.interp(self.weit, *self.WEG) / GROESSE
        self.jaeger = np.array([-SEITE, np.sqrt(d * d - SEITE ** 2)])
        self.v_flug = vf = (self.jaeger[1] - anlauf) / (AN - AB)

        def tempo(m):
            k = self._tempo(m, vf)
            return np.array([spur(k, t) for t in range(AB + 1)])

        a, b = 0., self.M_BIS * V_LAUF
        for _ in range(50):
            m = (a + b) / 2
            a, b = (m, b) if tempo(m)[1:].sum() < anlauf else (a, m)
        self.v_ansage = m
        v = list(tempo(m)) + [vf] * (AN - AB)
        for t in range(AN + 1, self.ende + 1):
            v.append(V_LAUF + (vf - V_LAUF) * (1 + .22 * (t - AN)) * np.exp(-.22 * (t - AN)) * (1 - glatt((t - self.ende + 5) / 5)))
        v = np.array(v)
        if self.treffer:                    # der Stoss nimmt ihm kurz Schwung
            t = np.arange(len(v)) - 66
            v = np.where(t > 0, v * (1 - .32 * (t / 5) ** 2 * np.exp(2 - 2 * t / 5)), v)
            self.v_stoss = v[60:90].min()
        self.v = v
        # Er laeuft auf den Jaeger zu und dreht waehrend der ersten Schritte auf die Linie an ihm vorbei
        x0 = 0.
        for _ in range(20):
            b0 = np.arctan2(self.jaeger[0] - x0, self.jaeger[1])
            self.kurs = b0 * (1 - glatt(np.arange(len(v)) / 22))
            dx, dz = v * np.sin(self.kurs), v * np.cos(self.kurs)
            dx[0] = dz[0] = 0
            x0 = -dx.sum()
        self.ort = np.stack([x0 + np.cumsum(dx), np.cumsum(dz)], 1)

    M_BIS = 1.

    def _tempo(self, m, vf):
        """Tempo der Mitte in der Ansage; m wird so gesucht, dass der Weg stimmt."""
        return [(0, V_LAUF), (5, .80 * V_LAUF + .2 * m), (13, m * 1.15), (22, m), (32, m * .9), (37, .45 * vf + .3 * m), (42, vf, "k"), (43, vf)]

    def _takt(self):
        """Phase des Laufs nach dem Aufsetzen, so schnell, dass die Hand liegen bleibt; langsamer als im Spiel nie."""
        p = [PHI_AN]
        for t in range(AN + 1, self.ende + 1):
            p.append(p[-1] + max(self.v[t] / SCHRITT, 1 / 18))
        # vor AN rueckwaerts
        vor = [PHI_AN - (AN - t) * max(self.v_flug / SCHRITT, 1 / 18) for t in range(AN)]
        self.phase = np.array(vor + p)
        self.schleich = np.interp(np.arange(AB + 1), *self.SCHLEICH)

    def _koerper(self):
        n = self.ende + 1
        mitte = np.mean([lauf(i / 18) for i in range(18)], 0)
        soll = np.zeros((AN + 1, 20))
        for name, k in self.K.items():
            i = AT[name]
            for t in range(AN + 1):
                soll[t, i] = spur(k, t)
        # Hoehe: Abstoss mit dem Tempo, mit dem der Bogen beginnt
        i, T = AT["RootLift"], AN - AB
        v0 = (4 * self.BOGEN + self.H_AN - self.H_AB) / T
        tief, t0 = spur(self.K["RootLift"], self.ABSTOSS), self.ABSTOSS
        for t in range(t0, AN + 1):
            if t <= AB:
                u, h = (t - t0) / (AB - t0), AB - t0
                soll[t, i] = (2 * u**3 - 3 * u**2 + 1) * tief + (-2 * u**3 + 3 * u**2) * self.H_AB + (u**3 - u**2) * h * v0
            else:
                u = (t - AB) / T
                soll[t, i] = self.H_AB * (1 - u) + self.H_AN * u + 4 * self.BOGEN * u * (1 - u)
        # Im Anlauf schwingt der Koerper weiter mit den Schritten, schwaecher
        for t in range(AB + 1):
            wiegen = (lauf(self.schleich[t]) - mitte) * np.interp(t, *self.WIEGEN)
            wiegen[[AT[k] for k in ("RootYaw", "TorsoYaw", "TorsoRoll")]] *= np.interp(t, [0, 8], [1, .7])   # ganz reicht der gefaltete Arm nicht mit
            soll[t] += wiegen
        w = np.zeros((n, 20))
        idx = [AT[k] for k in KOERPER]
        ab0, ab1 = lauf(PHI0) - soll[0], (lauf(PHI0) - lauf(PHI0 - 1 / 18)) - (soll[1] - soll[0])
        for t in range(AN + 1):
            w[t] = soll[t] + self._feder(ab0, ab1, t, .34, 1.) * (1 - glatt((t - 14) / 8))
        if self.treffer:
            self._stoss(w)
        y0 = w[AN] - lauf(self.phase[AN])
        y1 = (w[AN] - w[AN - 1]) - (lauf(self.phase[AN + 1]) - lauf(self.phase[AN]))
        for t in range(AN + 1, n):
            u = t - AN
            rest = self._feder(y0, y1, u, .30, .85)
            rest[i] = self._feder(y0, y1, u, .34, .62)[i]
            w[t] = lauf(self.phase[t]) + rest * (1 - glatt((u - self.AUSLAUF + 8) / 8))
        frei = [k for k in range(20) if k not in idx]
        w[:, frei] = 0
        self.w = w

    @staticmethod
    def _feder(x0, v0, t, om, ze):
        """Gedaempfte Feder: von der Abweichung x0 mit Tempo v0 zurueck auf null."""
        if ze >= 1:
            return (x0 + (v0 + om * x0) * t) * np.exp(-om * t)
        wd = om * np.sqrt(1 - ze * ze)
        return np.exp(-ze * om * t) * (x0 * np.cos(wd * t) + (v0 + ze * om * x0) / wd * np.sin(wd * t))

    def _stoss(self, w):
        """Schulter und Kopf laufen am Jaeger auf: Der Oberkoerper wird von ihm weg verdreht und richtet sich im Weiterlaufen wieder."""
        for t in range(65, AN + 1):
            s = glatt((t - 64) / 5)
            for k, x in (("TorsoYaw", 13), ("TorsoRoll", -9), ("HeadYaw", 8), ("HeadRoll", -8), ("RootYaw", 5), ("TorsoPitch", 6)):
                w[t, AT[k]] += x * s

    # -- Glieder
    def _lokal(self, p, t):
        """Punkt der Welt (x, z) in den Raum der Figur bei Tick t."""
        d, k = np.asarray(p) - self.ort[t], self.kurs[t]
        return np.array([d[0] * np.cos(k) - d[1] * np.sin(k), d[0] * np.sin(k) + d[1] * np.cos(k)])

    def _welt(self, p, t):
        k = self.kurs[t]
        return self.ort[t] + np.array([p[0] * np.cos(k) + p[1] * np.sin(k), -p[0] * np.sin(k) + p[1] * np.cos(k)])

    def stelle(self, w, g):
        """Auflagepunkt (x, z) und tiefste Hoehe eines Glieds im Raum der Figur."""
        u, k = (ARME[g][1], self.mod.hand[g]) if g in ARME else (BEINE[g][1], self.mod.zeh[g])
        f = self.mod.rahmen(w)[u]
        return (k @ f[:3, :3] + f[3, :3])[[0, 2]], (self.mod.punkte[u] @ f[:3, 1]).min() + f[3, 1]

    def _setze(self, t, g, ziel, hoehe, start):
        w = self.w[t]
        if g in ARME:
            frei = _hand(self.mod, w, g, ziel, hoehe)      # gefaltet steuert der Arm zur Seite kaum: quer darf die Hand etwas nachgeben
            rest = lambda v: frei(v) * QUER
            x = _loese(lambda v: np.concatenate([rest(v), (v - start) / 3e3]), start, self.mod.arm_von, self.mod.arm_bis, start)
            r, self.teil = np.linalg.norm(rest(x)), rest(x)
        else:
            x, r = bein(self.mod, w, g, ziel[1], start, hoehe)
        self._schreib(t, g, x)
        return x, r

    def _schreib(self, t, g, x):
        self.w[t, self._nr(g)] = x

    @staticmethod
    def _nr(g):
        return [AT[n] for n in ARME[g][2:5]] if g in ARME else [AT[n] for n in BEINE[g][2:4]]

    def _glieder(self):
        self.fehler, self.auflagen = [], {g: [] for g in "RLlr"}
        for g in "RLlr":
            nr = self._nr(g)
            start = lauf(PHI0)[nr]
            self._schreib(0, g, start)
            boden0, h0 = self.stelle(lauf(PHI0), g)
            letzte = (0, self._welt(boden0, 0), h0)      # Tick, Stelle der Welt, Hoehe: von hier schwingt das Glied
            fertig = 0
            for von, bis, z in self.AUFLAGEN[g]:
                ort = letzte[1] if z is None else self._welt([self._x(g, von, z, start), z], von)
                h = 0. if z is not None else h0
                for t in range(max(fertig, 1), von):     # Schwung nach vorn, Bogen ueber dem Boden
                    u = (t - letzte[0]) / (von - letzte[0])
                    p = letzte[1] + (ort - letzte[1]) * glatt(u)
                    hoch = letzte[2] * (1 - glatt(u)) + self.HOCH[g] * 4 * u * (1 - u)
                    start, r = self._setze(t, g, self._lokal(p, t), hoch, start)
                for t in range(max(von, 1), bis + 1):
                    start, r = self._setze(t, g, self._lokal(ort, t), h * (1 - glatt((t - von) / 4)), start)
                    if r > .006 and t > von + 5:         # reicht nicht mehr: abheben statt schleifen
                        bis = t - 1
                        break
                    if r > .004:
                        self.fehler.append((g, t, r))
                self.auflagen[g].append((von, bis))
                fertig, letzte = bis + 1, (bis, ort, 0.)
            self._landen(g, fertig, start)

    def _x(self, g, t, z, start):
        """Wo die Hand quer von selbst hinkommt, wenn der Oberarm kaum abgespreizt ist; der Fuss hat keine Wahl."""
        if g not in ARME:
            return 0.
        rest = _hand(self.mod, self.w[t], g, (0, z), 0.)
        x = _loese(lambda v: np.concatenate([rest(v)[1:], (v - [start[0], self.SPREIZ, start[2]]) / [3e3, 60, 3e3]]), start, self.mod.arm_von, self.mod.arm_bis, start)
        w = self.w[t].copy()
        w[self._nr(g)] = x
        s = 1 if g == "R" else -1
        return s * np.clip(s * self.stelle(w, g)[0][0], .16, .36)

    def _landen(self, g, ab, start):
        """Luft, erstes Aufsetzen, Schwung zurueck in den Lauf; danach ist jedes Glied das des Laufs."""
        nr, (a, b) = self._nr(g), TRAEGT[g]
        ph = self.phase * 18
        auf = int(np.ceil(np.interp(a, ph[AN - 12:], np.arange(AN - 12, self.ende + 1))))
        if g == "R":
            auf = AN
        weg = int(np.floor(np.interp(b, ph[AN - 12:], np.arange(AN - 12, self.ende + 1))))
        x = lauf(self.phase[auf])
        lp = self.stelle(x, g)[0]
        ort = self._welt([self._x(g, auf, self.AUF[g], x[nr]), self.AUF[g]], auf)
        s = x[nr].copy()
        for t in range(auf, weg + 1):
            s, r = self._setze(t, g, self._lokal(ort, t), 0., s)
            if r > .006 and t > auf + 3:
                weg = t - 1
                break
            if r > .004:
                self.fehler.append((g, t, r))
        self.auflagen[g].append((auf, weg))
        self._luft(g, ab, auf, nr)
        if g in BEINE:                      # der Fuss schwingt auf einem Bogen ueber dem Boden unter den Koerper
            z0, h0 = self.stelle(self.w[self.EINZUG], g)
            z1, h1 = self.stelle(self.w[self.EINZUG - 1], g)
            s, n = self.w[self.EINZUG, nr].copy(), auf - self.EINZUG
            for t in range(self.EINZUG + 1, auf):
                u = (t - self.EINZUG) / n
                a, b2 = 2 * u**3 - 3 * u**2 + 1, (u**3 - 2 * u**2 + u) * n
                z = z0[1] * a + self.AUF[g] * (1 - a) + (z0[1] - z1[1]) * b2 - self.v[auf] * .6 * (u**3 - u**2) * n * 0
                h = h0 * a + (h0 - h1) * b2 + .05 * 4 * u * (1 - u)
                s, _ = self._setze(t, g, np.array([0., z]), max(h, .03 * min(1, (auf - t) / 2)), s)
        if g == "L" and self.treffer:
            self._anlegen(nr, auf)
        if g == "L":                        # die Hand greift auf einem flachen Bogen vor, nicht durch den Boden
            t0 = 72
            p0, h0 = self.stelle(self.w[t0], g)
            p1, h1 = self.stelle(self.w[t0 - 1], g)
            ziel, s, n = self._lokal(ort, auf), self.w[t0, nr].copy(), auf - t0
            for t in range(t0 + 1, auf):
                u = (t - t0) / n
                a, b2 = 2 * u**3 - 3 * u**2 + 1, (u**3 - 2 * u**2 + u) * n
                h = h0 * a + (h0 - h1) * b2 + .04 * 4 * u * (1 - u)
                s, _ = self._setze(t, g, p0 * a + ziel * (1 - a) + (p0 - p1) * b2, max(h, .02), s)
        # Schwung: Abweichung vom Lauf klingt aus, bis der Lauf das Glied wieder aufsetzt
        naechst = int(np.ceil(np.interp(a + 18, ph, np.arange(len(ph))))) if ph[-1] > a + 18 else self.ende
        naechst = min(naechst, self.ende)
        d0 = self.w[weg, nr] - lauf(self.phase[weg])[nr]
        d1 = self.w[weg, nr] - self.w[weg - 1, nr] - (lauf(self.phase[weg])[nr] - lauf(self.phase[weg - 1])[nr])
        for t in range(weg + 1, self.ende + 1):
            n = max(naechst - weg, 1)
            u = min((t - weg) / n, 1)
            h = 2 * u**3 - 3 * u**2 + 1, (u**3 - 2 * u**2 + u) * n
            self.w[t, nr] = lauf(self.phase[t])[nr] + d0 * h[0] + d1 * h[1]

    def _anlegen(self, nr, auf):
        """Treffer: Die Klaue faehrt nicht durch den Jaeger, der Arm legt sich an ihn an und streift an ihm entlang."""
        def tief(t, s):
            w = self.w[t].copy()
            w[nr] = self.w[t, nr] * (1 - s) + np.array([-84., -4., 96.]) * s
            p = np.concatenate([self.mod.ecken(w)[i] for i in ARME["L"][:2]])
            c, k = np.cos(self.kurs[t]), np.sin(self.kurs[t])
            q = np.stack([self.ort[t, 0] + p[:, 0] * c + p[:, 2] * k, self.ort[t, 1] - p[:, 0] * k + p[:, 2] * c], 1) - self.jaeger
            return .35 - np.linalg.norm(q, axis=1).min() * GROESSE
        T = np.arange(58, auf)
        noetig = np.array([next((s for s in np.linspace(0, 1, 21) if tief(t, s) < .03), 1.) for t in T])
        # weich: jedes Mass wirkt auf die Nachbarn mit, nie weniger als noetig
        weich = np.array([max(noetig[j] * (1 - glatt(abs(i - j) / 5)) for j in range(len(T))) for i in range(len(T))])
        for t, s in zip(T, weich):
            self.w[t, nr] = self.w[t, nr] * (1 - s) + np.array([-84., -4., 96.]) * s

    def _luft(self, g, ab, auf, nr):
        keys = self.LUFT.get(g) or self.LUFT_BEIN[g]
        x = [ab - 2, ab - 1] + [k[0] for k in keys if ab < k[0] < auf] + [auf, auf + 1]
        y = [self.w[ab - 2, nr], self.w[ab - 1, nr]] + [np.array(k[1:], float) for k in keys if ab < k[0] < auf] + [self.w[auf, nr], self.w[auf + 1, nr]]
        x, y = np.array(x, float), np.array(y)
        m = np.zeros_like(y)
        for i in range(1, len(x) - 1):       # monoton: kein Ueberschwingen zwischen den Schluesseln
            h0, h1 = x[i] - x[i - 1], x[i + 1] - x[i]
            s0, s1 = (y[i] - y[i - 1]) / h0, (y[i + 1] - y[i]) / h1
            gleich = s0 * s1 > 0
            m[i] = np.where(gleich, 3 * (h0 + h1) / np.where(gleich, (2 * h1 + h0) / np.where(gleich, s0, 1) + (h1 + 2 * h0) / np.where(gleich, s1, 1), 1), 0)
        m[1], m[-2] = y[1] - y[0], y[-1] - y[-2]
        for t in range(ab, auf):
            i = np.searchsorted(x, t, "right") - 1
            h = x[i + 1] - x[i]
            u = (t - x[i]) / h
            self.w[t, nr] = (2 * u**3 - 3 * u**2 + 1) * y[i] + (u**3 - 2 * u**2 + u) * h * m[i] + (-2 * u**3 + 3 * u**2) * y[i + 1] + (u**3 - u**2) * h * m[i + 1]

    def haltung(self, t):
        """Haltung, Ort (x, z) und Kurs auch vor Tick 0 und nach dem Ende: dort der Lauf des Spiels geradeaus."""
        if t < 0:
            k = self.kurs[0]
            return lauf(PHI0 + t / 18), self.ort[0] + t * V_LAUF * np.array([np.sin(k), np.cos(k)]), k
        if t > self.ende:
            u = t - self.ende
            return lauf(self.phase[-1] + u / 18), self.ort[-1] + [0, u * V_LAUF], 0.
        return self.w[t], self.ort[t], self.kurs[t]
