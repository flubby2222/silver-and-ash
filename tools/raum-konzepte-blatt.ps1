<#
.SYNOPSIS
Zeichnet alle Raumvorlagen mit Layout-Art, Konzept und Deckenhöhe auf ein Blatt (Issue #1011).
.DESCRIPTION
Grundriss, Layout-Art und Konzeptname kommen aus den Vorlagen (assets/rooms/<raumart>/<name>.txt), die deutschen Texte
aus einer JSON-Datei (UTF-8):
{ "title": "...", "lines": ["..."], "blocks": [ { "head": "...", "rooms": [ { "file": "combat/niches.txt", "title": "...",
  "concept": "...", "text": "...", "now": "6 m", "proposal": "6 m" } ] } ] }
Mit -Points kommen die Punkte für Gegner (G, B) und Beute (C) mit ihren Namen dazu und die ruhige Eingangszone
(6 x 4 m) hinter jedem Türplatz (Issue #1012); dann müssen nicht alle Vorlagen in der JSON-Datei stehen.
Ein Raum ohne "file" kann seine Zeilen als "rows" mitbringen (der fest eingebaute Vorraum). Nord ist oben, eine Zelle ist
2 x 2 m. Fehlt eine Vorlage in der JSON-Datei, bricht das Skript ab.
.EXAMPLE
tools/raum-konzepte-blatt.ps1 -Texts docs/design/levelbaukasten/raum-konzepte.json -Out docs/design/levelbaukasten/raum-konzepte.png
.EXAMPLE
tools/raum-konzepte-blatt.ps1 -Points -CellPixels 40 -Texts docs/design/levelbaukasten/raum-punkte.json -Out docs/design/levelbaukasten/raum-punkte.png
#>
param(
    [string]$Rooms = 'assets/rooms',
    [Parameter(Mandatory)][string]$Texts,
    [Parameter(Mandatory)][string]$Out,
    [int]$CellPixels = 26,
    [switch]$Points
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$plan = Get-Content -LiteralPath $Texts -Raw -Encoding UTF8 | ConvertFrom-Json

$base = (Resolve-Path -LiteralPath $Rooms).Path
$named = @($plan.blocks | ForEach-Object { $_.rooms } | Where-Object { $_.file } | ForEach-Object { $_.file })
foreach ($file in Get-ChildItem -LiteralPath $base -Recurse -Filter *.txt) {
    $name = $file.Directory.Name + '/' + $file.Name
    if (-not $Points -and $named -notcontains $name) { throw "Zu $name fehlt ein Text in $Texts" }
}

$u = [char]0xFC
$layouts = @{ 'none' = 'keine'; 'symmetric' = 'Symmetrisch'; 'concentric' = 'Konzentrisch'; 'nodes' = 'Knoten'; 'field' = 'Feld' }
# Zeichen der Vorlage: Name und Farbe in der Legende.
$props = [ordered]@{
    'b' = @('Fass', '#8a4f1d'); 'c' = @('Holzkisten', '#c98f45'); 't' = @('Tisch', '#5b3a6e'); 's' = @('Stuhl', '#a06bbd'); 'k' = @("Kerzenst$([char]0xE4)nder", '#f2c200')
    'u' = @('Urne', '#3f7f8c'); 'p' = @("K${u}rbis", '#e8650a'); 'e' = @('Eimer', '#5f6b78')
}
# Punkte für Gegner und Beute, nur mit -Points.
$pointColours = New-Object System.Collections.Hashtable ([StringComparer]::Ordinal)
$pointColours['G'] = '#b3261e'; $pointColours['B'] = '#5b3fa0'; $pointColours['C'] = '#2f8f4e'
$zoneHex = '#a9c9e6'
function New-Brush([string]$hex) { New-Object System.Drawing.SolidBrush ([System.Drawing.ColorTranslator]::FromHtml($hex)) }
function New-Font([single]$size, [string]$style = 'Regular') { New-Object System.Drawing.Font 'Segoe UI', $size, ([System.Drawing.FontStyle]$style), ([System.Drawing.GraphicsUnit]::Pixel) }

function Read-Room($entry) {
    $settings = @{}
    $rows = @($entry.rows)
    if ($entry.file) {
        $rows = @()
        foreach ($line in [IO.File]::ReadAllLines((Join-Path $base $entry.file))) {
            if ($line -match '^\s*([a-z]+)\s*:\s*(.*?)\s*$') { $settings[$Matches[1]] = $Matches[2] } elseif ($line.Trim()) { $rows += $line }
        }
        if (-not $layouts.ContainsKey([string]$settings['layout'])) { throw "$($entry.file) nennt keine bekannte Layout-Art" }
    }
    [pscustomobject]@{ Entry = $entry; Settings = $settings; Rows = $rows; Wide = ($rows | Measure-Object Length -Maximum).Maximum; High = $rows.Count }
}

$cell = $CellPixels; $gap = 44; $margin = 48; $textHigh = 236; $least = 300
$blocks = @(foreach ($block in $plan.blocks) {
    $list = @($block.rooms | ForEach-Object { Read-Room $_ })
    [pscustomobject]@{ Head = $block.head; Rooms = $list; High = ($list | Measure-Object High -Maximum).Maximum }
})
function Get-PanelWidth($room) { [Math]::Max($least, $room.Wide * $cell) }
$width = ($blocks | ForEach-Object { ($_.Rooms | ForEach-Object { (Get-PanelWidth $_) + $gap } | Measure-Object -Sum).Sum } | Measure-Object -Maximum).Maximum - $gap + 2 * $margin
$top = 96 + 30 * $plan.lines.Count + 44
$height = $top + ($blocks | ForEach-Object { 52 + $_.High * $cell + $textHigh } | Measure-Object -Sum).Sum
$image = New-Object System.Drawing.Bitmap ([int]$width), ([int]$height)
$g = [System.Drawing.Graphics]::FromImage($image)
$g.SmoothingMode = 'AntiAlias'; $g.TextRenderingHint = 'AntiAliasGridFit'
$g.Clear([System.Drawing.ColorTranslator]::FromHtml('#f4f1ea'))
$ink = New-Brush '#1d1a18'; $soft = New-Brush '#5c5550'; $wall = New-Brush '#4a4450'; $floor = New-Brush '#dcd6cb'; $door = New-Brush '#4f94d4'; $strong = New-Brush '#8c2f1b'
$grid = New-Object System.Drawing.Pen ([System.Drawing.ColorTranslator]::FromHtml('#cbc3b6')), 1
$fTitle = New-Font 34 'Bold'; $fLine = New-Font 20; $fHead = New-Font 25 'Bold'; $fRoom = New-Font 21 'Bold'; $fText = New-Font 17; $fBold = New-Font 17 'Bold'; $fSmall = New-Font 15; $fPoint = New-Font ([single]($cell * 0.4)) 'Bold'

$g.DrawString($plan.title, $fTitle, $ink, $margin, 24)
$y = 78
foreach ($line in $plan.lines) { $g.DrawString($line, $fLine, $soft, $margin, $y); $y += 30 }
$x = $margin; $y += 8
$keys = @(@('Wand', $wall), @("m$([char]0xF6)gliche T${u}r", $door)) + @($props.Values | ForEach-Object { , @($_[0], (New-Brush $_[1])) }) + @(, @("Platz f${u}r eine Schatzkiste (in Kampfr$([char]0xE4)umen leer)", (New-Brush '#2f8f4e')))
if ($Points) {
    $keys = @(@('Wand', $wall), @("m$([char]0xF6)gliche T${u}r", $door), @('Eingangszone', (New-Brush $zoneHex)), @('G: Gegner am Boden', (New-Brush $pointColours['G'])),
        @('B: Fledermaus', (New-Brush $pointColours['B'])), @('C: Beute', (New-Brush $pointColours['C'])), @('Platz eines Props', (New-Brush '#b3a99c')))
}
foreach ($key in $keys) {
    $g.FillRectangle($key[1], $x, $y + 2, 18, 18); $g.DrawString($key[0], $fSmall, $ink, $x + 23, $y)
    $x += 23 + [int]$g.MeasureString($key[0], $fSmall).Width + 16
}

# Die Zellen der Eingangszone hinter jedem Türplatz, wie EntranceZone in SilverAndAsh.Core: 3 breit, 2 tief.
function Get-Zone($room) {
    for ($z = 0; $z -lt $room.High; $z++) {
        for ($i = 0; $i -lt $room.Rows[$z].Length; $i++) {
            if ($room.Rows[$z][$i] -ne '+') { continue }
            $inX = 0; $inZ = 0
            if ($z -eq 0) { $inZ = 1 } elseif ($z -eq $room.High - 1) { $inZ = -1 } elseif ($i -eq 0) { $inX = 1 } else { $inX = -1 }
            foreach ($deep in 1, 2) { foreach ($side in -1, 0, 1) { "$($i + $inX * $deep + $inZ * $side),$($z + $inZ * $deep + $inX * $side)" } }
        }
    }
}

function Draw-Point([string]$name, [int]$px, [int]$pz) {
    $g.FillEllipse((New-Brush $pointColours[$name.Substring(0, 1)]), $px + 1, $pz + 1, $cell - 2, $cell - 2)
    $size = $g.MeasureString($name, $fPoint)
    $g.DrawString($name, $fPoint, [System.Drawing.Brushes]::White, $px + ($cell - $size.Width) / 2 + 1, $pz + ($cell - $size.Height) / 2)
}

function Draw-Plan($room, [int]$left, [int]$topEdge) {
    $marks = @()
    $zone = if ($Points) { @(Get-Zone $room) } else { @() }
    $count = New-Object System.Collections.Hashtable ([StringComparer]::Ordinal)
    for ($z = 0; $z -lt $room.High; $z++) {
        for ($i = 0; $i -lt $room.Rows[$z].Length; $i++) {
            $sign = [string]$room.Rows[$z][$i]
            if ($sign -eq ' ') { continue }
            $px = $left + $i * $cell; $pz = $topEdge + $z * $cell
            if ($sign -eq '#') { $g.FillRectangle($wall, $px, $pz, $cell, $cell); continue }
            if ($sign -eq '+') { $g.FillRectangle($door, $px, $pz, $cell, $cell); continue }
            $isProp = @($props.Keys) -ccontains $sign   # B ist ein Punkt, b ein Fass
            $ground = if ($zone -contains "$i,$z") { New-Brush $zoneHex } else { $floor }
            $g.FillRectangle($ground, $px, $pz, $cell, $cell); $g.DrawRectangle($grid, $px, $pz, $cell, $cell)
            if ($Points -and $pointColours.ContainsKey($sign)) { $count[$sign] = 1 + [int]$count[$sign]; Draw-Point "$sign$($count[$sign])" $px $pz; continue }
            if ($Points -and $isProp) { $g.FillEllipse((New-Brush '#b3a99c'), $px + 8, $pz + 8, $cell - 16, $cell - 16); continue }
            if ($sign -ceq 'C') { $g.FillRectangle((New-Brush '#2f8f4e'), $px + 6, $pz + 8, $cell - 12, $cell - 16) }
            elseif ($sign -cin @('P', 'T')) { $marks += , @($(if ($sign -ceq 'P') { 'Start' } else { 'Boss' }), ($px + $cell / 2), ($pz + $cell / 2)) }
            elseif ($isProp) { $g.FillEllipse((New-Brush $props[$sign][1]), $px + 5, $pz + 5, $cell - 10, $cell - 10) }
        }
    }
    # Zuletzt, sonst verdecken die Felder daneben die Schrift.
    foreach ($mark in $marks) {
        $size = $g.MeasureString($mark[0], $fBold)
        $g.DrawString($mark[0], $fBold, $strong, $mark[1] - $size.Width / 2, $mark[2] - $size.Height / 2)
    }
}

$y = $top
foreach ($block in $blocks) {
    $g.DrawString($block.Head, $fHead, $strong, $margin, $y)
    $x = $margin; $y += 46
    foreach ($room in $block.Rooms) {
        $panel = Get-PanelWidth $room
        Draw-Plan $room $x $y
        $entry = $room.Entry; $t = $y + $room.High * $cell + 8
        $size = ('{0} x {1} m' -f (($room.Wide - 2) * 2), (($room.High - 2) * 2)).Replace(' x ', " $([char]0xD7) ")
        $g.DrawString($entry.title, $fRoom, $ink, $x - 3, $t); $t += 30
        $label = if ($entry.file) { "$($entry.file -replace '\.txt$', ''), innen $size" } else { "fest eingebaut, innen $size" }
        $g.DrawString($label, $fSmall, $soft, $x - 2, $t); $t += 25
        $layout = if ($entry.file) { $layouts[$room.Settings['layout']] } else { 'keine' }
        $g.DrawString("Layout-Art: $layout", $fBold, $ink, $x - 2, $t); $t += 25
        $concept = if ($room.Settings['concept'] -and $room.Settings['concept'] -ne 'none') { "Konzept: $($entry.concept)" } else { 'Konzept: keines' }
        $g.DrawString($concept, $fBold, $strong, $x - 2, $t); $t += 25
        $high = if ($entry.now -eq $entry.proposal) { "Decke: $($entry.now), soll so bleiben" } else { "Decke: heute $($entry.now), Vorschlag $($entry.proposal)" }
        $g.DrawString($high, $fSmall, $soft, $x - 2, $t); $t += 25
        if ($entry.text) { $g.DrawString($entry.text, $fText, $ink, (New-Object System.Drawing.RectangleF ($x - 2), $t, $panel, 96)) }
        $x += $panel + $gap
    }
    $y += $block.High * $cell + $textHigh + 6
}
$g.Dispose()
$target = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Out)
$image.Save($target, [System.Drawing.Imaging.ImageFormat]::Png)
"$target ($width x $height)"
