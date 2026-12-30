"""Spielfotos zu #1841 aus einer Wegwerf-Kopie: src/ und assets/ des Repositorys bleiben unberuehrt.

Aufruf (aus dem Repository-Wurzelverzeichnis, nach wandgrab_kacheln.py):
  python design/proben/grafik/wandgrab-1841/fotoprobe.py <kopie> <modellordner> <fotoordner> <stueck> ...
stueck: neue Kachel als <name>:<oberkante>, vorhandene mit ihrem Namen aus WallTileKind, in der Reihenfolge an der Wand,
z. B. ... tmp/kopie design/proben/grafik/wandgrab-1841/modell tmp/fotos TombHigh tomb_banned:3.9375 BlindWindow

Die Kopie bekommt je Kachel eine neue Zeile in WallTile.cs und die Szenen grab-9m, grab-schraeg und grab-3m-<n>:
alle Stuecke nebeneinander an einer Wand von 6 m, und jedes aus der Naehe.
"""
import os
import shutil
import subprocess
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "..", ".."))
SZENEN = """
        .. ProbeScenes(),
    ];

    private static PhotoScene[] ProbeScenes()
    {
        WallTileKind[] kinds = [%s];
        PhotoScene At(string name, float x, float metres, float lookX, float lookY) => new(name, "Probe #1841.", studio =>
        {
            var world = Room(studio, kinds, High);
            world.Player.PlaceAt(new Vector3(x, 0f, Level.CellSize + metres));
            PhotoStudio.Face(world.Player, new Vector3(lookX, lookY, Level.CellSize));
            return new PhotoSetup(world);
        });
        float X(int i) => (ColumnOf(i) + 0.5f) * Level.CellSize;
        float LookAt(WallTileKind kind) => 0.35f + (0.34f * WallTileShape.All.First(shape => shape.Kind == kind).Top);
        var middle = (X(0) + X(kinds.Length - 1)) / 2f;
        return
        [
            At("grab-9m", middle, 9f, middle, -0.5f),
            At("grab-schraeg", X(0) - 1.5f, 5f, middle, 2.2f),
            .. kinds.Select((kind, i) => At($"grab-3m-{i}", X(i) + 0.4f, 3f, X(i), kind == WallTileKind.BlindWindow ? 3.4f : LookAt(kind))),
        ];
    }
"""


def ersetzen(pfad, paare):
    with open(pfad, encoding="utf-8-sig") as f:
        s = f.read()
    for alt, neu in paare:
        assert s.count(alt) >= 1, (pfad, alt)
        s = s.replace(alt, neu, 1)
    with open(pfad, "w", encoding="utf-8", newline="\n") as f:
        f.write(s)


def main():
    kopie, modelle, fotos = (os.path.abspath(p) for p in sys.argv[1:4])
    stuecke = sys.argv[4:]
    kacheln = [a.split(":") for a in stuecke if ":" in a]
    for d in ("src", "assets", "tools"):
        shutil.copytree(os.path.join(ROOT, d), os.path.join(kopie, d), dirs_exist_ok=True,
                        ignore=shutil.ignore_patterns("bin", "obj", "__pycache__"))
    for f in ("Directory.Build.props", "global.json", ".editorconfig"):
        if os.path.exists(os.path.join(ROOT, f)):
            shutil.copy(os.path.join(ROOT, f), kopie)
    namen = ["Probe%d" % i for i in range(len(kacheln))]
    ersetzen(os.path.join(kopie, "src/SilverAndAsh.Core/World/WallTile.cs"), [
        ("    CollapseLow,\n}", "    CollapseLow,\n" + "".join("\n    /// <summary>Probe.</summary>\n    %s,\n" % n for n in namen) + "}"),
        ("2.25f, ClearBelow: HighFrom),\n    ];", "2.25f, ClearBelow: HighFrom),\n" + "".join(
            '        new(WallTileKind.%s, ["%s"], 0f, %sf),\n' % (n, k, o) for n, (k, o) in zip(namen, kacheln)) + "    ];")])
    szene = os.path.join(kopie, "src/SilverAndAsh.Core/Photos/WallTileScenes.cs")
    frei = iter(namen)
    reihe = [next(frei) if ":" in a else a for a in stuecke]
    ersetzen(szene, [("InTheLevel),\n    ];\n", "InTheLevel),"
                      + SZENEN % ", ".join("WallTileKind." + n for n in reihe))])
    for datei in os.listdir(modelle):
        if datei.endswith((".glb", ".png")):
            shutil.copy(os.path.join(modelle, datei), os.path.join(kopie, "assets/models"))
    subprocess.run([sys.executable, "tools/models/checksums.py"], cwd=kopie, check=True, stdout=subprocess.DEVNULL)
    umgebung = dict(os.environ, UseSharedCompilation="false")
    subprocess.run(["dotnet", "build", "src/SilverAndAsh.Game", "-c", "Debug", "-m:2", "-nodeReuse:false", "-v:q", "-nologo"],
                   cwd=kopie, check=True, env=umgebung)
    shutil.rmtree(fotos, ignore_errors=True)
    os.makedirs(fotos)
    exe = next(os.path.join(d, f) for d, _, fs in os.walk(os.path.join(kopie, "src/SilverAndAsh.Game/bin/Debug")) for f in fs
               if f == "SilverAndAsh.Game.exe")
    for name in ["grab-9m", "grab-schraeg"] + ["grab-3m-%d" % i for i in range(len(reihe))]:
        ziel = os.path.join(fotos, name)                       # das Spiel verlangt je Lauf einen leeren Ordner
        subprocess.run([exe, "--photo", name, "--hidden", "--out", ziel], cwd=os.path.dirname(exe), check=True,
                       stdout=subprocess.DEVNULL)
        shutil.move(os.path.join(ziel, name + ".png"), os.path.join(fotos, name + ".png"))
        shutil.rmtree(ziel)
    print("FOTOS", sorted(f for f in os.listdir(fotos) if not f.endswith("-screen.png")))


if __name__ == "__main__":
    main()
