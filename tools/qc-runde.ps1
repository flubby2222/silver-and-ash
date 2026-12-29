# Runs the light QC round (ADR 0014) in one go and writes the protocol docs/qualitaet/qc-<date>.md:
# CRAP report, dotnet list package --vulnerable, abnahmen-pruefen.ps1, models/bestand.py, pr-ueberschneidung.ps1,
# leere-temp-ordner.ps1 (counts only, deletes nothing), arbeitskopien.py (lists only, numbers only).
# Calls the existing tools, does not rebuild them. A failed step is marked as failed in the protocol,
# the other steps still run. Nothing is uploaded; the CRAP step may run 'dotnet tool restore', which fetches
# ReportGenerator from NuGet only if it is missing from the local cache (dotnet list package only queries NuGet).
# No Stryker: that belongs to the big round.
# First step: tools/datensicherung.ps1 writes a backup of the repository and the vault to another drive (issue #1155).
# It runs with -NurZahlen: the protocol is committed and gets numbers only, no names or paths from the Claude folder (issue #1172).
#
# Usage (from anywhere; the CRAP step runs the Core tests with coverage: 3 to 12 minutes):
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/qc-runde.ps1
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/qc-runde.ps1 -Datum 2026-12-14 -Ausgabe C:\temp\qc -Repo owner/name
#
# -Datum    ISO date for the protocol name and the reports (default: today)
# -Ausgabe  folder for qc-<date>.md, crap-<date>.md and modelle-<date>.md (default: docs/qualitaet);
#           the CRAP step compares with the newest earlier crap-*.md in this folder
# -Repo     GitHub repository for the overlap checker
# -Zeitgrenze       seconds per step before only that step's own process tree is ended and the step counts as failed (default 300)
# -ZeitgrenzeCrap   the same for the CRAP step, which runs the Core tests with coverage (default 14400: the whole step took 52 and 55 minutes on
#                   2026-12-14, issue #1157, and 5959 s on a loaded machine on 2026-12-28, where 5400 s were not enough, issue #1769)
#                   (0 = no limit for a step, for both switches)
# -SicherungsZiel   target folder of the backup step (default: the default of tools/datensicherung.ps1)
# -OhneSicherung    skip the backup step (for trial runs into a temp folder); the protocol then has no backup row
# All steps run in the repository root of this script, wherever it is started from. The CRAP step runs last.
# Exit code 0 = all steps ran, 1 = at least one step failed (findings of a tool are not failures), 2 = bad parameters.
# The row for docs/qualitaet/verlauf.md is printed at the end and stands in the protocol; it is not written there.
# Keep this file ASCII-only.

param(
    [string]$Datum = (Get-Date -Format 'yyyy-MM-dd'),
    [string]$Ausgabe = '',
    [string]$Repo = 'flubby2222/silver-and-ash',
    [int]$Zeitgrenze = 300,
    [int]$ZeitgrenzeCrap = 14400,
    [string]$SicherungsZiel = '',
    [switch]$OhneSicherung
)
. (Join-Path $PSScriptRoot 'temp-umlenken.ps1')   # temp files go to tmp\t of this worktree (#1563)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'qc-runde.lib.ps1')

$root = Split-Path -Parent $PSScriptRoot
if ($Ausgabe -eq '') { $Ausgabe = Join-Path $root 'docs\qualitaet' }
$parsed = [datetime]::MinValue
if ($Datum -notmatch '^\d{4}-\d{2}-\d{2}$' -or -not [datetime]::TryParseExact($Datum, 'yyyy-MM-dd', [cultureinfo]::InvariantCulture, 'None', [ref]$parsed)) {
    "Parameter -Datum muss ein ISO-Datum sein (JJJJ-MM-TT), war: $Datum"
    exit 2
}
if (-not (Test-Path -LiteralPath $Ausgabe)) { New-Item -ItemType Directory -Path $Ausgabe -Force | Out-Null }
$Ausgabe = (Resolve-Path -LiteralPath $Ausgabe).Path
try { [Console]::OutputEncoding = [System.Text.Encoding]::UTF8 } catch { }
$env:PYTHONIOENCODING = 'utf-8'

