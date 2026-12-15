"""Runde 51 (Issue #907): drei EXTREME Fassungen des Kampfstuecks auf der unveraenderten Basis musik-katakomben.ogg. Alles per Synthese-Skript.

Urteil zu Runde 50: "Da steckt keine Action drin." Auftrag: drei grob verschiedene Fassungen, jede treibt EINE Achse weit hinaus ("zu viel" ist eine brauchbare Antwort).

  a  Tempo               157,5 BPM (Runde 50: 120; +31 Prozent), 42 Takte zu 1,5238 s, 16 Schritte zu 95,2 ms. Gleiche Klaenge wie Runde 50-a (Kick, Rim, weicher Shaker, offener Hat),
                         Kick kuerzer (sonst verschmieren die Viertel), durchlaufende Sechzehntel im Shaker, zusaetzlicher Kick-Schub auf den Schritten 6 und 14.
                         157,5 BPM, weil 64 s dann genau 42 Takte sind (Schleife schliesst) und jeder 2-s-Herzschlag der Basis auf dem Sechzehntel-Raster landet (5,25 Schlaege = 21 Sechzehntel).
  b  Schlagzeug vorn     120 BPM (Takt 2,0 s wie die Basis), Schlagzeug +3 dB ueber der Basis (Runde 50: -5 dB), doppelte Bassdrum (Galopp 0, 2, 3, 6, 8, 10, 11, 14), harte Snare auf 2 und 4,
                         Fill alle vier Takte (Snare-Wirbel auf 8 bis 15 mit wachsender Staerke, zwei Kicks darunter), alle acht Takte ein laengerer Fill. Geschlossene Hi-Hat auf Achteln.
  c  Bass und Zerre      120 BPM, verzerrter Saegezahn-Bass als tragende Stimme: Riff und Laeufe nach Akkord der Basis (KATA_CHORDS), Verzerrung waechst in drei Stufen, Schlagwerk (Kick, Rim, Hi-Hat, offener Hat
                         aus dem Satz c der Runde 49) steigt in vier Abschnitten zu je 8 Takten dazu. Keine Bass-Einsaetze auf jedem Kick (Regel 30: "wie ne trommel").

Bewusst ueberschrittene Regeln der Audio Bible: Regel 30 (6) "nicht zu viel los" (alle drei), Regel 30 (4)/(5) "ein Satz, hoechstens 4 Klaenge, 2 Taktmuster" aus den Pruefregeln der Runden 49/50 (b: Fills, c: viele Stimmen),
Regel 30 (6) "Fassung nur Basis + Schlagwerk" (c: Bass), Pegelvorgabe Schlagwerk hinter der Basis (b, c).
Alle Einsaetze beginnen mit einer Rampe von mindestens 0,6 ms bei Null.
"""
import math
import random
import sys
from functools import partial
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent / "runde49"))
sys.path.insert(0, str(HERE.parent / "runde50"))
import klang_r49 as K  # noqa: E402
import klang_r50 as K50  # noqa: E402
from synth import SR, n_of, svf, white  # noqa: E402

TW = 2.0 * math.pi

# Tempo, Takte, Pegel des Schlagwerks gegen die Basis (dB, Lautheit)
VAR = {
    "a": dict(bpm=157.5, bars=42, rel=-5.0, name="Tempo"),
    "b": dict(bpm=120.0, bars=32, rel=3.0, name="Schlagzeug vorn"),
    "c": dict(bpm=120.0, bars=32, rel=3.0, name="Bass und Zerre"),
}


# --- Klaenge -------------------------------------------------------------------------------------------------------------------------------------------
def kick_a():
    """Kick fuer Fassung a: wie kick_c der Runde 49 (fallender Sinus), aber Tau 85 ms statt 150 ms und Laenge 0,30 s: Viertel bei 157,5 BPM sind 0,38 s."""
    out = K._sinus_fall(n_of(0.30), 108.0, 30.0, 0.008, 0.085, 2.0, 1.8)
    return K._ende(K._norm(svf(out, 30.0, 0.707, "hp")), 12.0)


