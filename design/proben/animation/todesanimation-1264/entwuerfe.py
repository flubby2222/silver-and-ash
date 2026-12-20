"""Schluesselbilder der Todesanimationen (Probestueck #1264). Tick 0 = Tick des toedlichen Treffers, 60 Ticks je Sekunde.
Je Eintrag: (Tick, Verlauf, {Teil: (Heben/Heben, Gier/Spreizen, Rollen/Drehen)}, {Wurzel}, Name). Fehlende Teile/Kanaele halten den Wert."""
import math

TS = 65     # eingeschwungener Kriech-Tick (Phase 0 des Zyklus), die Figur ist dort mitten im Schritt


def ghul_start(KH):
    b = KH.bahn(KH.ENTWUERFE["h1"])[TS]
    fig = b["figur"]
    w = {n: tuple(v) for n, v in b["winkel"].items()}
    r = dict(px=0.0, py=float(fig[1, 3]), pz=0.0, pitch=0.0, roll=0.0, yaw=math.degrees(math.atan2(fig[0, 2], fig[0, 0])), pvy=0.0, pvz=0.0)
    return w, r


def gorm_start():
    w = {"jaw": (-10, 0, 0), "upper_arm_px": (8, 14, 0), "forearm_px": (24, 0, 0), "upper_arm_nx": (8, 14, 0), "forearm_nx": (24, 0, 0)}
    r = dict(px=0.0, py=0.0, pz=0.0, pitch=0.0, roll=0.0, yaw=0.0, pvy=0.0, pvz=0.34)
    return w, r


LIEG_A = {"torso": (-10, 0, 0), "head": (-12, 0, 0),
          "upper_arm_nx": (80, 0, 18), "forearm_nx": (-10, 0, 0), "upper_arm_px": (80, 0, -18), "forearm_px": (-10, 0, 0),
          "thigh_nx": (-120, 0, 8), "shin_nx": (115, 0, 0), "thigh_px": (-120, 0, -8), "shin_px": (115, 0, 0)}
