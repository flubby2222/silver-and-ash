# Lists the slowest test classes and tests of a test run from its .trx file (issue #1620), for the QC rounds.
#   dotnet test SilverAndAsh.slnx -c Release --logger "trx;LogFileName=lauf.trx" --results-directory <folder>
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\test-zeiten.ps1 -Trx <folder>\lauf.trx [-Tests 20] [-Klassen 20]
# Thin wrapper: tools/testlauf-dauer.py does the reading (it also shows when the long tests started and ended
# and how many tests ran side by side).
# Keep this file ASCII-only: Windows PowerShell 5.1 reads scripts without BOM as ANSI.
param(
    [Parameter(Mandatory = $true)][string]$Trx,
    [int]$Tests = 20,
    [int]$Klassen = 20
)

$ErrorActionPreference = 'Stop'
if (-not (Test-Path -LiteralPath $Trx)) { Write-Error "No such file: $Trx" }
& python (Join-Path $PSScriptRoot 'testlauf-dauer.py') $Trx --tests $Tests --klassen $Klassen
exit $LASTEXITCODE
