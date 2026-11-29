"""Runde 3 der Probe Gewehr und Donnerbuechse (Issue #839): Haltungen der Hand fuer lange Waffen in der Ich-Sicht.

Die Modelle sind gewaehlt und bleiben, wie sie sind (runde-2/gewehr-b-g2-schaftgriff.glb, runde-2/donner-a-g3-kolbenhals.glb).
Hier entsteht nur, wie die Stulpe die Waffe haelt und wie sich beides bewegt. Bausteine (Kamera, Durchgaenge, Schrift, Film)
kommen aus ../blatt.py. Gerechnet wird wie in WeaponPose (Core): Zeilenvektoren wie System.Numerics, Kameraraum x rechts,
y oben, z vorn (Meter), Dateiraum x = linke Seite der Waffe, y oben, z = Lauf. Eine Haltung ist
    Hand  = Spiegel(x) * RotZ(roll) * RotX(-(lift + Rueckstoss)) * RotY(yaw) * Translation(grip + Rueckstoss)
    Waffe = Sitz * Hand,  Sitz = RotX(-sitzLift) * Translation(sitz)   (Dateiraum: wo der Schaft in der Stulpe steckt)
    Unterarm wie im Spiel: kuerzeste Drehung um den Drehpunkt zur Schulter (WeaponPose.ForearmTurn).

Schritte (ohne Angabe alle ausser sitz):
    sitz    tastet den Sitz des Schafts in der Stulpe in 5-mm-Schritten ab (Regel 30) und nennt die Mitte des freien Fensters
    mass    prueft jede Haltung in allen Phasen ohne Bild: Durchstiche, Nahebene, Reichweite, Bildrand
    bilder  Ich-Sicht 854 x 480 je Haltung, Sitz aus zweiter Kamera, Phasenblatt
    filme   je Haltung ein Film (GIF, 30 Bilder je Sekunde, Echtzeit): Gehen mit Wiegen, Stehen, Schuss mit Rueckstoss
    beute   beide Modelle als Beute am Boden mit Schimmer (Regel 31), Standbild und Film
    blatt   Vergleichsblatt: links die Haltung aus Runde 1 (LONG_HOLD), daneben die neuen
Schreibt neben das Skript; Zahlen nach messwerte.json.

Aufruf: blender --background --python haltungen.py -- <fotos> [schritt ...]
<fotos>: Ordner mit dem Bild loot-shimmer-8m.png des Foto-Skripts (854 x 480). Ohne Zufall: zwei Laeufe liefern dieselben Bilder.
"""

import importlib.util
import json
import math
import os
import sys
import tempfile

import numpy as np

sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__))
_spec = importlib.util.spec_from_file_location("blatt", os.path.join(os.path.dirname(HERE), "blatt.py"))
B = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(B)
import bpy  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402
from mathutils.bvhtree import BVHTree  # noqa: E402
from psx import V, G, build_room, stone_textures  # noqa: E402

B.DESIGNS = [("gewehr", "b", "Gewehr b Dornbuechse, g2 Schaftgriff", "runde-2/gewehr-b-g2-schaftgriff.glb"),
             ("donner", "a", "Donnerbuechse a Glockenmaul, g3 Kolbenhals", "runde-2/donner-a-g3-kolbenhals.glb")]
B.KEYS = WEAPONS = [d[0] for d in B.DESIGNS]
B.OUT = OUT = HERE
TITLE = {"gewehr": "Gewehr (b Dornbuechse, g2 Schaftgriff)", "donner": "Donnerbuechse (a Glockenmaul, g3 Kolbenhals)"}
STEPS = B.ARGS[1:] or ["mass", "bilder", "filme", "beute", "blatt"]
PANEL, BONE, QUIET, GOLD = B.PANEL, B.BONE, B.QUIET, B.GOLD
W, H, FOCAL, EYE = B.W, B.H, B.FOCAL, B.EYE
TAN_V = math.tan(math.radians(B.FOV / 2))
TAN_H = TAN_V * W / H

# --- Werte des Spiels (nur gelesen: WeaponPose.cs, WeaponViews.cs) ----------------------------------------------------------
REACH = 0.30 / 0.5                         # WeaponPose.Reach / ShrinkTowardsEye: Grenze im ungeschrumpften Kameraraum
NEAR = 0.005 / 0.5                         # WeaponPose.NearPlane, ebenso
SHOULDER = np.array((0.40, -0.65, -0.20))  # WeaponPose.PistolShoulder (Kameraraum)
PIVOT = np.array((-0.063, -0.083, -0.126))  # Drehpunkt des Unterarms der Pistolenhand (Dateiraum)
PISTOL = dict(grip=(0.095, -0.08, 0.18), yaw=0.0, lift=0.0, roll=15.0)   # WeaponPose.Pistol in Ruhe
BOB, BOB_PER_METRE, WALK = 0.004, 0.3, 6.0  # WeaponViews.BobAmount, BobCyclesPerMetre; balance.json player.maxSpeed
FLASH_SECONDS, FLASH_TINT = 0.06, 4.0      # WeaponViews.FlashSeconds, Aufhellung des Muendungsfeuers

# --- der Entwurf ------------------------------------------------------------------------------------------------------------
# Sitz: Versatz der Waffe gegen die Stulpe im Dateiraum (x, oben, vorn in Metern) und Anheben der Muendung in Grad.
# Mitte des freien Fensters aus dem Schritt "sitz": der Kolben geht durch den Deckel der Stulpe und beruehrt keinen Stoff.
SEAT = {"gewehr": ((0.0, -0.075, 0.065), 0.0), "donner": ((0.0, -0.075, 0.035), 0.0)}

