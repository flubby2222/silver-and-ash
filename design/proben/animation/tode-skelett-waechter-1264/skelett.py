"""Tod des Armbrust-Skeletts, zwei Fassungen (Probe #1264).

Das Modell hat keine Gelenke (fuenf Teile um den Ursprung), aber jeder Knochen ist ein eigenes Stueck Netz.
Diese Probe fasst die Stuecke zu Knochen zusammen (KNOCHEN), bewegt das Gerippe zuerst gelenkig (Knie nach
vorn, Fuesse stehen) und laesst die Knochen dann einzeln als starre Koerper fallen (Boden und Knochen
gegeneinander). Ergebnis: eine Tabelle je Tick wie beim Ghul, kein Zufall zur Laufzeit.

Aufruf (Blender-Python):  python skelett.py <Repository> <Zielordner>
"""
import os
import sys

import numpy as np

import gemeinsam as g

TICKS = 90          # Laenge der Tabelle
RUHE_AB = 74        # ab hier wird gebremst, ab TICKS-6 steht alles
UNTER = 16          # Unterschritte je Tick

# Name: (Teil, Stuecknummern). Reihenfolge = Koerpernummer.
KNOCHEN = [
    ("schaedel", [("skelett", [0, 1, 2, 3])]),
    ("kiefer", [("skelett", [4])]),
    ("brust", [("skelett", [5, 6, 9, 10, 11, 12, 13, 19, 26, 28, 29]), ("ausruestung", [3])]),
    ("becken", [("skelett", [30, 31, 34]), ("ausruestung", [6])]),
    ("oberarm_r", [("skelett", [7])]),
    ("unterarm_r", [("skelett", [23, 24])]),
    ("hand_r", [("skelett", [14, 15, 16, 17, 18, 22])]),
    ("oberarm_l", [("skelett", [8])]),
    ("unterarm_l", [("skelett", [25, 27])]),
    ("hand_l", [("skelett", [20, 21])]),
    ("oberschenkel_r", [("skelett", [32])]),
    ("oberschenkel_l", [("skelett", [33])]),
    ("schienbein_r", [("skelett", [35])]),
    ("schienbein_l", [("skelett", [36])]),
    ("fuss_r", [("skelett", [37])]),
    ("fuss_l", [("skelett", [38])]),
    ("armbrust", [("armbrust", None), ("sehne", None)]),
    ("koecher", [("ausruestung", [0, 1, 2, 5])]),
    ("schulterstueck", [("ausruestung", [4])]),
    ("schurz", [("stoff", [0])]),
    ("lappen_r", [("stoff", [1])]),
    ("lappen_l", [("stoff", [2])]),
]
NR = {name: i for i, (name, _) in enumerate(KNOCHEN)}
OHNE_STOSS = {"schurz", "lappen_r", "lappen_l"}   # Stoff stoesst nicht an Knochen
# Regie: tief unten drehen sich diese Stuecke sanft in die Lage, in der man sie liegen sieht (Staerke in 1/s^2).
# "flach": die duennste Richtung des Stuecks zeigt nach oben. "gesicht": der Schaedel blickt zum Spieler.
LEGEN = {"armbrust": ("flach", 45), "schurz": ("flach", 40), "lappen_r": ("flach", 30), "lappen_l": ("flach", 30),
         "schaedel": ("gesicht", 30)}


