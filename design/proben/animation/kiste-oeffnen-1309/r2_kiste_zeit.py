"""Runde 2: Zeitverlauf der Kisten-Öffnung in fünf Stufen (Probestück #1309), ohne Blender.

Eine Quelle für Film (r2_kiste_film.py), Zeittabelle (r2_tabelle.py) und Prüfung. 60 Ticks je Sekunde.

Aufbau: Alle Stufen beginnen gleich (Knacken, Aufbruch). Danach folgt eine Kette von SCHLÄGEN, je einer
je Farbe: grün, blau, lila, orange, rot. Stufe s hat s Schläge; der letzte ist die Enthüllung. Der k-te
Schlag liegt in allen Stufen am selben Tick (T0 + GAP*(k-1)); so liegen auch die Klänge übereinander.
Jeder Schlag: Innehalten (12 Ticks: Licht sinkt, Deckel duckt sich, Kiste staucht), dann Ruck
(Kiste springt, Licht stößt in der neuen Farbe, Funkenstoß, Deckel springt ein Stück weiter und
schwingt nach). Jeder Schlag ist stärker als der vorige; die Enthüllung ist in ihrer Stufe der stärkste.
"""
import math
import random

TIER_NAMES = ["Common", "Rare", "Epic", "Legendary", "Vampiric"]
TIER_RGB = [(96, 176, 88), (82, 128, 214), (150, 92, 206), (232, 140, 48), (200, 30, 40)]
PALE = (255, 236, 196)
DUST = (0.55, 0.5, 0.45)

# ---- einzeln einstellbare Längen (Ticks) ----
T0 = 44            # erster Schlag (alle Stufen)
GAP = 54           # Abstand zwischen zwei Schlägen (0,9 s)
PREP = 12          # Innehalten vor jedem Schlag
KNACK_END = 10
AUF_END = 30       # Aufbruch bis hier
AUF = 12.0         # Deckel nach dem Aufbruch (Grad)
C_DUR = 18         # Aufschwung der Enthüllung
D_DUR = 10         # Anschlag
RISE_DUR = 28      # Stück steigt
OPEN_DEG = 106.0   # endgültiger Öffnungswinkel (Parameter, siehe --offen im Film)
OVERSHOOT = 7.0
HOVER_Y = 0.95
STUECK_SKALA = 1.6
RIM_Z = 0.43
TURN_DUR = 60
BURST_AT = 30
BURST_DUR = 56

REST = {1: 24.0, 2: 40.0, 3: 56.0, 4: 72.0}          # Deckelwinkel nach Zwischenschlag k
S_MID = {1: 0.40, 2: 0.55, 3: 0.70, 4: 0.85}         # Stärke Zwischenschlag k
S_REV = {1: 1.00, 2: 1.20, 3: 1.40, 4: 1.60, 5: 1.85}  # Stärke der Enthüllung je Stufe
SPARKS_MID = {1: 12, 2: 18, 3: 26, 4: 36}
SPARKS_REV = {1: 26, 2: 40, 3: 58, 4: 80, 5: 110}
HOP_DUR = 14


def ts(k):
    return T0 + GAP * (k - 1)


def total(stufe):
    return ts(stufe) + C_DUR + RISE_DUR


def strength(stufe, k):
    return S_REV[stufe] if k == stufe else S_MID[k]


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


def _event(stufe, t):
    """Index k des letzten Schlags, dessen Innehalten begonnen hat (0 = noch keiner)."""
    k = 0
    for j in range(1, stufe + 1):
        if t >= ts(j) - PREP:
            k = j
    return k


def _prev_angle(k):
    return AUF if k == 1 else REST[k - 1]