$crapDatei = Join-Path $Ausgabe "crap-$Datum.md"
$modelleDatei = Join-Path $Ausgabe "modelle-$Datum.md"
$protokoll = Join-Path $Ausgabe "qc-$Datum.md"
$ps = (Get-Command powershell.exe).Source
$voriges = Get-VorigesProtokoll $Ausgabe $Datum

$slnx = Join-Path $root 'SilverAndAsh.slnx'
$projekte = @(Select-String -LiteralPath $slnx -Pattern '<Project Path=').Count

$sicherung = Get-SicherungArgumente $root $Datum $SicherungsZiel

$schritte = @(
    @{ Id = 'sicherung'; Name = 'Datensicherung'; Zeit = 1800
        Datei = $ps; Kodierung = 'konsole'; Argumente = $sicherung
        Auswerten = {
            param($text)
            Get-SicherungErgebnis $text
        } }
    @{ Id = 'pakete'; Name = 'Pakete mit bekannter Sicherheitsl~ucke'
        Datei = 'dotnet'; Argumente = @('list', $slnx, 'package', '--vulnerable', '--include-transitive')
        Auswerten = {
            param($text)
            $befund = Get-PaketBefund $text $projekte
            if ($befund -eq 'befund') { @{ Zusammenfassung = '**BEFUND:** verwundbare Pakete gemeldet, Liste unten.' } }
            elseif ($befund -eq 'keine') { @{ Zusammenfassung = 'Keine Pakete mit bekannter Sicherheitsl~ucke.' } }
            else { throw 'Ausgabe von dotnet list package nicht erkannt (weder Liste noch Meldung "keine anf~alligen Pakete").' }
        } }
    @{ Id = 'abnahmen'; Name = 'Abnahmen-Pr~ufer'
        Datei = $ps; Kodierung = 'konsole'; Argumente = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', (Join-Path $root 'tools\abnahmen-pruefen.ps1'))
        Auswerten = {
            param($text)
            $offen = @($text -split "`r?`n" | Where-Object { $_ -match '^OFFEN' }).Count
            @{ Zusammenfassung = "Tabelle ohne Fehler, $offen offene Urteile (nicht eingebaut oder ungekl~art)." }
        } }
    @{ Id = 'modelle'; Name = 'Bestandspr~ufer Modelle'
        Datei = 'python'; Argumente = @('-X', 'utf8', (Join-Path $root 'tools\models\bestand.py'), '--out', $modelleDatei, '--date', $Datum)
        Auswerten = {
            param($text)
            $m = [regex]::Match($text, '(\d+) Modelle, (\d+) mit Abweichung')
            if (-not $m.Success) { throw 'Ausgabezeile "N Modelle, M mit Abweichung" fehlt.' }
            @{ Zusammenfassung = "$($m.Groups[1].Value) Modelle, $($m.Groups[2].Value) mit mindestens einer Abweichung von einem Richtwert (Richtwerte, keine Schranke)."
               Datei = (Split-Path -Leaf $modelleDatei); Kennzahlen = @{ Abweichung = $m.Groups[2].Value } }
        } }
    @{ Id = 'ueberschneidung'; Name = '~Uberschneidungs-Pr~ufer offener PRs'; OkCodes = @(0, 1)
        Datei = $ps; Kodierung = 'konsole'; Argumente = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', (Join-Path $root 'tools\pr-ueberschneidung.ps1'), '-Repo', $Repo)
        Auswerten = {
            param($text, $code)
            if ($code -eq 1) { @{ Zusammenfassung = '**BEFUND:** Dateien in mehr als einem offenen PR, Liste unten.' } }
            else { @{ Zusammenfassung = 'Keine Datei in mehr als einem offenen PR.' } }
        } }
    @{ Id = 'temp'; Name = 'Leere Ordner im Temp-Ordner'
        Datei = $ps; Kodierung = 'konsole'; Argumente = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', (Join-Path $root 'tools\leere-temp-ordner.ps1'))
        Auswerten = {
            param($text)
            $m = [regex]::Match($text, 'Leere Ordner von dotnet.*: (\d+)')
            if (-not $m.Success) { throw 'Ausgabezeile "Leere Ordner von dotnet ...: N" fehlt.' }
            @{ Zusammenfassung = "$($m.Groups[1].Value) leere Ordner von dotnet im Temp-Ordner, 24 h und ~alter (nur gez~ahlt, nichts gel~oscht)." }
        } }
    @{ Id = 'kopien'; Name = 'Fertige Arbeitskopien'; Zeit = 900
        Datei = 'python'; Argumente = @('-X', 'utf8', (Join-Path $root 'tools\arbeitskopien.py'), '--groessen', '--nur-zahlen')
        Auswerten = {
            param($text)
            $n = [regex]::Match($text, 'Fertige Arbeitskopien: (\d+)')
            $p = [regex]::Match($text, 'Platz der fertigen Arbeitskopien: ([0-9,]+ GB)')
            if (-not $n.Success -or -not $p.Success) { throw 'Zeilen "Fertige Arbeitskopien: N" und "Platz ...: X GB" fehlen.' }
            @{ Zusammenfassung = "$($n.Groups[1].Value) fertige Arbeitskopien mit $($p.Groups[1].Value) (nur gelistet, nichts entfernt; entfernen entscheidet der Mensch)." }
        } }
    @{ Id = 'crap'; Name = 'CRAP-Bericht'
        Datei = 'python'; Argumente = @('-X', 'utf8', (Join-Path $root 'tools\crap-report.py'), '--out', $crapDatei, '--date', $Datum); Zeit = $ZeitgrenzeCrap
        Auswerten = {
            $report = [System.IO.File]::ReadAllText($crapDatei, [System.Text.Encoding]::UTF8)
            $k = Get-CrapKennzahlen $report
            if (-not $k) { throw "Kopf des Berichts nicht lesbar: $crapDatei" }
            @{ Zusammenfassung = "Zeilen $($k.Zeilen), Zweige $($k.Zweige), $($k.Methoden) Methoden, davon $($k.Ueber30) mit CRAP ~uber 30."
               Vergleich = (Get-CrapVergleich $report); Datei = (Split-Path -Leaf $crapDatei); Kennzahlen = $k }
        } }
)

