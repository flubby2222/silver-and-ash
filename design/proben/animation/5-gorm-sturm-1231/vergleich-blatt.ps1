# Vergleichsblatt Designer gegen Astra aus zwischen/vergleich (paare.json, vergleich_mess.json, Bilder s_*). Windows PowerShell 5.1, System.Drawing.
param([string]$Quelle = (Join-Path $PSScriptRoot "zwischen\vergleich"), [string]$Aus = $PSScriptRoot)
Add-Type -AssemblyName System.Drawing
$paare = Get-Content (Join-Path $Quelle "paare.json") -Raw -Encoding UTF8 | ConvertFrom-Json
$mess = Get-Content (Join-Path $Quelle "vergleich_mess.json") -Raw -Encoding UTF8 | ConvertFrom-Json
function M($sz, $wer) { foreach ($m in $mess) { if ($m.sz -eq $sz -and $m.wer -eq $wer) { return $m } } }
$fontT = New-Object System.Drawing.Font("Segoe UI", 20, [System.Drawing.FontStyle]::Bold)
$fontB = New-Object System.Drawing.Font("Segoe UI", 12, [System.Drawing.FontStyle]::Bold)
$fontK = New-Object System.Drawing.Font("Segoe UI", 10, [System.Drawing.FontStyle]::Bold)
$fontS = New-Object System.Drawing.Font("Segoe UI", 9)
$weiss = [System.Drawing.Brushes]::White
$grau = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(190, 190, 200))
$gelb = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(240, 200, 110))
$blau = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(120, 190, 255))
$rot = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 140, 120))
$bg = [System.Drawing.Color]::FromArgb(14, 12, 18)
$cw = 300; $h4 = 169; $hs = 360; $ab = 8; $lab = 80; $kopf = 120; $kap = 56
$blockH = $kap + 2 * ($h4 + $ab) + $hs + $ab + 74
$spalten = 8
$W = $lab + $spalten * ($cw + $ab) + $ab
$zeitH = 250
$tabH = 330
$H = $kopf + $zeitH + 2 * $blockH + $tabH
$bmp = New-Object System.Drawing.Bitmap $W, $H
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.Clear($bg); $g.InterpolationMode = "HighQualityBicubic"; $g.TextRenderingHint = "ClearTypeGridFit"
$g.DrawString("Gorm - Sturmangriff: Designer gegen Astra (gleicher Renderer, gleiche Kamera, gleiches Licht)", $fontT, $weiss, 10, 8)
$g.DrawString("Astras Haltungen und Zeiten unveraendert aus seiner sturm.py (Bilder zu 1/20 s, mit Tick/3 ausgewertet), auf mein Rig uebertragen; Deutungen: README-Vergleich.md. Takt 120 BPM, 1 Schlag = 30 Ticks = 0,5 s, Nullpunkt = Ende des Bruellens.", $fontS, $grau, 10, 50)
$g.DrawString("Je Abschnitt eine Haltung beider nebeneinander. Zeilen: Spielersicht 6 m, Spielersicht 12 m (mit Nebel), Seitenansicht (Gorm laeuft nach rechts, 1 Strich = 1 m). Zeit steht unter jedem Bild; wo die Abschnitte zeitlich auseinanderliegen, ist das gewollt (jeder in seiner Zeit).", $fontS, $grau, 10, 68)
$g.DrawString("Blau = Designer, Rot = Astra. Durchbruch: Designer Tick 150 im Lauf, Astra seine Blattzeile (Bild 30, 1,50 s). Kurve: beide mit 13 Grad Kurswinkel nach links; Astra seine Blattzeile (Bild 32), Designer die staerkste Lenkhaltung (Tick 150).", $fontS, $grau, 10, 86)

