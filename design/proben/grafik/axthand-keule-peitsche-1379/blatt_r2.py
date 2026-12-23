"""Bilder der zweiten Runde #1379 (KEINE Spielbilder): heute gegen Runde 1 gegen Runde 2, Ruhe gross, Axt-Hand daneben
und das Rundum-Blatt.

  python design/proben/grafik/axthand-keule-peitsche-1379/blatt_r2.py <blender.exe> <arbeitsordner> <axt_ich.png>
Braucht <art>_faust.glb (Runde 1) und <art>_faust_r2.glb samt haltung_*.json in diesem Ordner. <axt_ich.png> ist die
Ich-Sicht der angenommenen Axt-Hand (Runde 14, #1064, Branch axt-r6). Schreibt hierher: ich_sicht_r2.png,
ruhe_club_r2.png, ruhe_whip_r2.png, axt_vergleich_r2.png, rundum_r2.png.
"""
import json
import os
import shutil
import sys

HIER = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HIER, "..", "..", "..", ".."))
sys.path.insert(0, HIER)
SCHRIFT = "fontfile='C\\:/Windows/Fonts/arial.ttf'"
PHASEN = (("ruhe", 1.0, 0.0), ("ausholen", 1.0, 1.0), ("hieb", 0.06, 0.0), ("treffer", 0.40, 0.0))
AXT_GRAU = [101, 97, 111]                                    # Hintergrund der Axt-Abnahmebilder


def lauf(cmd):
    import subprocess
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
    blender, tmp, axt = sys.argv[1], os.path.abspath(sys.argv[2]), os.path.abspath(sys.argv[3])
    r2 = os.path.join(tmp, "r2")
    os.makedirs(r2, exist_ok=True)
    for art in ("club", "whip"):
        shutil.copy(os.path.join(HIER, "%s_faust_r2.glb" % art), os.path.join(r2, "%s_faust.glb" % art))
        shutil.copy(os.path.join(HIER, "haltung_%s_r2.json" % art), os.path.join(r2, "haltung_%s.json" % art))
    auftraege, zeilen = [], []
    for art, wort in (("club", "Keule"), ("whip", "Peitsche")):
        for kurz, wann, aermel, starr in (("heute", "heute", "heute", False), ("r1", "Runde 1", HIER, True),
                                          ("r2", "Runde 2", r2, False)):
            zeile = []
            for phase, progress, wind in PHASEN:
                bild = os.path.join(tmp, "%s_%s_%s.png" % (art, kurz, phase))
                auftraege.append({"art": art, "aermel": aermel, "starr": starr, "progress": progress, "wind": wind,
                                  "bild": bild})
                zeile.append((bild, "%s %s - %s" % (wort, wann, phase)))
            zeilen.append(zeile)
        auftraege.append({"art": art, "aermel": r2, "gross": 2, "bild": os.path.join(HIER, "ruhe_%s_r2.png" % art)})
        auftraege.append({"art": art, "aermel": r2, "nebel": AXT_GRAU, "bild": os.path.join(tmp, "%s_grau.png" % art)})
    jobs = os.path.join(tmp, "auftraege_r2.json")
    with open(jobs, "w", encoding="utf-8") as f:
        json.dump(auftraege, f)
    kopf = [blender, "-b", "-t", "2", "--factory-startup", "--python-exit-code", "1", "--python"]
    lauf(kopf + [os.path.join(HIER, "ansicht.py"), "--", jobs])
    kacheln(os.path.join(HIER, "ich_sicht_r2.png"), zeilen, 427, 240)
    kacheln(os.path.join(HIER, "axt_vergleich_r2.png"),
            [[(axt, "Axt - angenommene Hand"), (os.path.join(tmp, "club_grau.png"), "Keule Runde 2"),
              (os.path.join(tmp, "whip_grau.png"), "Peitsche Runde 2")]], 854, 480)
    lauf(kopf + [os.path.join(HIER, "kombi.py"), "--", tmp, "_r2"])
    lauf(kopf + [os.path.join(ROOT, "tools", "rundum-blatt.py"), "--", os.path.join(tmp, "keule_faust.glb"), tmp,
                 "--mirror", "--name", "rundum_r2.png", "--ansichten", "0,90,180,45:30", "--ziel", "0,0.06,0",
                 "--ausschnitt", "0.50", "--width", "420", "--height", "480", "--vergleich",
                 ",".join(os.path.join(tmp, n) for n in ("klinge.glb", "keule_heute.glb", "peitsche_faust.glb"))])
    shutil.copy(os.path.join(tmp, "rundum_r2.png"), os.path.join(HIER, "rundum_r2.png"))
    print("FERTIG", HIER)


if __name__ == "__main__":
    main()
