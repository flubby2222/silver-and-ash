#!/usr/bin/env python3
"""Hoerprobe #1523: Prop-Klaenge (Stein-Treffer, Sargstapel, Stroh, Eisen-Treffer, Kette, Gittertuer), je A und B.

Nur Python-Standardbibliothek, feste Seeds, zwei Laeufe sind bytegleich (wav.sha256). Aufruf:
    python design/proben/audio/prop-klang2-1523/bauen.py

Massstab sind die angenommenen Zerbrech-Klaenge aus #1458 (Aufbau Treffer/Bruch/Splitter, kurzer dunkler Raum,
lautestes 100-ms-Fenster). Uebernommene Bausteine:
  - Stein: ereignis() und griess() aus saeule-klang-605/r4 (vom Menschen abgenommener Saeulen-Klang)
  - Holz: korn() nach Astras grain() aus der Fassung C des Fasses (#1458, gewaehlt)
  - Raum und Abschluss wie zerbrechen-1458/bauen.py
Sample 0 jeder Datei ist der Beginn des Vorgangs (Treffer, Bruch, Schluessel, Anschwingen).
"""
import hashlib
import importlib.util
import math
import random
import struct
import sys
import wave
from pathlib import Path

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
REPO = HERE.parents[3]
sys.path.insert(0, str(REPO / "tools" / "audio"))
import synth as s  # noqa: E402

SR = s.SR
HOECHSTE_SPITZE = -3.5


def _saeule():
    pfad = HERE.parent / "saeule-klang-605" / "r4" / "bauen.py"
    spec = importlib.util.spec_from_file_location("saeule_r4", pfad)
    modul = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(modul)
    return modul


R4 = _saeule()


# ---------- Bausteine ----------
def leer(sekunden):
    return s.zeros(s.n_of(sekunden))


def lege(ziel, stueck, t, gain):
    """Stueck (auf Spitze 1 gebracht) bei Sekunde t mit Pegel gain einfuegen."""
    s.add_into(ziel, s.normalize(stueck, 1.0), s.n_of(t), gain)


def stoss(rng, dauer, f, q, mode, tau, attack=0.0006):
    n = s.n_of(dauer)
    return s.mul(s.svf(s.white(n, rng), f, q, mode), s.env_ad(n, attack, tau))


def moden(rng, teile, dauer, attack=0.0008, streu=0.03):
    """Gedaempfte, leicht verstimmte Sinus-Moden: teile = [(Hz, Abklingzeit s, Pegel)]."""
    n = s.n_of(dauer)
    out = s.zeros(n)
    for f, tau, g in teile:
        ton = s.sine(n, f * rng.uniform(1 - streu, 1 + streu), rng.uniform(0, 0.6))
        s.add_into(out, s.mul(ton, s.env_ad(n, attack, tau)), 0, g)
    return out


def wumms(f0, f1, tau, dauer, attack=0.002):
    n = s.n_of(dauer)
    freqs = [f1 + (f0 - f1) * math.exp(-i / SR / 0.03) for i in range(n)]
    return s.mul(s.osc_sine(freqs), s.env_ad(n, attack, tau))


def korn(rng, hz, decay, rise=0.35, fall=0.0):
    """Breites Rauschband ohne Tonhoehe (zwei Tiefpaesse, Gleichanteil weg), Zeiten in ms. Nach Astra (#1458)."""
    a = b = base = 0.0
    u = rng.uniform
    tau = decay * SR / 1000
    buf = []
    for i in range(int(7 * tau)):
        t = i / tau
        k = 1 - math.exp(-7 * hz / (SR * (1 + fall * t)))
        a += k * (u(-1, 1) - a)
        b += k * (a - b)
        base += 0.36 * k * (b - base)
        buf.append((b - base) * min(1, i * 1000 / (rise * SR)) * math.exp(-t))
    return s.normalize(buf, 1.0)


