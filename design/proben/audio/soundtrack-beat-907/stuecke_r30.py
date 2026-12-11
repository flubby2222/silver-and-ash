"""Runde 30 (Issue #907): Kampf-Stueck 120 BPM. Basis stuecke_r28 (Aufbau, Akkorde, Gitarre, Kick, Snare unveraendert).

Neu gegenueber r29:
- Schlagwerk deutlich dichter: ganze Teile mit Sechzehntel-Hi-Hat, Fuellungen an jedem Teilwechsel, Kick-Doppelschlaege in den lauten Teilen;
  ruhig bleiben Takt 1-7, 9-11, die Gitarren-Takte 17-20 und der Ausklang ab Takt 30 (1-basiert).
- Bass a: gehaltene Toene wie r29 (ein Ton je Takt, in jedem vierten Takt zwei Halbtakt-Toene).
- Bass b: eigener, lockerer Rhythmus, drei Toene je Takt auf den Schritten 3, 8 und 14 (1-basiert), mit Gleiten zwischen den Toenen.
"""
import bauen_r3 as R
import stuecke_r28 as S28

BARS = S28.BARS
STUECKE = {120: S28.STUECKE[120]}
BASS_AKTIV = tuple(range(6, 16)) + tuple(range(20, 29))          # Takte (0-basiert) mit Bass, wie r28
B_SCHRITTE = (2, 7, 13)                                           # b: Einsaetze im Takt (0-basierter Schritt, 16 je Takt)

EXTRA = []                                                        # (Takt 0-basiert, Schritt, Stimme, Anschlag)


def _hat(b, schritte, g):
    for s in schritte:
        EXTRA.append((b, s, "hat", g))


def _snare(b, spec):
    for s, g in spec:
        EXTRA.append((b, s, "snare", g))


def _kick(b, spec):
    for s, g in spec:
        EXTRA.append((b, s, "kick", g))


# Takt 8 (b=7): Einstieg in Riff 1: Hi-Hat in Sechzehnteln, Snare-Wirbel, zwei Kicks
_hat(7, range(16), 0.45)
_snare(7, [(8, 0.45), (10, 0.5), (12, 0.6), (13, 0.7), (14, 0.85), (15, 1.0)])
_kick(7, [(8, 0.8), (15, 0.9)])
# Takt 12 (b=11): Fuellung in der Mitte von Riff 1
_hat(11, range(1, 16, 2), 0.45)
_snare(11, [(12, 0.6), (13, 0.7), (14, 0.8), (15, 0.95)])
# Takt 13-15 (b=12..14): zweite Haelfte von Riff 1 dicht: Hi-Hat Sechzehntel, Kick-Doppelschlaege
for _b in (12, 13, 14):
    _hat(_b, range(1, 16, 2), 0.5)
    _kick(_b, [(2, 0.75), (7, 0.75), (15, 0.8)])
# Takt 16 (b=15): Fuell-Takt zum Teilwechsel: Snare-Wirbel vor den Toms, Hi-Hat bis zu den Toms in Sechzehnteln
_hat(15, range(1, 12, 2), 0.5)
_snare(15, [(8, 0.4), (9, 0.45), (10, 0.5), (11, 0.6)])
# Takt 21-28 (b=20..27): Riff 2 mit durchgehender Sechzehntel-Hi-Hat (Grundmuster hat nur die Viertel)
for _b in range(20, 28):
    _hat(_b, [s for s in range(16) if s % 4 != 0 and (_b not in (23, 27) or s < 12)], 0.55)
_kick(21, [(12, 0.7), (13, 0.75), (14, 0.85), (15, 0.95)])        # Takt 22: Kick-Lauf
_kick(25, [(12, 0.7), (13, 0.75), (14, 0.85), (15, 0.95)])        # Takt 26: Kick-Lauf
for _b in (22, 24, 26):
    _kick(_b, [(15, 0.8)])
for _b in (23, 27):                                                # Fuell-Takte: Snare-Wirbel vor den Toms
    _snare(_b, [(8, 0.4), (9, 0.45), (10, 0.5), (11, 0.6)])
