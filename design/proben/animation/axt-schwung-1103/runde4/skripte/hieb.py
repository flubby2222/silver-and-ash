"""Runde 4 zu #1103: der Hieb der Axt, von der Bewegung her beschrieben (Gegenstück zu AxeStrikeProbe in AxeSwingProbe.cs).

Eine Haltung sagt, wo die Faust ist, wohin der Stiel zeigt und woher der Arm kommt (Kameraraum des Spiels in Metern,
x rechts, y oben, z vorn, vor dem Schrumpfen):
  x y z       Faust (Fuß der Axtdatei auf dem Stiel)
  nick        Kippen des Stiels in der Schlagebene: 0 aufrecht, 90 nach vorn, negativ zurück über die Schulter
  neig        Neigung der Schlagebene im Bild: positiv = oben nach rechts
  gier        Drehung der Schlagebene um die Hochachse: positiv = vorn nach rechts
  drall       Drehung um den Stiel: 0 = Schneide führt genau in der Schlagebene, positiv = Schneide nach rechts
  ex ey ez    Punkt, auf den der Ärmel vom Handgelenk aus zeigt (Ellbogen)
  k           Maßstab ums Auge: ändert das Bild nicht, nur die Reichweite und was vor wem liegt
"""
import json
import os
import subprocess
import sys

import numpy as np

sys.dont_write_bytecode = True
HIER = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HIER, "..", "..", "runde3", "skripte"))
from haltung import *  # noqa: E402,F401,F403

FELDER = ["x", "y", "z", "nick", "neig", "gier", "drall", "ex", "ey", "ez", "k", "roll"]
ORT = np.array([f in ("x", "y", "z", "ex", "ey", "ez", "k") for f in FELDER])
TICKS = 33.6
KNICK = (25.0, 50.0)  # Handgelenk: bis hierhin frei, dann weicher Anschlag (Grad)
A0 = FAUST_IM_AERMEL @ R                       # Axt in der abgenommenen Ruhe (#1064, "Ja, passt"), Datei -> Kamera
G0 = A0[3, :3].copy()


def _einheit(v):
    return v / np.linalg.norm(v)


H0 = _einheit(A0[2, :3])
E0 = E @ A0[:3, :3]
E0 = _einheit(E0 - H0 * (E0 @ H0))


def achsen(nick, neig, gier, drall):
    """Stiel- und Schneidenrichtung im Kameraraum."""
    m = dreh_y(drall) @ dreh_x(nick) @ dreh_z(-neig) @ dreh_y(gier)
    return m[1, :3], m[2, :3], m[:3, :3]


# Zerlegung der Ruhe: neig aus 0, dann nick, gier, drall.
def ruhe_winkel():
    from itertools import product
    best = None
    for nick, gier, drall in product(np.arange(0, 40, 5.0), [0.0], np.arange(-60, 61, 5.0)):
        p = np.array([nick, 0.0, gier, drall])
        best = min([best, (fehl(p), tuple(p))]) if best else (fehl(p), tuple(p))
    p = np.array(best[1])
    s = 4.0
    while s > 1e-7:
        for i in (0, 1, 3):
            for v in (-s, s):
                q = p.copy()
                q[i] += v
                if fehl(q) < fehl(p):
                    p = q
                    break
            else:
                continue
            break
        else:
            s /= 2
    return p


def fehl(p):
    h, e, _ = achsen(*p)
    return float(np.sum((h - H0) ** 2) + np.sum((e - E0) ** 2))


RW = ruhe_winkel()
B0 = achsen(*RW)[2]
JOINT = np.array([[0.0, 0.0, -0.015], [0.0, 0.0, -1.015]])
_j = wende(JOINT, R)
ARM0 = _j[1] - _j[0]
RUHE = np.array([*G0, *RW, *(_j[0] + 0.30 * ARM0), 1.0, 0.0])


def drehung(a, b, grenze):
    """Kürzeste Drehung von a nach b (Zeilenvektoren), weich begrenzt."""
    a, b = _einheit(a), _einheit(b)
    n = np.cross(a, b)
    s = np.linalg.norm(n)
    if s < 1e-9:
        return np.eye(3)
    w = np.arctan2(s, a @ b)
    frei, ende = np.radians(grenze)
    if w > frei:
        w = frei + (ende - frei) * np.tanh((w - frei) / (ende - frei))
    n = n / s
    K = np.array([[0, -n[2], n[1]], [n[2], 0, -n[0]], [-n[1], n[0], 0]])
    return (np.cos(w) * np.eye(3) + np.sin(w) * K + (1 - np.cos(w)) * np.outer(n, n)).T


def mat(rot, um):
    m = np.eye(4)
    m[:3, :3] = rot
    return verschiebe(*(-um)) @ m @ verschiebe(*um)


