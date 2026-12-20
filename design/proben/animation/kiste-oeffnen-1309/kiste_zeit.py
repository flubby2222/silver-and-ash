"""Zeitverlauf der Kisten-Öffnung in fünf Stufen (Probestück #1309), ohne Blender.

Eine Quelle für Film (kiste_film.py), Zeittabelle und Prüfung: Alle Werte kommen aus
`zustand(stufe, tick, neu)`. 60 Ticks je Sekunde.

Aufbau: Jede Stufe spielt dieselben Beats wie die vorige und hängt einen Spannungsblock
(30 Ticks) vor die Enthüllung. Gemeinsam sind Knacken (0-8), Aufbruch (8-20), Aufschwung
(Enthüllung, 18 Ticks), Anschlag (Überschwingen, 10 Ticks) und Steigen des Stücks (22 Ticks).
Gesamt bis das Stück schwebt: 60 / 90 / 120 / 150 / 180 Ticks = 1 / 1,5 / 2 / 2,5 / 3 s.
Farbe: Erst die Enthüllung zeigt die eigene Farbe; die Blöcke davor flackern in den Farben der
niedrigeren Stufen (Block 2 grün, 3 blau, 4 lila, 5 orange).
"""
import math
import random

TIER_NAMES = ["Common", "Rare", "Epic", "Legendary", "Vampiric"]
# Platzhalterfarben (RGB 0-255): grün, blau, lila, orange, rot. Endgültig legt sie die Art Bible fest.
TIER_RGB = [(96, 176, 88), (82, 128, 214), (150, 92, 206), (232, 140, 48), (200, 30, 40)]
PALE = (255, 236, 196)

A_END = 8          # Knacken
B_END = 20         # Aufbruch
BLOCK = 30         # Spannungsblock
C_DUR = 18         # Aufschwung
D_DUR = 10         # Anschlag, Überschwingen
RISE_DUR = 22      # Stück steigt (beginnt mit dem Aufschwung-Ende)
OPEN_DEG = 106.0
OVERSHOOT = 7.0
HOVER_Y = 0.95     # Mitte des Stücks über dem Boden (m)
STUECK_SKALA = 1.6  # Platzhalter-Schwert ist 0,4 m lang; auf 0,64 m vergrößert, damit es im Film lesbar ist
RIM_Z = 0.43       # Oberkante der Kiste
TURN_DUR = 60      # Drehung des neuen Stücks
BURST_AT = 30      # Scherben nach Beginn der Drehung (Mitte, größte Drehgeschwindigkeit)

BLOCK_ANGLE = {1: 18.0, 2: 18.0, 3: 47.5, 4: 47.5, 5: 14.0}   # Deckel am Ende von Block k (Basis)


def c_start(stufe):
    return B_END + BLOCK * (stufe - 1)


def total(stufe):
    """Tick, an dem das Stück oben schwebt."""
    return c_start(stufe) + C_DUR + RISE_DUR


def sm(x):
    x = min(1.0, max(0.0, x))
    return x * x * (3 - 2 * x)


def eo(x):
    x = min(1.0, max(0.0, x))
    return 1 - (1 - x) ** 3


def ei(x):
    x = min(1.0, max(0.0, x))
    return x ** 3


def lerp(a, b, x):
    return a + (b - a) * x


def _damped(t, amp, period, tau):
    return amp * math.exp(-t / tau) * math.sin(2 * math.pi * t / period)


def lid_angle(stufe, t):
    """Deckelwinkel in Grad (0 geschlossen), stetig."""
    cs = c_start(stufe)
    if t < A_END:                         # Knacken: Deckel hebt 1,2 Grad und fällt zurück
        return lerp(0, 1.2, ei(t / 6)) if t < 6 else lerp(1.2, 0, ei((t - 6) / 2))
    if t < B_END:                         # Aufbruch
        return 18.0 * eo((t - A_END) / (B_END - A_END))
    if t < cs:                            # Spannungsblöcke
        k = (t - B_END) // BLOCK + 2
        u = t - (B_END + BLOCK * (k - 2))
        if k == 2:                        # Rütteln: abklingendes Zittern
            return 18.0 + _damped(u, 1.6, 7, 14)
        if k == 3:                        # Stocken: 18 -> 47,5, Halt mit leichtem Kriechen
            return lerp(18, 46, sm(u / 14)) + (1.5 * (u - 14) / 16 if u > 14 else 0) + _damped(max(0, u - 14), 0.6, 6, 8) * (u > 14)
        if k == 4:                        # Beben: Deckel zittert mit wachsender Stärke
            amp = lerp(0.4, 2.6, u / BLOCK)
            return 47.5 + amp * math.sin(2 * math.pi * u / 5)
        # k == 5 Herzschlag: Deckel schlägt zu, Pause, zwei Schläge, Ansatz
        if u < 5:
            return lerp(47.5, 6.0, ei(u / 5))
        if u < 15:
            return 6.0 + _damped(u - 5, 3.0, 6, 3) * 1.0
        if u < 21:                        # Schlag 1: 6 -> 9 -> 6
            return 6.0 + 3.0 * math.sin(math.pi * (u - 15) / 6)
        if u < 26:                        # Schlag 2: 6 -> 12 -> 6
            return 6.0 + 6.0 * math.sin(math.pi * (u - 21) / 5)
        return lerp(6.0, 14.0, ei((u - 26) / 4))
    a0 = _block_end_angle(stufe)
    u = t - cs
    if u < C_DUR:                         # Aufschwung
        x = u / C_DUR
        return lerp(a0, OPEN_DEG + OVERSHOOT, sm(x) if stufe < 5 else 0.5 * sm(x) + 0.5 * eo(x))
    u -= C_DUR                            # Anschlag: Überschwingen und Einpendeln
    return OPEN_DEG + OVERSHOOT * math.exp(-u / 4.0) * math.cos(2 * math.pi * u / 14.0)


