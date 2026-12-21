"""Mantel-Bibliothek (Issue #1074): beweglicher Rockschoss des Jaegermantels, Simulation und Pruefung.

Wird von mantel_pruefen.py und mantel_film.py benutzt (beide laufen in Blenders Python, weil die Pruefung Blenders
BVH-Baum und das Laden des GLB braucht). Der Simulationsteil (Rig, simuliere, verformen) braucht nur numpy und ist so
geschrieben, dass er Zeile fuer Zeile nach C# uebertragbar ist: keine Zufallszahlen ausser einem festen Seed, keine
veraenderlichen globalen Werte, alles aus Spielerzustand (Ort, Blickrichtung, Tempo) und Wind abgeleitet (ADR 0003).

Achsen wie im Spiel: x rechts, y oben, z vorn, Meter. Alle Koerper- und Mantelwerte stehen im Koerperrahmen des Jaegers
(Ursprung zwischen den Fuessen am Boden); die Simulation rechnet in der Welt, Kapseln und Grenzen im Koerperrahmen.

Aufbau (siehe LIESMICH.md):
  12 Bahnen (Winkelsektoren um die Hueftachse, je 30 Grad) x 4 freie Glieder (Hoehenebenen y = 0,86 / 0,68 / 0,52 / 0,36)
  + je Bahn ein fester Wurzelpunkt am Guertel (y = 1,03). Das sind 48 bewegliche Punkte.
  Jede Mantelecke unter dem Guertel haengt mit Gewichten an hoechstens 2 Bahnen x 2 Ebenen (Verschiebungs-Haut).
"""
import math

import numpy as np

NB = 12                                    # Bahnen
NG = 4                                     # freie Glieder je Bahn
EBENEN_Y = (1.03, 0.86, 0.68, 0.52, 0.36)  # Ebene 0 = Wurzel (fest am Guertel), 1..4 frei
NP = NB * (NG + 1)                         # Punkte gesamt (mit Wurzeln)
DT = 1.0 / 60.0

GUERTEL_Y = 0.96                                   # Unterkante des Guertels (m), darueber ist der Mantel unter ihm gefasst
PARAM = dict(
    omega=(0.0, 9.0, 7.5, 6.0, 5.0),       # Eigenfrequenz der Feder zur Ruhelage je Ebene (rad/s): Periode 0,7 bis 1,25 s
    zeta=0.45,                             # Daempfung (Anteil der kritischen): ein bis zwei Nachschwinger, kein Seidenflattern
    c_luft=2.4,                            # Luftwiderstand (1/s) gegen die Geschwindigkeit relativ zur Luft
    kegel_grad=(0.0, 55.0, 65.0, 75.0, 85.0),  # Winkelgrenze je Glied: Abweichung der Gliedrichtung von der Ruhelage
    quer_max=1.35, quer_min=0.6, quer_steif=0.1,   # Querverbindung benachbarter Bahnen (Faktor zur Ruhelaenge)
    rand_punkt=0.03,                       # Mindestabstand eines Gliedpunkts zur Kapseloberflaeche (m)
    scheide_blend=0.05,                    # Abstand vom Scheidenkasten, ab dem Ecken voll beweglich sind (m)
    hand_blend=0.14,                       # dasselbe fuer Abstand zu Hand, Manschette und Rueschen (m); Runde 5: 0,05 auf 0,14 (zusammen mit bein_richtung_stand)
    bein_bis_y=0.97,                       # Beinkollision der Mantelecken nur unterhalb dieser Ruhehoehe (darueber liegt der Guertel)
    guertel_blend=0.12,                    # Mantel unterm Guertel ist eingeschnuert: Beweglichkeit steigt ueber diese Hoehe (m) von 0 auf 1
    iter_ecke=12,                          # Durchlaeufe der Ecken-Projektion je Tick
    bein_luft=0.006,                       # Mindestluft Ecke - Bein, sobald sich das Bein bewegt (m)
    bein_richtung_ruhe=1.0,                # Runde 5: tief im Bein liegende Ecken in ihrer Ruherichtung (Winkel um die Beinachse)
                                           # hinausschieben statt radial von der Achse (0 = alt, 1 = voll); wirkt nur bei bewegtem Bein
    bein_richtung_stand=1.0,               # Runde 5: Anteil davon bei stehendem Bein (Drehung, Wind); 0 = nur bewegtes Bein
    bein_richtung_flach=0.0,               # Runde 5: Mindestgewicht der Ruherichtung auch fuer flach im Bein liegende Ecken, nur bei
                                           # bewegtem Bein (1 = Mantel vor dem Bein bleibt immer vor dem Bein)
    rand_ecke=0.04,                       # Mindestabstand einer Mantelecke zur Kapseloberflaeche (m)
    durchlaeufe=8,                         # Zwangsdurchlaeufe je Tick
)

# --- Koerper: Gelenke und Kapseln (aus den Massen von hunter.glb, siehe LIESMICH) ----------------------------------------
GELENKE = {
    "l": dict(huefte=(-0.090, 0.98, 0.0), knie=(-0.122, 0.545, 0.055), knoechel=(-0.155, 0.09, 0.015)),
    "r": dict(huefte=(0.090, 0.98, 0.0), knie=(0.103, 0.545, 0.012), knoechel=(0.111, 0.09, -0.020)),
}
R_OBERSCHENKEL, R_UNTERSCHENKEL, R_FUSS = 0.115, 0.090, 0.080
FEST = [  # name, a, b, radius: Kapseln, die sich mit dem Koerper nicht gegeneinander bewegen
    ("huefte", (-0.06, 0.99, 0.0), (0.06, 0.99, 0.0), 0.115),
    ("ruecken", (0.0, 0.97, -0.02), (0.0, 1.10, -0.02), 0.110),
    ("scheide", (-0.10, 1.02, -0.148), (0.08, 1.02, -0.148), 0.030),
    ("arm_l", (-0.255, 0.74, 0.025), (-0.265, 0.93, 0.015), 0.070),
]
# Mesh-Teile je Pruefgruppe (Namen in hunter.glb); leg_hose und boot_* werden mit den Beinen bewegt
GRUPPEN = {
    "bein_l": ("leg_hose:l", "boot_l"),
    "bein_r": ("leg_hose:r", "boot_r"),
    "koerper": ("body", "belt", "buckle", "sheath", "sheath_fittings", "dagger_straps"),
    "arm_l": ("arm_l", "hand_l", "cuff_-1", "ruffle_-1_0", "ruffle_-1_1"),
}
RAND_BEIN_BIS = 0.70                       # Stiefel, Stiefelrand und Knie: groesserer Rand (Runde 3)
GRENZEN_VERSION = 14                        # bei jeder Aenderung der Grenzen erhoehen: sonst liefert der Cache alte Folgen
KNIE_OBEN, KNIE_UNTEN = 0.62, 0.48         # Mesh-Uebergang Oberschenkel -> Unterschenkel (y)


def rot_x(p, a, c):
    """Punkte p (..., 3) um die x-parallele Achse durch c drehen; a > 0 schwingt nach unten Haengendes nach hinten."""
    c = np.asarray(c, float)
    q = np.asarray(p, float) - c
    co, si = math.cos(a), math.sin(a)
    out = np.empty_like(q)
    out[..., 0] = q[..., 0]
    out[..., 1] = q[..., 1] * co - q[..., 2] * si
    out[..., 2] = q[..., 1] * si + q[..., 2] * co
    return out + c


def bein_gewicht(y):
    """Anteil Unterschenkel je Hoehe (0 oben, 1 unten), glatter Uebergang um das Knie."""
    t = np.clip((KNIE_OBEN - np.asarray(y)) / (KNIE_OBEN - KNIE_UNTEN), 0.0, 1.0)
    return t * t * (3 - 2 * t)


def bein_punkte(p, seite, theta, kappa):
    """Mesh-Punkte eines Beins mit Hueftwinkel theta (rad, > 0 = Bein nach hinten) und Kniebeugung kappa (rad)."""
    g = GELENKE[seite]
    p = np.asarray(p, float)
    w = bein_gewicht(p[..., 1])[..., None]
    unt = rot_x(p, kappa, g["knie"])
    q = p + w * (unt - p)
    return rot_x(q, theta, g["huefte"])


def kapseln(theta_l=0.0, kappa_l=0.0, theta_r=0.0, kappa_r=0.0):
    """Alle Kapseln im Koerperrahmen: (namen, A (n,3), B (n,3), R (n,))."""
    namen, A, B, R = [], [], [], []
    for seite, th, ka in (("l", theta_l, kappa_l), ("r", theta_r, kappa_r)):
        g = GELENKE[seite]
        h = np.array(g["huefte"])
        k = rot_x(np.array(g["knie"]), th, h)
        a_ = rot_x(rot_x(np.array(g["knoechel"]), ka, g["knie"]), th, h)
        zeh = rot_x(rot_x(np.array(g["knoechel"]) + (0, -0.02, 0.13), ka, g["knie"]), th, h)
        fuss0 = a_ + np.array([0, -0.02, 0])
        for n, a, b, r in ((f"oberschenkel_{seite}", h, k, R_OBERSCHENKEL), (f"unterschenkel_{seite}", k, a_, R_UNTERSCHENKEL),
                           (f"fuss_{seite}", fuss0, zeh, R_FUSS)):
            namen.append(n), A.append(a), B.append(b), R.append(r)
    for n, a, b, r in FEST:
        namen.append(n), A.append(np.array(a, float)), B.append(np.array(b, float)), R.append(r)
    return namen, np.array(A), np.array(B), np.array(R)


