<#
.SYNOPSIS
  Rendert den Mitschnitt des Bossmusik-Ablaufs (Issue #1254) und misst seine Naehte. Nichts wird abgespielt.

.DESCRIPTION
  Baut tools/SilverAndAsh.MusicRender (Release), rendert zwei Mitschnitte als WAV samt Zeitmarken-Datei und misst
  die Naehte mit tools/audio/naht_pruefen.py:
    mitschnitt-kampf            Katakomben -> Vorraum -> Bossraum -> Phase 1 im Wechsel mit der Percussion ->
                                Riser aus der Percussion -> Drop -> Phase 2 -> Sieg -> aelteres Stueck -> Katakomben
    mitschnitt-riser-aus-schleife   dasselbe bis zum Drop, aber der Riser kommt aus der Phase-1-Schleife
  Gerendert wird ueber denselben Weg wie im Spiel (Weltplan -> MusicPlanAdapter -> MixRenderer), offline.

.PARAMETER Ausgabe
  Ordner fuer WAV-, Zeitmarken- und Naht-Dateien (wird angelegt; nicht im Repository).

.PARAMETER Assets
  Ordner mit den Musikdateien (Vorgabe: assets/audio im Repository).

.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File tools/audio/mitschnitt.ps1 -Ausgabe tmp\mitschnitt
#>
param(
    [Parameter(Mandatory = $true)][string]$Ausgabe,
    [string]$Assets = 'assets/audio'
)
. (Join-Path (Split-Path -Parent $PSScriptRoot) 'temp-umlenken.ps1')   # temp files go to tmp\t of this worktree (#1563)

$ErrorActionPreference = 'Stop'
$wurzel = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
Push-Location $wurzel
try {
    New-Item -ItemType Directory -Force -Path $Ausgabe | Out-Null
    $Ausgabe = (Resolve-Path $Ausgabe).Path
    dotnet build tools/SilverAndAsh.MusicRender -c Release --nologo -v quiet
    if ($LASTEXITCODE -ne 0) { throw 'Der Bau von SilverAndAsh.MusicRender ist fehlgeschlagen.' }

    $laeufe = @(
        @{ Name = 'kampf'; Args = @() },
        @{ Name = 'riser-aus-schleife'; Args = @('--riser-in', 'phase1-loop', '--ending', 'no', '--catacombs-s', '3', '--antechamber-s', '5') }
    )
    $befunde = 0
    foreach ($lauf in $laeufe) {
        $wav = Join-Path $Ausgabe "mitschnitt-1254-$($lauf.Name).wav"
        $marken = Join-Path $Ausgabe "zeitmarken-$($lauf.Name).txt"
        dotnet run -c Release --no-build --project tools/SilverAndAsh.MusicRender -- --assets $Assets --out $wav --marks $marken @($lauf.Args)
        if ($LASTEXITCODE -ne 0) { throw "Der Mitschnitt '$($lauf.Name)' ist fehlgeschlagen." }
        $tabelle = Join-Path $Ausgabe "naehte-$($lauf.Name).md"
        python tools/audio/naht_pruefen.py --wav $wav --marks $marken | Out-File -Encoding utf8 $tabelle
        if ($LASTEXITCODE -ne 0) { $befunde++ }
        Write-Host "Naehte: $tabelle"
    }
    exit $(if ($befunde -gt 0) { 1 } else { 0 })
}
finally {
    Pop-Location
}
