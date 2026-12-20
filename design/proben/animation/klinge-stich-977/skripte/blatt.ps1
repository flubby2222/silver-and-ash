<#
Bildblatt aus nummerierten Einzelbildern (frame-0000.png ...), mit Beschriftung (System.Drawing).
 -Ordner  ein oder mehrere Bildordner (je ein Block)
 -Titel   Titel je Block
 -Start / -Ende / -Schritt  Bildnummern (Tick nach dem Druck = Nummer - Druck)
 -Druck   Nummer des Bildes, in dem der Druck faellt (Tick 0 der Beschriftung)
 -Spalten Bilder je Zeile in einem Block
 -Neben   Bloecke nebeneinander statt untereinander
 -Skala   Verkleinerung der 854x480-Bilder
 -Fadenkreuz  kleines Kreuz in der Bildmitte einzeichnen
 -Aus     Ergebnisdatei (png)
#>
param(
  [Parameter(Mandatory=$true)][string[]]$Ordner,
  [string[]]$Titel = @(),
  [int]$Start = 12, [int]$Ende = 29, [int]$Schritt = 1, [int]$Druck = 12,
  [int]$Spalten = 6, [switch]$Neben, [double]$Skala = 0.4, [switch]$Fadenkreuz,
  [Parameter(Mandatory=$true)][string]$Aus, [string]$Unterzeile = ''
)
Add-Type -AssemblyName System.Drawing
$nums = @(); for ($n = $Start; $n -le $Ende; $n += $Schritt) { $nums += $n }
$tw = [int](854 * $Skala); $th = [int](480 * $Skala)
$rows = [math]::Ceiling($nums.Count / $Spalten)
$kopf = 26; $rand = 6
$bw = $Spalten * ($tw + $rand) + $rand
$bh = $kopf + $rows * ($th + 16 + $rand) + $rand
$sub = 0; if ($Unterzeile -ne '') { $sub = 22 }
if ($Neben) { $W = $bw * $Ordner.Count; $Hh = $bh + $sub } else { $W = $bw; $Hh = $bh * $Ordner.Count + $sub }
$bmp = New-Object System.Drawing.Bitmap $W, $Hh
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.Clear([System.Drawing.Color]::FromArgb(24,22,26))
$g.InterpolationMode = 'HighQualityBicubic'
$f1 = New-Object System.Drawing.Font 'Consolas', 13, ([System.Drawing.FontStyle]::Bold)
$f2 = New-Object System.Drawing.Font 'Consolas', 9
$wh = [System.Drawing.Brushes]::White
$gr = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(200,200,120))
$pen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(230,230,60)), 1
for ($b = 0; $b -lt $Ordner.Count; $b++) {
  if ($Neben) { $ox = $b * $bw; $oy = 0 } else { $ox = 0; $oy = $b * $bh }
  $t = ''; if ($b -lt $Titel.Count) { $t = $Titel[$b] }
  $g.DrawString($t, $f1, $wh, $ox + 8, $oy + 3)
  for ($i = 0; $i -lt $nums.Count; $i++) {
    $c = $i % $Spalten; $r = [math]::Floor($i / $Spalten)
    $x = $ox + $rand + $c * ($tw + $rand); $y = $oy + $kopf + $r * ($th + 16 + $rand)
    $file = Join-Path $Ordner[$b] ('frame-{0:0000}.png' -f $nums[$i])
    $img = [System.Drawing.Image]::FromFile($file)
    $g.DrawImage($img, $x, $y, $tw, $th)
    $img.Dispose()
    if ($Fadenkreuz) { $cx = $x + $tw/2; $cy = $y + $th/2; $g.DrawLine($pen, $cx-5, $cy, $cx+5, $cy); $g.DrawLine($pen, $cx, $cy-5, $cx, $cy+5) }
    $g.DrawString(('Tick {0}' -f ($nums[$i] - $Druck)), $f2, $gr, $x, $y + $th + 1)
  }
}
if ($sub -gt 0) { $g.DrawString($Unterzeile, $f2, $wh, 8, $Hh - $sub + 4) }
$bmp.Save($Aus, [System.Drawing.Imaging.ImageFormat]::Png)
$g.Dispose(); $bmp.Dispose()
