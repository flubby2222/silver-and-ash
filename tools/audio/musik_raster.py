"""Prueft, ob ein Musikstueck auf ein Takt-Raster passt (Issue #1202).

Das Skript misst die Laenge einer Audiodatei mit ffprobe (Zahl der Abtastwerte, nicht die gerundete
Angabe im Kopf) und rechnet sie in Takte um. Ein Stueck passt aufs Raster, wenn seine Laenge (bei
Dateien mit mehreren Durchlaeufen: die Laenge eines Durchlaufs) ein ganzes Vielfaches der Taktlaenge
ist, auf eine Millisekunde genau.

Tempo und Taktart kommen von aussen (aus dem Bau-Skript des Stuecks); das Skript misst sie nicht.

Aufruf, je Stueck ein Eintrag Datei:Tempo[:Schlaege je Takt[:Durchlaeufe in der Datei]]:
    python tools/audio/musik_raster.py assets/audio/musik-boss.ogg:96 hub-r18-b-2x.ogg:120:4:2
"""

from __future__ import annotations

import subprocess
import sys
from pathlib import Path

TOLERANZ_S = 0.001


class Fehler(Exception):
    """Ein Eintrag laesst sich nicht pruefen; die Meldung sagt, warum."""


def abtastwerte(datei: Path) -> tuple[int, int]:
    """Zahl der Abtastwerte je Kanal und Abtastrate, aus dem dekodierten Strom gezaehlt."""
    if not datei.is_file():
        raise Fehler(f"Datei nicht gefunden: {datei}")
    try:
        probe = subprocess.run(
            ["ffprobe", "-v", "error", "-select_streams", "a:0", "-show_entries", "stream=sample_rate",
             "-of", "csv=p=0", str(datei)],
            check=True, capture_output=True, text=True,
        )
        rate = int(probe.stdout.strip())
        roh = subprocess.run(
            ["ffmpeg", "-v", "error", "-i", str(datei), "-map", "0:a:0", "-f", "s16le", "-ac", "1", "-"],
            check=True, capture_output=True,
        ).stdout
    except FileNotFoundError as fehler:
        raise Fehler(f"ffprobe oder ffmpeg nicht gefunden ({fehler.filename})") from fehler
    except subprocess.CalledProcessError as fehler:
        meldung = fehler.stderr if isinstance(fehler.stderr, str) else (fehler.stderr or b"").decode("utf-8", "replace")
        raise Fehler(f"{fehler.cmd[0]} konnte {datei} nicht lesen: {meldung.strip() or 'ohne Meldung'}") from fehler
    except ValueError as fehler:
        raise Fehler(f"keine Abtastrate fuer {datei} (keine Tonspur?)") from fehler
    if rate <= 0:
        raise Fehler(f"Abtastrate {rate} fuer {datei} ist ungueltig")
    return len(roh) // 2, rate


def pruefen(eintrag: str) -> str:
    # Hinten stehen bis zu drei Zahlen; der Rest ist der Pfad (der unter Windows selbst einen Doppelpunkt haben kann).
    teile = eintrag.split(":")
    zahlen: list[str] = []
    while len(teile) > 1 and len(zahlen) < 3 and teile[-1].replace(".", "", 1).isdigit():
        zahlen.insert(0, teile.pop())
    if not zahlen:
        raise Fehler(f"kein Tempo angegeben: {eintrag}")
    datei = Path(":".join(teile))
    try:
        tempo = float(zahlen[0])
        schlaege = int(zahlen[1]) if len(zahlen) > 1 else 4
        durchlaeufe = int(zahlen[2]) if len(zahlen) > 2 else 1
    except ValueError as fehler:
        raise Fehler(f"Schlaege und Durchlaeufe muessen ganze Zahlen sein: {eintrag}") from fehler
    if tempo <= 0:
        raise Fehler(f"Tempo muss groesser als 0 sein: {eintrag}")
    if schlaege < 1:
        raise Fehler(f"Schlaege je Takt muessen mindestens 1 sein: {eintrag}")
    if durchlaeufe < 1:
        raise Fehler(f"Durchlaeufe muessen mindestens 1 sein: {eintrag}")

    frames, rate = abtastwerte(datei)
    laenge = frames / rate / durchlaeufe
    takt = schlaege * 60.0 / tempo
    takte = laenge / takt
    rest = abs(takte - round(takte)) * takt
    passt = "ja" if rest <= TOLERANZ_S else "nein"
    return (f"{datei.name}\t{tempo:g} BPM\t{schlaege} Schlaege je Takt\tTakt {takt:.4f} s\t"
            f"Durchlauf {laenge:.4f} s ({frames // durchlaeufe} Frames bei {rate} Hz)\t"
            f"{takte:.3f} Takte\tRest {rest * 1000:.1f} ms\tRaster: {passt}")


def main(argumente: list[str]) -> int:
    if not argumente:
        print(__doc__)
        return 2
    ergebnis = 0
    for eintrag in argumente:
        try:
            print(pruefen(eintrag))
        except Fehler as fehler:
            print(f"Fehler: {fehler}", file=sys.stderr)
            ergebnis = 1
    return ergebnis


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
