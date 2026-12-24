# Counts, and with -Loeschen removes, what 'dotnet build' and 'dotnet test' leave in the temp folder: the empty
# folders, two per run (issue #1442), and the logs Microsoft.NET.Workload_*.log, one per run (issue #1563).
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\leere-temp-ordner.ps1 [-Loeschen] [-AlterStunden 24]
#       [-TempPfad <folder>]
#
# Only direct subfolders of -TempPfad (default: the temp folder of the user; in a process whose TEMP was redirected
# to <worktree>\tmp\t it is still %LOCALAPPDATA%\Temp) that are
#   - named like a random file name of .NET: 8 characters, a dot, 3 characters, all a-z or 0-9 (ab12cd34.x5z),
#   - really empty, no link,
#   - and neither created nor changed in the last -AlterStunden hours.
# Every other folder stays. Of the files only those go that are named exactly like such a log
# (Microsoft.NET.Workload_<pid>_<date>_<time>_<ms>.log), are no link, and were neither created nor changed in the
# last -AlterStunden hours, at least 24. Without -Loeschen nothing is removed. The removal is not recursive, so a folder that got
# content in the meantime stays. The output has numbers only, no paths: the QC round puts it into a public protocol.
# Only a -TempPfad that the caller gave is repeated, in the suggested command.
# Exit 0 = done, 1 = bad -TempPfad or -AlterStunden.
# Test: tools\pruefordner-aufraeumen.tests.ps1
# Keep this file ASCII-only.
param(
    [switch]$Loeschen,
    [ValidateRange(1, 100000)][int]$AlterStunden = 24,
    [string]$TempPfad = ''
)
$ErrorActionPreference = 'Stop'
$ae = [string][char]0xE4; $oe = [string][char]0xF6
. (Join-Path $PSScriptRoot 'ordner-loeschen.lib.ps1')
. (Join-Path $PSScriptRoot 'platte.lib.ps1')

if (-not $TempPfad) { $TempPfad = Get-BenutzerTemp }
if (-not [IO.Directory]::Exists($TempPfad)) { 'Abbruch: -TempPfad ist kein vorhandener Ordner.'; exit 1 }
$base = Get-NormalPath (Resolve-Path -LiteralPath $TempPfad).ProviderPath
if ($base.StartsWith('\\') -or $base -eq [IO.Path]::GetPathRoot($base + '\').TrimEnd('\') -or
    ((New-Object IO.DirectoryInfo $base).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
    "Abbruch: -TempPfad ist ein Netzwerkpfad, ein Laufwerks-Stamm oder eine Verkn$([char]0xFC)pfung."
    exit 1
}

$limit = (Get-Date).AddHours(-$AlterStunden)
$found = 0; $removed = 0; $kept = 0
foreach ($folder in (New-Object IO.DirectoryInfo $base).GetDirectories()) {
    if ($folder.Name -cnotmatch '^[a-z0-9]{8}\.[a-z0-9]{3}$') { continue }
    if ($folder.Attributes -band [IO.FileAttributes]::ReparsePoint) { continue }
    if ($folder.LastWriteTime -gt $limit -or $folder.CreationTime -gt $limit) { continue }
    try { if (@($folder.GetFileSystemInfos()).Count -ne 0) { continue } } catch { continue }
    $found++
    if (-not $Loeschen) { continue }
    try { [IO.Directory]::Delete($folder.FullName, $false); $removed++ } catch { $kept++ }
}

$logHours = [Math]::Max($AlterStunden, 24)
$logLimit = (Get-Date).AddHours(-$logHours)
$logs = 0; $logsRemoved = 0; $logsKept = 0
foreach ($file in (New-Object IO.DirectoryInfo $base).GetFiles('Microsoft.NET.Workload_*.log')) {
    if ($file.Name -cnotmatch '^Microsoft\.NET\.Workload_\d+_\d{8}_\d{6}_\d+\.log$') { continue }
    if ($file.Attributes -band [IO.FileAttributes]::ReparsePoint) { continue }
    if ($file.LastWriteTime -gt $logLimit -or $file.CreationTime -gt $logLimit) { continue }
    $logs++
    if (-not $Loeschen) { continue }
    try { [IO.File]::Delete($file.FullName); $logsRemoved++ } catch { $logsKept++ }
}

"Leere Ordner von dotnet, $($AlterStunden) h und ${ae}lter: $found"
"Protokolle Microsoft.NET.Workload_*.log, $($logHours) h und ${ae}lter: $logs"
if ($Loeschen) {
    "gel${oe}scht: $removed, nicht l${oe}schbar: $kept"
    "Protokolle gel${oe}scht: $logsRemoved, nicht l${oe}schbar: $logsKept"
}
elseif ($found + $logs -gt 0) {
    $command = 'powershell -NoProfile -ExecutionPolicy Bypass -File tools/leere-temp-ordner.ps1 -Loeschen'
    if ($PSBoundParameters.ContainsKey('TempPfad')) { $command += " -TempPfad `"$base`"" }
    if ($PSBoundParameters.ContainsKey('AlterStunden')) { $command += " -AlterStunden $AlterStunden" }
    "Nichts gel${oe}scht. Entfernen: $command"
}
exit 0
