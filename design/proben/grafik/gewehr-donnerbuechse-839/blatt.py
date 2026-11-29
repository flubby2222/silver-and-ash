"""Bilder zu den Probestuecken Gewehr und Donnerbuechse (Issue #839).

Liest die sechs glb aus entwuerfe.py (muss vorher gelaufen sein) und die Modelle des Spiels (Pistole, Stulpe, Pflockarmbrust)
und schreibt nach ansichten/:
    <entwurf>-<vorn|seite|hinten|schraeg>.png   vier Blickwinkel je Entwurf, alle im selben Massstab (400 x 300)
    <entwurf>-ich-sicht-854x480.png             in der Hand, auf einem Foto des Spiels (Haltung der Pistole: WeaponPose.Pistol)
    bestand-pistole-ich-sicht-854x480.png       die Pistole mit demselben Verfahren (Gegenprobe: stimmt mit dem Spiel ueberein)
    massstab-bestand.png                        alle Entwuerfe neben Pistole und Pflockarmbrust, ein Massstab (Regel 29)
    beute-standbild-854x480.png, beute.gif      als Beute am Boden mit Schimmer (Aufleuchten, Bodenschein, Funken; Regel 31)
    hud-drehlagen.png, hud-dreh.gif             Bauart A "Kreisel" in 32 x 24: vier Drehlagen und Film, neben der Pistole
und daneben vergleichsblatt.png (alle Entwuerfe a, b, c nebeneinander, beschriftet).

Aufruf: blender --background --python blatt.py -- <fotos> [schritt ...]
<fotos>: Ordner mit Bildern des Foto-Skripts (docs/foto-skript.md), gebraucht werden die Szenen loot-shimmer-8m (Bild ohne HUD)
. Schritte (ohne Angabe alle): ansichten, ich, beute, hud, blatt.
Ohne Zufall: zwei Laeufe liefern dieselben Bilder.
"""

import math
import os
import shutil
import subprocess
import sys
import tempfile

import numpy as np

sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(HERE))))
MODELS = os.path.join(ROOT, "assets", "models")
sys.path.insert(0, os.path.join(ROOT, "tools", "models"))
sys.path.insert(0, os.path.join(ROOT, "design", "proben", "grafik", "schrift"))
import bpy  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402
from mathutils.bvhtree import BVHTree  # noqa: E402
import psx  # noqa: E402
from psx import (V, G, FOG_COLOR, FOG_START, FOG_END, LANTERN_MINIMUM, BAYER4, MATS, setup_render, camera, render_passes, compose,  # noqa: E402
                 save_png, load_png, pass_material, write_light, stone_textures, build_room)
import schrift as SCHRIFT  # noqa: E402

FONT = SCHRIFT.font_a()
ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
FOTOS = ARGS[0] if ARGS else os.path.join(HERE, "fotos")
STEPS = ARGS[1:] or ["ansichten", "ich", "beute", "hud", "blatt"]
OUT = os.path.join(HERE, "ansichten")

DESIGNS = [  # Schluessel, Buchstabe, Name, Datei, Dreiecke
    ("gewehr-a", "a", "Jaegerbuechse", "gewehr-a-jaegerbuechse.glb"),
    ("gewehr-b", "b", "Dornbuechse", "gewehr-b-dornbuechse.glb"),
    ("gewehr-c", "c", "Fernrohrbuechse", "gewehr-c-fernrohrbuechse.glb"),
    ("donner-a", "a", "Glockenmaul", "donner-a-glockenmaul.glb"),
    ("donner-b", "b", "Wolfsrachen", "donner-b-wolfsrachen.glb"),
    ("donner-c", "c", "Sargnagel", "donner-c-sargnagel.glb"),
]
KEYS = [d[0] for d in DESIGNS]
REC = ("gewehr-a", "donner-a")            # Empfehlung je Waffe (im Vergleichsblatt golden)
PANEL, BONE, QUIET, GOLD = (22, 19, 30), (216, 210, 192), (140, 148, 115), (214, 170, 64)

