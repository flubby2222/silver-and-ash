"""Eine Haltung aus dem Kriechen des starken Ghuls, wie das Spiel sie zeigt (GhoulLeapProbe.Log, Runde 1): die linke Hand setzt gerade auf, die
rechte schwingt vor, der linke Fuss ist hinten, der rechte setzt gleich auf. Eine halbe Runde weiter ist sie gespiegelt. Zeile = 20 Werte."""
import numpy as np

TEMPO = .06410   # Ghul-Meter je Tick
HALTUNG = np.array([-15.6312, 15.3381, -14.7750, 42.8066, -29.5110, -44.3636, 57.5963, -23.7986, 33.2311, 34.8243, 9.1288, 0.0000, 0.0000, 0.1261, -2.4988, 4.9975, 7.2897, -4.8368, 2.0552, 0.0000])
SPIEGEL = [0, 1, 2, 5, 6, 3, 4, 9, 10, 7, 8, 12, 11, 13, 14, 15, 16, 17, 18, 19]
VORZEICHEN = np.array([1] * 14 + [-1] * 5 + [1])


def gespiegelt(w):
    return w[SPIEGEL] * VORZEICHEN