class Gerippe:
    def __init__(self, repo):
        datei = os.path.join(repo, "assets", "models", "crossbow_skeleton_rest.glb")
        teile = g.lade_glb(datei)
        self.teile = {n: (e, i) for n, _, e, i in teile}
        inseln = {n: g.inseln(e, i) for n, (e, i) in self.teile.items()}
        # Je Teil: Koerpernummer je Ecke.
        self.zuordnung = {n: np.full(len(e), -1) for n, (e, i) in self.teile.items()}
        for nummer, (_, liste) in enumerate(KNOCHEN):
            for teil, stuecke in liste:
                ecken, idx = self.teile[teil]
                for s in (stuecke if stuecke is not None else range(len(inseln[teil]))):
                    for t in inseln[teil][s]:
                        self.zuordnung[teil][idx[3 * t:3 * t + 3]] = nummer
        for n, z in self.zuordnung.items():
            assert (z >= 0).all(), f"Ecken ohne Knochen in {n}"
        self.punkte = []
        for nummer in range(len(KNOCHEN)):
            p = np.vstack([self.teile[n][0][z == nummer] for n, z in self.zuordnung.items() if (z == nummer).any()])
            self.punkte.append(np.unique(np.round(p, 5), axis=0))
        self.mitte = np.array([(p.max(0) + p.min(0)) / 2 for p in self.punkte])
        self.r = [p - c for p, c in zip(self.punkte, self.mitte)]

    def ende(self, name, oben):
        """Gelenkpunkt: Mitte der obersten (oder untersten) Ecken eines Knochens."""
        p = self.punkte[NR[name]]
        y = p[:, 1]
        rand = y > y.max() - 0.035 if oben else y < y.min() + 0.035
        return p[rand].mean(0)

    def teilnamen(self):
        return list(self.teile.keys())


# ---------------------------------------------------------------- gelenkiger Teil
def verlauf(schluessel, t):
    """Stueckweise kubisch (flach an Wendepunkten) durch (tick, werte...)."""
    k = np.array(schluessel, float)
    x, werte = k[:, 0], k[:, 1:]
    t = min(max(t, x[0]), x[-1])
    i = min(max(int(np.searchsorted(x, t, "right")) - 1, 0), len(x) - 2)
    h = x[i + 1] - x[i]
    u = (t - x[i]) / h

    def steigung(j):
        if j == 0 or j == len(x) - 1:
            return np.zeros(werte.shape[1])
        a = (werte[j] - werte[j - 1]) / (x[j] - x[j - 1])
        b = (werte[j + 1] - werte[j]) / (x[j + 1] - x[j])
        return np.where(a * b > 0, 2 * a * b / np.where(a + b == 0, 1, a + b), 0)

    m0, m1 = steigung(i) * h, steigung(i + 1) * h
    u2, u3 = u * u, u * u * u
    return (2 * u3 - 3 * u2 + 1) * werte[i] + (u3 - 2 * u2 + u) * m0 + (-2 * u3 + 3 * u2) * werte[i + 1] + (u3 - u2) * m1


