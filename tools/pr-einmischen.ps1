# Merges main into the branch of a pull request and pushes the result (issue #1724).
# It resolves conflicts only in CHANGELOG.md and docs/spieltest-liste.md, and only where
# both sides added new lines there: main's lines first, then the branch's. It stops
# without pushing on any other conflict, on changed or removed existing lines, on the same
# line added by both sides, on a row number used twice in the playtest list, and if the
# pull request's own added and removed lines are not the same afterwards.
# It sets no commit status: approvals are carried only by tools/pr-nachziehen.ps1.
#
# Usage:
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/pr-einmischen.ps1 -Branch feat/x -Worktree <folder>
#   ... -DryRun            # merge and check, push nothing
#   ... -Remote origin -MainBranch main     (defaults)
# -Worktree is a linked working copy (git worktree) with nothing uncommitted, never the
# main folder. It is left on the branch or commit it was on before.
# Exit 0 = pushed (or nothing to do), 1 = could not run, 2 = merge by hand.
#
# Keep this file ASCII-only: Windows PowerShell 5.1 reads scripts without BOM as ANSI.

param(
    [string]$Branch = '',
    [string]$Worktree = '',
    [string]$Remote = 'origin',
    [string]$MainBranch = 'main',
    [switch]$DryRun
)
# No [CmdletBinding()]: unknown switches land in $args and stop the script.
if ($args.Count -gt 0) {
    "Unknown argument(s): $($args -join ' ') - nothing done. Known: -Branch, -Worktree, -Remote, -MainBranch, -DryRun."
    exit 1
}
if (-not $Branch -or -not $Worktree) { 'Both -Branch and -Worktree are needed - nothing done.'; exit 1 }
. (Join-Path $PSScriptRoot 'temp-umlenken.ps1')   # temp files go to tmp\t of this worktree (#1563)
. (Join-Path $PSScriptRoot 'pr-nachziehen.lib.ps1')

$ErrorActionPreference = 'Stop'
$resolvable = @('CHANGELOG.md', 'docs/spieltest-liste.md')
$latin1 = [Text.Encoding]::GetEncoding(28591)   # one character per byte: nothing is lost

function Stop-ByHand([string]$why) { throw "HAND: $why" }

function Invoke-Git([string[]]$Arguments, [string]$Failure) {
    $out = Invoke-CleanGit $Arguments
    if ($LASTEXITCODE -ne 0) { throw $Failure }
    return $out
}

function Resolve-AddedOnBothSides {
    # Rewrites a conflicted file (diff3 markers) if every conflict is a pure addition on
    # both sides: no line of the common base inside it, and no line added by both.
    param([string]$Path)
    $full = Join-Path (Get-Location).ProviderPath $Path
    $out = New-Object 'System.Collections.Generic.List[string]'
    $ours = $base = $theirs = $null
    $part = ''; $found = 0
    foreach ($line in $latin1.GetString([IO.File]::ReadAllBytes($full)) -split "`n") {
        $text = $line.TrimEnd("`r")
        if (-not $part -and $text -cmatch '^<{7}( |$)') {
            $part = 'ours'
            $ours = New-Object 'System.Collections.Generic.List[string]'
            $base = New-Object 'System.Collections.Generic.List[string]'
            $theirs = New-Object 'System.Collections.Generic.List[string]'
        }
        elseif ($part -eq 'ours' -and $text -cmatch '^\|{7}( |$)') { $part = 'base' }
        elseif ($part -eq 'base' -and $text -ceq '=======') { $part = 'theirs' }
        elseif ($part -eq 'theirs' -and $text -cmatch '^>{7}( |$)') {
            if ($base.Count -ne 0) { Stop-ByHand "$Path - a line that was there before is changed or removed." }
            $added = New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::Ordinal)
            foreach ($l in $ours) { if ($l.Trim()) { [void]$added.Add($l.TrimEnd("`r")) } }
            foreach ($l in $theirs) {
                if ($added.Contains($l.TrimEnd("`r"))) { Stop-ByHand "$Path - both sides added the same line." }
            }
            $out.AddRange($theirs); $out.AddRange($ours)   # "theirs" is main here
            $part = ''; $found++
        }
        elseif ($part -eq 'ours') { $ours.Add($line) }
        elseif ($part -eq 'base') { $base.Add($line) }
        elseif ($part -eq 'theirs') { $theirs.Add($line) }
        else { $out.Add($line) }
    }
    if ($part -or $found -eq 0) { Stop-ByHand "$Path - conflict without readable markers (deleted on one side?)." }
    [IO.File]::WriteAllBytes($full, $latin1.GetBytes(($out -join "`n")))
}

