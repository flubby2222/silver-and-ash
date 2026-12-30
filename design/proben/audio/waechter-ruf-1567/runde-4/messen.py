"""Messwerte der Runde 4 (#1567, Ende auf "a"): schreibt messwerte.md und spektrogramme.png.

    python -B messen.py

Vokal: LPC (Ordnung 10 bei 8 kHz, 100-ms-Fenster, Hamming, Vorbetonung), Formanten aus den Nullstellen. Geeicht wird an
demselben Chor mit festem a, o und u; jedes Fenster zaehlt zu dem der drei, dem F1 und F2 am naechsten liegen.
"""
import cmath
import importlib.util
import math
import subprocess
from array import array
from pathlib import Path

HIER = Path(__file__).resolve().parent


def lade(name, pfad):
    spec = importlib.util.spec_from_file_location(name, pfad)
    modul = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(modul)
    return modul


m1 = lade("ruf_messen1", HIER.parent / "messen.py")
r2 = lade("ruf_runde2", HIER.parent / "runde-2" / "bauen.py")
ASSETS, SR, NORMAL_DB = m1.ASSETS, m1.SR, m1.NORMAL_DB
dekodiere, db, rms, band, fenster = m1.dekodiere, m1.db, m1.rms, m1.band, m1.fenster

ALT = [HIER.parent / "runde-3" / "r3-c1-ruf.wav", HIER.parent / "runde-3" / "r3-c2-ruf.wav"]
NEU = [HIER / "r4-d1-ruf.wav", HIER / "r4-d2-ruf.wav"]
C_ALT = HIER.parent / "runde-2" / "r2-c-ruf.wav"
GHUL = ASSETS / "p1-ghul-ankuendigung.wav"
STILL = -55.0                  # dBFS in der Datei
LEISE = -70.0                  # bis hier wird der Vokal gemessen
ANGRIFF = 3.0
ZEITEN = (1.9, 2.1, 2.2, 2.4, 2.6, 2.8, 3.0, 3.2, 3.4)


def acht_khz(pfad):
    roh = subprocess.run(["ffmpeg", "-v", "error", "-nostdin", "-i", str(pfad), "-ac", "1", "-ar", "8000", "-f", "f32le", "-"],
                         capture_output=True, check=True, timeout=300).stdout
    return list(array("f", roh))


def formanten(x, mitte, ordnung=10, breite_max=500):
    """(F1, F2, Pegel dB) im 100-ms-Fenster um `mitte`; (None, None, Pegel), wenn es zu leise ist."""
    a = int((mitte - 0.05) * 8000)
    stueck = x[a:a + 800]
    if len(stueck) < 800:
        return None, None, -120.0
    pegel = db(rms(stueck))
    if pegel < LEISE:
        return None, None, pegel
    y = [(stueck[i] - 0.97 * stueck[i - 1] if i else stueck[0]) * (0.54 - 0.46 * math.cos(2 * math.pi * i / 799))
         for i in range(800)]
    r = [sum(y[i] * y[i + k] for i in range(800 - k)) for k in range(ordnung + 1)]
    koeff, fehler = [1.0], r[0]
    for k in range(1, ordnung + 1):                       # Levinson-Durbin
        refl = -sum(koeff[j] * r[k - j] for j in range(k)) / fehler
        koeff = [(koeff[j] if j < k else 0.0) + refl * (koeff[k - j] if j else 0.0) for j in range(k + 1)]
        fehler *= 1.0 - refl * refl
    nullst = [(0.4 + 0.9j) ** k for k in range(ordnung)]  # Durand-Kerner
    for _ in range(500):
        groesste = 0.0
        for i, z in enumerate(nullst):
            p = 0j
            for c in koeff:
                p = p * z + c
            q = 1 + 0j
            for j, w in enumerate(nullst):
                if j != i:
                    q *= z - w
            nullst[i] = z - p / q
            groesste = max(groesste, abs(p / q))
        if groesste < 1e-10:
            break
    kandidaten = sorted((cmath.phase(z) * 8000 / (2 * math.pi), -math.log(abs(z)) * 8000 / math.pi)
                        for z in nullst if z.imag > 0)
    pole = [f for f, breit in kandidaten if 200 < f < 2000 and breit < breite_max]
    return (pole[0] if pole else None), (pole[1] if len(pole) > 1 else None), pegel


