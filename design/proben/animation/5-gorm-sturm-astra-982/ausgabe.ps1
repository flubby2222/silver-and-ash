$ErrorActionPreference = 'Stop'
$work = Join-Path $PSScriptRoot '_arbeit'
& "$PSScriptRoot\blatt.ps1"
for ($i=0; $i -lt 40; $i++) {
    Copy-Item -LiteralPath ("$work\t{0:000}.png" -f $i) -Destination ("$work\l{0:000}.png" -f $i)
}
foreach ($name in 'treffer','leer') {
    $letter = $name.Substring(0,1)
    $length = if ($name -eq 'leer') {90} else {80}
    & ffmpeg.exe -nostdin -loglevel error -y -framerate 20 -i "$work\$letter%03d.png" -filter_complex 'split[a][b];[a]palettegen=stats_mode=full[p];[b][p]paletteuse=dither=none' -frames:v $length -loop 0 -an "$PSScriptRoot\sturm-$name.gif"
    if ($LASTEXITCODE) { throw "ffmpeg $name" }
}
