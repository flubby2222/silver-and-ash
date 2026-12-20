"""Hoerprobe Levelaufstieg-Klaenge (Issue 1262, Teil Klang): drei Saetze A, B, C mit je drei Klaengen.

Klang 1 = Levelaufstieg (das Fenster geht auf), Klang 2 = Boon gewaehlt, Klang 3 = Skillpunkt vergeben.
Nur Standardbibliothek (Bausteine aus tools/audio/synth.py), kein Zufall ausser festem Seed, nichts heruntergeladen.

Aufruf (aus dem Repository-Stamm):
    python design/proben/audio/levelaufstieg-klang-1262/bauen.py
Schreibt je Klang eine WAV (a1-levelaufstieg.wav ...) und je Satz eine Folge (satz-a-folge.wav) neben das Skript.

Gemeinsame Regeln (aus den Urteilen des Menschen, Audio Bible und abnahmen.md):
- kein Vibrato, keine Detune-Paare (Wummern/Interferenz, Urteil 6);
- kein Metall, kein helles Schlussereignis, kein diskretes Echo (nur weicher, dunkler Hall; Kistenklaenge Runde 4/5);
- weich statt hart: Anschlaege 20 bis 60 ms, tanh-Saettigung nur sanft, Pegel nach Mittelwert wie die Spielklaenge (Spitzen dann deutlich unter -3 dBFS; Urteil "uebersteuert");
- aufsteigende, gestimmte Tonfolgen in a-Moll (Urteil "melodischer und spannungssteigernder", "hoehere Toene");
- Mitte (300 bis 3000 Hz) traegt die Klaenge, damit sie ueber leiser, dumpfer Musik hoerbar bleiben.
"""
import math
import os
import random
import sys

HIER = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HIER, "..", "..", "..", "..", "tools", "audio"))
import synth as S  # noqa: E402

SR = S.SR
TAU = 2 * math.pi


def hz(name):
    """Notenname wie 'A3', 'C#4' -> Hz (A4 = 440)."""
    ton = {"C": 0, "D": 2, "E": 4, "F": 5, "G": 7, "A": 9, "B": 11}
    s = name[0]
    k = 1
    halb = ton[s]
    if name[k] == "#":
        halb += 1
        k += 1
    elif name[k] == "b":
        halb -= 1
        k += 1
    okt = int(name[k:])
    return 440.0 * 2 ** ((halb + 12 * (okt + 1) - 69) / 12.0)


# --- Bausteine --------------------------------------------------------------

def huelle(n, att, halten, rel):
    """Kosinus-Anstieg, Halten bis `halten`, danach exponentielles Ausklingen (Zeitkonstante rel/4)."""
    out = [0.0] * n
    for i in range(n):
        t = i / SR
        if t < att:
            out[i] = 0.5 - 0.5 * math.cos(math.pi * t / att)
        elif t < halten:
            out[i] = 1.0
        else:
            out[i] = math.exp(-(t - halten) / (rel / 4.0))
    return out


def chorstimme(f, halten, att=0.09, rel=0.5, formant=620.0, breite=380.0):
    """Gesungener Ton: Obertoene mit Formant um 620 Hz, feste Phasen, kein Vibrato, keine Verstimmung."""
    n = int((att + halten + rel) * SR) + 1
    teile = []
    h = 1
    while f * h < 3200 and h <= 14:
        a = math.exp(-(((f * h) - formant) / breite) ** 2) / (h ** 0.5)
        if a > 0.02:
            teile.append((f * h, a, 0.7 * h))
        h += 1
    env = huelle(n, att, att + halten, rel)
    out = [0.0] * n
    for fh, a, ph in teile:
        w = TAU * fh / SR
        for i in range(n):
            out[i] += a * math.sin(w * i + ph)
    return [out[i] * env[i] for i in range(n)]


