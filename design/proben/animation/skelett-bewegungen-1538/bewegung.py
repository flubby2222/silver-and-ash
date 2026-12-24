"""Choreografie des Armbrust-Skeletts, Probe #1538: Stehen, Gehen, Anlegen/Spannen, Schuss, Treffer, Ausweichen A/B, Ecke.

Jede Szene laeuft Tick fuer Tick (60/s) und liefert je Tick eine Matrix je Knochen (Modelldatei -> Welt), dazu die
Kamerabahnen der Ansichten. Zeiten sind Ticks, Laengen Meter, Winkel Grad. Braucht numpy (Python von Blender).

  python bewegung.py <repo> <zielordner>      schreibt <szene>.bew und <szene>-<ansicht>.kam
"""
import os
import struct
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import rig                                                                       # noqa: E402
from rig import NAMEN, NR, BUTT0, HANDGELENK, v, m4, um, rx, ry, rz, anw         # noqa: E402

# ---- Vorschlag fuer das Verhalten (Werte fuer balance.json, die Regel selbst baut die Code-Sitzung) -------------------
AUSLOESE = 5.0            # m: naeher -> ausweichen
LOESE = 7.0               # m: erst weiter weg wieder anlegen (Hysterese)
ANSAGE = 60               # Ticks Anlegen und Spannen (etwa 1 s), Schuss am Ende
GEHTEMPO = 2.0            # m/s
HAST_TEMPO = 3.6          # m/s (B)
SPRUNG_WEG = 1.9          # m je Sprung (A)
SPRUNG_DAUER = 46         # Ticks je Sprung (A): 9 Ducken, 19 Flug, 18 Fangen -> im Mittel 2,5 m/s
BOLZEN_TEMPO = 12.0       # m/s wie der Blutbolzen
SPIELER_TEMPO = 6.0       # assets/balance.json player.maxSpeed

# ---- Halle der Filme (Zellen zu 2 m, Rand ist Wand) -------------------------------------------------------------------
ZELLEN_X, ZELLEN_Z = 9, 13
BODEN_X = (2.0, (ZELLEN_X - 1) * 2.0)
BODEN_Z = (2.0, (ZELLEN_Z - 1) * 2.0)
ABSTAND_WAND = 0.65       # so nah kommt die Mitte der Figur an eine Wand


def glatt(u):
    u = min(max(u, 0.0), 1.0)
    return u * u * (3 - 2 * u)


def rein(u):              # beschleunigt
    u = min(max(u, 0.0), 1.0)
    return u * u * u


def raus(u):              # abgebremst
    u = min(max(u, 0.0), 1.0)
    return 1 - (1 - u) ** 3


def ueber(u, s=1.7):      # abgebremst mit Ueberschwingen
    u = min(max(u, 0.0), 1.0) - 1
    return 1 + u * u * ((s + 1) * u + s)


def gleich(u):
    return min(max(u, 0.0), 1.0)


def kurve(t, schluessel):
    """schluessel: [(tick, haltung, verlauf)] - der Verlauf gilt fuer den Weg DORTHIN."""
    if t <= schluessel[0][0]:
        return schluessel[0][1]
    for (ta, ha, _), (tb, hb, f) in zip(schluessel, schluessel[1:]):
        if t <= tb:
            return rig.mische(ha, hb, f((t - ta) / max(tb - ta, 1)))
    return schluessel[-1][1]


def plus(h, **werte):
    """Haltung h mit addierten Werten."""
    n = dict(h)
    for k, w in werte.items():
        n[k] = n[k] + np.array(w, float)
    return n


def mit(h, **werte):
    n = dict(h)
    for k, w in werte.items():
        n[k] = np.array(w, float).reshape(n[k].shape)
    return n


def winkel(a):
    return (a + 180.0) % 360.0 - 180.0


def gier_zu(von, nach):
    d = nach - von
    return float(np.degrees(np.arctan2(d[0], d[2])))


# ---- Haltungen -------------------------------------------------------------------------------------------------------
def butt_fuer(hand, xbrot):
    """Kolbenende so, dass das Handgelenk der vorderen (rechten) Hand bei `hand` liegt - der Arm ist nur 56 cm lang."""
    p, y, rr = xbrot
    return v(*hand) - (ry(y) @ rx(-p) @ rz(rr)) @ (HANDGELENK["r"] - BUTT0)


BEREIT = rig.ruhe_haltung()

# Anlegen: wie die abgenommene Haltung "announce" des Modells (Armbrust im Figurenraum, Kopf auf dem Schaft).
ZIELEN = rig.haltung(huefte=(0.0, -0.03, 0.0), hrot=(2, -2, 0), crot=(5, 12, 0), kopf=(12, -10, -9),
                     xb=(0.11, 1.585, 0.045), xbrot=(1.1, -2.9, 0), xbbrust=0, ofs_r=(0, 0, -0.02),
                     pol_l=(1.0, -0.9, 0.05), pol_r=(-0.8, -0.8, 0.0), kiefer=4)

# Spannen: die Armbrust steht mit der Nase im Boden, der linke Fuss im Buegel, das Gerippe faltet sich darueber.
SPANN_BUTT = (0.0, 0.838, 0.335)
SPANNEN = rig.haltung(huefte=(0.0, -0.41, -0.13), hrot=(16, 0, 0), crot=(46, 0, 0), kopf=(-50, 0, 0),
                      xb=SPANN_BUTT, xbrot=(-80, 0, 0), xbbrust=0, pol_l=(1.0, 0.1, -0.2), pol_r=(-1.0, 0.1, -0.2))


def griff_sehne(h, zug, anteil=1.0):
    """Beide Haende an der Sehne (lokal der Armbrust), die Sehne ist um zug gespannt."""
    zs = 0.52 - rig.SEHNE_HUB * zug
    ziel_l = v(0.115, -0.065, zs - 0.075)
    ziel_r = v(-0.160, -0.075, zs - 0.065)
    return mit(h, ofs_l=(ziel_l - (HANDGELENK["l"] - BUTT0)) * anteil, ofs_r=(ziel_r - (HANDGELENK["r"] - BUTT0)) * anteil,
               zug=zug)


# Ausweichen A: die Armbrust fliegt nach rechts aussen (nur die rechte Hand), der linke Arm zur anderen Seite.
DUCKEN_A = rig.haltung(huefte=(0.0, -0.33, -0.05), hrot=(14, 0, 0), crot=(34, -16, 0), kopf=(-30, 0, 0),
                       xb=butt_fuer((-0.48, 1.24, 0.14), (-6, -52, 10)), xbrot=(-6, -52, 10), xbbrust=1, frei_l=1, ziel_l=(0.42, 1.02, 0.42),
                       zrot_l=(30, 30, -20), pol_l=(0.35, -1.0, 0.15), pol_r=(-0.6, -1.0, -0.2), kiefer=10)
FLUG_A = rig.haltung(huefte=(0.0, -0.05, -0.08), hrot=(-12, 0, 0), crot=(-18, -24, 8), kopf=(24, 0, 12),
                     xb=butt_fuer((-0.54, 1.76, 0.0), (48, -72, 24)), xbrot=(48, -72, 24), xbbrust=1, frei_l=1, ziel_l=(0.60, 1.82, 0.10),
                     zrot_l=(-55, 20, 45), pol_l=(0.4, -1.0, -0.2), pol_r=(-0.3, -1.0, -0.1), kiefer=22)
FANGEN_A = rig.haltung(huefte=(0.03, -0.40, -0.06), hrot=(17, 6, -6), crot=(34, 12, -10), kopf=(-34, -8, -6),
                       xb=butt_fuer((-0.55, 1.30, 0.14), (14, -44, -12)), xbrot=(14, -44, -12), xbbrust=1, frei_l=1, ziel_l=(0.54, 1.14, 0.44),
                       zrot_l=(55, 25, -10), pol_l=(0.3, -1.0, 0.0), pol_r=(-0.6, -1.0, -0.1), kiefer=2)
