"""Bewegungsprobe Taumeln (Issue #1089): Ghul und Armbrust-Skelett, Fassung A und B. Nichts davon ist Spielcode.

Start mit dem Python von Blender (bringt numpy mit), ffmpeg muss im Pfad sein:
  <Blender>/5.3/python/bin/python.exe taumeln.py --modus messung|blatt|filme|alles|bild [--aus ergebnis]
  --modus bild --fassung a --szene treffer|konter|stun --n 15 --tick 5 --sicht spieler|seite|fern   (ein Einzelbild)

Grundgedanke: Die Fuesse und Haende werden nicht mit Winkeln gefuehrt, sondern mit Auflagepunkten. Ein Punkt, der
traegt, steht still; soll er woandershin, hebt er ab. Die Gelenke dazu rechnet eine kleine IK je Tick (Schulter und
Huefte: Heben und Abspreizen, Ellbogen und Knie: ein Scharnier, Beugerichtung wie in Ruhe, Art-Bible-Regel 34).

Zeit: 60 Ticks je Sekunde. Tick 0 ist der Tick des Treffers. Ein Taumeln dauert N Ticks, bei Tick N steht wieder genau
die Haltung, mit der es begann (bzw. beim Konter die Ruhehaltung). N ist frei (Mensch, #1086: anpassbar).
"""
import argparse
import math
import os
import re
import subprocess

import numpy as np

import bild as Z

HIER = os.path.dirname(os.path.abspath(__file__))
ap = argparse.ArgumentParser()
ap.add_argument("--modus", default="messung")
ap.add_argument("--aus", default=os.path.join(HIER, "ergebnis"))
ap.add_argument("--fassung", default="a")
ap.add_argument("--szene", default="treffer")
ap.add_argument("--n", type=int, default=15)
ap.add_argument("--tick", type=int, default=5)
ap.add_argument("--sicht", default="spieler")
ARG = ap.parse_args()
AUS = os.path.abspath(ARG.aus)
os.makedirs(AUS, exist_ok=True)

N_KURZ, N_MITTE, N_LANG = 12, 15, 18          # 0,2 s / 0,25 s / 0,3 s (trefferzustaende.md)
SCHUB_TICKS, SCHUB_WEG = 15, 3.0              # Konter: Rueckstoss wie club.knockbackTime, Weg aus #1087
BODEN = 0.0

# ------------------------------------------------------------------------------------------------ Matrizen
def tr(v):
    m = np.eye(4)
    m[:3, 3] = v
    return m


def rx(d):
    c, s = math.cos(math.radians(d)), math.sin(math.radians(d))
    return np.array([[1, 0, 0, 0], [0, c, -s, 0], [0, s, c, 0], [0, 0, 0, 1]], float)


def ry(d):
    c, s = math.cos(math.radians(d)), math.sin(math.radians(d))
    return np.array([[c, 0, s, 0], [0, 1, 0, 0], [-s, 0, c, 0], [0, 0, 0, 1]], float)


def rz(d):
    c, s = math.cos(math.radians(d)), math.sin(math.radians(d))
    return np.array([[c, -s, 0, 0], [s, c, 0, 0], [0, 0, 1, 0], [0, 0, 0, 1]], float)


def um(punkt, drehung):
    return tr(punkt) @ drehung @ tr(-np.asarray(punkt, float))


def mal(m, p):
    return p @ m[:3, :3].T + m[:3, 3]


def weich(x):
    x = min(max(x, 0.0), 1.0)
    return x * x * (3 - 2 * x)


def mische(a, b, w):
    return a + (b - a) * w


# ------------------------------------------------------------------------------------------------ Ghul
GHUL, GHUL_TEX = Z.glb_lesen(os.path.join(Z.ROOT, "assets", "models", "ghoul.glb"))
ELTERN = {"torso": None, "head": "torso", "jaw": "head", "upper_arm_nx": "torso", "forearm_nx": "upper_arm_nx",
          "upper_arm_px": "torso", "forearm_px": "upper_arm_px", "thigh_nx": None, "shin_nx": "thigh_nx",
          "thigh_px": None, "shin_px": "thigh_px"}
PIVOT = {n: GHUL[n][0] for n in ELTERN}
_cs = open(os.path.join(Z.ROOT, "src", "SilverAndAsh.Core", "Presentation", "GhoulCrawlTable.cs"), encoding="utf-8").read()
TAB = {m[0]: np.array([float(x.strip().rstrip("f")) for x in m[1].split(",")])
       for m in re.findall(r"float\[\] (\w+) = \[([^\]]+)\];", _cs)}
ANZAHL = len(TAB["TorsoPitch"])


def _punkte(name):
    zeile = re.search(name + r" = \[(.*?)\];", _cs).group(1)
    return [np.array([float(x.strip().rstrip("f")) for x in m.split(",")]) for m in re.findall(r"new\(([^)]*)\)", zeile)]


# Gliedmasse: (oben, unten, Auflagepunkt im Raum des unteren Teils)
GLIEDER = {"hand_nx": ("upper_arm_nx", "forearm_nx", _punkte("HandContact")[0]),
           "hand_px": ("upper_arm_px", "forearm_px", _punkte("HandContact")[1]),
           "fuss_nx": ("thigh_nx", "shin_nx", _punkte("ToeContact")[0]),
           "fuss_px": ("thigh_px", "shin_px", _punkte("ToeContact")[1])}
BEUGE_GRENZE = {"hand": (-30.0, 110.0), "fuss": (-60.0, 98.0)}   # darueber hinaus kippt Ellbogen bzw. Knie um
KRALLE = -0.012                                 # so tief duerfen Krallen stehen (Ruhehaltung im Spiel: -2,0 cm)
REICHWEITE = (0.60, 0.83)                       # Schulter bis Auflagepunkt: enger ueberstreckt bzw. verknotet der Arm


def zustand_leer():
    z = {"lift": 0.0, "gier": 0.0, "d": np.zeros(3), "dr": np.zeros(3), "torso": np.zeros(3), "kopf": np.zeros(3), "kiefer": -12.0}
    for g in GLIEDER:
        z[g] = np.zeros(4)                       # (Heben, Abspreizen, Beugen, Schwenken); GhoulPose kennt nur 1 und 3
    return z


def kriech(phase):
    """GhoulPose bei voller Fahrt; phase in Stuetzstellen (0..18)."""
    i = int(math.floor(phase)) % ANZAHL
    w = phase - math.floor(phase)

    def t(n):
        return mische(TAB[n][i], TAB[n][(i + 1) % ANZAHL], w)

    z = zustand_leer()
    z["lift"], z["gier"] = t("RootLift"), t("RootYaw")
    z["torso"] = np.array([t("TorsoPitch"), t("TorsoYaw"), t("TorsoRoll")])
    z["kopf"] = np.array([t("HeadPitch"), t("HeadYaw"), t("HeadRoll")])
    z["kiefer"] = t("Jaw")
    z["hand_nx"] = np.array([t("UpperArmLeft"), 0, t("ForearmLeft"), 0])
    z["hand_px"] = np.array([t("UpperArmRight"), 0, t("ForearmRight"), 0])
    z["fuss_nx"] = np.array([t("ThighLeft"), 0, t("ShinLeft"), 0])
    z["fuss_px"] = np.array([t("ThighRight"), 0, t("ShinRight"), 0])
    return z


def ruhe():
    return zustand_leer()


def ausholen(w):
    """GhoulPose: Ruhe -> Ausholen (WindUp = w)."""
    z = zustand_leer()
    z["torso"] = np.array([34.0 * w, 0, 0])
    z["kopf"] = np.array([-24.0 * w, 0, 0])
    z["kiefer"] = mische(-12.0, -38.0, w)
    z["hand_nx"] = np.array([128.0 * w, 0, -20.0 * w, 0])
    z["hand_px"] = np.array([120.0 * w, 0, -25.0 * w, 0])
    return z


