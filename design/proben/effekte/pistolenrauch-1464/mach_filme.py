"""Rebuilds the probe "Pistolenrauch" (issue #1464): renders today's smoke and the takes A and B from the real game,
measures how much of the target they hide and writes films, sheet and numbers.

Run with a Python that has numpy (Blender's own does), from anywhere:
    python -I mach_filme.py [--frames FOLDER] [--keep] [--reuse]
  --frames FOLDER  where the game writes its single frames (default: _einzelbilder next to this script, not committed)
  --keep           do not delete the single frames at the end
  --reuse          do not run the game again, use the frames that are already there (implies --keep)

What is measured, per scene, take and smoke tick (tick 0 = the frame of the shot), each against the frame without
smoke and without hit effect (the game is deterministic, so a changed pixel is a covered pixel):
  Ziel         the pixels of the target itself (table, ghoul), found against a frame without the target
  Trefferzone  the rectangle where the hit is read: on the table the damaged pixels (before against after the shot),
               on the ghoul the upper third of the figure and the bar above it
  "verdeckt"   a tick counts as covered when at least 2 % of the region are changed
Needs ffmpeg on the PATH and a Debug build of the game (dotnet build src/SilverAndAsh.Game) with the probe code of
this branch. The takes are switched with SILVER_SMOKE_PROBE (heute, a, b), the layers for measuring with
SILVER_SMOKE_LAYER (all, nosmoke, nohit, clean, empty). The game window stays hidden.
"""
import argparse
import json
import os
import shutil
import subprocess
import sys
from pathlib import Path

import numpy as np

HERE = Path(__file__).resolve().parent
REPO = HERE.parents[3]
EXE = REPO / "src/SilverAndAsh.Game/bin/Debug/net10.0/SilverAndAsh.Game.exe"
FFMPEG = shutil.which("ffmpeg") or "ffmpeg"

SCENES = [("tisch-2m", "TISCH 2 M"), ("ghul-2m", "GHUL 2 M"), ("ghul-6m", "GHUL 6 M")]
TAKES = [("heute", "HEUTE"), ("a", "A KURZ"), ("b", "B SEITLICH")]
# (take, layer): the takes differ only in the smoke, so the layers without smoke are rendered once.
RENDERS = [("heute", "all"), ("heute", "nohit"), ("heute", "nosmoke"), ("heute", "clean"), ("heute", "empty"),
           ("a", "all"), ("a", "nohit"), ("b", "all"), ("b", "nohit")]

SHOT = 13                # number of the frame of the shot: smoke tick 0 (the shot is the input of tick 12)
LAST = 72                # last frame of a scene
WIDTH, HEIGHT = 1280, 720

MASK_STEP = 18           # smallest sum of RGB differences that counts as "there is the target"
COVER_STEP = 6           # smallest sum of RGB differences that counts as "covered" (the picture is deterministic)

FILM_CROP = (380, 90, 640, 600)          # left, top, width, height of one panel
FILM_FIRST = 7                           # first frame of a film
SHEET_CROP = (460, 150, 580, 360)
SHEET_TICKS = [1, 4, 8, 12, 16, 22, 30, 40]

# 3 x 5 pixel letters.
FONT = {
    "0": "111101101101111", "1": "010110010010111", "2": "111001111100111", "3": "111001111001111",
    "4": "101101111001001", "5": "111100111001111", "6": "111100111101111", "7": "111001001001001",
    "8": "111101111101111", "9": "111101111001111", " ": "000000000000000",
    "A": "010101111101101", "B": "110101110101110", "C": "011100100100011", "D": "110101101101110",
    "E": "111100110100111", "G": "011100101101011", "H": "101101111101101", "I": "111010010010111",
    "K": "101110100110101", "L": "100100100100111", "M": "101111101101101", "R": "110101110110101",
    "S": "011100010001110", "T": "111010010010010", "U": "101101101101111", "Z": "111001010100111",
}
INK = (224, 215, 185)


