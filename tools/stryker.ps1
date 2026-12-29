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
  TEMP und TMP zeigen waehrend des Laufs auf einen eigenen Ordner tmp/stryker-<8 Zeichen> im
  Repository (Stryker legt dort je Lauf rund 33 MB an, Issue #1442). Das Skript entfernt ihn am
  Ende, auch nach einem Fehler oder Strg+C; der Bericht in StrykerOutput/ bleibt. Wird der
  Prozess hart beendet, bleibt der Ordner unter tmp/ liegen, nie in %TEMP%.
.PARAMETER Mutate
  Teillauf: ein oder mehrere Glob-Muster fuer Core-Dateien, z. B. "**/Physics/**"
  oder "**/Door.cs". Mehrere mit Komma. Ohne Angabe: ganz Core.
.PARAMETER TestFilter
  Nur diese Tests laufen lassen (Syntax von "dotnet test --filter", z. B.
  "FullyQualifiedName~Core.Tests.Physics"). Verkuerzt den Teillauf stark, weil Stryker
  sonst zweimal die ganze Suite (6000 Tests) als Vorlauf braucht; Mutanten, die nur ein
  ausgeschlossener Test bemerken wuerde, ueberleben dann scheinbar.
.PARAMETER OhneLangsame
  Pfad einer .trx-Datei eines Testlaufs (dotnet test --logger "trx;LogFileName=lauf.trx"): Testmethoden, die darin
  laenger als -LangsamAb Sekunden liefen, kommen nicht in den Testfilter (zusaetzlich zu -TestFilter). Spart bei
  Vorlauf und Abdeckungslauf Stunden; ueberlebende Mutanten danach mit breiterem Filter ueber tools/gegenprobe.sh
  nachfahren (Issue #1769).
.PARAMETER LangsamAb
  Grenze in Sekunden fuer -OhneLangsame (Standard 1).
.PARAMETER Trocken
  Gibt nur die Stryker-Argumente aus und startet nichts (zum Pruefen von -Mutate, -Zeilen, -Geaendert).
.PARAMETER Concurrency
  Zahl paralleler Test-Prozesse (Standard: Stryker waehlt selbst).
.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File tools/stryker.ps1 -Mutate "**/Physics/**"
#>
param(
    [string[]]$Mutate = @(),
    [string[]]$Zeilen = @(),
    [switch]$Geaendert,
    [switch]$Trocken,
    [int]$Concurrency = 0,
    [string]$TestFilter = '',
    [string]$OhneLangsame = '',
    [double]$LangsamAb = 1
)
$ErrorActionPreference = 'Stop'

function Assert-SafeValue([string]$Name, [string]$Value) {
    if ($Value -match '["\x00-\x1f]' -or $Value.EndsWith('\') -or $Value.TrimStart().StartsWith('-')) {
        throw "$Name enthaelt ein unzulaessiges Zeichen (Anfuehrungszeichen, Steuerzeichen, Backslash am Ende oder Minus am Anfang): $Value"
    }
}

. (Join-Path $PSScriptRoot 'stryker.lib.ps1')
. (Join-Path $PSScriptRoot 'ordner-loeschen.lib.ps1')

# Mit "powershell -File" kommt eine Liste als ein Text mit Kommas an; deshalb hier teilen.
$patterns = @($Mutate | ForEach-Object { $_ -split ',' } | Where-Object { $_ })
foreach ($p in $patterns) { Assert-SafeValue '-Mutate' $p }
if ($TestFilter) { Assert-SafeValue '-TestFilter' $TestFilter }
if ($Concurrency -lt 0) { throw '-Concurrency darf nicht negativ sein.' }

if ($LangsamAb -le 0) { throw '-LangsamAb muss groesser als 0 sein.' }
$ausschluss = @()
$filter = $TestFilter
if ($OhneLangsame) {
    $ausschluss = @(Get-StrykerLangsameTests $OhneLangsame $LangsamAb)
    $filter = Join-StrykerTestFilter $TestFilter $ausschluss
    if ($filter) { Assert-SafeValue 'Testfilter aus -OhneLangsame' $filter }
    Write-Host ("-OhneLangsame: {0} Testmethoden oder ganze Klassen ueber {1} s ausgeschlossen." -f $ausschluss.Count, $LangsamAb)
}

$repo = Split-Path -Parent $PSScriptRoot
$coreDir = Join-Path $repo 'src/SilverAndAsh.Core'

# Bloesser Dateiname -> Glob; ein Muster ohne Treffer bricht ab, statt leer zu laufen.
$patterns = @($patterns | ForEach-Object { Resolve-StrykerMuster $_ })
foreach ($p in $patterns) { Assert-StrykerMusterTrifft $p $coreDir }

# -Zeilen "Datei.cs:10-20,30" -> Muster mit Zeichen-Spannen.
$zeilenArgs = @($Zeilen | ForEach-Object { $_ -split ';' } | Where-Object { $_ })
foreach ($z in $zeilenArgs) {
    Assert-SafeValue '-Zeilen' $z
    if ($z -notmatch '^([^:]+):(.+)$') { throw "-Zeilen '$z' hat die Form Datei.cs:10-20,30 nicht." }
    $zDatei = $Matches[1]; $zBereiche = $Matches[2]
    $ranges = ConvertFrom-ZeilenBereiche $zBereiche
    $file = Find-StrykerEineDatei (Resolve-StrykerMuster $zDatei) $coreDir
    $patterns += New-StrykerZeilenMuster $zDatei ([IO.File]::ReadAllText($file)) $ranges
}

# -Geaendert: die Zeilen, die dieser Branch gegenueber origin/main geaendert hat. Die Zeilennummern
# kommen aus dem committeten Stand und werden ueber die Datei auf der Platte in Zeichen umgerechnet;
# das stimmt nur, wenn beide gleich sind. Deshalb bricht das Skript bei ungespeicherten Aenderungen
# in Core ab (statt Spannen still auf anderen Code zu legen).
if ($Geaendert) {
    $dirty = @(& git -C $repo status --porcelain --untracked-files=no -- 'src/SilverAndAsh.Core')
    if ($LASTEXITCODE -ne 0) { throw "git status ist fehlgeschlagen (Exit-Code $LASTEXITCODE)." }
    if ($dirty.Count -gt 0) { throw ('-Geaendert: In Core gibt es ungespeicherte Aenderungen (zuerst committen oder zuruecksetzen):' + [Environment]::NewLine + ($dirty -join [Environment]::NewLine)) }
    $diff = & git -C $repo -c core.quotePath=false diff -U0 --no-color --no-ext-diff 'origin/main...HEAD' -- 'src/SilverAndAsh.Core/*.cs'
    if ($LASTEXITCODE -ne 0) { throw "git diff gegen origin/main ist fehlgeschlagen (Exit-Code $LASTEXITCODE); fehlt origin/main (git fetch origin)?" }
    $changed = Get-GeaenderteBereiche @($diff)
    if ($changed.Count -eq 0) { throw '-Geaendert: Gegenueber origin/main hat sich keine Core-Datei geaendert.' }
    foreach ($rel in $changed.Keys) {
        $full = Join-Path $repo $rel
        if (-not (Test-Path -LiteralPath $full)) { continue }
        $spans = ConvertTo-StrykerSpannen ([IO.File]::ReadAllText($full)) $changed[$rel]
        if ($spans.Count -eq 0) { continue }
        $patterns += ('**/' + $rel.Substring('src/SilverAndAsh.Core/'.Length) + (($spans | ForEach-Object { '{' + $_[0] + '..' + $_[1] + '}' }) -join ''))
    }
}

# Wer Zeilen oder Aenderungen verlangt, bekommt nie einen Lauf ohne -m (das waere ganz Core, Stunden).
if (($Zeilen.Count -gt 0 -or $Geaendert) -and $patterns.Count -eq 0) {
    throw 'Aus -Zeilen/-Geaendert ist kein Muster entstanden; ein Lauf ohne -m wuerde ganz Core mutieren. Abbruch.'
}

$config = Join-Path $repo 'tools/stryker/stryker-config.json'
$out = Join-Path $repo 'StrykerOutput'
$strykerArgs = @('stryker', '-f', $config, '--skip-version-check', '-O', $out)
foreach ($m in $patterns) {
    $strykerArgs += @('-m', ($m -replace '\\', '/'))
}
if ($filter) { $strykerArgs += @('--test-case-filter', $filter) }
if ($Concurrency -gt 0) { $strykerArgs += @('-c', "$Concurrency") }

if ($Trocken) { Write-Host ('dotnet ' + ($strykerArgs -join ' ')); exit 0 }

# Nie ein Dashboard-Schluessel aus der Umgebung (gilt nur fuer diesen Prozess).
Remove-Item Env:STRYKER_DASHBOARD_API_KEY -ErrorAction SilentlyContinue

# Eigener Temp-Ordner je Lauf, mit ihm alles, was Stryker, VSTest und dotnet dort anlegen. Die drei
# letzten Variablen verhindern Build-Server, die nach dem Lauf weiterleben: Sie haetten diesen Ordner
# als TEMP geerbt, und andere Sitzungen benutzen sie mit.
$tempBase = Join-Path $repo 'tmp'
$runTemp = Join-Path $tempBase ('stryker-' + [guid]::NewGuid().ToString('N').Substring(0, 8))
$runVariables = 'TEMP', 'TMP', 'TMPDIR', 'MSBUILDDISABLENODEREUSE', 'UseSharedCompilation', 'DOTNET_CLI_USE_MSBUILD_SERVER'
$saved = @{}
foreach ($name in $runVariables) { $saved[$name] = [Environment]::GetEnvironmentVariable($name) }

# Stryker ordnet Treffer dem Test zu, der gerade laeuft; Dauerlauf-Tests, die ihre Laeufe nebeneinander
# starten (SharedRuns, Issue #1161), rechnen darum unter Stryker nacheinander. Die Testprozesse erben diese
# Variable (gemessen mit Stryker.NET 5.2: Vorlauf, Abdeckungslauf und Mutantenlaeufe).
$env:SILVERANDASH_SEQUENTIAL_RUNS = '1'

Push-Location $repo
try {
    New-Item -ItemType Directory -Path $runTemp -Force | Out-Null
    $env:TEMP = $env:TMP = $env:TMPDIR = $runTemp
    $env:MSBUILDDISABLENODEREUSE = '1'
    $env:UseSharedCompilation = 'false'
    $env:DOTNET_CLI_USE_MSBUILD_SERVER = '0'
    dotnet tool restore
    if ($LASTEXITCODE -ne 0) { throw "dotnet tool restore ist fehlgeschlagen (Exit-Code $LASTEXITCODE), Meldung siehe oben." }

    # Stryker laeuft im Testprojekt und findet Core ueber dessen Projektreferenz.
    Set-Location (Join-Path $repo 'tests/SilverAndAsh.Core.Tests')
    # Den Bericht des vorigen Laufs wegraeumen: Was danach da liegt, stammt von diesem Lauf.
    $json = Join-Path $out 'reports/mutation-report.json'
    if (Test-Path -LiteralPath $json) { Remove-Item -LiteralPath $json -Force }
    $sw = [Diagnostics.Stopwatch]::StartNew()
    & dotnet @strykerArgs
    $code = $LASTEXITCODE
    $sw.Stop()
    Write-Host ('Dauer: {0:N1} Minuten' -f $sw.Elapsed.TotalMinutes)
    if ($code -ne 0) {
        Write-Host "FEHLER: Stryker ist mit Exit-Code $code beendet; es gibt keine Tabelle (Meldung siehe oben)."
    }
    elseif (-not (Test-Path -LiteralPath $json)) {
        Write-Host 'FEHLER: Stryker hat keinen Bericht geschrieben; es gibt keine Tabelle.'
        $code = 1
    }
    else {
        Write-Host 'Bericht: StrykerOutput/reports/mutation-report.html (und .json)'
        # Zahlen je Datei dieses Laufs. Die Zeile "mutants got status CompileError" im Protokoll
        # zaehlt ganz Core, nicht die Datei (Issue #1140).
        Format-StrykerBericht $json | ForEach-Object { Write-Host $_ }
        Format-StrykerZeitueberschreitungen $json | ForEach-Object { Write-Host $_ }
        if ($ausschluss.Count -gt 0) {
            Write-Host "Langsame Tests waren ausgeschlossen: Was hier ueberlebt oder ohne Abdeckung ist, kann ein solcher Test bemerken."
            Write-Host 'Diese Mutanten mit breiterem Testfilter ueber tools/gegenprobe.sh nachfahren.'
        }
    }
}
finally {
    Pop-Location
    foreach ($name in $runVariables) { [Environment]::SetEnvironmentVariable($name, $saved[$name]) }
    if (Test-Path -LiteralPath $runTemp) {
        $problem = Remove-OwnFolder $runTemp $tempBase
        if ($problem) { Write-Host "WARNUNG: Der Temp-Ordner dieses Laufs liess sich nicht ganz entfernen: $runTemp ($problem)" }
    }
}
exit $code