def naechster(f1, f2, eich):
    return min(eich, key=lambda v: math.log(f1 / eich[v][0]) ** 2 + math.log(f2 / eich[v][1]) ** 2)


def eichung():
    """Derselbe Chor mit festem Vokal, 1,6 s; Median von F1 und F2."""
    stimmen = [(5, [(0.0, r2.E2)], 1.0), (4, [(0.0, r2.H2)], 0.85), (3, [(0.0, r2.E3)], 0.6)]
    werte = {}
    for v in ("a", "o", "u"):
        x = r2.chor(r2.s.n_of(1.6), 156731, stimmen, [(0.0, v), (1.6, v)], [(0.0, 0.0), (0.06, 1.0)], 0.05)
        pfad = HIER / "_eich.wav"
        r2.s.write_wav(pfad, [r2.s.normalize(x, 0.5)])
        y = acht_khz(pfad)
        pfad.unlink()
        paare = [formanten(y, t)[:2] for t in (0.4, 0.6, 0.8, 1.0, 1.2, 1.4)]
        werte[v] = tuple(sorted(p[k] for p in paare if p[1])[len([p for p in paare if p[1]]) // 2] for k in (0, 1))
    return werte


def grundton(x, ab, bis, von, nach):
    """Staerkster Teilton zwischen `von` und `nach` Hz (Schritte 0,25 Hz)."""
    stueck = x[int(ab * 8000):int(bis * 8000)]
    n = len(stueck)
    y = [v * (0.5 - 0.5 * math.cos(2 * math.pi * i / n)) for i, v in enumerate(stueck)]

    def staerke(f):
        dreh = cmath.exp(-2j * math.pi * f / 8000)
        z, summe = 1 + 0j, 0j
        for v in y:
            summe += v * z
            z *= dreh
        return abs(summe)

    return max((von + 0.25 * i for i in range(int((nach - von) * 4) + 1)), key=staerke)


def still_ab(x):
    w = fenster(x, 0.05)
    i = len(w)
    while i and w[i - 1] < STILL:
        i -= 1
    return i * 0.05


def mittel(x, ab, bis):
    return db(rms(x[int(ab * SR):int(bis * SR)]))


def main():
    eich = eichung()
    z = ["# Messwerte #1567, Runde 4: das Ende auf \"a\"", "",
         "Urteil zu C1/C2: \"Der chor sollte auf dem A enden\", Nachtrag: \"nicht auf O\". Gemessen an den Dateien; gehoert",
         "worden ist nichts. Neu bauen: `python -B bauen.py`, `python -B messen.py`; Filme: `../film.py ... r4`.", "",
         "| Fassung | Ende |", "|---|---|",
         "| C1, C2 (Runde 3) | Stimmen lassen einzeln los, Mund a-o-u, Ton sinkt |",
         "| D1, D2 | dieselben Loslass-Zeiten, aber Mund bleibt auf a, Ton gehalten, Raum nach 2,0 s hell, keine Dumpfung |", "",
         "D2 ist ab 2,45 s zusaetzlich bis zu 7 dB leiser als C2: Ohne Dumpfung laege der helle Rest sonst ueber dem",
         "ersten Ghul-Angriff. D1/D2 haben mit der Fassung D aus Runde 2 nichts zu tun.", "",
         "## Schwaechen", "",
         "- Ob es nach einem offenen \"a\" klingt, kann nur der Mensch hoeren; gemessen sind die Formanten.",
         "- Vor 2,0 s geht der Mund wie in C von u ueber o nach a (das blieb unveraendert).",
         "- D2 ist in den ersten 0,1 s eines fruehesten Ghul-Angriffs lauter als dessen leiser Beginn (3 dB).",
         "- D1 und D2 halten die Helligkeit: Sie wirken im Ausklang praesenter als C1 und C2.", "",
         "## Vokal (F1/F2 in Hz je 100-ms-Fenster, in Klammern der naechste Vokal der Eichung)", "",
         "Eichung, derselbe Chor mit festem Vokal: " + ", ".join(f"{v} {eich[v][0]:.0f}/{eich[v][1]:.0f}" for v in "aou") + ".",
         "Ein Strich heisst: unter -70 dBFS oder keine zwei Formanten.", "",
         "| Datei | " + " | ".join(f"{t:.1f} s" for t in ZEITEN) + " |", "|---" * (len(ZEITEN) + 1) + "|"]
    for pfad in ALT + NEU:
        y = acht_khz(pfad)
        zellen = []
        for t in ZEITEN:
            f1, f2, _ = formanten(y, t)
            zellen.append(f"{f1:.0f}/{f2:.0f} ({naechster(f1, f2, eich)})" if f1 and f2 else "-")
        z.append(f"| {pfad.stem} | " + " | ".join(zellen) + " |")
    z += ["", "Alle Fenster ab 2,0 s in Schritten von 50 ms, solange der Pegel ueber -70 dBFS liegt (bis ins Raumende):", "",
          "| Datei | Fenster | a | o | u | ohne zwei Formanten | leisestes a bei s |", "|---|---|---|---|---|---|---|"]
    for pfad in ALT + NEU:
        y = acht_khz(pfad)
        zahl = {"a": 0, "o": 0, "u": 0, "-": 0}
        letztes_a = None
        t = 2.05
        while t <= len(y) / 8000 - 0.05:
            f1, f2, pegel = formanten(y, t)
            if pegel >= LEISE:
                v = naechster(f1, f2, eich) if f1 and f2 else "-"
                zahl[v] += 1
                if v == "a":
                    letztes_a = t
            t += 0.05
        z.append(f"| {pfad.stem} | {sum(zahl.values())} | {zahl['a']} | {zahl['o']} | {zahl['u']} | {zahl['-']} | "
                 f"{letztes_a:.2f} |")
    z += ["", "Farbe im Ausklang: Pegel 900 bis 1300 Hz (F2 von a) minus 250 bis 450 Hz (F1 von u), dB; kleiner heisst dunkler.",
          "", "| Datei | 1,8-2,0 s | 2,2-2,4 s | 2,6-2,8 s | 2,9-3,1 s |", "|---|---|---|---|---|"]
    for pfad in ALT + NEU:
        hoch, tief = band(pfad, 900, 1300), band(pfad, 250, 450)
        z.append(f"| {pfad.stem} | " + " | ".join(
            f"{mittel(hoch, a, a + 0.2) - mittel(tief, a, a + 0.2):+.0f}" for a in (1.8, 2.2, 2.6, 2.9)) + " |")
    z += ["", "## Tonhoehe", "",
          "Staerkster Teilton bei E2 (82,4 Hz) im Fenster 2,0-2,4 s und 2,4-2,8 s. Eingestellt ist fuer D ein Nachgeben je",
          "Kehle um 5 bis 15 Cent (C: 40 bis 170).", "", "| Datei | 2,0-2,4 s | 2,4-2,8 s |", "|---|---|---|"]
    for pfad in ALT + NEU:
        y = acht_khz(pfad)
        z.append(f"| {pfad.stem} | {grundton(y, 2.0, 2.4, 74, 90):.2f} Hz | {grundton(y, 2.4, 2.8, 74, 90):.2f} Hz |")
    z += ["", "## Bis 2,0 s unveraendert", "", "| Datei | Proben vor 2,0 s | davon abweichend von r2-c-ruf |", "|---|---|---|"]
    ganz = lambda p: memoryview(subprocess.run(["ffmpeg", "-v", "error", "-i", str(p), "-f", "s16le", "-ac", "1", "-"],
                                               check=True, capture_output=True).stdout).cast("h")
    a = ganz(C_ALT)
    for pfad in NEU:
        b = ganz(pfad)
        z.append(f"| {pfad.stem} | {2 * SR} | {sum(1 for i in range(2 * SR) if a[i] != b[i])} |")
    z += ["", "## Je Datei", "",
          f"Still = ab hier bleibt jedes 50-ms-Fenster unter {STILL:.0f} dBFS. Groesster Abfall = zwischen zwei 50-ms-Fenstern",
          "ab 2,1 s, solange der Pegel ueber der Grenze liegt (C aus Runde 2, das zu abrupte Ende: als Vergleich).", "",
          "| Datei | Laenge s | Spitze dBFS | LUFS Spiel | still nach dem Auftauchen s | groesster Abfall je 50 ms dB | letzte 50 ms Spitze dBFS |",
          "|---|---|---|---|---|---|---|"]
    for pfad in [C_ALT] + ALT + NEU:
        x = dekodiere(pfad)
        w = fenster(x, 0.05)[40 if pfad == C_ALT else 42:]
        abfall = max(a_ - b_ for a_, b_ in zip(w, w[1:]) if a_ > STILL)
        z.append(f"| {pfad.stem} | {len(x) / SR:.2f} | {db(max(map(abs, x))):.1f} | {m1.momentan(pfad)[0] + NORMAL_DB:.1f} | "
                 f"{still_ab(x) - 2.0:.2f} | {abfall:.0f} | {db(max(map(abs, x[-SR // 20:]))):.0f} |")
    z += ["", "## Verlauf (Effektivwert je 0,1 s, dBFS in der Datei)", "",
          "| Datei | " + " | ".join(f"{i / 10:.1f}" for i in range(19, 37)) + " |", "|---" * 19 + "|"]
    for pfad in ALT + NEU:
        w = (fenster(dekodiere(pfad), 0.1) + [None] * 40)[19:37]
        z.append(f"| {pfad.stem} | " + " | ".join("-" if v is None or v < -100 else f"{v:.0f}" for v in w) + " |")
    z += ["", "## Erster Angriff der Ghule (fruehestens 3,0 s)", "",
          "Ghul-Ankuendigung minus Ausklang in dB, gleiches Ohr und gleicher Abstand, 300 bis 3000 Hz je 0,1 s ab 3,0 s",
          "(positiv: der Ghul ist lauter).", "", "| Datei | 3,0 | 3,1 | 3,2 | 3,3 | 3,4 | 3,5 |", "|---|---|---|---|---|---|---|"]
    ghul = fenster(band(GHUL, 300, 3000), 0.1)
    for pfad in ALT + NEU:
        w = fenster(band(pfad, 300, 3000), 0.1) + [-120.0] * 40
        werte = [ghul[i] - w[int(ANGRIFF * 10) + i] for i in range(6)]
        z.append(f"| {pfad.stem} | " + " | ".join("still" if v > 40 else f"{v:+.0f}" for v in werte) + " |")
    dateien = [ALT[1]] + NEU
    teile = "".join(f"[{i}]apad=whole_dur=4,showspectrumpic=s=400x270:legend=1:stop=2000:fscale=lin:drange=90[p{i}];"
                    for i in range(3))
    ein = [w for p in dateien for w in ("-i", str(p))]
    subprocess.run(["ffmpeg", "-y", "-v", "error", *ein, "-filter_complex", teile + "[p0][p1][p2]hstack=inputs=3",
                    "-frames:v", "1", "-update", "1", str(HIER / "spektrogramme.png")], check=True)
    z += ["", "## Spektrogramme (C2, D1, D2; bis 2 kHz, je 4 s)", "", "![C2, D1, D2](spektrogramme.png)"]
    (HIER / "messwerte.md").write_text("\n".join(z) + "\n", encoding="utf-8", newline="\n")
    print("\n".join(z[9:]))


if __name__ == "__main__":
    main()