def aus_kapseln(P, A, B, Rm, durchlaeufe=2):
    """Punkte P (n,3) aus allen Kapseln (A, B) hinausschieben, sodass ihr Abstand zur Achse mindestens Rm[:, c] ist."""
    P = np.array(P, float)
    for _ in range(durchlaeufe):
        for c in range(len(A)):
            ab = B[c] - A[c]
            l2 = float(ab @ ab)
            t = np.clip(((P - A[c]) @ ab) / l2, 0.0, 1.0) if l2 > 1e-12 else np.zeros(len(P))
            q = A[c] + t[:, None] * ab
            d = P - q
            dist = np.linalg.norm(d, axis=1)
            need = Rm[:, c]
            m = dist < need
            if m.any():
                dd = d[m]
                nn = dist[m]
                fallback = nn < 1e-9
                dd[fallback] = (0.0, 0.0, 1.0)
                nn = np.where(fallback, 1.0, nn)
                P[m] = q[m] + dd / nn[:, None] * need[m][:, None]
    return P


def mindest_matrix(P, A, B, R, rand):
    """Je Punkt und Kapsel der erlaubte Mindestabstand zur Achse: R + min(rand, Ruheabstand zur Oberflaeche)."""
    out = np.zeros((len(P), len(A)))
    for c in range(len(A)):
        ab = B[c] - A[c]
        t = np.clip(((P - A[c]) @ ab) / float(ab @ ab), 0.0, 1.0)
        d = np.linalg.norm(P - (A[c] + t[:, None] * ab), axis=1)
        out[:, c] = R[c] + np.minimum(rand, d - R[c])
    return out


class BeinProfil:
    """Radialprofil eines Beins: Abstand der Hosen-/Stiefeloberflaeche von der Beinachse je Hoehe und Winkel (aus dem Mesh).
    Die Beinachse ist der Linienzug Huefte - Knie - Knoechel; Winkel = atan2(dx, dz) in der xz-Ebene."""
    Y0, Y1, DY, NA = 0.30, 1.06, 0.03, 24

    def __init__(self, pts, seite):
        self.seite = seite
        g = GELENKE[seite]
        self.h, self.k, self.a = (np.array(g[n], float) for n in ("huefte", "knie", "knoechel"))
        nb = int(round((self.Y1 - self.Y0) / self.DY))
        tab = np.full((nb, self.NA), np.nan)
        pts = np.asarray(pts, float)
        pts = pts[(pts[:, 1] >= self.Y0) & (pts[:, 1] < self.Y1)]
        cx, cz = self.mitte(pts[:, 1])
        dx, dz = pts[:, 0] - cx, pts[:, 2] - cz
        r = np.hypot(dx, dz)
        ib = ((pts[:, 1] - self.Y0) / self.DY).astype(int)
        ia = np.round(np.arctan2(dx, dz) / (2 * math.pi / self.NA)).astype(int) % self.NA
        for b, a_, rr in zip(ib, ia, r):
            if not (tab[b, a_] >= rr):
                tab[b, a_] = rr
        # leere Zellen: Mittel der Nachbarn im selben Band, sonst Nachbarband
        for _ in range(4):
            fehlt = np.isnan(tab)
            if not fehlt.any():
                break
            neu = tab.copy()
            for b in range(nb):
                for a_ in range(self.NA):
                    if fehlt[b, a_]:
                        nach = [tab[b, (a_ - 1) % self.NA], tab[b, (a_ + 1) % self.NA]]
                        if b > 0:
                            nach.append(tab[b - 1, a_])
                        if b < nb - 1:
                            nach.append(tab[b + 1, a_])
                        nach = [x for x in nach if not np.isnan(x)]
                        if nach:
                            neu[b, a_] = max(nach)
            tab = neu
        tab[np.isnan(tab)] = np.nanmean(tab)
        # Maximum ueber die Nachbarzellen (Zelle selbst und je eine in Winkel- und Hoehenrichtung): konservativ
        m = tab.copy()
        for d in (-1, 1):
            m = np.maximum(m, np.roll(tab, d, axis=1))
        up = m.copy()
        up[1:] = np.maximum(up[1:], m[:-1])
        up[:-1] = np.maximum(up[:-1], m[1:])
        self.tab = up

    def mitte(self, y):
        """Achsenpunkt (x, z) in der Hoehe y (Linienzug Knoechel - Knie - Huefte, darunter und darueber verlaengert)."""
        y = np.asarray(y, float)
        oben = (y - self.k[1]) / (self.h[1] - self.k[1])
        unten = (y - self.k[1]) / (self.a[1] - self.k[1])
        x = np.where(y >= self.k[1], self.k[0] + oben * (self.h[0] - self.k[0]), self.k[0] + unten * (self.a[0] - self.k[0]))
        z = np.where(y >= self.k[1], self.k[2] + oben * (self.h[2] - self.k[2]), self.k[2] + unten * (self.a[2] - self.k[2]))
        return x, z

    def werte(self, Q):
        """Fuer Punkte Q (im Ruherahmen des Beins): Achsenabstand r, Richtung (dx, dz), Profilradius, ob im Hoehenbereich."""
        cx, cz = self.mitte(Q[:, 1])
        dx, dz = Q[:, 0] - cx, Q[:, 2] - cz
        r = np.hypot(dx, dz)
        ib = np.clip(((Q[:, 1] - self.Y0) / self.DY).astype(int), 0, self.tab.shape[0] - 1)
        ia = np.round(np.arctan2(dx, dz) / (2 * math.pi / self.NA)).astype(int) % self.NA
        im = (Q[:, 1] >= self.Y0) & (Q[:, 1] < self.Y1)
        return r, dx, dz, self.tab[ib, ia], im, cx, cz


class Kasten:
    """Achsenparalleler Kasten mit Mindestabstand (fuer die flache Dolchscheide)."""

    def __init__(self, lo, hi):
        self.c = (np.array(lo, float) + np.array(hi, float)) / 2
        self.h = (np.array(hi, float) - np.array(lo, float)) / 2

    def sd(self, P):
        q = np.abs(P - self.c) - self.h
        aus = np.linalg.norm(np.maximum(q, 0.0), axis=1)
        return aus + np.minimum(q.max(axis=1), 0.0)

    def raus(self, P, need):
        """Punkte mit Abstand < need aus dem Kasten schieben (aussen: radial, innen: zur naechsten Flaeche)."""
        P = np.array(P, float)
        d = self.sd(P)
        m = d < need
        if not m.any():
            return P
        p = P[m]
        rel = p - self.c
        q = np.abs(rel) - self.h
        aus = np.maximum(q, 0.0)
        la = np.linalg.norm(aus, axis=1)
        neu = p.copy()
        ausser = la > 1e-9
        # aussen: vom naechsten Kastenpunkt weg
        cl = np.clip(rel, -self.h, self.h) + self.c
        dirn = np.where(ausser[:, None], (p - cl) / np.maximum(la, 1e-9)[:, None], 0.0)
        neu[ausser] = cl[ausser] + dirn[ausser] * need[m][ausser][:, None]
        # innen: Achse mit der geringsten Eindringtiefe
        inn = ~ausser
        if inn.any():
            ax = q[inn].argmax(axis=1)
            idx = np.where(inn)[0]
            for i, a_ in zip(idx, ax):
                sg = 1.0 if rel[i, a_] >= 0 else -1.0
                neu[i, a_] = self.c[a_] + sg * (self.h[a_] + need[m][i])
        P[m] = neu
        return P


SCHEIDE = ((-0.135, 0.935, -0.172), (0.125, 1.105, -0.125))
HAND = ((-0.338, 0.72, -0.082), (-0.19, 1.05, 0.085))             # linke Hand mit Manschette und Rueschen
KAPSELN_ECKEN = ("huefte", "ruecken", "arm_l")        # Kapseln, gegen die die Mantelecken geprueft werden (Beine: Profil)


