"""Schreibt die Zeilen der Decke fuer den Plan der Raumprobe (Viertel, Kaempfer, Schlusssteine) nach a2/decke.txt.

Aufruf: python design/proben/grafik/bossraum-1585/decke_plan.py    danach haengt a2/plan.txt sie mit "include decke.txt" ein.
"""
import os

HIER = os.path.dirname(os.path.abspath(__file__))
XS, ZS = (2, 8, 24, 30), (2, 8, 16, 24, 30)          # Waende und Saeulen der Vorlage great-hall.txt (Meter ab der Ecke)
Y = 4.25
M = "../modelle/"
out = []


def zeile(name, x, z, grad=0):
    out.append("model %s%s.glb %g %g %g %g" % (M, name, x, Y, z, grad))


for x0, x1 in zip(XS, XS[1:]):
    for z0, z1 in zip(ZS, ZS[1:]):
        w, d = x1 - x0, z1 - z0
        # ohne Zusatz: +x +z, um 180 Grad gedreht -x -z; "_l": +x -z, gedreht -x +z. Das 6 x 6 ist um 90 Grad gedreht gleich
        gleich = w == d
        rechts, links = "gewoelbe_%d_%d" % (w, d), "gewoelbe_%d_%d" % (w, d) + ("" if gleich else "_l")
        zeile(rechts, x0, z0)
        zeile(links, x0, z1, 90 if gleich else 0)
        zeile(rechts, x1, z1, 180)
        zeile(links, x1, z0, 270 if gleich else 180)
        zeile("schlussstein", (x0 + x1) / 2, (z0 + z1) / 2)
for x in XS:
    for z in ZS:
        rand_x, rand_z = x in (2, 30), z in (2, 30)
        if not rand_x and not rand_z:
            zeile("kaempfer_saeule", x, z)
            continue
        fx, fz = (1 if x == 2 else -1) if rand_x else 0, (1 if z == 2 else -1) if rand_z else 0
        grad = {(0, 1): 0, (1, 1): 45, (1, 0): 90, (1, -1): 135, (0, -1): 180, (-1, -1): 225, (-1, 0): 270, (-1, 1): 315}[(fx, fz)]
        zeile("kaempfer_wand", x, z, grad)
with open(os.path.join(HIER, "a2", "decke.txt"), "w", encoding="utf-8", newline="\n") as f:
    f.write("# erzeugt von decke_plan.py\n" + "\n".join(out) + "\n")
print(len(out), "Teile")
