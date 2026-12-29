# Brings open pull requests up to date with main and carries the commit statuses
# "review" and "tester" over to the new commit - but only if the pull request's own
# changes are identical before and after. In a few pure lists ($OwnLineFiles in the lib)
# only the own added and removed lines and their headings count; everywhere else the lines
# next to them count as well.
# If anything differs, the statuses are NOT copied and a fresh review and test are needed.
# "design" (tools/design-sperre.ps1) is carried over too, but only if the design files are the same
# byte for byte, apart from what came in from main. A review that says "unsichtbar:" keeps this word, because the design gate reads it;
# it (and then "design") goes along only if no line next to a change differs, in any file.
# In the list files ($ListFiles in pr-nachziehen.lib.ps1: CHANGELOG.md, assets/HERKUNFT.md
# and three lists in docs/) only the pull request's own added and removed lines count,
# not the neighbouring entries from main.
# A pull request with a merge conflict (DIRTY) is merged here if the conflicts lie only
# in those list files: both sides' entries are kept. That merge is pushed only if the
# pull request's own changes stay identical; otherwise it is left for a person.
#
# Usage (from the repository):
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/pr-nachziehen.ps1            # all open PRs against main
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/pr-nachziehen.ps1 -Number 235
#   ... -DryRun    # only report what would happen
# It may be started from any folder: it works at the root of the repository it lives in,
# and git runs with the caller's GIT_* environment removed (see the lib). If anything
# cannot be checked, it stops for that pull request without setting a status.
#
# Any other switch or argument stops the script before it does anything.
#
# Keep this file ASCII-only: Windows PowerShell 5.1 reads scripts without BOM as ANSI.

param(
    [int]$Number = 0,
    [switch]$DryRun
)
# No [CmdletBinding()]: so whatever param() does not know lands in $args. An unknown switch
# such as -WhatIf must not be passed over while the script pushes and sets statuses.
if ($args.Count -gt 0) {
    "Unknown argument(s): $($args -join ' ') - nothing done. Known: -Number <nr>, -DryRun."
    exit 1
}
. (Join-Path $PSScriptRoot 'temp-umlenken.ps1')   # temp files go to tmp\t of this worktree (#1563)

. (Join-Path $PSScriptRoot 'design-sperre.lib.ps1')   # brings pr-nachziehen.lib.ps1 along

$ErrorActionPreference = 'Stop'
$carried = 'review', 'tester', 'design'

$root = Get-RepositoryRoot $PSScriptRoot
if (-not $root) { 'Cannot find the repository of this script - nothing done.'; exit 1 }
Set-Location -LiteralPath $root

function Update-Main {
    # Explicit refspec: origin/main is updated no matter how the remote is configured.
    Invoke-CleanGit @('fetch', '--quiet', 'origin', "+refs/heads/main:$MainRef") | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'git fetch of main failed - nothing carried over.' }
    Invoke-CleanGit @('fetch', '--quiet', 'origin') | Out-Null
}

$repo = (gh repo view --json nameWithOwner | ConvertFrom-Json).nameWithOwner
Update-Main

$list = gh pr list --base main --state open --json number,headRefOid,headRefName,isDraft,isCrossRepository,title --limit 100 | ConvertFrom-Json
if ($Number -gt 0) { $list = @($list | Where-Object { $_.number -eq $Number }) }
$list = @($list | Where-Object { -not $_.isDraft })
if ($list.Count -eq 0) { 'No open pull request to update.'; exit 0 }

