#!/usr/bin/env python3
"""Flaechenangriff des Gruftwaechters (#1332): drei Saetze A, B, C zu je drei Klaengen plus Folge-Datei.

Aufruf: python bauen.py [Zielordner]   (Standard: Ordner dieses Skripts)
Nur Python-Standardbibliothek und tools/audio/synth.py. Fester Seed, zwei Laeufe sind bitgleich.

Zeitplan im Spiel (vorlaeufig, #1332): Stabstoss bei 0 s, Lichtring bei 1,2 s, Heilung eines Verbuendeten
etwa 0,45 s nach dem Ring (die Welle braucht Zeit bis zum Verbuendeten). Die Folge-Dateien legen die drei
Einzeldateien genau so uebereinander.

A  Stein und Eisen: dumpfer Stoss, tiefes Anschwellen, tiefer Boller als Ring, Heilung als weiche Quinte.
B  Chorlicht: Holzklopfen, Tonhoehenfahrt eines hellen Vokals (Quarte), Ring als Chor-Bluete, Heilung als Quinte oben.
C  Glut: Eisenspitze auf Stein, flackerndes Rauschen als Anschwellen, Ring als Flammenstoss, Heilung als warmes Leuchten.
"""
import math
import random
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parents[3] / "tools" / "audio"))
import synth as s  # noqa: E402

SR = s.SR
T_RING = 1.2     # Ankuendigung bis Ring
T_HEIL = 0.45    # Ring bis Heilung
LEN_ANK = 1.45   # Datei: Stoss bei 0, Schwellen-Gipfel bei 1,2 s, Ausklang bis 1,45 s
LEN_RING = 1.30
LEN_HEIL = 0.80

# Daempfung (Nacharbeit A, #1332; uebertragen von J-a/J-b/J-c aus #1262): Faktor fuer die Obertoene (Teiltoene 2 und 3,
# Oktav-Dopplung des Anschwellens), Frequenzverhaeltnis fuer alle Rausch-/Klick-Grenzen, Grenzfrequenz eines 2-poligen
# Tiefpasses auf jedem Klang (Hz), Mindest-Anstieg in s, Pegel in dB gegenueber A. Standard = unveraendert.
# J-b: Teiltoene 45 %, 2800 statt 5300 Hz (Verhaeltnis .53), Anstieg 16 statt 9 ms, 1 dB leiser.
DAMP = {"aa": (.70, .72, 3800, .012, -0.5),
        "ab": (.45, .53, 2800, .016, -1.0),
        "ac": (.25, .38, 2000, .022, -2.0)}
SW = {"aa": 1.0, "ab": 1.0, "ac": 1.2}  # ac: Anschwellen +1,6 dB, sonst entsteht im Tal bei 0,5 s ein zweiter Einsatz (Regel 2)
D = {"sw": 1.0, "dauer": 0.0, "k": 1.0, "r": 1.0, "cut": None, "att": 0.0, "db": 0.0}


def daempfen(key):
    k, r, cut, att, db = DAMP[key] if key else (1.0, 1.0, None, 0.0, 0.0)
    D.update(k=k, r=r, cut=cut, att=att, db=db, dauer=0.0, sw=SW.get(key, 1.0))


# ---------- Bausteine ----------
def sinus_fall(n, f0, f1, tau_f, tau_a, attack=0.002):
    attack = max(attack, D["att"]) if D["cut"] else attack
    """Sinus mit fallender Tonhoehe (Phase aufsummiert), exponentielle Huelle."""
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
    attack = max(attack, D["att"]) if D["cut"] else attack
    na = max(1, int(attack * SR))
    w = 2 * math.pi * f / SR
    return [math.sin(w * i) * math.exp(-i / SR / tau) * min(1.0, i / na) for i in range(n)]


def rausch_huelle(rng, n, fc, tau, attack=0.001, pole=2):
    attack = max(attack, D["att"]) if D["cut"] else attack
    fc = fc * D["r"]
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
        k = s.svf(s.white(n, rng), fc * D["r"], 1.2, "bp")
        k = s.mul(k, s.env_ad(n, max(0.0005, D["att"]) if D["cut"] else 0.0005, tau))
        s.add_into(out, k, 0, g)
    return out


def schwellen(n, t_gipfel, ende=None, expo=2.2):
    """Huellkurve: waechst mit (t/t_gipfel)^expo bis zum Gipfel, danach Kosinus-Ausklang bis `ende`."""
    out = [0.0] * n
    ng = int(t_gipfel * SR)
    ne = int((ende or T_RING + 0.12) * SR)
    for i in range(min(n, ng)):
        out[i] = (i / ng) ** expo
    for i in range(ng, min(n, ne)):
        out[i] = 0.5 + 0.5 * math.cos(math.pi * (i - ng) / (ne - ng))
    return out


