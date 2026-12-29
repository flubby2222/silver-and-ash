#!/usr/bin/env python3
"""Woraus ein kurzer Klang besteht: Teiltoene mit Abfall, Helligkeit im Anschlag, Pegelverlauf (nur Standardbibliothek).

    python tools/audio/klanganalyse.py datei.wav [datei2.wav ...]            Kurztabelle
    python tools/audio/klanganalyse.py --teiltoene 14 datei.wav              dazu die staerksten Teiltoene

Spalten: Anteil der Energie je Band (dB gegen gesamt), Anschlag = Anteil ueber 4 kHz in den ersten 30 ms,
Pegel nach 0,25/0,5/1/2 s gegen die ersten 50 ms, Teiltoene = Spitzen bis 36 dB unter der staerksten (erste 186 ms),
Spitzigkeit = Anteil der fuenf staerksten Teiltoene an der Energie (1,0 = nur einzelne Pfeiftoene).
"""
import argparse
import cmath
import math
import sys
import wave
from array import array
from pathlib import Path

SR = 44100
N = 8192


def lese(pfad):
    with wave.open(str(pfad), "rb") as w:
        assert (w.getnchannels(), w.getsampwidth(), w.getframerate()) == (1, 2, SR), pfad
        return [v / 32768 for v in array("h", w.readframes(w.getnframes()))]


