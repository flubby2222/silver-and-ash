#!/usr/bin/env python3
"""Kopiert abgenommene Proben unveraendert nach assets/audio/ (Silber, Donnerbuechse, Gewehr, Glocke, Skelett, Waechter).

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
    "gewehr-schuss.wav": "schuss-1565/runde-3/gewehr-a4.wav",       # A4, abgenommen am 2026-12-25
    "levelaufstieg.wav": "levelup-1589/runde-4/glocke-a-k1.wav",    # vorlaeufig, K1 oder K2 steht aus
    # Armbrust-Skelett und Tod des Gruftwaechters, Fassung A (#1559, Urteile "Skelett A", "Waechter A" vom 2026-12-24)
    "skelett-ansage.wav": "skelett-1553/ansage-a.wav",
    "skelett-schuss.wav": "skelett-1553/schuss-a.wav",
    "skelett-treffer-1.wav": "skelett-1553/treffer-a-1.wav",
    "skelett-treffer-2.wav": "skelett-1553/treffer-a-2.wav",
    "skelett-treffer-3.wav": "skelett-1553/treffer-a-3.wav",
    "skelett-schritt-1.wav": "skelett-1553/schritt-a-1.wav",
    "skelett-schritt-2.wav": "skelett-1553/schritt-a-2.wav",
    "skelett-schritt-3.wav": "skelett-1553/schritt-a-3.wav",
    "skelett-flucht.wav": "skelett-1553/flucht-a.wav",
    "skelett-tod.wav": "skelett-1553/tod-a.wav",
    "waechter-tod.wav": "skelett-1553/waechter-tod-a.wav",
    "waechter-ruf.wav": "waechter-ruf-1567/runde-4/r4-d1-ruf.wav",  # D1, abgenommen am 2026-12-29 (#1567, "d1 passt")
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
