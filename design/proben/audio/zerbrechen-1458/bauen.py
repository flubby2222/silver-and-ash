#!/usr/bin/env python3
"""Hoerprobe #1458: Gegenstaende zerbrechen (Holz gross/klein, Ton, Kuerbis), je Fassung a und b.

Nur Python-Standardbibliothek, die Bausteine aus tools/audio/synth.py und ffmpeg fuer die Filme.
Aufruf:
    python design/proben/audio/zerbrechen-1458/bauen.py            # WAV, Folge, Pruefsummen
    python design/proben/audio/zerbrechen-1458/bauen.py --filme <Ordner mit *-nahkampf-2m.mp4>

Sample 0 jeder Datei ist der sichtbare Treffer H (Aufblitzen). Alle Zeitpunkte sind Ticks nach H (60 je Sekunde)
und aus src/SilverAndAsh.Game/Probe/BreakPropView.cs im Commit 748d52db abgeleitet (Probe #1449):
Bruch ab H+2 (Fass), H+1 (Urne), H+4 (Kuerbis); Aufschlag eines gefuehrten Teils = Bruch + Delay + Ticks - 1.
Die frei fliegenden Stuecke (Scatter) sind aus Wurfhoehe und Geschwindigkeit geschaetzt und streuen.
"""
import argparse
import hashlib
import math
import random
import subprocess
import sys
from pathlib import Path

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parents[3] / "tools" / "audio"))
import synth as s  # noqa: E402

SR = s.SR
TICK = 1.0 / 60.0
FILM_TREFFER = 22 * TICK  # sichtbarer Treffer in den Filmen nahkampf-2m
PAUSE = 0.8


# ---------- Bausteine ----------
def stoss(rng, dauer, f, q, mode, tau, attack=0.001):
    """Ein gefilterter Rauschstoss."""
    n = s.n_of(dauer)
    return s.mul(s.svf(s.white(n, rng), f, q, mode), s.env_ad(n, attack, tau))


def moden(rng, teile, dauer, attack=0.0008):
    """Gedaempfte, leicht verstimmte Sinus-Moden: teile = [(Hz, Abklingzeit s, Pegel)]."""
    n = s.n_of(dauer)
    out = s.zeros(n)
    for f, tau, g in teile:
        ton = s.sine(n, f * rng.uniform(0.97, 1.03), rng.uniform(0, 0.6))
        s.add_into(out, s.mul(ton, s.env_ad(n, attack, tau)), 0, g)
    return out


def wumms(f0, f1, tau, dauer, attack=0.002):
    """Tiefer Schlag: Sinus mit fallender Tonhoehe."""
    n = s.n_of(dauer)
    freqs = [f1 + (f0 - f1) * math.exp(-i / SR / 0.03) for i in range(n)]
    return s.mul(s.osc_sine(freqs), s.env_ad(n, attack, tau))


def koerner(rng, dauer, anzahl, f_lo, f_hi, tau_lo, tau_hi, schiefe=2.0, q=1.2):
    """Faserkrachen/Grieselwolke: viele winzige Stoesse, vorn dicht, nach hinten duenner und leiser."""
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
    """Stueck an Tick (nach H) einfuegen; streu = Zufall in Ticks. Gain gilt fuer Spitze 1."""
    t = tick * TICK
    if streu:
        t += rng.uniform(-streu, streu) * TICK
    s.add_into(ziel, s.normalize(stueck, 1.0), s.n_of(max(0.0, t)), gain)


def raum(x, rt60, mix, damp):
    """Kurzer dunkler Steinraum: zwei fruehe Reflexionen und ein knapper Hall."""
    n = len(x) + s.n_of(rt60)
    trocken = s.pad(x, n)
    s.add_into(trocken, s.lp1(x, damp), s.n_of(0.013), 0.18)
    s.add_into(trocken, s.lp1(x, damp * 0.7), s.n_of(0.029), 0.11)
    nass = s.reverb(x, rt60, 0.8, damp, rt60, seed=5)
    s.add_into(trocken, nass, 0, mix)
    return trocken


