"""Formen fuer Gewoelbe, Saeulen, Emporen, Treppen und Gelaender (Issue #1401) auf dem Bausatz `bauteil_kit`.

Ein System, in Metern, Raster 1/16:
  * Kaempferebene = Oberkante der Saeule: 3,0 m im 6-m-Raum, 5,0 m im 8-m-Raum. Ein Gewoelbefeld ist immer 3,0 m hoch und
    hat seinen Ursprung in der Kaempferebene, darum passt dasselbe Feld in beide Raeume, und 4 x 4 neben 8 x 8.
  * Saeulen stehen nur an Feldecken. Jeder Rippenfuss steht mit allen Ecken auf dem Kapitell (Radius 0,5).
  * Empore: Oberkante 3,0, Platte 0,25, Vorderkante 0,25 vor der Rasterlinie; das Gelaender steht auf der Rasterlinie.
Achsen wie im Spiel (x seitlich, y oben, z vorn). Wird importiert, erzeugt selbst nichts.
"""

import math

import column_base
from bauteil_kit import Stueck, v3

S = 1 / 16
R, RK = 0.4375, 0.5                          # Schaft, Kapitell und Sockel (angenommene Saeule aus column_base)
T0 = 0.1875                                  # Kappe beginnt so weit neben der Saeulenachse
KAEMPFER_6, KAEMPFER_8, FELD_H = 3.0, 5.0, 3.0
EMPORE, PLATTE, VOR = 3.0, 0.25, 0.25
NAHT = [(0, -2.0), (0, 2.0), (2, -2.0)]      # Emporen: hier schliesst das naechste Feld an
EIN = S / 2                                  # so tief stecken Teile ineinander (Regel 21)


# --- Boegen ----------------------------------------------------------------------------------------------------------------

class Bogen:
    """Halber Bogen von t0 (Kaempfer, y = 0) bis zum Scheitel in der Ebene t = a, Hoehe h. t = Abstand von der Saeulenachse.
    Ohne r1 ein Kreis mit Mittelpunkt auf der Kaempferlinie (Spitzbogen), mit r1 zwei Kreise ohne Knick (gedrueckt)."""

    def __init__(self, a, h, t0=T0, r1=None):
        self.a, self.h, self.t0 = a, h, t0
        if r1 is None:
            b = a - t0
            r = (b * b + h * h) / (2 * b)
            self.kreise = [(t0 + r, 0.0, r, 0.0)]
            return
        for grad in range(200, 890):
            w = math.radians(grad / 10)
            px, py = t0 + r1 * (1 - math.cos(w)), r1 * math.sin(w)
            dx, dy = a - px, h - py
            q = dx * math.cos(w) - dy * math.sin(w)
            if q > 1e-6:
                r2 = (dx * dx + dy * dy) / (2 * q)
                if r2 > r1 and px + r2 * math.cos(w) >= a + 0.12:        # Scheitel bleibt eine Spitze
                    self.kreise = [(t0 + r1, 0.0, r1, 0.0), (px + r2 * math.cos(w), py - r2 * math.sin(w), r2, w)]
                    return
        raise ValueError("kein Bogen fuer a=%g h=%g r1=%g" % (a, h, r1))

    def kreis(self, y):
        for c in reversed(self.kreise):
            if y >= c[1] + c[2] * math.sin(c[3]) - 1e-9:
                return c
        return self.kreise[0]

    def punkt(self, y, d=0.0):
        """Punkt zur Mantelhoehe y, um d nach unten/innen versetzt; der Scheitel bleibt in der Ebene t = a."""
        cx, cy, r, _ = self.kreis(y)
        if y >= self.h - 1e-9:
            return self.a, cy + math.sqrt((r - d) ** 2 - (cx - self.a) ** 2)
        w = math.asin(min(1, (y - cy) / r))
        return cx - (r - d) * math.cos(w), cy + (r - d) * math.sin(w)

    def hoehen(self, n):
        """n + 1 Mantelhoehen, gleichmaessig entlang des Bogens."""
        pts = [self.punkt(self.h * i / 400) for i in range(401)]
        weg = [0.0]
        for p, q in zip(pts, pts[1:]):
            weg.append(weg[-1] + math.dist(p, q))
        out, j = [], 0
        for i in range(n + 1):
            while j < 400 and weg[j] < weg[-1] * i / n - 1e-9:
                j += 1
            out.append(self.h * j / 400)
        return out


def boegen(feld, h=2.875, r1=None):
    """(Gurt, Diagonale) eines quadratischen Feldes. 8-m-Felder sind breiter als hoch: gedrueckte Boegen."""
    if r1 is None and feld > 5:
        r1 = (1.75, 2.0)
    r1 = r1 or (None, None)
    return Bogen(feld / 2, h, r1=r1[0]), Bogen(feld / math.sqrt(2), h, r1=r1[1])


def rippe(st, bogen, ys, von, bis, halb, tiefe, fase=S, name="rippe", art="rippe"):
    """Eine Rippe als ein Koerper von Fuss zu Fuss ueber den Scheitel. von/bis: Saeulenachsen in der Kaempferebene."""
    von, bis = v3(von), v3(bis)
    e = (bis - von) / math.dist(von, bis)
    q = v3((-e[2], 0, e[0]))
    schnitt = [(-halb, -S), (-halb, tiefe - fase), (-halb + fase, tiefe), (halb - fase, tiefe), (halb, tiefe - fase), (halb, -S)]
    st.koerper()

    def ring(y, seite, tief=0.0):
        out = []
        for b, d in schnitt:
            t, hoch = bogen.punkt(y, d)
            fuss = von + e * t if seite == 0 else bis - e * t
            out.append(fuss + q * b + v3((0, hoch - tief, 0)))
        return out

    ringe = [ring(ys[0], 0, EIN)] + [ring(y, 0) for y in ys] + [ring(y, 1) for y in reversed(ys[:-1])] + [ring(ys[0], 1, EIN)]
    m = [bogen.punkt(y, tiefe / 2) for y in ys]
    v = [-EIN, 0.0]
    for a, b in zip(m, m[1:]):
        v.append(v[-1] + math.dist(a, b))
    v = v + v[-2::-1]
    u = [0.0]
    for (b0, d0), (b1, d1) in zip(schnitt, schnitt[1:]):
        u.append(u[-1] + math.hypot(b1 - b0, d1 - d0))
    for i in range(len(ringe) - 1):
        r0, r1 = ringe[i], ringe[i + 1]
        for j in range(5):
            st.f([r0[j], r0[j + 1], r1[j + 1], r1[j]], art, uv=[(u[j], v[i]), (u[j + 1], v[i]), (u[j + 1], v[i + 1]), (u[j], v[i + 1])],
                 insel=name)
        st.f([r0[5], r0[0], r1[0], r1[5]], "verdeckt")
    st.f(ringe[0], "verdeckt")
    st.f(ringe[-1], "verdeckt")


