#!/usr/bin/env python3
"""Kopiert abgenommene Proben unveraendert nach assets/audio/ (Spieltest 0.14.0: Silber, Donnerbuechse, Gewehr, Glocke).

    python tools/audio/klaenge_uebernehmen.py             kopiert die Dateien der Tabelle
    python tools/audio/klaenge_uebernehmen.py --pruefen   vergleicht Byte fuer Byte
danach: python tools/models/checksums.py

Die Proben selbst entstehen aus den bauen.py neben ihnen (fester Seed, Pruefsummen in wav.sha256). Ein neues
abgenommenes Stueck ist eine neue Zeile in TABELLE.
"""
import shutil
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
PROBEN = REPO / "design" / "proben" / "audio"
AUDIO = REPO / "assets" / "audio"

TABELLE = {  # Datei im Spiel: Probe
    "aufheben-silber-1.wav": "silber-1587/silber-a-1.wav",
    "aufheben-silber-2.wav": "silber-1587/silber-a-2.wav",
    "aufheben-silber-3.wav": "silber-1587/silber-a-3.wav",
    "donnerbuechse-schuss.wav": "schuss-1565/donner-a.wav",
    "gewehr-schuss.wav": "schuss-1565/runde-3/gewehr-a4.wav",       # vorlaeufig, das Urteil des Menschen steht aus
    "levelaufstieg.wav": "levelup-1589/runde-3/glocke-a-kurz.wav",  # Kuerzung von Glocke A, Kontrolle steht aus
}


def main():
    schlecht = []
    for name, probe in TABELLE.items():
        if "--pruefen" not in sys.argv:
            shutil.copyfile(PROBEN / probe, AUDIO / name)
            print(f"{probe} -> assets/audio/{name}")
        elif (AUDIO / name).read_bytes() != (PROBEN / probe).read_bytes():
            schlecht.append(name)
    if "--pruefen" in sys.argv:
        print(f"bitgleich zu den Proben: {not schlecht} ({len(TABELLE)} Dateien) {schlecht}")
    return 1 if schlecht else 0


if __name__ == "__main__":
    sys.exit(main())
