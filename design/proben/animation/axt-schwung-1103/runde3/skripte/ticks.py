"""Ticks 8 bis 12 jedes Schwungs, der Nachschlag und die von der Axt verdeckte Pistole aus den Matrizen-Logs.

Aufruf (Blenders Python): python -I ticks.py <wurzel des repositorys> <log> [<log> ...]
Baut auf ../../skripte/messen.py auf (dessen Funktionen, ohne dessen Auswertung).
"""
import os
import sys

sys.dont_write_bytecode = True
R1 = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "skripte")
sys.path.insert(0, R1)
quelle = open(os.path.join(R1, "messen.py"), encoding="utf-8").read()
exec(quelle[:quelle.index("\nfor pfad in sys.argv")])
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from haltung import bild_schnell  # noqa: E402


def raster(teile, stufe):  # noqa: F811
    """Dasselbe Bild wie raum.raster, aber alle Dreiecke auf einmal (etwa 80-mal schneller)."""
    return bild_schnell([(v[f], np.broadcast_to(m, (len(f),))) for v, f, m in teile], stufe)[0]


def pistole_verdeckt(n, stufe=3):
    """Bildpunkte der Pistole samt Arm, die Axt, Faust oder Axt-Arm verdecken."""
    pistole = [(*teil, 3) for teil in n[3:]]
    allein = raster(pistole, stufe) == 3
    alles = raster([(*n[0], 1), (*n[1], 2), (*n[2], 2)] + pistole, stufe)
    return int((allein & (alles != 3)).sum()) * stufe * stufe


for pfad in sys.argv[2:]:
    zeilen, verdeckt_max, verdeckt_bei, flach_min, flach_bei = [], 0, 0, 999.0, 0
    vorher, beginn = 0.0, None
    for bild, schwung, _, frames in lies(pfad):
        if schwung < vorher and beginn is None:
            beginn = bild - 1  # das erste Bild eines Schwungs zeigt schon Tick 1
        vorher = schwung
        n = gezeichnet(frames)
        v = pistole_verdeckt(n)
        if v > verdeckt_max:
            verdeckt_max, verdeckt_bei = v, bild
        if beginn is None or schwung >= 1:
            continue
        tick = bild - beginn
        _, _, arm = faust_und_arm(n, frames[0])
        if 0.25 <= schwung <= 0.45 and arm < flach_min:
            flach_min, flach_bei = arm, tick
        if 8 <= tick <= 12:
            kopf = n[0][0][KOPF]
            mitte = projiziere(kopf).mean(0).round().astype(int).tolist()
            px = bild_werte(n)[0]
            fy, frei, _ = faust_und_arm(n, frames[0])
            zeilen.append(f"  Tick {tick:2d} (Schwung {schwung:.3f}): Kopf {mitte}, {px} px, Faust y {fy:.0f}, "
                          f"Arm {arm:.0f} Grad, Stulpe über der Leiste {frei} px")
    print(f"== {os.path.basename(pfad)}")
    print("\n".join(zeilen))
    print(f"  Nachschlag (Schwung 0,25 bis 0,45): Arm mindestens {flach_min:.0f} Grad (Tick {flach_bei})")
    print(f"  Pistole samt Arm verdeckt: höchstens {verdeckt_max} px (Bild {verdeckt_bei})")