# ---------- Holz ----------
def klack(rng, f0, tau, hart=0.6):
    """Aufschlag eines Holzstuecks: kurzer Anschlag plus drei unharmonische Moden."""
    out = moden(rng, [(f0, tau, 1.0), (f0 * 1.62, tau * 0.7, 0.55), (f0 * 2.71, tau * 0.45, 0.3)], tau * 6)
    s.add_into(out, stoss(rng, 0.02, f0 * 4.0, 0.9, "bp", 0.003, 0.0003), 0, hart)
    return out


def brett(rng, f, tau):
    """Aufschlag ohne Tonhoehe: breiter dumpfer Rauschstoss (Fassung b)."""
    out = stoss(rng, tau * 6, f, 0.8, "bp", tau, 0.0005)
    s.add_into(out, stoss(rng, tau * 6, f * 0.45, 0.7, "lp", tau * 1.3, 0.001), 0, 0.6)
    s.add_into(out, stoss(rng, 0.012, f * 3.0, 0.8, "bp", 0.002, 0.0002), 0, 0.5)
    return out


def reif(rng, f, tau=0.06):
    """Eisenreifen: stumpfes, leises Klacken, oben abgeschnitten."""
    out = moden(rng, [(f, tau, 1.0), (f * 1.83, tau * 0.6, 0.45), (f * 2.9, tau * 0.35, 0.2)], tau * 6)
    s.add_into(out, stoss(rng, 0.03, 900, 0.8, "bp", 0.006), 0, 0.7)
    return s.svf(out, 1600, 0.707, "lp")


def holz_gross_a():
    """Hohles Fass: toenender Koerper beim Schlag, die Dauben klappern als Holz mit Tonhoehe."""
    rng = random.Random(14581)
    x = s.zeros(s.n_of(1.05))
    # Schlag (H): hohler Koerper
    setze(x, moden(rng, [(94, 0.11, 1.0), (151, 0.085, 0.8), (243, 0.055, 0.5), (367, 0.035, 0.3)], 0.6), 0, 0.85)
    setze(x, stoss(rng, 0.05, 1900, 0.7, "lp", 0.007, 0.0004), 0, 0.55)
    # Bruch (H+2): Knacks und Aufreissen
    setze(x, stoss(rng, 0.18, 820, 1.1, "bp", 0.035), 2, 0.95)
    setze(x, moden(rng, [(128, 0.07, 1.0), (297, 0.04, 0.6)], 0.4), 2, 0.6)
    setze(x, koerner(rng, 0.22, 46, 500, 2400, 0.0012, 0.004), 2, 0.6)
    # Teile: Deckel 21/26, Spundstueck 23, Daubenlaengen 23/29, Splitterdauben 15..40
    for tick, f0, g in ((21, 196, 0.6), (23, 262, 0.5), (23.6, 148, 0.7), (26, 214, 0.45), (29, 131, 0.65)):
        setze(x, klack(rng, f0, 0.038), tick, g, rng, 0.4)
    for tick in (15, 17, 19, 24, 27, 31, 34, 37, 40):
        g = rng.uniform(0.2, 0.45) * (1.0 - 0.4 * (tick - 15) / 25)
        setze(x, klack(rng, rng.uniform(230, 480), rng.uniform(0.016, 0.03)), tick, g, rng, 1.2)
    # Reifen: 11 (rutscht), 33 (lehnt), 39 (oberer Reifen schlaegt auf)
    setze(x, reif(rng, 310, 0.04), 11, 0.17)
    setze(x, reif(rng, 372), 33, 0.2)
    setze(x, reif(rng, 284), 39, 0.22)
    # Nachrieseln
    for tick in (44, 47, 51):
        setze(x, klack(rng, rng.uniform(420, 700), 0.01), tick, 0.09, rng, 1.0)
    return raum(x, 0.35, 0.16, 2600)