def _block_end_angle(stufe):
    if stufe == 1:
        return 18.0
    return {2: 18.0, 3: 47.5, 4: 47.5, 5: 14.0}[stufe]


def chest_shake(stufe, t):
    """Versatz der ganzen Kiste (x, y in m), Weltachsen des Films."""
    amp = 0.0
    if t < A_END:
        amp = 0.003 * sm(t / A_END) * (1 if t < 6 else 0.4)
    elif stufe >= 2 and B_END <= t < B_END + BLOCK and t < c_start(stufe):
        amp = 0.003 * math.exp(-(t - B_END) / 12)
    elif stufe >= 4 and B_END + 2 * BLOCK <= t < B_END + 3 * BLOCK and t < c_start(stufe):
        u = t - (B_END + 2 * BLOCK)
        amp = lerp(0.002, 0.011, u / BLOCK)
    elif stufe >= 5 and B_END + 3 * BLOCK + 5 <= t < B_END + 4 * BLOCK:
        u = t - (B_END + 3 * BLOCK + 5)
        for hit, size in ((10, 0.006), (16, 0.010)):   # Herzschläge
            if 0 <= u - hit < 8:
                amp = max(amp, size * math.exp(-(u - hit) / 3))
    if t >= c_start(stufe) and t < c_start(stufe) + 12:
        amp = max(amp, 0.006 * math.exp(-(t - c_start(stufe)) / 4))
    return (amp * math.sin(t * 2.1), amp * 0.5 * math.sin(t * 2.9 + 1.0))


