"""Legt unter tmp/ an, was die Fotos und die Verdeckungspruefung der Probe #1802 brauchen - der Zweig selbst bleibt unberuehrt.

    python design/proben/grafik/waechter-schwachpunkt-1802/fotoprobe/aufbauen.py
    dotnet build tmp/foto/Fotoprobe.csproj -c Debug -o tmp/foto/out      (nur Debug kennt --hidden)
    dotnet build tmp/pose/Posen.csproj -c Release -o tmp/pose/out
    bash design/proben/grafik/waechter-schwachpunkt-1802/fotoprobe/fotos.sh heute a b c
    tmp/pose/out/Posen.exe <ordner mit teile_a.json, teile_b.json, teile_c.json aus schwachpunkt.py>

tmp/build ist eine Kopie von src/ und assets/, in der CryptWardenViews zusaetzlich assets/models/mark_<MARK>.glb mit den
Matrizen des Rumpfes zeichnet. tmp/ruf ist der Core des Zweigs feat/waechter-ruf-haltung-1567 (nur gelesen).
"""
import io
import os
import subprocess
import tarfile

HIER = os.path.dirname(os.path.abspath(__file__))
PROBE = os.path.dirname(HIER)
WURZEL = os.path.abspath(os.path.join(PROBE, "..", "..", "..", ".."))
TMP = os.path.join(WURZEL, "tmp")

ZEICHNEN = """    // Probe #1802 (nur in dieser Wegwerf-Kopie): das Zeichen am Ruecken.
    private TexturedModel? _mark;
    private bool _markTried;

    private void DrawMark(Matrix4x4 torso)
    {
        if (!_markTried)
        {
            _markTried = true;
            var name = Environment.GetEnvironmentVariable("MARK");
            if (!string.IsNullOrEmpty(name))
            {
                _mark = TexturedModel.TryLoad(
                    Path.Combine(AppContext.BaseDirectory, "assets", "models", "mark_" + name + ".glb"),
                    [new RigPart("mark", null), new RigPart("core", null)], null) ?? throw new InvalidOperationException("mark " + name);
            }
        }

        if (_mark is null)
        {
            return;
        }

        _mark.DrawPart(0, torso);
        shader.SetGlow(1f);
        _mark.DrawPart(1, torso, unlit: true);
        shader.SetGlow(0f);
    }

"""


def auspacken(ziel, rev, *pfade):
    os.makedirs(ziel, exist_ok=True)
    daten = subprocess.run(["git", "archive", rev, *pfade], cwd=WURZEL, check=True, capture_output=True).stdout
    with tarfile.open(fileobj=io.BytesIO(daten)) as tar:
        tar.extractall(ziel, filter="data")


def schreiben(pfad, text):
    os.makedirs(os.path.dirname(pfad), exist_ok=True)
    with open(pfad, "w", encoding="utf-8", newline="\n") as f:
        f.write(text)


def projekt(ordner, name, verweis, quelle):
    schreiben(os.path.join(ordner, name + ".csproj"), """<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <ValidateExecutableReferencesMatchSelfContained>false</ValidateExecutableReferencesMatchSelfContained>
  </PropertyGroup>
  <ItemGroup><ProjectReference Include="%s" /></ItemGroup>
</Project>
""" % verweis)
    schreiben(os.path.join(ordner, "Directory.Build.props"), """<Project>
  <PropertyGroup><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup>
</Project>
""")
    with open(quelle, encoding="utf-8") as f:
        schreiben(os.path.join(ordner, "Program.cs"), f.read())


auspacken(os.path.join(TMP, "build"), "HEAD", "src", "assets", "Directory.Build.props", "global.json")
auspacken(os.path.join(TMP, "ruf"), "origin/feat/waechter-ruf-haltung-1567", "src/SilverAndAsh.Core", "Directory.Build.props", "global.json")
ansicht = os.path.join(TMP, "build", "src", "SilverAndAsh.Game", "Rendering", "CryptWardenViews.cs")
with open(ansicht, encoding="utf-8-sig") as f:
    code = f.read().replace("\r\n", "\n")
ENDE = "    public void Dispose() => model.Dispose();\n\n    private static int IndexOf"
FLASH = "        if (amount > 0f)\n        {\n            shader.SetFlash(colour, 0f);\n        }\n"
assert code.count(ENDE) == 1 and code.count(FLASH) == 1, "CryptWardenViews.cs sieht anders aus als bei der Probe"
# Runde 2: TAUMELN=1 legt die staerkste Treffer-Haltung ueber die Wache
POSE = "        CryptWardenSwing.Pose(swingTick, _pivots, _posed);\n"
TAUMELN = """        if (Environment.GetEnvironmentVariable("TAUMELN") == "1")
        {
            recoil = new WardenRecoil(new RecoilFrame(true, 0f, 1f, 1f, 1f, 1f, 0f, new Vector3(0f, 0f, 1f), true), 1f, CryptWardenReactions.HeavyStrength, true);
        }

"""
assert code.count(POSE) == 1
code = code.replace(POSE, TAUMELN + POSE)
schreiben(ansicht, code.replace(ENDE, ZEICHNEN + ENDE).replace(FLASH, "        DrawMark(_frames[0]);\n\n" + FLASH))
projekt(os.path.join(TMP, "foto"), "Fotoprobe", "../build/src/SilverAndAsh.Game/SilverAndAsh.Game.csproj", os.path.join(HIER, "Program.cs"))
projekt(os.path.join(TMP, "pose"), "Posen", "../ruf/src/SilverAndAsh.Core/SilverAndAsh.Core.csproj", os.path.join(PROBE, "posen", "Program.cs"))
print("angelegt unter", TMP)
