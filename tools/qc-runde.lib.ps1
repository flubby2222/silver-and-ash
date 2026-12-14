# Functions of tools/qc-runde.ps1 (light QC round). Dot-sourced by the script and by qc-runde.tests.ps1.
# Keep this file ASCII-only: German text uses tokens that Expand-Umlaute turns into the real characters
# (~a ~o ~u ~A ~O ~U ~s = ae oe ue Ae Oe Ue sz, ~- = en dash, ~> = right arrow). New-QcProtokoll expands once at the end.

function Expand-Umlaute([string]$text) {
    $map = @(@('~a', 0xE4), @('~o', 0xF6), @('~u', 0xFC), @('~A', 0xC4), @('~O', 0xD6), @('~U', 0xDC), @('~s', 0xDF), @('~-', 0x2013), @('~>', 0x2192))
    foreach ($pair in $map) { $text = $text.Replace($pair[0], [string][char]$pair[1]) }
    return $text
}

# Reads a file that a (grand)child process may still hold open for writing.
function Read-QcDatei([string]$Pfad, [System.Text.Encoding]$Kodierung) {
    $fs = New-Object System.IO.FileStream($Pfad, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read, [System.IO.FileShare]::ReadWrite)
    try { $sr = New-Object System.IO.StreamReader($fs, $Kodierung); try { return $sr.ReadToEnd() } finally { $sr.Dispose() } }
    finally { $fs.Dispose() }
}

# Runs a native program as its own process with a time limit (seconds, 0 = none). Output goes to temp files and is
# read back (stdout, then stderr). On timeout only this process and its children are ended (taskkill /T /F on its PID).
# $Kodierung: 'utf8' (python -X utf8 always writes UTF-8) or 'konsole' (powershell.exe children write in the encoding of the
# shared console, which qc-runde.ps1 sets to UTF-8; decoded with [Console]::OutputEncoding at run time, never a fixed code page).
# Returns @{ Text; Code; Zeitgrenze }.
function Invoke-QcProzess([string]$Datei, [string[]]$Argumente, [string]$Arbeitsordner, [int]$Zeitgrenze, [string]$Kodierung = 'utf8') {
    $teile = @(foreach ($a in $Argumente) { if ($a -match '[\s"]' -or $a -eq '') { '"' + ($a -replace '"', '\"') + '"' } else { $a } })
    $out = [System.IO.Path]::GetTempFileName()
    $err = [System.IO.Path]::GetTempFileName()
    $p = $null
    $zeit = $false
    try {
        $sp = @{ FilePath = $Datei; RedirectStandardOutput = $out; RedirectStandardError = $err; PassThru = $true; NoNewWindow = $true }
        if ($teile.Count -gt 0) { $sp['ArgumentList'] = ($teile -join ' ') }
        if ($Arbeitsordner -ne '') { $sp['WorkingDirectory'] = $Arbeitsordner }
        $p = Start-Process @sp
        $null = $p.Handle
        $ms = -1; if ($Zeitgrenze -gt 0) { $ms = $Zeitgrenze * 1000 }
        if (-not $p.WaitForExit($ms)) {
            $zeit = $true
            & taskkill.exe /F /T /PID $p.Id 2>&1 | Out-Null
            $null = $p.WaitForExit(10000)
        }
        else { $p.WaitForExit() }
        $enc = [System.Text.Encoding]::UTF8
        if ($Kodierung -eq 'konsole') { $enc = [Console]::OutputEncoding }
        $text = ((Read-QcDatei $out $enc) + "`n" + (Read-QcDatei $err $enc)).Trim()
        $code = 0; if ($zeit) { $code = -1 } else { $code = [int]$p.ExitCode }
        return @{ Text = $text; Code = $code; Zeitgrenze = $zeit }
    }
    finally {
        Remove-Item -LiteralPath $out, $err -Force -ErrorAction SilentlyContinue
    }
}

