"""Runde 24 (Issue #907): die drei Ambience-Flaechen aus r23 mit mehr Bewegung und mehr Klangfarben.

Gleich geblieben: Tonart, 60 BPM, 24 Takte = 96 s je Schleife, Grundcharakter, Lautheit -26 LUFS. Kein Schlagwerk, kein Tick, kein Motiv, keine Glocke.
Neu: vier Akkorde je Schleife (Wechsel auf Taktgrenzen), jede Chorstimme schwillt eigenstaendig an und ab (`schwell`: Zahl der Schwellungen je Schleife, Phase),
die hoeheren Formanten wandern (`wob`), das Stereobild pendelt (`pan`), dazu bis zu drei leise synthetische Schichten (`schichten`: Pegel zur Chorflaeche in dB,
Schwellungen je Schleife, Phase; fehlt ein Name, gibt es die Schicht in diesem Stueck nicht).
"""
import bauen_r3 as R
import bauen_r6 as B6
import bauen_r7 as B7
import bauen_r8 as B8

STUECKE = {
    1: dict(name="Tiefe", tonart="C-Moll", bpm=60, bars=24, cycle=24,
            chords=[[36, 43, 48, 51], [36, 44, 48, 51], [36, 43, 46, 51], [36, 41, 44, 48]], roots=[36, 36, 36, 36],
            plan=[(0, 8), (1, 4), (2, 6), (3, 6)], namen=["Cm", "Ab/C", "Cm7", "Fm/C"],
            formant=(0.3, 0.09, 0.02), low=0.8, zyklen=2, wob=(2, 0.5), pan=(1, 0.30),
            schwell=[(1, 0.00, 0.70), (2, 0.25, 0.70), (3, 0.60, 0.70), (2, 0.85, 0.70)],
            schichten=dict(bordun=(-9.0, 1, 0.0), saege=(-15.0, 2, 0.33), schimmer=(-26.0, 3, 0.66)),
            saege_filter=(300.0, 800.0, 2), schimmer_okt=48),
    2: dict(name="Wiegen", tonart="E-Moll", bpm=60, bars=24, cycle=24,
            chords=[[40, 47, 52, 55], [40, 48, 52, 55], [40, 47, 50, 55], [40, 47, 52, 57]], roots=[40, 40, 40, 40],
            plan=[(0, 6), (1, 6), (2, 6), (3, 6)], namen=["Em", "C/E", "Em7", "Esus4"],
            formant=R.FORMANT, low=R.LOW, zyklen=2, wob=(3, 0.5), pan=(2, 0.30),
            schwell=[(2, 0.00, 0.70), (3, 0.30, 0.70), (4, 0.55, 0.70), (2, 0.80, 0.70)],
            schichten=dict(bordun=(-14.0, 2, 0.5), saege=(-10.0, 2, 0.0), schimmer=(-21.0, 4, 0.25)),
            saege_filter=(450.0, 1100.0, 3), schimmer_okt=48),
    3: dict(name="Weite", tonart="D-Dur", bpm=60, bars=24, cycle=24,
            chords=[[50, 57, 64, 66], [55, 62, 66, 71], [59, 62, 66, 69], [57, 64, 69, 73]], roots=[50, 55, 59, 57],
            plan=[(0, 6), (1, 6), (2, 6), (3, 6)], namen=["Dadd9", "Gmaj7", "Bm7", "A"],
            formant=(0.3, 0.2, 0.12), low=0.35, zyklen=3, wob=(4, 0.5), pan=(3, 0.30),
            schwell=[(3, 0.00, 0.70), (4, 0.20, 0.70), (2, 0.50, 0.70), (3, 0.75, 0.70)],
            schichten=dict(saege=(-19.0, 2, 0.0), schimmer=(-22.0, 3, 0.5)),
            saege_filter=(600.0, 1700.0, 4), schimmer_okt=36),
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
