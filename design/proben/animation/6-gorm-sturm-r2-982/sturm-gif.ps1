# Beschriftet die Bilder aus zwischen\g_<name> und baut je ein GIF in Echtzeit (30 Bilder/s, 640x360, Windows PowerShell 5.1)
param([string]$Quelle = (Join-Path $PSScriptRoot "zwischen"), [string]$Aus = $PSScriptRoot)
Add-Type -AssemblyName System.Drawing
$font = New-Object System.Drawing.Font("Segoe UI", 13, [System.Drawing.FontStyle]::Bold)
$fontS = New-Object System.Drawing.Font("Segoe UI", 10)
$dunkel = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(170, 8, 6, 12))
$weiss = [System.Drawing.Brushes]::White
$gelb = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(240, 200, 110))
$liste = @(@("g_treffer16", "sturm-treffer.gif", "16 m/s, Treffer", 640, 360), @("g_leer16", "sturm-leer.gif", "16 m/s, ins Leere", 640, 360), @("g_treffer10", "sturm-10ms.gif", "10 m/s, Treffer", 640, 360), @("g_seite16", "sturm-seite-16ms.gif", "Seite 16 m/s, Treffer", 500, 600))
foreach ($e in $liste) {
  $q = Join-Path $Quelle $e[0]
  $tmp = Join-Path $Quelle ("anno_" + $e[0])
  New-Item -ItemType Directory -Force $tmp | Out-Null
  $info = Get-Content (Join-Path $q "frames.json") -Raw -Encoding UTF8 | ConvertFrom-Json
  $i = 0
  foreach ($f in $info) {
    $im = [System.Drawing.Image]::FromFile((Join-Path $q ("f{0:0000}.png" -f [int]$f.t)))
    $bmp = New-Object System.Drawing.Bitmap $e[3], $e[4]
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.InterpolationMode = "HighQualityBicubic"; $g.TextRenderingHint = "ClearTypeGridFit"
    $g.DrawImage($im, 0, 0, $e[3], $e[4]); $im.Dispose()
    $g.FillRectangle($dunkel, 0, 0, $e[3], 30)
    $g.DrawString(($e[2] + " - " + $f.name), $font, $gelb, 6, 3)
    $g.DrawString(("Tick {0}  {1:N2} s  Abst. {2:N1} m" -f [int]$f.t, ($f.t / 60.0), [double]$f.abstand), $fontS, $weiss, ($e[3] - 210), 8)
    $g.Dispose()
    $bmp.Save((Join-Path $tmp ("a{0:0000}.png" -f $i)), [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
    $i++
  }
  $pal = Join-Path $tmp "pal.png"
  $ziel = Join-Path $Aus $e[1]
  & ffmpeg -y -loglevel error -framerate 30 -i (Join-Path $tmp "a%04d.png") -vf "palettegen=max_colors=96" $pal
  & ffmpeg -y -loglevel error -framerate 30 -i (Join-Path $tmp "a%04d.png") -i $pal -lavfi "paletteuse=dither=bayer:bayer_scale=4" $ziel
  Write-Output $ziel
}