def holz_gross_b():
    """Trockenes Krachen: kein Ton, tiefer Stoss, reissende Fasern, stumpfe schwere Bretter."""
    rng = random.Random(14582)
    x = s.zeros(s.n_of(1.05))
    setze(x, wumms(138, 56, 0.06, 0.35), 0, 0.6)
    setze(x, stoss(rng, 0.2, 950, 0.7, "lp", 0.04, 0.0006), 0, 0.75)
    # Bruch: Serie harter Knackse, dahinter das Reissen
    for tick, g in ((2, 1.0), (2.9, 0.6), (4.1, 0.75), (5.0, 0.4), (6.8, 0.55)):
        setze(x, stoss(rng, 0.05, rng.uniform(750, 1900), 1.0, "bp", rng.uniform(0.004, 0.009), 0.0003), tick, g, rng, 0.2)
    setze(x, koerner(rng, 0.34, 150, 350, 2600, 0.0008, 0.003, 1.8, 1.5), 2, 0.85)
    for tick, f, g in ((11, 700, 0.18), (21, 420, 0.8), (23, 520, 0.72), (23.8, 330, 0.9), (26, 460, 0.6),
                       (29, 290, 0.85)):
        setze(x, brett(rng, f, 0.02), tick, g, rng, 0.4)
    for tick in (15, 17, 19, 24, 27, 31, 34, 37, 40):
        g = rng.uniform(0.3, 0.6) * (1.0 - 0.4 * (tick - 15) / 25)
        setze(x, brett(rng, rng.uniform(500, 1150), rng.uniform(0.008, 0.018)), tick, g, rng, 1.2)
    setze(x, reif(rng, 372), 33, 0.13)
    setze(x, reif(rng, 284), 39, 0.15)
    setze(x, koerner(rng, 0.24, 26, 900, 2200, 0.0008, 0.002, 1.0), 40, 0.14)
    return raum(x, 0.28, 0.1, 2400)


def holz_klein_a():
    """Eimer/Stuhl, hohl: heller Holzschlag, Knack, wenige klappernde Teile."""
    rng = random.Random(14583)
    x = s.zeros(s.n_of(0.72))
    setze(x, moden(rng, [(208, 0.055, 1.0), (347, 0.04, 0.7), (571, 0.025, 0.45)], 0.35), 0, 0.9)
    setze(x, stoss(rng, 0.04, 2400, 0.7, "lp", 0.005, 0.0003), 0, 0.55)
    setze(x, stoss(rng, 0.1, 1150, 1.2, "bp", 0.018), 2, 0.85)
    setze(x, koerner(rng, 0.12, 22, 800, 2800, 0.001, 0.003), 2, 0.45)
    for tick, f0, g in ((13, 430, 0.6), (17, 610, 0.4), (21, 330, 0.65), (24, 520, 0.35), (29, 390, 0.3),
                        (34, 700, 0.14), (37, 640, 0.09)):
        setze(x, klack(rng, f0, rng.uniform(0.018, 0.028)), tick, g, rng, 1.0)
    return raum(x, 0.25, 0.12, 2800)


def holz_klein_b():
    """Eimer/Stuhl, trocken: Schnappen und Splittern ohne Tonhoehe, kurze stumpfe Teile."""
    rng = random.Random(14584)
    x = s.zeros(s.n_of(0.72))
    setze(x, wumms(190, 95, 0.045, 0.25), 0, 0.6)
    setze(x, stoss(rng, 0.08, 1500, 0.8, "lp", 0.015, 0.0004), 0, 0.8)
    for tick, g in ((2, 1.0), (3.2, 0.55), (4.6, 0.65)):
        setze(x, stoss(rng, 0.035, rng.uniform(1200, 2300), 1.1, "bp", rng.uniform(0.003, 0.006), 0.0002), tick, g)
    setze(x, koerner(rng, 0.2, 70, 700, 3000, 0.0007, 0.0025, 1.8, 1.6), 2, 0.7)
    for tick, f, g in ((13, 800, 0.55), (17, 1100, 0.35), (21, 620, 0.6), (24, 950, 0.3), (29, 720, 0.28),
                       (34, 1250, 0.13)):
        setze(x, brett(rng, f, rng.uniform(0.007, 0.013)), tick, g, rng, 1.0)
    return raum(x, 0.2, 0.08, 2800)


# ---------- Ton ----------
def scherbe(rng, f0, tau, rausch=0.7):
    """Aufschlag einer Tonscherbe: kurze, stark gedaempfte Moden, wenig Nachklang."""
    out = moden(rng, [(f0, tau, 1.0), (f0 * 1.47, tau * 0.7, 0.6), (f0 * 2.09, tau * 0.5, 0.3)], tau * 6, 0.0003)
    s.add_into(out, stoss(rng, 0.014, min(f0 * 2.2, 3600), 1.0, "bp", 0.0025, 0.0002), 0, rausch)
    return out


