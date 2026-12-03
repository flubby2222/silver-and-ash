"""Runde 45 (Issue #907): neue, eigene Klaenge fuer das Kampfstueck auf der Basis musik-katakomben.ogg. Reine Synthese, nur Standardbibliothek.
Nichts davon stammt aus boss-r43 oder kampf-r44 (anderer Aufbau, andere Parameter, eigener Code).

Ansatz a ("Herzjagd"): Herzschlag-Doppelschlag (lub-dub) als Schlagwerk, Dampfstoss statt Hi-Hat, Akkord-Stoesse aus Pulswellen (3+3+2).
  herzschlag(lub/dub)  Sinus mit schnellem Tonfall und sanfter Saettigung, dazu kurzer, tiefpassgefilterter Rauschstoss
  dampf                Rauschen, Hochpass 2,5 kHz, Tiefpass faellt 9 kHz -> 3,5 kHz, Anstieg 18 ms (Atem, kein Hi-Hat-Tick)
  stoss(akkord)        drei Pulswellen je Ton (Breite 0,38, +-7 Cent), Sinus eine Oktave tiefer, Tiefpass faellt 3,4 kHz -> 0,5 kHz
Ansatz b ("Sog"): rueckwaerts anschwellender Sub-Puls, Holzklick-aehnlicher Rauschklick, getorter Saegezahn-Akkord mit Filterfahrt.
  saugpuls             Sinus 46 Hz, Hullkurve schwillt (Potenz 2,2) in 0,22 s an und endet im Schlag
  klick(hoch/tief)     Rauschstoss durch Bandpass (2,6 kHz bzw. 1,5 kHz) plus kurzer Sinus
  gatepad(akkord)      je Ton drei Saegezaehne (-9/0/+9 Cent), Tiefpass mit Filterfahrt, Gate nach Triolen-Muster
Vorlagen (nur gemessen, Fremdsamples NICHT verwendet): Cymatics Dubstep Toolkit Kick 3 - E / Kick 8 - A, Open Hihat 2; Cymatics Eternity Percussion 3, 7, 11 (Zahlen in messwerte.md).
"""
import array
import math
import random
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parents[4] / "tools" / "audio"))
from synth import SR, lin, n_of  # noqa: E402

TWO_PI = 2.0 * math.pi
N_TAB = 2048


def _mid(m):
    return 440.0 * 2.0 ** ((m - 69) / 12.0)


# --- Wellentabellen (bandbegrenzt, additiv) -----------------------------------------------------------------------------------------------------------
_TABS = {}


def tabelle(art, midi, breite=0.38):
    """Eine Periode (N_TAB+1 Punkte) nach Art 'saw' oder 'puls' mit allen Obertoenen unter 0,45 * SR, je MIDI-Note gecacht."""
    key = (art, midi, breite)
    if key in _TABS:
        return _TABS[key]
    f = _mid(midi)
    nh = max(1, min(int(0.45 * SR / f), 400))
    t = [0.0] * (N_TAB + 1)
    for h in range(1, nh + 1):
        a = 1.0 / h if art == "saw" else math.sin(math.pi * h * breite) / h
        w = TWO_PI * h / N_TAB
        # sin-Reihe fuer Saege; Puls: Kosinusreihe um die Mitte (vereinfacht ueber sin mit Phasenversatz)
        if art == "saw":
            for i in range(N_TAB):
                t[i] += a * math.sin(w * i)
        else:
            for i in range(N_TAB):
                t[i] += a * math.cos(w * (i - breite * N_TAB / 2.0))
    t[N_TAB] = t[0]
    pk = max(abs(v) for v in t)
    t = [v / pk for v in t]
    _TABS[key] = t
    return t


def osc_add(acc, tab, f, i0, n, gain, ph0=0.0):
    """Addiert n Samples einer Tabellen-Schwingung der Frequenz f in acc ab Index i0 (Phase ph0 in Perioden)."""
    inc = f * N_TAB / SR
    ph = (ph0 % 1.0) * N_TAB
    top = N_TAB
    for i in range(i0, i0 + n):
        k = int(ph)
        fr = ph - k
        a = tab[k]
        acc[i] += gain * (a + (tab[k + 1] - a) * fr)
        ph += inc
        if ph >= top:
            ph -= top


def svf_blk(x, fcs, q=1.0, blk=32, mode="lp"):
    """Zustandsvariablenfilter (Chamberlin) mit je Block von blk Samples wechselnder Grenzfrequenz fcs[k] (Hz). Grenzfrequenz bis 0,16 * SR."""
    n = len(x)
    out = [0.0] * n
    low = band = 0.0
    damp = 1.0 / q
    lim = 0.16 * SR
    for k, fc in enumerate(fcs):
        f = 2.0 * math.sin(math.pi * (fc if fc < lim else lim) / SR)
        i0 = k * blk
        i1 = min(i0 + blk, n)
        if i0 >= n:
            break
        if mode == "lp":
            for i in range(i0, i1):
                low += f * band
                hi = x[i] - low - damp * band
                band += f * hi
                out[i] = low
        else:
            for i in range(i0, i1):
                low += f * band
                hi = x[i] - low - damp * band
                band += f * hi
                out[i] = band
    return out


