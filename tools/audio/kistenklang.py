"""Kistenklänge: die Enthüllung je Stufe (Issues #1640 und #1801) und der Freischalt-Klang (Issue #1340).

Es schreibt nach assets/audio/:
  kiste-enthuellung-1-common.wav bis kiste-enthuellung-5-vampiric.wav  der Mix von Astra (Issue #1801, Klang angenommen am
      2026-12-31: „Soundtechnisch passt es“). Grundlage ist die Fassung a1 (abgenommen am 2026-12-25 mit „a1“):
      design/proben/audio/truhe-astra-1640/runde-2/enthuellung-a1-1.wav bis -5.wav, um 7 dB angehoben (Gruppe „vorne“,
      Issue #1582). Darüber liegt vor jedem Schlag ein ansteigender Balgzug (atmen()), der mit dem Schlag endet; danach
      derselbe mittlere Pegel wie vorher, Spitzen weich begrenzt. Die Rechnung ist die der Probe (Zweig
      chore/truhen-mix-1801, c3922221e, runde-3-mix/bauen.py); das Skript prüft jede Datei gegen die SHA-256 der
      angenommenen und schreibt bei einer Abweichung nichts.
  kiste-freigeschaltet.wav  F3 der Hörprobe #1310, geladen aus design/proben/audio/kisten-klaenge-astra-1310/bauen.py, byte-gleich
      zur abgenommenen Vorlage r6-frei-f3.wav und danach angehoben mit lautstaerke.py.
Die Dateien beginnen in dem Tick, in dem der Deckel offen ist (ChestRevealStarted); die Schläge liegen auf den Ticks
50, 104, 158, 212 und 266 (ChestRevealTiming). Den Weg zu den a1-Dateien bauen bauen.py und runde-2/bauen.py im
Probeordner; sie brauchen nur die Standardbibliothek.
Am Ende druckt das Skript je Datei den Spitzenpegel (Samples und True Peak, 4-fach überabgetastet) und je Stufe die Spitze
im Spiel: Datei mal SoundBoard.MasterVolume (die Gruppe „vorne“ spielt mit 1), allein und mit dem Freischalt-Klang ab
ChestRevealTiming.BurstTick. Braucht Python 3.12, ffmpeg und ffprobe im Pfad; kein Zufall außer den festen Seeds der Proben.

Aufruf (aus dem Repository-Stamm), danach die Prüfsummen neu schreiben:
    python -B tools/audio/kistenklang.py
    python tools/models/checksums.py
"""
import hashlib
import importlib.util
import io
import sys
import wave
from array import array
from math import log10, sin, sqrt, tanh, tau
from pathlib import Path
from random import Random

STAMM = Path(__file__).resolve().parents[2]
PROBE_A1 = STAMM / "design" / "proben" / "audio" / "truhe-astra-1640" / "runde-2"
PROBE_F3 = STAMM / "design" / "proben" / "audio" / "kisten-klaenge-astra-1310"
AUDIO = STAMM / "assets" / "audio"
NAMEN = ["common", "rare", "epic", "legendary", "vampiric"]
ANHEBUNG_DB = 7.0  # "truhe" der abgenommenen Lautstärke B (design/proben/audio/laut-1582)
MASTER = 0.7  # SoundBoard.MasterVolume
SCHLAEGE = [50 + 54 * stufe for stufe in range(5)]  # ChestRevealTiming.StrikeTick
BURST = [schlag + 36 for schlag in SCHLAEGE]  # ChestRevealTiming.BurstTick: letzter Schlag + 46 - 10
T = 735  # Abtastwerte je Tick
TOENE = (220, 261.625565, 293.664768, 329.627557, 440)  # Grundton des Balgzugs je Schlag
# SHA-256 der angenommenen Dateien mix-*.wav (Issue #1801, Runde 3), in der Reihenfolge der Stufen.
ANGENOMMEN = [
    "b4f1a9ab9785817fe02cc72f1213a8e4adbcbafed0b5a6590faf5050a2ec8e7d",
    "69a6597c2308c536cda120d98b1d13a14c1511a247ddf3526ba0aced3bcb1be5",
    "0c1ee3a558c90099648188f3a0aca39f8c75e8f7789c527ce0b0997fbca4f385",
    "756d0b4388086372fe1f2665cde080352a49655e7049390be20b8a61e1924cac",
    "cdb0ed63ea12394481094202df9c973911289690e68e186cc262f5d211063ffe",
]


def probe_laden():
    sys.dont_write_bytecode = True
    sys.path.insert(0, str(PROBE_F3))
    sys.path.insert(0, str(STAMM / "tools" / "audio"))
    spec = importlib.util.spec_from_file_location("kisten_bauen", PROBE_F3 / "bauen.py")
    modul = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(modul)
    return modul


def lesen(pfad):
    with wave.open(str(pfad)) as w:
        assert w.getparams()[:3] == (1, 2, 44100), pfad
        return array("h", w.readframes(w.getnframes()))


def als_wav(daten):
    """Die Bytes der WAV-Datei (mono, 44 100 Hz, 16 Bit)."""
    puffer = io.BytesIO()
    with wave.open(puffer, "wb") as w:
        w.setparams((1, 2, 44100, 0, "NONE", ""))
        w.writeframes(daten.tobytes())
    return puffer.getvalue()


