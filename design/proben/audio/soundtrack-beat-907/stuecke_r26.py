"""Runde 26 (Issue #907): fuenf Lieder auf den drei Ambience-Flaechen von Runde 25.

Jedes Lied legt einen einfachen Beat (Kick, Tick, Hi-Hat, leise Tom, Bass) ueber eine r25-Flaeche (Akkorde, Formant, Vokalzyklen unveraendert).
Keine Glocke, kein Chor-Motiv (Rezept r19 mit den Urteilen bis r25). Gelegentliche Solos (Bass oder Tom) sind sparsam und begleitet.
Die Flaeche bleibt in Sekunden gleich: Tempo 60/90/120 BPM, der Akkordplan wird mit bpm/60 gestreckt (alle Lieder 96 s = ein Loop).
bass_roots = tatsaechliche Bass-Grundtoene (MIDI); R.ROOTS bekommt +12, weil R.kit() den Stoss eine Oktave unter R.ROOTS baut.
Solo-Muster: Bass (Schritt, Slot in tones[Akkordstufe], Anschlag); Toms (Name, Schritt, Anschlag).
"""
import bauen_r3 as R
import bauen_r6 as B6
import bauen_r7 as B7
import bauen_r8 as B8
import stuecke_r25 as S25

TICK_HZ = {1: 247.0, 2: 233.1, 3: 220.0, 4: 233.1, 5: 247.0}      # B3 (E-Moll), Bb3 (C-Moll), A3 (D-Dur)

TONES = {1: [[0, 3, 7, 10], [0, 3, 8, 12], [0, 5, 8, 12], [0, 4, 7, 12], [0, 4, 7, 12]],
         2: [[0, 3, 7, 10], [0, 3, 8, 12], [0, 5, 8, 12], [0, 4, 7, 12], [0, 4, 7, 12]],
         3: [[0, 4, 7, 12], [0, 3, 7, 10], [0, 4, 7, 11], [0, 3, 7, 10], [0, 4, 7, 12]]}
BASS_ROOTS = {1: [36, 36, 36, 39, 34], 2: [40, 40, 40, 43, 38], 3: [38, 35, 43, 40, 45]}
TOMS = {1: (36, 31), 2: (40, 35), 3: (38, 33)}      # tomE, tomB je Flaeche (C2/G1, E2/H1, D2/A1)


def _plan(f, k):
    return [(ch, int(round(nb * k))) for ch, nb in S25.STUECKE[f]["plan"]]


def _teile(spec):
    return [(n, a, b, lay, txt) for n, a, b, lay, txt in spec]


