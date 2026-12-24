# Is there enough free space on drive C: (issue #1596)? Names the free space and our own largest causes in the temp
# folder of the user. Reads only, removes nothing. How to clean up: docs/platte-c.md.
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\platte-pruefen.ps1 [-WarnungGB 20] [-SperreGB 10]
#       [-Laufwerk C] [-TempPfad <folder>] [-Anzahl 5] [-ZeitbudgetSekunden 60] [-FreiGB <pretended value>]
#
# Exit 0 = enough, 1 = tight (below -WarnungGB), 2 = too little (below -SperreGB: the hook
# .claude/hooks/platte-check.ps1 stops heavy commands), 3 = the free space cannot be measured.
# -FreiGB pretends a free space, for the test and to see what a limit would say.
# Test: tools\platte-pruefen.tests.ps1
# Keep this file ASCII-only.
param(
    [double]$WarnungGB = -1,
    [double]$SperreGB = -1,
    [string]$Laufwerk = 'C',
    [string]$TempPfad = '',
    [ValidateRange(1, 1000)][int]$Anzahl = 5,
    [ValidateRange(0, 3600)][int]$ZeitbudgetSekunden = 60,
    [double]$FreiGB = -1
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'platte.lib.ps1')
if ($WarnungGB -lt 0) { $WarnungGB = $PlatteWarnungGB }
if ($SperreGB -lt 0) { $SperreGB = $PlatteSperreGB }

$free = if ($FreiGB -ge 0) { $FreiGB } else { Get-FreierPlatzGB $Laufwerk }
$level = 3
if ($null -eq $free) {
    "Platte ${Laufwerk}: freier Platz nicht messbar."
} else {
    $level = Get-PlatteStufe $free $WarnungGB $SperreGB
    $word = @('genug', 'knapp (Warnung)', 'zu wenig (Sperre)')[$level]
    'Platte {0}: {1:N1} GB frei (Warnung unter {2} GB, Sperre unter {3} GB): {4}' -f `
        $Laufwerk, $free, $WarnungGB, $SperreGB, $word
}

$name = '-TempPfad'
if (-not $TempPfad) { $TempPfad = Get-BenutzerTemp; $name = '%LOCALAPPDATA%\Temp' }
Format-Verursacher (Get-Verursacher $TempPfad ($ZeitbudgetSekunden * 1000)) $Anzahl $name
if ($level -ne 0) { 'Aufr' + [char]0xE4 + 'umen: docs/platte-c.md' }
exit $level
