"""Hoerprobe Soundtrack mit Beat, Runde 4 (Issue #907): zwei Dateien, Aenderungen nur am Motiv (r4-a) und zusaetzlich an der Snare (r4-b).

Aufruf:  python bauen_r4.py --aus <ordner> [--pegel] [--probe <ordner>]
  --pegel   nur die Pegel je Schicht vor dem Bauen ausgeben
  --probe   nur Einzelklaenge (Motivton, Snare Runde 3 und 4) als Messreihe ausgeben, kein Bauen des Loops
Umgebungsvariable SILVERASH_MUSIK_CACHE: Ordner fuer das zwischengespeicherte Chorbett.

Gegenueber Runde 3 (bauen_r3.py, wird importiert, Bett, Bass, Takt, Form und Tonfolge bleiben):
  Motiv: gleiche Tonfolge, eine Oktave tiefer (E4-Lage statt E5), anderes Instrument (gestrichene Stimme: langsamer Anstieg, natuerlicher
         Abfall der Teiltoene, langsame Bewegung der Helligkeit, spaetes Vibrato; alle Teiltoene exakt ganzzahlig, also kein Schweben),
         leiser, mehr Hall.
  r4-b:  zusaetzlich neue Snare (Feldtrommel: Fell mit Moden, lockerer Teppich).
"""
import argparse
import math
import os
import random
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

import bauen_r3 as R  # noqa: E402
import messen_vorlagen2 as V  # noqa: E402
from synth import SR, lin, n_of, svf, white  # noqa: E402

MOTIV_DB = -16.0         # Runde 3: -6,0 (Stem im Endpegel: Runde 3 -33,9 dBFS, Runde 4 Ziel etwa -37 dBFS)
MOTIV_SEND_R4 = 0.8      # Runde 3: 0,5 (mehr Hall)
KERBEN = []              # (Hz, Guete): schmale Luecke im Bett fuer das Motiv, nur wenn die Messung es verlangt


def gestrichen(m, dur, vel=1.0, seed=0):
    """Gestrichene Stimme. Teiltoene k = 1..13 streng ganzzahlig (eine gemeinsame Phase), Pegel k^-1 mal r(t)^(k-1): r bewegt sich langsam
    (Bogendruck, 0,9 Hz, Spielraum etwa 6 dB am 5. Teilton), Anstieg 70 ms (Cosinus), Vibrato 5 Hz, 8 Cent, setzt nach 0,25 s ein.
    Dazu etwas Bogenrauschen (Band um 1,3 kHz, -30 dB, nur im Anstieg staerker). Ausklang 0,14 s."""
    f = K_hz(m)
    rel = 0.14
    n = n_of(dur + rel)
    rng = random.Random(seed)
    noise = svf(white(n, rng), 1300.0, 0.8, "bp")
    out = [0.0] * n
    ph = 0.0
    tw = 2 * math.pi
    nk = 13
    for i in range(n):
        t = i / SR
        rise = 0.5 - 0.5 * math.cos(math.pi * min(1.0, t / 0.07))
        envr = 1.0 if t < dur else math.exp(-(t - dur) / 0.045)
        vib_amt = min(1.0, max(0.0, (t - 0.25) / 0.3))
        vib = 1.0 + vib_amt * 0.0046 * math.sin(tw * 5.0 * t)           # 8 Cent
        ph += f * vib / SR
        r = math.exp(-(0.20 + 0.10 * math.sin(tw * 0.9 * t + 3.86)))       # Helligkeit
        s = 0.0
        a = 1.0
        for k in range(1, nk + 1):
            if f * k < 4500.0:
                s += a / k * math.sin(tw * k * ph)
            a *= r
        out[i] = (s + 0.045 * noise[i] * (1.0 + 2.0 * math.exp(-t / 0.08))) * rise * envr
    fin = n_of(0.02)
    for j in range(min(fin, n)):
        out[n - 1 - j] *= 0.5 - 0.5 * math.cos(math.pi * j / fin)
    return [v * 0.35 * vel for v in out]


def K_hz(m):
    return 440.0 * 2 ** ((m - 69) / 12.0)


