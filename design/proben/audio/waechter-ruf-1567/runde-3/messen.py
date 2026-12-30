"""Messwerte der Runde 3 (#1567, Ende von Chor C): schreibt messwerte.md und spektrogramme.png.

    python -B messen.py
"""
import importlib.util
import math
import subprocess
from pathlib import Path

HIER = Path(__file__).resolve().parent
_spec = importlib.util.spec_from_file_location("ruf_messen1", HIER.parent / "messen.py")
m1 = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(m1)
ASSETS, SR, NORMAL_DB = m1.ASSETS, m1.SR, m1.NORMAL_DB
dekodiere, db, rms, band, fenster = m1.dekodiere, m1.db, m1.rms, m1.band, m1.fenster

ALT = HIER.parent / "runde-2" / "r2-c-ruf.wav"
NEU = [HIER / "r3-c1-ruf.wav", HIER / "r3-c2-ruf.wav"]
GHUL = ASSETS / "p1-ghul-ankuendigung.wav"
STILL = -55.0                  # dBFS in der Datei: rund 40 dB unter dem Pegel kurz vor 2,0 s
ANGRIFF = 3.0                  # s nach Rufbeginn: fruehester Angriff der Ghule (1 s nach dem Auftauchen)


def still_ab(x):
    """Ab hier bleibt jedes 50-ms-Fenster unter STILL."""
    w = fenster(x, 0.05)
    i = len(w)
    while i and w[i - 1] < STILL:
        i -= 1
    return i * 0.05


def mittel(x, ab, bis):
    return db(rms(x[int(ab * SR):int(bis * SR)]))