class Haltung:
    """Vorwaertskette: liefert je Knochen (Drehung, Verschiebung) mit p' = R p + v."""

    def __init__(self, ger):
        self.ger = ger
        self.gelenk = {
            "becken": np.array([0.0, 0.99, -0.01]),
            "brust": np.array([0.0, 1.06, -0.045]),
            "schaedel": np.array([0.0, 1.67, 0.02]),
            "kiefer": np.array([0.0, 1.70, 0.07]),
        }
        for s in "rl":
            self.gelenk["oberarm_" + s] = ger.ende("oberarm_" + s, True)
            self.gelenk["unterarm_" + s] = ger.ende("oberarm_" + s, False)
            self.gelenk["huefte_" + s] = ger.ende("oberschenkel_" + s, True)
            self.gelenk["knie_" + s] = (ger.ende("oberschenkel_" + s, False) + ger.ende("schienbein_" + s, True)) / 2
            self.gelenk["knoechel_" + s] = ger.ende("schienbein_" + s, False)

    def __call__(self, dy, dz, becken_neig, brust_neig, kopf_neig, seit=0.0, dreh=0.0, arm=0.0, ell=0.0, kiefer=0.0):
        ger = self.ger
        aus = {}

        def um(punkt, q, eltern=(np.eye(3), np.zeros(3))):
            """Kind: erst um punkt drehen (in Ruhelage), dann wie das Elternteil."""
            re, ve = eltern
            r = g.matrix(q)
            v = punkt - r @ punkt
            return re @ r, re @ v + ve

        rb, vb = um(self.gelenk["becken"], g.q_mal(g.q_y(dreh), g.q_x(becken_neig)))
        vb = vb + np.array([0.0, dy, dz])
        aus["becken"] = (rb, vb)
        brust = um(self.gelenk["brust"], g.q_mal(g.q_z(seit), g.q_x(brust_neig - becken_neig)), (rb, vb))
        aus["brust"] = brust
        aus["koecher"] = brust
        aus["schulterstueck"] = brust
        kopf = um(self.gelenk["schaedel"], g.q_mal(g.q_z(-seit * 1.5), g.q_x(kopf_neig - brust_neig)), brust)
        aus["schaedel"] = kopf
        aus["kiefer"] = um(self.gelenk["kiefer"], g.q_x(kiefer), kopf)
        for s, vz in (("r", -1), ("l", 1)):
            ober = um(self.gelenk["oberarm_" + s], g.q_mal(g.q_z(vz * arm), g.q_x(-arm * 0.4)), brust)
            unter = um(self.gelenk["unterarm_" + s], g.q_x(ell), ober)
            aus["oberarm_" + s] = ober
            aus["unterarm_" + s] = unter
            aus["hand_" + s] = unter
        aus["armbrust"] = aus["hand_l"]

        # Beine: Fuss steht, Knie beugt nach vorn (+z).
        for s in "rl":
            huefte = rb @ self.gelenk["huefte_" + s] + vb
            knoechel = self.gelenk["knoechel_" + s]
            knie0 = self.gelenk["knie_" + s]
            o = np.linalg.norm(knie0 - self.gelenk["huefte_" + s])
            u = np.linalg.norm(knoechel - knie0)
            spanne = knoechel - huefte
            laenge = min(np.linalg.norm(spanne), o + u - 1e-4)
            achse = spanne / np.linalg.norm(spanne)
            vor = np.array([(-0.18 if s == "r" else 0.18), 0.0, 1.0])
            vor -= achse * np.dot(achse, vor)
            vor /= np.linalg.norm(vor)
            entlang = (laenge * laenge + o * o - u * u) / (2 * laenge)
            knie = huefte + achse * entlang + vor * np.sqrt(max(o * o - entlang * entlang, 0))
            q1 = g.q_zwischen(knie0 - self.gelenk["huefte_" + s], knie - huefte)
            r1 = g.matrix(q1)
            aus["oberschenkel_" + s] = (r1, huefte - r1 @ self.gelenk["huefte_" + s])
            q2 = g.q_zwischen(knoechel - knie0, knoechel - knie)
            r2 = g.matrix(q2)
            aus["schienbein_" + s] = (r2, knie - r2 @ knie0)
            aus["fuss_" + s] = (np.eye(3), np.zeros(3))

        # Stoff haengt am Guertel und bleibt senkrecht (dreht nicht mit der Neigung des Beckens).
        for name, oben in (("schurz", (0.0, 1.045, 0.1)), ("lappen_r", (-0.17, 1.04, 0.06)), ("lappen_l", (0.17, 1.04, 0.06))):
            p = np.array(oben)
            neu = rb @ p + vb
            r = g.matrix(g.q_x(min(0.0, becken_neig * 0.3) - max(0.0, -dy - 0.15) * 90))
            aus[name] = (r, neu - r @ p)

        liste = []
        for name, _ in KNOCHEN:
            r, v = aus[name]
            liste.append((r @ ger.mitte[NR[name]] + v, g.q_aus_matrix(r)))
        return liste


