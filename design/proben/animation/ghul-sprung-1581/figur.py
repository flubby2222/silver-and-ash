"""Ghul als Drahtpuppe: Modell lesen, Haltung (20 Werte wie GhoulPosture) in Punkte umrechnen, Arme und Beine auf Auflagepunkte rechnen.
Laeuft mit dem Python von Blender (numpy). Matrizen wie System.Numerics: Punkt ist Zeile, a @ b heisst erst a, dann b."""
import json
import struct
from pathlib import Path

import numpy as np

WURZEL = Path(__file__).resolve().parents[4]
TEILE = ["torso", "head", "jaw", "upper_arm_nx", "forearm_nx", "upper_arm_px", "forearm_px", "thigh_nx", "shin_nx", "thigh_px", "shin_px"]
ELTERN = [-1, 0, 1, 0, 3, 0, 5, -1, 7, -1, 9]
WERTE = ["TorsoPitch", "HeadPitch", "Jaw", "UpperArmLeft", "ForearmLeft", "UpperArmRight", "ForearmRight", "ThighLeft", "ShinLeft",
         "ThighRight", "ShinRight", "SpreadLeft", "SpreadRight", "RootLift", "RootYaw", "TorsoYaw", "TorsoRoll", "HeadYaw", "HeadRoll", "Forward"]
AT = {n: i for i, n in enumerate(WERTE)}
GROESSE = 1.3
ARME = {"L": (3, 4, "UpperArmLeft", "SpreadLeft", "ForearmLeft", -1), "R": (5, 6, "UpperArmRight", "SpreadRight", "ForearmRight", 1)}
BEINE = {"l": (7, 8, "ThighLeft", "ShinLeft"), "r": (9, 10, "ThighRight", "ShinRight")}


def dreh(achse, grad):
    a = np.radians(grad)
    c, s = np.cos(a), np.sin(a)
    m = np.eye(4)
    if achse == "x":
        m[1, 1:3], m[2, 1:3] = (c, s), (-s, c)
    elif achse == "y":
        m[0, 0], m[0, 2], m[2, 0], m[2, 2] = c, -s, s, c
    else:
        m[0, 0:2], m[1, 0:2] = (c, s), (-s, c)
    return m


def schub(v):
    m = np.eye(4)
    m[3, :3] = v
    return m


class Modell:
    def __init__(self, name="ghoul_strong"):
        d = (WURZEL / "assets/models" / f"{name}.glb").read_bytes()
        n = struct.unpack("<I", d[12:16])[0]
        j, b = json.loads(d[20:20 + n]), d[28 + n:]

        def feld(nr):
            a = j["accessors"][nr]
            v = j["bufferViews"][a["bufferView"]]
            typ, zahl = {5126: "<f4", 5123: "<u2", 5125: "<u4", 5121: "u1"}[a["componentType"]], {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}[a["type"]]
            o = v.get("byteOffset", 0) + a.get("byteOffset", 0)
            schritt = v.get("byteStride", 0) or np.dtype(typ).itemsize * zahl
            return np.array([np.frombuffer(b, typ, zahl, o + i * schritt) for i in range(a["count"])])

        self.punkte, self.dreiecke, self.dreh = [], [], []
        knoten = {k["name"]: k for k in j["nodes"] if "mesh" in k}
        for teil in TEILE:
            k = knoten[teil]
            p = j["meshes"][k["mesh"]]["primitives"][0]
            self.punkte.append(feld(p["attributes"]["POSITION"]).astype(float))
            self.dreiecke.append(feld(p["indices"]).reshape(-1, 3).astype(int))
            self.dreh.append(np.array(k.get("translation", [0, 0, 0]), float))
        self.versatz = [self.dreh[i] - (self.dreh[e] if e >= 0 else 0) for i, e in enumerate(ELTERN)]
        self.hand, self.zeh = {}, {}
        self.arm_von, self.arm_bis = ARM_VON, ARM_BIS     # Runde 4 laesst den Oberarm weiter nach hinten
        for s, (_, u, *_r) in ARME.items():
            p = self.punkte[u]
            self.hand[s] = p[p[:, 1] < p[:, 1].min() + .02].mean(0)
        for s, (_, u, *_r) in BEINE.items():
            p = self.punkte[u]
            self.zeh[s] = p[p[:, 2] < p[:, 2].min() + .05].mean(0)

    def rahmen(self, w, nur=None):
        """Je Teil die Matrix Teilraum -> Figurraum (vor Groesse und Ort)."""
        g = dict(zip(WERTE, w))
        d = [dreh("x", -w[i]) for i in range(11)]
        d[0] = dreh("z", g["TorsoRoll"]) @ dreh("y", g["TorsoYaw"]) @ d[0]
        d[1] = dreh("z", g["HeadRoll"]) @ dreh("y", g["HeadYaw"]) @ d[1]
        d[3] = dreh("z", -g["SpreadLeft"]) @ d[3]
        d[5] = dreh("z", g["SpreadRight"]) @ d[5]
        figur = dreh("y", g["RootYaw"]) @ schub([0, g["RootLift"], g["Forward"]])
        f = []
        for i, e in enumerate(ELTERN):
            f.append(d[i] @ schub(self.versatz[i]) @ (figur if e < 0 else f[e]))
        return f

    def ecken(self, w):
        return [p @ f[:3, :3] + f[3, :3] for p, f in zip(self.punkte, self.rahmen(w))]