def lid_angle(stufe, t):
    if t < KNACK_END:
        return lerp(0, 1.4, ei(t / 7)) if t < 7 else lerp(1.4, 0, ei((t - 7) / 3))
    if t < AUF_END:
        return AUF * eo((t - KNACK_END) / (AUF_END - KNACK_END))
    k = _event(stufe, t)
    if k == 0:
        return AUF + 0.3 * math.sin(t * 1.3)
    u = t - (ts(k) - PREP)
    prev = _prev_angle(k)
    s = strength(stufe, k)
    if k < stufe:                                  # Zwischenschlag
        dip = 2.5 * s * 2.0
        if u < PREP:
            return prev - dip * sm(u / 6) + 0.25 * math.sin(t * 2.3) * sm(u / 6)
        v = u - PREP
        a0 = prev - dip
        r = REST[k]
        return r + (a0 - r) * math.exp(-v / 6.0) * math.cos(2 * math.pi * v / 14.0) + 0.5 * s * math.exp(-v / 20) * math.sin(v * 1.1) * sm(v / 10)
    # Enthüllung: Deckel schlägt zu, Pause, Aufschwung
    if u < 8:
        return lerp(prev, 5.0, ei(u / 8))
    if u < PREP:
        return 5.0 + 1.8 * math.sin(math.pi * (u - 8) / 4)
    v = u - PREP
    if v < C_DUR:
        x = v / C_DUR
        return lerp(5.0, OPEN_DEG + OVERSHOOT, 0.45 * sm(x) + 0.55 * eo(x))
    v -= C_DUR
    return OPEN_DEG + OVERSHOOT * math.exp(-v / 4.0) * math.cos(2 * math.pi * v / 14.0)


def chest_shake(stufe, t):
    """Versatz der Kiste (x, y) in m."""
    amp = 0.0
    if t < 8:
        amp = 0.003 * sm(t / 8) * (1 if t < 6 else 0.4)
    k = _event(stufe, t)
    if k:
        u = t - (ts(k) - PREP)
        s = strength(stufe, k)
        if u >= PREP:                                   # nach dem Ruck: Nachbeben und leises Zittern
            v = u - PREP
            amp = max(amp, (0.003 + 0.008 * s) * math.exp(-v / 7.0))
            if k < stufe:
                amp = max(amp, 0.0009 * k * (1 + math.sin(v * 0.7)) * sm((v - 10) / 10))
        elif k == stufe and u >= 8:                     # Deckel schlägt zu: Kiste zuckt
            amp = max(amp, 0.004 * math.exp(-(u - 8) / 2))
        elif k < stufe and u > 3:                       # Innehalten: Zittern wächst
            amp = max(amp, 0.0012 * s * sm((u - 3) / 9))
    return (amp * math.sin(t * 2.1), amp * 0.5 * math.sin(t * 2.9 + 1.0))


def chest_hop(stufe, t):
    """(Höhe in m, Streckung in z): Stauchen im Innehalten, Sprung beim Ruck, Landen mit Nachfedern."""
    k = _event(stufe, t)
    if not k:
        return 0.0, 1.0
    u = t - (ts(k) - PREP)
    s = strength(stufe, k)
    rev = k == stufe
    sq_max = (0.045 if rev else 0.03) * s
    if u < PREP:
        return 0.0, 1.0 - sq_max * sm(u / PREP) * (1.0 if u < PREP - 1 else 1.0)
    v = u - PREP
    H = (0.012 + 0.028 * s) if not rev else (0.02 + 0.03 * s)
    if v < HOP_DUR:
        x = v / HOP_DUR
        # beim Abstoßen aus der Stauchung heraus gestreckt, in der Luft neutral
        sz = lerp(1.0 - sq_max, 1.0 + 0.4 * sq_max, sm(min(1.0, v / 3))) if v < 3 else lerp(1.0 + 0.4 * sq_max, 1.0, sm((v - 3) / 11))
        return H * math.sin(math.pi * x) ** 0.8, sz
    w = v - HOP_DUR                                     # Landung: Stauchen und Federn
    sz = 1.0 - 0.6 * sq_max * math.exp(-w / 3.5) * math.cos(2 * math.pi * w / 8.0)
    dz = 0.25 * H * math.sin(math.pi * min(1.0, w / 8.0)) * (w < 8)
    return dz, sz