# ---------------------------------------------------------------- Fassungen
# tick: dy, dz, Becken-, Brust-, Kopfneigung (+ = nach vorn), Seitneigung, Drehung, Arme ab, Ellbogen, Kiefer
FASSUNGEN = {
    # Zusammensacken: kurzer Ruck nach hinten, die Knie geben nach, alles stuerzt in sich zusammen.
    "A": dict(
        erbe=1.0,       # Anteil der Geschwindigkeit aus der gelenkigen Bewegung beim Loslassen
        schluessel=[
            (0, 0.000, 0.000, 0, 0, 0, 0, 0, 0, 0, 0),
            (5, -0.015, -0.040, -3, -11, -20, 3, 4, 4, 8, 14),
            (10, -0.060, -0.030, 0, -6, -8, 5, 5, 10, 22, 18),
            (17, -0.250, 0.000, 6, 8, 6, 8, 7, 16, 30, 14),
            (24, -0.430, 0.020, 12, 22, 20, 10, 8, 20, 30, 20),
            (34, -0.600, 0.040, 16, 34, 32, 12, 9, 22, 30, 20),
        ],
        # Knochen: (loslassen ab Tick, zusaetzliche Geschwindigkeit m/s, Drehung rad/s)
        los={
            "armbrust": (7, (0.75, -0.4, 0.1), (0.4, 0.5, -0.3)),
            "hand_r": (14, (-0.3, 0, 0.3), (1, 0, 2)),
            "hand_l": (13, (0.3, 0, 0.2), (1, 0, -2)),
            "unterarm_r": (16, (-0.35, 0, 0.35), (2, 1, 1)),
            "unterarm_l": (15, (0.4, 0, 0.1), (1, -1, -2)),
            "oberarm_r": (19, (-0.45, 0, 0.0), (0, 0, 3)),
            "oberarm_l": (18, (0.45, 0, -0.1), (0, 0, -3)),
            "schulterstueck": (16, (-0.6, 0.3, 0.1), (2, 2, 4)),
            "koecher": (18, (0.3, 0.2, -0.5), (-3, 0, 1)),
            "kiefer": (22, (0.1, 0, 0.5), (3, 1, 0)),
            "schaedel": (23, (-0.3, 0.3, -0.35), (1.0, 0.5, -0.8)),
            "brust": (22, (0.1, 0, 0.25), (2.0, 0.4, -0.7)),
            "becken": (23, (0.0, 0, -0.05), (0.4, 0, 0.5)),
            "oberschenkel_r": (21, (-0.25, 0, 0.2), (1.5, 0, 1.2)),
            "oberschenkel_l": (22, (0.3, 0, 0.1), (1.0, 0, -1.0)),
            "schienbein_r": (24, (-0.15, 0, 0.1), (1.0, 0, 1.0)),
            "schienbein_l": (26, (0.2, 0, -0.15), (-1.0, 0, -1.2)),
            "fuss_r": (26, (0, 0, 0), (0, 0, 0)),
            "fuss_l": (27, (0, 0, 0), (0, 0, 0)),
            "schurz": (22, (0, 0, 0.3), (2.5, 0, 0)),
            "lappen_r": (22, (-0.2, 0, 0.1), (1, 0, 1)),
            "lappen_l": (22, (0.2, 0, 0.1), (1, 0, -1)),
        },
    ),
    # Zerschossen: der Treffer reisst den Oberkoerper nach hinten weg, die Beine stehen noch und fallen dann.
    "B": dict(
        erbe=0.3,
        schluessel=[
            (0, 0.000, 0.000, 0, 0, 0, 0, 0, 0, 0, 0),
            (3, -0.000, -0.015, -4, -10, -18, 0, 0, 6, 0, 16),
            (10, -0.020, -0.055, -9, -10, -18, 0, 0, 6, 0, 16),
            (18, -0.030, -0.040, -6, -10, -18, 0, -3, 6, 0, 16),
            (27, -0.270, -0.060, -12, -10, -18, 0, -8, 6, 0, 16),
            (36, -0.520, -0.110, -22, -10, -18, 0, -12, 6, 0, 16),
        ],
        los={
            "armbrust": (3, (0.3, -0.4, 0.15), (0.3, 1.2, -0.5)),
            "schaedel": (3, (-0.2, 1.4, -1.05), (-5, 1.2, 2)),
            "kiefer": (3, (0.15, 0.7, -0.5), (-4, 3, 0)),
            "brust": (3, (0.1, 0.5, -0.95), (-2.8, 0.5, 0.4)),
            "schulterstueck": (3, (-0.45, 0.7, -0.35), (-4, 3, 5)),
            "koecher": (3, (0.3, 0.6, -0.45), (-4, 1, 2)),
            "oberarm_r": (3, (-0.55, 0.5, -0.6), (-3, 0, 3)),
            "unterarm_r": (3, (-0.45, 0.6, -0.3), (-2, 1, 4)),
            "hand_r": (3, (-0.3, 0.6, -0.2), (-2, 2, 3)),
            "oberarm_l": (3, (0.55, 0.5, -0.6), (-3, 0, -3)),
            "unterarm_l": (3, (0.5, 0.7, -0.35), (-2, -1, -4)),
            "hand_l": (3, (0.4, 0.5, -0.25), (-2, -2, -3)),
            "becken": (31, (0, 0, -0.2), (-1.5, 0, 0.3)),
            "oberschenkel_r": (30, (-0.25, 0, -0.1), (-1.5, 0, 1.5)),
            "oberschenkel_l": (32, (0.25, 0, 0.0), (-0.8, 0, -1.8)),
            "schienbein_r": (34, (-0.2, 0, 0.2), (1.8, 0, 0.8)),
            "schienbein_l": (37, (0.15, 0, -0.1), (-1.0, 0, -1.4)),
            "fuss_r": (38, (0, 0, 0), (0, 0, 0)),
            "fuss_l": (39, (0, 0, 0), (0, 0, 0)),
            "schurz": (30, (0, 0, -0.2), (-2, 0, 0)),
            "lappen_r": (30, (-0.2, 0, -0.2), (-1, 0, 1)),
            "lappen_l": (30, (0.2, 0, -0.2), (-1, 0, -1)),
        },
    ),
}


