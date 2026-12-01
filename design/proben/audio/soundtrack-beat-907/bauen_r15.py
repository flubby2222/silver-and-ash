"""Hoerprobe Soundtrack mit Beat, Runde 15 (Issue #907): vier neue synthetische Ersatzklaenge fuer Snare und Geisterschlag (a bis d) und ein Stueck ohne beide.

Aufruf:  python bauen_r15.py --aus <ordner> --tmp <ordner> --stufen a,b,c,d,ohne      (baut Doppellaeufe, braucht SILVERASH_MUSIK_CACHE)
         python bauen_r15.py --klang <ordner>                                           (nur Einzelproben und Klangmessung, braucht keinen Cache)
Alles andere (Kick, Toms, Hi-Hat, Bass, Bett, Glocke, Motiv, Noten, Tempo, Aufbau, Schleife) und die ganze Mischkette sind die von `bauen_r14.py`
(r14-9b-mix); nur das Kit aendert sich. Jeder Ersatzklang wird wie in Runde 13 auf den Effektivwert der alten Stimme (ganze Spur, trocken) gebracht
(`TRIM_DB` fuer gewollte Abweichungen), danach gleiche Lautheit wie `runde14/hub-r14-9b-mix-2x.ogg`. Grundton aller vier: 235 Hz (Koerperton der alten Snare).
Kein Rauschen, kein Zufall, kein Nachbau eines echten Instruments.
  a  Weicher Puls: Sinus 235 Hz (plus leiser 2. Teilton), 14 ms weicher Einsatz (Kosinus-Anstieg), kein Tonhoehenabfall, kein Anschlag.
  b  Dunkler Saege-Stab: bandbegrenzte Saegezahnreihe auf 235 Hz, Teiltoene mit 1/k und einem Tiefpass um 700 Hz stark abgesenkt; 3 ms Einsatz, kurzer Abfall.
  c  Kurzer Tick: Sinusstoss 235 Hz im Hann-Fenster (28 ms, Geisterschlag 18 ms), um 6 dB leiser; keine Ausklingfahne.
  d  Dreiklang-Stoss: drei Sinus (235 Hz, Quinte 1,5x, Oktave 2x) mit 8 ms Einsatz und mittlerem Abfall, der Klang passt als Akkord zur Chorflaeche.
  ohne: Snare und Geisterschlag fehlen; die uebrigen Einsaetze und ihr absoluter Pegel bleiben (`drums_neu` rechnet die Spitzenaenderung heraus).
"""
import argparse
import math
import os
import pickle
import sys
from multiprocessing import Pool
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

import bauen_r14 as B14  # noqa: E402,I001
import bauen_r13 as B13  # noqa: E402
import bauen_r11 as B11  # noqa: E402
import bauen_r9 as B9  # noqa: E402
import bauen_r8 as B8  # noqa: E402
import bauen_r7 as B7  # noqa: E402
import bauen_r3 as R  # noqa: E402
import bauen_r6 as B6  # noqa: E402
from synth import SR, n_of  # noqa: E402

F0 = B13.F_KOERPER
STIMMEN = ("snare", "ghost")
# je Fassung und Stimme: Abfallzeit tau (s), Dauer (s)
PAR = {
    "a": {"snare": (0.055, 0.45), "ghost": (0.038, 0.30)},
    "b": {"snare": (0.045, 0.35), "ghost": (0.032, 0.25)},
    "c": {"snare": (0.028, 0.040), "ghost": (0.018, 0.030)},
    "d": {"snare": (0.090, 0.45), "ghost": (0.060, 0.30)},
}
TRIM_DB = {"a": 0.0, "b": 0.0, "c": -6.0, "d": 0.0}
PEGEL = B13.PEGEL
REF = HERE / "runde14" / "hub-r14-9b-mix-2x.ogg"
NAME = "hub-r15-%s-2x"


def klang_a(tau, dur, level):
    n = n_of(dur)
    out = []
    for i in range(n):
        t = i / SR
        a = 0.5 - 0.5 * math.cos(math.pi * min(1.0, t / 0.014))
        s = math.sin(2 * math.pi * F0 * t) + 0.15 * math.sin(2 * math.pi * 2 * F0 * t)
        out.append(level * a * s * math.exp(-t / tau))
    return R._fade(out)


