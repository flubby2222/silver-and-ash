"""Schneidet mehrere Clip-Szenen (`--clip`) zu einem Film mit Überschriften und dem Ton des Spiels.

    dotnet run tools/clip-sounds.cs -- --out tmp/snd ghoul-leap-hit
    SilverAndAsh.Game.exe --clip ghoul-leap-hit --hidden --window 1280x720 --out tmp/clips
    python tools/audio/szenenfilm.py tmp/schnitt.txt --bilder tmp/clips --meldungen tmp/snd --aus tmp/film.mp4

Je Zeile der Schnittliste, mit Tabulator getrennt: `Szene, von Tick, bis Tick, Zeitlupe (1 = normal), Überschrift, Text`. Die Szenen müssen ein
Bild je Tick haben (FrameEvery 1). Zeitlupen laufen ohne Ton. Endet eine Szene auf `-side` und fehlt ihre Klang-Datei, gilt die der Szene ohne
`-side` (dieselben Ticks aus einer anderen Kamera); sie wird mit `--hell` aufgehellt. Breitere Bilder als 1280 schneidet `--ausschnitt` zu.
Braucht ffmpeg im PATH.
"""
import argparse
import subprocess
import tempfile
import wave
from array import array
from pathlib import Path

import klangfilm as klang

BREITE, HOEHE = 1280, 720
TICKS_JE_SEKUNDE = 60
SCHRIFT = r"fontfile='C\:/Windows/Fonts/arialbd.ttf'"


def schnittliste(datei):
    zeilen = [z.split("\t") for z in Path(datei).read_text(encoding="utf-8-sig").splitlines() if z.strip() and not z.startswith("#")]
    for z in zeilen:
        if len(z) != 6:
            raise SystemExit(f"Jede Zeile braucht sechs Felder: {z}")
    return [(s, int(von), int(bis), int(langsam), titel, text) for s, von, bis, langsam, titel, text in zeilen]


def teil(ziel, ordner, bild, von, bis, langsam, titel, text, vorweg):
    (ordner / "titel.txt").write_text(titel, encoding="utf-8")
    (ordner / "text.txt").write_text(text, encoding="utf-8")
    filter_ = (vorweg + f"drawtext={SCHRIFT}:textfile=titel.txt:x=(w-tw)/2:y=74:fontsize=30:fontcolor=white:box=1:boxcolor=black@0.6:boxborderw=8,"
               + f"drawtext={SCHRIFT}:textfile=text.txt:x=(w-tw)/2:y=120:fontsize=20:fontcolor=0xdddddd:box=1:boxcolor=black@0.6:boxborderw=6,"
               + f"fps={TICKS_JE_SEKUNDE}")
    subprocess.run(["ffmpeg", "-y", "-v", "error", "-threads", "2", "-framerate", str(TICKS_JE_SEKUNDE / langsam), "-start_number", str(von),
                    "-i", str(bild.resolve() / "frame-%04d.png"), "-frames:v", str((bis - von) * langsam), "-vf", filter_, "-c:v", "libx264",
                    "-preset", "medium", "-crf", "20", "-pix_fmt", "yuv420p", "-threads", "2", str(ziel)], check=True, cwd=ordner, timeout=900)


def klaenge(datei, von, bis, ab):
    """Die Einsätze der Szene zwischen den Ticks, im Film ab der Sekunde `ab`; was dann noch klingt, endet mit dem Schnitt."""
    beginn, ende = von / TICKS_JE_SEKUNDE, bis / TICKS_JE_SEKUNDE
    for e in klang.einsaetze(datei)[0]:
        if beginn <= e["start"] < ende:
            e["ende"] = min(ende if e["ende"] is None else e["ende"], ende) - beginn + ab
            e["blende"] = max(e["blende"], 0.03)
            e["start"] += ab - beginn
            yield e


def main():
    a = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    a.add_argument("schnitt")
    a.add_argument("--bilder", type=Path, required=True)
    a.add_argument("--meldungen", type=Path, required=True)
    a.add_argument("--aus", type=Path, required=True)
    a.add_argument("--hell", type=float, default=1.5, help="Gamma der Szenen auf -side")
    a.add_argument("--ausschnitt", default="1480:832:370:110", help="Breite:Höhe:x:y aus breiteren Bildern als 1280")
    o = a.parse_args()
    with tempfile.TemporaryDirectory() as ordner:
        ordner = Path(ordner)
        teile, einsaetze, sekunde = [], [], 0.0
        for szene, von, bis, langsam, titel, text in schnittliste(o.schnitt):
            bild = o.bilder / szene
            breit = int.from_bytes((bild / "frame-0000.png").read_bytes()[16:20], "big") > BREITE
            vorweg = (f"crop={o.ausschnitt},scale={BREITE}:{HOEHE}:flags=lanczos," if breit else "") + (
                f"eq=gamma={o.hell}," if szene.endswith("-side") else "")
            ziel = ordner / f"teil{len(teile):02}.mp4"
            teil(ziel, ordner, bild, von, bis, langsam, titel, text, vorweg)
            teile.append(ziel)
            if langsam == 1:
                meldung = o.meldungen / f"{szene}.csv"
                meldung = meldung if meldung.exists() else o.meldungen / f"{szene.removesuffix('-side')}.csv"
                einsaetze += klaenge(meldung, von, bis, sekunde)
            print(f"{sekunde:6.2f} s  {titel}")
            sekunde += (bis - von) * langsam / TICKS_JE_SEKUNDE
        laenge = round(sekunde * klang.SR)
        links, rechts = klang.spur(einsaetze, laenge)
        musik = klang.musik(laenge)[0]
        with wave.open(str(ordner / "ton.wav"), "wb") as w:
            w.setnchannels(2)
            w.setsampwidth(2)
            w.setframerate(klang.SR)
            w.writeframes(array("h", (max(-32768, min(32767, round(v * 32767))) for i in range(laenge)
                                      for v in (links[i] + musik[i], rechts[i] + musik[i]))).tobytes())
        (ordner / "liste.txt").write_text("".join(f"file '{t.name}'\n" for t in teile), encoding="utf-8")
        subprocess.run(["ffmpeg", "-y", "-v", "error", "-f", "concat", "-safe", "0", "-i", "liste.txt", "-i", "ton.wav", "-c:v", "copy", "-c:a", "aac",
                        "-b:a", "192k", "-shortest", str(o.aus.resolve())], check=True, cwd=ordner, timeout=900)


if __name__ == "__main__":
    main()
