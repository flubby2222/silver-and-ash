"""Runde 19 (Issue #907): Konfiguration der fuenf neuen ruhigen Stuecke und ihre Anwendung auf die Modul-Variablen der Bauskripte.

Jedes Stueck hat eigene Akkorde, Wurzeln, Motiv-Phrasen, Glocken, Gewichtskurven, Teile, Schlagmuster, Tempo und Laenge.
`anwenden(nr)` setzt die Variablen von bauen_r3/r6/r7/r8/r14; `bauen_r7.setup()` ruft es auf, wenn SILVERASH_STUECK gesetzt ist
(damit auch die Pool-Prozesse, die `B7.setup()` selbst aufrufen, dieselbe Konfiguration bekommen).
Phrasen: (Takt-Versatz, Schritt (1/16), MIDI, Laenge in Schritten, Anschlag). Motiv-Plan: (Phrase, Starttakt, 0-basiert).
"""
import math

import bauen_r3 as R
import bauen_r6 as B6
import bauen_r7 as B7
import bauen_r8 as B8


def _hat8(a, b, s=2):
    return [(i, a if i % 4 == 0 else b) for i in range(0, 16, s)]


ROLL = [(0, 0.35), (4, 0.5), (8, 0.65), (12, 0.8), (14, 0.9), (15, 1.0)]
ENDE_ROLL = [(8, 0.5), (10, 0.6), (12, 0.7), (13, 0.8), (14, 0.9), (15, 1.0)]

