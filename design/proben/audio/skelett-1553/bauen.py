#!/usr/bin/env python3
"""Hoerprobe #1553: Armbrust-Skelett (Ansage, Schuss, Treffer, Schritt, Flucht, Tod) und Tod des Gruftwaechters.

Nur Python-Standardbibliothek und die Bausteine aus tools/audio/synth.py; stoss/moden/wumms/koerner/setze/raum
sind aus der Probe #1458 (design/proben/audio/zerbrechen-1458/bauen.py, Commit 3cd30d7f) uebernommen.
Aufruf:
    python design/proben/audio/skelett-1553/bauen.py                 # alle WAV und wav.sha256
    python design/proben/audio/skelett-1553/bauen.py schritt-a tod   # nur Namen mit diesen Anfaengen (ohne wav.sha256)

Sample 0 = Tick 0 des Vorgangs (Ansage-Beginn, Schuss, Treffer, Fuss setzt auf, Todes-Tick), 60 Ticks je Sekunde.
Die Zeitpunkte stehen in zeiten.json (aus den Bewegungsproben gelesen, zeiten.py).
"""
import hashlib
import json
import math
import random
import sys
from pathlib import Path

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parents[3] / "tools" / "audio"))
import synth as s  # noqa: E402

SR = s.SR
TICK = 1.0 / 60.0


# ---------- Bausteine (aus Probe #1458) ----------
def stoss(rng, dauer, f, q, mode, tau, attack=0.001):
    n = s.n_of(dauer)
    return s.mul(s.svf(s.white(n, rng), f, q, mode), s.env_ad(n, attack, tau))


def moden(rng, teile, dauer, attack=0.0008):
    n = s.n_of(dauer)
    out = s.zeros(n)
    for f, tau, g in teile:
        ton = s.sine(n, f * rng.uniform(0.97, 1.03), rng.uniform(0, 0.6))
        s.add_into(out, s.mul(ton, s.env_ad(n, attack, tau)), 0, g)
    return out


def wumms(f0, f1, tau, dauer, attack=0.002):
    n = s.n_of(dauer)
    freqs = [f1 + (f0 - f1) * math.exp(-i / SR / 0.03) for i in range(n)]
    return s.mul(s.osc_sine(freqs), s.env_ad(n, attack, tau))


def koerner(rng, dauer, anzahl, f_lo, f_hi, tau_lo, tau_hi, schiefe=2.0, q=1.2):
    n = s.n_of(dauer)
    out = s.zeros(n)
    for _ in range(anzahl):
        u = rng.random() ** schiefe
        t = u * (dauer - 0.015)
        tau = rng.uniform(tau_lo, tau_hi)
        k = stoss(rng, 0.014, rng.uniform(f_lo, f_hi), q, "bp", tau, 0.0003)
        s.add_into(out, k, s.n_of(t), rng.uniform(0.2, 1.0) ** 1.5 * (1.0 - 0.7 * u))
    return out


def setze(ziel, stueck, tick, gain, rng=None, streu=0.0):
    t = tick * TICK
    if streu:
        t += rng.uniform(-streu, streu) * TICK
    s.add_into(ziel, s.normalize(stueck, 1.0), s.n_of(max(0.0, t)), gain)


def raum(x, rt60, mix, damp):
    n = len(x) + s.n_of(rt60)
    trocken = s.pad(x, n)
    s.add_into(trocken, s.lp1(x, damp), s.n_of(0.013), 0.18)
    s.add_into(trocken, s.lp1(x, damp * 0.7), s.n_of(0.029), 0.11)
    nass = s.reverb(x, rt60, 0.8, damp, rt60, seed=5)
    s.add_into(trocken, nass, 0, mix)
    return trocken


def knochen(rng, f0, tau, hart=0.6, teile=(1.0, 1.71, 2.93)):
    """Ein Knochen schlaegt an: trockener Anschlag und drei unharmonische, sehr kurze Moden."""
    out = moden(rng, [(f0, tau, 1.0), (f0 * teile[1], tau * 0.65, 0.6), (f0 * teile[2], tau * 0.4, 0.3)], tau * 6, 0.0003)
    s.add_into(out, stoss(rng, 0.012, min(f0 * 3.0, 3000), 0.9, "bp", 0.0022, 0.0002), 0, hart)
    return out


