# Prueft das Abnahme-Protokoll (docs/design/abnahmen.md) und meldet, welche Urteile des Menschen
# noch nicht ins Spiel gebaut sind. Die Leitung ruft es vor jedem Release auf.
#
#   powershell -ExecutionPolicy Bypass -File tools/abnahmen-pruefen.ps1 [-Pfad <datei>]
#
# Ausgabe:
#   FEHLER  Zeile hat nicht die Spalten der Kopfzeile, oder Quelle / "Eingebaut in" ist leer,
#           oder hinter dem Ende der Tabelle (Leerzeile) folgt noch eine Tabellenzeile, etwa
#           eine zweite Tabelle, oder die Datei ist kein gueltiges UTF-8. Das Skript endet dann
#           mit Exitcode 1.
#   OFFEN   Zeile, deren "Eingebaut in" "nicht eingebaut" oder "ungeklaert" enthaelt.
#           Offene Zeilen sind eine Meldung, kein Fehler (Exitcode 0).
# Zeilen mit PR-Nummer oder "entfaellt" erscheinen nicht. Eine Issue-Nummer allein gilt als gebaut:
# Ein Stueck, das nicht gebaut ist, muss "nicht eingebaut (...)" oder "ungeklaert (...)" tragen.
# Ein maskierter senkrechter Strich (Backslash und Pipe) in einer Zelle ist erlaubt und trennt keine Spalte.
# Laeuft unter Windows PowerShell 5.1 (kein pwsh noetig).

param(
    [string]$Pfad = (Join-Path (Split-Path -Parent $PSScriptRoot) 'docs\design\abnahmen.md')
)

$ErrorActionPreference = 'Stop'
try { [Console]::OutputEncoding = [System.Text.Encoding]::UTF8 } catch { }

function Get-Zellen([string]$zeile) {
    # "| a | b |" -> @('a', 'b'). Ein maskierter Strich (Backslash + Pipe) bleibt in der Zelle.
    $marke = [string][char]1
    $inner = $zeile.Trim().Replace('\|', $marke)
    $inner = $inner.Substring(1, $inner.Length - 1)
    if ($inner.EndsWith('|')) { $inner = $inner.Substring(0, $inner.Length - 1) }
    return @($inner.Split('|') | ForEach-Object { $_.Replace($marke, '\|').Trim() })
}

if (-not (Test-Path -LiteralPath $Pfad)) {
    Write-Host "FEHLER Datei nicht gefunden: $Pfad"
    exit 1
}

# Die Datei muss gueltiges UTF-8 sein. Der normale Leser ersetzt ungueltige Bytes stillschweigend
# durch Ersatzzeichen; der strenge Decoder wirft dagegen eine Ausnahme (Lehre aus PR 1128: Zeilen in cp1252).
$strikt = New-Object System.Text.UTF8Encoding($false, $true)
$bytes = [System.IO.File]::ReadAllBytes($Pfad)
try {
    [void]$strikt.GetString($bytes)
} catch {
    $nr = 1
    $stelle = 0
    foreach ($z in ([System.Text.Encoding]::GetEncoding(28591).GetString($bytes) -split "`n")) {
        try { [void]$strikt.GetString([System.Text.Encoding]::GetEncoding(28591).GetBytes($z)) }
        catch { Write-Host "FEHLER Zeile $nr ist kein gueltiges UTF-8 (etwa cp1252 gespeichert). Als UTF-8 ohne BOM neu speichern."; $stelle++ }
        $nr++
    }
    if ($stelle -eq 0) { Write-Host 'FEHLER Die Datei ist kein gueltiges UTF-8.' }
    exit 1
}
$zeilen = [System.IO.File]::ReadAllLines($Pfad, [System.Text.Encoding]::UTF8)
$kopf = $null
$kopfNr = 0
for ($i = 0; $i -lt $zeilen.Length; $i++) {
    if ($zeilen[$i].StartsWith('| Datum |')) { $kopf = Get-Zellen $zeilen[$i]; $kopfNr = $i + 1; break }
}
if ($null -eq $kopf) {
    Write-Host 'FEHLER Keine Kopfzeile "| Datum |" gefunden.'
    exit 1
}
$iQuelle = [Array]::IndexOf($kopf, 'Quelle')
$iEingebaut = [Array]::IndexOf($kopf, 'Eingebaut in')
if ($iQuelle -lt 0 -or $iEingebaut -lt 0) {
    Write-Host 'FEHLER Die Kopfzeile braucht die Spalten "Quelle" und "Eingebaut in".'
    exit 1
}

$offenMuster = 'nicht eingebaut|ungekl.rt|ungeklaert'
$fehler = 0
$gesamt = 0
$offen = New-Object System.Collections.ArrayList

# Die Zeilen der Tabelle laufen von der Kopfzeile bis zur ersten Zeile ohne "|" am Anfang.
for ($i = $kopfNr + 1; $i -lt $zeilen.Length; $i++) {
    $z = $zeilen[$i]
    if (-not $z.StartsWith('|')) { break }
    if ($z.StartsWith('|---')) { continue }
    $nr = $i + 1
    $gesamt++
    $zellen = Get-Zellen $z
    if ($zellen.Count -ne $kopf.Count) {
        Write-Host ("FEHLER Zeile {0}: {1} Spalten statt {2}." -f $nr, $zellen.Count, $kopf.Count)
        $fehler++
        continue
    }
    $fehlt = $false
    foreach ($spalte in @($iQuelle, $iEingebaut)) {
        if ([string]::IsNullOrWhiteSpace($zellen[$spalte]) -or $zellen[$spalte] -eq '-' -or $zellen[$spalte] -eq [string][char]0x2013) {
            Write-Host ("FEHLER Zeile {0} ({1}, {2}): Spalte '{3}' ist leer." -f $nr, $zellen[0], $zellen[2], $kopf[$spalte])
            $fehler++
            $fehlt = $true
        }
    }
    if ($fehlt) { continue }
    if ($zellen[$iEingebaut] -match $offenMuster) {
        [void]$offen.Add([pscustomobject]@{ Zeile = $nr; Datum = $zellen[0]; Stueck = $zellen[2]; Eingebaut = $zellen[$iEingebaut] })
    }
}

# Hinter dem Ende der Tabelle darf keine Tabellenzeile mehr stehen (Leerzeile mitten in der Tabelle, zweite Tabelle).
for ($j = $i + 1; $j -lt $zeilen.Length; $j++) {
    $z = $zeilen[$j]
    if ($z.StartsWith('|') -and -not $z.StartsWith('|---')) {
        Write-Host ("FEHLER Zeile {0}: Tabellenzeile nach dem Ende der Tabelle (Leerzeile in der Tabelle oder zweite Tabelle?); sie wurde nicht geprueft." -f ($j + 1))
        $fehler++
    }
}

Write-Host ("Abnahme-Protokoll {0}: {1} Zeilen, {2} offen, {3} Fehler." -f $Pfad, $gesamt, $offen.Count, $fehler)
foreach ($o in $offen) {
    Write-Host ("OFFEN  Zeile {0} | {1} | {2} | {3}" -f $o.Zeile, $o.Datum, $o.Stueck, $o.Eingebaut)
}
if ($fehler -gt 0) { exit 1 }
exit 0
