"""Sechs weitere Fassungen fuer Wand, Boden und Decke der Katakomben (Issue #891, Probestueck Issue #244).

Aufruf (aus dem Repository-Wurzelverzeichnis, Blender 5.3):
    "D:/Program Files/Blender Foundation/Blender 5.3/blender.exe" --background --python tools/textures/catacomb_neue.py

Schreibt nach assets/textures/ (64 x 64, nahtlos, 1 m je Kachel, nur Farben der Reihe Stein der Hauptpalette):
    catacomb_wall_d.png       Bossenquader: regelmaessige Lagen, Oberkante hell, Unterkante dunkel
    catacomb_floor_d.png      Quadratplatten 0,5 m, Mitte ausgetreten
    catacomb_floor_e.png      unregelmaessige Polygonplatten, flache Fugen
    catacomb_ceiling_d.png    Kreuzrippen (nur in besonderen Raeumen: Boss, Schatz, Brunnen - Regel in SurfaceVariants)
    catacomb_ceiling_e.png    Laengsbahnen mit wenigen Querfugen
    catacomb_ceiling_f.png    Kassetten 0,5 m (nur in besonderen Raeumen)
Die Fassungen a, b, c (tools/textures/catacomb.py, catacomb_variants.py) bleiben unveraendert.

Uebernommen aus design/proben/grafik/texturen-244/texturen.py (Branch feat/texturen-probe-244, abgenommen am 2026-11-20): die
Mal-Funktionen sind Zeichen fuer Zeichen die der Probe; weggelassen sind die nicht abgenommenen Wand e, Wand f und Boden f.
Geaendert sind nur die Pfade und die Ausgabe (Probenblatt, Gangbilder und Belegdatei der Probe entstehen hier nicht mehr;
die Belege stehen auf der Konsole). Regeln der Art Bible: nur Farben der Hauptpalette, Dithering keines, gemalte Tiefe nur
als Licht von oben. Alles per Skript, nichts heruntergeladen. Zufall nur mit festen Seeds.
"""
import hashlib
import json
import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
src = open(os.path.join(HERE, "catacomb.py"), encoding="utf-8").read()
src = src.replace("\nmain()\n", "\n").replace("__file__", repr(os.path.join(HERE, "catacomb.py")))
sys.path.insert(0, os.path.join(ROOT, "tools", "models"))
exec(compile(src, "catacomb.py", "exec"))   # tnoise, tnoise_xy, courses, soft_joints, SIZE, PAINT, WORLD_*, bpy, ...

TEX_DIR = os.path.join(ROOT, "assets", "textures")

PAL = json.load(open(os.path.join(ROOT, "assets", "palette", "hauptpalette.json"), encoding="utf-8"))
STEIN = np.array(next(r for r in PAL["grund"] if r["name"] == "Stein")["farben"], float)


# --- Bild-Ein- und Ausgabe (Zeilen von oben) ------------------------------------------------------------------------

def save_png_top(arr, path):
    h, w = arr.shape[:2]
    im = bpy.data.images.new(os.path.basename(path), w, h)
    im.pixels = np.concatenate([np.clip(arr, 0, 255)[::-1] / 255.0, np.ones((h, w, 1))], axis=2).ravel()
    im.filepath_raw = path
    im.file_format = "PNG"
    im.save()
    bpy.data.images.remove(im)


def load_png_top(path):
    im = bpy.data.images.load(path, check_existing=False)
    w, h = im.size
    a = np.array(im.pixels[:], np.float32).reshape(h, w, 4)[::-1, :, :3] * 255
    bpy.data.images.remove(im)
    return np.rint(a)


# --- Malen ----------------------------------------------------------------------------------------------------------

def snap(small, palette):
    """Jeden Pixel auf die naechste Farbe der Palette setzen (kein Dithering)."""
    d = ((small[:, :, None, :] - palette[None, None, :, :]) ** 2).sum(-1)
    return palette[d.argmin(-1)]


def finish2(img, base, extra=None):
    """Auf 64 x 64 verkleinern, mittlere Helligkeit = base, auf die Stein-Reihe setzen; extra: Moos-Maske (64 x 64)."""
    small = img.reshape(SIZE, PAINT, SIZE, PAINT, 3).mean(axis=(1, 3))
    small *= np.asarray(base, float).mean() / small.mean()
    out = snap(np.clip(small, 0, 255), STEIN)
    if extra is not None:
        moss, shade = extra
        out = np.where(moss[..., None], MOOS[shade.astype(int)], out)
    return out


def coords(n):
    ys, xs = np.mgrid[0:n, 0:n]
    return ys / PAINT, xs / PAINT          # Kachel-Pixel (0..64)