# ---------------------------------------------------------------- starre Koerper
def kugeln(ger, nr):
    """Ersatzkugeln eines Knochens fuer den Stoss Knochen an Knochen: entlang der laengsten Achse."""
    name = KNOCHEN[nr][0]
    r = ger.r[nr]
    if name in OHNE_STOSS:
        return np.zeros((0, 3)), np.zeros(0)
    gruppen = [r]
    if name == "armbrust":
        e, i = ger.teile["armbrust"]
        gruppen = [np.unique(e[[i[3 * t + k] for t in s for k in range(3)]], axis=0) - ger.mitte[nr] for s in g.inseln(e, i)]
    mitten, radien = [], []
    for p in gruppen:
        c = p.mean(0)
        _, _, achsen = np.linalg.svd(p - c, full_matrices=False)
        q = (p - c) @ achsen.T
        lo, hi = q.min(0), q.max(0)
        halb = (hi - lo) / 2
        radius = float(np.clip((halb[1] + halb[2]) / 2, 0.012, 0.085))
        anzahl = max(1, int(np.ceil(halb[0] / radius)))
        mitte = (hi + lo) / 2
        for k in range(anzahl):
            x = mitte[0] if anzahl == 1 else lo[0] + radius + (hi[0] - lo[0] - 2 * radius) * k / (anzahl - 1)
            mitten.append(c + np.array([x, mitte[1], mitte[2]]) @ achsen)
            radien.append(radius)
    return np.array(mitten), np.array(radien)


class Koerper:
    def __init__(self, ger, nr):
        self.nr = nr
        self.r = ger.r[nr]
        halb = np.maximum((self.r.max(0) - self.r.min(0)) / 2, 0.015)
        masse = max(float(np.prod(halb * 2)) * 300, 0.15)
        if KNOCHEN[nr][0] == "brust":
            masse = 5.0
        self.im = 1 / masse
        traeg = masse / 3 * np.array([halb[1]**2 + halb[2]**2, halb[0]**2 + halb[2]**2, halb[0]**2 + halb[1]**2])
        self.iinv0 = np.diag(1 / traeg)
        self.km, self.kr = kugeln(ger, nr)
        self.frei = False
        self.kontakt = False
        self.legen = None
        name = KNOCHEN[nr][0]
        if name in LEGEN:
            art, staerke = LEGEN[name]
            if art == "flach":
                _, _, achsen = np.linalg.svd(self.r - self.r.mean(0), full_matrices=False)
                von = achsen[2] if achsen[2][1] > -1e-6 else -achsen[2]
                if von[1] < 0.2 and von[2] < 0:
                    von = -von
                nach = np.array([0.0, 1.0, 0.0])
            else:
                von, nach = np.array([0.0, 0.0, 1.0]), np.array([0.12, 0.55, 0.83])
            self.legen = (von, nach / np.linalg.norm(nach), staerke)

    def iinv(self, R):
        return R @ self.iinv0 @ R.T

    def schiebe(self, hebel, richtung, weg, iinv):
        """Verschiebt den Punkt x+hebel um weg entlang richtung (positionsbasiert, mit Drehung)."""
        hn = np.cross(hebel, richtung)
        w = self.im + hn @ iinv @ hn
        lam = weg / w
        self.x = self.x + self.im * lam * richtung
        dw = iinv @ (hn * lam)
        self.q = g.q_norm(self.q + 0.5 * g.q_mal(np.array([*dw, 0.0]), self.q))


