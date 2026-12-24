"""Erzeugt die Kohlebecken-Probe (#1524) neu: Glut-Texturen, Aufnahme im Spiel-Renderer, Filme, GIFs, Streifen, Messwerte.

Braucht den Probe-Code im Spiel (Commit "NICHT FUER MAIN" auf chore/kohlebecken-effekt-1524), .NET, ffmpeg, git, den
Branch origin/chore/props-paket2-1465 (Modell) und ein Blender-Python (fuer numpy). Startet das Spiel nur mit verstecktem
Fenster und schreibt Arbeitsdateien nach tmp/kohlebecken-1524/ im Worktree.

    python -I erzeugen.py [--blender-python <python.exe>] [--ohne-aufnahme]
"""
import argparse
import glob
import json
import os
import re
import shutil
import subprocess

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", "..", ".."))
WORK = os.path.join(ROOT, "tmp", "kohlebecken-1524")
MODEL_REF = "origin/chore/props-paket2-1465:design/proben/grafik/props-paket2-1465/runde2/modell/kohlebecken."
CANDLE = os.path.join(ROOT, "design", "proben", "grafik", "props-paket1-1399", "modell", "kerzenstaender.glb")
BLENDER_PYTHON = "D:/Program Files/Blender Foundation/Blender 5.3/5.3/python/bin/python.exe"
FONT = r"fontfile='C\:/Windows/Fonts/arial.ttf'"
NAMES = {"ohne": "ohne Effekt (Modell wie angenommen)", "a": "A - ruhige Glut", "b": "B - offenes Feuer"}
# Ausschnitte im Bild von 854 x 480: (x, y, breit, hoch) - fuer den Vergleich nebeneinander, fuer Streifen und GIF
SIDE = {"2m": (150, 40, 600, 420), "8m": (327, 180, 220, 140)}
CLOSE = {"2m": (340, 75, 174, 300), "8m": (391, 205, 72, 100)}


def run(command, **options):
    return subprocess.run(command, check=True, **options)


def ffmpeg(*args):
    run(["ffmpeg", "-v", "error", "-y", *args])


def label(text, size=20):
    return f"drawtext={FONT}:text='{text}':x=8:y=8:fontsize={size}:fontcolor=white:box=1:boxcolor=black@0.6:boxborderw=4"


def crop(box):
    x, y, w, h = box
    return f"crop={w}:{h}:{x}:{y}"


def record(args):
    model = os.path.join(WORK, "quelle")
    os.makedirs(model, exist_ok=True)
    for ending in ("glb", "png"):
        with open(os.path.join(model, "kohlebecken." + ending), "wb") as f:
            run(["git", "show", MODEL_REF + ending], cwd=ROOT, stdout=f)
    textures = os.path.join(WORK, "modell")
    made = run([args.blender_python, "-I", os.path.join(HERE, "kohlebecken_texturen.py"), "--modell", model, "--aus", textures],
               capture_output=True, text=True)
    stats = [line[6:] for line in made.stdout.splitlines() if line.startswith("STATS ")][0]
    for cache in glob.glob(os.path.join(HERE, "..", "**", "__pycache__"), recursive=True):
        shutil.rmtree(cache)

    run(["dotnet", "build", "src/SilverAndAsh.Game", "-m:2", "-v", "q", "--nologo"], cwd=ROOT)
    raw = os.path.join(WORK, "roh")
    shutil.rmtree(raw, ignore_errors=True)
    env = dict(os.environ, TEMP=WORK, TMP=WORK, SILVERANDASH_BRAZIERPROBE=textures, SILVERANDASH_BRAZIERPROBE_CANDLE=CANDLE)
    # der Ordnername "combat" macht daraus einen Kampfraum, 6 m hoch
    done = run(["dotnet", "run", "--no-build", "--project", "src/SilverAndAsh.Game", "--", "--room",
                os.path.join(HERE, "combat", "kohlebeckenraum.txt"), "--no-enemies", "--seed", "7",
                "--photo", "entrance", "--hidden", "--out", raw], cwd=ROOT, env=env, capture_output=True, text=True)
    lines = [line for line in done.stdout.splitlines() if line.startswith("PROBE")]
    if not lines:
        raise SystemExit("Die Probe hat nichts gemeldet:\n" + done.stdout + done.stderr)
    with open(os.path.join(WORK, "probe.txt"), "w", encoding="utf-8") as f:
        f.write("STATS " + stats + "\n" + "\n".join(lines) + "\n")


