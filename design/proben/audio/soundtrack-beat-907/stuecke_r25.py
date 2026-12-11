"""Runde 25 (Issue #907): r23 mit mehr verschiedenen Akkordstufen je Schleife (fuenf statt zwei bzw. drei).

Sonst genau r23: nur die Chorflaeche von r18-b (Ensemble, Vokalformung u -> o -> u, Hall), gleiche Formantgewichte, gleiche Vokalzyklen,
gleiche Kette, 60 BPM, 24 Takte = 96 s. Keine Zusatzschicht, keine Schwellung, keine Formantwelle, kein Stereo-Pendeln.
Hoechster Ton je Stueck wie in r23 (Stueck 1: 51 = Eb3, Stueck 2: 55 = G3, Stueck 3: 73 = C#5), kein Ton darueber.
Pedal: bleibt, solange der Pedalton Akkordton ist (Stueck 1: i, VI, iv auf C; Stueck 2: i, VI, iv auf E); bei III und VII geht der Bass auf den Akkordgrundton.
"""
import bauen_r3 as R
import bauen_r6 as B6
import bauen_r7 as B7
import bauen_r8 as B8

STUECKE = {
    1: dict(name="Tiefe", tonart="C-Moll (Orgelpunkt C2)", bpm=60, bars=24, cycle=24,
            chords=[[36, 43, 48, 51], [36, 44, 48, 51], [36, 41, 44, 48], [39, 43, 46, 51], [34, 41, 46, 50]],
            roots=[36, 36, 36, 39, 34], plan=[(0, 7), (1, 4), (2, 4), (3, 4), (4, 5)],
            namen=["Cm (i)", "Ab/C (VI)", "Fm/C (iv)", "Eb (III)", "Bb (VII)"],
            formant=(0.3, 0.09, 0.02), low=0.8, zyklen=1),
    2: dict(name="Wiegen", tonart="E-Moll (Pedal E2)", bpm=60, bars=24, cycle=24,
            chords=[[40, 47, 52, 55], [40, 48, 52, 55], [40, 45, 48, 52], [43, 47, 50, 55], [38, 45, 50, 54]],
            roots=[40, 40, 40, 43, 38], plan=[(0, 6), (1, 4), (2, 4), (3, 4), (4, 6)],
            namen=["Em (i)", "C/E (VI)", "Am/E (iv)", "G (III)", "D (VII)"],
            formant=R.FORMANT, low=R.LOW, zyklen=2),
    3: dict(name="Weite", tonart="D-Dur", bpm=60, bars=24, cycle=24,
            chords=[[50, 57, 64, 66], [59, 62, 66, 69], [55, 62, 66, 71], [52, 59, 62, 67], [57, 64, 69, 73]],
            roots=[50, 59, 55, 52, 57], plan=[(0, 5), (1, 5), (2, 5), (3, 4), (4, 5)],
            namen=["Dadd9 (I)", "Bm7 (vi)", "Gmaj7 (IV)", "Em7 (ii)", "A (V)"],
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