def rechne(ger, fassung):
    plan = FASSUNGEN[fassung]
    haltung = Haltung(ger)
    koerper = [Koerper(ger, i) for i in range(len(KNOCHEN))]
    schluessel = plan["schluessel"]

    def kinematisch(t):
        return haltung(*verlauf(schluessel, t))

    bilder = np.zeros((TICKS + 1, len(KNOCHEN), 7))
    erlaubt = {}
    h = 1 / 60 / UNTER
    for tick in range(TICKS + 1):
        soll = kinematisch(tick)
        for k in koerper:
            name = KNOCHEN[k.nr][0]
            start, v_plus, w_plus = plan["los"][name]
            if tick > start:
                continue
            x, q = soll[k.nr]
            if tick == start:
                x0, q0 = kinematisch(tick - 1)[k.nr]
                k.x, k.q = x.copy(), q.copy()
                dq = g.q_mal(q, g.q_inv(q0))
                dq = -dq if dq[3] < 0 else dq
                k.v = (x - x0) * 60 * plan["erbe"]
                k.w = 2 * dq[:3] * 60 * plan["erbe"]
                k.frei = True
            else:
                k.x, k.q = x.copy(), q.copy()
        # Der Stoss beim Loesen verteilt sich auf drei Ticks, sonst springt das Stueck.
        for k in koerper:
            start, v_plus, w_plus = plan["los"][KNOCHEN[k.nr][0]]
            if k.frei and start <= tick < start + 3:
                k.v = k.v + np.array(v_plus, float) / 3
                k.w = k.w + np.array(w_plus, float) / 3
        for u in range(UNTER):
            frei = [k for k in koerper if k.frei and tick > plan["los"][KNOCHEN[k.nr][0]][0]]
            if tick >= TICKS - 6:
                break
            vor = {}
            for k in frei:
                vor[k.nr] = (k.x.copy(), k.q.copy(), k.v.copy())
                k.v = k.v + np.array([0, -9.81, 0]) * h
                if k.legen is not None and k.x[1] < 0.75:
                    von, nach, staerke = k.legen
                    ist = g.matrix(k.q) @ von
                    k.w = k.w + np.cross(ist, nach) * staerke * h
                    k.w *= 1 - 1.5 * h
                k.x = k.x + k.v * h
                k.q = g.q_norm(k.q + 0.5 * h * g.q_mal(np.array([*k.w, 0.0]), k.q))
                k.kontakt = False
            # Knochen gegen Knochen
            kug = {}
            for k in frei:
                if len(k.kr):
                    R = g.matrix(k.q)
                    kug[k.nr] = k.x + k.km @ R.T
            nummern = sorted(kug)
            for ia, a in enumerate(nummern):
                for b in nummern[ia + 1:]:
                    ka, kb = koerper[a], koerper[b]
                    d = kug[a][:, None, :] - kug[b][None, :, :]
                    ab = np.linalg.norm(d, axis=2)
                    tief = ka.kr[:, None] + kb.kr[None, :] - ab
                    i, j = np.unravel_index(np.argmax(tief), tief.shape)
                    t_max = float(tief[i, j])
                    if (a, b) not in erlaubt:
                        erlaubt[a, b] = max(t_max, 0.0)
                    erlaubt[a, b] = max(min(erlaubt[a, b], t_max), 0.0)
                    zuviel = t_max - erlaubt[a, b]
                    if zuviel <= 0:
                        continue
                    n = d[i, j] / max(ab[i, j], 1e-6)
                    zuviel = min(zuviel, 0.004)
                    ha = kug[a][i] - ka.x
                    hb = kug[b][j] - kb.x
                    anteil = ka.im / (ka.im + kb.im)
                    ka.schiebe(ha, n, zuviel * anteil, ka.iinv(g.matrix(ka.q)))
                    kb.schiebe(hb, -n, zuviel * (1 - anteil), kb.iinv(g.matrix(kb.q)))
            # Boden und Reibung
            for k in frei:
                x0, q0, _ = vor[k.nr]
                R0 = g.matrix(q0)
                for _ in range(3):
                    R = g.matrix(k.q)
                    welt = k.x + k.r @ R.T
                    i = int(np.argmin(welt[:, 1]))
                    tief = -welt[i, 1]
                    if tief <= 0:
                        break
                    k.kontakt = True
                    iinv = k.iinv(R)
                    k.schiebe(welt[i] - k.x, np.array([0, 1.0, 0]), tief, iinv)
                    R = g.matrix(k.q)
                    jetzt = k.x + R @ k.r[i]
                    vorher = x0 + R0 @ k.r[i]
                    quer = jetzt - vorher
                    quer[1] = 0
                    weg = np.linalg.norm(quer)
                    if weg > 1e-7:
                        k.schiebe(jetzt - k.x, -quer / weg, min(weg, 1.2 * tief + 0.0002), iinv)
            for k in frei:
                x0, q0, v0 = vor[k.nr]
                k.v = (k.x - x0) / h
                dq = g.q_mal(k.q, g.q_inv(q0))
                dq = -dq if dq[3] < 0 else dq
                k.w = 2 * dq[:3] / h
                if k.kontakt:
                    if v0[1] < -1.0:
                        k.v[1] = max(k.v[1], -0.18 * v0[1])
                    else:
                        k.v[1] = min(k.v[1], 0.15)
                    k.w *= 1 - (2.0 if k.legen is not None else 5.0) * h
                    if KNOCHEN[k.nr][0] == "schaedel":
                        k.v[[0, 2]] *= 1 - 7.0 * h      # ein Schaedel rollt sonst wie eine Kugel
                        k.w *= 1 - 3.0 * h
                    if KNOCHEN[k.nr][0] == "kiefer":
                        k.v[[0, 2]] *= 1 - 8.0 * h      # das leichte Kieferstueck schlittert sonst weit
                    k.v *= 1 - 2.0 * h
                k.w *= 1 - 0.8 * h
                k.v *= 1 - 0.15 * h
                if k.kontakt and tick > RUHE_AB - 20:
                    bremse = min((tick - (RUHE_AB - 20)) / 20, 1.0)
                    k.w *= 1 - 3.0 * bremse * h
                    k.v[[0, 2]] *= 1 - 6.0 * bremse * h
                laenge = np.linalg.norm(k.w)
                if laenge > 14:
                    k.w *= 14 / laenge
        for k in koerper:
            start = plan["los"][KNOCHEN[k.nr][0]][0]
            if tick <= start:
                x, q = soll[k.nr]
            else:
                x, q = k.x, k.q
            bilder[tick, k.nr] = [*x, *q]
    return bilder


def schreibe(ger, bilder, pfad):
    teile = [(n, ger.zuordnung[n]) for n in ger.teilnamen()]
    g.schreibe(pfad, ger.mitte, teile, bilder)


if __name__ == "__main__":
    repo, ziel = sys.argv[1], sys.argv[2]
    os.makedirs(ziel, exist_ok=True)
    ger = Gerippe(repo)
    for name in sys.argv[3:] or ["A", "B"]:
        bilder = rechne(ger, name)
        schreibe(ger, bilder, os.path.join(ziel, f"skelett_{name}.tod"))
        oben = max((ger.r[i] @ g.matrix(bilder[-1, i, 3:]).T + bilder[-1, i, :3])[:, 1].max() for i in range(len(KNOCHEN)))
        print(name, "Hoehe des Haufens am Ende: %.2f m" % oben)
        for i, (n, _) in enumerate(KNOCHEN):
            p = ger.r[i] @ g.matrix(bilder[-1, i, 3:]).T + bilder[-1, i, :3]
            print("   %-15s x %5.2f z %5.2f y %.3f..%.3f" % (n, bilder[-1, i, 0], bilder[-1, i, 2], p[:, 1].min(), p[:, 1].max()))