def light(stufe, t):
    """Innenlicht: (RGB 0-1, Stärke). Stärke 1 ~ ruhiges Dauerlicht."""
    def n(c):
        return tuple(x / 255 for x in c)
    if t < 10:
        return n(PALE), 0.0
    if t < AUF_END:
        return n(PALE), 0.55 * sm((t - 10) / 14)
    k = _event(stufe, t)
    if k == 0:
        return n(PALE), 0.55
    u = t - (ts(k) - PREP)
    s = strength(stufe, k)
    prev_col = PALE if k == 1 else TIER_RGB[k - 2]
    prev_int = 0.55 if k == 1 else 0.8
    col = TIER_RGB[k - 1]
    if u < PREP:                                        # Innehalten: Licht sinkt
        low = 0.0 if k == stufe else 0.12
        return n(prev_col), lerp(prev_int, low, sm(u / 5))
    v = u - PREP
    hold = 1.0 if k == stufe else 0.8
    peak = 1.3 + 1.5 * s if k == stufe else 1.1 + 1.2 * s
    mix = sm(v / 7)
    c = tuple(lerp(lerp(col[i], 255, 0.35), col[i], mix) for i in range(3))
    inten = hold + (peak - hold) * math.exp(-v / 9.0)
    if v > 16:
        inten *= 1.0 + 0.10 * math.sin(2 * math.pi * (v - 16) / max(14, 24 - 2 * k))
    if stufe == 5 and k == 5 and t > total(5):
        inten = 0.85 + 0.35 * max(0.0, math.sin(2 * math.pi * (t - total(5)) / 54)) ** 4
    return n(c), inten


def item(stufe, t, neu):
    r0 = ts(stufe) + C_DUR
    T = total(stufe)
    if t < r0:
        return dict(sichtbar=False, y=RIM_Z, skala=0.0, gier=0.0, dunkel=neu)
    u = (t - r0) / RISE_DUR
    skala = lerp(0.25, 1.0, eo(min(1.0, u * 2.2)))
    unter = lerp(RIM_Z + 0.012, HOVER_Y - 0.20 * STUECK_SKALA, eo(u)) + 0.05 * math.sin(math.pi * min(1.0, u)) * (1 - u)
    y = unter + 0.20 * skala * STUECK_SKALA
    gier = 540.0 * eo(min(1.0, u))
    if t > T:
        h = t - T
        y += 0.012 * math.sin(2 * math.pi * h / 120)
        gier += 0.5 * h
        if neu:
            gier += 360.0 * sm(h / TURN_DUR)
    return dict(sichtbar=True, y=y, skala=skala, gier=gier, dunkel=neu and not (t >= T + BURST_AT))


def burst_tick(stufe):
    return total(stufe) + BURST_AT


