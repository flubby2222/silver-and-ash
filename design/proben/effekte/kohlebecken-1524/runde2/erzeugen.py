"""Erzeugt Runde 2 der Kohlebecken-Probe (#1524) neu: Modell, Auflage-Messung, Glut-Texturen, Aufnahme, Filme, Messwerte.

Alt ist Fassung A aus Runde 1 (Modell aus 59d0be7f, Texturen aus ../kohlebecken_texturen.py), neu das Ergebnis von
kohlen.py. Braucht den Probe-Code im Spiel (Commit "NICHT FUER MAIN" auf chore/kohlebecken-effekt-1524), den Commit
59d0be7f (chore/props-paket2-1465), .NET, Blender und ffmpeg. Startet das Spiel nur mit verstecktem Fenster;
Arbeitsdateien in tmp/kohlebecken-1524/ im Worktree.

    python -I erzeugen.py [--blender <blender.exe>] [--ohne-aufnahme]
"""
import argparse
import glob
import hashlib
import importlib.util
import json
import os
import shutil
import subprocess
import sys

sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__))
_spec = importlib.util.spec_from_file_location("runde1", os.path.join(HERE, "..", "erzeugen.py"))
R1 = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(R1)
run, ffmpeg, label, crop, ROOT, WORK = R1.run, R1.ffmpeg, R1.label, R1.crop, R1.ROOT, R1.WORK

STAND = "59d0be7f"
ORDNER = "design/proben/grafik/props-paket2-1465/"
BLENDER = "D:/Program Files/Blender Foundation/Blender 5.3/blender.exe"
RAW = os.path.join(WORK, "roh2")
# Ausschnitte im Bild von 854 x 480 (x, y, breit, hoch) und die Vergroesserung im Vergleich
SHOTS = {"2m": ((277, 90, 300, 330), 2), "8m": ((367, 180, 120, 140), 4), "nah": ((217, 70, 420, 360), 2),
         "seite": ((217, 70, 420, 340), 2), "ghul": ((187, 30, 480, 440), 1)}
NAMES = {"alt": "alt (Runde 1, A)", "neu": "neu (Runde 2, A)"}


def blender(exe, script, *args):
    done = subprocess.run([exe, "--background", "--python-exit-code", "3", "--python", os.path.join(HERE, script), "--",
                           *args], capture_output=True, text=True, encoding="utf-8", errors="replace")
    if done.returncode:
        raise SystemExit(script + " ist gescheitert:\n" + done.stdout[-4000:] + done.stderr[-4000:])
    return done.stdout


