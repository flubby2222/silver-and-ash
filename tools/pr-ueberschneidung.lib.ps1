# The comparison used by pr-ueberschneidung.ps1, in its own file so it can be tested
# (tools/pr-ueberschneidung.tests.ps1) with fixed input and without GitHub.
# Keep this file ASCII-only.
#
# A "pull request" here is an object with Number (int), Title (string) and Files (string[],
# paths as GitHub reports them). Paths are compared exactly and case-sensitively.

function Get-FileOverlaps {
    # Returns one object per file that occurs in more than one pull request:
    # Path and Numbers (sorted pull request numbers). Sorted by path.
    param([object[]]$PullRequests)
    $byFile = @{}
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
