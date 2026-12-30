"""Hoerprobe #1567, Runde 2: der Ruf des Gruftwaechters als tiefer Maennerchor (Urteil: "Wie waere ein ruf in form eines
tiefen chors?"). Synthese, feste Seeds; zwei Laeufe ergeben dieselben Bytes (wav.sha256).

    python -B bauen.py     schreibt r2-c-ruf.wav, r2-d-ruf.wav, wav.sha256

Zeiten wie die angenommene Haltung (#1567): Arme heben in Tick 22 bis 52 (0,37 bis 0,87 s), ab Tick 104 noch hoeher,
bei Tick 120 (2,0 s) reisst er sie herunter und die Ghule steigen auf.
  C  gehaltene leere Quinte E2-H2 (dazu E3), Vokal von u ueber o nach a, schwillt an, bricht bei 2,0 s mit einem
     Ausatmen ab.
  D  drei Tonschritte e-g-h ("u-o", "o", "o-a") mit wachsendem Druck, kurze Luecke, bei 2,0 s ein "HA" auf e.

Jede Kehle: Stimmritzen-Impuls mit Atemrauschen, eigene Tonhoehe (wenige Cent), Zittern von Periode zu Periode, leichtes
Vibrato mit aufsummierter Phase (Audio Bible Regel 6/7), eigener Einsatz; vier Formanten in Reihe, je Kehle etwas
anders. Darueber nur ein kurzer Steinraum.
"""
import hashlib
import importlib.util
import math
import random
from pathlib import Path

HIER = Path(__file__).resolve().parent
_spec = importlib.util.spec_from_file_location("ruf_runde1", HIER.parent / "bauen.py")
r1 = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(r1)       # Werkzeuge aus Runde 1: pegeln, rand, raum
s = r1.s
SR = s.SR

T = 2.0                             # s: Auftauchen (Tick 120)
ZIEL = r1.ZIEL_ANKUENDIGUNG         # lauteste 400 ms, wie Runde 1: im Spiel rund -23 LUFS
E2, G2, H2, E3, G3, H3 = 82.41, 98.0, 123.47, 164.81, 196.0, 246.94
VOKALE = {                          # F1..F4 in Hz, Maennerstimme
    "u": (340.0, 640.0, 2300.0, 2950.0),
    "o": (450.0, 800.0, 2450.0, 3000.0),
    "a": (680.0, 1120.0, 2550.0, 3100.0),
    "m": (280.0, 900.0, 2200.0, 2900.0),
}
BREITE = (70.0, 90.0, 140.0, 220.0)


def weg(punkte, t):
    """Stueckweise gleitend (Kosinus) zwischen (Zeit, Wert)-Punkten."""
    if t <= punkte[0][0]:
        return punkte[0][1]
    for (t0, a), (t1, b) in zip(punkte, punkte[1:]):
        if t < t1:
            u = 0.5 - 0.5 * math.cos(math.pi * (t - t0) / (t1 - t0))
            return a + (b - a) * u
    return punkte[-1][1]


def formanten(vokale, t):
    """vokale: [(Zeit, Buchstabe)] -> vier Formantfrequenzen zur Zeit t."""
    return [weg([(z, VOKALE[v][k]) for z, v in vokale], t) for k in range(4)]


