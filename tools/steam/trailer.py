"""Stummer Probeschnitt des Steam-Trailers (Issue #958): filmen und schneiden.

    python tools/steam/trailer.py film [name ...]   Clips aufnehmen (alle oder die genannten)
    python tools/steam/trailer.py blatt name [n]    Bildfolge eines Clips ansehen (jedes n-te Bild, 400 px breit)
    python tools/steam/trailer.py schnitt           probeschnitt.mp4 und szenenblatt.png bauen
    python tools/steam/trailer.py gifs              die zwei GIF-Entwürfe bauen

Voraussetzung: Debug-Build des Spiels mit den Szenen `trailer-*` (Commit "NICHT FÜR MAIN"), ffmpeg im Pfad und
Blender (Pfad über BLENDER, falls nicht im Pfad) für die eigene Schrift.
Die Aufnahme läuft mit --hidden: kein Fenster, kein Ton. Einzelbilder werden gleich nach jedem Film gelöscht.
Die Schnittliste steht unten als Tabelle; jeder Clip ist aus der Spielsimulation wiederholbar.
"""
import json
import os
import shutil
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
EXE = ROOT / "src/SilverAndAsh.Game/bin/Debug/net10.0/SilverAndAsh.Game.exe"
OUT = ROOT / "design/proben/steam/trailer-958"
ARBEIT = OUT / "arbeit"          # Zwischendateien, nicht eingecheckt
FPS = 30
FENSTER = os.environ.get("TRAILER_FENSTER", "1280x720")   # 1920x1080 für die Abgabe an Steam (rund doppelt so lang)

CLIPS = ["combo", "axe", "whip", "blunderbuss", "horde", "horde-b", "bats", "strong",
         "warden", "chest", "levelup", "portal", "gorm", "gorm-near"]

BLENDER = os.environ.get("BLENDER", "blender")
KAPSEL = ROOT / "store/steam/main_capsule.mp4"   # abgenommene animierte Hauptcapsule mit Logo

# (Clip, Start in Sekunden, Dauer in Sekunden, Titel im Szenenblatt)
SCHNITT = [
    ("combo", 1.0, 3.4, "KOMBO - SCHUSS UND KLINGE"),
    ("axe", 0.5, 1.5, "AXT"),
    ("whip", 1.1, 1.8, "PEITSCHE"),
    ("blunderbuss", 0.9, 1.1, "DONNERBUECHSE"),
    ("horde", 1.1, 2.0, "BUECHSE - GHUL BRENNT"),
    ("horde-b", 2.4, 1.8, "STARKE GHULE"),
    ("bats", 0.5, 1.6, "FLEDERMAEUSE"),
    ("strong", 1.3, 2.0, "UEBERZAHL"),
    ("warden", 0.3, 2.3, "GRUFTWAECHTER"),
    ("chest", 2.0, 4.2, "BEUTE AUS DER TRUHE"),
    ("levelup", 0.0, 1.3, "STUFENAUFSTIEG"),
    ("portal", 0.7, 2.4, "TOR ZUM BOSS"),
    ("gorm-near", 0.6, 3.2, "GORM"),
]

ENDE = 3.0          # Endkarte aus der Hauptcapsule, in Sekunden
CRF = 28            # Probeschnitt: klein, das oeffentliche Repository vergisst nichts

# (Dateiname, Zeile unter dem Bild); Datum nur aus ADR 0013, sonst offen
GIFS = [("demo", "FREE DEMO - MID-MAY 2027"), ("release", "FULL RELEASE - DATE TBA")]
GIF_BREITE, GIF_BILD_HOEHE, GIF_BAND, GIF_FPS, GIF_FARBEN = 616, 354, 62, 10, 128


def ffmpeg(*args):
    subprocess.run(["ffmpeg", "-hide_banner", "-loglevel", "error", "-y", *map(str, args)], check=True)


def film(namen):
    ARBEIT.mkdir(parents=True, exist_ok=True)
    for name in namen:
        ziel = ARBEIT / "bilder"
        shutil.rmtree(ziel, ignore_errors=True)
        lauf = subprocess.run([str(EXE), "--clip", f"trailer-{name}", "--hidden", "--window", FENSTER,
                               "--out", str(ziel)], cwd=ROOT, capture_output=True, text=True, timeout=900)
        ordner = ziel / f"trailer-{name}"
        if lauf.returncode != 0 or not ordner.is_dir():
            print(name, "FEHLER", lauf.returncode, lauf.stdout[-2000:], lauf.stderr[-2000:])
            continue
        anzahl = len(list(ordner.glob("frame-*.png")))
        ffmpeg("-framerate", FPS, "-i", ordner / "frame-%04d.png", "-c:v", "libx264", "-preset", "medium",
               "-crf", "14", "-pix_fmt", "yuv420p", ARBEIT / f"{name}.mp4")
        shutil.rmtree(ziel)
        print(name, anzahl, "Bilder", f"{anzahl / FPS:.1f} s", flush=True)