# --- Zeitbalken auf gemeinsamer Zeitachse ---
$y0 = $kopf
$g.DrawString("Zeiten auf gemeinsamer Achse (Sekunden nach Ende des Bruellens; helle Marke = Kontakt bzw. Bremsbeginn; schraffiert = angreifbar: Gorm steht, ist aber noch nicht wieder bereit)", $fontB, $gelb, 10, $y0)
$x0 = $lab + 120; $skala = 150.0; $ymax = $x0 + 6.2 * $skala
$zeilen = @(
  @("Treffer", "Designer", "treffer", @(@(0, 60, "Ankuendigung"), @(60, 180, "Lauf (Anlauf 60-120)"), @(180, 196, "Stoss"), @(196, 255, "Erholung (keucht)"), @(255, 285, "Aufrichten"), @(285, 300, "Ruhe")), 180),
  @("Treffer", "Astra", "treffer", @(@(0, 60, "Ankuendigung"), @(60, 150, "Lauf"), @(150, 180, "Treffer"), @(180, 240, "Erholung")), 150),
  @("Fehlschlag", "Designer", "leer", @(@(0, 60, "Ankuendigung"), @(60, 195, "Lauf (Anlauf 60-120)"), @(195, 219, "Bremsen"), @(219, 249, "Auslaufen"), @(249, 279, "Erholung"), @(279, 339, "Suchen"), @(339, 369, "Aufrichten")), 195),
  @("Fehlschlag", "Astra", "leer", @(@(0, 60, "Ankuendigung"), @(60, 150, "Lauf"), @(150, 195, "Ins Leere"), @(195, 270, "Erholung")), 150)
)
$farben = @{ "Ankuendigung" = @(90, 70, 120); "Lauf" = @(70, 90, 120); "Treffer" = @(150, 70, 60); "Stoss" = @(150, 70, 60); "Erholung" = @(80, 110, 80); "Ruhe" = @(60, 60, 70); "Aufrichten" = @(70, 100, 90); "Bremsen" = @(150, 100, 50); "Auslaufen" = @(130, 100, 70); "Suchen" = @(100, 100, 60); "Ins Leere" = @(150, 100, 50) }
$yy = $y0 + 52
for ($r = 0; $r -lt 4; $r++) {
  $z = $zeilen[$r]
  $m = M $z[2] ($z[1].ToLower())
  $g.DrawString($z[0] + " - " + $z[1], $fontK, $(if ($z[1] -eq "Designer") { $blau } else { $rot }), 10, $yy + 8)
  foreach ($s in $z[3]) {
    $key = ($s[2] -split " ")[0]; if ($s[2] -like "Ins Leere") { $key = "Ins Leere" }
    $c = $farben[$key]; if (-not $c) { $c = @(80, 80, 90) }
    $br = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb($c[0], $c[1], $c[2]))
    $xa = $x0 + ($s[0] / 60.0) * $skala; $xb = $x0 + ($s[1] / 60.0) * $skala
    $g.FillRectangle($br, $xa, $yy, $xb - $xa - 1, 30)
    $g.DrawString($s[2], $fontS, $weiss, $xa + 2, $yy + 8)
  }
  $hatch = New-Object System.Drawing.Drawing2D.HatchBrush ([System.Drawing.Drawing2D.HatchStyle]::WideUpwardDiagonal), ([System.Drawing.Color]::FromArgb(255, 240, 200, 110)), ([System.Drawing.Color]::FromArgb(0, 0, 0, 0))
  $xa = $x0 + ($m.steht / 60.0) * $skala; $xb = $x0 + ($m.bereit / 60.0) * $skala
  $g.FillRectangle($hatch, $xa, $yy + 32, $xb - $xa, 8)
  $g.DrawString(("angreifbar {0:N2} s" -f $m.angreifbar_s), $fontS, $gelb, $xb + 4, $yy + 30)
  $xk = $x0 + ($z[4] / 60.0) * $skala
  $g.DrawLine((New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(255, 255, 255)), 2), $xk, $yy - 4, $xk, $yy + 34)
  $yy += 52
}
for ($s = 0; $s -le 6.0; $s += 0.5) {
  $xs = $x0 + $s * $skala
  $g.DrawLine((New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(90, 90, 100))), $xs, $yy - 8, $xs, $yy + 2)
  $g.DrawString(("{0:N1}" -f $s), $fontS, $grau, $xs - 8, $yy + 2)
}
$g.DrawString("s", $fontS, $grau, $x0 + 6.2 * $skala + 4, $yy + 2)

# --- Haltungen nebeneinander ---
$bloecke = @(@("p1", "p2", "p3", "p4"), @("p5", "p6", "p7", "p8"))
for ($b = 0; $b -lt 2; $b++) {
  $by = $kopf + $zeitH + $b * $blockH
  $g.DrawString("Spieler 6 m", $fontK, $weiss, 4, $by + $kap + 70)
  $g.DrawString("Spieler 12 m", $fontK, $weiss, 4, $by + $kap + $h4 + $ab + 70)
  $g.DrawString("Seite", $fontK, $weiss, 4, $by + $kap + 2 * ($h4 + $ab) + 170)
  for ($i = 0; $i -lt 4; $i++) {
    $p = $paare | Where-Object { $_.id -eq $bloecke[$b][$i] }
    $xp = $lab + $ab + $i * 2 * ($cw + $ab)
    $g.DrawString($p.abschnitt, $fontB, $gelb, $xp, $by + 4)
    foreach ($w in @(@("d", 0, "Designer", $blau, $p.designer), @("a", 1, "Astra", $rot, $p.astra))) {
      $x = $xp + $w[1] * ($cw + $ab)
      $g.DrawString($w[2], $fontK, $w[3], $x, $by + 30)
      $y = $by + $kap
      foreach ($z in @(@("n6", $h4), @("f12", $h4), @("seite", $hs))) {
        $im = [System.Drawing.Image]::FromFile((Join-Path $Quelle ("s_{0}_{1}_{2}.png" -f $p.id, $w[0], $z[0])))
        $g.DrawImage($im, $x, $y, $cw, $z[1]); $im.Dispose()
        $y += $z[1] + $ab
      }
      $d = $w[4]; $t = [int]$d.tick; $seit = ($t - $d.kontakt) / 60.0
      $zeit = ("Tick {0}  Schlag {1:N2}  {2:N2} s" -f $t, ($t / 30.0), ($t / 60.0))
      $g.DrawString($zeit, $fontK, $weiss, $x, $y)
      $g.DrawString(("{0:+0.00;-0.00} s zum Kontakt/Bremsbeginn" -f $seit), $fontS, $grau, $x, $y + 18)
      $m = $d.mess
      $g.DrawString(("Hoehe " + $m.hoehe_max + " m  Boden " + $m.boden_min + " m  Keule " + $m.keule_boden + " m"), $fontS, $grau, $x, $y + 34)
      $g.DrawString(("Bild voll ab " + $m.bildrand_ab + " m  Eindringen " + $m.eindringen + " m"), $fontS, $grau, $x, $y + 50)
    }
  }
}

