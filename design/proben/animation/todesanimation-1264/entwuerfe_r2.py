"""Runde 2 (#1264): einfache Todesanimationen, je Figur zwei Varianten, nur vier Schluesselhaltungen:
Treffer, Zusammenbrechen, Aufprall, Liegen. Alle Gelenkwinkel liegen in der Gelenktabelle (tod.py, pruefe_alles).
Format wie entwuerfe.py. Heben positiv = vorn hoch; Beugung Knie negativ, Ellenbogen positiv."""
from entwuerfe import ghul_start, gorm_start   # gleiche Ausgangshaltungen

GHUL = {
    # A "Zusammensacken": die Figur gibt in sich nach, Ellenbogen und Knie beugen, der Bauch legt sich auf den Boden, Glieder erschlaffen
    "a": [
        (8, "aus", {"head": (28, 0, 0), "jaw": (-45, 0, 0)}, {}, "Treffer"),
        (30, "io", {"upper_arm_nx": (10, 0, 12), "upper_arm_px": (10, 0, -12), "forearm_nx": (55, 0, 0), "forearm_px": (55, 0, 0),
                    "thigh_nx": (0, 0, 10), "thigh_px": (0, 0, -10), "shin_nx": (-45, 0, 0), "shin_px": (-45, 0, 0),
                    "torso": (-8, 0, 0), "head": (10, 0, 0), "jaw": (-30, 0, 0)}, {"py": -0.10}, "Zusammenbrechen"),
        (48, "ein", {"upper_arm_nx": (-10, 0, 20), "upper_arm_px": (-10, 0, -20), "forearm_nx": (80, 0, 0), "forearm_px": (80, 0, 0),
                     "thigh_nx": (0, 0, 14), "thigh_px": (0, 0, -14), "shin_nx": (-45, 0, 0), "shin_px": (-45, 0, 0),
                     "torso": (-5, 0, 0), "head": (0, 0, 0)}, {"py": -0.3}, "Aufprall"),
        (62, "io", {"head": (-22, 0, 0), "torso": (-22, 0, 0), "jaw": (-22, 0, 0), "forearm_nx": (70, 0, 0), "forearm_px": (70, 0, 0), "upper_arm_nx": (0, 0, 24), "upper_arm_px": (0, 0, -24)}, {}, "Liegen"),
    ],
    # B "Seitlich umkippen": kippt ueber die Gliedmassen einer Seite wie ein umfallendes Moebel; Glieder baumeln mit
    "b": [
        (8, "aus", {"head": (28, 0, 0), "jaw": (-45, 0, 0)}, {}, "Treffer"),
        (34, "io", {"head": (12, 0, 12), "jaw": (-30, 0, 0), "forearm_nx": (40, 0, 0), "forearm_px": (40, 0, 0),
                    "shin_nx": (-30, 0, 0), "shin_px": (-30, 0, 0)}, {"pvx": 0.28, "pvy": -0.124, "roll": -8.0}, "Zusammenbrechen"),
        (52, "ein", {"head": (4, 0, 10), "forearm_nx": (60, 0, 0), "forearm_px": (60, 0, 0)}, {"roll": -86.0, "py": 0.085}, "Aufprall"),
        (66, "io", {"head": (-6, 0, 8), "jaw": (-22, 0, 0)}, {"roll": -84.0}, "Liegen"),
    ],
}
GORM = {
    # A "Kniefall": Knie geben nach, er sackt auf die Knie, der Oberkoerper sinkt in der Huefte vornueber, Kopf haengt; er bleibt kniend
    # (Core-Aenderung noetig: heutige Leiche liegt auf dem Ruecken, Beute-Platzierung und Leichenmasse muessten neu bestimmt werden)
    "a": [
        (8, "aus", {"jaw": (-35, 0, 0), "head": (12, 0, 0), "torso": (5, 0, 0)}, {"pz": -0.04}, "Treffer"),
        (34, "io", {"shin_nx": (-90, 0, 0), "shin_px": (-90, 0, 0), "torso": (-8, 0, 0), "head": (-8, 0, 0), "jaw": (-20, 0, 0)}, {"py": -0.38, "pz": 0.0}, "Zusammenbrechen"),
        (42, "aus2", {"head": (-12, 0, 0)}, {"py": -0.40}, "Aufprall"),
        (80, "ein", {"torso": (-12, 0, 0), "thigh_nx": (12, 0, 0), "thigh_px": (12, 0, 0), "head": (-36, 0, 0), "jaw": (-25, 0, 0),
                     "upper_arm_nx": (28, 14, 0), "upper_arm_px": (28, 14, 0), "forearm_nx": (22, 0, 0), "forearm_px": (22, 0, 0)}, {}, "Sinken"),
        (96, "io", {"head": (-38, 0, 0)}, {}, "Liegen"),
    ],
    # B "Nach hinten fallen": steht steif, kippt ueber die Fersen auf den Ruecken, Arme schwingen mit nach oben (Leiche wie bisher: Ruecken)
    "b": [
        (8, "aus", {"jaw": (-35, 0, 0), "head": (14, 0, 0), "upper_arm_nx": (30, 14, 0), "upper_arm_px": (30, 14, 0)}, {"pz": -0.04}, "Treffer"),
        (30, "io", {"head": (6, 0, 0), "upper_arm_nx": (60, 18, 0), "upper_arm_px": (60, 18, 0),
                    "forearm_nx": (40, 0, 0), "forearm_px": (40, 0, 0)}, {"pitch": -2.0, "pvy": 0.0, "pvz": -0.15}, "Zusammenbrechen"),
        (66, "ein", {"head": (10, 0, 0), "upper_arm_nx": (68, 14, 0), "upper_arm_px": (68, 14, 0), "forearm_nx": (50, 0, 0), "forearm_px": (50, 0, 0)}, {"pitch": -88.0}, "Aufprall"),
        (92, "io", {"head": (-6, 0, 0), "upper_arm_nx": (5, 28, 0), "upper_arm_px": (5, 28, 0), "forearm_nx": (12, 0, 0), "forearm_px": (0, 0, 0)}, {"pitch": -84.0}, "Liegen"),
        (108, "io", {"forearm_px": (0, 0, -70)}, {}, "Keule faellt"),
    ],
}