def klang_b(tau, dur, level, knick=700.0, kmax=8):
    n = n_of(dur)
    amp = [(1.0 / k) / (1.0 + (k * F0 / knick) ** 2) for k in range(1, kmax + 1)]
    out = []
    for i in range(n):
        t = i / SR
        a = min(1.0, t / 0.003)
        s = sum(amp[k - 1] * math.sin(2 * math.pi * k * F0 * t) for k in range(1, kmax + 1))
        out.append(level * a * s * math.exp(-t / tau))
    return R._fade(out)


def klang_c(tau, dur, level):
    n = n_of(dur)
    out = []
    for i in range(n):
        t = i / SR
        w = 0.5 - 0.5 * math.cos(2 * math.pi * i / max(1, n - 1))
        out.append(level * w * math.sin(2 * math.pi * F0 * t) * math.exp(-t / (tau * 4.0)))
    return out


def klang_d(tau, dur, level):
    n = n_of(dur)
    out = []
    for i in range(n):
        t = i / SR
        a = min(1.0, t / 0.008)
        s = math.sin(2 * math.pi * F0 * t) + 0.6 * math.sin(2 * math.pi * 1.5 * F0 * t) + 0.4 * math.sin(2 * math.pi * 2.0 * F0 * t)
        out.append(level * a * s * math.exp(-t / tau))
    return R._fade(out)


BAUER = {"a": klang_a, "b": klang_b, "c": klang_c, "d": klang_d}


def ersatz(nm, st):
    tau, dur = PAR[st][nm]
    return BAUER[st](tau, dur, PEGEL[nm])


def kit_fassung(kit0, ev, st):
    """Kit mit Ersatz fuer Snare und Geisterschlag, auf den Effektivwert der alten Stimme gebracht (wie Runde 13)."""
    kit = dict(kit0)
    faktor = {}
    for nm in STIMMEN:
        e = [x for x in ev if x[1] == nm]
        neu = ersatz(nm, st)
        r0 = B11.rms(R.hits(e, kit0, 5, 0.0))
        r1 = B11.rms(R.hits(e, dict(kit0, **{nm: neu}), 5, 0.0))
        faktor[nm] = r0 / r1 * 10 ** (TRIM_DB[st] / 20.0)
        kit[nm] = [v * faktor[nm] for v in neu]
    return kit, faktor


# --- Klangmessung -----------------------------------------------------------------------------------------------------

RASTER = [40.0 * (8000.0 / 40.0) ** (i / 199.0) for i in range(200)]


def goertzel(x, f):
    w = 2 * math.pi * f / SR
    c = 2 * math.cos(w)
    s1 = s2 = 0.0
    for v in x:
        s0 = v + c * s1 - s2
        s2 = s1
        s1 = s0
    return (s1 * s1 + s2 * s2 - c * s1 * s2) / len(x) ** 2


def messen_klang(x):
    pk = max(abs(v) for v in x)
    rms = math.sqrt(sum(v * v for v in x) / len(x))
    blk = n_of(0.002)
    env = [math.sqrt(sum(v * v for v in x[i:i + blk]) / blk) for i in range(0, len(x) - blk, blk)]
    emax = max(env)
    ipk = env.index(emax)
    att = next((i for i, e in enumerate(env) if e >= 0.9 * emax), 0) * 2.0
    def abfall(db):
        thr = emax * 10 ** (-db / 20.0)
        for i in range(ipk, len(env)):
            if env[i] < thr:
                return (i - ipk) * 2.0
        return float("nan")
    sp = [(f, goertzel(x, f)) for f in RASTER]
    ges = sum(e for _, e in sp)
    schwer = sum(f * e for f, e in sp) / ges
    spitze = max(sp, key=lambda fe: fe[1])[0]
    um = sum(e for f, e in sp if 0.85 * F0 <= f <= 1.15 * F0) / ges
    ueber3 = sum(e for f, e in sp if f >= 3000) / ges
    nutz = [e for f, e in sp if 100 <= f <= 6000]
    flach = math.exp(sum(math.log(e + 1e-30) for e in nutz) / len(nutz)) / (sum(nutz) / len(nutz) + 1e-30)
    return dict(spitze=20 * math.log10(pk), rms=20 * math.log10(rms), crest=20 * math.log10(pk / rms), anstieg_ms=att, t20_ms=abfall(20), t40_ms=abfall(40),
                schwerpunkt=schwer, grundton=spitze, anteil_um_grundton=100 * um, ueber3k=100 * ueber3, flachheit=flach, laenge_ms=1000.0 * len(x) / SR)