HUEFTE = np.array([0.0, 0.44, -0.22])


def wurzel(z):
    d = tr(z["d"]) @ um(HUEFTE, ry(z["dr"][1]) @ rz(z["dr"][2]) @ rx(-z["dr"][0]))
    return d @ tr([0, z["lift"], 0]) @ ry(z["gier"])


def rumpf(z):
    f = {"torso": wurzel(z) @ tr(PIVOT["torso"]) @ rx(-z["torso"][0]) @ ry(z["torso"][1]) @ rz(z["torso"][2])}
    f["head"] = f["torso"] @ tr(PIVOT["head"] - PIVOT["torso"]) @ rx(-z["kopf"][0]) @ ry(z["kopf"][1]) @ rz(z["kopf"][2])
    f["jaw"] = f["head"] @ tr(PIVOT["jaw"] - PIVOT["head"]) @ rx(-z["kiefer"])
    return f


def glied_rahmen(basis, oben, unten, q):
    eltern = ELTERN[oben]
    versatz = PIVOT[oben] - (PIVOT[eltern] if eltern else 0)
    a = basis @ tr(versatz) @ ry(q[3]) @ rx(-q[0]) @ rz(q[1])
    b = a @ tr(PIVOT[unten] - PIVOT[oben]) @ rx(-q[2])
    return a, b


def rahmen(z):
    f = rumpf(z)
    w = wurzel(z)
    for g, (oben, unten, _) in GLIEDER.items():
        f[oben], f[unten] = glied_rahmen(f["torso"] if ELTERN[oben] else w, oben, unten, z[g])
    return f


def spitze(z, g):
    oben, unten, kontakt = GLIEDER[g]
    basis = rumpf(z)["torso"] if ELTERN[oben] else wurzel(z)
    return mal(glied_rahmen(basis, oben, unten, z[g])[1], kontakt)


def ik(z, g, ziel, start):
    """Wie _ik; bleibt ein Rest, wird von anderen Startwerten aus gesucht (nur dann, damit die Loesung stetig bleibt)."""
    q, rest = _ik(z, g, ziel, start)
    for s0 in ((30, 0, 20, 0), (0, 25, 45, 0), (0, -25, 45, 0), (60, 0, 0, 0), (20, 0, 60, 30), (20, 0, 60, -30)):
        if rest < 0.008:
            break
        q2, r2 = _ik(z, g, ziel, np.array(s0, float))
        if r2 < rest - 0.004:
            q, rest = q2, r2
    return q


def _ik(z, g, ziel, start):
    """Winkel, mit denen der Auflagepunkt von g auf ziel liegt; start: Loesung des Ticks davor. Arme haben einen Winkel
    mehr als noetig: der bleibt dafuer da, den Ellbogen aus dem Boden zu halten und nicht unnoetig zu verdrehen."""
    oben, unten, kontakt = GLIEDER[g]
    basis = rumpf(z)["torso"] if ELTERN[oben] else wurzel(z)
    arm = g.startswith("hand")
    frei = [0, 1, 2, 3] if arm else [0, 1, 2]
    lo, hi = BEUGE_GRENZE[g[:4]]
    grenzen = np.array([[-150, 170], [-75, 75], [lo, hi], [-80, 80]], float)

    eltern = ELTERN[oben]
    R0, anfang = basis[:3, :3], mal(basis, PIVOT[oben] - (PIVOT[eltern] if eltern else 0))
    arm1, k = PIVOT[unten] - PIVOT[oben], kontakt

    def punkte(q):                                      # wie glied_rahmen, nur fuer den Auflagepunkt ausgeschrieben
        h, ab, beug, sw = (math.radians(float(x)) for x in q)
        ch, sh, ca, sa = math.cos(h), math.sin(h), math.cos(ab), math.sin(ab)
        cs, ss, cb, sb = math.cos(sw), math.sin(sw), math.cos(beug), math.sin(beug)

        def oben_drehen(x, y, z_):                      # Ry(schwenken) Rx(-heben) Rz(abspreizen)
            x, y = ca * x - sa * y, sa * x + ca * y
            y, z_ = ch * y + sh * z_, -sh * y + ch * z_
            return np.array([cs * x + ss * z_, y, -ss * x + cs * z_])

        gelenk = anfang + R0 @ oben_drehen(*arm1)
        spitz = gelenk + R0 @ oben_drehen(*(arm1 * 0 + (k[0], cb * k[1] + sb * k[2], -sb * k[1] + cb * k[2])))
        return spitz, gelenk[1]                          # Auflagepunkt, Hoehe von Ellbogen/Knie

    def schwach(q):                                     # Nebenziel: wenig verdreht, Gelenk ueber dem Boden
        ab = np.zeros(4)
        if arm:
            ab[1], ab[3] = q[1], q[3]
            h = punkte(q)[1]
            if h < 0.08:
                for i in frei:
                    e = np.eye(4)[i] * 0.5
                    ab[i] -= (0.08 - h) * (punkte(q + e)[1] - h) / 0.5 * 4000
        return ab

    q = start.astype(float).copy()
    r = punkte(q)[0] - ziel
    daempf = 1e-6
    for _ in range(30):
        J = np.stack([(punkte(q + np.eye(4)[i] * 0.01)[0] - ziel - r) / 0.01 for i in frei], axis=1)   # m je Grad
        K = J.T @ np.linalg.inv(J @ J.T + np.eye(3) * daempf)
        neben = -0.25 * schwach(q)[frei]
        neben = neben - K @ (J @ neben)
        schritt = K @ (-r) + neben
        groesse = np.abs(schritt).max()
        if np.linalg.norm(r) < 1e-4 and groesse < 0.4:
            break
        if groesse > 12:
            schritt *= 12 / groesse
        neu = q.copy()
        neu[frei] += schritt
        neu = np.clip(neu, grenzen[:, 0], grenzen[:, 1])
        rn = punkte(neu)[0] - ziel
        if np.linalg.norm(rn) < max(np.linalg.norm(r), 0.002):
            q, r, daempf = neu, rn, max(daempf / 4, 1e-7)
        else:
            daempf = max(daempf, 1e-6) * 8
            if daempf > 1:
                break
    return q, np.linalg.norm(r)


def tiefpunkt(z, g):
    """Tiefste Ecke des unteren Glieds (Unterarm mit Hand bzw. Unterschenkel mit Fuss)."""
    oben, unten, _ = GLIEDER[g]
    basis = rumpf(z)["torso"] if ELTERN[oben] else wurzel(z)
    return mal(glied_rahmen(basis, oben, unten, z[g])[1], GHUL[unten][1])[:, 1].min()


def anker(z, g):
    """Schulter bzw. Huefte der Gliedmasse im Raum der Figur."""
    oben = GLIEDER[g][0]
    eltern = ELTERN[oben]
    basis = rumpf(z)["torso"] if eltern else wurzel(z)
    return mal(basis, PIVOT[oben] - (PIVOT[eltern] if eltern else 0))


def erreichbar(a, p):
    """Verschiebt einen Auflagepunkt waagrecht, bis er im Reichweitenring um die Schulter a liegt (Hoehe bleibt)."""
    lo, hi = REICHWEITE
    d = p[[0, 2]] - a[[0, 2]]
    r = np.linalg.norm(d)
    h = abs(p[1] - a[1])
    soll = min(max(r, math.sqrt(max(lo * lo - h * h, 0))), math.sqrt(max(hi * hi - h * h, 0)))
    if abs(soll - r) < 1e-9:
        return p.copy()
    q = p.copy()
    q[[0, 2]] = a[[0, 2]] + d / r * soll
    return q


def ecken_von(z):
    f = rahmen(z)
    return {n: mal(f[n], GHUL[n][1]) for n in GHUL}


# ------------------------------------------------------------------------------------------------ Zeitverlauf
def halten_bis(n):
    return int(round(n * 0.5))


