"""Schreibt assets/models/warden_death.bin: den Tod des Gruftwaechters (Issue #1546) als Tabelle, ein Bild je Tick.

Uebergabe der abgenommenen Probe #1264, Fassung B Runde 2 ("auf den Fersen, am Stab haengend"): Branch
chore/tode-skelett-waechter-1264, design/proben/animation/tode-skelett-waechter-1264/ (waechter.py, gemeinsam.py,
runde2/waechter2.py). Die Haltungen sind dieselben, die Fassungen A und B aus Runde 1 sind nicht mit uebernommen.
Gerechnet wird auf assets/models/warden_r6.glb; die Glieder bleiben die des Modells, Knie und Ellbogen beugen nur in die
Richtung der Ruhehaltung.

Koordinaten wie im Spiel: y oben, die Figur blickt nach +z, -x ist ihre rechte Seite.

Dateiformat (little-endian): "WDT1", int32 Teile, int32 Bilder, je Teil: 1 Byte Namenslaenge + Name,
dann Bilder x Teile x 7 float32 (Ort des Drehpunkts x y z, Quaternion x y z w). Ecke im Figurenraum (Boden = 0) =
Drehung(q) * (Ecke um ihren Drehpunkt) + Ort. Bild 0 ist die Ruhehaltung.

Aufruf aus dem Repository-Wurzelverzeichnis mit dem Python von Blender (braucht numpy):
    "D:\\Program Files\\Blender Foundation\\Blender 5.3\\5.3\\python\\bin\\python.exe" tools/models/warden_death.py
danach `python tools/models/checksums.py`.

Das Skript notiert SHA-256 und Groesse des gelesenen Modells in tools/models/warden_death_sources.sha256; ein Test
vergleicht das mit assets/models/models.sha256 und schlaegt fehl, wenn sich das Modell geaendert hat.
"""
import hashlib
import json
import os
import struct
import sys

import numpy as np

TOOLS = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.join(TOOLS, "..", "..")
SOURCE = os.path.join(ROOT, "assets", "models", "warden_r6.glb")
TARGET = os.path.join(ROOT, "assets", "models", "warden_death.bin")
SOURCES = os.path.join(TOOLS, "warden_death_sources.sha256")

# Letzter Tick der Tabelle; danach steht er still.
TICKS = 112
# Die Reihenfolge ist die von CryptWardenLook.Parts.
PARTS = ["torso", "head", "eyes", "tabard", "thigh_l", "shin_l", "foot_l", "thigh_r", "shin_r", "foot_r",
         "upper_arm_l", "forearm_l", "hand_l", "upper_arm_r", "forearm_r", "hand_r", "pole", "lantern"]
NR = {n: i for i, n in enumerate(PARTS)}
LIFT = 0.0065538   # wie CryptWardenSwing.FootLift: die Figur steht im Spiel so viel tiefer
# Teile, unter denen der Koerper als Ganzes angehoben wird (Fuesse, Stab und Rock werden einzeln aufgesetzt).
BODY = [n for n in PARTS if n not in ("pole", "lantern", "foot_l", "foot_r", "tabard")]
# Die Schienen sind ungleich: die linke reicht 4,5 cm weniger unter den Drehpunkt als die rechte.
# Hoehe und Lage nach vorn des Knie-Drehpunkts am Boden.
KNEE = {"l": (0.11, 0.47), "r": (0.182, 0.53)}
# Stabfuss: wohin er gesetzt wird und wann er aufsetzt (Tick).
STAFF_SPOT = (0.68, 0.0, 1.24)
STAFF_SET = 26


def read_glb(path):
    """Je Knoten mit Netz: Name -> (Drehpunkt, Ecken um den Drehpunkt)."""
    data = open(path, "rb").read()
    length = struct.unpack("<I", data[12:16])[0]
    doc = json.loads(data[20:20 + length])
    buffer = data[20 + length + 8:]
    parts = {}
    for node in doc["nodes"]:
        if "mesh" not in node:
            continue
        accessor = doc["accessors"][doc["meshes"][node["mesh"]]["primitives"][0]["attributes"]["POSITION"]]
        view = doc["bufferViews"][accessor["bufferView"]]
        start = view.get("byteOffset", 0) + accessor.get("byteOffset", 0)
        stride = view.get("byteStride", 12)
        corners = np.array([np.frombuffer(buffer, np.float32, 3, start + k * stride) for k in range(accessor["count"])])
        pivot = np.array(node.get("translation", [0, 0, 0]), float)
        parts[node["name"]] = (pivot, corners.astype(float) + pivot)
    return parts


