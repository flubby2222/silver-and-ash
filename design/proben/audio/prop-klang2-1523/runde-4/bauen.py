#!/usr/bin/env python3
"""Hoerprobe #1523, Runde 4: Gittertuer auf die Ticks der Oeffnungsbewegung, Fassung A (#1539).

Urteil des Menschen zur Runde 3: "laenge des quitschens sollte an die oeffnungsanimation angepasst sein."
    python design/proben/audio/prop-klang2-1523/runde-4/bauen.py
Drei Einzelklaenge zum Ausloesen im Spiel: Schloss (Tick 6), Quietschen (Tick 42, genau 80 Ticks), Anschlag (Tick 122,
zweiter Schlag 134), dazu die Mischung ab Tick 0 (Druck auf F) fuer den Film. A und B unterscheiden sich nur im
Verlauf des Quietschens. tempo-a.csv = Winkelgeschwindigkeit je Tick aus zeitverlauf.csv
(Branch chore/gittertuer-oeffnen-1539, Stand ad34081c, Spalte A_grad_je_s). Nur Standardbibliothek, feste Seeds.
"""
import hashlib
import importlib.util
import math
import random
import sys
from pathlib import Path

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
R3 = HERE.parent / "runde-3"
spec = importlib.util.spec_from_file_location("prop_r3", R3 / "bauen.py")
T = importlib.util.module_from_spec(spec)
spec.loader.exec_module(T)
Z, B, s, SR = T.Z, T.B, T.s, T.SR
leer, lege, korn, reiben, raum = T.leer, T.lege, T.korn, T.reiben, T.raum

TICK = SR // 60                                   # 735 Abtastwerte, ohne Rest
T_SCHLOSS, T_QUIETSCH, T_HALT, T_HALT2, T_RUHE = 6, 42, 122, 134, 142
V_VOLL = 80.0                                     # Grad/s bei voller Fahrt (Tick 66)

zeilen = (HERE / "tempo-a.csv").read_text(encoding="ascii").split()[1:]
TEMPO = [abs(float(z.split(";")[1])) for z in zeilen]


def tempo(tick):
    """Geschwindigkeit zwischen den Ticks linear."""
    i = min(int(tick), len(TEMPO) - 2)
    return TEMPO[i] + (TEMPO[i + 1] - TEMPO[i]) * (tick - i)


# Fassung -> (Tonhoehe Hz aus v/80, Pegel 0..1 aus v/80)
VERLAUF = {
    "a": (lambda u: 420 + 165 * u, lambda u: 0.14 + 0.86 * u ** 0.5),    # gleichmaessig, schnell voll da
    "b": (lambda u: 240 + 380 * u ** 2.2, lambda u: 0.12 + 0.88 * u),    # Huegel: tief an, hoch, sackt wieder
}


def huelle_ende(x, ab, bis, db):
    """Ab `ab` s zusaetzlich exponentiell leiser (bei `bis` s um db dB), danach weich auf null bis zum Dateiende."""
    n = len(x)
    out = []
    for i, v in enumerate(x):
        t = i / SR
        if t > ab:
            v *= 10 ** (-db * min(1.0, (t - ab) / (bis - ab)) / 20)
        if t > bis:
            v *= math.cos(0.5 * math.pi * min(1.0, (t - bis) / max(1e-6, (n - 1) / SR - bis))) ** 2
        out.append(v)
    return out


def auf_fenster(x, ziel_db, teil=None):
    return s.scale(x, s.lin(ziel_db) / B.lautestes(x[:teil] if teil else x))


def schloss():
    """Ab Tick 6: Buegel springt (6), Riegel gleitet (14) und schlaegt an (26), Schloss faellt auf Stein (36)."""
    rng = random.Random(152341)
    riegel, ansch, boden = ((n - T_SCHLOSS) / 60 for n in (14, 26, 36))
    x = leer(1.0)
    lege(x, Z.stab(rng, 1240, 0.012), 0.0, 0.35)
    lege(x, Z.stab(rng, 880, 0.012), 0.004, 0.25)
    lege(x, korn(rng, 1900, 3, 0.15), 0.0, 0.45)
    lang = ansch - riegel
    lege(x, reiben(rng, lang, 600, 2400, 160, 0.8), riegel, 0.2)
    q = T.quietschen_ruhig(random.Random(152342), lang, [(0, 500), (lang, 700)], 0.04, 0.03)
    lege(x, [v * (0.3 + 0.7 * (i / SR / lang) ** 1.5) for i, v in enumerate(q)], riegel, 0.55)
    for f0, tau, g in ((233, 0.03, 0.4), (317, 0.028, 0.35)):
        lege(x, B.eisen_schlag(rng, f0, tau), ansch, g)
    lege(x, Z.stab(rng, 640, 0.03), ansch, 0.45)
    lege(x, korn(rng, 1400, 7, 0.2), ansch, 0.7)
    lege(x, B.eisen_schlag(rng, 415, 0.014), boden, 0.55)      # Vorhaengeschloss: kurz, klein, schwer
    lege(x, Z.stab(rng, 745, 0.009), boden, 0.35)
    lege(x, korn(rng, 600, 14, 0.25, 0.3), boden, 0.75)
    lege(x, korn(rng, 2300, 4, 0.1), boden, 0.45)
    lege(x, Z.stab(rng, 820, 0.006), boden + 0.075, 0.18)      # einmal nachspringen (Tick 40,5), ab 42 liegt es
    lege(x, korn(rng, 1800, 3, 0.06), boden + 0.075, 0.24)
    x = s.svf(raum(x, 0.16, 0.07, 2800), 4200, 0.707, "lp")
    x = x[: (45 - T_SCHLOSS) * TICK]                           # Datei bis Tick 45, hoerbar bis 42
    return auf_fenster(s.fade_edges(huelle_ende(x, (41 - T_SCHLOSS) / 60, (43 - T_SCHLOSS) / 60, 30), 1.0, 1.0), -19.5)