def main():
    alt = dekodiere(ALT)
    z = ["# Messwerte #1567, Runde 3: Chor C mit neuem Ende", "",
         "Urteil zu Vorlage 58: \"C passt, endet mir aber zu abrupt.\" Gemessen an den Dateien; gehoert worden ist nichts.",
         "Neu bauen: `python -B bauen.py`, `python -B messen.py`; Filme: `../film.py ... r3`.", "",
         "| Fassung | Ende |", "|---|---|",
         "| C (alt) | bricht bei 2,0 s in 50 ms ab, Ausatmen |",
         "| C1 | Ruck um 8 dB, dann lassen die Kehlen einzeln los (a-o-u, Ton sinkt), Stille rund 1 s nach dem Auftauchen |",
         "| C2 | wie C1, laenger gehalten, laengerer Raum, ab 2,35 s dumpf, Stille rund 1,4 s nach dem Auftauchen |", "",
         "## Bis 2,0 s unveraendert", "",
         "Die Kehlen, ihr Zufall und alle Pegelfaktoren sind die aus Runde 2; `bauen.py` baut r2-c-ruf.wav zuerst Byte",
         "fuer Byte nach. Vergleich der 16-Bit-Proben gegen r2-c-ruf.wav:", "",
         "| Datei | Proben vor 2,0 s | davon abweichend | erste Abweichung bei s |", "|---|---|---|---|"]
    ganz = lambda p: subprocess.run(["ffmpeg", "-v", "error", "-i", str(p), "-f", "s16le", "-ac", "1", "-"],
                                    check=True, capture_output=True).stdout
    a = memoryview(ganz(ALT)).cast("h")
    for pfad in NEU:
        b = memoryview(ganz(pfad)).cast("h")
        n = 2 * SR
        anders = sum(1 for i in range(n) if a[i] != b[i])
        erste = next(i for i in range(min(len(a), len(b))) if a[i] != b[i])
        z.append(f"| {pfad.stem} | {n} | {anders} | {erste / SR:.4f} |")
    z += ["", "## Je Datei", "",
          "Spiel = lauteste 400 ms plus RestVolume 0,631 x MasterVolume 0,7, am Ohr. Still = ab hier bleibt jedes",
          f"50-ms-Fenster unter {STILL:.0f} dBFS (rund 40 dB unter dem Pegel kurz vor 2,0 s).", "",
          "| Datei | Laenge s | Spitze dBFS | LUFS Datei | LUFS Spiel | still ab s | nach dem Auftauchen s | letzte 50 ms Spitze dBFS | Einsaetze bei s |",
          "|---|---|---|---|---|---|---|---|---|"]
    for pfad in [ALT] + NEU:
        x = dekodiere(pfad)
        lufs = m1.momentan(pfad)[0]
        s = still_ab(x)
        z.append(f"| {pfad.stem} | {len(x) / SR:.2f} | {db(max(map(abs, x))):.1f} | {lufs:.1f} | {lufs + NORMAL_DB:.1f} | "
                 f"{s:.2f} | {s - 2.0:.2f} | {db(max(map(abs, x[-SR // 20:]))):.0f} | "
                 f"{', '.join(str(v) for v in m1.einsaetze(x)) or '-'} |")
    z += ["", "## Ist das Auftauchen bei 2,0 s noch zu erkennen?", "",
          "Pegel 1,85 bis 2,0 s gegen 2,1 bis 2,25 s (dB). Dazu setzt bei 2,0 s das gemeinsame Ausatmen ein.", "",
          "| Datei | ganzes Band | ueber 800 Hz |", "|---|---|---|"]
    for pfad in [ALT] + NEU:
        x, h = dekodiere(pfad), band(pfad, 800, None)
        z.append(f"| {pfad.stem} | {mittel(x, 2.1, 2.25) - mittel(x, 1.85, 2.0):+.1f} | "
                 f"{mittel(h, 2.1, 2.25) - mittel(h, 1.85, 2.0):+.1f} |")
    z += ["", "## Verlauf (Effektivwert je 0,1 s, dBFS in der Datei)", "",
          "| Datei | " + " | ".join(f"{i / 10:.1f}" for i in range(17, 37)) + " |", "|---" * 21 + "|"]
    for pfad in [ALT] + NEU:
        w = (fenster(dekodiere(pfad), 0.1) + [None] * 40)[17:37]
        z.append(f"| {pfad.stem} | " + " | ".join("-" if v is None or v < -100 else f"{v:.0f}" for v in w) + " |")
    z += ["", "Glaette des Ausklangs: groesster Wiederanstieg zwischen zwei 50-ms-Fenstern ab 2,1 s, solange der Pegel ueber",
          f"{STILL:.0f} dBFS liegt: " + ", ".join(
              f"{p.stem[3:5].upper()} {max([0.0] + [b - a_ for a_, b in zip(w, w[1:]) if b > STILL]):.1f} dB"
              for p, w in ((p, fenster(dekodiere(p), 0.05)[42:]) for p in NEU)) + ".", "",
          "## Verdeckt der Ausklang den ersten Angriff der Ghule?", "",
          "Ankuendigung `p1-ghul-ankuendigung` frueheste 3,0 s nach Rufbeginn, gleiches Ohr und gleicher Abstand, Band",
          "300 bis 3000 Hz je 0,1 s. Zahl = Ghul minus Ausklang in dB (positiv: der Ghul ist lauter). Im Spiel stehen die",
          "Ghule meist naeher als der Waechter, dann ist der Abstand groesser.", "",
          "| Datei | 3,0 | 3,1 | 3,2 | 3,3 | 3,4 | 3,5 |", "|---|---|---|---|---|---|---|"]
    ghul = fenster(band(GHUL, 300, 3000), 0.1)
    for pfad in NEU:
        w = fenster(band(pfad, 300, 3000), 0.1) + [-120.0] * 40
        werte = [ghul[i] - w[int(ANGRIFF * 10) + i] for i in range(6)]
        z.append(f"| {pfad.stem} | " + " | ".join("still" if v > 40 else f"{v:+.0f}" for v in werte) + " |")
    z += ["", "## Abbruch durch Betaeubung", "",
          "Das Spiel blendet linear aus (SoundFades). Vorschlag fuer den Einbau: **0,25 s** statt 0,12 s.", "",
          "| Ausblenden | -6 dB nach ms | -20 dB nach ms | Vergleich |", "|---|---|---|---|",
          "| 0,12 s | 60 | 108 | so kurz wie der alte Abbruch, den er zu abrupt fand |",
          "| 0,25 s | 125 | 225 | endet innerhalb der 0,37 s, in denen der Waechter die Arme sinken laesst |", "",
          "## Schwaechen", "",
          "- Ob das Ende jetzt weich genug ist, kann nur der Mensch hoeren.",
          "- C2 ist in den ersten 0,1 s eines fruehesten Ghul-Angriffs etwa so laut wie dessen leiser Beginn.",
          "- Der Ruck bei 2,0 s ist viel kleiner als der alte Abbruch: Das Auftauchen ist weniger scharf markiert.", ""]
    teile = "".join(f"[{i}]apad=whole_dur=4,showspectrumpic=s=400x270:legend=1:stop=4000:fscale=lin:drange=90[p{i}];"
                    for i in range(3))
    ein = [w for p in [ALT] + NEU for w in ("-i", str(p))]
    subprocess.run(["ffmpeg", "-y", "-v", "error", *ein, "-filter_complex", teile + "[p0][p1][p2]hstack=inputs=3",
                    "-frames:v", "1", "-update", "1", str(HIER / "spektrogramme.png")], check=True)
    z += ["## Spektrogramme (C alt, C1, C2; bis 4 kHz, je 4 s)", "", "![C alt, C1, C2](spektrogramme.png)"]
    (HIER / "messwerte.md").write_text("\n".join(z) + "\n", encoding="utf-8", newline="\n")
    print("\n".join(z[8:]))


if __name__ == "__main__":
    main()