def bruchstueck(rng, f, tau):
    """Aufschlag ohne Tonhoehe: kurzer breiter Rauschstoss."""
    out = stoss(rng, tau * 6, f, 0.9, "bp", tau, 0.0004)
    s.add_into(out, stoss(rng, tau * 6, f * 0.45, 0.7, "lp", tau * 1.3, 0.001), 0, 0.5)
    return out


def klappern(rng, dauer, anzahl, f_lo, f_hi, tau, schiefe=1.5):
    """Lose Knochen: viele kleine hohle Anschlaege, vorn dicht, nach hinten duenner."""
    out = s.zeros(s.n_of(dauer + tau * 6))
    for _ in range(anzahl):
        u = rng.random() ** schiefe
        k = knochen(rng, rng.uniform(f_lo, f_hi), tau * rng.uniform(0.6, 1.4), 0.5)
        s.add_into(out, s.normalize(k, 1.0), s.n_of(u * dauer), rng.uniform(0.3, 1.0) * (1.0 - 0.6 * u))
    return out


# ---------- Ansage (Schuss faellt bei Tick 60 = 1,0 s) ----------
def ansage_a(seed=15531):
    """Hohlzug: trockenes Schnarren und hohle Luft im Schaedel, ein Anschwellen bis zum Schuss."""
    rng = random.Random(seed)
    dauer, ende = 1.08, 1.0
    n = s.n_of(dauer)
    huelle = []
    for i in range(n):
        t = i / SR
        if t <= ende - 0.01:
            u = t / (ende - 0.01)
            v = s.lin(-15.0 + 15.0 * u ** 1.25) * min(1.0, t / 0.04)
        else:
            v = math.cos(min(1.0, (t - ende + 0.01) / 0.085) * math.pi / 2) ** 2
        huelle.append(v)
    # Schnarren: unregelmaessige Stoesse, die schneller werden (26 -> 52 je Sekunde)
    impulse = s.zeros(n)
    t = 0.004
    while t < dauer - 0.02:
        u = min(1.0, t / ende)
        i = s.n_of(t)
        for k in range(s.n_of(0.004)):
            impulse[i + k] += rng.uniform(-1, 1) * math.exp(-k / (0.0012 * SR)) * rng.uniform(0.75, 1.0)
        t += 1.0 / (26.0 + 26.0 * u) * rng.uniform(0.9, 1.1)
    tief = [190.0 + 90.0 * min(1.0, i / SR / ende) ** 1.3 for i in range(n)]
    hoch = [f * 2.55 for f in tief]
    rassel = s.svf(impulse, tief, 7.0, "bp")
    s.add_into(rassel, s.svf(impulse, hoch, 6.0, "bp"), 0, 0.55)
    # hohle Luft
    luft_f = [150.0 + 110.0 * min(1.0, i / SR / ende) ** 1.3 for i in range(n)]
    luft = s.svf(s.white(n, rng), luft_f, 5.0, "bp")
    s.add_into(luft, s.svf(s.white(n, rng), [f * 2.02 for f in luft_f], 4.0, "bp"), 0, 0.35)
    x = s.normalize(rassel, 1.0)
    s.add_into(x, s.normalize(luft, 1.0), 0, 0.8)
    x = s.mul([math.tanh(v * 1.6) for v in x], huelle)
    return raum(s.svf(x, 2400, 0.707, "lp"), 0.14, 0.06, 2200)