def kick_hart():
    """Harte Kick (b): Sinus faellt von 190 auf 56 Hz (Tau 12 ms), Tau 70 ms, Saettigung 3,0, Beater-Klick (Rauschband 3,2 kHz, 6 ms, weich eingeblendet)."""
    out = K._sinus_fall(n_of(0.26), 56.0, 134.0, 0.012, 0.070, 1.0, 3.0)
    rng = random.Random(5101)
    cn = n_of(0.010)
    ck = svf(white(cn, rng), 3200.0, 1.0, "bp")
    for i in range(cn):
        out[i] += 0.22 * ck[i] * K._anst(i, 1.0) * math.exp(-i / (0.004 * SR))
    return K._ende(K._norm(svf(out, 35.0, 0.707, "hp")), 12.0)


def snare_hart():
    """Harte Snare (b): zwei Sinus-Koerper (196 und 330 Hz, kurzer Tonhoehenfall), Rauschband 2,4 kHz unter 8 kHz Tiefpass, Tau 85 ms, Saettigung 2,6, Anstieg 1,2 ms."""
    n = n_of(0.32)
    rng = random.Random(5111)
    r = svf(svf(white(n, rng), 2400.0, 0.55, "bp"), 8000.0, 0.707, "lp")
    out = []
    p1 = p2 = 0.0
    for i in range(n):
        t = i / SR
        p1 += TW * 196.0 * (1.0 + 0.45 * math.exp(-t / 0.018)) / SR
        p2 += TW * 330.0 * (1.0 + 0.30 * math.exp(-t / 0.012)) / SR
        s = 0.55 * math.sin(p1) * math.exp(-t / 0.050) + 0.30 * math.sin(p2) * math.exp(-t / 0.030) + 1.5 * r[i] * math.exp(-t / 0.085)
        out.append(math.tanh(2.6 * s * K._anst(i, 1.2)))
    return K._ende(K._norm(out), 15.0)


def hat_zu():
    """Geschlossene Hi-Hat (b, c): Band um 6,2 kHz, Tau 22 ms, 2 ms weicher Anstieg."""
    n = n_of(0.12)
    rng = random.Random(5121)
    r = svf(svf(white(n, rng), 6200.0, 0.8, "bp"), 9500.0, 0.707, "lp")
    return K._ende(K._norm([r[i] * K._anst(i, 2.0) * math.exp(-i / (0.022 * SR)) for i in range(n)]), 8.0)


def _saegetabelle(hz, grenze=3200.0, n=2048):
    """Eine Periode Saegezahn, nur Teiltoene unter der Grenze (kein Aliasing)."""
    k_max = max(1, int(grenze / hz))
    tab = [0.0] * n
    for k in range(1, k_max + 1):
        w = 1.0 / k
        for i in range(n):
            tab[i] += w * math.sin(TW * k * i / n)
    pk = max(abs(v) for v in tab)
    return [v / pk for v in tab]


def bass_ton(midi, lang, stufe):
    """Verzerrter Bass (c). Zwei leicht verstimmte Saegen (Tabelle, Teiltoene unter 3,2 kHz), Saettigung tanh mit Vorspannung (gerade Obertoene), Stufe 0/1/2 = Vorverstaerkung 2,5/5/10,
    danach Tiefpass 3,6 kHz (Lautsprecher-Gehaeuse), dazu ein reiner Sinus-Unterton (die Zerre hoehlt die Tiefe aus), Anstieg 5 ms als halbe Kosinus-Welle, Ausklingen Tau 0,10 s (kurz) / 0,32 s (lang)."""
    hz = 440.0 * 2.0 ** ((midi - 69) / 12.0)
    dauer = 0.42 if lang else 0.115
    tau = 0.32 if lang else 0.100
    n = n_of(dauer + 0.03)
    tab = _saegetabelle(hz)
    nt = len(tab)
    g = (2.5, 5.0, 10.0)[stufe]
    p1 = 0.0
    p2 = 0.37
    rohr = []
    for i in range(n):
        p1 = (p1 + hz / SR) % 1.0
        p2 = (p2 + hz * 1.006 / SR) % 1.0
        x = 0.55 * tab[int(p1 * nt) % nt] + 0.45 * tab[int(p2 * nt) % nt]
        t = i / SR
        e = (0.5 - 0.5 * math.cos(math.pi * min(1.0, i / (0.005 * SR)))) * math.exp(-t / tau)
        pre = x * (0.55 + 0.45 * e)
        y = math.tanh(g * pre + 0.35) - math.tanh(0.35)
        rohr.append(y * e)
    y = svf(svf(rohr, 3600.0, 0.9, "lp"), 70.0, 0.707, "hp")
    out = []
    for i in range(n):
        t = i / SR
        e = (0.5 - 0.5 * math.cos(math.pi * min(1.0, i / (0.005 * SR)))) * math.exp(-t / tau)
        out.append(y[i] + 0.55 * math.sin(TW * hz * t) * e)
    return K._ende(K._norm(out, 0.9), 22.0)