def light(stufe, t):
    """Innenlicht: (RGB 0-1, Stärke 0-1)."""
    cs = c_start(stufe)

    def n(c):
        return tuple(x / 255 for x in c)
    if t < 10:
        return n(PALE), 0.0
    if t < B_END:
        return n(PALE), 0.55 * sm((t - 10) / 8)
    if t < cs:
        k = (t - B_END) // BLOCK + 2
        u = t - (B_END + BLOCK * (k - 2))
        col = TIER_RGB[k - 2]
        if k == 5:                        # Herzschlag: dunkel, zwei Schläge in der Farbe der Stufe davor
            if u < 15:
                return n(col), 0.0
            hit = max(math.sin(math.pi * (u - 15) / 6) if 15 <= u < 21 else 0.0,
                      1.2 * math.sin(math.pi * (u - 21) / 5) if 21 <= u < 26 else 0.0)
            return n(col), min(1.0, hit)
        on = ((t // 3) % 2 == 0) if k == 2 else True
        pulse = 0.55 + 0.35 * math.sin(2 * math.pi * u / (9 if k == 4 else 16))
        mix = 1.0 if on else 0.0
        c = tuple(lerp(PALE[i], col[i], mix) for i in range(3))
        return n(c), (0.6 + 0.4 * (pulse if k >= 3 else 1.0)) * (0.7 if k == 2 else 1.0)
    u = t - cs
    own = TIER_RGB[stufe - 1]
    prev = TIER_RGB[stufe - 2] if stufe > 1 else PALE
    src = prev if stufe > 1 else PALE
    mix = sm(u / 6)
    c = tuple(lerp(src[i], own[i], mix) for i in range(3))
    inten = lerp(0.7, 1.15, sm(u / 8))
    if stufe == 5 and t > total(stufe):   # roter Herzschlag im Schweben
        inten = 0.85 + 0.3 * max(0.0, math.sin(2 * math.pi * (t - total(stufe)) / 54)) ** 4
    return n(c), inten


def item(stufe, t, neu):
    """Stück: dict(sichtbar, x, y(Mitte, m), skala, gier(Grad), dunkel, kipp)."""
    r0 = c_start(stufe) + C_DUR
    T = total(stufe)
    if t < r0:
        return dict(sichtbar=False, y=RIM_Z, skala=0.0, gier=0.0, dunkel=neu)
    u = (t - r0) / RISE_DUR
    skala = lerp(0.25, 1.0, eo(min(1.0, u * 2.2)))
    # Unterkante des Stücks bleibt über der Kistenoberkante: Mitte = Rand + 0,2 * Skala
    unter = lerp(RIM_Z + 0.012, HOVER_Y - 0.20 * STUECK_SKALA, eo(u))
    y = unter + 0.20 * skala * STUECK_SKALA
    gier = 540.0 * eo(min(1.0, u))
    wipp = 0.0
    if t > T:
        h = t - T
        y += 0.012 * math.sin(2 * math.pi * h / 120)
        gier += 0.5 * h * (60 / 60)           # 30 Grad je Sekunde: ruhig drehend
        if neu:
            gier += 360.0 * sm(h / TURN_DUR)
    return dict(sichtbar=True, y=y, skala=skala, gier=gier, dunkel=neu and not (t >= T + BURST_AT), wipp=wipp)


def burst_tick(stufe):
    return total(stufe) + BURST_AT


SPARK_COUNT = [10, 18, 28, 40, 56]


def sparks(stufe, t, neu):
    """Funken als Liste (x, y, z, Größe, RGB) in Spielachsen (y oben)."""
    out = []
    cs = c_start(stufe)
    rng = random.Random(1309 + stufe)
    n = SPARK_COUNT[stufe - 1]
    own = tuple(x / 255 for x in TIER_RGB[stufe - 1])
    for i in range(n):
        t0 = cs + int(rng.random() * 10)
        life = 34 + int(rng.random() * 20)
        vx, vz = rng.uniform(-0.5, 0.5), rng.uniform(0.0, 0.7)   # nach vorn und zur Seite, nie nach hinten (Deckel)
        vy = rng.uniform(1.0, 2.2)
        ox, oz = rng.uniform(-0.25, 0.25), rng.uniform(-0.15, 0.15)
        u = (t - t0) / 60.0
        if 0 <= t - t0 < life:
            out.append((ox + vx * u, RIM_Z + 0.02 + vy * u - 2.2 * u * u, oz + vz * u, 0.03, own))
    # Staub während des Bebens (ab Epic... nur Block 4 und 5): graue Funken vom Boden
    if stufe >= 4:
        b0, b1 = B_END + 2 * BLOCK, B_END + 3 * BLOCK
        rng2 = random.Random(77)
        for i in range(14):
            t0 = b0 + int(rng2.random() * (b1 - b0 - 8))
            ang = rng2.uniform(0, 2 * math.pi)
            rad = rng2.uniform(0.62, 0.85)
            if 0 <= t - t0 < 22 and t < cs:
                u = (t - t0) / 60.0
                out.append((rad * math.cos(ang), 0.02 + 0.35 * u, rad * math.sin(ang), 0.025, (0.55, 0.5, 0.45)))
    if stufe >= 4 and t >= cs + C_DUR:
        # Kreisende Funken um das schwebende Stück (Legendary, Vampiric: ab Stück oben)
        k = 5 if stufe == 5 else 4
        if t >= total(stufe) - 6 and stufe >= 4:
            h = t - (total(stufe) - 6)
            for i in range(k):
                a = h * 0.05 + i * 2 * math.pi / k
                out.append((0.30 * math.cos(a), HOVER_Y + 0.1 * math.sin(h * 0.03 + i), 0.30 * math.sin(a), 0.025, own))
    return out


def ring(stufe, t):
    """Bodenring aus harten Punkten: Liste (x, z, Größe, Stärke 0-1, RGB). Ab Rare; ab Legendary zweiter Ring."""
    out = []
    cs = c_start(stufe)
    own = tuple(x / 255 for x in TIER_RGB[stufe - 1])
    rings = []
    if stufe >= 2:
        rings.append((cs, 0.55, 1.05))
    if stufe >= 4:
        rings.append((cs + 8, 0.5, 1.35))
    for (t0, r0, r1) in rings:
        u = (t - t0) / 36.0
        if 0 <= u < 1:
            r = lerp(r0, r1, eo(u))
            s = (1 - u) ** 1.5
            for i in range(24):
                a = i * 2 * math.pi / 24
                out.append((r * math.cos(a), r * math.sin(a), 0.035, s, own))
    return out


def beam(stufe, t):
    """Lichtsäule aus 14 harten Quadraten über der Kiste (ab Epic): Liste (y, Stärke)."""
    if stufe < 3:
        return []
    cs = c_start(stufe)
    u = (t - cs) / 30.0
    if not 0 <= u < 1:
        return []
    out = []
    for i in range(14):
        y = RIM_Z + 0.08 + i * 0.07
        if (i / 14) < eo(u * 1.6):
            out.append((y, (1 - u) ** 0.8))
    return out


def shards(stufe, t, neu):
    """Platzhalter der Scherben: (x, y, z, Größe), ab Burst; der Effektdesigner ersetzt sie."""
    if not neu:
        return []
    b = burst_tick(stufe)
    if not 0 <= t - b < 46:
        return []
    rng = random.Random(4242)
    out = []
    cy = HOVER_Y
    for i in range(16):
        a = rng.uniform(0, 2 * math.pi)
        e = rng.uniform(-0.3, 0.8)
        sp = rng.uniform(0.8, 1.8)
        vx, vy, vz = sp * math.cos(a) * math.cos(e), sp * math.sin(e) + 0.5, sp * math.sin(a) * math.cos(e)
        u = (t - b) / 60.0
        size = 0.055 * (1 - ((t - b) / 46) ** 2)
        out.append((vx * u, max(0.03, cy + vy * u - 3.0 * u * u), vz * u, size))  # bleibt auf dem Boden liegen
    return out


def phasen(stufe):
    """Zeittabelle: (Phase, Beginn, Dauer, Beschreibung) für Markdown."""
    cs = c_start(stufe)
    T = total(stufe)
    rows = [
        ("Knacken", 0, 8, "Deckel hebt 1,2 Grad und fällt zurück (ease-in), Kiste zuckt um 3 mm; noch kein Licht"),
        ("Aufbruch", 8, 12, "Deckel springt auf 18 Grad (abgebremst, ease-out); helles, neutrales Licht (blass-warm) im Spalt steigt auf 55 %"),
    ]
    names = {2: ("Rütteln", "Deckel zittert um 18 Grad (±1,6 Grad, Periode 7 Ticks, klingt ab), Kiste zuckt; Licht flackert alle 3 Ticks zwischen blass und Grün (Farbe der Stufe 1)"),
             3: ("Stocken", "Deckel zieht in 14 Ticks auf 46 Grad (ease-in-out), bleibt hängen und kriecht auf 47,5; Licht blau (Farbe der Stufe 2), pulsiert langsam"),
             4: ("Beben", "Deckel hält 47,5 Grad und zittert (±0,4 bis ±2,6 Grad, Periode 5), ganze Kiste bebt stärker (2 bis 11 mm), graue Staubfunken steigen vom Boden; Licht lila (Stufe 3), pulsiert schneller"),
             5: ("Herzschlag", "Deckel schlägt in 5 Ticks auf 6 Grad zu (ease-in), federt; 10 Ticks lang dunkel; dann zwei Schläge (Deckel +3 und +6 Grad, Kiste 6 und 10 mm, Licht orange blitzt); Deckel zieht auf 14 Grad an")}
    for k in range(2, stufe + 1):
        nm, d = names[k]
        rows.append((nm, B_END + BLOCK * (k - 2), BLOCK, d))
    rows.append(("Enthüllung (Aufschwung)", cs, C_DUR, "Deckel schwingt in %d Ticks auf %d Grad (ease-in-out); Licht wechselt in %d Ticks in die EIGENE Farbe der Stufe; Funken (%d) und %s" % (
        C_DUR, int(OPEN_DEG + OVERSHOOT), 6, SPARK_COUNT[stufe - 1],
        {1: "kein Ring", 2: "Bodenring (36 Ticks)", 3: "Bodenring und Lichtsäule (30 Ticks)", 4: "zwei Bodenringe und Lichtsäule", 5: "zwei Bodenringe, Lichtsäule, Herzschlag-Licht im Schweben"}[stufe])))
    rows.append(("Anschlag", cs + C_DUR, D_DUR, "Deckel stößt auf 113 Grad an und pendelt auf 106 Grad ein (gedämpft, Periode 14 Ticks)"))
    rows.append(("Stück steigt", cs + C_DUR, RISE_DUR, "Stück wächst von 25 auf 100 %% und steigt von der Kistenkante auf %.2f m (ease-out), dreht sich 540 Grad (ease-out)%s" % (HOVER_Y, "; dunkel gefiltert (neues Stück)")))
    rows.append(("Schweben", T, 0, "Ab hier holbar (F). Wippen ±1,2 cm (Periode 2 s), Drehung 30 Grad/s; Welt läuft weiter"))
    return rows
