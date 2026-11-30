"""Teleporter-Klaenge fuer das Spiel (Issue 854): Freischalten "A Horn + Glimmen", Reise "B Kristall-Sog" (Abreise und Ankunft).

Das Skript kopiert die Synthese nicht, es laedt sie aus dem Probestueck design/proben/audio/teleporter-436/bauen.py
(freischalten_a, reise_b_ab, reise_b_an; schreibe kommt von dort). Zuerst baut es jeden Klang neu und prueft ihn Byte fuer
Byte gegen die abgenommene Vorlage im Probeordner (Exit-Code 1 bei Abweichung, es wird dann nichts nach assets/audio
geschrieben). Dann schreibt es die Spieldatei: die Vorlage, Abtastwert fuer Abtastwert mit dem Faktor fuer PEGEL_DB
multipliziert und gerundet (gleiche Laenge, gleiche Huellkurve, nur leiser). Die Vorlage selbst bleibt unveraendert.

Warum leiser: Abnahme der Hoerprobe in Issue 476 mit der Massgabe "4-6 dB leiser als die Probe" (hier 5,0 dB).
Nur Standardbibliothek, fester Seed.

Aufruf (aus dem Repository-Stamm), danach die Pruefsummen neu schreiben:
    python tools/audio/teleporterklang.py
    python tools/models/checksums.py
"""
import hashlib
import importlib.util
import os
import sys
import wave

STAMM = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
PROBE = os.path.join(STAMM, "design", "proben", "audio", "teleporter-436")
AUDIO = os.path.join(STAMM, "assets", "audio")

# Pegel der Spieldateien gegenueber der abgenommenen Vorlage (Dezibel, negativ = leiser).
PEGEL_DB = -5.0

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


def leiser(vorlage, ziel, db):
    """Schreibt ziel = vorlage mit dem Faktor fuer db; gleiches Format, gleiche Laenge."""
    faktor = 10.0 ** (db / 20.0)
    with wave.open(vorlage, "rb") as r:
        kanaele, breite, rate, anzahl = r.getnchannels(), r.getsampwidth(), r.getframerate(), r.getnframes()
        roh = r.readframes(anzahl)
    if kanaele != 1 or breite != 2:
        raise ValueError("erwartet: mono, 16 Bit")
    werte = [int.from_bytes(roh[i:i + 2], "little", signed=True) for i in range(0, len(roh), 2)]
    daten = b"".join(max(-32768, min(32767, int(round(v * faktor)))).to_bytes(2, "little", signed=True) for v in werte)
    with wave.open(ziel, "wb") as w:
        w.setnchannels(kanaele)
        w.setsampwidth(breite)
        w.setframerate(rate)
        w.writeframes(daten)


def main():
    bauen = probe_laden()
    scratch = os.path.join(AUDIO, ".teleporter-pruefung.tmp")
    abweichungen = 0
    for name, (funktion, vorlage) in KLAENGE.items():
        pfad = os.path.join(PROBE, vorlage)
        bauen.schreibe(scratch, getattr(bauen, funktion)())
        erzeugt, abgenommen = sha256(scratch), sha256(pfad)
        gleich = erzeugt == abgenommen
        print(f"{name}: Probe neu gebaut {erzeugt}\n  Vorlage {vorlage}: {abgenommen} -> {'byte-gleich' if gleich else 'ABWEICHUNG'}")
        abweichungen += 0 if gleich else 1
    os.remove(scratch)
    if abweichungen:
        print(f"FEHLER: {abweichungen} Datei(en) weichen von der abgenommenen Vorlage ab; nichts geschrieben.", file=sys.stderr)
        return 1
    for name, (_, vorlage) in KLAENGE.items():
        ziel = os.path.join(AUDIO, name)
        leiser(os.path.join(PROBE, vorlage), ziel, PEGEL_DB)
        print(f"{name}: {PEGEL_DB:+.1f} dB gegenueber der Vorlage, {sha256(ziel)}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