class Rig:
    """Bahnen, Glieder und Gewichte aus den Mantelecken im Ruhezustand (Koerperrahmen, Spielachsen)."""

    def __init__(self, v, beine, param=None, tri=None, fest=None):
        self.p = dict(PARAM, **(param or {}))
        v = np.asarray(v, float)
        self.v = v
        n = len(v)
        self.mitten = (np.arange(NB) + 0.5) * 2 * math.pi / NB                     # Bahnmitten, 0 = vorn (+z), 90 Grad = +x
        phi = np.arctan2(v[:, 0], v[:, 2])
        f = (phi[:, None] - self.mitten[None, :] + math.pi) % (2 * math.pi) - math.pi
        wl = np.clip(1.0 - np.abs(f) / (2 * math.pi / NB), 0.0, 1.0)                # Hutfunktion zwischen Bahnmitten
        ys = np.array(EBENEN_Y[::-1])                                               # aufsteigend fuer np.interp
        wk = np.zeros((n, NG + 1))
        for i in range(NG + 1):
            fp = np.zeros(NG + 1)
            fp[i] = 1.0
            wk[:, NG - i] = np.interp(v[:, 1], ys, fp)                              # Ebene NG-i gehoert zu ys[i]
        self.W = (wl[:, :, None] * wk[:, None, :]).reshape(n, NP)                    # Punkt p = bahn * (NG+1) + ebene
        s = self.W.sum(axis=0)
        self.dicht = s
        rest = np.zeros((NP, 3))
        for p in range(NP):
            if s[p] > 1e-6:
                rest[p] = (self.W[:, p, None] * v).sum(axis=0) / s[p]
            else:                                                                   # Zelle ohne Ecken: auf der Bahnachse
                j, k = divmod(p, NG + 1)
                rest[p] = (0.14 * math.sin(self.mitten[j]), EBENEN_Y[k], 0.14 * math.cos(self.mitten[j]))
        self.rest = rest
        idx = np.arange(NP).reshape(NB, NG + 1)
        self.frei = idx[:, 1:].ravel()
        self.ebene = np.tile(np.arange(NG + 1), NB)
        self.bahn = np.repeat(np.arange(NB), NG + 1)
        par = np.maximum(np.arange(NP) - 1, 0)
        d = rest - rest[par]
        self.laenge = np.linalg.norm(d, axis=1)
        self.ruhe_dir = d / np.maximum(self.laenge, 1e-9)[:, None]
        self.normalen = np.stack([np.sin(self.mitten), np.zeros(NB), np.cos(self.mitten)], axis=1)
        self.quer = [(j * (NG + 1) + k, ((j + 1) % NB) * (NG + 1) + k) for j in range(NB) for k in range(1, NG + 1)]
        self.quer_ruhe = np.array([np.linalg.norm(rest[a] - rest[b]) for a, b in self.quer])
        self.omega = np.array([self.p["omega"][k] for k in self.ebene])
        self.kegel = np.radians([self.p["kegel_grad"][k] for k in self.ebene])
        # Mindestabstaende gegen die Kapseln im Ruhezustand (Beine in Grundhaltung)
        _, A, B, R = kapseln()
        self.m_punkt = mindest_matrix(rest, A, B, R, self.p["rand_punkt"])
        # Ecken: Beine ueber Radialprofil, Hueft-/Rueckenkapsel und Arm ueber Kapseln, Scheide als Kasten
        self.profil = {s: BeinProfil(beine[s], s) for s in ("l", "r")}
        self.kasten = [Kasten(*SCHEIDE), Kasten(*HAND)]
        self.ecke_kapseln = [i for i, n in enumerate(kapseln()[0]) if n in KAPSELN_ECKEN]
        self.A0, self.B0, self.R0 = A, B, R
        self.mins_v = self.mindest(v)
        # Ecken im und am Scheidenkasten bleiben (Mantel liegt dort unter der Scheide): Verschiebung blendet dort aus
        self.fest_fak = np.clip(self.kasten[0].sd(v) / self.p['scheide_blend'], 0.0, 1.0)
        self.fest_fak = np.minimum(self.fest_fak, np.clip((GUERTEL_Y - v[:, 1]) / self.p['guertel_blend'], 0.0, 1.0))
        if fest is not None:                                                  # Hand, Manschette, Rueschen: ebenso
            fest = np.asarray(fest, float)
            dm = np.array([np.linalg.norm(fest - p, axis=1).min() for p in v])
            self.fest_fak = np.minimum(self.fest_fak, np.clip(dm / self.p['hand_blend'], 0.0, 1.0))
        # Stuetzpunkte auf den Dreiecken (Schwerpunkt und Kantenmitten): Dreiecke spannen ueber Beine und Scheide
        self.tri = None
        if tri is not None:
            self.stuetzpunkte(tri)

    def stuetzpunkte(self, tri):
        self.tri = np.asarray(tri)
        w = np.array([[1/3, 1/3, 1/3], [.5, .5, 0], [0, .5, .5], [.5, 0, .5]])
        self.s_idx = np.repeat(self.tri[:, None, :], 4, axis=1).reshape(-1, 3)
        self.s_w = np.tile(w, (len(self.tri), 1))
        self.mins_s = self.mindest(self.s_punkte(self.v))

    def s_punkte(self, V):
        return (V[self.s_idx] * self.s_w[:, :, None]).sum(axis=1)

    def mindest(self, P):
        """Erlaubte Mindestabstaende der Punkte P zu allen Koerpern (aus der Ruhelage: nie enger als dort)."""
        rand = self.p["rand_ecke"]
        k = self.ecke_kapseln
        m = {"kap": mindest_matrix(P, self.A0[k], self.B0[k], self.R0[k], rand)}
        m["kasten"] = [np.minimum(rand, k.sd(P)) - 1e-7 for k in self.kasten]
        for s in ("l", "r"):
            r, dx, dz, rp, im, _, _ = self.profil[s].werte(P)
            m[s] = np.where(im & (P[:, 1] < self.p['bein_bis_y']), np.minimum(r - rp, rand) - 1e-7, -1e3)   # oben am Guertel keine Beinkollision
            rr = np.maximum(r, 1e-9)
            m["u" + s] = np.stack([dx / rr, dz / rr], axis=1)          # Ruherichtung um die Beinachse (Runde 5)
        return m

    def punkte_raus(self, P, mins, th_l, ka_l, th_r, ka_r):
        _, A, B, R = kapseln(th_l, ka_l, th_r, ka_r)
        k = self.ecke_kapseln
        for s, th, ka in (("l", th_l, ka_l), ("r", th_r, ka_r)):
            P = self.bein_raus(P, s, th, ka, mins[s], mins.get("u" + s))
        P = aus_kapseln(P, A[k], B[k], mins["kap"], durchlaeufe=1)
        for k, mk in zip(self.kasten, mins["kasten"]):
            P = k.raus(P, mk)
        return P

    def ecken_raus(self, V, th_l, ka_l, th_r, ka_r):
        """Mantelecken und Dreiecks-Stuetzpunkte aus Beinen, Huefte, Ruecken, Arm und Scheide schieben."""
        V = np.array(V, float)
        arg = (th_l, ka_l, th_r, ka_r)
        for _ in range(int(self.p["iter_ecke"])):
            V = self.punkte_raus(V, self.mins_v, *arg)
            if self.tri is None:
                continue
            S = self.s_punkte(V)
            d = self.punkte_raus(S, self.mins_s, *arg) - S
            if not np.any(np.abs(d).max(axis=1) > 1e-9):
                break
            num = np.zeros_like(V)
            den = np.zeros(len(V))
            for j in range(3):
                np.add.at(num, self.s_idx[:, j], self.s_w[:, j, None] * d)
                np.add.at(den, self.s_idx[:, j], self.s_w[:, j])
            V = V + num / np.maximum(den, 1e-9)[:, None]
        return self.punkte_raus(V, self.mins_v, *arg)

    def bein_raus(self, V, seite, th, ka, minb, u_ruhe=None):
        g = GELENKE[seite]
        h, k = np.array(g["huefte"]), np.array(g["knie"])
        kp = rot_x(k, th, h)
        hdir = (h - kp) / np.linalg.norm(h - kp)
        schaft = ((V - kp) @ hdir) < 0.0                                  # unterhalb des Knies: Unterschenkel
        q = rot_x(V, -th, h)
        Q = np.where(schaft[:, None], rot_x(q, -ka, k), q)
        pr = self.profil[seite]
        r, dx, dz, rp, im, cx, cz = pr.werte(Q)
        # Runde 4: Der Mindestabstand darf nie negativ sein, sobald sich das Bein bewegt. Aus der Ruhelage kann eine Ecke
        # (am linken Bein wegen des gespiegelten Mantels) bis 23 mm im Bein liegen; dieser Bestand wird sonst im Schwung
        # mitgetragen und steht dann als Durchstich vor dem Oberschenkel. Das Spiel haelt Ruhe und Wind (Bein steht) wie bisher.
        s = min(1.0, (abs(th) + abs(ka)) / 0.15)
        minb = np.where(minb < -100.0, minb, np.maximum(minb, self.p["bein_luft"] * s))
        need = rp + minb
        m = im & (r < need) & (r < 0.35)
        if not m.any():
            return V
        fall = r[m] < 1e-9
        ux = np.where(fall, 1.0, dx[m] / np.maximum(r[m], 1e-9))
        uz = np.where(fall, 0.0, dz[m] / np.maximum(r[m], 1e-9))
        # Runde 5: Liegt eine Ecke tief im Bein (nahe der Achse), ist die radiale Richtung zufaellig; benachbarte Ecken eines
        # Dreiecks gingen auf verschiedene Seiten hinaus, und das Dreieck spannte sich ueber das Bein (lauf, Bild 57: Ecken bei
        # 104, -14 und -122 Grad). Darum mit der Tiefe in die Ruherichtung der Ecke ueberblenden (Gewicht 1 - r/need).
        w = self.p["bein_richtung_ruhe"] * max(s, self.p["bein_richtung_stand"])
        if u_ruhe is not None and (w > 0.0 or self.p["bein_richtung_flach"] * s > 0.0):
            g_ = np.clip(w * (1.0 - r[m] / np.maximum(need[m], 1e-9)) + self.p["bein_richtung_flach"] * s, 0.0, 1.0)
            ux = (1 - g_) * ux + g_ * u_ruhe[m, 0]
            uz = (1 - g_) * uz + g_ * u_ruhe[m, 1]
            n_ = np.hypot(ux, uz)
            klein = n_ < 1e-6
            ux = np.where(klein, u_ruhe[m, 0], ux / np.maximum(n_, 1e-9))
            uz = np.where(klein, u_ruhe[m, 1], uz / np.maximum(n_, 1e-9))
        Qn = Q.copy()
        Qn[m, 0] = cx[m] + ux * need[m]
        Qn[m, 2] = cz[m] + uz * need[m]
        back = np.where(schaft[:, None], rot_x(rot_x(Qn, ka, k), th, h), rot_x(Qn, th, h))
        V = V.copy()
        V[m] = back[m]
        return V

    def verformen(self, X, res_i, grenzen=True):
        """Mantelecken aus den Punktlagen X (NP,3, Koerperrahmen): Verschiebungs-Haut, danach Ecken aus den Koerpern schieben.
        res_i = (theta_l, kappa_l, theta_r, kappa_r)."""
        V = self.v + self.fest_fak[:, None] * (self.W @ (X - self.rest))
        if grenzen:
            V = self.ecken_raus(V, *res_i)
        return V


