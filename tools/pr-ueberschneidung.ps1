# Shows which open pull requests touch the same files (read-only: gh pr list / gh pr view).
# Exit code 1 if at least one file occurs in more than one open pull request, otherwise 0.
# With -Dateien (planned paths or patterns with '*', e.g. 'src/Core/*.cs') it also reports
# which open pull requests touch those paths, to check a new issue before handing it out.
#
# Usage (from anywhere):
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/pr-ueberschneidung.ps1
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/pr-ueberschneidung.ps1 -Dateien 'docs/modelle.md','src/*/GameWorld.cs'
#
# Exit code 2 = the pull requests could not be read, or the list is incomplete (file list cut
# off, or as many open PRs as the gh pr list limit); the script then never reports 0. Keep this file ASCII-only.

param(
    [string]$Repo = 'flubby2222/silver-and-ash',
    [string[]]$Dateien = @()
)

. (Join-Path $PSScriptRoot 'pr-ueberschneidung.lib.ps1')

$ErrorActionPreference = 'Stop'

$incomplete = @()
try {
    $listJson = (gh pr list --repo $Repo --state open --json number,title,headRefName --limit $PrListLimit) -join "`n"
    if ($LASTEXITCODE -ne 0) { throw 'gh pr list failed.' }
    $list = @(ConvertFrom-PrListJson $listJson)
    $prs = foreach ($item in $list) {
        $countJson = (gh pr view $item.Number --repo $Repo --json changedFiles) -join "`n"
        if ($LASTEXITCODE -ne 0) { throw "gh pr view $($item.Number) failed." }
        $reported = ConvertFrom-ChangedFilesJson $countJson
        # The REST list is paginated and complete up to 3000 files (gh pr view stops at 100).
        $files = @(gh api --paginate "repos/$Repo/pulls/$($item.Number)/files" --jq '.[].filename')
        if ($LASTEXITCODE -ne 0) { throw "gh api files of $($item.Number) failed." }
        $files = @($files | Where-Object { -not [string]::IsNullOrWhiteSpace($_) })
        if (-not (Test-FileListComplete $files $reported)) { $incomplete += "#$($item.Number) ($($files.Count) of $reported files)" }
        [pscustomobject]@{ Number = $item.Number; Title = $item.Title; Branch = $item.Branch; Files = $files }
    }
    $prs = @($prs)
}
catch {
    "Cannot read the open pull requests of ${Repo}: $($_.Exception.Message)"
    exit 2
}

"Open pull requests: $($prs.Count)"
foreach ($pr in $prs) { "  #$($pr.Number) $($pr.Branch) - $($pr.Files.Count) files" }

$overlaps = @(Get-FileOverlaps $prs)
if ($overlaps.Count -eq 0) {
    'No file occurs in more than one open pull request.'
}
else {
    "Files in more than one open pull request: $($overlaps.Count)"
    foreach ($o in $overlaps) { "  $($o.Path): " + (($o.Numbers | ForEach-Object { "#$_" }) -join ', ') }
}

# With -File, 'a','b' arrives as one string "a,b": split at commas (paths here have none).
$planned = @($Dateien | ForEach-Object { $_ -split ',' } | Where-Object { -not [string]::IsNullOrWhiteSpace($_) })
if ($planned.Count -gt 0) {
    $hits = @(Get-PlannedHits $prs $planned)
    if ($hits.Count -eq 0) {
        'Planned files: no open pull request touches them.'
    }
    else {
        'Planned files touched by open pull requests:'
        foreach ($h in $hits) {
            "  $($h.Pattern): " + (($h.Numbers | ForEach-Object { "#$_" }) -join ', ') + "  [" + ($h.Paths -join ', ') + "]"
        }
    }
}

if ($prs.Count -ge $PrListLimit) { "WARNING: $($prs.Count) open pull requests = the limit of gh pr list; there may be more that were not read." }
if ($incomplete.Count -gt 0) {
    "WARNING: file list incomplete for: $($incomplete -join ', '). Overlaps in the missing files are NOT shown."
}

if ($overlaps.Count -gt 0) { exit 1 }
if ($incomplete.Count -gt 0 -or $prs.Count -ge $PrListLimit) { exit 2 }
exit 0
