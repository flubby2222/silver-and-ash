"""Backt die Erholung des Ghuls nach dem Hieb (Probestueck #1026 Runde 2, abgenommen am 2026-12-23) zu einer Tabelle fuer das Spiel.

Aufruf (Blender-Python, es bringt numpy mit; kein Fenster, kein Ton):
  "D:\\Program Files\\Blender Foundation\\Blender 5.3\\5.3\\python\\bin\\python.exe" tools/animation/ghul_erholung_tabelle.py ^
      --ghul assets/models/ghoul.glb --stark assets/models/ghoul_strong.glb --aus src/SilverAndAsh.Core/Presentation/GhoulRecoverTable.cs

Die Rechnung ist die aus `design/proben/animation/ausholposen-1026/runde2/ghul.py` (Branch chore/ausholposen-r2-1026), unveraendert:
Haende und Zehen stehen, solange sie tragen, fest in der Welt (2- bzw. 3-Gelenk-Rechnung je Tick). Rumpf, Kopf, Kiefer und die Figur
sind fuer beide Modelle gleich; Arme und Beine haengen an den Ecken des Modells. Das Spiel rechnet keine IK, es liest die 37 Zeilen
(Erholungstick 0..35 und 36 = Ruhe). Nach jeder Aenderung der Ghul-Modelle neu laufen lassen.
"""
import argparse
import json
import math
import struct

import numpy as np

TEILE = [("torso", None), ("head", "torso"), ("jaw", "head"),
         ("upper_arm_nx", "torso"), ("forearm_nx", "upper_arm_nx"), ("upper_arm_px", "torso"), ("forearm_px", "upper_arm_px"),
         ("thigh_nx", None), ("shin_nx", "thigh_nx"), ("thigh_px", None), ("shin_px", "thigh_px")]
NAMEN = [n for n, _ in TEILE]
ELTERN = dict(TEILE)
RUHE_KIEFER = -12.0
ERHOLUNG = 36
BOGEN = 0.075


def glb_lesen(pfad):
    """Teile eines Modells: name -> (Drehpunkt, Ecken relativ dazu)."""
    b = open(pfad, "rb").read()
    n = struct.unpack_from("<I", b, 12)[0]
    j = json.loads(b[20:20 + n])
    rest = b[20 + n + 8:]

    def ecken(i):
        a = j["accessors"][i]
        v = j["bufferViews"][a["bufferView"]]
        start = v.get("byteOffset", 0) + a.get("byteOffset", 0)
        assert a["componentType"] == 5126 and a["type"] == "VEC3" and v.get("byteStride", 12) == 12
        return np.frombuffer(rest, np.float32, a["count"] * 3, start).reshape(-1, 3).astype(float)

    teile = {}
    for knoten in j["nodes"]:
        if "mesh" in knoten:
            p = j["meshes"][knoten["mesh"]]["primitives"][0]
            teile[knoten["name"]] = (np.array(knoten.get("translation", [0, 0, 0]), float), ecken(p["attributes"]["POSITION"]))
    fehlt = [t for t in NAMEN if t not in teile]
    assert not fehlt, fehlt
    return teile


def T(v):
    m = np.eye(4)
    m[:3, 3] = v
    return m


def _r(i, j, grad):
    a = np.radians(grad)
    m = np.eye(4)
    m[i, i] = m[j, j] = np.cos(a)
    m[i, j] = -np.sin(a)
    m[j, i] = np.sin(a)
    return m


def Ry(grad):
    return _r(2, 0, grad)


def Rz(grad):
    return _r(0, 1, grad)


def hub(grad):
    """Rig.Lift: das vordere Ende geht nach oben (Drehung um -x)."""
    return _r(1, 2, -grad)


def smooth(x):
    x = min(max(x, 0.0), 1.0)
    return x * x * (3 - 2 * x)


def aus(x):
    x = min(max(x, 0.0), 1.0)
    return 1 - (1 - x) ** 3


def lin(x):
    return min(max(x, 0.0), 1.0)


