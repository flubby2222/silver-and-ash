"""Messwerte der Runde 2 (#1567, Chor): schreibt messwerte.md und spektrogramme.png.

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

NEU = [HIER / "r2-c-ruf.wav", HIER / "r2-d-ruf.wav"]
VERGLEICH = [HIER.parent / "a-1-ankuendigung.wav", HIER.parent / "b-1-ankuendigung.wav",
             ASSETS / "lichtring-ankuendigung.wav", ASSETS / "p1-ghul-ankuendigung.wav", ASSETS / "p1-schuss-1.wav"]
KAMPF = m1.KAMPF


def schwankung(x, ab, bis):
    """Unruhe des Pegels in Fenstern von 50 ms, nach Abzug des geraden Anstiegs (dB, mittlere Abweichung)."""
    werte = fenster(x[int(ab * SR):int(bis * SR)], 0.05)
    n = len(werte)
    mx, my = (n - 1) / 2, sum(werte) / n
    k = sum((i - mx) * (v - my) for i, v in enumerate(werte)) / sum((i - mx) ** 2 for i in range(n))
    return sum(abs(v - my - k * (i - mx)) for i, v in enumerate(werte)) / n


def main():
    z = ["# Messwerte #1567, Runde 2: der Ruf als tiefer Chor", "",
         "Gemessen an den Dateien und in Spielfaktoren; gehoert worden ist nichts, die Zahlen sagen nicht, ob es nach",
         "Maennern klingt oder gut ist. Neu bauen: `python -B bauen.py`, `python -B messen.py`; Filme: `../film.py`.", "",
         "| Klang | Aufbau |", "|---|---|",
         "| C | 12 Kehlen auf E2, H2, E3 (leere Quinte), Vokal u nach o nach a, schwillt an, bricht bei 2,0 s mit Ausatmen ab |",
         "| D | 11 Kehlen: e, g, h (Unter- und Oberoktave), kurze Luecke, bei 2,0 s \"HA\" auf e mit 13 Kehlen |", "",
         "## Schwaechen", "",
         "- Ob die Synthese-Kehlen nach Maennern klingen und nicht nach Orgel oder Flaeche, ist nicht messbar.",
         "- C ist wie der Chor-Riser vor Gorms Phase 2 ein anschwellender Chor; anders sind fester Ton, 2 s und Abbruch.",
         "- C markiert das Auftauchen nur durch das Abbrechen und ein leises Ausatmen.",
         "- D hat beim \"HA\" bewusst einen zweiten Einsatz (Audio Bible Regel 2 verlangt sonst einen).",
         "- In der ersten halben Sekunde liegen beide unter Schuss, Hieb und Ghul-Klaengen (2 bis 22 dB darunter).", "",
         "## Je Datei", "",
         "Spiel = lauteste 400 ms plus RestVolume 0,631 x MasterVolume 0,7, am Ohr. 0,2 s = lautestes 50-ms-Fenster der",
         "ersten 0,2 s gegen das lauteste der Datei. Ueber 200 Hz = Anteil am Gesamtpegel.", "",
         "| Datei | Laenge s | Spitze dBFS | LUFS Datei | LUFS Spiel | ueber 200 Hz dB | 0,2 s dB | letzte 50 ms dBFS | Einsaetze bei s |",
         "|---|---|---|---|---|---|---|---|---|"]
    for pfad in NEU + VERGLEICH:
        x = dekodiere(pfad)
        lufs = m1.momentan(pfad)[0]
        w = fenster(x, 0.05)
        hoch = db(rms(band(pfad, 200, None)) / rms(x))
        z.append(f"| {pfad.stem} | {len(x) / SR:.2f} | {db(max(map(abs, x))):.1f} | {lufs:.1f} | {lufs + NORMAL_DB:.1f} | "
                 f"{hoch:.1f} | {max(w[:4]) - max(w):.0f} | {db(rms(x[-SR // 20:])):.0f} | "
                 f"{', '.join(str(v) for v in m1.einsaetze(x)) or '-'} |")
    z += ["", "## Verlauf (Effektivwert je 0,2 s, dBFS in der Datei; der Ruf taucht bei 2,0 s auf)", "",
          "| Datei | " + " | ".join(f"{i * 0.2:.1f}" for i in range(12)) + " |", "|---" * 13 + "|"]
    for pfad in NEU:
        werte = (fenster(dekodiere(pfad), 0.2) + [None] * 12)[:12]
        z.append(f"| {pfad.stem} | " + " | ".join("-" if v is None else f"{v:.0f}" for v in werte) + " |")
    xc = dekodiere(NEU[0])
    z += ["", "Schwebung/Wummern (Audio Bible Regel 6): Abweichung der 50-ms-Pegel vom geraden Anstieg in C zwischen 0,9 und",
          f"1,7 s {schwankung(xc, 0.9, 1.7):.1f} dB (unter 300 Hz: {schwankung(band(NEU[0], None, 300), 0.9, 1.7):.1f} dB).",
          "", "## Verdeckung im Spielmix", "",
          "Band 300-3000 Hz, Fenster 100 ms, Spielfaktoren; Klang minus Stoerer in dB. Musik: Katakomben ueber das ganze",
          "Stueck (Median / 90 %). Kampf: lautestes Fenster des jeweiligen Klangs am Ohr.", ""]
    musik = [v + NORMAL_DB for v in fenster(band(ASSETS / "musik-katakomben.ogg", 300, 3000))]
    kampf = {n: max(fenster(band(ASSETS / f"{n}.wav", 300, 3000))) + NORMAL_DB for n in KAMPF}
    z += ["| Datei | Abstand | Abschnitt | Musik Median | Musik 90 % | " + " | ".join(KAMPF) + " |",
          "|---" * (5 + len(KAMPF)) + "|"]
    for pfad in NEU:
        werte = fenster(band(pfad, 300, 3000))
        for meter in (5, 12):
            for name, teil in (("0-0,5 s", werte[0:5]), ("0,5-1 s", werte[5:10]), ("1-2 s", werte[10:20]),
                               ("2,0-2,2 s", werte[20:22])):
                pegel = 10 * math.log10(sum(10 ** (v / 10) for v in teil) / len(teil)) + NORMAL_DB + m1.hoerweite(meter)
                z.append(f"| {pfad.stem} | {meter} m | {name} | {pegel - m1.quantil(musik, 0.5):+.0f} | "
                         f"{pegel - m1.quantil(musik, 0.9):+.0f} | " + " | ".join(f"{pegel - kampf[n]:+.0f}" for n in KAMPF) + " |")
    teile = "".join(f"[{i}]apad=whole_dur=2.6,showspectrumpic=s=480x270:legend=1:stop=4000:fscale=lin:drange=90[p{i}];"
                    for i in range(2))
    subprocess.run(["ffmpeg", "-y", "-v", "error", "-i", str(NEU[0]), "-i", str(NEU[1]), "-filter_complex",
                    teile + "[p0][p1]hstack", "-frames:v", "1", "-update", "1", str(HIER / "spektrogramme.png")], check=True)
    z += ["", "## Spektrogramme (links C, rechts D, bis 4 kHz)", "", "![C und D](spektrogramme.png)"]
    (HIER / "messwerte.md").write_text("\n".join(z) + "\n", encoding="utf-8", newline="\n")
    print("\n".join(z[10:]))


if __name__ == "__main__":
    main()
