# Tests for pr-ueberschneidung.lib.ps1 with fixed input; no network, no git.
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/pr-ueberschneidung.tests.ps1
#
# Exit code 0 = all passed, 1 = at least one failed. Keep this file ASCII-only.

. (Join-Path $PSScriptRoot 'pr-ueberschneidung.lib.ps1')

$script:failed = 0
function Check([string]$name, [bool]$condition) {
    if ($condition) { "ok    $name" } else { "FAIL  $name"; $script:failed++ }
}
function Pr([int]$n, [string[]]$files) { [pscustomobject]@{ Number = $n; Title = "PR $n"; Files = $files } }
function Joined($items) { (@($items) | ForEach-Object { "$_" }) -join ',' }

# No open pull requests.
Check 'no PRs: no overlap' ((Get-FileOverlaps @()).Count -eq 0)
Check 'no PRs: no hit for planned files' ((Get-PlannedHits @() @('a.cs')).Count -eq 0)
Check 'one PR alone: no overlap' ((Get-FileOverlaps @(Pr 1 @('a.cs', 'b.cs'))).Count -eq 0)

# Two PRs without a common file.
$apart = @((Pr 1 @('a.cs', 'b.cs')), (Pr 2 @('c.cs', 'docs/d.md')))
Check 'two PRs, no common file: no overlap' ((Get-FileOverlaps $apart).Count -eq 0)

# Two PRs with a common file (and one that differs only in case: not the same file).
$shared = @((Pr 7 @('a.cs', 'CHANGELOG.md')), (Pr 9 @('CHANGELOG.md', 'changelog.md', 'z.cs')))
$o = @(Get-FileOverlaps $shared)
Check 'two PRs, common file: exactly one overlap' ($o.Count -eq 1)
Check 'two PRs, common file: path and numbers' ($o[0].Path -eq 'CHANGELOG.md' -and (Joined $o[0].Numbers) -eq '7,9')

# Three PRs on one file, numbers sorted; the same file listed twice in one PR counts once.
$three = @((Pr 30 @('x.cs', 'x.cs')), (Pr 10 @('x.cs')), (Pr 20 @('x.cs', 'y.cs')))
$o3 = @(Get-FileOverlaps $three)
Check 'three PRs: numbers sorted, one PR once' ($o3.Count -eq 1 -and (Joined $o3[0].Numbers) -eq '10,20,30')

# -Dateien: with and without a hit.
$hit = @(Get-PlannedHits $shared @('a.cs'))
Check 'planned file with hit: PR number' ($hit.Count -eq 1 -and (Joined $hit[0].Numbers) -eq '7')
Check 'planned file without hit' ((Get-PlannedHits $shared @('nothing.cs')).Count -eq 0)
Check 'planned file is case-sensitive' ((Get-PlannedHits $shared @('A.CS')).Count -eq 0)

# Patterns with '*'.
$tree = @((Pr 1 @('src/Core/GameWorld.cs', 'docs/a.md')), (Pr 2 @('src/Game/Hud.cs', 'src/Core/Balance.cs')))
$p = @(Get-PlannedHits $tree @('src/Core/*.cs'))
Check 'pattern: both PRs hit' ($p.Count -eq 1 -and (Joined $p[0].Numbers) -eq '1,2')
Check 'pattern: matching paths listed' ((Joined $p[0].Paths) -eq 'src/Core/Balance.cs,src/Core/GameWorld.cs')
Check 'pattern: only the matching PR' ((Joined (Get-PlannedHits $tree @('src/Game/*'))[0].Numbers) -eq '2')
Check 'pattern: no match' ((Get-PlannedHits $tree @('assets/*')).Count -eq 0)
Check 'pattern: dot is literal' (@(Get-PlannedHits $tree @('docs/a.md')).Count -eq 1 -and @(Get-PlannedHits $tree @('docs/aXmd')).Count -eq 0)
Check 'pattern: backslash path works' (@(Get-PlannedHits $tree @('src\Game\Hud.cs')).Count -eq 1)

if ($script:failed -gt 0) { "$($script:failed) check(s) failed."; exit 1 }
'All checks passed.'
exit 0
