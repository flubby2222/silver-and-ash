"""Tod des Gruftwaechters, zwei Fassungen (Probe #1264), auf warden_r6.glb.

A "Kniefall": Treffer, beide Knie schlagen auf, kurzes Haengen am Stab, dann vornueber aufs Gesicht;
              der Stab kippt zur Seite, die Laterne schlaegt zuletzt auf.
B "Am Stab":  faellt auf ein Knie und haelt sich mit beiden Haenden am Stab, sackt ab, der Stab rutscht
              weg und er kippt auf die linke Seite (im Bild links).

Die Glieder bleiben die des Modells; Knie und Ellbogen beugen nur in die Richtung der Ruhehaltung (Ferse
und Faust bestimmen die Lage, das Gelenk folgt), die Ruestung haelt den Koerper zusammen.

Aufruf (Blender-Python):  python waechter.py <Repository> <Zielordner> [A B]
"""
import os
import sys

import numpy as np

import gemeinsam as g

TICKS = 100

TEILE = ["torso", "head", "eyes", "tabard", "thigh_l", "shin_l", "foot_l", "thigh_r", "shin_r", "foot_r",
         "upper_arm_l", "forearm_l", "hand_l", "upper_arm_r", "forearm_r", "hand_r", "pole", "lantern"]
NR = {n: i for i, n in enumerate(TEILE)}
LIFT = 0.0065538   # wie CryptWardenSwing.FootLift: die Figur steht im Spiel so viel tiefer


class Waechter:
    def __init__(self, repo):
        teile = g.lade_glb(os.path.join(repo, "assets", "models", "warden_r6.glb"))
        datei = {n: (p, e, i) for n, p, e, i in teile}
        self.pivot = np.array([datei[n][0] for n in TEILE]) - np.array([0, LIFT, 0])
        self.ecken = [datei[n][1] - np.array([0, LIFT, 0]) - self.pivot[k] for k, n in enumerate(TEILE)]
        self.idx = [datei[n][2] for n in TEILE]
        self.p = {n: self.pivot[i] for i, n in enumerate(TEILE)}
        self.stabfuss = np.array([self.p["pole"][0], 0.0, self.p["pole"][2]])


# ---------------------------------------------------------------- Verlaeufe
def kurve(punkte, t):
    """punkte: (tick, wert[, art]). art gilt fuer den Weg zu diesem Punkt: 'in' beschleunigt, 'out' bremst,
    'io' beides, 'lin' gleichmaessig. Vor dem ersten und nach dem letzten Punkt steht der Wert."""
    if t <= punkte[0][0]:
        return np.array(punkte[0][1], float)
    for a, b in zip(punkte, punkte[1:]):
        if t <= b[0]:
            u = (t - a[0]) / (b[0] - a[0])
            art = b[2] if len(b) > 2 else "io"
            if art == "in":
                u = u ** 1.8
            elif art == "out":
                u = 1 - (1 - u) ** 2
            elif art == "fall":
                # Beschleunigt wie ein Fall und faengt sich in den letzten 20 % (das Gewicht gibt nach, statt zu klacken).
                u = u * u / 0.8 if u <= 0.8 else 0.8 + 2 * (u - 0.8) - (u - 0.8) ** 2 / 0.2
            elif art == "io":
                u = u * u * (3 - 2 * u)
            return np.array(a[1], float) * (1 - u) + np.array(b[1], float) * u
    return np.array(punkte[-1][1], float)


def dreh(gier=0.0, nick=0.0, roll=0.0):
    """Gier um y, Nick um x (+ = nach vorn), Roll um z (+ = Oberkoerper nach -x)."""
    return g.matrix(g.q_mal(g.q_mal(g.q_y(gier), g.q_x(nick)), g.q_z(roll)))


def zweiglied(start, ziel, l1, l2, pol, weich_ab=None):
    """Gelenkpunkt und erreichtes Ende einer Kette mit zwei Gliedern; das Gelenk weicht nach pol aus."""
    spanne = ziel - start
    d = np.linalg.norm(spanne)
    achse = spanne / d
    if weich_ab is not None:
        # Nahe der Streckung bremst die Reichweite weich ab, sonst schnappt der Ellbogen von Tick zu Tick.
        a, rest = weich_ab * (l1 + l2), (0.999 - weich_ab) * (l1 + l2)
        if d > a:
            d = a + rest * (1 - np.exp(-(d - a) / rest))
    d = min(max(d, abs(l1 - l2) + 1e-4), l1 + l2 - 1e-4)
    pol = pol - achse * np.dot(achse, pol)
    pol = pol / np.linalg.norm(pol)
    entlang = (d * d + l1 * l1 - l2 * l2) / (2 * d)
    gelenk = start + achse * entlang + pol * np.sqrt(max(l1 * l1 - entlang * entlang, 0))
    return gelenk, start + achse * d


