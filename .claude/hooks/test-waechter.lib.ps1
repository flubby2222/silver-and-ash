# Pre-filter of the test guard (see test-waechter.ps1 and tools/test-aenderungen.ps1). Costs nothing.
# Question: does a change remove or alter an EXISTING check of a test? New tests, added checks,
# renames and reformatting are not suspicious. Dot-sourced; no side effects.
# Keep this file ASCII-only: Windows PowerShell 5.1 reads scripts without BOM as ANSI.

# Marker of a check statement (compared on text without whitespace).
$script:CheckMarker = 'Assert\.|\.Should\w*\(|^Should\w*\(|Throws|Within\('
# Theory data counts as a check: a changed expected value in [InlineData] is a changed check.
$script:DataAttribute = '\[(?:InlineData|MemberData|ClassData)\((?:[^()]|\((?:[^()]|\([^()]*\))*\))*\)\]'

# Returns the check statements of a C# text as a list (whitespace removed, comments removed).
function Get-PlainChecks([string]$text) {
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

# Check statements of a text plus declarations with a literal value (const float Tol = 0.01f; var expected = 5;)
# that a check uses: moving the expected value or tolerance into a constant must not hide it.
# const/readonly declarations count when any check of the file uses the name (class-level constants);
# other declarations (var tick = 0;) only when a check of the SAME test uses it, so counters of other tests do not alarm.
function Get-CheckStatements([string]$text) {
    if (-not $text) { return @() }
    $found = New-Object System.Collections.Generic.List[string]
    foreach ($c in (Get-PlainChecks $text)) { $found.Add($c) }
    $plain = $text -replace '(?s)/\*.*?\*/', ''
    $plain = $plain -replace '//[^\r\n]*', ''
    $starts = @([regex]::Matches($plain, '\[(?:Fact|Theory)\b') | ForEach-Object { $_.Index })
    $segChecks = @{}
    foreach ($m in [regex]::Matches($plain, $script:LiteralDeclaration)) {
        $seg = -1
        for ($k = 0; $k -lt $starts.Count; $k++) { if ($starts[$k] -le $m.Index) { $seg = $k } }
        $fileWide = ($seg -lt 0) -or ($m.Value -match '^(?:const|readonly)\b') -or ($plain.Substring([Math]::Max(0, $m.Index - 20), [Math]::Min(20, $m.Index)) -match '(?:const|readonly)\s*$')
        $pool = $found
        if (-not $fileWide) {
            if (-not $segChecks.ContainsKey($seg)) {
                $end = if ($seg + 1 -lt $starts.Count) { $starts[$seg + 1] } else { $plain.Length }
                $segChecks[$seg] = @(Get-PlainChecks $plain.Substring($starts[$seg], $end - $starts[$seg]))
            }
            $pool = $segChecks[$seg]
        }
        $word = '(?<![A-Za-z0-9_])' + [regex]::Escape($m.Groups[1].Value) + '(?![A-Za-z0-9_])'
        foreach ($c in $pool) { if ($c -match $word -and $c -match $script:CheckMarker) { $found.Add(($m.Value -replace '\s+', '')); break } }
    }
    return $found.ToArray()
}

# Declaration of a name with a literal value (number, bool, string): type keyword, name, '=', literal, ';'.
$script:LiteralDeclaration = '\b(?:const|readonly|var|int|uint|long|float|double|decimal|bool|string)\s+(\w+)\s*=\s*(?:-?[0-9][0-9_.eExXfFdDmMuUlL+*/\s-]*|true|false|"[^"\r\n]*")\s*;'

# Multiset difference of two check lists (a check present twice and removed once counts as removed).
# Returns @{ Removed; Added }.
function Compare-CheckLists([string[]]$before, [string[]]$after) {
    $count = @{}
    foreach ($s in $before) { $count[$s] = 1 + [int]$count[$s] }
    $new = @{}
    foreach ($s in $after) { $new[$s] = 1 + [int]$new[$s] }
    $removed = New-Object System.Collections.Generic.List[string]
    $added = New-Object System.Collections.Generic.List[string]
    foreach ($k in $count.Keys) { for ($i = [int]$new[$k]; $i -lt $count[$k]; $i++) { $removed.Add($k) } }
    foreach ($k in $new.Keys) { for ($i = [int]$count[$k]; $i -lt $new[$k]; $i++) { $added.Add($k) } }
    return @{ Removed = $removed.ToArray(); Added = $added.ToArray() }
}

function Get-TestCount([string]$text) { return [regex]::Matches($text, '\[(Fact|Theory)\b').Count }

# Returns @{ Suspicious; Removed = checks that were in 'before' and are gone or changed;
# Added = checks that are new; Reason }.
# A change that removes tests is not judged here: guard-edit.ps1 blocks it already.
function Test-WeakenedChecks([string]$before, [string]$after) {
    $result = @{ Suspicious = $false; Removed = @(); Added = @(); Reason = '' }
    if ((Get-TestCount $after) -lt (Get-TestCount $before)) { $result.Reason = 'removes tests (guard-edit.ps1 blocks)'; return $result }
    $diff = Compare-CheckLists @(Get-CheckStatements $before) @(Get-CheckStatements $after)
    $removed = $diff.Removed
    $added = $diff.Added
    $result.Removed = $removed
    $result.Added = $added
    if ($removed.Count -gt 0) { $result.Suspicious = $true; $result.Reason = "$($removed.Count) existing check(s) changed or removed" }
    return $result
}