def klang_zeile(name, m):
    return ("| %s | %.0f | %.1f | %.1f | %.1f | %.0f | %.0f | %.0f | %.0f | %.0f %% | %.2f %% | %.3f |"
            % (name, m["laenge_ms"], m["spitze"], m["crest"], m["anstieg_ms"], m["t20_ms"], m["t40_ms"], m["schwerpunkt"], m["grundton"], m["anteil_um_grundton"], m["ueber3k"], m["flachheit"]))


def klang(out):
    out = Path(out)
    out.mkdir(parents=True, exist_ok=True)
    B7.setup()
    B8.MIX0.update(R.MIX)
    kit0 = R.kit()
    ev = [(t, nm, g * B11.GAINS[nm]) for t, nm, g in B7.drum_events7()]
    zeilen = ["| Klang | Laenge ms | Spitze dBFS | Crest dB | Anstieg ms | -20 dB nach ms | -40 dB nach ms | Schwerpunkt Hz | Spitze im Spektrum Hz | Energie 200-270 Hz | Anteil ueber 3 kHz | Flachheit 100-6000 Hz |",
              "|---|---|---|---|---|---|---|---|---|---|---|---|"]
    saetze = []
    stimmen = {}
    for nm in STIMMEN:
        stimmen[("r9-b", nm)] = kit0[nm]
        stimmen[("r13-a", nm)] = B13.ersatz(nm, "a")
        stimmen[("r13-b", nm)] = B13.ersatz(nm, "b")
    for st in "abcd":
        kit, faktor = kit_fassung(kit0, ev, st)
        for nm in STIMMEN:
            stimmen[("r15-" + st, nm)] = kit[nm]
            saetze.append("r15-%s %s: Abgleichfaktor %.3f" % (st, nm, faktor[nm]))
    sha = []
    for (fs, nm), x in stimmen.items():
        zeilen.append(klang_zeile("%s %s" % (fs, "Snare" if nm == "snare" else "Geisterschlag"), messen_klang(x)))
        if fs.startswith("r15-"):
            pk = max(abs(v) for v in x)
            y = [v / pk * 10 ** (-3.0 / 20.0) for v in x] + [0.0] * n_of(0.05)
            R.schreiben(out, "%s-%s" % (fs[-1], "snare" if nm == "snare" else "geisterschlag"), [y], sha)
    print("\n".join(zeilen))
    print("\n".join(saetze))
    # Sammeldatei: je Fassung Snare, Geisterschlag, Snare mit Pausen (trocken, auf Spitze -3 dBFS einzeln)
    sam = []
    for st in "abcd":
        for nm in ("snare", "ghost", "snare"):
            x = stimmen[("r15-" + st, nm)]
            pk = max(abs(v) for v in x)
            sam += [v / pk * 10 ** (-3.0 / 20.0) for v in x] + [0.0] * n_of(0.7)
        sam += [0.0] * n_of(0.8)
    R.schreiben(out, "sammel-a-bis-d", [sam], sha)
    with open(out / "einzelproben.sha256", "w", encoding="utf-8", newline="\n") as h:
        h.write("\n".join(sha) + "\n")


# --- Stuecke -----------------------------------------------------------------------------------------------------------