def spur(t, punkte):
    """punkte = [(tick, wert, verlauf)], der Verlauf gilt fuer den Weg DORTHIN."""
    if t <= punkte[0][0]:
        return np.array(punkte[0][1], float)
    for (t0, a, _), (t1, b, v) in zip(punkte, punkte[1:]):
        if t <= t1:
            x = v((t - t0) / (t1 - t0))
            return np.array(a, float) + (np.array(b, float) - np.array(a, float)) * x
    return np.array(punkte[-1][1], float)


# Je Erholungstick: (Rumpf heben, Kopf heben, Kopf rollen, Kiefer, Figur hoch in m, Figur vor in m)
SPUR = [
    (0, (-11.0, 14.0, 0.0, -34.0, 0.010, 0.09), lin),
    (3, (-18.0, 24.0, -4.0, -18.0, 0.000, 0.09), aus),
    (7, (-13.0, 27.0, -9.0, -36.0, 0.035, 0.04), smooth),
    (11, (-17.0, 22.0, -11.0, -20.0, 0.040, 0.01), smooth),
    (15, (-11.5, 30.0, -6.0, -38.0, 0.035, 0.00), smooth),
    (19, (-17.0, 21.0, 8.0, -20.0, 0.035, 0.00), smooth),
    (23, (-13.0, 27.0, 6.0, -34.0, 0.030, 0.00), smooth),
    (27, (-4.0, 10.0, 2.0, -22.0, -0.015, -0.03), smooth),
    (31, (5.0, -5.0, 0.0, -14.0, 0.008, -0.01), smooth),
    (ERHOLUNG, (0.0, 0.0, 0.0, RUHE_KIEFER, 0.0, 0.0), smooth),
]

HAND_OFFEN = {"nx": (-0.40, 0.60), "px": (0.42, 0.62)}   # wohin die Haende schlagen (x, z)
ZURUECK = {"px": (23, 30), "nx": (27, 34)}               # Zuruecksetzen: hebt ab, steht wieder


class Modell:
    def __init__(self, pfad):
        roh = glb_lesen(pfad)
        self.piv = {n: roh[n][0] for n in NAMEN}
        self.ecken = {n: roh[n][1] for n in NAMEN}
        self.hand, self.zeh = {}, {}
        for s in ("nx", "px"):
            v = self.ecken["forearm_" + s]
            y = v[:, 1] + self.piv["forearm_" + s][1]
            self.hand[s] = v[y < y.min() + 0.02].mean(0)                 # Finger und Ballen in Ruhe
            v = self.ecken["shin_" + s]
            self.zeh[s] = v[v[:, 1] < v[:, 1].min() + 0.02].mean(0)      # Auflage der Zehen

    def rahmen(self, figur, drehungen):
        m = {}
        for n in NAMEN:
            e = ELTERN[n]
            basis = figur if e is None else m[e]
            versatz = self.piv[n] - (0 if e is None else self.piv[e])
            m[n] = basis @ T(versatz) @ drehungen[n]
        return m

    def tiefster(self, rahmen, name):
        m = rahmen[name]
        return float((self.ecken[name] @ m[:3, :3].T + m[:3, 3])[:, 1].min())


def drehung(name, w):
    heben, gier, roll = w
    if name.startswith("upper_arm"):
        roll = roll if name.endswith("px") else -roll                    # Spreizung: nach aussen
    return hub(heben) @ Ry(gier) @ Rz(roll)


def ruhe():
    p = {n: [0.0, 0.0, 0.0] for n in NAMEN}
    p["jaw"][0] = RUHE_KIEFER
    return p


def rahmen(m, pose, figur):
    return m.rahmen(figur, {n: drehung(n, pose[n]) for n in NAMEN})


def gauss_newton(f, start, grenzen, n=40):
    a = np.array(start, float)
    for _ in range(n):
        r = f(a)
        if np.abs(r).max() < 2e-4:
            break
        J = np.zeros((len(r), len(a)))
        for i in range(len(a)):
            b = a.copy()
            b[i] += 0.5
            J[:, i] = (f(b) - r) / 0.5
        da = np.linalg.solve(J.T @ J + 2e-6 * np.eye(len(a)), -J.T @ r)
        a = np.clip(a + np.clip(da, -15, 15), grenzen[0], grenzen[1])
    return a