def ansage_b(seed=15532):
    """Brustkorb: tiefes hohles Saugen und Brummen ohne Schlag und ohne Schnarren, steigt bis zum Schuss."""
    rng = random.Random(seed)
    dauer, ende = 1.08, 1.0
    n = s.n_of(dauer)
    huelle = []
    for i in range(n):
        t = i / SR
        if t <= ende - 0.01:
            u = t / (ende - 0.01)
            v = s.lin(-13.0 + 13.0 * u ** 1.2) * min(1.0, t / 0.04)
        else:
            v = math.cos(min(1.0, (t - ende + 0.01) / 0.085) * math.pi / 2) ** 2
        huelle.append(v)
    u = [min(1.0, i / SR / ende) ** 1.4 for i in range(n)]
    # Luft: breites Band, damit der Pegel ruhig bleibt
    luft = s.svf(s.white(n, rng), [115.0 + 115.0 * v for v in u], 1.6, "bp")
    luft = s.svf(luft, [300.0 + 300.0 * v for v in u], 0.707, "lp")
    # Brummen: vier Teiltoene ueber einem sehr tiefen Grundton, leicht verstimmt
    grund = [52.0 + 34.0 * v for v in u]
    brumm = s.zeros(n)
    for k, g in ((1, 0.55), (2, 1.0), (3, 0.55), (5, 0.22)):
        s.add_into(brumm, s.osc_sine([f * k for f in grund]), 0, g)
    x = s.normalize(brumm, 1.0)
    s.add_into(x, s.normalize(luft, 1.0), 0, 0.9)
    x = s.mul([math.tanh(v * 1.3) for v in x], huelle)
    return raum(s.svf(x, 1400, 0.707, "lp"), 0.14, 0.06, 1800)


# ---------- Schuss ----------
def flug(rng, f_von, f_bis, dauer, q=1.4):
    """Der fliegende Bolzen: Rauschband mit fallender Mitte."""
    n = s.n_of(dauer)
    freqs = [f_bis + (f_von - f_bis) * math.exp(-i / SR / (dauer * 0.35)) for i in range(n)]
    huelle = [min(1.0, i / SR / 0.025) * math.exp(-i / SR / (dauer * 0.33)) for i in range(n)]
    return s.mul(s.svf(s.white(n, rng), freqs, q, "bp"), huelle)


def schuss_a(seed=15533):
    """Sehne: tiefes kurzes Schnappen mit Ton, hohler Holzschaft, Bolzen zischt weg."""
    rng = random.Random(seed)
    x = s.zeros(s.n_of(0.48))
    n = s.n_of(0.3)
    saite = s.zeros(n)
    for k, g in ((1, 1.0), (2, 0.75), (3, 0.5), (4, 0.3), (5, 0.18)):
        freqs = [104.0 * k * (1.0 + 0.16 * math.exp(-i / SR / 0.02)) for i in range(n)]
        s.add_into(saite, s.mul(s.osc_sine(freqs), s.env_ad(n, 0.0008, 0.055 / math.sqrt(k))), 0, g)
    setze(x, saite, 0, 0.8)
    setze(x, stoss(rng, 0.02, 1700, 0.8, "bp", 0.0028, 0.0002), 0, 0.75)
    setze(x, moden(rng, [(231, 0.028, 1.0), (388, 0.018, 0.6)], 0.15), 0, 0.55)
    setze(x, flug(rng, 2300, 750, 0.34), 1.2, 0.42)
    return raum(s.svf(x, 4200, 0.707, "lp"), 0.16, 0.07, 2600)


def schuss_b(seed=15534):
    """Holzschlag: ohne Ton, ein trockener Schlag von Bogen auf Schaft, Knochen ruckeln vom Rueckstoss."""
    rng = random.Random(seed)
    x = s.zeros(s.n_of(0.48))
    setze(x, stoss(rng, 0.1, 1500, 0.8, "lp", 0.014, 0.0004), 0, 0.95)
    setze(x, bruchstueck(rng, 620, 0.012), 0, 0.6)
    setze(x, wumms(165, 66, 0.055, 0.3), 0, 0.8)
    setze(x, flug(rng, 1500, 420, 0.36, 1.1), 1.0, 0.45)
    for tick, f, g in ((3.5, 640, 0.3), (6.0, 470, 0.22), (9.0, 760, 0.12)):
        setze(x, knochen(rng, f, 0.009, 0.4), tick, g, rng, 0.4)
    return raum(s.svf(x, 3400, 0.707, "lp"), 0.15, 0.07, 2400)


