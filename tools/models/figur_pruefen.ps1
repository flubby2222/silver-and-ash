<#
.SYNOPSIS
  Fuehrt alle Pruefungen fuer eine Figur auf einmal aus: Durchdringung je Teile-Paar und Abstand je Teile-Paar.

.DESCRIPTION
  Ruft tools/models/durchdringung_pruefen.py fuer jedes Paar aus -Durchdringung und tools/models/abstand_pruefen.py
  fuer jedes Paar aus -Abstand auf und fasst die Ergebnisse in einer Tabelle zusammen.
  Ein Paar ist "muster_a:muster_b"; Muster sind Teile von Objektnamen, mehrere mit Komma (wie in den Python-Werkzeugen).
  Mehrere Paare werden mit Semikolon getrennt oder als Array uebergeben.
  -Gehalten prueft eine Hand gegen den Gegenstand, den sie haelt ("hand_r:stock,barrel"): jeder Dreiecksschnitt zaehlt
  als Durchdringung (Griff sticht durch Handruecken oder Finger), ausser er liegt in einer gekennzeichneten
  Kontaktflaeche der Innenseite. Die Kontaktflaechen stehen in <modell>.kontakt.json neben dem Modell (oder -Kontakt);
  fehlt die Datei, zaehlt jeder Schnitt.
  Rueckgabewert (Exit-Code): 0, wenn alle Paare frei sind, sonst 1.

.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File tools/models/figur_pruefen.ps1 -Modell design/proben/grafik/jaeger-key-art/runde-14/jaeger14_erhoben.glb `
    -Durchdringung "hair:collar,body,coat,jabot,hat;belt:coat;waistcoat:coat" -Abstand "pistol,barrel:hat_brim"
.EXAMPLE
  ... -Modell runde-19/jaeger19_mit_hut_keyart.glb -Gehalten "hand_r:stock,barrel,fittings,cock"
#>
param(
    [Parameter(Mandatory = $true)][string]$Modell,
    [string[]]$Durchdringung = @(),
    [string[]]$Abstand = @(),
    [string[]]$Gehalten = @(),
    [string]$Kontakt = "",
    [double]$Rand = 0.01,
    [string]$Blender = "D:/Program Files/Blender Foundation/Blender 5.3/blender.exe"
)

$ErrorActionPreference = "Stop"
$hier = Split-Path -Parent $MyInvocation.MyCommand.Path
$modellPfad = (Resolve-Path $Modell).Path

function Get-Paare([string[]]$liste) {
    $out = @()
    foreach ($eintrag in $liste) {
        foreach ($p in ($eintrag -split ";")) {
            if ($p.Trim() -eq "") { continue }
            $teile = $p.Split(":")
            if ($teile.Count -ne 2) { throw "Paar '$p' hat nicht die Form muster_a:muster_b" }
            $out += , @($teile[0].Trim(), $teile[1].Trim())
        }
    }
    return ,$out
}

$zeilen = @()
$allesFrei = $true

foreach ($paar in (Get-Paare $Durchdringung)) {
    $text = & $Blender --background --python "$hier/durchdringung_pruefen.py" -- $modellPfad $paar[0] $paar[1] 2>&1 | Out-String
    $ergebnis = if ($text -match "PRUEFUNG FEHLT") { "TEILE FEHLEN" } elseif ($text -match "ERGEBNIS (\S+)") { $Matches[1] } else { "FEHLER" }
    $details = ($text -split "`n" | Where-Object { $_ -match "^DURCHDRINGUNG" } | ForEach-Object { $_.Trim() }) -join " | "
    if ($ergebnis -ne "frei") { $allesFrei = $false }
    $zeilen += [pscustomobject]@{ Art = "Durchdringung"; A = $paar[0]; B = $paar[1]; Ergebnis = $ergebnis; Details = $details }
}

if ($Kontakt -eq "") { $Kontakt = [System.IO.Path]::ChangeExtension($modellPfad, ".kontakt.json") }
foreach ($paar in (Get-Paare $Gehalten)) {
    $zusatz = @()
    if (Test-Path $Kontakt) { $zusatz = @("--kontakt", (Resolve-Path $Kontakt).Path) }
    $text = & $Blender --background --python "$hier/durchdringung_pruefen.py" -- $modellPfad $paar[0] $paar[1] @zusatz 2>&1 | Out-String
    $ergebnis = if ($text -match "PRUEFUNG FEHLT") { "TEILE FEHLEN" } elseif ($text -match "ERGEBNIS (\S+)") { $Matches[1] } else { "FEHLER" }
    $details = ($text -split "`n" | Where-Object { $_ -match "^(DURCHDRINGUNG|KONTAKT)" } | ForEach-Object { $_.Trim() }) -join " | "
    if ($zusatz.Count -eq 0) { $details = ("ohne Kontaktdatei; " + $details).Trim() }
    if ($ergebnis -ne "frei") { $allesFrei = $false }
    $zeilen += [pscustomobject]@{ Art = "Gehalten"; A = $paar[0]; B = $paar[1]; Ergebnis = $ergebnis; Details = $details }
}

foreach ($paar in (Get-Paare $Abstand)) {
    $text = & $Blender --background --python "$hier/abstand_pruefen.py" -- $modellPfad $paar[0] $paar[1] --rand $Rand 2>&1 | Out-String
    $raum = ($text -split "`n" | Where-Object { $_ -match "^ABSTAND" } | Select-Object -First 1)
    $ergebnis = if ($text -match "PRUEFUNG FEHLT") { "TEILE FEHLEN" } elseif ($text -match "ERGEBNIS frei") { "frei" } `
                elseif ($text -match "ERGEBNIS (.+)") { $Matches[1].Trim() } else { "FEHLER" }
    $knapp = if ($text -match "\(kleinster Abstand in einer Ansicht ([0-9.]+) m\)") { "Ansicht min $($Matches[1]) m" } else { "" }
    if ($ergebnis -ne "frei") { $allesFrei = $false }
    $zeilen += [pscustomobject]@{ Art = "Abstand"; A = $paar[0]; B = $paar[1]; Ergebnis = $ergebnis; Details = ("$raum".Trim() + " " + $knapp) }
}

$zeilen | Format-Table -AutoSize -Wrap | Out-String -Width 200 | Write-Output
if ($allesFrei) { Write-Output "GESAMT frei"; exit 0 } else { Write-Output "GESAMT nicht frei"; exit 1 }
