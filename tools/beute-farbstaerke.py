"""Misst, wie kräftig die Stufenfarbe der Beute im Bild wirkt (Issue #1354).

Eingabe sind Bildfolgen derselben Szene (ein Gegenstand, ein Abstand, derselbe Lauf der Zeit) je Stufe, mit einem
Messhaken im Spiel (`tools/beute-farbstaerke-messhaken.patch`, Umgebungsvariable SA_MESS):

    <ordner>/leer/<szene>/frame-0000.png ...   Szene ohne Beute (Hintergrund)
    <ordner>/aus/<szene>/...                   Beute ohne Einfärbung, ohne Bodenschein
    <ordner>/<Stufe>/<szene>/...               Beute in der Stufe (Common, Rare, Epic, Legendary, Vampiric)

Der Haken bringt auch die Foto-Szene `loot-stufen-3m` mit: fünfmal derselbe Schild, mit SA_STUFEN=1 von links nach
rechts Common bis Vampiric (so liegen alle Stufen nebeneinander, auch Legendary, das keinen Gegenstand hat).

Gemessen wird der Farbabstand (Delta E in CIE-Lab) je Bildpunkt zwischen Stufe und "aus", getrennt nach
  - Stück: Punkte, an denen "aus" vom Hintergrund abweicht (der Gegenstand selbst: seine Einfärbung)
  - Boden: alle übrigen Punkte im Ausschnitt (der Bodenschein; die Funken sind im Messhaken abgeschaltet)
und je Bild: Mittel über das Stück, Summe über den Boden. Ausgabe je Stufe: Mittel über alle Bilder eines ganzen
Umlaufs, kleinster und größter Bildwert, dazu das Verhältnis zur Bezugsstufe (Standard: Vampiric).

    python tools/beute-farbstaerke.py --ordner D:\\scratch\\vor --szene loot-tier-messung \\
        --ausschnitt 540 300 740 440 [--ab 5] [--bezug Vampiric] [--bis 1 ...]

Braucht NumPy (Blender-Python: `<Blender>/python/bin/python.exe -I tools/beute-farbstaerke.py ...`); PNGs liest ffmpeg. Läuft bei 52 Bildern je Stufe in etwa 10 Sekunden.
"""

import argparse
import os
import subprocess

import numpy as np


STUFEN = ["Common", "Rare", "Epic", "Legendary", "Vampiric"]


def laden(pfad, ausschnitt):
    """Der Ausschnitt eines PNG als (h, b, 3) uint8; ffmpeg schneidet und entpackt (die reine Python-Lesung braucht Sekunden je Bild)."""
    x0, y0, x1, y1 = ausschnitt
    b, h = x1 - x0, y1 - y0
    roh = subprocess.run(
        ["ffmpeg", "-v", "error", "-i", pfad, "-vf", f"crop={b}:{h}:{x0}:{y0}", "-f", "rawvideo", "-pix_fmt", "rgb24", "-"],
        capture_output=True, check=True).stdout
    return np.frombuffer(roh, dtype=np.uint8).reshape(h, b, 3)


def lab(rgb):
    """sRGB (0..255) nach CIE-Lab (D65)."""
    c = rgb.astype(np.float64) / 255.0
    lin = np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)
    m = np.array([[0.4124, 0.3576, 0.1805], [0.2126, 0.7152, 0.0722], [0.0193, 0.1192, 0.9505]])
    xyz = lin @ m.T / np.array([0.95047, 1.0, 1.08883])
    f = np.where(xyz > 0.008856, np.cbrt(xyz), 7.787 * xyz + 16.0 / 116.0)
    return np.stack([116 * f[..., 1] - 16, 500 * (f[..., 0] - f[..., 1]), 200 * (f[..., 1] - f[..., 2])], axis=-1)


def abstand(a, b):
    return np.sqrt(((lab(a) - lab(b)) ** 2).sum(axis=-1))


def messen(ordner, szene, ausschnitt, ab, bis, bezug, schritt=1):
    x0, y0, x1, y1 = ausschnitt
    pfad = lambda stufe, i: os.path.join(ordner, stufe, szene, f"frame-{i:04d}.png")
    bis = bis if bis else len(os.listdir(os.path.join(ordner, "aus", szene)))
    ergebnis = {}
    for stufe in STUFEN:
        if not os.path.isdir(os.path.join(ordner, stufe)):
            continue
        stueck, boden = [], []
        for i in range(ab, bis, schritt):
            leer = laden(pfad("leer", i), ausschnitt)
            aus = laden(pfad("aus", i), ausschnitt)
            bild = laden(pfad(stufe, i), ausschnitt)
            maske = abstand(aus, leer) > 1.0
            delta = abstand(bild, aus)
            stueck.append(delta[maske].mean() if maske.any() else 0.0)
            boden.append(delta[~maske].sum() / 1000.0)
        ergebnis[stufe] = (np.array(stueck), np.array(boden))
    print(f"{'Stufe':10} {'Stueck mittel':>14} {'min':>6} {'max':>6} {'Boden mittel':>13} {'min':>6} {'max':>6}   (Bilder {ab}..{bis - 1})")
    for stufe, (s, b) in ergebnis.items():
        print(f"{stufe:10} {s.mean():14.2f} {s.min():6.2f} {s.max():6.2f} {b.mean():13.2f} {b.min():6.2f} {b.max():6.2f}")
    if bezug in ergebnis:
        s0, b0 = ergebnis[bezug][0].mean(), ergebnis[bezug][1].mean()
        print(f"\nVerhaeltnis zu {bezug} (Mittel):")
        for stufe, (s, b) in ergebnis.items():
            print(f"{stufe:10} Stueck {s.mean() / s0:5.2f}   Boden {b.mean() / b0:5.2f}")
    return ergebnis


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("--ordner", required=True)
    p.add_argument("--szene", default="loot-tier-messung")
    p.add_argument("--ausschnitt", type=int, nargs=4, default=[540, 300, 740, 440], metavar=("X0", "Y0", "X1", "Y1"))
    p.add_argument("--ab", type=int, default=5, help="erstes Bild (die ersten laufen vor dem Stillstand)")
    p.add_argument("--bis", type=int, default=0, help="letztes Bild + 1 (0 = alle)")
    p.add_argument("--schritt", type=int, default=1)
    p.add_argument("--bezug", default="Vampiric")
    a = p.parse_args()
    messen(a.ordner, a.szene, a.ausschnitt, a.ab, a.bis, a.bezug, a.schritt)


if __name__ == "__main__":
    main()