def raschel(rng, ziel, t0, dauer, anzahl, f_lo, f_hi, gain, schiefe=1.6, huelle_tau=None):
    """Viele winzige weiche Koerner (Stroh, Schleifen): Dichte vorn hoch, hinten duenn."""
    for _ in range(anzahl):
        u = rng.random() ** schiefe
        t = t0 + u * dauer
        n = s.n_of(rng.uniform(0.006, 0.022))
        k = s.svf(s.white(n, rng), rng.uniform(f_lo, f_hi), rng.uniform(0.9, 1.6), "bp")
        k = [v * math.sin(math.pi * i / n) ** 2 for i, v in enumerate(k)]
        g = rng.uniform(0.25, 1.0) ** 1.4 * (1.0 - 0.65 * u)
        if huelle_tau:
            g *= math.exp(-u * dauer / huelle_tau)
        s.add_into(ziel, k, s.n_of(t), gain * g)


def raum(x, rt60, mix, damp):
    """Kurzer dunkler Steinraum wie in #1458: zwei fruehe Reflexionen und ein knapper Hall."""
    n = len(x) + s.n_of(rt60)
    trocken = s.pad(x, n)
    s.add_into(trocken, s.lp1(x, damp), s.n_of(0.013), 0.18)
    s.add_into(trocken, s.lp1(x, damp * 0.7), s.n_of(0.029), 0.11)
    s.add_into(trocken, s.reverb(x, rt60, 0.8, damp, rt60, seed=5), 0, mix)
    return trocken


