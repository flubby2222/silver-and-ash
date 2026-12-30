"""Hoerprobe #1567, Runde 3: Chor C ist gewaehlt, "endet mir aber zu abrupt". Neu ist nur, was ab 2,0 s geschieht.

    python -B bauen.py     schreibt r3-c1-ruf.wav, r3-c2-ruf.wav, wav.sha256

Stimmen, Zufall, Anschwellen und Pegelfaktoren stammen aus Runde 2; der Lauf prueft, dass er r2-c-ruf.wav Byte fuer
Byte nachbaut und dass C1 und C2 bis 2,0 s dieselben Proben haben.

Ab 2,0 s: alle geben gemeinsam einen Ruck nach (-8 dB in 100 ms, der Glanz verschwindet, Ausatmen), dann laesst jede Kehle zu ihrer eigenen Zeit
los (oben zuerst, E2 zuletzt): Mund von a ueber o nach u, Tonhoehe sinkt, das Vibrato hoert auf (Audio Bible Zeile 7),
mehr Luft in der Stimme. Dazu ein laengerer Steinraum, der nur den Ausklang bekommt.
  C1  kurz: Stille rund 1,0 s nach dem Auftauchen
  C2  lang: rund 1,4 s, ab 2,35 s wird der Rest dumpf
"""
import hashlib
import importlib.util
import math
import random
import struct
import wave
from pathlib import Path

HIER = Path(__file__).resolve().parent
_spec = importlib.util.spec_from_file_location("ruf_runde2", HIER.parent / "runde-2" / "bauen.py")
r2 = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(r2)
r1, s, SR, T = r2.r1, r2.s, r2.SR, r2.T

N_ALT = s.n_of(2.42)                  # Laenge in Runde 2; der Zufall jeder Kehle haengt daran
SEED = 156731
# je Register: loslassen ab (s), Dauer bis still (s), Tonhoehe sinkt um (Cent)
FASSUNGEN = {
    "r3-c1-ruf": {"laenge": 3.40, "hall_rt60": 1.0,
                  "register": {2: ((2.05, 2.12), (0.60, 0.72), (90, 150)),     # E3
                               1: ((2.08, 2.18), (0.80, 0.95), (60, 110)),     # H2
                               0: ((2.12, 2.24), (0.95, 1.10), (40, 80))}},    # E2
    "r3-c2-ruf": {"laenge": 3.90, "hall_rt60": 1.4, "dumpf_ab": 2.35,
                  "register": {2: ((2.06, 2.16), (0.75, 0.90), (100, 170)),
                               1: ((2.10, 2.24), (0.92, 1.10), (70, 130)),
                               0: ((2.16, 2.30), (1.35, 1.50), (50, 90))}},
}
STIMMEN = [(5, r2.E2, 1.0), (4, r2.H2, 0.85), (3, r2.E3, 0.6)]
VOKALE = [(0.0, "u"), (0.37, "u"), (0.87, "o"), (1.55, "o"), (2.0, "a")]


def kehle(n, rng, hz, vokale, start, ab, dauer, sinken, atem=0.45, mund=((0.35, "o"), (0.85, "u")), weich_hz=None):
    """Die Kehle aus Runde 2, ab `ab` loslassend. Bis dahin rechnet sie Schritt fuer Schritt dasselbe.
    weich_hz (Runde 6): weicherer Stimmansatz, die Obertoene der Quelle fallen ab dieser Frequenz steiler ab."""
    verstimmt = 2.0 ** (rng.uniform(-9.0, 9.0) / 1200.0)
    lang = rng.uniform(0.94, 1.07)
    vib_rate, vib_tiefe = rng.uniform(4.3, 5.4), rng.uniform(0.003, 0.006)
    drift = s.smooth_noise(N_ALT, 2.5, rng)
    drift += [drift[-1]] * (n - N_ALT)
    offen = rng.uniform(0.52, 0.62)
    ph, vib = rng.random(), rng.uniform(0, 6.28)
    jitter = shimmer = 1.0
    alt = 0.0
    quelle = s.zeros(n)
    i_ab, i_aus = s.n_of(ab), s.n_of(ab + dauer)
    for i in range(min(n, i_aus)):
        t = i / SR - start
        if t < 0:
            continue
        vib += 2.0 * math.pi * vib_rate / SR
        u = (i - i_ab) / (i_aus - i_ab) if i > i_ab else 0.0     # 0 halten .. 1 still
        ruhe = max(0.0, 1.0 - u * dauer / 0.15)                   # Vibrato endet beim Loslassen
        f = r2.weg([(0.0, hz)], 0.0) * verstimmt * jitter * (1.0 + 0.004 * drift[i]
                                                             + vib_tiefe * min(1.0, t / 0.8) * math.sin(vib) * ruhe)
        f *= 2.0 ** (-60.0 * math.exp(-t / 0.06) / 1200.0)
        if u > 0.0:
            f *= 2.0 ** (-sinken * u * u * (3.0 - 2.0 * u) / 1200.0)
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
        luft = atem * (1.0 + 2.0 * u) if u > 0.0 else atem
        quelle[i] = (fluss - alt) * SR / f * shimmer + luft * (rng.random() * 2.0 - 1.0) * (0.25 + fluss)
        alt = fluss
    if weich_hz:
        quelle = s.lp1(quelle, weich_hz)
    # Runde 3: der Mund schliesst sich beim Loslassen (a -> o -> u); Runde 4 gibt mund=() und bleibt auf a
    weg = vokale + [(ab, "a")] + [(ab + anteil * dauer, laut) for anteil, laut in mund]
    out = quelle
    for k in range(4):
        y1 = y2 = 0.0
        neu = s.zeros(n)
        c = -math.exp(-2.0 * math.pi * r2.BREITE[k] / SR)
        r = math.exp(-math.pi * r2.BREITE[k] / SR)
        for i in range(n):
            if (i & 31) == 0:
                fk = r2.formanten(weg, i / SR)[k] * lang
                b = 2.0 * r * math.cos(2.0 * math.pi * fk / SR)
                a = 1.0 - b - c
            y = a * out[i] + b * y1 + c * y2
            neu[i] = y
            y2, y1 = y1, y
        out = neu
    lautheit = [(0.0, 0.0), (0.06, 1.0)]
    erg = s.zeros(n)
    for i in range(min(n, i_aus)):
        if i / SR < start:
            continue
        v = out[i] * r2.weg(lautheit, i / SR)
        if i > i_ab:
            u = (i - i_ab) / (i_aus - i_ab)
            v *= s.lin(-26.0 * u) * math.cos(0.5 * math.pi * u * u)
        erg[i] = v
    return erg