def fahrt(n, punkte):
    return s.curve(n, punkte)


def vokal(n, f0_kurve, formanten, vib_hz=4.5, vib_tiefe=0.004, oberton=10):
    """Heller Vokal: Obertonreihe mit festen Verhaeltnissen (kein Schweben), Formant-Formung, Vibrato mit
    aufsummierter Phase."""
    out = [0.0] * n
    ph = 0.0
    for i in range(n):
        t = i / SR
        f = f0_kurve[i] * (1.0 + vib_tiefe * math.sin(2 * math.pi * vib_hz * t))
        ph += f / SR
        if ph >= 1.0:
            ph -= 1.0
        v = 0.0
        for h in range(1, oberton + 1):
            fh = f * h
            if fh > 6000:
                break
            g = 1.0 / h
            for fc, bw, ga in formanten:
                g += ga * math.exp(-((fh - fc) / bw) ** 2)
            v += g * math.sin(2 * math.pi * ph * h)
        out[i] = v
    return out


def kurzraum(x, mix=0.16, rt60=0.55, tail=0.25, seed=1):
    """Kurzer kalter Raum: nur ein wenig Hall, dunkel."""
    wet = s.reverb(x, rt60, size=0.9, damp_hz=2500.0 * D["r"], tail=tail, seed=seed)
    out = s.pad(x, len(wet))
    return [a + b * mix for a, b in zip(out, wet)]


def abschluss(x, laenge, spitze_db, fade_aus=0.12):
    """Gleichanteil weg, auf Dateilaenge, Raender blenden, Spitze setzen."""
    x = s.pad(x, s.n_of(laenge))
    if D["cut"]:
        x = s.lp1(s.lp1(x, D["cut"]), D["cut"])
        spitze_db += D["db"]
    x = s.hp1(x, 25.0)
    x = s.fade_edges(x, 2.0, fade_aus * 1000.0)
    return s.normalize(x, s.lin(spitze_db))


# ---------- Satz A: Stein und Eisen ----------
def ank_a():
    rng = random.Random(1001)
    n = s.n_of(LEN_ANK)
    st = stoss(rng, 0.55, 62, 0.13, 800, 0.05, 0.8, [(118, 0.09, 0.35), (190, 0.05, 0.2)], klick=(1500, 0.008, 0.25))
    st = kurzraum(st, 0.2)
    out = s.pad(st, n)
    # Schwellen: Sinus 48 -> 96 Hz (Oktave aufwaerts), dazu dessen Oktave fest, dazu dunkles Rauschen, das aufgeht
    f = fahrt(n, [(0, 48), (T_RING, 96), (LEN_ANK, 96)])
    sw = s.osc_sine(f)
    sw2 = s.osc_sine([2 * v for v in f])
    body = [a + 0.35 * D["k"] * b for a, b in zip(sw, sw2)]
    fc = fahrt(n, [(0, 300), (T_RING, 2000 * D["r"]), (LEN_ANK, 2000 * D["r"])])
    r = s.hp1(s.svf(s.white(n, rng), fc, 0.8, "lp"), 350.0)
    h = schwellen(n, T_RING)
    sw_all = s.mul([a + 3.5 * b for a, b in zip(body, r)], h)
    s.add_into(out, sw_all, 0, 0.38 * D["sw"])
    return abschluss(out, LEN_ANK, -7.0, 0.2)


def ring_a():
    rng = random.Random(1002)
    n = s.n_of(LEN_RING)
    out = sinus_fall(n, 120, 42, 0.18, 0.28, attack=0.006)
    fc = fahrt(n, [(0, 200), (0.45, 1600 * D["r"]), (LEN_RING, 500)])
    r = s.svf(s.white(n, rng), fc, 0.9, "lp")
    r = s.mul(r, s.env_points(n, [(0, 0), (0.12, 1.0), (0.4, 0.55), (0.9, 0.12), (LEN_RING, 0)]))
    r = s.hp1(r, 300.0)
    out = [a * 1.0 + b * 1.4 for a, b in zip(out, r)]
    s.add_into(out, modus(n, 96, 0.3), 0, 0.3)
    out = kurzraum(out, 0.2, seed=2)
    return abschluss(out, LEN_RING, -8.5, 0.3)


