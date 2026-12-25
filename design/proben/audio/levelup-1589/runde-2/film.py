#!/usr/bin/env python3
"""Film und messwerte.md zur Hoerprobe #1589, Runde 2: jede Glocke erst allein auf ruhigem Bild, dann beim Aufstieg.

    dotnet build -m:2                                            (Debug, einmal)
    python design/proben/audio/levelup-1589/runde-2/bauen.py     (Klaenge)
    python design/proben/audio/levelup-1589/runde-2/film.py      (Spielbilder, Film, Messwerte)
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
ALT = "levelaufstieg.wav"
GLOCKEN = [("a-kirchturm", "A: Kirchturmglocke", "gross und tief, langer Nachklang mit Hall", h.BLAU),
           ("b-hand", "B: Handglocke", "Messing, hell und nah, kurz", h.ROT),
           ("c-totengloeckchen", "C: Totenglöckchen", "klein und dünn, mit Schwebung im Gewölbe", h.WEISS)]
AUFBAU = """## Warum Runde 1 nicht nach Glocke klang (gemessen)

- Nur 9 (A) und 6 (B) Teiltöne; eine gegossene Glocke hat viele, unharmonisch verteilte. B lag fast genau auf 0,5/1/2/3 und damit auf einer
  Orgel- oder Synthesizer-Reihe.
- Kein metallischer Anschlag: in den ersten 30 ms nur -24 dB (A) Energie über 4 kHz, das Klirren des Klöppels fehlte.
- Zu früh zu Ende: B war nach 1 s um 37 dB abgefallen, der Unterton war leise und kurz (bei einer Glocke klingt er am längsten).
- Nicht die Ursache: Die Klänge liefen durch keine PS1-Kette (kein ADPCM, kein 22-kHz-Umweg), und das Spiel filtert nicht.

## Aufbau Runde 2 (`bauen.py`, fester Seed)

Jede Glocke: 12 bis 14 Teiltöne in Glocken-Verhältnissen (Unterton 0,5, Prime 1, Mollterz 1,19, Quinte 1,5, Oberoktave 2, darüber
2,5 bis 11), jeder als Paar mit 0,7 bis 15 Hz Abstand (Schwebung), dazu 18 bis 28 kurze hohe Teiltöne und ein Klick als Anschlag des
Klöppels, hohe Töne klingen schnell ab, tiefe lang, Steinhall.

Skillpunkt-Ton: In Film und Vorschlag kommt er wie heute 0,97 s nach dem Aufstieg und legt sich über den Ausklang. Beim Einbau
muss dafür die Wartezeit von der Länge der Datei gelöst werden (`SoundBoard.FollowUpDelaySeconds` in `Core`, ein Test erzwingt heute
das Nicht-Überlappen).

Schwächen: A ist mit 4,6 s lang und mit Unterton 262 Hz die dunkelste, "hell" nur im Anschlag. Beim Aufstieg liegen Klingentreffer und
Todeslaut des Ghuls im selben Augenblick über dem Anschlag. Fassung C ist aus derselben Teiltonreihe wie A, nur höher, kürzer und stärker
schwebend.

Vorhersage (kein Hörurteil): Fassung A - sie hat den vollsten Aufbau und den längsten Ausklang, an dem man eine Glocke erkennt.
"""


def main():
    h.aufnehmen(["hf-level"], TMP)
    assert len(h.ticks(TMP, "hf-level", "LevelUp")) == 1
    f = h.Film(HERE / "hoerprobe-levelaufstieg-r2.mp4", TMP / "arbeit-level2")
    f.tafel(3.5, [("Hörprobe #1589, Runde 2  –  bitte mit Ton", 40, h.WEISS),
                  ("zuerst der heutige Klang, dann drei Glocken", 28, h.GRAU),
                  ("jede erst allein, dann im Spiel beim Aufstieg", 28, h.GRAU)])
    f.szene(TMP, "hf-level", "Heute im Spiel", "zum Vergleich", h.GRAU, name="heute", bis=200)
    for datei, titel, unter, farbe in GLOCKEN:
        x = h.lese(HERE / f"glocke-{datei}.wav")
        a = f.standbild(TMP, "hf-level", 20, len(x) / h.SR + 0.7, titel + "  (allein)", unter, farbe, name=f"{datei} allein")
        f.neu(f"{datei} allein", a + 24, x)
        f.szene(TMP, "hf-level", titel + "  (im Spiel)", unter, farbe, name=f"{datei} im Spiel", ersetzt={ALT: x})
    f.lampen.clear()                     # jede Szene ist oben beschriftet; die Lampe wuerde nur ablenken
    f.schreiben()
    erg = f.gleichlauf()
    print(h.gleichlauf_tabelle(erg))
    marken = "\n".join(["| von s | bis s | was |", "|---|---|---|"] + [f"| {a:.1f} | {b:.1f} | {n} |" for n, a, b in f.marken])
    dateien = [HERE / f"glocke-{d}.wav" for d, *_ in GLOCKEN]
    vergleich = dateien + [HERE.parent / "glocke-a.wav", HERE.parent / "glocke-b.wav", REPO / "assets" / "audio" / ALT]
    text = ("# Messwerte #1589, Runde 2 (ungehört, alles gemessen)\n\n" + h.messwerte(HERE, dateien + [vergleich[-1]])
            + "\n\n## Aufbau im Vergleich zu Runde 1 (`tools/audio/klanganalyse.py`)\n\n"
            + ka.tabelle([ka.messe(d) for d in vergleich]) + "\n\n" + AUFBAU
            + f"\n## Film `hoerprobe-levelaufstieg-r2.mp4`\n\nSpitze der Tonspur {f.spitze_db:.1f} dBFS.\n\n{marken}\n\n"
            + "## Gleichlauf (im fertigen mp4 gemessen)\n\n" + h.gleichlauf_tabelle(erg) + "\n")
    (HERE / "messwerte.md").write_text(text, encoding="utf-8", newline="\n")
    shutil.rmtree(TMP / "arbeit-level2")


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main()
