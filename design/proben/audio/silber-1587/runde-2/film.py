#!/usr/bin/env python3
"""Film und messwerte.md zur Hoerprobe #1587, Runde 2.

    dotnet build -m:2                                          (Debug, einmal)
    python design/proben/audio/silber-1587/runde-2/bauen.py    (Klaenge)
    python design/proben/audio/silber-1587/runde-2/film.py     (Spielbilder, Film, Messwerte)
"""
import shutil
import sys
from pathlib import Path

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
REPO = HERE.parents[4]
sys.path.insert(0, str(REPO / "tools" / "audio" / "hoerfilm"))
sys.path.insert(0, str(REPO / "tools" / "audio"))
import hoerfilm as h  # noqa: E402
import klanganalyse as ka  # noqa: E402

TMP = REPO / "tmp" / "hoerfilm"
R1 = HERE.parent
ALT = "p1-aufheben-silber.wav"
ABSTAND = 3     # Ticks = 50 ms
REIHE = 12
WIE = [("a", R1, "Runde 1, Fassung A", "ein klares Pling", h.GRAU), ("a2", HERE, "Runde 2, Fassung A2", "Pling mit mehr Masse, kürzer", h.BLAU),
       ("b", R1, "Runde 1, Fassung B", "Münze klirrt auf Münze", h.GRAU), ("b2", HERE, "Runde 2, Fassung B2", "Münze auf Münze, satter", h.ROT)]
AUFBAU = """## Ursache und Aufbau

Gemessen an Runde 1 (`tools/audio/klanganalyse.py`): A bestand aus 3 Tönen ab 1,3 kHz, darunter fast nichts (0,3–1 kHz -93 dB, erste 20 ms
300–1200 Hz -19 dB): kein Körper, ein hohl singender Einzelton mit 0,13 s Abfall. B hatte einen unharmonischen Ton bei 4,2 kHz, der so lang
klang wie der Grundton, und einen Unterton bei 1,3 kHz, der am längsten klang: blechern und hohl. Keine der beiden lief durch eine
PS1-Kette, und es gibt keinen Kammfilter und keinen Hall in den Dateien.

A2/B2 (`bauen.py`): derselbe Ton und derselbe Aufbau, dazu 11 ms Mitten (430–1580 Hz) und ein Stoß Rauschen bei 1,5 kHz als Masse im
Anschlag (erste 20 ms 300–1200 Hz: A2 -5, B2 -3 dB), dichter Körper aus 8 Teiltönen, Abfall 0,05 statt 0,13 s (B2: 0,055 statt 0,085 s).

Schwächen: Durch die Masse kann das Pling weniger klar wirken als in Runde 1; bei 50 ms Abstand füllen die Mitten die Reihe stärker.
Vorhersage (kein Hörurteil): A2 - "Silbermünze klein und massiv": A2 hat nur 6 Teiltöne, die unharmonischen darunter liegen 21 bis 27 dB
unter dem Grundton und klingen nach 0,03 s ab; B2 hat zwei Anschläge und 24 dB mehr Anteil über 3 kHz, das liegt näher an Blech.
Offen: Unter 1 kHz liegt A2 über die ganze Länge bei -21 dB; die Masse ist nur ein kurzer Schlag am Anfang.
"""


def dateien(kurz, ordner):
    return [ordner / f"silber-{kurz}-{i}.wav" for i in (1, 2, 3)]


def main():
    h.aufnehmen(["hf-silber"], TMP)
    eingesammelt = h.ticks(TMP, "hf-silber", "SilverTaken")
    assert len(eingesammelt) >= 14, eingesammelt
    f = h.Film(HERE / "hoerprobe-silber-r2.mp4", TMP / "arbeit-silber2")
    f.tafel(3.5, [("Hörprobe #1587, Runde 2  –  bitte mit Ton", 40, h.WEISS),
                  ("Silber: weniger hohl, weniger blechern", 28, h.GRAU),
                  ("je Fassung: eine Münze, eine Reihe im 50-ms-Abstand, dann im Spiel", 26, h.GRAU)])
    klaenge = {}
    for kurz, ordner, titel, unter, farbe in WIE:
        x = klaenge[kurz] = [h.lese(p) for p in dateien(kurz, ordner)]
        a = f.standbild(TMP, "hf-silber", 20, 2.2, titel + "  (allein)", unter + " - eine Münze, dann eine Reihe", farbe, name=f"{kurz} allein")
        f.neu(f"{kurz} eine", a + 12, x[0], stimme=f"{kurz}#0")
        for i in range(REIHE):
            f.neu(f"{kurz} Reihe {i}", a + 60 + i * ABSTAND, x[i % 3], stimme=f"{kurz}#{i % 3}")
        f.szene(TMP, "hf-silber", titel + "  (im Spiel)", unter, farbe, name=f"{kurz} im Spiel", ersetzt={ALT: x})
    f.lampen.clear()
    f.schreiben()
    erg = f.gleichlauf()
    tabelle = h.gleichlauf_tabelle(erg)
    print(tabelle)
    marken = "\n".join(["| von s | bis s | was |", "|---|---|---|"] + [f"| {a:.1f} | {b:.1f} | {n} |" for n, a, b in f.marken])
    alle = [p for kurz, ordner, *_ in WIE for p in dateien(kurz, ordner)]
    erste = [dateien(kurz, ordner)[0] for kurz, ordner, *_ in WIE] + [REPO / "assets" / "audio" / ALT]
    text = ("# Messwerte #1587, Runde 2 (ungehört, alles gemessen)\n\n" + h.messwerte(HERE, alle)
            + "\n\n## Klangfarbe (je erste Datei)\n\n" + ka.tabelle([ka.messe(d) for d in erste]) + "\n\n" + AUFBAU
            + f"\n## Film `hoerprobe-silber-r2.mp4`\n\nSpitze der Tonspur {f.spitze_db:.1f} dBFS.\n\n{marken}\n\n"
            + "## Gleichlauf (im fertigen mp4 gemessen)\n\n" + tabelle + "\n")
    (HERE / "messwerte.md").write_text(text, encoding="utf-8", newline="\n")
    shutil.rmtree(TMP / "arbeit-silber2")


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main()
