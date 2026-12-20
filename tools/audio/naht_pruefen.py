"""Misst die Naehte in einem Musik-Mitschnitt: Pegel vor und nach der Naht, Sprung am Uebergang, Luecke (Issue #1254).

Der Mitschnitt kommt von tools/audio/mitschnitt.ps1 (offline gerendert, Weltplan -> MusicPlanAdapter -> MixRenderer),
dazu die Textdatei mit den Zeitmarken. Je Zeile "Zeit<TAB>NAHT<TAB>von -> nach" misst das Skript:

- Pegel vor / nach: RMS (dBFS, beide Kanaele zusammen) der Fenster-Sekunden vor und nach der Naht; die Differenz.
  Eine Ueberblendung (Zusatz "Ueberblendung" in der Zeile) darf einen Pegelunterschied haben, ein Schnitt innerhalb
  eines Stuecks soll keinen grossen haben.
- Sprung: groesster Unterschied zweier aufeinanderfolgender Samples (je Kanal) in den +-2 Frames um die Naht, in dBFS,
  und im Verhaeltnis zum groessten solchen Unterschied im Fenster davor. Ein Verhaeltnis ueber 1 heisst: die Naht
  klickt staerker als das Material davor.
- Luecke: laengste Strecke (ms) fast stiller Frames (beide Kanaele <= --stille Samplewerte) im Fenster +-50 ms um
  die Naht.

Aufruf (aus dem Repository-Wurzelverzeichnis, nur Standardbibliothek):
    python tools/audio/naht_pruefen.py --wav <mitschnitt.wav> --marks <zeitmarken.txt> [--fenster 1.0]
        [--luecke-ms 10] [--sprung-faktor 2.0] [--pegel-db 6] [--stille 2] [--tabelle md|text]
Ausgabe: eine Tabelle (md = fuer den PR-Text). Exit-Code 0: nichts auffaellig; 1: mindestens eine Naht ueber einer
Schwelle (Luecke, Sprung-Verhaeltnis, Pegelunterschied einer Naht ohne Ueberblendung); 2: falscher Aufruf.
"""

from __future__ import annotations

import argparse
import array
import math
import re
import sys
import wave
from pathlib import Path


def lies_wav(pfad: Path) -> tuple[array.array, int]:
    """Die Samples (verschachtelt, 16 Bit, Stereo) und die Abtastrate."""
    with wave.open(str(pfad), "rb") as datei:
        if datei.getsampwidth() != 2 or datei.getnchannels() != 2:
            raise ValueError("erwartet: 16 Bit, Stereo")
        samples = array.array("h")
        samples.frombytes(datei.readframes(datei.getnframes()))
        if sys.byteorder == "big":
            samples.byteswap()
        return samples, datei.getframerate()


def lies_marken(pfad: Path) -> list[tuple[float, str]]:
    """Alle NAHT-Zeilen als (Sekunden, Text); Zeit als m:ss.mmm."""
    naehte = []
    for zeile in pfad.read_text(encoding="utf-8").splitlines():
        teile = zeile.split("\t")
        if len(teile) == 3 and teile[1] == "NAHT":
            treffer = re.fullmatch(r"(\d+):(\d+(?:\.\d+)?)", teile[0])
            if treffer is None:
                raise ValueError(f"Zeit nicht lesbar: {teile[0]!r}")
            naehte.append((int(treffer.group(1)) * 60 + float(treffer.group(2)), teile[2]))
    return naehte


def dbfs(wert: float) -> float:
    return 20 * math.log10(wert / 32768) if wert > 0 else -120.0


