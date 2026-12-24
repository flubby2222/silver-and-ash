"""Baut assets/models/hunter.glb in einen Ordner nach und vergleicht das Ergebnis mit der eingecheckten Datei (Issue #1447).

Drei Schritte: design/proben/grafik/jaeger-1411/jaeger_1411.py (Blender), tools/models/mantel_spiegeln.py und
tools/models/mantel_ausweichen.py (Blender). Alle Zwischenstaende landen im Zielordner; in assets/ und design/ wird nichts
geschrieben.

Aufruf (normales Python 3, Blender im PATH oder per --blender bzw. Umgebungsvariable BLENDER):
    python tools/models/jaeger_bauen.py <zielordner> [--blender <blender.exe>] [--threads 2]

Exit-Code 0: <zielordner>/hunter.glb ist geometrisch gleich mit assets/models/hunter.glb (tools/models/glb_vergleichen.py:
Ecken, Dreiecke, UVs und Bilder Byte fuer Byte; nur die Bildnamen folgen dem Ausgabenamen). Wer hunter.glb neu erzeugt,
kopiert <zielordner>/hunter.glb selbst nach assets/models/ und ruft tools/models/checksums.py.
"""
import argparse
import os
import shutil
import subprocess
import sys

MODELS = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(MODELS, "..", ".."))
SKRIPT = os.path.join(ROOT, "design", "proben", "grafik", "jaeger-1411", "jaeger_1411.py")


def main():
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("ziel")
    ap.add_argument("--blender", default=os.environ.get("BLENDER") or shutil.which("blender"))
    ap.add_argument("--threads", type=int, default=2)
    a = ap.parse_args()
    if not a.blender:
        sys.exit("Blender nicht gefunden: --blender oder die Umgebungsvariable BLENDER setzen.")
    ziel = os.path.abspath(a.ziel)
    os.makedirs(ziel, exist_ok=True)
    roh, gespiegelt, fertig = (os.path.join(ziel, n) for n in ("roh.glb", "gespiegelt.glb", "hunter.glb"))
    for alt in (roh, gespiegelt, fertig):
        if os.path.exists(alt):
            os.remove(alt)
    blender = [a.blender, "-b", "-t", str(a.threads), "--python-exit-code", "1", "--python"]
    env = dict(os.environ, JAEGER_AUFL="128", JAEGER_AUS=roh, JAEGER_ATLAS=os.path.join(ziel, "atlas"),
               JAEGER_UV=os.path.join(ziel, "uv.png"))
    for name in ("JAEGER_1411", "JAEGER_SCHATTIERUNG"):                 # nur die angenommene Fassung
        env.pop(name, None)
    subprocess.run(blender + [SKRIPT], env=env, check=True)
    subprocess.run([sys.executable, os.path.join(MODELS, "mantel_spiegeln.py"), roh, gespiegelt], check=True)
    subprocess.run(blender + [os.path.join(MODELS, "mantel_ausweichen.py"), "--", gespiegelt, fertig], check=True)
    eingecheckt = os.path.join(ROOT, "assets", "models", "hunter.glb")
    sys.exit(subprocess.run([sys.executable, os.path.join(MODELS, "glb_vergleichen.py"), eingecheckt, fertig]).returncode)


if __name__ == "__main__":
    main()
