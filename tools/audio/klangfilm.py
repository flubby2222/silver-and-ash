#!/usr/bin/env python3
"""Film mit Ton aus Spielersicht (Issue #1559): legt die Tonspur aus den Klang-Meldungen eines Clips unter dessen Bilder.

    python tools/audio/klangfilm.py --meldungen kampf.csv --bilder tmp/film/kampf --aus kampf.mp4 [--ohne-musik]
    ... mehrere Szenen hintereinander: --meldungen und --bilder je einmal pro Szene, in gleicher Reihenfolge
    python tools/audio/klangfilm.py --meldungen kampf.csv --pegel skelett-ansage.wav      nur messen, kein Film

--bilder ist der Ordner mit frame-0000.png ... aus `--clip` (30 Bilder je Sekunde, ein Bild je zwei Ticks).
--meldungen ist eine Textdatei mit den Meldungen derselben Szene, Tick fuer Tick aus SoundCues: `dotnet run tools/clip-sounds.cs` schreibt sie (Zeilen
`C;Tick;Datei;Lautstaerke;Richtung;Stopp;Stimme;Ausblenden s;...` und `T;Ticks`; andere Zeilen werden uebergangen).

Nachgebildet ist, was SoundPlayer tut: Lautstaerke x Master 0,7, eine Stimme je Datei (ein neuer Einsatz schneidet den
alten ab), Stopp mit Ausblenden. Die Richtung ist nur angenaehert. Die Musik ist die der Katakomben. Nichts wird abgespielt.
"""
import argparse
import math
import subprocess
import sys
import tempfile
import wave
from array import array
from pathlib import Path

sys.path.append(str(Path(__file__).resolve().parents[1]))
import arbeitsordner  # noqa: E402,F401  temporary files go to tmp/t of this worktree (#1563)

REPO = Path(__file__).resolve().parents[2]
AUDIO = REPO / "assets" / "audio"
SR = 44100
MASTER = 0.7
MUSIK = "musik-katakomben.ogg"
REST = 0.631  # SoundBoard.RestVolume: gilt auch fuer die Musik des Laufs
_geladen = {}


def lies(name):
    if name not in _geladen:
        roh = subprocess.run(["ffmpeg", "-v", "error", "-i", str(AUDIO / name), "-ac", "1", "-ar", str(SR), "-f", "s16le", "-"],
                             capture_output=True, check=True, timeout=120).stdout
        _geladen[name] = array("h", roh)
    return _geladen[name]


def einsaetze(datei):
    """(Liste der Einsaetze, Ticks der Szene). Ein Einsatz: Name, Start s, Verstaerkung, Richtung, Ende s, Ausblenden s."""
    alle, offen, ticks = [], {}, 0
    for zeile in Path(datei).read_text(encoding="utf-8").splitlines():
        teile = zeile.split(";")
        if teile[0] == "T":
            ticks = int(teile[1])
        if teile[0] != "C":
            continue
        _, tick, name, laut, richtung, stopp, stimme, ausblenden = teile[:8]
        sek, stimme = int(tick) / 60.0, int(stimme)
        if stopp == "True":
            for (n, v), e in list(offen.items()):
                if n == name and stimme in (-1, v):
                    e["ende"], e["blende"] = sek, float(ausblenden)
                    del offen[(n, v)]
            continue
        if (name, stimme) in offen:
            offen[(name, stimme)].update(ende=sek, blende=0.0)
        e = {"name": name, "start": sek, "laut": float(laut) * MASTER, "richtung": float(richtung), "ende": None, "blende": 0.0}
        offen[(name, stimme)] = e
        alle.append(e)
    return alle, ticks


def spur(alle, laenge):
    links, rechts = array("f", bytes(4 * laenge)), array("f", bytes(4 * laenge))
    for e in alle:
        x, ab = lies(e["name"]), round(e["start"] * SR)
        ende = None if e["ende"] is None else round(e["ende"] * SR) - ab
        blende = round(e["blende"] * SR)
        gl = e["laut"] * min(1.0, 1.0 - e["richtung"]) / 32768.0
        gr = e["laut"] * min(1.0, 1.0 + e["richtung"]) / 32768.0
        for i in range(min(len(x), laenge - ab)):
            f = 1.0
            if ende is not None and i >= ende:
                if i >= ende + blende:
                    break
                f = 1.0 - (i - ende) / blende
            links[ab + i] += x[i] * gl * f
            rechts[ab + i] += x[i] * gr * f
    return links, rechts