GHUL = {
    # A "Sacken": zuerst knicken die Arme ein, die Brust faellt, dann die Hueften; die Figur rutscht mit dem Schwung aus und bleibt auf dem Bauch
    "a": [
        (6, "aus", {"head": (25, 0, 0), "jaw": (-45, 0, 0), "torso": (-4, 0, 0)}, {"pz": 0.10}, "Treffer"),
        (18, "io", {"upper_arm_nx": (30, 0, 14), "forearm_nx": (60, 0, 0), "upper_arm_px": (30, 0, -14), "forearm_px": (60, 0, 0),
                    "torso": (-14, 0, 0), "head": (6, 0, 0), "jaw": (-30, 0, 0)}, {"py": 0.0, "pz": 0.22}, "Einknicken"),
        (36, "ein", dict(LIEG_A, jaw=(-40, 0, 0)), {"py": -0.3, "pz": 0.60}, "Fallen"),
        (42, "aus2", {"head": (4, 0, 0)}, {"pz": 0.66}, "Aufprall"),
        (56, "io", {"head": (-14, 0, 0), "jaw": (-24, 0, 0), "upper_arm_nx": (70, 0, 26), "upper_arm_px": (70, 0, -26)}, {}, "Erschlaffen"),
    ],
    # B "Ueberschlag": Kopf in den Nacken, kippt zur Seite, rollt mit dem Schwung auf den Ruecken, Glieder krampfen sich ein
    "b": [
        (8, "aus", {"torso": (8, 0, 0), "head": (30, 0, 0), "jaw": (-48, 0, 0), "upper_arm_nx": (60, 0, 12), "upper_arm_px": (60, 0, -12),
                    "forearm_nx": (-20, 0, 0), "forearm_px": (-20, 0, 0)}, {"pz": 0.08, "pvy": 0.30, "pvz": 0.0, "roll": 5.0}, "Treffer"),
        (20, "io", {"head": (22, 0, 20), "upper_arm_nx": (80, 0, 28), "forearm_nx": (30, 0, 0)}, {"roll": 22.0, "pz": 0.18}, "Kippen"),
        (46, "ein", {"upper_arm_nx": (100, 0, 40), "upper_arm_px": (96, 0, -34), "forearm_nx": (55, 0, 0), "forearm_px": (45, 0, 0),
                     "thigh_nx": (45, 0, 14), "thigh_px": (35, 0, -14), "shin_nx": (-30, 0, 0), "shin_px": (-20, 0, 0), "head": (10, 0, 0)},
         {"roll": 180.0, "pitch": -80.0, "pz": 0.55}, "Ueberschlag"),
        (52, "aus2", {"head": (-6, 0, 0)}, {"roll": 172.0, "pitch": -74.0, "pz": 0.60}, "Aufprall"),
        (84, "io", {"upper_arm_nx": (130, 0, 20), "upper_arm_px": (140, 0, -20), "forearm_nx": (90, 0, 0), "forearm_px": (100, 0, 0),
                    "thigh_nx": (70, 0, 14), "thigh_px": (62, 0, -14), "shin_nx": (-55, 0, 0), "shin_px": (-60, 0, 0), "head": (-14, 0, 14), "jaw": (-30, 0, 0)}, {}, "Einkrampfen"),
    ],
}
GORM = {
    # A "Einknicken": Treffer reisst den Kopf zurueck, die Knie geben nach, er sackt auf die Knie, haelt, kippt dann schwer nach vorn
    "a": [
        (8, "aus", {"jaw": (-40, 0, 0), "head": (14, 0, 0), "torso": (6, 0, 0), "upper_arm_nx": (20, 14, 0), "upper_arm_px": (20, 14, 0)}, {"pz": -0.06}, "Treffer"),
        (30, "io", {"thigh_nx": (0, 0, 0), "thigh_px": (0, 0, 0), "shin_nx": (-85, 0, 0), "shin_px": (-85, 0, 0), "torso": (-6, 0, 0), "head": (-6, 0, 0),
                    "jaw": (-25, 0, 0)}, {"py": -0.58, "pz": 0.0}, "Einknicken"),
        (44, "lin", {"head": (-14, 0, 0), "upper_arm_nx": (-10, 0, 0), "upper_arm_px": (-10, 0, 0)}, {"pvy": 0.05, "pvz": 0.15}, "Halten"),
        (80, "ein", {"torso": (-22, 0, 0), "upper_arm_nx": (-120, 0, 10), "upper_arm_px": (-120, 0, -10), "forearm_nx": (-90, 0, 0), "forearm_px": (-90, 0, 0),
                     "head": (-10, 0, 0)}, {"pitch": 84.0, "py": 0.80}, "Kippen"),
        (88, "aus2", {"head": (10, 0, 0)}, {"pitch": 80.0, "py": 0.80}, "Aufprall"),
    ],
    # B "Baum": steht stocksteif, Arme schwingen, faellt wie ein gefaellter Baum ueber die Zehen, dumpfer Aufprall mit Nachfedern
    "b": [
        (10, "aus", {"jaw": (-40, 0, 0), "head": (16, 0, 0), "upper_arm_nx": (-30, 0, 0), "upper_arm_px": (-30, 0, 0)}, {"pitch": -3.0}, "Treffer"),
        (30, "io", {"upper_arm_nx": (-60, 0, 14), "upper_arm_px": (-60, 0, -14), "head": (-6, 0, 0), "jaw": (-20, 0, 0)}, {"pitch": 4.0}, "Schwanken"),
        (84, "ein", {"upper_arm_nx": (-150, 0, 20), "upper_arm_px": (-150, 0, -20), "forearm_nx": (-90, 0, 0), "forearm_px": (-90, 0, 0), "head": (-12, 0, 0)}, {"pitch": 90.0, "py": 0.36}, "Fallen"),
        (92, "aus2", {"head": (6, 0, 0)}, {"pitch": 86.0, "py": 0.36}, "Aufprall"),
    ],
}
