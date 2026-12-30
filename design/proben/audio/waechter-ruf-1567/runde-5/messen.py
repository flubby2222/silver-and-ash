"""Messwerte der Runde 5 (#1567, dumpfer): schreibt messwerte.md und spektrogramme.png.

    python -B messen.py
"""
import cmath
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


m1 = lade("ruf_messen1", HIER.parent / "messen.py")
m4 = lade("ruf_messen4", HIER.parent / "runde-4" / "messen.py")
ASSETS, SR, NORMAL_DB = m1.ASSETS, m1.SR, m1.NORMAL_DB
dekodiere, db, rms, band, fenster = m1.dekodiere, m1.db, m1.rms, m1.band, m1.fenster

DATEIEN = [("heute", ASSETS / "waechter-ruf.wav"), ("L", HIER / "r5-l-ruf.wav"), ("M", HIER / "r5-m-ruf.wav")]


def fft(x):
    if len(x) == 1:
        return x
    a, b = fft(x[0::2]), fft(x[1::2])
    n = len(x)
    t = [cmath.exp(-2j * math.pi * k / n) * b[k] for k in range(n // 2)]
    return [a[k] + t[k] for k in range(n // 2)] + [a[k] - t[k] for k in range(n // 2)]


def spektrum(x, ab, bis):
    """Leistung je Frequenz (4096er Fenster, Hann, halb ueberlappt), ueber den Abschnitt summiert."""
    n = 4096
    hann = [0.5 - 0.5 * math.cos(2 * math.pi * i / n) for i in range(n)]
    summe = [0.0] * (n // 2)
    for a in range(int(ab * SR), min(int(bis * SR), len(x)) - n + 1, n // 2):
        werte = fft([complex(x[a + i] * hann[i]) for i in range(n)])
        for k in range(n // 2):
            summe[k] += abs(werte[k]) ** 2
    return [(k * SR / n, p) for k, p in enumerate(summe)]


def schwerpunkt(sp):
    return sum(f * p for f, p in sp) / sum(p for _, p in sp)


def anteil(sp, ab):
    return sum(p for f, p in sp if f >= ab) / sum(p for _, p in sp)


def leistung(werte):
    return 10 * math.log10(sum(10 ** (v / 10) for v in werte) / len(werte))


def bett(lo, hi):
    """Stoerbett im Spielmix: Katakomben-Musik, dazu alle 0,4 s ein Schritt und alle 0,7 s ein Klingentreffer, 3 s lang,
    ab Sekunde 20 der Musik (wie die Filme)."""
    faktor = 0.631 * 0.7
    musik = band(ASSETS / "musik-katakomben.ogg", lo, hi)[20 * SR:23 * SR]
    y = [v * faktor for v in musik]
    for ab, abstand, namen in ((0.1, 0.4, ("p1-schritt-l1", "p1-schritt-r1")), (0.35, 0.7, ("p1-treffer-1",))):
        klaenge = [band(ASSETS / f"{n}.wav", lo, hi) for n in namen]
        k = 0
        while ab + k * abstand < 3.0:
            a = int((ab + k * abstand) * SR)
            for i, v in enumerate(klaenge[k % len(klaenge)][:len(y) - a]):
                y[a + i] += v * faktor
            k += 1
    return fenster(y)


def formanten(y, t):
    """Wie Runde 4, aber nur schmale Pole (unter 300 Hz breit): Ein breiter, schwacher Pol bei rund 520 Hz zaehlte sonst
    bei den dumpferen Fassungen in zwei leisen Fenstern als F1, obwohl F1 (700 Hz) und F2 (1200 Hz) daneben stehen."""
    return m4.formanten(y, t, breite_max=300)


def main():
    z = ["# Messwerte #1567, Runde 5: der Ruf etwas dumpfer", "",
         "Urteil nach dem Einbau: \"Actually kann der ruf etwas dumpfer\". Gemessen an den Dateien; gehoert worden ist",
         "nichts. Neu bauen: `python -B bauen.py`, `python -B messen.py`; Film: `python -B film.py ...`.", "",
         "| Fassung | Aenderung |", "|---|---|",
         "| heute | D1, `assets/audio/waechter-ruf.wav` |",
         "| L | Hoehen ab 2200 Hz um 7 dB leiser |",
         "| M | Hoehen ab 1800 Hz um 15 dB leiser |", "",
         "## Klangfarbe und Pegel", "",
         "Schwerpunkt und Anteile ueber den ganzen Ruf (0 bis 3,0 s). Spiel = lauteste 400 ms plus RestVolume 0,631 x",
         "MasterVolume 0,7, am Ohr; alle drei sind auf dieselbe Lautheit gebracht.", "",
         "| Datei | Schwerpunkt Hz | ueber 1 kHz | ueber 2 kHz | ueber 2 kHz dB | LUFS Datei | LUFS Spiel | LUFS ueber alles | Spitze dBFS | Laenge s |",
         "|---|---|---|---|---|---|---|---|---|---|"]
    for name, pfad in DATEIEN:
        x = dekodiere(pfad)
        sp = spektrum(x, 0.0, 3.0)
        laut, gesamt, _ = m1.momentan(pfad)
        z.append(f"| {name} | {schwerpunkt(sp):.0f} | {100 * anteil(sp, 1000):.1f} % | {100 * anteil(sp, 2000):.2f} % | "
                 f"{10 * math.log10(anteil(sp, 2000)):.1f} | {laut:.1f} | {laut + NORMAL_DB:.1f} | {gesamt:.1f} | "
                 f"{db(max(map(abs, x))):.1f} | {len(x) / SR:.2f} |")
    eich = m4.eichung()
    z += ["", "## Bleibt es ein \"a\"?", "",
          "LPC-Formanten wie in Runde 4, geeicht an demselben Chor mit festem a, o, u: " +
          ", ".join(f"{v} {eich[v][0]:.0f}/{eich[v][1]:.0f}" for v in "aou") + " Hz. Gezaehlt sind die 100-ms-Fenster ab",
          "2,0 s (Schritt 50 ms, bis -70 dBFS). Anders als in Runde 4 zaehlen nur Pole unter 300 Hz Breite (fuer alle gleich).",
          "Farbe = Pegel 900 bis 1300 Hz (F2 von a) minus 250 bis 450 Hz (F1 von u).", "",
          "| Datei | F1/F2 bei 1,9 s | 2,4 s | 2,8 s | Fenster a / o / u | Farbe 1,8-2,0 s | 2,2-2,4 s | 2,6-2,8 s |",
          "|---|---|---|---|---|---|---|---|"]
    for name, pfad in DATEIEN:
        y = m4.acht_khz(pfad)
        zellen = []
        for t in (1.9, 2.4, 2.8):
            f1, f2, _ = formanten(y, t)
            zellen.append(f"{f1:.0f}/{f2:.0f} ({m4.naechster(f1, f2, eich)})" if f1 and f2 else "-")
        zahl = {"a": 0, "o": 0, "u": 0}
        t = 2.05
        while t <= len(y) / 8000 - 0.05:
            f1, f2, pegel = formanten(y, t)
            if pegel >= m4.LEISE and f1 and f2:
                zahl[m4.naechster(f1, f2, eich)] += 1
            t += 0.05
        hoch, tief = band(pfad, 900, 1300), band(pfad, 250, 450)
        farbe = [db(rms(hoch[int(a * SR):int((a + 0.2) * SR)])) - db(rms(tief[int(a * SR):int((a + 0.2) * SR)]))
                 for a in (1.8, 2.2, 2.6)]
        z.append(f"| {name} | " + " | ".join(zellen) + f" | {zahl['a']} / {zahl['o']} / {zahl['u']} | " +
                 " | ".join(f"{v:+.0f}" for v in farbe) + " |")
    z += ["", "## Kommt der Ruf noch durch?", "",
          "Waechter 5 m entfernt. Stoerbett: Katakomben-Musik, Schritte alle 0,4 s, Klingentreffer alle 0,7 s (im Spiel-",
          "pegel am Ohr). Anteil der 100-ms-Fenster von 0 bis 2,4 s, in denen der Ruf ueber dem Bett liegt, und der mittlere",
          "Abstand dazu; je Band.", "",
          "| Datei | ganzes Band | 300-3000 Hz | 2000-5000 Hz |", "|---|---|---|---|"]
    betten = {b: bett(*b) for b in ((None, None), (300, 3000), (2000, 5000))}
    for name, pfad in DATEIEN:
        zellen = []
        for b, grund in betten.items():
            ruf = [v + NORMAL_DB + m1.hoerweite(5) for v in fenster(band(pfad, *b))[:24]]
            ueber = sum(1 for r, g in zip(ruf, grund) if r > g)
            zellen.append(f"{ueber}/24, {leistung(ruf) - leistung(grund[:24]):+.0f} dB")
        z.append(f"| {name} | " + " | ".join(zellen) + " |")
    z += ["", "Dazu der erste Angriff der Ghule (fruehestens 3,0 s): Ghul-Ankuendigung minus Ausklang, 300 bis 3000 Hz, je 0,1 s.",
          "", "| Datei | 3,0 | 3,1 | 3,2 |", "|---|---|---|---|"]
    ghul = fenster(band(ASSETS / "p1-ghul-ankuendigung.wav", 300, 3000), 0.1)
    for name, pfad in DATEIEN:
        w = fenster(band(pfad, 300, 3000), 0.1) + [-120.0] * 40
        werte = [ghul[i] - w[30 + i] for i in range(3)]
        z.append(f"| {name} | " + " | ".join("still" if v > 40 else f"{v:+.0f}" for v in werte) + " |")
    teile = "".join(f"[{i}]apad=whole_dur=3.5,showspectrumpic=s=400x270:legend=1:stop=4000:fscale=lin:drange=90[p{i}];"
                    for i in range(3))
    ein = [w for _, p in DATEIEN for w in ("-i", str(p))]
    subprocess.run(["ffmpeg", "-y", "-v", "error", *ein, "-filter_complex", teile + "[p0][p1][p2]hstack=inputs=3",
                    "-frames:v", "1", "-update", "1", str(HIER / "spektrogramme.png")], check=True)
    z += ["", "## Spektrogramme (heute, L, M; bis 4 kHz, je 3,5 s)", "", "![heute, L, M](spektrogramme.png)", "",
          "## Schwaechen", "",
          "- Ob L oder M das gemeinte \"etwas\" trifft und ob M noch wie ein offenes \"a\" klingt, kann nur der Mensch hoeren.",
          "- Geaendert ist nur eine Hoehenabsenkung am fertigen Klang; Stimmen und Raum sind nicht neu gerechnet."]
    (HIER / "messwerte.md").write_text("\n".join(z) + "\n", encoding="utf-8", newline="\n")
    print("\n".join(z[10:]))


if __name__ == "__main__":
    main()