# ---------- Treffer am Skelett ----------
def treffer_a(seed):
    """Knack hohl: harter Schlag auf Knochen mit kurzem hohlem Ton."""
    rng = random.Random(seed)
    x = s.zeros(s.n_of(0.24))
    f = 520 * rng.uniform(0.9, 1.1)
    setze(x, stoss(rng, 0.012, 2200, 0.9, "bp", 0.0022, 0.0002), 0, 0.8)
    setze(x, knochen(rng, f, 0.022, 0.5), 0, 0.9)
    setze(x, wumms(190, 112, 0.028, 0.12), 0, 0.55)
    for tick in (1.6, 3.4):
        setze(x, knochen(rng, rng.uniform(850, 1300), 0.006, 0.4), tick, 0.24, rng, 0.4)
    return raum(s.svf(x, 4000, 0.707, "lp"), 0.12, 0.07, 2800)


def treffer_b(seed):
    """Splittern: trockenes Brechen ohne Ton, kurze Splitterwolke (Aufbau wie die Prop-Klaenge #1458)."""
    rng = random.Random(seed)
    x = s.zeros(s.n_of(0.26))
    setze(x, wumms(175, 90, 0.03, 0.14), 0, 0.6)
    for tick, g in ((0, 1.0), (0.55, 0.55), (1.2, 0.7)):
        setze(x, stoss(rng, 0.03, rng.uniform(900, 1900), 1.0, "bp", rng.uniform(0.003, 0.006), 0.0002), tick, g)
    setze(x, koerner(rng, 0.16, 48, 600, 2500, 0.0008, 0.003, 1.8, 1.5), 1, 0.65)
    return raum(s.svf(x, 3800, 0.707, "lp"), 0.12, 0.06, 2600)


# ---------- Schritt und Flucht ----------
def schritt_a(seed):
    """Knochenfuss: hartes Aufsetzen von Knochen auf Stein, dahinter drei kleine Klicks."""
    rng = random.Random(seed)
    x = s.zeros(s.n_of(0.2))
    setze(x, stoss(rng, 0.02, 2000, 0.8, "lp", 0.0035, 0.0003), 0, 0.8)
    setze(x, knochen(rng, 430 * rng.uniform(0.88, 1.12), 0.011, 0.3), 0, 0.75)
    setze(x, stoss(rng, 0.05, 420, 0.7, "lp", 0.01, 0.0008), 0, 0.6)
    for tick in (2.0, 3.3, 5.2):
        setze(x, knochen(rng, rng.uniform(700, 1400), 0.005, 0.4), tick, rng.uniform(0.14, 0.28), rng, 0.6)
    return raum(s.svf(x, 3600, 0.707, "lp"), 0.12, 0.08, 2600)


def schritt_b(seed):
    """Gerippe: weicher Tritt, dafuer lange rasselnde Knochen und Koecher."""
    rng = random.Random(seed)
    x = s.zeros(s.n_of(0.23))
    setze(x, stoss(rng, 0.09, 460, 0.7, "lp", 0.018, 0.0012), 0, 0.75)
    setze(x, wumms(130, 80, 0.022, 0.1), 0, 0.35)
    setze(x, klappern(rng, 0.11, 11, 420, 1250, 0.008), 0.4, 0.85)
    return raum(s.svf(x, 3200, 0.707, "lp"), 0.12, 0.08, 2400)


def flucht_a(seed=15535):
    """Herumfahren vor der Flucht: die Armbrust wird hochgerissen, ein Ruck geht durch die Knochen."""
    rng = random.Random(seed)
    x = s.zeros(s.n_of(0.42))
    for i, tick in enumerate((0, 2.2, 3.9, 6.5, 8.4, 11.0, 14.5)):
        setze(x, knochen(rng, rng.uniform(380, 900), rng.uniform(0.008, 0.015), 0.5), tick, 0.9 - 0.09 * i, rng, 0.4)
    setze(x, stoss(rng, 0.1, 520, 0.7, "lp", 0.025, 0.004), 0, 0.45)
    return raum(s.svf(x, 3600, 0.707, "lp"), 0.14, 0.08, 2600)


def flucht_b(seed=15536):
    """Herumfahren: eine dichte Rasselwolke des ganzen Gerippes."""
    rng = random.Random(seed)
    x = s.zeros(s.n_of(0.46))
    setze(x, klappern(rng, 0.3, 42, 380, 1300, 0.007, 1.2), 0, 0.95)
    setze(x, stoss(rng, 0.25, 380, 0.7, "lp", 0.07, 0.03), 0, 0.5)
    return raum(s.svf(x, 3000, 0.707, "lp"), 0.14, 0.08, 2200)