# Runs one step. Either $Aktion (script block, in-process, no time limit) or $Datei + $Argumente (own process,
# with $Zeitgrenze seconds and $Arbeitsordner). Output and the exit code are captured.
# Status 'ok' = the tool ran and its exit code is in $OkCodes; 'gescheitert' = anything else
# (exception, other exit code, time limit exceeded, or $Auswerten throwing). Never throws.
# $Auswerten (optional): { param($ausgabe, $code) @{ Zusammenfassung = '..'; Kennzahlen = @{ key = 'value' }; Vergleich = '..'; Datei = 'name.md' } }
function Invoke-QcSchritt([string]$Id, [string]$Name, [scriptblock]$Aktion = $null, [int[]]$OkCodes = @(0), [scriptblock]$Auswerten = $null,
        [string]$Datei = '', [string[]]$Argumente = @(), [string]$Arbeitsordner = '', [int]$Zeitgrenze = 0, [string]$Kodierung = 'utf8') {
    $start = Get-Date
    $text = ''
    $code = 0
    $fehler = ''
    $global:LASTEXITCODE = 0
    $old = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        if ($Datei -ne '') {
            $pr = Invoke-QcProzess $Datei $Argumente $Arbeitsordner $Zeitgrenze $Kodierung
            $text = $pr.Text
            $code = $pr.Code
            if ($pr.Zeitgrenze) { $fehler = "Zeitgrenze von $Zeitgrenze s ~uberschritten, Prozessbaum des Schritts beendet" }
            elseif ($OkCodes -notcontains $code) { $fehler = "Exitcode $code" }
        }
        else {
            $text = (@(& $Aktion 2>&1 | ForEach-Object { "$_" }) -join "`n")
            $code = [int]$global:LASTEXITCODE
            if ($OkCodes -notcontains $code) { $fehler = "Exitcode $code" }
        }
    }
    catch {
        $fehler = $_.Exception.Message
        $code = -1
    }
    $ErrorActionPreference = $old
    $r = $null
    if ($fehler -eq '' -and $Auswerten) {
        try { $r = & $Auswerten $text $code }
        catch { $fehler = "Auswertung: $($_.Exception.Message)" }
    }
    $status = 'ok'
    if ($fehler -ne '') { $status = 'gescheitert' }
    $kennzahlen = @{}
    if ($r -and $r.Kennzahlen) { $kennzahlen = $r.Kennzahlen }
    return [pscustomobject]@{
        Id = $Id; Name = $Name; Status = $status; ExitCode = $code; Fehler = $fehler
        Dauer = [int][math]::Round(((Get-Date) - $start).TotalSeconds)
        Zusammenfassung = $(if ($r) { [string]$r.Zusammenfassung } else { '' })
        Vergleich = $(if ($r) { [string]$r.Vergleich } else { '' })
        Datei = $(if ($r) { [string]$r.Datei } else { '' })
        Kennzahlen = $kennzahlen; Ausgabe = $text
    }
}

# Arguments of the backup step. -NurZahlen is always there: the protocol is committed, so no names or paths from the user's
# Claude folder may reach it (issue #1172). $Extra: more arguments (trial runs, tests).
function Get-SicherungArgumente([string]$Root, [string]$Datum, [string]$Ziel = '', [string[]]$Extra = @()) {
    $a = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', (Join-Path $Root 'tools\datensicherung.ps1'), '-Datum', $Datum, '-NurZahlen')
    if ($Ziel -ne '') { $a += @('-Ziel', $Ziel) }
    return ,@($a + $Extra)
}

# The summary of the backup step: the text after "Sicherung ok: "; throws if the line is missing.
function Get-SicherungErgebnis([string]$text) {
    $m = [regex]::Match($text, '(?m)^Sicherung ok: (.+)$')
    if (-not $m.Success) { throw 'Zeile "Sicherung ok: ..." fehlt.' }
    return @{ Zusammenfassung = $m.Groups[1].Value.Trim() }
}

function Get-Auszug([string]$text, [int]$max = 25) {
    $lines = @($text -split "`r?`n" | Where-Object { $_.Trim() -ne '' })
    if ($lines.Count -le $max) { return ($lines -join "`n") }
    return (($lines | Select-Object -First $max) -join "`n") + "`n... ($($lines.Count - $max) weitere Zeilen)"
}

