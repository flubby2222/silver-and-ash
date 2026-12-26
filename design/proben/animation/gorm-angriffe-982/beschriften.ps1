# Kopfzeilen der Filme und das Phasenblatt (Windows PowerShell 5.1, System.Drawing).
param([string]$Aus = $PSScriptRoot, [switch]$Kopf, [switch]$Blatt)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$zwischen = Join-Path $Aus 'zwischen'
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

$namen = [ordered]@{ 'p-hammer' = 'Hammer'; 'p-hammer-stuck' = 'Hammer, Keule steckt'; 'p-swing' = 'Kettenschwung'; 'p-throw' = 'Hakenwurf' }

if ($Kopf) {
    foreach ($szene in $namen.Keys) {
        foreach ($art in @('normal', 'zeitlupe')) {
            $tempo = if ($art -eq 'normal') { 'Spieltempo, von vorn 8 m' } else { 'Zeitlupe 1/3, schraeg 7,5 m' }
            $bild, $g = Neu-Bild 1280 34
            $g.DrawString("HEUTE - $($namen[$szene])", $fett, $weiss, 10, 4)
            $g.DrawString("NEU (Probe) - $($namen[$szene])", $fett, $gelb, 650, 4)
            $g.DrawString($tempo, $klein, $weiss, 440, 8)
            $g.DrawString($tempo, $klein, $weiss, 1080, 8)
            $g.Dispose()
            $bild.Save((Join-Path $zwischen "kopf_${szene}_$art.png"), [System.Drawing.Imaging.ImageFormat]::Png)
            $bild.Dispose()
        }
    }
}

if ($Blatt) {
    $spalten = @('Ausholen', 'Ausholpose', 'Schlag', 'Durchschwung', 'Erholung')
    $plan = [ordered]@{
        'p-hammer'       = @(26, 46, 60, 66, 185)
        'p-hammer-stuck' = @(46, 60, 170, 189, 280)
        'p-swing'        = @(12, 26, 37, 55, 97)
        'p-throw'        = @(8, 22, 31, 36, 116)
    }
    $spaltenSteckt = @('Ausholpose', 'Schlag', 'Keule steckt', 'Zerren', 'Losreissen')
    $spaltenSchwung = @('Ausholen', 'Wirbeln', 'Schwung beginnt', 'Trifft vorn', 'Erholung')
    $zb = 300; $zh = 186; $links = 90; $kopfh = 30
    $blockh = $kopfh + 2 * $zh
    $bild, $g = Neu-Bild ($links + 5 * $zb) ($plan.Count * $blockh)
    $g.InterpolationMode = 'HighQualityBicubic'
    $y = 0
    foreach ($szene in $plan.Keys) {
        $g.DrawString(($namen[$szene] -replace 'Hammer, Keule steckt', 'Hammer 2'), $fett, $gelb, 6, $y + 4)
        $titel = if ($szene -eq 'p-hammer-stuck') { $spaltenSteckt } elseif ($szene -eq 'p-swing') { $spaltenSchwung } else { $spalten }
        for ($s = 0; $s -lt 5; $s++) {
            $g.DrawString("$($titel[$s]) (Tick $($plan[$szene][$s]))", $klein, $weiss, $links + 90 + $s * $zb, $y + 8)
        }
        $z = 0
        foreach ($wer in @('heute', 'neu')) {
            $oben = $y + $kopfh + $z * $zh
            $g.DrawString($wer, $fett, $(if ($wer -eq 'neu') { $gelb } else { $weiss }), 12, $oben + 80)
            for ($s = 0; $s -lt 5; $s++) {
                $pfad = Join-Path $zwischen ("blatt\{0}_{1}_{2}.png" -f $szene, $wer, $plan[$szene][$s])
                $im = [System.Drawing.Image]::FromFile($pfad)
                $g.DrawImage($im, $links + $s * $zb, $oben, $zb - 3, $zh - 3)
                $im.Dispose()
            }
            $z++
        }
        $y += $blockh
    }
    $g.Dispose()
    $bild.Save((Join-Path $Aus 'phasenblatt.png'), [System.Drawing.Imaging.ImageFormat]::Png)
    $bild.Dispose()
}
