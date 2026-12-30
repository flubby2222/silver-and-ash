"""Messwerte der Runde 6 (#1567, noch dumpfer): schreibt messwerte.md und spektrogramme.png.

    python -B messen.py
"""
import importlib.util
import math
import subprocess
from pathlib import Path

HIER = Path(__file__).resolve().parent


def lade(name, pfad):
    spec = importlib.util.spec_from_file_location(name, pfad)
    modul = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(modul)
    return modul


me = lade("ruf_messen5", HIER.parent / "runde-5" / "messen.py")    # Spektrum, "a"-Pruefung, Stoerbett
m1, m4 = me.m1, me.m4
ASSETS, SR, NORMAL_DB = m1.ASSETS, m1.SR, m1.NORMAL_DB
dekodiere, db, rms, band, fenster = m1.dekodiere, m1.db, m1.rms, m1.band, m1.fenster

DATEIEN = [("heute", ASSETS / "waechter-ruf.wav"), ("M", HIER.parent / "runde-5" / "r5-m-ruf.wav"),
           ("N", HIER / "r6-n-ruf.wav"), ("P", HIER / "r6-p-ruf.wav")]


def farbe(pfad):
    """Pegel 900 bis 1300 Hz minus 250 bis 450 Hz je 200-ms-Stueck (wie Runde 4); kleiner heisst dunkler."""
    hoch, tief = band(pfad, 900, 1300), band(pfad, 250, 450)
    return [db(rms(hoch[int(a * SR):int((a + 0.2) * SR)])) - db(rms(tief[int(a * SR):int((a + 0.2) * SR)]))
            for a in (1.8, 2.2, 2.6)]


def vokale(pfad, eich):
    """Fenster a/o/u ab 2,0 s und F1/F2 an drei Stellen."""
    y = m4.acht_khz(pfad)
    zahl = {"a": 0, "o": 0, "u": 0}
    t = 2.05
    while t <= len(y) / 8000 - 0.05:
        f1, f2, pegel = me.formanten(y, t)
        if pegel >= m4.LEISE and f1 and f2:
            zahl[m4.naechster(f1, f2, eich)] += 1
        t += 0.05
    zellen = []
    for t in (1.9, 2.4, 2.8):
        f1, f2, _ = me.formanten(y, t)
        zellen.append(f"{f1:.0f}/{f2:.0f} ({m4.naechster(f1, f2, eich)})" if f1 and f2 else "-")
    return zellen, zahl


