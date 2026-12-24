#!/usr/bin/env python3
"""Hoerprobe #1540: Mehrfach-Kill und Handwechsel-Treffer. Reine Synthese, nur Standardbibliothek, feste Seeds.

    python design/proben/audio/combo-1540/bauen.py

Schreibt neben das Skript (mono, 44 100 Hz, 16 Bit):
  mehrfach-a.wav            Gruftchor: Sargschlag und Maennerchor "o" -> "a" in e-Moll
  mehrfach-b.wav            Totenglocke: ein tiefer Glockenschlag mit Moll-Terz
  handwechsel-a-1..3.wav    Stahlkreuz: zwei Klingen schleifen kurz ueber Kreuz (drei Streuungen)
  handwechsel-b-1..3.wav    Knochenstoss: tiefer Nachschlag mit trockenem Knacken (drei Streuungen)
und wav.sha256. Gepegelt wird auf das lauteste 100-ms-Fenster (ZIEL), gegen die Werte des Bestands:
Klingentreffer -20 bis -21, Levelaufstieg -18,5, Ghul-Tod -14,8, Pistolenschuss -12,5 dBFS.
"""
import hashlib
import math
import random
import sys
import wave
from array import array
from pathlib import Path

HERE = Path(__file__).resolve().parent
SR, TAU = 44100, 2 * math.pi

# Lautestes 100-ms-Fenster in dBFS.
ZIEL = {"mehrfach": -14.0, "handwechsel": -19.0}


# --- Bausteine ---------------------------------------------------------------

def n_(sekunden):
    return int(round(sekunden * SR))


def biquad(x, art, f, q=0.7071):
    """RBJ-Biquad: art = 'lp', 'hp' oder 'bp' (Spitze 0 dB)."""
    w0 = TAU * f / SR
    al, c = math.sin(w0) / (2 * q), math.cos(w0)
    if art == "lp":
        b0, b1, b2 = (1 - c) / 2, 1 - c, (1 - c) / 2
    elif art == "hp":
        b0, b1, b2 = (1 + c) / 2, -(1 + c), (1 + c) / 2
    else:
        b0, b1, b2 = al, 0.0, -al
    a0, a1, a2 = 1 + al, -2 * c, 1 - al
    b0, b1, b2, a1, a2 = b0 / a0, b1 / a0, b2 / a0, a1 / a0, a2 / a0
    y, x1, x2, y1, y2 = [0.0] * len(x), 0.0, 0.0, 0.0, 0.0
    for i, v in enumerate(x):
        o = b0 * v + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2
        x2, x1, y2, y1 = x1, v, y1, o
        y[i] = o
    return y


def rauschen(n, rng):
    return [rng.uniform(-1, 1) for _ in range(n)]


def anstieg(i, sekunden):
    """Kosinus-Einblendung."""
    n = n_(sekunden)
    return 1.0 if i >= n else 0.5 - 0.5 * math.cos(math.pi * i / n)


def lege(ziel, x, ab=0.0, g=1.0):
    k = n_(ab)
    for i, v in enumerate(x):
        if i + k < len(ziel):
            ziel[i + k] += g * v


def hall(x, anteil, nachhall, daempfung=0.45):
    """Kleiner Steinraum: vier Kammfilter mit Tiefpass in der Rueckfuehrung, zwei Allpaesse."""
    summe = [0.0] * len(x)
    send = biquad(x, "hp", 150.0)
    for ms in (29.7, 37.1, 41.1, 43.7):
        d = n_(ms / 1000)
        g = 10 ** (-3 * (ms / 1000) / nachhall)
        puffer, tp = [0.0] * d, 0.0
        for i, v in enumerate(send):
            aus = puffer[i % d]
            tp = aus * (1 - daempfung) + tp * daempfung
            puffer[i % d] = v + g * tp
            summe[i] += aus * 0.25
    for ms in (5.0, 1.7):
        d, puffer = n_(ms / 1000), None
        puffer = [0.0] * d
        for i, v in enumerate(summe):
            alt = puffer[i % d]
            puffer[i % d] = v + 0.6 * alt
            summe[i] = alt - 0.6 * v
    return [a + anteil * b for a, b in zip(x, summe)]


def auslauf(x, sekunden):
    """Weiches Ende: Kosinus auf null ueber die letzten Sekunden (Regel 7)."""
    n = n_(sekunden)
    for k in range(n):
        x[len(x) - n + k] *= 0.5 + 0.5 * math.cos(math.pi * (k + 1) / n)
    return x


def max100(x):
    n = n_(0.1)
    s = best = sum(v * v for v in x[:n])
    for i in range(n, len(x)):
        s += x[i] * x[i] - x[i - n] * x[i - n]
        best = max(best, s)
    return 20 * math.log10(math.sqrt(max(best, 1e-20) / n))


def pegeln(x, ziel):
    g = 10 ** ((ziel - max100(x)) / 20)
    return [v * g for v in x]


# --- Mehrfach-Kill -----------------------------------------------------------

