# Lists every changed or removed check (Assert, expected value, tolerance, InlineData) in EXISTING tests
# of a branch (net for the Bash/PowerShell detour past the edit hook; issue #1143). New tests and added
# checks are not listed. Used by reviewer and tester.
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\test-aenderungen.ps1 -Base origin/main [-Head <branch>]
# Compares the merge base of -Base and -Head with -Head (like the three-dot diff of a pull request).
# Output: file, test, before, after. Exit code 0 always; nothing printed (except one line) means no change.
# A check in a helper method is listed under the helper method, not under the test before it, and a literal
# declaration (var i = 0;) is not listed as a change if it still stands unchanged in its method and no check
# that uses its name has gone there (issue #1769).
# Every method is compared for itself: a check that leaves a method is listed although the same text is new in
# another one; "jetzt in:" names that one. Same text only - read the other test before calling it a move
# (issue #1787). A method that was only renamed is not listed.
# Keep this file ASCII-only: Windows PowerShell 5.1 reads scripts without BOM as ANSI.
param(
    [string]$Base = 'origin/main',
    [string]$Head = 'HEAD',
    [string]$Repo = ''
)

$ErrorActionPreference = 'Stop'
if (-not $Repo) { $Repo = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path) }
. (Join-Path $Repo '.claude/hooks/test-waechter.lib.ps1')
. (Join-Path $PSScriptRoot 'test-aenderungen.lib.ps1')

function Git-Text([string[]]$gitArgs) { return ((& git -C $Repo @gitArgs 2>$null) -join "`n") }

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
foreach ($e in $entries) {
    $before = Git-Text @('show', "${mergeBase}:$($e.Old)")
    $after = if ($e.Status -eq 'D') { '' } else { Git-Text @('show', "${Head}:$($e.New)") }
    $label = if ($e.Status -eq 'D') { "$($e.Old) (geloescht)" } elseif ($e.Status -eq 'R') { "$($e.New) (umbenannt aus $($e.Old))" } else { $e.New }
    foreach ($line in @(Get-FileReport $before $after $label)) { Write-Output $line; $reported++ }
}
if ($reported -eq 0) { Write-Output "Keine geaenderte oder entfernte Pruefung in bestehenden Tests ($Base...$Head)." }
exit 0