class Warden:
    def __init__(self, path):
        file = read_glb(path)
        lift = np.array([0, LIFT, 0])
        self.pivot = np.array([file[n][0] for n in PARTS]) - lift
        self.corners = [file[n][1] - lift - self.pivot[k] for k, n in enumerate(PARTS)]
        self.p = {n: self.pivot[i] for i, n in enumerate(PARTS)}
        self.staff_foot = np.array([self.p["pole"][0], 0.0, self.p["pole"][2]])


# ---------------------------------------------------------------- Drehungen (Quaternion x y z w)
def q_mul(a, b):
    ax, ay, az, aw = a
    bx, by, bz, bw = b
    return np.array([aw * bx + ax * bw + ay * bz - az * by,
                     aw * by - ax * bz + ay * bw + az * bx,
                     aw * bz + ax * by - ay * bx + az * bw,
                     aw * bw - ax * bx - ay * by - az * bz])


def q_norm(q):
    return q / np.linalg.norm(q)


def q_axis(axis, degrees):
    a = np.array(axis, float)
    a /= np.linalg.norm(a)
    w = np.radians(degrees) / 2
    return np.array([*(a * np.sin(w)), np.cos(w)])


def matrix(q):
    x, y, z, w = q
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                     [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                     [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])


def q_from_matrix(m):
    t = np.trace(m)
    if t > 0:
        s = np.sqrt(t + 1) * 2
        q = np.array([(m[2, 1] - m[1, 2]) / s, (m[0, 2] - m[2, 0]) / s, (m[1, 0] - m[0, 1]) / s, s / 4])
    else:
        i = int(np.argmax(np.diag(m)))
        j, k = (i + 1) % 3, (i + 2) % 3
        s = np.sqrt(1 + m[i, i] - m[j, j] - m[k, k]) * 2
        q = np.zeros(4)
        q[i] = s / 4
        q[j] = (m[j, i] + m[i, j]) / s
        q[k] = (m[k, i] + m[i, k]) / s
        q[3] = (m[k, j] - m[j, k]) / s
    return q_norm(q)


def q_between(start, end):
    """Kuerzeste Drehung, die die Richtung start auf end legt."""
    a = start / np.linalg.norm(start)
    b = end / np.linalg.norm(end)
    d = float(np.dot(a, b))
    if d < -0.9999:
        h = np.cross(a, (1, 0, 0))
        if np.linalg.norm(h) < 1e-6:
            h = np.cross(a, (0, 0, 1))
        return q_axis(h, 180)
    c = np.cross(a, b)
    return q_norm(np.array([*c, 1 + d]))


def slerp(a, b, t):
    d = float(np.dot(a, b))
    if d < 0:
        b, d = -b, -d
    if d > 0.9995:
        return q_norm(a + (b - a) * t)
    w = np.arccos(d)
    return (np.sin((1 - t) * w) * a + np.sin(t * w) * b) / np.sin(w)


def turn(yaw=0.0, pitch=0.0, roll=0.0):
    """Gier um y, Nick um x (+ = nach vorn), Roll um z (+ = Oberkoerper nach -x)."""
    return matrix(q_mul(q_mul(q_axis((0, 1, 0), yaw), q_axis((1, 0, 0), pitch)), q_axis((0, 0, 1), roll)))


# ---------------------------------------------------------------- Verlaeufe
def curve(points, t):
    """points: (tick, Wert[, Art]). Die Art gilt fuer den Weg zu diesem Punkt: 'in' beschleunigt, 'fall' beschleunigt wie ein
    Fall und faengt sich in den letzten 20 % (das Gewicht gibt nach, statt zu klacken), sonst weich an beiden Enden."""
    if t <= points[0][0]:
        return np.array(points[0][1], float)
    for a, b in zip(points, points[1:]):
        if t <= b[0]:
            u = (t - a[0]) / (b[0] - a[0])
            kind = b[2] if len(b) > 2 else "io"
            if kind == "in":
                u = u ** 1.8
            elif kind == "fall":
                u = u * u / 0.8 if u <= 0.8 else 0.8 + 2 * (u - 0.8) - (u - 0.8) ** 2 / 0.2
            else:
                u = u * u * (3 - 2 * u)
            return np.array(a[1], float) * (1 - u) + np.array(b[1], float) * u
    return np.array(points[-1][1], float)


