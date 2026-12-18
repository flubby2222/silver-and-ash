using namespace System.Drawing
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$work = Join-Path $PSScriptRoot '_arbeit'
$sheet = [Bitmap]::new(3296,2130)
$graphics = [Graphics]::FromImage($sheet)
$graphics.Clear([Color]::FromArgb(24,22,28))
$graphics.TextRenderingHint = 'AntiAliasGridFit'
$cream = [SolidBrush]::new([Color]::FromArgb(242,232,206))
$grey = [SolidBrush]::new([Color]::FromArgb(183,177,188))
$gold = [SolidBrush]::new([Color]::FromArgb(228,174,94))
$hot = [SolidBrush]::new([Color]::FromArgb(255,118,92))
$blue = [SolidBrush]::new([Color]::FromArgb(135,191,195))
function Beschriften($value,$x,$y,$size,$ink) {
    $font = [Font]::new('Consolas',$size,[FontStyle]::Bold,[GraphicsUnit]::Pixel)
    $graphics.DrawString($value,$font,$ink,$x,$y)
    $font.Dispose()
}
function Zeichnen($view,$x,$y,$w,$h) {
    $im = [Image]::FromFile(("$work\k{0:00}_{1}.png" -f $i,$view))
    $graphics.DrawImage($im,[Rectangle]::new($x,$y,$w,$h),[int](($im.Width-$w)/2),[int](($im.Height-$h)/2),$w,$h,[GraphicsUnit]::Pixel)
    $im.Dispose()
}
Beschriften 'GORM    /    STURMANGRIFF' 30 16 62 $cream
Beschriften 'SILVER & ASH    /    PHASE 2    /    ASTRA    #1231' 1890 28 44 $gold
Beschriften '120 BPM     1 Schlag = 0,50 s     /     Spieler 1,60 m     /     Links 6 m     Rechts oben 12 m     Rechts unten Seitenansicht' 34 107 36 $grey
$items = Import-Csv "$PSScriptRoot\haltungen.csv" -Encoding UTF8
for ($i=0;$i -lt 16;$i++) {
    $row = $items[$i]
    $x = 36+812*($i%4)
    $y = 190+470*[math]::Floor($i/4)
    $ink = if ($i -lt 3) { $gold } elseif ($i -lt 8) { $blue } elseif ($i -lt 12) { $hot } else { $gold }
    $graphics.FillRectangle($ink,$x,$y,792,5)
    Beschriften $row.phase $x ($y+14) 25 $ink
    Beschriften $row.name $x ($y+49) 36 $cream
    $beat = ([int]$row.frame/10).ToString('0.0',[cultureinfo]'de-DE')
    $sec = ([int]$row.frame/20).ToString('0.00',[cultureinfo]'de-DE')
    Beschriften "$beat Schlaege    /    $sec s".Replace('ae',[string][char]228) $x ($y+99) 26 $grey
    Zeichnen '6' $x ($y+138) 464 304
    Zeichnen '12' ($x+472) ($y+14) 320 178
    Zeichnen 's' ($x+472) ($y+198) 320 244
}
Beschriften 'LAUF    3 m je Schlag    /    Kurve und Durchbruch sind Beispiele im Zyklus.    Beide Enden beginnen bei 2,50 s.' 36 2066 36 $cream
$sheet.Save("$PSScriptRoot\uebersicht.png",[Imaging.ImageFormat]::Png)
$graphics.Dispose()
$sheet.Dispose()
