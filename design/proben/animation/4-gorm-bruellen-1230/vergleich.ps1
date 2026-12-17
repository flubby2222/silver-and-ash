# Vergleichsblatt: Designer B (oben) gegen Astra B (unten), gleiche Kamera, Spalten am Bruell-Beginn ausgerichtet
param([string]$Ordner = (Join-Path $PSScriptRoot "zwischen\vergleich"), [string]$Aus = $PSScriptRoot)
Add-Type -AssemblyName System.Drawing
# Spalten: Abstand zum Bruell-Beginn; Designer Tick = 45 + s*60, Astra Tick = 60 + s*60
$spalten = @(
  @{ txt = "-0,75 s"; d = 0;   a = 15 }, @{ txt = "-0,25 s"; d = 30;  a = 45 }, @{ txt = "Bruell-Beginn"; d = 45; a = 60 },
  @{ txt = "+0,5 s"; d = 75;  a = 90 },  @{ txt = "+1,0 s"; d = 105; a = 120 }, @{ txt = "Ende"; d = 180; a = 180 })
$fontK = New-Object System.Drawing.Font("Segoe UI", 11, [System.Drawing.FontStyle]::Bold)
$fontT = New-Object System.Drawing.Font("Segoe UI", 20, [System.Drawing.FontStyle]::Bold)
$fontS = New-Object System.Drawing.Font("Segoe UI", 10)
$weiss = [System.Drawing.Brushes]::White
$grau = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(190, 190, 200))
$gold = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(230, 190, 110))
$bg = [System.Drawing.Color]::FromArgb(14, 12, 18)
$cw = 360; $h4 = 203; $hs = 432; $kopf = 100; $kap = 40; $lab = 120; $ab = 8
$n = $spalten.Count
$W = $lab + $n * ($cw + $ab) + $ab
$blocks = @(@("n6", $h4, "Spieler 6 m"), @("f12", $h4, "Spieler 12 m, Nebel"), @("seite", $hs, "Seite, 3,5 m und 6 m"))
$H = $kopf + $kap + 3 * (2 * ($h4 + $ab)) + 80
$H = $kopf + $kap + 2 * (2 * ($h4 + $ab)) + 2 * ($hs + $ab) + 90
$bmp = New-Object System.Drawing.Bitmap $W, $H
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.Clear($bg); $g.InterpolationMode = "HighQualityBicubic"; $g.TextRenderingHint = "ClearTypeGridFit"
$g.DrawString("Gorm Phase 2: Designer B gegen Astra B (gleiche Kamera, gleiches Licht, gleiche Textur, gleicher Renderer)", $fontT, $weiss, 10, 8)
$g.DrawString("Spalten gleich weit vom Bruell-Beginn (Designer: Tick 45 von 180, Astra: Tick 60 von 180). Oben je Block Designer B, darunter Astra B. Kette und Haken vereinfacht und bei beiden gleich gesetzt.", $fontS, $grau, 10, 52)
$g.DrawString("Haltungen Astra: Winkel aus probe.py unveraendert auf das Rig uebertragen; Zwischenwerte nach ihrer README gelaeufig gemacht (Einsinken weich, Hochreissen beschleunigt, Halten gleichmaessig).", $fontS, $grau, 10, 72)
for ($i = 0; $i -lt $n; $i++) {
  $x = $lab + $ab + $i * ($cw + $ab)
  $g.DrawString($spalten[$i].txt, $fontK, $gold, $x, $kopf + 4)
}
$y = $kopf + $kap
foreach ($b in $blocks) {
  foreach ($who in @(@("B", "Designer B", "d"), @("AB", "Astra B", "a"))) {
    $g.DrawString($who[1], $fontK, $weiss, 4, $y + $b[1] / 2 - 10)
    $g.DrawString($b[2], $fontS, $grau, 4, $y + $b[1] / 2 + 10)
    for ($i = 0; $i -lt $n; $i++) {
      $x = $lab + $ab + $i * ($cw + $ab)
      $t = $spalten[$i][$who[2]]
      $pfad = Join-Path $Ordner ("{0}_t{1:000}_{2}.png" -f $who[0], $t, $b[0])
      $im = [System.Drawing.Image]::FromFile($pfad)
      $g.DrawImage($im, $x, $y, $cw, $b[1]); $im.Dispose()
      $g.DrawString(("Tick " + $t), $fontS, $grau, $x + 4, $y + 2)
    }
    $y += $b[1] + $ab
  }
}
$g.DrawString("Gemessen alle 3 Ticks, siehe README und Bericht. Gleiche Ansicht: Auge 1,6 m, 70 Grad senkrecht, 854 x 480.", $fontS, $grau, 10, $H - 40)
$g.Dispose()
$ziel = Join-Path $Aus "vergleich-b.png"
$bmp.Save($ziel, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
Write-Output $ziel