# Haltungen der Hand: grip = Ursprung der Stulpe im Kameraraum (m), yaw + = Muendung nach rechts, lift + = Muendung hoch,
# roll + = Oberseite neigt sich zur Bildmitte (alles Grad). Reihenfolge wie oben im Kopf.
POSES = {
    "gewehr": [
        dict(key="a", name="Kolbenhals", grip=(0.105, -0.050, 0.125), yaw=0.0, lift=4.0, roll=12.0),
        dict(key="b", name="Schulter", grip=(0.142, -0.058, 0.120), yaw=-8.0, lift=6.0, roll=6.0),
        dict(key="c", name="Huefte", grip=(0.112, -0.092, 0.105), yaw=-3.0, lift=3.0, roll=18.0),
    ],
    "donner": [
        dict(key="a", name="Kolbenhals", grip=(0.100, -0.055, 0.170), yaw=0.0, lift=4.0, roll=12.0),
        dict(key="b", name="Schulter", grip=(0.160, -0.070, 0.150), yaw=-9.0, lift=6.0, roll=6.0),
        dict(key="c", name="Huefte", grip=(0.120, -0.125, 0.190), yaw=-5.0, lift=7.0, roll=24.0),
    ],
}
REC = {"gewehr": "b", "donner": "b"}

# Rueckstoss (nur Darstellung): Versatz der Hand im Kameraraum und Anheben der Muendung bei vollem Ausschlag, Dauer in
# Sekunden, Nachschwingen (0 = Kurve des Spiels (1-u)^2; sonst faellt die Muendung kurz unter die Ruhelage).
RECOIL = {"gewehr": dict(shift=(0.0, 0.006, -0.045), lift=5.0, seconds=0.30, settle=0.0),
          "donner": dict(shift=(0.0, 0.016, -0.055), lift=12.0, seconds=0.42, settle=2.2)}
# Muendungsfeuer: das Teil "flash" der Pistole, an die Muendung versetzt (Dateiraum der Waffe) und vergroessert. Vorlaeufig.
MUZZLE = {"gewehr": ((0.0, 0.054, 0.372), 1.0), "donner": ((0.0, 0.060, 0.286), 1.6)}

FPS = 30
T_WALK, T_SHOT, T_END = 1.0, 1.5, 2.5      # Film: bis T_WALK gehen, dann stehen, bei T_SHOT der Schuss
STAT = {}


# --- Rechnen wie System.Numerics (Zeilenvektoren) ---------------------------------------------------------------------------

def rotx(deg):
    c, s = math.cos(math.radians(deg)), math.sin(math.radians(deg))
    return np.array([[1, 0, 0, 0], [0, c, s, 0], [0, -s, c, 0], [0, 0, 0, 1.0]])


def roty(deg):
    c, s = math.cos(math.radians(deg)), math.sin(math.radians(deg))
    return np.array([[c, 0, -s, 0], [0, 1, 0, 0], [s, 0, c, 0], [0, 0, 0, 1.0]])


def rotz(deg):
    c, s = math.cos(math.radians(deg)), math.sin(math.radians(deg))
    return np.array([[c, s, 0, 0], [-s, c, 0, 0], [0, 0, 1, 0], [0, 0, 0, 1.0]])


def trans(v):
    m = np.eye(4)
    m[3, :3] = v
    return m


MIRROR = np.diag([-1.0, 1, 1, 1])
F_IMPORT = Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, -1, 0, 0), (0, 0, 0, 1)))          # Blender-Import -> Dateiraum
C_WORLD = Matrix(((-1, 0, 0, EYE.x), (0, 0, -1, -EYE.z), (0, 1, 0, EYE.y), (0, 0, 0, 1)))  # Kameraraum -> Blender-Welt


def to_blender(row):
    return C_WORLD @ Matrix(row.T.tolist()) @ F_IMPORT


def from_blender(m):
    return np.array(C_WORLD.inverted() @ m @ F_IMPORT.inverted()).T


def apply(pts, row):
    return (np.c_[pts, np.ones(len(pts))] @ row)[:, :3]


def kick_curve(u, settle):
    """Ausschlag 1 beim Schuss, 0 am Ende. settle 0: wie im Spiel (1 - EaseOut)."""
    if u >= 1:
        return 0.0
    return (1 - u) ** 2 * (1 - settle * u)


def hand_row(pose, kick=0.0, rec=None, offset=(0.0, 0.0, 0.0)):
    shift = np.array(rec["shift"]) * kick if rec else np.zeros(3)
    lift = pose["lift"] + (rec["lift"] * kick if rec else 0.0)
    return MIRROR @ rotz(pose["roll"]) @ rotx(-lift) @ roty(pose["yaw"]) @ trans(np.array(pose["grip"]) + shift + np.array(offset))


def seat_row(weapon):
    t, lift = SEAT[weapon]
    return rotx(-lift) @ trans(t)


def shoulder_dir(row):
    d = (np.append(SHOULDER, 1.0) @ np.linalg.inv(row))[:3] - PIVOT
    return d / np.linalg.norm(d)


def forearm_row(row, rest):
    """WeaponPose.ForearmTurn: der Unterarm dreht sich um seinen Drehpunkt, bis er wieder zur Schulter zeigt."""
    a, b = shoulder_dir(rest), shoulder_dir(row)
    v, c = np.cross(a, b), float(np.dot(a, b))
    k = np.array([[0, -v[2], v[1]], [v[2], 0, -v[0]], [-v[1], v[0], 0]])
    r = np.eye(4)
    r[:3, :3] = (np.eye(3) + k + k @ k / (1 + c)).T                  # Zeilenform: a * r = b
    return trans(-PIVOT) @ r @ trans(PIVOT) @ row