function Get-DoubleRowNumbers {
    $list = Join-Path (Get-Location).ProviderPath 'docs/spieltest-liste.md'
    if (-not (Test-Path -LiteralPath $list)) { return }
    $numbers = [regex]::Matches($latin1.GetString([IO.File]::ReadAllBytes($list)), '(?m)^\|[ \t]*(\d+)[ \t]*\|') |
        ForEach-Object { $_.Groups[1].Value }
    $numbers | Group-Object | Where-Object { $_.Count -gt 1 } | ForEach-Object { $_.Name }
}

function Get-OwnLines {
    # The added and removed lines of one file; in the two list files each with its headings.
    param([string]$From, [string]$To, [string]$Path)
    $patch = Get-GitDiffText @('--full-index', '-U1000000', $From, $To, '--', (ConvertTo-LiteralPathspec $Path))
    if ($null -eq $patch) { throw "cannot read the diff of $Path" }
    if ($resolvable -ccontains $Path) { return ConvertTo-ListChangeLines $patch }
    $body = $false
    $own = foreach ($line in $patch -split "`n") {
        if (-not $body) { $body = $line.StartsWith('@@ ', [StringComparison]::Ordinal) }
        elseif ($line -match '^[-+\\]') { $line }
    }
    return @($own) -join "`n"
}

function Test-SameOwnLines {
    # Same files, same modes, same added and removed lines in the same order. Where they
    # stand is not compared here: nothing is carried over, this only guards the merge.
    param([string]$OldBase, [string]$OldHead, [string]$NewBase, [string]$NewHead)
    $before = Get-ChangedPaths $OldBase $OldHead
    $after = Get-ChangedPaths $NewBase $NewHead
    if ($null -eq $before -or $null -eq $after -or $before.Count -ne $after.Count) { return $false }
    for ($i = 0; $i -lt $before.Count; $i++) {
        $a = $before[$i]; $b = $after[$i]   # git lists both sorted by path
        if ($a.Path -cne $b.Path -or $a.OldMode -ne $b.OldMode -or $a.NewMode -ne $b.NewMode) { return $false }
        $was = Get-OwnLines $OldBase $OldHead $a.Path
        $is = Get-OwnLines $NewBase $NewHead $b.Path
        if (-not [string]::Equals($was, $is, [StringComparison]::Ordinal)) { return $false }
    }
    return $true
}

function Join-MainIntoBranch {
    # Runs in the root of the working copy, with its HEAD detached on the branch.
    param([string]$Head, [string]$MainHead)
    $empty = [IO.Path]::GetTempFileName()
    try {
        # diff3 shows the common base of a conflict; rerere must not resolve anything by itself.
        Invoke-CleanGit @('-c', 'merge.conflictStyle=diff3', '-c', 'rerere.enabled=false', '-c', 'merge.renames=true',
            '-c', "core.attributesFile=$empty", 'merge', '--no-commit', '--no-ff', $MainHead) | Out-Null
        $code = $LASTEXITCODE
    }
    finally { Remove-Item -LiteralPath $empty -Force -ErrorAction SilentlyContinue }
    if ($code -ne 0 -and $code -ne 1) { throw "git merge failed (exit $code)" }
    Invoke-Git @('rev-parse', '--verify', '--quiet', 'MERGE_HEAD') 'git merge did not start (untracked files in the way?)' | Out-Null

    $conflicts = @((@(Invoke-Git @('diff', '--name-only', '--diff-filter=U', '-z') 'cannot list the conflicts') -join "`n") -split "`0" | Where-Object { $_ })
    if ($code -eq 1 -and $conflicts.Count -eq 0) { throw 'git merge failed without a conflict' }
    $foreign = @($conflicts | Where-Object { $resolvable -cnotcontains $_ })
    if ($foreign.Count -gt 0) { Stop-ByHand "conflict in $($foreign -join ', ')." }
    foreach ($path in $conflicts) {
        Resolve-AddedOnBothSides $path
        Invoke-Git @('add', '--', (ConvertTo-LiteralPathspec $path)) "git add of $path failed" | Out-Null
    }
    $double = @(Get-DoubleRowNumbers)
    if ($double.Count -gt 0) { Stop-ByHand "docs/spieltest-liste.md uses these row numbers twice: $($double -join ', ')." }

    Invoke-Git @('commit', '--quiet', '-m', "Merge $Remote/$MainBranch in $Branch") 'git commit failed' | Out-Null
    $new = ([string](Invoke-Git @('rev-parse', 'HEAD') 'cannot read the new commit')).Trim()
    $oldBase = ([string](Invoke-Git @('merge-base', $MainHead, $Head) 'no common commit with main')).Trim()
    if (-not (Test-SameOwnLines $oldBase $Head $MainHead $new)) {
        Stop-ByHand "the pull request's own added and removed lines would not be the same after the merge."
    }
    return $new
}