STUECKE = {
    # 1: Wiegen (E-Moll, 90 BPM), Flaeche 2
    1: dict(
        name="Wiegen 90", flaeche=2, tonart="E-Moll", bpm=90, fenster=(18, 21),
        beat="Kick 1 und 3-und, Tick auf 3, Hi-Hat Achtel, leise Tom auf 2-und und 4-und",
        muster=dict(kick=[(0, 1.0), (10, 0.7)], tick=[(8, 0.9)], ghost=[], hat=[(2, 0.3), (6, 0.3), (10, 0.3), (14, 0.3)],
                    toms=[("tomB", 6, 0.4), ("tomE", 14, 0.45)], bass=[(0, "A", 1.0), (10, "B", 0.7)]),
        kurven=dict(kick=[(0, 0), (3, 0), (6, 1), (30, 1), (34, 0), (36, 0)],
                    snare=[(0, 0), (8, 0), (11, 1), (28, 1), (31, 0), (36, 0)],
                    hat=[(0, 0), (14, 0), (17, 1), (26, 1), (28, 0), (36, 0)],
                    bass=[(0, 0), (4, 0), (7, 1), (31, 1), (34, 0), (36, 0)]),
        solo=None,
        teile=[("A Fläche", 0, 6, "nur Fläche", "die Chorfläche allein (Em, C/E, Am/E, G, D)"),
               ("B Einsatz", 6, 18, "Kick, Bass, Tick, Tom; Hi-Hat ab Takt 15", "Kick und Bass blenden in Takt 4-7 ein, Tick in Takt 9-12, Hi-Hat in Takt 15-18"),
               ("C Zug", 18, 28, "alle", "voller Beat über der Fläche"),
               ("D Ausklang", 28, 36, "alle, ausblendend", "Hi-Hat, Tick, Kick und Bass blenden in Takt 27-35 aus; die Fläche bleibt allein")]),
    # 2: Leerlauf (C-Moll, 60 BPM), Flaeche 1
    2: dict(
        name="Leerlauf 60", flaeche=1, tonart="C-Moll", bpm=60, fenster=(11, 14),
        beat="Herzschlag-Kick (Takt 1 gerade: 1 und 1-e-und, ungerade: 3), Tick nur in ungeraden Takten, ein Hi-Hat-Schlag, Bass-Solo",
        muster=dict(kick=[(0, 1.0), (3, 0.5)], tick=[], ghost=[], hat=[(12, 0.25)], toms=[], bass=[(0, "A", 1.0)]),
        muster2=dict(kick=[(8, 0.7)], tick=[(12, 0.8)], hat=[], toms=[("tomE", 4, 0.4)], bass=[(8, "B", 0.7)]),
        kurven=dict(kick=[(0, 0), (4, 0), (6, 1), (20, 1), (23, 0), (24, 0)],
                    snare=[(0, 0), (8, 0), (10, 1), (19, 1), (22, 0), (24, 0)],
                    hat=[(0, 0), (8, 0), (10, 1), (19, 1), (22, 0), (24, 0)],
                    bass=[(0, 0), (4, 0), (6, 1), (21, 1), (23.5, 0), (24, 0)]),
        solo=dict(art="bass", bars=range(15, 21),
                  muster=[[(0, 0, 1.0), (10, 2, 0.7)], [(4, 1, 0.8), (12, 0, 0.7)], [(0, 2, 0.9), (8, 1, 0.7)],
                          [(0, 0, 1.0), (6, 3, 0.7), (12, 2, 0.6)], [(2, 1, 0.8), (10, 2, 0.7)], [(0, 0, 1.0), (8, 2, 0.6)]]),
        teile=[("A Fläche", 0, 5, "nur Fläche", "die Chorfläche allein (Cm, Ab/C, Fm/C, Eb, Bb)"),
               ("B Puls", 5, 15, "Kick, Bass, Tick, Hi-Hat, Tom", "Herzschlag-Kick und Bass blenden in Takt 4-7 ein, Tick und Hi-Hat in Takt 9-11"),
               ("C Bass-Solo", 15, 21, "alle, Bass spielt allein eine Linie", "der Bass spielt wenige gestimmte Töne über der Fläche, Kick und Tick begleiten"),
               ("D Ausklang", 21, 24, "alle, ausblendend", "Beat blendet aus, die Fläche bleibt allein")]),
    # 3: Markt (D-Dur, 120 BPM), Flaeche 3
    3: dict(
        name="Markt 120", flaeche=3, tonart="D-Dur", bpm=120, fenster=(22, 25),
        beat="Kick 1 und 3, Tick (leise 2, laut 4), Hi-Hat Achtel, ein leiser Tom, Bass-Solo",
        muster=dict(kick=[(0, 1.0), (8, 0.8)], tick=[(4, 0.6), (12, 1.0)], ghost=[], hat=[(2, 0.3), (6, 0.3), (10, 0.3), (14, 0.3)],
                    toms=[("tomB", 10, 0.4)], bass=[(0, "A", 1.0), (6, "A", 0.6), (10, "B", 0.8)]),
        kurven=dict(kick=[(0, 0), (4, 0), (8, 1), (40, 1), (45, 0), (48, 0)],
                    snare=[(0, 0), (10, 0), (14, 1), (38, 1), (43, 0), (48, 0)],
                    hat=[(0, 0), (16, 0), (20, 1), (34, 1), (37, 0), (48, 0)],
                    bass=[(0, 0), (6, 0), (9, 1), (42, 1), (46, 0), (48, 0)]),
        solo=dict(art="bass", bars=range(26, 34),
                  muster=[[(0, 0, 1.0), (6, 2, 0.7), (12, 1, 0.7)], [(0, 3, 0.9), (8, 2, 0.7)], [(0, 0, 1.0), (4, 1, 0.7), (10, 2, 0.8), (14, 1, 0.6)],
                          [(0, 2, 0.9), (8, 0, 0.9)], [(0, 0, 1.0), (6, 1, 0.7), (12, 2, 0.7)], [(0, 1, 0.8), (8, 3, 0.8)],
                          [(0, 0, 1.0), (4, 2, 0.7), (8, 1, 0.7), (12, 0, 0.8)], [(0, 2, 0.9), (10, 0, 0.9)]]),
        teile=[("A Fläche", 0, 8, "nur Fläche", "die Chorfläche allein (Dadd9, Bm7, Gmaj7, Em7, A)"),
               ("B Einsatz", 8, 24, "Kick, Bass, Tick, Tom; Hi-Hat ab Takt 17", "Kick und Bass blenden in Takt 5-10 ein, Tick in Takt 11-14, Hi-Hat in Takt 17-20"),
               ("C Bass-Solo", 24, 34, "alle, Bass spielt allein eine Linie", "gestimmte Bass-Töne über der Fläche (Akkordtöne), Kick, Tick, Hi-Hat begleiten"),
               ("D Rückkehr", 34, 42, "alle", "Hi-Hat blendet in Takt 35-38 aus, danach Kick, Tick, Bass"),
               ("E Ausklang", 42, 48, "ausblendend", "Kick, Tick und Bass blenden in Takt 39-48 aus; die Fläche bleibt allein")]),
    # 4: Hub (C-Moll, 120 BPM), Flaeche 1
    4: dict(
        name="Hub 120", flaeche=1, tonart="C-Moll", bpm=120, fenster=(20, 23),
        beat="Kick 1 und 3-und, Tick auf 3, Hi-Hat zwei Schläge, leiser Geisterschlag, Tom-Solo",
        muster=dict(kick=[(0, 1.0), (10, 0.85)], tick=[(8, 1.0)], ghost=[(14, 0.3)], hat=[(2, 0.3), (10, 0.3)],
                    toms=[("tomB", 6, 0.35)], bass=[(0, "A", 1.0), (3, "A", 0.6), (10, "B", 0.85)]),
        kurven=dict(kick=[(0, 0), (4, 0), (7, 1), (40, 1), (45, 0), (48, 0)],
                    snare=[(0, 0), (10, 0), (13, 1), (40, 1), (44, 0), (48, 0)],
                    hat=[(0, 0), (16, 0), (19, 1), (38, 1), (41, 0), (48, 0)],
                    bass=[(0, 0), (4, 0), (7, 1), (42, 1), (46, 0), (48, 0)]),
        solo=dict(art="toms", bars=range(26, 34),
                  muster=[[("tomE", 0, 0.8), ("tomB", 6, 0.6), ("tomE", 11, 0.6)],
                          [("tomB", 0, 0.7), ("tomE", 8, 0.8), ("tomB", 14, 0.6)]]),
        teile=[("A Fläche", 0, 8, "nur Fläche", "die Chorfläche allein (Cm, Ab/C, Fm/C, Eb, Bb)"),
               ("B Einsatz", 8, 26, "Kick, Bass, Tick, Tom; Hi-Hat ab Takt 20", "Kick und Bass blenden in Takt 5-8 ein, Tick in Takt 11-14, Hi-Hat in Takt 17-20"),
               ("C Tom-Solo", 26, 34, "alle, die Toms spielen allein ein Muster", "zwei Tom-Töne (C2, G1) in einem losen Muster, Kick, Tick, Bass, Hi-Hat begleiten"),
               ("D Rückkehr", 34, 42, "alle", "der Beat kehrt zum gleichmäßigen Muster zurück"),
               ("E Ausklang", 42, 48, "ausblendend", "Kick, Tick, Hi-Hat und Bass blenden in Takt 39-48 aus")]),
    # 5: Pedal (E-Moll, 60 BPM), Flaeche 2
    5: dict(
        name="Pedal 60", flaeche=2, tonart="E-Moll", bpm=60, fenster=(13, 16),
        beat="Kick auf 1, 2-e und 4-e (synkopiert), Tick auf 3, Hi-Hat zwei Schläge, leiser Tom auf 4-und",
        muster=dict(kick=[(0, 1.0), (6, 0.55), (11, 0.5)], tick=[(8, 0.8)], ghost=[], hat=[(4, 0.25), (12, 0.25)],
                    toms=[("tomB", 14, 0.4)], bass=[(0, "A", 1.0), (8, "B", 0.7)]),
        kurven=dict(kick=[(0, 0), (3, 0), (5, 1), (19, 1), (22, 0), (24, 0)],
                    snare=[(0, 0), (7, 0), (9, 1), (19, 1), (22, 0), (24, 0)],
                    hat=[(0, 0), (10, 0), (12, 1), (18, 1), (21, 0), (24, 0)],
                    bass=[(0, 0), (3, 0), (5, 1), (20, 1), (23, 0), (24, 0)]),
        solo=None,
        teile=[("A Fläche", 0, 4, "nur Fläche", "die Chorfläche allein (Em, C/E, Am/E, G, D)"),
               ("B Einsatz", 4, 12, "Kick, Bass, Tick, Tom", "Kick und Bass blenden in Takt 4-6 ein, Tick in Takt 8-10"),
               ("C Zug", 12, 20, "alle", "Hi-Hat blendet in Takt 11-13 ein, voller Beat über der Fläche"),
               ("D Ausklang", 20, 24, "ausblendend", "Hi-Hat, Tick, Kick und Bass blenden in Takt 19-24 aus")]),
}

