"""Runde 51 (Issue #907): baut EINE der drei extremen Fassungen (a Tempo, b Schlagzeug vorn, c Bass und Zerre) auf der unveraenderten Basis.
Benutzt die Bau-Kette von Runde 49 (bauen_r49.py: Hall der Basis, Einbettung, Vorverstaerkung auf Spitze 0,5, PS1-Kette, Normierung auf -23 LUFS, Spitze <= -1 dBFS); Klaenge, Tempo und Muster
kommen aus klang_r51.py. Aufruf: python bauen_r51.py --tmp <ordner> --aus <ordner> --var a|b|c [--rel <dB>]   (--rel ueberschreibt den Pegel des Schlagwerks gegen die Basis aus klang_r51.VAR)
Die Kette schreibt zunaechst kampf-r49-<v>.ogg (Name der Kette); danach wird nach kampf-r51-<v>.ogg / drums-r51-<v>.ogg kopiert (Ordner --aus/r51).
Pro Fassung ein eigener Aufruf mit eigenem --tmp (der Stem-Cache heisst in der Kette immer gleich); die drei Aufrufe duerfen parallel laufen.
"""
import shutil
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent / "runde49"))
sys.path.insert(0, str(HERE.parent / "runde50"))
sys.path.insert(0, str(HERE))
import bauen_r49 as B49  # noqa: E402
import klang_r51 as K51  # noqa: E402

_ORIG_HALL = B49.hall_job
_ORIG_STEM = B49.stem_job


def hall_job(a):
    """Laeuft im Arbeitsprozess (Windows startet neu): Tabellen von klang_r49 zuerst auf die Fassung stellen."""
    K51.anwenden(a[0])
    return _ORIG_HALL(a)


def main():
    v = sys.argv[sys.argv.index("--var") + 1]
    p = K51.anwenden(v)
    if "--rel" not in sys.argv:
        sys.argv += ["--rel", str(p["rel"])]
    B49.hall_job = hall_job
    B49.main()
    aus = Path(sys.argv[sys.argv.index("--aus") + 1])
    ziel = aus / "r51"
    ziel.mkdir(exist_ok=True)
    tmp = Path(sys.argv[sys.argv.index("--tmp") + 1])
    for f in aus.glob("*-r49-%s.*" % v):
        shutil.copy2(f, ziel / f.name.replace("-r49-", "-r51-"))
    for f in tmp.glob("*49-%s.json" % v):
        shutil.copy2(f, ziel / f.name.replace("49-", "51-"))
    print("FERTIG r51", v, flush=True)


if __name__ == "__main__":
    main()