def ton_a():
    """Scherben: hohler Topfschlag, Zerspringen in viele kurz klirrende Stuecke."""
    rng = random.Random(14585)
    x = s.zeros(s.n_of(0.9))
    # Schlag: Luft im Topf und Wandung
    setze(x, moden(rng, [(186, 0.06, 1.0), (640, 0.028, 0.55), (1130, 0.018, 0.35)], 0.35), 0, 0.7)
    setze(x, stoss(rng, 0.03, 2600, 0.8, "lp", 0.004, 0.0002), 0, 0.6)
    # Zerspringen (H+1)
    setze(x, stoss(rng, 0.12, 1500, 0.8, "bp", 0.022, 0.0004), 1, 1.0)
    for i in range(15):
        tick = 1 + 6.0 * rng.random() ** 1.6
        setze(x, scherbe(rng, rng.uniform(820, 2500), rng.uniform(0.008, 0.02)), tick, rng.uniform(0.2, 0.6))
    # Scherben am Boden 12..30, grosse Stuecke 17/20/23, Deckel 27
    for tick in (12, 13.5, 15, 16, 18.5, 21.5, 25, 29, 31):
        g = rng.uniform(0.14, 0.34) * (1.0 - 0.4 * (tick - 12) / 19)
        setze(x, scherbe(rng, rng.uniform(1100, 2600), rng.uniform(0.006, 0.014)), tick, g, rng, 0.8)
    for tick, f0 in ((17, 760), (20, 910), (23, 680)):
        setze(x, scherbe(rng, f0, 0.022), tick, 0.42, rng, 0.3)
    setze(x, scherbe(rng, 520, 0.034), 27, 0.55)
    setze(x, scherbe(rng, 560, 0.02), 31.5, 0.2)
    # Staub und Krumen
    setze(x, stoss(rng, 0.35, 2100, 0.6, "bp", 0.09, 0.02), 2, 0.09)
    for tick in (36, 40):
        setze(x, scherbe(rng, rng.uniform(1600, 2500), 0.005), tick, 0.07, rng, 1.5)
    return s.svf(raum(x, 0.25, 0.1, 3200), 4200, 0.707, "lp")


def ton_b(seed=14586):
    """Erdig: dicke Irdenware, dumpfes Brechen und Broeckeln, kaum Klang."""
    rng = random.Random(seed)
    x = s.zeros(s.n_of(0.9))
    setze(x, wumms(205, 118, 0.05, 0.3), 0, 0.8)
    setze(x, stoss(rng, 0.09, 1100, 0.8, "lp", 0.016, 0.0004), 0, 0.85)
    setze(x, moden(rng, [(392, 0.022, 1.0), (618, 0.015, 0.6)], 0.15), 0, 0.3)
    # Brechen: Knirschen aus vielen dumpfen Koernern und wenige schwere Stuecke
    setze(x, stoss(rng, 0.14, 720, 0.8, "bp", 0.03, 0.0006), 1, 1.0)
    setze(x, koerner(rng, 0.26, 110, 420, 1700, 0.001, 0.0035, 1.7, 1.3), 1, 0.85)
    for tick in (1.5, 3.0, 4.8):
        setze(x, scherbe(rng, rng.uniform(470, 880), 0.01, 1.6), tick, 0.55, rng, 0.3)
    for tick, f0, g in ((13, 690, 0.25), (17, 450, 0.5), (20, 540, 0.45), (23, 410, 0.5), (27, 340, 0.62),
                        (30, 620, 0.2)):
        setze(x, scherbe(rng, f0, 0.012, 1.8), tick, g, rng, 0.6)
        setze(x, stoss(rng, 0.05, f0 * 1.3, 0.8, "bp", 0.008), tick, g * 0.6)
    setze(x, koerner(rng, 0.45, 60, 600, 1900, 0.0008, 0.0025, 1.3), 18, 0.2)
    return s.svf(raum(x, 0.22, 0.08, 2200), 2800, 0.707, "lp")


