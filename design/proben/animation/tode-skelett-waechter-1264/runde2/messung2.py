"""Messwerte Runde 2 des Gruftwaechters: B aus Runde 1 neben B neu, Gegenproben an B neu.

Zusaetzlich zu messung.py: wie weit ragen Oberschenkel und Schienbein durch den Wappenrock (sichtbar = ihre Ecken
liegen VOR der Vorderbahn des Rocks, obwohl der Rock sie verdeckt), Kopfhoehe und Neigung des Gesichts.
Aufruf (Blender-Python):  python messung2.py <Repository> <Tabelle B Runde 1> <Tabelle B neu>
"""
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
import gemeinsam as g  # noqa: E402
import messung as m  # noqa: E402

repo, alt, neu = sys.argv[1:4]
for name, pfad in (("B Runde 1", alt), ("B neu", neu)):
    urspruenge, zuordnung, bilder = g.lies(pfad)
    zeilen, rot = m.miss(repo, "waechter", urspruenge, zuordnung, bilder)
    print(f"== waechter {name} ({len(bilder)} Ticks)")
    for z in zeilen:
        print("  " + z)
    teile = m.koerper(repo, "waechter", urspruenge, zuordnung)
    p = m.lagen(teile, urspruenge, bilder)
    nr = {n: i for i, (n, _, _) in enumerate(teile)}
    je = []
    for t in range(0, len(bilder), 4):
        tief = m.tiefen(teile, p, t)
        je.append((max((v for (a, b), v in tief.items() if {a, b} & {"tabard"} and {a, b} & {"thigh_l", "thigh_r"}), default=0.0), t))
    print("  Rock/Oberschenkel: Eckpunkt im anderen Teil hoechstens %.0f mm (Tick %d), am Start %.0f mm, am Ende %.0f mm"
          % (max(je)[0], max(je)[1], je[0][0], je[-1][0]))
    kopf = p[nr["head"]]
    auge = np.array([0.0, 1.6, 6.0])
    dreh = g.matrix(g.q_norm(bilder[-1, nr["head"], 3:]))
    vorn = dreh @ np.array([0.0, 0.0, 1.0])
    zum = auge - kopf[-1].mean(0)
    winkel = np.degrees(np.arccos(vorn @ zum / np.linalg.norm(zum)))
    print("  Kopf am Ende: Oberkante %.2f m (Start %.2f), Gesicht %.0f Grad vom Blick (6 m) weg" % (kopf[-1, :, 1].max(), kopf[0, :, 1].max(), winkel))
    if name == "B neu":
        # Die Beuteplaetze der Probe (Figurraum, vorne links aus Spielersicht): Abstand zum Koerper unterhalb von 0,5 m.
        ab = []
        for x, z in ((-1.25, 0.8), (-1.3, 0.55), (-1.15, 1.45), (-1.35, 1.1), (-1.0, 0.45)):
            naechste = []
            for q in p:
                tief_ = q[38:].reshape(-1, 3)
                tief_ = tief_[tief_[:, 1] < 0.5]
                if len(tief_):
                    naechste.append(np.hypot(tief_[:, 0] - x, tief_[:, 2] - z).min())
            ab.append(min(naechste))
        print("  Beute ab Tick 38: kleinster Abstand Platzmitte zum Koerper (unter 0,5 m Hoehe) "
              + ", ".join("%.2f" % a for a in ab) + " m")
    print("  rot: " + (", ".join(sorted(rot)) or "nichts"))
    if name == "B neu":
        print("  Gegenproben an B neu:")
        for z in m.gegenproben(repo, "waechter", urspruenge, zuordnung, bilder):
            print("  " + z)