def voronoi(n, k, seed):
    """Periodische Voronoi-Zellen (k x k Keime). Rueckgabe: Zellennummer, Abstand zur Fuge (Kachel-Pixel)."""
    rng = np.random.default_rng(seed)
    pts = np.array([(i + rng.uniform(0.2, 0.8), j + rng.uniform(0.2, 0.8)) for i in range(k) for j in range(k)]) / k * n
    ys, xs = np.mgrid[0:n, 0:n]
    best = np.full((n, n), 1e9)
    second = np.full((n, n), 1e9)
    which = np.zeros((n, n), int)
    for idx, (py, px) in enumerate(pts):
        d = np.full((n, n), 1e9)
        for oy in (-n, 0, n):
            for ox in (-n, 0, n):
                d = np.minimum(d, np.hypot(ys - (py + oy), xs - (px + ox)))
        closer = d < best
        second = np.where(closer, best, np.minimum(second, d))
        which = np.where(closer, idx, which)
        best = np.where(closer, d, best)
    return which, (second - best) / 2 / PAINT


def joint_mask_small(dx, dy, w=1.3):
    """Fugen als 64 x 64 Maske aus den Abstaenden der Mauerlagen."""
    j = ((dx < w) | (dy < w * 0.9)).astype(float)
    return j.reshape(SIZE, PAINT, SIZE, PAINT).mean(axis=(1, 3)) > 0.5


def paint_wall_d():
    """Bossenquader: gleichmaessige Lagen, jeder Stein leicht gewoelbt, Oberkante hell, Unterkante dunkel (Licht von oben)."""
    n = SIZE * PAINT
    rng = np.random.default_rng(411)
    ids, dx, dy = courses(n, [16, 16, 16, 16], (14, 22), 412)
    tone = rng.uniform(0.94, 1.06, ids.max() + 1)
    img = np.array(WORLD_WALL, float) * tone[ids][..., None]
    img *= (0.92 + 0.14 * tnoise(n, 6, 413))[..., None]
    img *= (0.95 + 0.1 * tnoise(n, 32, 414))[..., None]
    ys, _ = coords(n)
    ly = ys % 16
    pillow = np.clip(np.minimum(dx, dy) / 5.0, 0, 1)
    img *= (0.92 + 0.12 * pillow)[..., None]
    img *= np.where(ly < 2.2, 1.09, np.where(ly > 13.6, 0.9, 1.0))[..., None]
    img = soft_joints(img, dx, dy, n, 415, depth=0.18, width=1.0)
    return finish2(img, WORLD_WALL)


