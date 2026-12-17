# Beschriftet die Bilder aus zwischen\g_<name> und baut je ein GIF in Echtzeit (30 Bilder/s, Windows PowerShell 5.1); dazu das GIF Seite an Seite
param([string]$Quelle = (Join-Path $PSScriptRoot "zwischen"), [string]$Aus = $PSScriptRoot)
Add-Type -AssemblyName System.Drawing
$font = New-Object System.Drawing.Font("Segoe UI", 13, [System.Drawing.FontStyle]::Bold)
$fontS = New-Object System.Drawing.Font("Segoe UI", 10)
$dunkel = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(170, 8, 6, 12))
$weiss = [System.Drawing.Brushes]::White
$gelb = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(240, 200, 110))
# Ordner, GIF, Titel, Breite, Hoehe, erstes Bild (Tick), GIF schreiben
$liste = @(
  @("g_erst", "sturm-erster-ansturm.gif", "Erster Ansturm, Bruellen", 640, 360, 0, 1),
  @("g_kurz_treffer", "sturm-kurz-treffer.gif", "Spaeterer Ansturm, Kurzbruellen 1,5 s, Treffer", 640, 360, 0, 1),
  @("g_kurz_leer", "sturm-kurz-leer.gif", "Spaeterer Ansturm, Kurzbruellen 1,5 s, ins Leere", 640, 360, 0, 1),
  @("g_seite_r3", "zwischen_r3.gif", "Runde 3", 500, 600, 100, 0),
  @("g_seite_astra", "zwischen_astra.gif", "Astra R1", 500, 600, 36, 0)
)
foreach ($e in $liste) {
  $q = Join-Path $Quelle $e[0]
  $tmp = Join-Path $Quelle ("anno_" + $e[0])
  New-Item -ItemType Directory -Force $tmp | Out-Null
  $info = Get-Content (Join-Path $q "frames.json") -Raw -Encoding UTF8 | ConvertFrom-Json
  $i = 0
  foreach ($f in $info) {
    if ([int]$f.t -lt $e[5]) { continue }
    $im = [System.Drawing.Image]::FromFile((Join-Path $q ("f{0:0000}.png" -f [int]$f.t)))
    $bmp = New-Object System.Drawing.Bitmap $e[3], $e[4]
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.InterpolationMode = "HighQualityBicubic"; $g.TextRenderingHint = "ClearTypeGridFit"
    $g.DrawImage($im, 0, 0, $e[3], $e[4]); $im.Dispose()
    $g.FillRectangle($dunkel, 0, 0, $e[3], 30)
    $g.DrawString(($e[2] + " - " + $f.name), $font, $gelb, 6, 3)
    if ($e[6] -eq 1) { $g.DrawString(("Tick {0}  {1:N2} s  Abst. {2:N1} m" -f [int]$f.t, ($f.t / 60.0), [double]$f.abstand), $fontS, $weiss, ($e[3] - 210), 8) }
    $g.Dispose()
    $bmp.Save((Join-Path $tmp ("a{0:0000}.png" -f $i)), [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
    $i++
  }
  if ($e[6] -eq 1) {
    $pal = Join-Path $tmp "pal.png"
    $ziel = Join-Path $Aus $e[1]
    & ffmpeg -y -loglevel error -framerate 30 -i (Join-Path $tmp "a%04d.png") -vf "palettegen=max_colors=96" $pal
    & ffmpeg -y -loglevel error -framerate 30 -i (Join-Path $tmp "a%04d.png") -i $pal -lavfi "paletteuse=dither=bayer:bayer_scale=4" $ziel
    Write-Output $ziel
  }
}
# Seite an Seite: Astra R1 links, Runde 3 rechts (beide ab dem Anlauf)
$a = Join-Path $Quelle "anno_g_seite_astra"; $r = Join-Path $Quelle "anno_g_seite_r3"
$pal = Join-Path $Quelle "pal_sbs.png"; $ziel = Join-Path $Aus "sturm-astra-gegen-r3.gif"
$fc = "[0:v][1:v]hstack=inputs=2"
& ffmpeg -y -loglevel error -framerate 30 -i (Join-Path $a "a%04d.png") -framerate 30 -i (Join-Path $r "a%04d.png") -filter_complex "$fc,palettegen=max_colors=96" $pal
& ffmpeg -y -loglevel error -framerate 30 -i (Join-Path $a "a%04d.png") -framerate 30 -i (Join-Path $r "a%04d.png") -i $pal -filter_complex "$fc[v];[v][2:v]paletteuse=dither=bayer:bayer_scale=4" $ziel
Write-Output $ziel