STUECKE = {
    # 1: A-aeolisch, Halbzeit, Wacht
    1: dict(
        name="Wacht", tonart="A-Moll (aeolisch)", bpm=104, bars=48, cycle=16, fenster=(23, 26),
        chords=[[45, 52, 57, 60], [41, 48, 53, 57], [48, 55, 60, 64], [43, 50, 55, 59]], roots=[45, 41, 48, 43],
        plan=[(0, 4), (1, 4), (2, 4), (3, 4)], toms=(38, 33),
        bells=((0, 45, 0.6), (8, 48, 0.5), (14, 43, 0.5)), bell_skip={(1, 0)},
        phrases={
            "frage": [(0, 0, 69, 6, 1.0), (0, 6, 72, 6, 0.9), (0, 12, 71, 4, 0.85), (1, 0, 69, 8, 0.9), (1, 8, 64, 22, 0.8)],
            "antwort": [(0, 0, 72, 6, 1.0), (0, 6, 69, 6, 0.9), (0, 12, 65, 4, 0.85), (1, 0, 67, 8, 0.9), (1, 8, 69, 16, 0.85)],
            "wendung": [(0, 0, 74, 8, 1.0), (0, 8, 72, 8, 0.9), (1, 0, 71, 6, 0.85), (1, 6, 67, 6, 0.8), (1, 12, 62, 20, 0.85)],
        },
        motiv_plan=[("frage", 1), ("antwort", 5), ("wendung", 13), ("frage", 17), ("antwort", 23), ("wendung", 29),
                    ("frage", 33), ("antwort", 37), ("frage", 41), ("wendung", 45)],
        kurven=dict(
            kick=[(0, 0), (3, 1), (32, 1), (35, 0), (38, 0), (41, 1), (45, 1), (48, 0)],
            snare=[(0, 0), (8, 0), (11, 1), (44, 1), (48, 0)],
            hat=[(0, 0), (16, 0), (19, 1), (32, 1), (35, 0), (40, 0), (42, 1), (44, 1), (47, 0), (48, 0)],
            bass=[(0, 0), (3, 1), (45, 1), (48, 0)],
            flaeche=[(0, 1), (28, 1), (34, 0.6), (38, 0.6), (42, 1), (48, 1)]),
        muster=dict(kick=[(0, 1.0), (7, 0.7)], tick=[(8, 1.0)], ghost=[(15, 0.4)], hat=_hat8(0.5, 0.3),
                    fill=[("tomE", 13, 0.6), ("tomE", 14, 0.8)], bass=[(0, "A", 1.0), (8, "B", 0.8)]),
        roll_bars=(7, 39), fills={3, 5, 9, 13}, bass_first=set(),
        teile=[("A Raum", 0, 8, "Fläche, Glocke, Motiv, Kick, Bass, Toms", "Fläche, Glocke und Motiv (Frage, Antwort); Kick und Bass blenden in Takt 1-4 ein; Tick und Hi-Hat fehlen"),
               ("B Einsatz", 8, 16, "alle bis auf Hi-Hat", "Tick blendet in Takt 9-12 ein; Motiv (Wendung), Glocke in Takt 9 und 15, Wirbel in Takt 8"),
               ("C Zug", 16, 32, "alle acht", "Hi-Hat blendet in Takt 17-20 ein; Motiv (Frage, Antwort, Wendung); Glocke in Takt 25 und 31 (Takt 17 entfällt)"),
               ("D Dünn", 32, 40, "ohne Kick und Hi-Hat", "Kick und Hi-Hat blenden in Takt 32-36 aus; Motiv als Solo über Bass, Tick, Toms, Fläche und Glocke; Wirbel in Takt 40"),
               ("E Rückkehr", 40, 48, "alle acht, am Ende ausblendend", "Kick, Hi-Hat und Tick kehren zurück (Takt 41-45), Motiv (Frage, Wendung); Tick, Hi-Hat, Kick und Bass blenden in Takt 45-48 aus")],
        solo=None),
    # 2: D-dorisch, gehend, Tom-Solo
    2: dict(
        name="Gang", tonart="D-Moll (dorisch)", bpm=116, bars=48, cycle=12, fenster=(21, 24),
        chords=[[38, 45, 50, 53], [43, 50, 55, 59], [45, 52, 57, 60], [48, 55, 60, 64]], roots=[38, 43, 45, 48],
        plan=[(0, 4), (1, 2), (2, 2), (3, 2), (0, 2)], toms=(38, 33),
        bells=((0, 38, 0.6), (6, 45, 0.5), (10, 50, 0.5)), bell_skip={(1, 0)},
        phrases={
            "frage": [(0, 0, 62, 4, 1.0), (0, 4, 69, 6, 0.9), (0, 10, 67, 6, 0.85), (1, 0, 65, 4, 0.85), (1, 4, 62, 14, 0.8)],
            "antwort": [(0, 0, 69, 6, 1.0), (0, 6, 72, 6, 0.9), (0, 12, 74, 4, 0.85), (1, 0, 72, 6, 0.85), (1, 8, 69, 18, 0.8)],
            "wendung": [(0, 0, 71, 6, 1.0), (0, 6, 69, 4, 0.9), (0, 10, 67, 6, 0.85), (1, 0, 65, 6, 0.85), (1, 8, 64, 16, 0.8)],
        },
        motiv_plan=[("frage", 1), ("wendung", 5), ("antwort", 8), ("frage", 13), ("antwort", 17), ("wendung", 21),
                    ("frage", 37), ("antwort", 41), ("wendung", 44)],
        kurven=dict(
            kick=[(0, 0), (3, 1), (44, 1), (48, 0)],
            snare=[(0, 0), (12, 0), (15, 1), (44, 1), (48, 0)],
            hat=[(0, 0), (18, 0), (21, 1), (24, 1), (26, 0), (34, 0), (36, 1), (44, 1), (47, 0), (48, 0)],
            bass=[(0, 0), (3, 1), (44, 1), (48, 0)],
            flaeche=[(0, 1), (48, 1)]),
        muster=dict(kick=[(0, 1.0), (8, 0.85)], tick=[(4, 0.6), (12, 1.0)], ghost=[(10, 0.4)], hat=_hat8(0.5, 0.3),
                    fill=[("tomE", 12, 0.6), ("tomB", 14, 0.8)], bass=[(0, "A", 1.0), (6, "B", 0.7), (12, "A", 0.6)]),
        roll_bars=(11, 35), fills={3, 7, 9}, bass_first=set(),
        teile=[("A Raum", 0, 12, "ohne Tick und Hi-Hat", "Fläche, Glocke, Motiv (Frage, Wendung, Antwort), Kick und Bass (blenden in Takt 1-4 ein), Toms; Wirbel in Takt 12"),
               ("B Gehen", 12, 24, "ohne Hi-Hat", "Tick blendet in Takt 13-16 ein, Hi-Hat in Takt 19-22; Motiv (Frage, Antwort, Wendung)"),
               ("C Tom-Solo", 24, 36, "ohne Hi-Hat und Motiv", "die Toms spielen in Takt 27 bis 34 ein eigenes Muster als Solo (Takt 25-26 blendet die Hi-Hat aus); Kick, Tick, Bass, Fläche und Glocke begleiten; kein Motiv; Wirbel in Takt 36"),
               ("D Voll und Ausklang", 36, 48, "alle acht, am Ende ausblendend", "Hi-Hat blendet in Takt 36-37 wieder ein; Motiv (Frage, Antwort, Wendung); Kick, Tick, Hi-Hat und Bass blenden in Takt 45-48 aus")],
        solo=dict(art="toms", bars=range(26, 34),
                  muster=[[("tomE", 0, 0.8), ("tomB", 3, 0.6), ("tomE", 6, 0.7), ("tomB", 8, 0.9), ("tomE", 11, 0.6), ("tomE", 13, 0.7), ("tomB", 14, 0.8)],
                          [("tomB", 0, 0.8), ("tomE", 2, 0.6), ("tomB", 4, 0.7), ("tomE", 8, 0.9), ("tomB", 10, 0.7), ("tomE", 12, 0.6), ("tomE", 14, 0.7), ("tomE", 15, 0.8)]])),
    # 3: C-phrygisch, Marsch
    3: dict(
        name="Marsch", tonart="C-Moll (phrygisch)", bpm=92, bars=40, cycle=8, fenster=(18, 21),
        chords=[[36, 43, 48, 51], [37, 44, 49, 53], [34, 41, 46, 49]], roots=[48, 49, 46],
        plan=[(0, 4), (1, 2), (2, 2)], toms=(36, 31),
        bells=((0, 48, 0.6), (4, 49, 0.5), (6, 46, 0.5)), bell_skip={(3, 0), (3, 4), (3, 6)},
        phrases={
            "frage": [(0, 0, 67, 8, 1.0), (0, 8, 63, 8, 0.9), (1, 0, 65, 6, 0.85), (1, 6, 63, 6, 0.8), (1, 12, 60, 22, 0.85)],
            "antwort": [(0, 0, 68, 8, 1.0), (0, 8, 67, 6, 0.9), (1, 0, 65, 8, 0.85), (1, 8, 61, 8, 0.85), (2, 0, 60, 24, 0.8)],
            "wendung": [(0, 0, 72, 6, 1.0), (0, 6, 70, 6, 0.9), (0, 12, 68, 4, 0.85), (1, 0, 67, 8, 0.85), (1, 8, 61, 24, 0.8)],
        },
        motiv_plan=[("frage", 1), ("antwort", 5), ("wendung", 9), ("frage", 17), ("antwort", 21), ("frage", 25), ("wendung", 29),
                    ("antwort", 33), ("frage", 36)],
        kurven=dict(
            kick=[(0, 0), (3, 1), (36, 1), (40, 0)],
            snare=[(0, 0), (8, 0), (11, 1), (36, 1), (40, 0)],
            hat=[(0, 0), (14, 0), (17, 1), (36, 1), (39, 0), (40, 0)],
            bass=[(0, 0), (3, 1), (37, 1), (40, 0)],
            flaeche=[(0, 1), (22, 1), (25, 0), (30, 0), (33, 1), (40, 1)]),
        muster=dict(kick=[(0, 1.0), (6, 0.6)], tick=[(8, 0.9)], ghost=[(15, 0.3)], hat=[(0, 0.5), (4, 0.35), (8, 0.5), (12, 0.35)],
                    fill=[("tomB", 12, 0.6), ("tomE", 14, 0.8)], bass=[(0, "A", 1.0), (8, "B", 0.8)],
                    marsch=[("tomB", 4, 0.45), ("tomE", 12, 0.5)]),
        roll_bars=(7, 31), fills={3, 5}, bass_first=set(),
        teile=[("A Raum", 0, 8, "ohne Tick und Hi-Hat", "Fläche, Glocke, Motiv (Frage, Antwort), Kick, Bass (blenden in Takt 1-4 ein) und der Tom-Marsch; Wirbel in Takt 8"),
               ("B Einsatz", 8, 16, "ohne Hi-Hat", "Tick blendet in Takt 9-12 ein; Motiv (Wendung), Glocke in Takt 9, 13, 15"),
               ("C Zug", 16, 24, "alle acht", "Hi-Hat blendet in Takt 15-18 ein; Motiv (Frage, Antwort); die Fläche steht voll"),
               ("D Ohne Fläche", 24, 32, "ohne Fläche und Glocke", "die Fläche blendet in Takt 23-26 aus und kehrt in Takt 31-34 zurück, keine Glocke; Motiv (Frage, Wendung) über Beat und Bass; Wirbel in Takt 32"),
               ("E Rückkehr", 32, 40, "alle acht, am Ende ausblendend", "Fläche und Glocke zurück, Motiv (Antwort, Frage); Kick, Tick, Hi-Hat und Bass blenden in Takt 37-40 aus")],
        solo=None),
    # 4: G-Moll, Puls, Bass-Solo
    4: dict(
        name="Puls", tonart="G-Moll (harmonisch)", bpm=108, bars=48, cycle=8, fenster=(18, 21),
        chords=[[43, 50, 55, 58], [39, 46, 51, 55], [38, 45, 50, 54]], roots=[43, 51, 50],
        plan=[(0, 4), (1, 2), (2, 2)], toms=(43, 38),
        bells=((0, 43, 0.6), (4, 51, 0.5), (6, 50, 0.5)), bell_skip={(1, 0)},
        phrases={
            "frage": [(0, 0, 67, 6, 1.0), (0, 6, 70, 6, 0.9), (0, 12, 69, 4, 0.85), (1, 0, 67, 8, 0.9), (1, 8, 62, 20, 0.8)],
            "antwort": [(0, 0, 70, 6, 1.0), (0, 6, 72, 6, 0.9), (0, 12, 70, 4, 0.85), (1, 0, 67, 6, 0.85), (1, 6, 66, 6, 0.8), (1, 12, 67, 22, 0.85)],
            "wendung": [(0, 0, 74, 8, 1.0), (0, 8, 72, 6, 0.9), (0, 14, 70, 4, 0.85), (1, 0, 69, 8, 0.85), (1, 8, 66, 24, 0.8)],
        },
        motiv_plan=[("frage", 1), ("antwort", 4), ("wendung", 11), ("frage", 17), ("antwort", 20), ("frage", 33), ("wendung", 36),
                    ("antwort", 41), ("frage", 44)],
        kurven=dict(
            kick=[(0, 0), (3, 1), (44, 1), (48, 0)],
            snare=[(0, 0), (8, 0), (11, 1), (44, 1), (48, 0)],
            hat=[(0, 0), (14, 0), (17, 1), (23, 1), (25, 0), (30, 0), (32, 1), (45, 1), (48, 0)],
            bass=[(0, 0), (3, 1), (45, 1), (48, 0)],
            flaeche=[(0, 1), (48, 1)]),
        muster=dict(kick=[(0, 1.0), (4, 0.55), (8, 0.8), (12, 0.55)], tick=[(8, 0.9)], ghost=[(14, 0.35)],
                    hat=[(2, 0.4), (6, 0.4), (10, 0.4), (14, 0.4)],
                    fill=[("tomE", 13, 0.6), ("tomB", 14, 0.8)], bass=[(0, "A", 1.0), (6, "A", 0.6), (10, "B", 0.8)]),
        roll_bars=(7, 23), fills={3, 5}, bass_first=set(),
        teile=[("A Raum", 0, 8, "ohne Tick und Hi-Hat", "Fläche, Glocke, Motiv (Frage, Antwort), Kick, Bass (blenden in Takt 1-4 ein), Toms; Wirbel in Takt 8"),
               ("B Einsatz", 8, 16, "ohne Hi-Hat", "Tick blendet in Takt 9-12 ein; Motiv (Wendung), Glocke in Takt 9 und 15"),
               ("C Zug", 16, 24, "alle acht", "Hi-Hat blendet in Takt 15-18 ein; Motiv (Frage, Antwort); Glocke in Takt 21 und 23 (Takt 17 entfällt); Wirbel in Takt 24"),
               ("D Bass-Solo", 24, 32, "ohne Hi-Hat und Motiv", "der Bass spielt eine eigene Linie (gestimmte Stöße über Gm, Es, D); Hi-Hat blendet in Takt 24-26 aus, kein Motiv; Kick, Tick, Toms, Fläche und Glocke begleiten"),
               ("E Voll", 32, 40, "alle acht", "Hi-Hat zurück (Takt 31-33); Motiv (Frage, Wendung); Takt 40 Ende des Teils"),
               ("F Ausklang", 40, 48, "alle acht, am Ende ausblendend", "Motiv (Antwort, Frage); Kick, Tick, Hi-Hat und Bass blenden in Takt 45-48 aus")],
        solo=dict(art="bass", bars=range(24, 32),
                  # je Takt im Zyklus (0-7): (Schritt, Halbtonabstand zur Wurzel, Anschlag); Wurzel = Bass der Akkordstufe, eine Oktave tiefer
                  muster=[[(0, 0, 1.0), (6, 0, 0.6), (8, 3, 0.8), (12, 7, 0.8)],
                          [(0, 5, 0.9), (4, 3, 0.7), (8, 0, 0.9), (12, -2, 0.7)],
                          [(0, 0, 1.0), (6, 7, 0.8), (10, 10, 0.8), (14, 7, 0.6)],
                          [(0, 3, 0.9), (6, 2, 0.7), (8, 0, 1.0), (14, -2, 0.6)],
                          [(0, 0, 1.0), (8, 7, 0.8), (12, 4, 0.7)],
                          [(0, 7, 0.9), (6, 4, 0.7), (10, 0, 0.9), (14, 2, 0.6)],
                          [(0, 0, 1.0), (6, 4, 0.8), (10, 7, 0.8), (14, 10, 0.6)],
                          [(0, 7, 0.9), (4, 4, 0.7), (8, 2, 0.7), (12, 0, 0.9)]])),
    # 5: F#-Moll, Orgelpunkt
    5: dict(
        name="Pedal", tonart="Fis-Moll (Orgelpunkt auf Fis)", bpm=100, bars=48, cycle=12, fenster=(22, 25),
        chords=[[42, 49, 54, 57], [42, 50, 54, 57], [42, 52, 56, 59]], roots=[42, 42, 42],
        plan=[(0, 4), (1, 4), (2, 2), (0, 2)], toms=(42, 37),
        bells=((0, 42, 0.6), (4, 50, 0.5), (8, 52, 0.5)), bell_skip={(1, 0)},
        phrases={
            "frage": [(0, 0, 69, 8, 1.0), (0, 8, 73, 8, 0.9), (1, 0, 71, 6, 0.85), (1, 6, 69, 6, 0.85), (1, 12, 66, 26, 0.8)],
            "antwort": [(0, 0, 66, 6, 1.0), (0, 6, 69, 6, 0.9), (0, 12, 73, 6, 0.85), (1, 2, 74, 6, 0.85), (1, 8, 71, 24, 0.8)],
            "wendung": [(0, 0, 74, 8, 1.0), (0, 8, 73, 8, 0.9), (1, 0, 69, 8, 0.85), (1, 8, 68, 6, 0.8), (1, 14, 64, 28, 0.8)],
        },
        motiv_plan=[("frage", 1), ("antwort", 6), ("wendung", 14), ("frage", 19), ("antwort", 22), ("wendung", 30),
                    ("frage", 37), ("antwort", 42), ("wendung", 45)],
        kurven=dict(
            kick=[(0, 0), (3, 1), (26, 1), (29, 0), (34, 0), (38, 1), (45, 1), (48, 0)],
            snare=[(0, 0), (12, 0), (15, 1), (40, 1), (44, 0.4), (48, 0)],
            hat=[(0, 0), (18, 0), (21, 1), (40, 1), (44, 0), (48, 0)],
            bass=[(0, 0), (3, 1), (45, 1), (48, 0)],
            flaeche=[(0, 1), (48, 1)]),
        muster=dict(kick=[(0, 1.0), (11, 0.6)], tick=[(6, 0.7), (14, 0.5)], ghost=[(15, 0.3)],
                    hat=[(2, 0.3), (6, 0.3), (10, 0.3), (14, 0.3)],
                    fill=[("tomE", 13, 0.6), ("tomB", 14, 0.8)], bass=[(0, "A", 1.0), (8, "B", 0.7)]),
        roll_bars=(11, 35), fills={5, 9}, bass_first=set(),
        teile=[("A Raum", 0, 12, "ohne Tick und Hi-Hat", "Fläche, Glocke, Motiv (Frage, Antwort), Kick und Bass (blenden in Takt 1-4 ein), Toms; Wirbel in Takt 12"),
               ("B Einsatz", 12, 24, "ohne Hi-Hat", "Tick blendet in Takt 13-16 ein, Hi-Hat in Takt 19-22; Motiv (Wendung, Frage, Antwort)"),
               ("C Weite", 24, 36, "ohne Kick (teils)", "Kick blendet in Takt 27-30 aus und in Takt 35-39 wieder ein; Motiv (Wendung); Wirbel in Takt 36"),
               ("D Pedal", 36, 48, "alle acht, am Ende ausblendend", "Kick, Tick und Hi-Hat zurück; Motiv (Frage, Antwort, Wendung); Tick, Hi-Hat, Kick und Bass blenden in Takt 41-48 aus")],
        solo=None),
}


