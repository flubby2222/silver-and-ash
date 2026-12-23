"""Bilder der fuenften Runde #1379 (KEINE Spielbilder): heute gegen Runde 4 gegen Runde 5 in allen vier Phasen, Ruhe gross,
die angenommene Axt-Hand daneben und das Rundum-Blatt. Runde 4 und 5 stehen mit gehaltener Biegung (Vorschlag der Leitung,
im Spiel so noch nicht vorhanden), "heute" mit dem Schwung, wie er im Spiel ist. Runde 5 aendert nur den Aermel: Er ist
ganz Teil der Manschette (faust.py --ring --gestreckt), der Unterarm ist ein verdeckter Stummel weit ausserhalb des Bildes.

  python design/proben/grafik/axthand-keule-peitsche-1379/blatt_r5.py <blender.exe> <arbeitsordner> <axt-ordner> <axt-modul>
<axt-ordner> und <axt-modul> wie bei blatt_r3.py. Braucht <art>_faust_r4/r5.glb, haltung_<art>_r4/r5.json und
whip_rest_r4/r5.glb, whip_strike_r4/r5.glb in diesem Ordner. Die Filme macht film.py.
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
    for runde in ("r4", "r5"):
        ordner[runde] = os.path.join(tmp, runde)
        os.makedirs(ordner[runde], exist_ok=True)
        for art in ("club", "whip"):
            shutil.copy(os.path.join(HIER, "%s_faust_%s.glb" % (art, runde)), os.path.join(ordner[runde], "%s_faust.glb" % art))
            shutil.copy(os.path.join(HIER, "haltung_%s_%s.json" % (art, runde)), os.path.join(ordner[runde], "haltung_%s.json" % art))
        for datei in ("whip_rest", "whip_strike"):
            shutil.copy(os.path.join(HIER, "%s_%s.glb" % (datei, runde)), os.path.join(ordner[runde], datei + ".glb"))
    auftraege, zeilen, vergleich = [], [], []
    for art, wort in (("club", "Keule"), ("whip", "Peitsche")):
        for kurz, wann, aermel in (("heute", "heute", "heute"), ("r4", "Runde 4", ordner["r4"]),
                                   ("r5", "Runde 5", ordner["r5"])):
            zeile = []
            for phase, progress, wind in PHASEN:
                bild = os.path.join(tmp, "%s_%s_%s.png" % (art, kurz, phase))
                auftraege.append({"art": art, "aermel": aermel, "halten": kurz != "heute", "progress": progress, "wind": wind,
                                  "bild": bild})
                zeile.append((bild, "%s %s - %s" % (wort, wann, phase)))
            zeilen.append(zeile)
        auftraege.append({"art": art, "aermel": ordner["r5"], "gross": 2, "bild": os.path.join(HIER, "ruhe_%s_r5.png" % art)})
    for art, wort, aermel in (("axt", "Axt (angenommen)", axt), ("club", "Keule Runde 5", ordner["r5"]),
                              ("whip", "Peitsche Runde 5", ordner["r5"])):
        zeile = []
        for phase, progress, wind in PHASEN:
            bild = os.path.join(tmp, "%s_grau_%s.png" % (art, phase))
            auftraege.append({"art": art, "aermel": aermel, "modul": modul, "halten": art != "axt", "progress": progress,
                              "wind": wind, "bild": bild, "nebel": AXT_GRAU})
            zeile.append((bild, "%s - %s" % (wort, phase)))
        vergleich.append(zeile)
    jobs = os.path.join(tmp, "auftraege_r5.json")
    with open(jobs, "w", encoding="utf-8") as f:
        json.dump(auftraege, f)
    kopf = [blender, "-b", "-t", "2", "--factory-startup", "--python-exit-code", "1", "--python"]
    lauf(kopf + [os.path.join(HIER, "ansicht.py"), "--", jobs])
    kacheln(os.path.join(HIER, "ich_sicht_r5.png"), zeilen, 427, 240)
    kacheln(os.path.join(HIER, "axt_vergleich_r5.png"), vergleich, 427, 240)
    for art in ("club", "whip"):                                 # Spielaufloesung 854 x 480
        shutil.copy(os.path.join(tmp, "%s_r5_ruhe.png" % art), os.path.join(HIER, "spiel_%s_r5.png" % art))
    lauf(kopf + [os.path.join(HIER, "kombi.py"), "--", tmp, "_r5"])
    lauf(kopf + [os.path.join(ROOT, "tools", "rundum-blatt.py"), "--", os.path.join(tmp, "keule_faust.glb"), tmp,
                 "--mirror", "--name", "rundum_r5.png", "--ansichten", "0,90,180,45:30", "--ziel", "0,0.03,0",
                 "--ausschnitt", "0.50", "--width", "420", "--height", "480", "--vergleich",
                 ",".join(os.path.join(tmp, n) for n in ("klinge.glb", "keule_heute.glb", "peitsche_faust.glb"))])
    shutil.copy(os.path.join(tmp, "rundum_r5.png"), os.path.join(HIER, "rundum_r5.png"))
    print("FERTIG", HIER)


main()
