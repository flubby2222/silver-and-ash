"""Linke Handschuh-Hand um den Griff der Silberklinge (Issue #1583), Machart der Pistolenhand (#1358): je Finger ein Schlauch.

Achsen in Millimetern im Rahmen von blade_whole.glb: z zur Spitze (Parierstange bei 0, Griff -76..-7, Knauf bis -99), +y liegt der
Handruecken, die Finger laufen von dort ueber +x nach -y um den Griff und zurueck, der Daumen kommt ueber -x entgegen.
Der Unterarm laeuft in der Ebene y = fest auf den Griff zu; WINKEL ist der Winkel zwischen Unterarm und Klinge.
"""
import math
import os
import sys

import numpy as np

WURZEL = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), *[".."] * 5))
sys.path.insert(0, os.path.join(WURZEL, "tools", "models"))
import schlauchhand as SH                                                              # noqa: E402

HANDZEILE = 124                                               # Zeile der Lederstufen in klinge.png (von unten)
WINKEL = 44.0
_a = math.radians(WINKEL)
ARM = np.array((math.sin(_a), -0.10, math.cos(_a)))          # Ellbogen -> Hand
ARM /= np.linalg.norm(ARM)
GELENK = np.array((-52.0, 43.0, -84.0))                       # Handgelenk

# Je Finger: z am Griff, Dicke, Grundgelenk (x, y), Ende des Fingers (Winkel um den Griff, 0 = +x, -90 = -y)
FINGER = {"Zeige": (-17.6, 9.4, (13, 33), -94), "Mittel": (-36.0, 9.7, (20, 34), -138),
          "Ring": (-54.2, 9.2, (25, 33), -146), "Klein": (-70.6, 8.3, (28, 31), -146)}
GRIFF = 18.4


def _finger(z, r, grund, ende):
    """Bahn um den Griff: Grundgelenk, Mittelgelenk vorn, Endgelenk, Kuppe. Die Finger steigen zum Mittelgelenk etwas an."""
    k = np.array((*grund, z - 7.0))
    m = GRIFF + r + 0.6                                       # Abstand der Mittellinie vom Griff
    def um(w, mehr=0.0, dz=0.0):
        a = math.radians(w)
        return np.array(((m + mehr) * math.cos(a), (m + mehr) * math.sin(a), z + dz))
    return [(*(k + (-32, 9.5, -22)), r * 0.55), (*(k + (-13, 8.0, -8.5)), r * 0.9), (*(k + (-1, 4.6, -1)), r + 1.3), (*(k + (6, -1, 0.5)), r + 1.0),
            (*(0.5 * (k + (6, -2, 0.5)) + 0.5 * um(8, 5, 1)), r + 0.1), (*um(5, 5.5, 0.8), r - 0.6), (*um(-14, 4.4, 0.8), r - 0.6),
            (*um(-42, 1.2, 0.6), r - 0.2), (*um(-68, 1.4, 0), r + 0.1),
            (*um(0.5 * (ende - 68), 0.2, -0.6), r - 0.5), (*um(ende, 0, -1.2), r - 1.6), (*um(ende - 11, -0.6, -1.6), r * 0.42)]


def bauen():
    netz = SH.neu()
    k = np.array((-ARM[2], 0, ARM[0]))                        # quer ueber die Hand, zur Daumenseite
    w = GELENK
    # Mittelhand: vom schmalen Handgelenk zu den vier Grundgelenken aufgefaechert (breite Achse quer zur Hand).
    hand = [(*(w - 26 * ARM), 25, 19), (*(w - 14 * ARM), 25, 19), (*w, 25.5, 18), (*(w + 17 * ARM), 28, 17.0), (-24, 40.0, -65, 32.0, 14.8),
            (-6, 36.5, -52, 35.5, 13.4), (8, 34.0, -45.5, 36, 11.6), (19, 31.5, -42, 33, 9.0), (25, 30.0, -41, 28, 6.0)]
    SH.schlauch(netz, "Hand", hand, k, 12, {0: "saum", 1: "saum", 6: "knoechel"}, drehung=0.5)
    for name, (z, r, g, e) in FINGER.items():
        SH.schlauch(netz, name, _finger(z, r, g, e), (0, 0, 1), 8, {1: "knoechel", 2: "knoechel", 5: "knoechel"}, drehung=0.5)
    # Daumenballen und Daumen: ueber die Rueckseite des Griffs, die Kuppe liegt neben dem Zeigefinger am Griff an.
    SH.schlauch(netz, "Ballen", [(-48, 38, -66, 13, 12), (-41, 33, -50, 16, 14), (-37, 24, -37, 15.5, 13.5), (-34, 13, -28, 13, 12), (-32, 5, -23, 9, 8)],
                (0, 0, 1), 10, drehung=0.5)
    SH.schlauch(netz, "Daumen", [(-42, 26, -44, 10), (-37, 14, -30, 12.4), (-33.5, 1, -21.5, 11.6), (-31, -9, -18.6, 10.4), (-27.5, -17, -17.6, 10.6),
                                 (-21, -24.0, -17.4, 10.2), (-16.5, -27.2, -17.6, 9.2), (-12.5, -28.6, -18.0, 7.4), (-9.6, -28.8, -18.3, 4.0)],
                (0, 0, 1), 9, {2: "knoechel", 4: "knoechel"}, drehung=0.5)
    netz["v"] = np.array(netz["v"])
    return netz