def kehle(n, rng, hoehe, vokale, lautheit, start, atem=0.45):
    """Eine Stimme. hoehe: [(Zeit, Hz)], lautheit: [(Zeit, Faktor)]."""
    verstimmt = 2.0 ** (rng.uniform(-9.0, 9.0) / 1200.0)
    lang = rng.uniform(0.94, 1.07)                     # Rachenlaenge: alle Formanten etwas anders
    vib_rate, vib_tiefe = rng.uniform(4.3, 5.4), rng.uniform(0.003, 0.006)
    drift = s.smooth_noise(n, 2.5, rng)
    offen = rng.uniform(0.52, 0.62)
    ph, vib = rng.random(), rng.uniform(0, 6.28)
    jitter = shimmer = 1.0
    alt = 0.0
    quelle = s.zeros(n)
    for i in range(n):
        t = i / SR - start
        if t < 0:
            continue
        vib += 2.0 * math.pi * vib_rate / SR
        f = weg(hoehe, t + start) * verstimmt * jitter * (1.0 + 0.004 * drift[i]
                                                          + vib_tiefe * min(1.0, t / 0.8) * math.sin(vib))
        # Anschleifen von unten beim Einsatz
        f *= 2.0 ** (-60.0 * math.exp(-t / 0.06) / 1200.0)
        ph += f / SR
        if ph >= 1.0:
            ph -= 1.0
            jitter = 1.0 + rng.gauss(0.0, 0.006)
            shimmer = 1.0 + rng.gauss(0.0, 0.06)
        auf = offen * 0.68
        if ph < auf:
            fluss = 0.5 - 0.5 * math.cos(math.pi * ph / auf)
        elif ph < offen:
            fluss = math.cos(0.5 * math.pi * (ph - auf) / (offen - auf))
        else:
            fluss = 0.0
        quelle[i] = (fluss - alt) * SR / f * shimmer + atem * (rng.random() * 2.0 - 1.0) * (0.25 + fluss)
        alt = fluss
    # vier Resonanzen in Reihe (Klatt)
    out = quelle
    for k in range(4):
        y1 = y2 = 0.0
        neu = s.zeros(n)
        c = -math.exp(-2.0 * math.pi * BREITE[k] / SR)
        r = math.exp(-math.pi * BREITE[k] / SR)
        for i in range(n):
            if (i & 31) == 0:
                fk = formanten(vokale, i / SR)[k] * lang
                b = 2.0 * r * math.cos(2.0 * math.pi * fk / SR)
                a = 1.0 - b - c
            y = a * out[i] + b * y1 + c * y2
            neu[i] = y
            y2, y1 = y1, y
        out = neu
    return [v * weg(lautheit, i / SR) if i / SR >= start else 0.0 for i, v in enumerate(out)]


def chor(n, seed, stimmen, vokale, lautheit, streuung):
    """stimmen: [(Anzahl, hoehe-Weg, Pegel)]. streuung: groesster Versatz der Einsaetze in s."""
    rng = random.Random(seed)
    summe = s.zeros(n)
    for anzahl, hoehe, pegel in stimmen:
        for _ in range(anzahl):
            start = rng.uniform(0.0, streuung)
            x = kehle(n, random.Random(rng.random()), hoehe, vokale, lautheit, start)
            g = pegel * rng.uniform(0.85, 1.15) / (r1.rms(x[s.n_of(0.3):s.n_of(1.9)]) + 1e-12)
            s.add_into(summe, x, 0, g)
    # Saengerformant: traegt auf kleinen Lautsprechern und ueber Kampfgeraeusche
    glanz = s.svf(summe, 2700.0, 2.5, "bp")
    s.add_into(summe, glanz, 0, 0.5)
    return summe


def huelle(punkte_db, n):
    """Pegelverlauf in dB zwischen Punkten (Zeit, dB), linear in dB."""
    out = s.zeros(n)
    j = 0
    for i in range(n):
        t = i / SR
        while j + 2 < len(punkte_db) and t >= punkte_db[j + 1][0]:
            j += 1
        (t0, a), (t1, b) = punkte_db[j], punkte_db[j + 1]
        u = min(1.0, max(0.0, (t - t0) / (t1 - t0)))
        out[i] = 0.0 if a + (b - a) * u <= -79.0 else s.lin(a + (b - a) * u)
    return out


def atemstoss(n, rng, ab, laenge, seed_vokal="a"):
    """Gemeinsames Ausatmen ("h"): Rauschen durch die Formanten von a."""
    out = s.zeros(n)
    m = s.n_of(laenge)
    rausch = s.white(m, rng)
    ton = s.zeros(m)
    for f, g in zip(VOKALE[seed_vokal][:3], (1.0, 0.8, 0.35)):
        s.add_into(ton, s.svf(rausch, f, 5.0, "bp"), 0, g)
    s.add_into(out, s.mul(s.normalize(ton, 1.0), s.env_ad(m, 0.008, laenge / 4.0)), s.n_of(ab), 1.0)
    return out


