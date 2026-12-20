"""Haltungen fuer Warden-Schlag und Fledermaus-Spucken (Probe #1026). Laeuft in Blender (Hintergrund).
Zeit in Ticks (60/s). Winkel in Grad. Dieselbe Rechnung wie Rig: Rahmen = Eltern x (T(p) R T(-p)).
Aufruf (aus dem Ordner des Skripts, siehe bauen.ps1):  blender -b --python render.py -- <tier> <ausgabeordner>
"""
import math
from mathutils import Matrix, Vector


def ease(x):
    x = max(0.0, min(1.0, x))
    return x * x * (3 - 2 * x)


def ease_in(x):
    x = max(0.0, min(1.0, x))
    return x * x * x


def ease_out(x):
    x = max(0.0, min(1.0, x))
    return 1 - (1 - x) ** 3


def lift(a):   # vorderes Ende nach oben (Drehung um -x), wie Rig.Lift
    return Matrix.Rotation(math.radians(-a), 4, "X")


def yaw(a):
    return Matrix.Rotation(math.radians(a), 4, "Y")


def roll(a):
    return Matrix.Rotation(math.radians(a), 4, "Z")


def about(p, r):
    return Matrix.Translation(p) @ r @ Matrix.Translation(-p)


# ---------------------------------------------------------------- Warden
# Drehpunkte (glTF, y oben, z vorn): in der Datei fehlen sie (alle Knoten ohne Verschiebung) - hier vorgeschlagen.
W_PIV = {
    "torso": Vector((0, 0.95, 0.10)), "gear": Vector((0, 0.95, 0.10)),
    "head": Vector((0, 1.90, 0.30)), "eyes": Vector((0, 1.90, 0.30)),
    "arm_l": Vector((-0.55, 1.78, 0.25)), "arm_r": Vector((0.60, 1.78, 0.25)),
    "pole": Vector((0.72, 1.20, 0.84)),
}
W_PARENT = {"torso": None, "gear": "torso", "head": "torso", "eyes": "head", "arm_l": "torso",
            "arm_r": "torso", "pole": "arm_r", "leg_l": None, "leg_r": None}
W_ORDER = ["torso", "gear", "head", "eyes", "arm_l", "arm_r", "pole", "leg_l", "leg_r"]

# Spalten: Rumpf vor(+)/zurueck(-) Neigung, Rumpf drehen, Kopf heben, Arm rechts heben, Arm rechts nach aussen,
#          Arm links heben, Stab zum Arm (Handgelenk heben), Koerper hoch (m), Koerper vor (m)
#          Keys: Zeit in Ticks seit Beginn des Ausholens
W_KEYS = [
    # t    lean  twist head armR  armRout armL  pole   dy     dz    prl  (pole = relativ zum Arm, prl = Stab nach aussen kippen)
    (0,    0,    0,     0,   0,    0,      0,    0,     0.00,  0.00,   0),   # Ruhe (Stab aufgestuetzt)
    (12,   -6,   4,     6,   14,    8,     14,   -18,   -0.03, -0.04,   0),   # Einatmen, Gewicht nach hinten
    (30,  -18,   10,    18,   70,   12,    40,  -128,   0.04,  -0.10, -6),   # Stab wandert hoch
    (44,  -28,   14,    26,  108,   14,    78,  -201,  0.10,  -0.16, -20),   # ueber den Kopf, Koerper im Hohlkreuz
    (52,  -31,   15,    28,  112,   16,    84,  -223,  0.12,  -0.18, -24),   # Haltepunkt (8 Ticks Stillstand, Zittern)
    (60,   34,  -10,   -22,   25,    8,    -6,  -160,  -0.04,  0.30,   0),   # Schlag 8 Ticks, beschleunigt; Treffer = Einschlag
    (64,   37,  -10,   -26,   25,    8,    -4,  -160,  -0.05,  0.31,   0),   # Rumpf federt nach (Stab steckt)
    (96,   34,   -6,   -26,   25,    8,    -4,  -160,  -0.04,  0.28,   0),   # Erholung 1: gebeugt, Kopf haengt, Stab steckt
    (116,  22,   -2,   -14,   22,    5,    -2,  -130,  -0.02,  0.16,   0),   # Stab wird herausgezogen
    (134,   8,    0,    -2,    8,    2,     0,   -30,  0.00,   0.04,   0),   # aufrichten, langsam
    (144,   0,    0,     0,    0,    0,     0,     0,  0.00,   0.00,   0),   # Ruhe
]


CURVES = {52: lambda x: ease_in(x) * 0.6 + x * x * 0.4}   # Schlag: beschleunigt bis zum Einschlag


def lerp_keys(keys, t):
    for a, b in zip(keys, keys[1:]):
        if t <= b[0]:
            k = CURVES.get(a[0], ease)((t - a[0]) / max(1e-6, b[0] - a[0]))
            return [x + (y - x) * k for x, y in zip(a[1:], b[1:])]
    return list(keys[-1][1:])