foreach ($pr in $list) {
    $state = (gh pr view $pr.number --json mergeStateStatus | ConvertFrom-Json).mergeStateStatus
    if ($state -ne 'BEHIND' -and $state -ne 'DIRTY') {
        "#$($pr.number) $($pr.headRefName): $state - nothing to do."
        continue
    }

    $oldHead = $pr.headRefOid
    if ($oldHead -notmatch '^[0-9a-f]{40}$') { "#$($pr.number): unexpected head '$oldHead' - skipped."; continue }
    $oldId = Get-PullRequestPatchId -Base $MainRef -Head $oldHead -OwnLineFiles $OwnLineFiles
    $oldStrict = Get-PullRequestPatchId -Base $MainRef -Head $oldHead -OwnLineFiles @()
    $oldStatus = (gh api "repos/$repo/commits/$oldHead/status" | ConvertFrom-Json).statuses

    if ($state -eq 'DIRTY') {
        # Merge conflict: merge here, resolving only the list files (both sides' entries kept).
        if ($pr.isCrossRepository -or $pr.headRefName -eq 'main') {
            "#$($pr.number) $($pr.headRefName): merge conflict, branch is not ours to push - resolve by hand."
            continue
        }
        $mainHead = ([string](Invoke-CleanGit @('rev-parse', '--verify', '--quiet', "$MainRef^{commit}"))).Trim()
        if (-not $mainHead) { "#$($pr.number) $($pr.headRefName): main not found locally - nothing done."; continue }
        $merge = New-ListUnionMergeCommit -Base $mainHead -Head $oldHead -Message "Merge origin/main into $($pr.headRefName)`n`nList files merged by tools/pr-nachziehen.ps1 (union: both sides' entries kept)."
        if (-not $merge) {
            "#$($pr.number) $($pr.headRefName): merge conflict outside the list files - resolve by hand, then review and test again."
            continue
        }
        $mergeId = Get-PullRequestPatchId -Base $mainHead -Head $merge -OwnLineFiles $OwnLineFiles
        if (-not $oldId -or $oldId -ne $mergeId) {
            "#$($pr.number) $($pr.headRefName): merge conflict; merging the lists would change the pull request's own changes (e.g. both sides edited the same entry) - not pushed, resolve by hand."
            continue
        }
        if ($DryRun) {
            "#$($pr.number) $($pr.headRefName): DIRTY - conflicts only in list files, would push merge $($merge.Substring(0,7)) and carry the statuses over."
            continue
        }
        Invoke-CleanGit @('push', '--quiet', 'origin', "$($merge):refs/heads/$($pr.headRefName)") | Out-Null
        if ($LASTEXITCODE -ne 0) {
            "#$($pr.number) $($pr.headRefName): push of the merge failed (branch moved?). Statuses not carried over."
            continue
        }
        $newHead = $merge
        $newId = $mergeId
    }
    else {
        if ($DryRun) {
            $summary = ($carried | ForEach-Object { $c = $_; $s = $oldStatus | Where-Object { $_.context -eq $c } | Select-Object -First 1; "$c=" + $(if ($s) { $s.state } else { 'missing' }) }) -join ', '
            "#$($pr.number) $($pr.headRefName): BEHIND - would update; statuses on $($oldHead.Substring(0,7)): $summary"
            continue
        }

        gh pr update-branch $pr.number | Out-Null

        # Wait until GitHub reports the new head commit.
        $newHead = $oldHead
        for ($i = 0; $i -lt 20 -and $newHead -eq $oldHead; $i++) {
            Start-Sleep -Seconds 2
            $newHead = (gh pr view $pr.number --json headRefOid | ConvertFrom-Json).headRefOid
        }
        if ($newHead -eq $oldHead) {
            "#$($pr.number) $($pr.headRefName): update requested, but no new commit appeared. Statuses not carried over."
            continue
        }

        Update-Main
        if ($newHead -notmatch '^[0-9a-f]{40}$' -or -not (Test-UpdateMergeOf -OldHead $oldHead -NewHead $newHead)) {
            "#$($pr.number) $($pr.headRefName): new head $newHead is not GitHub's merge on top of $($oldHead.Substring(0,7)) (pushed meanwhile?). Statuses NOT carried over."
            continue
        }
        $newId = Get-PullRequestPatchId -Base $MainRef -Head $newHead -OwnLineFiles $OwnLineFiles
    }

    if (-not $oldId -or $oldId -ne $newId) {
        "#$($pr.number) $($pr.headRefName): updated to $($newHead.Substring(0,7)). The pull request's own changes differ after the update - statuses NOT carried over, review and test again."
        continue
    }

    # "unsichtbar:" is a statement about the change in its surroundings. It goes along only if the
    # strict fingerprint (lines next to the changes included, in every file) is still the same.
    $sameAround = $oldStrict -and $oldStrict -eq (Get-PullRequestPatchId -Base $MainRef -Head $newHead -OwnLineFiles @())
    $blind = -not $sameAround -and @($oldStatus | Where-Object { $_.context -eq 'review' -and ([string]$_.description) -cmatch '^unsichtbar:' }).Count -gt 0

    $done = @()
    foreach ($context in $carried) {
        $entry = $oldStatus | Where-Object { $_.context -eq $context } | Select-Object -First 1
        if (-not $entry) { continue }
        if ($blind -and $context -ne 'tester') { $done += "$context NOT carried over (unsichtbar: and lines next to the changes differ)"; continue }
        if ($context -eq 'design' -and -not (Test-SameDesign -OldHead $oldHead -NewHead $newHead)) { $done += 'design NOT carried over (design differs)'; continue }
        $description = Get-CarriedDescription -Context $context -Old ([string]$entry.description) -From $oldHead
        gh api "repos/$repo/statuses/$newHead" -f state=$($entry.state) -f context=$context -f "description=$description" | Out-Null
        $done += "$context=$($entry.state)"
    }
    $what = if ($done.Count -gt 0) { $done -join ', ' } else { 'none were set' }
    $near = if ($sameAround) { '' } else { ' (lines next to them changed on main)' }
    "#$($pr.number) $($pr.headRefName): updated to $($newHead.Substring(0,7)). Own changes identical$near - statuses carried over: $what."
}