def musik(laenge):
    x, g = lies(MUSIK), REST * MASTER / 32768.0
    s = array("f", (x[i % len(x)] * g for i in range(laenge)))
    return s, s


def db(kanaele, von, bis):
    q = [v * v for kanal in kanaele for v in kanal[max(0, von):bis]]
    return 10 * math.log10(sum(q) / max(1, len(q)) + 1e-12)


def pegel(alle, laenge, gesucht):
    """Je Einsatz von `gesucht` das lauteste 100-ms-Fenster der Datei im Mix gegen die uebrigen Klaenge und die Musik."""
    rest, mus = spur([e for e in alle if e["name"] != gesucht], laenge), musik(laenge)
    fenster = SR // 10
    print("Einsatz s | Pegel dBFS | gegen Musik dB | gegen uebrige Klaenge dB (dasselbe Fenster)")
    for e in (e for e in alle if e["name"] == gesucht):
        eigen = spur([e], laenge)
        ab = round(e["start"] * SR)
        von = max(range(ab, min(laenge - fenster, ab + len(lies(gesucht))), SR // 100), key=lambda v: db(eigen, v, v + fenster))
        a, m, r = (db(k, von, von + fenster) for k in (eigen, mus, rest))
        andere = "-" if r < -90 else f"{a - r:+.1f}"
        print(f"{e['start']:9.2f} | {a:10.1f} | {a - m:+14.1f} | {andere}")


def main():
    a = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    a.add_argument("--meldungen", action="append", required=True)
    a.add_argument("--bilder", action="append", default=[])
    a.add_argument("--aus")
    a.add_argument("--pegel", help="Klangdatei, deren Pegel im Mix gemessen wird")
    a.add_argument("--ohne-musik", action="store_true")
    o = a.parse_args()

    alle, start = [], 0.0
    for datei in o.meldungen:
        szene, ticks = einsaetze(datei)
        for e in szene:
            e["start"] += start
            e["ende"] = None if e["ende"] is None else e["ende"] + start
        alle += szene
        start += (ticks // 2 + 1) / 30.0  # so lange dauern die Bilder der Szene
    laenge = round(start * SR)

    if o.pegel:
        pegel(alle, laenge, o.pegel)
    if not o.aus:
        return
    if len(o.bilder) != len(o.meldungen):
        sys.exit("Je --meldungen ein --bilder.")

    links, rechts = spur(alle, laenge)
    if not o.ohne_musik:
        m = musik(laenge)[0]
        links = array("f", (v + w for v, w in zip(links, m)))
        rechts = array("f", (v + w for v, w in zip(rechts, m)))
    with tempfile.TemporaryDirectory() as ordner:
        wav = Path(ordner) / "ton.wav"
        with wave.open(str(wav), "wb") as w:
            w.setnchannels(2)
            w.setsampwidth(2)
            w.setframerate(SR)
            w.writeframes(array("h", (max(-32768, min(32767, round(v * 32767))) for paar in zip(links, rechts) for v in paar)).tobytes())
        liste = Path(ordner) / "bilder.txt"
        bilder = [b for ordner_b in o.bilder for b in sorted(Path(ordner_b).resolve().glob("frame-*.png"))]
        liste.write_text("".join(f"file '{b.as_posix()}'\nduration {1 / 30:.6f}\n" for b in bilder), encoding="utf-8")
        subprocess.run(["ffmpeg", "-y", "-v", "error", "-f", "concat", "-safe", "0", "-i", str(liste), "-i", str(wav), "-r", "30",
                        "-c:v", "libx264", "-preset", "veryfast", "-crf", "22", "-pix_fmt", "yuv420p", "-c:a", "aac", "-b:a", "192k",
                        "-threads", "2", "-shortest", o.aus], check=True, timeout=600)
    print(f"{o.aus}: {len(bilder)} Bilder, {len(alle)} Klaenge, {laenge / SR:.1f} s")


if __name__ == "__main__":
    main()
