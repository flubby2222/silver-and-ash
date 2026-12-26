"""Uebernimmt ein Musikstueck mit Abschnitten ins Spiel und prueft die Schnitte samplegenau (Issue #1226).

Das Spiel spielt die Abschnitte eines Stuecks (Phase 1, Riser, Drop, ...) als Sprungmarken in EINER Datei
(MusicPieces im Core, abgespielt vom Mischer ueber MusicPlanAdapter). Deshalb wird die Datei nicht geschnitten
und nicht neu kodiert, sondern byte-gleich kopiert. Das Skript prueft dabei:

1. Abtastrate und Laenge: Die Datei hat genau so viele Frames, wie die Takte bei diesem Tempo ergeben
   (bei 120 BPM und 44,1 kHz 88 200 Frames je Takt), ohne Rest.
2. Schnittplan: Die Abschnitte liegen auf Taktgrenzen, schliessen ohne Luecke aneinander an und decken das
   ganze Stueck ab.
3. Samplegenau: Jeder Abschnitt wird mit ffmpeg (atrim auf Frames) fuer sich dekodiert und mit dem passenden
   Stueck der ganzen Dekodierung verglichen; aneinandergehaengt in Original-Reihenfolge ergeben die Abschnitte
   die ganze Dekodierung Byte fuer Byte.
4. Mit --ziel: Die Kopie hat dieselbe SHA-256 wie die Quelle.

Aufruf (aus dem Repository-Wurzelverzeichnis, normales Python 3, braucht ffmpeg und ffprobe):
    python tools/audio/boss_abschnitte.py --quelle <boss-r43.ogg> --ziel assets/audio/musik-boss-r43.ogg
    python tools/audio/boss_abschnitte.py --quelle assets/audio/musik-boss-r43.ogg

Ohne --ziel wird nur geprueft. --bpm, --schlaege und --plan haben die Werte von boss-r43 (Schnittplan aus
Runde 5 von Issue #1206) als Vorgabe; --plan als "Name:erster-letzter Takt,..." (Takte ab 1).
Exit-Code 0: alles passt; 1: eine Pruefung schlaegt fehl; 2: falscher Aufruf.
"""

from __future__ import annotations

import argparse
import hashlib
import shutil
import subprocess
import sys
from pathlib import Path

PLAN = "Phase 1:1-8,Riser:9-16,Drop:17-24,Phase 2:25-32,Ausklang:33-34,Percussion ohne Pumpe:35-42"
KANAELE = 2
BYTES_JE_FRAME = KANAELE * 2  # s16le Stereo


class Fehler(Exception):
    """Eine Pruefung schlaegt fehl; die Meldung sagt, warum."""


def ausfuehren(befehl: list[str], text: bool = False):
    try:
        return subprocess.run(befehl, check=True, capture_output=True, text=text).stdout
    except FileNotFoundError as fehler:
        raise Fehler(f"{befehl[0]} nicht gefunden") from fehler
    except subprocess.CalledProcessError as fehler:
        meldung = fehler.stderr if isinstance(fehler.stderr, str) else (fehler.stderr or b"").decode("utf-8", "replace")
        raise Fehler(f"{befehl[0]} meldet: {meldung.strip() or 'ohne Meldung'}") from fehler


def abtastrate(datei: Path) -> int:
    ausgabe = ausfuehren(["ffprobe", "-v", "error", "-select_streams", "a:0", "-show_entries",
                          "stream=sample_rate,channels", "-of", "csv=p=0", str(datei)], text=True)
    rate, kanaele = (int(teil) for teil in ausgabe.strip().split(","))
    if kanaele != KANAELE:
        raise Fehler(f"{datei.name} hat {kanaele} Kanaele, erwartet {KANAELE}")
    return rate


def dekodieren(datei: Path, filter_: str | None = None) -> bytes:
    befehl = ["ffmpeg", "-v", "error", "-i", str(datei), "-map", "0:a:0"]
    if filter_:
        befehl += ["-af", filter_]
    return ausfuehren(befehl + ["-f", "s16le", "-ac", str(KANAELE), "-"])