EYE = V(0, 1.6, -6.0)
W, H = 854, 480
FOV = 70.0
FOCAL = (H / 2) / math.tan(math.radians(FOV / 2))
GRIP = (-0.095, -0.08, 0.18)              # WeaponPose.PistolGrip (Spielachsen dieses Skripts: rechts im Bild = -x)
ROLL = 15.0                               # WeaponPose.PistolRollDegrees: die Oberseite neigt sich zur Bildmitte
AWAY = Matrix.Translation(G(V(0, -40, 0)))
HOME = {}


# --- Modelle und Bilder ---------------------------------------------------------------------------------------------------

def load(name, tag, base=HERE, smooth=False):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=os.path.join(base, name))
    objs = [o for o in bpy.data.objects if o not in before and o.type == "MESH"]
    keep = []
    for o in objs:
        image = next(n.image for n in o.active_material.node_tree.nodes if n.type == "TEX_IMAGE")
        o.data.materials.clear()
        o.data.materials.append(pass_material(f"{tag}_{o.name}", image))
        o["smooth"] = smooth
        HOME[o.name] = o.matrix_world.copy()
        if o.name.startswith("flash"):
            o.matrix_world = AWAY
        else:
            keep.append(o)
    return keep


def place(objs, matrix):
    for o in objs:
        o.matrix_world = matrix @ HOME[o.name]
    bpy.context.view_layer.update()
    for o in objs:
        write_light(o)


def world_points(objs):
    return np.array([(HOME[o.name] @ v.co)[:] for o in objs for v in o.data.vertices])


def aim_up(cam, loc, target, up):
    zc = -(target - loc).normalized()
    xc = up.cross(zc).normalized()
    yc = zc.cross(xc)
    cam.location = loc
    cam.rotation_euler = Matrix(((xc.x, yc.x, zc.x), (xc.y, yc.y, zc.y), (xc.z, yc.z, zc.z))).to_euler()


def passes(visible, cam, loc, target, fov, size):
    """Durchgaenge von oben nach unten: Grundfarbe 0..255, Licht, Entfernung, Deckung."""
    setup_render(*size)
    cam.data.type = "PERSP"
    cam.data.sensor_fit = "VERTICAL"
    cam.data.angle = math.radians(fov)
    aim_up(cam, loc, target, G(V(0, 1, 0)))
    p = render_passes("b839", visible)
    return {"base": p["base"][::-1, :, :3] * 255, "light": p["light"][::-1, :, :1], "d": p["dist"][::-1, :, 0], "cov": p["base"][::-1, :, 3] > 0.5}


def lantern(d, glow=0.0):
    return np.maximum(1 - (1 - LANTERN_MINIMUM) * np.clip(d / FOG_END, 0, 1), glow)[..., None]


def thr_of(h, w):
    ys, xs = np.mgrid[0:h, 0:w]
    return BAYER4[ys % 4, xs % 4]


def finish(col, d, thr):
    """Nebel, dann 15 Bit mit 4x4-Koernung (wie compose 'spiel')."""
    t = np.clip((d - FOG_START) / (FOG_END - FOG_START), 0, 1)
    fog = (t * t * (3 - 2 * t))[..., None]
    col = col * (1 - fog) + np.array(FOG_COLOR) * fog
    return np.clip(np.floor((col + (thr[..., None] - 0.5) * 8) / 8) * 8 + 4, 0, 255)


def save(img, name, folder=None):
    save_png(np.asarray(img, float)[::-1], os.path.join(folder or OUT, name))


def read(path):
    return load_png(path)[::-1].copy()


def foto(szene, was=""):
    return read(os.path.join(FOTOS, f"{szene}-854x480", f"{szene}{was}.png"))


def text(img, s, x, y, col=BONE, scale=1):
    s = "".join(ch if FONT.has(ch) else "?" for ch in s)
    for px, py in FONT.layout(s):
        X, Y = x + px * scale, y + (py + 8) * scale
        if 0 <= X and X + scale <= img.shape[1] and 0 <= Y and Y + scale <= img.shape[0]:
            img[Y:Y + scale, X:X + scale] = col
    return FONT.width(s) * scale


def paste(sheet, img, x, y):
    h, w = min(img.shape[0], sheet.shape[0] - y), min(img.shape[1], sheet.shape[1] - x)
    sheet[y:y + h, x:x + w] = img[:h, :w]


def big(a, f):
    return np.repeat(np.repeat(a, f, axis=0), f, axis=1)


