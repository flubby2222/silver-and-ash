#!/usr/bin/env python3
"""Misst Runde 4 zu #1523: Beginn und Ende gegen die Ticks, Verlauf gegen die Geschwindigkeit, Pegel gegen #1458.

    python design/proben/audio/prop-klang2-1523/runde-4/messen.py
"""
import importlib.util
import math
import statistics
import sys
from pathlib import Path

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent


def _lade(name, pfad):
    spec = importlib.util.spec_from_file_location(name, pfad)
    modul = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(modul)
    return modul


P = _lade("prop_r4", HERE / "bauen.py")
M3 = _lade("messen_r3", HERE.parent / "runde-3" / "messen.py")
R, M, SR, TICK = M3.R, M3.M, 44100, P.TICK
SCHWELLE = 30    # dB unter dem lautesten 5-ms-Abschnitt = Beginn bzw. Ende


def pegel_ms(x, fenster_ms=5, schritt_ms=1):
    f, h = SR * fenster_ms // 1000, SR * schritt_ms // 1000
    return [(i / SR, M.dbfs(M.rms(x[i : i + f]))) for i in range(0, len(x) - h, h)], f / SR


def grenzen(x):
    """(Beginn, Ende) in Ticks ab Dateianfang."""
    werte, f = pegel_ms(x)
    grenze = max(v for _, v in werte) - SCHWELLE
    laut = [t for t, v in werte if v > grenze]
    return laut[0] * 60, min(len(x) / SR, laut[-1] + f) * 60


