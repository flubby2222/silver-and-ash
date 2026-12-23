"""Bilder der dritten Runde #1379 (KEINE Spielbilder): heute gegen Runde 2 gegen Runde 3, Ruhe gross, die angenommene
Axt-Hand daneben (Ruhe, Hieb, Treffer) und das Rundum-Blatt.

  python design/proben/grafik/axthand-keule-peitsche-1379/blatt_r3.py <blender.exe> <arbeitsordner> <axt-ordner> <axt-modul>
<axt-ordner> enthaelt axt_faust_final.glb und haltung.json, <axt-modul> die tools/models mit axt_haltung.py (beides aus dem
Probe-Branch axt-r6, Runde 14, #1064). Braucht <art>_faust_r2.glb, <art>_faust_r3.glb samt haltung_*.json in diesem Ordner.
Schreibt hierher: ich_sicht_r3.png, ruhe_club_r3.png, ruhe_whip_r3.png, axt_vergleich_r3.png, rundum_r3.png und
spiel_<art>_r3.png (Ruhe in 854 x 480),
vorschlag_bewegung_r3.png (Hieb und Treffer mit gehaltener Keulenbiegung - eine Bewegungsaenderung, die nicht im Spiel ist).
"""
import json
import os
import shutil
import sys

HIER = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HIER, "..", "..", "..", ".."))
sys.path.insert(0, HIER)
from blatt_r2 import AXT_GRAU, PHASEN, kacheln, lauf  # noqa: E402


def main():
    blender, tmp, axt, modul = [os.path.abspath(p) for p in sys.argv[1:5]]
    ordner = {}
    for runde in ("r2", "r3"):
        ordner[runde] = os.path.join(tmp, runde)
        os.makedirs(ordner[runde], exist_ok=True)
        for art in ("club", "whip"):
            shutil.copy(os.path.join(HIER, "%s_faust_%s.glb" % (art, runde)), os.path.join(ordner[runde], "%s_faust.glb" % art))
            shutil.copy(os.path.join(HIER, "haltung_%s_%s.json" % (art, runde)), os.path.join(ordner[runde], "haltung_%s.json" % art))
    auftraege, zeilen, vergleich, vorschlag = [], [], [], []
    for art, wort in (("club", "Keule"), ("whip", "Peitsche")):
        for kurz, wann, aermel in (("heute", "heute", "heute"), ("r2", "Runde 2", ordner["r2"]), ("r3", "Runde 3", ordner["r3"])):
            zeile = []
            for phase, progress, wind in PHASEN:
                bild = os.path.join(tmp, "%s_%s_%s.png" % (art, kurz, phase))
                auftraege.append({"art": art, "aermel": aermel, "progress": progress, "wind": wind, "bild": bild})
                zeile.append((bild, "%s %s - %s" % (wort, wann, phase)))
            zeilen.append(zeile)
        auftraege.append({"art": art, "aermel": ordner["r3"], "gross": 2, "bild": os.path.join(HIER, "ruhe_%s_r3.png" % art)})
    for art, wort, aermel in (("axt", "Axt (angenommen)", axt), ("club", "Keule Runde 3", ordner["r3"]),
                              ("whip", "Peitsche Runde 3", ordner["r3"])):
        zeile = []
        for phase, progress, wind in PHASEN:
            if phase == "ausholen":
                continue
            bild = os.path.join(tmp, "%s_grau_%s.png" % (art, phase))
            auftraege.append({"art": art, "aermel": aermel, "modul": modul, "progress": progress, "wind": wind, "bild": bild,
                              "nebel": AXT_GRAU})
            zeile.append((bild, "%s - %s" % (wort, phase)))
        vergleich.append(zeile)
    for art, wort in (("club", "Keule"), ("whip", "Peitsche")):
        zeile = []
        for phase, progress, wind in PHASEN[2:]:
            for kurz, wann, halten in (("jetzt", "Schwung von heute", False), ("halten", "Biegung gehalten", True)):
                bild = os.path.join(tmp, "%s_%s_%s.png" % (art, kurz, phase))
                auftraege.append({"art": art, "aermel": ordner["r3"], "halten": halten, "progress": progress, "wind": wind,
                                  "bild": bild})
                zeile.append((bild, "%s %s - %s" % (wort, phase, wann)))
        vorschlag.append(zeile)
    jobs = os.path.join(tmp, "auftraege_r3.json")
    with open(jobs, "w", encoding="utf-8") as f:
        json.dump(auftraege, f)
    kopf = [blender, "-b", "-t", "2", "--factory-startup", "--python-exit-code", "1", "--python"]
    lauf(kopf + [os.path.join(HIER, "ansicht.py"), "--", jobs])
    kacheln(os.path.join(HIER, "ich_sicht_r3.png"), zeilen, 427, 240)
    kacheln(os.path.join(HIER, "axt_vergleich_r3.png"), vergleich, 569, 320)
    kacheln(os.path.join(HIER, "vorschlag_bewegung_r3.png"), vorschlag, 427, 240)
    for art in ("club", "whip"):                                 # Spielaufloesung 854 x 480
        shutil.copy(os.path.join(tmp, "%s_r3_ruhe.png" % art), os.path.join(HIER, "spiel_%s_r3.png" % art))
    lauf(kopf + [os.path.join(HIER, "kombi.py"), "--", tmp, "_r3"])
    lauf(kopf + [os.path.join(ROOT, "tools", "rundum-blatt.py"), "--", os.path.join(tmp, "keule_faust.glb"), tmp,
                 "--mirror", "--name", "rundum_r3.png", "--ansichten", "0,90,180,45:30", "--ziel", "0,0.03,0",
                 "--ausschnitt", "0.50", "--width", "420", "--height", "480", "--vergleich",
                 ",".join(os.path.join(tmp, n) for n in ("klinge.glb", "keule_heute.glb", "peitsche_faust.glb"))])
    shutil.copy(os.path.join(tmp, "rundum_r3.png"), os.path.join(HIER, "rundum_r3.png"))
    print("FERTIG", HIER)


main()
