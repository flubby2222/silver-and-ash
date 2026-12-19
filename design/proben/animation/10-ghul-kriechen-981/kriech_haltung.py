"""Bewegungsentwurf Ghul-Kriechen (#981): Haltung je Tick fuer 'heute' und die Fassungen. Reine Rechnung (numpy), laeuft in Blender-Python.

Zeit: 60 Ticks je Sekunde. Der Clip: 0..29 Lauern, 30..119 Kriechen mit 5 m/s (balance.json ghoul.speed), ab 120 Stand und
Ankuendigung (WindUp 0..1 in 30 Ticks, ghoul.windUpTime 0,5 s). Gierwinkel/Rollen sind Zusatz zu Rig.Lift (heute nur Heben um x).

Die Haende werden per 2-Gelenk-Rechnung (Oberarm, Unterarm, nur Heben) so gesetzt, dass ein aufgesetzter Auflagepunkt in der Welt
stehen bleibt (kein Rutschen); Schwung ueber dem Boden mit Bogen. Beine: Zeitplan der Hueft- und Kniewinkel, Schienbein per Suche
so, dass es nicht im Boden steckt.
"""
import math
import numpy as np

TEILE = ["torso", "head", "jaw", "upper_arm_nx", "forearm_nx", "upper_arm_px", "forearm_px", "thigh_nx", "shin_nx", "thigh_px", "shin_px"]
ELTERN = {"torso": None, "head": "torso", "jaw": "head", "upper_arm_nx": "torso", "forearm_nx": "upper_arm_nx",
          "upper_arm_px": "torso", "forearm_px": "upper_arm_px", "thigh_nx": None, "shin_nx": "thigh_nx", "thigh_px": None, "shin_px": "thigh_px"}
PIVOT = LOKAL = None
HAND = {}          # Auflagepunkt der Hand im Unterarm-Raum je Seite
V = 5.0            # m/s, balance.json ghoul.speed
T_LAUF, T_STOP, T_WIND, T_ENDE = 30, 120, 120, 150
WIND_TICKS = 30    # windUpTime 0,5 s
HEUTE_ZYKLEN_JE_M = 0.9   # GhoulAnimations.CrawlCyclesPerMetre

# GhoulPose.cs
JAW_REST = -12.0
CRAWL_ARM, CRAWL_FORE, CRAWL_THIGH = 20.0, -10.0, 12.0
WOUND = {"torso": 34.0, "head": -24.0, "jaw": -38.0, "upper_arm_px": 120.0, "upper_arm_nx": 128.0, "forearm_px": -25.0, "forearm_nx": -20.0}


def rx(d):
    c, s = math.cos(math.radians(d)), math.sin(math.radians(d))
    return np.array([[1, 0, 0, 0], [0, c, -s, 0], [0, s, c, 0], [0, 0, 0, 1]], float)


def ry(d):
    c, s = math.cos(math.radians(d)), math.sin(math.radians(d))
    return np.array([[c, 0, s, 0], [0, 1, 0, 0], [-s, 0, c, 0], [0, 0, 0, 1]], float)


def rz(d):
    c, s = math.cos(math.radians(d)), math.sin(math.radians(d))
    return np.array([[c, -s, 0, 0], [s, c, 0, 0], [0, 0, 1, 0], [0, 0, 0, 1]], float)


def tr(v):
    m = np.eye(4)
    m[:3, 3] = v
    return m


def setze_modell(p, l):
    global PIVOT, LOKAL
    PIVOT, LOKAL = p, l
    for seite in ("nx", "px"):
        v = l["forearm_" + seite]
        tief = v[v[:, 1] < v[:, 1].min() + 0.03 + 0.0]
        # Auflagepunkt: Mitte der tiefsten Ecken des Unterarms (Finger und Handballen) in Ruhe
        absy = v[:, 1] + p["forearm_" + seite][1]
        sel = v[absy < absy.min() + 0.02]
        HAND[seite] = sel.mean(0)
        sv = l["shin_" + seite]
        ZEH[seite] = sv[sv[:, 2] < sv[:, 2].min() + 0.03].mean(0)


ZEH = {}


def toe_welt(F, seite):
    return (F["shin_" + seite] @ np.r_[ZEH[seite], 1])[:3]


def smooth(x):
    x = min(1.0, max(0.0, x))
    return x * x * (3 - 2 * x)


def lerp(a, b, w):
    return a + (b - a) * w


# ------------------------------------------------------------------------------------------------------------------
# Rahmen (wie ghul_kriechen.rahmen), fuer die Haende und die Bodenpruefung gebraucht
# ------------------------------------------------------------------------------------------------------------------
def rahmen(w, W):
    F = {}
    for n in TEILE:
        h, g, r = w[n]
        t = rx(-h) @ ry(g) @ rz(r)
        p = PIVOT[n]
        if ELTERN[n] is None:
            F[n] = W @ tr(p) @ t
        else:
            F[n] = F[ELTERN[n]] @ tr(p - PIVOT[ELTERN[n]]) @ t
    return F


