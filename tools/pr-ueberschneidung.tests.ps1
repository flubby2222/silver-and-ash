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

# Case: A.cs and a.cs are two files for git.
$cases = @(Get-FileOverlaps @((Pr 1 @('A.cs')), (Pr 2 @('a.cs'))))
Check 'A.cs and a.cs are not an overlap' ($cases.Count -eq 0)
$cases2 = @(Get-FileOverlaps @((Pr 1 @('A.cs', 'a.cs')), (Pr 2 @('a.cs'))))
Check 'a.cs in two PRs overlaps, A.cs does not' ($cases2.Count -eq 1 -and $cases2[0].Path -eq 'a.cs')

# Anchor: 'a.md' must not match 'docs/a.md' or 'docs/xa.md'.
Check 'pattern is anchored at the start' (@(Get-PlannedHits $tree @('a.md')).Count -eq 0)
Check 'pattern is anchored at the end' (@(Get-PlannedHits $tree @('docs/a.m')).Count -eq 0)

# Reading the gh JSON (Windows PowerShell 5.1 prints an array as one object).
$two = '[{"number":1125,"title":"A","headRefName":"feat/a"},{"number":910,"title":"B","headRefName":"feat/b"}]'
$read2 = @(ConvertFrom-PrListJson $two)
Check 'JSON with two PRs: two entries' ($read2.Count -eq 2)
Check 'JSON with two PRs: numbers and branches' ((Joined ($read2 | ForEach-Object { $_.Number })) -eq '1125,910' -and $read2[1].Branch -eq 'feat/b' -and $read2[0].Title -eq 'A')
$read1 = @(ConvertFrom-PrListJson '[{"number":5,"title":"C","headRefName":"fix/c"}]')
Check 'JSON with one PR: one entry' ($read1.Count -eq 1 -and $read1[0].Number -eq 5)
Check 'JSON with no PR: no entry' (@(ConvertFrom-PrListJson '[]').Count -eq 0 -and @(ConvertFrom-PrListJson '').Count -eq 0)
$threw = $false
try { ConvertFrom-PrListJson 'not json {' | Out-Null } catch { $threw = $true }
Check 'invalid JSON throws (script ends with exit 2)' $threw
Check 'changedFiles is read' ((ConvertFrom-ChangedFilesJson '{"changedFiles":810}') -eq 810)

# Truncated file list.
Check 'fewer files than reported: incomplete' (-not (Test-FileListComplete @('a', 'b') 3))
Check 'as many files as reported: complete' (Test-FileListComplete @('a', 'b', 'b') 2)
Check 'no files, none reported: complete' (Test-FileListComplete @() 0)

if ($script:failed -gt 0) { "$($script:failed) check(s) failed."; exit 1 }
'All checks passed.'
exit 0