def lp1_var(x, fcs, blk=32):
    """Einpoliger Tiefpass mit blockweise wechselnder Grenzfrequenz."""
    y = 0.0
    out = [0.0] * len(x)
    for k, fc in enumerate(fcs):
        a = 1.0 - math.exp(-TWO_PI * fc / SR)
        for i in range(k * blk, min((k + 1) * blk, len(x))):
            y += a * (x[i] - y)
            out[i] = y
    return out


def hp1(x, fc):
    a = math.exp(-TWO_PI * fc / SR)
    y = px = 0.0
    out = [0.0] * len(x)
    for i, v in enumerate(x):
        y = a * (y + v - px)
        px = v
        out[i] = y
    return out


def lp1(x, fc):
    a = 1.0 - math.exp(-TWO_PI * fc / SR)
    y = 0.0
    out = [0.0] * len(x)
    for i, v in enumerate(x):
        y += a * (v - y)
        out[i] = y
    return out


def weiss(n, seed):
    r = random.Random(seed)
    return [r.uniform(-1.0, 1.0) for _ in range(n)]


def fade(x, ms_out=8.0, ms_in=0.0):
    n = len(x)
    fo = max(1, int(SR * ms_out / 1000.0))
    for j in range(min(fo, n)):
        x[n - 1 - j] *= 0.5 - 0.5 * math.cos(math.pi * j / fo)
    if ms_in > 0:
        fi = max(1, int(SR * ms_in / 1000.0))
        for i in range(min(fi, n)):
            x[i] *= 0.5 - 0.5 * math.cos(math.pi * i / fi)
    return x


def spitze_auf(x, pk):
    m = max(abs(v) for v in x) or 1.0
    g = pk / m
    return [v * g for v in x]


# --- Ansatz a -----------------------------------------------------------------------------------------------------------------------------------------

def _sinus_schlag(f0, f1, tau_f, tau_a, dauer, sat=1.7, att=0.003):
    n = n_of(dauer)
    ph = 0.0
    out = [0.0] * n
    ts = math.tanh(sat)
    for i in range(n):
        t = i / SR
        f = f1 + (f0 - f1) * math.exp(-t / tau_f)
        ph += TWO_PI * f / SR
        a = (1.0 - math.exp(-t / att)) * math.exp(-t / tau_a)
        out[i] = math.tanh(sat * math.sin(ph) * a) / ts
    return out


def herzschlag(teil="lub", seed=11):
    """Ein Herzschlag-Teil: lub (voller) oder dub (kleiner); Mitte 130-190 Hz mit Rauschstoss, bewusst hoeher und kuerzer als der tiefe Sinus-Kick des Boss-Stuecks. Rueckgabe mono, Spitze ca. 1."""
    if teil == "lub":
        s = _sinus_schlag(190.0, 128.0, 0.015, 0.040, 0.24, sat=2.4)
        rl, rg = 600.0, 0.80
    else:
        s = _sinus_schlag(200.0, 148.0, 0.012, 0.028, 0.17, sat=2.4)
        rl, rg = 800.0, 0.90
    # Rauschstoss (Dumpfheit des Aufpralls): Tiefpass, sehr kurz
    n = len(s)
    r = lp1(weiss(n, seed), rl)
    for i in range(n):
        t = i / SR
        r[i] *= rg * 7.0 * (1.0 - math.exp(-t / 0.0015)) * math.exp(-t / 0.014)
    y = [a + b for a, b in zip(s, r)]
    y = spitze_auf(y, 1.0)
    return fade(y, 12.0)


def dampf(seed=21, dauer=0.26):
    """Atem-/Dampfstoss: Rauschen, Hochpass, Tiefpass faellt von 9 kHz auf 3,5 kHz; Anstieg 18 ms, Abfall tau 55 ms."""
    n = n_of(dauer)
    w = hp1(hp1(weiss(n, seed), 2500.0), 2500.0)
    nb = n // 32 + 1
    fcs = [3500.0 + 5500.0 * math.exp(-(k * 32 / SR) / 0.06) for k in range(nb)]
    w = lp1_var(lp1_var(w, fcs), fcs)
    out = [0.0] * n
    for i in range(n):
        t = i / SR
        out[i] = w[i] * (1.0 - math.exp(-t / 0.018)) * math.exp(-t / 0.055)
    return fade(spitze_auf(out, 1.0), 20.0)


def _midi_oktave(pc, lo, hi):
    m = lo + ((pc - lo) % 12)
    while m > hi:
        m -= 12
    return m