def hand_welt(F, seite):
    return (F["forearm_" + seite] @ np.r_[HAND[seite], 1])[:3]


def min_y(F, namen):
    return min(float((F[n] @ np.c_[LOKAL[n], np.ones(len(LOKAL[n]))].T).T[:, 1].min()) for n in namen)


def ruhe():
    return {n: [0.0, 0.0, 0.0] for n in TEILE} | {"jaw": [JAW_REST, 0.0, 0.0]}


# ------------------------------------------------------------------------------------------------------------------
# Weg und Phase der Figur (wahre Position aus dem Core: Geschwindigkeit springt von 0 auf 5 m/s)
# ------------------------------------------------------------------------------------------------------------------
def z_wahr(t):
    """Strecke in m nach t Ticks (Tick t liefert die Position nach dem Tick: Tick 30 ist der erste mit Fahrt)."""
    return V / 60.0 * (min(t, T_STOP) - T_LAUF + 1) if t >= T_LAUF else 0.0


def windup(t):
    return min(1.0, max(0.0, (t - T_WIND) / WIND_TICKS))


def augen_schritt(w):
    """GhoulEyes: Ankuendigung in Drittel, je eine Stufe Blutrot (Zeilen 3, 5, 6 der Hauptpalette)."""
    if w <= 0:
        return None
    k = min(2, int(w * 3 + 1e-4))
    return [(150, 20, 30), (200, 30, 40), (225, 58, 48)][k]


# ------------------------------------------------------------------------------------------------------------------
# heute: Spiegel von GhoulPose.Angles + GhoulViews (Kriechen = sin, Ein/Aus ohne Uebergang)
# ------------------------------------------------------------------------------------------------------------------
def heute(t):
    moving = T_LAUF <= t < T_STOP
    phase = (min(max(t, T_LAUF), T_STOP) - T_LAUF + (1 if t >= T_LAUF else 0)) * V / 60.0 * HEUTE_ZYKLEN_JE_M * 2 * math.pi if t >= T_LAUF else 0.0
    crawl = 1.0 if moving else 0.0
    w = windup(t)
    r = math.sin(phase) * crawl
    l = -r
    a = {"torso": WOUND["torso"] * w, "head": WOUND["head"] * w, "jaw": JAW_REST + (WOUND["jaw"] - JAW_REST) * w,
         "upper_arm_nx": WOUND["upper_arm_nx"] * w + CRAWL_ARM * l, "forearm_nx": WOUND["forearm_nx"] * w + CRAWL_FORE * l,
         "upper_arm_px": WOUND["upper_arm_px"] * w + CRAWL_ARM * r, "forearm_px": WOUND["forearm_px"] * w + CRAWL_FORE * r,
         "thigh_nx": CRAWL_THIGH * r, "shin_nx": 0.0, "thigh_px": CRAWL_THIGH * l, "shin_px": 0.0}
    return {"winkel": {n: [a[n], 0.0, 0.0] for n in TEILE}, "z": z_wahr(t), "figur": np.eye(4), "augen": augen_schritt(w), "windup": w,
            "kriechen": crawl}


def augen_matrix(vz):
    """Auge in der Figur (Ruhehaltung), wie GhoulViews.EyeBoxesInFigure: Kopfmitte (0, 0.81, 0.34), 14 Grad nach oben, 10 Grad gerollt."""
    kopf = np.array([0.0, 0.81, 0.34])
    tilt, roll = math.radians(14), math.radians(10)
    up = np.array([math.sin(roll), math.cos(roll) * math.cos(tilt), -math.sin(tilt) * math.cos(roll)])
    up /= np.linalg.norm(up)
    fw = np.array([0.0, math.sin(tilt), math.cos(tilt)])
    fw = fw - up * fw.dot(up)
    fw /= np.linalg.norm(fw)
    side = np.cross(up, fw)
    side /= np.linalg.norm(side)
    mitte = kopf + up * (-0.005) + side * (0.032 * vz) + fw * 0.052
    m = np.eye(4)
    m[:3, 0], m[:3, 1], m[:3, 2], m[:3, 3] = side, up, fw, mitte
    return m


# ------------------------------------------------------------------------------------------------------------------
# Neue Fassungen: Gangmaschine
# ------------------------------------------------------------------------------------------------------------------
HAND_RUHE_Z = None       # Welt-z des Auflagepunktes der Hand in der Ruhe (Figur bei z = 0), beim ersten Aufruf gesetzt
CLAMP_Y = 0.004          # tiefster erlaubter Punkt der Haende und Beine (m ueber dem Boden)