# --- Netze im Dateiraum -----------------------------------------------------------------------------------------------------

def file_mesh(objs):
    verts, polys = [], []
    for o in objs:
        base = len(verts)
        for v in o.data.vertices:
            q = B.HOME[o.name] @ v.co
            verts.append((q.x, q.z, -q.y))
        polys += [[base + i for i in p.vertices] for p in o.data.polygons]
    return np.array(verts), polys


def tree(verts, polys):
    return BVHTree.FromPolygons([Vector(v) for v in verts], polys)


class Geo:
    """Alles, was die Pruefungen brauchen: Waffen, Stulpe (Stoff und Deckel getrennt), Unterarm."""

    def __init__(self, S):
        self.cuff_o = [o for o in S.hand if "cuff" in o.name]
        self.fore_o = [o for o in S.hand if "forearm" in o.name]
        assert self.cuff_o and self.fore_o, [o.name for o in S.hand]
        self.w = {k: file_mesh(S.m[k]) for k in WEAPONS}
        self.cv, cp = file_mesh(self.cuff_o)
        self.lid = [f for f in cp if abs(self.cv[f][:, 2].mean()) < 0.006 and self.cv[f][:, 2].max() > -0.001]
        self.cloth = [f for f in cp if f not in self.lid]
        assert len(self.lid) == 12, len(self.lid)
        self.cp = cp
        self.fv, self.fp = file_mesh(self.fore_o)
        self.t_cloth, self.t_lid, self.t_cuff = tree(self.cv, self.cloth), tree(self.cv, self.lid), tree(self.cv, cp)
        self.t_fore = tree(self.fv, self.fp)
        far = np.linalg.norm(self.fv - PIVOT, axis=1)
        self.sleeve_end = self.fv[far > 0.9 * far.max()]             # das offene Ende des Aermels zur Schulter hin


def seat_pairs(geo, weapon, seat, fore_turn=None):
    """Schnittpaare der Waffe im Sitz mit Stoff, Unterarm und Deckel (Dreieck gegen Dreieck, Dateiraum der Stulpe)."""
    wv, wp = geo.w[weapon]
    tw = tree(apply(wv, seat), wp)
    tf = geo.t_fore if fore_turn is None else tree(apply(geo.fv, fore_turn), geo.fp)
    return len(tw.overlap(geo.t_cloth)), len(tw.overlap(tf)), len(tw.overlap(geo.t_lid))


def gap_mm(geo, weapon, seat):
    """Kleinster Abstand zwischen Waffe und Stulpe in mm (0, wenn sie sich schneiden)."""
    wv, wp = geo.w[weapon]
    sv = apply(wv, seat)
    tw = tree(sv, wp)
    if tw.overlap(geo.t_cuff):
        return 0.0
    a = min(geo.t_cuff.find_nearest(Vector(v))[3] for v in sv)
    b = min(tw.find_nearest(Vector(v))[3] for v in geo.cv)
    return min(a, b) * 1000


# --- Schritt: Sitz abtasten (Regel 30) --------------------------------------------------------------------------------------

def step_sitz(S, geo):
    step = 0.005
    out = {}
    for k in WEAPONS:
        wv, wp = geo.w[k]
        for lift in (-10.0, 0.0, 10.0):
            xs, ys, zs = np.arange(-0.02, 0.0201, step), np.arange(-0.13, 0.0001, step), np.arange(-0.02, 0.1201, step)
            base = apply(wv, rotx(-lift))
            free = np.zeros((len(xs), len(ys), len(zs)), bool)
            depth = np.zeros(free.shape)
            for i, x in enumerate(xs):
                for j, y in enumerate(ys):
                    for n, z in enumerate(zs):
                        v = base + np.array((x, y, z))
                        tw = tree(v, wp)
                        if tw.overlap(geo.t_cloth) or tw.overlap(geo.t_fore) or not tw.overlap(geo.t_lid):
                            continue
                        free[i, j, n], depth[i, j, n] = True, -v[:, 2].min()
            # Luft: wie viele 5-mm-Schritte ein Sitz in jede Richtung verschoben werden kann und frei bleibt
            air, cur = np.zeros(free.shape, int), free.copy()
            while cur.any():
                air += cur
                pad = np.pad(cur, 1)
                nxt = cur.copy()
                for dx in (0, 1, 2):
                    for dy in (0, 1, 2):
                        for dz in (0, 1, 2):
                            nxt &= pad[dx:dx + free.shape[0], dy:dy + free.shape[1], dz:dz + free.shape[2]]
                cur = nxt
            deep = free & (depth >= 0.06)
            print(f"SITZ {k} Lift {lift:+.0f}: {int(free.sum())} freie Sitze, {int(deep.sum())} davon mindestens 60 mm tief")
            if not deep.any():
                continue
            score = np.where(deep, air * 1000 + depth * 1000, -1)
            for _ in range(3):
                i, j, n = np.unravel_index(score.argmax(), score.shape)
                print(f"    Sitz ({xs[i]:+.3f}, {ys[j]:+.3f}, {zs[n]:+.3f}): {depth[i, j, n] * 1000:.0f} mm tief, "
                      f"Luft {(air[i, j, n] - 1) * step * 1000:.0f} mm in jede Richtung")
                out.setdefault(k, []).append(dict(lift=lift, sitz=[round(float(xs[i]), 3), round(float(ys[j]), 3), round(float(zs[n]), 3)],
                                                  tief_mm=round(float(depth[i, j, n]) * 1000), luft_mm=int((air[i, j, n] - 1) * step * 1000)))
                score[i, j, n] = -1
        t, lift = SEAT[k]
        c, f, l = seat_pairs(geo, k, seat_row(k))
        print(f"SITZ {k} gewaehlt {t}, Lift {lift}: Stoff {c}, Unterarm {f}, Deckel {l} Paare")
    with open(os.path.join(OUT, "sitz-abtastung.json"), "w", encoding="utf-8") as fh:
        json.dump(out, fh, indent=1)


