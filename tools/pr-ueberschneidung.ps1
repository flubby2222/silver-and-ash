# Shows which open pull requests touch the same files (read-only: gh pr list / gh pr view).
# Exit code 1 if at least one file occurs in more than one open pull request, otherwise 0.
# With -Dateien (planned paths or patterns with '*', e.g. 'src/Core/*.cs') it also reports
# which open pull requests touch those paths, to check a new issue before handing it out.
#
# Usage (from anywhere):
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/pr-ueberschneidung.ps1
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/pr-ueberschneidung.ps1 -Dateien 'docs/modelle.md','src/*/GameWorld.cs'
#
# Exit code 2 = the pull requests could not be read. Keep this file ASCII-only.

param(
    [string]$Repo = 'flubby2222/silver-and-ash',
    [string[]]$Dateien = @()
)

. (Join-Path $PSScriptRoot 'pr-ueberschneidung.lib.ps1')

$ErrorActionPreference = 'Stop'

try {
    $list = @(gh pr list --repo $Repo --state open --json number,title,headRefName --limit 100 | ConvertFrom-Json)
    if ($LASTEXITCODE -ne 0) { throw 'gh pr list failed.' }
    $prs = foreach ($item in $list) {
        $view = gh pr view $item.number --repo $Repo --json files | ConvertFrom-Json
        if ($LASTEXITCODE -ne 0) { throw "gh pr view $($item.number) failed." }
        [pscustomobject]@{
            Number = [int]$item.number
            Title  = $item.title
            Branch = $item.headRefName
            Files  = @($view.files | ForEach-Object { $_.path })
        }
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

$planned = @($Dateien | Where-Object { -not [string]::IsNullOrWhiteSpace($_) })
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

if ($overlaps.Count -gt 0) { exit 1 }
exit 0