def huelle(t, n, nach):
    """Koerper: in drei Ticks in die Lage (abgebremst, beginnt im Tick des Treffers), sackt um `nach` nach, dann weich
    zurueck und bei Tick n genau 0."""
    h = halten_bis(n)
    if t <= -1 or t >= n:
        return 0.0
    if t < 2:
        u = (t + 1) / 3
        return 1 - (1 - u) ** 2
    if t <= h:
        return 1 + nach * math.sin(math.pi / 2 * (t - 2) / max(h - 2, 1))
    return (1 + nach) * (1 - weich((t - h) / (n - h)))


def huelle_nach(t, n, nach, spaet=2):
    """Nachschwingen: Kopf und Kiefer folgen `spaet` Ticks spaeter, enden aber auch bei n."""
    return huelle(t - spaet, n - spaet, nach)


def schritt(t, a, e, von, nach, hub, bauch=None):
    """Ein Auflagepunkt wandert zwischen Tick a und e von `von` nach `nach`. Waagrecht bewegt er sich nur, waehrend er
    abgehoben ist - ein tragender Fuss kann so nicht gleiten."""
    m = min(max((t - a) / (e - a), 0.0), 1.0)
    if m <= 0:
        return von.copy()
    if m >= 1:
        return nach.copy()
    p = mische(von, nach, weich((m - 0.15) / 0.7))
    p[1] = mische(von[1], nach[1], weich(m)) + hub * math.sqrt(math.sin(math.pi * m))
    if bauch is not None:
        p = p + bauch * math.sin(math.pi * m)
    return p


# ------------------------------------------------------------------------------------------------ Fassungen (Ghul)
# s: betroffene Seite (-1 = nx, +1 = px). Werte bei voller Huelle.
def koerper_a(z, s, e, ek):
    """A "Vorderlauf knickt": Die Last faellt auf die Seite s, Schulter und Kopf sacken tief weg, die andere Hand stuetzt."""
    z["d"] = z["d"] + np.array([s * 0.07, -0.07, -0.06]) * e
    z["torso"] = z["torso"] + np.array([-10.0, -s * 8.0, -s * 26.0]) * e
    z["kopf"] = z["kopf"] + np.array([-24.0, s * 24.0, -s * 20.0]) * ek
    z["kiefer"] = mische(z["kiefer"], -36.0, ek)


def koerper_b(z, s, e, ek):
    """B "Herumgerissen": Die Schulter s wird zurueckgeschlagen, der Arm fliegt, der Kopf schleudert nach."""
    z["d"] = z["d"] + np.array([-s * 0.07, 0.03, -0.09]) * e
    z["torso"] = z["torso"] + np.array([12.0, s * 36.0, s * 14.0]) * e
    z["kopf"] = z["kopf"] + np.array([8.0, s * 34.0, s * 18.0]) * ek
    z["kiefer"] = mische(z["kiefer"], -30.0, ek)


KOERPER = {"a": koerper_a, "b": koerper_b}
NACHSACKEN = {"a": 0.10, "b": -0.08}            # A sackt tiefer, B schwingt etwas zurueck


def bewegte(fassung, s, p0, voll):
    """Welche Auflagepunkte die Fassung versetzt: name -> (Ziel, Hub, Bauch des Rueckwegs). Alle anderen bleiben stehen
    (ein Fuss, der beim Treffer in der Luft war, setzt senkrecht auf). voll: Zustand in der vollen Trefferlage - eine
    Hand, die von dort nicht mehr an ihren Punkt reicht, muss nachsetzen."""
    seite = {-1: "nx", 1: "px"}
    ziele = {}
    if fassung == "a":
        g = "hand_" + seite[-s]                  # Stuetzhand: weit nach aussen
        z_vor = min(max(p0[g][2], 0.38), 0.56) + 0.04
        ziele[g] = (np.array([-s * 0.44, BODEN, z_vor]), 0.09, None)
    else:
        g = "hand_" + seite[s]                   # Schlagseite: Arm fliegt nach aussen-hinten
        ziele[g] = (np.array([s * 0.80, 0.42, 0.04]), 0.05, np.array([s * 0.12, 0.0, 0.10]))
    for g, p in p0.items():
        ziel, hub, bauch = ziele.get(g, (np.array([p[0], BODEN, p[2]]), 0.0, None))
        neu = erreichbar(anker(voll, g), ziel) if g.startswith("hand") else ziel
        weit = np.linalg.norm((neu - ziel)[[0, 2]]) > 0.001
        if g in ziele or p[1] > 0.02 or weit:
            ziele[g] = (neu, max(hub, 0.06) if weit else hub, bauch)
    return ziele