# ---------- Tod des Skeletts (Fassung A: sackt zusammen) ----------
ZEITEN = json.loads((HERE / "zeiten.json").read_text(encoding="utf-8"))
# Knochen -> (Grundton Hz, Abklingzeit s, Gewicht); Stoff (schurz, lappen) klingt nicht
TEILE = {
    "brust": (200, 0.030, 1.0), "becken": (245, 0.028, 0.95), "schaedel": (310, 0.038, 1.0),
    "oberschenkel_r": (420, 0.022, 0.75), "oberschenkel_l": (450, 0.022, 0.75),
    "schienbein_r": (520, 0.018, 0.6), "schienbein_l": (560, 0.018, 0.6),
    "oberarm_r": (540, 0.018, 0.6), "oberarm_l": (500, 0.018, 0.6),
    "unterarm_r": (690, 0.015, 0.5), "unterarm_l": (650, 0.015, 0.5),
    "hand_r": (980, 0.007, 0.35), "hand_l": (900, 0.007, 0.35),
    "kiefer": (760, 0.012, 0.45), "schulterstueck": (330, 0.014, 0.45),
}


def aufschlaege():
    """[(Tick, Knochen, Staerke 0..1)] aus zeiten.json; je Knochen nur Stoesse, die man saehe."""
    aus = []
    for tick, name, v in ZEITEN["tod"]:
        if name in TEILE or name in ("armbrust", "koecher"):
            aus.append((tick, name, min(1.0, 0.25 + v / 4.5)))
    return aus


def tod_a(seed=15537):
    """Knochen einzeln: jeder Aufschlag mit eigenem hohlem Ton, Groesse nach Knochen."""
    rng = random.Random(seed)
    x = s.zeros(s.n_of(1.25))
    # Treffer-Ruck und nachgebende Knie
    setze(x, knochen(rng, 610, 0.016, 0.9), 0, 0.5)
    for tick in (7, 10.5, 13, 16, 19):
        setze(x, knochen(rng, rng.uniform(520, 1100), 0.007, 0.5), tick, rng.uniform(0.14, 0.24), rng, 0.6)
    for tick, name, staerke in aufschlaege():
        if name == "armbrust":
            setze(x, knochen(rng, 215, 0.035, 0.8, (1.0, 1.62, 2.71)), tick, 0.75 * staerke)
        elif name == "koecher":
            setze(x, klappern(rng, 0.09, 7, 700, 1200, 0.006), tick, 0.35 * staerke)
        else:
            f, tau, g = TEILE[name]
            setze(x, knochen(rng, f * rng.uniform(0.94, 1.06), tau, 0.6), tick, g * staerke, rng, 0.5)
    setze(x, wumms(120, 62, 0.07, 0.3), 36, 0.55)
    for tick in (51, 57, 65):
        setze(x, knochen(rng, rng.uniform(600, 900), 0.007, 0.3), tick, 0.08, rng, 1.0)
    return raum(s.svf(x, 4000, 0.707, "lp"), 0.22, 0.09, 2600)


def tod_b(seed=15538):
    """Haufen trocken: keine Toene, ein Stoss beim Zusammenbrechen, Gries, der Schaedel rollt aus."""
    rng = random.Random(seed)
    x = s.zeros(s.n_of(1.25))
    setze(x, bruchstueck(rng, 1300, 0.008), 0, 0.55)
    setze(x, koerner(rng, 0.3, 26, 700, 2100, 0.001, 0.003, 1.0), 6, 0.16)
    for tick, name, staerke in aufschlaege():
        if name == "armbrust":
            setze(x, bruchstueck(rng, 520, 0.022), tick, 0.7 * staerke)
        elif name == "koecher":
            setze(x, koerner(rng, 0.1, 18, 800, 2000, 0.001, 0.003), tick, 0.3 * staerke)
        else:
            f, _, g = TEILE[name]
            setze(x, bruchstueck(rng, 260 + f * 1.3, 0.009 if f > 600 else 0.015), tick, g * staerke * 0.8, rng, 0.5)
    # Masse des Haufens
    setze(x, stoss(rng, 0.3, 520, 0.7, "lp", 0.07, 0.02), 30, 0.7)
    setze(x, wumms(100, 52, 0.09, 0.35), 35, 0.7)
    setze(x, koerner(rng, 0.42, 150, 450, 2200, 0.0008, 0.0028, 1.5, 1.4), 30, 0.55)
    for tick, g in ((51, 0.2), (56, 0.13), (62, 0.08)):
        setze(x, bruchstueck(rng, 640, 0.01), tick, g, rng, 0.8)
    return raum(s.svf(x, 3200, 0.707, "lp"), 0.2, 0.08, 2200)


