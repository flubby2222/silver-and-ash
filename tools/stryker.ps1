<#
.SYNOPSIS
  Mutation Testing fuer SilverAndAsh.Core mit Stryker.NET (lokal, Windows PowerShell 5.1).
.DESCRIPTION
  Siehe docs/qualitaet/README.md. Der Bericht landet in StrykerOutput/ (nicht im Repository).
  Stryker bekommt nur lokale Berichtsarten (Konsole, json, html) und --skip-version-check.
  Dashboard und API-Schluessel werden nie benutzt: Werte fuer -Mutate und -TestFilter mit
  Anfuehrungszeichen, Backslash am Ende, Steuerzeichen oder einem fuehrenden Minus werden
  abgelehnt (sonst koennten sie eigene Stryker-Optionen einschleusen), und ein gesetzter
  STRYKER_DASHBOARD_API_KEY wird fuer diesen Lauf entfernt.
.PARAMETER Mutate
  Teillauf: ein oder mehrere Glob-Muster fuer Core-Dateien, z. B. "**/Physics/**"
  oder "**/Door.cs". Mehrere mit Komma. Ohne Angabe: ganz Core.
.PARAMETER TestFilter
  Nur diese Tests laufen lassen (Syntax von "dotnet test --filter", z. B.
  "FullyQualifiedName~Core.Tests.Physics"). Verkuerzt den Teillauf stark, weil Stryker
  sonst zweimal die ganze Suite (6000 Tests) als Vorlauf braucht; Mutanten, die nur ein
  ausgeschlossener Test bemerken wuerde, ueberleben dann scheinbar.
.PARAMETER Concurrency
  Zahl paralleler Test-Prozesse (Standard: Stryker waehlt selbst).
.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File tools/stryker.ps1 -Mutate "**/Physics/**"
#>
param(
    [string[]]$Mutate = @(),
    [int]$Concurrency = 0,
    [string]$TestFilter = ''
)
$ErrorActionPreference = 'Stop'

function Assert-SafeValue([string]$Name, [string]$Value) {
    if ($Value -match '["\x00-\x1f]' -or $Value.EndsWith('\') -or $Value.TrimStart().StartsWith('-')) {
        throw "$Name enthaelt ein unzulaessiges Zeichen (Anfuehrungszeichen, Steuerzeichen, Backslash am Ende oder Minus am Anfang): $Value"
    }
}

# Mit "powershell -File" kommt eine Liste als ein Text mit Kommas an; deshalb hier teilen.
$patterns = @($Mutate | ForEach-Object { $_ -split ',' } | Where-Object { $_ })
foreach ($p in $patterns) { Assert-SafeValue '-Mutate' $p }
if ($TestFilter) { Assert-SafeValue '-TestFilter' $TestFilter }
if ($Concurrency -lt 0) { throw '-Concurrency darf nicht negativ sein.' }

$repo = Split-Path -Parent $PSScriptRoot
$config = Join-Path $repo 'tools/stryker/stryker-config.json'
$out = Join-Path $repo 'StrykerOutput'
$strykerArgs = @('stryker', '-f', $config, '--skip-version-check', '-O', $out)
foreach ($m in $patterns) {
    $strykerArgs += @('-m', ($m -replace '\\', '/'))
}
if ($TestFilter) { $strykerArgs += @('--test-case-filter', $TestFilter) }
if ($Concurrency -gt 0) { $strykerArgs += @('-c', "$Concurrency") }

# Nie ein Dashboard-Schluessel aus der Umgebung (gilt nur fuer diesen Prozess).
Remove-Item Env:STRYKER_DASHBOARD_API_KEY -ErrorAction SilentlyContinue

Push-Location $repo
try {
    dotnet tool restore
    if ($LASTEXITCODE -ne 0) { throw "dotnet tool restore ist fehlgeschlagen (Exit-Code $LASTEXITCODE), Meldung siehe oben." }

    # Stryker laeuft im Testprojekt und findet Core ueber dessen Projektreferenz.
    Set-Location (Join-Path $repo 'tests/SilverAndAsh.Core.Tests')
    $sw = [Diagnostics.Stopwatch]::StartNew()
    & dotnet @strykerArgs
    $code = $LASTEXITCODE
    $sw.Stop()
    Write-Host ('Dauer: {0:N1} Minuten' -f $sw.Elapsed.TotalMinutes)
    Write-Host 'Bericht: StrykerOutput/reports/mutation-report.html (und .json)'
}
finally {
    Pop-Location
}
exit $code
