"""Haltungen für den rechten Waffenarm einer Figur (Runde 26, Issue #938).

Der Jäger hält die Pistole in zwei Haltungen: "erhoben" (Vorgabe, Pistole in Brusthöhe, Arm angewinkelt) und "gesenkt"
(Pistole am Oberschenkel, Arm locker). Eine Haltung besteht nur aus Zahlen: Lage des Handgelenks der Pistole, Zielrichtung
des Laufs, Richtung des Ellbogens (Pol der Zwei-Knochen-Beugung) und Schulterspannung des Ärmels. Das Modul rechnet nichts
um, sondern setzt diese Werte in die Zustände der Jäger-Skripte (`J11.R_WR_R9`, `J11.AIM`, `J11.ik`); "erhoben" ändert nichts.

Aufruf im Erzeuger vor dem Hauptaufruf:  `HB26.anwenden(J11, SCH_SPANNUNG, "gesenkt")`
Die Achsen sind Spielachsen (x rechts, y oben, z vorn), Meter.
"""
import numpy as np

HALTUNGEN = {
    # Werte der Runde 11 bis 25; wird nie verändert, damit der Jäger "erhoben" Byte für Byte gleich bleibt
    "erhoben": None,
    "gesenkt": {
        "handgelenk": (0.292, 0.905, 0.030),   # Pistolen-Handgelenk neben dem Oberschenkel
        "ziel": (0.030, -0.760, 0.650),        # Lauf zeigt schräg nach vorn unten
        "pol": (0.30, 0.0, -1.0),              # Ellbogen locker nach hinten außen
        "spannung": 0.0,                       # Ärmel fällt ruhig wie am linken Arm
    },
}


def anwenden(j11, spannung, haltung):
    """Setzt die Haltung in J11 (Handgelenk, Ziel, Pol) und in das Spannungswörterbuch des Ärmels. Gibt die Haltung zurück."""
    if haltung not in HALTUNGEN:
        raise SystemExit("Unbekannte Haltung %r, erlaubt: %s" % (haltung, ", ".join(HALTUNGEN)))
    h = HALTUNGEN[haltung]
    if h is None:
        return haltung
    j11.R_WR_R9 = tuple(h["handgelenk"])
    j11.AIM = tuple(h["ziel"])
    pol = np.asarray(h["pol"], float)
    ik_alt = j11.ik

    def ik_pol(sh, wr, l1, l2, _pol):
        return ik_alt(sh, wr, l1, l2, pol)

    j11.ik = ik_pol
    spannung["arm_r"] = h["spannung"]
    return haltung
