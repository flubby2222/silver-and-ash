"""Runde 28 (Issue #907): ein Kampf-Stueck fuer normale Kaempfe in drei Tempi (120, 140, 160 BPM), sonst identisch.

Unter dem Stueck liegt die Chorflaeche von r25-1 (C-Moll, Orgelpunkt C2: Cm, Ab/C, Fm/C, Eb, Bb). Darueber: verzerrte E-Gitarre (Kraftakkorde,
gedaempfte Achtel und Sechzehntel, offene Akzente, ein Gitarrenlauf allein), verzerrter Bass, harte Drums (Kick, Snare, Hi-Hat, Toms in Fuellern).
Kein Synth-Lead, keine Streicher-Stiche, keine Glocke, kein Chor-Motiv. 32 Takte; Taktzahl, Noten und Muster sind in allen Tempi gleich, nur
die Takt-Laenge in Sekunden aendert sich (120 BPM: 64 s, 140 BPM: 54,9 s, 160 BPM: 48 s je Durchlauf).
Gitarre liegt im Motiv-Platz der Pipeline (eigene Spur mit Hochpass, Kompressor und Hall-Send), Bass im Bass-Platz, Drums wie bisher.
"""
import bauen_r3 as R
import bauen_r6 as B6
import bauen_r7 as B7
import bauen_r8 as B8
import stuecke_r25 as S25

BARS = 32
PLAN = [(0, 8), (1, 4), (2, 4), (0, 4), (3, 4), (4, 4), (0, 4)]          # Cm | Ab/C | Fm/C | Cm | Eb | Bb | Cm
GITARRE_PED = {0: 36, 1: 36, 2: 36, 3: 39, 4: 46}                          # Grundton der gedaempften Achtel/Sechzehntel (MIDI)
GITARRE_ACC = {0: 36, 1: 44, 2: 41, 3: 39, 4: 46}                          # Grundton der offenen Akzente
BASS_PED = {0: 36, 1: 36, 2: 36, 3: 39, 4: 34}
BASS_ACC = {0: 36, 1: 32, 2: 29, 3: 39, 4: 34}
FENSTER = (22, 25)

KURVEN = dict(
    kick=[(0, 0), (5.9, 0), (6, 1), (15.9, 1), (16, 0), (19.9, 0), (20, 1), (28, 1), (30.5, 0), (32, 0)],
    snare=[(0, 0), (7.9, 0), (8, 1), (15.9, 1), (16, 0), (19.9, 0), (20, 1), (28, 1), (30, 0), (32, 0)],
    hat=[(0, 0), (7.9, 0), (8, 1), (15.9, 1), (16, 0), (19.9, 0), (20, 1), (27, 1), (29, 0), (32, 0)],
    bass=[(0, 0), (5.9, 0), (6, 1), (15.9, 1), (16, 0), (19.9, 0), (20, 1), (29, 1), (31, 0), (32, 0)],
    tom=[(0, 1), (32, 1)],
    gitarre=[(0, 0), (3.9, 0), (4, 1), (28, 1), (31, 0), (32, 0)],
)

TEILE = [
    ("A Fläche", 0, 4, "nur Fläche", "die Chorfläche allein (Cm)"),
    ("B Einsatz", 4, 8, "Gitarre gedämpft, ab Takt 7 Kick und Bass", "gedämpfte Achtel auf C, ein offener Akkord in Takt 5; Kick und Bass setzen in Takt 7 ein"),
    ("C Riff 1", 8, 16, "alle", "Gitarre im Gleichschritt mit Kick und Bass, Snare auf 2 und 4, Hi-Hat Achtel, Tom-Fülle in Takt 16 (Ab/C, Fm/C)"),
    ("D Gitarre allein", 16, 20, "nur Gitarre (Lauf) und Fläche", "ein langsamer, klingender Lauf (C Es G F B As), die Drums schweigen; Tom-Wirbel in Takt 20"),
    ("E Riff 2", 20, 28, "alle, doppelte Bassdrum", "Kick in Sechzehnteln, Hi-Hat nur auf den Vierteln, Toms in Fülle (Eb, Bb)"),
    ("F Ausklang", 28, 32, "ausblendend", "alles blendet in Takt 29-32 aus, die Fläche bleibt (Cm)")]