def chor(n, fassung):
    rng = random.Random(SEED)
    los = random.Random(SEED + 1000)
    summe = s.zeros(n)
    enden = []
    for register, (anzahl, hz, pegel) in enumerate(fassung.get("stimmen", STIMMEN)):
        ab_von_bis, dauer_von_bis, cent = fassung["register"][register]
        for _ in range(anzahl):
            start = rng.uniform(0.0, 0.05)
            ab, dauer = los.uniform(*ab_von_bis), los.uniform(*dauer_von_bis)
            enden.append((round(ab, 2), round(ab + dauer, 2)))
            x = kehle(n, random.Random(rng.random()), hz, VOKALE, start, ab, dauer, los.uniform(*cent),
                      mund=fassung.get("mund", ((0.35, "o"), (0.85, "u"))),
                      atem=fassung.get("atem", 0.45), weich_hz=fassung.get("weich_hz"))
            g = pegel * rng.uniform(0.85, 1.15) / (r1.rms(x[s.n_of(0.3):s.n_of(1.9)]) + 1e-12)
            s.add_into(summe, x, 0, g)
    glanz = s.svf(summe, 2700.0, 2.5, "bp")
    # der Saengerformant geht als Erstes: nach dem Auftauchen wird der Klang dunkel
    if fassung.get("glanz_faellt", True):
        glanz = [v * (1.0 - min(1.0, max(0.0, (i / SR - T) / 0.10))) for i, v in enumerate(glanz)]
    s.add_into(summe, glanz, 0, fassung.get("glanz", 0.5))
    return summe, enden


def alt_wie_runde2():
    """Runde 2 nachrechnen: Faktor vor der Huellkurve und die Faktoren der Lautheits-Anpassung."""
    vokale = VOKALE
    stimmen = [(5, [(0.0, r2.E2)], 1.0), (4, [(0.0, r2.H2)], 0.85), (3, [(0.0, r2.E3)], 0.6)]
    x = r2.chor(N_ALT, SEED, stimmen, vokale, [(0.0, 0.0), (0.06, 1.0)], 0.05)
    spitze = max(map(abs, x))
    y = r1.rand(r2.c_ruf(), 60.0)
    # r1.pegeln Schritt fuer Schritt, mit gemerkten Faktoren (Runde 2 blieb unter der Spitzengrenze: reine Verstaerkung)
    pfad = HIER / "_alt.wav"
    faktoren = [0.5 / max(map(abs, y))]
    y = s.scale(y, faktoren[0])
    s.write_wav(pfad, [y])
    for _ in range(8):
        g = s.lin(r2.ZIEL - r1.momentan_neu(pfad))
        y = s.scale(y, g)
        faktoren.append(g)
        assert max(map(abs, y)) <= s.lin(-1.5)
        s.write_wav(pfad, [y])
        if abs(r1.momentan_neu(pfad) - r2.ZIEL) <= 0.2:
            break
    gleich = pfad.read_bytes() == (HIER.parent / "runde-2" / "r2-c-ruf.wav").read_bytes()
    pfad.unlink()
    assert gleich, "Nachbau von r2-c-ruf.wav weicht ab"
    print("r2-c-ruf.wav Byte fuer Byte nachgebaut", flush=True)
    return 1.0 / spitze, faktoren


