"""Runde 23 (Issue #907): drei Ambience-Flaechen ohne Beat. Nur die Chorflaeche von r18-b (Ensemble, Vokalformung u -> o -> u, Hall); kein Schlagwerk, kein Tick, kein Motiv, keine Glocke.

Unterschied nur ueber Tonart/Lage, Akkordtempo und Helligkeit (Formantgewichte, Zahl der Vokalzyklen), nicht ueber mehr Stimmen.
Takt = 4 s (60 BPM), 24 Takte = 96 s je Schleife.
"""
import bauen_r3 as R
import bauen_r6 as B6
import bauen_r7 as B7
import bauen_r8 as B8

STUECKE = {
    1: dict(name="Tiefe", tonart="C-Moll / Ab (Orgelpunkt C2)", bpm=60, bars=24, cycle=24,
            chords=[[36, 43, 48, 51], [36, 44, 48, 51]], roots=[36, 36], plan=[(0, 16), (1, 8)],
            formant=(0.3, 0.09, 0.02), low=0.8, zyklen=1),
    2: dict(name="Wiegen", tonart="E-Moll / C/E (Pedal E2)", bpm=60, bars=24, cycle=24,
            chords=[[40, 47, 52, 55], [40, 48, 52, 55]], roots=[40, 40], plan=[(0, 12), (1, 12)],
            formant=R.FORMANT, low=R.LOW, zyklen=2),
    3: dict(name="Weite", tonart="D-Dur (Dadd9 - G maj7 - Aadd9)", bpm=60, bars=24, cycle=24,
            chords=[[50, 57, 64, 66], [55, 62, 66, 71], [57, 64, 69, 73]], roots=[50, 55, 57], plan=[(0, 8), (1, 8), (2, 8)],
            formant=(0.3, 0.2, 0.12), low=0.35, zyklen=3),
}


def anwenden(nr):
    P = STUECKE[nr]
    B7.BPM = P["bpm"]
    B7.BARS = B6.BARS = P["bars"]
    B7.CYCLE = B6.CYCLE = P["cycle"]
    R.CHORDS, R.ROOTS, R.PLAN = P["chords"], P["roots"], P["plan"]
    B6.BELLS = B7.BELLS = ()
    B7.BELL_SKIP = set()
    B6.MOTIV_PLAN = B7.MOTIV_PLAN = []
    B7.KURVEN.clear()
    B7.KURVEN.update(dict(flaeche=[(0, 1), (P["bars"], 1)]))
    B7.W.clear()
    B7.W.update({k: B7.kurve(v) for k, v in B7.KURVEN.items()})
    B7.PIECES = []
    B8.FENSTER = (0, 3)
    import bauen_r14 as B14
    B14.FENSTER = (0, 3)
    return P
