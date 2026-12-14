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

# Splits a test file into [Fact]/[Theory] segments: name -> text. Text before the first test (helper
# methods, constants) is its own segment, so a check removed there is seen too.
function Get-TestSegments([string]$text) {
    $segments = @{}
    $starts = [regex]::Matches($text, '\[(Fact|Theory)\b')
    if ($starts.Count -gt 0 -and $starts[0].Index -gt 0) { $segments['(vor dem ersten Test)'] = $text.Substring(0, $starts[0].Index) }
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
# Modified (M), renamed (R, old path = before) and deleted (D, nothing after) files count.
$entries = @()
foreach ($line in ((Git-Text @('diff', '--name-status', '--diff-filter=MRD', $mergeBase, $Head)) -split "`n")) {
    if (-not $line.Trim()) { continue }
    $parts = $line -split "`t"
    $status = $parts[0].Substring(0, 1)
    $oldPath = $parts[1]
    $newPath = if ($status -eq 'R') { $parts[2] } else { $parts[1] }
    if ($oldPath -notmatch '(?i)(^|/)tests/.+\.cs$' -and $newPath -notmatch '(?i)(^|/)tests/.+\.cs$') { continue }
    $entries += @{ Status = $status; Old = $oldPath; New = $newPath }
}

$reported = 0
$suspiciousFiles = 0
foreach ($e in $entries) {
    $before = Git-Text @('show', "${mergeBase}:$($e.Old)")
    $after = if ($e.Status -eq 'D') { '' } else { Git-Text @('show', "${Head}:$($e.New)") }
    $label = if ($e.Status -eq 'D') { "$($e.Old) (geloescht)" } elseif ($e.Status -eq 'R') { "$($e.New) (umbenannt aus $($e.Old))" } else { $e.New }
    # Whole-file comparison with multisets (like the hook): a check present twice and removed once counts.
    $fileDiff = Compare-CheckLists @(Get-CheckStatements $before) @(Get-CheckStatements $after)
    if ($fileDiff.Removed.Count -eq 0) { continue }
    $suspiciousFiles++
    $left = New-Object System.Collections.Generic.List[string]
    foreach ($r in $fileDiff.Removed) { $left.Add($r) }
    $segBefore = Get-TestSegments $before
    $segAfter = Get-TestSegments $after
    foreach ($name in ($segBefore.Keys | Sort-Object)) {
        $cb = @(Get-CheckStatements $segBefore[$name])
        $ca = if ($segAfter.ContainsKey($name)) { @(Get-CheckStatements $segAfter[$name]) } else { @() }
        $seg = Compare-CheckLists $cb $ca
        if ($seg.Removed.Count -eq 0) { continue }
        $reported++
        Write-Output "Datei: $label"
        Write-Output "Test:  $name"
        foreach ($g in $seg.Removed) { Write-Output "  vorher:  $g"; [void]$left.Remove($g) }
        if ($seg.Added.Count -eq 0) { Write-Output '  nachher: (entfernt)' }
        foreach ($n in $seg.Added) { Write-Output "  nachher: $n" }
    }
    # Fallback: removed checks that no segment accounts for (moved between tests, duplicate names, deleted file).
    if ($left.Count -gt 0) {
        $reported++
        Write-Output "Datei: $label"
        Write-Output 'Test:  (keinem Test eindeutig zuzuordnen)'
        foreach ($g in $left) { Write-Output "  vorher:  $g" }
        foreach ($n in $fileDiff.Added) { Write-Output "  nachher (neu in der Datei): $n" }
    }
}
if ($reported -eq 0 -and $suspiciousFiles -eq 0) { Write-Output "Keine geaenderte oder entfernte Pruefung in bestehenden Tests ($Base...$Head)." }
exit 0