def dumpf(x, ab):
    """Der lange Ausklang wird dumpf (Tiefpass 2500 -> 350 Hz in 0,6 s), damit er den Ghulen das Band frei macht."""
    zeit = [min(1.0, max(0.0, (i / SR - ab) / 0.6)) for i in range(len(x))]
    tief = s.svf(x, [2500.0 * (350.0 / 2500.0) ** u for u in zeit], 0.707, "lp")
    misch = [min(1.0, max(0.0, (i / SR - ab) / 0.25)) for i in range(len(x))]
    return [a + w * (b - a) if w > 0.0 else a for a, b, w in zip(x, tief, misch)]


def raum_nach_2s_hell(x, daempf):
    """Der kurze Raum aus Runde 2, ab 2,0 s in 0,2 s uebergeblendet auf denselben Raum mit weniger Daempfung."""
    dunkel = s.reverb(x, 0.55, size=0.9, damp_hz=2600.0, tail=0.0, seed=7)
    hell = s.reverb(x, 0.55, size=0.9, damp_hz=daempf, tail=0.0, seed=7)
    misch = [min(1.0, max(0.0, (i / SR - T) / 0.2)) for i in range(len(x))]
    return [v + 0.2 * (d if w == 0.0 else d + w * (h - d)) for v, d, h, w in zip(x, dunkel, hell, misch)]


def ruf(fassung, vorfaktor):
    n = s.n_of(fassung["laenge"])
    x, enden = chor(n, fassung)
    x = [v * vorfaktor for v in x]
    # wie Runde 2 bis 2,0 s; dann der gemeinsame Ruck nach unten, das weitere Loslassen machen die Kehlen selbst
    x = s.mul(x, r2.huelle([(0.0, -13.0), (0.37, -11.0), (0.87, -6.5), (1.73, -2.5), (1.97, 0.0), (2.0, 0.0),
                            *fassung.get("nach_2s", ((2.03, -3.0), (2.10, -8.0), (9.0, -8.0)))], n))
    s.add_into(x, r2.atemstoss(n, random.Random(156732), T, 0.16), 0, fassung.get("hauch", 0.4))
    ausklang = [v * min(1.0, max(0.0, (i / SR - T) / 0.1)) for i, v in enumerate(x)]
    if "raum_hell" in fassung:
        x = raum_nach_2s_hell(x, fassung["raum_hell"])
    else:
        x = r1.raum(x, 0.2, 0.55, 0.0, 7)[:n]
    s.add_into(x, s.reverb(ausklang, fassung["hall_rt60"], size=1.2, damp_hz=fassung.get("hall_daempf", 2200.0),
                           tail=0.0, seed=9)[:n], 0, 0.16)
    # letzter Rest des Raums weich auf null (Audio Bible Regel 7)
    ab, m = n - s.n_of(0.45), s.n_of(0.45)
    for i in range(ab, n):
        x[i] *= (0.5 + 0.5 * math.cos(math.pi * (i - ab) / m)) ** 1.5
    if "dumpf_ab" in fassung:
        x = dumpf(x, fassung["dumpf_ab"])
    return r1.rand(x, 60.0), enden


def proben(pfad):
    with wave.open(str(pfad), "rb") as w:
        roh = w.readframes(w.getnframes())
    return struct.unpack(f"<{len(roh) // 2}h", roh)


def main():
    vorfaktor, faktoren = alt_wie_runde2()
    alt = proben(HIER.parent / "runde-2" / "r2-c-ruf.wav")
    for name, fassung in FASSUNGEN.items():
        y, enden = ruf(fassung, vorfaktor)
        for g in faktoren:
            y = s.scale(y, g)
        pfad = HIER / f"{name}.wav"
        s.write_wav(pfad, [y])
        neu = proben(pfad)
        erste = next((i for i, (a, b) in enumerate(zip(alt, neu)) if a != b), len(alt))
        print(f"{name}: {len(neu) / SR:.2f} s, Spitze {s.db(max(map(abs, y))):.1f} dBFS, "
              f"erste abweichende Probe bei {erste / SR:.4f} s; Kehlen lassen {min(e[0] for e in enden)}"
              f"-{max(e[0] for e in enden)} s los, still {min(e[1] for e in enden)}-{max(e[1] for e in enden)} s",
              flush=True)
        assert erste >= s.n_of(T)
    summen = [f"{hashlib.sha256(p.read_bytes()).hexdigest()}  {p.name}" for p in sorted(HIER.glob("r3-*.wav"))]
    (HIER / "wav.sha256").write_text("\n".join(summen) + "\n", encoding="ascii", newline="\n")


if __name__ == "__main__":
    main()
