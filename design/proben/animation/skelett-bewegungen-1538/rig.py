"""Gerippe des Armbrust-Skeletts fuer die Bewegungsprobe #1538: Knochen, Drehpunkte, Haltung -> Matrizen.

Koordinaten wie im Spiel: y oben, die Figur blickt nach +z, -x ist ihre rechte Seite. Alle Matrizen 4 x 4 mit
Spaltenvektoren (p' = M p); sie bilden Ecken der Modelldatei (crossbow_skeleton_rest.glb) auf den Figurenraum ab.
Die Knochennamen sind die aus der Todes-Probe #1264 (und damit die fuer #1537); dazu "bolzen" und "sehne_mitte".
Braucht numpy (Python von Blender).
"""
import json
import struct

import numpy as np


def lade_glb(pfad):
    """Liste (Name, Ecken, Indizes) je Knoten mit Netz, Reihenfolge wie in der Datei."""
    daten = open(pfad, "rb").read()
    jl = struct.unpack("<I", daten[12:16])[0]
    j = json.loads(daten[20:20 + jl])
    puffer = daten[20 + jl + 8:]

    def zugriff(i):
        a = j["accessors"][i]
        bv = j["bufferViews"][a["bufferView"]]
        start = bv.get("byteOffset", 0) + a.get("byteOffset", 0)
        n = {"SCALAR": 1, "VEC2": 2, "VEC3": 3}[a["type"]]
        typ = {5126: np.float32, 5123: np.uint16, 5125: np.uint32, 5121: np.uint8}[a["componentType"]]
        breite = bv.get("byteStride", n * np.dtype(typ).itemsize)
        return np.array([np.frombuffer(puffer, typ, n, start + k * breite) for k in range(a["count"])])

    teile = []
    for knoten in j["nodes"]:
        if "mesh" not in knoten:
            continue
        p = j["meshes"][knoten["mesh"]]["primitives"][0]
        t = np.array(knoten.get("translation", [0, 0, 0]), float)
        teile.append((knoten["name"], zugriff(p["attributes"]["POSITION"]).astype(float) + t,
                      zugriff(p["indices"]).astype(int).reshape(-1)))
    return teile


def inseln(ecken, indizes):
    """Zusammenhaengende Stuecke eines Netzes, sortiert von oben nach unten (Nummern wie in der Todes-Probe)."""
    schluessel = {}
    w = [schluessel.setdefault(tuple(np.round(p / 1e-4).astype(int)), len(schluessel)) for p in ecken]
    vater = list(range(len(schluessel)))

    def wurzel(a):
        while vater[a] != a:
            vater[a] = vater[vater[a]]
            a = vater[a]
        return a

    for t in range(0, len(indizes), 3):
        a, b, c = (w[i] for i in indizes[t:t + 3])
        vater[wurzel(a)] = wurzel(b)
        vater[wurzel(c)] = wurzel(b)
    gruppen = {}
    for t in range(0, len(indizes), 3):
        gruppen.setdefault(wurzel(w[indizes[t]]), []).append(t // 3)

    def ordnung(tris):
        p = ecken[[indizes[3 * t + k] for t in tris for k in range(3)]]
        return (-p[:, 1].max(), p[:, 0].min())

    return sorted(gruppen.values(), key=ordnung)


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
    ("armbrust", [("armbrust", [0, 1, 2, 3, 6, 7, 8, 9, 10, 11])]),
    ("koecher", [("ausruestung", [0, 1, 2, 5])]),
    ("schulterstueck", [("ausruestung", [4])]),
    ("schurz", [("stoff", [0])]),
    ("lappen_r", [("stoff", [1])]),
    ("lappen_l", [("stoff", [2])]),
    ("bolzen", [("armbrust", [4, 5])]),
    ("sehne_mitte", []),
]
NAMEN = [n for n, _ in KNOCHEN]
NR = {n: i for i, n in enumerate(NAMEN)}