def ik_arm(m, seite, pose, figur, ziel, start):
    """(Hub Oberarm, Spreizung, Hub Unterarm), so dass die Hand bei ziel (Welt) liegt. Der Ellbogen bleibt hinten."""
    torso = figur @ T(m.piv["torso"]) @ drehung("torso", pose["torso"])
    pa, pf, pt = m.piv["upper_arm_" + seite], m.piv["forearm_" + seite], m.piv["torso"]
    hand = np.r_[m.hand[seite], 1.0]

    def f(a):
        fa = torso @ T(pa - pt) @ drehung("upper_arm_" + seite, [a[0], 0, a[1]])
        ff = fa @ T(pf - pa) @ drehung("forearm_" + seite, [a[2], 0, 0])
        return (ff @ hand)[:3] - ziel

    return gauss_newton(f, start, (np.array([-60.0, 0.0, -55.0]), np.array([140.0, 90.0, 65.0])))


def ik_bein(m, seite, figur, ziel_yz, start):
    pt, ps = m.piv["thigh_" + seite], m.piv["shin_" + seite]
    zeh = np.r_[m.zeh[seite], 1.0]

    def f(a):
        ft = figur @ T(pt) @ drehung("thigh_" + seite, [a[0], 0, 0])
        fs = ft @ T(ps - pt) @ drehung("shin_" + seite, [a[1], 0, 0])
        p = (fs @ zeh)[:3]
        return np.array([p[1] - ziel_yz[0], p[2] - ziel_yz[1]])

    return gauss_newton(f, start, (np.array([-60.0, -60.0]), np.array([60.0, 60.0])))


def ruhe_punkte(m):
    r = rahmen(m, ruhe(), np.eye(4))
    hand = {s: (r["forearm_" + s] @ np.r_[m.hand[s], 1])[:3] for s in ("nx", "px")}
    zeh = {s: (r["shin_" + s] @ np.r_[m.zeh[s], 1])[:3] for s in ("nx", "px")}
    return hand, zeh


def hand_ziel(s, r, ruhe_hand):
    a = np.array([HAND_OFFEN[s][0], ruhe_hand[1], HAND_OFFEN[s][1]])
    von, bis = ZURUECK[s]
    if r <= von:
        return a
    x = smooth((r - von) / (bis - von))
    p = a + (ruhe_hand - a) * x
    p[1] += BOGEN * math.sin(math.pi * lin((r - von) / (bis - von)))
    return p


def zeile(m, r, warm):
    """Pose und (Figur hoch, Figur vor) fuer den Erholungstick r."""
    if r >= ERHOLUNG:
        return ruhe(), 0.0, 0.0
    torso, kopf, roll, kiefer, lift, vor = spur(r, SPUR)
    pose = ruhe()
    pose["torso"][0] = torso
    pose["head"] = [kopf, roll * 0.6, roll]
    pose["jaw"][0] = kiefer
    figur = T([0.0, lift, vor])
    rh, rz = ruhe_punkte(m)
    for s in ("nx", "px"):
        ziel = hand_ziel(s, r, rh[s])
        start = warm.get("arm" + s, [20.0, 30.0, 0.0])
        z = ziel.copy()
        for _ in range(6):                                               # der tiefste Punkt des Unterarms liegt knapp ueber dem Boden
            a = ik_arm(m, s, pose, figur, z, start)
            pose["upper_arm_" + s] = [a[0], 0.0, a[1]]
            pose["forearm_" + s] = [a[2], 0.0, 0.0]
            start = a
            tief = m.tiefster(rahmen(m, pose, figur), "forearm_" + s)
            z[1] += max(0.004, ziel[1] - rh[s][1]) - tief
        warm["arm" + s] = start
        b = ik_bein(m, s, figur, (rz[s][1], rz[s][2]), warm.get("bein" + s, [0.0, 0.0]))
        pose["thigh_" + s] = [b[0], 0.0, 0.0]
        pose["shin_" + s] = [b[1], 0.0, 0.0]
        warm["bein" + s] = b
    return pose, float(lift), float(vor)


