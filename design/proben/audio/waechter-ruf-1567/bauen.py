"""Hoerprobe #1567: der Ruf des Gruftwaechters (drei Ghule), zwei Fassungen. Synthese mit tools/audio/synth.py,
feste Seeds, zwei Laeufe ergeben dieselben Bytes (wav.sha256).

    python -B bauen.py          schreibt <fassung>-1-ankuendigung.wav, <fassung>-2-auftauchen.wav, wav.sha256

Die Ankuendigung laeuft 2,0 s (SummonWindUpTime) bis zum Gipfel, der in dem Tick liegt, in dem die Ghule aufsteigen
(dort beginnt der Schlusspunkt), und faellt dann in 0,12 s auf null.
  A "Rufer":  eine hohle Kehle ruft (Tonhoehe steigt eine Quinte, Mund oeffnet sich von u nach a), darunter reisst der
              Boden (Koerner, die dichter werden). Schlusspunkt: Erde bricht auf.
  B "Eisen":  Eisen singt (unharmonische Teiltoene, eine Terz aufwaerts) und pulst immer schneller, darunter ein leises
              Grollen. Schlusspunkt: kurzer Eisenschlag mit Geroell, auf den Toenen des Endes.
"""
import hashlib
import math
import random
import sys
from pathlib import Path

HIER = Path(__file__).resolve().parent
STAMM = HIER.parents[3]
sys.path.insert(0, str(STAMM / "tools" / "audio"))
sys.path.append(str(STAMM / "tools"))
import arbeitsordner  # noqa: E402,F401  temporaere Dateien nach tmp/t des Worktrees
import synth as s  # noqa: E402
from spielmix import momentan  # noqa: E402

SR = s.SR
T_RUF = 2.0          # s: Ankuendigung bis zum Auftauchen (assets/balance.json, summonWindUpTime)
AUSLAUF = 0.12       # s: kurzer Abfall nach dem Gipfel
RUHE = 0.06          # s: Stille am Dateiende
ANFANG_DB = -15.0    # Pegel der Ankuendigung beim Einsatz gegen den Gipfel
# Lauteste 400 ms in der Datei (LUFS). Im Spiel kommen 0,631 x 0,7 dazu (-7,1 dB): Ankuendigung rund -23, Schlusspunkt
# rund -23,5 LUFS. Vergleich im Spielmix: lichtring-ankuendigung -26,9, lichtring-ausloesung -23,7, Ghul-Ansage -24,2.
ZIEL_ANKUENDIGUNG = -15.9
ZIEL_AUFTAUCHEN = -16.4


def huelle_ruf(n):
    """Schwellen: kurzer weicher Einsatz, dann gleichmaessig in dB bis zum Gipfel bei T_RUF, Kosinus auf null."""
    out = s.zeros(n)
    an = 0.06
    for i in range(n):
        t = i / SR
        if t < T_RUF:
            g = s.lin(ANFANG_DB * (1.0 - t / T_RUF))
            if t < an:
                g *= 0.5 - 0.5 * math.cos(math.pi * t / an)
        else:
            u = min(1.0, (t - T_RUF) / AUSLAUF)
            g = 0.5 + 0.5 * math.cos(math.pi * u)
        out[i] = g
    return out


def kamm(x, ms, rueck):
    """Hohlraum (Helm, Brustpanzer): eine kurze Rueckkopplung."""
    d = max(1, s.n_of(ms / 1000.0))
    out = list(x)
    for i in range(d, len(out)):
        out[i] += rueck * out[i - d]
    return out


def gleiten(n, a, b, t_ende=T_RUF):
    """Frequenzverlauf von a nach b (in Halbtoenen gleichmaessig), danach b."""
    return [a * (b / a) ** min(1.0, i / SR / t_ende) for i in range(n)]


