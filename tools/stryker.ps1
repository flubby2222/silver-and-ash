<#
.SYNOPSIS
  Mutation Testing fuer SilverAndAsh.Core mit Stryker.NET (lokal, Windows PowerShell 5.1).
.DESCRIPTION
  Siehe docs/qualitaet/README.md. Der Bericht landet in StrykerOutput/ (nicht im Repository).
  Stryker bekommt nur lokale Berichtsarten (Konsole, json, html) und --skip-version-check;
  Dashboard und API-Schluessel werden nie benutzt.
.PARAMETER Mutate
  Teillauf: ein oder mehrere Glob-Muster fuer Core-Dateien, z. B. "**/Physics/**"
  oder "**/Door.cs". Ohne Angabe: ganz Core.
.PARAMETER TestFilter
  Nur diese Tests laufen lassen (Syntax von "dotnet test --filter", z. B.
  "FullyQualifiedName~Core.Tests.Physics"). Verkuerzt den Teillauf stark, weil Stryker
  sonst zweimal die ganze Suite (6000 Tests) als Vorlauf braucht; Mutanten, die nur ein
  ausgeschlossener Test bemerken wuerde, ueberleben dann scheinbar.
.PARAMETER Concurrency
  Zahl paralleler Test-Prozesse (Standard: Stryker waehlt selbst).
.EXAMPLE
  powershell -File tools/stryker.ps1 -Mutate "**/Physics/**"
#>
param(
    [string[]]$Mutate = @(),
    [int]$Concurrency = 0,
    [string]$TestFilter = ''
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
Set-Location $repo

dotnet tool restore | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'dotnet tool restore ist fehlgeschlagen.' }

$config = Join-Path $repo 'tools/stryker/stryker-config.json'
$out = Join-Path $repo 'StrykerOutput'
$strykerArgs = @('stryker', '-f', $config, '--skip-version-check', '-O', $out)
# Mit "powershell -File" kommt eine Liste als ein Text mit Kommas an; deshalb hier teilen.
foreach ($m in ($Mutate | ForEach-Object { $_ -split ',' } | Where-Object { $_ })) {
    $strykerArgs += @('-m', ($m -replace '\\', '/'))
}
if ($TestFilter) { $strykerArgs += @('--test-case-filter', $TestFilter) }
if ($Concurrency -gt 0) { $strykerArgs += @('-c', "$Concurrency") }

# Stryker laeuft im Testprojekt und findet Core ueber dessen Projektreferenz.
Set-Location (Join-Path $repo 'tests/SilverAndAsh.Core.Tests')
$sw = [Diagnostics.Stopwatch]::StartNew()
& dotnet @strykerArgs
$code = $LASTEXITCODE
$sw.Stop()
Write-Host ('Dauer: {0:N1} Minuten' -f $sw.Elapsed.TotalMinutes)
Write-Host 'Bericht: StrykerOutput/reports/mutation-report.html (und .json)'
exit $code