class Bewegung:
    """Eine Folge: liefert je Tick den Zustand des Ghuls (Gelenke) und den Versatz in der Welt.

    szene "treffer": Eingang = Ausgang = Kriechhaltung `phase`. szene "konter": Eingang = volles Ausholen, Rueckstoss
    SCHUB_WEG in SCHUB_TICKS (in der Luft, Gelenke schwingen zur Landehaltung), Landung, Abfangen in n Ticks, Ausgang =
    Ruhehaltung.
    """

    def __init__(self, fassung, n, s=-1, szene="treffer", phase=3.0, kaputt=False):
        self.f, self.n, self.s, self.szene, self.kaputt = fassung, n, s, szene, kaputt
        self.ein = kriech(phase) if szene == "treffer" else ausholen(1.0)
        self.aus = self.ein if szene == "treffer" else ruhe()
        self.p0 = {g: spitze(self.ein, g) for g in GLIEDER}
        self.p9 = {g: spitze(self.aus, g) for g in GLIEDER}
        self.ende = n if szene == "treffer" else SCHUB_TICKS - 1 + n
        voll = {k: np.copy(v) for k, v in self.aus.items()}
        KOERPER[fassung](voll, s, 1.0, 1.0)
        self.ziele = bewegte(fassung, s, self.p0 if szene == "treffer" else self.p9, voll)
        self.liste = {}
        letzte = {g: self.ein[g] for g in GLIEDER}
        if szene == "konter":                    # Landehaltung vorab: dorthin schwingen die Gelenke im Flug
            land = SCHUB_TICKS - 1
            z = self._koerper(land)
            self.q_land = {g: ik(z, g, self._ziel(g, land), np.array([25.0, 0.0, 25.0, 0.0])) for g in GLIEDER}
        for t in range(-1, self.ende + 1):
            z = self._tick(t, letzte)
            letzte = {g: z[g] for g in GLIEDER}
            self.liste[t] = z

    def zustand(self, t):
        return self.liste[min(max(t, -1), self.ende)]

    def schub(self, t):
        """Versatz nach hinten in der Welt (nur Konter)."""
        return 0.0 if self.szene == "treffer" else SCHUB_WEG * min(max(t + 1, 0), SCHUB_TICKS) / SCHUB_TICKS

    def _koerper(self, t):
        """Rumpf, Kopf, Wurzel und Kiefer im Tick t (ohne Arme und Beine)."""
        f, n, s = self.f, self.n, self.s
        nach = NACHSACKEN[f]
        if self.szene == "treffer":
            z = {k: np.copy(v) for k, v in self.ein.items()}
            e, ek = huelle(t, n, nach), huelle_nach(t, n, nach)
            if self.kaputt:                      # Gegenprobe: Schnappen in einem Tick, Rumpf im Boden
                e = ek = 1.0 if 0 <= t < n else 0.0
        else:
            w = weich((t + 1) / 12)
            z = {k: mische(self.ein[k], self.aus[k], w) for k in self.ein}
            tl = t - (SCHUB_TICKS - 1)           # Ticks seit der Landung
            h = halten_bis(n)
            ab = 1 - weich((tl - h) / (n - h))
            e = weich((tl + 4) / 6) * ab
            ek = weich((tl + 2) / 6) * ab
            flug = max(math.sin(math.pi * min(max((t + 1) / SCHUB_TICKS, 0), 1)), 0) ** 0.6
            z["d"] = z["d"] + np.array([0, 0.22 * flug, 0])
            z["kopf"] = z["kopf"] + np.array([-26.0, 0, 0]) * math.sin(math.pi * min((t + 1) / 9, 1))   # Kopf schlaegt vor
        KOERPER[f](z, s, e, ek)
        if self.kaputt:
            z["d"] = z["d"] + np.array([0, -0.22, 0]) * e
        return z

    def _tick(self, t, letzte):
        if t <= -1:
            return {k: np.copy(v) for k, v in self.ein.items()}
        if t >= self.ende:
            return {k: np.copy(v) for k, v in self.aus.items()}
        z = self._koerper(t)
        land = SCHUB_TICKS - 1
        if self.szene == "konter" and t < land:
            m = (t + 1) / (land + 1)
            flug = math.sin(math.pi * m) ** 0.6
            for g in GLIEDER:
                w = 1 - (1 - m) ** 2 if g.startswith("hand") else weich(m)    # Haende greifen zuerst nach vorn
                z[g] = mische(self.ein[g], self.q_land[g], w)
                if g.startswith("hand"):
                    z[g] = z[g] + np.array([0.0, (-1 if g.endswith("nx") else 1) * 18.0, 30.0, 0.0]) * flug
                else:
                    z[g] = z[g] + np.array([14.0, 0.0, -30.0, 0.0]) * flug    # Beine anziehen
                    z[g][2] = max(z[g][2], BEUGE_GRENZE["fuss"][0])
            return z
        for g in GLIEDER:
            ziel = self._ziel(g, t)
            z[g] = ik(z, g, ziel, letzte[g])
            for _ in range(2):                   # Krallen/Spitzen nicht in den Boden: nur senkrecht anheben
                unterwegs = np.linalg.norm((self._ziel(g, t) - self._ziel(g, t - 1))[[0, 2]]) > 0.002
                fehlt = (0.015 if unterwegs else KRALLE) - tiefpunkt(z, g)
                if fehlt <= 0.001:
                    break
                ziel = ziel + np.array([0.0, fehlt, 0.0])
                z[g] = ik(z, g, ziel, z[g])
        if self.kaputt:                          # Gegenprobe: ein Knie knickt nach hinten durch
            if 0 <= t < self.n:
                z["fuss_nx"] = np.array([z["fuss_nx"][0], z["fuss_nx"][1], 130.0, 0.0])
        return z

    def _ziel(self, g, t):
        n, f = self.n, self.f
        if self.szene == "treffer":
            h = halten_bis(n)
            if self.kaputt and g.startswith("hand"):      # Gegenprobe: tragende Haende werden ueber den Boden geschoben
                return self.p0[g] + np.array([0.2 * self.s, 0, 0.12]) * weich((t + 1) / 6)
            if g not in self.ziele:
                return self.p0[g]
            p1, hub, bauch = self.ziele[g]
            if t <= h:
                return schritt(t, -1, 3, self.p0[g], p1, hub)
            return schritt(t, h, n, p1, self.p0[g], hub, bauch)
        # Konter nach der Landung (im Flug fuehren die Gelenke, siehe _tick)
        land = SCHUB_TICKS - 1
        h = halten_bis(n)
        p1, hub, bauch = self.ziele.get(g, (self.p9[g], 0.0, None))
        if t <= land:
            return p1.copy()
        return schritt(t, land + h, land + n, p1, self.p9[g], hub, bauch)


# ------------------------------------------------------------------------------------------------ Skelett
SKEL, SKEL_TEX = Z.glb_lesen(os.path.join(Z.ROOT, "assets", "models", "crossbow_skeleton_rest.glb"))
_k = SKEL["skelett"][1]
FUSS = {s: _k[(_k[:, 1] < 0.07) & (_k[:, 0] * s > 0)] for s in (-1, 1)}
ARMBRUST_GRIFF = np.array([0.05, 1.40, 0.12])
print("Skelett, Fuesse (min, max):", {s: (np.round(v.min(0), 3).tolist(), np.round(v.max(0), 3).tolist()) for s, v in FUSS.items()})


def skelett_lage(fassung, n, t, s=-1, konter=False, kaputt=False):
    """Matrizen (Figur, Armbrust zusaetzlich) und die Auflagepunkte, die stehen muessen. Das Modell hat keine Gelenke
    (ein Netz "skelett", alle Drehpunkte im Ursprung): Es kann nur als Ganzes kippen und die Armbrust bewegen."""
    nach = NACHSACKEN[fassung]
    if konter:                                   # schwerer Gegner: Viertel des Wegs, flacher Satz
        land = SCHUB_TICKS - 1
        tl = t - land
        e = weich((tl + 4) / 6) * (1 - weich((tl - halten_bis(n)) / (n - halten_bis(n))))
        ek = e
    else:
        e, ek = huelle(t, n, nach), huelle_nach(t, n, nach)
        if kaputt:
            e = ek = 1.0 if 0 <= t else 0.0
    fuss = FUSS[s]
    boden = fuss[:, 1].min()
    if fassung == "a":                           # ueber die Aussenkante des Fusses s wegknicken: der andere hebt ab
        sohle = fuss[fuss[:, 1] < boden + 0.005]
        kx = sohle[:, 0].max() if s > 0 else sohle[:, 0].min()
        figur = um([kx, boden, sohle[:, 2].mean()], rz(-s * 13.0 * e))
        halt = sohle[np.abs(sohle[:, 0] - kx) < 0.003]
        arm = um(ARMBRUST_GRIFF, rx(34.0 * ek) @ rz(-s * 12.0 * ek))       # Armbrust sackt nach vorn unten
    else:                                        # auf der Ferse des Fusses s herumgedreht, leicht nach hinten
        ferse = np.array([fuss[:, 0].mean(), boden, fuss[:, 2].min()])
        figur = um(ferse, ry(s * 34.0 * e) @ rx(-7.0 * e))
        halt = ferse[None, :]
        arm = um(ARMBRUST_GRIFF, ry(s * 30.0 * ek) @ rx(-16.0 * ek))       # Armbrust schlaegt aus
    if kaputt:
        figur = tr([0.12 * e, -0.08 * e, 0]) @ figur
    if konter and t > -1:
        flug = math.sin(math.pi * min(max((t + 1) / SCHUB_TICKS, 0), 1))
        figur = tr([0, 0.10 * flug, 0]) @ um([0, 0.0, -0.1], rx(-9.0 * flug)) @ figur
    return figur, figur @ arm, halt


def skelett_ecken(figur, arm):
    return {n: mal(arm if n in ("armbrust", "sehne") else figur, SKEL[n][1]) for n in SKEL}


# ------------------------------------------------------------------------------------------------ Bild
def welt(pos_z, gier=180.0, x=0.0):
    return tr([x, 0, pos_z]) @ ry(gier)


def quader(puffer, kam, matrix, masse, farbe):
    h = np.array(masse, float) / 2
    ecken = np.array([[i, j, k] for i in (-1, 1) for j in (-1, 1) for k in (-1, 1)], float) * h
    seiten = [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]
    tri = np.array([t for a, b, c, d in seiten for t in ((a, b, c), (a, c, d))])
    puffer.dreiecke(kam, mal(matrix, ecken), np.ones(8), np.zeros((8, 2)), tri, farbe=farbe, glut=1.0)


def augen(puffer, kam, m_welt, f_kopf):
    neig, roll = math.radians(14), math.radians(10)
    hoch = np.array([math.sin(roll), math.cos(roll) * math.cos(neig), -math.sin(neig) * math.cos(roll)])
    hoch /= np.linalg.norm(hoch)
    vor = np.array([0, math.sin(neig), math.cos(neig)])
    vor -= hoch * (vor @ hoch)
    vor /= np.linalg.norm(vor)
    seite = np.cross(hoch, vor)
    seite /= np.linalg.norm(seite)
    reihe = np.array([0, 0.81, 0.34]) - hoch * 0.005
    for v in (-1, 1):
        m = np.eye(4)
        m[:3, 0], m[:3, 1], m[:3, 2], m[:3, 3] = seite, hoch, vor, reihe + seite * 0.032 * v + vor * 0.052
        quader(puffer, kam, m_welt @ f_kopf @ tr(-PIVOT["head"]) @ m, (0.024, 0.018, 0.012), (200, 30, 40))


