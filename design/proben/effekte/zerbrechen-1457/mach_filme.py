"""Rebuilds every film and the sheet of the probe "Eimer, Tisch, Stuhl und Kistenstapel zerbrechen" (issue #1457) and measures
them.

Run with a Python that has numpy (Blender's own does), from anywhere:
    python -I mach_filme.py [--frames FOLDER] [--keep]
  --frames FOLDER  where the game writes its single frames (default: a folder in the system's temp directory)
  --keep           do not film again, use the frames that are already there
Needs ffmpeg on the PATH and a Debug build of the game (dotnet build src/SilverAndAsh.Game); the probe scenes are
switched on with SILVER_BREAK_PROBE, which names the props, and the game window stays hidden.

Each film is one object: blow, then shot, then the blow again at quarter speed; all from 2 m.
"""
import argparse
import os
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

import numpy as np

HERE = Path(__file__).resolve().parent
REPO = HERE.parents[3]
EXE = REPO / "src/SilverAndAsh.Game/bin/Debug/net10.0/SilverAndAsh.Game.exe"
FFMPEG = shutil.which("ffmpeg") or "ffmpeg"

PROPS = ["eimer", "tisch", "stuhl", "kistenstapel"]
REST = 12                                   # ticks before the attack (BreakProbe.Rest)
HIT = {"melee-2m": REST + 8, "shot-2m": REST + 1}
UPSCALE = 1.5                               # a saved frame is the 854x480 image at this size

# For the sheet, per prop: part of the frame (left, top, width, height) and the ticks shown (blow, seen every tick).
SHEET = {
    "eimer": ((0.33, 0.24, 0.34, 0.453), [0, 22, 24, 26, 29, 32, 36, 42, 50, 108]),
    "tisch": ((0.22, 0.12, 0.56, 0.747), [0, 22, 25, 28, 32, 36, 40, 46, 56, 108]),
    "stuhl": ((0.28, 0.10, 0.44, 0.587), [0, 22, 26, 29, 32, 35, 38, 42, 50, 108]),
    "kistenstapel": ((0.22, 0.10, 0.56, 0.747), [0, 22, 27, 32, 36, 40, 44, 50, 58, 108]),
}
CELL = (296, 222)

DIGITS = {
    "0": "111101101101111", "1": "010110010010111", "2": "111001111100111", "3": "111001111001111",
    "4": "101101111001001", "5": "111100111001111", "6": "111100111101111", "7": "111001001001001",
    "8": "111101111101111", "9": "111101111001111",
}


def png_size(path):
    head = Path(path).read_bytes()[:24]
    return int.from_bytes(head[16:20], "big"), int.from_bytes(head[20:24], "big")


def read(path):
    w, h = png_size(path)
    raw = subprocess.run([FFMPEG, "-v", "error", "-i", str(path), "-f", "rawvideo", "-pix_fmt", "rgb24", "-"],
                         check=True, capture_output=True).stdout
    return np.frombuffer(raw, np.uint8).reshape(h, w, 3)


def write_png(path, image):
    height, width = image.shape[:2]
    subprocess.run([FFMPEG, "-v", "error", "-y", "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{width}x{height}",
                    "-i", "-", "-frames:v", "1", "-update", "1", str(path)], input=image.tobytes(), check=True)


def frames_of(folder):
    return sorted(folder.glob("frame-*.png"))


def film(frames, prop, out):
    """Blow and shot at real speed (every second tick, 30 a second), then every tick at 15 a second: a quarter of it."""
    args = [FFMPEG, "-v", "error", "-y"]
    for scene, fps in [("melee-2m", 30), ("shot-2m", 30), ("slow", 15)]:
        args += ["-framerate", str(fps), "-i", str(frames / f"{prop}-{scene}" / "frame-%04d.png")]
    args += ["-filter_complex", "[2:v]fps=30[s];[0:v][1:v][s]concat=n=3:v=1,crop=trunc(iw/2)*2:trunc(ih/2)*2[o]",
             "-map", "[o]", "-r", "30", "-c:v", "libx264", "-crf", "17", "-pix_fmt", "yuv420p", "-movflags", "+faststart", str(out)]
    subprocess.run(args, check=True)


