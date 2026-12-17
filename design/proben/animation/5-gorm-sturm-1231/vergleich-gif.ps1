# Beschriftet die Bilder aus zwischen/vergleich_gif/gif_<wer> und baut je ein GIF in Echtzeit (30 Bilder/s, 640x360, Windows PowerShell 5.1)
param([string]$Quelle = (Join-Path $PSScriptRoot "zwischen\vergleich_gif"), [string]$Aus = $PSScriptRoot)
Add-Type -AssemblyName System.Drawing
$font = New-Object System.Drawing.Font("Segoe UI", 13, [System.Drawing.FontStyle]::Bold)
$fontS = New-Object System.Drawing.Font("Segoe UI", 10)
$dunkel = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(170, 8, 6, 12))
$weiss = [System.Drawing.Brushes]::White
$gelb = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(240, 200, 110))
$ab = @{ "Ducken" = "1 Ankuendigung: Ducken"; "Anspannen" = "1 Ankuendigung: Anspannen"; "Anlauf" = "2 Lauf: Anlauf"; "Lauf" = "2 Lauf"; "Bremsen" = "3b Ins Leere: Bremsen"; "Auslaufen" = "3b Ins Leere: Auslaufen"; "Erholung" = "Erholung nach Fehlschlag"; "Suchen" = "Erholung: sucht den Spieler"; "Aufrichten" = "Aufrichten" }
foreach ($wer in @("designer", "astra")) {
  $q = Join-Path $Quelle ("gif_" + $wer)
  $tmp = Join-Path $Quelle ("anno_" + $wer)
  New-Item -ItemType Directory -Force $tmp | Out-Null
  $info = Get-Content (Join-Path $q "frames.json") -Raw -Encoding UTF8 | ConvertFrom-Json
  $titel = if ($wer -eq "designer") { "Designer" } else { "Astra" }
  $i = 0
  foreach ($f in $info) {
    $im = [System.Drawing.Image]::FromFile((Join-Path $q ("f{0:0000}.png" -f [int]$f.t)))
    $bmp = New-Object System.Drawing.Bitmap 640, 360
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.InterpolationMode = "HighQualityBicubic"; $g.TextRenderingHint = "ClearTypeGridFit"
    $g.DrawImage($im, 0, 0, 640, 360); $im.Dispose()
    $g.FillRectangle($dunkel, 0, 0, 640, 30)
    $name = $ab[$f.name]; if (-not $name) { $name = $f.name }
    $g.DrawString(($titel + " - " + $name), $font, $gelb, 6, 3)
    $g.DrawString(("Tick {0}  {1:N2} s  Abstand {2:N1} m" -f [int]$f.t, ($f.t / 60.0), [double]$f.abstand), $fontS, $weiss, 400, 8)
    $g.Dispose()
    $bmp.Save((Join-Path $tmp ("a{0:0000}.png" -f $i)), [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
    $i++
  }
  $pal = Join-Path $tmp "pal.png"
  $ziel = Join-Path $Aus ("vergleich-" + $wer + "-leer.gif")
  & ffmpeg -y -loglevel error -framerate 30 -i (Join-Path $tmp "a%04d.png") -vf "palettegen=max_colors=96" $pal
  & ffmpeg -y -loglevel error -framerate 30 -i (Join-Path $tmp "a%04d.png") -i $pal -lavfi "paletteuse=dither=bayer:bayer_scale=4" $ziel
  Write-Output $ziel
}
