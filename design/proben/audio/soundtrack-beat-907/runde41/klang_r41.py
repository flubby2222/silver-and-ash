"""Runde 41 (Issue #907): Chor fuer das Boss-Kampf-Stueck, reine Synthese (Formant-Synthese), Tonhoehen aus den Akkorden der Basis (basis31.PLAN).
Aufbau: je Stimme ein Saegezahn (leicht verstimmt, eigenes Vibrato 4,7 bis 5,9 Hz, eigener langsamer Tonhoehen-Drift, eigener Pegel-Drift, Einsatz der
Akkordwechsel je Stimme 0 bis 0,35 s versetzt mit Gleiten); die Stimmen einer Gruppe werden addiert, dann EINMAL durch vier parallele Formant-Bandpaesse
(F1 bis F4 eines Vokals, der ueber 16 s langsam zwischen zwei Vokalen wechselt) und einen Brustanteil (Tiefpass 300 Hz) geschickt. Dazu 5 % Hauchrauschen.
  a  tiefer Maennerchor: Bass auf dem Grundton und eine Oktave hoeher, zwei Tenoere auf Terz/Quinte; Vokal o -> u (Maennerformanten).
  b  gemischter Chor: Maennergruppe (Grundton, Oktave, Terz/Quinte) Vokal o <-> a, Frauengruppe (Quinte/Terz eine Oktave hoeher, Grundton drei Oktaven
     hoeher) Vokal a <-> o mit Frauenformanten; zwei Gruppen = tiefe und hohe Stimmen in Oktaven.
Vorlage (nur gemessen, Pipe in den Speicher, nichts kopiert, kein Bild): Cymatics - Choral Tonal Ambience - D.wav (30,8 s):
  Anstieg 7,7 s, Abfall -20 dB nach 17,9 s, 70 % der Leistung 300-1000 Hz, 15 % ueber 3 kHz, Schwerpunkt 1240 Hz, Spitzen 302 / 591 / 878 Hz (Grundton D,
  zweite und dritte Harmonische fast gleich stark). Nachbau ist bewusst dunkler (Brustanteil, Schwerpunkt tiefer, Formantband F3/F4 schwach) und laenger
  im Hall; Hauptfunktionen: chor_roh (trocken, mono) und huellkurve.
Die Synthese stoesst hier an Grenzen: jede Stimme ist ein Saegezahn mit Zufallsvibrato, kein Text, keine Atemgeraeusche an Phrasengrenzen, keine
Konsonanten; die Streuung der Stimmen (Tonhoehe, Vibrato, Pegel, Wechselzeit) ersetzt das nur zum Teil.
"""
import math
import random
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent / "runde31"))
sys.path.insert(0, str(HERE.parents[4] / "tools" / "audio"))

import basis31 as BA  # noqa: E402
from synth import SR, lp1, n_of, svf  # noqa: E402

TW = 2.0 * math.pi
BAR = 2.0
GESAMT = 68.0
T_EIN = 34.0                # Einsatz des Chors (Mitte des Stuecks, Takt 17)
CHUNK = 16                  # Steuerrate: Tonhoehe wird alle 16 Samples neu gesetzt

# Akkord je Takt (aufsteigend sortierte Toene, Grundton der Basis) -> Stimmen
AKKORDE = []
for nb, ch, root in BA.PLAN:
    for _ in range(nb):
        AKKORDE.append((sorted(ch), root))

# Formanten (Hz) und Gewichte je Vokal; Quelle: uebliche Tabellenwerte fuer gesungene Vokale (Maenner / Frauen), hier nur als Zahlen
FORMANT_M = {"o": (430, 820, 2700, 3400), "u": (330, 720, 2500, 3300), "a": (700, 1100, 2500, 3400)}
FORMANT_F = {"o": (520, 900, 2800, 3600), "a": (850, 1250, 2800, 3600)}
GEWICHT = {"o": (1.0, 0.45, 0.07, 0.03), "u": (1.0, 0.30, 0.05, 0.02), "a": (1.0, 0.60, 0.10, 0.04)}
BANDBREITE = (90.0, 110.0, 170.0, 220.0)

GRUPPEN = {
    # Name: (Formanttabelle, (Vokal 1, Vokal 2), [(Rolle, Stimmenzahl)]), Rolle -> Funktion(Akkord) -> MIDI-Ton
    "a": [("m", FORMANT_M, ("o", "u"), [("grund", 3), ("oktave", 3), ("terz_t", 3), ("quint_t", 3)])],
    "b": [("m", FORMANT_M, ("o", "a"), [("grund", 3), ("oktave", 3), ("quint_t", 3)]),
          ("f", FORMANT_F, ("a", "o"), [("terz_h", 3), ("quint_h", 3), ("grund_h", 2)])],
}