def text(image, words, x, y, scale):
    for index, char in enumerate(words):
        for k, bit in enumerate(FONT[char]):
            if bit == "1":
                px = x + (index * 4 + k % 3) * scale
                py = y + (k // 3) * scale
                image[py:py + scale, px:px + scale] = INK


def box(image, words, x, y, scale):
    """Words on a dark plate, so they read over any picture."""
    image[y - scale:y + 6 * scale, x - scale:x + (4 * len(words)) * scale] = (20, 16, 20)
    text(image, words, x, y, scale)


class Frames:
    """The frames of one render, read once each."""

    def __init__(self, folder):
        self.folder = folder
        self.cache = {}

    def get(self, scene, number):
        key = (scene, number)
        if key not in self.cache:
            path = self.folder / scene / f"frame-{number:04d}.png"
            raw = subprocess.run([FFMPEG, "-v", "error", "-i", str(path), "-f", "rawvideo", "-pix_fmt", "rgb24", "-"],
                                 check=True, capture_output=True).stdout
            self.cache[key] = np.frombuffer(raw, np.uint8).reshape(HEIGHT, WIDTH, 3)
        return self.cache[key]


def write_video(path, pictures, fps):
    height, width = pictures[0].shape[:2]
    proc = subprocess.Popen([FFMPEG, "-v", "error", "-y", "-f", "rawvideo", "-pix_fmt", "rgb24",
                             "-s", f"{width}x{height}", "-framerate", str(fps), "-i", "-",
                             "-c:v", "libx264", "-crf", "16", "-pix_fmt", "yuv420p", "-movflags", "+faststart", str(path)],
                            stdin=subprocess.PIPE)
    for picture in pictures:
        proc.stdin.write(picture.tobytes())
    proc.stdin.close()
    if proc.wait():
        sys.exit("ffmpeg failed: " + str(path))


def write_png(path, image):
    height, width = image.shape[:2]
    subprocess.run([FFMPEG, "-v", "error", "-y", "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{width}x{height}",
                    "-i", "-", "-frames:v", "1", "-update", "1", str(path)], input=image.tobytes(), check=True)


def render(frames):
    for take, layer in RENDERS:
        out = frames / f"{take}-{layer}"
        out.mkdir(parents=True, exist_ok=True)
        env = dict(os.environ, SILVER_SMOKE_PROBE=take, SILVER_SMOKE_LAYER=layer)
        run = subprocess.run([str(EXE), "--clip", "pistol-shot", "--hidden", "--out", str(out)],
                             env=env, capture_output=True, text=True, errors="replace")
        if run.returncode or not all((out / scene / f"frame-{LAST:04d}.png").exists() for scene, _ in SCENES):
            sys.exit(f"render {take} {layer} failed:\n" + run.stdout[-3000:] + run.stderr[-3000:])
        print(f"rendered {take} {layer}")


def diff(a, b):
    return np.abs(a.astype(np.int16) - b.astype(np.int16)).sum(axis=2)


def summary(series):
    """series: share of a region covered (0 to 1), one value per smoke tick."""
    values = np.array(series)
    seen = np.nonzero(values >= 0.02)[0]
    return {
        "spitze_prozent": round(float(values.max()) * 100, 1),
        "ticks_verdeckt": int((values >= 0.02).sum()),
        "ticks_ab_10": int((values >= 0.10).sum()),
        "ticks_ab_25": int((values >= 0.25).sum()),
        "frei_ab_tick": int(seen.max()) + 1 if len(seen) else 0,
        "prozentticks": int(round(float(values.sum()) * 100)),
    }


def bounds(mask):
    rows, cols = np.nonzero(mask)
    return int(cols.min()), int(rows.min()), int(cols.max()) + 1, int(rows.max()) + 1


def hit_zone(scene, clean, empty):
    """The rectangle (left, top, right, bottom) in which the hit is read."""
    last = diff(clean.get(scene, LAST), empty.get(scene, LAST)) > MASK_STEP
    if scene.startswith("tisch"):
        damaged = (diff(clean.get(scene, LAST), clean.get(scene, SHOT - 3)) > MASK_STEP) & last
        # The middle 96 % of the changed pixels, so single splinters do not blow the rectangle up.
        rows, cols = np.nonzero(damaged)
        return (int(np.percentile(cols, 2)), int(np.percentile(rows, 2)),
                int(np.percentile(cols, 98)) + 1, int(np.percentile(rows, 98)) + 1)
    left, top, right, bottom = bounds(last)
    # The bar above the figure: the pure red pixels over it.
    frame = clean.get(scene, LAST).astype(np.int16)
    red = (frame[..., 0] > 150) & (frame[..., 1] < 80) & (frame[..., 2] < 80)
    red[top:, :] = False
    red[:, :left - 20] = False
    red[:, right + 20:] = False
    if red.any():
        bar = bounds(red)
        left, top, right = min(left, bar[0]), bar[1], max(right, bar[2])
    height = bottom - top
    return left, top, right, top + height // 3 + 1


def measure(stores):
    clean, empty = stores[("heute", "clean")], stores[("heute", "empty")]
    result = {}
    for scene, _ in SCENES:
        ticks = range(SHOT, LAST + 1)
        masks = [diff(clean.get(scene, f), empty.get(scene, f)) > MASK_STEP for f in ticks]
        left, top, right, bottom = hit_zone(scene, clean, empty)
        zone = (slice(top, bottom), slice(left, right))
        entry = {"ziel_pixel": int(np.median([m.sum() for m in masks])), "trefferzone": [left, top, right, bottom]}
        for take, _ in TAKES:
            layers = {"rauch": stores[(take, "nohit")], "treffer": stores[("heute", "nosmoke")],
                      "gesamt": stores[(take, "all")]}
            take_entry = {}
            for name, store in layers.items():
                target, hit, area = [], [], []
                for mask, f in zip(masks, ticks):
                    covered = diff(store.get(scene, f), clean.get(scene, f)) > COVER_STEP
                    target.append((covered & mask).sum() / max(1, mask.sum()))
                    hit.append(covered[zone].mean())
                    area.append(int(covered.sum()))
                seen = [t for t, a in enumerate(area) if a > 30]
                take_entry[name] = {"ziel": summary(target), "zone": summary(hit),
                                    "flaeche_tick_2_4_6": [area[2], area[4], area[6]], "flaeche_spitze": max(area),
                                    "sichtbar_bis_tick": max(seen) if seen else 0,
                                    "verlauf_zone_prozent": [round(float(v) * 100, 1) for v in hit]}
            entry[take] = take_entry
        result[scene] = entry
    return result


def table(result):
    lines = ["| Lage | Fassung | Ebene | Trefferzone: verdeckte Ticks | frei ab Tick | Spitze % | Ticks ab 25 % |"
             " Prozent-Ticks | Ziel ganz: verdeckte Ticks | frei ab Tick | Spitze % |",
             "|---|---|---|---|---|---|---|---|---|---|---|"]
    for scene, _ in SCENES:
        for take, _ in TAKES:
            for layer in ["gesamt", "rauch", "treffer"]:
                if layer == "treffer" and take != "heute":
                    continue
                z, t = result[scene][take][layer]["zone"], result[scene][take][layer]["ziel"]
                lines.append(f"| {scene} | {take if layer != 'treffer' else 'alle'} | {layer} | {z['ticks_verdeckt']} |"
                             f" {z['frei_ab_tick']} | {z['spitze_prozent']} | {z['ticks_ab_25']} | {z['prozentticks']} |"
                             f" {t['ticks_verdeckt']} | {t['frei_ab_tick']} | {t['spitze_prozent']} |")
    lines += ["", "| Lage | Fassung | Rauch sichtbar bis Tick | Rauchfläche Tick 2 / 4 / 6 (Pixel 1280x720) | größte Fläche |",
              "|---|---|---|---|---|"]
    for scene, _ in SCENES:
        for take, _ in TAKES:
            r = result[scene][take]["rauch"]
            lines.append(f"| {scene} | {take} | {r['sichtbar_bis_tick']} |"
                         f" {' / '.join(str(v) for v in r['flaeche_tick_2_4_6'])} | {r['flaeche_spitze']} |")
    return "\n".join(lines) + "\n"


def films(stores):
    left, top, width, height = FILM_CROP
    gap = np.zeros((height, 6, 3), np.uint8)
    for scene, _ in SCENES:
        pictures = []
        for f in range(FILM_FIRST, LAST + 1):
            panels = []
            for take, label in TAKES:
                panel = stores[(take, "all")].get(scene, f)[top:top + height, left:left + width].copy()
                box(panel, label, 10, 10, 4)
                panels += [panel, gap]
            picture = np.concatenate(panels[:-1], axis=1)
            box(picture, str(max(0, f - SHOT)) if f >= SHOT else "0", picture.shape[1] - 60, height - 34, 4)
            pictures.append(picture)
        write_video(HERE / f"{scene}.mp4", pictures * 3, 60)
        write_video(HERE / f"{scene}-halb.mp4", pictures * 2, 30)
        print(f"filmed {scene}")


def sheet(stores):
    left, top, width, height = SHEET_CROP
    rows = []
    for scene, scene_label in SCENES:
        for take, label in TAKES:
            cells = []
            for tick in SHEET_TICKS:
                cell = stores[(take, "all")].get(scene, SHOT + tick)[top:top + height:2, left:left + width:2].copy()
                box(cell, str(tick), cell.shape[1] - 24, 5, 3)
                cells.append(np.pad(cell, ((2, 2), (2, 2), (0, 0))))
            row = np.concatenate(cells, axis=1)
            box(row, f"{scene_label}  {label}", 8, 8, 3)
            rows.append(row)
        rows.append(np.full((10, rows[-1].shape[1], 3), 200, np.uint8))
    write_png(HERE / "bogen.png", np.concatenate(rows[:-1], axis=0))


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--frames", default=str(HERE / "_einzelbilder"))
    parser.add_argument("--keep", action="store_true")
    parser.add_argument("--reuse", action="store_true")
    args = parser.parse_args()
    frames = Path(args.frames).resolve()

    if not args.reuse:
        render(frames)

    stores = {key: Frames(frames / f"{key[0]}-{key[1]}") for key in RENDERS}
    films(stores)
    sheet(stores)
    result = measure(stores)
    (HERE / "kennzahlen.json").write_text(json.dumps(result, indent=1) + "\n", encoding="utf-8", newline="\n")
    (HERE / "messwerte.md").write_text("# Messwerte Pistolenrauch (#1464)\n\n" + table(result), encoding="utf-8",
                                       newline="\n")
    print(table(result))

    if not (args.keep or args.reuse):
        shutil.rmtree(frames)


if __name__ == "__main__":
    main()
