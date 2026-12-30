<#
.SYNOPSIS
Zeichnet Grundrisse von Raumvorlagen vorher und nachher nebeneinander auf ein Blatt.
.DESCRIPTION
Liest zwei JSON-Dateien, die `dotnet run tools/raum-props.cs -- --rooms <ordner> --json <datei>` schreibt.
Nord ist oben, eine Zelle ist 2 x 2 m. Die Beschriftung kommt aus einer JSON-Datei (UTF-8):
{ "treasure/crypt.txt": { "title": "...", "note": "...", "labels": [ { "text": "...", "x": 3.5, "z": 2 } ] } }
(x und z in Zellen; die Schildchen stehen nur im Grundriss "nachher").
.EXAMPLE
tools/raum-props-grundriss.ps1 -Before tmp/alt.json -After tmp/neu.json -Rooms combat/l-hall.txt,combat/pillars.txt -Captions beschriftung.json -Out tmp/blatt.png
#>
param(
    [Parameter(Mandatory)][string]$Before,
    [Parameter(Mandatory)][string]$After,
    [Parameter(Mandatory)][string[]]$Rooms,
    [string]$Captions,
    [Parameter(Mandatory)][string]$Out,
    [string]$Title = 'Grundrisse vorher und nachher',
    [int]$CellPixels = 28,
    [int]$Columns = 2
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
if ($Rooms.Count -eq 1) { $Rooms = $Rooms[0] -split ',' }
function Read-Json([string]$path) { Get-Content -LiteralPath $path -Raw -Encoding UTF8 | ConvertFrom-Json }
$old = Read-Json $Before
$new = Read-Json $After
$texts = if ($Captions) { Read-Json $Captions } else { $null }

function New-Brush([string]$hex) { New-Object System.Drawing.SolidBrush ([System.Drawing.ColorTranslator]::FromHtml($hex)) }
function New-Font([single]$size, [string]$style = 'Regular') { New-Object System.Drawing.Font 'Segoe UI', $size, ([System.Drawing.FontStyle]$style), ([System.Drawing.GraphicsUnit]::Pixel) }
$kinds = [ordered]@{
    'barrel' = @('Fass', '#8a4f1d'); 'crate' = @('Kiste', '#c98f45'); 'urn' = @('Urne', '#3f7f8c'); 'pumpkin' = @([string]('K' + [char]0xFC + 'rbis'), '#e8650a')
    'bucket' = @('Eimer', '#5f6b78'); 'table' = @('Tisch', '#5b3a6e'); 'chair' = @('Stuhl', '#a06bbd'); 'candle stand' = @('Kerze', '#f2c200')
    'sarg' = @('Sarg', '#3a2a22'); 'chest' = @('Truhe', '#2f8f4e')
}
function Get-KindKey([string]$kind) { if ($kind -like '*crate') { 'crate' } else { $kind } }

$cell = $CellPixels
$wide = 0; $high = 0
foreach ($name in $Rooms) {
    $room = $new | Where-Object name -eq $name
    if (-not $room) { throw "Raum $name fehlt in $After" }
    $wide = [Math]::Max($wide, $room.rows[0].Length); $high = [Math]::Max($high, $room.rows.Count)
}
$gap = 24; $head = 66; $foot = 50; $top = 60; $legend = 56
$panelW = $wide * $cell; $blockW = 2 * $panelW + $gap; $blockH = $head + $high * $cell + $foot
$lines = [int][Math]::Ceiling($Rooms.Count / $Columns)
$width = $Columns * $blockW + ($Columns + 1) * 40
$height = $top + $lines * $blockH + $legend
$image = New-Object System.Drawing.Bitmap $width, $height
$g = [System.Drawing.Graphics]::FromImage($image)
$g.SmoothingMode = 'AntiAlias'; $g.TextRenderingHint = 'AntiAliasGridFit'
$g.Clear([System.Drawing.ColorTranslator]::FromHtml('#f4f1ea'))
$ink = New-Brush '#1d1a18'; $soft = New-Brush '#5c5550'
$wall = New-Brush '#4a4450'; $floor = New-Brush '#dcd6cb'; $door = New-Brush '#9fc5e8'
$grid = New-Object System.Drawing.Pen ([System.Drawing.ColorTranslator]::FromHtml('#cbc3b6')), 1
$edge = New-Object System.Drawing.Pen ([System.Drawing.ColorTranslator]::FromHtml('#1d1a18')), 1
$plate = New-Brush '#fffdf6'
$fTitle = New-Font 26 'Bold'; $fRoom = New-Font 20 'Bold'; $fText = New-Font 15; $fSide = New-Font 15 'Bold'; $fLabel = New-Font 13 'Bold'

function Show-Piece([string]$key, [bool]$round, [single]$x, [single]$y, [single]$w, [single]$h) {
    $brush = New-Brush $kinds[$key][1]
    if ($round) { $g.FillEllipse($brush, $x, $y, $w, $h); $g.DrawEllipse($edge, $x, $y, $w, $h) }
    else { $g.FillRectangle($brush, $x, $y, $w, $h); $g.DrawRectangle($edge, $x, $y, $w, $h) }
}
function Show-Plan($room, [single]$x0, [single]$y0) {
    for ($z = 0; $z -lt $room.rows.Count; $z++) {
        for ($x = 0; $x -lt $room.rows[$z].Length; $x++) {
            $sign = $room.rows[$z][$x]
            $brush = if ($sign -eq '#') { $wall } elseif ($sign -eq '+') { $door } else { $floor }
            $g.FillRectangle($brush, [single]($x0 + $x * $cell), [single]($y0 + $z * $cell), $cell, $cell)
            if ($sign -ne '#') { $g.DrawRectangle($grid, [single]($x0 + $x * $cell), [single]($y0 + $z * $cell), $cell, $cell) }
        }
    }
    foreach ($spot in $room.chests) { Show-Piece 'chest' $false ($x0 + ($spot[0] + 0.2) * $cell) ($y0 + ($spot[1] + 0.3) * $cell) (0.6 * $cell) (0.4 * $cell) }
    $m = $cell / 2.0
    foreach ($box in $room.boxes) {
        Show-Piece (Get-KindKey $box.kind) $box.round ($x0 + $box.at[0] * $m) ($y0 + $box.at[1] * $m) (($box.at[2] - $box.at[0]) * $m) (($box.at[3] - $box.at[1]) * $m)
    }
}

$g.DrawString($Title, $fTitle, $ink, 40, 14)
for ($i = 0; $i -lt $Rooms.Count; $i++) {
    $name = $Rooms[$i]
    $x0 = 40 + ($i % $Columns) * ($blockW + 40)
    $y0 = $top + [Math]::Floor($i / $Columns) * $blockH
    $text = if ($texts) { $texts.$name } else { $null }
    $g.DrawString($(if ($text) { $text.title } else { $name }), $fRoom, $ink, [single]$x0, [single]$y0)
    $a = $old | Where-Object name -eq $name; $b = $new | Where-Object name -eq $name
    $g.DrawString('vorher', $fSide, $soft, [single]$x0, [single]($y0 + 38))
    $g.DrawString('nachher', $fSide, $soft, [single]($x0 + $panelW + $gap), [single]($y0 + 38))
    Show-Plan $a $x0 ($y0 + $head)
    Show-Plan $b ($x0 + $panelW + $gap) ($y0 + $head)
    if ($text) {
        foreach ($label in $text.labels) {
            $size = $g.MeasureString($label.text, $fLabel)
            $lx = [single]($x0 + $panelW + $gap + $label.x * $cell); $ly = [single]($y0 + $head + $label.z * $cell)
            $g.FillRectangle($plate, $lx, $ly, $size.Width, $size.Height); $g.DrawRectangle($edge, $lx, $ly, $size.Width, $size.Height)
            $g.DrawString($label.text, $fLabel, $ink, $lx, $ly)
        }
        $area = New-Object System.Drawing.RectangleF ([single]$x0), ([single]($y0 + $head + $b.rows.Count * $cell + 4)), ([single]$blockW), 44
        $g.DrawString($text.note, $fText, $ink, $area)
    }
}
$x = 40; $y = $height - 40
foreach ($key in $kinds.Keys) {
    Show-Piece $key (@('barrel', 'urn', 'pumpkin', 'bucket', 'candle stand') -contains $key) $x $y 18 18
    $g.DrawString($kinds[$key][0], $fText, $ink, [single]($x + 22), [single]($y - 1))
    $x += 34 + [int]$g.MeasureString($kinds[$key][0], $fText).Width
}
$g.FillRectangle($door, $x, $y, 18, 18); $g.DrawString(('T' + [char]0xFC + 'r      1 Zelle = 2 x 2 m, Norden oben'), $fText, $ink, [single]($x + 22), [single]($y - 1))
$g.Dispose()
$target = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Out)
$image.Save($target, [System.Drawing.Imaging.ImageFormat]::Png)
"Geschrieben: $target ($width x $height)"
