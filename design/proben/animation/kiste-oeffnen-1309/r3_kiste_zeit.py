"""Runde 3: Zeitverlauf der Kisten-Öffnung (Probestück #1309), ohne Blender.

Baut auf r2_kiste_zeit.py auf (Schlagzeiten, Stärken, Blitzfolge, Stück, Scherben bleiben) und ändert nur:
  1. Der Deckel schlägt gleich beim Öffnen ganz auf (113 Grad, ein Schlag mit Nachfedern) und bleibt dann
     oben. Die Stufenschläge zeigen sich über Licht und Effekte; der Deckel zuckt nur klein mit.
  2. Stufenlicht aus der Effekt-Runde 3: Strahlen im Raum je Stufe (3/5/7/9), Atmen der Inhaltsfläche je
     Stufe (Periode, Stärke), Herzschlag und Dimmen des Raums bei Vampiric, Dauerfunken und Tropfen.
  3. Die Inhaltsfläche (glow) füllt das Innere und liegt oben (Oberkante 0,286 m); sie atmet gleichmäßig.
"""
import math
import os
import random

import r2_kiste_zeit as R2
from r2_kiste_zeit import *   # noqa: F401,F403  (ts, total, strength, sm, eo, ei, lerp, TIER_*, flash, item, sparks, ...)

OPEN_FINAL = 113.0      # Endwinkel des Deckels (Parameter, --offen im Film)
BLOW_START = 10         # Deckel beginnt aufzuschlagen
HIT = 24                # Deckel schlägt am Anschlag an (Tick)
BOUNCES = [(13.0, 12), (5.0, 7), (1.6, 4)]   # (Tiefe in Grad, Dauer in Ticks): Rückprall, wieder gegen den Anschlag
DIP_BASE, DIP_S = 1.0, 1.2   # Mitzucken des Deckels je Schlag: Grad = DIP_BASE + DIP_S * Stärke
GLOW_TOP = 0.286        # Oberkante der Inhaltsfläche (m über Kistenboden)
GLOW_SCALE = 1.37       # Fläche von Wand zu Wand (Innenraum 0,84 x 0,54 m)
BREATH_AMP = {1: 0.10, 2: 0.12, 3: 0.14, 4: 0.17}   # Effekt-Runde 3 (Anteil an der Helligkeit)
BREATH_MUL = 2.0        # im Film verdoppelt: die Fläche liegt tief und wird flach gesehen
BREATH_PER = {1: 3.4, 2: 3.0, 3: 2.6, 4: 2.2}       # Sekunden
HEART_PERIOD = 72       # Herzschlag Vampiric (1,2 s)
HEART_PULSE = 0.75
DIM_END = 0.42          # Raumlicht bei Vampiric (Faktor), erreicht in 90 Ticks nach der Enthüllung
RAYS = {1: 0, 2: 3, 3: 5, 4: 7, 5: 9}
RAY_FADE_IN = 16
GEGENPROBE = os.environ.get('R3_GEGENPROBE') == '1'   # nur zur Prüfung der Verdeckungsmessung: Strahlen VOR den Fund


def heart(t):
    """Herzschlag 0..1 (Doppelschlag), Periode HEART_PERIOD Ticks."""
    ph = (t / HEART_PERIOD) % 1.0
    return min(1.0, math.exp(-((ph - 0.08) / 0.05) ** 2) + 0.7 * math.exp(-((ph - 0.30) / 0.06) ** 2))


def blow_depth(t):
    """Rückprall des Deckels nach dem Anschlag (Grad unter dem Endwinkel)."""
    v = t - HIT
    if v < 0:
        return 0.0
    for d, du in BOUNCES:
        if v < du:
            return d * math.sin(math.pi * v / du)
        v -= du
    return 0.0


def twitch(stufe, t):
    """Kleines Mitzucken des Deckels beim Schlag (Grad nach unten, nie über den Endwinkel)."""
    k = R2._event(stufe, t)
    if not k:
        return 0.0
    u = t - (ts(k) - PREP)
    dip = DIP_BASE + DIP_S * strength(stufe, k)
    if u < PREP:
        return dip * sm(u / PREP) * (1.0 if k == stufe else 0.8)
    v = u - PREP
    return dip * math.exp(-v / 6.0) * (0.5 + 0.5 * math.cos(2 * math.pi * v / 12.0)) * (1.0 if k == stufe else 0.8)


