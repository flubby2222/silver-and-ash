#!/usr/bin/env python3
"""Messwerte der Probe #1553: Tabelle je Datei neben vorhandenen Klaengen, Einsaetze der Ansage, Verlauf,
Schwerpunkt, Verdeckung durch Pistole/Hieb/Musik und ein Blatt mit Spektrogrammen.

  python design/proben/audio/skelett-1553/messen.py        # schreibt messwerte.md und spektrogramme.png
"""
import cmath
import math
import subprocess
import sys
from pathlib import Path

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
REPO = HERE.parents[3]
sys.path.insert(0, str(REPO / "tools" / "audio"))
import messen_ordner as m  # noqa: E402

ASSETS = REPO / "assets" / "audio"
VERGLEICH = ["p1-schuss-1.wav", "pistole.wav", "armbrust-schuss.wav", "p1-schwung-1.wav", "p1-treffer-1.wav",
             "p1-gorm-ankuendigung-wurf.wav",
             "armbrust-treffer-fleisch.wav", "p1-ghul-ankuendigung.wav", "p1-fledermaus-spuck-ankuendigung.wav",
             "p1-ghul-sterben.wav", "p1-gorm-sterben.wav", "p1-schritt-l1.wav"]
KOPFTEXT = """# Hoerprobe #1553: Armbrust-Skelett und Tod des Gruftwaechters

Alles per Synthese (`bauen.py`, feste Seeds, zwei Laeufe ergeben dieselben Bytes, `wav.sha256`). Nichts davon ist
gehoert worden; die Zahlen sagen nichts darueber, ob es gut klingt.

Neu bauen: `python bauen.py`, `python messen.py` (schreibt diese Datei und `spektrogramme.png`), `python film.py`
(Aufruf im Kopf der Datei). Die Zeitpunkte kommen aus `zeiten.json` (`zeiten.py`, mit dem Python von Blender).

## Fassungen

| Klang | A | B |
|---|---|---|
| Ansage (1,0 s bis zum Schuss) | Schnarren im Schaedel: Stoesse, die schneller werden (26 auf 52 je Sekunde), und hohle Luft, ein Anschwellen | Brustkorb: tiefes Brummen und Saugen ohne Stoesse, steigt in Tonhoehe und Pegel |
| Schuss | Sehne mit Ton (104 Hz), Holz, Zischen des Bolzens | Holzschlag ohne Ton, Zischen, Knochen ruckeln nach |
| Treffer (3 Streuungen) | Knack mit hohlem Ton | Splittern ohne Ton, Aufbau wie die Prop-Klaenge #1458 |
| Schritt (3 Streuungen) | hartes Aufsetzen, drei kleine Klicks | weicher Tritt, lange rasselnde Knochen |
| Herumfahren zur Flucht | sieben einzelne Rucke | dichte Rasselwolke |
| Tod Skelett | jeder Aufschlag mit eigenem Knochenton (Ticks aus der Bewegung) | trockener Haufen ohne Toene |
| Tod Gruftwaechter | tiefes Ausatmen mit Kehle (74 auf 46 Hz), dazu Stab, Knie, Nachruck, Laterne | ohne Stimme, Eisen und Ruestung, Docht knistert |

Sample 0 jeder Datei ist der Tick des Ereignisses. Gruftwaechter: Stab Tick 26, Knie 32, Nachruck 87, Flackern 100,
Licht aus 117; eine Datei deckt den ganzen Tod ab.

`spektrogramme.png`: links A, rechts B, Achse bis 6 kHz, jede Kachel auf die Laenge ihrer Datei gezogen.
LUFS -70 heisst: zu kurz fuer die Messung.

## Filme

- `film-1-skelett-ab.mp4`: je Szene erst A, dann B (Anlegen und Schuss, Gehen, Flucht, Treffer, Tod vorn und Seite).
- `film-2-waechter-ab.mp4`: Gruftwaechter A und B (nah, Seite, fern).
- `film-3-mit-musik-und-waffen.mp4`: erst alle A, dann alle B, mit Katakomben-Musik und Klaengen des Jaegers.

## Schwaechen

- Ansage B hat oberhalb von 2 kHz fast nichts (Schwerpunkt 178 Hz) und kann auf kleinen Lautsprechern sehr leise sein.
- Neben dem Schuss des Jaegers (`p1-schuss-1`) liegen die Skelett-Klaenge im Band 300-2000 Hz 4 bis 11 dB darunter;
  gleichzeitig abgespielt sind sie teilweise verdeckt, auch die Ansage (A -4 dB, B -9 dB).
- Ansage A ist eine Stossfolge durch Resonanzen und kann als Knarren oder Quietschen gehoert werden.
- Der Tod des Gruftwaechters dauert 2,2 bis 2,3 s und damit laenger als sonst bei Gegnern (unter 1,5 s); eine Datei
  traegt alle Zeitmarken, aendert sich die Bewegung, muss der Klang neu gebaut werden.
- Die Filme rechnen ohne Entfernung und Richtung; die Ticks der Jaeger-Klaenge in Film 3 sind gesetzt, nicht aus
  einem Lauf.
- Fuer den Einbau fehlen in `Core` Ereignisse bzw. Klang-Eintraege (Schritt, Flucht, Treffer, Tod des Skeletts, Tod
  des Gruftwaechters); die Ansage muss bei Abbruch gestoppt werden.

"""
FAMILIEN = ["ansage", "schuss", "treffer", "schritt", "flucht", "tod", "waechter-tod"]


