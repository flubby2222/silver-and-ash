"""Runde 29 (Issue #907): Kampf-Stueck 120 BPM, Nacharbeit. Basis ist stuecke_r28 (Aufbau, Akkorde, Gitarre, Kick, Snare unveraendert).

Neu gegenueber r28:
- Bass: gehaltene Toene statt eines kurzen Schlags je Kick-Schlag (ein Ton je Takt, in jedem vierten Takt ein zweiter Ton auf der dritten Zaehlzeit).
- Schlagwerk: einige dichtere Stellen (EXTRA), nicht durchgehend.
"""
import bauen_r3 as R
import bauen_r7 as B7
import stuecke_r28 as S28

BARS = S28.BARS
STUECKE = {120: S28.STUECKE[120]}
BASS_AKTIV = tuple(range(6, 16)) + tuple(range(20, 29))          # Takte (0-basiert) mit Bass, wie die Kick-Kurve von r28

# Dichtere Stellen: (Takt 0-basiert, Schritt, Stimme, Anschlag). Takt 1-basiert steht in TEXT.
EXTRA = []


def _hat16(b, von=0, bis=16, g=0.5):
    for s in range(von, bis):
        if s % 2:                                                    # die geraden Schritte spielt das Grundmuster schon
            EXTRA.append((b, s, "hat", g))


_hat16(7, 8, 16, 0.4)                                                # Takt 8: Hi-Hat-Sechzehntel zum Einstieg des Riffs
EXTRA += [(7, 12, "snare", 0.5), (7, 13, "snare", 0.6), (7, 14, "snare", 0.75), (7, 15, "snare", 0.95)]     # Takt 8: kurzer Snare-Wirbel in Riff 1
_hat16(11, 0, 16, 0.45)                                              # Takt 12: Hi-Hat Sechzehntel
EXTRA += [(12, 7, "kick", 0.7), (12, 15, "kick", 0.7)]               # Takt 13: Doppelschlaege der Kick
_hat16(21, 0, 16, 0.45)                                              # Takt 22: Hi-Hat Sechzehntel (Riff 2)
_hat16(25, 0, 16, 0.45)                                              # Takt 26: Hi-Hat Sechzehntel
EXTRA += [(25, 12, "kick", 0.7), (25, 13, "kick", 0.75), (25, 15, "kick", 0.95)]    # Takt 26: Kick-Lauf zum Ende
EXTRA += [(28, 13, "snare", 0.5), (28, 14, "snare", 0.6), (28, 15, "snare", 0.7)]       # Takt 29: kurzer Wirbel im Ausklang

TEXT = [
    ("Takt 8", "Hi-Hat in Sechzehnteln ab Schritt 9 (4 zusaetzliche Schlaege), Snare-Wirbel Schritt 13 bis 16 (4 Schlaege) in den Einsatz von Riff 1"),
    ("Takt 12", "Hi-Hat in Sechzehnteln (8 zusaetzliche Schlaege)"),
    ("Takt 13", "zwei zusaetzliche Kick-Schlaege (Schritt 8 und 16)"),
    ("Takt 22", "Hi-Hat in Sechzehnteln (8 zusaetzliche Schlaege)"),
    ("Takt 26", "Hi-Hat in Sechzehnteln (8 zusaetzliche Schlaege), Kick-Lauf Schritt 13, 14, 16 (3 Schlaege)"),
    ("Takt 29", "Snare-Wirbel Schritt 14 bis 16 (3 Schlaege) im Ausklang"),
]


def drum_events(P=None):
    ev = list(S28.drum_events(P))
    for b, s, nm, g in EXTRA:
        ev.append((b * R.BAR + s * R.STEP, nm, g))
    ev.sort(key=lambda e: e[0])
    return ev


def bass_events(P=None):
    """Gehaltene Toene: ein Ton je Takt; in jedem vierten Takt (b % 4 == 3) zwei halbe Takte (Grundton, dann Akzentton); Takt 29 (b=28) lang ausklingend."""
    ev = []
    for b in BASS_AKTIV:
        t0, ch = b * R.BAR, S28.akkord(b)
        ped, acc = S28.BASS_PED[ch], S28.BASS_ACC[ch]
        if b % 4 == 3 and ped != acc:
            ev.append((t0, "bk%d" % ped, 0.9))
            ev.append((t0 + 8 * R.STEP, "bk%d" % acc, 0.9))
        else:
            ev.append((t0, "bh%d" % ped, 0.9))
    return ev


def namen_bass(ev):
    return S28.namen(ev, "bh"), S28.namen(ev, "bk")