# ---- Ruhe-Gelenke (Modellskript crossbow_skeleton.py, POSE["rest"]) ---------------------------------------------------
BUTT0 = np.array([0.055, 1.40, 0.03])                 # Ursprung der Armbrust (Kolbenende) in Ruhe
P_BECKEN = np.array([0.0, 0.99, -0.01])
P_BRUST = np.array([0.0, 1.06, -0.045])
P_KOPF = np.array([0.0, 1.66, 0.035])
P_KIEFER = np.array([0.0, 1.70, 0.07])
SCHULTER = {"l": np.array([0.21, 1.50, 0.03]), "r": np.array([-0.21, 1.50, 0.03])}
HANDGELENK = {"l": BUTT0 + (0.036, -0.108, 0.112), "r": BUTT0 + (-0.066, -0.095, 0.50 - 0.078)}   # l Abzugshand, r vorn
ARMPOL = {"l": np.array([1.0, -0.7, -0.3]), "r": np.array([-0.7, -0.8, -0.1])}
ARM = 0.28
HUEFTE = {"l": np.array([0.072, 0.955, 0.0]), "r": np.array([-0.072, 0.955, 0.0])}
KNIE = {"l": np.array([0.11, 0.51, 0.10]), "r": np.array([-0.11, 0.51, 0.02])}
KNOECHEL = {"l": np.array([0.11, 0.09, 0.10]), "r": np.array([-0.11, 0.09, -0.06])}
SEHNE_HUB = 0.18                                      # so weit zieht die Sehne von gerade bis zur Nuss
BOLZEN_SPITZE = 1.02                                  # z (lokal der Armbrust) der Bolzenspitze
BOLZEN_HINTEN = 0.54                                  # hinteres Ende des Bolzens im Ruhemodell


# ---- Drehungen --------------------------------------------------------------------------------------------------------
def rx(g):
    c, s = np.cos(np.radians(g)), np.sin(np.radians(g))
    return np.array([[1, 0, 0], [0, c, -s], [0, s, c]])


def ry(g):
    c, s = np.cos(np.radians(g)), np.sin(np.radians(g))
    return np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]])


def rz(g):
    c, s = np.cos(np.radians(g)), np.sin(np.radians(g))
    return np.array([[c, -s, 0], [s, c, 0], [0, 0, 1]])


def rot(p, y, r):
    """Gier um y, dann Nick (+ = vorgebeugt), dann Roll."""
    return ry(y) @ rx(p) @ rz(r)


def m4(R=None, t=(0, 0, 0)):
    m = np.eye(4)
    if R is not None:
        m[:3, :3] = R
    m[:3, 3] = t
    return m


def um(punkt, R, versatz=(0, 0, 0)):
    """Drehung R um punkt, danach verschieben."""
    return m4(R, punkt - R @ punkt + np.asarray(versatz, float))


def anw(m, p):
    return m[:3, :3] @ p + m[:3, 3]


def q_von(R):
    t = np.trace(R)
    if t > 0:
        s = np.sqrt(t + 1) * 2
        q = np.array([(R[2, 1] - R[1, 2]) / s, (R[0, 2] - R[2, 0]) / s, (R[1, 0] - R[0, 1]) / s, s / 4])
    else:
        i = int(np.argmax(np.diag(R)))
        j, k = (i + 1) % 3, (i + 2) % 3
        s = np.sqrt(1 + R[i, i] - R[j, j] - R[k, k]) * 2
        q = np.zeros(4)
        q[i] = s / 4
        q[j] = (R[j, i] + R[i, j]) / s
        q[k] = (R[k, i] + R[i, k]) / s
        q[3] = (R[k, j] - R[j, k]) / s
    return q / np.linalg.norm(q)


def matrix(q):
    x, y, z, w = q
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                     [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                     [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])


def misch_rot(a, b, t):
    qa, qb = q_von(a), q_von(b)
    d = float(qa @ qb)
    if d < 0:
        qb, d = -qb, -d
    if d > 0.9995:
        q = qa + (qb - qa) * t
    else:
        w = np.arccos(d)
        q = (np.sin((1 - t) * w) * qa + np.sin(t * w) * qb) / np.sin(w)
    return matrix(q / np.linalg.norm(q))


def ik(a, b, pol, l1, l2):
    """Gelenkpunkt zwischen a und b (Laengen l1, l2), gebeugt zu pol. Liefert (Gelenk, Ende, Ueberstreckung in m)."""
    d = b - a
    weit = np.linalg.norm(d)
    u = d / weit
    ueber = max(0.0, weit - (l1 + l2) * 0.999)
    weit = min(max(weit, abs(l1 - l2) + 1e-3), (l1 + l2) * 0.999)
    x = (l1 * l1 - l2 * l2 + weit * weit) / (2 * weit)
    h = np.sqrt(max(l1 * l1 - x * x, 0.0))
    pv = pol - u * (pol @ u)
    pv /= np.linalg.norm(pv)
    return a + u * x + pv * h, a + u * weit, ueber


