"""Runde 2 fuer das Key-Art-Schloss (Issue #939): Entwurf c "Hochburg".

Urteil des Menschen zu Runde 1: Entwurf A, aber ohne Dornen, hoehere Tuerme, Tuerme durch Bruecken verbunden, groesser,
Statik nur Nebenrolle, manche Tuerme wirken verkehrt herum, das Schloss darf nicht schweben.

Gliederung aus A bleibt: Halle mit Rosette und Strebebogen, Mondturm rechts, Uhrfenster, Viadukt zum Vorfels.
Neu: schlanke, ueberhohe Tuerme; Kopfstuecke, die breiter sind als der Schaft; Trichtertuerme (nach oben breiter);
spitze Haengekegel unter Auskragungen und Brueckenkoepfen; Bruecken auf verschiedenen Hoehen, teils ueberdacht;
Felsen mit breitem, weichem Fuss, in dem die Tuerme wurzeln.
"""

import math

import numpy as np
from mathutils import Vector

import schloss_entwuerfe as se
from schloss_bau import (UP, Gelaende, _noise, band, bogenhoehe, box, fenster, fenster_turm, krone, prisma, ring, rosette,
                         satteldach, sims, spitzbogen, spitze, turm, zinnen)

N_VORN = Vector((0, -1, 0))
VORFELS = (-50.0, -140.0, 15.0, -6.0)
TOR_X = 14.0


class GelaendeC(Gelaende):
    """Felsberg mit steilem Rand oben und weit auslaufendem Fuss (exponentiell), Schichtung per Sinus."""

    def __init__(self):
        super().__init__(vorfels=[VORFELS])

    def z(self, x, y):
        x, y = np.asarray(x, float), np.asarray(y, float)
        d = (np.abs((x - self.cx) / self.A) ** self.p + np.abs((y - self.cy) / self.B) ** self.p) ** (1 / self.p)
        ang = np.arctan2(y - self.cy, x - self.cx)
        dist = (d - 1.0) * 52.0 + 5.0 * np.sin(ang * 7 + 1.3) + 3.0 * np.sin(ang * 13 + 0.4)
        dist = np.maximum(dist, 0.0)
        tief = -self.tal
        zz = -tief * (1.0 - np.exp(-dist / 46.0))
        zz = zz + 3.2 * _noise(x, y, self.seed) * np.clip(dist / 8.0, 0, 1) * np.exp(-dist / 120.0)
        zz = zz + 1.6 * np.sin(zz * 0.45) * np.clip(dist / 10.0, 0, 1)            # Schichtung
        zz = np.where(dist <= 0.0, 0.0, np.minimum(zz, -0.2))
        for (vx, vy, vr, vh) in self.vorfels:
            q = np.sqrt((x - vx) ** 2 + (y - vy) ** 2)
            zv = vh - 2.1 * np.clip(q - 0.55 * vr, 0, None) + 2.5 * _noise(x, y, self.seed + 9) * (q > vr * 0.5)
            zv = np.where(q <= 0.55 * vr, vh, zv)
            zz = np.maximum(zz, zv)
        return np.where(zz < self.tal + 0.6, self.tal, zz)


# --- Bausteine -------------------------------------------------------------------------------------------------------

def _lerp(z, z0, z1, r0, r1):
    return r0 + (r1 - r0) * (z - z0) / (z1 - z0)


def haenge(b, cx, cy, z_top, r, h, n=6, rot=0.0):
    """Umgedrehter Turmhelm: Spitze nach unten. Oben mit Deckel, damit man von oben nicht hineinsieht."""
    prof = [(r * 1.12, 0.0), (r, -0.10 * h), (r * 0.76, -0.36 * h), (r * 0.52, -0.60 * h), (r * 0.26, -0.82 * h), (0.0, -h)]
    ctr = (cx, cy, None)
    for k in range(len(prof) - 1):
        ra, za = prof[k]
        rb, zb = prof[k + 1]
        a = ring(cx, cy, ra, z_top + za, n, rot)
        if rb < 1e-6:
            for i in range(n):
                j = (i + 1) % n
                b.face("dach", [a[i], a[j], Vector((cx, cy, z_top + zb))], ctr=ctr)
        else:
            band(b, a, ring(cx, cy, rb, z_top + zb, n, rot), "dach", ctr)
    b.face("stein", ring(cx, cy, r * 1.12, z_top, n, rot), out=UP)
    # kleiner Stein-Kragen am Ansatz
    band(b, ring(cx, cy, r * 1.12, z_top, n, rot), ring(cx, cy, r * 1.12, z_top + 0.9, n, rot), "stein", ctr)


