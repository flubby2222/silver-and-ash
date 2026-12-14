"""Runde 50 (Issue #907): Kampfstueck auf der unveraenderten Basis musik-katakomben.ogg mit dem Schlagwerk-Satz c der Runde 49 als Rueckgrat.

Aufbau durch Ueberschreiben der Tabellen von klang_r49 (kein Kopieren): die Fassungen heissen hier "a" und "b" und benutzen dieselben Werkzeuge und dieselbe Bau-Kette wie Runde 49.

  a  Satz c, Muster unveraendert (Kick auf den Vierteln, Rim auf 2 und 4, Shaker auf allen Sechzehnteln, alle 4 Takte offener Hat bei Schritt 14).
     EINE Aenderung gegenueber r49-c, die Ursache des Knisterns: Der Shaker bekommt einen weichen Einsatz (Anstieg als halbe Kosinus-Welle statt 3 ms linear) und einen laengeren Auslauf,
     weil die Knister-Messung scharfe Spitzen im Hochton gegen die ruhige Umgebung zaehlt (Spitze / Effektivwert der 40 ms davor und danach). Kein Rauschteppich, keine Messung umgangen.
  b  = a + EINE neue Stimme: "bass" (zwei Tonhoehen derselben Stimme: bass_e Takt 1-24, bass_f Takt 25-32), ein tiefer Anschlag auf dem Grundton des Akkords der Basis (KATA_CHORDS: E, E, E, Fis je 8 Takte),
     je Takt auf Schritt 6 und 14 (Achtel-Nachschlaege vor Zaehlzeit 3 und 1; Schritt 14 entfaellt, wenn dort der offene Hat steht). Gesaegter Ton mit fallendem Tiefpass (Zupf-Charakter), weicher Anstieg, Tau 250 ms. Nichts sonst aendert sich.
"""
import math
import random
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent / "runde49"))
import klang_r49 as K  # noqa: E402
from synth import SR, n_of, svf, white  # noqa: E402

TW = 2.0 * math.pi

# Grundtoene der Basis je 8 Takte (MIDI 40, 40, 40, 42 -> E2, E2, E2, Fis2)
WURZEL_HZ = (82.407, 82.407, 82.407, 92.499)


def shaker_weich(fc=None, q=None, att_ms=None, tau_ms=None, len_ms=None):
    fc, q, att_ms, tau_ms, len_ms = (fc or SHAKER["fc"], q or SHAKER["q"], att_ms or SHAKER["att"], tau_ms or SHAKER["tau"], len_ms or SHAKER["len"])
    n = n_of(len_ms / 1000.0)
    rng = random.Random(4961)
    r = svf(white(n, rng), fc, q, "bp")
    a = max(1, int(att_ms / 1000.0 * SR))
    out = []
    for i in range(n):
        e = (0.5 - 0.5 * math.cos(math.pi * i / a)) if i < a else 1.0
        out.append(r[i] * e * math.exp(-max(0, i - a) / (tau_ms / 1000.0 * SR)))
    return K._ende(K._norm(out), 8.0)


SHAKER = dict(fc=5200.0, q=0.9, att=12.0, tau=35.0, len=200.0)


def bass_ton(hz):
    """Gesaegter Zupfton: zwei leicht verstimmte Saegen durch einen mit der Zeit fallenden Tiefpass (Chamberlin-Filter, 900 -> 220 Hz), Anstieg als halbe Kosinus-Welle ueber 10 ms,
    Tau 250 ms, Laenge 0,80 s (Anlauf 2: bei Tau 140 ms lag die Kreuzkorrelation gegen den Boss-Kick bei 0,303 gegen die Grenze 0,30)."""
    n = n_of(0.80)
    ph1 = ph2 = 0.0
    low = band = 0.0
    res = []
    for i in range(n):
        ph1 = (ph1 + hz / SR) % 1.0
        ph2 = (ph2 + hz * 1.004 / SR) % 1.0
        x = 0.5 * ((2.0 * ph1 - 1.0) + (2.0 * ph2 - 1.0))
        fcut = 220.0 + 680.0 * math.exp(-(i / SR) / 0.060)
        f = 2.0 * math.sin(math.pi * fcut / SR)
        low += f * band
        high = x - low - 1.1 * band
        band += f * high
        e = 0.5 - 0.5 * math.cos(math.pi * min(1.0, i / (0.010 * SR)))
        res.append(low * e * math.exp(-(i / SR) / 0.250))
    return K._ende(K._norm(res), 20.0)


def bass_e():
    return bass_ton(WURZEL_HZ[0])


def bass_f():
    return bass_ton(WURZEL_HZ[3])


_ALT_MUSTER = K.takt_muster


def muster(v, k):
    ev = _ALT_MUSTER("c", k)
    if v == "b":
        nm = "bass_f" if k >= 24 else "bass_e"
        ev = ev + [(6, nm, 0.9)] + ([(14, nm, 0.9)] if k % 4 != 3 else [])
    return ev


class _Namen(dict):
    """Merkt sich die zuletzt abgefragte Fassung (fuer die angepasste Pruefung)."""
    letzte = None

    def __getitem__(self, k):
        _Namen.letzte = k
        return dict.__getitem__(self, k)


def anwenden():
    """Ueberschreibt die Tabellen in klang_r49 (idempotent)."""
    K.shaker_c = shaker_weich
    saetze_c = dict(K.SAETZE["c"])
    saetze_c["shaker"] = (shaker_weich, 1.0, -0.25, 0.45)
    K.SAETZE["a"] = dict(saetze_c)
    K.SAETZE["b"] = dict(saetze_c)
    K.SAETZE["b"]["bass_e"] = (bass_e, 0.8, 0.0, 0.25)
    K.SAETZE["b"]["bass_f"] = (bass_f, 0.8, 0.0, 0.25)
    K.NAMEN = _Namen(a="Treibend, weicher Shaker", b="Treibend plus Bass")
    K.takt_muster = muster