# --- Bewegung des Spielers --------------------------------------------------------------------------------------------
def _glatt(x):
    x = np.clip(x, 0.0, 1.0)
    return x * x * (3 - 2 * x)


def szenario(name):
    """Beschreibung eines Laufs: Dauer T (s), ob als Schleife (Wind) und Windparameter. Winkel aus_grad: 0 = Wind von vorn,
    90 = von rechts (+x), 180 = von hinten, 270 = von links (-x)."""
    tab = {
        "ruhe": dict(T=3.0, schleife=True, wind=None),
        "wind_vorn": dict(T=4.0, schleife=True, wind=dict(aus=0.0, s=5.0, boe=False)),
        "wind_hinten": dict(T=4.0, schleife=True, wind=dict(aus=180.0, s=5.0, boe=False)),
        "wind_links": dict(T=4.0, schleife=True, wind=dict(aus=270.0, s=5.0, boe=False)),
        "wind_rechts": dict(T=4.0, schleife=True, wind=dict(aus=90.0, s=5.0, boe=False)),
        "boeig": dict(T=6.0, schleife=True, wind=dict(aus=40.0, s=6.5, boe=True)),
        "wind_leicht": dict(T=4.0, schleife=True, wind=dict(aus=50.0, s=2.5, boe=False)),
        "wind_mittel": dict(T=4.0, schleife=True, wind=dict(aus=50.0, s=5.0, boe=False)),
        "wind_stark": dict(T=4.0, schleife=True, wind=dict(aus=50.0, s=8.0, boe=False)),
        "lauf": dict(T=4.4, schleife=False, wind=None),
        "drehung": dict(T=4.4, schleife=False, wind=None),
    }
    return dict(tab[name], name=name)


def szenario_eigen(name, T, nach, s, boe=False, reihe=None, takt=None, richtungen=None, flatter=None):
    """Eigenes Wind-Szenario (Steam-Animation, Issue #937): Wind weht in Richtung nach (Vektor in Spielachsen x rechts, y oben,
    z vorn; nur der waagerechte Teil zaehlt), Staerke s (m/s), Dauer T (s, eine nahtlose Schleife).
    reihe: Zeitreihe von Staerke-Faktoren, gleichmaessig ueber T verteilt und periodisch (linear zwischen den Werten), ersetzt die
    eingebaute Schwankung; so laesst sich eine Boeenfolge aus einer anderen Quelle (etwa dem Funkenflug) uebernehmen.
    takt: Grundperiode (s) der eingebauten Schwankung und des Flatterns je Bahn (luft_je_bahn); T muss ein ganzzahliges Vielfaches
    sein. Ohne takt gilt T (wie die festen Szenarien). Der Name bekommt eine Pruefsumme der Windwerte, damit der Cache sie trennt.
    richtungen (Runde 9t): Zeitreihe von Richtungen (je Wert ein Vektor in Spielachsen, wohin der Wind weht, auch mit senkrechtem Teil),
    gleichmaessig ueber T und periodisch; ersetzt dann die feste Richtung nach.
    flatter (Runde 9t): dict(a, hz, n, saum, boe, welle, seed) fuer schnelles Flattern am Saum, siehe flatter_beschleunigung."""
    import hashlib
    import json
    d = np.asarray(nach, float)
    aus = math.degrees(math.atan2(-d[0], -d[2]))                # Wind kommt aus der Gegenrichtung
    w = dict(aus=round(aus, 4), s=float(s), boe=bool(boe))
    if reihe is not None:
        w["reihe"] = [round(float(v), 5) for v in reihe]
    if richtungen is not None:
        w["richtungen"] = [[round(float(c), 5) for c in v] for v in richtungen]
    if flatter:
        w["flatter"] = {k: (round(float(v), 5) if not isinstance(v, (list, tuple)) else [float(x) for x in v]) for k, v in flatter.items()}
    if takt:
        k = T / float(takt)
        if abs(k - round(k)) > 1e-6:
            raise ValueError("T muss ein ganzzahliges Vielfaches von takt sein")
        w["takt"] = float(takt)
    h = hashlib.md5(json.dumps(dict(w, T=T), sort_keys=True).encode()).hexdigest()[:6]
    return dict(T=float(T), schleife=True, wind=w, name="%s_%s" % (name, h))


def _takt(sz):
    return (sz["wind"] or {}).get("takt", sz["T"])


def _reihe(w, t, T):
    """Faktor der Zeitreihe zur Zeit t (periodisch ueber T, linear)."""
    r = w["reihe"]
    x = (t / T) % 1.0 * len(r)
    i = int(math.floor(x)) % len(r)
    f = x - math.floor(x)
    return r[i] * (1 - f) + r[(i + 1) % len(r)] * f


def wind_zeit(sz, t):
    """Windgeschwindigkeit (3,) in der Welt zur Zeit t (s) und eine Bahn-Schwankung ist Sache von luft_je_bahn."""
    w = sz["wind"]
    if not w:
        return np.zeros(3)
    T = _takt(sz)
    ph = 2 * math.pi * t / T
    if w["boe"]:
        aus = math.radians(w["aus"] + 45.0 * math.sin(ph + 0.6))
        def puls(c):
            x = ((t / T - c + 0.5) % 1.0) - 0.5
            return max(0.0, math.cos(math.pi * x / 0.24)) ** 2 if abs(x) < 0.12 else 0.0
        s = w["s"] * (0.22 + 0.9 * puls(0.3) + 0.65 * puls(0.72) + 0.06 * math.sin(3 * ph))
    else:
        aus = math.radians(w["aus"])
        s = w["s"] * (1.0 + 0.18 * math.sin(ph + 1.0) + 0.08 * math.sin(3 * ph + 0.4))
    if "reihe" in w:
        s = w["s"] * _reihe(w, t, sz["T"])
    if "richtungen" in w:
        return s * _richtung(w["richtungen"], t, sz["T"])
    return -s * np.array([math.sin(aus), 0.0, math.cos(aus)])


def _richtung(r, t, T):
    """Richtung (Einheitsvektor) der Reihe r zur Zeit t, periodisch, linear zwischen den Werten und neu normiert."""
    x = (t / T) % 1.0 * len(r)
    i = int(math.floor(x)) % len(r)
    f = x - math.floor(x)
    v = np.asarray(r[i]) * (1 - f) + np.asarray(r[(i + 1) % len(r)]) * f
    return v / max(1e-9, np.linalg.norm(v))


def flatter_vorbereiten(fl, T, seed_bahnen=NB):
    """Frequenzen und Phasen des Flatterns (fester Seed). Frequenzen werden auf ganze Vielfache von 1/T gerundet: die Schleife bleibt nahtlos."""
    rng = np.random.default_rng(int(fl.get("seed", 3)))
    lo, hi = fl.get("hz", (2.2, 4.2))
    n = int(fl.get("n", 3))
    fr = np.round(rng.uniform(lo, hi, (seed_bahnen, n)) * T) / T           # je Bahn n Frequenzen
    ph = rng.uniform(0, 2 * math.pi, (seed_bahnen, n, 2))                  # je Frequenz Phase quer und senkrecht
    gw = rng.uniform(0.6, 1.0, (seed_bahnen, n))
    gw /= np.sqrt((gw ** 2).sum(axis=1, keepdims=True))
    return dict(fr=fr, ph=ph, gw=gw)


def flatter_beschleunigung(fl, vor, t, w, s0, ebene, bahn):
    """Schnelles Flattern (Runde 9t): Beschleunigung (NP, 3) quer zum Wind (waagerecht) und etwas senkrecht. Staerke a (m/s^2) bei
    Grundwind, waechst mit (|Wind|/Grundwind)^boe (in Boeen mehr), nach unten mit (Ebene/NG)^saum (Saum flattert am meisten); jede Bahn hat
    eigene Frequenzen (hz), die Phase laeuft je Ebene um welle (Bruchteil einer Periode) weiter: eine Welle laeuft den Mantel hinunter."""
    sw = float(np.linalg.norm(w))
    if sw < 1e-6 or fl.get("a", 0) <= 0:
        return np.zeros((len(ebene), 3))
    d = w / sw
    q = np.array([-d[2], 0.0, d[0]])
    qn = np.linalg.norm(q)
    q = q / qn if qn > 1e-6 else np.array([1.0, 0.0, 0.0])
    amp = fl["a"] * (sw / max(1e-6, s0)) ** fl.get("boe", 1.0)
    e = ebene / float(NG)
    arg = 2 * math.pi * (vor["fr"][bahn] * t - fl.get("welle", 0.2) * e[:, None])        # (NP, n)
    quer = (vor["gw"][bahn] * np.sin(arg + vor["ph"][bahn, :, 0])).sum(axis=1)
    senk = (vor["gw"][bahn] * np.sin(arg + vor["ph"][bahn, :, 1])).sum(axis=1)
    gew = amp * e ** fl.get("saum", 1.5)
    return gew[:, None] * (quer[:, None] * q[None, :] + fl.get("senkrecht", 0.4) * senk[:, None] * np.array([0.0, 1.0, 0.0])[None, :])