def ghul_zeichnen(puffer, kam, z, m_welt, blitz=0.0, rot=False, extra=None):
    f = rahmen(z)
    if extra is not None:
        m_welt = m_welt @ extra
    for n, (_, ecken, normalen, uv, tri) in GHUL.items():
        m = m_welt @ f[n]
        puffer.dreiecke(kam, mal(m, ecken), Z.helligkeit(normalen @ m[:3, :3].T), uv, tri, tex=GHUL_TEX,
                        blitz=((255, 250, 235), blitz))
    if rot:
        augen(puffer, kam, m_welt, f["head"])


def funken(puffer, kam, m_welt, tick):
    mitte = mal(m_welt, np.array([0, 0.94, 0.33])) + [0, 0.10, 0]
    zum = kam.auge - mitte
    zum[1] = 0
    zum /= np.linalg.norm(zum)
    quer = np.array([-zum[2], 0, zum[0]])
    reich = 0.015 + 0.0375
    for k in range(3):
        w = 2 * math.pi * ((tick % 60) / 60 + k / 3)
        c = mitte + np.array([math.cos(w), 0, math.sin(w)]) * 0.30
        dreh = ry(math.degrees(math.atan2(-quer[2], quer[0])))
        for d, masse in ((quer * reich, (0.075, 0.03, 0.03)), (-quer * reich, (0.075, 0.03, 0.03)),
                         (np.array([0, reich, 0]), (0.03, 0.075, 0.03)), (np.array([0, -reich, 0]), (0.03, 0.075, 0.03))):
            quader(puffer, kam, tr(c + d) @ dreh, masse, (163, 175, 187))
        quader(puffer, kam, tr(c) @ dreh, (0.03, 0.03, 0.03), (198, 205, 210))


def kamera(sicht, z_ghul):
    if sicht == "seite_weit":                    # Konter: der ganze Flug (3 m) und die erhobenen Arme im Bild
        return Z.Kamera((2.6, 1.25, z_ghul + 1.5), (0.0, 0.75, z_ghul + 1.5))
    if sicht == "seite":
        return Z.Kamera((2.5, 1.05, z_ghul + 0.45), (0.0, 0.45, z_ghul + 0.45))
    return Z.Kamera((0.0, 1.6, 0.0), (0.0, 1.6 - 10 * math.tan(math.radians(10)), 10.0))


_GANG = {}


def leinwand(sicht, z_ghul):
    s = sicht if sicht.startswith("seite") else "spieler"
    schluessel = (s, z_ghul if s != "spieler" else 0)
    kam = kamera(s, z_ghul)
    if schluessel not in _GANG:
        _GANG[schluessel] = Z.gang(kam)
    return kam, _GANG[schluessel].kopie()


def phase_bei(t, phase0):
    return (phase0 + t * (5.0 / 60.0) / 1.5 * ANZAHL) % ANZAHL


VORLAUF, NACHLAUF = 24, 24
PHASE0 = 3.0
CACHE = {}


def bewegung(fassung, n, szene):
    k = (fassung, n, szene)
    if k not in CACHE:
        CACHE[k] = Bewegung(fassung, n, szene=szene, phase=PHASE0)
    return CACHE[k]


def lage_im_film(fassung, n, szene, t):
    """(Zustand, Versatz nach hinten ab Trefferort in m, Blitz, rote Augen, Zusatzmatrix, Funken) im Tick t."""
    blitz = max(0.0, 1 - t / 9) if t >= 0 else 0.0
    tempo = 5.0 / 60.0
    if fassung == "stun":                         # wie heute: Zucken, Fuesse ruhen, Funken 0,5 s
        dauer = 30
        if szene == "konter":
            if t < 0:
                return ausholen(min((t + VORLAUF) / VORLAUF, 1)), 0.0, 0.0, True, None, False
            eingang = ausholen(1.0)
        else:
            if t < 0:
                return kriech(phase_bei(t, PHASE0)), -t * tempo, 0.0, False, None, False
            eingang = kriech(PHASE0)
        if t >= dauer:
            w = weich((t - dauer) / 8)
            z = kriech(phase_bei(t - dauer, PHASE0))
            r = ruhe()
            return {k: mische(r[k], z[k], w) for k in z}, -(t - dauer) * tempo, 0.0, False, None, False
        w = weich((t + 1) / 8)
        r = ruhe()
        z = {k: mische(eingang[k], r[k], w) for k in r}
        zuck = max(0.0, 1 - t / 12) ** 2
        extra = tr([0, 0, -0.06 * zuck]) @ rx(-12.0 * zuck)
        return z, 0.0, blitz, False, extra, True
    b = bewegung(fassung, n, szene)
    if t < 0:
        if szene == "konter":
            return ausholen(min((t + VORLAUF) / (VORLAUF - 4), 1)), 0.0, 0.0, True, None, False
        return kriech(phase_bei(t, PHASE0)), -t * tempo, 0.0, False, None, False
    if t > b.ende:
        if szene == "treffer":
            return kriech(phase_bei(t - n, PHASE0)), -(t - n) * tempo, blitz, False, None, False
        return ruhe(), b.schub(t), blitz, False, None, False
    return b.zustand(t), b.schub(t), blitz, False, None, False


def szenenbild(fassung, n, szene, t, sicht, z_ort):
    """Ein Spielbild (854 x 480). z_ort: Abstand des Ghuls beim Treffer. versatz > 0 heisst weiter weg."""
    z, versatz, blitz, rot, extra, mit_funken = lage_im_film(fassung, n, szene, t)
    kam, p = leinwand(sicht, z_ort)
    m = welt(z_ort + versatz)
    ghul_zeichnen(p, kam, z, m, blitz=blitz, rot=rot, extra=extra)
    if mit_funken:
        funken(p, kam, m, t)
    return p.bild(), kam


def skelett_bild(fassung, n, szene, t, sicht, z_ort):
    konter = szene == "konter"
    ende = (SCHUB_TICKS - 1 + n) if konter else n
    figur, arm, _ = skelett_lage(fassung, n, min(max(t, -1), ende), konter=konter)
    versatz = SCHUB_WEG / 4 * min(max(t + 1, 0), SCHUB_TICKS) / SCHUB_TICKS if konter else 0.0
    blitz = max(0.0, 1 - t / 9) if t >= 0 else 0.0
    kam, p = leinwand(sicht, z_ort)
    m = welt(z_ort + versatz, gier=165.0)
    for name, (_, ecken, normalen, uv, tri) in SKEL.items():
        mm = m @ (arm if name in ("armbrust", "sehne") else figur)
        p.dreiecke(kam, mal(mm, ecken), Z.helligkeit(normalen @ mm[:3, :3].T), uv, tri, tex=SKEL_TEX, blitz=((255, 250, 235), blitz))
    return p.bild(), kam


def ausschnitt(img, kam, punkt, b, h, k):
    """Ausschnitt b x h um den Weltpunkt, k-fach ohne Glaetten vergroessert."""
    x, y = kam.punkt(punkt)
    x0 = int(min(max(x - b / 2, 0), Z.B - b))
    y0 = int(min(max(y - h / 2, 0), Z.H - h))
    return np.repeat(np.repeat(img[y0:y0 + h, x0:x0 + b], k, 0), k, 1)


