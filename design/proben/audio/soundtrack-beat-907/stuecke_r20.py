"""Runde 20 (Issue #907): vereinfachte, harmonisch bereinigte Fassungen der Stuecke 3 (Marsch), 4 (Puls) und 5 (Pedal).

Aenderungen gegen Runde 19 (Begruendung je Zeile in ablauf-r20.md):
- wenige Akkorde (2 je Stueck statt 3), Plan so, dass der Zyklus gleich lang bleibt;
- Motivtoene nur Akkordtoene des Akkords, der zu dem Zeitpunkt klingt; Phrasen mit 3 statt 5 Toenen und einem langen Schlusston;
- Bass nur Grundton und Quinte (bei Fis/D nur Grundton auf dem D-Akkord), Bass-Solo (Stueck 4) nur 0/7/12;
- Toms und Glocken auf Akkordtoenen, die in beiden Akkorden des Stuecks liegen;
- hoechstens eine Fuellfigur je Zyklus, nur ein Tom-Schlag.
Unveraendert: Klangquellen, Mischung, Tempo, Laenge, Zyklus, Gewichtskurven, Teile, Schlagmuster (Kick, Tick, Geisterschlag, Hi-Hat).
`anwenden` delegiert an stuecke_r19 (das die Modulvariablen setzt), die Stueckdaten werden hier ersetzt.
"""
import bauen_r3 as R
import bauen_r6 as B6
import bauen_r7 as B7
import stuecke_r19 as S19

bass_midi = S19.bass_midi
STUECKE = S19.STUECKE
ORIGINAL = {n: S19.STUECKE[n] for n in (3, 4, 5)}   # Runde-19-Fassung (nur fuer die Analyse)
TICK_HZ = {3: 235.0, 4: 235.0, 5: 220.0}            # 235 Hz = Bb3 +14 Cent (Stueck 3, 4: Bb liegt in C-Moll und G-Moll); Stueck 5: A3 (Fis-Moll)


def _mit(nr, **kw):
    P = dict(ORIGINAL[nr])
    P.update(kw)
    return P