def luft_je_bahn(t, T):
    """Schwankung des Windes je Bahn (Flattern): 1 +- 0,18, jede Bahn mit eigener ganzer Frequenz und Phase."""
    j = np.arange(NB)
    return 1.0 + 0.18 * np.sin(2 * math.pi * t / T * (2 + j % 3) + j * 2.399)


def koerper_bewegung(sz, n, warm):
    """Spielerzustand je Tick (n Ticks nach einem Vorlauf von warm Ticks): Ort (x,z), Blickrichtung yaw (rad), Tempo (m/s)."""
    t = (np.arange(-warm, n) * DT)
    v = np.zeros_like(t)
    yaw = np.zeros_like(t)
    if sz["name"] == "lauf":                 # 0,5 s Stand, 0,1 s Anlauf (balance.json: accelerationTime), Lauf, Halt in 0,1 s
        v = 6.0 * (np.clip((t - 0.5) / 0.1, 0, 1) - np.clip((t - 1.9) / 0.1, 0, 1))
    elif sz["name"] == "drehung":            # 0,5 s Stand, 180 Grad in 0,25 s, danach 90 Grad zurueck in 0,2 s
        yaw = math.pi * _glatt((t - 0.5) / 0.25) - 0.5 * math.pi * _glatt((t - 2.4) / 0.2)
    x = np.cumsum(v * np.sin(yaw)) * DT
    z = np.cumsum(v * np.cos(yaw)) * DT
    # Gang: Hueftschwingung und Kniebeugung, Amplitude folgt dem Tempo mit kurzer Verzoegerung
    g = np.zeros_like(t)
    for i in range(1, len(t)):
        g[i] = g[i - 1] + (min(1.0, v[i] / 6.0) - g[i - 1]) * (1 - math.exp(-DT / 0.08))
    ph = np.cumsum(2 * math.pi * 1.7 * g) * DT
    return dict(t=t, x=x, z=z, yaw=yaw, v=v, gang=g, phase=ph)


def beinwinkel(kb):
    """Hueftwinkel theta (>0 = Bein nach hinten) und Kniebeugung kappa je Seite aus der Gangphase."""
    A, K = math.radians(32.0), math.radians(60.0)
    g, ph = kb["gang"], kb["phase"]
    out = {}
    for seite, off in (("l", 0.0), ("r", math.pi)):
        s = ph + off
        out["theta_" + seite] = -A * g * np.sin(s)               # vorn schwingt negativ = Bein nach vorn
        out["kappa_" + seite] = K * g * np.maximum(0.0, np.cos(s)) ** 1.5
    return out


def zur_welt(Xl, x, z, yaw):
    c, s = math.cos(yaw), math.sin(yaw)
    Xl = np.asarray(Xl, float)
    return np.stack([c * Xl[..., 0] + s * Xl[..., 2] + x, Xl[..., 1], -s * Xl[..., 0] + c * Xl[..., 2] + z], axis=-1)


def zum_koerper(Xw, x, z, yaw):
    c, s = math.cos(yaw), math.sin(yaw)
    dx, dz = Xw[..., 0] - x, Xw[..., 2] - z
    return np.stack([c * dx - s * dz, Xw[..., 1], s * dx + c * dz], axis=-1)


def zwang(rig, X, kap, grenzen):
    """Ein Satz Zwaenge im Koerperrahmen: Gliedlaengen + Winkelgrenze, Quer-Verbindungen, Kapseln."""
    p = rig.p
    for _ in range(p["durchlaeufe"]):
        for k in range(1, NG + 1):                                   # Kette von der Wurzel nach unten
            idx = np.arange(NB) * (NG + 1) + k
            d = X[idx] - X[idx - 1]
            l = np.maximum(np.linalg.norm(d, axis=1), 1e-9)
            dirn = d / l[:, None]
            if grenzen:
                r = rig.ruhe_dir[idx]
                cosw = np.clip((dirn * r).sum(axis=1), -1.0, 1.0)
                th = rig.kegel[idx]
                zu = cosw < np.cos(th)
                if zu.any():
                    perp = dirn - cosw[:, None] * r
                    pn = np.maximum(np.linalg.norm(perp, axis=1), 1e-9)
                    neu = np.cos(th)[:, None] * r + np.sin(th)[:, None] * perp / pn[:, None]
                    dirn = np.where(zu[:, None], neu, dirn)
            X[idx] = X[idx - 1] + dirn * rig.laenge[idx][:, None]
        for (a, b), l0 in zip(rig.quer, rig.quer_ruhe):              # benachbarte Bahnen halten Abstand
            d = X[a] - X[b]
            l = max(np.linalg.norm(d), 1e-9)
            ziel = min(max(l, p["quer_min"] * l0), p["quer_max"] * l0)
            ziel += (l0 - ziel) * p["quer_steif"]
            k = (l - ziel) / l * 0.5
            X[a] -= d * k
            X[b] += d * k
        if grenzen and kap is not None:
            _, A, B, R = kap
            Xf = X[rig.frei]
            X[rig.frei] = aus_kapseln(Xf, A, B, rig.m_punkt[rig.frei], durchlaeufe=1)
    return X


def simuliere(rig, sz, grenzen=True, vorlauf=4.0):
    """Rechnet den Lauf Tick fuer Tick. Gibt je Tick die Punktlagen im Koerperrahmen und den Spielerzustand zurueck.

    Verlet-Integration in der Welt: x' = x + (x - x_alt) - zeta-Daempfung der Relativgeschwindigkeit + a dt^2, mit
    a = -omega^2 (x - Ziel) + c_luft * f * (Wind - Geschwindigkeit) und Ziel = starr mit dem Koerper mitbewegte Ruhelage."""
    n = int(round(sz["T"] * 60))
    warm = int(round(vorlauf * 60)) if sz["schleife"] and sz["wind"] else 0
    kb = koerper_bewegung(sz, n, warm)
    bw = beinwinkel(kb)
    p = rig.p
    dam = 1.0 - np.exp(-2.0 * p["zeta"] * rig.omega * DT)             # Daempfung der Relativgeschwindigkeit je Tick
    N = n + warm
    Xl_aus = np.zeros((N, NP, 3))
    X = zur_welt(rig.rest, kb["x"][0], kb["z"][0], kb["yaw"][0])
    Xalt = X.copy()
    Zalt = X.copy()
    fl = (sz["wind"] or {}).get("flatter")
    fl_vor = flatter_vorbereiten(fl, sz["T"]) if fl else None
    for i in range(N):
        x0, z0, yw = kb["x"][i], kb["z"][i], kb["yaw"][i]
        ziel = zur_welt(rig.rest, x0, z0, yw)
        t = (i - warm) * DT
        w = wind_zeit(sz, t) if sz["wind"] else np.zeros(3)
        mod = luft_je_bahn(t, _takt(sz)) if sz["wind"] else np.ones(NB)
        vel = (X - Xalt) / DT
        rel = w[None, :] - vel
        rn = np.linalg.norm(rel, axis=1, keepdims=True)
        richt = rel / np.maximum(rn, 1e-9)
        nrm = np.stack([np.cos(yw) * rig.normalen[:, 0] + np.sin(yw) * rig.normalen[:, 2], np.zeros(NB),
                        -np.sin(yw) * rig.normalen[:, 0] + np.cos(yw) * rig.normalen[:, 2]], axis=1)[rig.bahn]
        f = 0.35 + 0.65 * np.abs((richt * nrm).sum(axis=1))
        a = -(rig.omega ** 2)[:, None] * (X - ziel) + p["c_luft"] * (f * mod[rig.bahn])[:, None] * rel
        if fl:
            a = a + flatter_beschleunigung(fl, fl_vor, t, w, sz["wind"]["s"], rig.ebene, rig.bahn)
        relv = (X - Xalt) - (ziel - Zalt)
        Xn = X + (X - Xalt) - dam[:, None] * relv + a * DT * DT
        Xn[rig.ebene == 0] = ziel[rig.ebene == 0]
        kap = kapseln(bw["theta_l"][i], bw["kappa_l"][i], bw["theta_r"][i], bw["kappa_r"][i])
        Xl = zum_koerper(Xn, x0, z0, yw)
        Xl = zwang(rig, Xl, kap, grenzen)
        Xn = zur_welt(Xl, x0, z0, yw)
        Xalt, X, Zalt = X, Xn, ziel
        Xl_aus[i] = Xl
    sl = slice(warm, N)
    res = dict(X=Xl_aus[sl], n=n, szenario=sz, grenzen=grenzen,
               x=kb["x"][sl], z=kb["z"][sl], yaw=kb["yaw"][sl], v=kb["v"][sl])
    for k, vv in bw.items():
        res[k] = vv[sl]
    return res


