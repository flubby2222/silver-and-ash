"""Runde 50 (Issue #907): baut kampf-r50-a.ogg und kampf-r50-b.ogg (und drums-r50-<v>.ogg) auf der unveraenderten Basis.
Benutzt die Bau-Kette von Runde 49 unveraendert (bauen_r49.py); nur die Klang-Tabellen kommen aus klang_r50.py (anwenden()).
Die Arbeitsprozesse starten auf Windows neu (spawn) und importieren nur dieses Modul, deshalb ruft jede Arbeitsfunktion anwenden() selbst auf.
Aufruf: python bauen_r50.py --tmp <ordner> --aus <ordner> [--var a,b] [--rel -5]
Die Ausgabe heisst zunaechst kampf-r49-<v>.ogg (Namen der Kette) und wird danach nach kampf-r50-<v>.ogg kopiert (Ordner --aus/r50).
"""
import shutil
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent / "runde49"))
sys.path.insert(0, str(HERE))
import bauen_r49 as B49  # noqa: E402
import klang_r50 as K50  # noqa: E402


_ORIG_HALL = B49.hall_job
_ORIG_STEM = B49.stem_job


def hall_job(a):
    """Laeuft im Arbeitsprozess: dort sind die Tabellen von klang_r49 noch die alten, also zuerst anwenden()."""
    K50.anwenden()
    return _ORIG_HALL(a)


def stem_job(a):
    return _ORIG_STEM(a)


def einrichten():
    K50.anwenden()
    B49.hall_job = hall_job
    B49.stem_job = stem_job


def main():
    einrichten()
    B49.main()
    aus = Path(sys.argv[sys.argv.index("--aus") + 1])
    ziel = aus / "r50"
    ziel.mkdir(exist_ok=True)
    for f in aus.glob("*-r49-*"):
        shutil.copy2(f, ziel / f.name.replace("-r49-", "-r50-"))
    print("FERTIG r50", flush=True)


if __name__ == "__main__":
    main()
