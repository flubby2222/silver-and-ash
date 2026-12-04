"""Runde 22 (Issue #907): Stueck 4 genau wie r19 (G-Moll harmonisch, 108 BPM, Chor-Motiv, Bass-Solo); nur die Glockenspur entfaellt (in bauen_r22.py)."""
import stuecke_r19 as S19
import stuecke_r20 as S20

TICK_HZ = S20.TICK_HZ                 # 235 Hz, wie in r19
STUECKE = {4: S20.ORIGINAL[4]}        # r19-Fassung


def bass_events(P):
    return S19.bass_events(P)


def anwenden(nr):
    S19.STUECKE[4] = S20.ORIGINAL[4]
    return S19.anwenden(4)