def spur(schluessel, t):
    """Kurve durch (Tick, Wert[, 'k'nick]): monoton-kubisch, an einem Knick getrennt (Aufprall, Abstoss)."""
    s = [tuple(k) + (("",) if len(k) == 2 else ()) for k in schluessel]
    if t <= s[0][0]:
        return s[0][1]
    if t >= s[-1][0]:
        return s[-1][1]
    i = max(n for n in range(len(s)) if s[n][0] <= t)
    a = i
    while a > 0 and s[a][2] != "k":
        a -= 1
    b = i + 1
    while b < len(s) - 1 and s[b][2] != "k":
        b += 1
    x, y = [k[0] for k in s[a:b + 1]], [k[1] for k in s[a:b + 1]]
    n = len(x)
    st = [(y[k + 1] - y[k]) / (x[k + 1] - x[k]) for k in range(n - 1)]
    m = [0.0] * n
    for k in range(1, n - 1):
        if st[k - 1] * st[k] > 0:
            h0, h1 = x[k] - x[k - 1], x[k + 1] - x[k]
            m[k] = 3 * (h0 + h1) / ((2 * h1 + h0) / st[k - 1] + (h1 + 2 * h0) / st[k])
    # Enden: an einem Knick laeuft die Kurve mit Schwung hinein und hinaus, sonst ruht sie.
    if s[a][2] == "k":
        m[0] = st[0] * (1.5 if n > 2 else 1) - (.5 * m[1] if n > 2 else 0)
    if s[b][2] == "k":
        m[-1] = st[-1] * (1.5 if n > 2 else 1) - (.5 * m[-2] if n > 2 else 0)
    k = i - a
    h = x[k + 1] - x[k]
    u = (t - x[k]) / h
    return ((2 * u**3 - 3 * u**2 + 1) * y[k] + (u**3 - 2 * u**2 + u) * h * m[k] + (-2 * u**3 + 3 * u**2) * y[k + 1] + (u**3 - u**2) * h * m[k + 1])


def _loese(rest, x0, lo, hi, ruhe, zug=2e-6):
    """Kleinste Quadrate mit Grenzen; der leichte Zug zur Ruhe haelt die Beugerichtung der Ruhehaltung."""
    x = np.clip(np.array(x0, float), lo, hi)
    lam = 1e-4

    def voll(v):
        return np.concatenate([rest(v), np.sqrt(zug) * (v - ruhe) / 10])

    r = voll(x)
    for _ in range(60):
        j = np.stack([(voll(x + d) - r) / .05 for d in np.eye(len(x)) * .05], 1)
        while True:
            n = np.clip(x - np.linalg.solve(j.T @ j + lam * np.diag(np.diag(j.T @ j) + 1e-9), j.T @ r), lo, hi)
            rn = voll(n)
            if rn @ rn <= r @ r or lam > 1e6:
                break
            lam *= 5
        fertig = abs(n - x).max() < 1e-4
        if rn @ rn <= r @ r:
            x, r = n, rn
        lam = max(lam / 5, 1e-9)
        if fertig:
            break
    return x


# Ellbogen und Knie sind Scharniere: gestreckt ist der Arm bei -35,6 Grad, das Bein bei 113 Grad. Darueber (Arm) und darunter (Bein) knickt
# der Ellbogen nach hinten und das Knie nach vorn, wie in der Ruhehaltung (Regel 34 der Art-Bible).
ARM_GERADE, BEIN_GERADE = -35.6, 113.


def beuge(w, seite):
    """Wie weit das Gelenk von der Strecke in die richtige Richtung gebeugt ist, in Grad; unter 0 ist es falsch herum."""
    return w[AT[ARME[seite][4]]] - ARM_GERADE if seite in ARME else BEIN_GERADE - w[AT[BEINE[seite][3]]]