def fft(x):
    n = len(x)
    if n == 1:
        return [complex(x[0])]
    g, u = fft(x[0::2]), fft(x[1::2])
    out = [0j] * n
    for k in range(n // 2):
        t = cmath.exp(-2j * math.pi * k / n) * u[k]
        out[k], out[k + n // 2] = g[k] + t, g[k] - t
    return out


def spektrum(x, ab=0.0, laenge=N):
    """Leistung je Bin eines Hann-Fensters ab Sekunde `ab`, mit Nullen auf N aufgefuellt."""
    a = int(ab * SR)
    teil = x[a:a + laenge]
    teil = [v * (0.5 - 0.5 * math.cos(2 * math.pi * i / max(1, len(teil) - 1))) for i, v in enumerate(teil)]
    return [abs(c) ** 2 for c in fft(teil + [0.0] * (N - len(teil)))[: N // 2]]


def anteil(p, von, bis):
    ges = sum(p) + 1e-30
    teil = sum(p[int(von * N / SR): int(bis * N / SR)]) + 1e-30
    return 10 * math.log10(teil / ges)


def rms(x, ab, dauer=0.05):
    teil = x[int(ab * SR): int((ab + dauer) * SR)]
    return 10 * math.log10(sum(v * v for v in teil) / len(teil) + 1e-12) if teil else -120.0


def anschlag(x, ms=30, ab_hz=4000):
    """Anteil der Energie ueber ab_hz in den ersten ms (dB gegen gesamt), ohne Fensterung des Anfangs."""
    n = int(ms / 1000 * SR)
    p = [abs(c) ** 2 for c in fft(x[:n] + [0.0] * (N - n))[: N // 2]]
    return anteil(p, ab_hz, SR / 2)


def teiltoene(p, schwelle_db=36.0, ab_hz=80.0):
    """[(Hz, dB gegen den staerksten)] - lokale Spitzen im Spektrum, parabolisch verfeinert."""
    grenze = max(p) * 10 ** (-schwelle_db / 10)
    aus = []
    for k in range(max(2, int(ab_hz * N / SR)), len(p) - 2):
        if p[k] > grenze and p[k] == max(p[k - 2: k + 3]):
            a, b, c = (math.log(p[i] + 1e-30) for i in (k - 1, k, k + 1))
            d = 0.5 * (a - c) / (a - 2 * b + c) if a - 2 * b + c else 0.0
            aus.append(((k + d) * SR / N, 10 * math.log10(p[k] / max(p))))
    return aus


def abfall(x, hz, dauer=0.04):
    """tau in Sekunden des Teiltons hz: Goertzel-Fenster bei 10 ms und spaeter, bis er 20 dB leiser ist (oder Ende)."""
    def pegel(ab):
        a, n = int(ab * SR), int(dauer * SR)
        s = sum(x[a + i] * cmath.exp(-2j * math.pi * hz * i / SR) for i in range(0, min(n, len(x) - a)))
        return 20 * math.log10(abs(s) + 1e-12)
    erst = pegel(0.01)
    t = 0.01
    while t + 0.02 + dauer < len(x) / SR:
        t += 0.02 if t < 0.2 else 0.1
        jetzt = pegel(t)
        if jetzt <= erst - 20:
            return (t - 0.01) / (20 / 8.686)
    return (t - 0.01) / (max(0.5, erst - pegel(t)) / 8.686)


def nachschlaege(x, anstieg_db=5.0, tiefe_db=36.0, fenster=0.006, schritt=0.003):
    """[(Sekunde, Anstieg dB, Pegel dB gegen die lauteste Stelle)] - wo der Ton nach dem lautesten Punkt wieder ansteigt.

    Ein einziger Knall hat keine Eintraege; jedes hoerbar getrennte Echo steht hier einmal."""
    w, h = int(fenster * SR), int(schritt * SR)
    env = [10 * math.log10(sum(v * v for v in x[i:i + w]) / w + 1e-12) for i in range(0, len(x) - w, h)]
    gipfel = max(range(len(env)), key=env.__getitem__)
    aus, tal, i = [], env[gipfel], gipfel + 1
    while i < len(env):
        tal = min(tal, env[i])
        if env[i] - tal >= anstieg_db and env[i] >= env[gipfel] - tiefe_db:
            j = i
            while j + 1 < len(env) and env[j + 1] >= env[j]:
                j += 1
            aus.append((j * schritt, env[j] - tal, env[j] - env[gipfel]))
            tal, i = env[j], j
        i += 1
    return aus


def messe(pfad):
    x = lese(pfad)
    p = spektrum(x)
    ges = spektrum(x, 0.0, min(N, len(x)))
    tt = teiltoene(p)
    top = sorted(tt, key=lambda t: -t[1])[:5]
    spitzig = sum(sum(p[max(0, int(f * N / SR) - 2): int(f * N / SR) + 3]) for f, _ in top) / (sum(p) + 1e-30)
    erst = rms(x, 0.0)
    return {
        "name": Path(pfad).name, "laenge": len(x) / SR,
        "baender": [anteil(ges, a, b) for a, b in ((0, 300), (300, 1000), (1000, 3000), (3000, SR / 2))],
        "anschlag": anschlag(x),
        "verlauf": [rms(x, t) - erst if t < len(x) / SR - 0.05 else None for t in (0.25, 0.5, 1.0, 2.0)],
        "anzahl": len(tt), "spitzig": min(1.0, spitzig), "x": x, "toene": tt,
    }


def tabelle(ergebnisse):
    aus = ["| Datei | Länge s | <300 Hz | 0,3–1 kHz | 1–3 kHz | >3 kHz | Anschlag >4 kHz | 0,25 s | 0,5 s | 1 s | 2 s | Teiltöne | Spitzigkeit |",
           "|" + "---|" * 13]
    for e in ergebnisse:
        werte = [f"`{e['name']}`", f"{e['laenge']:.2f}"] + [f"{v:.1f}" for v in e["baender"]] + [f"{e['anschlag']:.1f}"]
        werte += ["-" if v is None else f"{v:.0f}" for v in e["verlauf"]] + [str(e["anzahl"]), f"{e['spitzig']:.2f}"]
        aus.append("| " + " | ".join(werte) + " |")
    return "\n".join(aus)


def toene_tabelle(e, anzahl):
    """Die staerksten Teiltoene mit Abfall; 'x' = Verhaeltnis zum staerksten."""
    top = sorted(e["toene"], key=lambda t: -t[1])[:anzahl]
    grund = top[0][0]
    aus = [f"**{e['name']}** (stärkster Teilton {grund:.0f} Hz)", "", "| Hz | x | dB | tau s |", "|---|---|---|---|"]
    aus += [f"| {f:.0f} | {f / grund:.2f} | {db:.0f} | {abfall(e['x'], f):.2f} |" for f, db in sorted(top)]
    return "\n".join(aus)


def main():
    a = argparse.ArgumentParser()
    a.add_argument("dateien", nargs="+")
    a.add_argument("--teiltoene", type=int, default=0)
    a.add_argument("--nachschlaege", action="store_true", help="Wiederanstiege nach der lautesten Stelle (Echos, zweite Anschlaege)")
    o = a.parse_args()
    if o.nachschlaege:
        for d in o.dateien:
            n = nachschlaege(lese(d))
            print(f"{Path(d).name}: {len(n)} " + " ".join(f"{t:.3f}s(+{a:.0f} dB, {l:.0f})" for t, a, l in n))
        return
    erg = [messe(d) for d in o.dateien]
    print(tabelle(erg))
    for e in erg if o.teiltoene else []:
        print("\n" + toene_tabelle(e, o.teiltoene))


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main()