def gif(frames, w, h, path, fps):
    raw = os.path.join(tempfile.gettempdir(), "b839_film.rgb")
    n = 0
    with open(raw, "wb") as f:
        for fr in frames:
            assert fr.shape == (h, w, 3), fr.shape
            f.write(np.ascontiguousarray(np.clip(fr, 0, 255).astype(np.uint8)).tobytes())
            n += 1
    vf = "split[a][b];[a]palettegen=max_colors=256:stats_mode=full:reserve_transparent=0[p];[b][p]paletteuse=dither=none:diff_mode=rectangle"
    subprocess.run([shutil.which("ffmpeg"), "-y", "-loglevel", "error", "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{w}x{h}", "-r", str(fps),
                    "-i", raw, "-vf", vf, "-loop", "0", path], check=True)
    os.remove(raw)
    print(f"Film: {path} ({n} Bilder, {n / fps:.1f} s, {os.path.getsize(path) // 1024} KB)")


class Stage:
    def __init__(self):
        bpy.ops.wm.read_factory_settings(use_empty=True)
        MATS.clear()
        os.makedirs(OUT, exist_ok=True)
        self.m = {k: load(f, k) for k, _b, _n, f in DESIGNS}
        self.m["pistol"] = load("pistol.glb", "pistol", MODELS, smooth=True)
        self.m["crossbow"] = load("stake_crossbow_loaded.glb", "crossbow", MODELS)
        self.hand = load("pistol_hand.glb", "pistolh", MODELS, smooth=True)
        self.cam = camera()
        self.all = [o for objs in self.m.values() for o in objs] + self.hand
        self.tris = {k: sum(len(p.vertices) - 2 for o in objs for p in o.data.polygons) for k, objs in self.m.items()}

    def clear(self):
        place(self.all, AWAY)


# --- Schritt: vier Blickwinkel und Massstab ------------------------------------------------------------------------------

VIEWS = {"seite": V(-1, 0.08, 0), "vorn": V(0, 0.15, 1), "hinten": V(0, 0.2, -1), "schraeg": V(-0.55, 0.70, -0.75)}


def view(S, objs, centre, direction, size=(400, 300), dist=1.0):
    p = passes(objs, S.cam, G(centre + direction.normalized() * dist), G(centre), 33, size)
    return np.where(p["cov"][..., None], p["base"] * p["light"], np.array(FOG_COLOR, float))


def step_ansichten(S):
    S.clear()
    for k in KEYS:
        place(S.m[k], Matrix())
        c = V(0, -0.02, 0.125) if k.startswith("gewehr") else V(0, -0.015, 0.085)
        for name, d in VIEWS.items():
            save(view(S, S.m[k], c, d), f"{k}-{name}.png")
        place(S.m[k], AWAY)
    # Massstab: alle Entwuerfe neben Pistole und Pflockarmbrust, Seitenansicht, ein Massstab
    order = ["pistol", "gewehr-a", "gewehr-b", "gewehr-c", "crossbow", "donner-a", "donner-b", "donner-c"]
    names = {"pistol": "Bestand: Pistole", "crossbow": "Bestand: Pflockarmbrust"}
    names.update({k: f"{'Gewehr' if k.startswith('gewehr') else 'Donnerbuechse'} {b} {n}" for k, b, n, _f in DESIGNS})
    objs = []
    for i, k in enumerate(order):
        col, row = i // 4, i % 4
        place(S.m[k], Matrix.Translation(G(V(0, 0.48 - row * 0.32, -0.42 + col * 0.84 - 0.10))))
        objs += S.m[k]
    p = passes(objs, S.cam, G(V(-4.2, 0.0, 0.0)), G(V(0, 0.0, 0.0)), 19, (1100, 800))
    img = np.where(p["cov"][..., None], p["base"] * p["light"], np.array(PANEL, float))
    for i, k in enumerate(order):
        col, row = i // 4, i % 4
        text(img, f"{names[k]} ({S.tris[k]} Dreiecke)", 30 + col * 560, 24 + row * 190, BONE, 2)
    text(img, "Ein Massstab, Seitenansicht, Schussrichtung nach rechts", 30, 776, QUIET, 2)
    save(img, "massstab-bestand.png")
    S.clear()


