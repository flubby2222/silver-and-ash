"""Teleporter-Klaenge fuer das Spiel (Issue 854): Freischalten "A Horn + Glimmen", Reise "B Kristall-Sog" (Abreise und Ankunft).

Das Skript kopiert die Synthese nicht, es laedt sie aus dem Probestueck design/proben/audio/teleporter-436/bauen.py
(freischalten_a, reise_b_ab, reise_b_an; schreibe kommt von dort) und schreibt drei Dateien nach assets/audio/.
Danach vergleicht es jede Datei Byte fuer Byte mit der abgenommenen Vorlage im Probeordner und bricht mit Exit-Code 1
ab, wenn eine abweicht (die erzeugten Dateien bleiben dann zur Ansicht liegen). Nur Standardbibliothek, fester Seed.

Aufruf (aus dem Repository-Stamm), danach die Pruefsummen neu schreiben:
    python tools/audio/teleporterklang.py
    python tools/models/checksums.py
"""
import hashlib
import importlib.util
import os
import sys

STAMM = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
PROBE = os.path.join(STAMM, "design", "proben", "audio", "teleporter-436")
AUDIO = os.path.join(STAMM, "assets", "audio")

# Spielname -> (Funktion der Probe, abgenommene Vorlage im Probeordner)
KLAENGE = {
    "teleporter-freischalten.wav": ("freischalten_a", "freischalten-a-horn-glimmen.wav"),
    "teleporter-abreise.wav": ("reise_b_ab", "reise-b-kristall-sog-abreise.wav"),
    "teleporter-ankunft.wav": ("reise_b_an", "reise-b-kristall-sog-ankunft.wav"),
}


def probe_laden():
    spec = importlib.util.spec_from_file_location("teleporter_436_bauen", os.path.join(PROBE, "bauen.py"))
    modul = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(modul)
    return modul


def sha256(pfad):
    with open(pfad, "rb") as f:
        return hashlib.sha256(f.read()).hexdigest()


def main():
    bauen = probe_laden()
    abweichungen = 0
    for name, (funktion, vorlage) in KLAENGE.items():
        ziel = os.path.join(AUDIO, name)
        bauen.schreibe(ziel, getattr(bauen, funktion)())
        erzeugt, abgenommen = sha256(ziel), sha256(os.path.join(PROBE, vorlage))
        gleich = erzeugt == abgenommen
        print(f"{name}: {erzeugt}\n  Vorlage {vorlage}: {abgenommen} -> {'byte-gleich' if gleich else 'ABWEICHUNG'}")
        abweichungen += 0 if gleich else 1
    if abweichungen:
        print(f"FEHLER: {abweichungen} Datei(en) weichen von der abgenommenen Vorlage ab.", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