def ik_arm(seite, torso_w, ziel_yz, start, spreiz=0.0):
    """Oberarm- und Unterarmhub (Grad), so dass der Auflagepunkt der Hand bei (y, z) = ziel_yz liegt (Welt). Gauss-Newton."""
    pa, pf, pt = PIVOT["upper_arm_" + seite], PIVOT["forearm_" + seite], PIVOT["torso"]
    a = np.array(start, float)

    def fk(a1, a2):
        fa = torso_w @ tr(pa - pt) @ rx(-a1) @ rz(spreiz)
        ff = fa @ tr(pf - pa) @ rx(-a2)
        return (ff @ np.r_[HAND[seite], 1])[:3]

    for _ in range(30):
        p = fk(*a)
        r = np.array([ziel_yz[0] - p[1], ziel_yz[1] - p[2]])
        if abs(r).max() < 2e-4:
            break
        J = np.zeros((2, 2))
        for i in range(2):
            b = a.copy()
            b[i] += 0.5
            q = fk(*b)
            J[:, i] = [(q[1] - p[1]) / 0.5, (q[2] - p[2]) / 0.5]
        da = np.linalg.solve(J.T @ J + 1e-5 * np.eye(2), J.T @ r)
        a = a + np.clip(da, -20, 20)
    return a


def ik_bein(seite, W, ziel_yz, start):
    """Hueft- und Kniewinkel (Grad), so dass die Zehenspitze bei (y, z) = ziel_yz liegt. Oberschenkel haengt an der Figur."""
    pt, ps = PIVOT["thigh_" + seite], PIVOT["shin_" + seite]
    a = np.array(start, float)

    def fk(a1, a2):
        ft = W @ tr(pt) @ rx(-a1)
        fs = ft @ tr(ps - pt) @ rx(-a2)
        return (fs @ np.r_[ZEH[seite], 1])[:3]

    for _ in range(30):
        p = fk(*a)
        r = np.array([ziel_yz[0] - p[1], ziel_yz[1] - p[2]])
        if abs(r).max() < 2e-4:
            break
        J = np.zeros((2, 2))
        for i in range(2):
            b = a.copy()
            b[i] += 0.5
            q = fk(*b)
            J[:, i] = [(q[1] - p[1]) / 0.5, (q[2] - p[2]) / 0.5]
        da = np.linalg.solve(J.T @ J + 1e-4 * np.eye(2), J.T @ r)
        a = a + np.clip(da, -15, 15)
    return a


# ------------------------------------------------------------------------------------------------------------------
# Runde 2: Beugerichtung festhalten. Die Gauss-Newton-Suche kennt zwei Loesungen (Ellbogen/Knie vorn oder hinten) und sprang in Runde 1
# beim Schwung auf die falsche: Ellbogen vorn-oben. Hier gilt die Beugerichtung der Ruhehaltung des Modells (Ellbogen hinten, Knie vorn).
# ------------------------------------------------------------------------------------------------------------------
def _beuge(P):
    """Vorzeichenbehafteter Beugewinkel (Grad) in der Seitenebene (y, z) an der Mitte von P = (Wurzel, Gelenk, Ende)."""
    u = P[1][1:] - P[0][1:]
    f = P[2][1:] - P[1][1:]
    return math.degrees(math.atan2(u[0] * f[1] - u[1] * f[0], float(u @ f)))


def arm_punkte(seite, torso_w, a, spreiz=0.0):
    pa, pf, pt = PIVOT["upper_arm_" + seite], PIVOT["forearm_" + seite], PIVOT["torso"]
    fa = torso_w @ tr(pa - pt) @ rx(-a[0]) @ rz(spreiz)
    ff = fa @ tr(pf - pa) @ rx(-a[1])
    return [(fa @ np.r_[0, 0, 0, 1.0])[:3], (ff @ np.r_[0, 0, 0, 1.0])[:3], (ff @ np.r_[HAND[seite], 1])[:3]]


def bein_punkte(seite, W, a):
    pt, ps = PIVOT["thigh_" + seite], PIVOT["shin_" + seite]
    ft = W @ tr(pt) @ rx(-a[0])
    fs = ft @ tr(ps - pt) @ rx(-a[1])
    return [(ft @ np.r_[0, 0, 0, 1.0])[:3], (fs @ np.r_[0, 0, 0, 1.0])[:3], (fs @ np.r_[ZEH[seite], 1])[:3]]