def sparks(stufe, t, neu):
    """Funken (x, y, z, Größe, RGB) in Spielachsen (y oben)."""
    out = []
    for k in range(1, stufe + 1):
        s = strength(stufe, k)
        n = SPARKS_REV[stufe] if k == stufe else SPARKS_MID[k]
        col = tuple(x / 255 for x in TIER_RGB[k - 1])
        rng = random.Random(1309 * 7 + stufe * 31 + k)
        for i in range(n):
            t0 = ts(k) + int(rng.random() * 8)
            life = 30 + int(rng.random() * 22)
            sp = 0.7 + 0.5 * s
            vx, vz = rng.uniform(-0.6, 0.6) * sp, rng.uniform(0.0, 0.8) * sp
            vy = rng.uniform(1.0, 2.2) * sp
            ox, oz = rng.uniform(-0.25, 0.25), rng.uniform(-0.15, 0.15)
            if 0 <= t - t0 < life:
                u = (t - t0) / 60.0
                gr = 0.022 + 0.009 * s
                out.append((ox + vx * u, RIM_Z + 0.02 + vy * u - 2.2 * u * u, oz + vz * u, gr, col))
    # Staub: bei jeder Landung (ab Schlag 2) und bei der Enthüllung, grau vom Boden
    for k in range(2, stufe + 1):
        s = strength(stufe, k)
        t0 = ts(k) + HOP_DUR
        rng = random.Random(77 + k * 5 + stufe)
        for i in range(int(8 + 14 * s)):
            ang = rng.uniform(0, 2 * math.pi)
            rad = rng.uniform(0.55, 0.85)
            d = int(rng.random() * 4)
            if 0 <= t - (t0 + d) < 26:
                u = (t - t0 - d) / 60.0
                out.append((rad * math.cos(ang) * (1 + 0.5 * u), 0.02 + 0.4 * u, rad * math.sin(ang) * (1 + 0.5 * u), 0.026, DUST))
    # Kreisende Funken um das schwebende Stück (Legendary, Vampiric)
    if stufe >= 4 and t >= total(stufe) - 6:
        kk = 5 if stufe == 5 else 4
        col = tuple(x / 255 for x in TIER_RGB[stufe - 1])
        h = t - (total(stufe) - 6)
        for i in range(kk):
            a = h * 0.05 + i * 2 * math.pi / kk
            out.append((0.30 * math.cos(a), HOVER_Y + 0.1 * math.sin(h * 0.03 + i), 0.30 * math.sin(a), 0.025, col))
    return out


def ring_events(stufe):
    """Ringe: (Beginn, r0, r1, Dauer, Farbindex, Stärke)."""
    ev = []
    for k in range(2, stufe):
        ev.append((ts(k) + 2, 0.5, 0.85 + 0.25 * S_MID[k], 30, k - 1, S_MID[k]))
    n = 1 + (stufe >= 3) + (stufe >= 5)
    for j in range(n):
        ev.append((ts(stufe) + 2 + 7 * j, 0.5, 1.1 + 0.25 * stufe + 0.15 * j, 38, stufe - 1, 1.0))
    return ev


def ring(stufe, t):
    out = []
    for (t0, r0, r1, dur, ci, st) in ring_events(stufe):
        u = (t - t0) / dur
        if 0 <= u < 1:
            r = lerp(r0, r1, eo(u))
            s = st * (1 - u) ** 1.5
            col = tuple(x / 255 for x in TIER_RGB[ci])
            for i in range(24):
                a = i * 2 * math.pi / 24
                out.append((r * math.cos(a), r * math.sin(a), 0.035, s, col))
    return out


BEAM_REV = {1: 0, 2: 7, 3: 14, 4: 14, 5: 14}


def beam_events(stufe):
    """Lichtsäule: (Beginn, Dauer, Zellen, Farbindex)."""
    ev = []
    for k in range(3, stufe):
        ev.append((ts(k), 22, 7, k - 1))
    if BEAM_REV[stufe]:
        ev.append((ts(stufe), 34, BEAM_REV[stufe], stufe - 1))
    return ev


def beam(stufe, t):
    out = []
    for (t0, dur, cells, ci) in beam_events(stufe):
        u = (t - t0) / dur
        if 0 <= u < 1:
            col = tuple(x / 255 for x in TIER_RGB[ci])
            for i in range(cells):
                if (i / cells) < eo(u * 1.6):
                    out.append((RIM_Z + 0.08 + i * 0.07, (1 - u) ** 0.8, col))
    return out


SHARD_N = 9


def shards(stufe, t, neu):
    """Neun große Scherben (Platzhalter): (x, y, z, Größe). Fliegen auseinander, fallen, bleiben liegen, schrumpfen am Ende."""
    if not neu:
        return []
    b = burst_tick(stufe)
    if not 0 <= t - b < BURST_DUR:
        return []
    rng = random.Random(4242)
    out = []
    for i in range(SHARD_N):
        a = 2 * math.pi * (i + rng.uniform(-0.25, 0.25)) / SHARD_N
        e = rng.uniform(-0.1, 0.7)
        sp = rng.uniform(0.7, 1.4)
        vx, vy, vz = sp * math.cos(a) * math.cos(e), sp * math.sin(e) + 0.6, sp * math.sin(a) * math.cos(e)
        u = (t - b) / 60.0
        size = 0.13 * (1 - sm(((t - b) - (BURST_DUR - 12)) / 12))
        out.append((vx * u, max(0.08, HOVER_Y + vy * u - 3.0 * u * u), vz * u, size))
    return out