def ausrichten(eltern, ruhe, neu):
    """Drehung eines Glieds: wie das Elternteil, dann die kuerzeste Drehung auf die neue Richtung."""
    return g.matrix(g.q_zwischen(eltern @ ruhe, neu)) @ eltern


# ---------------------------------------------------------------- Haltung
def ruhepol(p, a, b, c):
    """Wohin das Gelenk b in der Ruhehaltung aus der Linie a-c ausweicht (damit Tick 0 genau die Datei ist)."""
    achse = (p[c] - p[a]) / np.linalg.norm(p[c] - p[a])
    v = p[b] - p[a]
    v = v - achse * np.dot(achse, v)
    return v / np.linalg.norm(v)


def ellbogenpol(vz):
    """Anatomische Beugerichtung der Ellbogen im Rumpf: nach hinten und aussen (vz: -1 links, +1 rechts)."""
    v = np.array([vz * 0.8, -0.2, -0.6])
    return v / np.linalg.norm(v)


def weich(a, b, t):
    u = min(max((t - a) / (b - a), 0.0), 1.0)
    return u * u * (3 - 2 * u)


def stelle(w, h):
    """h: Werte dieses Ticks. Liefert je Teil (Drehung, Ort des Drehpunkts)."""
    p = w.p
    R = [np.eye(3)] * len(TEILE)
    ort = [np.zeros(3)] * len(TEILE)

    def setze(name, drehung, wo):
        R[NR[name]] = drehung
        ort[NR[name]] = wo

    becken = dreh(*h["bdreh"])
    ursprung = p["torso"]
    mitte = (p["thigh_l"] + p["thigh_r"]) / 2
    # Die Huefte fuehrt: das Becken sitzt darueber, egal wie es gedreht ist.
    becken_ort = h["huefte"] - becken @ (mitte - ursprung)

    def am_becken(name):
        return becken_ort + becken @ (p[name] - ursprung)

    rumpf = becken @ dreh(*h["rumpf"])
    setze("torso", rumpf, becken_ort)

    def am(name, eltern):
        return ort[NR[eltern]] + R[NR[eltern]] @ (p[name] - p[eltern])

    kopf = rumpf @ dreh(*h["kopf"])
    setze("head", kopf, am("head", "torso"))
    setze("eyes", kopf, am("eyes", "head"))

    # Stab zuerst: die Faeuste richten sich nach ihm.
    if h["stab"] is not None:
        fuss, richtung, winkel = h["stab"]
        achse = np.cross([0, 1, 0], richtung)
        stab = g.matrix(g.q_achse(achse, winkel)) if winkel else np.eye(3)
        pol_ort = fuss + stab @ (p["pole"] - w.stabfuss)
        setze("pole", stab, pol_ort)
        setze("lantern", stab, pol_ort + stab @ (p["lantern"] - p["pole"]))

    # Beine: Ferse gegeben, Knie nach vorn (vom Koerper aus).
    for s in ("l", "r"):
        huefte = am_becken("thigh_" + s)
        ziel = h["ferse_" + s]
        o = np.linalg.norm(p["shin_" + s] - p["thigh_" + s])
        u = np.linalg.norm(p["foot_" + s] - p["shin_" + s])
        vorn = np.array([0.0, 0.0, 1.0])
        misch = h["knie_misch"]
        pol = becken @ (ruhepol(p, "thigh_" + s, "shin_" + s, "foot_" + s) * (1 - misch) + vorn * misch)
        if misch > 0:
            # Beim Fallen weicht das Knie zu seinem Liegeplatz am Boden hin aus: so bleibt es dort, waehrend die Huefte
            # darueber wandert (kein Schwenk zur Seite).
            platz = np.array([np.sign(p["thigh_" + s][0]) * 0.26, 0.17, 0.55]) - (huefte + ziel) / 2
            pol = pol * (1 - misch) + platz / np.linalg.norm(platz) * misch
        fussdreh = dreh(*h["fuss_" + s])
        knie, ende = zweiglied(huefte, ziel, o, u, pol)
        halt = h.get("knie_halt_" + s)
        if halt is not None and halt[1] > 0:
            # Runde 2: das aufliegende Knie bleibt liegen - bei fast ganz gefaltetem Bein springt die Loesung sonst.
            knie = knie * (1 - halt[1]) + halt[0] * halt[1]
            knie = huefte + (knie - huefte) / np.linalg.norm(knie - huefte) * o
            ende = knie + (ziel - knie) / np.linalg.norm(ziel - knie) * u
        r1 = ausrichten(becken, p["shin_" + s] - p["thigh_" + s], knie - huefte)
        setze("thigh_" + s, r1, huefte)
        r2 = ausrichten(r1, p["foot_" + s] - p["shin_" + s], ende - knie)
        setze("shin_" + s, r2, knie)
        setze("foot_" + s, fussdreh, ende)

    # Der Wappenrock ist starr: er nimmt die mittlere Drehung der Oberschenkel mit (die Beine bleiben darunter).
    mittel = g.slerp(g.q_aus_matrix(R[NR["thigh_l"]]), g.q_aus_matrix(R[NR["thigh_r"]]), 0.5)
    rock = g.matrix(g.slerp(g.q_aus_matrix(becken), mittel, 0.5))
    ort_rock = am("tabard", "torso")
    anteil = h.get("rock_huefte", 0.0)
    if anteil:
        # Runde 2: der Rock haengt an der Huefte und geht mit den Oberschenkeln - so schneidet er beim Knien nicht ein.
        achse = (am_becken("thigh_l") + am_becken("thigh_r")) / 2
        mit = g.matrix(mittel)
        ort_rock = ort_rock * (1 - anteil) + (achse + mit @ (p["tabard"] - mitte)) * anteil
        rock = g.matrix(g.slerp(g.q_aus_matrix(rock), mittel, anteil))
    setze("tabard", rock, ort_rock)

    # Arme: Gelenkwinkel am Rumpf, darueber gemischt ein Faustziel (Welt), darueber der Griff am Stab.
    for s, vz in (("l", -1), ("r", 1)):
        schulter = am("upper_arm_" + s, "torso")
        o = np.linalg.norm(p["forearm_" + s] - p["upper_arm_" + s])
        u = np.linalg.norm(p["hand_" + s] - p["forearm_" + s])
        weit = max(0.9, np.linalg.norm(p["hand_" + s] - p["upper_arm_" + s]) / (o + u))
        vor, ab, ell = h["arm_" + s]
        ob = rumpf @ g.matrix(g.q_mal(g.q_z(vz * ab), g.q_x(-vor)))
        un = ob @ g.matrix(g.q_x(-ell))
        ziel = schulter + ob @ (p["forearm_" + s] - p["upper_arm_" + s]) + un @ (p["hand_" + s] - p["forearm_" + s])
        if h["faust_" + s] is not None:
            punkt, anteil = h["faust_" + s]
            # Liegt das Ziel ausser Reichweite, zieht die Faust nur auf einen Punkt mit leicht gebeugtem Ellbogen:
            # an der Streckung schnappt der Ellbogen sonst von Tick zu Tick.
            weg = punkt - schulter
            d, frei, ende_bei = np.linalg.norm(weg), 0.7 * (o + u), 0.93 * (o + u)
            if d > frei:
                d_weich = frei + (ende_bei - frei) * (1 - np.exp(-(d - frei) / (ende_bei - frei)))
                punkt = schulter + weg * d_weich / d
            ziel = ziel * (1 - anteil) + punkt * anteil
        am_stab = h["griff_" + s]     # 0..1: wie fest die Faust am Stab ist
        if am_stab > 0:
            stab = R[NR["pole"]]

            def gp(versatz):
                return ort[NR["pole"]] + stab @ (p["hand_r"] + [0, versatz, 0] - p["pole"])

            # Wird der Weg weit, rutscht die Faust am Schaft ein Stueck auf die Schulter zu (stetig, hoechstens 18 cm);
            # was dann noch fehlt, bremst die weiche Reichweite ab.
            plan = float(h["griffort_" + s][1])
            schaft = stab @ np.array([0.0, 1.0, 0.0])
            zur_schulter = float((schulter - gp(0.0)) @ schaft)
            zu_weit = min(max((np.linalg.norm(gp(plan) - schulter) - 0.92 * (o + u)) / 0.25, 0.0), 1.0)
            plan = plan + float(np.clip(zur_schulter - plan, -0.18, 0.18)) * zu_weit
            ziel = ziel * (1 - am_stab) + gp(plan) * am_stab
        anat = h["pol_misch"]
        richt = ellbogenpol(vz) if h["pol_" + s] is None else np.asarray(h["pol_" + s], float)
        richt = richt / np.linalg.norm(richt)
        pol = rumpf @ (ruhepol(p, "upper_arm_" + s, "forearm_" + s, "hand_" + s) * (1 - anat) + richt * anat)
        for _ in range(6):
            ell_punkt, ende = zweiglied(schulter, ziel, o, u, pol, weich_ab=weit)
            r1 = ausrichten(rumpf, p["forearm_" + s] - p["upper_arm_" + s], ell_punkt - schulter)
            r2 = ausrichten(r1, p["hand_" + s] - p["forearm_" + s], ende - ell_punkt)
            hand = r2
            if am_stab > 0:
                hand = g.matrix(g.slerp(g.q_aus_matrix(r2), g.q_aus_matrix(R[NR["pole"]]), am_stab))
            if h["handdreh_" + s] is not None:
                hand = g.matrix(g.slerp(g.q_aus_matrix(hand), g.q_aus_matrix(dreh(*h["handdreh_" + s][:3])), h["handdreh_" + s][3]))
            tief = (w.ecken[NR["hand_" + s]] @ hand.T + ende)[:, 1].min()
            tief = min(tief, (w.ecken[NR["forearm_" + s]] @ r2.T + ell_punkt)[:, 1].min())
            if tief >= -0.002 or am_stab > 0.5:
                break
            ziel = ziel + np.array([0.0, -tief, 0.0])
        setze("upper_arm_" + s, r1, schulter)
        setze("forearm_" + s, r2, ell_punkt)
        setze("hand_" + s, hand, ende)

    return R, ort