def drum_events(P):
    """Schlagwerk-Ereignisse (Takt-Muster, Gewichtskurven aus B7.W)."""
    mu, cyc, bars = P["muster"], P["cycle"], P["bars"]
    BAR, STEP = R.BAR, R.STEP
    ev = []
    for b in P["roll_bars"]:
        for s, g in ROLL:
            ev.append((b * BAR + s * STEP, "tomB", g))

    def add(t, name, g, k):
        w = B7.W[k](t / BAR)
        if w >= B7.SCHWELLE:
            ev.append((t, name, g * w))

    solo = P.get("solo")
    for b in range(bars):
        t0 = b * BAR
        cb = b % cyc
        if cb == cyc - 1:                       # letzter Takt der Runde: nur Kick, Tick und Wirbel
            add(t0, "kick", 1.0, "kick")
            add(t0 + 4 * STEP, "snare", 1.0, "snare")
            for s, g in ENDE_ROLL:
                ev.append((t0 + s * STEP, "tomE", g))
            continue
        for s, g in mu["kick"]:
            add(t0 + s * STEP, "kick", g, "kick")
        for s, g in mu["tick"]:
            add(t0 + s * STEP, "snare", g, "snare")
        if cb in P["fills"]:
            add(t0 + 7 * STEP, "kick", 0.7, "kick")
            for nm, s, g in mu["fill"]:
                ev.append((t0 + s * STEP, nm, g))
        else:
            for s, g in mu["ghost"]:
                add(t0 + s * STEP, "ghost", g, "snare")
        for s, g in mu["hat"]:
            add(t0 + s * STEP, "hat", g, "hat")
        for nm, s, g in mu.get("marsch", []):
            ev.append((t0 + s * STEP, nm, g))
        if solo and solo["art"] == "toms" and b in solo["bars"]:
            for nm, s, g in solo["muster"][(b - solo["bars"][0]) % len(solo["muster"])]:
                ev.append((t0 + s * STEP, nm, g))
    return ev