def rahmen(richtung, pol):
    x = richtung / np.linalg.norm(richtung)
    y = pol - x * (pol @ x)
    y /= np.linalg.norm(y)
    return np.column_stack([x, y, np.cross(x, y)])


def knochen(a0, b0, pol0, a1, b1, pol1):
    """Starre Abbildung eines Glieds a0-b0 auf a1-b1; die Beuge-Seite pol legt die Drehung um die Achse fest."""
    R = rahmen(b1 - a1, pol1) @ rahmen(b0 - a0, pol0).T
    return m4(R, a1 - R @ a0)


# ---- Haltung ----------------------------------------------------------------------------------------------------------
def v(*werte):
    return np.array(werte, float)


def ruhe_haltung():
    """Die Ruhehaltung des Modells; alle Matrizen werden damit zur Einheit."""
    return dict(
        huefte=v(0, 0, 0), hrot=v(0, 0, 0),            # Becken: Versatz (m), Nick/Gier/Roll (Grad)
        crot=v(0, 0, 0),                               # Brust gegen Becken
        kopf=v(0, 0, 0), kiefer=v(0),
        xb=BUTT0.copy(), xbrot=v(0, 0, 0),             # Armbrust: Kolbenende, Hebung/Gier/Roll
        xbbrust=v(1),                                  # 1: Armbrust geht mit der Brust, 0: steht im Figurenraum
        ofs_l=v(0, 0, 0), ofs_r=v(0, 0, 0),            # Hand auf der Armbrust verschoben (Armbrust-Achsen)
        frei_l=v(0), frei_r=v(0),                      # 1: Hand los von der Armbrust, Ziel ziel_*/zrot_*
        ziel_l=HANDGELENK["l"].copy(), ziel_r=HANDGELENK["r"].copy(), zrot_l=v(0, 0, 0), zrot_r=v(0, 0, 0),
        pol_l=ARMPOL["l"].copy(), pol_r=ARMPOL["r"].copy(),
        zug=v(0),                                      # Sehne 0 gerade .. 1 an der Nuss
    )


def mische(a, b, u):
    return {k: a[k] + (b[k] - a[k]) * u for k in a}


def haltung(**werte):
    h = ruhe_haltung()
    for k, w in werte.items():
        h[k] = np.array(w, float).reshape(h[k].shape)
    return h


