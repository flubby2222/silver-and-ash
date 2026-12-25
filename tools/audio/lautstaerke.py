#!/usr/bin/env python3
"""Die lauteren Klaenge (Issue #1582, abgenommene Fassung B): Gorm, Freischalt-Klang der Truhe und Bossmusik.

    python tools/audio/lautstaerke.py                    baut sie aus den Originalen (Stand BASIS) nach assets/audio/
    python tools/audio/lautstaerke.py --pruefen          baut neu und vergleicht Byte fuer Byte mit assets/audio/
    python tools/audio/lautstaerke.py datei.wav ...      hebt frisch erzeugte, noch nicht angehobene Dateien an Ort an
danach: python tools/models/checksums.py

Lauter wird nur die Datei (Verstaerkung, dahinter ein Begrenzer, Spitze bleibt unter der Decke). Werte und Ablauf
kommen aus dem abgenommenen Probestueck design/proben/audio/laut-1582/bauen.py. "Alles andere 4 dB leiser" steht nicht
hier, sondern als ein Faktor im Code (SoundBoard.RestVolume, SoundCues.cs).
Die Truhen-Enthuellung gehoert nicht mehr dazu (Issue #1640): neuer Klang, kistenklang.py hebt ihn selbst an (nur
Verstaerkung, ohne Begrenzer). Sie bleibt im Spiel in der Gruppe "vorne".
Wer eine dieser Dateien neu erzeugt (monsterklaenge.py, kistenklang.py fuer den Freischalt-Klang, paket1.py tun das schon), schickt sie durch
anheben_an_ort() oder anheben_bytes(); ein zweites Anheben derselben Datei darf nicht passieren.
"""
import os as _os, sys as _sys; _sys.path.append(_os.path.join(_os.path.dirname(_os.path.abspath(__file__)), ".."))
import arbeitsordner  # noqa: E402,F401  temporary files go to tmp/t of this worktree (#1563)
import importlib.util
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
AUDIO = REPO / "assets" / "audio"
BASIS = "bfa4c4d533ea3f9c4b75f419c5074050d7c85e7c"  # main vor dem Einbau: dort liegen die leisen Originale
BITGENAU = ["-map_metadata", "-1", "-fflags", "+bitexact", "-flags:a", "+bitexact"]  # zwei Laeufe, dieselben Bytes


def _probe():
    sys.dont_write_bytecode = True
    spec = importlib.util.spec_from_file_location("laut_probe", REPO / "design" / "proben" / "audio" / "laut-1582" / "bauen.py")
    modul = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(modul)
    return modul


def gruppe(name):
    """"gorm", "truhe", "boss" oder None (bleibt, wie sie ist)."""
    if name.startswith("p1-gorm-"):
        return "gorm"
    if name == "kiste-freigeschaltet.wav":
        return "truhe"
    return "boss" if name == "musik-boss-r43.ogg" else None


def anheben(quelle, ziel):
    """Schreibt quelle lauter nach ziel; die Gruppe bestimmt der Name von ziel. Ohne Gruppe: unveraendert kopiert."""
    g = gruppe(ziel.name)
    if g is None:
        shutil.copyfile(quelle, ziel)
        return
    probe = _probe()
    mehr, decke = probe.VORSCHLAG["b"][g], probe.DECKE[g]
    if g == "boss":
        _boss(probe, quelle, ziel, mehr, decke)
        return
    (probe.um if g == "gorm" else probe.laute)(quelle, ziel, mehr, decke, ["-c:a", "pcm_s16le", "-ac", "1", *BITGENAU])


def _boss(probe, quelle, ziel, mehr, decke):
    """Ueber eine WAV-Zwischendatei kodiert: direkt aus dem Begrenzer bekommt die OGG-Datei schiefe Zeitstempel und
    meldet 131 Abtastwerte zu viel - die Sprungmarken der Bossmusik brauchen die Laenge auf den Abtastwert."""
    mitte = ziel.with_suffix(".mitte.wav")
    probe.laute(quelle, mitte, mehr, decke, ["-c:a", "pcm_f32le", *BITGENAU])
    subprocess.run(["ffmpeg", "-hide_banner", "-nostdin", "-v", "error", "-y", "-i", str(mitte), "-c:a", "libvorbis",
                    "-q:a", "6", *BITGENAU, str(ziel)], check=True, timeout=600)
    mitte.unlink()


def _arbeitsordner():
    (REPO / "tmp").mkdir(exist_ok=True)
    return tempfile.TemporaryDirectory(dir=REPO / "tmp")


def anheben_bytes(name, daten):
    """Wie anheben(), fuer eine Datei, die erst im Speicher liegt."""
    with _arbeitsordner() as t:
        quelle, ziel = Path(t) / "quelle" / name, Path(t) / name
        quelle.parent.mkdir()
        quelle.write_bytes(daten)
        anheben(quelle, ziel)
        return ziel.read_bytes()


def anheben_an_ort(pfad):
    pfad = Path(pfad)
    pfad.write_bytes(anheben_bytes(pfad.name, pfad.read_bytes()))


def original(name):
    return subprocess.run(["git", "-C", str(REPO), "show", f"{BASIS}:assets/audio/{name}"],
                          capture_output=True, check=True, timeout=60).stdout


def main():
    pruefen = "--pruefen" in sys.argv[1:]
    genannt = [a for a in sys.argv[1:] if not a.startswith("--")]
    if genannt:
        for pfad in genannt:
            anheben_an_ort(pfad)
            print("angehoben:", pfad)
        return 0
    # ohne Gruppe keine Datei: sonst schriebe der Lauf den alten Stand ueber die neue Enthuellung
    namen = sorted(n for liste in _probe().dateien().values() for n in liste if gruppe(n))
    schlecht = []
    for name in namen:
        neu = anheben_bytes(name, original(name))
        if not pruefen:
            (AUDIO / name).write_bytes(neu)
            print("geschrieben:", name, len(neu), "Bytes")
        elif (AUDIO / name).read_bytes() != neu:
            schlecht.append(name)
    if pruefen:
        print(f"bitgleich zu assets/audio: {not schlecht} ({len(namen)} Dateien) {schlecht}")
    return 1 if schlecht else 0


if __name__ == "__main__":
    sys.exit(main())
