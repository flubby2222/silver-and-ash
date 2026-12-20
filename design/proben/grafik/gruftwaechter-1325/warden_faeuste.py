"""Gemalte Faeuste (Runde 5, #1325): Finger, Knoechel und Daumen nur Textur. Felder 32 x 16 im freien Feld "bone".
Zeile 0 = unten. Farben nur aus Haut/Knochen (HK) wie die Haende der Runde 2."""
import numpy as np
from warden_texturen import HK, FIELDS

X, Y = np.meshgrid(np.arange(32), np.arange(16))


def finger_feld(achse_senkrecht, versatz):
    """Fingerseite = halbe Umfangsbreite (16 Texel). achse_senkrecht (Stab): Finger uebereinander (quer zur Achse);
    sonst (haengende Faust): Finger nebeneinander (laengs der Achse)."""
    u = (X + versatz) % 32
    out = np.zeros((16, 32, 3)) + HK[3]
    front = (u >= 8) & (u < 24)
    out[~front] = HK[4]                                   # Handruecken: heller
    out[(~front) & (Y >= 12)] = HK[5]                     # Lichtkante oben
    if achse_senkrecht:
        for r0 in (0, 4, 8, 12):                         # vier Finger uebereinander, je 3 Zeilen + Spalt
            f = front & (Y >= r0) & (Y < r0 + 3)
            out[f] = HK[4]
            out[f & (Y == r0 + 2)] = HK[5]
            out[f & (Y == r0)] = HK[3]
            out[front & (Y == r0 + 3)] = HK[1]
        out[(u >= 24) & (u < 26)] = HK[2]                 # Knoechel-Kante am Rand der Fingerseite
        out[(u >= 6) & (u < 8)] = HK[2]
    else:
        for c0 in (8, 12, 16, 20):                       # vier Finger nebeneinander, je 3 Spalten + Spalt
            f = (u >= c0) & (u < c0 + 3)
            out[f] = HK[4]
            out[f & (u == c0)] = HK[5]
            out[f & (u == c0 + 2)] = HK[3]
            out[(u == c0 + 3) & (u < 24)] = HK[1]
            out[f & (Y >= 13)] = HK[2]                    # Fingerspitzen unten im Schatten
        out[(u >= 6) & (u < 8)] = HK[2]
        out[(u >= 24) & (u < 26)] = HK[2]
    out[Y == 0] = HK[2]                                   # untere Kante dunkler
    kn = (Y >= 6) & (Y <= 8) & (((u + 2) % 8) < 3) & ~front   # zwei Knoecheln auf dem Handruecken
    out[kn] = HK[6]
    return out


def make_atlas(a, versatz_r=0, versatz_l=0):
    x0, y0 = FIELDS["bone"]
    a = a.copy()
    a[y0:y0 + 16, x0:x0 + 32] = finger_feld(True, versatz_r)
    a[y0 + 16:y0 + 32, x0:x0 + 32] = finger_feld(False, versatz_l)
    return a