def lautestes(x):
    f = s.n_of(0.1)
    return max(math.sqrt(sum(v * v for v in x[i:i + f]) / f) for i in range(0, max(1, len(x) - f), f // 4))


def abschluss(x, ziel_db, fade_ms=110.0, hoechstens=None):
    """Trittschall weg, leise Enden abschneiden, auf das lauteste 100-ms-Fenster pegeln (wie #1458)."""
    x = s.svf(x, 45, 0.707, "hp")
    grenze = max(map(abs, x)) * s.lin(-42)
    letzte = max(i for i, v in enumerate(x) if abs(v) > grenze)
    x = s.pad(x, letzte + s.n_of(0.09))
    if hoechstens:
        x = x[:s.n_of(hoechstens)]
    x = s.normalize(s.fade_edges(x, 1.0, fade_ms), 1.0)
    drive = 0.8
    while True:
        y = [math.tanh(v * drive) / math.tanh(drive) for v in x]
        g = s.lin(ziel_db) / lautestes(y)
        if s.db(g) <= HOECHSTE_SPITZE or drive > 6.0:
            return s.scale(y, g)
        drive += 0.3


# ---------- Stein-Treffer (kein Bruch): keine Tonhoehe, Masse aus tiefem Rauschen ----------
def stein_a():
    """Stumpfer Schlag: ein schwerer Stoss, kurzes Griess, sonst nichts."""
    rng = random.Random(152301)
    R4.P = R4.PROFILE["ab"]
    x = leer(0.46)
    lege(x, R4.ereignis(rng, 1.5, 1.1), 0.0, 1.0)
    lege(x, korn(rng, 1500, 6, 0.3), 0.0, 0.55)
    lege(x, korn(rng, 210, 34, 1.2, 0.3), 0.0, 0.6)
    lege(x, R4.griess(rng, 0.34, 500, 2400, 1.0, R4.abfall(s.n_of(0.34), 0.1)), 0.008, 0.2)
    for t, g, gr in ((0.07, 0.16, 0.25), (0.15, 0.1, 0.3), (0.22, 0.06, 0.2)):
        lege(x, R4.ereignis(rng, gr, 1.0), t, g)
    return s.svf(raum(x, 0.18, 0.09, 2400), 3200, 0.707, "lp")


def stein_b():
    """Abplatzen: haerterer, hellerer Anschlag, dann einige Krumen, die unregelmaessig zu Boden fallen."""
    rng = random.Random(152302)
    R4.P = R4.PROFILE["ab"]
    x = leer(0.5)
    lege(x, R4.ereignis(rng, 0.8, 1.0), 0.0, 0.8)
    lege(x, korn(rng, 2100, 8, 0.2), 0.0, 0.85)
    lege(x, korn(rng, 420, 22, 0.8, 0.3), 0.0, 0.45)
    for t, g, gr in ((0.012, 0.42, 0.45), (0.031, 0.26, 0.3), (0.112, 0.33, 0.4), (0.139, 0.18, 0.25),
                     (0.171, 0.3, 0.55), (0.243, 0.2, 0.3), (0.258, 0.13, 0.2), (0.33, 0.12, 0.35)):
        lege(x, R4.ereignis(rng, gr, 1.0), t + rng.uniform(-0.008, 0.008), g)
    lege(x, R4.griess(rng, 0.3, 600, 2300, 1.0, R4.abfall(s.n_of(0.3), 0.09)), 0.02, 0.14)
    return s.svf(raum(x, 0.18, 0.08, 2600), 3600, 0.707, "lp")


# ---------- Sargstapel: grosses Holz, Aufbau wie das Fass ----------
def sargstapel_a():
    """Trocken wie das gewaehlte Fass, aber tiefer und in drei Schueben: Bruch, Stapel rutscht, stehender Sarg faellt."""
    rng = random.Random(152303)
    u = rng.uniform
    x = leer(1.02)

    def teil(t, f, breite, gewicht):
        lege(x, korn(rng, f, breite, u(0.4, 2.0), 0.16), t, gewicht * 0.88)
        lege(x, korn(rng, f * 1.7, breite * 0.6, 1.0, 0.4), t, gewicht * 0.38)
        for _ in range(9):
            lag = rng.random() ** 2 * 0.085
            lege(x, korn(rng, f * u(1.2, 4.0), u(1, 5)), t + lag, gewicht * u(0.07, 0.34) / (1 + lag * 60))

    lege(x, korn(rng, 120, 70, 1.6, 0.35), 0.0, 0.84)
    lege(x, korn(rng, 1000, 16, 0.25), 0.0, 0.54)
    lege(x, korn(rng, 1500, 8), 0.033, 0.8)
    lege(x, korn(rng, 215, 62, 2.0, 0.28), 0.033, 0.69)
    for _ in range(22):
        lag = 0.28 * rng.random() ** 1.8
        f = 1500 * u(0.45, 1.3)
        for k in range(1 + rng.randrange(5)):
            lege(x, korn(rng, f * u(0.7, 1.6), u(1, 4), 0.18), 0.035 + lag + k * u(0.001, 0.005),
                 u(0.24, 0.66) * math.exp(-lag / 0.28 * 1.8) / (1 + k * 0.5))
    for _ in range(34):   # Holz knirscht weiter, waehrend der Stapel kippt
        t = u(0.2, 0.46)
        lege(x, korn(rng, u(350, 1400), u(2, 7), 0.3), t, u(0.04, 0.13))
    teil(0.19, 190, 18, 0.5)    # oberer Sarg rutscht und schlaegt auf
    teil(0.27, 260, 12, 0.3)
    teil(0.45, 105, 34, 1.0)    # der stehende Sarg schlaegt zuletzt auf
    teil(0.47, 240, 14, 0.45)
    teil(0.60, 330, 10, 0.3)    # Deckel und Latten
    teil(0.68, 290, 9, 0.2)
    teil(0.76, 420, 8, 0.1)
    return raum(x, 0.3, 0.1, 2400)


def sargstapel_b():
    """Hohle Kisten: jeder Sarg klingt beim Aufschlag nach leerem Kasten, dazu Reissen und Latten."""
    rng = random.Random(152304)
    u = rng.uniform
    x = leer(1.02)

    def kasten(t, f, gewicht, tau=0.05):
        lege(x, moden(rng, [(f, tau, 1.0), (f * 1.57, tau * 0.75, 0.7), (f * 2.38, tau * 0.45, 0.4),
                            (f * 3.9, tau * 0.25, 0.2)], tau * 6), t, gewicht * 0.75)
        lege(x, korn(rng, f * 6, 12, 0.3), t, gewicht * 0.7)
        lege(x, korn(rng, f * 1.4, 40, 1.2, 0.3), t, gewicht * 0.6)

    kasten(0.0, 92, 0.9, 0.07)
    for t, g in ((0.033, 0.9), (0.052, 0.55), (0.071, 0.7), (0.104, 0.45)):
        lege(x, korn(rng, u(800, 1900), u(4, 9), 0.3), t, g)
    for _ in range(80):
        t = 0.035 + 0.26 * rng.random() ** 1.8
        lege(x, korn(rng, u(500, 2400), u(0.8, 3.0), 0.2), t, u(0.1, 0.45) * (1 - (t - 0.035) / 0.4))
    kasten(0.20, 128, 0.6)
    kasten(0.29, 171, 0.35, 0.03)
    for _ in range(30):   # Latten knirschen, waehrend der stehende Sarg kippt
        lege(x, korn(rng, u(350, 1500), u(2, 7), 0.3), u(0.27, 0.47), u(0.04, 0.12))
    kasten(0.46, 76, 1.0, 0.085)   # der stehende Sarg
    kasten(0.53, 140, 0.4, 0.04)
    for t, f, g in ((0.60, 310, 0.3), (0.66, 390, 0.22), (0.71, 270, 0.2), (0.79, 450, 0.1)):
        lege(x, korn(rng, f, 14, 0.5, 0.2), t, g)
        lege(x, moden(rng, [(f, 0.02, 1.0), (f * 1.62, 0.012, 0.5)], 0.1), t, g * 0.5)
    return raum(x, 0.3, 0.1, 2400)


# ---------- Strohbett zerfaellt: weiches Material, Aufbau Treffer/Bruch/Splitter ----------
def stroh_a():
    """Weich: dumpfer Stoss ins Stroh, das Stroh sackt raschelnd zusammen, zwei dumpfe Bretter."""
    rng = random.Random(152305)
    x = leer(0.86)
    lege(x, wumms(120, 66, 0.055, 0.3), 0.0, 0.7)
    lege(x, korn(rng, 380, 45, 3.0, 0.4), 0.0, 0.75)
    r = leer(0.86)
    raschel(rng, r, 0.0, 0.07, 45, 900, 3200, 1.0, 1.0)
    raschel(rng, r, 0.05, 0.66, 330, 700, 3600, 0.85, 1.8)
    lege(x, r, 0.0, 0.9)
    for t, f, g in ((0.2, 260, 0.5), (0.34, 200, 0.4)):
        lege(x, korn(rng, f, 24, 1.0, 0.3), t, g)
    return s.svf(raum(x, 0.2, 0.07, 2600), 4200, 0.707, "lp")


def stroh_b():
    """Gestell bricht: Bohlen knacken und kippen, das Stroh rutscht dahinter nach."""
    rng = random.Random(152306)
    u = rng.uniform
    x = leer(0.86)
    lege(x, korn(rng, 260, 45, 1.2, 0.35), 0.0, 0.8)
    lege(x, korn(rng, 1100, 10, 0.25), 0.0, 0.6)
    for t, g in ((0.033, 1.0), (0.06, 0.55), (0.094, 0.7)):
        lege(x, korn(rng, u(700, 1500), u(4, 9), 0.3), t, g)
    for _ in range(36):
        t = 0.035 + 0.18 * rng.random() ** 1.8
        lege(x, korn(rng, u(500, 2000), u(0.8, 3.0), 0.2), t, u(0.1, 0.35))
    for t, f, g in ((0.21, 240, 0.65), (0.27, 330, 0.4), (0.38, 180, 0.6), (0.52, 390, 0.18)):
        lege(x, korn(rng, f, 22, 0.6, 0.25), t, g)
        lege(x, moden(rng, [(f * 0.9, 0.03, 1.0), (f * 1.55, 0.018, 0.5)], 0.14), t, g * 0.35)
    r = leer(0.86)
    raschel(rng, r, 0.06, 0.62, 220, 700, 3000, 1.0, 1.4)
    lege(x, r, 0.0, 0.42)
    return s.svf(raum(x, 0.2, 0.07, 2600), 4000, 0.707, "lp")


# ---------- Eisen-Treffer: unharmonisch, kurz, oben beschnitten (kein helles Ding) ----------
def eisen_schlag(rng, f0, tau, teile=((1.0, 1.0, 1.0), (1.47, 0.8, 0.8), (2.09, 0.65, 0.6), (2.93, 0.45, 0.4),
                                     (4.11, 0.3, 0.2))):
    return moden(rng, [(f0 * v, tau * t, g) for v, t, g in teile], tau * 7, 0.0004, 0.015)


def eisen_a():
    """Massives Becken: ein schwerer, tiefer Eisenschlag, stumpf, kurzer Nachhall im Metall."""
    rng = random.Random(152307)
    x = leer(0.52)
    lege(x, eisen_schlag(rng, 196, 0.085), 0.0, 0.42)
    lege(x, eisen_schlag(rng, 233, 0.09), 0.0, 0.34)   # zwei Grundmoden: kein einzelner singender Ton
    lege(x, eisen_schlag(rng, 317, 0.075), 0.0, 0.34)
    lege(x, korn(rng, 700, 22, 0.4, 0.3), 0.0, 0.55)
    lege(x, korn(rng, 1400, 7, 0.2), 0.0, 0.85)
    lege(x, korn(rng, 260, 30, 1.0, 0.3), 0.0, 0.55)
    return s.svf(s.svf(raum(x, 0.18, 0.08, 2600), 2800, 0.707, "lp"), 4200, 0.707, "lp")


def eisen_b():
    """Gitterstaebe (Kaefig): harter Anschlag, die Staebe scheppern ein paar Mal kurz nach."""
    rng = random.Random(152308)
    x = leer(0.52)
    lege(x, korn(rng, 1900, 6, 0.15), 0.0, 1.0)
    lege(x, korn(rng, 300, 24, 0.8, 0.3), 0.0, 0.45)
    for t, f, tau, g in ((0.0, 410, 0.055, 0.85), (0.011, 527, 0.045, 0.6), (0.027, 348, 0.05, 0.5),
                         (0.058, 602, 0.03, 0.42), (0.083, 455, 0.034, 0.3), (0.127, 378, 0.032, 0.26),
                         (0.182, 560, 0.026, 0.17), (0.258, 430, 0.026, 0.11)):
        t += rng.uniform(0.0, 0.006)
        lege(x, eisen_schlag(rng, f, tau), t, g * 0.7)
        lege(x, korn(rng, 2000, 3, 0.15), t, g * 0.45)
    return s.svf(s.svf(raum(x, 0.18, 0.08, 2800), 3200, 0.707, "lp"), 4800, 0.707, "lp")


# ---------- Ketten: viele stumpfe Glieder, unregelmaessig ----------
def glied(rng, f, tau):
    out = moden(rng, [(f, tau, 1.0), (f * 1.53, tau * 0.7, 0.65), (f * 2.41, tau * 0.45, 0.35)], tau * 6, 0.0003, 0.06)
    s.add_into(out, korn(rng, min(f * 2.6, 2300), 2.2, 0.15), 0, 0.8)
    return out


def klirr(rng, ziel, t, anzahl, spanne, f_lo, f_hi, tau, gain):
    for i in range(anzahl):
        tt = t + (0 if i == 0 else spanne * rng.random() ** 1.3)
        g = gain * (1.0 if i == 0 else rng.uniform(0.2, 0.7))
        lege(ziel, glied(rng, rng.uniform(f_lo, f_hi), tau * rng.uniform(0.7, 1.4)), tt, g)


def kette_a():
    """Haengekette: schwer, angestossen, schwingt zweimal zurueck und wird leiser."""
    rng = random.Random(152309)
    x = leer(1.0)
    for t, n, g in ((0.0, 11, 1.0), (0.23, 7, 0.6), (0.47, 6, 0.38), (0.69, 4, 0.2)):
        klirr(rng, x, t, n, 0.13, 330, 920, 0.022, g)
    lege(x, korn(rng, 240, 36, 1.0, 0.3), 0.0, 0.4)
    for t in (rng.uniform(0.08, 0.8) for _ in range(26)):   # Glieder reiben zwischen den Schwuengen
        lege(x, glied(rng, rng.uniform(400, 1000), 0.008), t, 0.09 * (1.0 - t))
    return s.svf(raum(x, 0.24, 0.1, 2600), 3200, 0.707, "lp")


def kette_b():
    """Kerkerkette am Boden: die Kugel ruckt, die Glieder rasseln kurz ueber den Stein und liegen still."""
    rng = random.Random(152310)
    x = leer(0.78)
    lege(x, wumms(150, 78, 0.05, 0.25), 0.0, 0.5)
    lege(x, korn(rng, 330, 32, 0.8, 0.3), 0.0, 0.55)
    klirr(rng, x, 0.0, 9, 0.07, 520, 1350, 0.012, 0.85)
    klirr(rng, x, 0.09, 16, 0.3, 480, 1500, 0.01, 0.55)
    klirr(rng, x, 0.41, 5, 0.12, 560, 1200, 0.01, 0.3)
    r = leer(0.78)
    raschel(rng, r, 0.03, 0.42, 90, 500, 1700, 1.0, 1.1)
    lege(x, r, 0.0, 0.3)
    return s.svf(raum(x, 0.2, 0.08, 2400), 3000, 0.707, "lp")


# ---------- Gittertuer ----------
def reiben(rng, dauer, f_lo, f_hi, dichte, gain_bett=1.0):
    """Eisen gleitet: Rauschbett plus Koerner, Pegel folgt einer Anlauf-Auslauf-Kurve (wie beim Fallgitter)."""
    n = s.n_of(dauer)
    bett = s.svf(s.svf(s.white(n, rng), f_hi, 0.707, "lp"), f_lo, 0.707, "hp")
    wob = s.smooth_noise(n, 18, rng)
    out = [v * gain_bett * (0.55 + 0.45 * wob[i]) * math.sin(math.pi * (i + 1) / (n + 1)) ** 0.6 * 0.5
           for i, v in enumerate(bett)]
    for _ in range(int(dichte * dauer)):
        u = rng.random()
        m = s.n_of(rng.uniform(0.006, 0.02))
        k = s.svf(s.white(m, rng), rng.uniform(f_lo * 1.6, f_hi), 1.4, "bp")
        k = [v * math.sin(math.pi * i / m) for i, v in enumerate(k)]
        s.add_into(out, k, s.n_of(u * (dauer - 0.025)), rng.uniform(0.2, 0.9) * math.sin(math.pi * u) ** 0.5)
    return out


def anschlag(rng, gewicht=1.0):
    """Dumpfer Eisen-Stoss (Riegel oder Fluegel am Stein): tief, ohne Klirren."""
    out = moden(rng, [(88, 0.045, 1.0), (143, 0.035, 0.7), (262, 0.022, 0.4)], 0.3)
    s.add_into(out, korn(rng, 520, 16, 0.6, 0.3), 0, 0.9 * gewicht)
    s.add_into(out, korn(rng, 1300, 4, 0.2), 0, 0.35)
    return out


def gitter_schloss_a():
    """Schluessel dreht (kurzes Kratzen), dann schiebt sich der schwere Riegel und stoesst dumpf an."""
    rng = random.Random(152311)
    x = leer(0.66)
    lege(x, korn(rng, 900, 8, 0.3), 0.0, 0.3)
    lege(x, reiben(rng, 0.17, 500, 1700, 150, 0.8), 0.0, 0.75)
    lege(x, korn(rng, 700, 14, 0.3), 0.13, 0.5)
    lege(x, reiben(rng, 0.23, 220, 1100, 190), 0.13, 0.7)
    lege(x, anschlag(rng), 0.355, 1.0)
    lege(x, eisen_schlag(rng, 233, 0.03), 0.355, 0.28)
    return s.svf(raum(x, 0.2, 0.08, 2400), 3000, 0.707, "lp")


def gitter_schloss_b():
    """Schweres Schloss springt auf und faellt an die Staebe, dann zieht der Riegel zurueck."""
    rng = random.Random(152312)
    x = leer(0.66)
    lege(x, anschlag(rng, 0.8), 0.0, 0.8)
    lege(x, eisen_schlag(rng, 317, 0.035), 0.0, 0.5)
    lege(x, korn(rng, 1800, 5, 0.15), 0.0, 0.5)
    lege(x, eisen_schlag(rng, 463, 0.018), 0.085, 0.3)
    lege(x, korn(rng, 900, 6, 0.2), 0.085, 0.25)
    lege(x, reiben(rng, 0.3, 260, 1300, 170), 0.09, 0.6)
    lege(x, anschlag(rng, 0.6), 0.38, 0.6)
    return s.svf(raum(x, 0.2, 0.08, 2600), 3400, 0.707, "lp")


def angel(rng, dauer, teile, rate_a, rate_m, rate_e):
    """Aechzende Angel: Haft-Gleit-Stoesse, deren Folge mit dem Schwung schneller und wieder langsamer wird."""
    out = leer(dauer + 0.08)
    t = 0.0
    while t < dauer:
        p = t / dauer
        rate = rate_a + (rate_m - rate_a) * p / 0.45 if p < 0.45 else rate_m + (rate_e - rate_m) * (p - 0.45) / 0.55
        k = moden(rng, [(f, tau, g) for f, tau, g in teile], 0.05, 0.001, 0.035)
        s.add_into(k, korn(rng, 900, 2.0, 0.3), 0, 0.6)
        g = math.sin(math.pi * min(0.97, max(0.03, p))) ** 0.7 * rng.uniform(0.55, 1.0)
        lege(out, k, t, g)
        t += (1.0 / rate) * rng.uniform(0.82, 1.2)
    return out


def gitter_schwung_a():
    """Angeln aechzen tief und rau, der Fluegel stoesst am Ende dumpf an."""
    rng = random.Random(152313)
    x = leer(1.25)
    lege(x, angel(rng, 0.95, [(214, 0.011, 1.0), (389, 0.008, 0.8), (661, 0.005, 0.45), (1040, 0.003, 0.2)],
                  28, 74, 24), 0.0, 0.85)
    lege(x, reiben(rng, 0.95, 120, 700, 60), 0.0, 0.3)
    lege(x, anschlag(rng, 1.2), 0.9, 1.0)
    return s.svf(raum(x, 0.24, 0.1, 2400), 3000, 0.707, "lp")


def gitter_schwung_b():
    """Eisen auf Stein wie beim abgenommenen Fallgitter: die Kante schleift, kein Quietschen, dumpfer Anschlag."""
    rng = random.Random(152314)
    x = leer(1.25)
    lege(x, reiben(rng, 0.95, 90, 900, 300), 0.0, 0.8)
    lege(x, angel(rng, 0.45, [(132, 0.014, 1.0), (247, 0.009, 0.5)], 20, 42, 18), 0.04, 0.3)
    lege(x, anschlag(rng, 1.2), 0.9, 1.0)
    lege(x, eisen_schlag(rng, 176, 0.04), 0.9, 0.2)
    return s.svf(raum(x, 0.24, 0.1, 2400), 2600, 0.707, "lp")


# ---------- Ausgabe ----------
# Name -> (Baufunktion, lautestes 100-ms-Fenster dBFS, Ausblenden ms, hoechste Laenge s)
KLAENGE = {
    "stein-a": (stein_a, -17.5, 110, 0.6),
    "stein-b": (stein_b, -17.5, 110, 0.6),
    "sargstapel-a": (sargstapel_a, -14.5, 120, 1.15),
    "sargstapel-b": (sargstapel_b, -14.5, 120, 1.15),
    "stroh-a": (stroh_a, -16.5, 150, 0.98),
    "stroh-b": (stroh_b, -16.5, 150, 0.98),
    "eisen-a": (eisen_a, -17.0, 110, 0.6),
    "eisen-b": (eisen_b, -17.0, 110, 0.6),
    "kette-a": (kette_a, -18.5, 150, 1.1),
    "kette-b": (kette_b, -18.5, 120, 0.9),
    "gitter-schloss-a": (gitter_schloss_a, -19.0, 110, 0.75),
    "gitter-schloss-b": (gitter_schloss_b, -19.0, 110, 0.75),
    "gitter-schwung-a": (gitter_schwung_a, -18.0, 120, 1.4),
    "gitter-schwung-b": (gitter_schwung_b, -18.0, 120, 1.4),
}


def schreibe(pfad, x):
    with wave.open(str(pfad), "wb") as w:
        w.setparams((1, 2, SR, 0, "NONE", ""))
        w.writeframes(b"".join(struct.pack("<h", max(-32767, min(32767, int(round(v * 32767))))) for v in x))


def main():
    nur = sys.argv[1:]
    summen = []
    for name, (bau, ziel_db, fade, lang) in KLAENGE.items():
        if nur and not any(name.startswith(n) for n in nur):
            continue
        x = abschluss(bau(), ziel_db, fade, lang)
        pfad = HERE / f"{name}.wav"
        schreibe(pfad, x)
        summen.append(f"{hashlib.sha256(pfad.read_bytes()).hexdigest()}  {name}.wav")
        print(f"{name}: {len(x) / SR:.2f} s, Spitze {s.db(max(map(abs, x))):.1f} dBFS, "
              f"Fenster {s.db(lautestes(x)):.1f} dBFS")
    if not nur:
        (HERE / "wav.sha256").write_text("\n".join(summen) + "\n", encoding="ascii", newline="\n")


if __name__ == "__main__":
    main()