def _gn_zweig(punkte, start, ziel, lam, klemme, s0, minw):
    """Gauss-Newton wie oben, aber jede Annahme eines Schritts muss die Beugerichtung s0 (+1/-1) mit mindestens minw Grad halten."""
    def ok(a):
        b = _beuge(punkte(a))
        return b * s0 >= minw

    def pos(a):
        return punkte(a)[2]
    a = np.array(start, float)
    if not ok(a):                                   # falsche Seite: von Beugungen der richtigen Seite neu beginnen
        besser = None
        for b2 in (-10, 10, -25, 25, -45, 45, -70, 70, -95, 95):
            c = np.array([a[0], b2], float)
            if ok(c):
                if besser is None or abs(c[1] - a[1]) < abs(besser[1] - a[1]):
                    besser = c
        a = besser if besser is not None else a
    for _ in range(40):
        p = pos(a)
        r = np.array([ziel[0] - p[1], ziel[1] - p[2]])
        if abs(r).max() < 2e-4:
            break
        J = np.zeros((2, 2))
        for i in range(2):
            b = a.copy()
            b[i] += 0.5
            q = pos(b)
            J[:, i] = [(q[1] - p[1]) / 0.5, (q[2] - p[2]) / 0.5]
        da = np.clip(np.linalg.solve(J.T @ J + lam * np.eye(2), J.T @ r), -klemme, klemme)
        if ok(a + da):
            a = a + da
            continue
        # Schritt wuerde auf die falsche Seite kippen: Gelenk an der Grenze festhalten, nur die Wurzel nachfuehren
        lo, hi = a[1], a[1] + da[1]
        for _ in range(30):
            mid = 0.5 * (lo + hi)
            if ok(np.array([a[0], mid])):
                lo = mid
            else:
                hi = mid
        a = np.array([a[0] + da[0] * 0.5, lo])
        for _ in range(12):                              # 1-D Gauss-Newton auf der Wurzel bei festem Gelenk
            p = pos(a)
            r = np.array([ziel[0] - p[1], ziel[1] - p[2]])
            if abs(r).max() < 2e-4:
                break
            b = a.copy()
            b[0] += 0.5
            q = pos(b)
            j = np.array([(q[1] - p[1]) / 0.5, (q[2] - p[2]) / 0.5])
            a[0] += float(np.clip((j @ r) / (j @ j + 1e-9), -klemme, klemme))
        break
    return a


def ik_arm2(seite, torso_w, ziel_yz, start, spreiz, s0, minw=8.0):
    return _gn_zweig(lambda a: arm_punkte(seite, torso_w, a, spreiz), start, ziel_yz, 1e-5, 20, s0, minw)


def ik_bein2(seite, W, ziel_yz, start, s0, minw=8.0):
    return _gn_zweig(lambda a: bein_punkte(seite, W, a), start, ziel_yz, 1e-4, 15, s0, minw)


def pitch_fuer(hoch, schulter_y):
    """Rumpfnicken (Grad, negativ = vorn runter), bei dem der Schulterdrehpunkt auf der Hoehe schulter_y liegt, wenn die Huefte um hoch angehoben ist."""
    d = PIVOT["upper_arm_px"] - PIVOT["torso"]
    best = None
    for h in np.arange(-60.0, 20.0, 0.05):
        y = PIVOT["torso"][1] + hoch + math.cos(math.radians(h)) * d[1] + math.sin(math.radians(h)) * d[2]
        if best is None or abs(y - schulter_y) < best[0]:
            best = (abs(y - schulter_y), h)
    return float(best[1])


def ruhe_beugung():
    """Vorzeichen der Beugung in der Ruhehaltung des Modells: (Arm, Bein) je Seite."""
    F0 = rahmen({n: tuple(v) for n, v in ruhe().items()}, np.eye(4))
    return {sd: (_beuge(arm_punkte(sd, F0["torso"], (0, 0))), _beuge(bein_punkte(sd, np.eye(4), (0, 0)))) for sd in ("nx", "px")}