def kapseln_tick(res, i):
    return kapseln(res["theta_l"][i], res["kappa_l"][i], res["theta_r"][i], res["kappa_r"][i])


def mantel_tick(rig, res, i):
    return rig.verformen(res["X"][i], (res["theta_l"][i], res["kappa_l"][i], res["theta_r"][i], res["kappa_r"][i]), res["grenzen"])


# --- Modell laden (Blender) und Pruefung ----------------------------------------------------------------------------------
def spiel_verts(obj):
    co = np.empty(len(obj.data.vertices) * 3)
    obj.data.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)
    return np.stack([co[:, 0], co[:, 2], -co[:, 1]], axis=1)          # Blender (x, -z, y) -> Spiel (x, y, z)


def nach_blender(v):
    return np.stack([v[:, 0], -v[:, 2], v[:, 1]], axis=1)


class Figur:
    """hunter.glb in Blender laden und die Teile als Spiel-Koordinaten bereithalten."""

    def __init__(self, glb, symmetrie="rechts"):
        """symmetrie: 'alt' = Mantel wie im Modell (linke Haelfte am Saum bis 22 cm weiter ausgestellt als die rechte, siehe
        LIESMICH), 'rechts' = coat_l wird in der Probekopie als Spiegelbild von coat_r gesetzt, 'links' umgekehrt."""
        import bpy
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.gltf(filepath=glb)
        self.objs = {o.name.split(".")[0]: o for o in bpy.data.objects if o.type == "MESH"}
        self.symmetrie = symmetrie
        if symmetrie != "alt":
            self._spiegeln("coat_r" if symmetrie == "rechts" else "coat_l")
        self.verts, self.tris = {}, {}
        for n, o in self.objs.items():
            self.verts[n] = spiel_verts(o)
            self.tris[n] = np.array([tuple(p.vertices) for p in o.data.polygons], dtype=np.int64)
        nl = len(self.verts["coat_l"])
        self.mantel_v = np.concatenate([self.verts["coat_l"], self.verts["coat_r"]])
        self.mantel_t = np.concatenate([self.tris["coat_l"], self.tris["coat_r"] + nl])
        self.n_l = nl
        hose = self.verts["leg_hose"]
        self.hose_seite = np.where(hose[:, 0] < 0, 0, 1)
        self.beine = {"l": np.concatenate([hose[hose[:, 0] < 0], self.verts["boot_l"]]),
                      "r": np.concatenate([hose[hose[:, 0] >= 0], self.verts["boot_r"]])}
        self.gruppen = {}
        for g, namen in GRUPPEN.items():
            self.gruppen[g] = namen
        self.arm_punkte = np.concatenate([self.verts[n] for n in GRUPPEN['arm_l'] + ('belt', 'buckle')])

    def _spiegeln(self, quelle):
        """Die andere Mantelhaelfte durch das Spiegelbild (x -> -x) der Quellhaelfte ersetzen, nur in der geladenen Kopie."""
        ziel = "coat_l" if quelle == "coat_r" else "coat_r"
        q, z = self.objs[quelle], self.objs[ziel]
        assert np.allclose(q.location, z.location) and not any(abs(v - 1.0) > 1e-6 for v in q.scale), "Spiegeln braucht gleichen Ort"
        me = q.data.copy()
        me.name = ziel + "_gespiegelt"
        co = np.empty(len(me.vertices) * 3)
        me.vertices.foreach_get("co", co)
        co = co.reshape(-1, 3)
        co[:, 0] *= -1.0
        me.vertices.foreach_set("co", co.ravel())
        me.flip_normals()
        me.update()
        z.data = me

    def beinteile(self, theta_l, kappa_l, theta_r, kappa_r):
        """Posierte Beinteile: {Name: Ecken}. leg_hose enthaelt beide Beine (je Seite eigene Drehung)."""
        h = self.verts["leg_hose"]
        hl = bein_punkte(h, "l", theta_l, kappa_l)
        hr = bein_punkte(h, "r", theta_r, kappa_r)
        return {"leg_hose": np.where((self.hose_seite == 0)[:, None], hl, hr),
                "boot_l": bein_punkte(self.verts["boot_l"], "l", theta_l, kappa_l),
                "boot_r": bein_punkte(self.verts["boot_r"], "r", theta_r, kappa_r)}

    def gruppen_netze(self, res, i):
        """Pruefgruppen im Tick i als {Gruppe: (Ecken, Dreiecke)}."""
        bt = self.beinteile(res["theta_l"][i], res["kappa_l"][i], res["theta_r"][i], res["kappa_r"][i])
        out = {}
        for g, namen in self.gruppen.items():
            vs, ts, off = [], [], 0
            for nm in namen:
                if nm.startswith("leg_hose:"):
                    verts = bt["leg_hose"]
                    seite = 0 if nm.endswith("l") else 1
                    tr = self.tris["leg_hose"]
                    keep = self.hose_seite[tr[:, 0]] == seite
                    vs.append(verts)
                    ts.append(tr[keep] + off)
                    off += len(verts)
                    continue
                verts = bt[nm] if nm in bt else self.verts[nm]
                vs.append(verts)
                ts.append(self.tris[nm] + off)
                off += len(verts)
            out[g] = (np.concatenate(vs), np.concatenate(ts))
        return out


def durchstiche(fig, V, res, i, ausnahmen=None, paare=False):
    """Anzahl sich schneidender Dreieckspaare je Gruppe zwischen verformtem Mantel V und den Koerperteilen im Tick i.
    ausnahmen: {Gruppe: Menge von Mantel-Dreiecken}, die schon in der Ruhelage des Modells mit der Gruppe durchdringen."""
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree
    mt = BVHTree.FromPolygons([Vector(p) for p in V.tolist()], [tuple(t) for t in fig.mantel_t.tolist()], epsilon=0.0)
    out = {}
    for g, (vs, ts) in fig.gruppen_netze(res, i).items():
        bt = BVHTree.FromPolygons([Vector(p) for p in vs.tolist()], [tuple(t) for t in ts.tolist()], epsilon=0.0)
        pr = set(map(tuple, mt.overlap(bt)))
        if ausnahmen and g in ausnahmen:
            pr = {p for p in pr if p[0] not in ausnahmen[g]}
        out[g] = pr if paare else len(pr)
    return out


def ruhe_res():
    z = np.zeros(1)
    return dict(theta_l=z, kappa_l=z, theta_r=z, kappa_r=z)


def ruhe_ausnahmen(fig):
    """Paare, die das Modell selbst in der Ruhelage durchdringt (linke Hand/Manschette/Rueschen im Mantel): kein Fehler der Bewegung."""
    d = durchstiche(fig, fig.mantel_v, ruhe_res(), 0, paare=True)
    return {g: {p[0] for p in pr} for g, pr in d.items()}


HANDZONE_GRUPPEN = ("arm_l", "koerper")      # nur Hand und Guertel sind Modellbestand; Beine und Stiefel gehoeren zu den Grenzen


def rig_bauen(fig, param=None, ringe=2):
    """Rig fuer die Figur plus die Handzone. Das Modell selbst durchdringt in Ruhe: die linke Hand mit Manschette und Rueschen
    haengt im Mantel (53 Mantel-Dreiecke). Diese Dreiecke und ihre Nachbarn (ringe Ringe) heissen Handzone: ihre Ecken bleiben
    am Koerper (blenden ueber hand_blend aus), und die Pruefung zaehlt dort nichts, weil es ein Fehler des Modells ist, nicht der
    Bewegung (Meldung an den Grafikdesigner, siehe LIESMICH). Gibt (rig, ausnahmen) zurueck, ausnahmen = {Gruppe: Dreiecke}."""
    basis = set()
    for g, tris in ruhe_ausnahmen(fig).items():
        if g in HANDZONE_GRUPPEN:                        # Beine und Stiefel nie: dort darf der Mantel in Ruhe nicht stecken (Runde 3)
            basis |= tris
    zone = np.zeros(len(fig.mantel_t), bool)
    zone[sorted(basis)] = True
    for _ in range(ringe):
        ecken = np.unique(fig.mantel_t[zone])
        zone |= np.isin(fig.mantel_t, ecken).any(axis=1)
    zone_t = set(np.nonzero(zone)[0].tolist())
    ausn = {g: zone_t for g in HANDZONE_GRUPPEN if g in fig.gruppen} if zone_t else {}
    fest = [fig.arm_punkte, fig.mantel_v[fig.mantel_t[sorted(zone_t)].ravel()]] if zone_t else [fig.arm_punkte]
    return Rig(fig.mantel_v, fig.beine, param, fig.mantel_t, np.concatenate(fest)), ausn


# --- Feinschliff gegen die echten Netze (Blender) ------------------------------------------------------------------------