class Gerippe:
    def __init__(self, repo):
        import os
        self.teile = {n: (e, i) for n, e, i in lade_glb(os.path.join(repo, "assets", "models", "crossbow_skeleton_rest.glb"))}
        self.zuordnung = {n: np.full(len(e), -1) for n, (e, i) in self.teile.items()}
        self.inseln_je = {n: [] for n in NAMEN}        # je Knochen: (Teil, Dreiecke) je Insel
        alle = {n: inseln(e, i) for n, (e, i) in self.teile.items()}
        for nummer, (name, liste) in enumerate(KNOCHEN):
            for teil, stuecke in liste:
                e, i = self.teile[teil]
                for s in stuecke:
                    tris = np.array([i[3 * t:3 * t + 3] for t in alle[teil][s]])
                    self.zuordnung[teil][tris.ravel()] = nummer
                    self.inseln_je[name].append((teil, tris))
        # Sehne: die Ecken am mittleren Ring wandern (sehne_mitte), die an den Spitzen haengen an der Armbrust.
        e, i = self.teile["sehne"]
        mitte = np.abs(e[:, 0] - BUTT0[0]) < 0.08
        self.zuordnung["sehne"] = np.where(mitte, NR["sehne_mitte"], NR["armbrust"])
        for n, z in self.zuordnung.items():
            assert (z >= 0).all(), f"Ecken ohne Knochen in {n}"
        # Ellbogen der Ruhe wie im Modellskript
        self.ellbogen = {s: ik(SCHULTER[s], HANDGELENK[s], ARMPOL[s], ARM, ARM)[0] for s in "lr"}
        self.handende = {s: ik(SCHULTER[s], HANDGELENK[s], ARMPOL[s], ARM, ARM)[1] for s in "lr"}
        self.ober = {s: np.linalg.norm(KNIE[s] - HUEFTE[s]) for s in "lr"}
        self.unter = {s: np.linalg.norm(KNOECHEL[s] - KNIE[s]) for s in "lr"}
        self.beinpol = {s: ik(HUEFTE[s], KNOECHEL[s], KNIE[s] - (HUEFTE[s] + KNOECHEL[s]) / 2, self.ober[s], self.unter[s])[0]
                        for s in "lr"}

    def stelle(self, h, fuesse):
        """Matrizen je Knochen im Figurenraum. fuesse: {"l": (Knoechel im Figurenraum, Gier, Nick), "r": ...}."""
        M = [np.eye(4) for _ in NAMEN]
        info = {}
        becken = um(P_BECKEN, rot(*h["hrot"]), h["huefte"])
        brust = becken @ um(P_BRUST, rot(*h["crot"]))
        kopf = brust @ um(P_KOPF, rot(*h["kopf"]))
        M[NR["becken"]] = becken
        M[NR["brust"]] = M[NR["koecher"]] = M[NR["schulterstueck"]] = brust
        M[NR["schaedel"]] = kopf
        M[NR["kiefer"]] = kopf @ um(P_KIEFER, rx(h["kiefer"][0]))

        # Armbrust
        p, y, r = h["xbrot"]
        R = ry(y) @ rx(-p) @ rz(r)
        butt = h["xb"]
        w = float(h["xbbrust"][0])
        if w > 0:
            butt = butt + (anw(brust, butt) - butt) * w
            R = misch_rot(R, brust[:3, :3] @ R, w)
        welt = m4(R, butt)                             # lokal der Armbrust -> Figur
        xb = welt @ m4(t=-BUTT0)
        M[NR["armbrust"]] = xb
        info["armbrust"] = welt
        M[NR["sehne_mitte"]] = welt @ m4(t=(0, 0, -SEHNE_HUB * float(h["zug"][0]))) @ m4(t=-BUTT0)

        # Arme
        for s in "lr":
            hand = welt @ m4(t=h["ofs_" + s]) @ m4(t=-BUTT0)
            f = float(h["frei_" + s][0])
            if f > 0:
                Rf = rot(*h["zrot_" + s])
                frei = m4(Rf, h["ziel_" + s] - Rf @ HANDGELENK[s])
                wrist = anw(hand, HANDGELENK[s]) * (1 - f) + anw(frei, HANDGELENK[s]) * f
                # Bogen nach aussen und vorn: ginge die Hand dicht an der Schulter vorbei, klappte der Ellbogen um
                bogen = np.sin(np.pi * min(f, 1.0))
                wrist = wrist + brust[:3, :3] @ (v(0.13 if s == "l" else -0.13, -0.02, 0.17) * bogen)
                Rm = misch_rot(hand[:3, :3], frei[:3, :3], f)
                hand = m4(Rm, wrist - Rm @ HANDGELENK[s])
            wrist = anw(hand, HANDGELENK[s])
            schulter = anw(brust, SCHULTER[s])
            pol = brust[:3, :3] @ h["pol_" + s]
            ell, ende, ueber = ik(schulter, wrist, pol, ARM, ARM)
            info["ueber_" + s] = ueber
            if ueber > 0:                              # die Hand bleibt am Unterarm
                hand = m4(t=ende - wrist) @ hand
            M[NR["oberarm_" + s]] = knochen(SCHULTER[s], self.ellbogen[s], ARMPOL[s], schulter, ell, pol)
            M[NR["unterarm_" + s]] = knochen(self.ellbogen[s], self.handende[s], ARMPOL[s], ell, ende, pol)
            M[NR["hand_" + s]] = hand

        # Beine
        for s in "lr":
            huefte = anw(becken, HUEFTE[s])
            ziel, gier, nick = fuesse[s]
            pol0 = self.beinpol[s] - (HUEFTE[s] + KNOECHEL[s]) / 2
            # Knie nach vorn (in Ruhe genau das Modell). Ein liegengebliebener Fuss darf beim Umdrehen weit
            # verdreht sein - das Knie folgt ihm nur begrenzt, sonst klappt es nach hinten um.
            vor = ry(26 * np.sin(np.radians(gier)) + h["hrot"][1] * 0.5) @ pol0
            knie, ende, ueber = ik(huefte, ziel, vor, self.ober[s], self.unter[s])
            info["bein_ueber_" + s] = ueber
            M[NR["oberschenkel_" + s]] = knochen(HUEFTE[s], KNIE[s], pol0, huefte, knie, vor)
            M[NR["schienbein_" + s]] = knochen(KNIE[s], KNOECHEL[s], pol0, knie, ende, vor)
            Rf = ry(gier) @ rx(nick)
            M[NR["fuss_" + s]] = m4(Rf, ende - Rf @ KNOECHEL[s])
        return M, info
