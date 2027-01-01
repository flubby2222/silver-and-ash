<#
.SYNOPSIS
  Fuehrt eine Spielfahrt per Eingabe-Skript aus (--input-script, Issue #1194): ohne Tastatur und Maus des Menschen.
.DESCRIPTION
  Sichert settings.json, runs.log, discovered.json und den Ordner logs\ aus dem Datenordner, startet die exe mit dem Eingabe-Skript, wartet mit Zeitlimit,
  stellt sie Byte fuer Byte wieder her (auch bei Absturz, Zeitlimit oder Strg+C; was es vorher nicht gab, verschwindet wieder), verschiebt, was
  waehrend der Fahrt neu unter recordings\ entstanden ist, nach <Ausgabe>\recordings\ (Vorhandenes bleibt unberuehrt) und gibt Exit-Code und
  das normalisierte Log aus (Zeit, Pfade, Seed, Version, Dauern sind ersetzt). Mit -ExeAlt laeuft dieselbe Fahrt auch mit
  der alten exe, und die beiden normalisierten Logs werden verglichen (Vergleichsmodus alt gegen neu).
  Die exe muss eine Debug-Fassung sein (--input-script gibt es nur dort). Das Fenster oeffnet sich, ohne den Vordergrund
  zu nehmen, soweit Raylib das erlaubt; das Skript braucht nie den Fokus des Spiels. Format: docs/eingabe-skript.md.
  Beendet das Zeitlimit den Lauf, wird nur der selbst gestartete Prozess (nach Prozessnummer) beendet.
  Ausnahmecodes: 0 = Spiel mit Code 0 beendet (und im Vergleich gleiche Logs); 1 = falsche Parameter; 2 = Zeitlimit;
  3 = Spiel mit Fehlercode beendet; 4 = Vergleich: die normalisierten Logs unterscheiden sich; 5 = der Datenordner ist nach dem
  Zurueckspielen nicht Byte fuer Byte wie vorher (die Sicherung bleibt liegen, ihr Ort steht in der Ausgabe) oder eine neue
  Aufnahme liess sich nicht aus recordings\ verschieben (sie bleibt dort, ihr Pfad steht in der Ausgabe); 6 = es laeuft schon
  ein Spiel: nichts wurde gestartet oder veraendert (das Zurueckspielen wuerde zuruecksetzen, was dort erspielt wird).
.PARAMETER Exe
  Das Spiel (SilverAndAsh.Game.exe, Debug-Fassung); im Vergleich die neue.
.PARAMETER Skript
  Eingabe-Skript, z. B. tools/fahrten/titel-spiel-pause-ende.txt.
.PARAMETER ExeAlt
  Vergleichsmodus: die alte exe; sie faehrt dieselbe Fahrt zuerst.
.PARAMETER Zeitlimit
  Sekunden bis zum Abbruch je Lauf (Standard 120).
.PARAMETER Datenordner
  Ordner mit settings.json, runs.log, discovered.json, logs\ und recordings\ (Standard: %LOCALAPPDATA%\SilverAndAsh). Tests geben einen eigenen Ordner an.
.PARAMETER Ausgabe
  Ordner fuer Sicherung, die normalisierten Logs und neue Aufnahmen (Standard: ein neuer Ordner unter tmp-fahrten\ im Repository, von Git ignoriert, nie im Temp-Ordner auf C:).
.PARAMETER Spielprozess
  Prozessname, nach dem vor der Fahrt gesucht wird (Standard: SilverAndAsh.Game; nur Tests geben einen anderen an).
.PARAMETER VorArgumente
  Argumente vor --input-script, mit | getrennt (nur fuer Tests mit einem Ersatzprogramm).
.PARAMETER Versteckt
  Startet das Programm ohne sichtbares Fenster (nur fuer Ersatzprogramme in Tests; das Spiel selbst faehrt mit
  --hidden --out versteckt und braucht dieses Werkzeug dann nicht, siehe docs/eingabe-skript.md).
.PARAMETER Weitere
  Weitere Startschalter fuers Spiel, z. B. --seed 7. Mit -File mit | trennen: -Weitere '--seed|7'. Beim Vergleich (-ExeAlt) kommt
  --seed 7 dazu, ausser die Schalter nennen --seed oder --showroom. Auch mit --level bleibt --seed 7 noetig, die Welt wuerfelt mit dem Seed.
.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File tools/spiel-fahren.ps1 -Exe D:\Pfad\SilverAndAsh.Game.exe -Skript tools/fahrten/titel-spiel-pause-ende.txt
.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File tools/spiel-fahren.ps1 -ExeAlt alt\SilverAndAsh.Game.exe -Exe neu\SilverAndAsh.Game.exe -Skript tools/fahrten/balancing-neu-laden-f5.txt
#>
param(
    [Parameter(Mandatory = $true)][string]$Exe,
    [Parameter(Mandatory = $true)][string]$Skript,
    [string]$ExeAlt = '',
    [int]$Zeitlimit = 120,
    [string]$Datenordner = '',
    [string]$Ausgabe = '',
    [string]$VorArgumente = '',
    [string]$Spielprozess = '',
    [string[]]$Weitere = @(),
    [switch]$Versteckt
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'spiel-fahren.lib.ps1')

if (-not $Datenordner) { $Datenordner = Get-FahrtDatenordner }
if (-not $Ausgabe) { $Ausgabe = Join-Path (Split-Path -Parent $PSScriptRoot) ('tmp-fahrten\' + (Get-Date -Format 'yyyyMMdd-HHmmss')) }

foreach ($pfad in @($Exe, $ExeAlt)) {
    if ($pfad -and -not (Test-Path -LiteralPath $pfad -PathType Leaf)) { Write-Host "Exe not found: $pfad"; exit 1 }
}
if (-not (Test-Path -LiteralPath $Skript -PathType Leaf)) { Write-Host "Input script not found: $Skript"; exit 1 }
if ($Zeitlimit -lt 1) { Write-Host 'Zeitlimit must be at least 1 second.'; exit 1 }

if (Test-FahrtUnter $Ausgabe $Datenordner) { Write-Host "Ausgabe must not lie inside the data folder: $Ausgabe"; exit 1 }

# A running game is the human's: a drive would reset what is earned there meanwhile. It is never stopped from here.
if (-not $Spielprozess) { $Spielprozess = $script:FahrtSpielprozess }
$laufend = @(Get-FahrtSpiele $Spielprozess)
if ($laufend.Count) {
    Write-Host "$Spielprozess is already running (process id $(@($laufend | ForEach-Object { $_.Id }) -join ', ')). Nothing was started or changed."
    Write-Host 'Close the game first: a drive restores the data folder and would reset what is earned there meanwhile.'
    exit 6
}

$Skript = (Resolve-Path -LiteralPath $Skript).Path
$sicherung = Join-Path $Ausgabe 'sicherung'
New-Item -ItemType Directory -Path $Ausgabe -Force | Out-Null
$vorher = Get-FahrtPruefsummen $Datenordner
Save-FahrtDaten $Datenordner $sicherung
$aufnahmen = Get-FahrtAufnahmen $Datenordner

function Start-EineFahrt([string]$Programm, [string]$Name) {
    $vor = @($VorArgumente -split '\|' | Where-Object { $_ })
    $weitere = @(Get-FahrtWeitere $Weitere ([bool]$ExeAlt))
    $argumente = $vor + @('--input-script', $Skript) + $weitere
    $lauf = $null
    $zeilen = @()
    try {
        $lauf = Invoke-Fahrt $Programm $argumente $Zeitlimit (Split-Path -Parent $Programm) ([bool]$Versteckt)
        # The drive's own log is read before the restore: afterwards logs\ is as the human left it.
        $logDatei = Find-FahrtLog $Datenordner $lauf.Start
        if ($logDatei) { [IO.File]::Copy($logDatei.FullName, (Join-Path $Ausgabe ($Name + '.log')), $true) }  # raw, next to the normalised one
        if ($logDatei) { $zeilen = @(ConvertTo-NormalisiertesLog (Get-Content -LiteralPath $logDatei.FullName -Encoding UTF8)) }
    } finally {
        # Whatever happened to the process: new recordings leave the data folder, the files and logs\ come back as they were.
        # Move first: it never throws, the restore may.
        $null = Move-FahrtAufnahmen $Datenordner (Join-Path $Ausgabe ('recordings\' + $Name)) $aufnahmen
        Restore-FahrtDaten $Datenordner $sicherung $vorher
    }
    $normal = Join-Path $Ausgabe ($Name + '.normalisiert.log')
    [IO.File]::WriteAllLines($normal, [string[]]$zeilen)
    Write-Host ("[{0}] exit code: {1}; time limit: {2}; {3} s; normalised log: {4} ({5} lines)" -f `
        $Name, $(if ($null -eq $lauf.Exit) { '-' } else { $lauf.Exit }), $(if ($lauf.Zeitlimit) { 'yes' } else { 'no' }), $lauf.Sekunden, $normal, $zeilen.Count)
    $zeilen | ForEach-Object { Write-Host "    $_" }
    [pscustomobject]@{ Lauf = $lauf; Zeilen = $zeilen }
}

$ergebnis = 0
try {
    $alt = $null
    if ($ExeAlt) { $alt = Start-EineFahrt $ExeAlt 'alt' }
    $neu = Start-EineFahrt $Exe 'neu'
    foreach ($r in @($alt, $neu)) {
        if (-not $r) { continue }
        if ($r.Lauf.Zeitlimit) { $ergebnis = [math]::Max($ergebnis, 2) }
        elseif ($r.Lauf.Exit -ne 0) { $ergebnis = [math]::Max($ergebnis, 3) }
    }
    if ($alt) {
        $unterschied = Compare-Object -ReferenceObject @($alt.Zeilen) -DifferenceObject @($neu.Zeilen)
        if ($unterschied) {
            Write-Host 'Normalised logs differ (<= only old, => only new):'
            $unterschied | ForEach-Object { Write-Host ("  {0} {1}" -f $_.SideIndicator, $_.InputObject) }
            $ergebnis = [math]::Max($ergebnis, 4)
        } else {
            Write-Host 'Normalised logs are identical.'
        }
    }
} catch {
    # An error of the tool itself (or a failed restore after a drive): report it, the restore below still runs.
    Write-Host "Error: $($_.Exception.Message)"
    if ($ergebnis -eq 0) { $ergebnis = 1 }
} finally {
    # What a drive could not move gets a second try.
    $verschoben = Move-FahrtAufnahmen $Datenordner (Join-Path $Ausgabe 'recordings\spaet') $aufnahmen
    Write-Host ("New recordings moved out of the data folder: {0}" -f $(if ($verschoben) { 'yes' } else { 'NO' }))
    if (-not $verschoben) { $ergebnis = 5 }
    $gleich = $false
    try {
        Restore-FahrtDaten $Datenordner $sicherung $vorher
        $gleich = Test-FahrtGleich $vorher (Get-FahrtPruefsummen $Datenordner)
    } catch {
        Write-Host "Restore failed: $($_.Exception.Message)"
    }
    Write-Host ("Data files and logs restored byte for byte: {0}" -f $(if ($gleich) { 'yes' } else { 'NO' }))
    if (-not $gleich) {
        Write-Host "The backup stays here, copy the files back by hand: $sicherung"
        $ergebnis = 5
    }
}
exit $ergebnis
