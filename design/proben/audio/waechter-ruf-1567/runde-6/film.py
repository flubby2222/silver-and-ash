"""Hoerprobenfilm der Runde 6 (#1567): M, N, P nacheinander, je erst der Ruf allein, dann im Kampf.

    python -B film.py <Ordner mit den csv> <Ordner mit ruf-fertig-*.mp4 und ruf-kampf-*.mp4> <ziel.mp4>

Wie ../runde-5/film.py (dort steht, woher Bilder und Ton kommen); nur die Fassungen sind andere.
"""
import importlib.util
from pathlib import Path

HIER = Path(__file__).resolve().parent
_spec = importlib.util.spec_from_file_location("ruf_film5", HIER.parent / "runde-5" / "film.py")
film = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(film)

film.FASSUNGEN = (("M", "letzte Runde", HIER.parent / "runde-5" / "r5-m-ruf.wav"),
                  ("N", "wie durch Stein", HIER / "r6-n-ruf.wav"),
                  ("P", "Chor singt dunkler", HIER / "r6-p-ruf.wav"))

if __name__ == "__main__":
    film.main()