def kehle(n, f0, rng):
    """Stimmlippen: Saegezahn mit weicher Flanke und unruhiger Tonhoehe, Phase aufsummiert."""
    zittern = s.smooth_noise(n, 14.0, rng)
    rau = s.smooth_noise(n, 45.0, rng)
    out = s.zeros(n)
    ph = 0.0
    for i in range(n):
        ph = (ph + f0[i] * (1.0 + 0.028 * zittern[i] + 0.012 * rau[i]) / SR) % 1.0
        stoss = (ph / 0.82 * 2.0 - 1.0) if ph < 0.82 else (1.0 - (ph - 0.82) / 0.18 * 2.0)
        out[i] = stoss * (0.8 + 0.2 * rau[i])
    return out


def koerner(n, rng, zeiten, tief=280.0, hoch=2200.0):
    """Erde und Stein: viele kurze breitbandige Stoesse ungleicher Groesse, ohne Ton. zeiten: [(s, Pegel)]."""
    out = s.zeros(n)
    for t, pegel in zeiten:
        gross = rng.random() ** 2.0
        tau = 0.003 + 0.016 * gross
        m = s.n_of(tau * 6)
        fc = hoch - (hoch - tief) * gross
        k = s.lp1(s.lp1(s.white(m, rng), fc), fc)
        k = s.mul(s.normalize(k, 1.0), s.env_ad(m, 0.0012, tau))
        s.add_into(out, k, s.n_of(t), pegel * (0.35 + 0.65 * gross))
    return out


def dichte_zeiten(rng, von, bis, rate_von, rate_bis):
    """Zufaellige Einsaetze, deren Rate von rate_von auf rate_bis steigt."""
    t, out = von, []
    while t < bis:
        rate = rate_von + (rate_bis - rate_von) * (t - von) / (bis - von)
        t += rng.expovariate(rate)
        if t < bis:
            out.append((t, rng.uniform(0.6, 1.0)))
    return out


def raum(x, mix, rt60, tail, seed):
    """Kurzer kalter Steinraum."""
    nass = s.reverb(x, rt60, size=0.9, damp_hz=2600.0, tail=tail, seed=seed)
    return [a + mix * b for a, b in zip(s.pad(x, len(nass)), nass)]


def rms(x):
    return math.sqrt(sum(v * v for v in x) / max(1, len(x)))


def auf_rms(x, ab, bis, db):
    """Schicht so skalieren, dass ihr Effektivwert im Fenster [ab, bis] s bei db liegt."""
    g = s.lin(db) / (rms(x[s.n_of(ab):s.n_of(bis)]) + 1e-12)
    return s.scale(x, g)


# ---------- A "Rufer" ----------
def a_ankuendigung():
    rng = random.Random(15671)
    n = s.n_of(T_RUF + AUSLAUF + RUHE)
    f0 = gleiten(n, 67.0, 100.5)                       # eine Quinte aufwaerts
    lippen = kehle(n, f0, rng)
    atem = s.hp1(s.white(n, rng), 300.0)
    quelle = [a + 0.55 * b for a, b in zip(lippen, atem)]
    # Mund oeffnet sich: u -> a
    f1 = gleiten(n, 330.0, 660.0)
    f2 = gleiten(n, 640.0, 1120.0)
    stimme = s.svf(quelle, f1, 5.0, "bp")
    s.add_into(stimme, s.svf(quelle, f2, 7.0, "bp"), 0, 0.85)
    s.add_into(stimme, s.svf(quelle, gleiten(n, 2150.0, 2500.0), 8.0, "bp"), 0, 0.22)
    s.add_into(stimme, s.lp1(lippen, 180.0), 0, 0.12)     # etwas Brust
    stimme = s.svf(stimme, 120.0, 0.707, "hp")
    stimme = kamm(stimme, 2.3, 0.42)
    # Am Ende rauer: die Saettigung nimmt zu
    spitze = max(map(abs, stimme))
    stimme = [math.tanh((1.2 + 2.2 * min(1.0, i / SR / T_RUF)) * v / spitze) for i, v in enumerate(stimme)]
    stimme = s.svf(stimme, 3400.0, 0.707, "lp")
    boden = koerner(n, rng, dichte_zeiten(rng, 0.0, T_RUF + AUSLAUF, 25.0, 110.0), 320.0, 1800.0)
    reiben = s.hp1(s.hp1(s.lp1(s.lp1(s.white(n, rng), 1100.0), 1100.0), 260.0), 260.0)
    boden = [a + 0.9 * b for a, b in zip(s.normalize(boden, 1.0), s.normalize(reiben, 1.0))]
    x = auf_rms(stimme, 1.0, 2.0, -12.0)
    s.add_into(x, auf_rms(boden, 1.0, 2.0, -22.0))
    x = raum(x, 0.16, 0.5, 0.0, 3)[:n]
    return s.mul(x, huelle_ruf(n))