def soft(a, b, t):
    u = min(max((t - a) / (b - a), 0.0), 1.0)
    return u * u * (3 - 2 * u)


def two_links(start, target, l1, l2, pole, soft_from=None):
    """Gelenkpunkt und erreichtes Ende einer Kette mit zwei Gliedern; das Gelenk weicht nach pole aus."""
    span = target - start
    d = np.linalg.norm(span)
    axis = span / d
    if soft_from is not None:
        # Nahe der Streckung bremst die Reichweite weich ab, sonst schnappt der Ellbogen von Tick zu Tick.
        a, rest = soft_from * (l1 + l2), (0.999 - soft_from) * (l1 + l2)
        if d > a:
            d = a + rest * (1 - np.exp(-(d - a) / rest))
    d = min(max(d, abs(l1 - l2) + 1e-4), l1 + l2 - 1e-4)
    pole = pole - axis * np.dot(axis, pole)
    pole = pole / np.linalg.norm(pole)
    along = (d * d + l1 * l1 - l2 * l2) / (2 * d)
    joint = start + axis * along + pole * np.sqrt(max(l1 * l1 - along * along, 0))
    return joint, start + axis * d


def aim(parent, rest, new):
    """Drehung eines Glieds: wie das Elternteil, dann die kuerzeste Drehung auf die neue Richtung."""
    return matrix(q_between(parent @ rest, new)) @ parent


def rest_pole(p, a, b, c):
    """Wohin das Gelenk b in der Ruhehaltung aus der Linie a-c ausweicht (damit Tick 0 genau die Datei ist)."""
    axis = (p[c] - p[a]) / np.linalg.norm(p[c] - p[a])
    v = p[b] - p[a]
    v = v - axis * np.dot(axis, v)
    return v / np.linalg.norm(v)


def heel_of_toe(w, side, angles):
    """Der Fuss dreht um seine Zehenspitze (die liegt, rutscht also nicht): wo dann der Knoechel ist."""
    heel = w.p["foot_" + side]
    corners = w.corners[NR["foot_" + side]] + w.pivot[NR["foot_" + side]]
    low = corners[corners[:, 1] < corners[:, 1].min() + 0.03]
    toe = np.array([heel[0], low[:, 1].min(), low[:, 2].max()])
    return toe + turn(*angles) @ (heel - toe)