# ------------------------------------------------------------------------------------------------ Filme
class Film:
    def __init__(self, name, b, h):
        self.p = subprocess.Popen(
            ["ffmpeg", "-y", "-loglevel", "error", "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{b}x{h}", "-r", "60", "-i", "-",
             "-c:v", "libx264", "-crf", "15", "-pix_fmt", "yuv420p", "-movflags", "+faststart", os.path.join(AUS, name)],
            stdin=subprocess.PIPE)

    def bild(self, img):
        self.p.stdin.write(img.tobytes())

    def ende(self):
        self.p.stdin.close()
        assert self.p.wait() == 0


TITEL = {"a": "A: VORDERLAUF KNICKT", "b": "B: HERUMGERISSEN", "stun": "STUN (HEUTE)"}
ABSCHNITTE = [(N_KURZ, "treffer", "TAUMELN 0,2 S"), (N_LANG, "treffer", "TAUMELN 0,3 S"), (N_MITTE, "konter", "KONTER AUS DEM AUSHOLEN")]


def bereich(n, szene):
    ende = n if szene == "treffer" else SCHUB_TICKS - 1 + n
    return range(-VORLAUF, ende + NACHLAUF)


def film_fassung(f):
    for sicht, z_ort, name in (("spieler", 3.0, "spieler"), ("seite", 3.0, "seite")):
        film = Film(f"ghul_{f}_{name}.mp4", Z.B, Z.H)
        for n, szene, titel in ABSCHNITTE:
            ort = 3.0 if szene == "treffer" else 2.3
            for t in bereich(n, szene):
                if sicht == "spieler":
                    img, _ = szenenbild(f, n, szene, t, sicht, ort)
                else:
                    img, _ = szenenbild(f, n, szene, t, "seite_weit" if szene == "konter" else "seite", ort if szene == "konter" else 3.0)
                Z.text(img, f"{TITEL[f]} - {titel}", 12, 10)
                Z.text(img, f"TICK {t:3d}", 12, 34, farbe=(200, 190, 120) if 0 <= t <= n else (130, 130, 130))
                film.bild(img)
        film.ende()


def film_vergleich():
    b, h = 426, 340
    film = Film("vergleich_stun_a_b.mp4", b * 3, h * 2)
    # 0,25 s Taumeln gegen 0,5 s Stun, dreimal hintereinander, das dritte Mal in halber Geschwindigkeit
    fertig = {}
    for tempo in (1, 1, 2):
        for t in range(-VORLAUF, 30 + NACHLAUF):
            if t in fertig:
                for _ in range(tempo):
                    tafel = fertig[t].copy()
                    Z.text(tafel, "3 M (2-FACH)" + ("  HALBES TEMPO" if tempo == 2 else ""), 8, h + 8)
                    film.bild(tafel)
                continue
            tafel = np.zeros((h * 2, b * 3, 3), np.uint8)
            for i, f in enumerate(("stun", "a", "b")):
                for j, (z_ort, breite, hoehe, k) in enumerate(((10.0, 142, 114, 3), (3.0, 213, 170, 2))):
                    img, kam = szenenbild(f, N_MITTE, "treffer", t, "spieler", z_ort)
                    teil = ausschnitt(img, kam, (0, 0.62, z_ort), breite, hoehe, k)
                    tafel[j * h:(j + 1) * h, i * b:(i + 1) * b] = teil[:h, :b]
                Z.text(tafel, TITEL[f], i * b + 8, 8)
            Z.text(tafel, "10 M (3-FACH)", 8, 30)
            tafel[:, [b, 2 * b]] = (70, 70, 70)
            fertig[t] = tafel.copy()
            Z.text(tafel, "3 M (2-FACH)" + ("  HALBES TEMPO" if tempo == 2 else ""), 8, h + 8)
            for _ in range(tempo):
                film.bild(tafel)
    film.ende()


def film_skelett():
    film = Film("skelett_a_b.mp4", Z.B, Z.H)
    for n, szene, titel in ((N_KURZ, "treffer", "0,2 S"), (N_LANG, "treffer", "0,3 S"), (N_MITTE, "konter", "KONTER")):
        for t in bereich(n, szene):
            tafel = np.zeros((Z.H, Z.B, 3), np.uint8)
            for i, f in enumerate(("a", "b")):
                img, kam = skelett_bild(f, n, szene, t, "spieler", 3.6)
                tafel[:, i * 427:(i + 1) * 427] = ausschnitt(img, kam, (0, 1.0, 3.6), 427, 480, 1)
                Z.text(tafel, f"{f.upper()} - {titel}", i * 427 + 10, 10)
            tafel[:, 427] = (70, 70, 70)
            Z.text(tafel, f"TICK {t:3d}", 10, 34, farbe=(200, 190, 120) if 0 <= t <= n else (130, 130, 130))
            film.bild(tafel)
    film.ende()


# ------------------------------------------------------------------------------------------------ Phasenblatt
def blatt():
    b, h = 240, 200
    ticks = [-1, 0, 2, 5, 8, 11, 13, 15]
    kt = [-1, 2, 7, 12, 14, 18, 24, 29]
    reihen = []
    for f in ("a", "b"):
        for sicht, z_ort, szene, liste, grau, titel in (
                ("spieler", 2.6, "treffer", ticks, False, "3 M"),
                ("seite", 3.0, "treffer", ticks, False, "SEITE"),
                ("spieler", 10.0, "treffer", ticks, True, "10 M GRAU"),
                ("seite", 3.0, "konter", kt, False, "KONTER SEITE")):
            zellen = []
            for t in liste:
                img, kam = szenenbild(f, N_MITTE, szene, t, sicht, z_ort)
                if z_ort == 10.0:
                    teil = ausschnitt(img, kam, (0, 0.6, z_ort), 80, 67, 3)[:h, :b]
                else:
                    versatz = bewegung(f, N_MITTE, szene).schub(t) if szene == "konter" else 0.0
                    if sicht == "spieler":
                        teil = ausschnitt(img, kam, (0, 0.55, z_ort), b, h, 1)
                    elif szene == "treffer":
                        teil = ausschnitt(img, kam, (0, 0.55, z_ort + 0.2), b, h, 1)
                    else:                                # Konter: Figur fliegt 3 m, der Ausschnitt geht mit
                        teil = ausschnitt(img, kam, (0, 1.0, z_ort + versatz), b, 300, 1)
                if grau:
                    teil = np.repeat((teil @ np.array([0.299, 0.587, 0.114]))[:, :, None], 3, 2).astype(np.uint8)
                teil = teil.copy()
                Z.text(teil, f"{t}", 6, 6)
                zellen.append(teil)
            reihe = np.concatenate(zellen, axis=1)
            Z.text(reihe, f"{f.upper()} {titel}", 40, 6)
            reihen.append(reihe)
            reihen.append(np.full((4, reihe.shape[1], 3), 90, np.uint8))
    # Stun zum Vergleich
    zellen = []
    for t in ticks:
        img, kam = szenenbild("stun", N_MITTE, "treffer", t, "spieler", 10.0)
        teil = ausschnitt(img, kam, (0, 0.6, 10.0), 80, 67, 3)[:h, :b]
        teil = np.repeat((teil @ np.array([0.299, 0.587, 0.114]))[:, :, None], 3, 2).astype(np.uint8)
        Z.text(teil, f"{t}", 6, 6)
        zellen.append(teil)
    reihe = np.concatenate(zellen, axis=1)
    Z.text(reihe, "STUN 10 M GRAU", 40, 6)
    reihen.append(reihe)
    Z.png_schreiben(os.path.join(AUS, "phasenblatt.png"), np.concatenate(reihen, axis=0))


# ------------------------------------------------------------------------------------------------ Messung
def beugung(z, g):
    """Winkel des unteren gegen das obere Glied (Grad, im Raum des oberen): Haende > 0 = Ellbogen zeigt nach hinten,
    Fuesse < 0 = Knie zeigt nach vorn."""
    oben, unten, kontakt = GLIEDER[g]
    u = PIVOT[unten] - PIVOT[oben]
    v = (rx(-z[g][2]) @ np.append(kontakt, 1))[:3]
    w = math.degrees(math.atan2(v[2], -v[1]) - math.atan2(u[2], -u[1]))
    return (w + 180) % 360 - 180