for _nr, _P in STUECKE.items():
    f = _P["flaeche"]
    _P["k"] = _P["bpm"] / 60.0
    _P["plan"] = _plan(f, _P["k"])
    _P["bars"] = sum(nb for _, nb in _P["plan"])
    _P["cycle"] = _P["bars"]
    _P["chords"] = S25.STUECKE[f]["chords"]
    _P["bass_roots"] = BASS_ROOTS[f]
    _P["tones"] = TONES[f]
    _P["toms"] = TOMS[f]
    _P["roots"] = S25.STUECKE[f]["roots"]
    _P["formant"], _P["low"], _P["zyklen"] = S25.STUECKE[f]["formant"], S25.STUECKE[f]["low"], S25.STUECKE[f]["zyklen"]
    _P["namen"] = S25.STUECKE[f]["namen"]


def _weight(P, k, t):
    return B7.W[k](t / R.BAR)


def drum_events(P):
    """Schlagwerk: Taktmuster mit Gewichtskurven; in Solo-Takten (Toms) ersetzt das Solo die leisen Toms."""
    mu, bars = P["muster"], P["bars"]
    mu2 = P.get("muster2")
    solo = P.get("solo")
    BAR, STEP = R.BAR, R.STEP
    ev = []

    def add(t, name, g, k):
        w = B7.W[k](t / BAR)
        if w >= B7.SCHWELLE:
            ev.append((t, name, g * w))
    for b in range(bars):
        t0 = b * BAR
        m = mu2 if (mu2 and b % 2 == 1) else mu
        for s, g in m.get("kick", []):
            add(t0 + s * STEP, "kick", g, "kick")
        for s, g in m.get("tick", []):
            add(t0 + s * STEP, "snare", g, "snare")
        for s, g in m.get("ghost", []):
            add(t0 + s * STEP, "ghost", g, "snare")
        for s, g in m.get("hat", []):
            add(t0 + s * STEP, "hat", g, "hat")
        if solo and solo["art"] == "toms" and b in solo["bars"]:
            for nm, s, g in solo["muster"][(b - solo["bars"][0]) % len(solo["muster"])]:
                add(t0 + s * STEP, nm, g, "kick")
        else:
            for nm, s, g in m.get("toms", []):
                add(t0 + s * STEP, nm, g, "kick")
    return ev


