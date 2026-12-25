#!/usr/bin/env bash
# Issue #1591: film of the phase 1 music with picture from the game, two versions of the section that alternates with
# the phase 1 loop: bars 9-16 (the table in the repository) and bars 9-12 (a copy with one line changed, in tmp/ only).
# Everything built or recorded goes to tmp/ of this worktree. Nothing is played, no window is shown.
#   bash aufbauen.sh            build and record both versions, write tmp/film/bossmusik-1591.mp4, measure
set -euo pipefail
HIER="$(cd "$(dirname "$0")" && pwd)"
REPO="$(cd "$HIER/../../../.." && pwd)"
cd "$REPO"
mkdir -p tmp/t
export TEMP="$(cygpath -w "$REPO/tmp/t")" TMP="$(cygpath -w "$REPO/tmp/t")" TMPDIR="$REPO/tmp/t" UseSharedCompilation=false
bauen() { timeout 900 nice -n 10 dotnet build "$@" -m:2 -nodeReuse:false --nologo -v quiet 2>&1 | { grep -E " error |Fehler" || true; } | head -10; }

# The film tool lives on its own branch so far (issues #1565 to #1589).
mkdir -p tmp/film/tools/audio/hoerfilm
for f in hoerfilm.py klang.py; do git show "origin/chore/klaenge-spieltest-0140:tools/audio/hoerfilm/$f" > "tmp/film/tools/audio/hoerfilm/$f"; done

for v in f1 f2; do
    mkdir -p "tmp/film/$v/game" "tmp/film/$v/hook"
    cp -r src assets Directory.Build.props .editorconfig global.json "tmp/film/$v/game/" 2>/dev/null || true
    if [ "$v" = f2 ]; then
        sed -i 's/new(BossSections.Percussion, 9, 8,/new(BossSections.Percussion, 9, 4,/' "tmp/film/$v/game/src/SilverAndAsh.Core/Audio/MusicPieces.cs"
        grep -q "BossSections.Percussion, 9, 4," "tmp/film/$v/game/src/SilverAndAsh.Core/Audio/MusicPieces.cs"
    fi
    cp "$HIER/KampfHook.cs" "tmp/film/$v/hook/"
    printf '<Project />\n' > "tmp/film/$v/hook/Directory.Build.props"
    cat > "tmp/film/$v/hook/kampf.csproj" <<'XML'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <AssemblyName>Kampf</AssemblyName>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <AllowUnsafeBlocks>true</AllowUnsafeBlocks>
  </PropertyGroup>
  <ItemGroup>
    <Compile Include="../game/src/SilverAndAsh.Game/Audio/Mixer/*.cs" />
    <Reference Include="SilverAndAsh.Core" HintPath="$(GameBin)/SilverAndAsh.Core.dll" Private="false" />
    <Reference Include="Raylib-cs" HintPath="$(GameBin)/Raylib-cs.dll" Private="false" />
  </ItemGroup>
</Project>
XML
    bauen "tmp/film/$v/game/src/SilverAndAsh.Game/SilverAndAsh.Game.csproj" -c Debug
    bauen "tmp/film/$v/hook/kampf.csproj" "-p:GameBin=$(cygpath -m "$REPO/tmp/film/$v/game/src/SilverAndAsh.Game/bin/Debug/net10.0")" -o "tmp/film/$v/hook-bin"
done

timeout 7200 nice -n 10 python "$HIER/film.py" aufnehmen film
timeout 1800 nice -n 10 python "$HIER/messen.py"
