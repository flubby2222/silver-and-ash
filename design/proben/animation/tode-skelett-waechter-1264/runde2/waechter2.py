"""Tod des Gruftwaechters, Runde 2: Fassung B ueberarbeitet ("auf den Fersen, am Stab haengend").

Urteil des Menschen (#1264): B, die Schwaechen loesen. Gegenueber Runde 1:
  * Er sinkt nicht mehr vornueber (Kragen verdeckte den Kopf), sondern zurueck auf die Fersen: die Hoehe geht
    verloren, der Oberkoerper bleibt nur 20 Grad vorn, der Kopf faellt zur freien Seite und bleibt lesbar.
  * Die rechte Faust bleibt oben am Stab, der gestreckte Arm traegt das Gewicht; der linke Arm haengt schlaff.
  * Ein letzter Nachruck (Tick 86-92), danach bewegt sich nichts mehr.

Aufruf (Blender-Python):  python waechter2.py <Repository> <Zielordner>
"""
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
import waechter as W  # noqa: E402

W.TICKS = 112
kurve = W.kurve

# Die Schienen sind ungleich: die linke reicht 4,5 cm weniger unter den Drehpunkt als die rechte.
KNIE = {"l": (0.11, 0.47), "r": (0.182, 0.53)}     # Hoehe und Lage nach vorn des Drehpunkts

# Zeitmarken fuer Klang und Effekte (Ticks nach dem Tod).
STAB_SETZT_AUF = 26
KNIE_AUF_STEIN = 32
NACHRUCK = 87
LATERNE_AUS = 116


def plan_C(w, t):
    h = W.grund(w, t)
    s0 = W.stehen(w)
    o = np.linalg.norm(w.p["shin_l"] - w.p["thigh_l"])
    knie = np.array([0.0, 0.175, 0.53])

    def um_knie(neigung):
        a = np.radians(neigung)
        return knie + [0.0, o * np.cos(a), o * np.sin(a)]

    if t < 32:
        h["huefte"] = kurve([(0, s0), (8, s0 + [0.0, -0.01, -0.05]), (16, s0 + [0.0, -0.06, 0.0]), (32, um_knie(-18), "fall")], t)
    else:
        # Knie bleiben liegen, die Huefte sinkt auf die Fersen (Neigung des Oberschenkels gegen die Senkrechte).
        neig = float(kurve([(32, -18), (37, -14), (46, -13), (52, -13), (74, -39, "fall"), (80, -37),
                            (86, -38), (94, -42, "fall"), (98, -41)], t))
        h["huefte"] = um_knie(neig)
    h["bdreh"] = kurve([(0, [0, 0, 0]), (8, [3, -3, 1]), (32, [0, 4, 0], "fall"), (72, [-2, 2, -3], "in"), (91, [-3, 3, -4])], t)
    h["rumpf"] = kurve([(0, [0, 0, 0]), (8, [6, -9, 2]), (18, [2, 4, -2]), (32, [0, 4, 0]), (39, [0, 17, -2]),
                        (48, [0, 9, -3]), (58, [-1, 11, -3]), (74, [-3, 24, -7], "fall"), (78, [-3, 21, -6]),
                        (86, [-3, 22, -7]), (94, [-4, 27, -9], "fall"), (98, [-4, 26, -9])], t)
    h["kopf"] = kurve([(0, [0, 0, 0]), (7, [-6, -22, 0]), (18, [0, 6, 0]), (31, [0, -10, 0]), (42, [0, 18, 0]),
                       (50, [2, -4, 0]), (60, [0, 2, 2]), (70, [-3, 8, 7]), (84, [-10, 14, 29], "fall"),
                       (88, [-9, 11, 26]), (94, [-12, 16, 35], "fall"), (99, [-12, 15, 33])], t)
    h["rock_huefte"] = float(kurve([(0, 0.0), (14, 0.0), (32, 1.0)], t))
    h["rock"] = 0.0
    for s, seit in (("l", -1), ("r", 1)):
        h["fuss_" + s] = kurve([(0, [0, 0, 0]), (14, [0, 0, 0]), (32, [seit * 3, 46, 0])], t)
        ferse = W.fuss_an_zehe(w, s, h["fuss_" + s])
        # Auf den Fersen: der Knoechel liegt genau eine Schienbeinlaenge hinter dem Knie, leicht ansteigend -
        # so bleibt das Knie auf dem Stein, waehrend die Huefte daruebersinkt.
        h["ferse_" + s] = ferse
        if t >= 36:
            h["knie_halt_" + s] = (np.array([seit * 0.27, *KNIE[s]]), float(W.weich(36, 50, t)))

    # Der Stab: vor die rechte Schulter gesetzt, lehnt zu ihm; die Faust geht hoch an den Schaft.
    neu = np.array([0.68, 0.0, 1.24])
    fuss = kurve([(0, w.stabfuss), (8, w.stabfuss), (17, (w.stabfuss + neu) / 2 + [0, 0.12, 0]), (STAB_SETZT_AUF, neu)], t)
    winkel = float(kurve([(0, 0.0), (10, 0.0), (26, 5.0), (35, 9.0), (42, 7.0), (54, 7.5), (74, 10.0, "fall"),
                          (79, 9.2), (86, 9.5), (94, 11.0, "fall"), (98, 10.6)], t))
    h["stab"] = (fuss, np.array([0.0, 0.0, -1.0]), winkel)
    h["griff_r"] = 1.0
    h["griffort_r"] = kurve([(0, [0, 0, 0]), (14, [0, 0.0, 0]), (30, [0, 0.46, 0]), (56, [0, 0.46, 0]), (76, [0, 0.41, 0], "fall"),
                             (86, [0, 0.41, 0]), (94, [0, 0.36, 0], "fall")], t)
    h["griff_l"] = 0.0
    # Links: Hand zur Trefferstelle an der Brust, faellt und pendelt aus.
    h["arm_l"] = kurve([(0, [0, 0, 0]), (8, [-10, 16, 20]), (22, [20, -8, 104]), (46, [18, -8, 108]), (68, [6, 9, 12]),
                        (76, [28, 9, 16]), (84, [20, 9, 10]), (88, [23, 9, 12]), (96, [29, 10, 11], "fall"), (104, [26, 10, 12])], t)
    h["arm_r"] = kurve([(0, [0, 0, 0]), (8, [10, 5, 8])], t)
    h["pol_r"] = (0.8, -1.0, 0.0)
    h["pol_l"] = (-0.55, -1.0, -0.4)
    return h


W.PLAENE["C"] = plan_C

if __name__ == "__main__":
    repo, ziel = sys.argv[1], sys.argv[2]
    os.makedirs(ziel, exist_ok=True)
    w = W.Waechter(repo)
    bilder, hub = W.rechne(w, "C")
    W.schreibe(w, bilder, os.path.join(ziel, "waechter_B2.tod"))
    print("Hub max %.3f bei Tick %d" % (hub.max(), int(hub.argmax())))
    for t in (0, 32, 60, 76, W.TICKS):
        z = []
        for i, n in enumerate(W.TEILE):
            pts = w.ecken[i] @ W.g.matrix(bilder[t, i, 3:]).T + bilder[t, i, :3]
            z.append((n, pts[:, 1].min(), pts[:, 1].max(), pts[:, 2].max()))
        print("  Tick %3d" % t, " ".join("%s:%.2f-%.2f/%.2f" % v for v in z if v[0] in ("head", "hand_l", "hand_r", "shin_l", "foot_l", "tabard")))