def rms(samples: array.array, von: int, bis: int) -> float:
    """RMS ueber die Frames [von, bis) beider Kanaele, in Samplewerten."""
    von, bis = max(0, von), min(len(samples) // 2, bis)
    if bis <= von:
        return 0.0
    teil = samples[von * 2 : bis * 2]
    return math.sqrt(sum(x * x for x in teil) / len(teil))


def groesster_schritt(samples: array.array, von: int, bis: int) -> int:
    """Groesster Betragsunterschied zweier aufeinanderfolgender Samples desselben Kanals in den Frames [von, bis)."""
    von, bis = max(1, von), min(len(samples) // 2, bis)
    groesster = 0
    for kanal in (0, 1):
        spur = samples[kanal::2]
        for i in range(von, bis):
            groesster = max(groesster, abs(spur[i] - spur[i - 1]))
    return groesster


def laengste_luecke_ms(samples: array.array, von: int, bis: int, stille: int, rate: int) -> float:
    von, bis = max(0, von), min(len(samples) // 2, bis)
    laenge = lauf = 0
    for i in range(von, bis):
        if abs(samples[i * 2]) <= stille and abs(samples[i * 2 + 1]) <= stille:
            lauf += 1
            laenge = max(laenge, lauf)
        else:
            lauf = 0
    return laenge * 1000 / rate


def messe(samples: array.array, rate: int, sekunde: float, fenster: float, stille: int) -> dict[str, float]:
    f = round(sekunde * rate)
    breite = round(fenster * rate)
    davor, danach = rms(samples, f - breite, f), rms(samples, f, f + breite)
    sprung = groesster_schritt(samples, f - 1, f + 2)
    typisch = groesster_schritt(samples, f - breite, f - 1)
    halb = round(0.05 * rate)
    return {
        "davor": dbfs(davor),
        "danach": dbfs(danach),
        "sprung": dbfs(sprung),
        "verhaeltnis": sprung / typisch if typisch else math.inf,
        "luecke": laengste_luecke_ms(samples, f - halb, f + halb, stille, rate),
    }


def zeit(sekunden: float) -> str:
    return f"{int(sekunden // 60)}:{sekunden % 60:06.3f}"


def main() -> int:
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    parser.add_argument("--wav", required=True, type=Path)
    parser.add_argument("--marks", required=True, type=Path)
    parser.add_argument("--fenster", type=float, default=1.0, help="Sekunden vor und nach der Naht fuer den Pegel")
    parser.add_argument("--luecke-ms", type=float, default=10.0, help="Schwelle der Luecke in ms")
    parser.add_argument("--sprung-faktor", type=float, default=2.0, help="Schwelle des Sprung-Verhaeltnisses")
    parser.add_argument("--pegel-db", type=float, default=6.0, help="Schwelle des Pegelunterschieds (ohne Ueberblendung)")
    parser.add_argument("--stille", type=int, default=2, help="Samplewert, bis zu dem ein Frame als still gilt")
    parser.add_argument("--tabelle", choices=["md", "text"], default="md")
    try:
        argumente = parser.parse_args()
        samples, rate = lies_wav(argumente.wav)
        naehte = lies_marken(argumente.marks)
    except SystemExit:
        return 2
    except (OSError, ValueError, wave.Error) as fehler:
        print(f"Fehler: {fehler}", file=sys.stderr)
        return 2

    zeilen = []
    auffaellig = 0
    for sekunde, text in naehte:
        w = messe(samples, rate, sekunde, argumente.fenster, argumente.stille)
        ueberblendet = "berblendung" in text
        unterschied = w["danach"] - w["davor"]
        gruende = []
        if w["luecke"] > argumente.luecke_ms:
            gruende.append("Luecke")
        if w["verhaeltnis"] > argumente.sprung_faktor:
            gruende.append("Sprung")
        if not ueberblendet and abs(unterschied) > argumente.pegel_db:
            gruende.append("Pegel")
        auffaellig += bool(gruende)
        zeilen.append(
            [zeit(sekunde), text, f"{w['davor']:.1f}", f"{w['danach']:.1f}", f"{unterschied:+.1f}",
             f"{w['sprung']:.1f}", f"{w['verhaeltnis']:.2f}", f"{w['luecke']:.2f}", "/".join(gruende) or "ok"]
        )
    kopf = ["Zeit", "Naht", "RMS vor (dBFS)", "RMS nach (dBFS)", "Diff (dB)", "Sprung (dBFS)", "Sprung / davor", "Luecke (ms)", "Urteil"]
    if argumente.tabelle == "md":
        print("| " + " | ".join(kopf) + " |")
        print("|" + "|".join(["---"] * len(kopf)) + "|")
        for zeile in zeilen:
            print("| " + " | ".join(zeile) + " |")
    else:
        for zeile in [kopf, *zeilen]:
            print("\t".join(zeile))
    print(f"\n{len(zeilen)} Naehte, {auffaellig} auffaellig (Fenster {argumente.fenster} s).", file=sys.stderr)
    return 1 if auffaellig else 0


if __name__ == "__main__":
    sys.exit(main())
