# Uebersichtsblatt je Variante aus den Einzelbildern in zwischen/ (System.Drawing, wie Probe 3)
param([string]$Ordner = (Join-Path $PSScriptRoot "zwischen"), [string]$Aus = $PSScriptRoot, [string]$Varianten = "A,B")
Add-Type -AssemblyName System.Drawing
$ph = Get-Content (Join-Path $Ordner "phasen.json") -Raw -Encoding UTF8 | ConvertFrom-Json
$mess = Get-Content (Join-Path $Ordner "messung.json") -Raw -Encoding UTF8 | ConvertFrom-Json
$fontK = New-Object System.Drawing.Font("Segoe UI", 11, [System.Drawing.FontStyle]::Bold)
$fontT = New-Object System.Drawing.Font("Segoe UI", 20, [System.Drawing.FontStyle]::Bold)
$fontS = New-Object System.Drawing.Font("Segoe UI", 10)
$weiss = [System.Drawing.Brushes]::White
$grau = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(190, 190, 200))
$bg = [System.Drawing.Color]::FromArgb(14, 12, 18)
foreach ($vk in $Varianten.Split(",")) {
  $v = $ph.$vk; $n = $v.schluessel.Count
  $cw = 360; $h4 = 203; $hs = 432; $kopf = 96; $kap = 58; $lab = 70; $ab = 8
  $W = $lab + $n * ($cw + $ab) + $ab; $H = $kopf + 2 * ($h4 + $ab) + $hs + $ab + $kap + 70
  $bmp = New-Object System.Drawing.Bitmap $W, $H
  $g = [System.Drawing.Graphics]::FromImage($bmp)
  $g.Clear($bg); $g.InterpolationMode = "HighQualityBicubic"; $g.TextRenderingHint = "ClearTypeGridFit"
  $sek = $v.gesamt / 60.0
  $g.DrawString(("Gorm Phase 2 - Einleitung   Variante " + $v.titel + "   (" + $v.gesamt + " Ticks = " + ("{0:N1}" -f $sek) + " s = " + ("{0:N0}" -f ($v.gesamt / 30)) + " Schlaege)"), $fontT, $weiss, 10, 8)
  $txt = ($v.abschnitte | ForEach-Object { $_.name + " " + $_.dauer + "t (" + $_.verlauf + ")" }) -join "   >   "
  $g.DrawString(("Abschnitte: " + $txt + "      Schlag = 30 Ticks (120 BPM); Bruell-Effekt: Maul, Beginn Tick 45 (Schlag 1,5)"), $fontS, $grau, 10, 52)
  $g.DrawString("Spieler 6 m", $fontK, $weiss, 4, $kopf + 80)
  $g.DrawString("Spieler 12 m", $fontK, $weiss, 4, $kopf + $h4 + $ab + 80)
  $g.DrawString("Seite", $fontK, $weiss, 4, $kopf + 2 * ($h4 + $ab) + 200)
  for ($i = 0; $i -lt $n; $i++) {
    $k = $v.schluessel[$i]; $t = [int]$k.tick
    $x = $lab + $ab + $i * ($cw + $ab)
    $zeilen = @(@("n6", $h4, 0), @("f12", $h4, 1), @("seite", $hs, 2))
    $y = $kopf
    foreach ($z in $zeilen) {
      $pfad = Join-Path $Ordner ("{0}_t{1:000}_{2}.png" -f $vk, $t, $z[0])
      $im = [System.Drawing.Image]::FromFile($pfad)
      $w2 = $cw; $h2 = $z[1]
      if ($z[0] -eq "seite") { $w2 = 360 }
      $g.DrawImage($im, $x, $y, $w2, $h2); $im.Dispose()
      $y += $z[1] + $ab
    }
    $schlag = "{0:N2}" -f ($t / 30.0)
    $g.DrawString(("Tick " + $t + "  (Schlag " + $schlag + ", " + ("{0:N2}" -f ($t / 60.0)) + " s)"), $fontK, $weiss, $x, $y)
    $g.DrawString($k.abschnitt, $fontS, $grau, $x, $y + 22)
  }
  $m = $mess.$vk
  $mx = ($m | Measure-Object hoehe_max -Maximum).Maximum
  $g.DrawString(("Geprueft (alle 3 Ticks): hoechster Punkt " + $mx + " m (Bossraum-Decke 6 m, kleine Raeume 3,5 m); Bild voll sichtbar ab " + ("{0:N1}" -f (($m | Measure-Object bildrand_ab -Maximum).Maximum)) + " m Abstand"), $fontS, $grau, 10, $H - 50)
  $g.Dispose()
  $ziel = Join-Path $Aus ("uebersicht-" + $vk.ToLower() + ".png")
  $bmp.Save($ziel, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
  Write-Output $ziel
}