def einheit(key):
    """(Einheit Ärmel+Faust+Axt, Ärmel mit geknicktem Handgelenk, Unterarm), alles Datei -> Kamera ohne Schrumpfen."""
    x, y, z, nick, neig, gier, drall, ex, ey, ez, k, roll = key
    b = achsen(nick, neig, gier, drall)[2]
    rot = np.eye(4)
    rot[:3, :3] = B0.T @ b
    U = R @ verschiebe(*(-G0)) @ rot @ verschiebe(x, y, z)
    j = wende(JOINT, U)
    # Der Ärmel ist im Modell hinter der Stulpe um 66 Grad gebogen; roll dreht ihn um die Stulpenachse (Datei-z).
    c, sn = np.cos(np.radians(roll)), np.sin(np.radians(roll))
    Z = np.array([[c, sn, 0, 0], [-sn, c, 0, 0], [0, 0, 1, 0], [0, 0, 0, 1]])
    S = Z @ U @ mat(drehung(j[1] - j[0], np.array([ex, ey, ez]) - j[0], KNICK), j[0])
    # Der lange Oberteil des Ärmels: von der Stulpe weiter zur Schulter, höchstens so weit gebogen wie im Spiel.
    p = wende(PIV[None], S)[0]
    d = wende((PIV + FDIR)[None], S)[0] - p
    F = S @ mat(drehung(d, SCHULTER - p, ARM_BIEGUNG), p)
    s = skaliere(k)
    return U @ s, S @ s, F @ s


SCHULTER = np.array([-0.40, -0.65, -0.20])
ARM_BIEGUNG = (10.0, 25.0)


def netze4(key):
    U, S, F = einheit(key)
    return wende(verts, U @ M), wende(cv, S @ M), wende(fore[0], F @ M)


VERLAUF = {
    "linear": lambda u: u,
    "aus": lambda u: 1 - (1 - u) ** 2,
    "aus3": lambda u: 1 - (1 - u) ** 3,
    "weich": lambda u: u * u * (3 - 2 * u),
}


def verlauf(name, u):
    u = min(max(u, 0.0), 1.0)
    return VERLAUF[name](u) if name in VERLAUF else u ** float(name)


def lies(pfad):
    d = json.load(open(pfad, encoding="utf-8"))
    aus = {}
    for name, v in d.items():
        def key(w, basis=RUHE):
            return np.array([w.get(f, basis[i]) for i, f in enumerate(FELDER)], float)
        w = {"halten": key(v["halten"])}
        for art in ("schnell", "geladen"):
            w[art] = [(s["bis"], s.get("ort", "weich"), s.get("winkel", s.get("ort", "weich")), key(s)) for s in v[art]]
        aus[name] = w
    return aus


def lerp(a, b, t):
    return a + (b - a) * t


def bahn(v, tick, start, geladen):
    """Haltung bei diesem Tick; `start` = Haltung beim Loslassen, `geladen` 0..1 mischt die beiden Schlagfolgen."""
    ruhe = RUHE
    if tick >= TICKS:
        return ruhe
    vor = start
    t0 = 0.0
    n = len(v["schnell"])
    for i in range(n + 1):
        if i == n:
            bis, eo, ew, ziel = TICKS, "weich", "weich", ruhe
        else:
            bis, eo, ew, a = v["schnell"][i]
            ziel = lerp(a, v["geladen"][i][3], geladen)
        if tick < bis:
            u = (tick - t0) / (bis - t0)
            return np.where(ORT, lerp(vor, ziel, verlauf(eo, u)), lerp(vor, ziel, verlauf(ew, u)))
        vor, t0 = ziel, bis
    return ruhe


# --- Vorschau -------------------------------------------------------------------------------------------------------
def farben():
    def grund(v, f, f0):
        return np.tile(np.array(f0, float), (len(f), 1))
    a = grund(verts, ax[1], (62, 58, 56))
    c = ax[0][ax[1]].mean(1)
    stiel = np.hypot(c[:, 0], c[:, 1]) < 0.021
    a[stiel] = (120, 62, 36)
    a[kf] = (88, 104, 134)
    a[kf & (c @ E > 0.095)] = (205, 210, 212)
    a[kf & stiel] = (120, 62, 36)
    teile = [a, grund(cv, cuff[1], (178, 172, 152)), grund(None, fore[1], (52, 62, 104))]
    pf = [(150, 150, 152), (120, 120, 124), (120, 74, 42), (150, 130, 90), (104, 92, 88), (178, 172, 152)]
    for i, (v, f) in enumerate(pm):
        teile.append(grund(v, f, pf[min(i, 5)]))
    return np.vstack(teile)


FARBE = farben()
LICHT = _einheit(np.array([-0.3, 0.8, -0.5]))


