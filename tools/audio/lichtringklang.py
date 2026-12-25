"""Klänge des Lichtrings des Gruftwächters (Issue #1608): Fassung A der Hörprobe aus #1332, "Stein und Eisen".

Die Synthese ist die von Satz A aus design/proben/audio/flaechenangriff-klang-1332/bauen.py (Commit 97839205 auf
chore/flaechenangriff-klang-probe-1332), Zeile für Zeile übernommen, ohne die nicht gewählten Sätze und Dämpfungen. Fester
Seed, zwei Läufe sind bitgleich. Es schreibt nach assets/audio/:
  lichtring-ankuendigung.wav  Stabstoß bei 0, Schwellen mit Gipfel bei 1,2 s (SoundBoard.RingWarningPeakSeconds), bis 1,45 s
  lichtring-ausloesung.wav    der tiefe Boller, mit dem der Ring hinausgeht
  lichtring-heilung.wav       die weiche Quinte der Heilung
Gegenüber der Probe sind alle drei um dieselben VERSTAERKUNG_DB lauter; Gestalt und Verhältnis zueinander bleiben. Grund:
Im Spiel (mal Master 0,7) lag die Ankündigung bei -25,9 LUFS (lauteste 400 ms) und damit unter jeder anderen Ansage eines
Gegners (-18,5 bis -23,0; gemessen mit tools/audio/spielmix.py). Bei #1582 werden sie mit allen übrigen 4 dB leiser.

Aufruf (aus dem Repository-Stamm), danach die Prüfsummen neu schreiben:
    python -B tools/audio/lichtringklang.py
    python tools/models/checksums.py
Nachweis gegen die abgenommene Probe: --vergleichen <Ordner mit a-1-…, a-2-…, a-3-….wav> baut ohne die Verstärkung in
tmp/lichtring-vergleich/ und vergleicht Byte für Byte; es schreibt nichts nach assets/.
"""
import math
import random
import sys
from pathlib import Path

import synth as s

STAMM = Path(__file__).resolve().parents[2]
AUDIO = STAMM / "assets" / "audio"
VERGLEICH = STAMM / "tmp" / "lichtring-vergleich"

VERSTAERKUNG_DB = 3.0
SR = s.SR
T_RING = 1.2     # Gipfel der Ankündigung
LEN_ANK = 1.45
LEN_RING = 1.30
LEN_HEIL = 0.80


def sinus_fall(n, f0, f1, tau_f, tau_a, attack=0.002):
    """Sinus mit fallender Tonhöhe (Phase aufsummiert), exponentielle Hülle."""
    out, ph = [0.0] * n, 0.0
    na = max(1, int(attack * SR))
    for i in range(n):
        t = i / SR
        f = f1 + (f0 - f1) * math.exp(-t / tau_f)
        ph += 2 * math.pi * f / SR
        a = min(1.0, i / na)
        out[i] = math.sin(ph) * math.exp(-t / tau_a) * (0.5 - 0.5 * math.cos(math.pi * a))
    return out


def modus(n, f, tau, attack=0.001):
    na = max(1, int(attack * SR))
    w = 2 * math.pi * f / SR
    return [math.sin(w * i) * math.exp(-i / SR / tau) * min(1.0, i / na) for i in range(n)]


def rausch_huelle(rng, n, fc, tau, attack=0.001, pole=2):
    r = s.white(n, rng)
    for _ in range(pole):
        r = s.lp1(r, fc)
    return s.mul(r, s.env_ad(n, attack, tau))


def stoss(rng, dauer, f_bass, tau_bass, f_rausch, tau_rausch, g_rausch, modi, klick=None):
    """Stab auf Stein: Bass-Sinus, tiefes Rauschen, Resonanzen, optional kurzer Holz/Eisen-Klick (fc, tau, gain)."""
    n = int(dauer * SR)
    out = sinus_fall(n, f_bass * 1.8, f_bass, 0.03, tau_bass)
    r = rausch_huelle(rng, n, f_rausch, tau_rausch, pole=3)
    out = [o + v * g_rausch * 3.0 for o, v in zip(out, r)]
    for f, tau, g in modi:
        s.add_into(out, modus(n, f, tau), 0, g)
    if klick:
        fc, tau, g = klick
        k = s.svf(s.white(n, rng), fc, 1.2, "bp")
        k = s.mul(k, s.env_ad(n, 0.0005, tau))
        s.add_into(out, k, 0, g)
    return out


def schwellen(n, t_gipfel, ende=None, expo=2.2):
    """Hüllkurve: wächst mit (t/t_gipfel)^expo bis zum Gipfel, danach Kosinus-Ausklang bis `ende`."""
    out = [0.0] * n
    ng = int(t_gipfel * SR)
    ne = int((ende or T_RING + 0.12) * SR)
    for i in range(min(n, ng)):
        out[i] = (i / ng) ** expo
    for i in range(ng, min(n, ne)):
        out[i] = 0.5 + 0.5 * math.cos(math.pi * (i - ng) / (ne - ng))
    return out