def bass_midi(P):
    """Alle MIDI-Toene des Bass-Solos (Name bm<midi>)."""
    if not P.get("solo") or P["solo"]["art"] != "bass":
        return []
    out = set()
    for ch, r in enumerate(P["bass_roots"]):
        for takt in P["solo"]["muster"]:
            for _, slot, _ in takt:
                out.add(r + P["tones"][ch][slot])
    return sorted(out)


def bass_events(P):
    mu, bars = P["muster"], P["bars"]
    mu2 = P.get("muster2")
    solo = P.get("solo")
    BAR, STEP = R.BAR, R.STEP
    ev = []
    for b in range(bars):
        ch = B6.chord_of(b)
        t0 = b * BAR

        def add(t, name, g):
            w = B7.W["bass"](t / BAR)
            if w >= B7.SCHWELLE:
                ev.append((t, name, g * w))
        if solo and solo["art"] == "bass" and b in solo["bars"]:
            for s, slot, g in solo["muster"][(b - solo["bars"][0]) % len(solo["muster"])]:
                add(t0 + s * STEP, "bm%d" % (P["bass_roots"][ch] + P["tones"][ch][slot]), g)
            continue
        m = mu2 if (mu2 and b % 2 == 1) else mu
        for s, ab, g in m.get("bass", []):
            add(t0 + s * STEP, "stoss%s%d" % (ab, ch), g)
    return ev


def anwenden(nr):
    P = STUECKE[nr]
    B7.BPM = P["bpm"]
    B7.BARS = B6.BARS = P["bars"]
    B7.CYCLE = B6.CYCLE = P["cycle"]
    R.CHORDS, R.PLAN = P["chords"], P["plan"]
    R.ROOTS = [r + 12 for r in P["bass_roots"]]
    B6.BELLS = B7.BELLS = ()
    B7.BELL_SKIP = set()
    B6.MOTIV_PLAN = B7.MOTIV_PLAN = []
    kurven = dict(P["kurven"], flaeche=[(0, 1), (P["bars"], 1)])
    B7.KURVEN.clear()
    B7.KURVEN.update(kurven)
    B7.W.clear()
    B7.W.update({k: B7.kurve(v) for k, v in kurven.items()})
    B7.PIECES = P["teile"]
    B7.ROLL_BARS, B7.FILLS, B7.BASS_FIRST = (), set(), set()
    B7.drum_events7 = lambda: drum_events(P)
    B7.bass_events7 = lambda: bass_events(P)
    B8.FENSTER = P["fenster"]
    import bauen_r14 as B14
    B14.FENSTER = P["fenster"]
    return P
