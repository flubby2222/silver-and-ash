# Beschriftet die Silhouetten aus `mess silhouetten <roh.png>` (Zeilen heute/Runde 1/Runde 2, je Tick Hammer/Schwung/Wurf).
param([Parameter(Mandatory = $true)][string]$Roh, [Parameter(Mandatory = $true)][string]$Aus)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$quelle = [System.Drawing.Image]::FromFile((Resolve-Path $Roh).Path)
$z = 260; $links = 100; $oben = 56
$bild = New-Object System.Drawing.Bitmap ($links + $quelle.Width), ($oben + $quelle.Height)
$g = [System.Drawing.Graphics]::FromImage($bild)
$g.Clear([System.Drawing.Color]::FromArgb(255, 14, 11, 18))
$g.TextRenderingHint = 'ClearTypeGridFit'
$g.DrawImage($quelle, $links, $oben, $quelle.Width, $quelle.Height)
$fett = New-Object System.Drawing.Font('Segoe UI', 13, [System.Drawing.FontStyle]::Bold)
$klein = New-Object System.Drawing.Font('Segoe UI', 11)
$weiss = [System.Drawing.Brushes]::White
$gelb = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(240, 200, 110))
$ticks = @(12, 20, 28)
$angriffe = @('Hammer', 'Schwung', 'Wurf')
for ($t = 0; $t -lt 3; $t++) {
    $g.DrawString("Tick $($ticks[$t]) nach Beginn des Ausholens (9 m, Phase 1)", $fett, $weiss, $links + $t * 3 * $z + 8, 4)
    for ($a = 0; $a -lt 3; $a++) { $g.DrawString($angriffe[$a], $klein, $weiss, $links + ($t * 3 + $a) * $z + 100, 30) }
    $g.FillRectangle($gelb, $links + $t * 3 * $z - 1, 0, 3, $bild.Height)
}

$zeilen = @('heute', 'Runde 1', 'Runde 2')
for ($r = 0; $r -lt 3; $r++) {
    $g.DrawString($zeilen[$r], $fett, $(if ($r -eq 2) { $gelb } else { $weiss }), 10, $oben + $r * $z + 115)
}

$g.Dispose(); $quelle.Dispose()
$bild.Save((Join-Path (Get-Location) $Aus), [System.Drawing.Imaging.ImageFormat]::Png)
$bild.Dispose()