def vorschau(key, stufe=2, geist=True):
    axe, cu, fo = netze4(key)
    netze_ = [(axe, ax[1]), (cu, cuff[1]), (fo, fore[1])] + pm
    n, liste, hell = 1, [], []
    for v, f in netze_:
        liste.append((v, f, np.arange(n, n + len(f))))
        t = v[f]
        nn = np.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0])
        nn /= np.maximum(np.linalg.norm(nn, axis=1), 1e-12)[:, None]
        nn *= np.where(np.einsum("ij,ij->i", nn, t.mean(1)) > 0, -1, 1)[:, None]
        hell.append(0.62 + 0.45 * (nn @ LICHT))
        n += len(f)
    b = raster(liste, stufe)
    h, w = b.shape
    bild_ = np.zeros((h, w, 3))
    bild_[:] = (48, 40, 46)
    if geist:
        yy, xx = np.mgrid[0:h, 0:w] * stufe
        bild_[((xx - 430) / 22) ** 2 + ((yy - 262) / 30) ** 2 < 1] = (120, 130, 96)
        bild_[((xx - 430) / 48) ** 2 + ((yy - 318) / 34) ** 2 < 1] = (98, 108, 78)
        for sx in (-1, 1):
            bild_[(np.abs(xx - 430 - sx * (62 + (yy - 300) * 0.06)) < 8) & (yy > 296) & (yy < 425)] = (98, 108, 78)
    m = b > 0
    bild_[m] = np.clip(FARBE[b[m] - 1] * np.concatenate(hell)[b[m] - 1][:, None], 0, 255)
    bild_[462 // stufe:472 // stufe, 250 // stufe:604 // stufe] = (190, 190, 190)
    return bild_.astype(np.uint8)


def schreibe(pfad, img):
    h, w, _ = img.shape
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{w}x{h}", "-i", "-", pfad],
                   input=img.tobytes(), check=True)


def blatt(pfad, v, ticks, geladen, spalten=6, stufe=2):
    start = v["halten"] if geladen else RUHE
    bilder = []
    for t in ticks:
        im = vorschau(bahn(v, t, start, geladen), stufe)
        im[:, :2] = 255
        im[:2] = 255
        bilder.append(im)
    while len(bilder) % spalten:
        bilder.append(np.zeros_like(bilder[0]))
    schreibe(pfad, np.vstack([np.hstack(bilder[i:i + spalten]) for i in range(0, len(bilder), spalten)]))


def muendung(S):
    """Blick in die Mündung der Stulpe: unter 0 sieht man hinein (Grad), dazu ihr Ort im Bild."""
    q = wende(np.array([[0.0, 0, 0], [0, 0, 1.0]]), S)
    n = _einheit(q[1] - q[0])
    return float(np.degrees(np.arcsin(n @ _einheit(q[0])))), projiziere(q[:1])[0]


def knick4(key):
    U, S, _ = einheit(key)
    a, b = wende(JOINT, U), wende(JOINT, S)
    return float(np.degrees(np.arccos(np.clip(_einheit(a[1] - a[0]) @ _einheit(b[1] - b[0]), -1, 1))))


def werte4(key):
    axe, cu, fo = netze4(key)
    p = projiziere(axe[kopf])
    f = projiziere(wende(np.zeros((1, 3)), FAUST_IM_AERMEL @ einheit(key)[0] @ M))[0]
    ende = wende(ENDE[None], einheit(key)[2] @ M)
    return dict(kopf=p.mean(0).round().astype(int).tolist(), lo=p.min(0).round().astype(int).tolist(),
                hi=p.max(0).round().astype(int).tolist(), faust=f.round().astype(int).tolist(),
                reich=max(np.linalg.norm(axe, axis=1).max(), np.linalg.norm(cu, axis=1).max()),
                nah=min(axe[:, 2].min(), cu[:, 2].min()), ende=bool(im_bild(ende)[0]),
                mund=muendung(einheit(key)[1]), knick=knick4(key),
                stoss=durchstiche([(axe, ax[1]), (cu, cuff[1]), (fo, fore[1])], pm))


if __name__ == "__main__":
    alle = lies(sys.argv[1])
    ziel = sys.argv[2]
    os.makedirs(ziel, exist_ok=True)
    print("RUHE", dict(zip(FELDER, RUHE.round(4).tolist())), "Rest", fehl(RW))
    for name in (sys.argv[3].split(",") if len(sys.argv) > 3 else alle):
        v = alle[name]
        for art, g in (("schnell", 0.0), ("geladen", 1.0)):
            if len(sys.argv) > 4 and art not in sys.argv[4]:
                continue
            blatt(os.path.join(ziel, f"{name}-{art}.png"), v, [1, 2, 4, 5, 6, 7, 8, 8.4, 9, 10, 12, 15, 17, 19, 21, 23, 26, 30], g)
            start = v["halten"] if g else RUHE
            for t in [*range(0, 9), 8.4, *range(9, 34)]:
                w = werte4(bahn(v, t, start, g))
                print(f"{name} {art} {t:4} kopf {w['kopf']} {w['lo']}..{w['hi']} faust {w['faust']} reich {w['reich']:.3f} "
                      f"nah {w['nah']:.3f} mund {w['mund'][0]:.0f}@{w['mund'][1].round().astype(int).tolist()} "
                      f"knick {w['knick']:.0f} stoss {w['stoss']}{' ENDE' if w['ende'] else ''}")
