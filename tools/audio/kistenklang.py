"""Kistenklänge: die Enthüllung je Stufe (Issue #1640) und der Freischalt-Klang (Issue #1340).

Es schreibt nach assets/audio/:
  kiste-enthuellung-1-common.wav bis kiste-enthuellung-5-vampiric.wav  Fassung a1 (Astra, abgenommen am 2026-12-25 mit „a1“):
      design/proben/audio/truhe-astra-1640/runde-2/enthuellung-a1-1.wav bis -5.wav, um 7 dB angehoben (Gruppe „vorne“,
      Issue #1582). Nur Verstärkung, kein Begrenzer: der Klang bleibt wie abgenommen. Reicht die Reserve nicht, bricht
      das Skript ab, statt abzuschneiden.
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
import importlib.util
import sys
import wave
from array import array
from math import log10
from pathlib import Path

STAMM = Path(__file__).resolve().parents[2]
PROBE_A1 = STAMM / "design" / "proben" / "audio" / "truhe-astra-1640" / "runde-2"
PROBE_F3 = STAMM / "design" / "proben" / "audio" / "kisten-klaenge-astra-1310"
AUDIO = STAMM / "assets" / "audio"
NAMEN = ["common", "rare", "epic", "legendary", "vampiric"]
ANHEBUNG_DB = 7.0  # "truhe" der abgenommenen Lautstärke B (design/proben/audio/laut-1582)
MASTER = 0.7  # SoundBoard.MasterVolume
BURST = [50 + 54 * stufe + 36 for stufe in range(5)]  # ChestRevealTiming.BurstTick: letzter Schlag + 46 - 10
T = 735  # Abtastwerte je Tick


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


def schreiben(pfad, daten):
    with wave.open(str(pfad), "wb") as w:
        w.setparams((1, 2, 44100, 0, "NONE", ""))
        w.writeframes(daten.tobytes())


def anheben_rein(daten):
    faktor = 10 ** (ANHEBUNG_DB / 20)
    werte = [round(v * faktor) for v in daten]
    spitze = max(map(abs, werte))
    if spitze > 32767:
        raise SystemExit(f"FEHLER: +{ANHEBUNG_DB} dB übersteuert ({db(spitze / 32768):+.2f} dBFS); Klang nicht geändert.")
    return array("h", werte)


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
    for stufe, name in enumerate(NAMEN):
        ziel = AUDIO / f"kiste-enthuellung-{stufe + 1}-{name}.wav"
        schreiben(ziel, anheben_rein(lesen(PROBE_A1 / f"enthuellung-a1-{stufe + 1}.wav")))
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
