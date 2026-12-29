"""Aus den Schluesselbildern je Tick eine Haltung (20 Werte), den Weg und die Flughoehe rechnen. Alles in Ghul-Metern."""
import numpy as np

from fassungen import FASSUNGEN
from figur import ARME, AT, BEINE, Modell, arm, bein, spur

SCHRITT = .10   # so hoch hebt ein Schritt die Hand oder den Fuss


class Bewegung:
    """weit: Strecke im Flug (Ghul-Meter), nur fuer den Weg im Bild; die Haltungen haengen nicht daran."""

    def __init__(self, fassung, ende, weit=3.0, mod=None):
        self.f, self.ende, self.weit = FASSUNGEN[fassung], FASSUNGEN[fassung]["enden"][ende], weit
        self.mod = mod or Modell()
        self.ab, self.an = self.f["ab"], self.f["an"]
        self.dauer = self.an + self.ende["dauer"]
        self.vor = spur(self.f["weg"], self.ab)
        self.fehler = {}
        self.haltungen = self._haltungen()

    def weg(self, t):
        if t <= self.ab:
            return spur(self.f["weg"], t)
        if t < self.an:
            return self.vor + self.weit * (t - self.ab) / (self.an - self.ab)
        return self.vor + self.weit + spur(self.ende["weg"], t)

    def hoehe(self, t):
        u = (t - self.ab) / (self.an - self.ab)
        return 4 * self.f["bogen"] * u * (1 - u) if 0 < u < 1 else 0.0

    def _koerper(self, t):
        q = self.f["ansage"] if t <= self.ab else self.f["flug"] if t <= self.an else self.ende["koerper"]
        w = np.zeros(20)
        for n, s in q.items():
            w[AT[n]] = spur(s, t)
        return w

    def _glied(self, g):
        vor, nach = self.f["glieder"][g], self.ende["glieder"][g]
        return sorted(vor["auflage"] + nach["auflage"]), sorted(vor["frei"] + nach["frei"])

    def _ziel(self, stelle, t):
        null = self.vor + self.weit if stelle[2] == "nach" else 0
        laengs = stelle[-1] + null - self.weg(t)
        return (stelle[3], laengs) if len(stelle) == 5 else (laengs,)

    def _rechne(self, g, w, ziel, hoehe, start, frisch=False):
        return arm(self.mod, w, g, ziel, start, hoehe, frisch) if g in ARME else bein(self.mod, w, g, ziel[0], start, hoehe, frisch)

    def _haltungen(self):
        n = self.dauer + 1
        k = [self._koerper(t) for t in range(n)]
        for g in "LRlr":
            auflagen, frei = self._glied(g)
            spalten = [AT[x] for x in ((ARME[g][2], ARME[g][3], ARME[g][4]) if g in ARME else BEINE[g][2:4])]
            winkel, null = [None] * n, np.zeros(len(spalten))
            fehler = {}
            start = null
            for a in auflagen:
                for t in range(a[0], min(a[1], n - 1) + 1):
                    x, r = self._rechne(g, k[t], self._ziel(a, t), 0.0, start if t > a[0] else null, t == a[0])
                    winkel[t], fehler[t], start = x, r, x
            for a, b in zip(auflagen, auflagen[1:]):
                dazwischen = [f for f in frei if a[1] < f[0] < b[0]]
                if not dazwischen and b[0] - a[1] > 1:
                    # Ein Schritt: in der Mitte ist die Hand oder der Fuss oben, dazwischen laufen die Winkel glatt.
                    t = (a[1] + b[0]) // 2
                    mitte = (np.array(self._ziel(a, t)) + np.array(self._ziel(b, t))) / 2
                    x, _ = self._rechne(g, k[t], tuple(mitte), SCHRITT, (winkel[a[1]] + winkel[b[0]]) / 2)
                    dazwischen = [(t, *x)]
                for s in range(len(spalten)):
                    s1 = [(a[1], winkel[a[1]][s], "k")] + [(f[0], f[1 + s]) for f in dazwischen] + [(b[0], winkel[b[0]][s], "k")]
                    for t in range(a[1] + 1, b[0]):
                        if winkel[t] is None:
                            winkel[t] = np.zeros(len(spalten))
                        winkel[t][s] = spur(s1, t)
            for t in range(n):
                k[t][spalten] = winkel[t] if winkel[t] is not None else 0
            self.fehler[g] = fehler
        return k

    def ecken(self, t):
        """Alle Ecken je Teil in Ghul-Metern im Raum: laengs = z, Start bei 0."""
        v = np.array([0, self.hoehe(t), self.weg(t)])
        return [e + v for e in self.mod.ecken(self.haltungen[t])]
