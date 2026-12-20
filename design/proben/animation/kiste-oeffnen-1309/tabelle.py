"""Erzeugt die Zeittabellen (Markdown) aus kiste_zeit.py: python -I tabelle.py > tabellen.md"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import kiste_zeit as Z

for s in range(1, 6):
    T = Z.total(s)
    print("### Stufe %d: %s (%d Ticks = %.2f s bis das Stück schwebt)\n" % (s, Z.TIER_NAMES[s - 1], T, T / 60))
    print("| Phase | Beginn (Tick) | Dauer (Ticks) | Was sich bewegt |")
    print("|---|---|---|---|")
    for (n, b, d, t) in Z.phasen(s):
        print("| %s | %d | %s | %s |" % (n, b, d if d else "offen", t))
    print("| Neues Stück: Drehung | %d | %d | Zusatzdrehung 360 Grad (ease-in-out), dazu 30 Grad/s weiter |" % (T, Z.TURN_DUR))
    print("| Neues Stück: Scherben | %d | 46 | dunkler Filter platzt in 16 Scherben ab (Platzhalter), Stück zeigt seine echten Farben; Einsatz in der Mitte der Drehung, wenn sie am schnellsten ist |" % Z.burst_tick(s))
    print()
