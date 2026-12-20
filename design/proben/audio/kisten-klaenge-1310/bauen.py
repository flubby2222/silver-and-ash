# -*- coding: utf-8 -*-
"""Kisten-Klaenge (Hoerprobe #1310): fuenf Schlaege je Stufe, Begleitklaenge, Ablaeufe nach Zeittabelle.

Aufruf: python bauen.py <Ausgabeordner> [--zeiten <Ordner der Animationsprobe>]
Alles per Synthese (tools/audio/synth.py), deterministisch (feste Seeds).
Zeiten in Ticks (60 je s) aus r4_zeitverlauf.md; die Blitz-Ticks kommen aus r2_kiste_zeit.flash_starts
(nur gelesen), fallen zurueck auf eine eingebaute Kopie, wenn der Ordner fehlt.
"""
import importlib.util
import math
import os
import random
import sys

HIER = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HIER, "..", "..", "..", "..", "tools", "audio"))
sys.dont_write_bytecode = True
import synth as S  # noqa: E402

TICK = 1.0 / 60.0
T0, GAP = 74, 54
SCHLAG_TICKS = [T0 + GAP * k for k in range(5)]          # 74 128 182 236 290
NAMEN = ["common", "rare", "epic", "legendary", "vampiric"]
CLIP_NACHLAUF = {1: 122, 2: 122, 3: 122, 4: 122, 5: 182}  # Ticks nach total(stufe): Laenge der stummen Clips
FUND_NACH = 18       # Fund taucht 18 Ticks nach dem Schlag auf
SCHIMMER_NACH = 26   # Schimmer startet 8 Ticks spaeter
SCHIMMER_PERIODE = 1.73
SCHERBEN_NACH = 76   # burst_tick = total + 30 = Schlag + 18 + 28 + 30

# Stufentabelle: je Stufe steigert sich Gewicht (Koerper tiefer, laenger), Helligkeit (Anschlag), Ausklang (Teiltoene)
STUFE = [
    dict(name="common", drive=1.0,    fc=1100, a_tau=0.030, f0=125, f1=72, b_tau=0.090, b_g=0.85, sub=None,
         teile=[], hall=(0.22, 0.10), laenge=0.50, spitze=-10.0, seed=11),
    dict(name="rare", drive=1.5,      fc=1500, a_tau=0.040, f0=108, f1=60, b_tau=0.130, b_g=1.00, sub=None,
         teile=[(310, 0.10, 0.16)], hall=(0.28, 0.14), laenge=0.65, spitze=-8.5, seed=12),
    dict(name="epic", drive=2.0,      fc=2000, a_tau=0.050, f0=96, f1=52, b_tau=0.170, b_g=1.05, sub=None,
         teile=[(233, 0.13, 0.24), (587, 0.09, 0.18), (1214, 0.05, 0.12)], hall=(0.34, 0.17), laenge=0.80, spitze=-7.0, seed=13),
    dict(name="legendary", drive=2.6, fc=2700, a_tau=0.060, f0=86, f1=46, b_tau=0.200, b_g=1.10, sub=(48, 0.30, 0.55),
         teile=[(176, 0.15, 0.30), (452, 0.11, 0.24), (1011, 0.08, 0.19), (2263, 0.05, 0.14)], hall=(0.40, 0.20), laenge=1.00, spitze=-5.5, seed=14),
    dict(name="vampiric", drive=3.4,  fc=3300, a_tau=0.070, f0=72, f1=36, b_tau=0.300, b_g=1.15, sub=(36, 0.60, 0.95),
         teile=[(98, 0.20, 0.80), (235, 0.15, 0.62), (402, 0.11, 0.50), (617, 0.08, 0.38), (892, 0.05, 0.28)], hall=(0.60, 0.26), laenge=1.80, spitze=-3.5, seed=15),
]