def kappen(st, feld, gurt, diag, ys, hoehe, oben="verdeckt", stirn=1.0):
    """Die vier Kappen als ein massiver Koerper bis `hoehe`: unten Regelflaechen, seitlich die Stirnwaende der Feldebenen."""
    st.koerper()
    teil = 3 if feld > 5 else len(ys)                    # grosse Kappen in Hoehenbaendern packen, sonst bleibt der Atlas halb leer
    c = feld / 2
    g = [gurt.punkt(y)[0] for y in ys]
    d = [diag.punkt(y)[0] / math.sqrt(2) for y in ys]
    v = [0.0]
    for i in range(len(ys) - 1):
        a = math.hypot(g[i + 1] - g[i], ys[i + 1] - ys[i])
        b = math.hypot(math.sqrt(2) * (d[i + 1] - d[i]), ys[i + 1] - ys[i])
        v.append(v[-1] + (a + b) / 2)
    for sx in (-1, 1):
        for sz in (-1, 1):
            D = [(sx * (c - t), y, sz * (c - t)) for t, y in zip(d, ys)]
            GX = [(sx * (c - t), y, sz * c) for t, y in zip(g, ys)]
            GZ = [(sx * c, y, sz * (c - t)) for t, y in zip(g, ys)]
            for G in (GX, GZ):
                w = [math.dist(p, q) for p, q in zip(D, G)]
                for i in range(len(ys) - 1):
                    st.f([D[i], G[i], G[i + 1], D[i + 1]], "kappe",
                         uv=[(0, v[i]), (w[i], v[i]), (w[i + 1], v[i + 1]), (0, v[i + 1])], insel=("kappe", i // teil),
                         dichte=0.9375 if feld > 5 else 1.0)
                mitte = (0, hoehe, sz * c) if G is GX else (sx * c, hoehe, 0)
                P = [(sx * c, 0, sz * c)] + G + [mitte, (sx * c, hoehe, sz * c)]
                quer = 0 if G is GX else 2
                st.f(P, "stirn", uv=[(c - abs(p[quer]), p[1]) for p in P], insel="stirn", dichte=stirn)
            st.f([(sx * c, 0, sz * c), GX[0], D[0], GZ[0]], "verdeckt")
    if oben == "verdeckt":
        st.f([(-c, hoehe, -c), (0, hoehe, -c), (c, hoehe, -c), (c, hoehe, 0), (c, hoehe, c), (0, hoehe, c), (-c, hoehe, c), (-c, hoehe, 0)], oben)
    else:
        for sx in (-1, 0):
            for sz in (-1, 0):
                P = [(sx * c, hoehe, sz * c), (sx * c + c, hoehe, sz * c), (sx * c + c, hoehe, sz * c + c), (sx * c, hoehe, sz * c + c)]
                st.f(P, oben, uv=[(p[0] - sx * c, p[2] - sz * c) for p in P], insel="oben")


def achteck(r, y, innen=False, x0=0.0, z0=0.0):
    """Achteck mit Flaechen quer zu den Achsen; innen: r ist der Inkreis."""
    r = r / math.cos(math.pi / 8) if innen else r
    return [(x0 + r * math.cos(math.pi / 8 + k * math.pi / 4), y, z0 + r * math.sin(math.pi / 8 + k * math.pi / 4)) for k in range(8)]


def schlussstein(st, r, unten, oben):
    st.ringe([achteck(r - S, unten), achteck(r, unten + S), achteck(r, oben)], "glatt", deckel=("stern", "verdeckt"), teile=4,
             umfang=1, insel="schlussstein")


def gewoelbefeld(feld=4.0):
    """Kreuzrippengewoelbe ueber einem Feld: vier Kappen, zwei Diagonalrippen, Schlussstein. Gurte sind eigene Teile."""
    st = Stueck("gewoelbefeld_%d" % feld)
    gurt, diag = boegen(feld)
    gross = feld > 5
    ys = gurt.hoehen(9 if gross else 6)
    kappen(st, feld, gurt, diag, ys, FELD_H, stirn=0.5 if gross else 1.0)
    c = feld / 2
    halb, tiefe = 0.15625, 0.25
    rippe(st, diag, ys, (-c, 0, -c), (c, 0, c), halb, tiefe)
    rippe(st, diag, ys, (-c, 0, c), (c, 0, -c), halb, tiefe)
    schlussstein(st, 0.625 if gross else R, diag.punkt(diag.h, tiefe)[1] - S, diag.h + EIN)
    return st


def gurtbogen(feld=4.0):
    """Gurt auf der Feldgrenze (laeuft in x); halb in der Wand versenkt wird er zum Schildbogen."""
    st = Stueck("gurtbogen_%d" % feld)
    gurt, _ = boegen(feld)
    rippe(st, gurt, gurt.hoehen(9 if feld > 5 else 6), (-feld / 2, 0, 0), (feld / 2, 0, 0), 0.25, 0.25)
    return st


# --- Saeulen ----------------------------------------------------------------------------------------------------------------

def profil(h):
    """Profil der angenommenen Saeule (column_base.profile), auf Hoehe h umgesetzt."""
    alt = column_base.CB
    column_base.CB = h - 0.5
    out = [(p[0], R + p[1]) for p in column_base.profile()]
    column_base.CB = alt
    return out


def _wege(prof):
    v = [0.0]
    for (y0, r0), (y1, r1) in zip(prof, prof[1:]):
        v.append(v[-1] + math.hypot(y1 - y0, r1 - r0))
    return [x - v[2] + 0.5 for x in v]


def saeule_rund(h, halb=False):
    """Fassung A: die angenommene Rundsaeule in neuer Hoehe. halb: vor der Wand, 1/8 m tief eingebunden (z >= 0 sichtbar)."""
    st = Stueck(("halbsaeule_%g" if halb else "saeule_rund_%g") % h)
    prof = profil(h)
    art = ["glatt" if y1 <= 0.5 or y0 >= h - 0.5 else "trommel" for (y0, _), (y1, _) in zip(prof, prof[1:])]
    if not halb:
        st.ringe([[(r * math.cos(k * math.pi / 6), y, r * math.sin(k * math.pi / 6)) for k in range(12)] for y, r in prof], art,
                 umfang=3, teile=2, v=_wege(prof))
        return st
    st.ringe([[(r * math.cos(k * math.pi / 6), y, r * math.sin(k * math.pi / 6)) for k in range(7)] + [(-r, y, -0.125 - r + R), (r, y, -0.125 - r + R)]
              for y, r in prof], art, umfang=3, v=_wege(prof), innen=(6, 7, 8))
    return st


def trommel(h=1.0, halb=False):
    """Pfeilerkern zwischen zwei Saeulen uebereinander: von Kapitell (y = 0) bis Emporenboden (y = h)."""
    st = Stueck("trommel_halb" if halb else "trommel")
    n = 7 if halb else 12
    ring = [(R * math.cos(k * math.pi / 6), R * math.sin(k * math.pi / 6)) for k in range(n)] + ([(-R, -0.125), (R, -0.125)] if halb else [])
    st.ringe([[(x, y, z) for x, z in ring] for y in (-EIN, h)], "trommel", v=[-EIN, h], teile=1 if halb else 2, innen=(6, 7, 8) if halb else ())
    return st


def saeule_buendel(h):
    """Fassung B: Buendelpfeiler. Vier starke Dienste tragen die Gurte, vier schmale die Diagonalrippen; achteckiger Sockel,
    Kelchkapitell mit acht Knospen. Neuer Entwurf, gleiche Anschluesse wie Fassung A."""
    st = Stueck("saeule_buendel_%g" % h)
    st.ringe([achteck(RK, 0, True), achteck(RK, 0.3125, True), achteck(RK - S, 0.375, True), achteck(RK - S, 0.5, True)],
             "glatt", deckel=("verdeckt", "glatt"), teile=4, insel="sockel")
    ring = []
    for q in range(4):
        w = q * math.pi / 2
        for a, b in ((0.2875, -0.15), (0.4175, -0.075), (0.4175, 0.075), (0.2875, 0.15)):
            ring.append((a * math.cos(w) - b * math.sin(w), a * math.sin(w) + b * math.cos(w)))
        ring.append((0.24 * math.cos(w + math.radians(30)), 0.24 * math.sin(w + math.radians(30))))
        w += math.pi / 4
        for a, b in ((0.33, -0.075), (0.42, 0.0), (0.33, 0.075)):
            ring.append((a * math.cos(w) - b * math.sin(w), a * math.sin(w) + b * math.cos(w)))
        ring.append((0.24 * math.cos(w + math.radians(15)), 0.24 * math.sin(w + math.radians(15))))
    y0, y1 = 0.5 - EIN, h - 0.5 + EIN
    st.ringe([[(x, y, z) for x, z in ring] for y in (y0, y1)], "trommel", v=[y0, y1], teile=4, insel="schaft")
    k = h - 0.5
    st.ringe([achteck(0.4375, k, True), achteck(0.4375, k + S, True), achteck(0.36, k + S, True), achteck(0.40, k + 5 * S, True),
              achteck(RK, k + 5.5 * S, True), achteck(RK, h, True)], "glatt", deckel=("glatt", "glatt"), teile=4, umfang=5, insel="kapitell")
    for i in range(8):
        w = math.pi / 8 + i * math.pi / 4
        c, s = math.cos(w), math.sin(w)

        def p(a, b, y):
            return (a * c - b * s, y, a * s + b * c)
        st.ringe([[p(0.36, -0.03, k + 1.5 * S), p(0.42, -0.03, k + 1.5 * S), p(0.42, 0.03, k + 1.5 * S), p(0.36, 0.03, k + 1.5 * S)],
                  [p(0.36, -0.07, k + 4 * S), p(0.51, -0.07, k + 4 * S), p(0.51, 0.07, k + 4 * S), p(0.36, 0.07, k + 4 * S)],
                  [p(0.36, -0.05, k + 6 * S), p(0.46, -0.05, k + 6 * S), p(0.46, 0.05, k + 6 * S), p(0.36, 0.05, k + 6 * S)]],
                 "glatt", insel="knospe", teile=1, umfang=1)
    return st


# --- Emporen (Oberkante 3,0; z = 2 ist die Rasterlinie vorn, Vorderkante 2,25) ------------------------------------------------

def _laengs(st, profil_zy, x0, x1, art, insel, deckel="glatt", faser=None):
    """Profil in (z, y), in x ausgezogen."""
    st.prisma([(x0, y, z) for z, y in profil_zy], (x1 - x0, 0, 0), art, deckel=deckel, insel=insel, faser=faser)


def empore_gewoelbe():
    """Stein 1: flaches Kreuzrippengewoelbe auf Saeulen (Lettner). Ursprung am Boden, Feld 4 x 4."""
    st = Stueck("empore_stein_gewoelbe")
    st.naht = NAHT
    k = 2.0
    gurt, diag = boegen(4.0, h=0.75, r1=(0.5, 0.5))
    ys = gurt.hoehen(6)
    innen = Stueck("feld")
    kappen(innen, 4.0, gurt, diag, ys, EMPORE - k, oben="boden")
    rippe(innen, diag, ys, (-2, 0, -2), (2, 0, 2), 0.125, 0.1875)
    rippe(innen, diag, ys, (-2, 0, 2), (2, 0, -2), 0.125, 0.1875)
    schlussstein(innen, 0.3125, diag.punkt(diag.h, 0.1875)[1] - S, 0.75 + EIN)
    st.dazu(innen, (0, k, 0))
    # Gesims: haengt mit einem Zahn im Feldkoerper, die Oberkante laeuft buendig weiter
    _laengs(st, [(2, 3.0), (2.25, 3.0), (2.25, 2.875), (2.1875, 2.8125), (2.1875, 2.75), (1.9375, 2.75), (1.9375, 2.9375), (2, 2.9375)],
            -2, 2, "platte", "gesims")
    return st


def gurt_empore():
    st = Stueck("gurtbogen_empore")
    gurt, _ = boegen(4.0, h=0.75, r1=(0.5, 0.5))
    rippe(st, gurt, gurt.hoehen(6), (-2, 0, 0), (2, 0, 0), 0.25, 0.1875)
    return st


def empore_kragstein():
    """Stein 2: 2 m tiefer Laufgang auf gestuften Kragsteinen, je 2 m einer, 1/8 m in die Wand eingebunden. Wand bei z = 0."""
    st = Stueck("empore_stein_kragstein")
    st.naht = NAHT
    st.koerper()
    prof = [(-0.125, 2.75), (2.1875, 2.75), (2.25, 2.8125), (2.25, 3.0), (-0.125, 3.0)]
    arten = ["boden", "platte", "platte", "boden", "verdeckt"]
    a, b = [(-2, y, z) for z, y in prof], [(2, y, z) for z, y in prof]
    for i in range(5):
        j = (i + 1) % 5
        st.f([a[i], a[j], b[j], b[i]], arten[i], insel=("platte", i))
    st.f(a, "platte", insel="ende")
    st.f(b, "platte", insel="ende")
    y = 2.75 + EIN
    for x in (-1, 1):
        _laengs(st, [(-0.125, 2.0), (0.375, 2.0), (0.5, 2.125), (0.5, 2.25), (1.0, 2.25), (1.125, 2.375), (1.125, 2.5), (1.625, 2.5),
                     (1.75, 2.625), (1.75, y), (-0.125, y)], x - 0.1875, x + 0.1875, "glatt", "kragstein", deckel="quader")
    return st


SPALT = 0.03125                              # offener Spalt zwischen den Dielen


def _belag(st, z0, z1, laengs, unten=2.9375):
    """Dielen 1/16 m stark, 1/4 m breit, mit 3 cm offenem Spalt: von unten faellt Licht durch, man sieht, dass der Boden duenn ist.
    Aus der Ferne schliesst sich der Spalt von selbst, weil die Diele doppelt so stark wie der Spalt breit ist (kein Flimmern).
    laengs: Faser in x (True) oder z. Sechs gemalte Oberseiten und vier Unterseiten, gemischt und gewendet."""
    A, B = ((z0, z1), (-2, 2)) if laengs else ((-2, 2), (z0, z1))
    n = int((A[1] - A[0]) / 0.25)
    lage = lambda a, y, b: (b, y, a) if laengs else (a, y, b)                                         # noqa: E731
    for i in sorted(range(n), key=lambda i: abs(i - n // 2)):                # aus der Feldmitte backen, nicht am Wandschatten
        a1 = A[1] - 0.25 * i - (0 if laengs else SPALT / 2)
        a0 = A[0] if laengs and i == n - 1 else A[1] - 0.25 * (i + 1) + SPALT / (1 if laengs else 2)
        o, u, wende = i * 5 % 6, i * 3 % 4, i // 6 % 2
        r = [(a0, B[0]), (a1, B[0]), (a1, B[1]), (a0, B[1])]
        L = B[1] - B[0]
        uv = [(L - (b - B[0]) if wende else b - B[0], a1 - a) for a, b in r]
        st.koerper()
        st.f([lage(a, 3.0, b) for a, b in r], "diele", uv=[(x, 0.25 * o + SPALT + min(y, 0.21875)) for x, y in uv], insel=("belag_o", o))
        st.f([lage(a, unten, b) for a, b in r], "diele_u", uv=[(x, 0.25 * u + SPALT + min(y, 0.21875)) for x, y in uv], insel=("belag_u", u))
        for k in range(4):
            (aa, ba), (ab, bb) = r[k], r[(k + 1) % 4]
            vorn = laengs and i == 0 and k == 1
            art, insel = ("holz", "stirnbrett") if vorn else (("hirn", "dielenkopf") if k in (0, 2) else ("fuge", "fuge"))
            st.f([lage(aa, unten, ba), lage(ab, unten, bb), lage(ab, 3.0, bb), lage(aa, 3.0, ba)], art, insel=insel,
                 uv=[(0, 0), (L if k % 2 else a1 - a0, 0), (L if k % 2 else a1 - a0, S), (0, S)])


def _wandlager(st, hinten=-2.0):
    """Streichbalken an der Wand auf zwei Kragsteinen."""
    st.quader((-2, 2.5, hinten - S), (2, 2.75 + EIN, hinten + 0.1875), "holz", faser=(1, 0, 0), insel="streichbalken", zu=(0, 1))
    for x in (-1, 1):
        _laengs(st, [(hinten - 0.125, 2.125), (hinten + 0.125, 2.125), (hinten + 0.3125, 2.375), (hinten + 0.3125, 2.5 + EIN), (hinten - 0.125, 2.5 + EIN)],
                x - 0.125, x + 0.125, "glatt", "wandkonsole")


def _balkenlage(st):
    for i in range(8):
        x = -1.75 + 0.5 * i
        st.quader((x - S, 2.75, -2 - S), (x + S, 2.9375 + S / 4, 2.1875), "holz", faser=(0, 0, 1), insel=("balken", i % 3 % 2), zu=(2,))


def empore_staender():
    """Holz 1: Staenderwerk. Bohlen auf Balken, Balken auf Unterzug, Unterzug auf Sattelholz und Staender, Staender auf Steinfuss."""
    st = Stueck("empore_holz_staender")
    st.naht = NAHT
    _belag(st, -2 - S, 2.25, True)
    _balkenlage(st)
    _wandlager(st)
    st.quader((-2, 2.5, 1.875), (2, 2.75 + EIN, 2.125), "holz", faser=(1, 0, 0), insel="unterzug", zu=(1,))
    for x in (-1, 1):
        st.ringe([[(x + a * r, y, 2 + b * r) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))] for y, r in
                  ((0, 0.21875), (0.25, 0.21875), (0.3125, 0.15625))], "glatt", deckel=("verdeckt", "glatt"), teile=4, insel="fuss")
        st.quader((x - 0.125, 0.3125 - EIN, 1.875), (x + 0.125, 2.3125 + EIN, 2.125), "holz", faser=(0, 1, 0), insel="staender")
        st.prisma([(x - 0.625, 2.5 + EIN, 1.890625), (x - 0.625, 2.4375, 1.890625), (x - 0.5, 2.3125, 1.890625), (x + 0.5, 2.3125, 1.890625),
                   (x + 0.625, 2.4375, 1.890625), (x + 0.625, 2.5 + EIN, 1.890625)], (0, 0, 0.21875), "holz", insel="sattel", faser=(1, 0, 0))
        for s in (-1, 1):
            st.prisma([(x + s * 0.09, 1.72, 1.9375), (x + s * 0.09, 1.92, 1.9375), (x + s * 0.32, 2.34, 1.9375), (x + s * 0.46, 2.34, 1.9375)],
                      (0, 0, 0.125), "holz", insel="kopfband", faser=(s * 0.37, 0.62, 0))
    return st


def empore_streben():
    """Holz 2: 2 m tiefer Laufgang ohne Stuetzen: Kragbalken, Strebe und Wandstiel bilden ein Dreieck auf einem Kragstein.
    Wand bei z = 0."""
    st = Stueck("empore_holz_streben")
    st.naht = NAHT
    _belag(st, -S, 2.25, False)
    for i, z in enumerate((0.25, 0.75, 1.25, 1.75, 2.125)):
        st.quader((-2, 2.75, z - S), (2, 2.9375 + S / 4, z + S), "holz", faser=(1, 0, 0), insel=("balken", i % 3 % 2), zu=(1,))
    for x in (-1, 1):
        st.quader((x - 0.125, 2.5, -0.125), (x + 0.125, 2.75 + EIN, 2.0), "holz", faser=(0, 0, 1), insel="kragbalken")
        st.quader((x - 0.09375, 1.5 - EIN, -S), (x + 0.09375, 2.5 + EIN, 0.1875), "holz", faser=(0, 1, 0), insel="wandstiel")
        st.prisma([(x - 0.078125, 1.5625, 0.125), (x - 0.078125, 1.8125, 0.125), (x - 0.078125, 2.53, 1.28), (x - 0.078125, 2.53, 1.62)],
                  (0.15625, 0, 0), "holz", insel="strebe", faser=(0, 0.84, 1.3))
        _laengs(st, [(-0.125, 1.0), (0.0625, 1.0), (0.3125, 1.3125), (0.3125, 1.5), (-0.125, 1.5)], x - 0.15625, x + 0.15625, "glatt", "konsole")
    return st


def empore_unterzug():
    """Holz 3: Balkenlage auf einem starken Unterzug von Saeule zu Saeule; der Unterzug liegt auf Kragsteinen, die aus den
    Raumsaeulen wachsen (Feldecken x = -2 und 2, z = 2). Keine zusaetzliche Stuetze im Raum."""
    st = Stueck("empore_holz_unterzug")
    st.naht = NAHT
    _belag(st, -2 - S, 2.25, True)
    _balkenlage(st)
    _wandlager(st)
    st.quader((-2, 2.4375, 1.84375), (2, 2.75 + EIN, 2.15625), "holz", faser=(1, 0, 0), insel="unterzug", zu=(1,))
    for s in (-1, 1):
        P = [(1.65, 2.0), (1.5, 2.0), (1.125, 2.25), (1.125, 2.4375 + EIN), (1.65, 2.4375 + EIN)]
        st.prisma([(s * x, y, 1.859375) for x, y in P], (0, 0, 0.28125), "glatt", insel="konsole")
    return st


# --- Gerade Treppe (Fuss bei z = 2, oben bei z = -1,75 an der Emporenkante, 12 Steigungen zu 0,25, lichte Breite 1,5) ----------

STUFEN, STEIGUNG, AUFTRITT = 12, 0.25, 0.3125
WANGE_OBEN = 2 - (3.0 - 0.375) / (STEIGUNG / AUFTRITT)        # z = -1,28: hier erreicht die Wange die Hoehe der Empore


def _stufe(i):
    return 2 - AUFTRITT * i, STEIGUNG * (i + 1)


def treppe_stein():
    """Massive Steintreppe mit Wangen; sie steht auf ganzer Laenge auf dem Boden.
    Der Stufenkoerper liegt buendig zwischen den Wangen. Steckte er in ihnen, laegen an der untersten Setzstufe, an der
    Rueckseite und auf der obersten Stufe zwei Flaechen in einer Ebene (Flimmern, Issue #1454)."""
    st = Stueck("treppe_stein")
    kern = st.koerper()
    b = 0.75
    st.anschlag = [(kern, ((0, -b),)), (kern, ((0, b),))]
    # Die hintere Unterkante steckt im Boden: Sonst teilt der Kern zwei Kanten je Seite mit der Wange (check_closed)
    P = [(-1.75, -EIN), (2.0, 0)]
    for i in range(STUFEN):
        z, y = _stufe(i)
        P += [(z, y), (z - AUFTRITT, y)]
    for i in range(len(P)):
        (z0, y0), (z1, y1) = P[i], P[(i + 1) % len(P)]
        art, insel = ("verdeckt", None) if i == 0 else (("quader", "ruecken") if z0 == z1 == -1.75 else
                     (("tritt", "auftritt") if y0 == y1 else ("glatt", "setzstufe")))
        q = [(-b, y0, z0), (b, y0, z0), (b, y1, z1), (-b, y1, z1)]
        u = i // 2 % 2 * 0.4375 + EIN                                          # Stossfugen von Stufe zu Stufe versetzt
        k = i // 2 % 2
        w = math.dist((z0, y0), (z1, y1))
        st.f(q, art, uv=[(u, 0), (u + 2 * b, 0), (u + 2 * b, w), (u, w)],
             insel=(insel, k) if insel in ("auftritt", "setzstufe") else insel)
    for x in (-b, b):
        st.f([(x, y, z) for z, y in P], "verdeckt")
    # Die Wange endet buendig mit dem Emporenboden: Sohlbank und Handlauf laufen ohne Versatz auf der Empore weiter
    W = [(-1.75, 0), (2.0, 0), (2.0, 0.375), (WANGE_OBEN, 3.0), (-1.75, 3.0)]
    arten = ["verdeckt", "quader", "platte", "platte", "quader"]
    for s in (-1, 1):
        # Hinten bilden Kern und Wange eine glatte Wand: keine Lichtkante mitten darin
        st.anschlag.append((st.koerper(), ((0, s * 0.75), (2, -1.75))))
        for i in range(5):
            (z0, y0), (z1, y1) = W[i], W[(i + 1) % 5]
            st.f([(s * 0.75, y0, z0), (s * 1.0, y0, z0), (s * 1.0, y1, z1), (s * 0.75, y1, z1)], arten[i],
                 uv=[(0, 0), (0.25, 0), (0.25, math.dist((z0, y0), (z1, y1))), (0, math.dist((z0, y0), (z1, y1)))], insel=("wange", i))
        for x in (1.0, 0.75):                              # innen ist nur ein schmaler Streifen zu sehen: gleiche Textur wie aussen
            st.f([(s * x, y, z) for z, y in W], "quader", uv=[(z + 2, y) for z, y in W], insel="wange_seite")
    return st


KOPF_X, KOPF_Z = 0.953125, -2.0                 # Achse der Stuetze am Treppenkopf: Abstand von der Laufmitte, Rasterlinie der Empore


def treppe_holz():
    """Offene Treppe zur Holzempore, durch die man hindurchsieht: zwei schlanke Wangen, Trittbohlen ohne Setzstufen, nichts
    darunter. Unten stehen die Wangen auf einer Antrittsstufe aus Stein, oben sind sie an zwei Pfosten geblattet, die vom Boden
    bis in den Randbalken der Empore reichen und ihn mittragen. Ueber dem Boden geht der Pfosten in treppenpfosten_holz weiter."""
    st = Stueck("treppe_holz")
    st.quader((-1.0, 0, 2 - AUFTRITT - 0.25), (1.0, 0.25, 2.0), "glatt", oben="platte", unten="verdeckt", insel="antritt")
    m = STEIGUNG / AUFTRITT
    o = lambda z: 0.375 + m * (2 - z)                                        # Oberkante 1/8 ueber der Stufenvorderkante  # noqa: E731
    z0, z1, hoch, u = 1.75, KOPF_Z + 0.03125, 0.46875, 0.25 - EIN
    P = [(z0, u), (z0, o(z0)), (WANGE_OBEN, 3.0), (-1.75, 3.0), (-1.75, 2.953125), (z1, 2.953125), (z1, 3.0 - hoch), (WANGE_OBEN, 3.0 - hoch), (2 - (u + hoch - 0.375) / m, u)]
    for s in (-1, 1):
        st.prisma([(s * 0.875 - S, y, z) for z, y in P], (2 * S, 0, 0), "wange", insel="wange", faser=(0, m, -1))
        x = s * KOPF_X
        st.quader((x - 0.15625, 0, KOPF_Z - 0.15625), (x + 0.15625, 0.25, KOPF_Z + 0.15625), "glatt", unten="verdeckt", insel="pfostenfuss")
        st.quader((x - 0.09375, 0.25 - EIN, KOPF_Z - 0.09375), (x + 0.09375, 2.765625, KOPF_Z + 0.09375), "holz", faser=(0, 1, 0), insel="kopfpfosten",
                  oben="verdeckt", unten="verdeckt")
    for i in range(1, STUFEN):
        z, y = _stufe(i)
        oben = i == STUFEN - 1
        # Die Bohlen greifen in die Wangen. Nur die oberste liegt mit ihnen auf einer Hoehe: Sie stoesst buendig an, sonst
        # laegen dort zwei Flaechen in einer Ebene (Flimmern, Issue #1454).
        b = 0.8125 if oben else 0.8125 + EIN
        st.quader((-b, y - S, z - (AUFTRITT if oben else AUFTRITT - SPALT)), (b, y, z), "stufe", faser=(1, 0, 0),
                  insel="stufe_oben" if oben else ("stufe", i % 4))
        if oben:
            st.anschlag = [(st.k, ((0, -b),)), (st.k, ((0, b),))]
    return st


def treppenpfosten_holz():
    """Setzt den Kopfpfosten der Holztreppe ueber dem Emporenboden (y = 0) als Gelaenderpfosten fort."""
    st = Stueck("treppenpfosten_holz")
    q, h = ((-1, -1), (1, -1), (1, 1), (-1, 1)), 0.09375
    st.quader((-h, -0.03125, -h), (h, 1.1875, h), "holz", faser=(0, 1, 0), insel="pfosten", unten="verdeckt")
    st.ringe([[(a * r, y, b * r) for a, b in q] for y, r in ((1.17, 0.125), (1.21875, 0.125), (1.28125, 0.0625))], "eisen", teile=4, insel="haube",
             deckel=("eisen", "eisen"))
    return st


# --- Oberer Anschluss der Steintreppe an die Empore (Urteil zu Runde 2) ------------------------------------------------------------

def treppenkopf_saeule(seite=1):
    """A: Rundsaeule an der freien Ecke, halb vor der Treppenmauer, Fuss und Kapitell wie die Raumsaeulen (5/8 so stark). Die Mauer
    laeuft in sie hinein, ihr Kaempferblock nimmt Platte, Gesims und Wange auf; darauf steht der Gelaenderpfosten.
    Ursprung am Boden, Achse der Saeule; der Pfosten steht 1/8 weiter innen und hinten (-z). seite: 1 = Lauf liegt bei +x."""
    st = Stueck("treppenkopf_saeule_" + ("r" if seite > 0 else "l"))
    k = 0.625
    unten = [(y * k, r * k) for y, r in profil(3.0) if y <= 0.5]
    oben = [(2.75 - (3.0 - y) * k, r * k) for y, r in profil(3.0) if y >= 2.5]
    prof = unten + oben
    art = ["trommel" if a[0] == unten[-1][0] else "glatt" for a in prof[:-1]]
    w = [(i + 0.5) * math.pi / 4 for i in range(8)]
    st.ringe([[(r * math.cos(i), y, r * math.sin(i)) for i in w] for y, r in prof], art, umfang=2, v=_wege(prof))
    # Block mit dem Gesimsprofil der Empore (1/64 unter dem Boden); innen und hinten endet er in Wange, Platte und Pfosten
    B = [(2.75 - EIN, 0.25), (2.8125, 0.25), (2.875, 0.3125), (2.984375, 0.3125)]
    st.ringe([[(seite * (x if x > 0 else -r), y, z if z < 0 else r) for x, z in ((-1, 1), (0.21875, 1), (0.21875, -0.25), (-1, -0.25))] for y, r in B],
             "glatt", insel="block", umfang=2, deckel=("glatt", "glatt"))
    return st


def treppenkopf_gesims(seite=1):
    """B: ohne Stuetze. Ursprung am Boden, 15/16 neben der Laufmitte auf der Rasterlinie der Empore. Das Gesims der Empore biegt um die Ecke und laeuft auf der Wange weiter, bis es in deren Schraege endet;
    unter der Platte kragt das Mauerwerk der Treppe in zwei Stufen aus und nimmt sie auf. seite: 1 = Lauf liegt bei +x."""
    st = Stueck("treppenkopf_gesims_" + ("r" if seite > 0 else "l"))
    a = -0.0625                                                              # Aussenseite der Wange
    schraege = lambda y: 4 - (y - 0.375) / 0.8                                # Oberkante der Wange, z ab Rasterlinie  # noqa: E731
    R = [(a + EIN, 2.75), (a - 0.046875, 2.75), (a - 0.046875, 2.8125), (a - 0.078125, 2.875), (a - 0.078125, 2.984375), (a + EIN, 2.984375)]
    v, h = [(seite * x, y, schraege(y) - EIN) for x, y in R], [(seite * x, y, -0.125) for x, y in R]
    st.koerper()
    for i in range(6):
        j = (i + 1) % 6
        st.f([h[i], h[j], v[j], v[i]], "platte", insel=("band", i))
    st.f(h, "glatt", insel="bandende")
    st.f(v, "glatt", insel="bandende")
    x0, x1 = sorted((seite * (a - 0.015625), seite * (a + 0.234375)))
    # Auskragung unter der Platte, in Verlaengerung der Wange
    st.prisma([(x0, y, z) for z, y in ((0.25 + EIN, 2.0), (0.125, 2.0), (0.0, 2.125), (0.0, 2.375), (-0.1875, 2.375), (-0.3125, 2.5), (-0.3125, 2.75 + EIN),
                                       (0.25 - EIN, 2.75 + EIN), (0.25 + EIN, 2.7))], (x1 - x0, 0, 0), "glatt", insel="kragstein", deckel="quader")
    return st


# --- Gelaender: laeuft in x, steht auf y = 0, 1,0 m hoch -------------------------------------------------------------------------

def _zug(st, knoten, schnitt, art, insel, ende="glatt"):
    """Profil (z, y) senkrecht geschnitten entlang eines Streckenzugs (x, y): Handlauf und Sohlbank, eben oder geneigt."""
    ringe = [[(x, y + b, a) for a, b in schnitt] for x, y in knoten]
    v = [0.0]
    for a, b in zip(knoten, knoten[1:]):
        v.append(v[-1] + math.dist(a, b))
    st.koerper()
    n = len(schnitt)
    weg = [0.0]
    for i in range(n):
        weg.append(weg[-1] + math.dist(schnitt[i], schnitt[(i + 1) % n]))
    for i in range(len(ringe) - 1):
        for j in range(n):
            k = (j + 1) % n
            q = [ringe[i][j], ringe[i][k], ringe[i + 1][k], ringe[i + 1][j]]
            uv = [(weg[j], v[i]), (weg[j + 1], v[i]), (weg[j + 1], v[i + 1]), (weg[j], v[i + 1])]
            st.f(q, art, uv=[(b, a) for a, b in uv] if art == "platte" else uv, insel=insel)
    st.f(ringe[0], ende, insel=(insel, "e"))
    st.f(ringe[-1], ende, insel=(insel, "e"))


def _hoehe(knoten, x):
    for (x0, y0), (x1, y1) in zip(knoten, knoten[1:]):
        if x <= x1 + 1e-9:
            return y0 + (y1 - y0) * (x - x0) / (x1 - x0)
    return knoten[-1][1]


def _joche(knoten, joch):
    out = []
    for (x0, _), (x1, _) in zip(knoten, knoten[1:]):
        n = max(1, round((x1 - x0) / joch))
        out += [(x0 + (x1 - x0) * i / n, x0 + (x1 - x0) * (i + 1) / n) for i in range(n)]
    return out


def gelaender_stein(knoten, name, tief=0.046875, bank=0.125):
    """Masswerkbruestung: Sohlbank, Pfosten je Joch, darueber Spitzbogenzwickel und Handlauf. Lichte Oeffnung 0,375 x 0,6 m.
    bank: halbe Breite der Sohlbank; auf der Treppenwange etwas breiter als diese, sonst liegen die Seiten in einer Ebene."""
    st = Stueck(name)
    _zug(st, knoten, [(-bank, -tief), (bank, -tief), (bank, 0.09375), (0.09375, 0.125), (-0.09375, 0.125), (-bank, 0.09375)], "platte", "sohlbank")
    _zug(st, knoten, [(-0.125, 0.8125), (0.125, 0.8125), (0.15625, 0.875), (0.15625, 0.9375), (0.09375, 1.0), (-0.09375, 1.0), (-0.15625, 0.9375),
                      (-0.15625, 0.875)], "platte", "handlauf")
    joche = _joche(knoten, 0.5)
    H = lambda x: _hoehe(knoten, x)                                                                  # noqa: E731
    stellen = [a for a, _ in joche[1:]]
    for x in stellen:
        st.quader((x - S, H(x) + 0.125 - EIN, -S), (x + S, H(x) + 0.8125 + EIN, S), "glatt", insel="pfosten")
    for a, b in joche:
        m, w = (a + b) / 2, (b - a) / 2
        halb = [(-w, 0.84), (-w, 0.55), (-w + S, 0.55), (-w + S + 0.035, 0.66), (-w * 0.45, 0.75), (0, 0.80)]
        pts = halb + [(-x, y) for x, y in reversed(halb[:-1])]
        st.prisma([(m + x, H(m + x) + y, -0.046875) for x, y in pts], (0, 0, 0.09375), "glatt", insel=("zwickel", round(b - a, 4), round(H(b) - H(a), 4)))
    return st


def _stab(st, a, b, halb, insel, quer=(0, 0, 1)):
    """Vierkantstab von a nach b; quer = Richtung einer Seite."""
    a, b, q = v3(a), v3(b), v3(quer)
    e = (b - a) / math.dist(a, b)
    s = v3((e[1] * q[2] - e[2] * q[1], e[2] * q[0] - e[0] * q[2], e[0] * q[1] - e[1] * q[0]))
    P = [a + s * i * halb + q * j * halb for i, j in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    st.prisma(P, b - a, "eisenstab", deckel="eisen", insel=insel, faser=b - a)


def gelaender_eisen(knoten, name):
    """Eisengitter: Hauptstaebe je halben Meter bis in den Boden, dazwischen ein Stab, darueber Lanzettboegen. Oeffnungen 0,2 m."""
    st = Stueck(name)
    _zug(st, knoten, [(-0.0625, 0.9375), (0.0625, 0.9375), (0.0625, 0.96875), (0.03125, 1.0), (-0.03125, 1.0), (-0.0625, 0.96875)], "eisen", "handlauf", "eisen")
    _zug(st, knoten, [(-0.03125, 0.09375), (0.03125, 0.09375), (0.03125, 0.15625), (-0.03125, 0.15625)], "eisen", "untergurt", "eisen")
    joche = _joche(knoten, 0.5)
    H = lambda x: _hoehe(knoten, x)                                                                  # noqa: E731
    for i, (a, b) in enumerate(joche):
        m = (a + b) / 2
        if i:
            _stab(st, (a, H(a) - EIN, 0), (a, H(a) + 0.95, 0), 0.046875, ("hauptstab", i % 2))
        _stab(st, (m, H(m) + 0.12, 0), (m, H(m) + 0.95, 0), 0.0390625, ("stab", i % 2))
        for s in (a, b):
            k = s + (m - s) * 0.32
            _stab(st, (s, H(s) + 0.60, 0), (k, H(k) + 0.755, 0), 0.0234375, "lanzette_u")
            _stab(st, (k - (m - s) * 0.03, H(k) + 0.745, 0), (m, H(m) + 0.88, 0), 0.0234375, "lanzette_o")
    return st


SCHUERZE = 0.21875                           # Pfosten der Steintreppe reichen so tief unter ihren Nullpunkt, in die schraege Wange
# Neben der schlanken Wange der Holztreppe tragen nur Stufe und Boden: Hoehe des Pfosten-Nullpunkts (0,5625) darueber
AUF_ANTRITT, AUF_BODEN = 0.3125, 0.5625


def pfosten_stein(tief=EIN, name="endpfosten_stein", hub=0.0, halb=0.1875):
    """hub: so hoch liegt der Nullpunkt des Gelaenders ueber dem Ursprung; der Fuss reicht immer `tief` unter den Ursprung.
    halb: halbe Breite des Schafts, die Kappe steht 1/32 darueber hinaus. 0,1875 steht je Seite 6 cm ueber die 25 cm breite
    Mauerwange und 3 cm ueber Sohlbank und Handlauf; 0,171875 (34 cm) ist der Vorschlag aus #1454, noch ohne Urteil.
    Nicht 0,125 und nicht 0,15625: dann laegen Seiten des Pfostens mit Wange, Sohlbank oder Handlauf in einer Ebene."""
    st = Stueck(name)
    st.ringe([[(a * r, y + (hub if y > 0 else 0), b * r) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))] for y, r in
              ((-tief, halb), (1.0, halb), (1.0, halb + 0.03125), (1.0625, halb + 0.03125), (1.25, 0.03125))], "glatt", teile=4, umfang=2, insel="pfosten",
             deckel=("verdeckt", "glatt"))
    return st