def bass_midi(P):
    """Alle MIDI-Toene, die der Bass-Solo-Lauf braucht (Name `bm<midi>`)."""
    if not P.get("solo") or P["solo"]["art"] != "bass":
        return []
    out = set()
    for ch, r in enumerate(P["roots"]):
        for takt in P["solo"]["muster"]:
            for _, iv, _ in takt:
                out.add(r - 12 + iv)
    return sorted(out)


def bass_events(P):
    mu, cyc, bars = P["muster"], P["cycle"], P["bars"]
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
            for s, iv, g in solo["muster"][(b - solo["bars"][0]) % cyc]:
                add(t0 + s * STEP, "bm%d" % (P["roots"][ch] - 12 + iv), g)
            continue
        for s, ab, g in mu["bass"]:
            add(t0 + s * STEP, "stoss%s%d" % (ab, ch), g)
    return ev


def anwenden(nr):
    P = STUECKE[nr]
    B7.BPM = P["bpm"]
    B7.BARS = B6.BARS = P["bars"]
    B7.CYCLE = B6.CYCLE = P["cycle"]
    R.CHORDS, R.ROOTS, R.PLAN = P["chords"], P["roots"], P["plan"]
    B6.BELLS = B7.BELLS = P["bells"]
    B7.BELL_SKIP = P["bell_skip"]
    B6.MOTIV_PLAN = B7.MOTIV_PLAN = P["motiv_plan"]
    B6.phrases = lambda: P["phrases"]
    B7.KURVEN.clear()
    B7.KURVEN.update(P["kurven"])
    B7.W.clear()
    B7.W.update({k: B7.kurve(v) for k, v in P["kurven"].items()})
    B7.PIECES = P["teile"]
    B7.ROLL_BARS, B7.FILLS, B7.BASS_FIRST = P["roll_bars"], P["fills"], P["bass_first"]
    B7.drum_events7 = lambda: drum_events(P)
    B7.bass_events7 = lambda: bass_events(P)
    B8.FENSTER = P["fenster"]
    import bauen_r14 as B14
    B14.FENSTER = P["fenster"]
    return P