# ---------- Kuerbis ----------
def patsch(rng, f_von, f_bis, tau, blase=0.4):
    """Weiches Stueck klatscht auf: Rauschen mit fallender Grenzfrequenz, dazu ein kurzes Schmatzen."""
    dauer = tau * 6
    n = s.n_of(dauer)
    freqs = [f_bis + (f_von - f_bis) * math.exp(-i / SR / (tau * 0.8)) for i in range(n)]
    out = s.mul(s.svf(s.white(n, rng), freqs, 1.6, "lp"), s.env_ad(n, 0.003, tau))
    if blase:
        f0 = rng.uniform(150, 240)
        hoch = [f0 * (1.0 + 1.1 * min(1.0, i / SR / 0.035)) for i in range(n)]
        s.add_into(out, s.mul(s.osc_sine(hoch), s.env_ad(n, 0.004, tau * 0.55, 0.008)), 0, blase)
    return out


def reissen(rng, dauer, f, q, rate, tau):
    """Nasses Reissen: Bandrauschen, dessen Pegel unregelmaessig flattert."""
    n = s.n_of(dauer)
    flattern = s.smooth_noise(n, rate, rng)
    out = s.svf(s.white(n, rng), f, q, "bp")
    out = [v * max(0.0, 0.35 + flattern[i]) for i, v in enumerate(out)]
    return s.mul(out, s.env_ad(n, 0.008, tau))


def weich_a():
    """Nass: Nachgeben, Aufreissen, klatschendes Fruchtfleisch und ein paar Kerne."""
    rng = random.Random(14587)
    x = s.zeros(s.n_of(0.98))
    # Nachgeben (H..H+4)
    setze(x, patsch(rng, 1500, 220, 0.04, 0.0), 0, 0.75)
    setze(x, wumms(135, 68, 0.07, 0.35), 0, 0.8)
    # Aufreissen (H+4)
    setze(x, reissen(rng, 0.28, 850, 1.0, 55, 0.07), 4, 0.95)
    setze(x, patsch(rng, 2600, 400, 0.032, 0.5), 4, 0.8)
    # Fruchtfleisch und Stuecke 16..40, Deckel 29, Stiel 31
    for tick, g in ((17, 0.5), (19, 0.32), (21, 0.58), (23, 0.3), (25, 0.5), (29, 0.72), (33, 0.42), (38, 0.24)):
        tau = rng.uniform(0.018, 0.034) if tick != 29 else 0.045
        setze(x, patsch(rng, rng.uniform(1400, 2600), rng.uniform(260, 420), tau, rng.uniform(0.2, 0.5)),
              tick, g, rng, 0.8)
    setze(x, klack(rng, 330, 0.012), 31, 0.14)
    for tick in (26, 30, 35, 41, 46):
        setze(x, stoss(rng, 0.012, rng.uniform(1700, 2600), 2.5, "bp", 0.002, 0.0002), tick, rng.uniform(0.06, 0.13),
              rng, 1.5)
    return s.svf(raum(x, 0.2, 0.07, 2800), 4200, 0.707, "lp")


def weich_b(seed=14588):
    """Hohl und knackig: Schale wie ein Holzkuerbis, harter Riss, Brocken fallen dumpf, kaum Naesse."""
    rng = random.Random(seed)
    x = s.zeros(s.n_of(0.98))
    setze(x, moden(rng, [(129, 0.06, 1.0), (207, 0.042, 0.7), (334, 0.025, 0.35)], 0.35), 0, 0.85)
    setze(x, stoss(rng, 0.07, 700, 0.8, "lp", 0.012, 0.001), 0, 0.6)
    # Schale reisst (H+4)
    for tick, g in ((4, 1.0), (5.1, 0.55), (6.6, 0.7)):
        setze(x, stoss(rng, 0.045, rng.uniform(850, 1350), 1.3, "bp", rng.uniform(0.005, 0.009), 0.0003), tick, g)
    setze(x, koerner(rng, 0.14, 40, 600, 1800, 0.0012, 0.004), 4, 0.55)
    setze(x, wumms(150, 72, 0.06, 0.3), 4, 0.6)
    # Brocken: kurze dumpfe Plumpser
    for tick, f, g in ((18, 150, 0.45), (21, 175, 0.55), (24, 128, 0.4), (29, 112, 0.72), (33, 160, 0.38),
                       (39, 190, 0.18)):
        setze(x, wumms(f * 1.6, f, 0.028, 0.18), tick, g, rng, 0.6)
        setze(x, stoss(rng, 0.08, rng.uniform(520, 800), 0.8, "lp", 0.015, 0.001), tick, g * 0.75, rng, 0.6)
    setze(x, klack(rng, 290, 0.016), 31, 0.2)
    return s.svf(raum(x, 0.2, 0.08, 2200), 3200, 0.707, "lp")