def orgelstimme(f, halten, att=0.035, rel=0.35, rng=None):
    """Weiche Orgel/Harmonium: Teiltoene 1,2,3,4,6 (Prinzipal-Stil), kurzes Luftgeraeusch am Einsatz, Tiefpass 2,6 kHz."""
    n = int((att + halten + rel) * SR) + 1
    zug = [(1, 1.0), (2, 0.55), (3, 0.32), (4, 0.2), (6, 0.08)]
    env = huelle(n, att, att + halten, rel)
    out = [0.0] * n
    for h, a in zug:
        if f * h > 3500:
            continue
        w = TAU * f * h / SR
        for i in range(n):
            out[i] += a * math.sin(w * i)
    out = [out[i] * env[i] for i in range(n)]
    if rng is not None:
        k = int(0.05 * SR)
        luft = S.svf(S.white(k, rng), 1800.0, q=1.2, mode="bp")
        for i in range(min(k, n)):
            out[i] += 0.10 * luft[i] * math.sin(math.pi * i / k) ** 2
    return S.svf(out, 2600.0, q=0.6, mode="lp")


def zupfton(f, laenge, rng, daempfung=0.9975, hell=2600.0):
    """Karplus-Strong-Zupfton, dunkel (Anregung tiefpassgefiltert), holzig: kein Metallklang durch starke Daempfung."""
    d = max(2, int(round(SR / f)))
    puffer = S.lp1(S.white(d, rng), hell)
    puffer = S.normalize(puffer, 1.0)
    n = int(laenge * SR)
    out = [0.0] * n
    idx = 0
    for i in range(n):
        a = puffer[idx]
        b = puffer[(idx + 1) % d]
        neu = 0.5 * (a + b) * daempfung
        out[i] = a
        puffer[idx] = neu
        idx = (idx + 1) % d
    return S.lp1(out, 3200.0)


def pochen(f0, tau=0.11, laenge=0.45, gain=1.0, klick=0.0, rng=None):
    """Tiefer Schlag: Sinus mit fallender Tonhoehe (f0 * 1,9 -> f0), weicher Anstieg 6 ms."""
    n = int(laenge * SR)
    out = []
    ph = 0.0
    for i in range(n):
        t = i / SR
        f = f0 * (1.0 + 0.9 * math.exp(-32 * t))
        ph += TAU * f / SR
        a = min(1.0, t / 0.006) * math.exp(-t / tau)
        out.append(gain * a * math.sin(ph))
    if klick and rng is not None:
        k = int(0.03 * SR)
        r = S.lp1(S.white(k, rng), 900.0)
        for i in range(k):
            out[i] += klick * r[i] * math.exp(-i / (0.008 * SR))
    return out


def hall(x, rt60=0.55, mix=0.22, tail=0.35, damp=2800.0):
    """Weicher, dunkler Hall (Schroeder, 4 Kaemme), nur Beimischung; kein diskretes Echo."""
    nass = S.reverb(x, rt60, size=1.0, damp_hz=damp, tail=tail, seed=3)
    n = len(nass)
    trocken = S.pad(x, n)
    return [trocken[i] + mix * nass[i] for i in range(n)]


def sanft(x, antrieb=1.0):
    """tanh-Saettigung: rundet Spitzen ab, ohne Hartschnitt."""
    return [math.tanh(antrieb * v) / math.tanh(antrieb) if antrieb > 0 else v for v in x]


def mischen(teile, gesamt):
    """teile: (Signal, Beginn in s, Gain). gesamt: Laenge in s."""
    out = S.zeros(int(gesamt * SR))
    for sig, t0, g in teile:
        S.add_into(out, sig, int(t0 * SR), g)
    return out


def abschluss(x, laenge, ausblenden_ms=None):
    """Hochpass 28 Hz, auf Laenge bringen, weiches Kosinus-Ausblenden (Regel 7), Spitze 1 (Pegel setzt main)."""
    if ausblenden_ms is None:
        ausblenden_ms = 300.0 if laenge > 1.0 else 200.0
    x = S.hp1(x, 28.0)
    x = S.pad(x, int(laenge * SR))
    x = S.fade_edges(x, 2.0, ausblenden_ms)
    return S.normalize(x, 1.0)