def tiefpunkt(w, R, ort, namen):
    return min((w.ecken[NR[n]] @ R[NR[n]].T + ort[NR[n]])[:, 1].min() for n in namen)


KOERPER = [n for n in TEILE if n not in ("pole", "lantern", "foot_l", "foot_r", "tabard")]


def stabwinkel(t, los, start, omega, ende, prall=0.12):
    """Der Stab kippt wie ein Stab um seinen Fuss: Winkel von der Senkrechten in Grad."""
    winkel, w = start, omega
    for tick in range(int(los), int(t)):
        w += 6.4 * np.sin(np.radians(winkel)) / 60
        if winkel > ende - 10 and w > 0.8:
            w *= 0.78      # der Laternenkaefig und die Huelse geben nach: kein Anschlag in einem Tick
        winkel += np.degrees(w) / 60
        if winkel >= ende:
            winkel = ende
            w = -prall * w if w > 0.5 else 0.0
    return winkel


def auflagewinkel(w, richtung):
    """Winkel, bei dem Stabfuss und Laterne zugleich aufliegen."""
    ecken = np.vstack([w.ecken[NR[n]] + w.pivot[NR[n]] - w.stabfuss for n in ("pole", "lantern")])
    unten = np.arange(len(w.ecken[NR["pole"]]))
    achse = np.cross([0, 1, 0], richtung)
    for winkel in np.arange(70.0, 100.0, 0.1):
        p = ecken @ g.matrix(g.q_achse(achse, winkel)).T
        fuss = p[unten][w.ecken[NR["pole"]][:, 1] < w.ecken[NR["pole"]][:, 1].min() + 0.05][:, 1].min()
        kopf = p[len(unten):][:, 1].min()
        if kopf <= fuss:
            return float(winkel)
    return 90.0


