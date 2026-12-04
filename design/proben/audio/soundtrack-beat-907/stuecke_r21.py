"""Runde 21 (Issue #907): Stueck 3 wie r19 (Nachtrag), Stueck 4 wie r20 (Motiv-Aenderung steht in bauen_r21.py), Stueck 5 mit vereinfachtem Motiv.

Stueck 5, Motiv r21 gegen r20: 7 Phrasen mit je 2 Toenen (r20: 9 Phrasen mit je 3 Toenen), erste Note 18 Schritte lang,
zweite Note 26 Schritte lang nach 4 Schritten Pause; nur Toene A4 (69), F#4 (66), C#5 (73), die im jeweiligen Akkord liegen.
Akkorde, Plan, Schlagwerk, Bass, Glocken, Fenster unveraendert gegen r20.
"""
import bauen_r7 as B7
import stuecke_r19 as S19
import stuecke_r20 as S20

TICK_HZ = S20.TICK_HZ
bass_events = S20.bass_events

PHRASEN_5 = {   # Fis-Moll: Fis, A, Cis; D/Fis: D, Fis, A. Zweiter Ton je Phrase bei (Takt +1, Schritt 6)
    "af": [(0, 0, 69, 18, 1.0), (1, 6, 66, 26, 0.85)],      # A4 -> F#4
    "fa": [(0, 0, 66, 18, 1.0), (1, 6, 69, 26, 0.85)],      # F#4 -> A4
    "ca": [(0, 0, 73, 18, 1.0), (1, 6, 69, 26, 0.85)],      # C#5 -> A4
    "fc": [(0, 0, 66, 18, 1.0), (1, 6, 73, 26, 0.85)],      # F#4 -> C#5
    "ac": [(0, 0, 69, 18, 1.0), (1, 6, 73, 26, 0.85)],      # A4 -> C#5
}
PLAN_5 = [("fc", 1), ("fa", 6), ("ca", 14), ("ac", 22), ("fa", 30), ("fc", 37), ("fa", 42)]
R21 = {5: dict(S20.R20[5], phrases=PHRASEN_5, motiv_plan=PLAN_5)}


def anwenden(nr):
    if nr == 5:
        S19.STUECKE[5] = R21[5]
        P = S19.anwenden(5)
        B7.bass_events7 = lambda: S20.bass_events(P)
        return P
    if nr == 3:                       # Nachtrag: Stueck 3 geht von der r19-Fassung aus (C-phrygisch, Cm - Des), nur das Motiv entfaellt
        S19.STUECKE[3] = S20.ORIGINAL[3]
        return S19.anwenden(3)
    return S20.anwenden(nr)


STUECKE = {3: S20.ORIGINAL[3], 4: S20.R20[4], 5: R21[5]}
