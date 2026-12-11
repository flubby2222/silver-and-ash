"""Runde 39 (Issue #907): drei SCHWERE Klaenge fuer das Boss-Kampf-Stueck (Urteil r38: "Braucht definitiv noch was Heavyes"). Alles per Synthese,
Dauerklaenge ueber das ganze Stueck (68 s) statt Einzelschlaege; Tonhoehe folgt dem Akkord-Grundton der Basis (basis31.WURZELN, je Takt).
Kein Stoss, keine Trommel, kein nachgeahmtes Instrument.

Vorlagen (nur gemessen: Pipe in den Speicher, Zahlen unten, nichts kopiert, kein Bild):
  reese   Cymatics - Empire FX 4 - Drone Reese.wav   Grundton 37 Hz und 72 Hz (Oktave), 97 % der Leistung unter 100 Hz, Schwerpunkt 72 Hz,
          Obertoene 110 / 145 Hz erst -22 / -26 dB, Pegel schwankt um etwa 2 dB mit 5 bis 6 Maxima je Sekunde, 6,4 s gehalten.
          Eigener Nachbau: drei gegeneinander verstimmte Saegezaehne plus Sub-Sinus, Tiefpass schwingt langsam, Verzerrung -> deutlich mehr Obertoene
          zwischen 80 und 700 Hz als die Vorlage (damit kleine Lautsprecher etwas hoeren).
  falt    Cymatics - BASS Doom - C.wav               Grundton 33 Hz, 85 % unter 100 Hz, 12 % 100-300 Hz, Anstieg 1,3 s, Abfall 6,3 s.
          Eigener Nachbau: Akkordgeruest Grundton / Oktave / Quinte als Saegezaehne, Wellenformer (Sinus-Faltung), Faltstaerke schwingt langsam.
  pumpe   Cymatics - Astro FX 1 - Sicko Growl.wav    Spitzen 55 / 161 / 272 Hz (44 % in 100-300 Hz), Anstieg 114 ms, -20 dB nach 272 ms.
          Eigener Nachbau: Saegezahn-Tiefton, dessen Tiefpass und Pegel bei jedem Kick einbrechen und in etwa 0,3 s wieder aufgehen (Sidechain).
"""
import math
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent / "runde31"))
sys.path.insert(0, str(HERE.parents[4] / "tools" / "audio"))

import basis31 as BA  # noqa: E402
from synth import SR, lin, n_of, svf  # noqa: E402

TW = 2.0 * math.pi
BAR = 2.0                    # 120 BPM
GESAMT = 68.0


def hz(m):
    return 440.0 * 2.0 ** ((m - 69.0) / 12.0)


def kurve(t_takte, punkte):
    """Linear zwischen (takt, wert)-Punkten, ausserhalb konstant."""
    if t_takte <= punkte[0][0]:
        return punkte[0][1]
    for (a, va), (b, vb) in zip(punkte, punkte[1:]):
        if t_takte <= b:
            return va + (vb - va) * (t_takte - a) / (b - a)
    return punkte[-1][1]


def kurve_liste(n, punkte):
    return [kurve(i / SR / BAR, punkte) for i in range(n)]


def grundton_gleitend(n, offset, gleit_s=0.06):
    """Frequenz-Liste (Hz): Grundton des Takts + offset Halbtoene, mit kurzem Gleiten zwischen den Akkorden."""
    f = [hz(BA.WURZELN[min(int(i / SR / BAR), 10 ** 6) % 16] + offset) for i in range(n)]
    a = 1.0 - math.exp(-1.0 / (gleit_s * SR))
    y = f[0]
    for i in range(n):
        y += a * (f[i] - y)
        f[i] = y
    return f


def saege(f, cents, n):
    """Saegezahn mit Frequenz-Liste f (Hz), um cents verstimmt (Phase aufsummiert)."""
    k = 2.0 ** (cents / 1200.0) / SR
    p = 0.37
    out = [0.0] * n
    for i in range(n):
        p += f[i] * k
        p -= int(p)
        out[i] = 2.0 * p - 1.0
    return out


def sinus(f, n, mult=1.0):
    p = 0.0
    out = [0.0] * n
    for i in range(n):
        p += TW * f[i] * mult / SR
        out[i] = math.sin(p)
    return out


def _fertig(y, hp=38.0):
    y = svf(y, hp, 0.707, "hp")
    p = max(abs(v) for v in y)
    return [v * 0.9 / p for v in y]