def fein(fig, rig, V, res, i, ausn, rand=0.008, laeufe=5, reichweite=0.07, rand_bein=0.014):
    """Schiebt Mantelecken und Dreiecks-Stuetzpunkte, die nach der Kapsel-/Profil-Projektion naeher als rand an den posierten Netzen
    von Beinen, Koerper und Arm liegen, entlang der Netznormalen heraus. Die Kapseln und Profile
    bleiben die eigentliche Grenze (und das, was das Spiel rechnen wuerde); das hier faengt die Millimeter dazwischen ab.
    Ecken der Ruhe-Dreiecke (ausn) bleiben unberuehrt, ihr Durchdringen kommt vom Modell."""
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree
    netze = fig.gruppen_netze(res, i)
    bv = []
    for g, (vs, ts) in netze.items():
        bv.append((BVHTree.FromPolygons([Vector(p) for p in vs.tolist()], [tuple(t) for t in ts.tolist()], epsilon=0.0),
                   rand_bein if g.startswith("bein") else rand, g.startswith("bein")))
    frei = np.ones(len(V), bool)
    for g, tris in ausn.items():
        frei[np.unique(fig.mantel_t[sorted(tris)])] = False
    V = np.array(V, float)

    def raus(P, fest):
        """fest[k]: Punkt gehoert zur Handzone und wird nur von den Beinen (Hose, Stiefel) weggeschoben, nicht von Hand und Koerper."""
        P = P.copy()
        for k in range(len(P)):
            p = Vector(P[k])
            for _ in range(2):
                bewegt = False
                for b, rd, bein in bv:
                    if fest[k] and not bein:
                        continue
                    r = b.find_nearest(p, reichweite)
                    if r[0] is None:
                        continue
                    loc, nrm, _, dist = r
                    if rd > rand and p.y > RAND_BEIN_BIS:               # Hueftbereich (Hand klemmt am Oberschenkel): normaler Rand
                        rd = rand
                    if dist < rd:                                       # tief innen klaert die Projektion davor, nicht die Normale
                        p = loc + nrm * rd
                        bewegt = True
                if not bewegt:
                    break
            P[k] = p
        return P

    fest_s = ~frei[rig.s_idx].any(axis=1)                              # Stuetzpunkt auf Dreieck mit nur festen Ecken
    for _ in range(laeufe):
        W = raus(V, ~frei)
        S = rig.s_punkte(V)
        d = raus(S, fest_s) - S
        bew = np.abs(d).max(axis=1) > 1e-9
        if not np.any(np.abs(W - V).max(axis=1) > 1e-9) and not bew.any():
            break
        num = np.zeros_like(V)
        den = np.zeros(len(V))
        for j in range(3):
            np.add.at(num, rig.s_idx[:, j], rig.s_w[:, j, None] * d)
            np.add.at(den, rig.s_idx[:, j], rig.s_w[:, j])
        V = W + num / np.maximum(den, 1e-9)[:, None]
    return nachschliff(fig, V, netze, frei)


def nachschliff(fig, V, netze, frei, schritt=0.004, paesse=12, abstand=0.0035, grenze=0.06):
    """Dreiecke, die ein Netz noch schneiden oder ihm naeher als abstand kommen (die Stuetzpunkte haben die Kante zwischen zwei
    Ecken verfehlt, etwa an Knie oder Stiefelrand), werden ueber ihre Ecken waagerecht von der Achse des Netzes weg geschoben,
    bis es passt. Je Pass und Netz bewegt sich jede Ecke hoechstens einmal um schritt, insgesamt hoechstens grenze (6 cm)
    vom Eingang weg: die Handzone steckt im Lauf in der Hose, dort darf das nicht ins Unendliche laufen."""
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree
    V0 = np.array(V, float)
    V = V0.copy()
    ziele = []
    for g, (vs, ts) in netze.items():
        ziele.append((g, vs, ts, BVHTree.FromPolygons([Vector(p) for p in vs.tolist()], [tuple(t) for t in ts.tolist()], epsilon=0.0)))

    def schieben(vs, zv, ks):
        bew = False
        for k in ks:
            if not frei[k]:
                continue
            sl = vs[zv][np.abs(vs[zv][:, 1] - V[k, 1]) < 0.03]
            if len(sl) == 0:
                continue
            c = sl[:, [0, 2]].mean(axis=0)
            d = np.array([V[k, 0] - c[0], 0.0, V[k, 2] - c[1]])
            n = np.linalg.norm(d)
            if n > 1e-6 and np.linalg.norm(V[k] - V0[k]) < grenze:
                V[k] += d / n * schritt
                bew = True
        return bew

    for _ in range(paesse):
        mb = BVHTree.FromPolygons([Vector(p) for p in V.tolist()], [tuple(t) for t in fig.mantel_t.tolist()], epsilon=0.0)
        bewegt = False
        for g, vs, ts, bt in ziele:
            paare = mb.overlap(bt)
            if not paare:
                continue
            zv = np.unique(ts)
            ks = sorted({int(k) for ci, _ in paare for k in fig.mantel_t[ci]})
            bewegt |= schieben(vs, zv, ks)
        # Abstand: Ecken, Mitte und Kantenmitten der Dreiecke nahe der Beine duerfen dem Netz nicht naeher als abstand kommen
        # (die Ueberlappung ist weg, aber die Kante streift das Knie noch im Millimeterbereich; der harte Check meldet das).
        tn = fig.mantel_t[V[fig.mantel_t].mean(axis=1)[:, 1] < RAND_BEIN_BIS + 0.05]
        if len(tn):
            a, b, c = V[tn[:, 0]], V[tn[:, 1]], V[tn[:, 2]]
            pts = np.stack([a, b, c, (a + b + c) / 3, (a + b) / 2, (b + c) / 2, (c + a) / 2], axis=1)
            for g, vs, ts, bt in ziele:
                if not g.startswith("bein"):
                    continue
                zv = np.unique(ts)
                ks = set()
                for j in range(len(tn)):
                    if any(bt.find_nearest(Vector(q), abstand)[0] is not None for q in pts[j]):
                        ks.update(int(k) for k in tn[j])
                bewegt |= schieben(vs, zv, sorted(ks))
        if not bewegt:
            break
    return V


def mantel_folge(fig, rig, res, ausn, fein_an=True, text=None):
    """Mantelecken aller Ticks eines Laufs (n, Ecken, 3), mit Feinschliff. Ohne Grenzen kein Feinschliff."""
    out = np.zeros((res["n"], len(fig.mantel_v), 3))
    for i in range(res["n"]):
        V = mantel_tick(rig, res, i)
        if fein_an and res["grenzen"]:
            V = fein(fig, rig, V, res, i, ausn)
        out[i] = V
        if text and i % 60 == 0:
            print(text, i, "/", res["n"], flush=True)
    return out


def param_lesen(text):
    """'k=v,k=v' -> {k: float}; Schluessel muessen in PARAM stehen (Tippfehler sonst unbemerkt)."""
    out = {}
    for kv in filter(None, text.split(",")):
        k, v = kv.split("=")
        if k not in PARAM:
            raise SystemExit("unbekannter Parameter %s (gueltig: %s)" % (k, ", ".join(PARAM)))
        out[k] = float(v)
    return out


def folge_cache(fig, rig, res, ausn, ordner, schluessel):
    """mantel_folge, gespeichert als <ordner>/<schluessel>.npy (float32); ohne ordner wird nur gerechnet."""
    import os
    pfad = os.path.join(ordner, schluessel + ".npy") if ordner else ""
    if pfad and os.path.exists(pfad):
        return np.load(pfad).astype(float)
    folge = mantel_folge(fig, rig, res, ausn, text=schluessel)
    if pfad:
        os.makedirs(ordner, exist_ok=True)
        np.save(pfad, folge.astype(np.float32))
    return folge


def cache_name(szenario_name, param, ohne_grenzen=False, symmetrie="rechts"):
    import hashlib
    import json
    h = hashlib.md5(json.dumps(dict(PARAM, **(param or {}), _grenzen=GRENZEN_VERSION), sort_keys=True).encode()).hexdigest()[:6]
    return "%s%s_%s_%s" % (szenario_name, "_ohne" if ohne_grenzen else "", symmetrie, h)