class Entwurf:
    """Parameter einer Fassung. Alle Laengen in m, Winkel in Grad, Zeiten in Ticks."""
    name = ""
    C = 20.0                 # Ticks je Zyklus (jede Hand einmal)
    reach_f = 0.30           # Auflagepunkt der Hand beim Aufsetzen, relativ zur Ruhe (m nach vorn)
    reach_r = -0.30          # und beim Abheben
    lift = 0.14              # Hoehe der Hand im Schwung (m)
    lift_pow = 1.0           # Form des Hubs (sin^p): >1 spitzer
    ease = "glatt"           # Verlauf des Schwungs: glatt | schnapp | sinus
    hold = 0.0               # Anteil des Schwungs, in dem die Hand gehoben "lauert", bevor sie zupackt (nur schnapp)
    off = 0.5                # Versatz der zweiten Hand in Zyklen (0,5 = diagonal gleichmaessig)
    roll = 4.0               # Rumpf neigt sich zur Stuetzseite (Grad)
    yaw = 5.0                # Schultern drehen gegen die Huefte (Grad)
    yaw_hip = 0.5            # Anteil, den die Huefte gegenlaeuft
    pitch = 3.0              # Rumpf nickt je Aufsetzen (Grad)
    pitch_off = 0.0
    kopf_gegen = 0.8         # Anteil der Rumpfdrehung (Gier, Rolle), den der Kopf ausgleicht (Blick bleibt auf dem Ziel)
    kopf_nick = 3.0
    kopf_lag = 2.0           # Ticks, um die der Kopf hinter dem Rumpf herlaeuft
    bob = 0.015              # Auf und Ab des Rumpfes je Aufsetzen (m)
    tief = 0.0               # Rumpf dauerhaft tiefer (m)
    surge = 0.0              # Vor und Zurueck des Rumpfes gegen die wahre Position (m, Amplitude je Zyklus)
    surge_ph = 0.0
    spreiz = 0.0             # Oberarme nach aussen (Grad Rollen)
    bein_amp = 12.0          # Huefthub (Grad)
    bein_off = 6.0
    bein_lag = 0.12          # Zyklen, um die das Bein hinter der Hand der Gegenseite her ist
    leg_f = 0.20             # Zehenspitze beim Aufsetzen relativ zur Ruhe (m nach vorn)
    leg_r = -0.20
    leg_lift = 0.07          # Hoehe der Zehe im Schwung
    kiefer = 5.0             # Kieferschlag mit dem Schritt
    anlauf = 8.0             # Ticks, in denen Rumpfbewegung und Gewicht einsetzen
    auslauf = 8.0            # Ticks Uebergang in den Stand
    lauern_nick = 1.2        # Atmen im Stand (Grad)
    lauern_kopf = 9.0        # Kopf tastet im Stand (Grad gieren)
    # Runde 2
    fix = False              # Beugerichtung festhalten (Ellbogen hinten, Knie vorn)
    hoch = 0.0               # Hueften dauerhaft hoeher (m), Kriechen auf den Fuessen statt auf den Knien
    schulter_y = None        # Soll-Hoehe des Schulterdrehpunkts im Kriechen (m); setzt Rumpfnicken so, dass die Schultern dort bleiben
    leg_z = 0.0              # Zehen sitzen so viel weiter vorn (unter der Huefte), m
    kopf_hebt = 0.8          # Anteil des Rumpfnickens, den der Kopf ausgleicht


ENTWUERFE = {}
_CACHE = {}


def lauern(e, t):
    """Stand: langsames Atmen, Kopf tastet die Umgebung ab, Kiefer zuckt selten. Zeitgeber: Tick."""
    atem = math.sin(2 * math.pi * t / 96.0)
    kopf_g = e.lauern_kopf * math.sin(2 * math.pi * t / 180.0 + 0.6) * (0.6 + 0.4 * math.sin(2 * math.pi * t / 53.0))
    w = ruhe()
    w["torso"][0] = e.lauern_nick * atem
    w["head"] = [-0.6 * e.lauern_nick * atem + 2.0 * math.sin(2 * math.pi * t / 130.0), kopf_g, 1.5 * math.sin(2 * math.pi * t / 180.0 + 0.6)]
    w["jaw"][0] = JAW_REST - 3.0 * max(0.0, math.sin(2 * math.pi * t / 71.0)) ** 3
    return w


def ease_fn(e, s):
    if e.ease == "glatt":
        return smooth(s)
    if e.ease == "sinus":
        return 0.5 - 0.5 * math.cos(math.pi * s)
    # schnapp: erst lauern (hold), dann schnell zupacken (steile Kurve), am Ende weich
    s2 = min(1.0, max(0.0, (s - e.hold) / (1.0 - e.hold)))
    return 1 - (1 - s2) ** 2


class Hand:
    """Ereignisse einer Hand in Zyklen phi. Erst steht sie in der Ruhe, hebt beim ersten Abheben (spaetestens, wenn die Reichweite nach hinten
    erreicht ist), setzt dann im Takt (Versatz) auf. Standphase ds Zyklen, Schwungphase 1 - ds."""

    def __init__(self, rf, rr, versatz, stride):
        self.ds = (rf - rr) / stride
        f0 = min(versatz, -rr / stride)
        self.lifts = [f0] + [versatz + k for k in range(1, 60)]
        self.plants = [versatz + (1.0 - self.ds) + k for k in range(0, 60)]
        if self.plants[0] <= f0 + 0.15:
            self.plants[0] = f0 + 0.15

    def zustand(self, phi):
        """(steht, k, s): steht -> auf Platz k (-1 = Ruhe); sonst im Schwung von Platz k-1 nach k mit Anteil s."""
        if phi < self.lifts[0]:
            return True, -1, 0.0
        for k in range(len(self.lifts) - 1):
            if phi < self.plants[k]:
                return False, k, (phi - self.lifts[k]) / (self.plants[k] - self.lifts[k])
            if phi < self.lifts[k + 1]:
                return True, k, 0.0
        return True, len(self.lifts) - 2, 0.0


def phi_zu_tick(stride, phi):
    return (T_LAUF - 1) + phi * stride / (V / 60.0)


