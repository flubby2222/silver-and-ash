"""Steam-Screenshots aus dem laufenden Spiel aufnehmen (Issue #957).

Aufruf aus dem Repository, nach `dotnet build -c Debug src/SilverAndAsh.Game`:

    python tools/steam/screenshots.py <zielordner> [--groesse 1920x1080] [--exe <pfad>] nummer-name=szene ...
    python tools/steam/screenshots.py <zielordner> --liste <datei>      (je Zeile "name=szene", # ist Kommentar)

Jede Szene wird verborgen fotografiert (`--photo <szene> --hidden --window <groesse> --out <leer>`); kopiert wird das
Bild mit HUD (`<szene>-screen.png`) als `<zielordner>/<name>.png`. Nichts wird nachbearbeitet oder hineinmontiert.
Der Zwischenordner liegt neben dem Ziel und wird wieder entfernt.
"""

import argparse
import pathlib
import shutil
import subprocess
import sys
import tempfile

REPO = pathlib.Path(__file__).resolve().parents[2]
EXE = REPO / "src/SilverAndAsh.Game/bin/Debug/net10.0/SilverAndAsh.Game.exe"


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("ziel")
    parser.add_argument("paare", nargs="*", metavar="name=szene")
    parser.add_argument("--liste")
    parser.add_argument("--groesse", default="1920x1080")
    parser.add_argument("--exe", default=str(EXE))
    args = parser.parse_args()

    paare = list(args.paare)
    if args.liste:
        zeilen = pathlib.Path(args.liste).read_text(encoding="utf-8").splitlines()
        paare += [z.strip() for z in zeilen if z.strip() and not z.strip().startswith("#")]
    if not paare:
        parser.error("keine Bilder genannt (name=szene oder --liste)")

    exe = pathlib.Path(args.exe)
    if not exe.is_file():
        sys.exit(f"Spiel fehlt: {exe} (erst im Debug bauen)")

    ziel = pathlib.Path(args.ziel).resolve()
    ziel.mkdir(parents=True, exist_ok=True)
    fehler = 0
    with tempfile.TemporaryDirectory(dir=ziel.parent, prefix=".aufnahme-") as zwischen:
        for paar in paare:
            name, _, szene = paar.partition("=")
            ordner = pathlib.Path(zwischen) / name
            befehl = [str(exe), "--photo", szene, "--hidden", "--window", args.groesse, "--out", str(ordner)]
            lauf = subprocess.run(befehl, cwd=REPO, capture_output=True, text=True, timeout=600)
            bild = ordner / f"{szene}-screen.png"
            if lauf.returncode != 0 or not bild.is_file():
                print(f"FEHLER {name} ({szene}): {lauf.returncode} {lauf.stderr.strip()[-400:]}")
                fehler += 1
                continue
            shutil.copyfile(bild, ziel / f"{name}.png")
            print(f"OK {ziel / (name + '.png')}")
    sys.exit(1 if fehler else 0)


if __name__ == "__main__":
    main()