# ---------------------------------------------------------------- Die Haltung je Tick
def plan(w, t):
    """Die Werte eines Ticks (Fassung B, Runde 2)."""
    stand = (w.p["thigh_l"] + w.p["thigh_r"]) / 2
    thigh = np.linalg.norm(w.p["shin_l"] - w.p["thigh_l"])
    knee = np.array([0.0, 0.175, 0.53])

    def over_knee(lean):
        a = np.radians(lean)
        return knee + [0.0, thigh * np.cos(a), thigh * np.sin(a)]

    h = {"knee_mix": soft(4, 24, t), "pole_mix": soft(4, 30, t)}
    if t < 32:
        h["hip"] = curve([(0, stand), (8, stand + [0.0, -0.01, -0.05]), (16, stand + [0.0, -0.06, 0.0]),
                          (32, over_knee(-18), "fall")], t)
    else:
        # Knie bleiben liegen, die Huefte sinkt auf die Fersen (Neigung des Oberschenkels gegen die Senkrechte).
        lean = float(curve([(32, -18), (37, -14), (46, -13), (52, -13), (74, -39, "fall"), (80, -37),
                            (86, -38), (94, -42, "fall"), (98, -41)], t))
        h["hip"] = over_knee(lean)
    h["pelvis"] = curve([(0, [0, 0, 0]), (8, [3, -3, 1]), (32, [0, 4, 0], "fall"), (72, [-2, 2, -3], "in"),
                         (91, [-3, 3, -4])], t)
    h["torso"] = curve([(0, [0, 0, 0]), (8, [6, -9, 2]), (18, [2, 4, -2]), (32, [0, 4, 0]), (39, [0, 17, -2]),
                        (48, [0, 9, -3]), (58, [-1, 11, -3]), (74, [-3, 24, -7], "fall"), (78, [-3, 21, -6]),
                        (86, [-3, 22, -7]), (94, [-4, 27, -9], "fall"), (98, [-4, 26, -9])], t)
    h["head"] = curve([(0, [0, 0, 0]), (7, [-6, -22, 0]), (18, [0, 6, 0]), (31, [0, -10, 0]), (42, [0, 18, 0]),
                       (50, [2, -4, 0]), (60, [0, 2, 2]), (70, [-3, 8, 7]), (84, [-10, 14, 29], "fall"),
                       (88, [-9, 11, 26]), (94, [-12, 16, 35], "fall"), (99, [-12, 15, 33])], t)
    h["skirt_on_hip"] = float(curve([(0, 0.0), (14, 0.0), (32, 1.0)], t))
    for s, side in (("l", -1), ("r", 1)):
        h["foot_" + s] = curve([(0, [0, 0, 0]), (14, [0, 0, 0]), (32, [side * 3, 46, 0])], t)
        # Auf den Fersen: der Knoechel liegt genau eine Schienbeinlaenge hinter dem Knie, leicht ansteigend -
        # so bleibt das Knie auf dem Stein, waehrend die Huefte daruebersinkt.
        h["heel_" + s] = heel_of_toe(w, s, h["foot_" + s])
        if t >= 36:
            h["knee_hold_" + s] = (np.array([side * 0.27, *KNEE[s]]), float(soft(36, 50, t)))

    # Der Stab: vor die rechte Schulter gesetzt, lehnt zu ihm; die Faust geht hoch an den Schaft.
    spot = np.array(STAFF_SPOT)
    foot = curve([(0, w.staff_foot), (8, w.staff_foot), (17, (w.staff_foot + spot) / 2 + [0, 0.12, 0]), (STAFF_SET, spot)], t)
    angle = float(curve([(0, 0.0), (10, 0.0), (26, 5.0), (35, 9.0), (42, 7.0), (54, 7.5), (74, 10.0, "fall"),
                         (79, 9.2), (86, 9.5), (94, 11.0, "fall"), (98, 10.6)], t))
    h["staff"] = (foot, np.array([0.0, 0.0, -1.0]), angle)
    h["grip_r"] = 1.0
    h["grip_l"] = 0.0
    h["grip_at_r"] = curve([(0, [0, 0, 0]), (14, [0, 0.0, 0]), (30, [0, 0.46, 0]), (56, [0, 0.46, 0]),
                            (76, [0, 0.41, 0], "fall"), (86, [0, 0.41, 0]), (94, [0, 0.36, 0], "fall")], t)
    # Links: Hand zur Trefferstelle an der Brust, faellt und pendelt aus.
    h["arm_l"] = curve([(0, [0, 0, 0]), (8, [-10, 16, 20]), (22, [20, -8, 104]), (46, [18, -8, 108]), (68, [6, 9, 12]),
                        (76, [28, 9, 16]), (84, [20, 9, 10]), (88, [23, 9, 12]), (96, [29, 10, 11], "fall"),
                        (104, [26, 10, 12])], t)
    h["arm_r"] = curve([(0, [0, 0, 0]), (8, [10, 5, 8])], t)
    h["elbow_r"] = (0.8, -1.0, 0.0)
    h["elbow_l"] = (-0.55, -1.0, -0.4)
    return h