def eingedrungen(z, ecken):
    """Ecken von Unterarmen/Haenden und Unterschenkeln/Fuessen, die in Rumpf oder Kopf stecken (Strahl-Zaehlprobe)."""
    punkte = np.concatenate([ecken[GLIEDER[g][1]] for g in GLIEDER])
    strahl = np.array([1.0, 0.0137, 0.0071])
    drin = np.zeros(len(punkte), bool)
    for teil in ("torso", "head"):
        a, b, c = (ecken[teil][GHUL[teil][4][:, i]] for i in range(3))
        e1, e2 = b - a, c - a
        nah = np.flatnonzero(((punkte >= ecken[teil].min(0)) & (punkte <= ecken[teil].max(0))).all(1))
        if not len(nah):
            continue
        h = np.cross(strahl, e2)
        det = (e1 * h).sum(1)
        ok = np.abs(det) > 1e-12
        a, e1, e2, h, det = a[ok], e1[ok], e2[ok], h[ok], det[ok]
        s = punkte[nah][:, None, :] - a[None]
        u = (s * h[None]).sum(2) / det
        q = np.cross(s, e1[None])
        v = (q @ strahl) / det
        w = (q * e2[None]).sum(2) / det
        drin[nah] |= (((u >= 0) & (v >= 0) & (u + v <= 1) & (w > 1e-9)).sum(1) % 2) == 1
    return int(drin.sum())


def messen_ghul(b):
    """Je Tick: Gleiten (mm, Auflagepunkt am Boden in zwei Ticks), IK-Rest (mm), tiefste Ecke (cm), groesster
    Gelenksprung (Grad) und Eckenweg (cm), Ellbogen/Knie auf der Ruheseite."""
    zeilen, vor = [], None
    for t in range(-1, b.ende + 1):
        z = b.zustand(t)
        ecken = ecken_von(z)
        welt_m = tr([0, 0, -b.schub(t)])
        punkte = {g: mal(welt_m, spitze(z, g)) for g in GLIEDER}
        rest = 0.0
        if 0 <= t < b.ende and not (b.szene == "konter" and t < SCHUB_TICKS - 1):
            rest = max([np.linalg.norm((spitze(z, g) - b._ziel(g, t))[[0, 2]]) for g in GLIEDER
                        if tiefpunkt(z, g) < 0.012] or [0]) * 1000
        falsch = sum(1 for g in GLIEDER if (beugung(z, g) < -2) == g.startswith("hand") and abs(beugung(z, g)) > 2)
        gleit = sprung = weg = 0.0
        if vor is not None:
            zv, ev, pv = vor
            for g in GLIEDER:
                if ecken[GLIEDER[g][1]][:, 1].min() < 0.012 and ev[GLIEDER[g][1]][:, 1].min() < 0.012:
                    gleit = max(gleit, math.hypot(*(punkte[g] - pv[g])[[0, 2]]) * 1000)
            sprung = max(max(np.max(np.abs(np.asarray(z[k]) - np.asarray(zv[k]))) for k in ("torso", "kopf", "kiefer", *GLIEDER)), 0)
            weg = max(np.linalg.norm(ecken[n] - ev[n], axis=1).max() for n in ecken) * 100
        zeilen.append(dict(t=t, innen=eingedrungen(z, ecken), gleit=gleit, rest=rest, tief=min(v[:, 1].min() for v in ecken.values()) * 100,
                           sprung=sprung, weg=weg, falsch=falsch))
        vor = (z, ecken, punkte)
    return zeilen


def zusammen(zeilen):
    return dict(gleit=max(z["gleit"] for z in zeilen), rest=max(z["rest"] for z in zeilen), tief=min(z["tief"] for z in zeilen),
                sprung=max(z["sprung"] for z in zeilen[1:]), sprung_spaet=max([z["sprung"] for z in zeilen if z["t"] >= 1] or [0]),
                weg=max(z["weg"] for z in zeilen), falsch=sum(z["falsch"] for z in zeilen),
                innen=max(z["innen"] for z in zeilen))


def messen_skelett(fassung, n, konter=False, kaputt=False):
    ende = SCHUB_TICKS - 1 + n if konter else n
    gleit, tief, weg, vor = 0.0, 9.0, 0.0, None
    for t in range(-1, ende + 1):
        figur, arm, halt = skelett_lage(fassung, n, t, konter=konter, kaputt=kaputt)
        ecken = skelett_ecken(figur, arm)
        h = mal(figur, halt)
        tief = min(tief, min(v[:, 1].min() for k, v in ecken.items() if k not in ("armbrust", "sehne")))
        if vor is not None:
            if not konter or t > SCHUB_TICKS - 1:
                gleit = max(gleit, np.linalg.norm((h - vor[1])[:, [0, 2]], axis=1).max() * 1000)
            weg = max(weg, max(np.linalg.norm(ecken[k] - vor[0][k], axis=1).max() for k in ecken) * 100)
        vor = (ecken, h)
    return dict(gleit=gleit, tief=tief * 100, weg=weg)


