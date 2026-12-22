"""Alle Bilder der Probe #1379 (KEINE Spielbilder): Ich-Sicht vorher/nachher und Rundum-Blaetter.

  python design/proben/grafik/axthand-keule-peitsche-1379/blatt.py <blender.exe> <arbeitsordner>
Braucht die gebauten <art>_faust.glb und haltung_<art>.json in diesem Ordner. Schreibt hierher:
ich_sicht.png (heute gegen neu, Ruhe und drei Schlagphasen), ruhe_club.png / ruhe_whip.png (Spielaufloesung),
rundum.png (Seiten: vorn, rechts, hinten, schraeg oben; Zeilen: Silberklinge und Keule aus dem Spiel, Peitsche neu,
Keule neu). Mit --b <ordner_club> <ordner_whip> zusaetzlich variante_b.png (heute | A | B in Ruhe).
"""
import json
import os
import shutil
import subprocess
import sys

HIER = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HIER, "..", "..", "..", ".."))
SCHRIFT = "fontfile='C\\:/Windows/Fonts/arial.ttf'"
PHASEN = (("ruhe", 1.0, 0.0), ("ausholen", 1.0, 1.0), ("hieb", 0.06, 0.0), ("treffer", 0.40, 0.0))


def lauf(cmd):
    r = subprocess.run(cmd, capture_output=True, text=True, errors="replace")
    fehler = [z for z in (r.stdout + r.stderr).splitlines() if "Traceback" in z or "Error" in z]
    if r.returncode != 0 or fehler:
        sys.exit("FEHLER %s\n%s" % (cmd[:4], (r.stdout + r.stderr)[-2000:]))


def kacheln(ziel, zeilen, breite, hoehe):
    """zeilen = Liste von Listen (bild, beschriftung)."""
    ein, filt, lage = [], [], []
    k = 0
    for y, zeile in enumerate(zeilen):
        for x, (bild, text) in enumerate(zeile):
            ein += ["-i", bild]
            filt.append("[%d:v]scale=%d:%d:flags=neighbor,drawtext=%s:text='%s':x=6:y=5:fontsize=15:fontcolor=white:"
                        "box=1:boxcolor=black@0.6[k%d]" % (k, breite, hoehe, SCHRIFT, text, k))
            lage.append("%d_%d" % (x * (breite + 4), y * (hoehe + 4)))
            k += 1
    filt.append("".join("[k%d]" % i for i in range(k)) + "xstack=inputs=%d:layout=%s:fill=white" % (k, "|".join(lage)))
    lauf(["ffmpeg", "-y", "-loglevel", "error"] + ein + ["-filter_complex", ";".join(filt), "-frames:v", "1", ziel])


def main():
    blender, tmp = sys.argv[1], os.path.abspath(sys.argv[2])
    os.makedirs(tmp, exist_ok=True)
    b = [sys.argv[sys.argv.index("--b") + 1], sys.argv[sys.argv.index("--b") + 2]] if "--b" in sys.argv else []
    auftraege, zeilen = [], []
    for art, wort in (("club", "Keule"), ("whip", "Peitsche")):
        for aermel, wann in (("heute", "heute"), (HIER, "neu (A)")):
            zeile = []
            for phase, progress, wind in PHASEN:
                bild = os.path.join(tmp, "%s_%s_%s.png" % (art, "heute" if aermel == "heute" else "neu", phase))
                auftraege.append({"art": art, "aermel": aermel, "progress": progress, "wind": wind, "bild": bild})
                zeile.append((bild, "%s %s - %s" % (wort, wann, phase)))
            zeilen.append(zeile)
    for art, ordner in zip(("club", "whip"), b):
        auftraege.append({"art": art, "aermel": os.path.abspath(ordner), "bild": os.path.join(tmp, "%s_b.png" % art)})
    jobs = os.path.join(tmp, "auftraege.json")
    with open(jobs, "w", encoding="utf-8") as f:
        json.dump(auftraege, f)
    kopf = [blender, "-b", "-t", "2", "--factory-startup", "--python-exit-code", "1", "--python"]
    lauf(kopf + [os.path.join(HIER, "ansicht.py"), "--", jobs])
    kacheln(os.path.join(HIER, "ich_sicht.png"), zeilen, 427, 240)
    for art in ("club", "whip"):
        shutil.copy(os.path.join(tmp, "%s_neu_ruhe.png" % art), os.path.join(HIER, "ruhe_%s.png" % art))
    if b:
        kacheln(os.path.join(HIER, "variante_b.png"),
                [[(os.path.join(tmp, "%s_heute_ruhe.png" % a), "%s heute" % w),
                  (os.path.join(tmp, "%s_neu_ruhe.png" % a), "%s A - Kragen wie Axt" % w),
                  (os.path.join(tmp, "%s_b.png" % a), "%s B - Waffe unveraendert" % w)]
                 for a, w in (("club", "Keule"), ("whip", "Peitsche"))], 427, 240)
    lauf(kopf + [os.path.join(HIER, "kombi.py"), "--", tmp])
    lauf(kopf + [os.path.join(ROOT, "tools", "rundum-blatt.py"), "--", os.path.join(tmp, "keule_faust.glb"), tmp,
                 "--mirror", "--name", "rundum.png", "--ansichten", "0,90,180,45:30", "--ziel", "0,0.06,0",
                 "--ausschnitt", "0.50", "--width", "420", "--height", "480", "--vergleich",
                 ",".join(os.path.join(tmp, n) for n in ("klinge.glb", "keule_heute.glb", "peitsche_faust.glb"))])
    shutil.copy(os.path.join(tmp, "rundum.png"), os.path.join(HIER, "rundum.png"))
    print("FERTIG", HIER)


main()
