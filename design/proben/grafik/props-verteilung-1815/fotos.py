"""Bilder einer Raumvorlage aus Spielersicht, vorher und nachher mit derselben Kamera (Issue #1815).

Braucht eine gebaute Kopie des Spiels mit freier Kamera; src/ im Repository bleibt unberuehrt:
  mkdir -p tmp/kopie && git archive HEAD src assets tools Directory.Build.props global.json .editorconfig | tar -x -C tmp/kopie
  git apply --directory=tmp/kopie design/proben/grafik/props-verteilung-1815/freie-kamera.patch
  (cd tmp/kopie && dotnet build src/SilverAndAsh.Game -m:2 -p:TreatWarningsAsErrors=false)

  python design/proben/grafik/props-verteilung-1815/fotos.py <kopie> <ausgabeordner> <stand>=<raeume-ordner> [...] [--nur name,name]

Kameras: Auge (x, z) und Ziel (x, y, z) in Metern ab der Ecke der Vorlage, die Aussenwand mitgezaehlt.
"""
import os
import shutil
import subprocess
import sys

KAMERAS = {
    "l-hall-lager": ("combat/l-hall", (8.5, 9.5), (2.6, -0.9, 5)),
    "l-hall-wache": ("combat/l-hall", (7.4, 20), (3.2, -0.7, 25)),
    "pillars-lager": ("combat/pillars", (22.8, 9.4), (24.4, -0.8, 3.4)),
    "pillars-urnen": ("combat/pillars", (8.4, 19.2), (3, -0.8, 21)),
    "niches-urnen": ("combat/niches", (20.6, 9.4), (20.2, -0.8, 4.5)),
    "niches-lager": ("combat/niches", (9.2, 21), (3.4, -0.8, 25)),
    "t-crossing-urnen": ("combat/t-crossing", (16, 8.4), (16, -0.8, 2)),
    "t-crossing-wache": ("combat/t-crossing", (15.5, 18.7), (20.8, -0.6, 20.9)),
    "t-crossing-lager": ("combat/t-crossing", (16.6, 18.8), (11, -0.8, 19.8)),
    "crypt": ("treasure/crypt", (9.6, 7), (15, -0.6, 7)),
    "alcoves": ("treasure/alcoves", (11, 10.6), (3, -0.8, 10.4)),
    "shrine": ("secret/shrine", (2.6, 7), (12, 0.9, 7)),
    "vault": ("treasure/vault", (7, 2.6), (7, 0.6, 8)),
}


def main():
    argumente = sys.argv[1:]
    nur = None
    if "--nur" in argumente:
        i = argumente.index("--nur")
        nur = argumente[i + 1].split(",")
        del argumente[i:i + 2]
    kopie, ziel = os.path.abspath(argumente[0]), os.path.abspath(argumente[1])
    exe = os.path.join(kopie, "src", "SilverAndAsh.Game", "bin", "Debug", "net10.0", "SilverAndAsh.Game.exe")
    os.makedirs(ziel, exist_ok=True)
    for name, (raum, auge, blick) in KAMERAS.items():
        if nur and name not in nur:
            continue
        for stand, quelle in (a.split("=", 1) for a in argumente[2:]):
            ordner = os.path.join(ziel, "roh", f"{name}-{stand}")
            shutil.rmtree(ordner, ignore_errors=True)
            umgebung = dict(os.environ, PROBE_EYE=f"{auge[0]:g},{auge[1]:g}:{blick[0]:g},{blick[1]:g},{blick[2]:g}")
            lauf = subprocess.run([exe, "--room", os.path.abspath(os.path.join(quelle, raum + ".txt")), "--no-enemies", "--photo",
                                   "entrance", "--hidden", "--window", "854x480", "--out", ordner],
                                  env=umgebung, capture_output=True, timeout=120)
            bild = os.path.join(ordner, f"room-{raum.replace('/', '-')}.png")
            if not os.path.isfile(bild):
                raise SystemExit(f"kein Bild: {name} {stand}\n" + lauf.stdout.decode(errors="replace")[-1500:])
            shutil.move(bild, os.path.join(ziel, f"{name}-{stand}.png"))
            shutil.rmtree(ordner)
            print("Bild", name, stand)
    shutil.rmtree(os.path.join(ziel, "roh"), ignore_errors=True)


main()