# Numbers from the header of the CRAP report ("98,6 %" etc.); $null if a line is missing.
function Get-CrapKennzahlen([string]$report) {
    $k = @{}
    $m = [regex]::Match($report, 'Zeilen ([0-9,]+ %) \(\d+ von \d+\), Zweige ([0-9,]+ %)')
    if (-not $m.Success) { return $null }
    $k['Zeilen'] = $m.Groups[1].Value; $k['Zweige'] = $m.Groups[2].Value
    $m = [regex]::Match($report, '\*\*Methoden:\*\* (\d+), davon (\d+) mit CRAP')
    if (-not $m.Success) { return $null }
    $k['Methoden'] = $m.Groups[1].Value; $k['Ueber30'] = $m.Groups[2].Value
    return $k
}

# The section "Vergleich zum vorigen Bericht" of the CRAP report (without the data block); '' if there is none.
function Get-CrapVergleich([string]$report) {
    $m = [regex]::Match($report, '(?s)## Vergleich zum vorigen Bericht\r?\n(.*?)(\r?\n<!--|\z)')
    if (-not $m.Success) { return '' }
    return $m.Groups[1].Value.Trim()
}

# Reads the output of 'dotnet list package --vulnerable': 'befund' (package rows "   > Name ..." or the English/German
# header of the list), 'keine' (the English/German "no vulnerable packages" message), $null (not recognised).
# The SDK writes in the language of the system, so both are covered; anything else is a failed step, never a silent ok.
function Get-PaketBefund([string]$text, [int]$Projekte = 0) {
    if ($text -match '(?m)^\s+>\s+\S' -or $text -match 'has the following vulnerable packages|folgenden anf.lligen Pakete') { return 'befund' }
    $keine = @($text -split "`r?`n" | Where-Object { $_ -match 'no vulnerable packages|keine anf.lligen Pakete' }).Count
    # With $Projekte > 0 every project needs its own verdict: one all-clear line must not cover a project that printed an error.
    if ($keine -gt 0 -and ($Projekte -le 0 -or $keine -eq $Projekte)) { return 'keine' }
    return $null
}

# Name of the latest earlier protocol qc-<date>.md in $Ordner (older than $Datum); $null if none.
function Get-VorigesProtokoll([string]$Ordner, [string]$Datum) {
    if (-not (Test-Path -LiteralPath $Ordner)) { return $null }
    $files = @(Get-ChildItem -LiteralPath $Ordner -Filter 'qc-????-??-??.md' | Where-Object { $_.BaseName.Substring(3) -lt $Datum } | Sort-Object Name)
    if ($files.Count -eq 0) { return $null }
    return $files[-1].Name
}

# The row for docs/qualitaet/verlauf.md (not written there automatically: the Leitung checks and pastes it).
function Get-VerlaufZeile([string]$Datum, $Ergebnisse) {
    $z = '~-'; $b = '~-'; $m = '~-'; $o = '~-'; $mod = '~-'
    $crap = @($Ergebnisse | Where-Object { $_.Id -eq 'crap' })
    if ($crap.Count -eq 1 -and $crap[0].Status -eq 'ok' -and $crap[0].Kennzahlen.Zeilen) {
        $z = $crap[0].Kennzahlen.Zeilen; $b = $crap[0].Kennzahlen.Zweige; $m = $crap[0].Kennzahlen.Methoden; $o = $crap[0].Kennzahlen.Ueber30
    }
    $modelle = @($Ergebnisse | Where-Object { $_.Id -eq 'modelle' })
    if ($modelle.Count -eq 1 -and $modelle[0].Status -eq 'ok' -and $modelle[0].Kennzahlen.Abweichung) { $mod = $modelle[0].Kennzahlen.Abweichung }
    return "| $Datum | leicht | $z | $b | $m | $o | ~- | $mod | (Leitung tr~agt ein) |"
}