def label(image, text, x, y, scale=3):
    for index, char in enumerate(text):
        for k, bit in enumerate(DIGITS[char]):
            if bit == "1":
                px = x + (index * 4 + k % 3) * scale
                py = y + (k // 3) * scale
                image[py:py + scale, px:px + scale] = (224, 215, 185)


def sheet(frames):
    rows = []
    for prop in PROPS:
        (left, top, width, height), ticks = SHEET[prop]
        files = frames_of(frames / f"{prop}-slow")
        w, h = png_size(files[0])
        xs = (left * w + (np.arange(CELL[0]) + 0.5) * width * w / CELL[0]).astype(int)
        ys = (top * h + (np.arange(CELL[1]) + 0.5) * height * h / CELL[1]).astype(int)
        cells = []
        for tick in ticks:
            cell = read(files[min(tick, len(files) - 1)])[ys][:, xs].copy()
            label(cell, str(tick), 6, 6)
            cells.append(np.pad(cell, ((2, 2), (2, 2), (0, 0))))
        rows.append(np.concatenate(cells[:5], axis=1))
        rows.append(np.concatenate(cells[5:], axis=1))
        rows.append(np.zeros((10, rows[-1].shape[1], 3), np.uint8))
    write_png(HERE / "bogen.png", np.concatenate(rows[:-1], axis=0))


def pieces(mask):
    """Connected patches of a mask: (width, height, pixels) each."""
    todo = set(zip(*(axis.tolist() for axis in np.nonzero(mask))))
    found = []
    while todo:
        stack = [todo.pop()]
        ys, xs = [], []
        while stack:
            y, x = stack.pop()
            ys.append(y)
            xs.append(x)
            for near in ((y + 1, x), (y - 1, x), (y, x + 1), (y, x - 1)):
                if near in todo:
                    todo.remove(near)
                    stack.append(near)
        found.append((max(xs) - min(xs) + 1, max(ys) - min(ys) + 1, len(ys)))
    return found


def measure(frames):
    """Against the same scene with the prop broken from the start (same weapon, same camera): what differs is the break."""
    print("\nscene                 end: pixels unlike broken model (largest step) | crosshair free / all still, ticks after hit |"
          " loose pieces 12-24 ticks after hit: longest side in 854x480 px, median / largest (count)")
    for prop in PROPS:
        for scene in ["melee-2m", "shot-2m"]:
            mine = frames_of(frames / f"{prop}-{scene}")
            reference = frames_of(frames / f"ref-{prop}-{scene}")
            w, h = png_size(mine[0])
            window = (slice(h // 2 - h // 20, h // 2 + h // 20), slice(w // 2 - h // 20, w // 2 + h // 20))
            busy, moving, sides = REST, REST, []
            for index, (a, b) in enumerate(zip(mine, reference)):
                tick = index * 2
                if tick < REST:
                    continue
                diff = np.abs(read(a).astype(int) - read(b).astype(int)).max(axis=2)
                if (diff[window] > 24).mean() > 0.10:
                    busy = tick
                if (diff > 24).sum() > 8:
                    moving = tick
                if 12 <= tick - HIT[scene] <= 24:
                    # The largest patch is the prop itself coming down; the rest are the loose pieces.
                    patches = sorted(pieces(diff > 24), key=lambda p: -p[2])[1:]
                    sides += [max(p[0], p[1]) / UPSCALE for p in patches if p[2] >= 4]
            end = np.abs(read(mine[-1]).astype(int) - read(reference[-1]).astype(int)).max(axis=2)
            loose = f"{np.median(sides):.0f} / {max(sides):.0f} ({len(sides)})" if sides else "-"
            print(f"{prop + ' ' + scene:<22}{int((end > 8).sum()):>6} of {w * h} ({int(end.max())}) | "
                  f"{busy + 2 - HIT[scene]} / {moving + 2 - HIT[scene]} | {loose}")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--frames", default=str(Path(tempfile.gettempdir()) / "silver-zerbrechen-1457"))
    parser.add_argument("--keep", action="store_true")
    args = parser.parse_args()
    frames = Path(args.frames).resolve()

    if not args.keep:
        env = dict(os.environ, SILVER_BREAK_PROBE=",".join(PROPS))
        run = subprocess.run([str(EXE), "--clip", "pistol-shot", "--hidden", "--out", str(frames)],
                             env=env, capture_output=True, text=True, errors="replace")
        print("\n".join(line for line in run.stdout.splitlines() if line.startswith("probe ")))
        if run.returncode:
            sys.exit(run.stdout[-3000:] + run.stderr[-3000:])

    for prop in PROPS:
        film(frames, prop, HERE / f"{prop}.mp4")

    sheet(frames)
    measure(frames)


if __name__ == "__main__":
    main()