def bahn(e):
    """Haltung je Tick 0..T_ENDE fuer die Fassung e (Liste von Zustandsdicts)."""
    global HAND_RUHE_Z
    stride = V * e.C / 60.0
    ruhe_w = ruhe()
    F0 = rahmen({n: tuple(v) for n, v in ruhe_w.items()}, np.eye(4))
    HAND_RUHE_Z = {s: float(hand_welt(F0, s)[2]) for s in ("nx", "px")}
    HAND_RUHE_Y = {s: float(hand_welt(F0, s)[1]) for s in ("nx", "px")}
    seiten = {"nx": Hand(e.reach_f, e.reach_r, 0.0, stride), "px": Hand(e.reach_f, e.reach_r, e.off, stride)}
    beine = {"nx": Hand(e.leg_f, e.leg_r, e.off + e.bein_lag, stride), "px": Hand(e.leg_f, e.leg_r, e.bein_lag, stride)}
    TOE_Z = {sd: float(toe_welt(F0, sd)[2]) + e.leg_z for sd in ("nx", "px")}
    zweig = ruhe_beugung() if e.fix else None
    pitch_off = e.pitch_off if e.schulter_y is None else pitch_fuer(e.hoch, e.schulter_y)
    TOE_Y = {sd: float(toe_welt(F0, sd)[1]) for sd in ("nx", "px")}
    warm_b = {"nx": [0.0, 0.0], "px": [0.0, 0.0]}
    # Bodenmitte der Standphase: wann die px-Hand ihre Standphase hat, fuer die Rumpfrollen
    ph_plant = {s: (h.plants[1] % 1.0) for s, h in seiten.items()}  # Aufsetzphase im Zyklus
    ph_lift = {s: (h.lifts[2] % 1.0) for s, h in seiten.items()}
    ph_mitte = {s: (ph_lift[s] - h.ds / 2.0) % 1.0 for s, h in seiten.items()}
    liste = []
    warm = {"nx": [20.0, -10.0], "px": [20.0, -10.0]}
    y_plant = {s: HAND_RUHE_Y[s] for s in seiten}
    prev_ground_adj = {"nx": 0.0, "px": 0.0}
    for t in range(0, T_ENDE + 1):
        w_move = 1.0 if T_LAUF <= t < T_STOP else 0.0
        zw = z_wahr(t)
        phi = (V / 60.0 * (t - T_LAUF + 1)) / stride if t >= T_LAUF else 0.0
        gew = smooth((t - T_LAUF + 1) / e.anlauf) * (1.0 - smooth((t - (T_STOP - 1)) / e.auslauf)) if t >= T_LAUF else 0.0
        wnd = windup(t)
        # Stand: Lauern; ueberblendet mit der Gangpose
        w_stand = lauern(e, t)
        winkel = {n: list(w_stand[n]) for n in TEILE}
        fig = np.eye(4)
        augen = augen_schritt(wnd)
        if t >= T_LAUF:
            g_aus = 1.0 - smooth((t - (T_STOP - 1)) / e.auslauf)
            # Rumpfbewegung (alle Anteile mit gew)
            def pulse(ph):
                return phi - ph
            rollen = -e.roll * (math.cos(2 * math.pi * (phi - ph_mitte["px"])) * 0.5 - math.cos(2 * math.pi * (phi - ph_mitte["nx"])) * 0.5) * 2
            gier = -e.yaw * math.cos(2 * math.pi * (phi - ph_plant["px"])) * 0.5 + e.yaw * math.cos(2 * math.pi * (phi - ph_plant["nx"])) * 0.5
            nick = pitch_off + e.pitch * math.cos(2 * math.pi * 2 * (phi - ph_plant["nx"]))
            bob = e.bob * (0.5 + 0.5 * math.cos(2 * math.pi * 2 * (phi - ph_plant["nx"]) + math.pi))
            surge = e.surge * math.sin(2 * math.pi * (phi + e.surge_ph))
            z_vis = zw + surge * gew
            fig = tr([0, bob * gew + e.hoch * gew, z_vis - zw]) @ ry(-e.yaw_hip * gier * gew)
            tors = [nick * gew + w_stand["torso"][0] * (1 - gew), gier * gew * (1 + 0.0), rollen * gew]
            winkel["torso"] = tors
            phi_k = phi - e.kopf_lag * V / 60.0 / stride
            gier_k = -e.yaw * math.cos(2 * math.pi * (phi_k - ph_plant["px"])) * 0.5 + e.yaw * math.cos(2 * math.pi * (phi_k - ph_plant["nx"])) * 0.5
            roll_k = -e.roll * (math.cos(2 * math.pi * (phi_k - ph_mitte["px"])) * 0.5 - math.cos(2 * math.pi * (phi_k - ph_mitte["nx"])) * 0.5) * 2
            winkel["head"] = [e.kopf_nick * math.cos(2 * math.pi * 2 * (phi_k - ph_plant["nx"] + 0.1)) * gew - nick * (e.kopf_hebt if e.fix else 0.4) * gew,
                              (-e.kopf_gegen * gier_k + 0.0) * gew + w_stand["head"][1] * (1 - gew) + e.yaw_hip * gier * gew * (-e.kopf_gegen) * 0,
                              -e.kopf_gegen * roll_k * gew]
            winkel["jaw"] = [JAW_REST - e.kiefer * (0.5 + 0.5 * math.cos(2 * math.pi * 2 * (phi - ph_plant["nx"]))) * gew, 0.0, 0.0]
            # Welt der Figur fuer die Haende: Position z_vis, Rumpf wie oben
            W = tr([0, bob * gew + e.hoch * gew, z_vis]) @ ry(-e.yaw_hip * gier * gew)
            F = rahmen({n: tuple(v) for n, v in winkel.items()}, W)
            torso_w = F["torso"]
            for sd in ("nx", "px"):
                h = seiten[sd]
                steht, k, s = h.zustand(phi)
                zr = HAND_RUHE_Z[sd]

                def platz(kk):
                    """Welt-z des Auflagepunktes k (-1 = Ruhe)."""
                    if kk < 0:
                        return zr
                    tp = phi_zu_tick(stride, h.plants[kk])
                    zpv = z_wahr(tp) + e.surge * math.sin(2 * math.pi * (h.plants[kk] + e.surge_ph))
                    return zr + e.reach_f + zpv if True else 0
                if steht:
                    zt = platz(k)
                    yt = 0.0
                else:
                    z0, z1 = platz(k - 1), platz(k)
                    zt = z0 + (z1 - z0) * ease_fn(e, s)
                    yt = e.lift * (math.sin(math.pi * s) ** e.lift_pow)
                zt = zr + zw + (zt - zr - zw) * g_aus
                yt *= g_aus
                # Auflagepunkt y: so setzen, dass die tiefste Ecke des Unterarms CLAMP_Y trifft
                y_ziel = HAND_RUHE_Y[sd] + yt + prev_ground_adj[sd]
                sp = (e.spreiz if sd == "px" else -e.spreiz)
                for _ in range(3):
                    a12 = ik_arm2(sd, torso_w, (y_ziel, zt), warm[sd], sp, math.copysign(1, zweig[sd][0])) if e.fix else ik_arm(sd, torso_w, (y_ziel, zt), warm[sd], sp)
                    Wt = {n: tuple(v) for n, v in winkel.items()}
                    Wt["upper_arm_" + sd] = (a12[0], 0.0, sp)
                    Wt["forearm_" + sd] = (a12[1], 0.0, 0.0)
                    F2 = rahmen(Wt, W)
                    my = min_y(F2, ["forearm_" + sd])
                    fehler = CLAMP_Y - my
                    if abs(fehler) < 0.001 or (not steht and fehler < 0):
                        break
                    y_ziel += fehler
                prev_ground_adj[sd] = y_ziel - HAND_RUHE_Y[sd] - yt
                warm[sd] = [float(a12[0]), float(a12[1])]
                winkel["upper_arm_" + sd] = [float(a12[0]), 0.0, sp * gew]
                winkel["forearm_" + sd] = [float(a12[1]), 0.0, 0.0]
            # Beine: Zehe wird wie die Hand in der Welt aufgesetzt (Diagonale zur Hand der Gegenseite mit Verzug)
            for sd in ("nx", "px"):
                h = beine[sd]
                steht, k, sph = h.zustand(phi)

                def platz_b(kk):
                    if kk < 0:
                        return TOE_Z[sd]
                    tp = phi_zu_tick(stride, h.plants[kk])
                    return TOE_Z[sd] + e.leg_f + z_wahr(tp) + e.surge * math.sin(2 * math.pi * (h.plants[kk] + e.surge_ph))
                if steht:
                    zt, yt = platz_b(k), 0.0
                else:
                    z0, z1 = platz_b(k - 1), platz_b(k)
                    zt = z0 + (z1 - z0) * (0.5 - 0.5 * math.cos(math.pi * sph))
                    yt = e.leg_lift * math.sin(math.pi * sph)
                zt = TOE_Z[sd] + zw + (zt - TOE_Z[sd] - zw) * g_aus
                yt *= g_aus
                y_ziel = TOE_Y[sd] + yt
                for _ in range(3):
                    a12 = ik_bein2(sd, W, (y_ziel, zt), warm_b[sd], math.copysign(1, zweig[sd][1])) if e.fix else ik_bein(sd, W, (y_ziel, zt), warm_b[sd])
                    Wt = {n: tuple(v) for n, v in winkel.items()}
                    Wt["thigh_" + sd] = (a12[0], 0.0, 0.0)
                    Wt["shin_" + sd] = (a12[1], 0.0, 0.0)
                    my = min_y(rahmen(Wt, W), ["shin_" + sd, "thigh_" + sd])
                    fehler = CLAMP_Y - my
                    if abs(fehler) < 0.001 or (not steht and fehler < 0):
                        break
                    y_ziel += fehler
                warm_b[sd] = [float(a12[0]), float(a12[1])]
                winkel["thigh_" + sd] = [float(a12[0]), 0.0, 0.0]
                winkel["shin_" + sd] = [float(a12[1]), 0.0, 0.0]
        # Ankuendigung (WindUp): wie heute, Gewicht der Gangpose ist dann 0 (Stand)
        if wnd > 0.0:
            for n in TEILE:                       # Atmen und Kopftasten laufen zur Ankuendigung hin aus
                for i in (0, 1, 2):
                    if not (i == 0 and n in WOUND):
                        winkel[n][i] *= (1 - wnd)
            for n, v in WOUND.items():
                winkel[n][0] = winkel[n][0] * (1 - wnd) + v * wnd
            winkel["jaw"][0] = winkel["jaw"][0] * (1 - wnd) + WOUND["jaw"] * wnd
        liste.append({"winkel": winkel, "z": zw, "figur": fig, "augen": augen, "windup": wnd, "kriechen": gew})
    return liste