def plan_lesen(plan: str) -> list[tuple[str, int, int]]:
    abschnitte = []
    for eintrag in plan.split(","):
        name, _, takte = eintrag.rpartition(":")
        erster, _, letzter = takte.partition("-")
        if not name or not erster.isdigit() or not letzter.isdigit():
            raise Fehler(f"Plan-Eintrag nicht lesbar: {eintrag!r} (erwartet Name:erster-letzter)")
        abschnitte.append((name.strip(), int(erster), int(letzter)))
    return abschnitte


def pruefen(quelle: Path, bpm: float, schlaege: int, plan: str) -> list[str]:
    if not quelle.is_file():
        raise Fehler(f"Datei nicht gefunden: {quelle}")
    rate = abtastrate(quelle)
    takt_frames = rate * schlaege * 60.0 / bpm
    if takt_frames != int(takt_frames):
        raise Fehler(f"Ein Takt ist bei {bpm:g} BPM und {rate} Hz kein ganzer Frame ({takt_frames})")
    takt_frames = int(takt_frames)
    ganz = dekodieren(quelle)
    frames = len(ganz) // BYTES_JE_FRAME
    if frames % takt_frames:
        raise Fehler(f"{frames} Frames sind keine ganzen Takte zu {takt_frames} (Rest {frames % takt_frames})")
    takte = frames // takt_frames

    abschnitte = plan_lesen(plan)
    naechster = 1
    for name, erster, letzter in abschnitte:
        if erster != naechster or letzter < erster:
            raise Fehler(f"{name}: Takte {erster}-{letzter} schliessen nicht an Takt {naechster} an")
        naechster = letzter + 1
    if naechster - 1 != takte:
        raise Fehler(f"Der Plan endet mit Takt {naechster - 1}, das Stueck hat {takte} Takte")

    zeilen = [f"{quelle.name}: {rate} Hz, {frames} Frames = {takte} Takte zu {takt_frames} Frames ({bpm:g} BPM)",
              "Abschnitt\tTakte\tab s\tLaenge s\terster Frame\tFrames\tsamplegleich"]
    zusammen = bytearray()
    for name, erster, letzter in abschnitte:
        anfang, ende = (erster - 1) * takt_frames, letzter * takt_frames
        stueck = dekodieren(quelle, f"atrim=start_sample={anfang}:end_sample={ende}")
        erwartet = ganz[anfang * BYTES_JE_FRAME:ende * BYTES_JE_FRAME]
        if stueck != erwartet:
            raise Fehler(f"{name}: der fuer sich dekodierte Abschnitt weicht von der ganzen Dekodierung ab")
        zusammen += stueck
        zeilen.append(f"{name}\t{erster}-{letzter}\t{anfang / rate:g}\t{(ende - anfang) / rate:g}\t{anfang}\t"
                      f"{ende - anfang}\tja")
    if bytes(zusammen) != ganz:
        raise Fehler("Die Abschnitte in Original-Reihenfolge ergeben nicht das ganze Stueck")
    zeilen.append(f"Abschnitte aneinander = ganzes Stueck: ja ({len(ganz)} Bytes s16le)")
    return zeilen


def sha256(datei: Path) -> str:
    return hashlib.sha256(datei.read_bytes()).hexdigest()


def main(argumente: list[str]) -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--quelle", required=True, type=Path, help="das fertige Stueck (wird nur gelesen)")
    parser.add_argument("--ziel", type=Path, help="wohin die Datei byte-gleich kopiert wird (ohne: nur pruefen)")
    parser.add_argument("--bpm", type=float, default=120.0)
    parser.add_argument("--schlaege", type=int, default=4, help="Schlaege je Takt")
    parser.add_argument("--plan", default=PLAN)
    args = parser.parse_args(argumente)
    try:
        for zeile in pruefen(args.quelle, args.bpm, args.schlaege, args.plan):
            print(zeile)
        if args.ziel:
            if args.ziel.resolve() != args.quelle.resolve():
                shutil.copyfile(args.quelle, args.ziel)
            if sha256(args.ziel) != sha256(args.quelle):
                raise Fehler(f"{args.ziel} ist nicht byte-gleich zur Quelle")
            print(f"kopiert, byte-gleich: {args.ziel} (SHA-256 {sha256(args.ziel)})")
    except Fehler as fehler:
        print(f"Fehler: {fehler}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