# --- Messtabelle ---
$ty = $kopf + $zeitH + 2 * $blockH + 6
$g.DrawString("Messtabelle (gleiches Verfahren fuer beide, je Tick gemessen; Verfahren und Deutungen: README-Vergleich.md)", $fontB, $gelb, 10, $ty)
$cols = @(@("Treffer", "treffer", "designer"), @("Treffer", "treffer", "astra"), @("Fehlschlag", "leer", "designer"), @("Fehlschlag", "leer", "astra"))
$cx = @(330, 560, 790, 1020)
$g.DrawString("Messgroesse", $fontK, $weiss, 10, $ty + 28)
for ($c = 0; $c -lt 4; $c++) { $g.DrawString(($cols[$c][0] + " " + $(if ($cols[$c][2] -eq "designer") { "Designer" } else { "Astra" })), $fontK, $(if ($cols[$c][2] -eq "designer") { $blau } else { $rot }), $cx[$c], $ty + 28) }
$zielstart = @{ "designer" = "0,50 s (Tick 30-60)"; "astra" = "0,55 s (Bild 9-20)" }
$zeilenT = @(
  @("Tempo im Lauf (Mittel / Spitze), m/s", { param($m) ("{0:N2} / {1:N2}" -f $m.v_lauf, $m.v_max) }),
  @("Strecke von der Bewegung bis Kontakt, m", { param($m) ("{0:N2}" -f $m.weg_m) }),
  @("Zielfestlegung bis Start", { param($m) $zielstart[$m.wer] }),
  @("Kurswinkel max / Drehrate max", { param($m) ("{0:N1} Grad / {1:N0} Grad/s" -f $m.psi_max, $m.psi_rate) }),
  @("Gorm steht nach Kontakt, s", { param($m) ("{0:N2}" -f $m.steht_s) }),
  @("wieder bereit nach Kontakt, s", { param($m) ("{0:N2}" -f $m.bereit_s) }),
  @("angreifbar (steht bis bereit), s", { param($m) ("{0:N2}" -f $m.angreifbar_s) }),
  @("hoechster Punkt (gesamt / im Lauf), m", { param($m) ("{0:N2} / {1:N2}" -f $m.hoehe_max, $m.hoehe_lauf) }),
  @("tiefster Punkt Koerper / Keule, m", { param($m) ("{0:N3} / {1:N3}" -f $m.boden_min, $m.keule_boden) }),
  @("Fussrutschen je Kontakt: max / Mittel, m", { param($m) ("{0:N2} / {1:N2}" -f $m.rutsch_max, $m.rutsch_mittel) }),
  @("Rutschstrecke je s Standzeit, m/s", { param($m) ("{0:N2}" -f $m.rutsch_anteil) }),
  @("Durchdringung Arm in Rumpf/Kopf (Kasten 80 %), m", { param($m) ("{0:N3}" -f $m.eindringen) }),
  @("Bild voll ab (Abstand), m", { param($m) ("{0:N2}" -f $m.bildrand_ab) })
)
$yy = $ty + 48
foreach ($row in $zeilenT) {
  $g.DrawString($row[0], $fontS, $grau, 10, $yy)
  for ($c = 0; $c -lt 4; $c++) {
    $m = M $cols[$c][1] $cols[$c][2]
    $g.DrawString((& $row[1] $m), $fontS, $weiss, $cx[$c], $yy)
  }
  $yy += 18
}
$g.Dispose()
$ziel = Join-Path $Aus "vergleich.png"
$bmp.Save($ziel, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
Write-Output $ziel