# --- Satz A: Chor (gesungene Stimmen, weitergedacht aus dem angenommenen "Schlag mit Chor") --------------

def a1():
    rng = random.Random(11)
    st = [
        (pochen(55.0, 0.16, 0.6, 1.0, 0.25, rng), 0.0, 0.9),
        (chorstimme(hz("A2"), 0.6, att=0.12, rel=0.55), 0.00, 0.8),
        (chorstimme(hz("E3"), 0.55, att=0.14, rel=0.55), 0.16, 0.7),
        (chorstimme(hz("A3"), 0.5, att=0.16, rel=0.55), 0.32, 0.65),
        (chorstimme(hz("C4"), 0.4, att=0.18, rel=0.5), 0.48, 0.6),
        (chorstimme(hz("E4"), 0.3, att=0.2, rel=0.5), 0.66, 0.6),
    ]
    x = mischen(st, 2.2)
    return abschluss(hall(sanft(x, 1.0), 0.6, 0.2, 0.3), 1.45)


def a2():
    rng = random.Random(12)
    st = [
        (pochen(65.0, 0.10, 0.4, 0.8, 0.2, rng), 0.0, 0.8),
        (chorstimme(hz("E3"), 0.22, att=0.06, rel=0.4), 0.02, 0.8),
        (chorstimme(hz("B3"), 0.22, att=0.08, rel=0.4), 0.10, 0.75),
    ]
    x = mischen(st, 1.4)
    return abschluss(hall(sanft(x, 1.0), 0.45, 0.18, 0.2), 0.75)


def a3():
    rng = random.Random(13)
    st = [
        (pochen(58.0, 0.12, 0.45, 1.0, 0.3, rng), 0.0, 0.9),
        (chorstimme(hz("A3"), 0.2, att=0.05, rel=0.45), 0.03, 0.8),
        (chorstimme(hz("E4"), 0.16, att=0.05, rel=0.4), 0.09, 0.6),
    ]
    x = mischen(st, 1.4)
    return abschluss(hall(sanft(x, 1.0), 0.45, 0.18, 0.2), 0.75)


# --- Satz B: Orgel (weiche Pfeifen, langsam aufsteigend, spannungssteigernd; 3 = Aufloesung abwaerts) ----

def b1():
    rng = random.Random(21)
    noten = [("A3", 0.00), ("C4", 0.17), ("E4", 0.34), ("A4", 0.51)]
    st = []
    for i, (name, t0) in enumerate(noten):
        halten = 1.0 - t0 - 0.05 * i
        st.append((orgelstimme(hz(name), max(0.15, halten), att=0.04, rel=0.4, rng=rng), t0, 0.55 + 0.1 * i))
    st.append((orgelstimme(hz("A2"), 0.9, att=0.05, rel=0.45), 0.0, 0.6))
    x = mischen(st, 2.2)
    return abschluss(hall(sanft(x, 1.2), 0.55, 0.2, 0.3), 1.45)


def b2():
    rng = random.Random(22)
    st = [
        (orgelstimme(hz("E4"), 0.12, att=0.03, rel=0.35, rng=rng), 0.0, 0.8),
        (orgelstimme(hz("A4"), 0.2, att=0.03, rel=0.35, rng=rng), 0.12, 0.9),
        (orgelstimme(hz("A3"), 0.25, att=0.04, rel=0.35), 0.12, 0.5),
    ]
    x = mischen(st, 1.4)
    return abschluss(hall(sanft(x, 1.2), 0.45, 0.18, 0.2), 0.75)


def b3():
    rng = random.Random(23)
    st = [
        (orgelstimme(hz("E4"), 0.10, att=0.03, rel=0.3, rng=rng), 0.0, 0.7),
        (orgelstimme(hz("A3"), 0.22, att=0.03, rel=0.4, rng=rng), 0.11, 0.9),
        (orgelstimme(hz("A2"), 0.25, att=0.04, rel=0.4), 0.11, 0.7),
    ]
    x = mischen(st, 1.4)
    return abschluss(hall(sanft(x, 1.2), 0.45, 0.18, 0.2), 0.75)