def lid_angle(stufe, t):
    if t < KNACK_END:
        return lerp(0, 1.4, ei(t / 7)) if t < 7 else lerp(1.4, 0, ei((t - 7) / 3))
    if t < HIT:
        x = (t - BLOW_START) / (HIT - BLOW_START)
        return OPEN_FINAL * x ** 2.2
    return OPEN_FINAL - blow_depth(t) - twitch(stufe, t)


def chest_shake(stufe, t):
    """Versatz der Kiste (x, y) in m; ohne das Zuschlagen der Runde 2, dafür Anschlag des Deckels."""
    amp = 0.0
    if t < 8:
        amp = 0.003 * sm(t / 8) * (1 if t < 6 else 0.4)
    if t >= HIT:
        amp = max(amp, 0.007 * math.exp(-(t - HIT) / 6.0))
    k = R2._event(stufe, t)
    if k:
        u = t - (ts(k) - PREP)
        s = strength(stufe, k)
        if u >= PREP:
            v = u - PREP
            amp = max(amp, (0.003 + 0.008 * s) * math.exp(-v / 7.0))
            if k < stufe:
                amp = max(amp, 0.0009 * k * (1 + math.sin(v * 0.7)) * sm((v - 10) / 10))
        elif k < stufe and u > 3:
            amp = max(amp, 0.0012 * s * sm((u - 3) / 9))
        elif k == stufe and u > 3:
            amp = max(amp, 0.0018 * s * sm((u - 3) / 9))     # statt Zuschlagen: Zittern vor der Enthüllung
    return (amp * math.sin(t * 2.1), amp * 0.5 * math.sin(t * 2.9 + 1.0))


def chest_hop(stufe, t):
    h, sz = R2.chest_hop(stufe, t)
    v = t - HIT
    if 0 <= v < 10:
        h += 0.012 * math.sin(math.pi * v / 10)
    return h, sz


def breath(stufe, k, t, v):
    """Atmen der Fläche nach dem Ruck von Schlag k (v Ticks danach): Faktor um 1."""
    if k == 5:
        return 0.80 + 0.45 * heart(t)
    return 1.0 + BREATH_MUL * BREATH_AMP[k] * math.sin(2 * math.pi * (t / 60.0) / BREATH_PER[k]) * sm((v - 10) / 12)


def light(stufe, t):
    """Innenlicht (RGB 0-1, Stärke): wie Runde 2, aber Atmen je Stufe statt festem Puls, Herzschlag bei Vampiric,
    Lichtstoß beim Anschlag des Deckels."""
    col, inten = R2.light(stufe, t)
    k = R2._event(stufe, t)
    if k:
        v = t - ts(k)
        if v > 16:   # Runde-2-Puls herausrechnen, durch das Atmen der Stufe ersetzen
            inten /= 1.0 + 0.10 * math.sin(2 * math.pi * (v - 16) / max(14, 24 - 2 * k))
            inten *= breath(stufe, k, t, v)
    if stufe == 5 and t > total(5):
        inten = 0.70 + 0.65 * heart(t)
    if k == 0 and t >= HIT:
        inten += 0.9 * math.exp(-(t - HIT) / 7.0)
    return col, inten


def dim(stufe, t):
    """Faktor für Fackel und Fülllicht: Vampiric dunkelt den Raum ab der Enthüllung."""
    if stufe != 5:
        return 1.0
    return 1.0 - (1.0 - DIM_END) * sm((t - ts(5)) / 90.0)


