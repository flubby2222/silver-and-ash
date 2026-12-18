# Uebersichtsblatt Runde 3 aus zwischen\st3 (Runde 3, Astra R1) und zwischen\st2 (Runde 2). Windows PowerShell 5.1, System.Drawing.
param([string]$Q3 = (Join-Path $PSScriptRoot "zwischen\st3"), [string]$Q2 = (Join-Path $PSScriptRoot "zwischen\st2"), [string]$Aus = $PSScriptRoot)
Add-Type -AssemblyName System.Drawing
$meta = Get-Content (Join-Path $Q3 "stills_r3.json") -Raw -Encoding UTF8 | ConvertFrom-Json
$meta2 = Get-Content (Join-Path $Q2 "stills_r2.json") -Raw -Encoding UTF8 | ConvertFrom-Json
$fT = New-Object System.Drawing.Font("Segoe UI", 18, [System.Drawing.FontStyle]::Bold)
$fB = New-Object System.Drawing.Font("Segoe UI", 12, [System.Drawing.FontStyle]::Bold)
$fS = New-Object System.Drawing.Font("Segoe UI", 9)
$weiss = [System.Drawing.Brushes]::White
$grau = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(190, 190, 200))
$gelb = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(240, 200, 110))
$cw = 220; $h4 = 124; $hs = 220; $ab = 6; $lab = 70; $spalten = 6
# je Zeile: Titel, Praefix, Quelle (3 oder 2), Zahl der Bilder
$bloecke = @(
  @("Lauf bei 16 m/s: Astras Runde 1 (ein Doppelschritt, 30 Ticks, Bilder 5 Ticks auseinander)", "R1_lauf", 3, 6),
  @("Lauf bei 16 m/s: Runde 2 (Fussverankerung, Bilder 5 Ticks auseinander)", "R2_lauf", 2, 6),
  @("Lauf bei 16 m/s: Runde 3 (Zyklus 34 Ticks, Bilder knapp 6 Ticks auseinander)", "R3_lauf", 3, 6),
  @("Aufsetzen: Astras Runde 1 (Bilder 2 Ticks auseinander)", "R1_land", 3, 6),
  @("Aufsetzen: Runde 3 (Ticks -8, -2, +2, +6, +10, +16 um die Landung)", "R3_land", 3, 6),
  @("Erster Ansturm, Bruellen + Laden (2,3 s; Bilder bei 0, 20, 40, 55, 75, 100 %)", "R3_bruell", 3, 6),
  @("Spaeterer Ansturm: Kurzbruellen in 1,2 s (72 Ticks)", "K72_", 3, 6),
  @("Spaeterer Ansturm: Kurzbruellen in 1,5 s (90 Ticks)", "K90_", 3, 6)
)
$blockH = 30 + $h4 + $ab + $hs + $ab + 20
$W = $lab + $spalten * ($cw + $ab) + $ab; $H = 60 + $bloecke.Count * $blockH
$bmp = New-Object System.Drawing.Bitmap $W, $H
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.Clear([System.Drawing.Color]::FromArgb(14, 12, 18)); $g.InterpolationMode = "HighQualityBicubic"; $g.TextRenderingHint = "ClearTypeGridFit"
$g.DrawString("Gorm - Sturmangriff Runde 3: Gewicht im Lauf und Aufsetzen, Ankuendigung = Bruellen", $fT, $weiss, 8, 6)
$g.DrawString("Je Zeile oben Spielersicht (12 m, mit Nebel), unten Seitenansicht (Gorm laeuft nach rechts, 1 Strich = 1 m). Darunter Tick, Wurzelhoehe (Rumpf-Hub) und Hoehe.", $fS, $grau, 8, 38)
$by = 60
foreach ($bl in $bloecke) {
  $g.DrawString($bl[0], $fB, $gelb, 8, $by + 2)
  $y0 = $by + 28
  $g.DrawString("Spieler", $fS, $weiss, 6, $y0 + 50); $g.DrawString("Seite", $fS, $weiss, 6, $y0 + $h4 + $ab + 90)
  for ($i = 0; $i -lt $bl[3]; $i++) {
    $id = $bl[1] + $i
    $qd = if ($bl[2] -eq 2) { $Q2 } else { $Q3 }
    $m = if ($bl[2] -eq 2) { $meta2.$id } else { $meta.$id }
    $x = $lab + $ab + $i * ($cw + $ab); $y = $y0
    foreach ($z in @(@("f12", $h4), @("seite", $hs))) {
      $im = [System.Drawing.Image]::FromFile((Join-Path $qd ("s_{0}_{1}.png" -f $id, $z[0])))
      $g.DrawImage($im, $x, $y, $cw, $z[1]); $im.Dispose(); $y += $z[1] + $ab
    }
    $g.DrawString(("Tick {0} | Hoehe {1:N2} m" -f [int]$m.tick, [double]$m.mess.hoehe_max), $fS, $grau, $x, $y)
  }
  $by += $blockH
}
$bmp.Save((Join-Path $Aus "uebersicht.png"), [System.Drawing.Imaging.ImageFormat]::Png)
Write-Output (Join-Path $Aus "uebersicht.png")