# ---------- Tod des Gruftwaechters ----------
# Ticks: Stab 26, Knie 32, Nachruck 87, Flackern 100 (halb 100-103, aus 104-106, an 107-109, aus 110-112,
# halb 113-116), aus ab 117
FLACKERN = ((100, 104, 0.55), (104, 107, 0.06), (107, 110, 1.0), (110, 113, 0.06), (113, 117, 0.55))
WT_LAENGE = 2.3


def platte(rng, f0, tau, rausch=0.7):
    """Ruestungsplatte: stumpfer, sofort gedaempfter Eisenschlag, oben abgeschnitten."""
    out = moden(rng, [(f0, tau, 1.0), (f0 * 1.47, tau * 0.75, 0.7), (f0 * 2.21, tau * 0.55, 0.45),
                      (f0 * 3.07, tau * 0.4, 0.2)], tau * 6)
    s.add_into(out, stoss(rng, 0.03, min(2000, f0 * 3), 0.8, "bp", 0.006, 0.0004), 0, rausch)
    return s.svf(out, 2400, 0.707, "lp")


def flamme(rng, n_ges):
    """Laterne flackert: Luftstoss der Flamme folgt genau der Helligkeit, ab Tick 117 kurzes Verloeschen."""
    n = s.n_of(n_ges)
    pegel = s.zeros(n)
    for von, bis, g in FLACKERN:
        for i in range(s.n_of(von * TICK), s.n_of(bis * TICK)):
            pegel[i] = g
    pegel = s.lp1(s.lp1(pegel, 120.0), 120.0)
    flattern = s.smooth_noise(n, 34.0, rng)
    x = s.svf(s.white(n, rng), 720, 0.9, "bp")
    s.add_into(x, s.svf(s.white(n, rng), 260, 0.8, "lp"), 0, 0.8)
    return [v * p * max(0.0, 0.7 + 0.6 * f) for v, p, f in zip(x, pegel, flattern)]


def verloeschen(rng):
    n = s.n_of(0.34)
    freqs = [180 + 900 * math.exp(-i / SR / 0.06) for i in range(n)]
    x = s.mul(s.svf(s.white(n, rng), freqs, 1.1, "lp"), s.env_ad(n, 0.008, 0.07))
    s.add_into(x, wumms(150, 85, 0.05, 0.25, 0.008), 0, 0.25)
    return x