def films():
    raw = os.path.join(WORK, "roh")
    frames = lambda view, variant: ["-framerate", "20", "-i", os.path.join(raw, f"{view}-{variant}", "%03d.png")]
    video = ["-c:v", "libx264", "-preset", "slow", "-crf", "24", "-pix_fmt", "yuv420p"]
    for view, metres in (("2m", "2 m"), ("8m", "8 m")):
        for variant in ("a", "b"):
            ffmpeg(*frames(view, variant), "-vf", f"scale=1708:960:flags=neighbor,{label(NAMES[variant] + ', ' + metres, 26)}",
                   *video, os.path.join(HERE, f"film_{variant}_{view}.mp4"))
        x, y, w, h = SIDE[view]
        zoom = 2 if view == "2m" else 3
        parts = "".join(f"[{i}]{crop(SIDE[view])},scale={w * zoom // 2 * 2 if view == '8m' else w}:-2:flags=neighbor,"
                        f"{label(NAMES[v].split(' (')[0] + ', ' + metres, 18)}[{v}];" for i, v in enumerate(("ohne", "a", "b")))
        ffmpeg(*frames(view, "ohne"), *frames(view, "a"), *frames(view, "b"), "-filter_complex",
               parts + "[ohne][a][b]hstack=3", *video, os.path.join(HERE, f"vergleich_{view}.mp4"))
    # Nahblick auf die Glut (1,3 m, leicht von oben): nur ein Standbild je Fassung
    ffmpeg("-i", os.path.join(raw, "nah-ohne", "033.png"), "-i", os.path.join(raw, "nah-a", "033.png"),
           "-i", os.path.join(raw, "nah-b", "033.png"), "-filter_complex",
           "".join(f"[{i}]crop=420:340:217:80,scale=840:680:flags=neighbor,{label(NAMES[v].split(' (')[0])}[{v}];"
                   for i, v in enumerate(("ohne", "a", "b"))) + "[ohne][a][b]hstack=3",
           "-frames:v", "1", os.path.join(HERE, "nah.png"))
    for variant in ("a", "b"):
        # GIF: eine Schleife (2 s), oben 2 m, rechts daneben 8 m dreifach vergroessert
        ffmpeg(*frames("2m", variant), *frames("8m", variant), "-filter_complex",
               f"[0]{crop(CLOSE['2m'])},scale=348:600:flags=neighbor[n];[1]{crop(CLOSE['8m'])},scale=288:400:flags=neighbor,"
               f"pad=288:600:0:100:black[f];[n][f]hstack,trim=end_frame=40,split[s][t];[s]palettegen=stats_mode=full[p];"
               f"[t][p]paletteuse=dither=none", "-loop", "0", os.path.join(HERE, f"clip_{variant}.gif"))
        # Streifen: 10 Bilder aus einer Sekunde (jedes zweite), oben 2 m, darunter 8 m
        ffmpeg(*frames("2m", variant), *frames("8m", variant), "-filter_complex",
               f"[0]select='between(n\\,20\\,39)*not(mod(n\\,2))',{crop(CLOSE['2m'])},tile=10x1:padding=4[n];"
               f"[1]select='between(n\\,20\\,39)*not(mod(n\\,2))',{crop(CLOSE['8m'])},scale=144:200:flags=neighbor,"
               f"tile=10x1:padding=34[f];[f]pad=1776:ih:(ow-iw)/2:0:black[g];[n]pad=1776:ih:0:0:black[m];[m][g]vstack",
               "-frames:v", "1", os.path.join(HERE, f"streifen_{variant}.png"))


def measure():
    """Zaehlt im fertigen Bild: helles Gold im Becken (R ab 175, G ab 130, R-B ab 105: Messing 4 bis 7, nicht die warm
    beschienene Wand), Gold, das in allen 40 Bildern stillsteht, und das Licht am Boden."""
    raw = os.path.join(WORK, "roh")

    def pixels(view, variant, box, frame_count=40):
        x, y, w, h = box
        data = run(["ffmpeg", "-v", "error", "-framerate", "20", "-i", os.path.join(raw, f"{view}-{variant}", "%03d.png"),
                    "-vf", crop(box), "-frames:v", str(frame_count), "-f", "rawvideo", "-pix_fmt", "rgb24", "-"],
                   capture_output=True).stdout
        size = w * h * 3
        return [data[i * size:(i + 1) * size] for i in range(frame_count)]

    out = {}
    # nur das Becken (Glut und Flammen), ohne Kerze und Funde
    bowl = {"2m": (342, 140, 170, 150)}      # bei 8 m nimmt der Nebel jedem Gold die Schwelle
    for view, box in bowl.items():
        for variant in ("ohne", "a", "b"):
            frames = pixels(view, variant, box)
            always = None
            counts = []
            for frame in frames:
                bright = {i for i in range(0, len(frame), 3)
                          if frame[i] >= 175 and frame[i + 1] >= 130 and frame[i] - frame[i + 2] >= 105}
                counts.append(len(bright))
                always = bright if always is None else always & bright
            out[f"helles_gold_{view}_{variant}"] = dict(min=min(counts), mittel=round(sum(counts) / len(counts)),
                                                        max=max(counts), stillstehend=len(always))
    # Boden links vor dem Becken (ausserhalb des Schalenschattens): mittlere Helligkeit je Bild
    floor = (300, 385, 90, 30)
    for variant in ("ohne", "a", "b"):
        means = []
        for frame in pixels("2m", variant, floor, 120):
            means.append(sum(0.299 * frame[i] + 0.587 * frame[i + 1] + 0.114 * frame[i + 2]
                             for i in range(0, len(frame), 3)) / (len(frame) / 3))
        out[f"boden_helligkeit_{variant}"] = dict(min=round(min(means), 1), mittel=round(sum(means) / len(means), 1),
                                                  max=round(max(means), 1))
    for variant in ("a", "b"):
        values = [float(v) for v in open(os.path.join(raw, f"2m-{variant}", "licht.csv")).read().split()]
        out[f"lichtfaktor_{variant}"] = dict(min=round(min(values), 3), max=round(max(values), 3))
    with open(os.path.join(HERE, "messwerte.txt"), "w", encoding="utf-8", newline="\n") as f:
        probe = open(os.path.join(WORK, "probe.txt"), encoding="utf-8").read()
        f.write(re.sub(r"\r", "", probe))
        for key, value in out.items():
            f.write(f"BILD {key} {json.dumps(value)}\n")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--blender-python", default=BLENDER_PYTHON)
    parser.add_argument("--ohne-aufnahme", action="store_true", help="Filme und Messwerte aus den vorhandenen Einzelbildern")
    args = parser.parse_args()
    os.makedirs(WORK, exist_ok=True)
    if not args.ohne_aufnahme:
        record(args)
    films()
    measure()


if __name__ == "__main__":
    main()