def pfosten_eisen(tief=EIN, name="endpfosten_eisen", hub=0.0):
    st = Stueck(name)
    q = ((-1, -1), (1, -1), (1, 1), (-1, 1))
    st.ringe([[(a * r, y + (hub if y > 0 else 0), b * r) for a, b in q] for y, r in ((-tief, 0.109375), (0.0625, 0.109375), (0.125, 0.046875))], "eisenfuss", teile=4, insel="fuss",
             deckel=("verdeckt", "eisenfuss"))
    st.ringe([[(a * r, y + hub, b * r) for a, b in q] for y, r in ((0.0625, 0.046875), (1.03, 0.046875), (1.0625, 0.078125), (1.09375, 0.046875), (1.125, 0.0625),
                                                              (1.3125, 0.015625))], "eisen", teile=4, insel="schaft", deckel=("verdeckt", "eisen"))
    return st


EBEN = {1: [(-0.5, 0), (0.5, 0)], 2: [(-1, 0), (1, 0)]}
# Treppengelaender: x laeuft vom unteren Pfosten (z = 1,84375) zur Rasterlinie der Empore (z = -2), Hoehen ueber dem Boden
TREPPENLAUF = [(0.0, 0.5), (1.84375 - WANGE_OBEN, 3.0), (3.828125, 3.0)]