def waechter_a(seed=15539):
    """Mit Stimme: tiefes trockenes Ausatmen unter der Ruestung, dazu Stab, Knie, Ruck und Laterne."""
    rng = random.Random(seed)
    x = s.zeros(s.n_of(WT_LAENGE))
    # Stimme: Kehle (Saegezahn-Stoesse mit Zittern) durch zwei Formanten, faellt 74 -> 46 Hz
    dauer = 1.25
    n = s.n_of(dauer)
    kehle = s.zeros(n)
    ph = 0.0
    jitter = s.smooth_noise(n, 24.0, rng)
    for i in range(n):
        u = i / n
        f = (74.0 - 28.0 * u ** 0.8) * (1.0 + 0.09 * jitter[i])
        ph = (ph + f / SR) % 1.0
        kehle[i] = (1.0 - 2.0 * ph) * (0.75 + 0.25 * jitter[i])
    atem = s.white(n, rng)
    roh = [k + 0.5 * a for k, a in zip(kehle, atem)]
    stimme = s.svf(roh, [430 - 130 * i / n for i in range(n)], 4.0, "bp")
    s.add_into(stimme, s.svf(roh, [880 - 260 * i / n for i in range(n)], 5.0, "bp"), 0, 0.5)
    s.add_into(stimme, s.lp1(kehle, 190), 0, 0.5)
    huelle = s.env_points(n, [(0, 0), (0.07, 1.0), (0.3, 0.75), (0.55, 0.85), (0.9, 0.35), (1.25, 0.0)])
    setze(x, s.mul([math.tanh(v * 1.4) for v in stimme], huelle), 0, 0.5)
    # Stab setzt auf Stein
    setze(x, wumms(210, 120, 0.035, 0.2), 26, 0.55)
    setze(x, stoss(rng, 0.03, 1500, 0.9, "bp", 0.005, 0.0003), 26, 0.55)
    setze(x, moden(rng, [(318, 0.04, 1.0), (527, 0.025, 0.5)], 0.25), 26, 0.3)
    # Knie auf Stein, Ruestung
    setze(x, wumms(98, 44, 0.13, 0.7), 32, 1.0)
    setze(x, stoss(rng, 0.2, 620, 0.7, "lp", 0.035, 0.0008), 32, 0.75)
    for tick, f, g in ((32, 214, 0.42), (33.4, 337, 0.3), (35.2, 271, 0.22)):
        setze(x, platte(rng, f, 0.04), tick, g)
    setze(x, koerner(rng, 0.2, 30, 500, 1800, 0.001, 0.003), 33, 0.18)
    # letzter Nachruck: der linke Arm schwingt aus
    setze(x, platte(rng, 296, 0.045), 87, 0.34)
    setze(x, wumms(150, 90, 0.04, 0.2), 87, 0.25)
    setze(x, platte(rng, 402, 0.025), 90, 0.12)
    s.add_into(x, s.normalize(flamme(rng, WT_LAENGE), 1.0), 0, 0.42)
    setze(x, verloeschen(rng), 117, 0.55)
    return raum(x, 0.35, 0.1, 2400)


def waechter_b(seed=15540):
    """Nur Material: keine Stimme; Eisen auf Stein, schwerer Kniefall mit Ruestungskaskade, knisternder Docht."""
    rng = random.Random(seed)
    x = s.zeros(s.n_of(WT_LAENGE))
    # Ruestung verschiebt sich beim Treffer
    for tick, f in ((0, 260), (3, 350), (6.5, 300)):
        setze(x, platte(rng, f, 0.018, 1.2), tick, 0.17, rng, 0.5)
    # Stab mit Eisenschuh
    setze(x, platte(rng, 455, 0.05, 1.0), 26, 0.6)
    setze(x, stoss(rng, 0.06, 800, 0.7, "lp", 0.01, 0.0004), 26, 0.55)
    # Knie: zwei schwere Stoesse kurz nacheinander, danach rutschen die Platten nach
    setze(x, wumms(88, 40, 0.15, 0.8), 32, 1.0)
    setze(x, stoss(rng, 0.3, 480, 0.7, "lp", 0.06, 0.001), 32, 0.9)
    setze(x, stoss(rng, 0.1, 900, 0.9, "bp", 0.014, 0.0004), 32, 0.55)
    setze(x, wumms(92, 46, 0.09, 0.4), 34.5, 0.55)
    for tick in (33, 34.5, 36, 38.5, 41, 44, 48):
        setze(x, platte(rng, rng.uniform(190, 380), rng.uniform(0.016, 0.032), 1.0), tick,
              0.3 * (1.0 - (tick - 33) / 24), rng, 0.5)
    setze(x, koerner(rng, 0.35, 70, 450, 1700, 0.001, 0.0032), 33, 0.3)
    # Nachruck
    setze(x, stoss(rng, 0.09, 700, 0.8, "lp", 0.018, 0.002), 87, 0.3)
    setze(x, platte(rng, 243, 0.04, 0.5), 87, 0.3)
    # Docht knistert im Takt des Flackerns, dann kurzes Zischen
    for tick, g in ((100, .6), (101.6, .35), (107, 1.0), (108.2, .5), (113, .6), (115, .3)):
        setze(x, stoss(rng, 0.02, rng.uniform(900, 1700), 1.6, "bp", 0.0035, 0.0006), tick, 0.32 * g)
    s.add_into(x, s.normalize(flamme(rng, WT_LAENGE), 1.0), 0, 0.24)
    n = s.n_of(0.4)
    zisch = s.mul(s.svf(s.white(n, rng), [2200 - 1400 * min(1, i / n * 1.6) for i in range(n)], 1.0, "bp"),
                  s.env_ad(n, 0.006, 0.085))
    setze(x, zisch, 117, 0.45)
    return raum(x, 0.35, 0.1, 2400)