def warden_pose(t):
    """Gibt {teil: Matrix} (Rahmen in glTF-Raum) fuer t Ticks seit Beginn des Ausholens zurueck."""
    lean, twist, head, armr, armout, arml, pole, dy, dz, prl = lerp_keys(W_KEYS, t)
    if 44 <= t < 52:       # Zittern im Haltepunkt: das Spiel zeigt, dass gleich etwas kommt
        lean += 1.6 * math.sin((t - 44) * 1.6)
        armr += 1.5 * math.sin((t - 44) * 1.9)
    if 64 <= t <= 110:     # keuchendes Heben und Senken des Rumpfes
        lean += 1.8 * math.sin((t - 64) / 46 * 3 * math.pi) * min(1, (110 - t) / 14)
    local = {n: Matrix.Identity(4) for n in W_ORDER}
    local["torso"] = Matrix.Translation((0, dy, dz)) @ about(W_PIV["torso"], yaw(twist) @ lift(-lean))
    local["head"] = about(W_PIV["head"], lift(head - 0.0) @ yaw(-twist * 0.6))
    local["arm_r"] = about(W_PIV["arm_r"], lift(armr) @ roll(armout))
    local["arm_l"] = about(W_PIV["arm_l"], lift(arml) @ roll(6))
    local["pole"] = about(W_PIV["pole"], lift(pole) @ roll(prl))
    frames = {}
    for n in W_ORDER:
        p = W_PARENT[n]
        frames[n] = (frames[p] if p else Matrix.Identity(4)) @ local[n]
    # Beine bleiben stehen, nur der Koerper wandert (dy, dz): Fuesse auf dem Boden
    return frames


def warden_eye_glow(t):
    """0..1: Auge gluet ab Beginn des Ausholens, erlischt im Erholen (Vorschlag, im Spiel Tint wie bei der Fledermaus)."""
    if t <= 60:
        return ease(t / 20)
    return max(0.0, 1 - (t - 60) / 12)   # nach dem Einschlag verloescht das Auge in 12 Ticks


# ---------------------------------------------------------------- Fledermaus
B_PIV = {"body": Vector((0, 0, 0)), "head": Vector((0, 0.03, 0.09)), "jaw": Vector((0, 0.03, 0.22)),
         "wing_in_nx": Vector((-0.06, 0.02, 0.05)), "wing_in_px": Vector((0.06, 0.02, 0.05)),
         "wing_out_nx": Vector((-0.36, 0.06, 0.16)), "wing_out_px": Vector((0.36, 0.06, 0.16))}
B_PARENT = {"body": None, "head": "body", "jaw": "head", "wing_in_nx": "body", "wing_in_px": "body",
            "wing_out_nx": "wing_in_nx", "wing_out_px": "wing_in_px"}
B_ORDER = ["body", "head", "jaw", "wing_in_nx", "wing_in_px", "wing_out_nx", "wing_out_px"]

# Spalten wie BatAngles: Koerper, Kopf, Kiefer, innen hoch, aussen hoch, innen zurueck, aussen zurueck
HOVER = [15, 0, -12, 8, 4, 0, 0]
# Spuck-Ausholen (24 Ticks, Dauer wie heute), danach Spuck-Stoss und Erholen. Zeit seit Beginn des Ausholens.
B_KEYS = [
    # t   body head jaw  inUp outUp inBack outBack
    (0,   15,   0,  -12,  8,   4,    0,     0),     # Schweben, Fluegel in Schlagmitte
    (8,   42,  -22, -30,  28,  14,   0,     0),     # richtet sich auf, Kopf in den Nacken, Fluegel gehen auseinander
    (16,  62,  -34, -62,  14,   4,  -10,   -8),     # steil, Maul weit auf, Fluegel waagerecht gestreckt und STILL
    (24,  66,  -38, -70,  10,   2,  -12,   -10),    # letzter Zug, Zittern, Spuck-Zeitpunkt
    (27,  -8,   26, -20,  18,   8,   30,    30),    # Stoss: Kopf schnellt vor, Fluegel schlagen zurueck
    (36,  -20,  14, -10, -30,  -14,  12,    10),    # Rueckstoss: Koerper kippt nach vorn, Fluegel haengen schwer
    (54,   5,    4, -10, -12,  -6,    2,    2),     # fangen sich
    (66,  15,    0, -12,   8,   4,    0,     0),     # wieder Schweben
]


def bat_pose_from_angles(a, shiver=0.0):
    body, head, jaw, in_up, out_up, in_back, out_back = a
    local = {n: Matrix.Identity(4) for n in B_ORDER}
    local["body"] = about(B_PIV["body"], lift(body))
    local["head"] = about(B_PIV["head"], lift(head))
    local["jaw"] = about(B_PIV["jaw"], lift(jaw))

    def wing(inner, outer, side):
        # erst um die Laengsachse heben (z), dann nach hinten schwenken (y); links gespiegelt
        s = 1 if side > 0 else -1
        return (about(B_PIV["wing_in_%sx" % ("p" if side > 0 else "n")], yaw(s * in_back) @ roll(s * in_up)),
                about(B_PIV["wing_out_%sx" % ("p" if side > 0 else "n")], yaw(s * out_back) @ roll(s * out_up)))
    local["wing_in_px"], local["wing_out_px"] = wing(in_up, out_up, 1)
    local["wing_in_nx"], local["wing_out_nx"] = wing(in_up, out_up, -1)
    frames = {}
    for n in B_ORDER:
        p = B_PARENT[n]
        frames[n] = (frames[p] if p else Matrix.Identity(4)) @ local[n]
    return frames


def bat_pose(t, shiver_amp=0.0):
    a = lerp_keys(B_KEYS, t)
    return bat_pose_from_angles(a)


def bat_glow(t):
    if t <= 24:
        return 0.25 + 0.65 * (t / 24)
    return max(0.0, 0.9 * (1 - (t - 24) / 10))