def ton(rolle, akkord):
    ch, root = akkord
    return {"grund": root, "oktave": root + 12, "terz_t": ch[1], "quint_t": ch[2],
            "terz_h": ch[1] + 12, "quint_h": ch[2] + 12, "grund_h": root + 36}[rolle]


def hz(m):
    return 440.0 * 2.0 ** ((m - 69.0) / 12.0)


def stimme(rolle, rng, i0, n):
    """Saegezahn einer Stimme von Sample i0 bis n (Liste der Laenge n, davor 0). Tonhoehe: Ziel je Takt, Gleiten, Vibrato, Drift, Verstimmung."""
    cents0 = rng.uniform(-14.0, 14.0)
    vib_hz = rng.uniform(4.7, 5.9)
    vib_ph = rng.uniform(0, TW)
    vib_tiefe = rng.uniform(14.0, 28.0)
    versatz = rng.uniform(0.0, 0.35)            # Wechselzeit nach der Taktgrenze
    glide = rng.uniform(0.10, 0.22)             # Zeitkonstante des Gleitens (s)
    drift_a = 1.0 - math.exp(-CHUNK / SR / 1.5)
    amp_a = 1.0 - math.exp(-CHUNK / SR / 2.2)
    out = [0.0] * n
    p = rng.random()
    drift = 0.0
    amp_n = 1.0
    t0 = i0 / SR
    m = float(ton(rolle, AKKORDE[int(t0 / BAR) % 16]))
    ga = 1.0 - math.exp(-CHUNK / SR / glide)
    for c in range(i0, n, CHUNK):
        t = c / SR
        bar = int((t - versatz) / BAR)
        ziel = ton(rolle, AKKORDE[bar % 16])
        m += ga * (ziel - m)
        drift += drift_a * (rng.uniform(-12.0, 12.0) - drift)
        amp_n += amp_a * (rng.uniform(0.55, 1.35) - amp_n)
        # Vibrato setzt nach dem Einsatz ein (0,0 bis 2,5 s nach T_EIN wachsend, wirkt natuerlicher als sofortiges Vibrato)
        v = min(1.0, (t - T_EIN + 0.5) / 2.5) if t >= T_EIN - 0.5 else 0.0
        cents = cents0 + drift + vib_tiefe * v * math.sin(TW * vib_hz * t + vib_ph)
        inc = hz(m + cents / 100.0) / SR
        end = min(n, c + CHUNK)
        for i in range(c, end):
            p += inc
            if p >= 1.0:
                p -= 1.0
            out[i] = (2.0 * p - 1.0) * amp_n
    return out


def gruppe_quelle(rolle_liste, seed, i0, n):
    rng = random.Random(seed)
    s = [0.0] * n
    for rolle, anzahl in rolle_liste:
        for _ in range(anzahl):
            v = stimme(rolle, rng, i0, n)
            s = [a + b for a, b in zip(s, v)]
    hauch = random.Random(seed + 1000)
    for i in range(i0, n):
        s[i] += 0.35 * (hauch.random() - 0.5)       # Hauchrauschen (wird mit den Formanten gefaerbt)
    return s


def vokal_verlauf(tab, vokale, n, i0, periode=16.0):
    """Frequenz-Listen (4 Formanten) fuer langsamen Vokalwechsel (Kosinus, ganze Periode), davor konstant."""
    v1, v2 = tab[vokale[0]], tab[vokale[1]]
    out = [[0.0] * n for _ in range(4)]
    for i in range(0, n, CHUNK):
        w = 0.5 - 0.5 * math.cos(TW * max(0.0, (i - i0) / SR) / periode)
        for k in range(4):
            f = v1[k] + (v2[k] - v1[k]) * w
            for j in range(i, min(n, i + CHUNK)):
                out[k][j] = f
    return out