def sargschlag(rng):
    """Dumpfer Schlag auf Holz und Fell: Sinus faellt von 120 auf 55 Hz, dazu kurzes dunkles Rauschen."""
    n = n_(0.45)
    phase, ton = 0.0, []
    for i in range(n):
        t = i / SR
        phase += TAU * (55 + 65 * math.exp(-28 * t)) / SR
        ton.append(math.tanh(1.8 * math.sin(phase)) * math.exp(-10 * t) * anstieg(i, 0.003))
    fell = biquad(biquad(rauschen(n, rng), "lp", 750), "hp", 120)
    return [a + 1.1 * f * math.exp(-34 * i / SR) * anstieg(i, 0.001) for i, (a, f) in enumerate(zip(ton, fell))]


def formant(f, liste):
    return sum(g / (1 + ((f - fm) / (bw / 2)) ** 2) for fm, bw, g in liste)


def maennerchor(noten, laenge, rng):
    """Additive Stimmen mit wandernden Formanten ('o' oeffnet sich zum 'a'), ohne Vibrato (Regel 6/7)."""
    n, block = n_(laenge), 128
    out = [0.0] * n
    for f0, staerke in noten:
        harmonische = int(3800 // f0)
        phase = rng.random() * TAU
        amp = [0.0] * harmonische
        for start in range(0, n, block):
            t = start / SR
            auf = min(1.0, t / 0.22)
            formanten = [(430 + 290 * auf, 130, 1.0), (820 + 330 * auf, 170, 0.55 + 0.15 * auf), (2500, 320, 0.10)]
            neu = [formant(f0 * h, formanten) / h ** 0.55 for h in range(1, harmonische + 1)]
            if start == 0:
                amp = neu
            schritt = [(b - a) / block for a, b in zip(amp, neu)]
            for i in range(start, min(n, start + block)):
                t = i / SR
                # gemeinsamer kleiner Anschliff von unten, wie ein Chor, der den Ton nimmt
                phase += TAU * f0 * (1 - 0.018 * math.exp(-28 * t)) / SR
                s = 0.0
                for h in range(harmonische):
                    s += amp[h] * math.sin((h + 1) * phase)
                    amp[h] += schritt[h]
                out[i] += staerke * s
    atem = biquad(biquad(rauschen(n, rng), "bp", 850, 2.0), "lp", 2500)
    for i in range(n):
        t = i / SR
        huelle = anstieg(i, 0.055) * (1.0 if t < 0.30 else math.exp(-(t - 0.30) / 0.17))
        out[i] = (out[i] + 0.9 * atem[i]) * huelle
    return out


def mehrfach_a():
    rng = random.Random(15401)
    x = [0.0] * n_(1.25)
    # e-Moll, weit gesetzt: Grundton, Quinte, Oktave, die Terz erst oben
    chor = maennerchor([(82.41, 0.55), (164.81, 1.0), (246.94, 0.85), (329.63, 0.6), (392.00, 0.45)], 1.05, rng)
    lege(x, chor, 0.012, 0.50)
    lege(x, sargschlag(rng), 0.0, 0.70)
    x = hall(x, 0.30, 0.7)
    return auslauf(biquad(x, "lp", 5200), 0.30)


def mehrfach_b():
    """Totenglocke, Schlagton E3: Unterton, Prime, Moll-Terz, Quinte, Oktave und hoehere, schnell verklingende Teile."""
    rng = random.Random(15402)
    f = 164.81
    # (Verhaeltnis, Staerke, Abklingzeit s)
    teile = [(0.5, 0.45, 0.75), (1.0, 0.85, 0.50), (1.189, 0.90, 0.55), (1.498, 0.40, 0.36), (2.0, 1.00, 0.34),
             (2.52, 0.34, 0.20), (2.997, 0.42, 0.18), (4.17, 0.36, 0.12), (5.43, 0.28, 0.085), (6.80, 0.22, 0.060),
             (8.21, 0.16, 0.045)]
    n = n_(1.35)
    x = [0.0] * n
    for v, g, tau in teile:
        w, p = TAU * f * v / SR, rng.random() * 0.4
        for i in range(n):
            x[i] += g * math.sin(w * i + p) * math.exp(-i / SR / tau)
    x = [v * anstieg(i, 0.002) for i, v in enumerate(x)]
    # Kloeppel: kurzes Metallrauschen, dazu derselbe Sargschlag, leiser, fuer das Gewicht
    m = n_(0.06)
    kloeppel = biquad(biquad(rauschen(m, rng), "bp", 1500, 0.9), "lp", 4000)
    lege(x, [v * math.exp(-i / SR / 0.009) * anstieg(i, 0.001) for i, v in enumerate(kloeppel)], 0.0, 4.5)
    lege(x, sargschlag(rng), 0.0, 0.55)
    x = hall(x, 0.22, 0.8)
    return auslauf(x, 0.45)


# --- Handwechsel -------------------------------------------------------------

def stahlkreuz(tonhoehe, seed):
    """Klinge streift Klinge: ein steigender Schleifer aus Rauschen und drei kurz klingende, unharmonische Moden."""
    rng = random.Random(seed)
    n = n_(0.22)
    x = [0.0] * n
    # Schleifer: Rauschband, dessen Mitte in 45 ms von 1,8 auf 4,2 kHz wandert (Zustandsvariablen-Filter)
    m = n_(0.070)
    tief = band = 0.0
    for i in range(m):
        t = i / m
        fc = (1800 + 2400 * t) * tonhoehe
        k = 2 * math.sin(math.pi * fc / SR)
        tief += k * band
        hoch = rng.uniform(-1, 1) - tief - 0.28 * band
        band += k * hoch
        x[i] += 0.42 * band * anstieg(i, 0.006) * (1 - t) ** 1.3
    # Moden: rauh angeregt (leichte Amplitudenunruhe), damit kein reines "Ding" entsteht
    unruhe = biquad(rauschen(n, rng), "lp", 220)
    for f, g, tau in ((1740, 0.80, 0.036), (2615, 0.62, 0.028), (3890, 0.34, 0.017), (1185, 0.45, 0.030)):
        w, p = TAU * f * tonhoehe / SR, rng.random() * TAU
        for i in range(n):
            x[i] += g * math.sin(w * i + p) * math.exp(-i / SR / tau) * (1 + 3.0 * unruhe[i]) * anstieg(i, 0.0015)
    # Beruehrung und ein kleiner Koerper darunter
    klick = biquad(rauschen(n_(0.012), rng), "hp", 1500)
    lege(x, [v * math.exp(-i / SR / 0.0022) for i, v in enumerate(klick)], 0.0, 1.0)
    for i in range(n):
        t = i / SR
        x[i] += 0.55 * math.sin(TAU * 430 * tonhoehe * t) * math.exp(-t / 0.018) * anstieg(i, 0.001)
    return auslauf(biquad(biquad(x, "lp", 5600), "hp", 300), 0.06)


def knochenstoss(tonhoehe, seed):
    """Tiefer, fallender Stoss (auch auf kleinen Boxen: gesaettigt) mit drei winzigen trockenen Knacken."""
    rng = random.Random(seed)
    n = n_(0.28)
    phase, x = 0.0, []
    for i in range(n):
        t = i / SR
        phase += TAU * (68 + 190 * math.exp(-t / 0.022)) * tonhoehe / SR
        x.append(math.tanh(2.6 * math.sin(phase) * math.exp(-t / 0.045)) * anstieg(i, 0.002))
    for ab, g, f in ((0.000, 1.0, 1250), (0.0055, 0.8, 980), (0.0125, 0.55, 1550)):
        k = biquad(rauschen(n_(0.02), rng), "bp", f * tonhoehe, 3.5)
        lege(x, [v * math.exp(-i / SR / 0.0040) for i, v in enumerate(k)], ab, 6.5 * g)
    knirschen = biquad(biquad(rauschen(n, rng), "bp", 560 * tonhoehe, 1.2), "lp", 1800)
    for i in range(n):
        x[i] += 2.6 * knirschen[i] * math.exp(-i / SR / 0.028) * anstieg(i, 0.003)
    return auslauf(biquad(x, "lp", 3600), 0.11)


STREUUNGEN = ((1.000, 0), (0.955, 1), (1.050, 2))


def zaehmen(x, ziel, grenze=-4.5):
    """Weiche Spitzenbegrenzung (tanh ueber dem halben Grenzwert), danach wieder auf das Ziel gepegelt."""
    g, knie = 10 ** (grenze / 20), 0.5
    for _ in range(3):
        x = pegeln(x, ziel)
        x = [v if abs(v) <= knie * g else
             math.copysign(knie * g + (1 - knie) * g * math.tanh((abs(v) - knie * g) / ((1 - knie) * g)), v) for v in x]
    return x


def bauen():
    out = {"mehrfach-a": pegeln(mehrfach_a(), ZIEL["mehrfach"]), "mehrfach-b": pegeln(mehrfach_b(), ZIEL["mehrfach"])}
    for kurz, funktion, seed in (("a", stahlkreuz, 15403), ("b", knochenstoss, 15404)):
        for nr, (hoehe, versatz) in enumerate(STREUUNGEN, 1):
            out[f"handwechsel-{kurz}-{nr}"] = zaehmen(funktion(hoehe, seed + 10 * versatz), ZIEL["handwechsel"])
    return out


def schreiben(pfad, x):
    with wave.open(str(pfad), "wb") as w:
        w.setparams((1, 2, SR, 0, "NONE", ""))
        w.writeframes(array("h", (round(v * 32767) for v in x)).tobytes())


def main():
    summen = []
    for name, x in bauen().items():
        spitze = max(abs(v) for v in x)
        assert spitze < 10 ** (-1 / 20), f"{name}: Spitze {20 * math.log10(spitze):.1f} dBFS"
        pfad = HERE / f"{name}.wav"
        schreiben(pfad, x)
        summen.append(f"{hashlib.sha256(pfad.read_bytes()).hexdigest()}  {name}.wav")
        print(f"{name:18s} {len(x) / SR:5.2f} s  Spitze {20 * math.log10(spitze):6.1f}  max100 {max100(x):6.1f}")
    (HERE / "wav.sha256").write_text("\n".join(summen) + "\n", encoding="utf-8", newline="\n")


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main()