def record(args):
    source = os.path.join(WORK, "quelle2")
    old = os.path.join(WORK, "quelle")
    for folder in (source, old):
        os.makedirs(folder, exist_ok=True)
    archive = os.path.join(WORK, "quelle2.tar")
    run(["git", "archive", "-o", archive, STAND, "tools/models", ORDNER + "props.py", ORDNER + "palette.json",
         ORDNER + "runde2/props.py"], cwd=ROOT)
    shutil.unpack_archive(archive, source, "tar")
    os.remove(archive)
    for ending in ("glb", "png"):
        with open(os.path.join(old, "kohlebecken." + ending), "wb") as f:
            run(["git", "show", f"{STAND}:{ORDNER}runde2/modell/kohlebecken.{ending}"], cwd=ROOT, stdout=f)

    # neues Modell mit Glut-Texturen, dann die Auflage-Messung an beiden Modellen
    new = os.path.join(WORK, "neu")
    shutil.rmtree(new, ignore_errors=True)
    blender(args.blender, "kohlen.py", "--quelle", source, "--aus", new)
    keep = os.path.join(HERE, "modell")
    os.makedirs(keep, exist_ok=True)
    for name in ("kohlebecken.glb", "kohlebecken.png", "punkte.txt", "stats.json"):
        shutil.copy(os.path.join(new, name), os.path.join(keep, name))
    checked = os.path.join(WORK, "pruef")
    os.makedirs(checked, exist_ok=True)
    blender(args.blender, "pruefen.py", "--alt", os.path.join(old, "kohlebecken.glb"), "--neu",
            os.path.join(new, "kohlebecken.glb"), "--aus", checked)
    shutil.copy(os.path.join(checked, "auflage.txt"), os.path.join(HERE, "auflage.txt"))
    ffmpeg("-i", os.path.join(checked, "seite_alt.png"), "-i", os.path.join(checked, "seite_neu.png"), "-filter_complex",
           f"[0]{label('alt - gruen ohne Auflage', 18)}[a];[1]{label('neu', 18)}[b];[a][b]vstack",
           "-frames:v", "1", os.path.join(HERE, "seite_schnitt.png"))

    # alte Glut (Runde 1) wie damals, neue Sammlung fuer die Probe
    past = os.path.join(WORK, "alt")
    shutil.rmtree(past, ignore_errors=True)
    run([R1.BLENDER_PYTHON, "-I", "-B", os.path.join(HERE, "..", "kohlebecken_texturen.py"), "--modell", old, "--aus", past],
        capture_output=True)
    shutil.copy(os.path.join(past, "flammen.txt"), os.path.join(new, "flammen.txt"))
    with open(os.path.join(new, "models.sha256"), "w", newline="\n") as f:
        for name in sorted(os.listdir(new)):
            if name.endswith((".glb", ".png")):
                data = open(os.path.join(new, name), "rb").read()
                f.write(f"{hashlib.sha256(data).hexdigest()} {len(data)} {name}\n")

    run(["dotnet", "build", "src/SilverAndAsh.Game", "-m:2", "-v", "q", "--nologo"], cwd=ROOT)
    shutil.rmtree(RAW, ignore_errors=True)
    env = dict(os.environ, TEMP=WORK, TMP=WORK, SILVERANDASH_BRAZIERPROBE=new, SILVERANDASH_BRAZIERPROBE_OLD=past,
               SILVERANDASH_BRAZIERPROBE_CANDLE=R1.CANDLE)
    done = run(["dotnet", "run", "--no-build", "--project", "src/SilverAndAsh.Game", "--", "--room",
                os.path.join(HERE, "..", "combat", "kohlebeckenraum.txt"), "--no-enemies", "--seed", "7",
                "--photo", "entrance", "--hidden", "--out", RAW], cwd=ROOT, env=env, capture_output=True, text=True)
    lines = [line for line in done.stdout.splitlines() if line.startswith("PROBE")]
    if not lines:
        raise SystemExit("Die Probe hat nichts gemeldet:\n" + done.stdout + done.stderr)
    with open(os.path.join(WORK, "probe2.txt"), "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")


def frames(view, variant):
    return ["-framerate", "20", "-i", os.path.join(RAW, f"{view}-{variant}", "%03d.png")]


def pair(view, extra=""):
    """Filter: Ausschnitt alt | neu nebeneinander, vergroessert, beschriftet."""
    box, zoom = SHOTS[view]
    size = f"scale={box[2] * zoom}:{box[3] * zoom}:flags=neighbor"
    metres = {"2m": ", 2 m", "8m": ", 8 m"}.get(view, "")
    return "".join(f"[{i}]{extra}{crop(box)},{size},{label(NAMES[v] + metres, 18)}[{v}];"
                   for i, v in enumerate(("alt", "neu"))) + "[alt][neu]hstack"


def films():
    video = ["-c:v", "libx264", "-preset", "slow", "-crf", "22", "-pix_fmt", "yuv420p"]
    for view in ("2m", "8m"):
        ffmpeg(*frames(view, "alt"), *frames(view, "neu"), "-filter_complex", pair(view), *video,
               os.path.join(HERE, f"vergleich_{view}.mp4"))
    for view in ("seite", "ghul"):
        ffmpeg(*frames(view, "alt"), *frames(view, "neu"), "-filter_complex", pair(view), *video,
               os.path.join(HERE, f"vergleich_{view}.mp4"))
    for view in ("nah", "seite", "ghul"):
        ffmpeg("-i", os.path.join(RAW, f"{view}-alt", "033.png"), "-i", os.path.join(RAW, f"{view}-neu", "033.png"),
               "-filter_complex", pair(view), "-frames:v", "1", os.path.join(HERE, f"{view}.png"))
    # GIF: eine Schleife (2 s), links alt, rechts neu, aus 2 m
    box, _ = SHOTS["2m"]
    ffmpeg(*frames("2m", "alt"), *frames("2m", "neu"), "-filter_complex",
           pair("2m") + ",scale=600:330:flags=neighbor,trim=end_frame=40,split[s][t];[s]palettegen=stats_mode=full[p];[t][p]paletteuse=dither=none",
           "-loop", "0", os.path.join(HERE, "clip_2m.gif"))
    # Streifen der neuen Fassung: 10 Bilder aus einer Sekunde (jedes zweite), oben 2 m, darunter 8 m
    near, far = SHOTS["2m"][0], SHOTS["8m"][0]
    ffmpeg(*frames("2m", "neu"), *frames("8m", "neu"), "-filter_complex",
           f"[0]select='between(n\\,20\\,39)*not(mod(n\\,2))',{crop(near)},scale={near[2] // 2}:{near[3] // 2}:flags=neighbor,"
           f"tile=10x1:padding=4[n];[1]select='between(n\\,20\\,39)*not(mod(n\\,2))',{crop(far)},"
           f"scale={near[2] // 2}:{far[3] * near[2] // 2 // far[2]}:flags=neighbor,tile=10x1:padding=4[f];[n][f]vstack",
           "-frames:v", "1", os.path.join(HERE, "streifen_neu.png"))