# Gitarrenlauf in Takt 16-19: (Schritt, MIDI, Anschlag)
LAUF = {16: [(0, 60, 1.0), (6, 63, 0.8), (10, 67, 0.9)],
        17: [(0, 65, 1.0), (8, 63, 0.8), (12, 60, 0.8)],
        18: [(0, 63, 1.0), (6, 67, 0.8), (10, 70, 0.9)],
        19: [(0, 68, 1.0), (8, 67, 0.9)]}

# Schlagwerk je Abschnitt: kick, snare, hat (Schritt, Anschlag) und Fuellung (tom)
R1 = dict(kick=[(0, 1.0), (3, 0.75), (6, 0.8), (8, 1.0), (10, 0.75), (11, 0.75), (14, 0.8)], snare=[(4, 1.0), (12, 1.0)],
          hat=[(s, 0.7 if s % 4 == 0 else 0.45) for s in range(0, 16, 2)])
R2 = dict(kick=[(0, 1.0), (1, 0.7), (2, 0.8), (3, 0.7), (6, 0.85), (8, 1.0), (9, 0.7), (10, 0.8), (11, 0.7), (14, 0.85)], snare=[(4, 1.0), (12, 1.0)],
          hat=[(0, 0.6), (4, 0.6), (8, 0.6), (12, 0.6)])
EIN = dict(kick=[(0, 1.0), (8, 0.9)], snare=[], hat=[])
AUS = dict(kick=[(0, 1.0), (8, 0.8)], snare=[(12, 0.8)], hat=[])
FUELL = [(12, "tomE", 0.8), (13, "tomE", 0.7), (14, "tomB", 0.85), (15, "tomB", 0.95)]
FUELL_LANG = [(8, "tomE", 0.7), (10, "tomE", 0.7), (12, "tomE", 0.8), (13, "tomB", 0.8), (14, "tomB", 0.9), (15, "tomB", 1.0)]
FUELL_BARS = {15: FUELL, 19: FUELL_LANG, 23: FUELL, 27: FUELL}


def akkord(b):
    t = 0
    for ch, nb in PLAN:
        if b < t + nb:
            return ch
        t += nb
    raise ValueError(b)


def abschnitt(b):
    for name, a, e in (("A", 0, 4), ("B", 4, 8), ("C", 8, 16), ("D", 16, 20), ("E", 20, 28), ("F", 28, 32)):
        if a <= b < e:
            return name
    raise ValueError(b)


def _add(ev, t, name, g, k):
    w = B7.W[k](t / R.BAR)
    if w >= B7.SCHWELLE:
        ev.append((t, name, g * w))


def _schlag_muster(sec, b):
    if sec == "B":
        return EIN if b >= 6 else dict(kick=[], snare=[], hat=[])
    if sec == "C":
        return R1
    if sec == "E":
        return R2
    if sec == "F":
        return AUS if b == 28 else dict(kick=[(0, 1.0)], snare=[], hat=[])
    return dict(kick=[], snare=[], hat=[])


def drum_events(P=None):
    ev = []
    for b in range(BARS):
        t0, sec = b * R.BAR, abschnitt(b)
        m = _schlag_muster(sec, b)
        fuell = FUELL_BARS.get(b)
        for s, g in m["kick"]:
            if fuell and b != 19 and s >= 8:
                continue                                                   # in Fuell-Takten spielen nur die ersten zwei Zaehlzeiten Kick
            _add(ev, t0 + s * R.STEP, "kick", g, "kick")
        for s, g in m["snare"]:
            if fuell and s >= 8:
                continue
            _add(ev, t0 + s * R.STEP, "snare", g, "snare")
        for s, g in m["hat"]:
            if fuell and s >= 12:
                continue
            _add(ev, t0 + s * R.STEP, "hat", g, "hat")
        for s, nm, g in (fuell or []):
            _add(ev, t0 + s * R.STEP, nm, g, "tom")
    return ev