def schlag_roh(p, laenge, seed, skala=1.0):
    """Ein Schlag: Anschlag (gefiltertes Rauschen), Koerper (fallender Sinus plus Sub), Ausklang (unharmonische Teiltoene)."""
    n = S.n_of(laenge)
    rng = random.Random(seed)
    # Anschlag
    ans = S.mul(S.svf(S.white(n, rng), p["fc"], 0.8, "lp"), S.env_ad(n, 0.0008, p["a_tau"]))
    # Koerper
    f = S.curve(n, [(0.0, p["f0"]), (0.12, p["f1"]), (laenge, p["f1"] * 0.92)])
    koerper = S.mul(S.osc_sine(f), S.env_ad(n, 0.0015, p["b_tau"]))
    koerper = S.scale(koerper, p["b_g"] * 0.7)
    if p["sub"]:
        sf, st, sg = p["sub"]
        sub = S.mul(S.sine(n, sf), S.env_ad(n, 0.004, st))
        S.add_into(koerper, sub, 0, sg)
    # Ausklang (Eisenbeschlag): unharmonische Teiltoene, leicht verstimmt gegeneinander
    aus = S.zeros(n)
    for i, (fr, g, tau) in enumerate(p["teile"]):
        t = S.mul(S.sine(n, fr, 0.7 * i), S.env_ad(n, 0.003, tau))
        S.add_into(aus, t, 0, g)
    mix = S.zeros(n)
    S.add_into(mix, ans, 0, 1.8)
    S.add_into(mix, koerper, 0, 1.0)
    S.add_into(mix, aus, 0, 1.0)
    # Gewicht hoerbar machen, auch wo Lautsprecher nicht bis 40 Hz reichen: je Stufe staerker saettigen (Obertoene des Koerpers)
    drive = p.get("drive", 1.0)
    mix = [math.tanh(drive * v) / math.tanh(drive) for v in mix]
    rt, wet = p["hall"]
    h = S.reverb(S.svf(mix, 2500, 0.7, "lp"), rt, size=0.8, damp_hz=2500.0, tail=0.0, seed=seed)
    out = S.zeros(n)
    S.add_into(out, mix, 0, 1.0)
    S.add_into(out, h, 0, wet)
    return [v * skala for v in out]


def schlag(stufe_idx):
    p = STUFE[stufe_idx]
    x = schlag_roh(p, p["laenge"], p["seed"])
    # weiche Huellkurve auf null (Regel 7): Kosinus ueber die letzten 40 Prozent
    n = len(x)
    for i in range(int(n * 0.6), n):
        u = (i - int(n * 0.6)) / (n - int(n * 0.6))
        x[i] *= 0.5 + 0.5 * math.cos(math.pi * u)
    return S.finish(x, p["spitze"], fade_in_ms=0.5, fade_out_ms=30.0)


def klick(laenge, fc_lo, fc_hi, tau, seed, ton=None):
    """Kurzer Knack: bandpassgefiltertes Rauschen, optional mit Ton."""
    n = S.n_of(laenge)
    rng = random.Random(seed)
    r = S.svf(S.white(n, rng), (fc_lo + fc_hi) / 2.0, 1.4, "bp")
    x = S.mul(r, S.env_ad(n, 0.0004, tau))
    if ton:
        S.add_into(x, S.mul(S.sine(n, ton), S.env_ad(n, 0.0004, tau * 1.5)), 0, 0.5)
    return x


def knacken_deckel():
    """Tick 0-10 Knacken, 10-24 Deckel schlaegt auf, Anschlag Tick 24, Nachfedern 30 / 39,5 / 45."""
    n = S.n_of(1.15)
    out = S.zeros(n)
    # Knacken: Holz bricht auf, unregelmaessig (Ticks 0, 2.5, 4, 7, 9)
    for k, (tk, g, lo, hi) in enumerate([(0, 1.0, 900, 2200), (2.5, 0.7, 1400, 3000), (4, 0.9, 700, 1800), (7, 0.6, 1800, 3400), (9, 0.8, 1000, 2400)]):
        S.add_into(out, klick(0.05, lo, hi, 0.010, 100 + k, ton=210 + 40 * k), S.n_of(tk * TICK), 0.55 * g)
    # Deckel schwingt auf: dunkles Rauschen, anschwellend (Ticks 10-24), Scharnier knarrt
    m = S.n_of(14 * TICK)
    rng = random.Random(77)
    sw = S.svf(S.white(m, rng), S.curve(m, [(0, 250), (14 * TICK, 700)]), 0.9, "lp")
    sw = S.mul(sw, S.env_points(m, [(0, 0.0), (12 * TICK, 0.35), (14 * TICK, 0.0)]))
    S.add_into(out, sw, S.n_of(10 * TICK), 0.5)
    # Anschlag bei Tick 24 (Holz auf Holz, leichter als Schlag 1) und Nachfedern
    base = schlag_roh(dict(STUFE[0], fc=1300, f0=135, f1=80, b_tau=0.07, hall=(0.2, 0.08)), 0.45, 301, 1.0)
    for tk, g in [(24, 1.0), (30, 0.33), (39.5, 0.18), (45, 0.09)]:
        S.add_into(out, base, S.n_of(tk * TICK), g * 0.9)
    return S.finish(out, -14.0, length=1.15, fade_in_ms=0.5, fade_out_ms=40.0)