TAUMEL_A = rig.haltung(huefte=(-0.03, -0.14, -0.02), hrot=(4, -5, 4), crot=(2, -18, 9), kopf=(2, 10, 12),
                       xb=butt_fuer((-0.55, 1.46, 0.06), (2, -55, -20)), xbrot=(2, -55, -20), xbbrust=1, frei_l=1, ziel_l=(0.55, 1.38, 0.05),
                       zrot_l=(-20, 30, 20), pol_l=(0.4, -1.0, -0.1), pol_r=(-0.7, -1.0, -0.2), kiefer=14)

# Ausweichen B: Ruecken zum Spieler, tief geduckt, die Armbrust quer an den Bauch gerissen, der Kopf dreht sich zurueck.
HAST_B = rig.haltung(huefte=(0.0, -0.19, 0.03), hrot=(17, 0, 0), crot=(27, 0, 0), kopf=(-30, 0, 0),
                     xb=butt_fuer((-0.14, 1.19, 0.23), (-28, -64, 16)), xbrot=(-28, -64, 16), xbbrust=1, pol_l=(1.0, -0.6, -0.5),
                     pol_r=(-1.0, -0.6, -0.2), kiefer=9)

# Ecke: in die Ecke gekauert, die Armbrust hochkant als Riegel vor dem Gesicht.
KAUERN = rig.haltung(huefte=(0.0, -0.42, -0.06), hrot=(8, 8, 0), crot=(24, 6, 0), kopf=(2, -4, 10),
                     xb=(0.30, 0.92, 0.53), xbrot=(42, -90, 80), xbbrust=0, ofs_r=(0.0, 0.0, -0.03),
                     pol_l=(0.8, -1.0, 0.0), pol_r=(-0.8, -1.0, 0.0), kiefer=8)


# ---- Fuesse ----------------------------------------------------------------------------------------------------------
STAND = {"l": (0.11, 0.10), "r": (-0.11, -0.06)}       # x, z des Knoechels in der Figur (Ruhe)
ANSCHLAG = {"l": (0.14, 0.22), "r": (-0.13, -0.13)}
BUEGEL = {"l": (0.035, 0.29), "r": (-0.20, -0.08)}     # linker Fuss in den Buegel
KNOECHEL_Y = 0.09


class Fuss:
    def __init__(self, pos, gier):
        self.pos, self.gier, self.nick = pos.copy(), gier, 0.0
        self.schwung = None

    def schritt(self, t, dauer, ziel, gier, hub):
        self.schwung = (t, max(dauer, 1), self.pos.copy(), ziel.copy(), self.gier, gier, hub)

    def tick(self, t):
        if self.schwung is None:
            self.nick = 0.0
            return
        t0, dauer, von, nach, g0, g1, hub = self.schwung
        u = min(max((t - t0) / dauer, 0.0), 1.0)
        w = glatt((u - 0.16) / 0.68)
        self.pos = von + (nach - von) * w
        h = hub * np.sin(np.pi * u) ** 0.55
        self.pos[1] += h
        self.gier = g0 + winkel(g1 - g0) * w
        # Zehen beim Abheben unten, beim Aufsetzen oben - nur so weit, wie der Fuss hoch ist
        grenze = float(np.degrees(np.arcsin(min(max(self.pos[1] - KNOECHEL_Y - 0.03, 0.0) / 0.19, 1.0))))
        self.nick = float(np.clip(30 * np.sin(2 * np.pi * u), -grenze, grenze))
        if u >= 1.0:
            self.schwung = None
            self.pos = nach.copy()
            self.nick = 0.0


# ---- Figur in der Welt -------------------------------------------------------------------------------------------------
class Figur:
    def __init__(self, ort, gier):
        self.ort = v(*ort)
        self.gier = float(gier)
        self.fuesse = {s: Fuss(self.boden(STAND[s]), gier) for s in "lr"}
        self.kopf_ziel = 0.0
        self.kopf_ist = 0.0

    def boden(self, xz, ort=None, gier=None):
        ort = self.ort if ort is None else ort
        gier = self.gier if gier is None else gier
        p = ry(gier) @ v(xz[0], 0, xz[1])
        return v(ort[0] + p[0], KNOECHEL_Y, ort[2] + p[2])

    def stelle_fuesse(self, t, plan, dauer, hub=0.07, ort=None, gier=None, versatz=4):
        """Beide Fuesse nacheinander auf die Standplaetze plan (x, z in der Figur) setzen."""
        for i, s in enumerate("lr"):
            ziel = self.boden(plan[s], ort, gier)
            g = self.gier if gier is None else gier
            if np.linalg.norm(ziel - self.fuesse[s].pos) > 0.02 or abs(winkel(g - self.fuesse[s].gier)) > 3:
                self.fuesse[s].schritt(t + i * versatz, dauer, ziel, g, hub)

    def fuss_figur(self):
        """Fuesse im Figurenraum: {s: (Knoechel, Gier, Nick)}."""
        R = ry(-self.gier)
        return {s: (R @ (f.pos - v(self.ort[0], 0, self.ort[2])), winkel(f.gier - self.gier), f.nick)
                for s, f in self.fuesse.items()}

    def welt(self):
        return m4(ry(self.gier), v(self.ort[0], 0, self.ort[2]))


