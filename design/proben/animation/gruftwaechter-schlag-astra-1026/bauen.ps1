param([string]$Blender = 'D:\Program Files\Blender Foundation\Blender 5.3\blender.exe')
$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    & $Blender -b --factory-startup --python-exit-code 1 -P astra.py
    if ($LASTEXITCODE -ne 0) { throw 'Blender fehlgeschlagen' }
    & python -B ausgabe.py
    if ($LASTEXITCODE -ne 0) { throw 'Ausgabe fehlgeschlagen' }
} finally {
    Pop-Location
}