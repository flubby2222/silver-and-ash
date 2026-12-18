# Uebersichtsblatt Runde 2 aus zwischen\stills (stills_r2.json). Windows PowerShell 5.1, System.Drawing.
param([string]$Quelle = (Join-Path $PSScriptRoot "zwischen\stills"), [string]$Aus = $PSScriptRoot)
Add-Type -AssemblyName System.Drawing
$meta = Get-Content (Join-Path $Quelle "stills_r2.json") -Raw -Encoding UTF8 | ConvertFrom-Json
$fT = New-Object System.Drawing.Font("Segoe UI", 18, [System.Drawing.FontStyle]::Bold)
$fB = New-Object System.Drawing.Font("Segoe UI", 12, [System.Drawing.FontStyle]::Bold)
$fS = New-Object System.Drawing.Font("Segoe UI", 9)
$weiss = [System.Drawing.Brushes]::White
$grau = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(190, 190, 200))
$gelb = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(240, 200, 110))
$cw = 220; $h4 = 124; $hs = 264; $ab = 6; $lab = 78; $spalten = 6
$blockH = 30 + 2 * ($h4 + $ab) + $hs + $ab + 26
$bloecke = @(
  @("Astras Runde 1 (Vorher): Ankuendigung ready - sight - load", "R1_w", 5, "Tick"),
  @("Ankuendigung A - Aufbaeumen (Hoehe)", "A_w", 6, "Tick"),
  @("Ankuendigung B - Breite (tiefe, weite Hocke)", "B_w", 6, "Tick"),
  @("Lauf bei 16 m/s, Ablauf Doppelschritt (Bilder 7 Ticks auseinander)", "A_lauf_", 4, "Tick")
)
$W = $lab + $spalten * ($cw + $ab) + $ab; $H = 70 + $bloecke.Count * $blockH
$bmp = New-Object System.Drawing.Bitmap $W, $H
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.Clear([System.Drawing.Color]::FromArgb(14, 12, 18)); $g.InterpolationMode = "HighQualityBicubic"; $g.TextRenderingHint = "ClearTypeGridFit"
$g.DrawString("Gorm - Sturmangriff Runde 2: Ankuendigung A und B gegen Astras Runde 1, dazu der Lauf", $fT, $weiss, 8, 6)
$g.DrawString("Zeilen: Spielersicht 6 m, Spielersicht 12 m mit Nebel, Seitenansicht (Gorm laeuft nach rechts, 1 Strich = 1 m). Ankuendigung hier mit 0,8 s (48 Ticks): Bilder bei 0, 30, 50, 70, 85, 100 % der Warnung.", $fS, $grau, 8, 40)
$g.DrawString("Unten der Lauf bei 16 m/s (Ankuendigung A, Treffer-Fall): Stand, Flug und Aufsetzen je Fuss; Kamera dort auf 12 m Abstand.", $fS, $grau, 8, 54)
$names = @{ "R1_w" = @("0","1","2","3","4"); "A_w" = @("0","1","2","3","4","5"); "B_w" = @("0","1","2","3","4","5"); "A_lauf_" = @("a","b","c","d") }
$by = 70
foreach ($bl in $bloecke) {
  $g.DrawString($bl[0], $fB, $gelb, 8, $by + 2)
  $y0 = $by + 28
  $g.DrawString("Spieler 6 m", $fS, $weiss, 6, $y0 + 50); $g.DrawString("Spieler 12 m", $fS, $weiss, 6, $y0 + $h4 + $ab + 50); $g.DrawString("Seite", $fS, $weiss, 6, $y0 + 2 * ($h4 + $ab) + 120)
  $i = 0
  foreach ($n in $names[$bl[1]]) {
    $id = $bl[1] + $n
    $x = $lab + $ab + $i * ($cw + $ab); $y = $y0
    foreach ($z in @(@("n6", $h4), @("f12", $h4), @("seite", $hs))) {
      $im = [System.Drawing.Image]::FromFile((Join-Path $Quelle ("s_{0}_{1}.png" -f $id, $z[0])))
      $g.DrawImage($im, $x, $y, $cw, $z[1]); $im.Dispose(); $y += $z[1] + $ab
    }
    $m = $meta.$id
    $g.DrawString(("Tick {0} | Hoehe {1:N2} m, Breite {2:N2} m" -f [int]$m.tick, [double]$m.mess.hoehe_max, [double]$m.mess.breite_max), $fS, $grau, $x, $y)
    $i++
  }
  $by += $blockH
}
$bmp.Save((Join-Path $Aus "uebersicht.png"), [System.Drawing.Imaging.ImageFormat]::Png)
Write-Output (Join-Path $Aus "uebersicht.png")
