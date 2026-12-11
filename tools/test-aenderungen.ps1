# Lists every changed or removed check (Assert, expected value, tolerance, InlineData) in EXISTING tests
# of a branch (net for the Bash/PowerShell detour past the edit hook; issue #1143). New tests and added
# checks are not listed. Used by reviewer and tester.
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\test-aenderungen.ps1 -Base origin/main [-Head <branch>]
# Compares the merge base of -Base and -Head with -Head (like the three-dot diff of a pull request).
# Output: file, test, before, after. Exit code 0 always; nothing printed (except one line) means no change.
# Keep this file ASCII-only: Windows PowerShell 5.1 reads scripts without BOM as ANSI.
param(
    [string]$Base = 'origin/main',
    [string]$Head = 'HEAD',
    [string]$Repo = ''
)

$ErrorActionPreference = 'Stop'
if (-not $Repo) { $Repo = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path) }
. (Join-Path $Repo '.claude/hooks/test-waechter.lib.ps1')

function Git-Text([string[]]$gitArgs) { return ((& git -C $Repo @gitArgs 2>$null) -join "`n") }

# Splits a test file into [Fact]/[Theory] segments: name -> text.
function Get-TestSegments([string]$text) {
    $segments = @{}
    $starts = [regex]::Matches($text, '\[(Fact|Theory)\b')
    for ($i = 0; $i -lt $starts.Count; $i++) {
        $end = if ($i + 1 -lt $starts.Count) { $starts[$i + 1].Index } else { $text.Length }
        $body = $text.Substring($starts[$i].Index, $end - $starts[$i].Index)
        $m = [regex]::Match($body, '\b(?:void|Task)\s+(\w+)\s*\(')
        if ($m.Success) { $segments[$m.Groups[1].Value] = $body }
    }
    return $segments
}

$mergeBase = (Git-Text @('merge-base', $Base, $Head)).Trim()
if (-not $mergeBase) { Write-Error "no merge base for $Base and $Head"; exit 1 }
$files = @((Git-Text @('diff', '--name-only', '--diff-filter=M', $mergeBase, $Head)) -split "`n" | Where-Object { $_ -match '(?i)(^|/)tests/.+\.cs$' })

$reported = 0
foreach ($file in $files) {
    $before = Git-Text @('show', "${mergeBase}:$file")
    $after = Git-Text @('show', "${Head}:$file")
    $verdict = Test-WeakenedChecks $before $after
    if (-not $verdict.Suspicious) { continue }
    $segBefore = Get-TestSegments $before
    $segAfter = Get-TestSegments $after
    foreach ($name in ($segBefore.Keys | Sort-Object)) {
        $cb = @(Get-CheckStatements $segBefore[$name])
        $ca = if ($segAfter.ContainsKey($name)) { @(Get-CheckStatements $segAfter[$name]) } else { @() }
        $gone = @($cb | Where-Object { $ca -notcontains $_ })
        if ($gone.Count -eq 0) { continue }
        $new = @($ca | Where-Object { $cb -notcontains $_ })
        $reported++
        Write-Output "Datei: $file"
        Write-Output "Test:  $name"
        foreach ($g in $gone) { Write-Output "  vorher:  $g" }
        if ($new.Count -eq 0) { Write-Output '  nachher: (entfernt)' }
        foreach ($n in $new) { Write-Output "  nachher: $n" }
    }
}
if ($reported -eq 0) { Write-Output "Keine geaenderte oder entfernte Pruefung in bestehenden Tests ($Base...$Head)." }
exit 0