def bass_name(midi, lang, stufe):
    return "bass_%d_%s_%d" % (midi, "l" if lang else "k", stufe)


# --- Muster --------------------------------------------------------------------------------------------------------------------------------------------
def muster_a(k):
    ev = [(s, "kick", 1.0) for s in (0, 4, 8, 12)] + [(6, "kick", 0.7), (14, "kick", 0.7)]
    ev += [(4, "rim", 0.9), (12, "rim", 0.9)]
    for s in range(16):
        if s == 14 and k % 4 == 3:
            ev.append((14, "open", 1.0))
        else:
            ev.append((s, "shaker", 1.0 if s % 4 == 2 else (0.55 if s % 2 == 0 else 0.35)))
    return ev


def muster_b(k):
    ev = []
    fuell = k % 4 == 3
    gross = k % 8 == 7
    for s in (0, 2, 3, 6, 8, 10, 11, 14):
        if fuell and s >= 8:
            continue
        ev.append((s, "kick", 1.0 if s in (0, 8) else (0.8 if s in (2, 6, 10, 14) else 0.65)))
    ev.append((4, "snare", 1.0))
    if not fuell:
        ev.append((12, "snare", 1.0))
    else:
        start = 4 if gross else 8
        n = 16 - start
        for j, s in enumerate(range(start, 16)):
            ev.append((s, "snare", 0.45 + 0.55 * (j + 1) / n))
        for s in ((8, 10, 12, 14) if gross else (8, 12)):
            ev.append((s, "kick", 0.9))
    for s in range(0, 16, 2):
        ev.append((s, "hat", 0.8 if s % 4 == 0 else 0.5))
    return ev


ABSCHNITT = 8  # Takte je Abschnitt (16 s, wie die Akkorde der Basis)
SKALEN = {  # je Abschnitt aufsteigend: Grundton, kleine Terz/Quarte..., siehe KATA_CHORDS (E, C/E, Am/E, Bm/Fis)
    0: (40, 43, 45, 47, 50, 52),
    1: (40, 43, 45, 48, 50, 52),
    2: (40, 43, 45, 48, 50, 52),
    3: (42, 45, 47, 50, 52, 54),
}


