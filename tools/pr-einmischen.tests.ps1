# Tests for pr-einmischen.ps1 (issue #1724). They build an invented origin, a main folder
# and a linked working copy in the temp folder; nothing touches this repository or GitHub.
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/pr-einmischen.tests.ps1
#
# Exit code 0 = all passed, 1 = at least one failed. Keep this file ASCII-only.
# $env:PR_EINMISCHEN names another version of the tool (counter-check: take one check out
# of a copy, a case must turn red).

. (Join-Path $PSScriptRoot 'temp-umlenken.ps1')   # temp files go to tmp\t of this worktree (#1563)

$tool = if ($env:PR_EINMISCHEN) { $env:PR_EINMISCHEN } else { Join-Path $PSScriptRoot 'pr-einmischen.ps1' }
$script:failed = 0
$script:checks = 0
function Check([string]$name, [bool]$condition, $r = $null) {
    $script:checks++
    if ($condition) { "ok    $name"; return }
    "FAIL  $name"; $script:failed++
    if ($r) { "      exit $($r.Code): $($r.Text)" }
}

$work = Join-Path ([IO.Path]::GetTempPath()) ('pr-einmischen-' + [Guid]::NewGuid().ToString('N').Substring(0, 8))
$main = Join-Path $work 'main'; $copy = Join-Path $work 'copy'; $bare = Join-Path $work 'origin.git'
New-Item -ItemType Directory -Path (Join-Path $main 'docs') -Force | Out-Null

function G { git -C $main @args 2>$null | Out-Null }
function Head([string]$ref) { (git -C $main rev-parse $ref).Trim() }
function Remote([string]$ref) { (git -C $bare rev-parse --verify --quiet $ref) }
function Write-Lines([string]$file, [string[]]$lines) { [IO.File]::WriteAllText((Join-Path $main $file), (($lines -join "`n") + "`n")) }
function Read-Lines([string]$file) { @(Get-Content -LiteralPath (Join-Path $main $file)) }
function Commit([string]$message) { G add -A; G commit --quiet -m $message }
# Inserts $new behind the line $after.
function Add-After([string]$file, [string]$after, [string[]]$new) {
    $lines = Read-Lines $file
    $at = [Array]::IndexOf($lines, $after)
    if ($at -lt 0) { throw "no line '$after' in $file" }
    Write-Lines $file (@($lines[0..$at]) + $new + @($lines | Select-Object -Skip ($at + 1)))
}
function Set-Line([string]$file, [string]$old, [string]$new) {
    $lines = Read-Lines $file
    $at = [Array]::IndexOf($lines, $old)
    if ($at -lt 0) { throw "no line '$old' in $file" }
    $lines[$at] = $new
    Write-Lines $file $lines
}
function Add-Change([string]$text) { Add-After 'CHANGELOG.md' '### Fixed' "- $text" }
function Add-Row([int]$nr, [string]$text, [int]$after = 2) {
    $row = @(Read-Lines 'docs/spieltest-liste.md' | Where-Object { $_ -match "^\| $after \|" })[0]
    Add-After 'docs/spieltest-liste.md' $row "| $nr | $text | offen |"
}

# A pull request "pr" with the change $pr and a newer main with $onMain, both pushed.
function New-Case([scriptblock]$pr, [scriptblock]$onMain) {
    G checkout --quiet -f -B main base
    G checkout --quiet -B pr base
    & $pr; Commit 'pr'
    G checkout --quiet main
    & $onMain; Commit 'main'
    G push --quiet -f origin main pr
}
function Invoke-Tool([string[]]$more) {
    $ErrorActionPreference = 'Continue'
    $out = & powershell -NoProfile -ExecutionPolicy Bypass -File $tool @more 2>&1
    return @{ Code = $LASTEXITCODE; Text = (@($out | ForEach-Object { [string]$_ }) -join "`n") }
}
function Join-Pr([string[]]$more = @()) { Invoke-Tool (@('-Branch', 'pr', '-Worktree', $copy) + $more) }
# The working copy is as before: on its branch, clean, no merge open.
function Test-CopyUntouched {
    $branch = (git -C $copy symbolic-ref --short HEAD 2>$null)
    $dirty = @(git -C $copy status --porcelain)
    git -C $copy rev-parse --verify --quiet MERGE_HEAD 2>$null | Out-Null
    return $branch -eq 'parking' -and $dirty.Count -eq 0 -and $LASTEXITCODE -ne 0
}
function Show-Pushed([string]$file) { @(git -C $bare show "pr:$file") }