def a_auftauchen():
    """Erde bricht auf: dumpfer Stoss, dann ein kurzer Schwall ungleicher Brocken."""
    rng = random.Random(15672)
    n = s.n_of(0.62)
    stoss = s.mul(s.lp1(s.lp1(s.white(n, rng), 520.0), 520.0), s.env_ad(n, 0.002, 0.055))
    wumms = s.mul(s.osc_sine(gleiten(n, 96.0, 52.0, 0.1)), s.env_ad(n, 0.003, 0.07))
    zeiten = [(0.0, 1.0), (0.008, 0.9), (0.019, 0.8)]
    zeiten += [(rng.uniform(0.0, 0.34) ** 1.6 / 0.34 ** 0.6, rng.uniform(0.4, 1.0)) for _ in range(70)]
    brocken = koerner(n, rng, [(t, g * math.exp(-t / 0.16)) for t, g in zeiten], 260.0, 2300.0)
    bett = s.hp1(s.lp1(s.lp1(s.white(n, rng), 1400.0), 1400.0), 180.0)
    bett = s.mul(s.normalize(bett, 1.0), s.env_ad(n, 0.004, 0.15))
    x = s.normalize(stoss, 0.9)
    s.add_into(x, bett, 0, 0.7)
    s.add_into(x, wumms, 0, 0.55)
    s.add_into(x, s.normalize(brocken, 1.0), 0, 1.0)
    return raum(x, 0.18, 0.45, 0.0, 4)[:n]


# ---------- B "Eisen" ----------
TEILTOENE = ((1.0, 0.8), (1.47, 0.75), (2.09, 1.0), (2.56, 0.7), (3.39, 0.75), (4.17, 0.5), (5.43, 0.35))
B_VON = 207.0
B_BIS = B_VON * 2 ** (4 / 12)    # eine grosse Terz aufwaerts


def puls(n, von=3.4, bis=13.0, tiefe=0.4):
    """Pulsen, das schneller wird (Phase aufsummiert), beginnt und endet auf einem Gipfel."""
    out = s.zeros(n)
    ph = 0.0
    for i in range(n):
        u = min(1.0, i / SR / T_RUF)
        ph += (von + (bis - von) * u ** 1.4) / SR
        out[i] = 1.0 - tiefe * (0.5 - 0.5 * math.cos(2.0 * math.pi * ph))
    return out


def b_ankuendigung():
    rng = random.Random(15673)
    n = s.n_of(T_RUF + AUSLAUF + RUHE)
    grund = gleiten(n, B_VON, B_BIS)
    rausch = s.white(n, rng)
    eisen = s.zeros(n)
    for k, (faktor, pegel) in enumerate(TEILTOENE):
        f = [v * faktor for v in grund]
        ton = s.osc_sine(f)
        rieb = s.normalize(s.svf(rausch, f, 45.0, "bp"), 1.0)     # gestrichenes Metall: Rauschen auf der Resonanz
        flirr = s.smooth_noise(n, 6.0 + k, rng)
        for i in range(n):
            eisen[i] += pegel * (0.6 * ton[i] + 1.5 * rieb[i]) * (1.0 + 0.12 * flirr[i])
    spitze = max(map(abs, eisen))
    eisen = [math.tanh(1.8 * v / spitze) for v in eisen]
    eisen = s.mul(eisen, puls(n))
    groll = s.lp1(s.lp1(s.white(n, rng), 150.0), 150.0)
    groll = [a + 0.6 * b for a, b in zip(s.normalize(groll, 1.0), s.sine(n, 55.0))]
    x = auf_rms(eisen, 1.0, 2.0, -12.0)
    s.add_into(x, auf_rms(groll, 1.0, 2.0, -23.0))
    x = raum(x, 0.14, 0.5, 0.0, 5)[:n]
    return s.mul(x, huelle_ruf(n))


