"""Baut die Ansage des Ghul-Sprungs (Issue #1581, Fassung B "Rasseln") nach assets/audio/ghul-sprung-ansage.wav.

Die Synthese steht in design/proben/audio/ghul-sprung-1581/bauen.py (Hoerprobe); Klang und Lautstaerke bleiben, wie sie abgenommen wurden.

    python tools/audio/ghulsprungklang.py             baut die Datei neu
    python tools/audio/ghulsprungklang.py --pruefen   baut neu und vergleicht Byte fuer Byte mit assets/audio und der Hoerprobe

Danach: python tools/models/checksums.py (schreibt audio.sha256 neu).
"""
import importlib.util
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(REPO / "tools"))
import arbeitsordner  # noqa: E402,F401  temporary files go to tmp/t of this worktree

PROBE = REPO / "design" / "proben" / "audio" / "ghul-sprung-1581"
ZIEL = REPO / "assets" / "audio" / "ghul-sprung-ansage.wav"


def bauen():
    spec = importlib.util.spec_from_file_location("ghul_sprung_bauen", PROBE / "bauen.py")
    modul = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(modul)
    datei = modul.FASSUNGEN["b"][0]
    ordner = REPO / "tmp" / "t" / "ghulsprungklang"
    ordner.mkdir(parents=True, exist_ok=True)
    modul.bauen(ordner)
    daten = (ordner / datei).read_bytes()
    for name, _ in modul.FASSUNGEN.values():
        (ordner / name).unlink(missing_ok=True)
    ordner.rmdir()
    return daten, (PROBE / datei).read_bytes()


if __name__ == "__main__":
    neu, probe = bauen()
    if "--pruefen" in sys.argv:
        gleich = neu == probe == ZIEL.read_bytes()
        print("bitgleich zu assets/audio und zur Hoerprobe:", gleich)
        sys.exit(0 if gleich else 1)
    ZIEL.write_bytes(neu)
    print("geschrieben:", ZIEL.name, len(neu), "Bytes")
