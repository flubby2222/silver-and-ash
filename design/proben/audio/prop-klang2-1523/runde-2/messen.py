#!/usr/bin/env python3
"""Misst Runde 2 zu #1523 (Gittertuer neu, Streuungen) und schreibt messwerte.md. Bausteine aus ../messen.py.

    python design/proben/audio/prop-klang2-1523/runde-2/messen.py
"""
import importlib.util
import math
import sys
from pathlib import Path

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
spec = importlib.util.spec_from_file_location("messen_r1", HERE.parent / "messen.py")
R = importlib.util.module_from_spec(spec)
spec.loader.exec_module(R)
M, SR = R.M, 44100

# Name in der Tabelle -> Datei
GITTER = {
    "alt A Schloss": HERE.parent / "gitter-schloss-a.wav",
    "neu A Schloss": HERE / "gitter-schloss-a.wav",
    "neu B Schloss": HERE / "gitter-schloss-b.wav",
    "alt A Schwung": HERE.parent / "gitter-schwung-a.wav",
    "neu A Schwung": HERE / "gitter-schwung-a.wav",
    "neu B Schwung": HERE / "gitter-schwung-b.wav",
    "angenommen: Eisen A": HERE.parent / "eisen-a.wav",
    "angenommen: Kette A": HERE.parent / "kette-a.wav",
}
STREUUNGEN = ("stein", "sargstapel", "stroh", "eisen", "kette")
TONHOEHE = {1: "1,00", 2: "0,94", 3: "1,06", 4: "0,97"}