# --- 1 Reese ---------------------------------------------------------------------------------------------------------------------------------
def reese(n=None, takt_lfo=4.0):
    """Dunkles, schwebendes Brummen: Saegezahn-Stapel plus Sub, Tiefpass schwingt in 4 s (2 Takten) von 170 auf 850 Hz, Verzerrung."""
    n = n or n_of(GESAMT)
    f0 = grundton_gleitend(n, -12)
    f1 = [2.0 * v for v in f0]
    x = [0.0] * n
    for cents, w in ((-13.0, 0.30), (0.0, 0.30), (13.0, 0.30)):
        s = saege(f0, cents, n)
        x = [a + w * b for a, b in zip(x, s)]
    for cents, w in ((-9.0, 0.20), (9.0, 0.20)):
        s = saege(f1, cents, n)
        x = [a + w * b for a, b in zip(x, s)]
    sub = sinus(f0, n)
    offen = kurve_liste(n, [(0, 0.0), (2, 0.35), (4, 0.6), (8, 0.8), (16, 1.0), (24, 1.0), (32, 0.9)])
    fc = [(150.0 + 330.0 * (0.5 + 0.5 * math.sin(TW * i / SR / takt_lfo - 1.2))) * (0.5 + 0.9 * offen[i]) for i in range(n)]
    y = svf(x, fc, 2.2, "lp")
    y = [math.tanh(1.8 * a) for a in y]
    y = svf(y, 1100.0, 0.707, "lp")
    y = [a + 0.55 * s for a, s in zip(y, sub)]
    y = [math.tanh(1.4 * a) for a in y]
    gain = kurve_liste(n, [(1.9, 0.0), (3.0, 1.0)])
    return _fertig([a * g for a, g in zip(y, gain)])


# --- 2 Faltklang ---------------------------------------------------------------------------------------------------------------------------------
def falt(n=None, seite=1.0):
    """Akkordgeruest (Grundton - Oktave - Quinte) in langen Toenen, Wellenformer: faltet das Saegezahn-Gemisch, Faltstaerke schwingt langsam.
    seite = -1 / +1: Verstimmung der beiden Kanaele gegeneinander (Breite)."""
    n = n or n_of(GESAMT)
    fa = grundton_gleitend(n, -12, 0.08)
    fb = [2.0 * v for v in fa]
    fq = grundton_gleitend(n, -12 + 19, 0.08)           # Quinte ueber der Oktave (Grundton + 19 Halbtoene)
    d = 7.0 * seite
    x = [0.0] * n
    for f, cents, w in ((fa, -d, 0.45), (fa, d, 0.45), (fb, d * 0.8, 0.40), (fq, -d, 0.30)):
        s = saege(f, cents, n)
        x = [a + w * b for a, b in zip(x, s)]
    p = max(abs(v) for v in x)
    x = [v / p for v in x]
    offen = kurve_liste(n, [(0, 0.0), (2, 0.5), (8, 0.8), (16, 1.0), (32, 1.0)])
    y = [0.0] * n
    for i in range(n):
        t = i / SR
        tiefe = (1.2 + 1.6 * (0.5 + 0.5 * math.sin(TW * t / 4.0 + 0.6))) * (0.55 + 0.7 * offen[i])
        y[i] = math.sin(tiefe * 2.2 * x[i] * 1.5707963)
    y = svf(y, 750.0, 0.8, "lp")
    y = [math.tanh(1.2 * a) for a in y]
    sub = sinus(fa, n, 1.0)
    y = [a + 0.55 * s for a, s in zip(y, sub)]
    gain = kurve_liste(n, [(1.9, 0.0), (3.0, 1.0)])
    return _fertig([a * g for a, g in zip(y, gain)])


# --- 3 Pumpe ----------------------------------------------------------------------------------------------------------------------------------
def pump_huellkurve(kicks, n, tief=0.82, tau=0.14):
    """1 = offen, faellt bei jedem Kick (je nach Anschlag) auf 1-tief und kehrt exponentiell zurueck (Tau tau s)."""
    env = [1.0] * n
    lang = int(0.6 * SR)
    for t, _k, g in kicks:
        i0 = int(round(t * SR))
        for j in range(min(n - i0, lang)):
            w = 1.0 - tief * min(1.0, g) * math.exp(-(j / SR) / tau)
            if w < env[i0 + j]:
                env[i0 + j] = w
    return env


def pumpe(kicks, n=None):
    n = n or n_of(GESAMT)
    f0 = grundton_gleitend(n, -12)
    f1 = [2.0 * v for v in f0]
    x = [0.0] * n
    for f, cents, w in ((f0, -8.0, 0.35), (f0, 8.0, 0.35), (f1, 0.0, 0.45)):
        s = saege(f, cents, n)
        x = [a + w * b for a, b in zip(x, s)]
    env = pump_huellkurve(kicks, n)
    offen = kurve_liste(n, [(0, 0.0), (2, 0.6), (8, 0.85), (16, 1.0), (32, 1.0)])
    fc = [80.0 + 800.0 * (e ** 2.0) * (0.45 + 0.7 * o) for e, o in zip(env, offen)]
    y = svf(x, fc, 2.6, "lp")
    y = [math.tanh(2.2 * a) for a in y]
    sub = sinus(f0, n)
    y = [a + 0.5 * s for a, s in zip(y, sub)]
    y = svf(y, 1400.0, 0.707, "lp")
    y = [math.tanh(1.3 * a) * (0.12 + 0.88 * e) for a, e in zip(y, env)]
    gain = kurve_liste(n, [(1.9, 0.0), (3.0, 1.0)])
    return _fertig([a * g for a, g in zip(y, gain)])