# ---------- Abschluss ----------
# Name -> (Baufunktion, lautestes 100-ms-Fenster in dBFS, Film)
KLAENGE = {
    "holz-gross-a": (holz_gross_a, -14.5, "fass"),
    "holz-gross-b": (holz_gross_b, -14.5, "fass"),
    "holz-klein-a": (holz_klein_a, -17.5, None),
    "holz-klein-b": (holz_klein_b, -17.5, None),
    "ton-a": (ton_a, -16.0, "urne"),
    "ton-b": (ton_b, -16.0, "urne"),
    "weich-a": (weich_a, -16.5, "kuerbis"),
    "weich-b": (weich_b, -16.5, "kuerbis"),
}
HOECHSTE_SPITZE = -3.5


def lautestes(x):
    f = s.n_of(0.1)
    return max(math.sqrt(sum(v * v for v in x[i:i + f]) / f) for i in range(0, max(1, len(x) - f), f // 4))


def abschluss(x, ziel_db):
    """Trittschall weg, leise Enden abschneiden, auf das Zielfenster pegeln; Spitzen nur so weit runden wie noetig."""
    x = s.svf(x, 45, 0.707, "hp")
    grenze = max(map(abs, x)) * s.lin(-42)
    letzte = max(i for i, v in enumerate(x) if abs(v) > grenze)
    x = s.pad(x, letzte + s.n_of(0.09))
    x = s.fade_edges(x, 1.0, 110.0)
    x = s.normalize(x, 1.0)
    drive = 0.8
    while True:
        y = [math.tanh(v * drive) / math.tanh(drive) for v in x]
        g = s.lin(ziel_db) / lautestes(y)
        if s.db(g) <= HOECHSTE_SPITZE or drive > 6.0:
            return s.scale(y, g)
        drive += 0.3


def schreibe(pfad, x):
    import struct
    import wave
    with wave.open(str(pfad), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(b"".join(struct.pack("<h", max(-32767, min(32767, int(round(v * 32767))))) for v in x))


def filme(quelle, ziel):
    """Legt jeden Klang ab dem sichtbaren Treffer unter den Nahkampf-Film (ohne Waffenklang)."""
    ziel.mkdir(exist_ok=True)
    for name, (_, _, film) in KLAENGE.items():
        if film is None:
            continue
        aus = ziel / f"{film}-{name[-1]}.mp4"
        subprocess.run(
            ["ffmpeg", "-y", "-hide_banner", "-loglevel", "error", "-i", str(quelle / f"{film}-nahkampf-2m.mp4"),
             "-i", str(HERE / f"{name}.wav"), "-filter_complex",
             f"[1:a]adelay={round(FILM_TREFFER * 1000)}:all=1,apad[a]", "-map", "0:v", "-map", "[a]", "-c:v", "copy",
             "-c:a", "aac", "-b:a", "192k", "-shortest", str(aus)], check=True)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--filme", type=Path, help="Ordner mit fass-, urne-, kuerbis-nahkampf-2m.mp4")
    a = ap.parse_args()
    summen, folge, zeiten = [], [], []
    for name, (bau, ziel_db, _) in KLAENGE.items():
        x = abschluss(bau(), ziel_db)
        pfad = HERE / f"{name}.wav"
        schreibe(pfad, x)
        summen.append(f"{hashlib.sha256(pfad.read_bytes()).hexdigest()}  {name}.wav")
        von = len(folge) / SR
        folge += x
        zeiten.append((name, von, len(folge) / SR))
        folge += s.zeros(s.n_of(PAUSE))
        print(f"{name}: {len(x) / SR:.2f} s, Spitze {s.db(max(map(abs, x))):.1f} dBFS")
    schreibe(HERE / "alle-nacheinander.wav", folge)
    (HERE / "wav.sha256").write_text("\n".join(summen) + "\n", encoding="ascii", newline="\n")
    for name, von, bis in zeiten:
        print(f"  {von:5.1f} - {bis:5.1f} s  {name}")
    if a.filme:
        filme(a.filme, HERE / "filme")


if __name__ == "__main__":
    main()
