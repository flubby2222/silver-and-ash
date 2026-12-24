#!/usr/bin/env python3
"""Film und messwerte.md zur Hoerprobe #1587.

    dotnet build -m:2                                    (Debug, einmal)
    python design/proben/audio/silber-1587/bauen.py      (Klaenge)
    python design/proben/audio/silber-1587/film.py       (Spielbilder, Film, Messwerte)
"""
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

- Fassung A: ein Pling auf E6 (1319 Hz) mit Schwebung, Oktave und zwei Metall-Teiltönen, dazu 2 ms Anschlag; drei Dateien mit 0 / +0,6 / -0,5 Halbtönen.
- Fassung B: zwei Anschläge im Abstand von 42 ms (H6, dann E7) mit den unharmonischen Verhältnissen einer Metallscheibe; drei Dateien mit 0 / +1 / -0,8 Halbtönen.
- Beide Fassungen im lautesten 100-ms-Fenster auf -19 dBFS (heute -22,2), Spitze unter -7 dBFS.

Schwächen: Heute gibt es nur eine Datei, beide Fassungen brauchen beim Einbau drei Einträge in `SoundPack` (wechseln sich ab). B hat deutlich mehr
über 3 kHz (-8 dB gegen -19 dB bei A) und kann bei vielen Münzen spitz wirken. Bei 50 ms Abstand klingt kein Pling aus, bevor das nächste kommt.
Gleichlauf-Werte bis +7 ms stammen aus sich überlappenden gleichen Klängen (Messfenster), unter einem halben Bild.

Vorhersage (kein Hörurteil): Fassung A - ein klarer Ton ist das Gewünschte ("mehr Pling"), und er bleibt bei vielen Münzen der weichere.
"""
ALT = "p1-aufheben-silber.wav"
NEU = {f: [h.lese(HERE / f"silber-{f}-{i}.wav") for i in (1, 2, 3)] for f in ("a", "b")}
WIE = {"a": ("Fassung A: ein klares Pling", "drei leicht verschiedene Tonhöhen im Wechsel", h.BLAU),
       "b": ("Fassung B: Münze klirrt auf Münze", "zwei rasche Anschläge, der zweite klingt hell", h.ROT)}


def main():
    h.aufnehmen(["hf-silber"], TMP)
    f = h.Film(HERE / "hoerprobe-silber.mp4", TMP / "arbeit-silber")
    f.tafel(3.0, [("Hörprobe #1587  –  bitte mit Ton", 40, h.WEISS),
                  ("Silber einsammeln mit mehr Pling", 28, h.GRAU),
                  ("erst einzelne Münzen, dann viele kurz hintereinander", 28, h.GRAU)])
    eingesammelt = h.ticks(TMP, "hf-silber", "SilverTaken")
    assert len(eingesammelt) >= 14, eingesammelt
    f.szene(TMP, "hf-silber", "Heute im Spiel", "zum Vergleich", h.GRAU, name="heute")
    for fassung in ("a", "b"):
        titel, unter, farbe = WIE[fassung]
        f.szene(TMP, "hf-silber", titel, unter, farbe, name=fassung, ersetzt={ALT: NEU[fassung]})
    f.schreiben()
    erg = f.gleichlauf()
    print(h.gleichlauf_tabelle(erg))
    marken = "\n".join(["| von s | bis s | was |", "|---|---|---|"] + [f"| {a:.1f} | {b:.1f} | {n} |" for n, a, b in f.marken])
    dateien = sorted(HERE.glob("silber-*.wav")) + [REPO / "assets" / "audio" / ALT]
    abstaende = [b - a for a, b in zip(eingesammelt, eingesammelt[1:])]
    viele = muenzregen({"heute": [h.asset(ALT)], "A": NEU["a"], "B": NEU["b"]}, eingesammelt)
    text = ("# Messwerte #1587 (ungehört, alles gemessen)\n\n" + h.messwerte(HERE, dateien) + "\n" + AUFBAU
            + f"\n## Viele Münzen\n\n{len(eingesammelt)} Münzen in der Szene, kürzester Abstand {min(abstaende)} Ticks "
            + f"({min(abstaende) / 60 * 1000:.0f} ms). Die Münzfolge allein, wie das Spiel sie spielt (eine Stimme je Datei, x 0,7):\n\n" + viele
            + f"\n\n## Film `hoerprobe-silber.mp4`\n\nSpitze der Tonspur {f.spitze_db:.1f} dBFS.\n\n{marken}\n\n"
            + "## Gleichlauf (im fertigen mp4 gemessen)\n\n" + h.gleichlauf_tabelle(erg) + "\n")
    (HERE / "messwerte.md").write_text(text, encoding="utf-8", newline="\n")
    shutil.rmtree(TMP / "arbeit-silber")


def muenzregen(fassungen, ticks):
    """Spitze, lautestes 100-ms-Fenster und Anteil ueber 3 kHz der ganzen Muenzfolge je Fassung."""
    z = ["| Fassung | Spitze dBFS | lautestes 100 ms | >3 kHz (dB gegen gesamt) |", "|---|---|---|---|"]
    for name, dateien in fassungen.items():
        spur = [0.0] * ((ticks[-1] - ticks[0]) * h.SPT + h.SR)
        ende = {}
        for i, t in enumerate(ticks):
            k = i % len(dateien)
            ab = (t - ticks[0]) * h.SPT
            if k in ende:                      # dieselbe Datei startet neu: der alte Klang bricht ab
                for j in range(ab, ende[k]):
                    spur[j] -= h.MASTER * dateien[k][j - ende[k] + len(dateien[k])]
            for j, v in enumerate(dateien[k]):
                spur[ab + j] += h.MASTER * v
            ende[k] = ab + len(dateien[k])
        pfad = TMP / f"regen-{name}.wav"
        k_ = h.wave.open(str(pfad), "wb")
        k_.setparams((1, 2, h.SR, 0, "NONE", ""))
        k_.writeframes(h.array("h", (round(max(-1.0, min(1.0, v)) * 32767) for v in spur)).tobytes())
        k_.close()
        spitze, _, l100 = h.pegel(spur)
        z.append(f"| {name} | {spitze:.1f} | {l100:.1f} | {h.baender(pfad)[2]:+.1f} |")
        pfad.unlink()
    return "\n".join(z)


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main()