def schlagzeilen(stufe):
    """Tabelle der Schläge: (Name, Tick Innehalten, Tick Ruck, Stärke, Farbindex, Winkel nach dem Schlag)."""
    rows = []
    for k in range(1, stufe + 1):
        rows.append((k, ts(k) - PREP, ts(k), strength(stufe, k), k - 1, REST[k] if k < stufe else OPEN_DEG))
    return rows

# ---------- Aufblitzen der Gegenstände (Runde 2, Nachtrag) ----------
# Direkt nach dem Öffnen blitzen an fester Stelle über der Kiste ganze Gegenstands-Modelle auf
# (harter Wechsel, kein Überblenden), nicht freigeschaltete als schwarze Silhouette. Die Folge
# läuft über alle Schläge bis kurz vor dem Zuschlagen vor der Enthüllung und wird zum Ende hin
# langsamer; das letzte Modell ist der Fund (Index 0) und bleibt bis zum Zuschlagen stehen.
FL0 = 12            # erstes Aufblitzen (Deckel hat sich gerade gehoben)
FL_IV0, FL_IV1 = 4, 10   # Abstand zwischen zwei Blitzen am Anfang / am Ende (Ticks)
FL_HOLD = 14        # der Fund steht mindestens so lange vor dem Zuschlagen
FL_POP = 4          # Ticks, in denen das neue Modell von 130 auf 100 % abschwillt
FL_Y = 1.28         # Höhe der festen Stelle (Mitte des Modells), wie das Schweben
FL_Z = 0.18         # Stelle liegt außerhalb des Bogens, den der Deckel überstreicht (Abstand zum Scharnier 1,0 m, Deckel 0,7 m lang)
FL_ORDER = [3, 6, 2, 5, 1, 7, 4]   # Reihenfolge der sieben anderen Gegenstände
FL_BLACK = {2, 5, 7}               # nicht freigeschaltet (Platzhalter), der Fund (0) ist es bei "neu"


def flash_end(stufe):
    return ts(stufe) - PREP


def flash_starts(stufe):
    """Liste (Starttick, Gegenstandsindex) der Blitze einer Stufe."""
    end = flash_end(stufe)
    last = end - FL_HOLD
    st, t = [], FL0
    while t < last:
        st.append(t)
        p = (t - FL0) / max(1.0, end - FL0)
        t += round(FL_IV0 + (FL_IV1 - FL_IV0) * p * p)
    for k in range(1, stufe):          # jeder Schlag bekommt seinen eigenen Blitz auf dem Ruck-Tick
        b = ts(k)
        st = [x for x in st if not (b - 3 <= x <= b + 1)] + [b]
    st = sorted(x for x in set(st) if x < last - 4) + [last]
    out = []
    for i, x in enumerate(st):
        out.append((x, 0 if i == len(st) - 1 else FL_ORDER[i % len(FL_ORDER)]))
    return out


def flash(stufe, t, neu):
    """Gezeigter Gegenstand oder None: dict(idx, schwarz, skala, gier, y)."""
    if t < FL0 or t >= flash_end(stufe):
        return None
    cur = None
    for x, idx in flash_starts(stufe):
        if x <= t:
            cur = (x, idx)
    age = t - cur[0]
    idx = cur[1]
    pop = 1.0 + 0.3 * max(0.0, 1.0 - age / FL_POP)
    return dict(idx=idx, schwarz=(idx in FL_BLACK) or (idx == 0 and neu), skala=pop,
                gier=30.0 * idx + 7.0 * age, y=FL_Y + 0.012 * math.sin(2 * math.pi * t / 90))