def pose(w, h):
    """Je Teil (Drehung, Ort des Drehpunkts)."""
    p = w.p
    R = [np.eye(3)] * len(PARTS)
    at = [np.zeros(3)] * len(PARTS)

    def put(name, rotation, place):
        R[NR[name]] = rotation
        at[NR[name]] = place

    pelvis = turn(*h["pelvis"])
    root = p["torso"]
    middle = (p["thigh_l"] + p["thigh_r"]) / 2
    # Die Huefte fuehrt: das Becken sitzt darueber, egal wie es gedreht ist.
    pelvis_at = h["hip"] - pelvis @ (middle - root)

    def on_pelvis(name):
        return pelvis_at + pelvis @ (p[name] - root)

    torso = pelvis @ turn(*h["torso"])
    put("torso", torso, pelvis_at)

    def on(name, parent):
        return at[NR[parent]] + R[NR[parent]] @ (p[name] - p[parent])

    head = torso @ turn(*h["head"])
    put("head", head, on("head", "torso"))
    put("eyes", head, on("eyes", "head"))

    # Stab zuerst: die Faeuste richten sich nach ihm.
    foot, direction, angle = h["staff"]
    axis = np.cross([0, 1, 0], direction)
    staff = matrix(q_axis(axis, angle)) if angle else np.eye(3)
    pole_at = foot + staff @ (p["pole"] - w.staff_foot)
    put("pole", staff, pole_at)
    put("lantern", staff, pole_at + staff @ (p["lantern"] - p["pole"]))

    # Beine: Ferse gegeben, Knie nach vorn (vom Koerper aus).
    for s in ("l", "r"):
        hip = on_pelvis("thigh_" + s)
        target = h["heel_" + s]
        o = np.linalg.norm(p["shin_" + s] - p["thigh_" + s])
        u = np.linalg.norm(p["foot_" + s] - p["shin_" + s])
        forward = np.array([0.0, 0.0, 1.0])
        mix = h["knee_mix"]
        pole = pelvis @ (rest_pole(p, "thigh_" + s, "shin_" + s, "foot_" + s) * (1 - mix) + forward * mix)
        if mix > 0:
            # Beim Fallen weicht das Knie zu seinem Liegeplatz am Boden hin aus: so bleibt es dort, waehrend die Huefte
            # darueber wandert (kein Schwenk zur Seite).
            spot = np.array([np.sign(p["thigh_" + s][0]) * 0.26, 0.17, 0.55]) - (hip + target) / 2
            pole = pole * (1 - mix) + spot / np.linalg.norm(spot) * mix
        joint, end = two_links(hip, target, o, u, pole)
        hold = h.get("knee_hold_" + s)
        if hold is not None and hold[1] > 0:
            # Das aufliegende Knie bleibt liegen - bei fast ganz gefaltetem Bein springt die Loesung sonst.
            joint = joint * (1 - hold[1]) + hold[0] * hold[1]
            joint = hip + (joint - hip) / np.linalg.norm(joint - hip) * o
            end = joint + (target - joint) / np.linalg.norm(target - joint) * u
        upper = aim(pelvis, p["shin_" + s] - p["thigh_" + s], joint - hip)
        put("thigh_" + s, upper, hip)
        put("shin_" + s, aim(upper, p["foot_" + s] - p["shin_" + s], end - joint), joint)
        put("foot_" + s, turn(*h["foot_" + s]), end)

    # Der Wappenrock ist starr: er haengt an der Huefte und geht mit den Oberschenkeln - so schneidet er beim Knien nicht ein.
    legs = slerp(q_from_matrix(R[NR["thigh_l"]]), q_from_matrix(R[NR["thigh_r"]]), 0.5)
    skirt = matrix(slerp(q_from_matrix(pelvis), legs, 0.5))
    skirt_at = on("tabard", "torso")
    share = h["skirt_on_hip"]
    if share:
        axis = (on_pelvis("thigh_l") + on_pelvis("thigh_r")) / 2
        skirt_at = skirt_at * (1 - share) + (axis + matrix(legs) @ (p["tabard"] - middle)) * share
        skirt = matrix(slerp(q_from_matrix(skirt), legs, share))
    put("tabard", skirt, skirt_at)

    # Arme: Gelenkwinkel am Rumpf, rechts darueber der Griff am Stab.
    for s, side in (("l", -1), ("r", 1)):
        shoulder = on("upper_arm_" + s, "torso")
        o = np.linalg.norm(p["forearm_" + s] - p["upper_arm_" + s])
        u = np.linalg.norm(p["hand_" + s] - p["forearm_" + s])
        reach = max(0.9, np.linalg.norm(p["hand_" + s] - p["upper_arm_" + s]) / (o + u))
        forward, out, elbow = h["arm_" + s]
        upper = torso @ matrix(q_mul(q_axis((0, 0, 1), side * out), q_axis((1, 0, 0), -forward)))
        lower = upper @ matrix(q_axis((1, 0, 0), -elbow))
        target = shoulder + upper @ (p["forearm_" + s] - p["upper_arm_" + s]) + lower @ (p["hand_" + s] - p["forearm_" + s])
        on_staff = h["grip_" + s]     # 0..1: wie fest die Faust am Stab ist
        if on_staff > 0:
            stick = R[NR["pole"]]

            def grip_point(offset):
                return at[NR["pole"]] + stick @ (p["hand_r"] + [0, offset, 0] - p["pole"])

            # Wird der Weg weit, rutscht die Faust am Schaft ein Stueck auf die Schulter zu (stetig, hoechstens 18 cm);
            # was dann noch fehlt, bremst die weiche Reichweite ab.
            planned = float(h["grip_at_" + s][1])
            shaft = stick @ np.array([0.0, 1.0, 0.0])
            to_shoulder = float((shoulder - grip_point(0.0)) @ shaft)
            too_far = min(max((np.linalg.norm(grip_point(planned) - shoulder) - 0.92 * (o + u)) / 0.25, 0.0), 1.0)
            planned = planned + float(np.clip(to_shoulder - planned, -0.18, 0.18)) * too_far
            target = target * (1 - on_staff) + grip_point(planned) * on_staff
        anatomy = h["pole_mix"]
        bend = np.asarray(h["elbow_" + s], float)
        bend = bend / np.linalg.norm(bend)
        pole = torso @ (rest_pole(p, "upper_arm_" + s, "forearm_" + s, "hand_" + s) * (1 - anatomy) + bend * anatomy)
        for _ in range(6):
            joint, end = two_links(shoulder, target, o, u, pole, soft_from=reach)
            first = aim(torso, p["forearm_" + s] - p["upper_arm_" + s], joint - shoulder)
            second = aim(first, p["hand_" + s] - p["forearm_" + s], end - joint)
            hand = second
            if on_staff > 0:
                hand = matrix(slerp(q_from_matrix(second), q_from_matrix(R[NR["pole"]]), on_staff))
            low = (w.corners[NR["hand_" + s]] @ hand.T + end)[:, 1].min()
            low = min(low, (w.corners[NR["forearm_" + s]] @ second.T + joint)[:, 1].min())
            if low >= -0.002 or on_staff > 0.5:
                break
            target = target + np.array([0.0, -low, 0.0])
        put("upper_arm_" + s, first, shoulder)
        put("forearm_" + s, second, joint)
        put("hand_" + s, hand, end)

    return R, at