def fuss_an_zehe(w, seite, winkel, schritt=(0.0, 0.0, 0.0)):
    """Der Fuss dreht um seine Zehenspitze (die liegt, rutscht also nicht); schritt versetzt die Zehe."""
    ferse = w.p["foot_" + seite]
    ecken = w.ecken[NR["foot_" + seite]] + w.pivot[NR["foot_" + seite]]
    unten = ecken[ecken[:, 1] < ecken[:, 1].min() + 0.03]
    zehe = np.array([ferse[0], unten[:, 1].min(), unten[:, 2].max()])
    return zehe + np.asarray(schritt, float) + dreh(*winkel) @ (ferse - zehe)


# ---------------------------------------------------------------- Fassungen
def grund(w, t):
    p = w.p
    return {
        "huefte": (p["thigh_l"] + p["thigh_r"]) / 2,
        "knie_misch": weich(4, 24, t),
        "pol_misch": weich(4, 30, t),
        "stab": None, "griff_l": 0.0, "griff_r": 0.0, "griffort_l": np.zeros(3), "griffort_r": np.zeros(3),
        "faust_l": None, "faust_r": None, "handdreh_l": None, "handdreh_r": None, "pol_l": None, "pol_r": None,
    }


def stehen(w):
    return (w.p["thigh_l"] + w.p["thigh_r"]) / 2