def schaft(b, lr, cx, cy, r0, r1, z0, z1, n=8, rot=math.pi / 8, ab=18.0, fw=1.3, fh=5.5, licht=True):
    """Turmschaft (Kegelstumpf), Gurtgesimse alle ab Meter, versetzte Fensterzeilen."""
    turm(b, cx, cy, r0, z0, z1, n, rot, r1=r1)
    z = z0 + ab
    row = 0
    while z < z1 - 8:
        rz = _lerp(z, z0, z1, r0, r1)
        sims(b, cx, cy, rz, z, n, rot, out=0.5, h=0.7)
        zf = z + ab * 0.5 - fh * 0.5 + 0.4
        if zf + fh < z1 - 6 and licht:
            sides = list(range(row % 2, n, 2))
            fenster_turm(b, cx, cy, _lerp(zf, z0, z1, r0, r1), zf, n, rot, fw, fh, sides=sides, lit_rng=lr)
        z += ab
        row += 1


def sockel(b, cx, cy, r, n=8, rot=math.pi / 8):
    """Wurzel des Turms im Fels: breiter Fuss, der sich zum Schaft verjuengt."""
    turm(b, cx, cy, r * 1.9, -22.0, -2.0, n, rot, r1=r * 1.5)
    turm(b, cx, cy, r * 1.5, -2.0, 14.0, n, rot, r1=r * 1.08)
    sims(b, cx, cy, r * 1.08, 14.0, n, rot, out=0.5, h=0.8)


def helm_oben(b, lr, cx, cy, r, z, spitz, n, rot, fw=1.4, fh=5.5, flare=1.4):
    """Krone, schmaler Laternenaufsatz mit Fenstern, Spitzhelm. Gibt die Spitzenhoehe zurueck."""
    top = krone(b, cx, cy, r, z, n, rot, flare=flare, h=3.4)
    r2 = r * 0.62
    turm(b, cx, cy, r2, top - 0.1, top + 10.0, n, rot)
    fenster_turm(b, cx, cy, r2, top + 2.0, n, rot, fw, fh, sides=range(0, n, 2), lit_rng=lr)
    spitze(b, cx, cy, r2, top + 10.0, spitz, n, rot, eave=1.5)
    return top + 10.0 + spitz


def kopfturm(b, lr, cx, cy, rs, zh, rh, hh, spitz, n=8, rot=math.pi / 8, pend=4, z0=-6.0, ab=18.0):
    """Schlanker Schaft, oben ein Kopf, der deutlich breiter ist (kopflastig), mit Haengekegeln darunter."""
    sockel(b, cx, cy, rs, n, rot)
    schaft(b, lr, cx, cy, rs, rs, z0, zh, n, rot, ab=ab)
    turm(b, cx, cy, rs, zh, zh + 11, n, rot, r1=rh)                         # Auskragung
    sims(b, cx, cy, rs * 1.05, zh + 0.5, n, rot, out=0.5, h=0.7)
    sims(b, cx, cy, rh, zh + 11, n, rot, out=0.7, h=0.9)
    zb = zh + 11.9
    turm(b, cx, cy, rh, zh + 11, zb + hh, n, rot)
    for i in range(3):
        zf = zb + 3.0 + i * 10.5
        if zf + 7.5 < zb + hh - 1:
            fenster_turm(b, cx, cy, rh, zf, n, rot, 1.9, 7.0, sides=list(range(i % 2, n, 2)), lit_rng=lr)
    sims(b, cx, cy, rh, zb + hh * 0.5 + 4, n, rot, out=0.6, h=0.8)
    rp = max(1.7, (rh - rs) * 0.42)
    rc = (rs + rh) / 2 * 0.93
    for k in range(pend):
        ang = rot + 2 * math.pi * (k + 0.5) / pend + 0.2
        haenge(b, cx + rc * math.cos(ang), cy + rc * math.sin(ang), zh + 5.0, rp, rp * 8.0, 6, rot)
    return helm_oben(b, lr, cx, cy, rh, zb + hh, spitz, n, rot)


def trichterturm(b, lr, cx, cy, r0, r1, z1, spitz, n=8, rot=math.pi / 8, z0=-6.0):
    """Verkehrt herum: unten duenn, nach oben breiter."""
    sockel(b, cx, cy, r0 * 1.2, n, rot)
    schaft(b, lr, cx, cy, r0, r1, z0, z1, n, rot, ab=16.0, fw=1.2, fh=5.0)
    for z in (z1 - 14, z1 - 28):
        sims(b, cx, cy, _lerp(z, z0, z1, r0, r1), z, n, rot, out=1.0, h=1.0)
    for k in range(5):
        ang = rot + 2 * math.pi * (k + 0.5) / 5
        rr = r1 * 0.88
        haenge(b, cx + rr * math.cos(ang), cy + rr * math.sin(ang), z1 - 18.0, 2.2, 15.0, 6, rot)
    return helm_oben(b, lr, cx, cy, r1, z1, spitz, n, rot, fw=1.6, fh=6.0, flare=1.8)