def pixels(view, variant, box, count):
    x, y, w, h = box
    data = run(["ffmpeg", "-v", "error", *frames(view, variant), "-vf", crop(box), "-frames:v", str(count),
                "-f", "rawvideo", "-pix_fmt", "rgb24", "-"], capture_output=True).stdout
    size = w * h * 3
    return [data[i * size:(i + 1) * size] for i in range(count)]


def measure():
    """Zaehlt im fertigen Bild (2 m, Becken) helles Gold, rot-orange Glut und Blutrot; dazu das Licht an Boden und Wand."""
    out = {}
    bowl = (342, 140, 170, 150)
    for variant in ("alt", "neu"):
        gold, ember, blood = [], [], []
        for frame in pixels("2m", variant, bowl, 40):
            g = e = b = 0
            for i in range(0, len(frame), 3):
                red, green, blue = frame[i], frame[i + 1], frame[i + 2]
                if red >= 175 and green >= 130 and red - blue >= 105:
                    g += 1
                elif red >= 90 and red - blue >= 60:
                    hue = 60 * (green - blue) / (red - min(green, blue))
                    if 6 <= hue <= 34:
                        e += 1
                    elif hue < 6:
                        b += 1
            gold.append(g)
            ember.append(e)
            blood.append(b)
        out[f"becken_2m_{variant}"] = {name: dict(min=min(v), mittel=round(sum(v) / len(v)), max=max(v))
                                       for name, v in (("helles_gold_px", gold), ("rotorange_px", ember),
                                                       ("blutrot_px", blood))}
    floor = (300, 385, 90, 30)
    for variant in ("alt", "neu"):
        means = [sum(0.299 * f[i] + 0.587 * f[i + 1] + 0.114 * f[i + 2] for i in range(0, len(f), 3)) / (len(f) / 3)
                 for f in pixels("2m", variant, floor, 120)]
        out[f"boden_helligkeit_{variant}"] = dict(min=round(min(means), 1), mittel=round(sum(means) / len(means), 1),
                                                  max=round(max(means), 1))
        wall = [sum(0.299 * f[i] + 0.587 * f[i + 1] + 0.114 * f[i + 2] for i in range(0, len(f), 3)) / (len(f) / 3)
                for f in pixels("2m", variant, (470, 20, 120, 60), 120)]
        out[f"wand_helligkeit_{variant}"] = dict(min=round(min(wall), 1), max=round(max(wall), 1))
        values = [float(v) for v in open(os.path.join(RAW, f"2m-{variant}", "licht.csv")).read().split()]
        out[f"lichtfaktor_{variant}"] = dict(min=round(min(values), 3), max=round(max(values), 3))
    with open(os.path.join(HERE, "messwerte.txt"), "w", encoding="utf-8", newline="\n") as f:
        f.write(open(os.path.join(WORK, "probe2.txt"), encoding="utf-8").read().replace("\r", ""))
        f.write("STATS " + json.dumps(json.load(open(os.path.join(HERE, "modell", "stats.json"), encoding="utf-8"))) + "\n")
        for key, value in out.items():
            f.write(f"BILD {key} {json.dumps(value)}\n")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--blender", default=BLENDER)
    parser.add_argument("--ohne-aufnahme", action="store_true", help="Filme und Messwerte aus den vorhandenen Einzelbildern")
    args = parser.parse_args()
    os.makedirs(WORK, exist_ok=True)
    if not args.ohne_aufnahme:
        record(args)
    films()
    measure()
    for cache in glob.glob(os.path.join(HERE, "..", "..", "**", "__pycache__"), recursive=True):
        shutil.rmtree(cache)


if __name__ == "__main__":
    main()