def paint_floor_d():
    """Quadratplatten, 0,5 m, im Raster; Mitte ausgetreten (heller Rand, dunklere Mitte), ein Riss."""
    n = SIZE * PAINT
    rng = np.random.default_rng(511)
    ys, xs = coords(n)
    ids = (ys // 32).astype(int) * 2 + (xs // 32).astype(int)
    dx = np.minimum(xs % 32, 32 - xs % 32)
    dy = np.minimum(ys % 32, 32 - ys % 32)
    tone = rng.uniform(0.9, 1.1, 4)
    img = np.array(WORLD_FLOOR, float) * tone[ids][..., None]
    img *= (0.9 + 0.18 * tnoise(n, 6, 513))[..., None]
    img *= (0.94 + 0.1 * tnoise(n, 32, 514))[..., None]
    center = np.clip(np.minimum(dx, dy) / 10, 0, 1)
    img *= (0.88 + 0.14 * center)[..., None]
    img = soft_joints(img, dx, dy, n, 515, depth=0.22, width=1.3)
    cracks(img, rng, 1, n, 0.84)
    return finish2(img, WORLD_FLOOR)


def paint_floor_e():
    """Unregelmaessige Platten (Polygone, flach), breite ruhige Fugen, kaum Wölbung."""
    n = SIZE * PAINT
    rng = np.random.default_rng(521)
    which, edge = voronoi(n, 4, 522)
    tone = rng.uniform(0.9, 1.1, which.max() + 1)
    img = np.array(WORLD_FLOOR, float) * tone[which][..., None]
    img *= (0.9 + 0.18 * tnoise(n, 6, 523))[..., None]
    img *= (0.95 + 0.1 * tnoise(n, 32, 524))[..., None]
    var = tnoise(n, 10, 525)
    amount = 0.24 * (0.6 + 0.8 * var)
    img = np.where((edge < 1.3)[..., None], img * (1 - amount)[..., None], img)
    near = ((edge >= 1.3) & (edge < 2.6))[..., None]
    img = np.where(near, img * (1 - 0.35 * amount)[..., None], img)
    return finish2(img, WORLD_FLOOR)


CEIL_BASE = np.asarray(WORLD_CEILING, float) * CEILING_DARKER


def paint_ceiling_d():
    """Kreuzrippen: zwei Rippen kreuzen die Kachel diagonal, dazwischen glatte Felder, Russ."""
    n = SIZE * PAINT
    ys, xs = coords(n)
    d1 = np.abs(((xs - ys + 32) % 64) - 32) / math.sqrt(2)
    d2 = np.abs(((xs + ys + 32) % 64) - 32) / math.sqrt(2)
    dist = np.minimum(d1, d2)
    img = np.array(WORLD_CEILING, float) * np.ones((n, n, 1))
    rib = np.clip(1 - dist / 3.2, 0, 1)
    img *= (1 + 0.14 * rib)[..., None]
    edge = (dist > 3.0) & (dist < 4.6)
    img *= np.where(edge, 0.88, 1.0)[..., None]                    # Schatten neben der Rippe
    img *= (0.9 + 0.16 * tnoise(n, 8, 613))[..., None]
    img *= (0.82 + 0.25 * tnoise(n, 3, 614))[..., None]
    return finish2(img, CEIL_BASE)


def paint_ceiling_e():
    """Laengsbahnen: breite Steinbahnen mit nur ganz wenigen Querfugen, Russ."""
    n = SIZE * PAINT
    rng = np.random.default_rng(621)
    ids, dx, dy = courses(n, [10, 22, 10, 22], (40, 64), 622)
    tone = rng.uniform(0.94, 1.06, ids.max() + 1)
    img = np.array(WORLD_CEILING, float) * tone[ids][..., None]
    img *= (0.9 + 0.16 * tnoise(n, 7, 623))[..., None]
    img = soft_joints(img, dx, dy, n, 624, depth=0.13)
    img *= (0.82 + 0.25 * tnoise(n, 3, 625))[..., None]
    return finish2(img, CEIL_BASE)


def paint_ceiling_f():
    """Kassetten: vier eingetiefte Felder (je 0,5 m) in einem Rahmen, Russ."""
    n = SIZE * PAINT
    ys, xs = coords(n)
    dx = np.minimum(xs % 32, 32 - xs % 32)
    dy = np.minimum(ys % 32, 32 - ys % 32)
    d = np.minimum(dx, dy)
    img = np.array(WORLD_CEILING, float) * np.ones((n, n, 1))
    frame = d < 3.2
    img *= np.where(frame, 1.1, 0.95)[..., None]                   # Rahmen heller, Feld eingetieft
    ring = (d >= 3.2) & (d < 5)
    img *= np.where(ring, 0.86, 1.0)[..., None]                    # Schatten am Felderrand
    img *= (0.9 + 0.16 * tnoise(n, 8, 633))[..., None]
    img *= (0.82 + 0.25 * tnoise(n, 3, 634))[..., None]
    return finish2(img, CEIL_BASE)


NEW = {
    "wall": {"d": paint_wall_d},
    "floor": {"d": paint_floor_d, "e": paint_floor_e},
    "ceiling": {"d": paint_ceiling_d, "e": paint_ceiling_e, "f": paint_ceiling_f},
}


def generate():
    out = {}
    for surf, fs in NEW.items():
        for v, fn in fs.items():
            out[(surf, v)] = fn()
    return out



def seam_ratio(a):
    """Sprung ueber den Kachelrand im Vergleich zu den inneren Spalten- und Zeilenpaaren. Fuer jedes Paar benachbarter
    Spalten (i, i+1) wird der mittlere Farbsprung gemessen, fuer die Randpaare (63, 0) ebenso; dasselbe fuer Zeilen.
    Rueckgabe: Randsprung geteilt durch den groessten Sprung innerhalb der Kachel (<= 1: der Rand faellt nicht auf,
    er ist nicht groesser als die staerkste echte Steinkante)."""
    a = a.astype(float)
    cols = np.abs(np.diff(np.concatenate([a, a[:, :1]], axis=1), axis=1)).mean(axis=(0, 2))    # 64 Paare, das letzte = Rand
    rows = np.abs(np.diff(np.concatenate([a, a[:1]], axis=0), axis=0)).mean(axis=(1, 2))
    return max(cols[-1] / cols[:-1].max(), rows[-1] / rows[:-1].max())


def sha(a):
    return hashlib.sha256(np.ascontiguousarray(a.astype(np.uint8)).tobytes()).hexdigest()



def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    os.makedirs(TEX_DIR, exist_ok=True)
    tex = generate()
    again = generate()
    stein = {tuple(c) for c in STEIN.astype(int)}
    ok = True
    for (surf, v), a in tex.items():
        path = os.path.join(TEX_DIR, "catacomb_%s_%s.png" % (surf, v))
        save_png_top(a, path)
        back = load_png_top(path)
        cs = {tuple(p) for p in back.astype(int).reshape(-1, 3)}
        r = seam_ratio(back)
        same = sha(a) == sha(again[(surf, v)]) == sha(back)
        good = r <= 1.0 and cs <= stein and same and back.shape == (64, 64, 3) and len(cs) <= 32
        ok &= good
        print("catacomb_%s_%s.png  Naht %.2f  Mittel %5.1f  Farben %2d  nur Reihe Stein %s  bitgleich %s" % (
            surf, v, r, back.mean(), len(cs), "ja" if cs <= stein else "NEIN", "ja" if same else "NEIN"))
    print("Gesamt:", "alles in Ordnung" if ok else "FEHLER")
    if not ok:
        raise SystemExit(1)


main()