def bruecke(b, lr, p, q, rp, rq, z, breite=4.4, dach=False):
    """Steinerne Spitzbogenbruecke zwischen zwei Tuermen auf Hoehe z (Fahrbahnoberkante). rp, rq: Turmradien an der Stelle."""
    p, q = Vector((p[0], p[1], 0)), Vector((q[0], q[1], 0))
    A = (q - p).normalized()
    E = Vector((-A.y, A.x, 0))
    s0 = rp * 0.72
    L = (q - p).length - s0 - rq * 0.72
    P0 = p + A * s0
    O = P0 - E * (breite / 2)
    ang = math.atan2(A.y, A.x)
    sag = max(3.4, 0.17 * L)
    zc = z - 2.0
    zs = zc - sag
    arch = spitzbogen(0.0, L, zs, rfac=1.0, n=8)
    hb = bogenhoehe(L, 1.0)
    arch = [(a, zs + (zz - zs) * (sag / hb)) for a, zz in arch]
    prisma(b, [(0, z), (L, z)] + arch, O, A, E, breite)
    # Haengekegel unter jedem Brueckenkopf
    for tw, sgn, rt in ((p, 1, rp), (q, -1, rq)):
        c = tw + A * (sgn * rt * 0.80)
        haenge(b, c.x, c.y, zs + 1.2, 3.1, 15.0, 6, 0.3)
    if not dach:
        for off in (0.0, breite - 0.7):
            prisma(b, [(0, z), (L, z), (L, z + 1.4), (0, z + 1.4)], O + E * off, A, E, 0.7)
        for s in (L * 0.2, L * 0.5, L * 0.8):
            for sg in (1, -1):
                cc = P0 + A * s + E * (sg * (breite / 2 - 0.35))
                box(b, cc.x - 0.4, cc.x + 0.4, cc.y - 0.4, cc.y + 0.4, z + 1.4, z + 2.3, "licht2", rot=ang, piv=(cc.x, cc.y))
    else:
        w = breite + 0.6
        H = 4.8
        prisma(b, [(-w / 2, z), (w / 2, z), (w / 2, z + H), (-w / 2, z + H)], P0, E, A, L)
        prisma(b, [(-w / 2 - 0.9, z + H - 0.2), (w / 2 + 0.9, z + H - 0.2), (0.0, z + H + 3.2)], P0, E, A, L, mat="dach")
        k = max(2, int(L / 6.5))
        for i in range(k):
            c = P0 + A * ((i + 0.5) * L / k)
            for sg in (1, -1):
                N = E * sg
                fenster(b, c + N * (w / 2) + Vector((0, 0, z + 0.9)), N, 1.0, 3.0, mat="licht" if lr.random() < 0.7 else "glas",
                        rahmen=0.25, sill=False)


# --- Entwurf c -------------------------------------------------------------------------------------------------------