R20 = {
    3: _mit(
        3, tonart="C-Moll (Moll mit tiefer sechster Stufe, Cm - Ab)", chords=[[36, 43, 48, 51], [44, 48, 51, 56]], roots=[48, 44],
        plan=[(0, 6), (1, 2)], toms=(39, 36), bells=((0, 48, 0.6), (3, 48, 0.5)), bell_skip={(3, 0), (3, 3)},
        phrases={   # Cm-Takt: C, Eb, G; Ab-Takt: Ab, C, Eb; im Uebergangstakt nur C oder Eb
            "frage": [(0, 0, 67, 10, 1.0), (0, 10, 72, 6, 0.9), (1, 4, 67, 26, 0.85)],
            "frage_e": [(0, 0, 67, 10, 1.0), (0, 10, 72, 6, 0.9), (1, 4, 63, 26, 0.85)],
            "antwort": [(0, 0, 72, 10, 1.0), (0, 10, 67, 6, 0.9), (1, 4, 67, 26, 0.85)],
            "antwort_e": [(0, 0, 72, 10, 1.0), (0, 10, 75, 6, 0.9), (1, 4, 63, 26, 0.85)],
            "wendung": [(0, 0, 75, 8, 1.0), (0, 8, 72, 8, 0.9), (1, 4, 67, 26, 0.8)],
            "wendung_e": [(0, 0, 75, 8, 1.0), (0, 8, 72, 8, 0.9), (1, 4, 63, 26, 0.8)],
        },
        motiv_plan=[("frage", 1), ("antwort_e", 5), ("wendung", 9), ("frage", 17), ("antwort_e", 21), ("frage", 25), ("wendung_e", 29),
                    ("antwort", 33), ("frage_e", 36)],
        fills={3}, fill=[("tomE", 14, 0.8)], bass_b={0, 1}),
    4: _mit(
        4, tonart="G-Moll (natuerlich, Gm - Es)", chords=[[43, 50, 55, 58], [39, 46, 51, 55]], roots=[43, 51],
        plan=[(0, 4), (1, 2), (0, 2)], toms=(46, 43), bells=((0, 43, 0.6), (6, 43, 0.5)), bell_skip={(1, 0)},
        phrases={   # Gm: G, Bb, D; Es: Es, G, Bb; im Es-Takt kein D
            "frage": [(0, 0, 67, 10, 1.0), (0, 10, 74, 6, 0.9), (1, 4, 70, 26, 0.85)],
            "antwort_g": [(0, 0, 79, 10, 1.0), (0, 10, 70, 6, 0.9), (1, 4, 67, 26, 0.85)],
            "antwort_e": [(0, 0, 70, 10, 1.0), (0, 10, 67, 6, 0.9), (1, 4, 70, 26, 0.85)],
            "wendung_g": [(0, 0, 70, 8, 1.0), (0, 8, 79, 8, 0.9), (1, 4, 70, 26, 0.8)],
            "wendung_e": [(0, 0, 70, 8, 1.0), (0, 8, 67, 8, 0.9), (1, 4, 70, 26, 0.8)],
            "frage_e": [(0, 0, 67, 10, 1.0), (0, 10, 70, 6, 0.9), (1, 4, 67, 26, 0.85)],
        },
        motiv_plan=[("frage", 1), ("antwort_e", 4), ("wendung_g", 11), ("frage", 17), ("antwort_e", 20), ("frage", 33), ("wendung_e", 36),
                    ("antwort_g", 41), ("frage_e", 44)],
        fills={5}, fill=[("tomB", 14, 0.8)], fenster=(20, 23), bass_b={0, 1},
        muster_bass=[(0, "A", 1.0), (10, "B", 0.8)],
        solo=dict(art="bass", bars=range(24, 32),
                  muster=[[(0, 0, 1.0), (10, 7, 0.8)], [(0, 0, 0.9), (8, 7, 0.7)], [(0, 0, 1.0), (6, 7, 0.7), (10, 12, 0.8)], [(0, 7, 0.9), (8, 0, 0.9)],
                          [(0, 0, 1.0), (10, 7, 0.8)], [(0, 7, 0.9), (8, 0, 0.8)], [(0, 0, 1.0), (6, 12, 0.7), (10, 7, 0.8)], [(0, 0, 0.9), (8, 7, 0.8)]])),
    5: _mit(
        5, tonart="Fis-Moll (Orgelpunkt auf Fis, Fis-Moll - D/Fis)", chords=[[42, 49, 54, 57], [42, 50, 54, 57]], roots=[42, 42],
        plan=[(0, 6), (1, 4), (0, 2)], toms=(42, 33), bells=((0, 42, 0.6), (2, 42, 0.5)), bell_skip={(1, 0)},
        phrases={   # Fis-Moll: Fis, A, Cis; D/Fis: D, Fis, A; Uebergangstoene immer Fis oder A
            "frage": [(0, 0, 69, 10, 1.0), (0, 10, 73, 6, 0.9), (1, 4, 66, 26, 0.85)],
            "antwort_d": [(0, 0, 74, 10, 1.0), (0, 10, 69, 6, 0.9), (1, 4, 66, 26, 0.85)],
            "wendung_f": [(0, 0, 73, 8, 1.0), (0, 8, 69, 8, 0.9), (1, 4, 66, 26, 0.8)],
            "frage_d": [(0, 0, 69, 10, 1.0), (0, 10, 74, 6, 0.9), (1, 4, 66, 26, 0.85)],
            "antwort_f": [(0, 0, 73, 10, 1.0), (0, 10, 69, 6, 0.9), (1, 4, 66, 26, 0.85)],
            "wendung_d": [(0, 0, 74, 8, 1.0), (0, 8, 69, 8, 0.9), (1, 4, 66, 26, 0.8)],
            "wendung_x": [(0, 0, 69, 8, 1.0), (0, 8, 74, 8, 0.9), (1, 4, 66, 26, 0.8)],
        },
        motiv_plan=[("frage", 1), ("antwort_d", 6), ("wendung_f", 14), ("frage_d", 19), ("antwort_f", 22), ("wendung_d", 30),
                    ("frage", 37), ("antwort_d", 42), ("wendung_x", 45)],
        fills={5}, fill=[("tomB", 14, 0.8)], bass_b={0}),
}
for _n, _P in R20.items():
    _P["muster"] = dict(_P["muster"], fill=_P["fill"], bass=_P.get("muster_bass", _P["muster"]["bass"]))
STUECKE_R19 = {n: ORIGINAL[n] for n in ORIGINAL}


def bass_events(P):
    """Bass-Ereignisse: Grundton (A), Quinte (B) nur auf Akkorden aus `bass_b`; Solo wie r19."""
    mu, bars = P["muster"], P["bars"]
    BAR, STEP = R.BAR, R.STEP
    ev = []
    solo = P.get("solo")
    for b in range(bars):
        ch = B6.chord_of(b)
        t0 = b * BAR

        def add(t, name, g):
            w = B7.W["bass"](t / BAR)
            if w >= B7.SCHWELLE:
                ev.append((t, name, g * w))
        if solo and solo["art"] == "bass" and b in solo["bars"]:
            for s, iv, g in solo["muster"][(b - solo["bars"][0]) % P["cycle"]]:
                add(t0 + s * STEP, "bm%d" % (P["roots"][ch] - 12 + iv), g)
            continue
        for s, ab, g in mu["bass"]:
            if ab == "B" and (ch not in P["bass_b"] or B6.chord_of(b + 1) != ch):   # Quinte nur, wenn der naechste Takt derselbe Akkord ist (der Stoss klingt 1,1 s)
                continue
            add(t0 + s * STEP, "stoss%s%d" % (ab, ch), g)
    return ev


def anwenden(nr):
    if nr in R20:
        S19.STUECKE[nr] = R20[nr]
    P = S19.anwenden(nr)
    B7.bass_events7 = lambda: bass_events(P)
    return P