def stueck(st, rs0, motiv_b, pk_a, kit0, ev, tmp, out, ziel, sha, pool):
    B8.mit_stufe(B14.B_R9B)
    if st == "ohne":
        ev2 = [e for e in ev if e[1] not in STIMMEN]
        rs, k, pk0, pk1 = B11.drums_neu(rs0, kit0, ev2)
        kit, ev_b = kit0, ev2
    else:
        kit, faktor = kit_fassung(kit0, ev, st)
        rs, k, pk0, pk1 = B11.drums_neu(rs0, kit, ev)
        ev_b = ev
        print("Fassung %s: Abgleichfaktor je Stimme %s" % (st, {n: round(v, 3) for n, v in faktor.items()}), flush=True)
    korr = 20 * math.log10(k)
    R.MIX["drums"] += korr
    print("Fassung %s: Spitze Schlagwerk r9-b %.4f, neu %.4f (Korrektur MIX drums %+.2f dB)" % (st, pk0, pk1, korr), flush=True)
    sp = B14.trockene_spuren(rs, motiv_b, pk_a, kit, ev_b)
    print("Probe Schlagwerk-Spuren: %.2e" % sp.pop("_probe"), flush=True)
    protokoll = []
    neu, orig = B14.mischen(sp, tmp, protokoll)
    bus = B14.schlagwerk_bus(neu, tmp, protokoll, None)
    for z in protokoll:
        print(z, flush=True)
    del sp
    sch = B14.schichten14(None, neu, bus, tmp)
    del neu, bus
    res, stems, g, sc, kern = B7.bauen_par7(pool, sch)
    name = NAME % st
    l0 = B9.lufs([c + c for c in res], str(tmp), "m-" + st)
    f = 10 ** ((ziel - l0) / 20.0)
    print("Fassung %s: Lautheit vor Nachregelung %.2f LUFS, Ziel %.2f, Nachregelung %+.2f dB" % (st, l0, ziel, ziel - l0), flush=True)
    res = [[v * f for v in c] for c in res]
    stems = {kk: [[v * f for v in c] for c in s] for kk, s in stems.items()}
    doppelt = [c + c for c in res]
    print("Lautheit danach %.2f LUFS" % B9.lufs(doppelt, str(tmp), "n-" + st), flush=True)
    print("Mittel %.2f dBFS, Spitze %.2f dBFS" % (10 * math.log10(sum(v * v for c in res for v in c) / (2 * R.N)), 20 * math.log10(max(abs(v) for c in res for v in c))), flush=True)
    print(R.pegel_ausgabe(stems, "Stems im Endpegel (%s)" % st), flush=True)
    print("Naht:", R.naht(res), flush=True)
    (Path(tmp) / "stems").mkdir(parents=True, exist_ok=True)
    for kk in stems:
        R.schreiben(Path(tmp) / "stems", "%s-%s" % (name, kk), stems[kk], [])
    print(B6.pegel_je_teil(res, "Pegel je Teil (%s)" % st), flush=True)
    R.schreiben(Path(out), name, doppelt, sha)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--aus")
    ap.add_argument("--tmp")
    ap.add_argument("--stufen", default="a,b,c,d,ohne")
    ap.add_argument("--klang")
    a = ap.parse_args()
    if a.klang:
        klang(a.klang)
        return
    out, tmp = Path(a.aus), Path(a.tmp)
    B7.setup()
    cache = os.environ["SILVERASH_MUSIK_CACHE"]
    rs0, motiv_b = pickle.loads((Path(cache) / "roh-r8.pkl").read_bytes())
    pk_a = max(abs(v) for v in rs0["motiv"])
    kit0 = R.kit()
    ev = [(t, nm, g * B11.GAINS[nm]) for t, nm, g in B7.drum_events7()]
    ziel = B9._lufs_datei(["-i", str(REF)])
    print("Ziel-Lautheit (%s) %.2f LUFS" % (REF.name, ziel), flush=True)
    sha = []
    with Pool(8) as pool:
        for st in a.stufen.split(","):
            B8.MIX0.update(R.MIX)
            stueck(st, rs0, motiv_b, pk_a, kit0, ev, tmp, out, ziel, sha, pool)
            print("=== %s fertig" % st, flush=True)
    with open(out / ("wav-r15-%s.sha256" % a.stufen.replace(",", "-")), "w", encoding="utf-8", newline="\n") as h:
        h.write("\n".join(sha) + "\n")
    print("FERTIG", flush=True)


if __name__ == "__main__":
    main()