def snare4(fb=235.0, tau_body=0.04, tau_carpet=0.035, mix_carpet=1.5, seed=31, dur=0.5, level=1.0, stick_amp=0.55, anschlag=0.0012):
    """Feldtrommel: Fell mit vier Moden (1 : 1,59 : 2,14 : 2,65, hoehere schneller abklingend, Tonhoehe faellt zu Beginn um 12 %), Stockanschlag
    (weicher Rauschstoss, Tiefpass 2,2 kHz), lockerer Teppich (Rauschband 1,4 bis 6,5 kHz, setzt 6 ms spaeter und weich ein, klingt mit
    tau_carpet ab, durch zufaellige Stoesse (Rasseln) leicht ungleichmaessig)."""
    rng = random.Random(seed)
    n = n_of(dur)
    carpet = svf(svf(white(n, rng), 1400.0, 0.707, "hp"), 6500.0, 0.707, "lp")
    rattle = svf(white(n, rng), 90.0, 0.7, "lp")
    peak_r = max(abs(v) for v in rattle) or 1.0
    stick = svf(white(n_of(0.02), rng), 2200.0, 0.707, "lp")
    modes = ((1.0, 1.0, 1.0), (1.59, 0.55, 0.7), (2.14, 0.35, 0.55), (2.65, 0.2, 0.45))
    phs = [0.0] * len(modes)
    out = [0.0] * n
    tw = 2 * math.pi
    for i in range(n):
        t = i / SR
        drop = 1.0 + 0.12 * math.exp(-t / 0.018)
        s = 0.0
        for j, (ratio, amp, dec) in enumerate(modes):
            phs[j] += fb * ratio * drop / SR
            s += amp * math.sin(tw * phs[j]) * math.exp(-t / (tau_body * dec))
        s *= min(1.0, t / anschlag)
        c = carpet[i] * mix_carpet * math.exp(-t / tau_carpet) * (1.0 + 0.6 * rattle[i] / peak_r)
        c *= 0.5 - 0.5 * math.cos(math.pi * min(1.0, max(0.0, (t - 0.004) / 0.006)))
        s += c
        if i < len(stick):
            s += stick_amp * stick[i] * math.exp(-t / 0.003)
        out[i] = math.tanh(1.3 * s * level)
    return R._fade(out)


KIT3 = R.kit


def kit4():
    d = KIT3()
    d["snare"] = snare4(235.0, 0.04, 0.035, 1.5, 31)
    d["ghost"] = snare4(235.0, 0.03, 0.03, 1.4, 32, dur=0.25, level=0.9)
    return d


def motiv_tief():
    return [(b, s, m - 12, l, v) for b, s, m, l, v in R.MOTIV]


def einrichten():
    R.MOTIV = motiv_tief()
    R.hohe_stimme = gestrichen
    R.MIX["motiv"] = MOTIV_DB
    R.MOTIV_SEND = MOTIV_SEND_R4


def kerbe(chans, freqs):
    out = chans
    for f, q in freqs:
        out = [svf(c, f, q, "notch") for c in out]
    return out


def probe(ordner):
    ordner = Path(ordner)
    ordner.mkdir(parents=True, exist_ok=True)
    zeilen = []
    for nm, x in (("Runde 3 Hochstimme E5 (0,75 s)", R.hohe_stimme(76, 0.75, 1.0, 1)), ("Runde 4 gestrichen E4 (0,75 s)", gestrichen(64, 0.75, 1.0, 1)),
                  ("Runde 4 gestrichen E4 (1,4 s)", gestrichen(64, 1.4, 1.0, 1))):
        zeilen.append(V.zeile_ton(V.messen_ton_signal(x, SR, nm)))
    print("\n".join(V.KOPF_TON + zeilen))
    z2 = []
    for nm, x in (("Runde 3 Snare", R.snare3(190.0, 0.035, 0.045, 1.2, 22)), ("Runde 4 Feldtrommel-Snare", snare4())):
        z2.append(V.zeile_trommel(V.messen_trommel_signal(x, SR, nm)))
    print("\n".join(V.KOPF_TROMMEL + z2))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--aus")
    ap.add_argument("--pegel", action="store_true")
    ap.add_argument("--probe")
    a = ap.parse_args()
    if a.probe:
        probe(a.probe)
        return
    einrichten()
    cache = os.environ.get("SILVERASH_MUSIK_CACHE")
    cpath = Path(cache) / "b907-r4-bett.pkl" if cache else None
    out = Path(a.aus)
    (out / "stems").mkdir(parents=True, exist_ok=True)
    sha = []
    for var, kitfn in (("a", KIT3), ("b", kit4)):
        R.kit = kitfn
        rs = R.rohschichten(cpath)
        sch = R.schichten(rs)
        if KERBEN:
            sch["bett"] = kerbe(sch["bett"], KERBEN)
        print(R.pegel_ausgabe(sch, "Variante %s: Schichten vor der Kette" % var), flush=True)
        if a.pegel:
            continue
        res, stems, g, sc = R.bauen(sch)
        print(R.pegel_ausgabe(stems, "Variante %s: Stems im Endpegel" % var))
        print("Faktor sc %.3f g %.3f" % (sc, g))
        print("Naht Mischung:", R.naht(res))
        R.schreiben(out, "kampf-r4-" + var, res, sha)
        if var == "b":
            for k, nm in (("bett", "bett"), ("schlag", "schlagwerk"), ("bass", "bass"), ("motiv", "motiv")):
                print("Naht %s:" % nm, R.naht(stems[k]))
                R.schreiben(out / "stems", "kampf-r4-b-" + nm, stems[k], sha)
    if not a.pegel:
        with open(out / "wav.sha256", "w", encoding="utf-8", newline="\n") as h:
            h.write("\n".join(sha) + "\n")


if __name__ == "__main__":
    main()