def blatt(name, schritt=10):
    ziel = ARBEIT / f"blatt-{name}.png"
    anzahl = int(subprocess.run(["ffprobe", "-v", "error", "-select_streams", "v", "-count_packets",
                                 "-show_entries", "stream=nb_read_packets", "-of", "csv=p=0",
                                 str(ARBEIT / f"{name}.mp4")], capture_output=True, text=True).stdout.strip())
    bilder = (anzahl + schritt - 1) // schritt
    ffmpeg("-i", ARBEIT / f"{name}.mp4", "-vf",
           f"select=not(mod(n\\,{schritt})),scale=400:-2,tile=4x{(bilder + 3) // 4}:padding=4:color=white",
           "-frames:v", "1", ziel)
    print(ziel, "Bild k = Sekunde", f"k*{schritt / FPS:.2f}")


def baender(auftraege):
    liste = ARBEIT / "auftraege.json"
    liste.write_text(json.dumps(auftraege), encoding="utf-8")
    subprocess.run([BLENDER, "--background", "--factory-startup", "--python-exit-code", "1", "--python",
                    str(ROOT / "tools/steam/textband.py"), "--", "--auftraege", str(liste)],
                   check=True, capture_output=True)


def schnitt():
    ARBEIT.mkdir(parents=True, exist_ok=True)
    breite, hoehe = map(int, FENSTER.split("x"))
    teile = []
    for i, (clip, start, dauer, _) in enumerate(SCHNITT):
        teile.append(ARBEIT / f"teil-{i:02d}.mp4")
        ffmpeg("-ss", start, "-i", ARBEIT / f"{clip}.mp4", "-frames:v", round(dauer * FPS), "-c:v", "libx264",
               "-crf", "14", "-pix_fmt", "yuv420p", teile[-1])
    teile.append(ARBEIT / "teil-ende.mp4")
    ffmpeg("-i", KAPSEL, "-frames:v", round(ENDE * FPS), "-vf",
           f"scale={breite}:{hoehe}:force_original_aspect_ratio=increase:flags=lanczos,crop={breite}:{hoehe},"
           f"setsar=1,fade=t=in:d=0.3", "-r", FPS, "-c:v", "libx264", "-crf", "14", "-pix_fmt", "yuv420p", teile[-1])
    liste = ARBEIT / "teile.txt"
    liste.write_text("".join(f"file '{t.name}'\n" for t in teile), encoding="utf-8")
    film_aus = OUT / "probeschnitt.mp4"
    ffmpeg("-f", "concat", "-safe", "0", "-i", liste, "-an", "-c:v", "libx264", "-preset", "slow", "-crf", CRF,
           "-pix_fmt", "yuv420p", "-movflags", "+faststart", film_aus)
    szenenblatt()
    gesamt = sum(d for _, _, d, _ in SCHNITT) + ENDE
    print(film_aus, f"{gesamt:.1f} s", f"{film_aus.stat().st_size / 1e6:.1f} MB")


def szenenblatt(spalten=3):
    """Je Szene das mittlere Bild, 400 px breit, darunter Sekunden und Titel."""
    szenen = [(ARBEIT / f"teil-{i:02d}.mp4", d, t) for i, (_, _, d, t) in enumerate(SCHNITT)]
    szenen.append((ARBEIT / "teil-ende.mp4", ENDE, "NAME"))
    auftraege, von = [], 0.0
    for i, (teil, dauer, titel) in enumerate(szenen):
        roh = ARBEIT / f"szene-{i:02d}.png"
        ffmpeg("-ss", dauer / 2, "-i", teil, "-frames:v", "1", "-vf", "scale=400:-2", roh)
        auftraege.append(dict(aus=str(ARBEIT / f"feld-{i:02d}.png"), bild=str(roh), breite=400, hoehe=34,
                              text=f"{von:.1f}-{von + dauer:.1f} S  {titel}"))
        von += dauer
    baender(auftraege)
    zeilen = (len(szenen) + spalten - 1) // spalten
    ffmpeg("-framerate", "1", "-i", ARBEIT / "feld-%02d.png", "-vf",
           f"tile={spalten}x{zeilen}:padding=6:margin=6:color=white", "-frames:v", "1", OUT / "szenenblatt.png")


def gifs():
    ARBEIT.mkdir(parents=True, exist_ok=True)
    baender([dict(aus=str(ARBEIT / f"band-{name}.png"), breite=GIF_BREITE, hoehe=GIF_BAND, text=text)
             for name, text in GIFS])
    for name, _ in GIFS:
        ziel = OUT / f"gif-{name}.gif"
        ffmpeg("-i", KAPSEL, "-i", ARBEIT / f"band-{name}.png", "-filter_complex",
               f"[0:v]fps={GIF_FPS},scale={GIF_BREITE}:{GIF_BILD_HOEHE}:flags=lanczos,"
               f"pad={GIF_BREITE}:{GIF_BILD_HOEHE + GIF_BAND}[bild];[bild][1:v]overlay=0:{GIF_BILD_HOEHE},"
               f"split[a][b];[a]palettegen=max_colors={GIF_FARBEN}:stats_mode=diff[p];"
               f"[b][p]paletteuse=dither=bayer:bayer_scale=4:diff_mode=rectangle", "-loop", "0", ziel)
        print(ziel, f"{ziel.stat().st_size / 1e6:.2f} MB")


if __name__ == "__main__":
    befehl, rest = sys.argv[1], sys.argv[2:]
    if befehl == "film":
        film(rest or CLIPS)
    elif befehl == "blatt":
        blatt(rest[0], int(rest[1]) if len(rest) > 1 else 10)
    elif befehl == "schnitt":
        schnitt()
    elif befehl == "gifs":
        gifs()
    else:
        raise SystemExit(__doc__)