ARM_VON, ARM_BIS = np.array([-75., 0., -33.]), np.array([140., 85., 85.])
BEIN_VON, BEIN_BIS = np.array([-95., -45.]), np.array([85., 95.])
STARTS_ARM = [np.array([u, s, f], float) for u in (-55, -20, 20, 60) for s in (12, 45) for f in (-20, 25, 60)]
STARTS_BEIN = [np.array([u, f], float) for u in (-50, -15, 20, 55) for f in (-25, 15, 60)]


def _suche(rest, start, starts, von, bis, frisch):
    """Vom vorigen Tick aus rechnen; geht das nicht auf (oder ist es der erste Tick), von vielen Anfaengen aus, und die naechste Loesung nehmen."""
    null = np.zeros(len(von))
    x = _loese(rest, start, von, bis, null)
    if not frisch and np.linalg.norm(rest(x)) < .003:
        return x
    wahl = [x] + [_loese(rest, s, von, bis, null) for s in starts]

    def guete(v):
        r = np.linalg.norm(rest(v))
        return (max(r - .003, 0) * 1e4 + np.abs(v - start).max())

    return min(wahl, key=guete)


def _hand(mod, w, seite, ziel, hoehe):
    """Abweichung der Hand vom Ziel (x, z) und ihres tiefsten Punkts von hoehe, als Funktion der drei Armwinkel."""
    o, u, *_, sgn = ARME[seite]
    rumpf = mod.rahmen(w)[0]
    p, h = mod.punkte[u], mod.hand[seite]

    def rest(v):
        fo = dreh("z", sgn * v[1]) @ dreh("x", -v[0]) @ schub(mod.versatz[o]) @ rumpf
        fu = dreh("x", -v[2]) @ schub(mod.versatz[u]) @ fo
        k = h @ fu[:3, :3] + fu[3, :3]
        return np.array([k[0] - ziel[0], k[2] - ziel[1], (p @ fu[:3, 1]).min() + fu[3, 1] - hoehe])

    return rest


def arm(mod, w, seite, ziel, start, hoehe=0.0, frisch=False, weit=False, knick=-33.):
    """Winkel (Oberarm, Spreizung, Unterarm), mit denen die Hand ueber ziel (x, z) steht und ihr tiefster Punkt auf hoehe liegt.
    knick: So weit bleibt der Ellbogen mindestens gebeugt (Winkel des Unterarms; 0 ist die Ruhehaltung, -35,6 waere gerade)."""
    rest = _hand(mod, w, seite, ziel, hoehe)
    von = np.array([mod.arm_von[0], mod.arm_von[1] - (25 if weit else 0), knick])
    x = _suche(rest, start, STARTS_ARM, von, mod.arm_bis, frisch)
    return x, np.linalg.norm(rest(x))


def schwung(mod, w, seite, ziel, mitte, hoehe, knick=-33.):
    """Hand in der Luft: nahe an den Winkeln mitte bleiben und dem Ziel nur so weit folgen, wie es der Arm hergibt (25 Grad wiegen 5 cm)."""
    rest = _hand(mod, w, seite, ziel, hoehe)
    return _loese(lambda v: np.concatenate([rest(v), (v - mitte) / 500]), mitte, np.array([mod.arm_von[0], mod.arm_von[1] - 25, knick]), mod.arm_bis, mitte)


def ellbogen(mod, w, seite):
    """Winkel am Ellbogen zwischen Schulter und Klaue in Grad: 180 waere der gestreckte Arm, Ruhehaltung 135 bis 138."""
    o, u, *_ = ARME[seite]
    f = mod.rahmen(w)
    e = f[u][3, :3]
    a, b = f[o][3, :3] - e, mod.hand[seite] @ f[u][:3, :3]
    return float(np.degrees(np.arccos(a @ b / np.linalg.norm(a) / np.linalg.norm(b))))


def bein(mod, w, seite, z, start, hoehe=0.0, frisch=False):
    o, u, *_ = BEINE[seite]
    figur = dreh("y", w[AT["RootYaw"]]) @ schub([0, w[AT["RootLift"]], w[AT["Forward"]]])
    p, h = mod.punkte[u], mod.zeh[seite]
    p = p[p[:, 2] < -.2]   # nur der Fuss traegt, nie das Knie (Regel 35)

    def rest(v):
        fo = dreh("x", -v[0]) @ schub(mod.versatz[o]) @ figur
        fu = dreh("x", -v[1]) @ schub(mod.versatz[u]) @ fo
        k = h @ fu[:3, :3] + fu[3, :3]
        return np.array([k[2] - z, (p @ fu[:3, 1]).min() + fu[3, 1] - hoehe])

    x = _suche(rest, start, STARTS_BEIN, BEIN_VON, BEIN_BIS, frisch)
    return x, np.linalg.norm(rest(x))