def heil_a():
    n = s.n_of(LEN_HEIL)
    f = fahrt(n, [(0, 392), (0.28, 588), (LEN_HEIL, 588)])
    g1 = s.osc_sine(f)
    g2 = s.osc_sine([2 * v for v in f])
    g3 = s.osc_sine([3 * v for v in f])
    x = [a + 0.28 * D["k"] * b + 0.07 * D["k"] * c for a, b, c in zip(g1, g2, g3)]
    h = s.env_points(n, [(0, 0), (0.05, 1.0), (0.3, 0.7)])
    h = [h[i] * math.exp(-max(0.0, i / SR - 0.3) / 0.16) for i in range(n)]
    return abschluss(s.mul(x, h), LEN_HEIL, -13.0, 0.2)


# ---------- Satz B: Chorlicht ----------
FORM_AH = [(800, 220, 1.6), (1200, 260, 1.0)]


def ank_b():
    rng = random.Random(2001)
    n = s.n_of(LEN_ANK)
    st = stoss(rng, 0.5, 92, 0.05, 1200, 0.03, 0.6, [(140, 0.05, 0.4), (262, 0.04, 0.3), (410, 0.03, 0.15)],
               klick=(1900, 0.006, 0.45))
    st = kurzraum(st, 0.15, rt60=0.45, seed=3)
    out = s.pad(st, n)
    f0 = fahrt(n, [(0, 130), (T_RING, 174), (LEN_ANK, 174)])  # Quarte aufwaerts, eine gleichfoermige Fahrt
    v = vokal(n, f0, FORM_AH)
    v = s.lp1(v, 3200.0)
    air = s.svf(s.white(n, rng), 1500.0, 1.0, "bp")
    sw = [a + 0.05 * b for a, b in zip(v, air)]
    h = schwellen(n, T_RING, expo=2.0)
    sw = s.mul(sw, h)
    sw = s.scale(sw, 0.68 / max(max(abs(q) for q in sw), 1e-9))
    s.add_into(out, sw, 0, 1.0)
    return abschluss(out, LEN_ANK, -7.0, 0.2)


def ring_b():
    rng = random.Random(2002)
    n = s.n_of(LEN_RING)
    # Chor-Bluete: Vokal auf 174 Hz (Ende der Ankuendigung), bluehend, plus Quinte und Oktave mit festem Verhaeltnis
    x = [0.0] * n
    for ratio, g in ((1.0, 1.0), (1.5, 0.55), (2.0, 0.4)):
        f0 = [174.0 * ratio] * n
        s.add_into(x, vokal(n, f0, FORM_AH, vib_tiefe=0.003), 0, g)
    x = s.lp1(x, 2400.0)
    h = s.env_points(n, [(0, 0), (0.09, 1.0), (0.35, 0.75), (LEN_RING, 0)])
    h = [h[i] * math.exp(-max(0.0, i / SR - 0.35) / 0.3) for i in range(n)]
    x = s.mul(x, h)
    x = s.scale(x, 1.0 / max(max(abs(q) for q in x), 1e-9))
    th = sinus_fall(n, 130, 58, 0.1, 0.18, attack=0.004)
    air = s.mul(s.svf(s.white(n, rng), fahrt(n, [(0, 800), (0.3, 2600), (LEN_RING, 1200)]), 0.8, "bp"),
                s.env_points(n, [(0, 0), (0.08, 1.0), (0.5, 0.2), (LEN_RING, 0)]))
    out = [a * 0.8 + b * 0.7 + c * 0.35 for a, b, c in zip(x, th, air)]
    out = kurzraum(out, 0.2, seed=4)
    return abschluss(out, LEN_RING, -7.5, 0.3)


def heil_b():
    n = s.n_of(LEN_HEIL)
    f = fahrt(n, [(0, 523), (0.2, 554), (LEN_HEIL, 554)])
    a1 = s.osc_sine(f)
    a2 = s.osc_sine([1.5 * v for v in f])
    a3 = s.osc_sine([3.0 * v for v in f])
    x = [p + 0.6 * q + 0.1 * r for p, q, r in zip(a1, a2, a3)]
    h = s.env_points(n, [(0, 0), (0.07, 1.0), (0.2, 0.85)])
    h = [h[i] * math.exp(-max(0.0, i / SR - 0.2) / 0.17) for i in range(n)]
    return abschluss(s.mul(x, h), LEN_HEIL, -13.0, 0.2)


# ---------- Satz C: Glut ----------
def flackern(rng, n, rate_hz=14.0, tiefe=0.45):
    """Langsam schwankende Verstaerkung 1-tiefe..1 (Flammenflackern), glatt."""
    f = s.smooth_noise(n, rate_hz, rng)
    return [1.0 - tiefe + tiefe * (0.5 + 0.5 * v) for v in f]


