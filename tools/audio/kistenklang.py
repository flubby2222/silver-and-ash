"""Kistenklänge (Issue #1340): Fassung B2 der Enthüllung je Stufe und der Freischalt-Klang F3 der Hörprobe #1310.

Das Skript kopiert die Synthese nicht, es lädt sie aus dem Probestück design/proben/audio/kisten-klaenge-astra-1310/bauen.py
(Funktionen velvet, stroke, fracture, flashes, fanfare, unlocks, Tabellen BEATS, NAMES) und mischt die Spuren genau wie
fifth() und sixth() dort: Deckel, schneller Lauf, Blitzfolge, fünf weiche Schläge und die B2-Fanfare als Fundklang; der
Splitterklang (Runde 5) entfällt, wie von F3 gewollt. Es schreibt nach assets/audio/:
  kiste-enthuellung-1-common.wav bis kiste-enthuellung-5-vampiric.wav  die Mischung ab dem Tick, in dem der Deckel offen ist
  kiste-freigeschaltet.wav                                             F3, byte-gleich zur abgenommenen Vorlage r6-frei-f3.wav
Die Probe zählt ab F (Tick 0, Deckel ab Tick 0 offen bewegt, ganz offen bei Tick 24 = Chest.LidTicks); das Spiel startet die
Enthüllung erst, wenn der Deckel offen ist (ChestRevealStarted). Darum beginnen die Enthüllungsdateien bei Tick 24 der
Mischung, mit 3 ms Einblendung gegen ein Knacken am Schnitt. Der erste Schlag liegt dann bei Tick 50 nach dem Ereignis
(ChestRevealTiming.FirstStrike), alle weiteren im Abstand von 54 Ticks wie in der Probe.
Danach prüft es Vampiric gegen die abgenommene Probe r6-ablauf-5-fund-vampiric-f3.wav (ohne F3 muss sie bis auf 16-Bit-Rundung
übereinstimmen) und druckt Spitzenpegel (Samples und True Peak, 4-fach überabgetastet) je Datei. Braucht Python 3.12, ffmpeg
und ffprobe im Pfad; kein Zufall außer den festen Seeds der Probe.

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
PROBE = STAMM / "design" / "proben" / "audio" / "kisten-klaenge-astra-1310"
AUDIO = STAMM / "assets" / "audio"
START_TICK = 24  # Chest.LidTicks: Deckel ganz offen, Beginn der Enthüllung im Spiel
FADE_IN_MS = 3
LAENGEN = [242, 296, 350, 404, 518]  # Ticks der Mischungen je Stufe wie in der Probe


def probe_laden():
    sys.dont_write_bytecode = True
    sys.path.insert(0, str(PROBE))
    sys.path.insert(0, str(STAMM / "tools" / "audio"))
    spec = importlib.util.spec_from_file_location("kisten_bauen", PROBE / "bauen.py")
    modul = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(modul)
    return modul


def mischung(b, stufe):
    """B2-Mischung der Stufe (0 = Common bis 4 = Vampiric) ab F, ohne Splitterklang; Zeilen wie fifth() der Probe."""
    s, T = b.s, b.T
    deckel = s.finish(s.fade_edges(s.svf(b.fracture(False), 1600), 14, 80), -16)
    schlaege = [b.velvet(j, b.stroke(j, True), False) for j in range(4)]
    letzter = b.velvet(stufe, b.stroke(stufe, True), True)
    import runde4  # aus dem Probeordner, siehe probe_laden
    mix = s.zeros(LAENGEN[stufe] * T)
    s.add_into(mix, deckel)
    s.add_into(mix, runde4.run(b.BEATS, T, stufe))
    s.add_into(mix, s.finish(s.svf(b.flashes(stufe), 1350), -29), 12 * T)
    for beat, schlag in zip(b.BEATS, schlaege[:stufe] + [letzter]):
        s.add_into(mix, schlag, beat * T)
    s.add_into(mix, b.fanfare(), (b.BEATS[stufe] + 26) * T)
    assert max(map(abs, mix)) < s.lin(-12)
    return mix


def ab_start(b, mix):
    s = b.s
    teil = mix[START_TICK * b.T:]
    einblenden = round(s.SR * FADE_IN_MS / 1000)
    for i in range(einblenden):
        teil[i] *= i / einblenden
    return teil


def lesen(pfad):
    with wave.open(str(pfad)) as w:
        assert w.getparams()[:3] == (1, 2, 44100), pfad
        return array("h", w.readframes(w.getnframes()))


def db(x):
    return 20 * log10(max(x, 1e-7))


def pegel(pfad):
    import pegel as p  # aus dem Probeordner
    x = p.decode(pfad)
    true = p.decode(pfad, 176400, "aresample=176400:filter_size=64:osf=flt")
    return db(max(map(abs, x))), db(max(map(abs, true)))


def main():
    b = probe_laden()
    s = b.s
    ziele = []
    mischungen = []
    for stufe, name in enumerate(b.NAMES):
        mix = mischung(b, stufe)
        mischungen.append(mix)
        ziel = AUDIO / f"kiste-enthuellung-{stufe + 1}-{name}.wav"
        s.write_wav(ziel, [ab_start(b, mix)])
        ziele.append(ziel)

    # Vampiric gegen die Probe: Ablauf mit F3 minus F3 muss die Mischung sein (bis auf 16-Bit-Rundung).
    probe = lesen(PROBE / "r6-ablauf-5-fund-vampiric-f3.wav")
    frei = lesen(PROBE / "r6-frei-f3.wav")
    schnitt = 366 * b.T
    groesste = 0
    for i, v in enumerate(mischungen[4]):
        erwartet = probe[i] - (frei[i - schnitt] if 0 <= i - schnitt < len(frei) else 0)
        groesste = max(groesste, abs(round(v * 32767) - erwartet))
    print(f"Vampiric gegen Probe r6 (ohne F3): größte Abweichung {groesste} LSB")
    assert groesste <= 2, "Mischung weicht von der abgenommenen Probe ab"

    # F3 byte-gleich zur Vorlage.
    f3 = AUDIO / "kiste-freigeschaltet.wav"
    s.write_wav(f3, [b.unlocks()["f3"]])
    if f3.read_bytes() != (PROBE / "r6-frei-f3.wav").read_bytes():
        print("FEHLER: F3 weicht von der abgenommenen Vorlage ab.", file=sys.stderr)
        return 1
    ziele.append(f3)

    # Erst nach den Vergleichen mit den Proben: lauter, wie im Spiel (Issue #1582).
    sys.path.insert(0, str(STAMM / "tools" / "audio"))
    from lautstaerke import anheben_an_ort
    for ziel in ziele:
        anheben_an_ort(ziel)

    print("| Datei | Sekunden | Spitze dBFS | True Peak dBTP |")
    for ziel in ziele:
        n = len(lesen(ziel))
        spitze, wahr = pegel(ziel)
        print(f"| {ziel.name} | {n / 44100:.3f} ({n / 735:.1f} Ticks) | {spitze:.2f} | {wahr:.2f} |")
    return 0


if __name__ == "__main__":
    sys.exit(main())
