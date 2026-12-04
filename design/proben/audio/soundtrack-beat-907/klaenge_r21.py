"""Runde 21 (Issue #907): drei zurueckhaltende synthetische Motivstimmen fuer Stueck 4 (Ersatz der Chor-Stimme).

Alle drei: weicher Einsatz (langer Kosinus-Anstieg), kaum Obertoene, keine Vokalformanten, keine Nachbildung eines
echten Instruments. Jede Funktion bekommt (m, d, v, k) wie die Chor-Stimmen aus bauen_r18 und gibt die Note samt
Ausklang zurueck (render_par legt den Ausklang ringfoermig um die Schleife).
  a  Sinus-Flaeche: drei Sinusstimmen (+-5 Cent), dritter Teilton -19 dB, Anstieg 0,55 s, Ausklang 1,1 s.
  b  Gedaempfte Flaeche: Saegezahn-Teiltoene 1/n, durch einen Tiefpass bei 2 x Grundton (12 dB/Okt.) gedaempft,
     vier Stimmen +-7 Cent, Anstieg 0,30 s, Ausklang 0,8 s, Pegel faellt ueber die Note um 3 dB.
  c  Hauch: Rauschen durch Bandpaesse bei f0 (Guete 14) und 2 x f0 (Guete 12), dazu ein schwacher Sinus (-12 dB),
     Anstieg 0,35 s, Ausklang 0,7 s.
"""
import math
import random
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import bauen_r17  # noqa: E402,F401  (setzt den Suchpfad auf tools/audio)
import musik_klang as K  # noqa: E402
from synth import SR, n_of, svf, white  # noqa: E402

PARAM = {
    "a": dict(att=0.55, rel=1.10),
    "b": dict(att=0.30, rel=0.80),
    "c": dict(att=0.35, rel=0.70),
}
ZIEL_RMS = 0.1


def _sinus(f0, n, ph0, det_cent):
    w = 2.0 * math.pi * f0 * 2.0 ** (det_cent / 1200.0) / SR
    return [math.sin(w * i + ph0) for i in range(n)]


def stimme_a(args):
    m, d, v, k = args
    rng = random.Random(k * 6151 + m * 17 + 1)
    f0 = K.hz(m)
    p = PARAM["a"]
    n = n_of(d + p["rel"])
    env = K.adsr(n, d, p["att"], p["rel"])
    out = [0.0] * n
    for det in (-5.0, 0.0, 5.0):
        ph = rng.uniform(0.0, 6.28)
        g1 = _sinus(f0, n, ph, det)
        g3 = _sinus(3.0 * f0, n, ph * 3.0, det)
        for i in range(n):
            out[i] += g1[i] + 0.112 * g3[i]          # -19 dB
    out = [o * e for o, e in zip(out, env)]
    return _skal(out, d, v)


def _skal(out, d, v):
    """Effektivwert ueber die Haltedauer (ohne Ausklang) auf ZIEL_RMS * v."""
    hal = out[:n_of(d)]
    rms = math.sqrt(sum(s * s for s in hal) / max(1, len(hal)))
    g = ZIEL_RMS * v / (rms or 1.0)
    return [s * g for s in out]


def stimme_b(args):
    m, d, v, k = args
    rng = random.Random(k * 6151 + m * 17 + 2)
    f0 = K.hz(m)
    p = PARAM["b"]
    n = n_of(d + p["rel"])
    env = K.adsr(n, d, p["att"], p["rel"])
    fc = 2.0 * f0
    out = [0.0] * n
    for det in (-7.0, -2.5, 2.5, 7.0):
        ph = rng.uniform(0.0, 6.28)
        fv = f0 * 2.0 ** (det / 1200.0)
        for h in range(1, 21):
            fh = h * fv
            if fh > 8000.0:
                break
            g = (1.0 / h) / math.sqrt(1.0 + (fh / fc) ** 4)    # Tiefpass 2. Ordnung bei 2 x Grundton
            if g < 0.003:
                break
            w = 2.0 * math.pi * fh / SR
            ph_h = ph * h
            for i in range(n):
                out[i] += g * math.sin(w * i + ph_h)
    fall = [1.0 - 0.293 * min(1.0, i / max(1, n_of(d))) for i in range(n)]    # -3 dB bis zum Ende der Haltedauer
    out = [o * e * f for o, e, f in zip(out, env, fall)]
    return _skal(out, d, v)


def stimme_c(args):
    m, d, v, k = args
    rng = random.Random(k * 6151 + m * 17 + 3)
    f0 = K.hz(m)
    p = PARAM["c"]
    n = n_of(d + p["rel"])
    env = K.adsr(n, d, p["att"], p["rel"])
    nz = white(n, rng)
    b1 = svf(nz, f0, 14.0, "bp")
    b2 = svf(nz, 2.0 * f0, 12.0, "bp")
    r1 = math.sqrt(sum(s * s for s in b1) / n) or 1.0
    r2 = math.sqrt(sum(s * s for s in b2) / n) or 1.0
    ton = _sinus(f0, n, rng.uniform(0.0, 6.28), 0.0)
    rt = math.sqrt(sum(s * s for s in ton) / n)
    # Hauch: Bandpaesse auf gleichen Effektivwert (Grundton 1, Oktave 0,5), Sinus -12 dB zum Hauch
    g_t = 10 ** (-12.0 / 20.0) * math.sqrt(1.0 + 0.25) / rt
    out = [b1[i] / r1 + 0.5 * b2[i] / r2 + g_t * ton[i] for i in range(n)]
    out = [o * e for o, e in zip(out, env)]
    return _skal(out, d, v)


FN = {"a": stimme_a, "b": stimme_b, "c": stimme_c}
