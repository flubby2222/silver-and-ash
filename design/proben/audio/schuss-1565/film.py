#!/usr/bin/env python3
"""Film und messwerte.md zur Hoerprobe #1565.

    dotnet build -m:2                                    (Debug, einmal)
    python design/proben/audio/schuss-1565/bauen.py      (Klaenge)
    python design/proben/audio/schuss-1565/film.py       (Spielbilder, Film, Messwerte)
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
AUFBAU = """## Aufbau (alles Synthese aus Rauschen und Sinus, `bauen.py`, fester Seed)

- `gewehr-a`: Peitschknall (Rauschen über 1,4 kHz, 7 ms), Schnitt um 2,3 kHz, fallender Sinus 210→58 Hz; vier Echos nach 95/190/315/455 ms, jedes dumpfer.
- `gewehr-b`: harter Anschlag, Sinus 260→66 Hz, fünf unharmonische Eisenrohr-Moden (236–2710 Hz), Geschossflug (Rauschband 3400→600 Hz).
- `donner-a`: tiefes Rauschen unter 330 Hz, Sinus 130→41 Hz, gesättigt; 46 Schrotkörner 55–385 ms als Ausklang.
- `donner-b`: Feuerstoß (Tiefpass fährt 7000→300 Hz), Sinus 170→72 Hz, Trichter-Moden 188–1419 Hz, stark gesättigt, trocken.

Gewählt für gleiche Lautheit: alle vier -10 dBFS im lautesten 100-ms-Fenster, die Pistole liegt bei -12,5 (schwere Waffen 2,5 dB lauter).

Schwächen: `gewehr-a` (0,90 s), `donner-a` (0,80 s) und `gewehr-b` (0,68 s) überschreiten die vorläufige Grenze der Audio Bible für Schüsse (0,6 s);
`gewehr-b` und `donner-b` liegen in der Verteilung der Bänder nah beieinander. Nachladen klingt weiter wie das der Pistole.

Vorhersage (kein Hörurteil): `gewehr-b` und `donner-a`. `gewehr-b` hat Metall und Geschossflug (Audio Bible: hart, kurz, metallisch; Flug-Lage seit #203),
`donner-a` ist von Pistole und Gewehr am weitesten entfernt (tief, mit Schrot).
"""
NEU = {n: h.lese(HERE / f"{n}.wav") for n in ("gewehr-a", "gewehr-b", "donner-a", "donner-b")}
WIE = {
    "gewehr-a": ("GEWEHR  –  Fassung A", "Peitschknall, dann Echo von den Wänden", h.BLAU),
    "gewehr-b": ("GEWEHR  –  Fassung B", "schweres Eisenrohr, das Geschoss faucht davon", h.ROT),
    "donner-a": ("DONNERBÜCHSE  –  Fassung A", "tiefer Donnerschlag, Schrot prasselt nach", h.BLAU),
    "donner-b": ("DONNERBÜCHSE  –  Fassung B", "Feuerstoß, fauchend und trocken", h.ROT),
}


def main():
    h.aufnehmen(["hf-pistole", "hf-gewehr", "hf-donner"], TMP)
    f = h.Film(HERE / "hoerprobe-schuesse.mp4", TMP / "arbeit-schuss")
    f.tafel(3.0, [("Hörprobe #1565  –  bitte mit Ton", 40, h.WEISS),
                  ("Gewehr und Donnerbüchse sind heute stumm", 28, h.GRAU),
                  ("je Fassung A (blau) und B (rot)", 28, h.GRAU)])
    f.szene(TMP, "hf-pistole", "Zum Vergleich: PISTOLE", "so klingt sie heute im Spiel", h.GRAU, name="Pistole heute")
    for szene, namen in (("hf-gewehr", ("gewehr-a", "gewehr-b")), ("hf-donner", ("donner-a", "donner-b"))):
        schuesse = h.ticks(TMP, szene, "ShotFired")
        assert len(schuesse) == 3, (szene, schuesse)
        for n in namen:
            titel, unter, farbe = WIE[n]
            f.szene(TMP, szene, titel, unter, farbe, name=n, auf_ticks=[(t, NEU[n]) for t in schuesse])
    # Kurz nebeneinander: A gegen B ohne Pause, damit der Unterschied direkt vergleichbar ist.
    for szene, a, b, titel in (("hf-gewehr", "gewehr-a", "gewehr-b", "GEWEHR  –  A, dann B"),
                               ("hf-donner", "donner-a", "donner-b", "DONNERBÜCHSE  –  A, dann B")):
        erster = h.ticks(TMP, szene, "ShotFired")[0]
        for n, buchstabe in ((a, "A"), (b, "B")):
            f.szene(TMP, szene, titel, f"jetzt Fassung {buchstabe}", WIE[n][2], name=f"{n} direkt",
                    auf_ticks=[(erster, NEU[n])], von=erster - 12, bis=erster + 66)
    f.schreiben()
    # Muendungsfeuer: untere Bildmitte/rechts, dort wechselt das Bild beim Schuss am staerksten.
    # (Sichtprobe an Einzelbildern: das Feuer steht in genau dem Bild, in dem der Ton einsetzt.)
    erg = f.gleichlauf(ausschnitt=(380, 200, 360, 300))
    tabelle = h.gleichlauf_tabelle(erg)
    print(tabelle)
    marken = "\n".join(["| von s | bis s | was |", "|---|---|---|"] + [f"| {a:.1f} | {b:.1f} | {n} |" for n, a, b in f.marken])
    dateien = [HERE / f"{n}.wav" for n in NEU] + [REPO / "assets" / "audio" / "p1-schuss-1.wav"]
    text = ("# Messwerte #1565 (ungehört, alles gemessen)\n\n" + h.messwerte(HERE, dateien) + "\n" + AUFBAU
            + f"\n## Film `hoerprobe-schuesse.mp4`\n\nSpitze der Tonspur {f.spitze_db:.1f} dBFS.\n\n{marken}\n\n"
            + "## Gleichlauf (im fertigen mp4 gemessen)\n\n" + tabelle + "\n")
    (HERE / "messwerte.md").write_text(text, encoding="utf-8", newline="\n")
    shutil.rmtree(TMP / "arbeit-schuss")


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main()