def blitz(pos):
    """Ein Blitz-Tick: pos 0..1 (Fortschritt der Folge) hebt die Tonhoehe. Dauer 60 ms."""
    n = S.n_of(0.06)
    f = 1700 + 1500 * pos
    t = S.mul(S.sine(n, f), S.env_ad(n, 0.0005, 0.010))
    r = S.mul(S.svf(S.white(n, random.Random(int(pos * 1000) + 5)), 5200, 1.0, "hp"), S.env_ad(n, 0.0003, 0.004))
    out = S.zeros(n)
    S.add_into(out, t, 0, 0.8)
    S.add_into(out, r, 0, 0.5)
    return S.fade_edges(out, 0.3, 8.0)


def blitzfolge_roh():
    """Durchlauf-Geraeusch der Common-Folge (12-62 Ticks, 8 Blitze) als eigene Datei, Ticks aus Runde 4."""
    ticks = [12, 16, 20, 24, 28, 33, 38, 48]
    n = S.n_of(1.15)
    out = S.zeros(n)
    for i, tk in enumerate(ticks):
        S.add_into(out, blitz(i / (len(ticks) - 1)), S.n_of(tk * TICK), 1.0)
    return S.finish(out, -18.0, length=1.15, fade_in_ms=0.3, fade_out_ms=30.0)


def funkeln_stoss(seed):
    """Ein Funkeln-Durchgang (Periode 1,73 s): fuenf hohe, kurze Glitzertoene, ungleich verteilt."""
    n = S.n_of(SCHIMMER_PERIODE)
    out = S.zeros(n)
    rng = random.Random(seed)
    for t, f, g in [(0.00, 5400, 1.0), (0.21, 6700, 0.6), (0.47, 4800, 0.8), (0.83, 7400, 0.5), (1.18, 5900, 0.7)]:
        m = S.n_of(0.22)
        ping = S.mul(S.sine(m, f), S.env_ad(m, 0.002, 0.045))
        ping = [v + 0.4 * w for v, w in zip(ping, S.mul(S.sine(m, f * 1.51), S.env_ad(m, 0.002, 0.025)))]
        S.add_into(out, ping, S.n_of(t), g * (0.8 + 0.2 * rng.random()))
    return out


FUNK_G = None


def funkeln_paar():
    """Zwei Durchgaenge (je 1,73 s), mit gemeinsamem Faktor auf Spitze -24 dBFS."""
    x, y = funkeln_stoss(3), funkeln_stoss(4)
    g = S.lin(-24.0) / max(max(abs(v) for v in x), max(abs(v) for v in y))
    return S.scale(x, g), S.scale(y, g)


def funkeln():
    x, y = funkeln_paar()
    return S.finish(x + y, -24.0, fade_in_ms=2.0, fade_out_ms=40.0)


def scherben():
    """Schwarzer Filter splittert in neun grossen Scherben ab: Riss, dann Aufschlaege (Tick 0-56 plus Nachhall)."""
    n = S.n_of(1.5)
    out = S.zeros(n)
    rng = random.Random(4242)
    S.add_into(out, klick(0.12, 1500, 4200, 0.030, 900, ton=1180), 0, 1.0)      # Riss
    for i in range(9):
        t = 0.10 + 0.8 * rng.random()
        fc = rng.uniform(1800, 4600)
        k = klick(0.09, fc * 0.8, fc * 1.2, rng.uniform(0.012, 0.03), 910 + i, ton=fc * 0.5)
        S.add_into(out, k, S.n_of(t), 0.55 + 0.3 * rng.random())
        S.add_into(out, k, S.n_of(t + 0.07 + 0.05 * rng.random()), 0.25)      # Aufprallen
    return S.finish(out, -12.0, length=1.5, fade_in_ms=0.3, fade_out_ms=60.0)


def flash_ticks(stufe, zeiten_dir):
    if zeiten_dir:
        pfad = os.path.join(zeiten_dir, "r2_kiste_zeit.py")
        spec = importlib.util.spec_from_file_location("r2z", pfad)
        m = importlib.util.module_from_spec(spec)
        sys.path.insert(0, zeiten_dir)
        spec.loader.exec_module(m)
        m.T0 = T0
        return [t for t, _ in m.flash_starts(stufe)]
    raise SystemExit("Blitz-Ticks: --zeiten <Ordner> noetig")


