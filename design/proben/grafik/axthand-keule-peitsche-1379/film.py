"""Film eines ganzen geladenen Schlags (Ruhe bis Ruhe) in der Ich-Sicht, KEIN Spielbild: erst normales Tempo, dann viertel.
Die Zeitschritte sind die aus Core (HandsMotion.Step bei 60 Ticks/s: Ausholen mit WindUpStep, Schlagdauer je Waffe).

  python film.py <blender.exe> <arbeitsordner> <haltungs-ordner> <endung>
<haltungs-ordner> wie bei ansicht.py. Schreibt film_club_<endung>.mp4 und film_whip_<endung>.mp4 neben dieses Skript und
legt die Einzelbilder (ein Bild je Tick) im Arbeitsordner unter film_<waffe>/ ab. Braucht ffmpeg.
"""
import json
import math
import os
import shutil
import subprocess
import sys

HIER = os.path.dirname(os.path.abspath(__file__))
TICK = 1 / 60
DAUER = {"club": 0.28, "whip": 0.9 * 0.7}            # FixedSwingSeconds; WhipPose.SwingShareOfCooldown * cooldown
VOR, LADEN, NACH = 0.25, 1.10, 0.45                   # Ruhe, Halten (voll nach 1 s), Ruhe danach
GRAU = [100, 96, 110]


def ablauf(art):
    """Je Tick (Schwungfortschritt, Ausholen) wie HandsMotion.Step."""
    schwung, wind, aus = 1.0, 0.0, []
    los = round((VOR + LADEN) / TICK)
    for t in range(los + round((DAUER[art] + NACH) / TICK)):
        if t == los:
            schwung = 0.0
        else:
            schwung = min(1.0, schwung + TICK / DAUER[art])
        laedt = round(VOR / TICK) <= t < los
        ziel = 0.25 + 0.75 * min(1.0, (t - round(VOR / TICK)) * TICK / 1.0) if laedt else 0.0
        wind += (ziel - wind) * min(1.0, 2 * (1 - math.exp(-6 * TICK)))
        aus.append((round(schwung, 3), round(wind, 3)))
    return aus


def main():
    blender, tmp, ordner = [os.path.abspath(p) for p in sys.argv[1:4]]
    endung = sys.argv[4]
    auftraege, plan = [], {}
    for art in ("club", "whip"):
        ziel = os.path.join(tmp, "film_" + art)
        os.makedirs(ziel, exist_ok=True)
        bilder, folge = {}, []
        for p, w in ablauf(art):
            if (p, w) not in bilder:
                bilder[(p, w)] = os.path.join(ziel, "bild_%03d.png" % len(bilder))
                auftraege.append({"art": art, "aermel": ordner, "progress": p, "wind": w, "halten": True,
                                  "nebel": GRAU, "bild": bilder[(p, w)]})
            folge.append(bilder[(p, w)])
        plan[art] = (ziel, folge)
    jobs = os.path.join(tmp, "auftraege_film.json")
    with open(jobs, "w", encoding="utf-8") as f:
        json.dump(auftraege, f)
    lauf = subprocess.run([blender, "-b", "-t", "2", "--factory-startup", "--python-exit-code", "1", "--python",
                           os.path.join(HIER, "ansicht.py"), "--", jobs], capture_output=True, text=True)
    if lauf.returncode:
        raise SystemExit(lauf.stdout[-3000:] + lauf.stderr[-3000:])
    for art, wort in (("club", "Keule"), ("whip", "Peitsche")):
        ziel, folge = plan[art]
        teile = []
        # normal: jeder zweite Tick bei 30 Bildern/s; viertel: jeder Tick zwei Bilder lang
        for name, reihe, text in (("normal", folge[::2], "normales Tempo"),
                                  ("viertel", [b for b in folge for _ in (0, 1)], "viertel Tempo")):
            teil = os.path.join(ziel, name)
            shutil.rmtree(teil, ignore_errors=True)
            os.makedirs(teil)
            for i, b in enumerate(reihe):
                shutil.copy(b, os.path.join(teil, "%04d.png" % i))
            teile += ["-framerate", "30", "-i", os.path.join(teil, "%04d.png")]
        schrift = "fontfile='C\\:/Windows/Fonts/arial.ttf':fontsize=18:fontcolor=white:x=10:y=10:text="
        kette = ("[0:v]drawtext=%s'%s - normales Tempo'[a];[1:v]drawtext=%s'%s - viertel Tempo'[b];"
                 "[a][b]concat=n=2:v=1[v]") % (schrift, wort, schrift, wort)
        aus = os.path.join(HIER, "film_%s_%s.mp4" % (art, endung))
        subprocess.run(["ffmpeg", "-y", "-loglevel", "error", *teile, "-filter_complex", kette, "-map", "[v]",
                        "-c:v", "libx264", "-pix_fmt", "yuv420p", "-crf", "20", aus], check=True)
        print("FILM", aus, "ticks", len(folge))


if __name__ == "__main__":
    main()