def _bass_ev(k):
    """Bass je Takt k: (Schritt, Name, Staerke). Stufe der Zerre und Dichte steigen mit dem Abschnitt (0 bis 3)."""
    ab = (k // ABSCHNITT) % 4
    sk = SKALEN[ab]
    r, t3, q, f5, s7, ok = sk
    stufe = (0, 1, 1, 2)[ab]
    ev = []

    def n(s, midi, lang=False, g=1.0, st=None):
        ev.append((s, bass_name(midi, lang, stufe if st is None else st), g))

    if ab == 0:  # Pedal auf Achteln, Takt 4 mit kleinem Lauf
        for s in range(0, 12 if k % 4 == 3 else 16, 2):
            n(s, r, False, 0.85 if s % 4 else 1.0)
        if k % 4 == 3:
            for s, m in zip((12, 13, 14, 15), (r, t3, q, f5)):
                n(s, m, False, 0.9)
        return ev
    if ab == 1:  # Riff: Grundton hart auf 0, 1, 2, dann Terz, Quinte, lang auf 12
        for s in (0, 1, 2, 4, 6, 7, 8):
            n(s, r, False, 1.0 if s in (0, 8) else 0.8)
        n(3, t3, False, 0.9)
        n(10, q, False, 0.95)
        n(12, t3 if k % 2 else r, True, 1.0)
        if k % 2:
            for s, m in zip((14, 15), (f5, s7)):
                n(s, m, False, 0.95)
        return ev
    if ab == 2:  # Sechzehntel-Pedal mit Akzenten und Lauf am Taktende
        for s in range(16):
            if (s >= 12 and k % 2) or (s >= 8 and k % 4 == 3):
                continue
            akz = s in (0, 6, 10)
            n(s, r if not akz or s == 0 else (t3 if s == 6 else q), False, 1.0 if akz else 0.62)
        if k % 2:
            lauf = (r, t3, q, f5, s7, ok, s7, f5) if k % 4 == 3 else (r, t3, q, f5)
            if len(lauf) == 8:
                for s, m in zip(range(8, 16), lauf):
                    n(s, m, False, 0.85 + 0.015 * (s - 8))
            else:
                for s, m in zip(range(12, 16), lauf):
                    n(s, m, False, 0.9)
        return ev
    # ab == 3: dichtester Teil: Sechzehntel-Pedal, Riff-Akzente eine Oktave hoeher, Lauf ueber die ganze zweite Haelfte
    for s in range(8):
        akz = s in (0, 3, 6)
        n(s, ok if akz and s else r, False, 1.0 if akz else 0.62)
    if k % 2 == 0:
        for s, m in zip(range(8, 16), (r, r, t3, t3, q, q, f5, s7)):
            n(s, m, False, 0.92)
    else:
        lauf = (r, t3, q, f5, s7, ok, ok, s7)
        for s, m in zip(range(8, 16), lauf):
            n(s, m, False, 0.85 + 0.02 * (s - 8))
    return ev


def muster_c(k):
    ab = (k // ABSCHNITT) % 4
    ev = [(s, "kick", 1.0) for s in (0, 4, 8, 12)]
    if ab >= 1:
        ev += [(4, "rim", 0.9), (12, "rim", 0.9)]
    if ab >= 2:
        ev += [(s, "hat", 0.8 if s % 4 == 0 else 0.5) for s in range(0, 16, 2)]
        if k % 4 == 3:
            ev.append((14, "open", 1.0))
    if ab == 3:
        ev += [(s, "kick", 0.7) for s in (2, 6, 10, 14)]
    return ev + _bass_ev(k)


def _bass_namen(v):
    """Alle Bass-Klaenge, die Muster c benutzt (Name -> (midi, lang, stufe))."""
    res = {}
    for k in range(VAR[v]["bars"]):
        for _s, nm, _g in _bass_ev(k):
            _b, midi, l, st = nm.split("_")
            res[nm] = (int(midi), l == "l", int(st))
    return res


def saetze(v):
    sa = {
        "a": dict(kick=(kick_a, 1.0, 0.0, 0.20), shaker=(K50.shaker_weich, 1.0, -0.25, 0.45), rim=(K.rim_c, 0.9, 0.3, 0.70), open=(K.open_c, 0.8, 0.2, 0.55)),
        "b": dict(kick=(kick_hart, 1.0, 0.0, 0.18), snare=(snare_hart, 1.0, 0.0, 0.75), hat=(hat_zu, 0.45, 0.25, 0.45)),
        "c": dict(kick=(K.kick_c, 1.0, 0.0, 0.20), rim=(K.rim_c, 0.9, 0.3, 0.70), hat=(hat_zu, 0.45, -0.2, 0.45), open=(K.open_c, 0.8, 0.2, 0.55)),
    }[v]
    if v == "c":
        for nm, (midi, lang, st) in _bass_namen("c").items():
            sa[nm] = (partial(bass_ton, midi, lang, st), 1.0, 0.0, 0.12)
    return sa


class _Namen(dict):
    letzte = None

    def __getitem__(self, k):
        _Namen.letzte = k
        return dict.__getitem__(self, k)


def anwenden(v):
    """Setzt die Tabellen und das Raster in klang_r49 fuer Fassung v (idempotent; jede Arbeitsfunktion ruft es selbst auf, weil Windows-Prozesse neu starten)."""
    p = VAR[v]
    K.BAR = 240.0 / p["bpm"]
    K.STEP = K.BAR / 16.0
    K.BARS = p["bars"]
    K.SAETZE.clear()
    K.SAETZE[v] = saetze(v)
    K.NAMEN = _Namen({v: p["name"]})
    mu = {"a": muster_a, "b": muster_b, "c": muster_c}[v]

    def takt_muster(vv, k):
        return mu(k)

    def ereignisse(vv, bars=None):
        bars = bars or K.BARS
        return [(round(k * K.BAR + s * K.STEP, 6), nm, g) for k in range(bars) for s, nm, g in takt_muster(vv, k)]

    K.takt_muster = takt_muster
    K.ereignisse = ereignisse
    return p