# --- Schritt: in der Hand ---------------------------------------------------------------------------------------------------

# Vorschlag fuer die langen Waffen: tiefer, weiter vorn, weniger gerollt, Muendung 4 Grad angehoben. Mit der Haltung
# der Pistole liegt der Lauf fast in der Bildmitte und der Kolben fuellt die Ecke (Bilder *-ich-pistolenhaltung-*).
LONG_HOLD = (-0.10, -0.125, 0.20, 12.0, 4.0)


def held(k="pistol", long_hold=True):
    if long_hold and k != "pistol":
        x, y, z, roll, pitch = LONG_HOLD
        return Matrix.Translation(G(EYE + V(x, y, z))) @ Matrix.Rotation(math.radians(roll), 4, "Y") @ psx.raise_fwd(pitch)
    return Matrix.Translation(G(EYE + V(*GRIP))) @ Matrix.Rotation(math.radians(ROLL), 4, "Y")


def pierce(weapon, hand):
    """Regel 30: Dreieckspaare, in denen die Waffe die Stulpe schneidet; dazu wie viel vom Griff in der Stulpe steckt."""
    def tree(objs):
        verts, polys = [], []
        for o in objs:
            base = len(verts)
            verts += [HOME[o.name] @ v.co for v in o.data.vertices]
            polys += [[base + i for i in p.vertices] for p in o.data.polygons]
        return BVHTree.FromPolygons(verts, polys), verts, polys
    tw, _v, _p = tree(weapon)
    th, hv, hp = tree(hand)
    pairs = tw.overlap(th)
    hit = sorted({b for _a, b in pairs})
    pts = np.array([hv[i][:] for b in hit for i in hp[b]]) if hit else np.zeros((0, 3))
    return len(pairs), pts


def step_ich(S):
    S.clear()
    back = foto("loot-shimmer-8m")
    thr = thr_of(H, W)
    for k, long_hold in [("pistol", False)] + [(k, True) for k in KEYS] + [(k, False) for k in KEYS]:
        place(S.m[k], held(k, long_hold))
        place(S.hand, held(k, long_hold))
        p = passes(S.m[k] + S.hand, S.cam, G(EYE), G(EYE + V(0, 0, 1)), FOV, (W, H))
        col = finish(p["base"] * p["light"] * lantern(p["d"]), p["d"], thr)
        img = np.where(p["cov"][..., None], col, back)
        name = ("bestand-pistole-ich-sicht-854x480.png" if k == "pistol" else
                f"{k}-ich-sicht-854x480.png" if long_hold else f"{k}-ich-pistolenhaltung-854x480.png")
        save(img, name)
        n, _pts = pierce(S.m[k], S.hand)
        ys, xs = np.nonzero(p["cov"])
        print(f"ICH {k} ({'Vorschlag' if long_hold else 'Pistolenhaltung'}): {n} Schnittpaare Griff/Stulpe; "
              f"Bild x {xs.min()}..{xs.max()}, y {ys.min()}..{ys.max()}")
        place(S.m[k], AWAY)
    S.clear()


# --- Schritt: Beute am Boden mit Schimmer -----------------------------------------------------------------------------------

FPS = 20
TURN = 5.2                                 # LootShimmer.TurnPeriod
P_FLASH, P_GLOW, P_SPARK = TURN / 3, TURN / 2, TURN / 3
FLASH = (0.20, 0.70)
SHARE = (4, 12)
RINGS = ((0.16, 1.0), (0.27, 0.6), (0.36, 0.3))
LIFT, BOX, BOB = 0.02, 0.2, 0.04
TIERS = [("Worn", (110, 76, 46), 1.25), ("Forged", (92, 112, 140), 0.98), ("Royal", (214, 170, 64), 0.40), ("Vampiric", (175, 25, 35), 0.76)]
LOOT = ["gewehr-a", "gewehr-b", "gewehr-c", "pistol", "donner-a", "donner-b", "donner-c"]
LOOT_DIST, LOOT_GAP = 3.6, 0.9


def wave(t, period):
    return 0.5 - 0.5 * math.cos(2 * math.pi * t / period)


