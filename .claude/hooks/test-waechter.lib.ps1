# Pre-filter of the test guard (see test-waechter.ps1 and tools/test-aenderungen.ps1). Costs nothing.
# Question: does a change remove or alter an EXISTING check of a test? New tests, added checks,
# renames and reformatting are not suspicious. Dot-sourced; no side effects.
# Keep this file ASCII-only: Windows PowerShell 5.1 reads scripts without BOM as ANSI.

# Marker of a check statement (compared on text without whitespace).
$script:CheckMarker = 'Assert\.|\.Should\w*\(|^Should\w*\(|Throws|Within\('
# Theory data counts as a check: a changed expected value in [InlineData] is a changed check.
$script:DataAttribute = '\[(?:InlineData|MemberData|ClassData)\((?:[^()]|\((?:[^()]|\([^()]*\))*\))*\)\]'

# Returns the check statements of a C# text as a list (whitespace removed, comments removed).
function Get-CheckStatements([string]$text) {
    if (-not $text) { return @() }
    $t = $text -replace '(?s)/\*.*?\*/', ''
    $t = $t -replace '//[^\r\n]*', ''
    $t = $t -replace '\s+', ''
    $found = New-Object System.Collections.Generic.List[string]
    foreach ($m in [regex]::Matches($t, $script:DataAttribute)) { $found.Add($m.Value) }
    $t = [regex]::Replace($t, $script:DataAttribute, ';')
    # Method headers (void/Task name(params){) are cut out: a rename must not glue to the first check of the body.
    $t = [regex]::Replace($t, '(?:void|Task)\w+\([^()]*\)\{', ';')
    foreach ($raw in ($t -split ';')) {
        $piece = $raw.TrimStart('{', '}')
        if ($piece -and $piece -match $script:CheckMarker) { $found.Add($piece) }
    }
    # Callers wrap the call in @(...): PowerShell unrolls the array, an empty one becomes nothing.
    return $found.ToArray()
}

function Get-TestCount([string]$text) { return [regex]::Matches($text, '\[(Fact|Theory)\b').Count }

# Returns @{ Suspicious; Removed = checks that were in 'before' and are gone or changed;
# Added = checks that are new; Reason }.
# A change that removes tests is not judged here: guard-edit.ps1 blocks it already.
function Test-WeakenedChecks([string]$before, [string]$after) {
    $result = @{ Suspicious = $false; Removed = @(); Added = @(); Reason = '' }
    if ((Get-TestCount $after) -lt (Get-TestCount $before)) { $result.Reason = 'removes tests (guard-edit.ps1 blocks)'; return $result }
    $count = @{}
    foreach ($s in (Get-CheckStatements $before)) { $count[$s] = 1 + [int]$count[$s] }
    $new = @{}
    foreach ($s in (Get-CheckStatements $after)) { $new[$s] = 1 + [int]$new[$s] }
    $removed = New-Object System.Collections.Generic.List[string]
    $added = New-Object System.Collections.Generic.List[string]
    foreach ($k in $count.Keys) { for ($i = [int]$new[$k]; $i -lt $count[$k]; $i++) { $removed.Add($k) } }
    foreach ($k in $new.Keys) { for ($i = [int]$count[$k]; $i -lt $new[$k]; $i++) { $added.Add($k) } }
    $result.Removed = $removed.ToArray()
    $result.Added = $added.ToArray()
    if ($removed.Count -gt 0) { $result.Suspicious = $true; $result.Reason = "$($removed.Count) existing check(s) changed or removed" }
    return $result
}