# ---------- Abschluss ----------
def lautestes(x):
    f = s.n_of(0.1)
    return max(math.sqrt(sum(v * v for v in x[i:i + f]) / f) for i in range(0, max(1, len(x) - f), f // 4))


def abschluss(x, ziel_db, spitze_db=-3.5):
    """Trittschall weg, leise Enden abschneiden, auf das lauteste 100-ms-Fenster pegeln; Spitzen nur so weit runden
    wie noetig."""
    x = s.svf(x, 40, 0.707, "hp")
    grenze = max(map(abs, x)) * s.lin(-46)
    letzte = max(i for i, v in enumerate(x) if abs(v) > grenze)
    x = s.pad(x, letzte + s.n_of(0.07))
    x = s.fade_edges(x, 0.5, 70.0)
    x = s.normalize(x, 1.0)
    drive = 0.6
    while True:
        y = [math.tanh(v * drive) / math.tanh(drive) for v in x]
        g = s.lin(ziel_db) / lautestes(y)
        if s.db(g) <= spitze_db:
            return s.scale(y, g)
        if drive > 5.0:
            return s.scale(y, s.lin(spitze_db))
        drive += 0.3


# Urteil zur Hoerprobe #1553 (2026-12-24): "Spann und lauf sound koennen ruhig ein wenig leiser (9db)".
# Gilt fuer die Ansage (Spannen) und die Schritte, nach dem Pegeln, also nur ein Faktor auf die fertige Datei.
SPANN_LAUF_DB = -9.0
SPANN_LAUF = ("ansage-", "schritt-")

# Name -> (Baufunktion ohne Argument, lautestes 100-ms-Fenster dBFS vor SPANN_LAUF_DB)
KLAENGE = {
    "ansage-a": (ansage_a, -15.0),
    "ansage-b": (ansage_b, -15.0),
    "schuss-a": (schuss_a, -14.0),
    "schuss-b": (schuss_b, -14.0),
    "flucht-a": (flucht_a, -21.0),
    "flucht-b": (flucht_b, -21.0),
    "tod-a": (tod_a, -16.0),
    "tod-b": (tod_b, -16.0),
    "waechter-tod-a": (waechter_a, -14.5),
    "waechter-tod-b": (waechter_b, -14.5),
}
# Treffer und Schritt: je Fassung drei Streuungen (Audio Bible: mindestens drei)
for _nr, _seed in ((1, 15541), (2, 15542), (3, 15543)):
    KLAENGE[f"treffer-a-{_nr}"] = (lambda z=_seed: treffer_a(z), -18.0)
    KLAENGE[f"treffer-b-{_nr}"] = (lambda z=_seed + 10: treffer_b(z), -18.0)
    KLAENGE[f"schritt-a-{_nr}"] = (lambda z=_seed + 20: schritt_a(z), -24.0)
    KLAENGE[f"schritt-b-{_nr}"] = (lambda z=_seed + 30: schritt_b(z), -24.0)


def main():
    nur = sys.argv[1:]
    summen = []
    for name in sorted(KLAENGE):
        if nur and not any(name.startswith(n) for n in nur):
            continue
        bau, ziel = KLAENGE[name]
        x = abschluss(bau(), ziel, -3.0 if name.startswith("ansage") else -3.5)
        if name.startswith(SPANN_LAUF):
            x = s.scale(x, s.lin(SPANN_LAUF_DB))
        pfad = HERE / f"{name}.wav"
        s.write_wav(pfad, [x])
        summen.append(f"{hashlib.sha256(pfad.read_bytes()).hexdigest()}  {name}.wav")
        print(f"{name:16s} {len(x) / SR:.2f} s  Spitze {s.db(max(map(abs, x))):6.1f}  "
              f"100-ms-Fenster {s.db(lautestes(x)):6.1f} dBFS")
    if not nur:
        (HERE / "wav.sha256").write_text("\n".join(summen) + "\n", encoding="ascii", newline="\n")


if __name__ == "__main__":
    main()