def _e(**kw):
    e = Entwurf()
    for k, v in kw.items():
        setattr(e, k, v)
    return e


# A "Pirsch": schwere, bedachte Diagonale, Gewicht wandert, Kopf bleibt auf dem Ziel
ENTWUERFE["a"] = _e(name="Pirsch", C=18.0, reach_f=0.34, reach_r=-0.30, lift=0.13, lift_pow=1.0, ease="sinus", roll=5.0, yaw=6.0, pitch=2.5,
                    kopf_gegen=0.9, kopf_lag=3.0, bob=0.02, bein_lag=0.12, leg_f=0.20, leg_r=-0.20, leg_lift=0.06, kiefer=4)
# B "Zerren": ungleichmaessig, schnappt mit Haenden vor und zieht nach; Rumpf ruckt mit; Beine schleifen mit Verzug
ENTWUERFE["b"] = _e(name="Zerren", C=14.0, reach_f=0.42, reach_r=-0.18, lift=0.20, lift_pow=0.6, ease="schnapp", hold=0.35, off=0.5, roll=3.0, yaw=9.0,
                    pitch=5.0, kopf_gegen=0.6, kopf_lag=1.5, bob=0.03, surge=0.04, surge_ph=0.2, bein_lag=0.3, leg_f=0.16, leg_r=-0.26, leg_lift=0.11, kiefer=9, tief=0.02)
