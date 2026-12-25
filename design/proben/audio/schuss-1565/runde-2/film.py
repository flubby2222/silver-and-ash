#!/usr/bin/env python3
"""Film und messwerte.md zur Hoerprobe #1565, Runde 2 (Gewehr).

    dotnet build -m:2                                          (Debug, einmal)
    python design/proben/audio/schuss-1565/runde-2/bauen.py    (Klaenge)
    python design/proben/audio/schuss-1565/runde-2/film.py     (Spielbilder, Film, Messwerte)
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
GEWEHR = [(R1 / "gewehr-a.wav", "Runde 1, Fassung A", "zum Vergleich: Knall mit vier Echos", h.GRAU, "R1 A"),
          (HERE / "gewehr-a2.wav", "A2: trocken", "derselbe Knall, kurzer dichter Ausklang, kein Echo", h.BLAU, "A2"),
          (HERE / "gewehr-a3.wav", "A3: Raumhall", "derselbe Knall, weicher langer Hall, kein Echo", h.ROT, "A3")]
AUFBAU = """## Ursache und Aufbau

Runde 1 A hatte vier Echos nach 95/190/315/455 ms, jedes aus drei Kopien des ganzen Knalls (0/11/27 ms), das erste nur 3 bis 6 dB leiser als
der Knall selbst. `tools/audio/klanganalyse.py --nachschlaege` zählt Wiederanstiege um mindestens 5 dB nach der lautesten Stelle:
Runde 1 A 8, A2 0, A3 0. Druckwelle (fallender Sinus) und Körper starten mit dem Knall und bilden keinen zweiten Einsatz.

A2 und A3 (`bauen.py`): der trockene Knall aus Runde 1 Abtastwert für Abtastwert (gleicher Zufall), danach ein dichtes Rauschen, dessen
Tiefpass zufährt. A2 kurz (0,48 s), A3 lang und weich (0,90 s, über der vorläufigen Grenze von 0,6 s für Schüsse).

Donnerbüchse A ist abgenommen und unverändert.

Schwächen: A2 hat nach 0,25 s kaum noch Pegel und kann klein wirken; A3 liegt beim Schuss alle 1,4 s zur Hälfte im eigenen Hall.
Vorhersage (kein Hörurteil): A2 - der Mensch hat "wie mehrere" beanstandet, und A2 lässt am wenigsten nach dem Knall übrig.
"""


def schnitt(f, szene, klang, titel, unter, farbe, name):
    erster = h.ticks(TMP, szene, "ShotFired")[0]
    # klang None: die Szene spielt ihren eigenen Ton (Pistole) - nicht noch einmal darauflegen, sonst klingt er doppelt.
    f.szene(TMP, szene, titel, unter, farbe, name=name, auf_ticks=[(erster, klang)] if klang else None, von=erster - 8, bis=erster + 58)


def main():
    h.aufnehmen(["hf-pistole", "hf-gewehr-paar", "hf-donner"], TMP)
    schuesse = h.ticks(TMP, "hf-gewehr-paar", "ShotFired")
    assert len(schuesse) == 3, schuesse
    donner = h.lese(R1 / "donner-a.wav")
    f = h.Film(HERE / "hoerprobe-gewehr-r2.mp4", TMP / "arbeit-gewehr2")
    f.tafel(3.5, [("Hörprobe #1565, Runde 2  –  bitte mit Ton", 40, h.WEISS),
                  ("Gewehr: ein einziger Knall", 28, h.GRAU),
                  ("je Fassung: ein Schuss, zwei im Schussabstand, dann der Vergleich", 26, h.GRAU)])
    for pfad, titel, unter, farbe, name in GEWEHR:
        x = h.lese(pfad)
        f.szene(TMP, "hf-gewehr-paar", "GEWEHR  –  " + titel, unter, farbe, name=name, auf_ticks=[(t, x) for t in schuesse])
        schnitt(f, "hf-pistole", None, "Vergleich: PISTOLE", "dann Gewehr, dann Donnerbüchse", h.GRAU, f"{name} Vergleich Pistole")
        schnitt(f, "hf-gewehr-paar", x, "Vergleich: GEWEHR " + name, "jetzt das Gewehr", farbe, f"{name} Vergleich Gewehr")
        schnitt(f, "hf-donner", donner, "Vergleich: DONNERBÜCHSE A", "abgenommen", h.GRAU, f"{name} Vergleich Donner")
    f.lampen.clear()
    f.schreiben()
    erg = f.gleichlauf(ausschnitt=(380, 200, 360, 300))
    tabelle = h.gleichlauf_tabelle(erg)
    print(tabelle)
    marken = "\n".join(["| von s | bis s | was |", "|---|---|---|"] + [f"| {a:.1f} | {b:.1f} | {n} |" for n, a, b in f.marken])
    dateien = [p for p, *_ in GEWEHR] + [R1 / "donner-a.wav", REPO / "assets" / "audio" / "p1-schuss-1.wav"]
    nach = "\n".join(["| Datei | Wiederanstiege nach dem Knall |", "|---|---|"]
                     + [f"| `{p.name}` | {len(ka.nachschlaege(ka.lese(p)))} |" for p, *_ in GEWEHR])
    text = ("# Messwerte #1565, Runde 2 (ungehört, alles gemessen)\n\n" + h.messwerte(HERE, dateien) + "\n\n" + nach + "\n\n" + AUFBAU
            + f"\n## Film `hoerprobe-gewehr-r2.mp4`\n\nSpitze der Tonspur {f.spitze_db:.1f} dBFS.\n\n{marken}\n\n"
            + "## Gleichlauf (im fertigen mp4 gemessen)\n\n" + tabelle + "\n")
    (HERE / "messwerte.md").write_text(text, encoding="utf-8", newline="\n")
    shutil.rmtree(TMP / "arbeit-gewehr2")


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main()
