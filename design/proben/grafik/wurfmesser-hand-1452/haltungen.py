"""Haltungen der Wurfhand (Issue #1452) und ihre Lage im Bild. Werte in Handachsen (mm, Grad) und Dateiachsen (Meter wie im Spiel)."""
import math

import numpy as np

import wurfhand as WH

K = 0.85                                                 # Hand-mm -> Datei-mm
MESSER = 0.74                                            # Messer-mm (Erzeugermass) -> Datei-mm
AUFLAGE = (-1.2, -0.3)                                   # Luft Zeigefinger/Daumen (Hand-mm); negativ, weil die Klinge an der Griffstelle duenner ist als ihr Ruecken
n_ = WH.n_

# Fassung a: nur ein Messer, die uebrigen Finger locker eingerollt. Folge: haelt, gibt frei, ausgeschwungen.
A_HALT = dict(Zeige=(4, (46, 44, 16)), Mittel=(1, (50, 57, 35)), Ring=(-5, (59, 70, 40)), Klein=(-10, (64, 72, 40)),
              griff=48, zurueck=9.0, hoch=(0.6, 0.5, 0.2), weg=0.0, quer=14.0)
A_FREI = dict(Zeige=(6, (30, 24, 10)), Mittel=(0, (40, 46, 26)), Ring=(-5, (48, 56, 32)), Klein=(-10, (52, 56, 32)),
              griff=48, zurueck=9.0, hoch=(0.6, 0.5, 0.2), weg=0.0, daumen=(54, 96, 44))
A_WEIT = dict(Zeige=(10, (14, 16, 8)), Mittel=(1, (22, 26, 14)), Ring=(-9, (29, 32, 18)), Klein=(-16, (33, 34, 20)),
              griff=48, zurueck=9.0, hoch=(0.6, 0.5, 0.2), weg=0.0, daumen=(72, 96, 28))

# Fassung b: zwei weitere Messer klemmen mit der Klinge zwischen Mittel-, Ring- und kleinem Finger; diese drei bleiben beim Wurf stehen.
B_REST = dict(Mittel=(1, (50, 56, 34)), Ring=(-10, (57, 58, 36)), Klein=(-24, (62, 58, 36)),
              mehr=(("Mittel", "Ring", -10, 90, 14), ("Ring", "Klein", -7, 90, 5)))
B_HALT, B_FREI, B_WEIT = ({**h, **B_REST} for h in (A_HALT, A_FREI, A_WEIT))
HALTUNGEN = {"a": [A_HALT, A_FREI, A_WEIT], "b": [B_HALT, B_FREI, B_WEIT]}


def klemme(fs, eins, zwei, winkel, punkt, kipp=0.0):
    """Messer zwischen zwei Fingern auf Hoehe der Mittelgelenke. winkel: Griff von den Fingern (0) zum Handruecken (90), Grad.
    negativ: zur Handflaeche.
    punkt: Stelle der Klinge (mm vor dem Ansatz), die klemmt. kipp: Griff zur Daumenseite (Grad)."""
    a, b = fs[eins], fs[zwei]
    ort = (a["gel"][1] * b["r"] + b["gel"][1] * a["r"]) / (a["r"] + b["r"])
    x = n_(a["gel"][1] - b["gel"][1])
    w = math.radians(winkel)
    griff = np.array((0, math.cos(w), -math.sin(w)))
    griff = n_(griff - x * (x @ griff))
    griff, x = WH.drehen(griff, np.cross(griff, x), kipp), WH.drehen(x, np.cross(griff, x), kipp)
    z = -griff
    return np.stack([x, np.cross(z, x), z], 1), ort + z * (WH.GRIFFPUNKT - punkt) * MESSER / K


def fertig(h):
    """Traegt den Daumen nach (Beere auf die andere Seite der Klinge oder auf `daumen`) und nennt die Lagen der Messer."""
    fs = {n: WH.finger(n, *h[n]) for n in WH.FINGER}
    M, ort, n = WH.messerlage(fs, h["griff"], MESSER / K, zurueck=h["zurueck"], luft=AUFLAGE[0])
    ziel = ort + n * (2.7 * MESSER / K + AUFLAGE[1] + h["weg"])
    quer = rahmen().T @ np.array((1.0, 0.5, 0.0))         # quer ueber die Klinge, vom Auge aus nach links: die Beere liegt sichtbar auf
    ziel = ziel + n_(quer - n * (n @ quer)) * h.get("quer", 0.0)
    if "daumen" in h:
        ziel, n = np.array(h["daumen"], float), n_((0.2, -0.6, -0.75))
    return dict(h, Daumen=(ziel, -n, h["hoch"])), [(M, ort)] + [klemme(fs, *m) for m in h.get("mehr", ())]


# Lage der Hand im Bild (Dateiachsen: x links, y hoch, z vorn): Unterarm, Handachse, Handflaeche.
ARM = n_((0.42, 0.52, 0.70))                              # Richtung Ellbogen -> Hand
HANDACHSE = n_((0.38, 0.42, 0.82))
FLAECHE = (0.80, -0.10, -0.55)                            # wohin die Handflaeche zeigt (wird rechtwinklig gemacht)
GELENK = np.array((-0.150, -0.105, 0.160))                # Handgelenk


def rahmen():
    y = HANDACHSE
    z = n_(np.array(FLAECHE) - y * (y @ np.array(FLAECHE)))
    x = np.cross(y, z)
    return np.stack([x, y, z], 1)