def formanten(src, tab, vokale, i0):
    n = len(src)
    fl = vokal_verlauf(tab, vokale, n, i0)
    g1, g2 = GEWICHT[vokale[0]], GEWICHT[vokale[1]]
    y = [0.0] * n
    s = lp1(src, 3500.0)                             # weicher als roher Saegezahn (ca. -12 dB/Okt, Stimmquelle)
    for k in range(4):
        bp = svf(s, fl[k], fl[k][n // 2] / BANDBREITE[k], "bp")
        w = 0.5 * (g1[k] + g2[k])
        y = [a + w * b for a, b in zip(y, bp)]
    brust = lp1(lp1(src, 300.0), 300.0)              # Grundton-Koerper (Formanten allein schlucken Baesse unter 150 Hz)
    return [a + 0.55 * b for a, b in zip(y, brust)]


def chor_roh(variante, n=None):
    """Trockener Chor (mono, Spitze 1) von T_EIN bis zum Ende (n Samples, davor exakt 0). Noch ohne Anschwellen und Hall."""
    n = n or n_of(GESAMT)
    i0 = n_of(T_EIN)
    summe = [0.0] * n
    for gi, (_nm, tab, vok, rollen) in enumerate(GRUPPEN[variante]):
        quelle = gruppe_quelle(rollen, 41 + 17 * gi + (0 if variante == "a" else 100), i0, n)
        y = formanten(quelle, tab, vok, i0)
        p = max(abs(v) for v in y[i0:])
        w = 1.0 / p if gi == 0 else 0.8 / p          # Frauengruppe etwas leiser als die Maenner
        summe = [a + w * b for a, b in zip(summe, y)]
    summe = svf(summe, 4200.0, 0.707, "lp")
    summe = svf(summe, 55.0, 0.707, "hp")
    summe = pegel_glaetten(summe, i0)
    p = max(abs(v) for v in summe)
    return [v / p for v in summe]


def pegel_glaetten(x, i0, block=2205, tau_s=1.5):
    """Gleicht den Pegel des Chors aus (Leveler): Akkordwechsel und Vokalwechsel ueberlagern sonst das Anschwellen (r41-Lauf 1: Pegel schwankte um 1 dB je Takt).
    Block-RMS (50 ms) wird vorwaerts und rueckwaerts mit Zeitkonstante tau_s geglaettet, der Chor durch diesen Wert geteilt (linear zwischen den Bloecken)."""
    n = len(x)
    nb = (n - i0) // block
    pw = [sum(v * v for v in x[i0 + b * block:i0 + (b + 1) * block]) / block + 1e-12 for b in range(nb)]
    a = 1.0 - math.exp(-block / SR / tau_s)
    f = []
    y = pw[0]
    for v in pw:
        y += a * (v - y)
        f.append(y)
    g = []
    y = pw[-1]
    for v in reversed(pw):
        y += a * (v - y)
        g.append(y)
    g.reverse()
    glatt = [math.sqrt(0.5 * (u + w)) for u, w in zip(f, g)]
    out = list(x)
    for b in range(nb):
        g0 = 1.0 / glatt[b]
        g1 = 1.0 / glatt[b + 1] if b + 1 < nb else g0
        for j in range(block):
            out[i0 + b * block + j] = x[i0 + b * block + j] * (g0 + (g1 - g0) * j / block)
    return out


def anschwellen(t, t_ein=T_EIN, t_voll=52.0):
    """Amplitude 0 bis 1: kubisch (Steigung 0 am Anfang), ab t_voll konstant. Monoton steigend."""
    if t <= t_ein:
        return 0.0
    if t >= t_voll:
        return 1.0
    s = (t - t_ein) / (t_voll - t_ein)
    return s * s * s * (10.0 - 15.0 * s + 6.0 * s * s)   # smootherstep: Steigung 0 an beiden Enden, monoton


def ausklingen(t, t0=58.0, t1=GESAMT):
    """Gemeinsame Ausblendkurve von Chor und Pumpe: Kosinus von t0 bis t1, danach 0."""
    if t <= t0:
        return 1.0
    if t >= t1:
        return 0.0
    return 0.5 + 0.5 * math.cos(math.pi * (t - t0) / (t1 - t0))


def pegel_glaetten_st(l, r, i0, block=2205, tau_s=1.5):
    """Wie pegel_glaetten, fuer das Stereo-Paar nach dem Hall (ein gemeinsamer Gewinn, Stereobild bleibt). Ab i0, davor unveraendert."""
    n = len(l)
    nb = (n - i0) // block
    pw = [sum(a * a + b * b for a, b in zip(l[i0 + j * block:i0 + (j + 1) * block], r[i0 + j * block:i0 + (j + 1) * block])) / (2 * block) + 1e-12 for j in range(nb)]
    a_ = 1.0 - math.exp(-block / SR / tau_s)
    f = []
    y = pw[0]
    for v in pw:
        y += a_ * (v - y)
        f.append(y)
    g = []
    y = pw[-1]
    for v in reversed(pw):
        y += a_ * (v - y)
        g.append(y)
    g.reverse()
    glatt = [math.sqrt(0.5 * (u + w)) for u, w in zip(f, g)]
    ol, orr = list(l), list(r)
    for j in range(nb):
        g0 = 1.0 / glatt[j]
        g1 = 1.0 / glatt[j + 1] if j + 1 < nb else g0
        for q in range(block):
            w = g0 + (g1 - g0) * q / block
            ol[i0 + j * block + q] = l[i0 + j * block + q] * w
            orr[i0 + j * block + q] = r[i0 + j * block + q] * w
    return ol, orr
