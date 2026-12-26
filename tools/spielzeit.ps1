# Spielzeit je Durchlauf aus runs.log (Issue #963): Anzahl, Median, Minimum und Maximum,
# getrennt nach gewonnen und verloren. Liest nur, sendet nichts.
#
#   powershell -ExecutionPolicy Bypass -File tools/spielzeit.ps1 [-Pfad <datei>] [-Seit <jjjj-mm-tt>]
#
#   -Pfad  Standard: %LOCALAPPDATA%\SilverAndAsh\runs.log
#   -Seit  nur Durchlaeufe ab diesem Tag (z. B. seit dem letzten Release)
#
# Zeit ist die Spielzeit der Simulation: ohne Titel, Esc-Menue und Endbildschirm. Neue Zeilen
# tragen sie als "ticks" (60 je Sekunde), aeltere nur als Minuten:Sekunden.
# Abgebrochene Durchlaeufe ("aborted") stehen in einer eigenen Zeile und zaehlen nicht bei
# "beendet" mit. Danach folgt, in welchem Raum verlorene und abgebrochene Durchlaeufe endeten.
# Laeuft unter Windows PowerShell 5.1 (kein pwsh noetig).

param(
    [string]$Pfad = (Join-Path $env:LOCALAPPDATA 'SilverAndAsh\runs.log'),
    [string]$Seit = ''
)

$ErrorActionPreference = 'Stop'
$kultur = [Globalization.CultureInfo]::InvariantCulture

if (-not (Test-Path -LiteralPath $Pfad)) {
    Write-Output "Keine Datei: $Pfad"
    exit 1
}

$ab = [datetime]::MinValue
if ($Seit) {
    $ab = [datetime]::ParseExact($Seit, 'yyyy-MM-dd', $kultur)
}

$laeufe = @()
$unlesbar = 0
foreach ($zeile in Get-Content -LiteralPath $Pfad -Encoding UTF8) {
    if (-not $zeile.Trim()) { continue }
    $muster = '^(\d{4}-\d{2}-\d{2}) \d{2}:\d{2}:\d{2} \| (won|lost|aborted) \| seed -?\d+ \| (\d+):(\d{2}) \|'
    if ($zeile -notmatch $muster) {
        $unlesbar++
        continue
    }

    $tag = [datetime]::ParseExact($Matches[1], 'yyyy-MM-dd', $kultur)
    $ausgang = $Matches[2]
    $sekunden = [double](([int]$Matches[3]) * 60 + [int]$Matches[4])
    if ($tag -lt $ab) { continue }
    if ($zeile -match '\| ticks (\d+)') { $sekunden = ([int]$Matches[1]) / 60.0 }
    $raum = '-'
    if ($zeile -match '\| room ([^|]+)') { $raum = $Matches[1].Trim() }

    $laeufe += [pscustomobject]@{ Ausgang = $ausgang; Sekunden = $sekunden; Raum = $raum }
}

function Format-Dauer([double]$sekunden) {
    $ganz = [int][math]::Floor($sekunden)
    return '{0}:{1:00}' -f [int][math]::Floor($ganz / 60), ($ganz % 60)
}

function Write-Gruppe([string]$name, $gruppe) {
    $werte = @($gruppe | ForEach-Object { $_.Sekunden } | Sort-Object)
    if ($werte.Count -eq 0) {
        Write-Output ('{0,-12} {1,6}        -        -        -' -f $name, 0)
        return
    }

    $mitte = [int][math]::Floor($werte.Count / 2)
    if ($werte.Count % 2 -eq 1) { $median = $werte[$mitte] }
    else { $median = ($werte[$mitte - 1] + $werte[$mitte]) / 2 }

    Write-Output ('{0,-12} {1,6} {2,8} {3,8} {4,8}' -f $name, $werte.Count, (Format-Dauer $median),
        (Format-Dauer $werte[0]), (Format-Dauer $werte[$werte.Count - 1]))
}

Write-Output ('{0,-12} {1,6} {2,8} {3,8} {4,8}' -f 'Ausgang', 'Laeufe', 'Median', 'Minimum', 'Maximum')
Write-Gruppe 'gewonnen' @($laeufe | Where-Object { $_.Ausgang -eq 'won' })
Write-Gruppe 'verloren' @($laeufe | Where-Object { $_.Ausgang -eq 'lost' })
Write-Gruppe 'beendet' @($laeufe | Where-Object { $_.Ausgang -ne 'aborted' })
Write-Gruppe 'abgebrochen' @($laeufe | Where-Object { $_.Ausgang -eq 'aborted' })

$enden = @($laeufe | Where-Object { $_.Ausgang -ne 'won' -and $_.Raum -ne '-' })
if ($enden.Count -gt 0) {
    Write-Output ''
    Write-Output 'Ende in Raum (verloren und abgebrochen):'
    $enden | Group-Object Ausgang, Raum | Sort-Object @{ Expression = 'Count'; Descending = $true }, Name | ForEach-Object {
        $ausgang = if ($_.Group[0].Ausgang -eq 'lost') { 'verloren' } else { 'abgebrochen' }
        Write-Output ('{0,6}  {1,-12} {2}' -f $_.Count, $ausgang, $_.Group[0].Raum)
    }
}

if ($unlesbar -gt 0) {
    Write-Output ''
    Write-Output "Nicht lesbare Zeilen: $unlesbar"
}
