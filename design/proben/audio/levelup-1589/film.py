#!/usr/bin/env python3
"""Film und messwerte.md zur Hoerprobe #1589.

    dotnet build -m:2                                    (Debug, einmal)
    python design/proben/audio/levelup-1589/bauen.py     (Klaenge)
    python design/proben/audio/levelup-1589/film.py      (Spielbilder, Film, Messwerte)
"""
import math
import shutil
import sys
from pathlib import Path

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
REPO = HERE.parents[3]
sys.path.insert(0, str(REPO / "tools" / "audio" / "hoerfilm"))
import hoerfilm as h  # noqa: E402

TMP = REPO / "tmp" / "hoerfilm"
AUFBAU = """## Aufbau (Synthese, `bauen.py`, fester Seed)

- Fassung A: ein Schlag einer kleinen Kirchenglocke, Grundton G5 (784 Hz) mit Unterton, Mollterz und Quinte, jeder Teilton doppelt (Schwebung), kurzer Schlag, Steinhall; 1,8 s.
- Fassung B: silberne Glocke, C6 (1047 Hz), fast nur Oktaven, ohne Mollterz, 1,25 s.
- Beide im lautesten 100-ms-Fenster auf -16 dBFS (heute -18,5).

Schwächen: Beide sind länger als der heutige Klang (0,96 s); beim Einbau wartet der Skillpunkt-Ton entsprechend länger
(`SoundBoard.LevelUpSoundSeconds` und damit `FollowUpDelaySeconds`), bei A 1,8 s. A kann mit ihrer Mollterz ernster wirken als ein Lob.

Vorhersage (kein Hörurteil): Fassung B - "heller Glockenschlag" spricht für die hellere, und sie hält den Skillpunkt-Ton weniger lang auf.
"""
ALT, PUNKT = "levelaufstieg.wav", "skillpunkt-erhalten.wav"
NEU = {f: h.lese(HERE / f"glocke-{f}.wav") for f in ("a", "b")}
WIE = {"a": ("Fassung A: kleine Kirchenglocke", "ein Schlag, warm, klingt lange aus", h.BLAU),
       "b": ("Fassung B: silberne Glocke", "ein Schlag, heller und kürzer", h.ROT)}


def main():
    h.aufnehmen(["hf-level"], TMP)
    f = h.Film(HERE / "hoerprobe-levelaufstieg.mp4", TMP / "arbeit-level")
    f.tafel(3.0, [("Hörprobe #1589  –  bitte mit Ton", 40, h.WEISS),
                  ("Levelaufstieg als ein heller Glockenschlag", 28, h.GRAU),
                  ("der Ton für den Skillpunkt bleibt und folgt danach", 28, h.GRAU)])
    assert len(h.ticks(TMP, "hf-level", "LevelUp")) == 1
    f.szene(TMP, "hf-level", "Heute im Spiel", "zum Vergleich: ein Lauf heller Töne", h.GRAU, name="heute")
    alt_sek = len(h.asset(ALT)) / h.SR
    for fassung in ("a", "b"):
        titel, unter, farbe = WIE[fassung]
        # Beim Einbau wartet der Skillpunkt-Ton die Laenge des neuen Klangs ab (SoundBoard.LevelUpSoundSeconds).
        spaeter = math.ceil(len(NEU[fassung]) / h.SR * 60) - math.ceil(alt_sek * 60)
        f.szene(TMP, "hf-level", titel, unter, farbe, name=fassung, ersetzt={ALT: NEU[fassung]}, spaeter={PUNKT: spaeter})
    f.schreiben()
    erg = f.gleichlauf()
    print(h.gleichlauf_tabelle(erg))
    marken = "\n".join(["| von s | bis s | was |", "|---|---|---|"] + [f"| {a:.1f} | {b:.1f} | {n} |" for n, a, b in f.marken])
    dateien = [HERE / "glocke-a.wav", HERE / "glocke-b.wav", REPO / "assets" / "audio" / ALT]
    text = ("# Messwerte #1589 (ungehört, alles gemessen)\n\n" + h.messwerte(HERE, dateien) + "\n" + AUFBAU
            + f"\n## Film `hoerprobe-levelaufstieg.mp4`\n\nSpitze der Tonspur {f.spitze_db:.1f} dBFS.\n\n{marken}\n\n"
            + "## Gleichlauf (im fertigen mp4 gemessen)\n\n" + h.gleichlauf_tabelle(erg) + "\n")
    (HERE / "messwerte.md").write_text(text, encoding="utf-8", newline="\n")
    shutil.rmtree(TMP / "arbeit-level")


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main()