def main():
    z = ["# Messwerte #1567, Runde 6: noch dumpfer", "",
         "Urteil nach L und M: \"waechter noch Dumpfer\". Gemessen an den Dateien; gehoert worden ist nichts. Neu bauen:",
         "`python -B bauen.py`, `python -B messen.py`; Film: `python -B film.py ...`.", "",
         "| Fassung | Aufbau |", "|---|---|",
         "| heute | D1, `assets/audio/waechter-ruf.wav` |",
         "| M | Runde 5: Hoehen ab 1800 Hz um 15 dB leiser |",
         "| N | derselbe Gesang: Tiefpass 700 Hz (12 dB je Oktave), unter 260 Hz +2,5 dB, dumpfer Gruftraum |",
         "| P | neu gerechneter Chor: a mit 630/1040 statt 680/1120 Hz, weicher Ansatz, weniger Luft, ohne "
         "Saengerformant, tiefe Stimmen vorn; Tiefpass 1400 Hz |", "",
         "## Klangfarbe und Pegel", "",
         "Schwerpunkt und Anteile ueber 0 bis 3,0 s. Spiel = lauteste 400 ms plus RestVolume 0,631 x MasterVolume 0,7.", "",
         "| Datei | Schwerpunkt Hz | ueber 500 Hz | ueber 1 kHz | ueber 2 kHz | LUFS Datei | LUFS Spiel | Spitze dBFS | Laenge s |",
         "|---|---|---|---|---|---|---|---|---|"]
    for name, pfad in DATEIEN:
        x = dekodiere(pfad)
        sp = me.spektrum(x, 0.0, 3.0)
        laut = m1.momentan(pfad)[0]
        z.append(f"| {name} | {me.schwerpunkt(sp):.0f} | {100 * me.anteil(sp, 500):.1f} % | {100 * me.anteil(sp, 1000):.1f} % | "
                 f"{100 * me.anteil(sp, 2000):.3f} % | {laut:.1f} | {laut + NORMAL_DB:.1f} | {db(max(map(abs, x))):.1f} | "
                 f"{len(x) / SR:.2f} |")
    eich = m4.eichung()
    r2 = m4.r2
    stimmen = [(5, [(0.0, r2.E2)], 1.0), (4, [(0.0, r2.H2)], 0.85), (3, [(0.0, r2.E3)], 0.6)]
    nur_o = HIER / "_o.wav"
    r2.s.write_wav(nur_o, [r2.s.normalize(r2.chor(r2.s.n_of(3.0), 156731, stimmen, [(0.0, "o"), (3.0, "o")],
                                                  [(0.0, 0.0), (0.06, 1.0)], 0.05), 0.5)])
    z += ["", "## Bleibt es ein \"a\"?", "",
          "Dieselbe Messung wie in Runde 5 fuer alle Dateien. Eichung: " +
          ", ".join(f"{v} {eich[v][0]:.0f}/{eich[v][1]:.0f}" for v in "aou") + " Hz. Fenster = 100 ms ab 2,0 s, bis -70 dBFS.",
          "Die Formanten messen, wo die Resonanzen liegen, nicht wie laut sie sind: Ein Tiefpass verschiebt sie nicht. Darum",
          "steht die Farbe daneben (Pegel 900-1300 Hz minus 250-450 Hz), mit demselben Chor auf reinem \"o\" als Vergleich.", "",
          "| Datei | F1/F2 bei 1,9 s | 2,4 s | 2,8 s | Fenster a / o / u | Farbe 1,8-2,0 s | 2,2-2,4 s | 2,6-2,8 s |",
          "|---|---|---|---|---|---|---|---|"]
    for name, pfad in DATEIEN + [("Vergleich: Chor nur \"o\"", nur_o)]:
        zellen, zahl = vokale(pfad, eich)
        z.append(f"| {name} | " + " | ".join(zellen) + f" | {zahl['a']} / {zahl['o']} / {zahl['u']} | " +
                 " | ".join(f"{v:+.0f}" for v in farbe(pfad)) + " |")
    nur_o.unlink()
    z += ["", "## Kommt der Ruf noch durch?", "",
          "Wie Runde 5: Waechter 5 m entfernt, Stoerbett aus Katakomben-Musik, Schritten und Klingentreffern; Fenster (0 bis",
          "2,4 s), in denen der Ruf ueber dem Bett liegt, und mittlerer Abstand. Kleine Lautsprecher = nur ueber 200 Hz",
          "(Ruf und Bett), Pegel des Rufs darin gegen heute.", "",
          "| Datei | ganzes Band | 300-3000 Hz | ueber 200 Hz | Pegel ueber 200 Hz gegen heute |", "|---|---|---|---|---|"]
    betten = {b: me.bett(*b) for b in ((None, None), (300, 3000), (200, None))}
    heute_klein = None
    for name, pfad in DATEIEN:
        zellen = []
        for b, grund in betten.items():
            ruf = [v + NORMAL_DB + m1.hoerweite(5) for v in fenster(band(pfad, *b))[:24]]
            zellen.append(f"{sum(1 for r, g in zip(ruf, grund) if r > g)}/24, {me.leistung(ruf) - me.leistung(grund[:24]):+.0f} dB")
        klein = me.leistung(fenster(band(pfad, 200, None))[:24])
        heute_klein = klein if heute_klein is None else heute_klein
        z.append(f"| {name} | " + " | ".join(zellen) + f" | {klein - heute_klein:+.1f} dB |")
    z += ["", "Erster Angriff der Ghule (fruehestens 3,0 s): Ghul-Ankuendigung minus Ausklang, 300 bis 3000 Hz, je 0,1 s.", "",
          "| Datei | 3,0 | 3,1 | 3,2 |", "|---|---|---|---|"]
    ghul = fenster(band(ASSETS / "p1-ghul-ankuendigung.wav", 300, 3000), 0.1)
    for name, pfad in DATEIEN:
        w = fenster(band(pfad, 300, 3000), 0.1) + [-120.0] * 40
        werte = [ghul[i] - w[30 + i] for i in range(3)]
        z.append(f"| {name} | " + " | ".join("still" if v > 40 else f"{v:+.0f}" for v in werte) + " |")
    z += ["", "## Zeitverlauf", "",
          "Pegel je 0,2 s in dB, bezogen auf das lauteste Stueck der Datei (Anschwellen, Spitze bei 2,0 s, Ausklang).", "",
          "| Datei | " + " | ".join(f"{i * 0.2:.1f}" for i in range(17)) + " |", "|---" * 18 + "|"]
    for name, pfad in DATEIEN:
        w = fenster(dekodiere(pfad), 0.2)[:17]
        z.append(f"| {name} | " + " | ".join(f"{v - max(w):.0f}" if v - max(w) > -60 else "-" for v in w) + " |")
    teile = "".join(f"[{i}]apad=whole_dur=3.5,showspectrumpic=s=300x270:legend=1:stop=2000:fscale=lin:drange=90[p{i}];"
                    for i in range(4))
    ein = [w for _, p in DATEIEN for w in ("-i", str(p))]
    subprocess.run(["ffmpeg", "-y", "-v", "error", *ein, "-filter_complex", teile + "[p0][p1][p2][p3]hstack=inputs=4",
                    "-frames:v", "1", "-update", "1", str(HIER / "spektrogramme.png")], check=True)
    z += ["", "## Spektrogramme (heute, M, N, P; bis 2 kHz, je 3,5 s)", "", "![heute, M, N, P](spektrogramme.png)", "",
          "## Schwaechen", "",
          "- N und P liegen in der Farbe zwischen dem heutigen \"a\" und einem \"o\"-Chor; ob das noch als \"a\" gehoert wird,",
          "  kann nur der Mensch sagen. Die Formantlagen sind die eines \"a\".",
          "- Auf kleinen Lautsprechern verlieren N und P Pegel, weil mehr davon tief liegt.",
          "- P ist neu gerechnet: Stimmen und Zufall wie D1, der Klang der einzelnen Kehle ist aber anders."]
    (HIER / "messwerte.md").write_text("\n".join(z) + "\n", encoding="utf-8", newline="\n")
    print("\n".join(z[10:]))


if __name__ == "__main__":
    main()
