"""Baut die vom Menschen abgenommenen Klaenge zum Zerbrechen der Gegenstaende (Issue 1443, Hoerprobe aus Issue 1458,
"Passen so") nach assets/audio/.

Die Synthese steht im Probestueck unter design/proben/audio/zerbrechen-1458/ (aus Commit 3cd30d7f unveraendert
uebernommen) und wird von dort geladen: streuungen/streuen.py baut je Klang vier Fassungen. Jede Datei muss Byte fuer
Byte die Pruefsumme der abgenommenen Fassung haben (streuungen/wav.sha256); sonst bricht das Skript ab und schreibt
nichts. Der Pegel steht in den Dateien. Nur Python-Standardbibliothek, feste Seeds; ffmpeg braucht es hier nicht.

    python tools/audio/bruchklang.py           # schreibt assets/audio/bruch-*.wav
    python tools/audio/bruchklang.py --pruefen # baut neu und vergleicht mit assets/audio

Danach: python tools/models/checksums.py (schreibt audio.sha256 neu).
"""
import hashlib
import sys
import tempfile
from pathlib import Path

sys.dont_write_bytecode = True
WURZEL = Path(__file__).resolve().parents[2]
ZIEL = WURZEL / "assets" / "audio"
PROBE = WURZEL / "design" / "proben" / "audio" / "zerbrechen-1458" / "streuungen"
sys.path.insert(0, str(PROBE))
import streuen  # noqa: E402


def bauen():
    """Name in assets/audio -> Inhalt, gegen die abgenommenen Pruefsummen geprueft."""
    abgenommen = dict(zeile.split()[::-1] for zeile in (PROBE / "wav.sha256").read_text("ascii").splitlines())
    (WURZEL / "tmp").mkdir(exist_ok=True)
    dateien = {}
    with tempfile.TemporaryDirectory(dir=WURZEL / "tmp") as ordner:
        for klang in streuen.ORIGINAL:
            for fassung in range(1, 5):
                pfad = Path(ordner) / f"{klang}-{fassung}.wav"
                streuen.baue(klang, fassung, pfad)
                inhalt = pfad.read_bytes()
                if hashlib.sha256(inhalt).hexdigest() != abgenommen[pfad.name]:
                    sys.exit(f"{pfad.name} weicht von der abgenommenen Fassung ab; nichts geschrieben.")
                dateien[f"bruch-{pfad.name}"] = inhalt
    return dateien


def main():
    dateien = bauen()
    if "--pruefen" in sys.argv[1:]:
        anders = [n for n, inhalt in dateien.items() if not (ZIEL / n).is_file() or (ZIEL / n).read_bytes() != inhalt]
        if anders:
            sys.exit("Anders als in assets/audio: " + ", ".join(anders))
        print(f"{len(dateien)} Dateien gleich")
        return
    for name, inhalt in dateien.items():
        (ZIEL / name).write_bytes(inhalt)
    print(f"{len(dateien)} Dateien nach {ZIEL}")


if __name__ == "__main__":
    main()
