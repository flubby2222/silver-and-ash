"""Pruefung der Runde 5 ueber alle Phasen: Tempo der Mitte, Gelenke je Tick, Rutschen, Boden, Jaeger, Haende gegen Gesicht.
Aufruf (Blender-Python): pruefen5.py [--steif]   --steif = Gegenprobe: Haltung der Landung haelt auf der Stelle an und die Arme gehen nach vorn; muss rot werden."""
import sys

import numpy as np

from figur import ARME, AT, BEINE, GROESSE as G, Modell
from lauf import lauf
import runde5

BODEN, RUTSCH, JAEGER, SCHLAG = 2.5, 2.0, 4.0, 63      # cm, cm, cm, Tick


def pruefe(b, langsamst=1., hand_vor=0.):
    m, funde, T = b.mod, [], range(-20, b.ende + 21)
    h, o = np.array([b.haltung(t)[0] for t in T]), np.array([b.haltung(t)[1] for t in T]) * G
    v = np.linalg.norm(np.diff(o, axis=0), axis=1) * 60
    g = [i for i in range(20) if i not in (13, 19)]
    d = np.abs(np.diff(h, axis=0))[:, g].max(1)
    grenze = max(np.abs(lauf((i + 1) / 18) - lauf(i / 18))[g].max() for i in range(18))
    z = {"tempo": (v.min(), v.max()), "sprung": np.abs(np.diff(v)).max(), "gelenk": (d.max(), T[int(d.argmax()) + 1]), "grenze": grenze}
    if v.min() < langsamst:
        funde.append("Tempo faellt auf %.2f m/s" % v.min())
    if d.max() > grenze + 3:
        funde.append("Gelenk %.1f Grad je Tick bei Tick %d (Lauf %.1f)" % (d.max(), T[int(d.argmax()) + 1], grenze))
    kopf = [i for i, n in enumerate(m.namen) if "head" in n.lower()][0] if hasattr(m, "namen") else 1
    tief, eng, vorn = [], [], []
    for t in range(0, b.ende + 1):
        w, ort, k = b.haltung(t)
        e = m.ecken(w)
        for i, p in enumerate(e):
            tief.append((-p[:, 1].min() * G * 100, t, i))
        c, s = np.cos(k), np.sin(k)
        for i, p in enumerate(e):
            x, zz = (ort[0] + p[:, 0] * c + p[:, 2] * s - b.jaeger[0]) * G, (ort[1] - p[:, 0] * s + p[:, 2] * c - b.jaeger[1]) * G
            r = np.hypot(x, zz)[p[:, 1] * G < 1.8]
            if len(r):
                eng.append((35 - r.min() * 100, t, i))
        if 9 <= t < SCHLAG:
            gesicht = e[kopf][:, 2].max()
            vorn.append(max((e[ARME[a][1]][:, 2].max() - gesicht) * G * 100 for a in ARME) if t >= 9 else 0)
    z["boden"], z["jaeger"], z["hand_vor_gesicht"] = max(tief), max(eng), (max(vorn), 9 + int(np.argmax(vorn)))
    if max(tief)[0] > BODEN:
        funde.append("Teil %d %.1f cm im Boden, Tick %d" % (max(tief)[2], max(tief)[0], max(tief)[1]))
    if b.treffer and max(eng)[0] > JAEGER:
        funde.append("Teil %d %.1f cm im Jaeger, Tick %d" % (max(eng)[2], max(eng)[0], max(eng)[1]))
    if max(vorn) > hand_vor:
        funde.append("Hand %.1f cm vor dem Gesicht, Tick %d" % (max(vorn), 9 + int(np.argmax(vorn))))
    rutsch = []
    for gl, a in b.auflagen.items():
        for von, bis in a:
            p = [b._welt(b.stelle(b.w[t], gl)[0], t) for t in range(max(von, 1), bis + 1)]
            q = [np.linalg.norm(p[i + 1] - p[i]) * G * 100 for i in range(len(p) - 1)]
            if gl in BEINE:
                q = [abs(p[i + 1][1] - p[i][1]) * G * 100 for i in range(len(p) - 1)]
            rutsch += [(x, von + i + 1, gl) for i, x in enumerate(q)]
    z["rutschen"] = max(rutsch)
    if max(rutsch)[0] > RUTSCH:
        funde.append("%s rutscht %.1f cm bei Tick %d" % (max(rutsch)[2], max(rutsch)[0], max(rutsch)[1]))
    return z, funde


if __name__ == "__main__":
    mod, n = Modell(), 0
    for weit, treffer in ((4, True), (4, False), (5.5, True), (5.5, False), (7, True), (7, False)):
        b = runde5.Sprung(weit, treffer, mod)
        if "--steif" in sys.argv:
            b.ort[72:84] = b.ort[72]
            b.w[45:62, [AT["UpperArmLeft"], AT["UpperArmRight"]]] = 60
        z, f = pruefe(b)
        n += len(f)
        print("%.1f m %s" % (weit, "Treffer" if treffer else "daneben"), {k: tuple(round(float(x), 1) if not isinstance(x, str) else x for x in np.atleast_1d(np.array(q, dtype=object))) for k, q in z.items()})
        for x in f:
            print("   FUND", x)
    print("Funde:", n)