def plan_A(w, t):
    """Kniefall: Treffer, in beide Knie, haengen, vornueber aufs Gesicht; der Stab kippt nach aussen."""
    h = grund(w, t)
    s0 = stehen(w)
    o = np.linalg.norm(w.p["shin_l"] - w.p["thigh_l"])
    knie = np.array([0.0, 0.175, 0.53])

    def um_knie(neigung, x=0.0):
        # Huefte auf dem Kreis um die liegenden Knie (neigung > 0: nach vorn gekippt).
        a = np.radians(neigung)
        return knie + [x, o * np.cos(a), o * np.sin(a)]

    # Bis die Knie liegen ein gerader Weg; danach ein Kreis um die liegenden Knie (Neigung des Oberschenkels, + = nach
    # vorn). Die Neigung wird gemischt, nicht der Ort: eine Sehne durch den Kreis wuerde die Knie verschieben.
    if t < 31:
        h["huefte"] = kurve([(0, s0), (8, s0 + [0.0, -0.01, -0.05]), (14, s0 + [0.0, -0.07, 0.0]), (31, um_knie(-34), "fall")], t)
    else:
        h["huefte"] = um_knie(float(kurve([(31, -34), (36, -29), (40, -33), (44, -24), (68, 52, "fall"), (73, 48), (79, 52)], t)))
    h["bdreh"] = kurve([(0, [0, 0, 0]), (8, [3, -4, 1]), (18, [0, 2, 0]), (31, [-4, 8, -2], "fall"),
                        (44, [-4, 14, -3]), (68, [-6, 66, -4], "fall"), (73, [-6, 63, -4]), (79, [-6, 66, -4])], t)
    h["rumpf"] = kurve([(0, [0, 0, 0]), (8, [6, -9, 2]), (16, [3, -2, 1]), (30, [0, -6, 0]), (35, [0, 14, 0]),
                        (44, [2, 8, 2]), (66, [4, 16, 4], "fall"), (72, [4, 22, 4]), (78, [4, 18, 4])], t)
    h["kopf"] = kurve([(0, [0, 0, 0]), (7, [-6, -22, 0]), (17, [0, 6, 0]), (29, [0, -14, 0]), (40, [6, 30, 0]),
                       (45, [10, 24, 0]), (64, [18, -8, 0]), (71, [34, -24, 0]), (82, [44, -18, 0])], t)
    h["rock"] = float(kurve([(0, 0.0), (44, 0.0), (68, 1.0)], t))
    for s, seit in (("l", -1), ("r", 1)):
        h["fuss_" + s] = kurve([(0, [0, 0, 0]), (12, [0, 0, 0]), (30, [seit * 3, 46, 0]), (80, [seit * 3, 46, 0])], t)
        h["ferse_" + s] = fuss_an_zehe(w, s, h["fuss_" + s])

    richtung = np.array([0.96, 0.0, 0.28])
    richtung /= np.linalg.norm(richtung)
    flach = auflagewinkel(w, richtung)
    if t <= 36:
        winkel = float(kurve([(0, 0.0), (8, -2.0), (18, 1.0), (30, -2.0), (33, 3.0), (36, 5.0, "in")], t))
    else:
        winkel = stabwinkel(t, 36, 5.0, 1.0, flach)
    h["stab"] = (w.stabfuss, richtung, winkel)
    h["griff_r"] = float(kurve([(0, 1.0), (32, 1.0), (44, 0.0)], t))
    h["griffort_r"] = kurve([(0, [0, 0, 0]), (14, [0, 0, 0]), (30, [0, -0.25, 0]), (44, [0, -0.35, 0])], t)

    h["arm_r"] = kurve([(0, [0, 0, 0]), (8, [10, 5, 8]), (20, [6, 6, 20]), (36, [24, 10, 36]), (50, [50, 24, 30])], t)
    h["arm_l"] = kurve([(0, [0, 0, 0]), (8, [-14, 14, 14]), (18, [-4, 10, 10]), (30, [16, 14, 26]), (37, [4, 10, 12]),
                        (46, [26, 18, 30])], t)
    # Die Haende kommen neben den Kopf und bleiben, wo sie aufschlagen.
    h["faust_r"] = (np.array([0.84, float(kurve([(40, 0.60), (58, 0.55), (74, 0.125, "fall")], t)), 2.02]), weich(40, 62, t))
    h["faust_l"] = (np.array([-0.86, float(kurve([(40, 0.60), (60, 0.55), (75, 0.125, "fall")], t)), 1.92]), weich(42, 64, t))
    h["handdreh_r"] = [0, 85, 0, weich(48, 66, t)]
    h["handdreh_l"] = [0, 85, 0, weich(50, 67, t)]
    return h


