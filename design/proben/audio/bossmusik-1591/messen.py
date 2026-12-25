"""Issue #1591: the seams measured on the music file, and every bar of the film's sound compared with that file."""
import math
import subprocess
from array import array
from operator import mul
from pathlib import Path

import film as F

SR = 44100
TAKT = 2 * SR
DATEI = F.REPO / "assets" / "audio" / "musik-boss-r43.ogg"


def mono(pfad, *extra):
    roh = subprocess.run(["ffmpeg", "-v", "error", "-nostdin", *extra, "-i", str(pfad), "-ac", "1", "-ar", str(SR), "-f",
                          "s16le", "-"], capture_output=True, check=True, timeout=600).stdout
    return array("h", roh)


def db(x):
    return 20 * math.log10(math.sqrt(sum(map(mul, x, x)) / len(x)) / 32768 + 1e-12)


def naehte(d):
    def takt(n):
        return d[(n - 1) * TAKT:n * TAKT]

    def zeile(a, b):
        vor, nach = takt(a), takt(b)
        werte = []
        for ms in (2000, 500, 100):
            n = SR * ms // 1000
            werte.append(f"{db(vor[-n:]):6.1f} -> {db(nach[:n]):6.1f} ({db(nach[:n]) - db(vor[-n:]):+5.1f})")
        sprung = abs(nach[0] - vor[-1]) / 32768
        return f"| {a} -> {b} | " + " | ".join(werte) + f" | {sprung:.3f} |"

    print("| Naht (Takt) | letzte/erste 2 s dBFS | 500 ms | 100 ms | Abtastsprung |\n|---|---|---|---|---|")
    print("Riser setzt mitten im Wechsel-Abschnitt neu ein (nach Takt 9..15) bzw. an dessen Ende (16):")
    for k in range(9, 17):
        print(zeile(k, 9))
    print("Ende des Abschnitts zurueck in die Schleife (Fassung 1: 16, Fassung 2: 12) und die uebrigen Naehte:")
    for a, b in ((16, 3), (12, 3), (8, 9), (8, 3), (16, 17)):
        print(zeile(a, b))


def vergleich(d):
    """Per bar the film shows: correlation of the film's sound with that bar of the file, and with the best other one."""
    ton = mono(F.HIER / "bossmusik-1591.mp4")
    takte = [d[i * TAKT:(i + 1) * TAKT:4] for i in range(34)]
    normen = [math.sqrt(sum(map(mul, t, t))) for t in takte]
    versatz = 0
    for name, fassung in F.FASSUNGEN.items():
        mus = F.zeilen_von(name)
        von = F.anfang(mus)
        bis = min(len(mus), len(list((F.HIER / name / "aufnahme" / "hf-kampf").glob("frame-*.png")))) - 1
        print(f"\n{name}: Abschnitt laut Anzeige | Film ab | Takte angezeigt | Korrelation Ton/Datei min..max | bester Takt stimmt")
        abschnitte = []
        for m in mus[: bis + 1]:
            if m[4] != "BossFight" or m[7] < 0 or m[7] % 120:
                continue
            tick, takt = m[0], m[5]
            anfang = (versatz + tick - von + 1) * 735
            stueck = ton[anfang:anfang + TAKT:4]
            if len(stueck) < TAKT // 4 or m[7] < 240:  # the last, cut bar; the cross-fade from the catacombs
                continue
            norm = math.sqrt(sum(map(mul, stueck, stueck))) or 1
            werte = [sum(map(mul, stueck, t)) / (norm * n or 1) for t, n in zip(takte, normen)]
            beste = max(range(34), key=werte.__getitem__)
            gut = werte[beste] - werte[takt - 1] < 0.005
            if not abschnitte or abschnitte[-1][0] != m[3] or takt != abschnitte[-1][2][-1] + 1:
                abschnitte.append((m[3], (versatz + tick - von) / 60, [], [], []))
            abschnitte[-1][2].append(takt)
            abschnitte[-1][3].append(werte[takt - 1])
            abschnitte[-1][4].append(gut)
        for a, ab, t, w, g in abschnitte:
            print(f"| {a} | {ab:6.1f} s | {t[0]}-{t[-1]} | {min(w):.3f}..{max(w):.3f} | {sum(g)}/{len(g)} |")
        versatz += bis - von + 1


if __name__ == "__main__":
    datei = mono(DATEI)
    naehte(datei)
    vergleich(datei)
