#!/usr/bin/env python3
"""Nimmt die Bilder und die Spiel-Ereignisse der Uebergangs-Proben auf (Issue #1208), Debug-Build, verborgenes Fenster.

    python -X utf8 design/proben/audio/musikuebergang-1208/aufnehmen.py --ziel tmp/clip

Voraussetzung: dotnet build src/SilverAndAsh.Game (Debug). Nichts ist zu hoeren (--hidden, Clip-Modus).
"""
import argparse
import os
import shutil
import subprocess
from pathlib import Path

HIER = Path(__file__).resolve().parent
REPO = HIER.parents[3]
B, H = 960, 540


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("--ziel", required=True)
    o = p.parse_args()
    ziel = Path(o.ziel).resolve()
    bau = ziel / "hookbuild"
    bau.mkdir(parents=True, exist_ok=True)
    for name in ("StartupHook.cs", "mu.csproj"):
        shutil.copy(HIER / name, bau / name)
    env = dict(os.environ, UseSharedCompilation="false")
    core = REPO / "src" / "SilverAndAsh.Core" / "bin" / "Debug" / "net10.0" / "SilverAndAsh.Core.dll"
    r = subprocess.run(["dotnet", "build", str(bau / "mu.csproj"), "-m:2", "-nodeReuse:false", f"-p:CoreDll={core}",
                        "-o", str(ziel / "hook")], env=env, capture_output=True, text=True, encoding="utf-8",
                       errors="replace", timeout=600)
    if r.returncode:
        raise SystemExit("Hook-Bau gescheitert:\n" + r.stdout[-3000:])
    env["DOTNET_STARTUP_HOOKS"] = str(ziel / "hook" / "Uebergang.dll")
    exe = REPO / "src" / "SilverAndAsh.Game" / "bin" / "Debug" / "net10.0" / "SilverAndAsh.Game.exe"
    for szene in ("mu-ruhe", "mu-kampf"):
        shutil.rmtree(ziel / szene, ignore_errors=True)
        r = subprocess.run([str(exe), "--clip", szene, "--hidden", "--window", f"{B}x{H}", "--out", str(ziel)],
                           env=env, capture_output=True, text=True, encoding="utf-8", errors="replace", timeout=900)
        bilder = len(list((ziel / szene).glob("frame-*.png")))
        if r.returncode or not bilder:
            raise SystemExit(f"Aufnahme {szene} gescheitert:\n" + (r.stdout + r.stderr)[-3000:])
        zeilen = [z for z in r.stdout.splitlines() if z.startswith(("EV ", "CUE ", "ALLDEAD "))]
        (ziel / f"{szene}.txt").write_text("\n".join(zeilen) + "\n", encoding="utf-8")
        print(f"{szene}: {bilder} Bilder, {len(zeilen)} Zeilen", flush=True)
    print("FERTIG")


if __name__ == "__main__":
    main()