def c_ruf():
    n = s.n_of(2.42)
    vokale = [(0.0, "u"), (0.37, "u"), (0.87, "o"), (1.55, "o"), (2.0, "a")]
    stimmen = [(5, [(0.0, E2)], 1.0), (4, [(0.0, H2)], 0.85), (3, [(0.0, E3)], 0.6)]
    eins = [(0.0, 0.0), (0.06, 1.0)]
    x = chor(n, 156731, stimmen, vokale, eins, 0.05)
    x = s.normalize(x, 1.0)
    # anschwellen mit den Armen, ab Tick 104 noch einmal, bei 2,0 s weg
    x = s.mul(x, huelle([(0.0, -13.0), (0.37, -11.0), (0.87, -6.5), (1.73, -2.5), (1.97, 0.0), (2.0, 0.0),
                         (2.05, -80.0), (3.0, -80.0)], n))
    hauch = atemstoss(n, random.Random(156732), 2.0, 0.16)
    s.add_into(x, hauch, 0, 0.22)
    return r1.raum(x, 0.2, 0.55, 0.0, 7)[:n]


def d_ruf():
    n = s.n_of(2.5)
    vokale = [(0.0, "u"), (0.35, "o"), (0.62, "o"), (0.70, "m"), (0.82, "o"), (1.24, "o"), (1.32, "m"),
              (1.45, "o"), (1.95, "a")]
    tief = [(0.0, E2), (0.66, E2), (0.76, G2), (1.28, G2), (1.38, H2)]
    hoch = [(0.0, E3), (0.66, E3), (0.76, G3), (1.28, G3), (1.38, H3)]
    eins = [(0.0, 0.0), (0.06, 1.0)]
    x = chor(n, 156741, [(7, tief, 1.0), (4, hoch, 0.55)], vokale, eins, 0.05)
    x = s.normalize(x, 1.0)
    x = s.mul(x, huelle([(0.0, -6.0), (0.25, -5.0), (0.62, -6.0), (0.71, -11.0), (0.85, -4.5), (1.20, -4.0),
                         (1.32, -8.5), (1.48, -3.0), (1.88, -1.0), (1.92, -2.0), (1.975, -30.0), (2.02, -80.0),
                         (3.0, -80.0)], n))
    # "HA": alle zusammen, offen, kurz
    ha_vokal = [(0.0, "a")]
    ruhig = [(0.0, 0.0), (T - 0.005, 0.0), (T + 0.012, 1.0)]
    ha = chor(n, 156743, [(6, [(0.0, E2)], 1.0), (4, [(0.0, H2)], 0.9), (3, [(0.0, E3)], 0.7)], ha_vokal, ruhig, 0.008)
    ha = s.mul(ha, huelle([(0.0, -80.0), (1.99, -80.0), (2.012, 0.0), (2.13, -2.0), (2.34, -30.0), (2.40, -80.0),
                           (3.0, -80.0)], n))
    s.add_into(x, s.normalize(ha, 1.0), 0, 1.35)
    s.add_into(x, atemstoss(n, random.Random(156742), T - 0.015, 0.1), 0, 0.3)
    return r1.raum(x, 0.18, 0.5, 0.0, 8)[:n]


def main():
    for name, bau in (("r2-c-ruf", c_ruf), ("r2-d-ruf", d_ruf)):
        pfad = HIER / f"{name}.wav"
        lufs = r1.pegeln(pfad, r1.rand(bau(), 60.0), ZIEL)
        print(f"{name}: {lufs:.1f} LUFS (lauteste 400 ms), Spitze {r1.momentan(pfad)[2]:.1f} dBFS", flush=True)
    summen = [f"{hashlib.sha256(p.read_bytes()).hexdigest()}  {p.name}" for p in sorted(HIER.glob("r2-*.wav"))]
    (HIER / "wav.sha256").write_text("\n".join(summen) + "\n", encoding="ascii", newline="\n")


if __name__ == "__main__":
    main()