# --- Checks before anything happens -------------------------------------------------------
$root = Get-RepositoryRoot $Worktree
if (-not $root) { "$Worktree is not a working copy - nothing done."; exit 1 }
Set-Location -LiteralPath $root
$gitDir = [string](Invoke-CleanGit @('rev-parse', '--path-format=absolute', '--git-dir'))
$commonDir = [string](Invoke-CleanGit @('rev-parse', '--path-format=absolute', '--git-common-dir'))
if (-not $gitDir -or -not $commonDir -or [IO.Path]::GetFullPath($gitDir) -eq [IO.Path]::GetFullPath($commonDir)) {
    "$root is the main folder, not a working copy of its own - nothing done."
    exit 1
}
Invoke-CleanGit @('check-ref-format', '--branch', $Branch) | Out-Null
if ($LASTEXITCODE -ne 0 -or $Branch -eq $MainBranch -or $Branch -eq 'main') { "'$Branch' is not a branch of a pull request - nothing done."; exit 1 }
$dirty = @(Invoke-CleanGit @('status', '--porcelain', '--untracked-files=no'))
if ($LASTEXITCODE -ne 0 -or $dirty.Count -gt 0) { "$root has uncommitted changes - nothing done."; exit 1 }
Invoke-CleanGit @('rev-parse', '--verify', '--quiet', 'MERGE_HEAD') | Out-Null
if ($LASTEXITCODE -eq 0) { "$root is in the middle of a merge - nothing done."; exit 1 }

$previous = [string](Invoke-CleanGit @('symbolic-ref', '--quiet', '--short', 'HEAD'))
$previousDetached = -not $previous
if ($previousDetached) { $previous = [string](Invoke-CleanGit @('rev-parse', 'HEAD')) }

$code = 0
$switched = $false
try {
    Invoke-Git @('fetch', '--quiet', '--no-tags', $Remote, "+refs/heads/$($Branch):refs/remotes/$Remote/$Branch",
        "+refs/heads/$($MainBranch):refs/remotes/$Remote/$MainBranch") "git fetch of $Branch and $MainBranch failed" | Out-Null
    $head = ([string](Invoke-Git @('rev-parse', '--verify', "refs/remotes/$Remote/$Branch^{commit}") "no branch $Branch")).Trim()
    $mainHead = ([string](Invoke-Git @('rev-parse', '--verify', "refs/remotes/$Remote/$MainBranch^{commit}") "no branch $MainBranch")).Trim()
    Invoke-CleanGit @('merge-base', '--is-ancestor', $mainHead, $head) | Out-Null
    if ($LASTEXITCODE -eq 0) { "$Branch already contains $MainBranch - nothing to do." }
    else {
        Invoke-Git @('switch', '--quiet', '--detach', $head) "cannot check out $Branch" | Out-Null
        $switched = $true
        $new = Join-MainIntoBranch -Head $head -MainHead $mainHead
        if ($DryRun) { "$Branch`: $MainBranch merges in, own lines the same. Dry run - nothing pushed." }
        else {
            # No force: refused if the branch moved in the meantime.
            Invoke-Git @('push', '--quiet', $Remote, "$($new):refs/heads/$Branch") 'push failed (branch moved?)' | Out-Null
            "$Branch`: $MainBranch merged in and pushed as $($new.Substring(0,7)). Own lines are the same."
        }
    }
}
catch {
    $message = $_.Exception.Message
    if ($message.StartsWith('HAND: ')) { "$Branch`: merge by hand - $($message.Substring(6)) Nothing pushed."; $code = 2 }
    else { "$Branch`: $message - nothing pushed."; $code = 1 }
}
finally {
    if ($switched) {
        Invoke-CleanGit @('rev-parse', '--verify', '--quiet', 'MERGE_HEAD') | Out-Null
        if ($LASTEXITCODE -eq 0) { Invoke-CleanGit @('merge', '--abort') | Out-Null }
        if ($previousDetached) { Invoke-CleanGit @('switch', '--quiet', '--detach', $previous) | Out-Null }
        else { Invoke-CleanGit @('switch', '--quiet', $previous) | Out-Null }
        if ($LASTEXITCODE -ne 0) { "Warning: could not switch $root back to $previous."; $code = 1 }
    }
}
exit $code
