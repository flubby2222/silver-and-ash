#!/usr/bin/env bash
# Issue #1591: builds the probe (Sonde.cs) against older builds of the game and the film of one fight in v0.14.0.
# Everything that is built or recorded goes to tmp/ of this worktree. Nothing is played, no window is shown.
#   bash aufbauen.sh sonde <name> <commit>   probe against that commit; run: dotnet tmp/p/<name>/bin/.../probe.dll
#   bash aufbauen.sh film                    film of one fight in v0.14.0 -> tmp/film/kampf-v0.14.0.mp4
set -euo pipefail
HIER="$(cd "$(dirname "$0")" && pwd)"
REPO="$(cd "$HIER/../../../.." && pwd)"
cd "$REPO"
mkdir -p tmp/t tmp/out
export TEMP="$(cygpath -w "$REPO/tmp/t")" TMP="$(cygpath -w "$REPO/tmp/t")" TMPDIR="$REPO/tmp/t" UseSharedCompilation=false
bauen() { timeout 900 nice -n 10 dotnet build "$@" -m:2 -nodeReuse:false --nologo -v quiet 2>&1 | grep -E " error |Fehler" | head -10; }

case "${1:?sonde or film}" in
sonde)
    name="${2:?name}"; commit="${3:?commit}"
    mkdir -p "tmp/b/$name" "tmp/p/$name"
    git archive "$commit" src/SilverAndAsh.Core src/SilverAndAsh.Game/Audio Directory.Build.props .editorconfig global.json | tar -x -C "tmp/b/$name"
    # Before #1294 MusicPlanAdapter.Begin takes no 'planned' flag.
    alt=""
    grep -q "bool planned = false" "tmp/b/$name/src/SilverAndAsh.Game/Audio/Mixer/MusicPlanAdapter.cs" || alt='<DefineConstants>$(DefineConstants);OLDAPI</DefineConstants>'
    printf '<Project>\n  <PropertyGroup><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup>\n</Project>\n' > tmp/p/Directory.Build.props
    cp "$HIER/Sonde.cs" tmp/p/Program.cs
    cat > "tmp/p/$name/probe.csproj" <<XML
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><OutputType>Exe</OutputType>$alt</PropertyGroup>
  <ItemGroup>
    <Compile Include="../Program.cs" />
    <Compile Include="../../b/$name/src/SilverAndAsh.Game/Audio/Mixer/*.cs" />
    <ProjectReference Include="../../b/$name/src/SilverAndAsh.Core/SilverAndAsh.Core.csproj" />
  </ItemGroup>
</Project>
XML
    bauen "tmp/p/$name/probe.csproj" -c Release
    ;;
film)
    mkdir -p tmp/film/game/tools/audio/hoerfilm tmp/film/hook
    git archive v0.14.0 src assets Directory.Build.props .editorconfig global.json | tar -x -C tmp/film/game
    # The film tool lives on its own branch so far (issues #1565 to #1589).
    for f in hoerfilm.py klang.py; do git show "origin/chore/klaenge-spieltest-0140:tools/audio/hoerfilm/$f" > "tmp/film/game/tools/audio/hoerfilm/$f"; done
    cp "$HIER/KampfHook.cs" tmp/film/hook/
    printf '<Project />\n' > tmp/film/hook/Directory.Build.props
    cat > tmp/film/hook/kampf.csproj <<'XML'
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
    bauen tmp/film/game/src/SilverAndAsh.Game/SilverAndAsh.Game.csproj -c Debug
    bauen tmp/film/hook/kampf.csproj "-p:GameBin=$(cygpath -m "$REPO/tmp/film/game/src/SilverAndAsh.Game/bin/Debug/net10.0")" -o tmp/film/hook-bin
    timeout 3600 nice -n 10 python "$HIER/film.py" aufnehmen film
    ;;
esac