def rays(stufe, t):
    """Strahlen im Raum: Liste (Fuß (x,y,z), Richtung (x,y,z), Länge, Breite, RGB) in Spielachsen.
    Es steht immer der Satz des zuletzt erreichten Schlags; vor dem nächsten Ruck schrumpfen die Strahlen."""
    k = 0
    for j in range(2, stufe + 1):
        if t >= ts(j):
            k = j
    if k == 0:
        return []
    t0 = ts(k)
    n = RAYS[k]
    build = sm((t - t0) / RAY_FADE_IN)
    fade = 1.0
    if k < stufe:
        fade = 1.0 - sm((t - (ts(k + 1) - PREP)) / 6.0)
    if build * fade <= 0.01:
        return []
    col = tuple(x / 255 for x in TIER_RGB[k - 1])
    out = []
    per_side = (n + 1) // 2
    for i in range(n):
        # Fächer mit freier Mitte: abwechselnd links und rechts, 15 bis 42 Grad von der Senkrechten; Strahlen liegen
        # hinter dem Fund (Tiefe z < 0), nie davor
        side = -1 if i % 2 == 0 else 1
        rank = i // 2
        a0 = 15.0 + (27.0 * rank / max(1, per_side - 1) if per_side > 1 else 0.0)
        sway = math.radians(6) * math.sin(2 * math.pi * (t / 60.0) / 2.4 + i * 1.7) if k >= 4 else 0.0
        ang = side * math.radians(a0) + sway * 0.7
        d = (math.sin(ang), math.cos(ang), (0.5 if GEGENPROBE else -0.08 - 0.04 * (i % 3)))
        ln = math.sqrt(sum(c * c for c in d))
        d = tuple(c / ln for c in d)
        L = (0.95 + 0.12 * (i % 3) + 0.07 * n) * 0.85 * build
        w = (0.07 + 0.008 * n) * fade
        base = (side * (0.10 + 0.03 * rank) * (0.2 if GEGENPROBE else 1), RIM_Z + 0.03, (0.1 if GEGENPROBE else -0.12 - 0.03 * (i % 3)))
        out.append((base, d, L, w, col))
    return out


def steady_sparks(stufe, t):
    """Dauerfunken nach der Enthüllung (Epic 8, Legendary 16, Vampiric 22): steigen aus der Öffnung."""
    n = {3: 8, 4: 16, 5: 22}.get(stufe, 0)
    t0 = ts(stufe) + C_DUR
    if n == 0 or t < t0 + 6:
        return []
    col = tuple(x / 255 for x in TIER_RGB[stufe - 1])
    dark = tuple(0.35 * c for c in col)
    rng = random.Random(1309 + stufe)
    out = []
    for j in range(n):
        r = [rng.random() for _ in range(6)]
        life = 1.1 + 0.5 * r[0]
        age = (((t - t0) / 60.0) * 0.9 + r[1] * life) % life
        f = age / life
        if f > 0.9 and (j % 2):
            continue
        x = (r[3] - 0.5) * 0.7 + (r[4] - 0.5) * 0.25 * f
        if abs(x) < 0.24:
            x = (0.24 + 0.25 * r[4]) * (1 if r[3] > 0.5 else -1)   # Abstand zum Fund (Mittelsäule bleibt frei)
        z = -0.05 - 0.3 * r[5]
        y = RIM_Z + 0.05 + (0.55 + 0.5 * r[0]) * age - 0.15 * age * age
        c = tuple(lerp(1.0, col[i], 0.5) for i in range(3)) if f < 0.4 else (col if f < 0.75 else dark)
        out.append((x, y, z, 0.027 if stufe == 5 else 0.02, c))
    return out


def drops(stufe, t):
    """Blutstropfen unter dem schwebenden Stück (nur Vampiric): (x, y, z, Größe, RGB)."""
    if stufe != 5 or t < total(5) + 8:
        return []
    it = item(stufe, t, False)
    col = tuple(x / 255 for x in TIER_RGB[4])
    out = []
    y_top = it["y"] - 0.12
    for j in range(6):
        ph = (((t - total(5)) / 60.0) * 0.8 + j / 6) % 1.0
        out.append(((j - 2.5) * 0.05, y_top - ph * (y_top - (RIM_Z + 0.02)), 0.02 * (j % 2), 0.014, col))
    return out


def keep_clear(pts, y_min=RIM_Z + 0.08):
    """Funken (x,y,z,Größe,RGB): was in der Mittelsäule vor dem Fund fliegen würde, geht dahinter vorbei."""
    out = []
    for (x, y, z, gr, c) in pts:
        if y > y_min and abs(x) < 0.26 and z > -0.12:
            z = -0.12 - 0.25 * abs(math.sin(x * 40 + y * 7))
        out.append((x, y, z, gr, c))
    return out


def sparks(stufe, t, neu):
    return keep_clear(R2.sparks(stufe, t, neu))


def shards(stufe, t, neu):
    """Scherben des schwarzen Filters: fliegen zur Seite, nach oben und nach hinten, nie vor den Fund."""
    out = []
    for (x, y, z, gr) in R2.shards(stufe, t, neu):
        out.append((x * 1.25, y, -abs(z) * 0.7 - 0.05, gr))
    return out