def einsatz(x, von, bis):
    """Tick des staerksten Pegelsprungs zwischen den Ticks von und bis (2-ms-Fenster gegen die 6 ms davor)."""
    f = SR * 2 // 1000
    best, wo = -999.0, None
    for i in range(max(3 * f, von * TICK), min(len(x) - f, bis * TICK), SR // 2000):
        sprung = M.dbfs(M.rms(x[i : i + f])) - M.dbfs(M.rms(x[i - 3 * f : i]))
        if sprung > best:
            best, wo = sprung, i
    return wo / TICK, best


def pearson(a, b):
    ma, mb = statistics.fmean(a), statistics.fmean(b)
    return (sum((p - ma) * (q - mb) for p, q in zip(a, b))
            / math.sqrt(sum((p - ma) ** 2 for p in a) * sum((q - mb) ** 2 for q in b)))


def ton_bei(x, tick):
    """Grundfrequenz um diesen Tick (46-ms-Fenster, Autokorrelation, 200 bis 900 Hz)."""
    n, lo, hi = 2048, SR // 900, SR // 200
    a0 = max(0, min(len(x) - n, int((tick + 0.5) * TICK) - n // 2))
    w = x[a0 : a0 + n]
    r = {}
    for k in range(lo - 1, hi + 2):
        a, b = w[: n - k], w[k:]
        r[k] = sum(p * q for p, q in zip(a, b)) / math.sqrt(sum(p * p for p in a) * sum(q * q for q in b) or 1.0)
    spitzen = [k for k in range(lo, hi + 1) if r[k] >= r[k - 1] and r[k] >= r[k + 1]]
    beste = max(r[k] for k in spitzen)
    return SR / next(k for k in spitzen if r[k] >= 0.85 * beste)


def farbe(x):
    mittel, hoch = M3.Z.anteile(x)
    n = 1
    while n < len(x):
        n *= 2
    e = [abs(c) ** 2 for c in R.fft([complex(v) for v in x + [0.0] * (n - len(x))])[: n // 2]]
    return mittel, hoch, sum(k * SR / n * v for k, v in enumerate(e)) / (sum(e) or 1.0)


# Name -> (Datei, Starttick, Soll-Beginn, Soll-Ende)
EINZELN = [("Schloss", "gitter-schloss", 6, 6, 42), ("Quietschen A", "gitter-quietschen-a", 42, 42, 122),
           ("Quietschen B", "gitter-quietschen-b", 42, 42, 122), ("Anschlag", "gitter-anschlag", 122, 122, 142)]


def lies(name):
    return M.lesen(HERE / f"{name}.wav")[0]


def main():
    t = ["# Hörprobe #1523, Runde 4: Gittertür auf die Ticks der Öffnungsbewegung (Fassung A)", "",
         "Urteil zur Runde 3: „länge des quitschens sollte an die öffnungsanimation angepasst sein.“ **Alles "
         "ungehört:** nur gemessen. Bauen: `bauen.py`, `messen.py`, `film.py`.", "",
         "Schloss und Anschlag sind für A und B dieselbe Datei; A und B unterscheiden sich nur im Verlauf des "
         "Quietschens. A: Tonhöhe 420–585 Hz, Pegel schnell da. B: knarrt tief an (240 Hz), zieht mit der "
         "Geschwindigkeit bis 620 Hz hoch und sackt gegen den Halt wieder ab (rund 500 Hz), Pegel wächst mit.", "",
         "## Beginn und Ende gegen die Ticks", "",
         f"Tick = Druck auf F + n/60 s. Beginn und Ende: erster und letzter 5-ms-Abschnitt über "
         f"(lautester Abschnitt − {SCHWELLE} dB). Ablage = Tick, an dem das Spiel die Datei auslöst.", "",
         "| Datei | Ablage | Länge Ticks | Beginn Tick (Soll) | Ende Tick (Soll) |", "|---|---|---|---|---|"]
    daten = {}
    for titel, name, start, soll_a, soll_e in EINZELN:
        x = daten[titel] = lies(name)
        a, e = grenzen(x)
        a, e = a + start, e + start
        assert abs(a - soll_a) <= 1 and abs(e - soll_e) <= 1, (titel, a, e)
        t.append(f"| `{name}.wav` | {start} | {len(x) / TICK:.1f} | {a:.1f} ({soll_a}) | {e:.1f} ({soll_e}) |")
    t += ["", "Einzelne Schläge darin (Tick des stärksten Pegelsprungs, gesucht ±4 Ticks um das Soll):", "",
          "| Ereignis | Soll | gemessen | Sprung dB |", "|---|---|---|---|"]
    for titel, soll, datei, start in (("Riegel schlägt an", 26, "Schloss", 6), ("Schloss fällt auf den Boden", 36,
                                       "Schloss", 6), ("zweiter, leiser Anschlag", 134, "Anschlag", 122)):
        wo, sprung = einsatz(daten[datei], soll - start - 4, soll - start + 4)
        assert abs(wo + start - soll) <= 1, (titel, wo + start)
        t.append(f"| {titel} | {soll} | {wo + start:.1f} | {sprung:.0f} |")
    hart = M.dbfs(R.M.rms(daten["Anschlag"][: SR // 10]))
    leise = M.dbfs(R.M.rms(daten["Anschlag"][12 * TICK : 12 * TICK + SR // 10]))
    t += ["", f"Zweiter Anschlag {hart - leise:.0f} dB leiser als der erste (RMS der ersten 100 ms je Schlag)."]

    t += ["", "## Folgt das Quietschen der Geschwindigkeit?", "",
          "Je Tick von 43 bis 120: Pegel (RMS, dB) und Grundfrequenz (46-ms-Fenster) gegen die Geschwindigkeit aus "
          "`tempo-a.csv`. r = Korrelation (1 = folgt genau).", "",
          "| Fassung | r Pegel | r Tonhöhe | Pegel Tick 43–50 / 66–90 / 105–120 dBFS | Grundton Hz bei Tick "
          "46 / 54 / 66 / 90 / 118 |", "|---|---|---|---|---|"]
    ticks = range(43, 121)
    v = [P.tempo(k + 0.5) for k in ticks]
    for f in ("A", "B"):
        x = daten[f"Quietschen {f}"]
        db = [M.dbfs(M.rms(x[(k - 42) * TICK : (k - 41) * TICK])) for k in ticks]
        hz = [ton_bei(x, k - 42) for k in ticks]
        teil = [M.dbfs(M.rms(x[(a - 42) * TICK : (b - 42) * TICK])) for a, b in ((43, 50), (66, 90), (105, 120))]
        probe = " / ".join(f"{ton_bei(x, k - 42):.0f}" for k in (46, 54, 66, 90, 118))
        t.append(f"| {f} | {pearson(db, v):.2f} | {pearson(hz, v):.2f} | {teil[0]:.0f} / {teil[1]:.0f} / "
                 f"{teil[2]:.0f} | {probe} |")
    abstand = M3.Z.unterschied(daten["Quietschen A"], daten["Quietschen B"])
    t += ["", f"Mittlerer Unterschied der 10-ms-Hüllkurven A gegen B: {abstand:.1f} dB."]

    t += ["", "## Klangfarbe gegen Runde 3", "", "| Klang | 2–5 kHz % | über 5 kHz % | Schwerpunkt Hz |",
          "|---|---|---|---|"]
    r3 = M.lesen(HERE.parent / "runde-3" / "gitter-schwung-a1.wav")[0]
    for titel, x in (("Runde 3, A1 (nur Quietschen)", r3[int(0.1 * SR) : int(0.85 * SR)]),
                     ("Quietschen A", daten["Quietschen A"]), ("Quietschen B", daten["Quietschen B"])):
        m = farbe(x)
        t.append(f"| {titel} | {m[0]:.1f} | {m[1]:.1f} | {m[2]:.0f} |")

    t += ["", "## Pegel gegen die angenommenen Klänge aus #1458", "",
          "Lautestes 100-ms-Fenster, ungedämpft (im Spiel und im Film alles mit Faktor 0,7).", "",
          "| Klang | Länge s | Spitze dBFS | Fenster dBFS | letzte 50 ms dBFS |", "|---|---|---|---|---|"]
    reihen = [(titel, HERE / f"{name}.wav") for titel, name, *_ in EINZELN]
    reihen += [("Mischung A", HERE / "gitter-mischung-a.wav"), ("Mischung B", HERE / "gitter-mischung-b.wav")]
    reihen += [(f"#1458 {R.REFERENZEN[n]} (`{n}`)", p) for n, p in R.referenzen().items()]
    for titel, pfad in reihen:
        x = M.lesen(pfad)[0]
        spitze, ende = M.dbfs(max(map(abs, x))), M.dbfs(max(map(abs, x[-SR // 20 :])))
        assert spitze <= -1 and (ende <= -50 or "Quietschen" in titel), (titel, spitze, ende)
        t.append(f"| {titel} | {len(x) / SR:.2f} | {spitze:.1f} | {R.fenster(x, SR):.1f} | {ende:.0f} |")
    t += ["", "Das Quietschen endet absichtlich ohne stillen Ausklang (Regel 7): Der Flügel wird im Tick 122 hart "
          "angehalten, die Datei blendet in den letzten 24 ms aus, der Anschlag setzt im selben Tick ein."]

    R.HERE = HERE
    R.blatt(["gitter-mischung-a", "gitter-mischung-b"], R.TMP / "spektrum-r4", HERE / "spektrogramme.png", 2.5)
    t += ["", "## Spektrogramme", "", "Links Mischung A, rechts Mischung B (Zeitachse 2,5 s ab Tick 0).", "",
          "![Spektrogramme](spektrogramme.png)", ""]
    mw = HERE / "messwerte.md"
    mw.write_text("\n".join(t), encoding="utf-8", newline="\n")
    print("\n".join(t[4:]))


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main()