def ank_c():
    rng = random.Random(3001)
    n = s.n_of(LEN_ANK)
    st = stoss(rng, 0.5, 85, 0.08, 1000, 0.04, 0.7, [(230, 0.06, 0.22), (330, 0.04, 0.12)],
               klick=(2400, 0.007, 0.55))
    st = s.lp1(st, 5000.0)
    st = kurzraum(st, 0.18, rt60=0.5, seed=5)
    out = s.pad(st, n)
    fc = fahrt(n, [(0, 220), (T_RING, 1800), (LEN_ANK, 1800)])
    r = s.svf(s.white(n, rng), fc, 1.1, "bp")
    r = s.mul(r, flackern(rng, n))
    gl = s.osc_sine(fahrt(n, [(0, 70), (T_RING, 105), (LEN_ANK, 105)]))
    sw = [1.6 * a + 0.22 * b for a, b in zip(r, gl)]
    sw = s.mul(sw, schwellen(n, T_RING, expo=2.0))
    sw = s.scale(sw, 0.5 / max(max(abs(q) for q in sw), 1e-9))
    s.add_into(out, sw, 0, 0.75)
    return abschluss(out, LEN_ANK, -7.0, 0.2)


def ring_c():
    rng = random.Random(3002)
    n = s.n_of(LEN_RING)
    fc = fahrt(n, [(0, 350), (0.22, 3000), (LEN_RING, 600)])
    r = s.svf(s.white(n, rng), fc, 0.8, "lp")
    r = s.mul(r, s.env_points(n, [(0, 0), (0.06, 1.0), (0.3, 0.6), (0.8, 0.15), (LEN_RING, 0)]))
    r = s.mul(r, flackern(rng, n, 18.0, 0.3))
    th = sinus_fall(n, 105, 50, 0.12, 0.2, attack=0.004)
    r = s.hp1(r, 300.0)
    out = [a * 2.0 + b * 0.8 for a, b in zip(r, th)]
    out = kurzraum(out, 0.2, seed=6)
    return abschluss(out, LEN_RING, -7.5, 0.3)


def heil_c():
    rng = random.Random(3003)
    n = s.n_of(LEN_HEIL)
    f = fahrt(n, [(0, 262), (0.3, 392), (LEN_HEIL, 392)])
    a1 = s.osc_sine(f)
    a2 = s.osc_sine([2 * v for v in f])
    a3 = s.osc_sine([3 * v for v in f])
    x = [p + 0.4 * q + 0.12 * r for p, q, r in zip(a1, a2, a3)]
    air = s.svf(s.white(n, rng), 1400.0, 1.0, "bp")
    x = [p + 0.03 * q for p, q in zip(x, air)]
    h = s.env_points(n, [(0, 0), (0.14, 1.0), (0.32, 0.8)])
    h = [h[i] * math.exp(-max(0.0, i / SR - 0.32) / 0.17) for i in range(n)]
    return abschluss(s.mul(x, h), LEN_HEIL, -13.0, 0.2)


SAETZE = {
    "A": (ank_a, ring_a, heil_a),
    "B": (ank_b, ring_b, heil_b),
    "C": (ank_c, ring_c, heil_c),
}
NAMEN = ("1-ankuendigung", "2-ausloesung", "3-heilung")
DATEIEN_FOLGE = (0.0, T_RING, T_RING + T_HEIL)


def folge(teile):
    laenge = max(t0 + len(x) / SR for t0, x in zip(DATEIEN_FOLGE, teile)) + 0.1
    out = [0.0] * s.n_of(laenge)
    for t0, x in zip(DATEIEN_FOLGE, teile):
        s.add_into(out, x, s.n_of(t0), 1.0)
    return out


def main():
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    ziel = Path(args[0]) if args else HERE
    ziel.mkdir(parents=True, exist_ok=True)
    if "--daempfung" in sys.argv:  # nur Satz A, drei gedaempfte Fassungen aa, ab, ac
        for key in DAMP:
            daempfen(key)
            teile = []
            for name, fn in zip(NAMEN, SAETZE["A"]):
                x = fn()
                teile.append(x)
                s.write_wav(ziel / ("%s-%s.wav" % (key, name)), [x])
            s.write_wav(ziel / ("%s-folge.wav" % key), [folge(teile)])
            print("Daempfung", key, "gebaut")
        return
    for satz, bauer in SAETZE.items():
        teile = []
        for name, fn in zip(NAMEN, bauer):
            x = fn()
            teile.append(x)
            s.write_wav(ziel / ("%s-%s.wav" % (satz.lower(), name)), [x])
        s.write_wav(ziel / ("%s-folge.wav" % satz.lower()), [folge(teile)])
        print("Satz", satz, "gebaut")


if __name__ == "__main__":
    main()