# Stops with exit 2, pushes nothing and leaves the working copy as it was.
function Check-ByHand([string]$name, [string]$why) {
    $before = Remote 'refs/heads/pr'
    $r = Join-Pr
    Check "$name -> by hand, nothing pushed" ($r.Code -eq 2 -and $r.Text -match $why -and (Remote 'refs/heads/pr') -eq $before -and (Test-CopyUntouched)) $r
}

try {
    git init --quiet --bare --initial-branch=main $bare 2>$null | Out-Null
    G init --quiet --initial-branch=main
    G config user.email test@example.invalid
    G config user.name Test
    G config core.autocrlf false
    G remote add origin $bare
    Write-Lines 'CHANGELOG.md' @('# Changelog', '', '## [Unreleased]', '', '### Fixed', '- Older fix', '', '## [0.1.0]', '', '- First')
    Write-Lines 'docs/spieltest-liste.md' @('# List', '', '| Nr | Change | Verdict |', '|---|---|---|', '| 1 | one | offen |', '| 2 | two | offen |', '', '## Done', '', '| Nr | Change | Verdict |', '|---|---|---|', '| 9 | nine | passt |')
    Write-Lines 'code.txt' (1..20 | ForEach-Object { "line $_" })
    Commit 'base'
    G tag base
    G push --quiet origin main
    G worktree add --quiet -b parking $copy base

    $mine = { Add-Change 'fix of the pr'; Add-Row 3 'row of the pr'; Write-Lines 'mine.txt' @('mine') }
    $other = { Add-Change 'fix of main'; Add-Row 4 'row of main' }

    # Both lists conflict: resolved, pushed, main's lines first.
    New-Case $mine $other
    $old = Remote 'refs/heads/pr'
    $r = Join-Pr
    $new = Remote 'refs/heads/pr'
    $log = Show-Pushed 'CHANGELOG.md'
    $list = Show-Pushed 'docs/spieltest-liste.md'
    Check 'E1 conflicts in both lists -> merged and pushed' ($r.Code -eq 0 -and $new -ne $old) $r
    Check 'E2 ... main''s changelog line first, then the pull request''s' ([Array]::IndexOf($log, '- fix of main') -ge 0 -and [Array]::IndexOf($log, '- fix of the pr') -eq [Array]::IndexOf($log, '- fix of main') + 1)
    Check 'E3 ... both rows of the playtest list, no markers' ($list -contains '| 3 | row of the pr | offen |' -and $list -contains '| 4 | row of main | offen |' -and @($list | Where-Object { $_ -match '^(<<<<<<<|=======|>>>>>>>|\|\|\|\|\|\|\|)' }).Count -eq 0)
    Check 'E4 ... a merge of main on top of the old head' (((git -C $bare rev-list --parents -n 1 pr) -split ' ').Count -eq 3 -and (git -C $bare rev-parse 'pr^1') -eq $old -and (git -C $bare rev-parse 'pr^2') -eq (Remote 'refs/heads/main'))
    Check 'E5 ... the working copy is back where it was' (Test-CopyUntouched)

    New-Case $mine { Write-Lines 'other.txt' @('main') }
    $old = Remote 'refs/heads/pr'
    $r = Join-Pr @('-DryRun')
    Check 'E6 -DryRun -> nothing pushed' ($r.Code -eq 0 -and $r.Text -match 'Dry run' -and (Remote 'refs/heads/pr') -eq $old -and (Test-CopyUntouched)) $r
    $r = Join-Pr
    Check 'E7 no conflict -> merged and pushed' ($r.Code -eq 0 -and (Remote 'refs/heads/pr') -ne $old -and (Test-CopyUntouched)) $r
    $old = Remote 'refs/heads/pr'
    $r = Join-Pr
    Check 'E8 main already in the branch -> nothing to do' ($r.Code -eq 0 -and $r.Text -match 'already contains' -and (Remote 'refs/heads/pr') -eq $old) $r

    # A working copy with CRLF line endings.
    G config core.autocrlf true
    git -C $copy rm --quiet -r --cached . 2>$null | Out-Null; git -C $copy reset --quiet 2>$null | Out-Null; git -C $copy checkout --quiet -f parking 2>$null | Out-Null
    New-Case $mine $other
    $r = Join-Pr
    $list = (git -C $bare cat-file blob 'pr:docs/spieltest-liste.md') -join "`n"
    Check 'E9 CRLF in the working copy -> merged, LF in the commit' ($r.Code -eq 0 -and $list -match 'row of the pr' -and $list -match 'row of main' -and $list -notmatch "`r") $r
    G config core.autocrlf false
    git -C $copy rm --quiet -r --cached . 2>$null | Out-Null; git -C $copy reset --quiet 2>$null | Out-Null; git -C $copy checkout --quiet -f parking 2>$null | Out-Null

    New-Case { Add-Change 'fix of the pr'; Set-Line 'code.txt' 'line 5' 'line 5 by the pr' } { Add-Change 'fix of main'; Set-Line 'code.txt' 'line 5' 'line 5 by main' }
    Check-ByHand 'B1 conflict in a code file' 'conflict in code.txt'
    New-Case { Set-Line 'CHANGELOG.md' '- Older fix' '- Older fix, by the pr' } { Set-Line 'CHANGELOG.md' '- Older fix' '- Older fix, by main' }
    Check-ByHand 'B2 both changed an existing changelog line' 'changed or removed'
    New-Case { Add-Row 3 'row of the pr' } { Add-Row 3 'row of main' }
    Check-ByHand 'B3 the same row number twice after a conflict' 'row numbers twice: 3'
    New-Case { Add-Row 9 'row of the pr' } { Add-Change 'fix of main' }
    Check-ByHand 'B4 a row number already used elsewhere, without any conflict' 'row numbers twice: 9'
    New-Case { Add-Change 'same words'; Add-Change 'and mine' } { Add-Change 'same words'; Add-Change 'and main''s' }
    Check-ByHand 'B5 both added the same line' 'same line|own added and removed lines'
    New-Case { Set-Line 'code.txt' 'line 5' 'line 5 changed'; Write-Lines 'mine.txt' @('mine') } { Set-Line 'code.txt' 'line 5' 'line 5 changed'; Add-Change 'fix of main' }
    Check-ByHand 'B6 main has one of the own changes already (merge without conflict)' 'own added and removed lines'
    New-Case { Add-Change 'fix of the pr' } {
        Set-Line 'CHANGELOG.md' '## [Unreleased]' '## [0.2.0]'
        Add-After 'CHANGELOG.md' '# Changelog' @('', '## [Unreleased]', '', '### Fixed') }
    Check-ByHand 'B7 main released meanwhile: the own entry would stand in the released version' 'own added and removed lines|changed or removed'

    # Refused before anything happens.
    New-Case $mine $other
    $old = Remote 'refs/heads/pr'
    $tracking = Head 'refs/remotes/origin/pr'
    $r = Invoke-Tool @('-Branch', 'pr', '-Worktree', $main)
    Check 'N1 the main folder as working copy -> refused' ($r.Code -eq 1 -and $r.Text -match 'main folder' -and (Remote 'refs/heads/pr') -eq $old) $r
    $r = Join-Pr @('-WhatIf')
    Check 'N2 an unknown switch -> refused' ($r.Code -eq 1 -and $r.Text -match 'Unknown argument' -and (Remote 'refs/heads/pr') -eq $old -and (Test-CopyUntouched)) $r
    $r = Invoke-Tool @('-Branch', 'main', '-Worktree', $copy)
    Check 'N3 main as the branch -> refused' ($r.Code -eq 1 -and $r.Text -match 'not a branch of a pull request') $r
    $r = Invoke-Tool @('-Branch', 'pr')
    Check 'N4 without a working copy -> refused' ($r.Code -eq 1 -and $r.Text -match 'needed') $r
    [IO.File]::WriteAllText((Join-Path $copy 'code.txt'), "unsaved`n")
    $r = Join-Pr
    Check 'N5 uncommitted work in the working copy -> refused and kept' ($r.Code -eq 1 -and $r.Text -match 'uncommitted' -and [IO.File]::ReadAllText((Join-Path $copy 'code.txt')) -eq "unsaved`n" -and (Remote 'refs/heads/pr') -eq $old) $r
    git -C $copy checkout --quiet -- code.txt 2>$null
    $r = Invoke-Tool @('-Branch', 'nowhere', '-Worktree', $copy)
    Check 'N6 an unknown branch -> nothing' ($r.Code -eq 1 -and $r.Text -match 'fetch' -and (Test-CopyUntouched)) $r
}
catch { "FAIL  unexpected error: $_ $($_.InvocationInfo.PositionMessage)"; $script:failed++ }
finally { Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue }

# A test block that stops early must not look like a pass.
$expected = 22
if ($script:checks -ne $expected) { "FAIL  $($script:checks) checks ran, $expected expected"; $script:failed++ }

""
if ($script:failed -eq 0) { 'all passed'; exit 0 } else { "$script:failed failed"; exit 1 }