def step_beute(S):
    S.clear()
    stone = os.path.join(tempfile.gettempdir(), "b839_stein")
    os.makedirs(stone, exist_ok=True)
    room = build_room(stone_textures(stone), half=3.4)
    xs_w = [(3 - i) * LOOT_GAP for i in range(len(LOOT))]            # links im Bild = +x
    mids = {}
    for k in LOOT:
        pts = world_points(S.m[k])
        mids[k] = Vector((pts.min(0) + pts.max(0)) / 2)
    cam_args = (S.cam, G(EYE), G(EYE + V(0, 0, 1)), FOV, (W, H))
    r = passes(list(room), *cam_args)
    room_col, room_d = r["base"] * r["light"] * lantern(r["d"]), np.where(r["cov"], r["d"], 100.0)
    thr = thr_of(H, W)
    ys, xs = np.mgrid[0:H, 0:W]
    slope = (H / 2 - (ys + 0.5)) / FOCAL
    dz = np.where(slope < -1e-6, (LIFT - EYE.y) / np.minimum(slope, -1e-6), 1e6)
    fx = (W / 2 - (xs + 0.5)) / FOCAL * dz
    fd = np.sqrt(fx * fx + (EYE.y - LIFT) ** 2 + dz * dz)
    owner, best, part = np.full((H, W), len(LOOT)), np.full((H, W), 1e9), np.zeros((H, W))
    for j, x in enumerate(xs_w):
        rr = np.hypot(fx - x, dz - LOOT_DIST)
        mine = (rr < RINGS[-1][0]) & (rr < best)
        pr = np.zeros((H, W))
        for radius, share in reversed(RINGS):
            pr = np.where(rr < radius, share, pr)
        owner, best, part = np.where(mine, j, owner), np.where(mine, rr, best), np.where(mine, pr, part)
    cx = [W / 2 - x * FOCAL / LOOT_DIST for x in xs_w]
    zone = np.abs(xs[..., None] - np.array(cx)[None, None, :]).argmin(2)
    frames_n = int(round(2 * TURN * FPS))
    weapons = [o for k in LOOT for o in S.m[k]]
    y0, y1 = 220, 460                                                # Ausschnitt des Films

    def frame(f):
        t = f / FPS
        tier = TIERS[(f * 4 // frames_n) % 4]
        col_t = np.array(tier[1], float)
        lv, sh = np.zeros(len(LOOT) + 1), np.zeros(len(LOOT) + 1)
        for j, k in enumerate(LOOT):
            ph = ((j * 3 + 1) / (2 * math.pi)) % 1.0                 # LootShimmer.Phase(id)
            lv[j] = round(wave(t + ph * P_FLASH, P_FLASH) * 7) / 7
            sh[j] = (SHARE[0] + round(wave(t + ph * P_GLOW, P_GLOW) * (SHARE[1] - SHARE[0]))) / 16 * tier[2]
            bob = BOB * math.sin(2 * math.pi * (t / (TURN / 2) + ph))
            place(S.m[k], Matrix.Translation(G(V(xs_w[j], BOX + 0.06 + bob, EYE.z + LOOT_DIST)))
                  @ Matrix.Rotation(2 * math.pi * (t / TURN + ph), 4, "Z") @ Matrix.Translation(-mids[k]))
        p = passes(weapons, *cam_args)
        col, d = room_col.copy(), room_d.copy()
        dots = (thr < part * sh[owner]) & (fd < d)
        col, d = np.where(dots[..., None], col_t, col), np.where(dots, fd, d)
        fl = (FLASH[0] + (FLASH[1] - FLASH[0]) * lv[zone])[..., None]
        wcol = (p["base"] * (1 - fl) + col_t * fl) * p["light"] * lantern(p["d"], lv[zone])
        m = p["cov"] & (p["d"] < d)
        col, d = np.where(m[..., None], wcol, col), np.where(m, p["d"], d)
        for j in range(len(LOOT)):
            ph = ((j * 3 + 1) / (2 * math.pi)) % 1.0
            for i in range(9):
                u = (t / P_SPARK + i / 9 + ph) % 1.0
                if u >= 0.75:
                    continue
                a, rad, size = math.radians(137.5 * i + 90.0 * u), 0.20 + 0.02 * ((i * 7) % 5), (0.03 if u < 0.375 else 0.02)
                X, Y, Z = xs_w[j] + rad * math.cos(a), 0.06 + 0.75 * u, LOOT_DIST + rad * math.sin(a)
                px, py, hh = W / 2 - X * FOCAL / Z, H / 2 - (Y - EYE.y) * FOCAL / Z, size * FOCAL / Z / 2
                a0, a1, b0, b1 = math.ceil(px - hh - 0.5), math.floor(px + hh - 0.5), math.ceil(py - hh - 0.5), math.floor(py + hh - 0.5)
                if a1 < a0 or b1 < b0 or a0 < 0 or b0 < 0 or a1 >= W or b1 >= H:
                    continue
                dd = math.sqrt(X * X + (Y - EYE.y) ** 2 + Z * Z)
                sl = (slice(b0, b1 + 1), slice(a0, a1 + 1))
                mm = dd < d[sl]
                col[sl], d[sl] = np.where(mm[..., None], col_t, col[sl]), np.where(mm, dd, d[sl])
        return finish(col, d, thr), tier[0]

    labels = ["Gewehr a", "Gewehr b", "Gewehr c", "Pistole", "Donner a", "Donner b", "Donner c"]

    def label(img, tier, top):
        for j, s in enumerate(labels):
            text(img, s, int(cx[j]) - FONT.width(s) // 2, top, BONE, 1)
        text(img, f"Beute am Boden, Stufe {tier}: Aufleuchten, Bodenschein, Funken (Abstand 3,6 m)", 8, top + 14, QUIET, 1)
        return img

    def film():
        for f in range(frames_n):
            img, tier = frame(f)
            if f == frames_n * 3 // 8 + 9:
                save(label(img.copy(), tier, 430), "beute-standbild-854x480.png")
            yield label(img[y0:y1].copy(), tier, y1 - y0 - 30)
    gif(film(), W, y1 - y0, os.path.join(OUT, "beute.gif"), FPS)
    S.clear()
    for o in room:
        o.hide_render = True


# --- Schritt: drehendes Bild im HUD (Bauart A "Kreisel") --------------------------------------------------------------------

TW, TH, SS, COVER = 32, 24, 4, 0.25
PITCH, TILT = 12.0, -35.0                  # Blick von oben; Lage: Spitze um 35 Grad angehoben (drehmodell.py, Variante a)
SLOT = 1.0 / 0.94
GAIN = 1.25
HUD = ["pistol"] + KEYS


def step_hud(S):
    S.clear()
    n = len(HUD)
    norm, fit = {}, {}
    pose = Matrix.Rotation(math.radians(TILT), 4, "Y")
    p = math.radians(PITCH)
    for k in HUD:
        pts = world_points(S.m[k])
        rot = Matrix.Rotation(math.radians(90), 4, "Z")              # vorn (-Y in Blender) nach +X
        q = np.array([(rot @ Vector(v))[:] for v in pts])
        lo, hi = q.min(0), q.max(0)
        norm[k] = Matrix.Scale(1.0 / (hi - lo).max(), 4) @ Matrix.Translation(Vector(-(lo + hi) / 2)) @ rot
        co = np.array([(pose @ norm[k] @ Vector(v))[:] for v in pts])
        mx = my = 1e-6
        for a in np.linspace(-math.pi, math.pi, 73):
            X = co[:, 0] * math.cos(a) - co[:, 1] * math.sin(a)
            Y = co[:, 0] * math.sin(a) + co[:, 1] * math.cos(a)
            mx, my = max(mx, np.abs(X).max()), max(my, np.abs(Y * math.sin(p) + co[:, 2] * math.cos(p)).max())
        fit[k] = min(0.47 * SLOT / mx, 0.47 * SLOT * 0.75 / my)
    cam = S.cam
    objs = [o for k in HUD for o in S.m[k]]

    def tiles(angle):
        for i, k in enumerate(HUD):
            place(S.m[k], Matrix.Translation(((i - (n - 1) / 2) * SLOT, 0, 0)) @ Matrix.Rotation(angle, 4, "Z") @ Matrix.Scale(fit[k], 4) @ pose @ norm[k])
        setup_render(n * TW * SS, TH * SS)
        cam.data.type = "ORTHO"
        cam.data.sensor_fit = "HORIZONTAL"
        cam.data.ortho_scale = n * SLOT
        cam.location = (0, -10 * math.cos(p), 10 * math.sin(p))
        cam.rotation_euler = (math.pi / 2 - p, 0, 0)
        r = render_passes("b839hud", objs)
        rgb = (r["base"][::-1, :, :3] * 255 * r["light"][::-1, :, :1])
        a = (r["base"][::-1, :, 3] > 0.5).astype(float)
        q = rgb.reshape(TH, SS, n * TW, SS, 3).transpose(0, 2, 1, 3, 4).reshape(TH, n * TW, SS * SS, 3)
        qa = a.reshape(TH, SS, n * TW, SS).transpose(0, 2, 1, 3).reshape(TH, n * TW, SS * SS)
        col = np.clip((q * qa[..., None]).sum(2) / np.maximum(qa.sum(2), 1)[..., None] * GAIN, 0, 255)
        cov = qa.mean(2) >= COVER
        return [(col[:, i * TW:(i + 1) * TW], cov[:, i * TW:(i + 1) * TW]) for i in range(n)]

    def put(img, tile, x, y, f=1):
        col, cov = big(tile[0], f), big(tile[1], f)
        reg = img[y:y + TH * f, x:x + TW * f]
        reg[cov] = col[cov]

    names = {"pistol": "Pistole (Bestand)"}
    names.update({k: f"{'Gewehr' if k.startswith('gewehr') else 'Donnerb.'} {b} {nm}" for k, b, nm, _f in DESIGNS})
    degs = (0, 45, 90, 135)
    still = [tiles(math.radians(d)) for d in degs]
    Z = 5
    cw, rh, lx, top = TW + 8 + TW * Z + 16, TH * Z + 10, 190, 44
    img = np.full((top + n * rh + 8, lx + 4 * cw, 3), PANEL, float)
    text(img, "HUD-Bild Bauart A Kreisel: 32 x 24 echt und 5-fach", 8, 6, BONE, 2)
    for j, d in enumerate(degs):
        text(img, f"{d} Grad", lx + j * cw + TW + 8, 28, QUIET, 1)
    for i, k in enumerate(HUD):
        y = top + i * rh
        text(img, names[k], 8, y + rh // 2 - 8, BONE, 1)
        for j in range(4):
            put(img, still[j][i], lx + j * cw, y + (rh - TH) // 2)
            put(img, still[j][i], lx + j * cw + TW + 8, y + 5, Z)
    save(img, "hud-drehlagen.png")
    np.save(os.path.join(tempfile.gettempdir(), "b839_hud.npy"), np.array([[np.dstack([t[0], t[1][..., None] * 255.0]) for t in row] for row in still]))
    # Unterscheidbarkeit: Deckung und Ueberlappung der Schattenrisse je Drehlage
    print("HUD Schattenriss 32x24: gesetzte Pixel je Drehlage (0, 45, 90, 135), Breite x Hoehe bei 0 Grad")
    for i, k in enumerate(HUD):
        m0 = still[0][i][1]
        yy, xx = np.nonzero(m0)
        print(f"  {k}: {[int(still[j][i][1].sum()) for j in range(4)]}, {xx.max() - xx.min() + 1} x {yy.max() - yy.min() + 1}")
    print("HUD Ueberlappung (Schnitt/Vereinigung der Schattenrisse, Mittel der vier Lagen; 1 = gleich)")
    for a in range(n):
        row = []
        for b in range(n):
            iou = np.mean([(still[j][a][1] & still[j][b][1]).sum() / max((still[j][a][1] | still[j][b][1]).sum(), 1) for j in range(4)])
            row.append(f"{iou:.2f}")
        print(f"  {HUD[a]:>9}: " + " ".join(row))
    # Film
    frames_n = int(round(TURN * FPS))
    Z = 4
    cw = TW * Z + 12
    Wf, Hf = 12 + n * cw, 22 + TH + 8 + TH * Z + 30
    Wf, Hf = Wf + Wf % 2, Hf + Hf % 2
    base = np.full((Hf, Wf, 3), PANEL, float)
    text(base, "HUD-Bild Bauart A Kreisel, 32 x 24 echt und 4-fach, eine Umdrehung in 5,2 s", 8, 4, BONE, 1)
    short = ["Pistole", "Gewehr a", "Gewehr b", "Gewehr c", "Donner a", "Donner b", "Donner c"]
    for i, s in enumerate(short):
        text(base, s, 8 + i * cw, Hf - 20, QUIET, 1)
    def film():
        for f in range(frames_n):
            t = tiles(2 * math.pi * f / frames_n)
            img = base.copy()
            for i in range(n):
                put(img, t[i], 8 + i * cw + (TW * Z - TW) // 2, 22)
                put(img, t[i], 8 + i * cw, 22 + TH + 8, Z)
            yield img
    gif(film(), Wf, Hf, os.path.join(OUT, "hud-dreh.gif"), FPS)
    cam.data.type = "PERSP"
    cam.data.sensor_fit = "VERTICAL"
    S.clear()


# --- Schritt: Vergleichsblatt ---------------------------------------------------------------------------------------------

def step_blatt(S):
    cw, gap, lab = 427, 12, 22
    rows = [("Seite, Schussrichtung nach rechts", 300), ("schraeg von hinten oben", 300), ("in der Hand: Spielbild 854 x 480, rechte untere Haelfte 1:1", 300),
            ("Beute am Boden mit Schimmer (Ausschnitt 3-fach)", 240), ("HUD 32 x 24: vier Drehlagen, 3-fach; darunter echte Groesse", 112)]
    top = 64
    Hs = top + sum(h + lab + gap for _t, h in rows) + 8
    sheet = np.full((Hs, 6 * (cw + gap) + gap, 3), PANEL, float)
    text(sheet, "Silver & Ash - Gewehr und Donnerbuechse (Issue 839): je drei Entwuerfe a, b, c", 12, 6, BONE, 2)
    hud = np.load(os.path.join(tempfile.gettempdir(), "b839_hud.npy"))    # (4 Lagen, 7 Waffen, 24, 32, 4)
    loot = read(os.path.join(OUT, "beute-standbild-854x480.png"))
    cxs = [W / 2 - (3 - i) * LOOT_GAP * FOCAL / LOOT_DIST for i in range(len(LOOT))]
    for c, (k, b, name, _f) in enumerate(DESIGNS):
        x0 = gap + c * (cw + gap)
        kind = "Gewehr" if k.startswith("gewehr") else "Donnerbuechse"
        rec = k in REC
        text(sheet, f"{kind} {b}: {name}", x0, 32, GOLD if rec else BONE, 2)
        text(sheet, f"{S.tris[k]} Dreiecke" + ("  -  Empfehlung" if rec else ""), x0, 50, GOLD if rec else QUIET, 1)
        y = top
        for r, (title, h) in enumerate(rows):
            text(sheet, title, x0, y + 4, QUIET, 1)
            yy = y + lab
            if r == 0:
                paste(sheet, read(os.path.join(OUT, f"{k}-seite.png")), x0 + 13, yy)
            elif r == 1:
                paste(sheet, read(os.path.join(OUT, f"{k}-schraeg.png")), x0 + 13, yy)
            elif r == 2:
                paste(sheet, read(os.path.join(OUT, f"{k}-ich-sicht-854x480.png"))[180:480, 427:854], x0, yy)
            elif r == 3:
                px = int(cxs[LOOT.index(k)])
                crop = loot[340:420, px - 43:px + 43]
                paste(sheet, big(crop, 3), x0 + 84, yy)
            else:
                i = HUD.index(k)
                for j in range(4):
                    t = hud[j, i]
                    reg = sheet[yy:yy + 72, x0 + j * 104:x0 + j * 104 + 96]
                    m = big(t[..., 3] > 127, 3)
                    reg[m] = big(t[..., :3], 3)[m]
                    reg1 = sheet[yy + 80:yy + 104, x0 + j * 104 + 32:x0 + j * 104 + 64]
                    reg1[t[..., 3] > 127] = t[..., :3][t[..., 3] > 127]
            y += h + lab + gap
    save(sheet, "vergleichsblatt.png", HERE)


if __name__ == "__main__":
    stage = Stage()
    for s in STEPS:
        globals()["step_" + s](stage)
