"""Rebuilds the two films and the sheet of round 2 of issue #1457 (the table takes three blows, the crates break one by
one) and measures them. Uses the helpers of round 1 (../mach_filme.py).

Run with a Python that has numpy (Blender's own does), from anywhere:
    python -I mach_runde2.py [--frames FOLDER] [--keep]
  --frames FOLDER  where the game writes its single frames (default: a folder in the system's temp directory)
  --keep           do not film again, use the frames that are already there
Needs ffmpeg on the PATH and a Debug build of the game (dotnet build src/SilverAndAsh.Game); the probe scenes are
switched on with SILVER_BREAK_PROBE, and the game window stays hidden.

tisch.mp4   three blows of the blade until the table breaks, then three shots, then the last blow at quarter speed.
kisten.mp4  a: top crate first, then the others. b: the carrying crate first, the top one falls whole, then the others.
            b once more at quarter speed (the fall).
"""
import argparse
import os
import subprocess
import sys
import tempfile
from pathlib import Path

import numpy as np

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent))

from mach_filme import CELL, EXE, FFMPEG, REST, UPSCALE, frames_of, label, png_size, read, write_png  # noqa: E402

TABLE_GAP = 60      # BreakProbe.TableGap
CRATE_GAP = 72      # BreakProbe.CrateGap
MELEE_HIT = 8       # ticks from the swing's tick to the hit
SHOT_HIT = 1


def film(frames, parts, out):
    """parts: (scene, frames per second shown, first frame). 30 a second is real speed, 15 of every tick a quarter."""
    args = [FFMPEG, "-v", "error", "-y"]
    for scene, fps, first in parts:
        args += ["-framerate", str(fps), "-start_number", str(first), "-i", str(frames / scene / "frame-%04d.png")]
    chains = "".join(f"[{i}:v]fps=30[v{i}];" for i in range(len(parts)))
    joined = "".join(f"[v{i}]" for i in range(len(parts)))
    args += ["-filter_complex", f"{chains}{joined}concat=n={len(parts)}:v=1,crop=trunc(iw/2)*2:trunc(ih/2)*2[o]",
             "-map", "[o]", "-r", "30", "-c:v", "libx264", "-crf", "17", "-pix_fmt", "yuv420p", "-movflags", "+faststart",
             str(out)]
    subprocess.run(args, check=True)


def row(frames, scene, part, ticks):
    """Cells of one scene (filmed every second tick) at the given ticks; part: left, top, width, height of the frame."""
    files = frames_of(frames / scene)
    w, h = png_size(files[0])
    left, top, width, height = part
    xs = (left * w + (np.arange(CELL[0]) + 0.5) * width * w / CELL[0]).astype(int)
    ys = (top * h + (np.arange(CELL[1]) + 0.5) * height * h / CELL[1]).astype(int)
    cells = []
    for tick in ticks:
        index = len(files) - 1 if tick is None else min(tick // 2, len(files) - 1)
        cell = read(files[index])[ys][:, xs].copy()
        label(cell, str(index * 2), 6, 6)
        cells.append(np.pad(cell, ((2, 2), (2, 2), (0, 0))))
    return np.concatenate(cells, axis=1)


def sheet(frames):
    table = (0.20, 0.12, 0.60, 0.80)
    aside = (0.08, 0.12, 0.60, 0.80)  # the shot films turn further to the right
    crates = (0.10, 0.10, 0.66, 0.88)
    melee = [REST + MELEE_HIT + k * TABLE_GAP for k in range(3)]
    shot = [REST + SHOT_HIT + k * TABLE_GAP for k in range(3)]
    rows = [
        # Table: whole, after the first blow, after the second, falling, broken.
        row(frames, "tisch-melee-2m", table, [0, melee[0] + 24, melee[1] + 24, melee[2] + 14, None]),
        # (the pistol's own smoke hides the hit for about 45 ticks, so the harm is shown after it)
        row(frames, "tisch-shot-2m", aside, [0, shot[0] + 50, shot[1] + 50, shot[2] + 14, None]),
        # Crates a: whole, top gone, side gone, big one going, all gone.
        row(frames, "kisten-a", crates, [0, 66, 138, 174, None]),
        # Crates b: the carrying one gives way, the top one on its way, standing on the floor, broken there, all gone.
        row(frames, "kisten-b", crates, [28, 36, 80, 140, None]),
    ]
    gap = np.zeros((10, rows[0].shape[1], 3), np.uint8)
    write_png(HERE / "bogen.png", np.concatenate([x for r in rows for x in (r, gap)][:-1], axis=0))


def measure(frames):
    """Each scene against the same one with the prop broken from the start: same attacks, so the weapons move alike."""
    print("\nend of the film against the prop broken from the start:")
    pairs = [("tisch-melee-2m", "ref-tisch-melee-2m", REST + MELEE_HIT + 2 * TABLE_GAP),
             ("tisch-shot-2m", "ref-tisch-shot-2m", REST + SHOT_HIT + 2 * TABLE_GAP),
             ("kisten-a", "ref-kisten-a", REST + MELEE_HIT + 2 * CRATE_GAP)]
    for scene, reference, hit in pairs:
        a = frames_of(frames / scene)
        b = frames_of(frames / reference)
        end = np.abs(read(a[-1]).astype(int) - read(b[-1]).astype(int)).max(axis=2)
        last = 0
        for index in range(hit // 2, min(len(a), len(b))):
            diff = np.abs(read(a[index]).astype(int) - read(b[index]).astype(int)).max(axis=2)
            if (diff > 24).sum() > 8:
                last = index * 2
        print(f"  {scene}: {int((end > 8).sum())} of {end.size} pixels differ at the end (largest step {int(end.max())}); "
              f"at rest {last - hit} ticks after the last hit")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--frames", default=str(Path(tempfile.gettempdir()) / "silver-zerbrechen-1457-runde2"))
    parser.add_argument("--keep", action="store_true")
    args = parser.parse_args()
    frames = Path(args.frames).resolve()

    if not args.keep:
        env = dict(os.environ, SILVER_BREAK_PROBE="tisch,kistenstapel")
        run = subprocess.run([str(EXE), "--clip", "pistol-shot", "--hidden", "--out", str(frames)],
                             env=env, capture_output=True, text=True, errors="replace")
        print("\n".join(line for line in run.stdout.splitlines() if line.startswith("probe ")))
        if run.returncode:
            sys.exit(run.stdout[-3000:] + run.stderr[-3000:])

    # The last blow of the blade at quarter speed, from a moment before it.
    last = REST + 2 * TABLE_GAP - 6
    film(frames, [("tisch-melee-2m", 30, 0), ("tisch-shot-2m", 30, 0), ("tisch-slow", 15, last)], HERE / "tisch.mp4")
    film(frames, [("kisten-a", 30, 0), ("kisten-b", 30, 0), ("kisten-b-slow", 15, 0)], HERE / "kisten.mp4")
    sheet(frames)
    measure(frames)


if __name__ == "__main__":
    main()
