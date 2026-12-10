# The comparison used by pr-ueberschneidung.ps1, in its own file so it can be tested
# (tools/pr-ueberschneidung.tests.ps1) with fixed input and without GitHub.
# Keep this file ASCII-only.
#
# A "pull request" here is an object with Number (int), Title (string) and Files (string[],
# paths as GitHub reports them). Paths are compared exactly and case-sensitively (git
# treats A.cs and a.cs as two files), in Get-FileOverlaps and in Get-PlannedHits alike.

# gh pr list stops at this many pull requests (the --limit the script passes).
$PrListLimit = 100

function ConvertFrom-PrListJson {
    # JSON text of "gh pr list --json number,title,headRefName" -> objects with Number,
    # Title, Branch. Windows PowerShell 5.1 prints a JSON array as ONE object, so the
    # double parentheses are needed; @(... | ConvertFrom-Json) would wrap the whole list.
    # Invalid JSON throws.
    param([string]$Json)
    if ([string]::IsNullOrWhiteSpace($Json)) { return @() }
    $parsed = @(($Json | ConvertFrom-Json))
    $result = foreach ($item in $parsed) {
        [pscustomobject]@{ Number = [int]$item.number; Title = [string]$item.title; Branch = [string]$item.headRefName }
    }
    return @($result)
}

function ConvertFrom-ChangedFilesJson {
    # JSON text of "gh pr view --json changedFiles" -> the number GitHub reports.
    param([string]$Json)
    return [int](($Json | ConvertFrom-Json).changedFiles)
}

function Test-FileListComplete {
    # True if the list holds at least as many distinct paths as GitHub reports for the PR.
    param([string[]]$Files, [int]$Reported)
    return (@($Files | Sort-Object -Unique -CaseSensitive).Count -ge $Reported)
}

function Get-FileOverlaps {
    # Returns one object per file that occurs in more than one pull request:
    # Path and Numbers (sorted pull request numbers). Sorted by path.
    param([object[]]$PullRequests)
    $byFile = New-Object System.Collections.Hashtable ([System.StringComparer]::Ordinal)
    foreach ($pr in @($PullRequests)) {
        foreach ($file in @($pr.Files | Sort-Object -Unique -CaseSensitive)) {
            if (-not $byFile.ContainsKey($file)) { $byFile[$file] = New-Object System.Collections.ArrayList }
            [void]$byFile[$file].Add([int]$pr.Number)
        }
    }
    $result = foreach ($path in ($byFile.Keys | Sort-Object { $_ } -CaseSensitive)) {
        $numbers = @($byFile[$path] | Sort-Object -Unique)
        if ($numbers.Count -gt 1) { [pscustomobject]@{ Path = $path; Numbers = $numbers } }
    }
    return @($result)
}

function Get-PlannedHits {
    # Returns one object per planned path or pattern ('*' matches any characters, also '/')
    # that is touched by at least one pull request: Pattern, Numbers, Paths (matching files).
    param([object[]]$PullRequests, [string[]]$Planned)
    $result = foreach ($pattern in @($Planned)) {
        if ([string]::IsNullOrWhiteSpace($pattern)) { continue }
        $normal = $pattern.Trim().Replace('\', '/')
        $regex = '^' + (($normal -split '\*' | ForEach-Object { [regex]::Escape($_) }) -join '.*') + '$'
        $numbers = New-Object System.Collections.ArrayList
        $paths = New-Object System.Collections.ArrayList
        foreach ($pr in @($PullRequests)) {
            foreach ($file in @($pr.Files)) {
                if ($file -cmatch $regex) {
                    if (-not $numbers.Contains([int]$pr.Number)) { [void]$numbers.Add([int]$pr.Number) }
                    if (-not $paths.Contains($file)) { [void]$paths.Add($file) }
                }
            }
        }
        if ($numbers.Count -gt 0) {
            [pscustomobject]@{
                Pattern = $normal
                Numbers = @($numbers | Sort-Object)
                Paths   = @($paths | Sort-Object { $_ } -CaseSensitive)
            }
        }
    }
    return @($result)
}
