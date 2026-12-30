"""Schreibt die Zeilen der Decke (Gewoelbeviertel, Kaempfer, Schlusssteine) in den Plan von Gorms Halle.

Ersetzt in assets/rooms/boss/great-hall.fittings den Abschnitt "The vault"; alles davor bleibt, wie es ist.
Aufruf: python tools/models/gorms_halle/decke_plan.py
"""
import os

WURZEL = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", ".."))
PLAN = os.path.join(WURZEL, "assets", "rooms", "boss", "great-hall.fittings")
XS, ZS = (2, 8, 24, 30), (2, 8, 16, 24, 30)          # Waende und Saeulen der Vorlage great-hall.txt (Meter ab der Ecke)
Y = 4.25
LOCH = (16, 12)                                       # hier faehrt die Wendeltreppe durch (Zeile "stairs", loch_bauen.py, #1813)
KOPF = "# ---- The vault, 4.25 m up: above every fight. Written by tools/models/gorms_halle/decke_plan.py"
out = []


def zeile(name, x, z, grad=0):
    out.append("model %s %g %g %g %g" % (name, x, Y, z, grad))


for x0, x1 in zip(XS, XS[1:]):
    for z0, z1 in zip(ZS, ZS[1:]):
        w, d = x1 - x0, z1 - z0
        if x0 < LOCH[0] < x1 and z0 < LOCH[1] < z1:
            for nummer, (x, z) in enumerate(((x0, z0), (x0, z1), (x1, z1), (x1, z0)), start=1):
                zeile("gewoelbe_loch_%d" % nummer, x, z)
            out.append("model gewoelbe_loch_ring %g 0 %g 0" % LOCH)
            continue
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

with open(PLAN, encoding="utf-8", newline="") as f:
    plan = f.read()
if plan.count(KOPF) != 1:
    raise SystemExit("Der Abschnitt der Decke fehlt in %s: %s" % (PLAN, KOPF))
ende = "\r\n" if "\r\n" in plan else "\n"
davor, danach = plan.split(KOPF)
if "\n# ----" in danach:
    raise SystemExit("Nach der Decke folgt noch ein Abschnitt; sie muss der letzte sein.")
with open(PLAN, "w", encoding="utf-8", newline="") as f:
    f.write(davor + ende.join([KOPF] + out) + ende)
print(len(out), "Teile")
