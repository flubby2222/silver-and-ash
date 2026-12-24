# Kopfzeilen der Filme und die Phasenblaetter (Windows PowerShell 5.1, System.Drawing). Aufruf durch filme.py.
param([Parameter(Mandatory = $true)][string]$Zwischen, [string]$Aus, [switch]$Kopf, [switch]$Blatt)
$ErrorActionPreference = 'Stop'
if (-not $Aus) { $Aus = $PSScriptRoot }
Add-Type -AssemblyName System.Drawing
$fett = New-Object System.Drawing.Font('Segoe UI', 13, [System.Drawing.FontStyle]::Bold)
$klein = New-Object System.Drawing.Font('Segoe UI', 10)
$grund = [System.Drawing.Color]::FromArgb(255, 14, 11, 18)
$weiss = [System.Drawing.Brushes]::White
$gelb = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(240, 200, 110))

function Neu-Bild([int]$b, [int]$h) {
    $bild = New-Object System.Drawing.Bitmap $b, $h
    $g = [System.Drawing.Graphics]::FromImage($bild)
    $g.Clear($grund)
    $g.TextRenderingHint = 'ClearTypeGridFit'
    return $bild, $g
}

$namen = [ordered]@{ 'hammer' = 'Hammer'; 'hammer-stuck' = 'Hammer, Keule steckt'; 'swing' = 'Kettenschwung'; 'throw' = 'Hakenwurf' }
$versionen = [ordered]@{ 'heute' = 'HEUTE'; 'runde1' = 'RUNDE 1'; 'runde2' = 'RUNDE 2 (Probe)' }

if ($Kopf) {
    foreach ($kurz in $namen.Keys) {
        foreach ($praefix in @('p', 'p2')) {
            foreach ($art in @('normal', 'zeitlupe')) {
                $phase = if ($praefix -eq 'p2') { 'Phase 2, ' } else { '' }
                $tempo = if ($art -eq 'normal') { "${phase}Spieltempo, von vorn 8 m" }
                elseif ($praefix -eq 'p2') { "${phase}Zeitlupe 1/3, von vorn 8 m" }
                else { 'Zeitlupe 1/3, schraeg 7,5 m' }
                $bild, $g = Neu-Bild 1440 48
                $i = 0
                foreach ($wer in $versionen.Keys) {
                    $farbe = if ($wer -eq 'runde2') { $gelb } else { $weiss }
                    $g.DrawString("$($versionen[$wer]) - $($namen[$kurz])", $fett, $farbe, 10 + 480 * $i, 2)
                    $g.DrawString($tempo, $klein, $weiss, 12 + 480 * $i, 28)
                    $i++
                }

                $g.Dispose()
                $bild.Save((Join-Path $Zwischen "kopf_${praefix}-${kurz}_$art.png"), [System.Drawing.Imaging.ImageFormat]::Png)
                $bild.Dispose()
            }
        }
    }
}

if ($Blatt) {
    $spalten = @{
        'hammer'       = @('Ausholen', 'Ausholpose', 'Schlag', 'Aufschlag', 'Erholung')
        'hammer-stuck' = @('Ausholpose', 'Schlag', 'Keule steckt', 'Zerren', 'Losreissen')
        'swing'        = @('Ausholen', 'Wirbeln', 'Schwung beginnt', 'Trifft vorn', 'Erholung')
        'throw'        = @('Ausholen', 'Ausholpose', 'Loslassen', 'Nachschwingen', 'Einholen')
    }
    # Die Bildnummern stehen in filme.py; hier zaehlen nur die Dateien, nach Tick sortiert.
    foreach ($praefix in @('p', 'p2')) {
        $zb = 300; $zh = 186; $links = 110; $kopfh = 30
        $blockh = $kopfh + 3 * $zh
        $bild, $g = Neu-Bild ($links + 5 * $zb) ($namen.Count * $blockh)
        $g.InterpolationMode = 'HighQualityBicubic'
        $y = 0
        foreach ($kurz in $namen.Keys) {
            $szene = "$praefix-$kurz"
            $titel = $namen[$kurz] -replace 'Hammer, Keule steckt', 'Hammer 2'
            $g.DrawString($titel, $fett, $gelb, 6, $y + 4)
            $z = 0
            foreach ($wer in $versionen.Keys) {
                $dateien = @(Get-ChildItem (Join-Path $Zwischen 'blatt') -Filter "${szene}_${wer}_*.png" |
                        Sort-Object { [int]($_.BaseName -split '_')[-1] })
                if ($dateien.Count -ne 5) { throw "Phasenblatt: $szene $wer hat $($dateien.Count) statt 5 Bilder" }
                $oben = $y + $kopfh + $z * $zh
                $kurzname = @{ 'heute' = 'heute'; 'runde1' = 'Runde 1'; 'runde2' = 'Runde 2' }[$wer]
                $g.DrawString($kurzname, $fett, $(if ($wer -eq 'runde2') { $gelb } else { $weiss }), 12, $oben + 80)
                for ($s = 0; $s -lt 5; $s++) {
                    if ($z -eq 0) {
                        $tick = ($dateien[$s].BaseName -split '_')[-1]
                        $g.DrawString("$($spalten[$kurz][$s]) (Tick $tick)", $klein, $weiss, $links + 70 + $s * $zb, $y + 8)
                    }

                    $im = [System.Drawing.Image]::FromFile($dateien[$s].FullName)
                    $g.DrawImage($im, $links + $s * $zb, $oben, $zb - 3, $zh - 3)
                    $im.Dispose()
                }

                $z++
            }

            $y += $blockh
        }

        $g.Dispose()
        $name = if ($praefix -eq 'p') { 'phasenblatt.png' } else { 'phasenblatt_phase2.png' }
        $bild.Save((Join-Path $Aus $name), [System.Drawing.Imaging.ImageFormat]::Png)
        $bild.Dispose()
    }
}
