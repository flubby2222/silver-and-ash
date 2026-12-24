#!/usr/bin/env python3
"""Film und messwerte.md zur Hoerprobe #1582: heute, Vorschlag A, Vorschlag B - Bosskampf und Truhe.

    dotnet build -m:2                                    (Debug, einmal)
    python design/proben/audio/laut-1582/bauen.py        (lautere Dateien, mix.md)
    python design/proben/audio/laut-1582/film.py         (Spielbilder, Film, messwerte.md)
"""
import math
import shutil
import sys
from pathlib import Path

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
REPO = HERE.parents[3]
sys.path.insert(0, str(REPO / "tools" / "audio" / "hoerfilm"))
import hoerfilm as h  # noqa: E402

sys.path.insert(0, str(HERE))
import bauen  # noqa: E402

TMP = REPO / "tmp" / "hoerfilm"
AUFBAU = """## Aufbau und Schwächen

Gemessen ist die Lautheit im Spielmix (`tools/audio/spielmix.py`), nicht gehört. Die Dateien sind aus den heutigen abgeleitet
(Verstärkung und Begrenzer, `bauen.py`), der Klang selbst ist unverändert.

| gegenüber dem Rest des Spiels lauter um (dB) | A | B |
|---|---|---|
| Bossmusik (Lautheit ganzes Stück) | +4,7 | +6,9 |
| Gorm (Median) | +3,9 | +7,9 |
| Truhen-Enthüllung (Median) | +10,0 | +11,0 |

Schwächen:
- A übersteuert an einigen Stellen des Bosskampfs (Werte unten): Bossmusik, Gorms Aufschlag und Schuss fallen zusammen. Für A braucht das
  Spiel einen Begrenzer auf der Summe (Code), Dateien allein reichen nicht.
- B übersteuert nicht, macht aber das ganze übrige Spiel leiser; wer die Systemlautstärke nicht nachzieht, hört Boss und Gorm
  absolut weniger laut als in A.
- Gorm-Dateien, die heute schon fast am Anschlag liegen (Aufschlag, Wurf-Ankündigung, Sterben), gewinnen nur +5 dB statt +7 und klingen
  durch den Begrenzer dichter.

Vorhersage (kein Hörurteil): Fassung B - der Auftrag ist "viel lauter" bei sauberem Ton, und B hat den größeren Abstand zum Rest ohne Übersteuern.
"""
BOSS = 1.99   # music.bossVolume aus assets/balance.json
STAND = {"heute": ("Heute im Spiel", "zum Vergleich", h.GRAU),
         "a": ("Vorschlag A: nur das Gewünschte lauter", "Boss, Gorm, Truhe lauter - Rest wie heute, stößt an die Decke", h.BLAU),
         "b": ("Vorschlag B: alles andere leiser", "Boss, Gorm, Truhe lauter und der Rest 4 dB leiser", h.ROT)}


def datei(stand, name):
    pfad = bauen.ZIEL / stand / name
    if stand != "heute" and pfad.exists():
        return pfad
    return REPO / "assets" / "audio" / name


def ersatz(stand, cues):
    """{Dateiname: Samples} fuer alle Klaenge der Aufnahme: lauter gemachte Datei oder (B) der Rest leiser."""
    rest = 10 ** (bauen.VORSCHLAG.get(stand, {}).get("rest", 0.0) / 20)
    aus = {}
    for name in {c[2] for c in cues}:
        if (bauen.ZIEL / stand / name).exists():
            aus[name] = h.lese(datei(stand, name))
        elif rest != 1.0:
            aus[name] = [v * rest for v in h.asset(name)]
    return aus


def szene(f, stand, aufnahme, musik, laut, sekunden):
    titel, unter, farbe = STAND[stand]
    _, cues = h.protokoll(TMP, aufnahme)
    a = f.szene(TMP, aufnahme, titel, unter, farbe, name=f"{stand} {aufnahme}", ersetzt=ersatz(stand, cues))
    rest = 10 ** (bauen.VORSCHLAG.get(stand, {}).get("rest", 0.0) / 20)
    if musik != "musik-boss-r43.ogg":
        laut *= rest
    spur = h.dekodiere_ton(datei(stand, musik), ("-t", f"{sekunden:.3f}"))[: int(sekunden * h.SR)]
    ende = min(len(spur), 4410)
    for i in range(ende):                  # 100 ms ausblenden, damit der Schnitt nicht knackt
        spur[len(spur) - ende + i] *= 1 - i / ende
    f.lege(a * h.SPT, spur, laut)


def main():
    h.aufnehmen(["hf-gorm", "hf-truhe"], TMP)
    boss_s = len(list((TMP / "hf-gorm").glob("frame-*.png"))) / h.FPS
    truhe_s = len(list((TMP / "hf-truhe").glob("frame-*.png"))) / h.FPS
    f = h.Film(HERE / "hoerprobe-laut.mp4", TMP / "arbeit-laut")
    f.tafel(3.5, [("Hörprobe #1582  –  bitte mit Ton, Lautstärke nicht ändern", 34, h.WEISS),
                  ("Bossmusik, Gorm und die Truhen-Enthüllung lauter", 28, h.GRAU),
                  ("je Szene: heute, Vorschlag A, Vorschlag B", 28, h.GRAU)])
    for stand in STAND:
        szene(f, stand, "hf-gorm", "musik-boss-r43.ogg", BOSS, boss_s)
    for stand in STAND:
        szene(f, stand, "hf-truhe", "musik-katakomben.ogg", 1.0, truhe_s)
    f.lampen.clear()                       # die Lampe 'NEUER KLANG' waere hier falsch: die Klaenge sind nur lauter
    f.schreiben()
    marken = "\n".join(["| von s | bis s | was | Spitze der Summe dBFS | übersteuerte Abtastwerte |", "|---|---|---|---|---|"]
                       + [f"| {a:.1f} | {b:.1f} | {n} | {s:+.1f} | {u} |" for (n, a, b), (s, u) in zip(f.marken, summen(f))])
    text = ("# Messwerte #1582 (ungehört, alles gemessen)\n\nTonspur des Films = Summe wie im Spiel (Master 0,7, "
            "Entfernung und Seite aus SoundCues). Über 0 dBFS schneidet auch das Spiel hart ab.\n\n"
            + marken + "\n\n" + AUFBAU + "\n" + (HERE / "mix.md").read_text(encoding="utf-8"))
    (HERE / "messwerte.md").write_text(text, encoding="utf-8", newline="\n")
    (HERE / "mix.md").unlink()
    print(marken)
    shutil.rmtree(TMP / "arbeit-laut")


def summen(f):
    """(Spitze dBFS, Zahl der Werte ueber 0 dBFS) je Szene, aus den Einzelspuren vor dem Begrenzen."""
    laenge = f.n * h.SPT
    l = [0.0] * laenge
    r = [0.0] * laenge
    for start, x, gl, gr, _ in f.ton:
        for i in range(start, min(laenge, start + len(x))):
            l[i] += x[i - start] * gl
            r[i] += x[i - start] * gr
    aus = []
    for _, a, b in f.marken:
        von, bis = int(a * h.FPS) * h.SPT, int(round(b * h.FPS)) * h.SPT
        spitze = max(max(map(abs, l[von:bis])), max(map(abs, r[von:bis])))
        ueber = sum(1 for v in l[von:bis] if abs(v) > 1.0) + sum(1 for v in r[von:bis] if abs(v) > 1.0)
        aus.append((20 * math.log10(spitze + 1e-12), ueber))
    return aus


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main()
