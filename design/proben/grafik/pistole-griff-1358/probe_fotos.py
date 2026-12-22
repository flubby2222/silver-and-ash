"""Pistole #1358: Probe-Modell ins Spiel dieses Worktrees legen, bauen und Ich-Sicht fotografieren.

Aufruf (aus der Wurzel des Worktrees):
    python design/proben/grafik/pistole-griff-1358/probe_fotos.py <Ordner mit pistol.glb und pistol_hand.glb> <Ausgabeordner>

Kopiert die beiden glb nach assets/models (nur lokal, nie committen) und erneuert die Pruefsummen, sonst zeigt das Spiel
ein Rueckfall-Modell. PistolGrip und PistolGripShoulder stehen in src/SilverAndAsh.Core/Presentation/WeaponPose.cs.
"""
import shutil
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[4]
SZENEN = ("rest-blade-pistol", "pistol-recoil", "hud-reload-mid")


def main():
    if len(sys.argv) != 3:
        sys.exit(__doc__)
    quelle, ziel = Path(sys.argv[1]).resolve(), Path(sys.argv[2]).resolve()
    for name in ("pistol.glb", "pistol_hand.glb"):
        shutil.copy(quelle / name, ROOT / "assets/models" / name)
    subprocess.run([sys.executable, "tools/models/checksums.py"], cwd=ROOT, check=True, stdout=subprocess.DEVNULL)
    projekt = "src/SilverAndAsh.Game"
    subprocess.run(["dotnet", "build", projekt, "-c", "Debug", "-v", "q", "--nologo"], cwd=ROOT, check=True)
    for szene in SZENEN:
        aus = ziel / szene
        aus.mkdir(parents=True, exist_ok=True)
        subprocess.run(["dotnet", "run", "--project", projekt, "--no-build", "--", "--photo", szene, "--out", str(aus)],
                       cwd=ROOT, check=True, timeout=120, stdout=subprocess.DEVNULL)
    for bild in sorted(ziel.rglob("*.png")):
        print(bild)


if __name__ == "__main__":
    main()