def quietschen(fassung, ziel_db):
    """Genau Tick 42 bis 122. Tonhoehe und Pegel kommen Abtastwert fuer Abtastwert aus der Geschwindigkeit."""
    hz, pegel = VERLAUF[fassung]
    n = (T_HALT - T_QUIETSCH) * TICK
    dauer = n / SR
    bahn = [(i / 60, hz(min(1.0, tempo(T_QUIETSCH + i) / V_VOLL))) for i in range(T_HALT - T_QUIETSCH + 1)]
    q = T.quietschen_ruhig(random.Random(152333), dauer, bahn, 0.012, 0.001)
    q = s.normalize(q[:n], 1.0)
    reib = s.normalize(reiben(random.Random(152332), dauer, 110, 650, 30), 1.0)[:n]
    x = [(a + 0.1 * (reib[i] if i < len(reib) else 0.0)) * pegel(min(1.0, tempo(T_QUIETSCH + i / TICK) / V_VOLL))
         for i, a in enumerate(q)]
    x = s.svf(s.svf(raum(x, 0.24, 0.1, 2800), 4200, 0.707, "lp"), 45, 0.707, "hp")
    # der Halt schneidet ab: kein Nachklang ueber Tick 122 hinaus, der Anschlag setzt im selben Tick ein
    return auf_fenster(s.fade_edges(x[:n], 3.0, 24.0), ziel_db)


def anschlag(ziel_db):
    """Ab Tick 122: harter Anschlag, bei Tick 134 der zweite, leisere; ab Tick 142 Ruhe."""
    rng = random.Random(152343)
    zweiter = (T_HALT2 - T_HALT) / 60
    x = leer(0.8)
    Z.eisen_krach(rng, x, 0.0, 1.0)
    lege(x, Z.stab(rng, 610, 0.02), 0.07, 0.2)
    Z.eisen_krach(rng, x, zweiter, 0.42)
    x = s.svf(s.svf(raum(x, 0.2, 0.08, 2800), 4200, 0.707, "lp"), 45, 0.707, "hp")
    x = x[: (147 - T_HALT) * TICK]                             # Datei bis Tick 147, hoerbar bis 142
    x = huelle_ende(x, (141 - T_HALT) / 60, (145 - T_HALT) / 60, 24)
    return auf_fenster(s.fade_edges(x, 1.0, 1.0), ziel_db, int(zweiter * SR))


def mischung(teile):
    """[(Tick, Samples)] auf die Ticks seit dem Druck auf F gelegt."""
    x = [0.0] * (150 * TICK)
    for tick, teil in teile:
        s.add_into(x, teil, tick * TICK, 1.0)
    return x


def baue():
    pegel_q, pegel_a = T.pegel_neu_a()
    dateien = {"gitter-schloss": schloss()}
    for f in VERLAUF:
        dateien[f"gitter-quietschen-{f}"] = quietschen(f, pegel_q)
    dateien["gitter-anschlag"] = anschlag(pegel_a)
    for f in VERLAUF:
        dateien[f"gitter-mischung-{f}"] = mischung([(T_SCHLOSS, dateien["gitter-schloss"]),
                                                    (T_QUIETSCH, dateien[f"gitter-quietschen-{f}"]),
                                                    (T_HALT, dateien["gitter-anschlag"])])
    return dateien


def main():
    summen = []
    for name, x in baue().items():
        pfad = HERE / f"{name}.wav"
        B.schreibe(pfad, x)
        summen.append(f"{hashlib.sha256(pfad.read_bytes()).hexdigest()}  {name}.wav")
        spitze = s.db(max(map(abs, x)))
        assert spitze <= -1.0, (name, spitze)
        print(f"{name}: {len(x) / SR:.3f} s, Spitze {spitze:.1f} dBFS, Fenster {s.db(B.lautestes(x)):.1f} dBFS")
    (HERE / "wav.sha256").write_text("\n".join(summen) + "\n", encoding="ascii", newline="\n")


if __name__ == "__main__":
    main()