def bass_events(P=None):
    ev = []
    for b in range(BARS):
        t0, sec, ch = b * R.BAR, abschnitt(b), akkord(b)
        m = _schlag_muster(sec, b)
        fuell = FUELL_BARS.get(b)
        for s, g in m["kick"]:
            if fuell and s >= 8:
                continue
            ton = BASS_ACC[ch] if s in (4, 12) else BASS_PED[ch]
            _add(ev, t0 + s * R.STEP, "bm%d" % ton, 0.9 * g, "bass")
        if sec == "F" and b == 28:
            _add(ev, t0, "bl%d" % BASS_PED[ch], 0.8, "bass")
    return ev


def gitarre_events(P=None):
    ev = []
    for b in range(BARS):
        t0, sec, ch = b * R.BAR, abschnitt(b), akkord(b)
        ped, acc = GITARRE_PED[ch], GITARRE_ACC[ch]

        def add(s, kind, midi, g):
            _add(ev, t0 + s * R.STEP, "%s%d" % (kind, midi), g, "gitarre")
        var = (b % 4 == 3)
        if sec == "B":
            for s in range(0, 16, 2):
                add(s, "gp", ped, 0.7)
            if b == 5 or b == 7:
                add(0, "go", acc, 0.9)
        elif sec == "C":
            for s in ((0, 3, 6, 8, 10, 12, 13, 14, 15) if var else (0, 3, 6, 8, 10, 11, 14)):
                add(s, "gp", ped, 0.85)
            for s in ((4,) if var else (4, 12)):
                add(s, "go", acc, 1.0)
        elif sec == "D":
            for s, m, g in LAUF[b]:
                add(s, "gl", m, g)
        elif sec == "E":
            for s in ((0, 1, 2, 3, 6, 8, 10, 11, 12, 13, 14, 15) if var else (0, 1, 2, 3, 6, 8, 9, 10, 11, 14)):
                add(s, "gp", ped, 0.85)
            for s in ((4,) if var else (4, 12)):
                add(s, "go", acc, 1.0)
        elif sec == "F":
            if b == 28:
                add(0, "go", acc, 1.0)
            for s in range(0, 16, 2):
                add(s, "gp", ped, 0.75)
    return ev


def namen(ev, prefix):
    return sorted({int(e[1][len(prefix):]) for e in ev if e[1].startswith(prefix)})


def _bau(bpm):
    f1 = S25.STUECKE[1]
    return dict(name="Kampf %d" % bpm, bpm=bpm, bars=BARS, cycle=BARS, plan=PLAN, chords=f1["chords"], roots=f1["roots"], bass_roots=[36, 36, 36, 39, 34],
                formant=f1["formant"], low=f1["low"], zyklen=f1["zyklen"], toms=(36, 31), fenster=FENSTER, kurven=KURVEN, teile=TEILE, tonart="C-Moll")


STUECKE = {bpm: _bau(bpm) for bpm in (120, 140, 160)}


def anwenden(nr):
    P = STUECKE[nr]
    B7.BPM = P["bpm"]
    B7.BARS = B6.BARS = BARS
    B7.CYCLE = B6.CYCLE = BARS
    R.CHORDS, R.PLAN = P["chords"], PLAN
    R.ROOTS = [r + 12 for r in P["bass_roots"]]
    B6.BELLS = B7.BELLS = ()
    B7.BELL_SKIP = set()
    B6.MOTIV_PLAN = B7.MOTIV_PLAN = []
    kurven = dict(KURVEN, flaeche=[(0, 1), (BARS, 1)])
    B7.KURVEN.clear()
    B7.KURVEN.update(kurven)
    B7.W.clear()
    B7.W.update({k: B7.kurve(v) for k, v in kurven.items()})
    B7.PIECES = TEILE
    B7.ROLL_BARS, B7.FILLS, B7.BASS_FIRST = (), set(), set()
    B7.drum_events7 = lambda: drum_events(P)
    B7.bass_events7 = lambda: bass_events(P)
    B8.FENSTER = FENSTER
    R.MOTIV_SEND = 0.18                                                     # die Gitarre bekommt weniger Hall als das fruehere Chor-Motiv
    import bauen_r14 as B14
    B14.FENSTER = FENSTER
    return P
