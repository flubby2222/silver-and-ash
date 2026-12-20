"""Klänge für Levelaufstieg und Skillpunkt (Issue #1333): Satz J-b der Hörprobe von Issue #1262, gedämpfte Fassung von J.

Das Skript kopiert die Synthese nicht, es lädt sie aus dem Probestück
design/proben/audio/levelaufstieg-moment-astra-1262/bauen.py (Tabelle SCORES, Tabelle DAMP, Schlüssel "jb") und schreibt
assets/audio/levelaufstieg.wav (Aufstieg) und assets/audio/skillpunkt-erhalten.wav (Punkt). Danach vergleicht es beide
Dateien Byte für Byte mit den abgenommenen Vorlagen jb1-levelaufstieg.wav und jb2-skillpunkt-erhalten.wav und bricht ab,
wenn eine abweicht. Nur Standardbibliothek, kein Zufall; braucht Python 3.12.

Aufruf (aus dem Repository-Stamm), danach die Prüfsummen neu schreiben:
    python -B tools/audio/levelaufstieg.py
    python tools/models/checksums.py
"""
import hashlib
import importlib.util
import os
import sys
import wave

STAMM = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
PROBE = os.path.join(STAMM, "design", "proben", "audio", "levelaufstieg-moment-astra-1262")
SCHLUESSEL = "jb"
# Zieldatei, Vorlage, Index in SCORES[SCHLUESSEL] (0 Aufstieg, 1 Punkt), Index des Pegels in DAMP[SCHLUESSEL] (3 / 4).
DATEIEN = [
    ("levelaufstieg.wav", "jb1-levelaufstieg.wav", 0, 3),
    ("skillpunkt-erhalten.wav", "jb2-skillpunkt-erhalten.wav", 1, 4),
]


def probe_laden():
    spec = importlib.util.spec_from_file_location("levelaufstieg_bauen", os.path.join(PROBE, "bauen.py"))
    modul = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(modul)
    return modul


def sha256(pfad):
    with open(pfad, "rb") as f:
        return hashlib.sha256(f.read()).hexdigest()


def main():
    sys.dont_write_bytecode = True
    bauen = probe_laden()
    fehler = 0
    for ziel_name, vorlage_name, tonfolge, pegel in DATEIEN:
        ziel = os.path.join(STAMM, "assets", "audio", ziel_name)
        vorlage = os.path.join(PROBE, vorlage_name)
        pcm = bauen.render(SCHLUESSEL, bauen.SCORES[SCHLUESSEL][tonfolge], bauen.DAMP[SCHLUESSEL][pegel])
        with wave.open(ziel, "wb") as w:
            w.setparams((1, 2, bauen.s.SR, 0, "NONE", "NONE"))
            w.writeframes(pcm)
        print(f"{os.path.relpath(ziel, STAMM)}: {sha256(ziel)}")
        print(f"Vorlage {os.path.relpath(vorlage, STAMM)}: {sha256(vorlage)}")
        if sha256(ziel) != sha256(vorlage):
            print("FEHLER: Die erzeugte Datei weicht von der abgenommenen Vorlage ab.", file=sys.stderr)
            fehler += 1
    if not fehler:
        print("Beide Dateien byte-gleich zu den Vorlagen.")
    return 1 if fehler else 0


if __name__ == "__main__":
    sys.exit(main())