def tabelle(m):
    warm = {}
    return [zeile(m, r, warm) for r in range(ERHOLUNG + 1)]


def zahl(x):
    t = "%.4f" % x
    t = t.rstrip("0").rstrip(".")
    return "0f" if t in ("0", "-0") else t + "f"


def liste(werte):
    return "[" + ", ".join(zahl(float(w)) for w in werte) + "]"


# Spalten: Name im Code -> (Teil, Stelle: 0 heben, 1 gieren, 2 rollen bzw. spreizen)
GEMEINSAM = [("TorsoPitch", "torso", 0), ("HeadPitch", "head", 0), ("HeadYaw", "head", 1), ("HeadRoll", "head", 2), ("Jaw", "jaw", 0)]
GLIEDER = [("UpperArmLeft", "upper_arm_nx", 0), ("SpreadLeft", "upper_arm_nx", 2), ("ForearmLeft", "forearm_nx", 0),
           ("UpperArmRight", "upper_arm_px", 0), ("SpreadRight", "upper_arm_px", 2), ("ForearmRight", "forearm_px", 0),
           ("ThighLeft", "thigh_nx", 0), ("ShinLeft", "shin_nx", 0), ("ThighRight", "thigh_px", 0), ("ShinRight", "shin_px", 0)]


def schreiben(pfad, ghul, stark):
    out = ["// <auto-generated> by tools/animation/ghul_erholung_tabelle.py (Probe #1026 Runde 2) - nicht von Hand aendern. </auto-generated>",
           "",
           "namespace SilverAndAsh.Core.Presentation;",
           "",
           "/// <summary>",
           "/// The ghoul catching its breath after a blow (design probe #1026 round 2, accepted 2026-12-23): its claws hit the floor wide apart, the",
           "/// chest drops between the arms, it pants twice, pushes back from the legs and puts its hands back one after the other. One row per tick of",
           "/// the recovery: 0 is the tick the blow lands, the last one is at rest. Degrees (lift = bring the front end up, see <see cref=\"Rig.Lift\"/>;",
           "/// spread = the upper arm away from the body), lengths in metres. Trunk, head and figure are the same for both models; arms and legs depend",
           "/// on the corners of each model.",
           "/// </summary>",
           "internal static class GhoulRecoverTable",
           "{",
           "    /// <summary>Rows: recovery ticks 0..35 and 36, at rest.</summary>",
           "    public const int Count = %d;" % (ERHOLUNG + 1),
           ""]
    for name, teil, k in GEMEINSAM:
        out.append("    public static readonly float[] %s = %s;" % (name, liste(z[0][teil][k] for z in ghul)))
    out.append("    public static readonly float[] RootLift = %s;" % liste(z[1] for z in ghul))
    out.append("    public static readonly float[] Forward = %s;" % liste(z[2] for z in ghul))
    for klasse, tab, was in (("Ordinary", ghul, "ghoul.glb"), ("Strong", stark, "ghoul_strong.glb")):
        out += ["",
                "    /// <summary>Arms and legs of <c>%s</c>.</summary>" % was,
                "    public static readonly GhoulRecoverLimbs %s = new(" % klasse]
        for i, (name, teil, k) in enumerate(GLIEDER):
            ende = "," if i < len(GLIEDER) - 1 else ");"
            out.append("        %s: %s%s" % (name, liste(z[0][teil][k] for z in tab), ende))
    out += ["}",
            "",
            "/// <summary>The columns of <see cref=\"GhoulRecoverTable\"/> that depend on the model: arms and legs, one value per row.</summary>",
            "internal sealed record GhoulRecoverLimbs("]
    out.append(",\n".join("    float[] %s" % name for name, _, _ in GLIEDER) + ");")
    open(pfad, "w", encoding="utf-8", newline="\n").write("\n".join(out) + "\n")


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--ghul", required=True)
    ap.add_argument("--stark", required=True)
    ap.add_argument("--aus", required=True)
    args = ap.parse_args()
    schreiben(args.aus, tabelle(Modell(args.ghul)), tabelle(Modell(args.stark)))
    print("geschrieben:", args.aus)


if __name__ == "__main__":
    main()