def dekodiere(pfad):
    r = subprocess.run(["ffmpeg", "-v", "error", "-i", str(pfad), "-ac", "1", "-ar", "44100", "-f", "s16le", "-"],
                       capture_output=True, check=True).stdout
    return [v / 32768.0 for v in memoryview(r).cast("h")]


def fenster(x, n):
    return max(math.sqrt(sum(v * v for v in x[i:i + n]) / n) for i in range(0, max(1, len(x) - n), n // 4))


def einsaetze(x):
    """Stellen, an denen der 10-ms-Pegel innerhalb von 50 ms um mehr als 8 dB steigt (Audio Bible Regel 2)."""
    n = 441
    p = [-90.0] * 5 + [max(-90.0, m.dbfs(m.rms(x[i:i + n]))) for i in range(0, len(x) - n + 1, n)]
    stellen = []
    for i in range(5, len(p)):
        if p[i] > -50 and p[i] - min(p[i - 5:i]) > 8:
            if not stellen or i - stellen[-1] > 5:
                stellen.append(i)
            else:
                stellen[-1] = i
    return [(i - 5) * 0.01 for i in stellen]


def fft(a):
    n = len(a)
    if n == 1:
        return a
    g, u = fft(a[0::2]), fft(a[1::2])
    t = [cmath.exp(-2j * math.pi * k / n) * u[k] for k in range(n // 2)]
    return [g[k] + t[k] for k in range(n // 2)] + [g[k] - t[k] for k in range(n // 2)]


def schwerpunkt(x):
    """Mittlere Frequenz, nach Leistung gewichtet (Fenster 4096, Schritt 2048)."""
    n = 4096
    z = o = 0.0
    x = x + [0.0] * n
    for i in range(0, len(x) - n, n // 2):
        w = [x[i + k] * (0.5 - 0.5 * math.cos(2 * math.pi * k / n)) for k in range(n)]
        sp = fft(w)
        for k in range(1, n // 2):
            p = abs(sp[k]) ** 2
            z += p * k * 44100 / n
            o += p
    return z / o


def band(x, lo, hi):
    y = m.biquad(x, 44100, lo, True) if lo else x
    return m.biquad(y, 44100, hi, False) if hi else y


BAENDER = (("<300", None, 300), ("300-2000", 300, 2000), (">2000", 2000, None))


def abstand(klang, gegen):
    """Lautestes 100-ms-Fenster je Band: Klang minus Gegner (beide ab Sample 0 gehoert)."""
    aus = []
    for _, lo, hi in BAENDER:
        a, b = fenster(band(klang, lo, hi), 4410), fenster(band(gegen, lo, hi), 4410)
        aus.append(m.dbfs(a) - m.dbfs(b))
    return " / ".join(f"{v:+.0f}" for v in aus)


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    text = []
    dateien = [HERE / f.name for fam in FAMILIEN for f in sorted(HERE.glob(f"{fam}-[ab]*.wav"))]
    kopf = m.KOPF.rstrip("\n").split("\n")
    kopf = [kopf[0] + " lautestes 100 ms dBFS | Schwerpunkt Hz |", kopf[1] + "---|---|"]

    def zeile(p, werte_pfad=None):
        x = dekodiere(p)
        r = m.messe(p)
        return m.zeile(r).rstrip("\n") + f" {m.dbfs(fenster(x, 4410)):.1f} | {schwerpunkt(x):.0f} |"

    text += ["## Neue Klaenge", "", *kopf, *[zeile(p) for p in dateien], ""]
    text += ["## Vorhandene Klaenge (assets/audio)", "", *kopf, *[zeile(ASSETS / n) for n in VERGLEICH], ""]

    text += ["## Ansage: eine Uhr? (Regel 2)", "", "| Datei | Einsaetze (s) | Pegel je 100 ms dBFS |", "|---|---|---|"]
    for n in ("ansage-a.wav", "ansage-b.wav"):
        x = dekodiere(HERE / n)
        verlauf = " ".join(f"{max(-90, m.dbfs(m.rms(x[i:i + 4410]))):.0f}" for i in range(0, len(x), 4410))
        text.append(f"| `{n}` | {', '.join(f'{t:.2f}' for t in einsaetze(x))} | {verlauf} |")
    for n in ("p1-ghul-ankuendigung.wav", "p1-fledermaus-spuck-ankuendigung.wav"):
        x = dekodiere(ASSETS / n)
        verlauf = " ".join(f"{max(-90, m.dbfs(m.rms(x[i:i + 4410]))):.0f}" for i in range(0, len(x), 4410))
        text.append(f"| `{n}` (im Spiel) | {', '.join(f'{t:.2f}' for t in einsaetze(x))} | {verlauf} |")
    text.append("")

    # Verdeckung: wie weit liegt der neue Klang ueber (+) oder unter (-) dem gleichzeitig gespielten Spielklang
    pistole = dekodiere(ASSETS / "p1-schuss-1.wav")
    hieb = dekodiere(ASSETS / "p1-treffer-1.wav")
    musik = dekodiere(ASSETS / "musik-katakomben.ogg")[:44100 * 20]
    text += ["## Abstand in dB je Band (<300 / 300-2000 / >2000 Hz), lautestes 100-ms-Fenster", "",
             "| Datei | gegen p1-schuss-1 | gegen p1-treffer-1 | gegen Musik Katakomben |", "|---|---|---|---|"]
    for p in dateien:
        if p.stem[-1] in "23":
            continue
        x = dekodiere(p)
        text.append(f"| `{p.name}` | {abstand(x, pistole)} | {abstand(x, hieb)} | {abstand(x, musik)} |")
    text.append("")
    (HERE / "messwerte.md").write_text(KOPFTEXT + "\n".join(text), encoding="utf-8", newline="\n")
    print("\n".join(text))

    blatt([HERE / f"{n}.wav" for n in (
        "ansage-a", "ansage-b", "schuss-a", "schuss-b", "treffer-a-1", "treffer-b-1", "schritt-a-1", "schritt-b-1",
        "flucht-a", "flucht-b", "tod-a", "tod-b", "waechter-tod-a", "waechter-tod-b")])


def blatt(dateien):
    """Ein Blatt, links A, rechts B, je Zeile ein Klang; Achse bis 6 kHz."""
    eingaben, ketten = [], []
    for i, p in enumerate(dateien):
        eingaben += ["-i", str(p)]
        ketten.append(f"[{i}:a]showspectrumpic=s=640x200:legend=0:scale=log:stop=6000,format=rgb24,"
                      f"drawtext=fontfile='C\\:/Windows/Fonts/consolab.ttf':text='{p.stem}':x=8:y=6:fontsize=20:"
                      f"fontcolor=white:box=1:boxcolor=black@0.7[b{i}]")
    lage = "|".join(f"{(i % 2) * 644}_{(i // 2) * 204}" for i in range(len(dateien)))
    ketten.append("".join(f"[b{i}]" for i in range(len(dateien))) + f"xstack=inputs={len(dateien)}:layout={lage}:fill=black")
    subprocess.run(["ffmpeg", "-y", "-v", "error", *eingaben, "-filter_complex", ";".join(ketten), "-frames:v", "1",
                    str(HERE / "spektrogramme.png")], check=True)


if __name__ == "__main__":
    main()