# --- Pruefungen je Phase ----------------------------------------------------------------------------------------------------

def rows_for(weapon, pose, kick=0.0, offset=(0.0, 0.0, 0.0)):
    """Zeilenmatrizen Datei -> Kamera fuer Stulpe, Waffe und Unterarm. pose 'r1' ist LONG_HOLD aus Runde 1 (ohne Sitz)."""
    if pose == "r1":
        hand = from_blender(B.held(weapon, True)) @ trans(offset)
        return hand, hand, hand, np.eye(4)
    rec = RECOIL[weapon]
    hand = hand_row(pose, kick, rec, offset)
    rest = hand_row(pose)
    seat = seat_row(weapon)
    return hand, seat @ hand, forearm_row(hand, rest), seat


def in_picture(p):
    z = np.maximum(p[:, 2], 1e-9)
    return (p[:, 2] > NEAR) & (np.abs(p[:, 0]) / z <= TAN_H) & (np.abs(p[:, 1]) / z <= TAN_V)


def check(geo, weapon, pose, kick=0.0, offset=(0.0, 0.0, 0.0)):
    hand, gun, fore, seat = rows_for(weapon, pose, kick, offset)
    wv, wp = geo.w[weapon]
    cw, cc, cf = apply(wv, gun), apply(geo.cv, hand), apply(geo.fv, fore)
    fore_turn = fore @ np.linalg.inv(hand)                           # Unterarm im Dateiraum der Stulpe
    cloth, forearm, lid = seat_pairs(geo, weapon, seat, fore_turn)
    # Nahebene: schneidet etwas das Bildfenster in der Nahebene, waere es im Bild aufgeschnitten
    q = [Vector((sx * TAN_H * NEAR, sy * TAN_V * NEAR, NEAR)) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    near = BVHTree.FromPolygons(q, [[0, 1, 2, 3]])
    cut = sum(len(tree(v, p).overlap(near)) for v, p in ((cw, wp), (cc, geo.cp), (cf, geo.fp)))
    pts = np.concatenate([cw, cc, cf])
    seen = in_picture(pts)
    reach = float(np.linalg.norm(pts[seen], axis=1).max()) if seen.any() else 0.0
    end = apply(geo.sleeve_end, fore)
    muzzle = cw[cw[:, 2].argmax()]
    return dict(stoff=cloth, unterarm=forearm, deckel=lid, nahebene=cut, reichweite=reach,
                aermelende_im_bild=bool(in_picture(end).any()),
                muendung_px=(round(W / 2 + muzzle[0] * FOCAL / muzzle[2]), round(H / 2 - muzzle[1] * FOCAL / muzzle[2])),
                kolben_z=float(cw[:, 2].min()))


def timeline(weapon):
    """Der Film Tick fuer Tick wie in WeaponViews: Wiegen beim Gehen, Ausklingen, Schuss. Liefert je Bild (Versatz, Ausschlag, Feuer)."""
    rec = RECOIL[weapon]
    phase, strength, out = 0.0, 1.0, []
    for tick in range(int(round(T_END * 60))):
        t = tick / 60
        walking = t < T_WALK
        strength += ((1.0 if walking else 0.0) - strength) * min(1.0, 8 / 60)
        if walking:
            phase += WALK / 60 * BOB_PER_METRE * 2 * math.pi
        s = strength if strength > 0.02 else 0.0
        off = (round(math.sin(phase) * BOB * s, 4), round(-abs(math.cos(phase)) * BOB * s, 4), 0.0)
        since = t - T_SHOT
        kick = round(kick_curve(since / rec["seconds"], rec["settle"]), 3) if since >= 0 else 0.0
        if tick % 2 == 0:
            out.append((off, kick, 0 <= since < FLASH_SECONDS))
    return out


def step_mass(S, geo):
    for k in WEAPONS:
        for pose in ["r1"] + POSES[k]:
            key = f"{k}-{pose if pose == 'r1' else pose['key']}"
            st = STAT.setdefault(key, {})
            hand, gun, _fore, seat = rows_for(k, pose)
            rest = check(geo, k, pose)
            st["ruhe"] = rest
            st["abstand_faust_schaft_mm"] = round(gap_mm(geo, k, seat), 1)
            st["stecktiefe_mm"] = round(max(0.0, -float(apply(geo.w[k][0], seat)[:, 2].min())) * 1000)
            if pose == "r1":
                x, y, z, roll, pitch = B.LONG_HOLD
                st["haltung"] = dict(name="Runde 1 (LONG_HOLD)", grip=[-x, y, z], yaw=0.0, lift=pitch, roll=roll)
                print(f"MASS {key}: Abstand Faust-Schaft {st['abstand_faust_schaft_mm']} mm, Stoff {rest['stoff']}, Unterarm {rest['unterarm']}, "
                      f"Deckel {rest['deckel']}, Reichweite {rest['reichweite'] * 0.5:.3f} (Grenze 0,30), Nahebene {rest['nahebene']}, "
                      f"Muendung {rest['muendung_px']}")
                continue
            lh = B.LONG_HOLD
            origin = apply(np.zeros((1, 3)), gun)[0]
            st["haltung"] = dict(name=pose["name"], grip=list(pose["grip"]), yaw=pose["yaw"], lift=pose["lift"], roll=pose["roll"],
                                 waffe_ursprung=[round(float(c), 4) for c in origin],
                                 versatz_waffe_gegen_long_hold_mm=[round((float(origin[0]) + lh[0]) * 1000), round((float(origin[1]) - lh[1]) * 1000),
                                                                   round((float(origin[2]) - lh[2]) * 1000)],
                                 drehung_gegen_long_hold=dict(yaw=pose["yaw"], lift=pose["lift"] + SEAT[k][1] - lh[4], roll=pose["roll"] - lh[3]))
            worst = dict(stoff=0, unterarm=0, nahebene=0, reichweite=0.0, aermelende_im_bild=False)
            st["reichweite_haltung"] = max(check(geo, k, pose, kk)["reichweite"] for kk in sorted({f[1] for f in timeline(k)}))
            frames = timeline(k) + [((sx * 0.025, sy * 0.025, 0.0), kk, False) for sx in (-1, 1) for sy in (-1, 1) for kk in (0.0, 1.0)]
            for off, kick, _fl in frames:                           # dazu: groesster Nachlauf (MaxTurnSway) in Ruhe und im Rueckstoss
                c = check(geo, k, pose, kick, off)
                for name in ("stoff", "unterarm", "nahebene", "reichweite"):
                    worst[name] = max(worst[name], c[name])
                worst["aermelende_im_bild"] |= c["aermelende_im_bild"]
            full = check(geo, k, pose, 1.0)
            st["alle_phasen"] = worst
            st["rueckstoss_voll"] = full
            print(f"MASS {key} {pose['name']}: Ursprung der Waffe {st['haltung']['waffe_ursprung']}, Steck {st['stecktiefe_mm']} mm, "
                  f"Ruhe Stoff {rest['stoff']} Unterarm {rest['unterarm']} Deckel {rest['deckel']}, Reichweite {rest['reichweite'] * 0.5:.3f}, "
                  f"Muendung {rest['muendung_px']}, Kolben z {rest['kolben_z']:.3f}; alle Phasen: Stoff {worst['stoff']}, "
                  f"Unterarm {worst['unterarm']}, Nahebene {worst['nahebene']}, Reichweite Haltung {st['reichweite_haltung'] * 0.5:.3f} / mit Wiegen und Nachlauf {worst['reichweite'] * 0.5:.3f}, "
                  f"Aermelende im Bild {worst['aermelende_im_bild']}; Rueckstoss: Muendung {full['muendung_px']}")


# --- Bilder ------------------------------------------------------------------------------------------------------------------

def backdrop():
    for path in (os.path.join(B.FOTOS, "loot-shimmer-8m-854x480", "loot-shimmer-8m.png"), os.path.join(B.FOTOS, "loot-shimmer-8m.png")):
        if os.path.exists(path):
            img = B.read(path)[..., :3]
            if img.shape[:2] == (H, W):
                return img
    print("BILD kein Spielfoto gefunden: Hintergrund ist die Nebelfarbe")
    return np.tile(np.array(B.FOG_COLOR, float), (H, W, 1))


class Shots:
    def __init__(self, S, geo):
        self.S, self.geo, self.back, self.thr, self.cache = S, geo, backdrop(), B.thr_of(H, W), {}
        self.flash = [o for o in bpy.data.objects if o.name.startswith("flash")]
        fv, _fp = file_mesh(self.flash)
        self.flash_base = np.array((fv[:, 0].mean(), fv[:, 1].mean(), fv[:, 2].min()))
        self.cam = (S.cam, G(EYE), G(EYE + V(0, 0, 1)), B.FOV, (W, H))

    def put(self, weapon, pose, kick, offset):
        hand, gun, fore, _seat = rows_for(weapon, pose, kick, offset)
        B.place(self.geo.cuff_o, to_blender(hand))
        B.place(self.geo.fore_o, to_blender(fore))
        B.place(self.S.m[weapon], to_blender(gun))
        return gun

    def frame(self, weapon, pose, kick=0.0, offset=(0.0, 0.0, 0.0), flash=False, masks=False):
        key = (weapon, pose if pose == "r1" else pose["key"], kick, tuple(offset), flash)
        if key in self.cache and not masks:
            return self.cache[key]
        S = self.S
        gun = self.put(weapon, pose, kick, offset)
        p = B.passes(S.m[weapon] + S.hand, *self.cam)
        col = B.finish(p["base"] * p["light"] * B.lantern(p["d"]), p["d"], self.thr)
        img = np.where(p["cov"][..., None], col, self.back)
        if flash:
            at, scale = MUZZLE[weapon]
            m = trans(-self.flash_base) @ np.diag([scale, scale, scale, 1.0]) @ trans(at) @ gun
            B.place(self.flash, to_blender(m))
            pf = B.passes(self.flash, *self.cam)
            lit = pf["cov"] & (pf["d"] < np.where(p["cov"], p["d"], 1e9))
            glow = B.finish(np.clip(pf["base"] * FLASH_TINT, 0, 255), pf["d"], self.thr)
            img = np.where(lit[..., None], glow, img)
            B.place(self.flash, B.AWAY)
        out = img
        if masks:
            pw = B.passes(S.m[weapon], *self.cam)
            wm = pw["cov"] & p["cov"] & (np.abs(pw["d"] - p["d"]) < 1e-4)
            out = (img, p["cov"], wm)
        else:
            self.cache[key] = img
        B.place(S.m[weapon] + S.hand, B.AWAY)
        return out


def picture_stats(cov, wm):
    ys, xs = np.nonzero(cov)
    box = cov[H // 2 - 80:H // 2 + 80, W // 2 - 80:W // 2 + 80]
    dist = float(np.hypot(xs + 0.5 - W / 2, ys + 0.5 - H / 2).min())
    edges = [n for n, hit in (("oben", cov[0].any()), ("unten", cov[-1].any()), ("links", cov[:, 0].any()), ("rechts", cov[:, -1].any())) if hit]
    return dict(waffe_anteil_prozent=round(100 * wm.mean(), 2), stulpe_anteil_prozent=round(100 * (cov & ~wm).mean(), 2),
                fadenkreuz_frei_prozent=round(100 * (1 - box.mean()), 1), abstand_bildmitte_px=round(dist),
                bild_x=[int(xs.min()), int(xs.max())], bild_y=[int(ys.min()), int(ys.max())], raender=edges)


def caption(img, lines, col=BONE):
    img = img.copy()
    for i, s in enumerate(lines):
        B.text(img, s, 9, 7 + i * 14, (0, 0, 0), 1)
        B.text(img, s, 8, 6 + i * 14, col if i == 0 else BONE, 1)
    return img


def step_bilder(S, geo, shots):
    os.makedirs(os.path.join(OUT, "ansichten"), exist_ok=True)
    for k in WEAPONS:
        for pose in ["r1"] + POSES[k]:
            pk = pose if pose == "r1" else pose["key"]
            key = f"{k}-{pk}"
            img, cov, wm = shots.frame(k, pose, masks=True)
            st = STAT.setdefault(key, {})
            st["bild"] = picture_stats(cov, wm)
            name = f"{key}-{'long-hold-runde-1' if pose == 'r1' else pose['name'].lower()}-ich-sicht-854x480.png"
            B.save(img, name, os.path.join(OUT, "ansichten"))
            st["bild"]["datei"] = "ansichten/" + name
            print(f"BILD {key}: {st['bild']}")
            if pose != "r1":
                _i, cov1, wm1 = shots.frame(k, pose, kick=1.0, masks=True)
                st["bild_rueckstoss"] = picture_stats(cov1, wm1)
        # Regel 30: der Sitz aus einer zweiten Kamera, Stulpe und Waffe ohne Haltung
        seat = seat_row(k)
        B.place(geo.cuff_o + geo.fore_o, Matrix())
        B.place(S.m[k], F_IMPORT.inverted() @ Matrix(seat.T.tolist()) @ F_IMPORT)
        tiles = []
        for label, d in (("von links", V(1, 0.25, 0.35)), ("von oben", V(0.15, 1, 0.1)), ("von vorn unten", V(0.5, -0.5, 1))):
            c = V(0, -0.03, 0.02)
            p = B.passes(S.m[k] + S.hand, S.cam, G(c + d.normalized() * 0.8), G(c), 33, (400, 300))
            t = np.where(p["cov"][..., None], p["base"] * p["light"], np.array(PANEL, float))
            B.text(t, f"{TITLE[k]}: Sitz {label}", 6, 4, BONE, 1)
            tiles.append(t)
        sheet = np.concatenate(tiles, axis=1)
        B.save(sheet, f"sitz-{k}-zweite-kamera.png", os.path.join(OUT, "ansichten"))
        B.place(S.m[k] + S.hand, B.AWAY)


def step_filme(S, geo, shots):
    os.makedirs(os.path.join(OUT, "filme"), exist_ok=True)
    os.makedirs(os.path.join(OUT, "einzelbilder"), exist_ok=True)
    shot = int(round(T_SHOT * FPS))
    for k in WEAPONS:
        line = timeline(k)
        strips = []
        for pose in POSES[k]:
            key = f"{k}-{pose['key']}"
            frames, near, free = [], 1e9, 100.0
            for off, kick, fl in line:
                frames.append(shots.frame(k, pose, kick, off, fl))
            name = f"{key}-{pose['name'].lower()}"
            B.gif((caption(f, [f"{TITLE[k]}: Haltung {pose['key']} {pose['name']}"], GOLD if REC[k] == pose["key"] else BONE) for f in frames),
                  W, H, os.path.join(OUT, "filme", f"{name}.gif"), FPS)
            picks = [(0, "gehen"), (shot - 1, "ruhe"), (shot, "schuss"), (shot + 2, "nach-2-bildern"), (shot + 4, "nach-4-bildern"), (shot + 8, "nach-8-bildern")]
            for i, tag in picks:
                B.save(frames[i], f"{name}-bild-{i:02d}-{tag}.png", os.path.join(OUT, "einzelbilder"))
            row = np.concatenate([caption(frames[i], [f"{pose['key']} {pose['name']}: {tag} (Bild {i}, {i / FPS:.2f} s)"])[::2, ::2] for i, tag in picks[1:]], axis=1)
            strips.append(row)
            STAT.setdefault(key, {})["film"] = f"filme/{name}.gif"
        B.save(np.concatenate(strips, axis=0), f"phasen-{k}.png")


# --- Schritt: Beute am Boden mit Schimmer (Regel 31) ------------------------------------------------------------------------

LOOT = ["gewehr", "pistol", "donner"]
LOOT_LABEL = ["Gewehr b g2", "Pistole (Bestand)", "Donnerbuechse a g3"]
LOOT_GAP = 1.1


def step_beute(S):
    """Wie step_beute in ../blatt.py (dieselben Werte des Schimmers), fuer die zwei gewaehlten Modelle neben der Pistole."""
    S.clear()
    stone = os.path.join(tempfile.gettempdir(), "b839_stein")
    os.makedirs(stone, exist_ok=True)
    room = build_room(stone_textures(stone), half=3.4)
    n = len(LOOT)
    xs_w = [((n - 1) / 2 - i) * LOOT_GAP for i in range(n)]            # links im Bild = +x
    mids = {}
    for k in LOOT:
        pts = B.world_points(S.m[k])
        mids[k] = Vector((pts.min(0) + pts.max(0)) / 2)
    cam_args = (S.cam, G(EYE), G(EYE + V(0, 0, 1)), B.FOV, (W, H))
    r = B.passes(list(room), *cam_args)
    room_col, room_d = r["base"] * r["light"] * B.lantern(r["d"]), np.where(r["cov"], r["d"], 100.0)
    thr = B.thr_of(H, W)
    ys, xs = np.mgrid[0:H, 0:W]
    slope = (H / 2 - (ys + 0.5)) / FOCAL
    dz = np.where(slope < -1e-6, (B.LIFT - EYE.y) / np.minimum(slope, -1e-6), 1e6)
    fx = (W / 2 - (xs + 0.5)) / FOCAL * dz
    fd = np.sqrt(fx * fx + (EYE.y - B.LIFT) ** 2 + dz * dz)
    owner, best, part = np.full((H, W), n), np.full((H, W), 1e9), np.zeros((H, W))
    for j, x in enumerate(xs_w):
        rr = np.hypot(fx - x, dz - B.LOOT_DIST)
        mine = (rr < B.RINGS[-1][0]) & (rr < best)
        pr = np.zeros((H, W))
        for radius, share in reversed(B.RINGS):
            pr = np.where(rr < radius, share, pr)
        owner, best, part = np.where(mine, j, owner), np.where(mine, rr, best), np.where(mine, pr, part)
    cx = [W / 2 - x * FOCAL / B.LOOT_DIST for x in xs_w]
    zone = np.abs(xs[..., None] - np.array(cx)[None, None, :]).argmin(2)
    fps, turn = B.FPS, B.TURN
    frames_n = int(round(2 * turn * fps))
    weapons = [o for k in LOOT for o in S.m[k]]
    y0, y1 = 200, 460

    def frame(f):
        t = f / fps
        tier = B.TIERS[(f * 4 // frames_n) % 4]
        col_t = np.array(tier[1], float)
        lv, sh = np.zeros(n + 1), np.zeros(n + 1)
        for j, k in enumerate(LOOT):
            ph = ((j * 3 + 1) / (2 * math.pi)) % 1.0                 # LootShimmer.Phase(id)
            lv[j] = round(B.wave(t + ph * B.P_FLASH, B.P_FLASH) * 7) / 7
            sh[j] = (B.SHARE[0] + round(B.wave(t + ph * B.P_GLOW, B.P_GLOW) * (B.SHARE[1] - B.SHARE[0]))) / 16 * tier[2]
            bob = B.BOB * math.sin(2 * math.pi * (t / (turn / 2) + ph))
            B.place(S.m[k], Matrix.Translation(G(V(xs_w[j], B.BOX + 0.06 + bob, EYE.z + B.LOOT_DIST)))
                    @ Matrix.Rotation(2 * math.pi * (t / turn + ph), 4, "Z") @ Matrix.Translation(-mids[k]))
        p = B.passes(weapons, *cam_args)
        col, d = room_col.copy(), room_d.copy()
        dots = (thr < part * sh[owner]) & (fd < d)
        col, d = np.where(dots[..., None], col_t, col), np.where(dots, fd, d)
        fl = (B.FLASH[0] + (B.FLASH[1] - B.FLASH[0]) * lv[zone])[..., None]
        wcol = (p["base"] * (1 - fl) + col_t * fl) * p["light"] * B.lantern(p["d"], lv[zone])
        m = p["cov"] & (p["d"] < d)
        col, d = np.where(m[..., None], wcol, col), np.where(m, p["d"], d)
        for j in range(n):
            ph = ((j * 3 + 1) / (2 * math.pi)) % 1.0
            for i in range(9):
                u = (t / B.P_SPARK + i / 9 + ph) % 1.0
                if u >= 0.75:
                    continue
                a, rad, size = math.radians(137.5 * i + 90.0 * u), 0.20 + 0.02 * ((i * 7) % 5), (0.03 if u < 0.375 else 0.02)
                X, Y, Z = xs_w[j] + rad * math.cos(a), 0.06 + 0.75 * u, B.LOOT_DIST + rad * math.sin(a)
                px, py, hh = W / 2 - X * FOCAL / Z, H / 2 - (Y - EYE.y) * FOCAL / Z, size * FOCAL / Z / 2
                a0, a1, b0, b1 = math.ceil(px - hh - 0.5), math.floor(px + hh - 0.5), math.ceil(py - hh - 0.5), math.floor(py + hh - 0.5)
                if a1 < a0 or b1 < b0 or a0 < 0 or b0 < 0 or a1 >= W or b1 >= H:
                    continue
                dd = math.sqrt(X * X + (Y - EYE.y) ** 2 + Z * Z)
                sl = (slice(b0, b1 + 1), slice(a0, a1 + 1))
                mm = dd < d[sl]
                col[sl], d[sl] = np.where(mm[..., None], col_t, col[sl]), np.where(mm, dd, d[sl])
        return B.finish(col, d, thr), tier[0]

    def label(img, tier, top):
        for j, s in enumerate(LOOT_LABEL):
            B.text(img, s, int(cx[j]) - B.FONT.width(s) // 2, top, BONE, 1)
        B.text(img, f"Beute am Boden, Stufe {tier}: Aufleuchten, Bodenschein, Funken (Abstand 3,6 m)", 8, top + 14, QUIET, 1)
        return img

    def film():
        for f in range(frames_n):
            img, tier = frame(f)
            if f % (frames_n // 4) == round(frames_n * 0.055):      # lange Waffen stehen dann quer zum Blick
                B.save(label(img.copy(), tier, 430), f"beute-{tier.lower()}-854x480.png", os.path.join(OUT, "ansichten"))
                B.save(B.big(label(img[280:440].copy(), tier, 132)[:, 187:667], 2), f"beute-{tier.lower()}-nah-2fach.png", os.path.join(OUT, "ansichten"))
            yield label(img[y0:y1].copy(), tier, y1 - y0 - 30)
    B.gif(film(), W, y1 - y0, os.path.join(OUT, "beute-runde-3.gif"), fps)
    S.clear()
    for o in room:
        o.hide_render = True


# --- Schritt: Vergleichsblatt -----------------------------------------------------------------------------------------------

def step_blatt():
    pad, cw, ch, cap = 12, W // 2, H // 2, 92
    sheet = np.tile(np.array(PANEL, float), (60 + 2 * (ch + cap + 34), 4 * cw + 5 * pad, 1))
    B.text(sheet, "Runde 3: Haltungen der Hand fuer Gewehr und Donnerbuechse (Issue #839)", pad, 8, BONE, 2)
    B.text(sheet, "Links die Haltung aus Runde 1 (LONG_HOLD), daneben die neuen. Golden = Empfehlung. Bilder halbe Groesse (854 x 480 unter ansichten/).", pad, 34, QUIET, 1)
    for r, k in enumerate(WEAPONS):
        top = 60 + r * (ch + cap + 34)
        B.text(sheet, TITLE[k], pad, top, BONE, 2)
        for c, pose in enumerate(["r1"] + POSES[k]):
            pk = pose if pose == "r1" else pose["key"]
            st = STAT[f"{k}-{pk}"]
            x, y = pad + c * (cw + pad), top + 26
            B.paste(sheet, B.read(os.path.join(OUT, st["bild"]["datei"]))[::2, ::2, :3], x, y)
            hp, b, ru = st["haltung"], st["bild"], st["ruhe"]
            head = "Runde 1: LONG_HOLD" if pose == "r1" else f"{pk} {pose['name']}"
            lines = [head,
                     f"Hand ({hp['grip'][0]:+.3f}, {hp['grip'][1]:+.3f}, {hp['grip'][2]:+.3f}) m, yaw {hp['yaw']:+.0f}, lift {hp['lift']:+.0f}, roll {hp['roll']:+.0f}",
                     f"Faust-Schaft {st['abstand_faust_schaft_mm']:.0f} mm, steckt {st['stecktiefe_mm']} mm, Stoff {ru['stoff']} Unterarm {ru['unterarm']} Paare",
                     f"Waffe {b['waffe_anteil_prozent']:.1f} % des Bildes, Stulpe {b['stulpe_anteil_prozent']:.1f} %",
                     f"Fadenkreuz 160 x 160: {b['fadenkreuz_frei_prozent']:.0f} % frei, Bildmitte {b['abstand_bildmitte_px']} px",
                     f"Reichweite {ru['reichweite'] * 0.5:.3f} m (Grenze 0,300)"]
            for i, s in enumerate(lines):
                B.text(sheet, s, x, y + ch + 4 + i * 14, (GOLD if pose != "r1" and REC[k] == pk else BONE) if i == 0 else QUIET, 1)
    B.save(sheet, "vergleichsblatt-runde-3.png")


def main():
    stat_path = os.path.join(OUT, "messwerte.json")
    if os.path.exists(stat_path):
        with open(stat_path, encoding="utf-8") as fh:
            STAT.update(json.load(fh))
    S = B.Stage()
    S.clear()
    geo = Geo(S)
    # Gegenprobe der Rechnung: die Haltung der Pistole aus diesem Skript deckt sich mit der aus ../blatt.py
    assert np.allclose(np.array(to_blender(hand_row(PISTOL))), np.array(B.held("pistol", False)), atol=1e-6)
    shots = None
    for step in STEPS:
        if step == "sitz":
            step_sitz(S, geo)
        elif step == "mass":
            step_mass(S, geo)
        elif step in ("bilder", "filme"):
            shots = shots or Shots(S, geo)
            (step_bilder if step == "bilder" else step_filme)(S, geo, shots)
        elif step == "beute":
            step_beute(S)
        elif step == "blatt":
            step_blatt()
        else:
            raise SystemExit(f"unbekannter Schritt: {step}")
    with open(stat_path, "w", encoding="utf-8") as fh:
        json.dump(STAT, fh, indent=1, ensure_ascii=False, default=lambda o: o.item() if hasattr(o, "item") else list(o))
    print("fertig:", ", ".join(STEPS))


main()