class Gang:
    """Schritte im Laufen: die Fuesse abwechselnd, Standfuss bleibt liegen."""

    def __init__(self, periode, schwung, hub, breite):
        self.periode, self.dauer, self.hub, self.breite = periode, schwung, hub, breite
        self.start = None

    def tick(self, t, figur, vorher):
        """vorher(ticks) -> Ort der Figur in so vielen Ticks."""
        if self.start is None:
            self.start = t
        phase = (t - self.start) % self.periode
        for s, bei in (("l", 0), ("r", self.periode // 2)):
            if phase == bei:
                # Ziel: unter der Huefte, wenn die Standphase halb vorbei ist
                vor = self.dauer + (self.periode - self.dauer) / 2
                ort = vorher(int(vor))
                ziel = figur.boden((self.breite if s == "l" else -self.breite, 0.0), ort)
                figur.fuesse[s].schritt(t, self.dauer, ziel, figur.gier, self.hub)


# ---- Nachschwingen (Knochen, die nur haengen) --------------------------------------------------------------------------
HAENGT = {                # Name: (Traeger, Drehpunkt, Frequenz Hz, Daempfung, Grad je m/Tick^2 vor/zurueck, seitlich, Grenze)
    "schurz": ("becken", (0.0, 1.045, 0.105), 2.2, 0.22, 420, 0, 32),
    "lappen_r": ("becken", (-0.175, 1.04, 0.059), 2.6, 0.18, 500, 380, 36),
    "lappen_l": ("becken", (0.173, 1.04, 0.059), 2.3, 0.18, 500, 380, 36),
    "koecher": ("brust", (0.09, 1.55, -0.12), 3.2, 0.20, 150, 190, 14),
    "schulterstueck": ("brust", (-0.17, 1.55, 0.03), 4.0, 0.16, 0, 160, 16),
}


class Nachschwung:
    def __init__(self):
        self.zustand = {n: [0.0, 0.0, 0.0, 0.0] for n in HAENGT}     # Winkel vor, Tempo, Winkel seit, Tempo
        self.kiefer = [0.0, 0.0]
        self.spur = {}

    def beschl(self, name, p):
        a = v(0, 0, 0)
        spur = self.spur.setdefault(name, [])
        spur.append(p.copy())
        if len(spur) > 3:
            spur.pop(0)
        if len(spur) == 3:
            a = spur[2] - 2 * spur[1] + spur[0]
        return np.clip(a, -0.03, 0.03)

    def wende_an(self, M, gier):
        R = ry(-gier)
        for name, (traeger, p, f, d, gv, gs, grenze) in HAENGT.items():
            T = M[NR[traeger]]
            a = R @ self.beschl(name, anw(T, v(*p)))
            z = self.zustand[name]
            om = 2 * np.pi * f / 60.0
            for i, zug in ((0, gv * a[2]), (2, -gs * a[0] - 0.5 * gs * a[1] * (1 if p[0] > 0 else -1))):
                z[i + 1] += -om * om * z[i] - 2 * d * om * z[i + 1] + om * om * zug
                z[i] = float(np.clip(z[i] + z[i + 1], -grenze, grenze))
        # Kiefer: klappert, wenn der Kopf hart auf- oder abgebremst wird
        a = self.beschl("kiefer", anw(M[NR["schaedel"]], v(0.0, 1.68, 0.11)))
        k = self.kiefer
        om = 2 * np.pi * 6.0 / 60.0
        k[1] += -om * om * k[0] - 2 * 0.2 * om * k[1] + om * om * min(float(np.linalg.norm(a)) * 1400, 24)
        k[0] = float(np.clip(k[0] + k[1], 0, 22))
        return {n: (self.zustand[n][0], self.zustand[n][2]) for n in HAENGT}, k[0]


def schurz_frei(g, M):
    """Winkel (Grad, nach vorn), um den der Schurz schwingen muss, damit die Oberschenkel nicht durchstehen."""
    zu = np.linalg.inv(M[NR["becken"]])
    piv = v(0.0, 1.045, 0.105)

    def vorn(matrizen):
        werte = []
        for s in "lr":
            name = "oberschenkel_" + s
            teil, tris = g.inseln_je[name][0]
            e = g.teile[teil][0][np.unique(tris)]
            T = matrizen[NR[name]]
            p = e @ T[:3, :3].T + T[:3, 3]
            p = np.vstack([p, (p[:, None, :] + p[None, :, :]).reshape(-1, 3) / 2])
            w = p[(np.abs(p[:, 0]) < 0.135) & (p[:, 1] < piv[1] - 0.05) & (p[:, 1] > 0.50)] if matrizen is M0 else p
            werte.extend(w)
        p = np.array(werte)
        p = p[(np.abs(p[:, 0]) < 0.14) & (p[:, 1] < piv[1] - 0.04)]
        if len(p) == 0:
            return 0.0
        d = np.linalg.norm(p[:, 1:] - piv[1:], axis=1)
        w = np.degrees(np.arctan2(p[:, 2] - piv[2], piv[1] - p[:, 1]))
        w = w[d < 0.52]
        return float(w.max()) if len(w) else 0.0

    M0 = [np.eye(4) for _ in NAMEN]
    jetzt = [zu @ M[i] for i in range(len(NAMEN))]
    return max(0.0, vorn(jetzt) - max(vorn(M0), 0.0))


# ---- Szene -----------------------------------------------------------------------------------------------------------
class Szene:
    def __init__(self, g, ort, gier, spieler):
        self.g = g
        self.f = Figur(ort, gier)
        self.schwung = Nachschwung()
        self.spieler = v(*spieler)
        self.ticks = []                     # je Tick: (Matrizen, Info)
        self.treffer = []                   # (Tick, Seite)
        self.bolzen = ("weg",)
        self.marken = []                    # (Tick, Wort) - fuer die Unterschrift im Film und die Messung
        self.folge_kopf = True
        self.schurz_alt = 0.0

    @property
    def t(self):
        return len(self.ticks)

    def abstand(self):
        d = self.spieler - self.f.ort
        return float(np.hypot(d[0], d[2]))

    def marke(self, wort):
        self.marken.append((self.t, wort))

    def kopf(self, h, grenze=95.0, traege=False):
        """Der Schaedel folgt dem Spieler ruckweise: er haelt, springt, haelt."""
        soll = winkel(gier_zu(self.f.ort, self.spieler) - self.f.gier)
        if abs(soll) > 115 and self.f.kopf_ist and np.sign(soll) != np.sign(self.f.kopf_ist) and abs(self.f.kopf_ist) > 60:
            soll = float(np.sign(self.f.kopf_ist)) * abs(soll)
        soll = float(np.clip(soll, -grenze, grenze))
        if abs(soll - self.f.kopf_ziel) > (14 if not traege else 4):
            self.f.kopf_ziel = soll
        d = self.f.kopf_ziel - self.f.kopf_ist
        self.f.kopf_ist += float(np.clip(d * 0.55, -26, 26))
        return self.f.kopf_ist

    def setze(self, h, kopf_folgt=1.0, grenze=95.0, hoehe=0.0):
        """Einen Tick abschliessen: Haltung h, Fuesse und Wurzel der Figur."""
        t = self.t
        self.zuletzt = h                            # von hier aus beginnt die naechste Bewegung
        for tt, seite in self.treffer:
            if 0 <= t - tt < 22:
                h = treffer_dazu(h, t - tt, seite)
        for fuss in self.f.fuesse.values():
            fuss.tick(t)
        if kopf_folgt > 0:
            h = schau(h, self.kopf(h, grenze), min(kopf_folgt, 1.0))
        fuesse = self.f.fuss_figur()
        if hoehe:
            h = plus(h, huefte=(0, hoehe, 0), xb=(0, hoehe * (1 - float(h["xbbrust"][0])), 0))
        M, info = self.g.stelle(h, fuesse)
        W = self.f.welt()
        welt = [W @ m for m in M]
        winkel_haengt, klappern = self.schwung.wende_an(welt, self.f.gier)
        schurz = schurz_frei(self.g, M)
        for name, (traeger, p, *_) in HAENGT.items():
            vor, seit = winkel_haengt[name]
            if name == "schurz":
                vor = min(vor, -schurz - 1.0) if schurz > 0.5 else min(vor, 0.0)
                vor = self.schurz_alt + float(np.clip(vor - self.schurz_alt, -9.0, 9.0))
                self.schurz_alt, seit = vor, 0.0
            M[NR[name]] = M[NR[traeger]] @ um(v(*p), rx(vor) @ rz(seit))
        M[NR["kiefer"]] = M[NR["kiefer"]] @ um(rig.P_KIEFER, rx(min(klappern, max(0.0, 26 - float(h["kiefer"][0])))))
        welt = [W @ m for m in M]
        welt_xb = W @ info["armbrust"]
        welt[NR["bolzen"]] = self.bolzen_matrix(welt_xb)
        info.update(welt_xb=welt_xb, ort=self.f.ort.copy(), gier=self.f.gier, spieler=self.spieler.copy(),
                    hand_l=anw(welt[NR["hand_l"]], HANDGELENK["l"]), zug=float(h["zug"][0]),
                    fuss_y=(self.f.fuesse["l"].pos[1], self.f.fuesse["r"].pos[1]))
        self.ticks.append((welt, info))

    # -- Bolzen ---------------------------------------------------------------------------------------------------------
    def bolzen_matrix(self, welt_xb):
        art = self.bolzen[0]
        streck = (rig.BOLZEN_SPITZE - 0.35) / (rig.BOLZEN_SPITZE - rig.BOLZEN_HINTEN)
        # Ruhe-Bolzen -> geladener Bolzen (hinten an der Nuss), lokal der Armbrust
        lang = m4(t=(0, 0.032, rig.BOLZEN_SPITZE)) @ np.diag([1.0, 1.0, streck, 1.0]) @ m4(t=(0, -0.032, -rig.BOLZEN_SPITZE))
        geladen = welt_xb @ lang @ m4(t=-BUTT0)
        if art == "weg":
            return np.diag([0.0, 0.0, 0.0, 1.0])
        if art == "geladen":
            return geladen
        if art == "hand":                   # ("hand", Matrix) - in der Hand oder auf dem Weg
            return self.bolzen[1]
        if art == "flug":                   # ("flug", Start-Tick, Ursprung, Richtung)
            _, t0, start, richtung = self.bolzen
            weg = BOLZEN_TEMPO * (self.t - t0) / 60.0
            ziel = start + richtung * weg
            if not (BODEN_X[0] < ziel[0] < BODEN_X[1] and BODEN_Z[0] < ziel[2] < BODEN_Z[1]):
                return np.diag([0.0, 0.0, 0.0, 1.0])
            z = richtung
            x = np.cross(v(0, 1, 0), z)
            x /= np.linalg.norm(x)
            R = np.column_stack([x, np.cross(z, x), z])
            mitte = v(0.055, 1.432, 0.78)   # Bolzenmitte in der Modelldatei
            # doppelter Querschnitt und eine Spur laenger: er muss von vorn zu sehen sein
            return m4(t=ziel) @ m4(R) @ np.diag([2.2, 2.2, 1.4, 1.0]) @ m4(t=-mitte)
        if art == "fall":                   # ("fall", Start-Tick, Matrix beim Loslassen)
            _, t0, start = self.bolzen
            n = self.t - t0
            mitte = anw(start, v(0.055, 1.432, 0.78))
            richtung = start[:3, :3] @ v(0, 0, 1)
            richtung /= np.linalg.norm(richtung)
            y = mitte[1] + 0.035 * n - 0.5 * 9.81 / 3600 * n * n
            auf = (0.035 + np.sqrt(0.035 ** 2 + 2 * 9.81 / 3600 * (mitte[1] - 0.03))) / (9.81 / 3600)
            w = min(n / auf, 1.0)
            seit = (self.f.welt()[:3, :3] @ v(0.012, 0, 0.004))
            ort = mitte + seit * min(n, auf + 10) + v(0, 0, 0)
            ort[1] = max(y, 0.03) if n < auf else 0.03 + max(0.0, 0.12 * np.sin(np.pi * min((n - auf) / 14, 1)))
            # kippt im Fallen und liegt dann flach
            flach = v(richtung[0], 0, richtung[2])
            flach = ry(70) @ (flach / np.linalg.norm(flach))
            z = richtung + (flach - richtung) * w
            z = z / np.linalg.norm(z)
            dreh = rx(0) if n >= auf else rx(0)
            a, b = richtung, z
            k = np.cross(a, b)
            s, c = np.linalg.norm(k), float(a @ b)
            if s > 1e-6:
                k = k / s
                K = np.array([[0, -k[2], k[1]], [k[2], 0, -k[0]], [-k[1], k[0], 0]])
                dreh = np.eye(3) + K * s + K @ K * (1 - c)
            if n < auf:
                dreh = dreh @ rig.matrix(np.array([*(np.sin(np.radians(n * 9) / 2) * richtung), np.cos(np.radians(n * 9) / 2)]))
            return m4(t=ort - mitte) @ um(mitte, dreh) @ start
        raise ValueError(art)


# ---- Treffer -----------------------------------------------------------------------------------------------------------
def treffer_dazu(h, n, seite):
    """Additive Reaktion, n Ticks nach dem Treffer: Brust schlaegt zurueck, der Schaedel folgt 3 Ticks spaeter."""
    def stoss(m, auf, ab):
        if m < 0:
            return 0.0
        return raus(m / auf) if m < auf else 1 - ueber((m - auf) / ab, 2.2)

    b = stoss(n, 3, 15)
    k = stoss(n - 3, 3, 15)
    a = stoss(n - 1, 4, 16)
    kiefer = 20 * stoss(n - 2, 2, 5) + 9 * stoss(n - 11, 2, 4)
    return plus(h, huefte=(-0.025 * seite * b, -0.035 * b, -0.05 * b), hrot=(-4 * b, 7 * seite * b, 0),
                crot=(-15 * b, 14 * seite * b, -5 * seite * b), kopf=(-32 * k, 16 * seite * k, 18 * seite * k),
                kiefer=kiefer, xbrot=(-13 * a, 6 * seite * a, -12 * seite * a), xb=(0, -0.03 * a, -0.03 * a))


def schau(h, gier, anteil):
    """Der Schaedel sieht zum Spieler: Gier, Nick und Schieflage gelten im Figurenraum, nicht gegen die Brust - sonst
    starrt er beim Zurueckdrehen ueber den gebeugten Ruecken an die Decke."""
    brust = rig.rot(*h["hrot"]) @ rig.rot(*h["crot"])
    p, y, rr = h["kopf"]
    welt = ry(gier + y) @ rx(float(h["hrot"][0] + h["crot"][0] + p)) @ rz(rr)
    lokal = rig.misch_rot(rig.rot(p, y, rr), brust.T @ welt, anteil)
    nick = np.degrees(np.arcsin(np.clip(-lokal[1, 2], -1, 1)))
    return mit(h, kopf=(nick, np.degrees(np.arctan2(lokal[0, 2], lokal[2, 2])), np.degrees(np.arctan2(lokal[1, 0], lokal[1, 1]))))


# ---- Verhalten ---------------------------------------------------------------------------------------------------------
def atmen(h, t, stark=1.0):
    """Stehen: kein Atmen - das Gewicht wandert, die Armbrust sackt und wird nachgefasst."""
    w = np.sin(2 * np.pi * t / 180.0)
    w2 = np.sin(2 * np.pi * (t - 14) / 180.0)
    sack = glatt((t % 180 - 30) / 90.0) * (1 - ueber((t % 180 - 128) / 9.0, 2.5))
    return plus(h, huefte=(0.030 * w * stark, -0.012 * abs(w) * stark, 0), hrot=(0, 0, -2.0 * w * stark),
                crot=(3.0 * sack * stark, 2.5 * w2 * stark, 3.0 * w2 * stark),
                xbrot=(-9.0 * sack * stark, 3.0 * w2 * stark, 0), xb=(0.012 * w2 * stark, -0.035 * sack * stark, 0))


def stehen(s, dauer, blicke=True):
    """Ruhe: der Schaedel ruckt zur Seite, haelt, legt sich schief, ruckt zurueck."""
    t0 = s.t
    plan = [(0, 0, 0), (28, 34, -7), (84, 34, -7), (104, -30, 10), (138, -30, 10), (156, 0, 0), (999, 0, 0)]
    alt = plan[0]
    ziel = plan[0]
    gier = dachs = 0.0
    for i in range(dauer):
        for p in plan:
            if p[0] == i % 180:
                alt, ziel = (0, gier, dachs), p
                if i:
                    s.marke("Blick")
        u = ueber((i % 180 - ziel[0]) / 6.0, 3.0) if blicke else 0
        gier = alt[1] + (ziel[1] - alt[1]) * u
        dachs = alt[2] + (ziel[2] - alt[2]) * u
        h = atmen(BEREIT, t0 + i)
        klack = 9 * max(0.0, 1 - abs((i % 180 - ziel[0]) - 7) / 3.0) if ziel[0] else 0
        s.setze(plus(h, kopf=(0, gier, dachs), kiefer=klack), kopf_folgt=0.0)


def gehen(s, dauer, nach):
    """Ruhiger Gang: der Schaedel bleibt am Spieler haengen, waehrend der Rest darunter ruckt."""
    gang = Gang(periode=34, schwung=16, hub=0.11, breite=0.105)
    start = s.f.ort.copy()
    richtung = v(*nach) - start
    richtung[1] = 0
    richtung /= np.linalg.norm(richtung)
    t0 = s.t
    tempi = [GEHTEMPO * glatt(i / 24.0) * glatt((dauer - i) / 24.0 + 0.15) for i in range(dauer)]
    wege = np.cumsum(tempi) / 60.0
    for i in range(dauer):
        tempo = tempi[i]
        s.f.ort = start + richtung * wege[i]
        gang.tick(t0 + i, s.f, lambda n: start + richtung * wege[min(i + n, dauer - 1)])
        ph = 2 * np.pi * (i % 34) / 34.0
        k = tempo / GEHTEMPO
        h = plus(BEREIT, huefte=(0.028 * np.sin(ph) * k, (-0.085 + 0.028 * abs(np.sin(ph + 0.4))) * k, 0.02 * k),
                 hrot=(4 * k, 8 * np.cos(ph) * k, 3 * np.sin(ph) * k), crot=(5 * k, -13 * np.cos(ph) * k, -3 * np.sin(ph) * k),
                 xbrot=(-6 * k + 4 * np.cos(2 * ph) * k, 3 * np.sin(ph) * k, 0), xb=(0, 0.02 * np.cos(2 * ph + 1) * k, 0))
        s.setze(h)
    s.f.stelle_fuesse(s.t, STAND, 10)


def ansage(s, abbruch_bei=None):
    """Anlegen und Spannen, 60 Ticks. abbruch_bei: Tick der Ansage, an dem sie abgebrochen wird. True: bis zum Ende."""
    t0 = s.t
    ruhe = getattr(s, "zuletzt", BEREIT)        # nahtlos aus dem, was er gerade tat
    hoch = plus(ruhe, huefte=(0, 0.015, -0.02), crot=(-9, 0, 0), kopf=(-8, 0, 0), xb=(0, 0.09, -0.02),
                xbrot=(22, 0, 0), kiefer=8)
    unten = griff_sehne(SPANNEN, 0.0, 0.75)     # die Haende rutschen schon beim Fallen den Schaft hinunter
    greifen = griff_sehne(plus(SPANNEN, huefte=(0, -0.03, 0), crot=(5, 0, 0)), 0.0)
    # der Zug hebt den ganzen Koerper an: man sieht ihn arbeiten, nicht nur die Sehne wandern
    zerren = griff_sehne(plus(SPANNEN, huefte=(0.02, 0.06, -0.02), hrot=(-2, 0, -3), crot=(-9, -8, 6), kopf=(8, 0, -10),
                              kiefer=12, xb=(0, 0.035, -0.015)), 0.38)
    ruck = griff_sehne(plus(SPANNEN, huefte=(0, 0.06, -0.02), hrot=(-3, 0, 0), crot=(-9, 3, 0), kopf=(10, 0, 4), kiefer=2,
                            xb=(0, 0.085, -0.035)), 1.0)
    # linke Hand holt den Bolzen aus dem Koecher, rechte haelt die Armbrust
    halb = mit(plus(ruck, huefte=(0, 0.02, 0), crot=(-10, 14, 0), kopf=(6, 0, 0)), ofs_l=(0, 0, 0), ofs_r=(0, 0, 0),
               frei_l=1, ziel_l=(0.17, 1.58, -0.13), zrot_l=(-105, 0, 25), pol_l=(1.0, -0.5, 0.0),
               xb=(-0.02, 0.92, 0.27), xbrot=(-58, -5, 0))
    weit = mit(rig.mische(ruck, halb, 0.55), frei_l=1, ziel_l=(0.52, 1.20, 0.18), zrot_l=(-60, 0, 15), pol_l=(0.4, -1.0, -0.3),
               ofs_l=(0, 0, 0))
    einlegen = mit(plus(halb, crot=(4, -16, 0)), ziel_l=(0.07, 1.06, 0.34), zrot_l=(35, -30, 0), pol_l=(1.0, -0.2, -0.35),
                   xb=(0.0, 1.02, 0.20), xbrot=(-32, -4, 0))
    heben = mit(plus(ZIELEN, huefte=(0, 0.04, -0.02), crot=(-6, -4, 0), xbrot=(7, 0, 0), xb=(0, 0.04, -0.015)), pol_l=(0.9, -1.0, 0.05))
    schluessel = [(0, ruhe, gleich), (5, hoch, glatt), (13, unten, rein), (17, greifen, raus),
                  (25, zerren, glatt), (31, ruck, rein), (36, weit, glatt), (39, halb, glatt), (45, einlegen, glatt),
                  (54, heben, glatt), (57, ZIELEN, glatt), (ANSAGE, ZIELEN, gleich)]
    s.marke("Ansage")
    f = s.f
    start_bolzen_hand = None
    for i in range(ANSAGE):
        if abbruch_bei is not None and i == abbruch_bei:
            return False
        if i == 3:
            f.fuesse["l"].schritt(s.t, 9, f.boden(BUEGEL["l"]), f.gier, 0.20)
            f.fuesse["r"].schritt(s.t + 2, 8, f.boden(BUEGEL["r"]), f.gier, 0.05)
        if i == 45:
            f.stelle_fuesse(s.t, ANSCHLAG, 9, hub=0.12, versatz=0)
        h = kurve(i, schluessel)
        if 5 < i < 13:                      # die Armbrust faellt nah am Koerper vorbei
            h = plus(h, xb=(0, 0, -0.09 * np.sin(np.pi * (i - 5) / 8.0)))
        if 17 <= i <= 31:                   # Zug: Haende an der Sehne, sie gibt zaeh nach und rastet
            zug = float(np.interp(i, [17, 25, 28, 31], [0.0, 0.38, 0.55, 1.0]))
            h = griff_sehne(h, zug)
            zittern = np.sin(i * 2.6) * (0.5 if i < 29 else 0.0)
            h = plus(h, crot=(1.4 * zittern, 0, zittern), kopf=(0, 0, 2.5 * zittern))
        elif i > 31:
            h = mit(h, zug=1.0)
        if 11 <= i <= 16:                   # Aufschlag im Buegel: zwei Ticks hinein, klingt aus
            a = float(np.interp(i, [11, 12, 13, 16], [0.5, 1.0, 0.7, 0.0]))
            h = plus(h, huefte=(0, -0.035 * a, 0), kiefer=12 * a)
        if 30 <= i <= 35:                   # die Sehne rastet ein
            a = float(np.interp(i, [30, 31, 32, 35], [0.5, 1.0, 0.7, 0.0]))
            h = plus(h, crot=(-4 * a, 0, 0), kiefer=10 * a)
        if i >= 52:                          # Anschlag: still, nur ein feines Zittern, der Kiefer geht langsam auf
            zittern = np.sin(i * 2.9) * glatt((i - 52) / 5.0)
            h = plus(h, kiefer=13 * glatt((i - 51) / 8.0), crot=(0.25 * zittern, 0, 0), xbrot=(0.35 * zittern, 0.25 * np.sin(i * 1.7), 0))
        if i == 31:
            s.marke("Sehne rastet")
        if i == 44:
            s.bolzen = ("geladen",)
            s.marke("Bolzen liegt")
        s.setze(h, kopf_folgt=0.0 if i >= 48 else 1.0 - glatt((i - 42) / 6.0))
        if 36 <= i < 44:                    # Bolzen in der linken Hand, vom Koecher zur Rinne
            welt, info = s.ticks[-1]
            streck = (rig.BOLZEN_SPITZE - 0.35) / (rig.BOLZEN_SPITZE - rig.BOLZEN_HINTEN)
            lang = m4(t=(0, 0.032, rig.BOLZEN_SPITZE)) @ np.diag([1.0, 1.0, streck, 1.0]) @ m4(t=(0, -0.032, -rig.BOLZEN_SPITZE))
            rinne = info["welt_xb"] @ lang @ m4(t=-BUTT0)
            mitte = v(0.055, 1.432, 0.78)
            u = glatt((i - 36) / 8.0)
            koecher = welt[NR["brust"]][:3, :3] @ v(0.1, -1.0, -0.15)      # Spitze noch im Koecher: nach unten
            richtung = koecher / np.linalg.norm(koecher)
            x = np.cross(v(0, 1, 0) + v(0.01, 0, 0.01), richtung)
            x /= np.linalg.norm(x)
            Ra = np.column_stack([x, np.cross(richtung, x), richtung])
            Rb = rinne[:3, :3] @ np.diag([1.0, 1.0, 1.0 / streck])
            R = rig.misch_rot(Ra, Rb, u)
            pa = info["hand_l"] + v(0, 0.02, 0)
            pb = anw(rinne, mitte)
            p = pa + (pb - pa) * u
            welt[NR["bolzen"]] = m4(R, p - R @ mitte)
    return True


def schuss(s):
    """Schuss am Ende der Ansage: Schlag nach oben, das Gerippe wird zurueckgeworfen, faengt sich, sinkt in die Ruhe."""
    f = s.f
    s.marke("SCHUSS")
    ab = ZIELEN
    xbw = f.welt() @ m4(ry(float(ab["xbrot"][1])) @ rx(-float(ab["xbrot"][0])), ab["xb"])
    start = anw(xbw, v(0, 0.032, 0.83))
    ziel = s.spieler + v(0, 1.45, 0) + (f.welt()[:3, :3] @ v(0.28, 0, 0))   # knapp am Kopf vorbei
    richtung = (ziel - start) / np.linalg.norm(ziel - start)
    s.bolzen = ("flug", s.t, start, richtung)
    schlag = plus(ZIELEN, huefte=(0, -0.01, -0.07), hrot=(-5, 0, 0), crot=(-13, -9, 0), kopf=(-17, 0, 10),
                  xbrot=(17, 5, -9), xb=(0.04, 0.045, -0.035), kiefer=19, ofs_r=(0.0, -0.02, -0.08))
    nach = plus(ZIELEN, huefte=(0, -0.07, -0.05), hrot=(0, -3, 0), crot=(-3, -3, 0), kopf=(3, 0, -5),
                xbrot=(8, 1, -3), xb=(0.045, 0.0, -0.015), kiefer=2)
    setzen = plus(ZIELEN, huefte=(0, -0.02, -0.01), xbrot=(-4, 0, 0), xb=(0.02, -0.02, 0))
    schluessel = [(0, ZIELEN, gleich), (3, schlag, raus), (10, nach, glatt), (19, setzen, glatt),
                  (27, setzen, gleich), (48, BEREIT, glatt)]
    for i in range(50):
        h = kurve(i, schluessel)
        zug = float(np.exp(-i / 3.5) * np.cos(i * 1.9) * 0.45) if i else 1.0
        h = mit(h, zug=zug if i < 16 else 0.0)
        if i == 2:
            f.fuesse["r"].schritt(s.t, 7, f.boden((-0.16, -0.30)), f.gier, 0.06)
        if i == 28:
            f.stelle_fuesse(s.t, STAND, 11, hub=0.08, versatz=7)
        if i == 9:
            h = plus(h, kiefer=8)
        s.setze(h, kopf_folgt=glatt((i - 30) / 12.0))
    s.bolzen = ("weg",)


def abbruch(s):
    """Die Sehne schnappt leer, ein geladener Bolzen faellt herunter, das Gerippe zuckt zurueck."""
    s.marke("ABBRUCH")
    von = s.letzte_haltung_von
    zug0 = s.ticks[-1][1]["zug"]
    if s.bolzen[0] == "geladen":
        s.bolzen = ("fall", s.t, s.ticks[-1][0][NR["bolzen"]].copy())
    zuck = plus(von, huefte=(0, 0.02, -0.04), crot=(-20, -16, 7), kopf=(-12, 0, 12), xbrot=(18, -30, 34),
                xb=(-0.16, -0.03, -0.04), kiefer=24)
    zuck = mit(zuck, ofs_l=(0, 0, 0), ofs_r=(0.0, -0.02, -0.12))
    for i in range(8):
        h = kurve(i, [(0, von, gleich), (7, zuck, raus)])
        h = mit(h, zug=float(np.exp(-i / 2.5) * np.cos(i * 2.2) * zug0))
        s.setze(h)
    return s.haltung_merken(zuck)


def frei(ort):
    return BODEN_X[0] + ABSTAND_WAND <= ort[0] <= BODEN_X[1] - ABSTAND_WAND and \
        BODEN_Z[0] + ABSTAND_WAND <= ort[2] <= BODEN_Z[1] - ABSTAND_WAND


def fluchtrichtung(ort, spieler, weg):
    """Weg vom Spieler; ist da eine Wand, schraeg oder quer an ihr entlang. None: in der Enge."""
    fort = ort - spieler
    fort[1] = 0
    fort /= np.linalg.norm(fort)
    beste = None
    for dreh in (0, 40, -40, 70, -70, 95, -95, 115, -115):
        r = ry(dreh) @ fort
        ziel = ort + r * weg
        if not frei(ziel):
            continue
        # nirgends auf dem Weg naeher als 1,4 m am Spieler vorbei
        nah = min(np.linalg.norm((ort + r * weg * u - spieler)[[0, 2]]) for u in np.linspace(0, 1, 9))
        if nah < min(1.4, np.linalg.norm(fort)) or np.linalg.norm((ziel - spieler)[[0, 2]]) < np.linalg.norm((ort - spieler)[[0, 2]]) + 0.25:
            continue
        note = np.linalg.norm((ziel - spieler)[[0, 2]]) - abs(dreh) / 90.0
        if beste is None or note > beste[0]:
            beste = (note, r)
    return None if beste is None else beste[1]


def sprung(s, von, richtung):
    """Ausweichen A, ein Sprung: 9 Ducken, 19 Flug, 18 Fangen. Liefert die Haltung am Ende."""
    f = s.f
    s.marke("Sprung")
    for i in range(9):                                  # Ducken: Anlauf, noch am Boden
        h = kurve(i, [(0, von, gleich), (8, DUCKEN_A, glatt)])
        f.gier += float(np.clip(winkel(gier_zu(f.ort, s.spieler) - f.gier) * 0.3, -6, 6))
        if i == 0:
            f.stelle_fuesse(s.t, STAND, 5, hub=0.04, versatz=1)
        s.setze(h, grenze=80)
    start = f.ort.copy()
    ziel = start + richtung * SPRUNG_WEG
    FLUG = 19
    lande = {"l": f.boden((0.17, 0.20), ziel), "r": f.boden((-0.17, -0.20), ziel)}
    ab = {k: fuss.pos.copy() for k, fuss in f.fuesse.items()}
    for i in range(FLUG):                               # Flug: die Wurzel traegt, die Beine ziehen an
        u = (i + 1) / FLUG
        f.ort = start + (ziel - start) * u
        bogen = np.sin(np.pi * u)
        for k, fuss in f.fuesse.items():
            fuss.schwung = None
            p = ab[k] + (lande[k] - ab[k]) * glatt(u * 1.02)
            p[1] = KNOECHEL_Y + bogen * (0.74 if k == "l" else 0.55)
            fuss.pos = p
            fuss.gier = f.gier
            fuss.nick = float(22 * bogen)
        h = kurve(i, [(0, DUCKEN_A, gleich), (8, FLUG_A, glatt), (11, FLUG_A, gleich), (18, mit(FANGEN_A, huefte=(0.0, -0.05, -0.04)), glatt)])
        s.setze(h, grenze=80, hoehe=0.46 * bogen)
    for k, fuss in f.fuesse.items():
        fuss.pos, fuss.nick = lande[k].copy(), 0.0
    for i in range(18):                                 # Fangen und Taumeln - hier holt man ihn ein
        h = kurve(i, [(0, mit(FANGEN_A, huefte=(0.0, -0.05, -0.04)), gleich), (4, FANGEN_A, raus), (11, TAUMEL_A, glatt),
                      (17, plus(TAUMEL_A, huefte=(0.02, -0.08, 0), crot=(10, 6, -6)), glatt)])
        s.setze(h, grenze=80)
    return s.haltung_merken(plus(TAUMEL_A, huefte=(0.02, -0.08, 0), crot=(10, 6, -6)))


def hast(s, von):
    """Ausweichen B: herumfahren, rennen, ueber die Schulter zuruecksehen - bis er mehr als LOESE weg ist oder in der Enge."""
    f = s.f
    s.marke("Flucht")
    gang = Gang(periode=22, schwung=12, hub=0.15, breite=0.09)
    richtung = fluchtrichtung(f.ort, s.spieler, 1.2)
    i = 0
    tempo = 0.0
    dreh = 0.0
    while richtung is not None and s.abstand() < LOESE and i < 420:
        yield_ort = f.ort + richtung * 1.0
        if not frei(yield_ort) or np.linalg.norm((f.ort - s.spieler)[[0, 2]]) - np.linalg.norm((yield_ort - s.spieler)[[0, 2]]) > 0.3:
            neu = fluchtrichtung(f.ort, s.spieler, 1.2)
            if neu is None:
                break
            richtung = neu
        ziel_gier = float(np.degrees(np.arctan2(richtung[0], richtung[2])))
        soll = float(np.clip(winkel(ziel_gier - f.gier) * 0.35, -17, 17))
        dreh += float(np.clip(soll - dreh, -4.5, 4.5))           # Anlauf statt Sprung
        f.gier += dreh
        tempo = min(HAST_TEMPO, tempo + HAST_TEMPO / 14.0) if i >= 4 else 0.0
        f.ort = f.ort + richtung * (tempo / 60.0)
        if i == 2:
            f.stelle_fuesse(s.t, {"l": (0.12, 0.05), "r": (-0.12, -0.05)}, 6, hub=0.1, versatz=2)
        if i >= 10:
            gang.tick(s.t, f, lambda n: f.ort + richtung * (HAST_TEMPO * n / 60.0))
        ph = 2 * np.pi * ((i - 10) % 22) / 22.0
        k = tempo / HAST_TEMPO
        h = kurve(i, [(0, von, gleich), (11, HAST_B, glatt)])
        h = plus(h, huefte=(0.02 * np.sin(ph) * k, 0.05 * abs(np.sin(ph + 0.5)) * k - 0.03 * k, 0),
                 hrot=(0, 9 * np.cos(ph) * k, 4 * np.sin(ph) * k), crot=(3 * np.cos(2 * ph) * k, -13 * np.cos(ph) * k, -4 * np.sin(ph) * k),
                 xbrot=(6 * np.cos(2 * ph + 1) * k, 7 * np.cos(ph) * k, 0), kopf=(0, 0, 9 * np.sin(ph * 0.5) * k))
        s.setze(h, grenze=165)
        i += 1
    return s.haltung_merken(HAST_B)


def kauern(s, von, dauer):
    """In der Ecke: kauern, die Armbrust als Riegel davor, die Zaehne klappern. Er schiesst nicht."""
    f = s.f
    s.marke("Ecke")
    for i in range(dauer):
        f.gier += float(np.clip(winkel(gier_zu(f.ort, s.spieler) - f.gier), -12, 12))
        if i == 0:
            f.stelle_fuesse(s.t, {"l": (0.23, 0.12), "r": (-0.23, -0.04)}, 9, hub=0.09,
                            gier=gier_zu(f.ort, s.spieler), versatz=3)
        h = kurve(i, [(0, von, gleich), (16, KAUERN, glatt)])
        if i > 12:
            z = np.sin(i * 2.4)
            h = plus(h, kiefer=8 * abs(np.sin(i * 1.9)), huefte=(0.004 * z, 0, 0), crot=(0, 0, 0.7 * z), xbrot=(0.8 * z, 0, 0))
        s.setze(h, kopf_folgt=0.7, grenze=60)
    return s.haltung_merken(KAUERN)


def zurueck(s, von, dauer=18):
    """Wieder fassen: herumdrehen, Armbrust zurueck vor die Brust. Erst danach darf er anlegen."""
    f = s.f
    s.marke("Fassen")
    ziel_gier = gier_zu(f.ort, s.spieler)
    start_gier, dreh = f.gier, winkel(ziel_gier - f.gier)
    for i in range(dauer):
        h = kurve(i, [(0, von, gleich), (dauer - 1, BEREIT, glatt)])
        f.gier = start_gier + dreh * glatt((i + 1) / dauer)
        if i == 0:
            f.stelle_fuesse(s.t, STAND, dauer - 8, hub=0.1, gier=ziel_gier, versatz=6)
        s.setze(h, grenze=110)
    return s.haltung_merken(BEREIT)


def _merken(self, h):
    self.letzte_haltung_von = h
    return h


Szene.haltung_merken = _merken
Szene.letzte_haltung_von = BEREIT


# ---- Szenen der Filme ---------------------------------------------------------------------------------------------------
def spieler_laeuft(s, bahn):
    """Spielerbahn: [(tick, x, z)] - dazwischen gleichmaessig; hoechstens SPIELER_TEMPO."""
    ticks = [b[0] for b in bahn]

    def bei(t):
        return v(np.interp(t, ticks, [b[1] for b in bahn]), 0, np.interp(t, ticks, [b[2] for b in bahn]))

    for (ta, xa, za), (tb, xb, zb) in zip(bahn, bahn[1:]):
        assert np.hypot(xb - xa, zb - za) <= SPIELER_TEMPO * (tb - ta) / 60.0 + 1e-6, "Spieler schneller als balance.json"
    alt = s.setze

    def setze(h, *a, **k):
        alt(h, *a, **k)
        s.spieler = bei(s.t)

    s.setze = setze
    s.spieler = bei(0)


def sz_stehen(g):
    s = Szene(g, (9, 0, 14), 180, (9, 0, 11))
    stehen(s, 180)
    return s


def sz_gehen(g):
    s = Szene(g, (11.2, 0, 17.0), 0, (9, 0, 7))
    s.f.gier = gier_zu(s.f.ort, v(9.6, 0, 13.2))
    for fuss, k in ((s.f.fuesse["l"], "l"), (s.f.fuesse["r"], "r")):
        fuss.pos, fuss.gier = s.f.boden(STAND[k]), s.f.gier
    s.marke("Gehen")
    gehen(s, 165, (9.0, 0, 12.2))
    s.f.stelle_fuesse(s.t, STAND, 12, gier=gier_zu(s.f.ort, s.spieler))
    von = s.f.gier
    for i in range(45):
        s.f.gier = von + winkel(gier_zu(s.f.ort, s.spieler) - von) * glatt(i / 22.0)
        s.setze(atmen(BEREIT, i, glatt(i / 30.0)))
    return s


def sz_schuss(g):
    s = Szene(g, (9, 0, 14), 180, (9, 0, 8.5))
    for i in range(24):
        s.setze(atmen(BEREIT, i, 0.3))
    ansage(s)
    schuss(s)
    for i in range(16):
        s.setze(BEREIT)
    return s


def sz_treffer(g):
    s = Szene(g, (9, 0, 14), 180, (9, 0, 11))
    for i in range(96):
        if i in (20, 58):
            s.treffer.append((i, 1 if i == 20 else -1))
            s.marke("Treffer")
        s.setze(atmen(BEREIT, i, 0.3))
    s.treffer.append((s.t + 22, 1))
    s.marken.append((s.t + 22, "Treffer in der Ansage"))
    ansage(s)
    schuss(s)
    return s


def sz_ausweichen(g, fassung):
    s = Szene(g, (9, 0, 12.6), 180, (9, 0, 4.0))
    # Der Spieler kommt mit vollem Tempo (6 m/s), bleibt kurz stehen, setzt nach, weicht dann zurueck.
    spieler_laeuft(s, [(0, 9, 4.0), (40, 9, 4.0), (78, 9, 7.8), (100, 9, 8.6), (140, 9, 12.0), (175, 9, 12.2),
                       (235, 9.2, 15.6), (265, 9.2, 15.6), (330, 9, 9.5), (900, 9, 9.5)])
    while s.abstand() >= AUSLOESE:
        s.setze(atmen(BEREIT, s.t, 0.5))
    von = BEREIT
    fertig = 0
    while s.t < 330:
        if s.abstand() < LOESE:
            richtung = fluchtrichtung(s.f.ort, s.spieler, SPRUNG_WEG if fassung == "a" else 1.2)
            if richtung is None:
                von = kauern(s, von, 40)
            elif fassung == "a":
                von = sprung(s, von, richtung)
            else:
                von = hast(s, von)
        elif von is not BEREIT:
            von = zurueck(s, von)
            fertig = s.t
        else:
            s.setze(atmen(BEREIT, s.t - fertig, 0.3))
            if s.t - fertig > 20:
                break
    if von is not BEREIT:
        von = zurueck(s, von)
    ansage(s)
    schuss(s)
    return s


def sz_abbruch(g, fassung):
    s = Szene(g, (9, 0, 13.0), 180, (9, 0, 6.4))
    # Ansage beginnt bei 6,6 m; der Spieler stuermt los und ist kurz nach dem Einlegen des Bolzens innerhalb von 5 m.
    spieler_laeuft(s, [(0, 9, 6.4), (54, 9, 6.4), (100, 9, 10.8), (120, 9, 11.2), (400, 9, 11.2)])
    for i in range(20):
        s.setze(atmen(BEREIT, i, 0.3))
    t0 = s.t
    schluss = 0
    # wann die 5 m unterschritten sind, steht durch die Spielerbahn fest
    while not (s.abstand() < AUSLOESE):
        if s.t > t0:
            break
        break
    probe = 0
    bahn_t = np.arange(0, 400)
    z = np.interp(bahn_t, [0, 54, 100, 120, 400], [6.4, 6.4, 10.8, 11.2, 11.2])
    grenze = int(np.argmax(13.0 - z < AUSLOESE))
    bei = grenze - t0
    ansage_bis(s, bei)
    von = abbruch(s)
    for k in range(3):
        if s.abstand() >= LOESE:
            break
        richtung = fluchtrichtung(s.f.ort, s.spieler, SPRUNG_WEG if fassung == "a" else 1.2)
        if richtung is None:
            von = kauern(s, von, 50)
            break
        von = sprung(s, von, richtung) if fassung == "a" else hast(s, von)
    zurueck(s, von)
    for i in range(20):
        s.setze(atmen(BEREIT, i, 0.3))
    return s


def ansage_bis(s, bei):
    """Die Ansage bis Tick bei laufen lassen und die Haltung dort fuer den Uebergang merken."""
    gemerkt = []
    alt = s.setze

    def setze(h, *a, **k):
        gemerkt.append(h)
        alt(h, *a, **k)

    s.setze = setze
    ansage(s, abbruch_bei=bei)
    s.setze = alt
    s.haltung_merken(gemerkt[-1])


def sz_ecke(g, fassung):
    s = Szene(g, (13.3, 0, 21.0), 0, (8.0, 0, 13.0))
    s.f.gier = gier_zu(s.f.ort, s.spieler)
    for k in "lr":
        s.f.fuesse[k].pos, s.f.fuesse[k].gier = s.f.boden(STAND[k]), s.f.gier
    # Der Spieler treibt ihn in die Ecke, bleibt stehen, geht dann weg.
    spieler_laeuft(s, [(0, 8.0, 13.0), (30, 8.0, 13.0), (84, 10.8, 17.4), (135, 11.9, 19.3), (230, 12.3, 19.8),
                       (315, 8.0, 13.5), (900, 8.0, 13.5)])
    while s.abstand() >= AUSLOESE:
        s.setze(atmen(BEREIT, s.t, 0.4))
    von = BEREIT
    while s.t < 315:
        if s.abstand() >= LOESE:
            break
        richtung = fluchtrichtung(s.f.ort, s.spieler, SPRUNG_WEG if fassung == "a" else 1.2)
        if richtung is None:
            von = kauern(s, von, 30) if von is not KAUERN else kauern(s, KAUERN, 30)
        elif fassung == "a":
            von = sprung(s, von, richtung)
        else:
            von = hast(s, von)
    zurueck(s, von)
    for i in range(16):
        s.setze(atmen(BEREIT, i, 0.3))
    return s


SZENEN = {
    "stehen": sz_stehen,
    "gehen": sz_gehen,
    "schuss": sz_schuss,
    "treffer": sz_treffer,
    "ausweichen-a": lambda g: sz_ausweichen(g, "a"),
    "ausweichen-b": lambda g: sz_ausweichen(g, "b"),
    "abbruch-a": lambda g: sz_abbruch(g, "a"),
    "abbruch-b": lambda g: sz_abbruch(g, "b"),
    "ecke-a": lambda g: sz_ecke(g, "a"),
    "ecke-b": lambda g: sz_ecke(g, "b"),
}


# ---- Kamera ------------------------------------------------------------------------------------------------------------
def kamera(s, ansicht, szene):
    """Je Tick (Standort x, z, Blickpunkt x, y, z) eines Betrachters mit Augenhoehe 1,6 m."""
    orte = np.array([i["ort"] for _, i in s.ticks])
    n = len(orte)
    weich = np.array([orte[max(0, k - 10):k + 11].mean(0) for k in range(n)])
    start = orte[0]
    zeilen = []
    for k, (_, info) in enumerate(s.ticks):
        if ansicht == "nah":                       # der Spieler selbst
            p = info["spieler"].copy()
            if szene == "gehen":
                p = v(9.3, 0, 9.4)
            blick = v(weich[k][0], 1.05, weich[k][2])
        elif ansicht == "neun":
            anker = v(9, 0, 14) if not szene.startswith("ecke") else v(13.0, 0, 20.4)
            if szene == "gehen":
                anker = v(10, 0, 15)
            vorn = v(0, 0, -1) if not szene.startswith("ecke") else v(-0.53, 0, -0.85)
            p = anker + vorn * 9.0
            blick = anker + v(0, 1.0, 0)
        else:                                       # von der Seite
            if szene.startswith("ecke"):
                p = v(weich[k][0] - 4.3, 0, weich[k][2] + 0.6)
            elif szene.startswith(("ausweichen", "abbruch")):
                p = v(start[0] + 5.4, 0, start[2] + 3.4)
            elif szene == "gehen":
                p = v(weich[k][0] - 3.6, 0, weich[k][2])
            else:
                p = v(start[0] - 3.0, 0, start[2] - 0.35)
            blick = v(weich[k][0], 0.98, weich[k][2] - (0.35 if not szene.startswith(("ecke", "gehen")) else 0))
            if szene.startswith(("ausweichen", "abbruch")):
                blick = v(start[0], 0.9, start[2] + 3.4)
        p[0] = min(max(p[0], BODEN_X[0] + 0.45), BODEN_X[1] - 0.45)
        p[2] = min(max(p[2], BODEN_Z[0] + 0.45), BODEN_Z[1] - 0.45)
        zeilen.append((p[0], p[2], blick[0], blick[1], blick[2]))
    return zeilen


def schreibe(g, s, pfad):
    teile = [(n, g.zuordnung[n].astype(np.uint8)) for n in g.teile]
    with open(pfad, "wb") as f:
        f.write(b"BEW1")
        f.write(struct.pack("<ii", len(NAMEN), len(s.ticks)))
        f.write(struct.pack("<i", len(teile)))
        for name, z in teile:
            f.write(struct.pack("<i", len(name)) + name.encode() + struct.pack("<i", len(z)) + z.tobytes())
        for welt, _ in s.ticks:
            f.write(np.array([m[:3, :] for m in welt], np.float32).tobytes())


def main():
    repo, ziel = sys.argv[1], sys.argv[2]
    nur = sys.argv[3:] or list(SZENEN)
    g = rig.Gerippe(repo)
    os.makedirs(ziel, exist_ok=True)
    for name in nur:
        s = SZENEN[name](g)
        schreibe(g, s, os.path.join(ziel, name + ".bew"))
        with open(os.path.join(ziel, name + ".marken"), "w", encoding="utf-8", newline="\n") as f:
            f.writelines(f"{t} {w}\n" for t, w in sorted(s.marken))
        for ansicht in ("nah", "neun", "seite"):
            with open(os.path.join(ziel, f"{name}-{ansicht}.kam"), "w", newline="\n") as f:
                for z in kamera(s, ansicht, name):
                    f.write(" ".join(f"{w:.4f}" for w in z) + "\n")
        ueberstreckt = max(max(i["ueber_l"], i["ueber_r"]) for _, i in s.ticks)
        bein = max(max(i["bein_ueber_l"], i["bein_ueber_r"]) for _, i in s.ticks)
        print(f"{name:14s} {len(s.ticks):4d} Ticks  Arm ueberstreckt max {ueberstreckt * 100:5.1f} cm  Bein {bein * 100:5.1f} cm  "
              + " ".join(f"{t}:{w}" for t, w in s.marken))


if __name__ == "__main__":
    main()