def messung():
    ruhe_tief = min(v[:, 1].min() for v in ecken_von(ruhe()).values()) * 100
    kriech_tief = min(min(v[:, 1].min() for v in ecken_von(kriech(k)).values()) for k in range(ANZAHL)) * 100
    kriech_sprung = max(np.max(np.abs(kriech(k + 1)[g] - kriech(k)[g])) for k in range(ANZAHL) for g in GLIEDER)
    kriech_weg = max(max(np.linalg.norm(a[n] - b[n], axis=1).max() for n in a)
                     for a, b in ((ecken_von(kriech(k)), ecken_von(kriech(k + 1))) for k in range(ANZAHL))) * 100
    kriech_innen = max(eingedrungen(kriech(k), ecken_von(kriech(k))) for k in range(ANZAHL))
    z = ["# Messwerte Taumeln (#1089)", "",
         "Erzeugt von `taumeln.py --modus messung`, jeder Tick einzeln. Ghul: Seite s = -1 und +1, "
         f"Einstieg aus dem Kriechen (15 Ticks: alle {ANZAHL} Stuetzstellen, 12 und 18 Ticks: jede dritte), dazu der Konter.", "",
         "Vergleichswerte aus dem Spiel: tiefste Ecke in Ruhe %.1f cm, beim Kriechen %.1f cm; Kriechen springt je Tick bis "
         "%.0f Grad am Gelenk und %.0f cm an einer Ecke." % (ruhe_tief, kriech_tief, kriech_sprung, kriech_weg), "",
         "- Gleiten: waagrechter Weg des Auflagepunkts, wenn Hand bzw. Fuss in zwei Ticks nacheinander den Boden beruehrt "
         "(tiefste Ecke < 1,2 cm).",
         "- IK-Rest: waagrechter Abstand zwischen gewolltem und erreichtem Auflagepunkt tragender Glieder.",
         "- Sprung Tick 0: der Schlag selbst (beginnt im Trefferbild, gewollt hart); Sprung ab Tick 1: der Rest.",
         "- Beugung falsch: Ticks, in denen Ellbogen oder Knie auf der falschen Seite liegen (Regel 34).",
         "- Ecken im Rumpf/Kopf: Ecken von Haenden, Unterarmen, Fuessen und Unterschenkeln, die in Rumpf oder Kopf stecken "
         "(schlimmster Tick; Kriechen im Spiel: %d). Nur Ecken geprueft, keine Flaechenschnitte." % kriech_innen, "",
         "| Ghul | Gleiten mm | IK-Rest mm | tiefste Ecke cm | Sprung gesamt Grad | Sprung ab Tick 1 Grad | Eckenweg cm | Beugung falsch | Ecken im Rumpf/Kopf |",
         "|---|---|---|---|---|---|---|---|---|"]

    def zeile(name, w):
        z.append("| %s | %.1f | %.1f | %.1f | %.0f | %.0f | %.0f | %d | %d |" % (
            name, w["gleit"], w["rest"], w["tief"], w["sprung"], w["sprung_spaet"], w["weg"], w["falsch"], w["innen"]))

    def schlimmste(liste):
        aus = {k: max(w[k] for w in liste) for k in liste[0] if k not in ("tief", "falsch")}
        aus["tief"] = min(w["tief"] for w in liste)
        aus["falsch"] = sum(w["falsch"] for w in liste)
        return aus

    for f in ("a", "b"):
        for n in (N_KURZ, N_MITTE, N_LANG):
            zeile(f"{f.upper()} Treffer {n} Ticks", schlimmste(
                [zusammen(messen_ghul(Bewegung(f, n, s=s, phase=k))) for s in (-1, 1) for k in range(0, ANZAHL, 1 if n == N_MITTE else 3)]))
        for n in (N_KURZ, N_MITTE, N_LANG):
            zeile(f"{f.upper()} Konter 15+{n} Ticks",
                  schlimmste([zusammen(messen_ghul(Bewegung(f, n, s=s, szene="konter"))) for s in (-1, 1)]))
    z += ["", "## Phasen, Drehpunkte, Winkel", "",
          "| Phase | Ticks bei 12 / 15 / 18 | Verlauf |", "|---|---|---|",
          "| Schlag | 0-2 / 0-2 / 0-2 | abgebremst (in 3 Ticks in die Lage, beginnt im Trefferbild) |",
          "| Nachsacken A bzw. Nachfedern B | 3-6 / 3-8 / 3-9 | Sinus, A 10 % tiefer, B 8 % zurueck |",
          "| Rueckweg | 7-12 / 9-15 / 10-18 | weich an- und abschwellend, bei N genau Ausgangshaltung |",
          "| Kopf und Kiefer | 2 Ticks spaeter | enden ebenfalls bei N |",
          "| Konter: Flug | 0-14 (unabhaengig von N) | 3 m gleichmaessig (Spielwert), Knie angezogen, Landung im Kriechsitz |",
          "| Konter: Trefferlage | Aufbau ab Tick 10 | danach wie oben, N Ticks ab der Landung (Tick 14) |", "",
          "Drehpunkte sind die des Modells (Schulter, Ellbogen, Huefte, Knie, Kopf, Kiefer) und der Rumpf. Zuschlag auf die "
          "Ausgangshaltung in der vollen Lage (Nicken/Gieren/Rollen in Grad, Versatz seitlich/hoch/nach hinten in m), s = getroffene Seite:", "",
          "| | Rumpfversatz | Rumpf | Kopf | Kiefer | Standfuss und Haende |", "|---|---|---|---|---|---|",
          "| A | s*0.07 / -0.07 / -0.06 | -10 / -s*8 / -s*26 | -24 / s*24 / -s*20 | -36 | Stuetzhand (-s) 9 cm hoch nach aussen auf x = 0.44 |",
          "| B | -s*0.07 / 0.03 / -0.09 | 12 / s*36 / s*14 | 8 / s*34 / s*18 | -30 | getroffene Hand (s) fliegt nach aussen auf x = 0.80, 42 cm hoch |", "",
          "Arme und Beine loest eine Rueckwaertsrechnung (IK) auf die Auflagepunkte: Was traegt, bleibt stehen.", "",
          "## Fuer den spaeteren Einbau (offen, nicht Teil dieser Probe)", "",
          "- Das Spiel muss Kriechphase und Gewicht waehrend des Taumelns festhalten, sonst passt der Ausgang nicht zum Eingang.",
          "- `GhoulPose` kennt je Glied zwei Winkel; die Arme brauchen zusaetzlich Abspreizen und Schwenken "
          "(Reihenfolge Ry(Schwenken) * Rx(-Heben) * Rz(Abspreizen)). Winkel vorab je Tick backen oder die IK nach `Core` holen.",
          "- Taumeln ersetzt das Zucken (FlinchPitch/FlinchBack); der weisse Treffer-Blitz bleibt.",
          "- Konter (#1087): Nach dem Rueckstoss muss der Ghul noch N Ticks stehen, sonst bleibt fuer Landung und Fangen keine Zeit.",
          "- Armbrust-Skelett: Das Modell auf main hat keine Gelenke und steht schon in Ruhe 2,5 cm ueber dem Boden."]
    z += ["", "Gegenprobe (absichtlich kaputt: Haende schieben ueber den Boden, Rumpf 22 cm tiefer, ein Knie nach hinten durchgeknickt, "
          "Schnappen in einem Tick). Die Messung muss hier ausschlagen:", "",
          "| Ghul | Gleiten mm | IK-Rest mm | tiefste Ecke cm | Sprung gesamt Grad | Sprung ab Tick 1 Grad | Eckenweg cm | Beugung falsch | Ecken im Rumpf/Kopf |",
          "|---|---|---|---|---|---|---|---|---|"]
    for f in ("a", "b"):
        zeile(f"{f.upper()} kaputt 15 Ticks", zusammen(messen_ghul(Bewegung(f, N_MITTE, phase=PHASE0, kaputt=True))))
    z += ["", "Verlauf je Tick, Treffer 15 Ticks aus Phase 3:", "",
          "| Tick | A Gleiten | A tief cm | A Sprung | B Gleiten | B tief cm | B Sprung |", "|---|---|---|---|---|---|---|"]
    a, b = (messen_ghul(Bewegung(f, N_MITTE, phase=PHASE0)) for f in ("a", "b"))
    for za, zb in zip(a, b):
        z.append("| %d | %.1f | %.1f | %.0f | %.1f | %.1f | %.0f |" % (za["t"], za["gleit"], za["tief"], za["sprung"], zb["gleit"], zb["tief"], zb["sprung"]))
    z += ["", "## Armbrust-Skelett (nur ganze Figur und Armbrust, das Modell hat keine Gelenke)", "",
          "Gleiten: Weg der Punkte, auf denen die Figur kippt (beim Konter erst nach der Landung).", "",
          "| Skelett | Gleiten mm | tiefste Ecke cm | Eckenweg cm |", "|---|---|---|---|"]
    for f in ("a", "b"):
        for n, kon in ((N_KURZ, False), (N_LANG, False), (N_MITTE, True)):
            w = messen_skelett(f, n, konter=kon)
            z.append("| %s %s %d | %.1f | %.1f | %.0f |" % (f.upper(), "Konter" if kon else "Treffer", n, w["gleit"], w["tief"], w["weg"]))
        w = messen_skelett(f, N_MITTE, kaputt=True)
        z.append("| %s kaputt 15 | %.1f | %.1f | %.0f |" % (f.upper(), w["gleit"], w["tief"], w["weg"]))
    open(os.path.join(AUS, "messwerte.md"), "w", encoding="utf-8", newline="\n").write("\n".join(z) + "\n")
    print("\n".join(z))


if __name__ == "__main__":
    if ARG.modus == "bild":
        img, _ = szenenbild(ARG.fassung, ARG.n, ARG.szene, ARG.tick, "seite" if ARG.sicht == "seite" else "spieler",
                            10.0 if ARG.sicht == "fern" else 3.0)
        Z.png_schreiben(os.path.join(AUS, "einzelbild.png"), img)
    if ARG.modus in ("messung", "alles"):
        messung()
    if ARG.modus in ("blatt", "alles"):
        blatt()
    if ARG.modus in ("filme", "alles"):
        film_fassung("a")
        film_fassung("b")
        film_vergleich()
        film_skelett()
    if ARG.modus == "film_a":
        film_fassung("a")
    if ARG.modus == "film_b":
        film_fassung("b")
    if ARG.modus == "film_v":
        film_vergleich()
    if ARG.modus == "film_s":
        film_skelett()