function New-QcProtokoll([string]$Datum, $Ergebnisse, [string]$Voriges, [string]$Befehl) {
    $gescheitert = @($Ergebnisse | Where-Object { $_.Status -ne 'ok' })
    $l = New-Object System.Collections.ArrayList
    $raw = [string][char]1   # lines with this prefix come from tools and are not token-expanded
    [void]$l.Add("# QC-Runde (leicht) ~- $Datum")
    [void]$l.Add('')
    [void]$l.Add("Erzeugt mit ``$Befehl`` ([tools/qc-runde.ps1](../../tools/qc-runde.ps1)). Ablauf und Regeln: [README](README.md), [ADR 0014](../entscheidungen/0014-risikoklassen-und-qc-nach-kalender.md). Nur Skripte, keine Pr~uf-Sitzung; Stryker geh~ort nicht zur leichten Runde.")
    [void]$l.Add('')
    [void]$l.Add('## Was aus der Verbesserung der letzten Runde wurde')
    [void]$l.Add('')
    if ($Voriges) { [void]$l.Add("Vorrunde: [$Voriges]($Voriges), Abschnitt `"Verbesserung bis zur n~achsten Runde`".") }
    else { [void]$l.Add('Keine fr~uhere Runde vorhanden.') }
    [void]$l.Add('')
    [void]$l.Add('<!-- PLATZHALTER: Die Leitung f~ullt aus, was aus der Verbesserung der Vorrunde wurde (Issue oder PR). "Nichts" ist ein Befund und geh~ort in den Chat. -->')
    [void]$l.Add('')
    [void]$l.Add('## Ergebnis')
    [void]$l.Add('')
    if ($gescheitert.Count -eq 0) { [void]$l.Add("Alle $($Ergebnisse.Count) Schritte sind gelaufen. Was jeder Schritt gemeldet hat, steht unten; Befunde der Werkzeuge sind keine gescheiterten Schritte.") }
    else { [void]$l.Add("**$($gescheitert.Count) von $($Ergebnisse.Count) Schritten gescheitert:** " + (($gescheitert | ForEach-Object { $_.Name }) -join ', ') + '. Die ~ubrigen sind gelaufen.') }
    [void]$l.Add('')
    [void]$l.Add('| Schritt | Status | Dauer | Ergebnis |')
    [void]$l.Add('|---|---|--:|---|')
    foreach ($r in $Ergebnisse) {
        $erg = $r.Zusammenfassung
        if ($r.Status -ne 'ok') { $erg = $r.Fehler }
        [void]$l.Add("| $($r.Name) | $($r.Status) | $($r.Dauer) s | " + (($erg -replace '\|', '/') -replace "`r?`n", ' ') + ' |')
    }
    [void]$l.Add('')
    [void]$l.Add('## Kennzahlen f~ur verlauf.md')
    [void]$l.Add('')
    [void]$l.Add('Zeile zur ~Ubernahme in [verlauf.md](verlauf.md) (Spalten wie dort; Mutation Score gibt es nur in der gro~sen Runde). Die Spalte `Umgesetzte Verbesserung` tr~agt die Leitung ein, wenn sie die Zeile ~ubernimmt.')
    [void]$l.Add('')
    [void]$l.Add((Get-VerlaufZeile $Datum $Ergebnisse))
    foreach ($r in $Ergebnisse) {
        [void]$l.Add('')
        [void]$l.Add("## $($r.Name)")
        [void]$l.Add('')
        if ($r.Status -ne 'ok') { [void]$l.Add("**GESCHEITERT:** $($r.Fehler) (nach $($r.Dauer) s)."); [void]$l.Add('') }
        elseif ($r.Zusammenfassung) { [void]$l.Add($r.Zusammenfassung); [void]$l.Add('') }
        if ($r.Vergleich) { [void]$l.Add('**Vergleich zur letzten Runde:**'); [void]$l.Add(''); [void]$l.Add($raw + $r.Vergleich); [void]$l.Add('') }
        if ($r.Datei) { [void]$l.Add("Bericht: [$($r.Datei)]($($r.Datei))"); [void]$l.Add('') }
        $auszug = Get-Auszug $r.Ausgabe
        if ($auszug -ne '') { [void]$l.Add('```text'); [void]$l.Add($raw + $auszug); [void]$l.Add('```') }
    }
    [void]$l.Add('')
    [void]$l.Add('## Verbesserung bis zur n~achsten Runde')
    [void]$l.Add('')
    [void]$l.Add('<!-- PLATZHALTER: Die Leitung nennt mindestens eine Verbesserung aus diesem Protokoll, die bis zur n~achsten Runde umgesetzt ist (nicht nur als Issue abgelegt). -->')
    $out = foreach ($line in $l) {
        if ($line.StartsWith($raw)) { ($line.Substring(1) -replace "`n", "`n$raw").Replace($raw, '') } else { Expand-Umlaute $line }
    }
    return (($out -join "`n") + "`n")
}