def alle():
    """Name -> (Erzeuger, steht auf dem Boden)."""
    d = {
        "gewoelbefeld_4": (lambda: gewoelbefeld(4.0), False), "gewoelbefeld_8": (lambda: gewoelbefeld(8.0), False),
        "gurtbogen_4": (lambda: gurtbogen(4.0), False), "gurtbogen_8": (lambda: gurtbogen(8.0), False),
        "empore_stein_gewoelbe": (empore_gewoelbe, False), "gurtbogen_empore": (gurt_empore, False),
        "empore_stein_kragstein": (empore_kragstein, False), "empore_holz_staender": (empore_staender, True),
        "empore_holz_streben": (empore_streben, False), "empore_holz_unterzug": (empore_unterzug, False),
        "trommel": (trommel, False), "trommel_halb": (lambda: trommel(halb=True), False),
        "treppe_stein": (treppe_stein, True), "treppe_holz": (treppe_holz, True),
        "treppenkopf_saeule_r": (treppenkopf_saeule, True), "treppenkopf_gesims_r": (treppenkopf_gesims, False),
        "treppenkopf_gesims_l": (lambda: treppenkopf_gesims(-1), False), "treppenpfosten_holz": (treppenpfosten_holz, False), "treppenkopf_saeule_l": (lambda: treppenkopf_saeule(-1), True),
        "endpfosten_stein": (pfosten_stein, False), "endpfosten_eisen": (pfosten_eisen, False),
        "treppenpfosten_stein": (lambda: pfosten_stein(SCHUERZE, "treppenpfosten_stein"), False),
        "treppenpfosten_eisen": (lambda: pfosten_eisen(SCHUERZE, "treppenpfosten_eisen"), False),
        "treppenpfosten_stein_lang": (lambda: pfosten_stein(0.0, "treppenpfosten_stein_lang", AUF_BODEN), True),
        "treppenpfosten_eisen_lang": (lambda: pfosten_eisen(EIN, "treppenpfosten_eisen_lang", AUF_ANTRITT), False),
        "gelaender_stein_treppe": (lambda: gelaender_stein(TREPPENLAUF, "gelaender_stein_treppe", tief=0.15625, bank=0.15625), False),
        "gelaender_eisen_treppe": (lambda: gelaender_eisen(TREPPENLAUF, "gelaender_eisen_treppe"), False),
    }
    for h in (2, 3, 5):
        d["saeule_rund_%d" % h] = (lambda h=h: saeule_rund(float(h)), True)
        d["halbsaeule_%d" % h] = (lambda h=h: saeule_rund(float(h), halb=True), True)
        d["saeule_buendel_%d" % h] = (lambda h=h: saeule_buendel(float(h)), True)
    for n in (1, 2):
        d["gelaender_stein_%d" % n] = (lambda n=n: gelaender_stein(EBEN[n], "gelaender_stein_%d" % n), False)
        d["gelaender_eisen_%d" % n] = (lambda n=n: gelaender_eisen(EBEN[n], "gelaender_eisen_%d" % n), False)
    return d
