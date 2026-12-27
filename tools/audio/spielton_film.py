#!/usr/bin/env python3
"""Hoerprobenfilm aus einer Liste von Toneinsaetzen (Issue #1535): je Abschnitt eine Karte mit Bildern, waehrend jedes
Klangs steht sein Name im Bild. Die Einsaetze und Pegel kommen von aussen, am besten aus `SoundCues` eines echten
Ablaufs, damit der Film den Spielmix zeigt.

    python tools/audio/spielton_film.py tmp/film.json tmp/film.mp4

JSON (Pfade relativ zur JSON-Datei oder absolut, Zeiten in Sekunden ab Abschnittsbeginn, `pegel` = Faktor auf die Datei):

    {"fuss": "Issue #1535",
     "musik": {"datei": "musik.ogg", "pegel": 0.44},                       (wahlweise, laeuft durchgehend)
     "abschnitte": [{"titel": "...", "unter": "...", "farbe": "0x2f3f5c",
                     "bilder": [{"datei": "a.png", "crop": "w:h:x:y"}],     (crop wahlweise)
                     "laenge": 5.0,
                     "klaenge": [{"t": 0.5, "datei": "x.wav", "pegel": 0.44, "name": "Stein 1"}]}]}

Braucht ffmpeg im PATH. Schreibt nichts als den Film (Zwischendateien in tmp/t des Worktrees) und nennt die
Spitze der Mischung sowie die Zeit jedes Abschnitts.
"""
import os as _os, sys as _sys; _sys.path.append(_os.path.join(_os.path.dirname(_os.path.abspath(__file__)), ".."))
import arbeitsordner  # noqa: E402,F401  temporary files go to tmp/t of this worktree (#1563)
import json
import math
import subprocess
import sys
import tempfile
import wave
from array import array
from pathlib import Path

SR, FPS = 44100, 30
FONT = r"C\:/Windows/Fonts/arialbd.ttf"
BREITE, HOEHE, BILDHOEHE = 854, 480, 320


def ffmpeg(ordner, *args):
    subprocess.run(["ffmpeg", "-y", "-hide_banner", "-nostdin", "-loglevel", "error", "-threads", "2", *args],
                   check=True, cwd=ordner, timeout=900)


def lese(pfad, ordner):
    """Mono-Werte -1..1; alles andere als Mono-16-bit-44,1-kHz-WAV wandelt ffmpeg zuerst."""
    try:
        with wave.open(str(pfad), "rb") as w:
            passt = (w.getframerate(), w.getnchannels(), w.getsampwidth()) == (SR, 1, 2)
            roh = w.readframes(w.getnframes()) if passt else None
    except wave.Error:
        roh = None
    if roh is None:
        ziel = Path(ordner) / "gewandelt.wav"
        ffmpeg(ordner, "-i", str(Path(pfad).resolve()), "-ar", str(SR), "-ac", "1", "-c:a", "pcm_s16le", str(ziel))
        with wave.open(str(ziel), "rb") as w:
            roh = w.readframes(w.getnframes())
    return [v / 32768 for v in array("h", roh)]