def anheben_rein(daten):
    faktor = 10 ** (ANHEBUNG_DB / 20)
    werte = [round(v * faktor) for v in daten]
    spitze = max(map(abs, werte))
    if spitze > 32767:
        raise SystemExit(f"FEHLER: +{ANHEBUNG_DB} dB übersteuert ({db(spitze / 32768):+.2f} dBFS); Klang nicht geändert.")
    return array("h", werte)


def atemzuege(stufen):
    """(Tick des Schlags, Atem in Ticks, Stärke 1 bis 5) je Schlag: der Atem wird länger, vor dem letzten am längsten."""
    return [(SCHLAEGE[j], 29 if j == stufen - 1 else 14 + 3 * j, 5 if j == stufen - 1 else j + 1) for j in range(stufen)]


def atmen(spur, stufen):
    """Die Spur mit dem Balgzug vor jedem Schlag: die Tonhöhe steigt von 0,72 auf 1,0 des Tons, die Spur darunter wird
    weggedrückt, am Ende gleicher mittlerer Pegel wie vorher."""
    aus = [x / 32768 for x in spur]
    zufall = Random(1801)
    for (schlag, atem, staerke), hz in zip(atemzuege(stufen), TOENE):
        laenge = atem * T
        kraft = 1.3 * (.66 + .1 * staerke)
        wind = 0
        for i in range(laenge):
            u = i / laenge
            wind += .085 * (zufall.uniform(-1, 1) - wind)
            p = tau * hz * (laenge / 44100) * (.72 * u + .14 * u * u)
            huelle = u ** 1.3 * min(1, (laenge - i) / (.8 * T))
            a = schlag * T - laenge + i
            aus[a] = aus[a] * (1 - .85 * huelle) + kraft * huelle * (.13 * sin(p) + .068 * sin(2 * p) + .19 * wind)
    gewinn = sqrt(sum(x * x for x in spur) / sum(x * x for x in aus))

    def weich(x):
        return x if abs(x) < 26000 else (1 if x > 0 else -1) * (26000 + 6000 * tanh((abs(x) - 26000) / 6000))

    return array("h", (round(weich(x * gewinn)) for x in aus))


def enthuellungen():
    """Die fünf Dateien als Bytes; bricht ab, wenn eine nicht byte-gleich zur angenommenen ist."""
    dateien = []
    for stufe, (name, erwartet) in enumerate(zip(NAMEN, ANGENOMMEN)):
        grundlage = anheben_rein(lesen(PROBE_A1 / f"enthuellung-a1-{stufe + 1}.wav"))
        inhalt = als_wav(atmen(grundlage, stufe + 1))
        if hashlib.sha256(inhalt).hexdigest() != erwartet:
            raise SystemExit(f"FEHLER: die Enthüllung {name} weicht von der angenommenen Datei ab; nichts geschrieben.")
        dateien.append((AUDIO / f"kiste-enthuellung-{stufe + 1}-{name}.wav", inhalt))
    return dateien


def db(x):
    return 20 * log10(max(x, 1e-7))


def pegel(pfad):
    import pegel as p  # aus dem Probeordner
    x = p.decode(pfad)
    true = p.decode(pfad, 176400, "aresample=176400:filter_size=64:osf=flt")
    return db(max(map(abs, x))), db(max(map(abs, true)))


def im_spiel(enthuellung, frei, burst):
    """(Spitze allein, Spitze mit Freischalt-Klang ab burst) in dBFS, wie das Spiel sie mischt."""
    summe = list(enthuellung) + [0] * max(0, burst * T + len(frei) - len(enthuellung))
    for i, v in enumerate(frei, burst * T):
        summe[i] += v
    return tuple(db(max(map(abs, x)) / 32768 * MASTER) for x in (enthuellung, summe))


def main():
    b = probe_laden()
    ziele = []
    for ziel, inhalt in enthuellungen():
        ziel.write_bytes(inhalt)
        ziele.append(ziel)

    # F3 byte-gleich zur Vorlage.
    f3 = AUDIO / "kiste-freigeschaltet.wav"
    b.s.write_wav(f3, [b.unlocks()["f3"]])
    if f3.read_bytes() != (PROBE_F3 / "r6-frei-f3.wav").read_bytes():
        print("FEHLER: F3 weicht von der abgenommenen Vorlage ab.", file=sys.stderr)
        return 1
    # Erst nach dem Vergleich mit der Probe: lauter, wie im Spiel (Issue #1582).
    from lautstaerke import anheben_an_ort
    anheben_an_ort(f3)

    print("| Datei | Sekunden | Spitze dBFS | True Peak dBTP |")
    for ziel in [*ziele, f3]:
        n = len(lesen(ziel))
        spitze, wahr = pegel(ziel)
        print(f"| {ziel.name} | {n / 44100:.3f} ({n / T:.1f} Ticks) | {spitze:.2f} | {wahr:.2f} |")

    print("| Stufe | Spitze im Spiel dBFS | mit Freischalt-Klang dBFS |")
    frei = lesen(f3)
    for ziel, burst in zip(ziele, BURST):
        allein, mit = im_spiel(lesen(ziel), frei, burst)
        print(f"| {ziel.stem} | {allein:.2f} | {mit:.2f} |")
    return 0


if __name__ == "__main__":
    sys.exit(main())
