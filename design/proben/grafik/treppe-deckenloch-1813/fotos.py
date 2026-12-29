"""Fotos zu Issue #1813 aus dem Spiel selbst: heute, Fassung A und Fassung B von denselben Standorten.

Braucht eine gebaute Kopie des Spiels mit der Foto-Szene (siehe foto-szene.patch): src/ im Repository bleibt unberuehrt.
  python design/proben/grafik/treppe-deckenloch-1813/fotos.py <kopie> <ausgabeordner> [namensfilter]
Die Kopie entsteht so (im Worktree, Ordner tmp/ ist nicht versioniert):
  mkdir -p tmp/kopie && git archive HEAD src assets tools Directory.Build.props global.json .editorconfig | tar -x -C tmp/kopie
  cd tmp/kopie && git apply ../../design/proben/grafik/treppe-deckenloch-1813/foto-szene.patch
  dotnet build src/SilverAndAsh.Game -m:2 -p:TreatWarningsAsErrors=false
Kameras in den Koordinaten der Vorlage great-hall.txt; (64 - z, 50 + x) ist die Welt des Foto-Levels (Seed 1).
"""
import glob
import os
import shutil
import subprocess
import sys

HIER = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HIER, "..", "..", "..", ".."))
ORT = {"heute": None, "a": (15.0, 17.0), "b": (16.0, 12.0)}


def kameras(version):
    """(Name, Zustand, Auge (x, z), Ziel (x, y, z))."""
    sx, sz = ORT[version] or ORT["a"]
    out = [("eingang", "after", (16.0, 3.0), (sx, 3.4, sz)),
           ("kampf", "gorm", (16.0, 4.0), (15.5, 3.6, sz)),
           ("darunter", "after", (sx - 1.5, sz - 1.0), (sx + 0.1, 6.6, sz + 0.1)),
           ("gorm", "after", (15.0, 25.0), (sx, 3.9, sz)),
           ("rand", "after", (sx - 2.9, sz - 2.3), (sx - 0.2, 5.5, sz - 0.1))]
    if version == "heute":
        hx, hz = ORT["b"]                                                       # dieselben Blicke, wie B sie braucht
        out += [("eingang-b", "after", (16.0, 3.0), (hx, 3.4, hz)), ("gorm-b", "after", (15.0, 25.0), (hx, 3.9, hz)),
                ("darunter-b", "after", (hx - 1.5, hz - 1.0), (hx + 0.1, 6.6, hz + 0.1))]
    return out


def main():
    kopie, ziel = os.path.abspath(sys.argv[1]), os.path.abspath(sys.argv[2])
    nur = sys.argv[3] if len(sys.argv) > 3 else ""
    bin_ = os.path.join(kopie, "src", "SilverAndAsh.Game", "bin", "Debug", "net10.0")
    modelle = os.path.join(bin_, "assets", "models")
    plan = os.path.join(bin_, "assets", "rooms", "boss", "great-hall.fittings")
    sys.path.insert(0, os.path.join(ROOT, "tools", "models"))
    from checksums import entries, list_text
    os.makedirs(ziel, exist_ok=True)
    for version in ORT:
        if nur and not nur.startswith(version + ":") and nur != version:
            continue
        # Ausgangsstand, dann die Dateien der Fassung darueber
        for datei in glob.glob(os.path.join(HIER, "modelle", "*.glb")):
            name = os.path.basename(datei)
            alt = os.path.join(ROOT, "assets", "models", name)
            if os.path.isfile(alt):
                shutil.copy(datei if version != "heute" else alt, os.path.join(modelle, name))
            else:
                shutil.copy(datei, os.path.join(modelle, name))
        with open(os.path.join(modelle, "models.sha256"), "w", encoding="ascii", newline="\n") as f:
            f.write(list_text(entries(modelle, (".glb", ".png", ".bin")), "a model"))
        quelle = os.path.join(ROOT, "assets", "rooms", "boss", "great-hall.fittings") if version == "heute" \
            else os.path.join(HIER, version + ".fittings")
        shutil.copy(quelle, plan)
        env = dict(os.environ)
        env.pop("PROBE_HOLE_WORLD", None)
        if ORT[version]:
            x, z = ORT[version]
            env["PROBE_HOLE_WORLD"] = f"{64 - z:g},{50 + x:g}"
        liste = [k for k in kameras(version) if ":" not in nur or k[0] in nur.split(":")[1].split(",")]
        env["PROBE_CAMS"] = ";".join(f"{n}:{s}:{e[0]:g},{e[1]:g}:{t[0]:g},{t[1]:g},{t[2]:g}" for n, s, e, t in liste)
        for name, _, _, _ in liste:
            ordner = os.path.join(ziel, "roh", version, name)
            shutil.rmtree(ordner, ignore_errors=True)
            os.makedirs(ordner)
            lauf = subprocess.run([os.path.join(bin_, "SilverAndAsh.Game.exe"), "--photo", name, "--hidden", "--window", "854x480",
                                   "--out", ordner], env=env, capture_output=True, timeout=300)
            bild = os.path.join(ordner, name + ".png")
            if not os.path.isfile(bild):
                print(lauf.stdout.decode(errors="replace")[-2000:])
                raise SystemExit(f"kein Bild: {version} {name}")
            shutil.copy(bild, os.path.join(ziel, f"{version}-{name}.png"))
            print("Bild", version, name)


main()