def kurzraum(x, mix=0.16, rt60=0.55, tail=0.25, seed=1):
    """Kurzer kalter Raum: nur ein wenig Hall, dunkel."""
    wet = s.reverb(x, rt60, size=0.9, damp_hz=2500.0, tail=tail, seed=seed)
    out = s.pad(x, len(wet))
    return [a + b * mix for a, b in zip(out, wet)]


def abschluss(x, laenge, spitze_db, fade_aus=0.12):
    """Gleichanteil weg, auf Dateilänge, Ränder blenden, Spitze setzen."""
    x = s.pad(x, s.n_of(laenge))
    x = s.hp1(x, 25.0)
    x = s.fade_edges(x, 2.0, fade_aus * 1000.0)
    return s.normalize(x, s.lin(spitze_db))


def ankuendigung(db):
    rng = random.Random(1001)
    n = s.n_of(LEN_ANK)
    st = stoss(rng, 0.55, 62, 0.13, 800, 0.05, 0.8, [(118, 0.09, 0.35), (190, 0.05, 0.2)], klick=(1500, 0.008, 0.25))
    st = kurzraum(st, 0.2)
    out = s.pad(st, n)
    # Schwellen: Sinus 48 -> 96 Hz (Oktave aufwärts), dazu dessen Oktave fest, dazu dunkles Rauschen, das aufgeht
    f = s.curve(n, [(0, 48), (T_RING, 96), (LEN_ANK, 96)])
    sw = s.osc_sine(f)
    sw2 = s.osc_sine([2 * v for v in f])
    body = [a + 0.35 * b for a, b in zip(sw, sw2)]
    fc = s.curve(n, [(0, 300), (T_RING, 2000), (LEN_ANK, 2000)])
    r = s.hp1(s.svf(s.white(n, rng), fc, 0.8, "lp"), 350.0)
    h = schwellen(n, T_RING)
    sw_all = s.mul([a + 3.5 * b for a, b in zip(body, r)], h)
    s.add_into(out, sw_all, 0, 0.38)
    return abschluss(out, LEN_ANK, -7.0 + db, 0.2)


def ausloesung(db):
    rng = random.Random(1002)
    n = s.n_of(LEN_RING)
    out = sinus_fall(n, 120, 42, 0.18, 0.28, attack=0.006)
    fc = s.curve(n, [(0, 200), (0.45, 1600), (LEN_RING, 500)])
    r = s.svf(s.white(n, rng), fc, 0.9, "lp")
    r = s.mul(r, s.env_points(n, [(0, 0), (0.12, 1.0), (0.4, 0.55), (0.9, 0.12), (LEN_RING, 0)]))
    r = s.hp1(r, 300.0)
    out = [a * 1.0 + b * 1.4 for a, b in zip(out, r)]
    s.add_into(out, modus(n, 96, 0.3), 0, 0.3)
    out = kurzraum(out, 0.2, seed=2)
    return abschluss(out, LEN_RING, -8.5 + db, 0.3)


def heilung(db):
    n = s.n_of(LEN_HEIL)
    f = s.curve(n, [(0, 392), (0.28, 588), (LEN_HEIL, 588)])
    g1 = s.osc_sine(f)
    g2 = s.osc_sine([2 * v for v in f])
    g3 = s.osc_sine([3 * v for v in f])
    x = [a + 0.28 * b + 0.07 * c for a, b, c in zip(g1, g2, g3)]
    h = s.env_points(n, [(0, 0), (0.05, 1.0), (0.3, 0.7)])
    h = [h[i] * math.exp(-max(0.0, i / SR - 0.3) / 0.16) for i in range(n)]
    return abschluss(s.mul(x, h), LEN_HEIL, -13.0 + db, 0.2)


KLAENGE = (
    ("lichtring-ankuendigung", "a-1-ankuendigung", ankuendigung),
    ("lichtring-ausloesung", "a-2-ausloesung", ausloesung),
    ("lichtring-heilung", "a-3-heilung", heilung),
)


def main():
    if "--vergleichen" in sys.argv:
        probe = Path(sys.argv[sys.argv.index("--vergleichen") + 1])
        VERGLEICH.mkdir(parents=True, exist_ok=True)
        ungleich = 0
        for _, alt, bauen in KLAENGE:
            ziel = VERGLEICH / (alt + ".wav")
            s.write_wav(ziel, [bauen(0.0)])
            gleich = ziel.read_bytes() == (probe / (alt + ".wav")).read_bytes()
            ungleich += not gleich
            print(alt, "byte-gleich zur Probe" if gleich else "WEICHT AB")
        sys.exit(1 if ungleich else 0)

    for name, _, bauen in KLAENGE:
        s.write_wav(AUDIO / (name + ".wav"), [bauen(VERSTAERKUNG_DB)])
        print(name, "geschrieben")


if __name__ == "__main__":
    main()
