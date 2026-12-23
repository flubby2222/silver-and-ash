"""Rebuilds every film and sheet of the probe "Gegenstände zerbrechen" (issue #1449) and measures them.

Run with a Python that has numpy (Blender's own does), from anywhere:
    python -I mach_filme.py [--frames FOLDER] [--keep]
  --frames FOLDER  where the game writes its single frames (default: a folder in the system's temp directory)
  --keep           do not film again, use the frames that are already there
Needs ffmpeg on the PATH and a Debug build of the game (dotnet build src/SilverAndAsh.Game); the probe scenes are
switched on with SILVER_BREAK_PROBE, the game window stays hidden.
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

PROPS = ["fass", "urne", "kuerbis"]
REST = 12                                   # ticks before the attack (BreakProbe.Rest)
FILMS = {"melee-2m": "nahkampf-2m", "shot-2m": "schuss-2m", "shot-10m": "schuss-10m", "slow": "zeitlupe"}
MOMENTS = [12, 21, 23, 26, 30, 36, 46, 62, 96]   # ticks on the sheet (melee, seen every tick)

DIGITS = {
    "0": "111101101101111", "1": "010110010010111", "2": "111001111100111", "3": "111001111001111",
    "4": "101101111001001", "5": "111100111001111", "6": "111100111101111", "7": "111001001001001",
    "8": "111101111101111", "9": "111101111001111",
}


def read(path, size):
    raw = subprocess.run([FFMPEG, "-v", "error", "-i", str(path), "-f", "rawvideo", "-pix_fmt", "rgb24", "-"],
                         check=True, capture_output=True).stdout
    return np.frombuffer(raw, np.uint8).reshape(size[1], size[0], 3)


def png_size(path):
    head = Path(path).read_bytes()[:24]
    return int.from_bytes(head[16:20], "big"), int.from_bytes(head[20:24], "big")


def write_png(path, image):
    height, width = image.shape[:2]
    subprocess.run([FFMPEG, "-v", "error", "-y", "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{width}x{height}",
                    "-i", "-", "-frames:v", "1", "-update", "1", str(path)], input=image.tobytes(), check=True)


def film(folder, out, fps):
    subprocess.run([FFMPEG, "-v", "error", "-y", "-framerate", str(fps), "-i", str(folder / "frame-%04d.png"),
                    "-vf", "crop=trunc(iw/2)*2:trunc(ih/2)*2", "-c:v", "libx264", "-crf", "17", "-pix_fmt", "yuv420p",
                    "-movflags", "+faststart", str(out)], check=True)


def label(image, text, x, y, scale=3):
    for index, char in enumerate(text):
        for k, bit in enumerate(DIGITS[char]):
            if bit == "1":
                px = x + (index * 4 + k % 3) * scale
                py = y + (k // 3) * scale
                image[py:py + scale, px:px + scale] = (224, 215, 185)


def frames_of(folder):
    return sorted(folder.glob("frame-*.png"))


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--frames", default=str(Path(tempfile.gettempdir()) / "silver-zerbrechen-1449"))
    parser.add_argument("--keep", action="store_true")
    args = parser.parse_args()
    frames = Path(args.frames).resolve()

    if not args.keep:
        env = dict(os.environ, SILVER_BREAK_PROBE="1")
        run = subprocess.run([str(EXE), "--clip", "pistol-shot", "--hidden", "--out", str(frames)],
                             env=env, capture_output=True, text=True, errors="replace")
        print("\n".join(line for line in run.stdout.splitlines() if line.startswith("probe ")))
        if run.returncode:
            sys.exit(run.stdout[-3000:] + run.stderr[-3000:])

    for prop in PROPS:
        for scene, german in FILMS.items():
            # The slow one saw every tick and is played at 15 pictures a second: a quarter of the speed.
            film(frames / f"{prop}-{scene}", HERE / f"{prop}-{german}.mp4", 15 if scene == "slow" else 30)

    sheet(frames)
    measure(frames)


def sheet(frames):
    size = png_size(frames_of(frames / "fass-slow")[0])
    w, h = size
    crop = (int(w * 0.22), int(h * 0.22), int(w * 0.56), int(h * 0.72))   # x, y, width, height round the prop
    rows = []
    for prop in PROPS:
        files = frames_of(frames / f"{prop}-slow")
        cells = []
        for tick in MOMENTS:
            image = read(files[min(tick, len(files) - 1)], size)
            cell = image[crop[1]:crop[1] + crop[3], crop[0]:crop[0] + crop[2]].copy()
            step = max(1, round(crop[2] / 300))
            cell = cell[::step, ::step]
            label(cell, str(tick), 6, 6)
            cells.append(np.pad(cell, ((2, 2), (2, 2), (0, 0))))
        rows.append(np.concatenate(cells[:5], axis=1))
        rest = cells[5:] + [np.zeros_like(cells[0])] * (10 - len(cells))
        rows.append(np.concatenate(rest, axis=1))
        rows.append(np.zeros((10, rows[-1].shape[1], 3), np.uint8))
    write_png(HERE / "bogen.png", np.concatenate(rows, axis=0))


def measure(frames):
    """End picture against the already broken prop, and how long the middle of the screen is still busy."""
    print("\nscene            end: pixels unlike the broken model | crosshair window like the end from tick")
    for prop in PROPS:
        for scene in ["melee-2m", "shot-2m"]:
            mine = frames_of(frames / f"{prop}-{scene}")
            reference = frames_of(frames / f"ref-{prop}-{scene}")
            size = png_size(mine[0])
            w, h = size
            last_busy = REST
            for index, (a, b) in enumerate(zip(mine, reference)):
                tick = index * 2
                if tick < REST:
                    continue
                window = (slice(h // 2 - h // 20, h // 2 + h // 20), slice(w // 2 - h // 20, w // 2 + h // 20))
                diff = np.abs(read(a, size)[window].astype(int) - read(b, size)[window].astype(int)).max(axis=2)
                if (diff > 24).mean() > 0.10:
                    last_busy = tick
            end = np.abs(read(mine[-1], size).astype(int) - read(reference[-1], size).astype(int)).max(axis=2)
            print(f"{prop + ' ' + scene:<17}{int((end > 8).sum()):>8} of {w * h} (largest step {int(end.max())}) | {last_busy + 2}")


if __name__ == "__main__":
    main()
