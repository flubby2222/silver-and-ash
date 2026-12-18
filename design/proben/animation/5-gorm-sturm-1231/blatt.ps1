# Uebersichtsblatt Gorms Sturmangriff aus den Einzelbildern in zwischen/stills (System.Drawing, Windows PowerShell 5.1)
param([string]$Stills = (Join-Path $PSScriptRoot "zwischen\stills"), [string]$Mess = (Join-Path $PSScriptRoot "zwischen\messung.json"), [string]$Aus = $PSScriptRoot)
Add-Type -AssemblyName System.Drawing
$st = Get-Content (Join-Path $Stills "stills.json") -Raw -Encoding UTF8 | ConvertFrom-Json
$fontK = New-Object System.Drawing.Font("Segoe UI", 10, [System.Drawing.FontStyle]::Bold)
$fontT = New-Object System.Drawing.Font("Segoe UI", 20, [System.Drawing.FontStyle]::Bold)
$fontS = New-Object System.Drawing.Font("Segoe UI", 9)
$fontB = New-Object System.Drawing.Font("Segoe UI", 12, [System.Drawing.FontStyle]::Bold)
$weiss = [System.Drawing.Brushes]::White
$grau = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(190, 190, 200))
$gelb = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(240, 200, 110))
$bg = [System.Drawing.Color]::FromArgb(14, 12, 18)
$cw = 300; $h4 = 169; $hs = 360; $ab = 8; $lab = 80; $kopf = 110; $kap = 52
$blockH = $kap + 2 * ($h4 + $ab) + $hs + $ab + 56
$spalten = 8
$W = $lab + $spalten * ($cw + $ab) + $ab
$H = $kopf + 2 * $blockH + 60
$bmp = New-Object System.Drawing.Bitmap $W, $H
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.Clear($bg); $g.InterpolationMode = "HighQualityBicubic"; $g.TextRenderingHint = "ClearTypeGridFit"
$g.DrawString("Gorm - Sturmangriff (Probestueck #1231, zweite Vergleichsrunde)", $fontT, $weiss, 10, 8)
$g.DrawString("Takt: 120 BPM, 1 Schlag = 30 Ticks = 0,5 s. 1 Ankuendigung: 2 Schlaege (Tick 0-60, 1,0 s): Ducken 0-30, Anspannen 30-60 (beide Fuesse am Boden). 2 Lauf: Anlauf 60-120 (2 Schlaege, Tempo wird aufgebaut), dann Lauf mit 7,0 m/s, 1 Zyklus = 1 Schlag = 2 Schritte = 3,5 m.", $fontS, $grau, 10, 48)
$g.DrawString("3a Treffer: Aufprall Tick 180 (Schlag 6), Rueckprall, Erholung bis Tick 285 (Schlag 9,5), aufgerichtet Tick 300 (Schlag 10). 3b Auslaufen: Lauf bis Tick 195, Bremsen 54 Ticks, Erholung/Suchen bis Tick 369 (Schlag 12,3). 4 Durchbruch: nur eine Haltung im Lauf (Tick 150), Tempo bleibt.", $fontS, $grau, 10, 66)
$g.DrawString("Zeilen: Spielersicht 6 m, Spielersicht 12 m (Nebel), Seitenansicht (Gorm laeuft nach rechts, 1 Strich = 1 m). Markierung fuer Staub, Truemmer, Beben: siehe unten.", $fontS, $grau, 10, 84)
$bloecke = @(@("1 Ankuendigung", "2 Lauf"), @("3a Treffer", "3b Auslaufen"))
for ($b = 0; $b -lt 2; $b++) {
  $by = $kopf + $b * $blockH
  $sel = @($st | Where-Object { $bloecke[$b] -contains $_.abschnitt })
  $g.DrawString("Spieler 6 m", $fontK, $weiss, 4, $by + $kap + 70)
  $g.DrawString("Spieler 12 m", $fontK, $weiss, 4, $by + $kap + $h4 + $ab + 70)
  $g.DrawString("Seite", $fontK, $weiss, 4, $by + $kap + 2 * ($h4 + $ab) + 170)
  for ($i = 0; $i -lt $sel.Count; $i++) {
    $k = $sel[$i]; $t = [int]$k.tick
    $x = $lab + $ab + $i * ($cw + $ab)
    $g.DrawString($k.abschnitt, $fontB, $gelb, $x, $by + 4)
    $g.DrawString($k.titel, $fontS, $weiss, $x, $by + 28)
    $y = $by + $kap
    foreach ($z in @(@("n6", $h4), @("f12", $h4), @("seite", $hs))) {
      $im = [System.Drawing.Image]::FromFile((Join-Path $Stills ("s_{0}_{1}.png" -f $k.id, $z[0])))
      $g.DrawImage($im, $x, $y, $cw, $z[1]); $im.Dispose()
      $y += $z[1] + $ab
    }
    $m = $k.mess
    $g.DrawString(("Tick " + $t + " (Schlag " + ("{0:N2}" -f ($t / 30.0)) + ", " + ("{0:N2}" -f ($t / 60.0)) + " s)"), $fontK, $weiss, $x, $y)
    $g.DrawString(("Tempo " + ("{0:N1}" -f [double]$m.v) + " m/s  Hoehe " + $m.hoehe_max + " m  Boden " + $m.boden_min + " m"), $fontS, $grau, $x, $y + 18)
    $g.DrawString(("Bild voll ab " + $m.bildrand_ab + " m  Eindringen " + $m.eindringen + " m"), $fontS, $grau, $x, $y + 34)
  }
}
$mj = Get-Content $Mess -Raw -Encoding UTF8 | ConvertFrom-Json
$txt = ""
foreach ($sz in @("treffer", "leer")) {
  $z = $mj.$sz.zeilen
  $txt += $sz + ": hoechster Punkt " + (($z | Measure-Object hoehe_max -Maximum).Maximum) + " m, Boden min " + (($z | Measure-Object boden_min -Minimum).Minimum) + " m, Bild voll ab " + (($z | Measure-Object bildrand_ab -Maximum).Maximum) + " m;   "
}
$g.DrawString(("Gemessen (alle 2 Ticks): " + $txt), $fontS, $grau, 10, $H - 48)
$g.DrawString("Marker im Spiel: Staub/Truemmer/Beben loest der Durchbruch am Schulterdrehpunkt (upper_arm_nx) aus, der Aufprall an der Schulter, das Anspannen (Tick 30-60) als Bodenbeben-Anlauf.", $fontS, $grau, 10, $H - 30)
$g.Dispose()
$ziel = Join-Path $Aus "uebersicht.png"
$bmp.Save($ziel, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
Write-Output $ziel
