"""Baut die vom Menschen abgenommenen Treffer- und Zerfalls-Klaenge der Gegenstaende (Issue 1535, Hoerprobe aus
Issue 1523: Stein A, Sargstapel A, Stroh B, Eisen A) nach assets/audio/.

Die Synthese steht im Probestueck unter design/proben/audio/prop-klang2-1523/ (aus Commit a11ca44c unveraendert
uebernommen) und wird von dort geladen: runde-2/streuen.py baut je Klang vier Fassungen. Jede Datei muss Byte fuer
Byte die Pruefsumme der abgenommenen Fassung haben (runde-2/streuungen.sha256); sonst bricht das Skript ab und
schreibt nichts. Der Pegel steht in den Dateien. Nur Python-Standardbibliothek, feste Seeds.

    python tools/audio/trefferklang.py           # schreibt assets/audio/treffer-*.wav und bruch-sargstapel/-stroh
    python tools/audio/trefferklang.py --pruefen # baut neu und vergleicht mit assets/audio

Danach: python tools/models/checksums.py (schreibt audio.sha256 neu).
"""
import hashlib
import sys
import tempfile
from pathlib import Path

sys.dont_write_bytecode = True
WURZEL = Path(__file__).resolve().parents[2]
ZIEL = WURZEL / "assets" / "audio"
PROBE = WURZEL / "design" / "proben" / "audio" / "prop-klang2-1523" / "runde-2"
sys.path.insert(0, str(PROBE))
import streuen  # noqa: E402

# Kurzname in der Probe -> Vorsilbe in assets/audio. Die Kette hat keinen eigenen Klang (sie nimmt den Stein).
NAMEN = {"stein": "treffer-stein", "eisen": "treffer-eisen", "sargstapel": "bruch-sargstapel", "stroh": "bruch-stroh"}


def bauen():
    """Name in assets/audio -> Inhalt, gegen die abgenommenen Pruefsummen geprueft."""
    abgenommen = dict(zeile.split()[::-1] for zeile in (PROBE / "streuungen.sha256").read_text("ascii").splitlines())
    (WURZEL / "tmp").mkdir(exist_ok=True)
    dateien = {}
    with tempfile.TemporaryDirectory(dir=WURZEL / "tmp") as ordner:
        for klang, name in NAMEN.items():
            for fassung in range(1, 5):
                pfad = Path(ordner) / f"{klang}-{fassung}.wav"
                streuen.B.schreibe(pfad, streuen.baue(streuen.GEWAEHLT[klang], fassung))
                inhalt = pfad.read_bytes()
                if hashlib.sha256(inhalt).hexdigest() != abgenommen[pfad.name]:
                    sys.exit(f"{pfad.name} weicht von der abgenommenen Fassung ab; nichts geschrieben.")
                dateien[f"{name}-{fassung}.wav"] = inhalt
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