def plan_B(w, t):
    """Letzte Wache: zieht den Stab vor sich, bricht auf beide Knie und stirbt an ihn gelehnt; er bleibt knien."""
    h = grund(w, t)
    s0 = stehen(w)
    o = np.linalg.norm(w.p["shin_l"] - w.p["thigh_l"])
    knie = np.array([0.0, 0.175, 0.53])

    def um_knie(neigung, x=0.0):
        a = np.radians(neigung)
        return knie + [x, o * np.cos(a), o * np.sin(a)]

    if t < 32:
        h["huefte"] = kurve([(0, s0), (8, s0 + [0.0, -0.01, -0.05]), (16, s0 + [0.0, -0.06, 0.0]), (32, um_knie(-22), "fall")], t)
    else:
        neig = kurve([(32, [-22, 0]), (37, [-17, 0]), (43, [-22, 0]), (56, [-27, 0]), (76, [-34, -0.06], "fall"),
                      (81, [-32, -0.06]), (87, [-34, -0.07])], t)
        h["huefte"] = um_knie(float(neig[0]), float(neig[1]))
    h["bdreh"] = kurve([(0, [0, 0, 0]), (8, [3, -4, 1]), (32, [0, 10, 0], "fall"), (56, [2, 10, 2]), (78, [4, 12, 5], "fall")], t)
    h["rumpf"] = kurve([(0, [0, 0, 0]), (8, [6, -9, 2]), (18, [2, 4, -2]), (32, [0, 4, 0]), (37, [0, 18, 0]),
                        (46, [0, 10, 0]), (56, [2, 14, 2]), (76, [4, 28, 7], "fall"), (81, [4, 25, 6]), (87, [4, 28, 8])], t)
    h["kopf"] = kurve([(0, [0, 0, 0]), (7, [-6, -22, 0]), (18, [0, 6, 0]), (31, [0, -12, 0]), (42, [0, 24, 0]),
                       (50, [4, 4, 0]), (58, [4, 2, 0]), (70, [10, 46, 10], "fall"), (76, [10, 39, 8]), (84, [12, 44, 12])], t)
    h["rock"] = 0.0
    for s, seit in (("l", -1), ("r", 1)):
        h["fuss_" + s] = kurve([(0, [0, 0, 0]), (14, [0, 0, 0]), (32, [seit * 3, 46, 0]), (80, [seit * 3, 46, 0])], t)
        h["ferse_" + s] = fuss_an_zehe(w, s, h["fuss_" + s])

    # Der Stab: in Tick 8-22 angehoben und vor die Mitte gesetzt, dann lehnt er zu ihm (-z).
    richtung = np.array([0.0, 0.0, -1.0])
    neu = np.array([0.34, 0.0, 1.50])
    fuss = kurve([(0, w.stabfuss), (8, w.stabfuss), (18, (w.stabfuss + neu) / 2 + [0, 0.12, 0]), (30, neu)], t)
    winkel = float(kurve([(0, 0.0), (10, 0.0), (28, 6.0), (35, 12.0), (42, 9.0), (56, 10.0), (76, 16.0, "fall"),
                          (81, 14.5), (87, 16.0)], t))
    h["stab"] = (fuss, richtung, winkel)
    h["griff_r"] = 1.0
    h["griffort_r"] = kurve([(0, [0, 0, 0]), (26, [0, 0.0, 0]), (56, [0, -0.04, 0]), (76, [0, -0.16, 0], "in")], t)
    h["griff_l"] = float(kurve([(0, 0.0), (12, 0.0), (28, 1.0), (56, 1.0), (82, 0.0)], t))
    h["griffort_l"] = np.array([0.0, 0.24, 0.0])
    h["arm_l"] = kurve([(0, [0, 0, 0]), (8, [-14, 14, 14]), (16, [24, 6, 44]), (58, [30, 8, 40]), (78, [8, 14, 18]),
                        (84, [14, 16, 34]), (90, [10, 15, 30])], t)
    h["arm_r"] = kurve([(0, [0, 0, 0]), (8, [10, 5, 8])], t)
    h["pol_r"] = (1.0, -0.5, -0.1)     # am Stab: Ellbogen nach aussen, sonst geht der Unterarm durch die Brust
    h["pol_l"] = (-1.0, -0.5, -0.1)
    return h