def entwurf_c(b, g, lr):
    se.kulisse(b, g, lr, TOR_X, VORFELS)

    # Halle mit Rosette und Strebebogen (Handschrift aus A), ohne Dornen
    hx0, hx1, hy0, hy1 = -10, 10, 4, 46
    box(b, hx0, hx1, hy0, hy1, -6, 30)
    satteldach(b, hx0, hx1, hy0, hy1, 30, 23, axis="y", ueber=1.6, kamm=True)
    for x, h in ((-5.4, 16.0), (0.0, 20.0), (5.4, 16.0)):
        fenster(b, Vector((x, hy0, 8.0)), N_VORN, 3.0, h, mat="licht", rahmen=0.55)
    rosette(b, Vector((0, hy0, 36.8)), N_VORN, 4.5)
    ys = [9.0, 18.0, 27.0, 36.0, 45.0]
    for sx in (-1, 1):
        for i in range(4):
            ym = (ys[i] + ys[i + 1]) / 2
            fenster(b, Vector((sx * 10.0, ym, 9.0)), Vector((sx, 0, 0)), 2.8, 15.0, mat="licht" if lr.random() < 0.8 else "glas",
                    rahmen=0.5)
        for y in ys:
            px = sx * 17.0
            box(b, px - 1.5, px + 1.5, y - 1.6, y + 1.6, -30, 36)
            sims(b, px, y, 2.1, 20, 4, math.pi / 4, out=0.4, h=0.7)
            spitze(b, px, y, 1.7, 36, 11, 4, math.pi / 4, eave=0.5, rib=False)
            prof = [(0, 33.0), (5.5, 29.2), (5.5, 26.0), (4.1, 27.0), (2.8, 28.6), (1.4, 30.5), (0, 31.9)]
            prisma(b, prof, (sx * 10.0, y - 0.6, 0), (sx, 0, 0), (0, 1, 0), 1.2)
            prof2 = [(0, 21.0), (5.5, 17.4), (5.5, 14.4), (4.1, 15.3), (2.8, 16.8), (1.4, 18.6), (0, 19.9)]
            prisma(b, prof2, (sx * 10.0, y - 0.6, 0), (sx, 0, 0), (0, 1, 0), 1.2)
    # Wohnbauten
    box(b, -32, -16, -14, 4, -6, 19)
    satteldach(b, -32, -16, -14, 4, 19, 12, axis="x")
    for x in (-27, -21):
        fenster(b, Vector((x, -14, 8)), N_VORN, 1.6, 6.0, mat="licht" if lr.random() < 0.6 else "glas")
    box(b, 16, 30, -12, 6, -6, 21)
    satteldach(b, 16, 30, -12, 6, 21, 10, axis="y")
    for x in (20, 26):
        fenster(b, Vector((x, -12, 9)), N_VORN, 1.6, 6.0, mat="licht" if lr.random() < 0.6 else "glas")

    # Fassadentuerme: schlank, bis in die Hoehe
    fa = {}
    for sx in (-1, 1):
        cx, cy = sx * 12.4, 3.0
        sockel(b, cx, cy, 3.4, 6, math.pi / 6)
        schaft(b, lr, cx, cy, 3.4, 3.0, -6, 82, 6, math.pi / 6, ab=16.0, fw=1.0, fh=5.0)
        spitze(b, cx, cy, 3.0, 82, 30, 6, math.pi / 6, eave=0.9)
        fa[sx] = (cx, cy)

    # Hohe Tuerme (x, y, Radius) -- Hoehen siehe Aufrufe
    N1 = (-40.0, 26.0)
    N2 = (-20.0, 34.0)
    N6 = (6.0, 40.0)
    N3 = (34.0, 36.0)
    N4 = (50.0, 4.0)
    N5 = (-58.0, 10.0)
    kopfturm(b, lr, N1[0], N1[1], 5.2, 128, 10.5, 28, 46, pend=4)                       # Kopf bei 128..168, Spitze ~ 218
    schaft(b, lr, N2[0], N2[1], 4.6, 3.6, -6, 160, 8, math.pi / 8, ab=18.0)
    sockel(b, N2[0], N2[1], 4.6)
    helm_oben(b, lr, N2[0], N2[1], 3.6, 160, 40, 8, math.pi / 8)                        # Spitze ~ 214
    kopfturm(b, lr, N6[0], N6[1], 4.4, 100, 8.6, 20, 36, n=8, pend=4)                   # Spitze ~ 175
    kopfturm(b, lr, N3[0], N3[1], 8.5, 70, 14.0, 34, 42, n=12, rot=math.pi / 12, pend=6, ab=20.0)   # Mondturm
    trichterturm(b, lr, N4[0], N4[1], 2.7, 9.6, 150, 40)                                # Spitze ~ 205
    schaft(b, lr, N5[0], N5[1], 4.4, 3.8, -6, 96, 8, math.pi / 8, ab=16.0)
    sockel(b, N5[0], N5[1], 4.4)
    helm_oben(b, lr, N5[0], N5[1], 3.8, 96, 32, 8, math.pi / 8)

    # Uhrfenster am Mondturm (Seite zum Betrachter, Nennradius des Kopfes)
    rosette(b, Vector((N3[0], N3[1] - 14.0 * math.cos(math.pi / 12) - 0.02, 100.0)), N_VORN, 2.6)

    # Bruecken in verschiedenen Hoehen (z = Fahrbahn), teils ueberdacht
    bruecke(b, lr, N1, N2, 5.2, 4.0, 88.0, dach=True)
    bruecke(b, lr, N2, N6, 3.8, 4.4, 140.0)
    bruecke(b, lr, N6, N3, 4.4, 8.5, 62.0, dach=True)
    bruecke(b, lr, N3, N4, 8.5, 5.5, 52.0)
    bruecke(b, lr, N5, N1, 4.2, 5.2, 70.0, dach=True)
    bruecke(b, lr, fa[-1], N2, 3.2, 4.4, 58.0)
    bruecke(b, lr, fa[1], N6, 3.1, 4.4, 46.0, dach=True)
    bruecke(b, lr, N2, N6, 3.7, 4.4, 118.0, dach=True)
    # Ruine rechts, hoeher
    se.ruine(b, 64.0, 24.0, 7.0, 7, 64, lr)
