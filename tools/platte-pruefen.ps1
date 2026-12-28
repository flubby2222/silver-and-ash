# Is there enough free space on drive C: (issue #1596) and on the drive of the project (issue #1703)? Names the free
# space and our own largest causes in the temp folder of the user. Reads only, removes nothing.
# How to clean up: docs/platte-c.md; finished working copies on the drive of the project: tools/arbeitskopien.py.
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\platte-pruefen.ps1 [-WarnungGB 20] [-SperreGB 10]
#       [-Laufwerk C] [-TempPfad <folder>] [-Anzahl 5] [-ZeitbudgetSekunden 60] [-FreiGB <pretended value>]
#       [-Sitzungen] [-ProjektLaufwerk <letter>] [-ProjektFreiGB <pretended value>]
#
# The drive of the project is looked at too, unless it is the drive checked anyway. It only warns (below 50 GB:
# exit 1), it never locks. A call with -Laufwerk or -FreiGB looks at that one drive only, unless -ProjektLaufwerk or
# -ProjektFreiGB is given as well.
# -Sitzungen lists, instead of the causes, the folders of the sessions (<Temp>\claude\<project>\<session>) with size
# and the newest write time in them, largest first, -Anzahl of them (15 if not given). It only looks.
# Exit 0 = enough, 1 = tight (below -WarnungGB), 2 = too little (below -SperreGB: the hook
# .claude/hooks/platte-check.ps1 stops heavy commands), 3 = the free space cannot be measured.
# -FreiGB and -ProjektFreiGB pretend a free space, for the test and to see what a limit would say.
# Test: tools\platte-pruefen.tests.ps1
# Keep this file ASCII-only.
param(
    [double]$WarnungGB = -1,
    [double]$SperreGB = -1,
    [string]$Laufwerk = 'C',
    [string]$TempPfad = '',
    [ValidateRange(1, 1000)][int]$Anzahl = 5,
    [ValidateRange(0, 3600)][int]$ZeitbudgetSekunden = 60,
    [double]$FreiGB = -1,
    [switch]$Sitzungen,
    [string]$ProjektLaufwerk = '',
    [double]$ProjektFreiGB = -1
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'platte.lib.ps1')
if ($WarnungGB -lt 0) { $WarnungGB = $PlatteWarnungGB }
if ($SperreGB -lt 0) { $SperreGB = $PlatteSperreGB }

$free = if ($FreiGB -ge 0) { $FreiGB } else { Get-FreierPlatzGB $Laufwerk }
$level = 3
$projectOnly = $false   # only the drive of the project is tight
if ($null -eq $free) {
    "Platte ${Laufwerk}: freier Platz nicht messbar."
} else {
    $level = Get-PlatteStufe $free $WarnungGB $SperreGB
    $word = @('genug', 'knapp (Warnung)', 'zu wenig (Sperre)')[$level]
    'Platte {0}: {1:N1} GB frei (Warnung unter {2} GB, Sperre unter {3} GB): {4}' -f `
        $Laufwerk, $free, $WarnungGB, $SperreGB, $word
}

$oneDriveOnly = $PSBoundParameters.ContainsKey('Laufwerk') -or $FreiGB -ge 0
if (-not $oneDriveOnly -or $ProjektLaufwerk -or $ProjektFreiGB -ge 0) {
    $project = Get-ProjektPlatte $Laufwerk $ProjektLaufwerk $ProjektFreiGB
    if ($project) {
        $project.Text
        if ($project.Knapp -and $level -eq 0) { $projectOnly = $true }
    }
}

# Size and newest write time of each session folder; links are not followed.
function Get-Sitzungsordner([string]$basis, [int]$zeitbudgetMs) {
    $watch = [Diagnostics.Stopwatch]::StartNew()
    foreach ($project in (New-Object IO.DirectoryInfo $basis).GetDirectories()) {
        if ($project.Attributes -band [IO.FileAttributes]::ReparsePoint) { continue }
        foreach ($session in $project.GetDirectories()) {
            if ($session.Attributes -band [IO.FileAttributes]::ReparsePoint) { continue }
            $bytes = [long]0; $last = $session.LastWriteTime; $complete = $true
            $stack = New-Object Collections.Generic.Stack[IO.DirectoryInfo]
            $stack.Push($session)
            while ($stack.Count -gt 0) {
                if ($watch.ElapsedMilliseconds -ge $zeitbudgetMs) { $complete = $false; break }
                try {
                    foreach ($item in $stack.Pop().EnumerateFileSystemInfos()) {
                        if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) { continue }
                        if ($item.LastWriteTime -gt $last) { $last = $item.LastWriteTime }
                        if ($item -is [IO.DirectoryInfo]) { $stack.Push($item) } else { $bytes += $item.Length }
                    }
                } catch { }
            }
            [pscustomobject]@{ Pfad = "claude\$($project.Name)\$($session.Name)"; Bytes = $bytes; Zuletzt = $last
                Vollstaendig = $complete }
        }
    }
}

$name = '-TempPfad'
if (-not $TempPfad) { $TempPfad = Get-BenutzerTemp; $name = '%LOCALAPPDATA%\Temp' }
if ($Sitzungen) {
    if (-not $PSBoundParameters.ContainsKey('Anzahl')) { $Anzahl = 15 }
    $basis = Join-Path $TempPfad 'claude'
    if (-not (Test-Path -LiteralPath $basis)) { "Keine Sitzungsordner in $name\claude." }
    else {
        "Sitzungsordner in $name\claude (nur angesehen, nichts gel$([char]0xF6)scht):"
        foreach ($row in (Get-Sitzungsordner $basis ($ZeitbudgetSekunden * 1000) | Sort-Object Bytes -Descending |
                Select-Object -First $Anzahl)) {
            $bound = if ($row.Vollstaendig) { '  ' } else { '>=' }
            '  {0} {1,9:N0} MB  zuletzt {2:yyyy-MM-dd HH:mm}  {3}' -f $bound, ($row.Bytes / 1MB), $row.Zuletzt, $row.Pfad
        }
        "Alte Ordner wegr$([char]0xE4)umen entscheidet der Mensch: docs/platte-c.md, Scratchpads."
    }
} else {
    Format-Verursacher (Get-Verursacher $TempPfad ($ZeitbudgetSekunden * 1000)) $Anzahl $name
}
if ($level -ne 0) { 'Aufr' + [char]0xE4 + 'umen: docs/platte-c.md' }
if ($projectOnly) { exit 1 }
exit $level