PLAENE = {"A": plan_A, "B": plan_B}


def rechne(w, fassung):
    plan = PLAENE[fassung]
    roh = []
    for t in range(TICKS + 1):
        R, ort = stelle(w, plan(w, t))
        roh.append((R, ort))
    # Nichts im Boden: den Koerper so weit heben, wie sein tiefster Punkt (ohne Fuesse, Stab, Rock) darunter liegt.
    hub = np.array([max(0.0, -tiefpunkt(w, R, ort, KOERPER)) for R, ort in roh])
    hub = np.array([hub[max(0, i - 3):i + 4].max() for i in range(len(hub))])
    hub = np.convolve(np.pad(hub, 3, mode="edge"), np.ones(7) / 7, mode="valid")
    bilder = np.zeros((TICKS + 1, len(TEILE), 7))
    for t in range(TICKS + 1):
        h = plan(w, t)
        h["huefte"] = h["huefte"] + np.array([0, hub[t], 0])
        R, ort = stelle(w, h)
        for i, n in enumerate(TEILE):
            bilder[t, i] = [*ort[i], *g.q_aus_matrix(R[i])]
        # Fuesse und Stab einzeln auf den Boden bringen (ein liegender Stab sinkt auch, bis er aufliegt).
        for gruppe in (["foot_l"], ["foot_r"], ["pole", "lantern"], ["tabard"]):
            tief = tiefpunkt(w, R, ort, gruppe)
            anteil = 0.0
            if gruppe[0] == "pole":
                anteil = min(max((h["stab"][2] - 40) / 40, 0.0), 1.0)
            if tief < 0 or anteil > 0:
                for n in gruppe:
                    bilder[t, NR[n], 1] -= tief if tief < 0 else tief * anteil
        # Vorzeichen der Quaternionen stetig halten
        if t:
            for i in range(len(TEILE)):
                if np.dot(bilder[t, i, 3:], bilder[t - 1, i, 3:]) < 0:
                    bilder[t, i, 3:] *= -1
    return bilder, hub


def schreibe(w, bilder, pfad):
    teile = [(n, np.full(len(w.ecken[i]), i)) for i, n in enumerate(TEILE)]
    # Ursprung = Drehpunkt der Datei; die Orte der Tabelle tragen die Senkung um LIFT schon in sich.
    g.schreibe(pfad, w.pivot + np.array([0, LIFT, 0]), teile, bilder)


if __name__ == "__main__":
    repo, ziel = sys.argv[1], sys.argv[2]
    os.makedirs(ziel, exist_ok=True)
    w = Waechter(repo)
    for name in sys.argv[3:] or ["A", "B"]:
        bilder, hub = rechne(w, name)
        schreibe(w, bilder, os.path.join(ziel, f"waechter_{name}.tod"))
        print(name, "Hub max %.3f bei Tick %d" % (hub.max(), int(hub.argmax())))
        for t in (0, 30, 45, 60, TICKS):
            z = []
            for i, n in enumerate(TEILE):
                pts = w.ecken[i] @ g.matrix(bilder[t, i, 3:]).T + bilder[t, i, :3]
                z.append((n, pts[:, 1].min(), pts[:, 2].max()))
            print("  Tick %3d" % t, " ".join("%s:%.2f/%.2f" % v for v in z if v[0] in ("head", "hand_l", "hand_r", "shin_l", "shin_r", "lantern", "torso")))