# --- Satz C: Zupfsaiten + Herzschlag (schnell, schlank, holzig; Finale als gestrichener Akkord) -----------

def c1():
    rng = random.Random(31)
    st = [
        (pochen(52.0, 0.13, 0.4, 1.0, 0.2, rng), 0.0, 0.9),
        (pochen(56.0, 0.13, 0.4, 0.8, 0.0, rng), 0.19, 0.7),
    ]
    lauf = ["A3", "C4", "E4", "A4", "C5", "E5"]
    for i, name in enumerate(lauf):
        st.append((zupfton(hz(name), 1.0 if i == len(lauf) - 1 else 0.6, rng), 0.40 + 0.075 * i, 0.55 + 0.06 * i))
    for k, name in enumerate(["A3", "E4", "A4"]):
        st.append((zupfton(hz(name), 1.1, rng, daempfung=0.9982), 0.88 + 0.025 * k, 0.5))
    x = mischen(st, 2.2)
    return abschluss(hall(sanft(x, 1.3), 0.5, 0.18, 0.25), 1.45)


def c2():
    rng = random.Random(32)
    st = [
        (pochen(60.0, 0.08, 0.3, 0.7, 0.0, rng), 0.0, 0.7),
        (zupfton(hz("E4"), 0.55, rng), 0.03, 0.8),
        (zupfton(hz("B4"), 0.6, rng), 0.10, 0.9),
    ]
    x = mischen(st, 1.4)
    return abschluss(hall(sanft(x, 1.3), 0.4, 0.16, 0.2), 0.75)


def c3():
    rng = random.Random(33)
    st = [
        (pochen(54.0, 0.12, 0.4, 1.0, 0.2, rng), 0.0, 0.9),
        (zupfton(hz("A2"), 0.6, rng, daempfung=0.998), 0.02, 0.9),
        (zupfton(hz("A3"), 0.55, rng), 0.08, 0.7),
    ]
    x = mischen(st, 1.4)
    return abschluss(hall(sanft(x, 1.3), 0.4, 0.16, 0.2), 0.75)


KLAENGE = {
    "a": [("1-levelaufstieg", a1), ("2-boon-gewaehlt", a2), ("3-skillpunkt-vergeben", a3)],
    "b": [("1-levelaufstieg", b1), ("2-boon-gewaehlt", b2), ("3-skillpunkt-vergeben", b3)],
    "c": [("1-levelaufstieg", c1), ("2-boon-gewaehlt", c2), ("3-skillpunkt-vergeben", c3)],
}


def main():
    # Zielpegel: Mittelwert (RMS) ueber die ganze Datei in dBFS. Bezug: skillpunkt.wav -23,0 dBFS (LUFS -25,4),
    # Aufheben/Kiste/Klick im Spiel -28 bis -35; kurze Klaenge etwas leiser als der Levelaufstieg.
    ZIEL_RMS = {"1": -23.0, "2": -25.0, "3": -25.0}
    for satz, liste in KLAENGE.items():
        folge = []
        for k, (name, fkt) in enumerate(liste):
            x = fkt()
            eff = math.sqrt(sum(v * v for v in x) / len(x))
            x = [v * S.lin(ZIEL_RMS[name[0]]) / eff for v in x]
            S.write_wav(os.path.join(HIER, f"{satz}{name}.wav"), [x])
            folge += x + S.zeros(int((1.0 if k < 2 else 0.3) * SR))
            print(f"{satz}{name}: {len(x) / SR:.2f} s, Spitze {S.db(max(abs(v) for v in x)):.1f} dBFS")
        S.write_wav(os.path.join(HIER, f"satz-{satz}-folge.wav"), [folge])


if __name__ == "__main__":
    main()
