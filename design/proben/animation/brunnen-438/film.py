#!/usr/bin/env python3
"""Probe #438: der Film der drei Wuerfe (60 Bilder je Sekunde) mit dem Ton des Spiels. Nichts wird abgespielt.

    python -X utf8 design/proben/animation/brunnen-438/film.py --bilder tmp/clips --aus tmp/brunnen.mp4

tools/audio/klangfilm.py rechnet mit 30 Bildern je Sekunde und kennt keine Dauerschleifen; hier werden deshalb nur seine
Bausteine (Datei lesen, Stimmen mischen, Musik) benutzt. Lautstaerken wie im Spiel: kurze Klaenge 0,631, Wasser 0,631,
mal Abstand (Hearing.Mix: voll bis 2 m, Kruemmung 1,5), mal Master 0,7; die Schleife blendet in 0,4 s aus (LoopFader).
"""
import argparse
import math
import subprocess
import sys
import wave
from array import array
from pathlib import Path

HIER = Path(__file__).resolve().parent
REPO = HIER.parents[3]
sys.path.append(str(REPO / "tools" / "audio"))
import klangfilm as kf  # noqa: E402

# Ticks wie in WellRise / WellProbeScenes.
WURF, LANDUNG, STRAHL_AB, LICHT = 70, 22, 40, 52
SZENEN = [("well-miss", None, "Niete"), ("well-common", 0, "Treffer: Common"), ("well-vampiric", 4, "Treffer: Vampiric")]
NAH = 0.631 * 0.96


def abstand(tick):
    """Ohr bis Brunnenmitte (halbe Hoehe): Anlauf von 4 m auf 2,25 m ab Tick 8, gut 5 m/s."""
    weg = min(1.75, max(0, tick - 8) / 60.0 * 5.0)
    return math.hypot(4.0 - weg, 0.45)


def wasser(links, rechts, ab, ticks, stopp_tick):
    x = kf.lies("brunnen-wasser.wav")
    je_tick = kf.SR // 60
    pegel = 0.0
    for i in range(min(ticks * je_tick, len(links) - ab)):
        tick = i // je_tick
        if i % je_tick == 0:
            d = abstand(tick)
            voll = 0.631 * min(1.0, (1.0 - max(0.0, d - 2.0) / 6.0) ** 1.5)
            if stopp_tick is None or tick < stopp_tick:
                ziel = voll
            else:
                ziel = 0.0
            schritt = voll / (0.4 * 60)
            pegel = ziel if tick == 0 else max(ziel, pegel - schritt) if ziel < pegel else ziel
        v = x[i % len(x)] / 32768.0 * pegel * kf.MASTER
        links[ab + i] += v
        rechts[ab + i] += v


def main():
    a = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    a.add_argument("--bilder", required=True, help="Ordner mit den Szenen (je <szene>/<szene>/frame-0000.png)")
    a.add_argument("--aus", required=True)
    o = a.parse_args()

    wurzel = Path(o.bilder).resolve()
    teile, dauer = [], 0.0
    for name, stufe, titel in SZENEN:
        bilder = sorted((wurzel / name).rglob("frame-*.png"))
        if not bilder:
            sys.exit(f"keine Bilder fuer {name}")
        teile.append((name, stufe, titel, bilder, dauer))
        dauer += len(bilder) / 60.0

    laenge = round(dauer * kf.SR)
    einsaetze = []
    for name, stufe, _, bilder, start in teile:
        def einsatz(datei, tick):
            einsaetze.append({"name": datei, "start": start + tick / 60.0, "laut": NAH * kf.MASTER, "richtung": 0.0, "ende": None, "blende": 0.0})

        einsatz("brunnen-wurf.wav", WURF + LANDUNG)
        if stufe is not None:
            einsatz("brunnen-glueck.wav", WURF + LICHT)

    links, rechts = kf.spur(einsaetze, laenge)
    musik = kf.musik(laenge)[0]
    links = array("f", (v + m for v, m in zip(links, musik)))
    rechts = array("f", (v + m for v, m in zip(rechts, musik)))
    for _, stufe, _, bilder, start in teile:
        wasser(links, rechts, round(start * kf.SR), len(bilder), None if stufe is None else WURF + STRAHL_AB)

    arbeit = Path(o.aus).resolve().parent
    arbeit.mkdir(parents=True, exist_ok=True)
    wav = arbeit / "ton.wav"
    with wave.open(str(wav), "wb") as w:
        w.setnchannels(2)
        w.setsampwidth(2)
        w.setframerate(kf.SR)
        w.writeframes(array("h", (max(-32768, min(32767, round(v * 32767))) for paar in zip(links, rechts) for v in paar)).tobytes())

    liste = arbeit / "bilder.txt"
    liste.write_text("".join(f"file '{b.as_posix()}'\nduration {1 / 60:.8f}\n" for teil in teile for b in teil[3]), encoding="utf-8")
    schrift = "C\\:/Windows/Fonts/consola.ttf"
    zeilen = [f"scale=1280:720:flags=neighbor"]
    for _, _, titel, bilder, start in teile:
        ende = start + len(bilder) / 60.0
        zeilen.append(
            f"drawtext=fontfile='{schrift}':text='{titel.replace(':', chr(92) + ':')}':x=(w-tw)/2:y=26:fontsize=24:"
            f"fontcolor=white:box=1:boxcolor=black@0.6:boxborderw=8:enable='between(t,{start:.3f},{ende - 0.001:.3f})'")
    subprocess.run(["ffmpeg", "-y", "-v", "error", "-f", "concat", "-safe", "0", "-i", str(liste), "-i", str(wav),
                    "-vf", ",".join(zeilen), "-r", "60", "-c:v", "libx264", "-preset", "medium", "-crf", "20",
                    "-pix_fmt", "yuv420p", "-c:a", "aac", "-b:a", "192k", "-threads", "2", "-shortest", o.aus],
                   check=True, timeout=900)
    wav.unlink()
    liste.unlink()
    print(f"{o.aus}: {dauer:.1f} s, {Path(o.aus).stat().st_size / 1e6:.1f} MB")


if __name__ == "__main__":
    main()