# --- Symmetrie in Ruhe ----------------------------------------------------------------------------------------------------
def symmetrie_ruhe(rig, V):
    """Misst, wie weit der Mantel in Ruhe von einem Spiegelbild an x = 0 abweicht.
    Bahnpaare (j, 11-j): Ruhelage der Glieder (Ebenen 1..4) gegen den gespiegelten Gegenpunkt in cm, dazu der Winkel der
    Gliedrichtung (Grad). Ecken: Abstand jeder Ecke von V zur naechsten Ecke des gespiegelten V in cm (Mittel, Maximum).
    Gibt dict(bahn_cm, bahn_grad, ecke_mittel_cm, ecke_max_cm) zurueck."""
    R = rig.rest.reshape(NB, NG + 1, 3)
    spiegel = np.array([-1.0, 1.0, 1.0])
    cm, grad = 0.0, 0.0
    for j in range(NB // 2):
        a, b = R[j, 1:], R[NB - 1 - j, 1:] * spiegel
        cm = max(cm, float(np.linalg.norm(a - b, axis=1).max()) * 100)
        da = np.diff(R[j], axis=0)
        db = np.diff(R[NB - 1 - j] * spiegel, axis=0)
        c = (da * db).sum(1) / (np.linalg.norm(da, axis=1) * np.linalg.norm(db, axis=1))
        grad = max(grad, float(np.degrees(np.arccos(np.clip(c, -1, 1))).max()))
    m = V * spiegel
    nn = np.empty(len(V))
    for k in range(0, len(V), 256):
        nn[k:k + 256] = np.linalg.norm(V[k:k + 256, None, :] - m[None, :, :], axis=2).min(axis=1)
    return dict(bahn_cm=round(cm, 2), bahn_grad=round(grad, 1), ecke_mittel_cm=round(float(nn.mean()) * 100, 2),
                ecke_max_cm=round(float(nn.max()) * 100, 2))


def spiegel_abweichung(fig):
    """Spiegelbild-Pruefung der Modellhaelften (Issue #1134): coat_l gegen coat_r an x = 0, Ecke fuer Ecke (Ecke i links gegen Ecke i
    rechts, die Reihenfolge ist beim Spiegeln erhalten, siehe mantel_spiegeln.py). Gibt dict(ecken_gleich, max_mm, mittel_mm) zurueck;
    bei verschiedener Eckenzahl (Modell mit freihaendig gebauter linker Haelfte) ist ecken_gleich False und max_mm unendlich."""
    if fig.symmetrie != "alt":
        raise SystemExit("spiegel_abweichung prueft die Datei, wie sie geschrieben ist: Figur mit symmetrie='alt' laden (hier: '%s'); sonst wird das intern erzeugte Spiegelbild geprueft." % fig.symmetrie)
    l, r = fig.verts["coat_l"], fig.verts["coat_r"]
    if len(l) != len(r):
        return dict(ecken_gleich=False, max_mm=float("inf"), mittel_mm=float("inf"))
    d = np.linalg.norm(l - r * np.array([-1.0, 1.0, 1.0]), axis=1) * 1000
    return dict(ecken_gleich=True, max_mm=round(float(d.max()), 4), mittel_mm=round(float(d.mean()), 4))


def spiegel_folge(fig, folge):
    """Wie weit die simulierte linke Haelfte vom Spiegelbild der rechten abweicht (Ecke fuer Ecke, alle Bilder): dict(mittel_mm, p95_mm, max_mm).
    Die Umgebung ist nicht spiegelgleich (Hand, Scheide, Bein-Takt, Wind je Bahn), also eine Kennzahl, kein harter Grenzwert."""
    f = np.asarray(folge, float)
    if f.shape[1] != 2 * fig.n_l:                      # verschiedene Eckenzahl: keine Ecke-fuer-Ecke-Entsprechung
        return dict(mittel_mm=float("inf"), p95_mm=float("inf"), max_mm=float("inf"))
    l, r = f[:, :fig.n_l], f[:, fig.n_l:]
    d = np.linalg.norm(l - r * np.array([-1.0, 1.0, 1.0]), axis=2) * 1000
    return dict(mittel_mm=round(float(d.mean()), 2), p95_mm=round(float(np.percentile(d, 95)), 2), max_mm=round(float(d.max()), 2))


# --- Harter Durchdringungs-Check (durchdringung_check.py) -----------------------------------------------------------------------
RUHE_AUSNAHME = ("arm_l", "hand_l", "cuff_-1", "ruffle_-1_0", "ruffle_-1_1", "belt", "buckle")   # Modellbestand in Ruhe: Hand im Mantel, Guertel darueber; Beine und Stiefel nie


def bewegung_rahmen(fig, res, folge, i):
    """Alle bewegten Teile im Tick i als {Name: Ecken}: Mantelhaelften aus der Folge, Hose und Stiefel in der posierten Lage."""
    bt = fig.beinteile(res["theta_l"][i], res["kappa_l"][i], res["theta_r"][i], res["kappa_r"][i])
    bt["coat_l"] = folge[i][:fig.n_l]
    bt["coat_r"] = folge[i][fig.n_l:]
    return bt


def bewegung_schreiben(fig, res, folge, pfad):
    """Bewegung als .npz ablegen (je Teil (Ticks, Ecken, 3)), damit durchdringung_check.py auch allein darauf laufen kann."""
    teile = {k: [] for k in ("coat_l", "coat_r", "leg_hose", "boot_l", "boot_r")}
    for i in range(res["n"]):
        for k, v in bewegung_rahmen(fig, res, folge, i).items():
            teile[k].append(v)
    np.savez_compressed(pfad, **{k: np.array(v, np.float32) for k, v in teile.items()})


def durchdringung_pruefen(fig, res, folge, name="", bild_ordner="", toleranz=0.002, jeden=1, ausgabe=True):
    """Ruft den harten Check auf (echte Netze aller anderen Teile). Gibt True zurueck, wenn ROT. Siehe durchdringung_check.py."""
    import durchdringung_check as dc
    ruhe = bewegung_rahmen(fig, ruhe_res(), np.concatenate([fig.verts["coat_l"], fig.verts["coat_r"]])[None], 0)
    tr, bl, sek = dc.pruefe(fig.verts, fig.tris, lambda i: bewegung_rahmen(fig, res, folge, i), res["n"], ("coat_l", "coat_r"),
                            ruhe=ruhe, ruhe_ausnahme=RUHE_AUSNAHME, ausnahme_ab_y=RAND_BEIN_BIS, toleranz=toleranz, jeden=jeden, bild_ordner=bild_ordner, name=name)
    return dc.bericht(tr, bl, sek, res["n"], name) if ausgabe else bool(tr)


def form_pruefen(fig, name="form", bild_ordner="", toleranz=0.002, ausgabe=True):
    """Harter Durchdringungs-Check der AUSGANGSFORM (Modell in Ruhelage, ohne Simulation; Issue #1134). Die Szenarien-Pruefung sieht nur
    simulierte Bilder, in denen die Grenzen (Kapseln, Beinprofil) den Stoff schon aus dem Bein geschoben haben; die Form im glb und
    damit das Bild des Modells pruefen sie nicht. Ausnahmen wie sonst nur fuer den Modellbestand (Hand, Manschette, Guertel; RUHE_AUSNAHME
    gilt hier als Zielliste, aber ohne Ruhe-Ausnahme je Dreieck: es wird jeder Treffer gezaehlt, ausser die Ziele in RUHE_AUSNAHME).
    Gibt True zurueck, wenn ROT."""
    import durchdringung_check as dc
    v = np.concatenate([fig.verts["coat_l"], fig.verts["coat_r"]])[None]
    rahmen = bewegung_rahmen(fig, ruhe_res(), v, 0)
    tr, bl, sek = dc.pruefe(fig.verts, fig.tris, lambda i: rahmen, 1, ("coat_l", "coat_r"), ausser=RUHE_AUSNAHME, toleranz=toleranz,
                            bild_ordner=bild_ordner, name=name)
    # Der Mantel liegt am Koerper an (Kragen/Guertel, im Original-Modell ebenso: 11+2 Dreiecke, 0 mm tief): nur dieses Anliegen
    # (ABSTAND gegen body) zaehlt hier nicht; Ueberlapp und Eindringen in den Koerper schon.
    anliegen = [t for t in tr if t["art"] == "ABSTAND" and t["gegen"] == "body"]
    tr = [t for t in tr if t not in anliegen]
    bl = sorted({t["bild"] for t in tr})
    if anliegen:
        print("DURCHDRINGUNG %s anliegen am Koerper (Modellbestand, nicht gezaehlt): %s" % (name, {t["teil"]: t["anzahl"] for t in anliegen}))
    return dc.bericht(tr, bl, sek, 1, name) if ausgabe else bool(tr)


def naehte_zu(fig, grenze_mm=0.01, ausgabe=True):
    """Naehte zu (Issue #1134): Ecken, die im reinen Spiegelbild von coat_r am selben Ort lagen (UV-/Normalen-Naht), muessen in coat_l
    noch zusammenliegen (Grenze in mm). Nur sinnvoll, wenn coat_l aus dem Spiegelbild entstand (gleiche Eckenzahl und Reihenfolge).
    Gibt die Zahl der aufgerissenen Orte zurueck (inf, wenn nicht vergleichbar)."""
    if fig.symmetrie != "alt":
        raise SystemExit("naehte_zu prueft die Datei, wie sie geschrieben ist: Figur mit symmetrie='alt' laden (hier: '%s'); sonst wird das intern erzeugte Spiegelbild geprueft." % fig.symmetrie)
    l, r = fig.verts["coat_l"], fig.verts["coat_r"]
    if len(l) != len(r):
        if ausgabe:
            print("NAEHTE (%s) nicht vergleichbar: coat_l %d Ecken, coat_r %d" % ("coat_l", len(l), len(r)))
        return float("inf")
    spiegel = np.asarray(r, float) * np.array([-1.0, 1.0, 1.0])
    _, inv = np.unique(np.round(spiegel, 5), axis=0, return_inverse=True)
    inv = inv.ravel()
    orte = np.nonzero(np.bincount(inv) > 1)[0]
    auf, groesst = 0, 0.0
    for o in orte:
        p = np.asarray(l, float)[inv == o]
        w = np.linalg.norm(p - p[0], axis=1).max() * 1000
        groesst = max(groesst, w)
        auf += w > grenze_mm
    if ausgabe:
        print("NAEHTE coat_l: %d Orte mit mehreren Ecken, aufgerissen (> %.3f mm) %d, groesster Spalt %.2f mm -> %s"
              % (len(orte), grenze_mm, auf, groesst, "NAEHTE_ZU" if auf == 0 else "NAEHTE_AUF"))
    return int(auf)