_snare(28, [(12, 0.5), (13, 0.6), (14, 0.7), (15, 0.85)])         # Takt 29: Wirbel im Ausklang

DICHT_TAKTE = sorted({b + 1 for b, _s, _n, _g in EXTRA})

TEXT = [
    ("Takt 8", "Einstieg: Hi-Hat in Sechzehnteln (16 Schlaege), Snare-Wirbel Schritt 9 bis 16 (6 Schlaege), Kick Schritt 9 und 16"),
    ("Takt 12", "Fuellung: Hi-Hat Sechzehntel (8 zusaetzliche), Snare-Wirbel Schritt 13 bis 16"),
    ("Takt 13-15", "Hi-Hat Sechzehntel (8 zusaetzliche je Takt), Kick-Doppelschlaege auf Schritt 3, 8 und 16"),
    ("Takt 16", "Fuelltakt: Hi-Hat Sechzehntel bis Schritt 12, Snare-Wirbel Schritt 9 bis 12 vor den Toms"),
    ("Takt 21-28", "Riff 2: durchgehend Hi-Hat in Sechzehnteln (Takt 24 und 28 nur bis Schritt 12), dazu Kick-Laeufe in Takt 22 und 26 (Schritt 13 bis 16) und Kick auf Schritt 16 in Takt 23, 25, 27"),
    ("Takt 24, 28", "Fuelltakte: Snare-Wirbel Schritt 9 bis 12 vor den Toms"),
    ("Takt 29", "Snare-Wirbel Schritt 13 bis 16 im Ausklang"),
]


def drum_events(P=None):
    ev = list(S28.drum_events(P))
    for b, s, nm, g in EXTRA:
        ev.append((b * R.BAR + s * R.STEP, nm, g))
    ev.sort(key=lambda e: e[0])
    return ev


def bass_events_a(P=None):
    """Fassung a: gehaltene Toene (Name ba<MIDI>_<Dauer in Schritten>)."""
    ev = []
    for b in BASS_AKTIV:
        t0, ch = b * R.BAR, S28.akkord(b)
        ped, acc = S28.BASS_PED[ch], S28.BASS_ACC[ch]
        if b % 4 == 3 and ped != acc:
            ev.append((t0, "ba%d_8" % ped, 0.9))
            ev.append((t0 + 8 * R.STEP, "ba%d_8" % acc, 0.9))
        else:
            ev.append((t0, "ba%d_16" % ped, 0.9))
    return ev


def bass_events_b(P=None):
    """Fassung b: drei Toene je Takt (Grundton, Oktave, Akkordton), Name bb<MIDI>_<von MIDI>_<Dauer in Schritten>, Gleiten aus dem vorigen Ton."""
    ev = []
    voriger = None
    for b in BASS_AKTIV:
        ch = S28.akkord(b)
        ped, acc = S28.BASS_PED[ch], S28.BASS_ACC[ch]
        toene = (ped, ped + 12, acc)
        if voriger is None or b - 1 not in BASS_AKTIV:
            voriger = None
        for i, s in enumerate(B_SCHRITTE):
            nxt = B_SCHRITTE[i + 1] if i + 1 < len(B_SCHRITTE) else 16 + B_SCHRITTE[0]
            dauer = nxt - s if (b + 1 in BASS_AKTIV or i + 1 < len(B_SCHRITTE)) else 16 - s
            if b == 28:
                dauer = 16 - s
            m = toene[i]
            ev.append((b * R.BAR + s * R.STEP, "bb%d_%d_%d" % (m, voriger if voriger is not None else m, dauer), 0.9))
            voriger = m
    return ev


def spezifikationen(ev, art):
    """Pool-Aufgaben aus den Ereignissen: (name, art, MIDI, Dauer in s, von)."""
    sp = {}
    for _t, nm, _g in ev:
        teile = nm[2:].split("_")
        if art == "a":
            m, steps, von = int(teile[0]), int(teile[1]), None
        else:
            m, von, steps = int(teile[0]), int(teile[1]), int(teile[2])
        sp[nm] = (nm, art, m, steps * R.STEP + 0.04, von)
    return list(sp.values())