def b_auftauchen():
    """Kurzer Eisenschlag auf den Toenen des Endes, dazu etwas Geroell."""
    rng = random.Random(15674)
    n = s.n_of(0.62)
    x = s.zeros(n)
    for k, (faktor, pegel) in enumerate(TEILTOENE):
        tau = 0.13 / (1.0 + 0.28 * k)
        s.add_into(x, s.mul(s.sine(n, B_BIS * faktor, rng.uniform(0, 6.28)), s.env_ad(n, 0.0008, tau)), 0, pegel * 0.34)
    schlag = s.mul(s.svf(s.white(n, rng), 1400.0, 0.8, "bp"), s.env_ad(n, 0.0005, 0.012))
    s.add_into(x, s.normalize(schlag, 1.0), 0, 0.9)
    wumms = s.mul(s.osc_sine(gleiten(n, 130.0, 70.0, 0.08)), s.env_ad(n, 0.002, 0.05))
    s.add_into(x, wumms, 0, 0.6)
    brocken = koerner(n, rng, [(t, math.exp(-t / 0.13)) for t, _ in dichte_zeiten(rng, 0.02, 0.34, 130.0, 25.0)],
                      300.0, 1900.0)
    s.add_into(x, s.normalize(brocken, 1.0), 0, 0.55)
    return raum(x, 0.2, 0.45, 0.0, 6)[:n]


# ---------- Abschluss ----------
def rand(x, aus_ms):
    """Gleichanteil und Trittschall weg, Raender auf null."""
    x = s.svf(x, 35.0, 0.707, "hp")
    return s.fade_edges(x, 2.0, aus_ms)


def pegeln(pfad, x, ziel):
    """Auf die Lautheit `ziel` (lauteste 400 ms) schreiben; Spitzen ueber -1,5 dBFS werden weich gerundet."""
    x = s.normalize(x, 0.5)
    s.write_wav(pfad, [x])
    antrieb = 1.0
    for _ in range(8):
        ist = momentan_neu(pfad)
        x = s.scale(x, s.lin(ziel - ist))
        spitze = max(map(abs, x))
        grenze = s.lin(-1.5)
        if spitze > grenze:
            knie = grenze * 0.6
            x = [v if abs(v) <= knie else math.copysign(knie + (grenze - knie) * math.tanh((abs(v) - knie) / (grenze - knie)), v)
                 for v in x]
        s.write_wav(pfad, [x])
        if abs(momentan_neu(pfad) - ziel) <= 0.2:
            break
    return momentan_neu(pfad)


def momentan_neu(pfad):
    from spielmix import _GEMESSEN
    _GEMESSEN.pop(str(pfad), None)
    return momentan(pfad)[0]


KLAENGE = (
    ("a-1-ankuendigung", a_ankuendigung, ZIEL_ANKUENDIGUNG, 8.0),
    ("a-2-auftauchen", a_auftauchen, ZIEL_AUFTAUCHEN, 140.0),
    ("b-1-ankuendigung", b_ankuendigung, ZIEL_ANKUENDIGUNG, 8.0),
    ("b-2-auftauchen", b_auftauchen, ZIEL_AUFTAUCHEN, 140.0),
)


def main():
    nur = sys.argv[1:]
    for name, bau, ziel, aus_ms in KLAENGE:
        if nur and not any(name.startswith(k) for k in nur):
            continue
        pfad = HIER / f"{name}.wav"
        lufs = pegeln(pfad, rand(bau(), aus_ms), ziel)
        print(f"{name}: {lufs:.1f} LUFS (lauteste 400 ms), Spitze {momentan(pfad)[2]:.1f} dBFS", flush=True)
    summen = [f"{hashlib.sha256(p.read_bytes()).hexdigest()}  {p.name}" for p in sorted(HIER.glob("[ab]-*.wav"))]
    (HIER / "wav.sha256").write_text("\n".join(summen) + "\n", encoding="ascii", newline="\n")


if __name__ == "__main__":
    main()