# C "Echse": breit gespreizte Arme, grosse Rumpfwellen, tief am Boden, Kopf pendelt mit
ENTWUERFE["c"] = _e(name="Echse", C=24.0, reach_f=0.40, reach_r=-0.36, lift=0.10, lift_pow=1.4, ease="glatt", roll=7.0, yaw=11.0, pitch=1.5,
                    kopf_gegen=0.35, kopf_lag=4.0, bob=0.012, tief=0.03, spreiz=14.0, bein_lag=0.08, leg_f=0.24, leg_r=-0.24, leg_lift=0.05, kiefer=3)


# ---- Runde 2: Grundlage A Pirsch; Beugerichtung festgehalten; Hueften hoeher, Kriechen auf den Fuessen ----
_A = dict(name="Pirsch", C=18.0, reach_f=0.34, reach_r=-0.30, lift=0.13, lift_pow=1.0, ease="sinus", roll=5.0, yaw=6.0, pitch=2.5,
          kopf_gegen=0.9, kopf_lag=3.0, bob=0.02, bein_lag=0.12, leg_f=0.20, leg_r=-0.20, leg_lift=0.06, kiefer=4)
# E: nur die Ellbogen (und Knie) richtig herum, sonst wie Runde 1 (zum direkten Vergleich)
ENTWUERFE["e"] = _e(**_A, fix=True)
# H1: Hueften etwas hoeher (Schultern bleiben auf der Hoehe von heute), auf den Fuessen
ENTWUERFE["h1"] = _e(**_A, fix=True, hoch=0.12, schulter_y=0.67, leg_z=0.10, anlauf=10.0, auslauf=12.0, kopf_hebt=0.8)
# H2: Hueften deutlich hoeher
ENTWUERFE["h2"] = _e(**_A, fix=True, hoch=0.26, schulter_y=0.67, leg_z=0.20, anlauf=10.0, auslauf=12.0, kopf_hebt=0.8)


def lauf(vname, t):
    if vname == "heute":
        return heute(t)
    if vname not in _CACHE:
        _CACHE[vname] = bahn(ENTWUERFE[vname])
    return _CACHE[vname][t]