def stoss_noten(pcs, top_pc):
    """Dreiklang als Stoss: zwei Toene im Bereich 55-66, Oberstimme (top_pc) im Bereich 67-79; pcs = Tonklassen des Akkords."""
    rest = [pc for pc in pcs if pc != top_pc]
    unten = sorted(_midi_oktave(pc, 55, 66) for pc in rest)
    oben = _midi_oktave(top_pc, 67, 79)
    return unten + [oben]


def stoss(noten, dauer=0.62, seed=31):
    """Akkord-Stoss aus Pulswellen; noten = MIDI-Liste. Rueckgabe mono, Spitze 1."""
    n = n_of(dauer)
    acc = [0.0] * n
    for m in noten:
        f = _mid(m)
        tb = tabelle("puls", m, 0.38)
        for cents, ph0 in ((-7, 0.0), (7, 0.37)):
            osc_add(acc, tb, f * 2.0 ** (cents / 1200.0), 0, n, 0.33, ph0)
    for m in noten:        # Sinus eine Oktave tiefer fuer Koerper
        f = _mid(m) / 2.0
        ph = 0.0
        for i in range(n):
            acc[i] += 0.14 * math.sin(ph)
            ph += TWO_PI * f / SR
    nb = n // 32 + 1
    fcs = [500.0 + 2900.0 * math.exp(-(k * 32 / SR) / 0.075) for k in range(nb)]
    y = svf_blk(acc, fcs, q=1.5)
    out = [0.0] * n
    for i in range(n):
        t = i / SR
        out[i] = y[i] * (1.0 - math.exp(-t / 0.002)) * math.exp(-t / 0.15)
    out = hp1(out, 90.0)
    return fade(spitze_auf(out, 1.0), 25.0)


# --- Ansatz b -----------------------------------------------------------------------------------------------------------------------------------------
VORLAUF_SAUG = 0.22


def saugpuls(seed=41):
    """Sinus 46 Hz mit anschwellender Huellkurve (t/0.22)^2.2, der Schlag liegt bei VORLAUF_SAUG; danach kurzer Einschlag 58 Hz und Rauschpunkt."""
    nv = n_of(VORLAUF_SAUG)
    nn = n_of(0.30)
    out = [0.0] * (nv + nn)
    ph = 0.0
    ts = math.tanh(1.4)
    for i in range(nv):
        a = (i / nv) ** 2.2
        a *= min(1.0, (nv - 1 - i) / n_of(0.006))      # Anschwellen endet in 6 ms ohne Sprung, danach setzt der Einschlag ein
        f = 46.0 + 8.0 * a
        ph += TWO_PI * f / SR
        out[i] = math.tanh(1.4 * math.sin(ph) * a) / ts
    for i in range(nn):
        t = i / SR
        a = (1.0 - math.exp(-t / 0.002)) * math.exp(-t / 0.075)
        ph += TWO_PI * 58.0 / SR
        out[nv + i] = 0.55 * math.sin(ph) * a
    r = lp1(weiss(nn, seed), 260.0)
    for i in range(nn):
        t = i / SR
        out[nv + i] += 2.4 * r[i] * (1.0 - math.exp(-t / 0.001)) * math.exp(-t / 0.012)
    return fade(spitze_auf(out, 1.0), 14.0)


def klick(art="hoch", seed=51):
    """Rauschklick durch Bandpass (hoch 2,6 kHz, tief 1,5 kHz) plus kurzer Sinus; 70 ms."""
    n = n_of(0.07)
    fc = 2600.0 if art == "hoch" else 1500.0
    w = weiss(n, seed + (0 if art == "hoch" else 1))
    y = svf_blk(w, [fc] * (n // 32 + 1), q=4.0, mode="bp")
    ph = 0.0
    out = [0.0] * n
    for i in range(n):
        t = i / SR
        ph += TWO_PI * (fc * 0.47) / SR
        out[i] = y[i] * 2.2 * (1.0 - math.exp(-t / 0.0006)) * math.exp(-t / 0.011) + 0.5 * math.sin(ph) * math.exp(-t / 0.014) * (1.0 - math.exp(-t / 0.0006))
    return fade(spitze_auf(out, 1.0), 12.0)


def gatepad_roh(noten, laenge, ph_versatz=0.0):
    """Summe der Saegezahn-Stimmen (je Ton drei, -9/0/+9 Cent) ueber laenge Samples; ph_versatz verschiebt die Phasen (zweiter Kanal)."""
    acc = [0.0] * laenge
    for j, m in enumerate(noten):
        f = _mid(m)
        tb = tabelle("saw", m, 0.5)
        for c, (cents, ph0) in enumerate(((-9, 0.0), (0, 0.31), (9, 0.63))):
            osc_add(acc, tb, f * 2.0 ** (cents / 1200.0), 0, laenge, 0.16, ph0 + ph_versatz + 0.11 * j)
    return acc
