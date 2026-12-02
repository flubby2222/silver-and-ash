"""Runde 42 (Issue #907): Chor-Riser fuer den Uebergang Phase 1 -> Drop -> Phase 2 des Boss-Kampf-Stuecks. Reine Synthese.
Stimmen und Formant-Synthese unveraendert aus klang_r41 (Klangfarbe a, tiefer Maennerchor: Bass auf Grundton und Oktave, zwei Tenoere auf Terz/Quinte,
Saegezahn, Vibrato, Drift, Formant-Bandpaesse, Brustanteil, Hauch). Neu gegenueber Runde 41:
  * Beginn 16 s vor dem Drop (T_RISER 16 s, Drop T_DROP 32 s = Takt 17), davor stumm
  * heller werden: ein Tiefpass oeffnet sich exponentiell von 450 Hz (Beginn) auf 4200 Hz (Drop); der Vokal oeffnet sich von o nach a (halbe Kosinus-
    Periode ueber die 16 s, Maennerformanten); Tonhoehe bleibt (kein Gleiten, keine Sirene), kein Rauschanteil ausser dem 5-%-Hauch der Stimmen
  * Lautstaerke: huellkurve(t) = s^1,8 mit s = (t - 16)/16, monoton, Hoechstwert genau am Drop (Steigung dort am groessten, kein Plateau)
Hauptfunktionen: riser_roh (trocken, mono, ohne Huellkurve) und huellkurve.
"""
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent / "runde41"))
sys.path.insert(0, str(HERE.parents[4] / "tools" / "audio"))

import klang_r41 as K  # noqa: E402
from synth import n_of, svf  # noqa: E402

T_RISER = 16.0
T_DROP = 32.0
FC_START, FC_ENDE = 450.0, 4200.0
POTENZ = 1.8


def huellkurve(t):
    """Amplitude 0 (bei T_RISER) bis 1 (bei T_DROP), monoton steigend, danach 1 (wird nur vor dem Drop benutzt)."""
    if t <= T_RISER:
        return 0.0
    if t >= T_DROP:
        return 1.0
    return ((t - T_RISER) / (T_DROP - T_RISER)) ** POTENZ


def oeffnung_hz(i):
    s = min(1.0, max(0.0, (i / 44100.0 - T_RISER) / (T_DROP - T_RISER)))
    return FC_START * (FC_ENDE / FC_START) ** s


def riser_roh(n=None):
    """Trockener Riser (mono, Spitze 1), Laenge n (Standard bis zum Drop), vor T_RISER exakt 0, noch OHNE Huellkurve und Hall."""
    n = n or n_of(T_DROP)
    alt = (K.T_EIN, K.GRUPPEN, K.vokal_verlauf)
    orig_verlauf = K.vokal_verlauf
    rollen = K.GRUPPEN["a"][0][3]
    try:
        K.T_EIN = T_RISER
        K.GRUPPEN = {"a": [("m", K.FORMANT_M, ("o", "a"), rollen)]}
        K.vokal_verlauf = lambda tab, vokale, nn, i0, periode=16.0: orig_verlauf(tab, vokale, nn, i0, 2.0 * (T_DROP - T_RISER))
        roh = K.chor_roh("a", n)
    finally:
        K.T_EIN, K.GRUPPEN, K.vokal_verlauf = alt
    fc = [oeffnung_hz(i) for i in range(n)]
    y = svf(roh, fc, 0.707, "lp")
    p = max(abs(v) for v in y)
    return [v / p for v in y]