if ($OhneSicherung) { $schritte = @($schritte | Where-Object { $_.Id -ne 'sicherung' }) }

$ergebnisse = @()
foreach ($s in $schritte) {
    $name = Expand-Umlaute $s.Name
    "== $name"
    $ok = @(0); if ($s.OkCodes) { $ok = $s.OkCodes }
    $zeit = $Zeitgrenze; if ($s.ContainsKey('Zeit')) { $zeit = $s.Zeit }
    $kod = 'utf8'; if ($s.Kodierung) { $kod = $s.Kodierung }
    $r = Invoke-QcSchritt -Id $s.Id -Name $s.Name -Datei $s.Datei -Argumente $s.Argumente -Arbeitsordner $root -Zeitgrenze $zeit -Kodierung $kod -OkCodes $ok -Auswerten $s.Auswerten
    "   $($r.Status) in $($r.Dauer) s" + $(if ($r.Status -ne 'ok') { ": $(Expand-Umlaute $r.Fehler)" } else { '' })
    $ergebnisse += $r
}

$befehl = 'powershell -NoProfile -ExecutionPolicy Bypass -File tools/qc-runde.ps1 -Datum ' + $Datum
$text = New-QcProtokoll $Datum $ergebnisse $voriges $befehl
[System.IO.File]::WriteAllText($protokoll, $text, (New-Object System.Text.UTF8Encoding($false)))
''
"Protokoll: $protokoll"
'Zeile f~ur docs/qualitaet/verlauf.md (die Leitung pr~uft und tr~agt sie dort ein):' | ForEach-Object { Expand-Umlaute $_ }
Expand-Umlaute (Get-VerlaufZeile $Datum $ergebnisse)

if (@($ergebnisse | Where-Object { $_.Status -ne 'ok' }).Count -gt 0) { exit 1 }
exit 0