def lowest(w, R, at, names):
    return min((w.corners[NR[n]] @ R[NR[n]].T + at[NR[n]])[:, 1].min() for n in names)


def solve(w):
    """Bilder x Teile x 7."""
    raw = [pose(w, plan(w, t)) for t in range(TICKS + 1)]
    # Nichts im Boden: den Koerper so weit heben, wie sein tiefster Punkt darunter liegt, ueber die Zeit geglaettet.
    lift = np.array([max(0.0, -lowest(w, R, at, BODY)) for R, at in raw])
    lift = np.array([lift[max(0, i - 3):i + 4].max() for i in range(len(lift))])
    lift = np.convolve(np.pad(lift, 3, mode="edge"), np.ones(7) / 7, mode="valid")
    frames = np.zeros((TICKS + 1, len(PARTS), 7))
    for t in range(TICKS + 1):
        h = plan(w, t)
        h["hip"] = h["hip"] + np.array([0, lift[t], 0])
        R, at = pose(w, h)
        for i in range(len(PARTS)):
            frames[t, i] = [*at[i], *q_from_matrix(R[i])]
        # Fuesse, Stab und Rock einzeln auf den Boden bringen.
        for group in (["foot_l"], ["foot_r"], ["pole", "lantern"], ["tabard"]):
            low = lowest(w, R, at, group)
            if low < 0:
                for n in group:
                    frames[t, NR[n], 1] -= low
        # Vorzeichen der Quaternionen stetig halten
        if t:
            for i in range(len(PARTS)):
                if np.dot(frames[t, i, 3:], frames[t - 1, i, 3:]) < 0:
                    frames[t, i, 3:] *= -1
    return frames


def write(path, frames):
    with open(path, "wb") as f:
        f.write(b"WDT1")
        f.write(struct.pack("<ii", len(PARTS), len(frames)))
        for name in PARTS:
            f.write(struct.pack("<B", len(name)) + name.encode("ascii"))
        f.write(np.asarray(frames, "<f4").tobytes())


def write_sources(source):
    """SHA-256 und Groesse des gelesenen Modells (wie stairs_sources.sha256)."""
    with open(source, "rb") as f:
        data = f.read()
    with open(SOURCES, "w", encoding="ascii", newline="\n") as f:
        f.write("# sha256 size name - the model tools/models/warden_death.py built warden_death.bin from\n"
                f"{hashlib.sha256(data).hexdigest()} {len(data)} {os.path.basename(source)}\n")


def run(args):
    source = args[0] if len(args) > 0 else SOURCE
    target = args[1] if len(args) > 1 else TARGET
    frames = solve(Warden(source))
    write(target, frames)
    print(f"{target}: {len(frames)} Bilder, {len(PARTS)} Teile, {os.path.getsize(target)} Bytes")
    if os.path.abspath(target) == os.path.abspath(TARGET):  # ein Probelauf in eine andere Datei aendert die Notiz nicht
        write_sources(source)


if __name__ == "__main__":
    run(sys.argv[1:])