def karte(ordner, nr, abschnitt, bilder, fuss):
    """Ein Standbild: Kopfleiste mit Titel und Unterzeile, darunter die Bilder nebeneinander, unten die Fusszeile."""
    ein, kette = [], ""
    breite = min(BREITE // max(1, len(bilder)), 560)
    for i, (datei, crop) in enumerate(bilder):
        ein += ["-i", str(datei)]
        schnitt = f"crop={crop}," if crop else ""
        kette += (f"[{i}:v]{schnitt}scale={breite}:{BILDHOEHE}:force_original_aspect_ratio=decrease:flags=neighbor,"
                  f"pad={breite}:{BILDHOEHE}:(ow-iw)/2:(oh-ih)/2:color=0x100a14,eq=gamma=1.45[p{i}];")
    if not bilder:
        kette = f"color=c=0x100a14:s={BREITE}x{BILDHOEHE}[b];"
    elif len(bilder) == 1:
        kette += "[p0]null[b];"
    else:
        kette += "".join(f"[p{i}]" for i in range(len(bilder))) + f"hstack=inputs={len(bilder)}[b];"
    for name, text in (("t", abschnitt["titel"]), ("u", abschnitt.get("unter", "")), ("f", fuss)):
        (Path(ordner) / f"{name}{nr}.txt").write_text(text, encoding="utf-8")
    kette += (f"color=c=0x2c2733:s={BREITE}x{HOEHE}[g];[g][b]overlay=(W-w)/2:78,"
              f"drawbox=x=0:y=0:w={BREITE}:h=74:color={abschnitt.get('farbe', '0x2f3f5c')}:t=fill,"
              f"drawtext=expansion=none:fontfile='{FONT}':textfile=t{nr}.txt:fontcolor=white:fontsize=28:x=18:y=10,"
              f"drawtext=expansion=none:fontfile='{FONT}':textfile=u{nr}.txt:fontcolor=0xe8e0d0:fontsize=18:x=18:y=48,"
              f"drawtext=expansion=none:fontfile='{FONT}':textfile=f{nr}.txt:fontcolor=0xb8b0c0:fontsize=15:x=18:y=458")
    ffmpeg(ordner, *ein, "-filter_complex", kette, "-frames:v", "1", f"k{nr}.png")
    return f"k{nr}.png"


def main(quelle, ziel):
    quelle, ziel = Path(quelle).resolve(), Path(ziel).resolve()
    plan = json.loads(quelle.read_text(encoding="utf-8-sig"))
    pfad = lambda p: Path(p) if Path(p).is_absolute() else quelle.parent / p
    with tempfile.TemporaryDirectory(dir=arbeitsordner.ORDNER) as ordner:
        ton, teile, marken, felder = [], [], [], []
        gelesen = {}
        for nr, abschnitt in enumerate(plan["abschnitte"]):
            bilder = [(pfad(b["datei"]).resolve(), b.get("crop")) for b in abschnitt.get("bilder", [])]
            anfang = len(ton) / SR
            bildzahl = math.ceil(abschnitt["laenge"] * FPS)
            puffer = [0.0] * (bildzahl * SR // FPS)
            for klang in abschnitt["klaenge"]:
                datei = pfad(klang["datei"])
                if datei not in gelesen:
                    gelesen[datei] = lese(datei, ordner)
                ab = round(klang["t"] * SR)
                for i, v in enumerate(gelesen[datei][:len(puffer) - ab]):
                    puffer[ab + i] += v * klang["pegel"]
                von = anfang + klang["t"]
                if klang.get("name"):      # ohne Namen: nur Ton (etwa ein Stueck Musik unter einem Abschnitt)
                    felder.append((von, von + max(0.35, len(gelesen[datei]) / SR), klang["name"]))
            ton += puffer
            teile.append((karte(ordner, nr, abschnitt, bilder, plan.get("fuss", "")), bildzahl))
            marken.append((anfang, abschnitt["titel"]))

        if musik := plan.get("musik"):
            bett = lese(pfad(musik["datei"]), ordner)
            for i in range(len(ton)):
                ton[i] += bett[i % len(bett)] * musik["pegel"]
        spitze = max(map(abs, ton))
        with wave.open(str(Path(ordner) / "ton.wav"), "wb") as w:
            w.setparams((1, 2, SR, 0, "NONE", ""))
            w.writeframes(array("h", (max(-32767, min(32767, round(v * 32767))) for v in ton)).tobytes())

        # Waehrend eines Klangs: gelbes TON-Feld und sein Name; gleichzeitige Namen stehen untereinander.
        zeilen = []
        kette = "".join(f"[{i}:v]" for i in range(len(teile))) + f"concat=n={len(teile)}:v=1:a=0"
        for i, (von, bis, name) in enumerate(felder):
            reihe = next((r for r, ende in enumerate(zeilen) if ende <= von), len(zeilen))
            zeilen[reihe:reihe + 1] = [bis]
            (Path(ordner) / f"n{i}.txt").write_text(f"TON  {name}", encoding="utf-8")
            kette += (f",drawtext=expansion=none:fontfile='{FONT}':textfile=n{i}.txt:fontcolor=black:box=1:boxcolor=0xe0a020:"
                      f"boxborderw=7:fontsize=19:x=w-tw-22:y={404 - 34 * reihe}:enable='between(t,{von:.3f},{bis:.3f})'")
        kette += ",format=yuv420p[v]"
        ein = [a for k, n in teile for a in ("-loop", "1", "-framerate", str(FPS), "-t", f"{n / FPS:.6f}", "-i", k)]
        ffmpeg(ordner, *ein, "-i", "ton.wav", "-filter_complex", kette, "-map", "[v]", "-map", f"{len(teile)}:a",
               "-c:v", "libx264", "-preset", "medium", "-crf", "20", "-c:a", "aac", "-b:a", "192k",
               "-movflags", "+faststart", "-shortest", str(ziel))

    print(f"{ziel}: {len(ton) / SR:.1f} s, Spitze der Mischung {20 * math.log10(spitze + 1e-12):.1f} dBFS")
    for t, titel in marken:
        print(f"  ab {t:5.1f} s  {titel}")


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    if len(sys.argv) != 3:
        sys.exit(__doc__)
    main(sys.argv[1], sys.argv[2])