def anteile(x):
    """Energieanteile in Prozent: 2 bis 5 kHz und ueber 5 kHz (ganze Datei)."""
    n = 1
    while n < len(x):
        n *= 2
    spektrum = R.fft([complex(v) for v in x + [0.0] * (n - len(x))])[: n // 2]
    e = [abs(c) ** 2 for c in spektrum]
    gesamt = sum(e) or 1.0
    a, b = int(2000 * n / SR), int(5000 * n / SR)
    return sum(e[a:b]) / gesamt * 100, sum(e[b:]) / gesamt * 100


def tonverlauf(x, von, bis):
    """Grundfrequenz (Stossfolge) je 46-ms-Fenster zwischen von und bis (s), per Autokorrelation, 300 bis 1500 Hz."""
    n, werte = 2048, []
    lo, hi = int(SR / 1500), int(SR / 300)
    for start in range(int(von * SR), int(bis * SR) - n, n):
        w = x[start : start + n]
        r = {k: sum(a * b for a, b in zip(w, w[k:])) / math.sqrt(sum(a * a for a in w[: n - k])
             * sum(b * b for b in w[k:]) or 1.0) for k in range(lo - 1, hi + 2)}
        spitzen = [k for k in range(lo, hi + 1) if r[k] >= r[k - 1] and r[k] >= r[k + 1]]
        if not spitzen:
            continue
        beste = max(r[k] for k in spitzen)
        k = next(k for k in spitzen if r[k] >= 0.85 * beste)    # kleinste Periode, sonst Oktavfehler nach unten
        werte.append(SR / k)
    return werte


def huelle(x):
    f = SR // 100
    return [max(-60.0, M.dbfs(M.rms(x[i:i + f]))) for i in range(0, len(x) - f, f)]


def unterschied(x, y):
    d = [abs(a - c) for a, c in zip(huelle(x), huelle(y)) if a > -60 or c > -60]
    return sum(d) / len(d)


def tiefstes_loch(x, bis):
    """Leisester 10-ms-Pegel vor dem Anschlag, in dB unter dem lautesten davor (grosser Wert = Pause)."""
    h = huelle(x[: int(bis * SR)])
    return max(h) - min(h[3:-3])


def main():
    grund = {n: M.messe(p) for n, p in GITTER.items()}
    extra = {n: R.zusatz(p) for n, p in GITTER.items()}
    t = ["# Hörprobe #1523, Runde 2: Messwerte", "",
         "Urteil zur Runde 1: „Steintreffer A, Sargstapel A, Strohbett B, Eisentreffer A, Kettenklirren A, Gittertür "
         "sollte eher quitschend und metallisch sein - nacharbeiten, Stein mit Klingentreffer A“. **Alles hier ist "
         "ungehört:** nur gemessen.", "",
         "Bauen: `bauen.py` (Gittertür, `wav.sha256`), `streuen.py` (Streuungen, `streuungen.sha256`), `messen.py`, "
         "`film.py`.", "",
         "## Gittertür: Aufbau", "",
         "| Fassung | Schloss | Schwung |", "|---|---|---|",
         "| alt A (Runde 1) | Schlüssel kratzt, Riegel schiebt, dumpfer Stoß | ächzende Angel (24–74 Stöße/s), dumpfer "
         "Anschlag |",
         "| neu A | Schlüssel klickt, rostiger Riegel kreischt gleitend (470–930 Stöße/s), metallischer Anschlag, "
         "Nachklappern | ein langer Quietscher (350–820 Stöße/s), dann Eisen-Anschlag mit klingenden Stäben und "
         "Scheppern |",
         "| neu B | hartes Knacken, Schloss schlägt an die Stäbe und scheppert, Bügel quietscht (860–1330 Stöße/s), "
         "kleiner Stoß | drei ruckende, hellere Quietscher (560–1300 Stöße/s), härterer Anschlag, längeres Scheppern |",
         "",
         "Quietschen: Haft-Gleit-Stöße, deren Folge die Tonhöhe ist, mit Zittern, unregelmäßiger Stoßhöhe und kurzen "
         "Sprüngen auf die halbe Tonhöhe; sie regen die Eigenschwingungen der Stäbe an. Anschlag: die Moden von "
         "Eisen A (196/233/317 Hz) plus Stäbe 523/688/874 Hz.", "",
         "## Grundwerte", "", M.KOPF.rstrip("\n")]
    for n, r in grund.items():
        t.append(M.zeile(dict(r, datei=f"{n} ({r['datei']})")).rstrip("\n"))
    t += ["", "LUFS −70,0 heißt: kürzer als das 400-ms-Messfenster.", "",
          "## Metall und Schärfe", "",
          "*Fenster* = lautestes 100-ms-Fenster. *Ton* = stärkster Einzelton über seiner Umgebung (hoch = klingt "
          "tonal; das helle „Ding“ der Ablehnungen lag bei 43–54 dB). Anteile an der Gesamtenergie.", "",
          "| Klang | Länge s | Fenster dBFS | Ton dB (Hz) | 2–5 kHz % | über 5 kHz % | letzter Zeitpunkt über "
          "−20 dB s |", "|---|---|---|---|---|---|---|"]
    for n in GITTER:
        z, r = extra[n], grund[n]
        mittel, hoch = anteile(z["x"])
        t.append(f"| {n} | {r['laenge']:.2f} | {z['fenster']:.1f} | {z['ton']:.0f} ({z['hz']:.0f}) | {mittel:.1f} | "
                 f"{hoch:.1f} | {z['bis20']:.2f} |")
    t += ["", "## Gleitet die Tonhöhe?", "",
          "Grundfrequenz in aufeinander folgenden 46-ms-Fenstern während des Quietschens (Autokorrelation; die "
          "Schätzung kann bei Sprüngen auf die halbe Tonhöhe oder zwischen den Rucken danebenliegen). *Quietschen* und "
          "*Anschlag* = lautestes 100-ms-Fenster davor und danach. *Pause* = größter Pegeleinbruch vor dem Anschlag.", "",
          "| Klang | Grundfrequenz Hz | Quietschen dBFS | Anschlag dBFS | Pause dB |", "|---|---|---|---|---|"]
    for n, von, bis, anschlag in (("neu A Schloss", 0.09, 0.39, 0.39), ("neu B Schloss", 0.24, 0.5, 0.5),
                                  ("neu A Schwung", 0.0, 0.94, 0.94), ("neu B Schwung", 0.0, 0.94, 0.94)):
        x = extra[n]["x"]
        i = int(anschlag * SR)
        vor = x[int(von * SR) : i] if n == "neu B Schloss" else x[:i]
        t.append(f"| {n} | {' '.join(f'{v:.0f}' for v in tonverlauf(x, von, bis))} | {R.fenster(vor, SR):.1f} | "
                 f"{R.fenster(x[i:], SR):.1f} | {tiefstes_loch(x, anschlag):.0f} |")

    t += ["", "## Streuungen der angenommenen Fassungen", "",
          "Stein A, Sargstapel A, Stroh B, Eisen A, Kette A. Fassung 1 ist der angenommene Klang (bytegleich, per "
          "Prüfsumme), 2 bis 4 streuen Seed, Einsätze nach dem Treffer (bis 22 ms), Stärke (0,75 bis 1,3) und "
          "Tonhöhe. *Abstand* = mittlerer Unterschied der 10-ms-Hüllkurve zu Fassung 1. Nicht eingebaut.", "",
          "| Datei | Länge s | Spitze dBFS | Fenster dBFS | letzte 50 ms dBFS | Ton dB (Hz) | Tonhöhe | Abstand dB |",
          "|---|---|---|---|---|---|---|---|"]
    for k in STREUUNGEN:
        erste = M.lesen(HERE / f"{k}-1.wav")[0]
        for f in range(1, 5):
            x = M.lesen(HERE / f"{k}-{f}.wav")[0]
            spitze = M.dbfs(max(map(abs, x)))
            ende = M.dbfs(max(map(abs, x[-SR // 20:])))
            assert spitze <= -1.0 and ende <= -50.0, (k, f, spitze, ende)
            ton, hz = R.hervortreten(x, SR)
            abstand = "-" if f == 1 else f"{unterschied(erste, x):.1f}"
            t.append(f"| `{k}-{f}.wav` | {len(x) / SR:.2f} | {spitze:.1f} | {R.fenster(x, SR):.1f} | {ende:.0f} | "
                     f"{ton:.0f} ({hz:.0f}) | {TONHOEHE[f]} | {abstand} |")

    R.HERE = HERE
    R.blatt(["gitter-schloss-a", "gitter-schloss-b", "gitter-schwung-a", "gitter-schwung-b"], R.TMP / "spektrum-r2",
            HERE / "spektrogramme.png", 1.6)
    t += ["", "## Spektrogramme", "", "Neue Gittertür: links A, rechts B; oben Schloss, unten Schwung (Zeitachse 1,6 s; "
          "der Schwung ist 1,45 bis 1,5 s lang).", "", "![Spektrogramme](spektrogramme.png)", ""]
    (HERE / "messwerte.md").write_text("\n".join(t), encoding="utf-8", newline="\n")
    print("\n".join(t[t.index("## Grundwerte"):]))


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main()
