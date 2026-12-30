"""Pruefung der Runde 6: alles aus pruefen5.py, dazu fuer das Ansetzen (Tick 0 bis 42) Kopf, Handstreckung, Weg, Tempo und Hoehe je Entfernung.
Aufruf (Blender-Python): pruefen6.py [A|B ...] [--stolpern]   --stolpern = Gegenprobe: das Ansetzen der Runde 5; muss Funde zum Laden bringen."""
import sys

import numpy as np

import runde5
import runde6
from figur import ARME, AT, GROESSE as G, Modell
from lauf import lauf
from pruefen5 import pruefe

KOPF, HUEFTE_VOR, LADEN = 3.0, -5., 8.   # Grad Nicken nach unten, cm der Zehen vor der Huefte beim Laden, cm


def weiteste(m):
    """So weit greift die Hand im Lauf des Spiels vor das Gesicht: weiter darf sie auch beim Ansetzen nicht."""
    return max((max(e[ARME[a][1]][:, 2].max() for a in ARME) - e[1][:, 2].max()) * G * 100 for e in (m.ecken(lauf(i / 18)) for i in range(18)))


def ansetzen(b):
    """Laedt er oder faellt er? Vor dem Abstoss muessen die Fuesse vor der Huefte stehen und das Becken tiefer sinken als die Schulter."""
    m, funde, blick, zeh, becken, schulter, hoehe, knie = b.mod, [], [], [], [], [], [], []
    for t in range(0, 43):
        w = b.w[t]
        f = m.rahmen(w)
        nase = f[1][2, :3]
        blick.append(np.degrees(np.arctan2(nase[1], nase[2])))
        zeh.append([(b.stelle(w, g)[0][1] - f[7][3, 2]) * G * 100 for g in "lr"])
        becken.append(f[7][3, 1] * G * 100)
        schulter.append((f[3][3, 1] + f[5][3, 1]) / 2 * G * 100)
        hoehe.append(max(p[:, 1].max() for i, p in enumerate(m.ecken(w)) if i in (1, 2)) * G * 100)
        knie.append(min(f[8][3, 1], f[10][3, 1]) * G * 100)
    t0 = b.ABSTOSS
    luft = [(b.mod.ecken(b.w[t])[ARME[a][1]], b.mod.ecken(b.w[t])[1], t) for t in range(9, 63) for a in ARME]
    offen = [((h[:, 2].max() - k[:, 2].max()) * G * 100, h[:, 1].min() * G * 100, t) for h, k, t in luft]
    hoch = max((x for x in offen if x[0] > 5), key=lambda x: x[1], default=(0, 0, 0))
    if hoch[1] > 20:
        funde.append("Hand schwebt %.0f cm ueber dem Boden vor dem Gesicht, Tick %d" % hoch[1:])
    z = {"weg_cm": b.ort[42, 1] * G * 100, "flug_m_s": b.v_flug * G * 60, "blick_von": min(blick[8:43]), "blick_bis": max(blick[8:43]),
         "kopf_ab_cm": hoehe[0] - min(hoehe), "becken_ab": becken[0] - becken[t0], "schulter_ab": schulter[0] - schulter[t0],
         "zeh_vor_huefte": min(zeh[t0]), "knie": knie[t0]}
    if min(zeh[t0]) < LADEN:
        funde.append("laedt nicht: Fuss nur %.0f cm vor der Huefte beim Abstoss" % min(zeh[t0]))
    if z["becken_ab"] < z["schulter_ab"]:
        funde.append("faellt nach vorn: Schulter sinkt %.0f cm, Becken nur %.0f" % (z["schulter_ab"], z["becken_ab"]))
    if min(blick[8:43]) < blick[0] - KOPF:
        funde.append("Kopf nickt %.1f Grad nach unten" % (blick[0] - min(blick[8:43])))
    return z, funde


if __name__ == "__main__":
    mod, n = Modell(), 0
    print("Hand vor dem Gesicht im Lauf des Spiels: %.0f cm" % weiteste(mod))
    wahl = [k for k in sys.argv[1:] if k in runde6.FASSUNGEN] or list(runde6.FASSUNGEN)
    klassen = [("Runde 5", runde5.Sprung)] if "--stolpern" in sys.argv else [(k, runde6.FASSUNGEN[k]) for k in wahl]
    for name, klasse in klassen:
        for weit in (4, 5.5, 7):
            for treffer in (True, False):
                b = klasse(weit, treffer, mod)
                z, f = pruefe(b, 0. if name == "A" else 1., weiteste(mod))
                if not treffer:
                    z2, f2 = ansetzen(b)
                    z, f = {**z, **z2}, f + f2
                n += len(f)
                print(name, weit, "Treffer" if treffer else "daneben", {k: tuple(round(float(x), 1) if not isinstance(x, str) else x for x in np.atleast_1d(np.array(q, dtype=object))) for k, q in z.items()})
                for x in f:
                    print("   FUND", x)
    print("Funde:", n)