def ablauf(stufe, schlaege, knack, blitze, funk, scher, zeiten_dir):
    funk_a, funk_b = funk
    """Setzt den Ablauf einer Stufe (1..5) nach der Zeittabelle zusammen. Gibt (Samples, Ticks, Ereignisliste)."""
    total = SCHLAG_TICKS[stufe - 1] + FUND_NACH + 28
    ticks = total + CLIP_NACHLAUF[stufe]
    n = S.n_of(ticks * TICK)
    out = S.zeros(n)
    ev = []
    S.add_into(out, knack, 0, 1.0)
    ev.append((0, "Knacken/Deckel"))
    bt = flash_ticks(stufe, zeiten_dir)
    fl = [t for t in bt if t not in SCHLAG_TICKS[:stufe]]
    for i, t in enumerate(fl):
        S.add_into(out, blitze[i * len(blitze) // len(fl)], S.n_of(t * TICK), 1.0)
    ev.append((fl[0], "%d Blitze (%d..%d)" % (len(fl), fl[0], fl[-1])))
    for k in range(stufe):
        S.add_into(out, schlaege[k], S.n_of(SCHLAG_TICKS[k] * TICK), 1.0)
        ev.append((SCHLAG_TICKS[k], "Schlag %d %s" % (k + 1, NAMEN[k])))
    start = SCHLAG_TICKS[stufe - 1] + SCHIMMER_NACH
    t = start * TICK
    i = 0
    while t < ticks * TICK - 0.9:
        S.add_into(out, (funk_a, funk_b)[i % 2], S.n_of(t), 1.0)
        t += SCHIMMER_PERIODE
        i += 1
    ev.append((start, "Schimmer ab, Periode 1,73 s"))
    if stufe == 5:
        sb = SCHLAG_TICKS[4] + SCHERBEN_NACH
        S.add_into(out, scher, S.n_of(sb * TICK), 1.0)
        ev.append((sb, "Scherben (schwarzer Filter)"))
    # Sicherheitsrand: letzte 250 ms weich auf null (Sample-Ende), sonst absolute Pegel behalten
    fo = S.n_of(0.25)
    for j in range(fo):
        out[n - 1 - j] *= 0.5 - 0.5 * math.cos(math.pi * j / fo)
    return out, ticks, ev


def main():
    args = sys.argv[1:]
    aus = args[0]
    zeiten = args[args.index("--zeiten") + 1] if "--zeiten" in args else None
    os.makedirs(aus, exist_ok=True)
    schlaege = [schlag(i) for i in range(5)]
    for i, x in enumerate(schlaege):
        S.write_wav(os.path.join(aus, "schlag-%d-%s.wav" % (i + 1, NAMEN[i])), [x])
    knack = knacken_deckel()
    S.write_wav(os.path.join(aus, "begleit-knacken-deckel.wav"), [knack])
    folge = blitzfolge_roh()
    S.write_wav(os.path.join(aus, "begleit-blitzfolge-common.wav"), [folge])
    funk = funkeln()
    S.write_wav(os.path.join(aus, "begleit-funkeln.wav"), [funk])
    scher = scherben()
    S.write_wav(os.path.join(aus, "begleit-scherben.wav"), [scher])
    blitze = [S.scale(blitz(i / 9.0), 0.5) for i in range(10)]   # Blitz-Pegel: Spitze rund -24 dBFS
    blitze = [S.scale(b, S.lin(-24.0) / max(1e-9, max(abs(v) for v in b))) for b in blitze]
    knack_m = S.scale(knack, 1.0)
    log = []
    for stufe in range(1, 6):
        x, ticks, ev = ablauf(stufe, schlaege, knack_m, blitze, funkeln_paar(), scher, zeiten)
        S.write_wav(os.path.join(aus, "ablauf-%d-fund-%s.wav" % (stufe, NAMEN[stufe - 1])), [x])
        log.append((stufe, ticks, ev))
    with open(os.path.join(aus, "ablauf-ereignisse.txt"), "w", encoding="utf-8") as f:
        for stufe, ticks, ev in log:
            f.write("Fund %s: %d Ticks (%.3f s)\n" % (NAMEN[stufe - 1], ticks, ticks * TICK))
            for t, name in ev:
                f.write("  Tick %4d (%.3f s)  %s\n" % (t, t * TICK, name))
    print("fertig", aus)


if __name__ == "__main__":
    main()
