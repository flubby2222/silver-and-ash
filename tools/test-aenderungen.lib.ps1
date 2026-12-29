# Splitting of a test file into methods and the filter for false alarms of tools/test-aenderungen.ps1
# (issue #1769). Needs .claude/hooks/test-waechter.lib.ps1 dot-sourced before. Tests: tools/test-waechter.tests.ps1.
# Keep this file ASCII-only: Windows PowerShell 5.1 reads scripts without BOM as ANSI.

$script:OutsideName = '(ausserhalb der Methoden)'

# Comments, strings and char literals as blanks of the same length: their braces must not count.
function Hide-Literals([string]$text) {
    $pattern = '(?s)/\*.*?\*/|//[^\r\n]*|""".*?"""|@"(?:[^"]|"")*"|"(?:\\.|[^"\\\r\n])*"|''(?:\\.|[^''\\\r\n])'''
    return [regex]::Replace($text, $pattern, [System.Text.RegularExpressions.MatchEvaluator] { param($m) ' ' * $m.Length })
}

# Index behind the method whose parameter list starts at or after $from: the matching brace of its body, or the
# semicolon of an expression body. The length of the text if neither is found.
function Find-MethodEnd([string]$code, [int]$from) {
    $round = 0; $curly = 0; $arrow = $false
    for ($i = $from; $i -lt $code.Length; $i++) {
        $c = $code[$i]
        if ($c -eq '(' -or $c -eq '[') { $round++ }
        elseif ($c -eq ')' -or $c -eq ']') { $round-- }
        elseif ($c -eq '{') { $curly++ }
        elseif ($c -eq '}') { $curly--; if ($curly -eq 0 -and $round -eq 0 -and -not $arrow) { return $i + 1 } }
        elseif ($c -eq '=' -and $round -eq 0 -and $curly -eq 0 -and $i + 1 -lt $code.Length -and $code[$i + 1] -eq '>') { $arrow = $true }
        elseif ($c -eq ';' -and $round -eq 0 -and $curly -eq 0) { return $i + 1 }
    }
    return $code.Length
}

# Index where the member that has its header at $header begins: behind the member before it, so that its
# attributes ([Fact], [InlineData]) and comments belong to it.
function Find-MemberStart([string]$code, [int]$header) {
    $depth = 0
    for ($i = $header - 1; $i -ge 0; $i--) {
        $c = $code[$i]
        if ($c -eq ')' -or $c -eq ']') { $depth++ }
        elseif ($c -eq '(' -or $c -eq '[') { $depth-- }
        elseif ($depth -le 0 -and ($c -eq ';' -or $c -eq '{' -or $c -eq '}')) { return $i + 1 }
    }
    return 0
}

# The parts of a test file in file order, together exactly the text: every method (a test under its name, any
# other as "Name (Hilfsmethode)") and what lies between them (constants, fields).
function Get-TestParts([string]$text) {
    if (-not $text) { return @() }
    $code = Hide-Literals $text
    # "new" alone is no modifier here: a line "new Vector2(0f, 1f)," inside a table is not a method.
    $first = 'public|private|protected|internal|static|async|override|virtual|sealed|unsafe'
    $header = "(?m)^[ \t]*(?:\[[^\r\n]*\][ \t]*)*(?:(?:$first)[ \t]+)(?:(?:$first|new)[ \t]+)*" +
        '(?![^=;{}\r\n]*\b(?:class|struct|record|interface)\b)(?:\([^()\r\n]*\)[?\[\]]*[ \t]+|[^=;{}()\r\n]*?)\b(\w+)[ \t]*(?:<[^<>()\r\n]*>)?[ \t]*\('
    $found = @([regex]::Matches($code, $header))
    $depths = @(); $depth = 0; $pos = 0
    foreach ($m in $found) {
        for (; $pos -lt $m.Index; $pos++) { if ($code[$pos] -eq '{') { $depth++ } elseif ($code[$pos] -eq '}') { $depth-- } }
        $depths += $depth
    }
    # Members of the class are the outermost methods; a static local function lies deeper.
    $classDepth = ($depths | Measure-Object -Minimum).Minimum
    $parts = @(); $done = 0
    for ($k = 0; $k -lt $found.Count; $k++) {
        $m = $found[$k]
        if ($depths[$k] -ne $classDepth -or $m.Index -lt $done) { continue }
        $start = [Math]::Max($done, (Find-MemberStart $code $m.Index))
        $end = Find-MethodEnd $code ($m.Index + $m.Length - 1)
        $name = $m.Groups[1].Value
        if ($code.Substring($start, $end - $start) -notmatch '\[(Fact|Theory)\b') { $name = "$name (Hilfsmethode)" }
        if ($start -gt $done) { $parts += @{ Name = $script:OutsideName; Text = $text.Substring($done, $start - $done) } }
        $parts += @{ Name = $name; Text = $text.Substring($start, $end - $start) }
        $done = $end
    }
    if ($done -lt $text.Length) { $parts += @{ Name = $script:OutsideName; Text = $text.Substring($done) } }
    return $parts
}

# The parts by name (overloads and the pieces between the methods joined): name -> text.
function Get-TestSegments([string]$text) {
    $segments = @{}
    foreach ($p in @(Get-TestParts $text)) { $segments[$p.Name] = [string]$segments[$p.Name] + $p.Text }
    return $segments
}

# The names of the declarations in the text that read exactly like this entry (whitespace removed), comments aside.
function Get-DeclaredNames([string]$text, [string]$entry) {
    if (-not $text) { return @() }
    $plain = ($text -replace '(?s)/\*.*?\*/', '') -replace '//[^\r\n]*', ''
    return @([regex]::Matches($plain, $script:LiteralDeclaration) | Where-Object { ($_.Value -replace '\s+', '') -ceq $entry } | ForEach-Object { $_.Groups[1].Value })
}

# Has a check that uses this name gone (removed or changed) in one of these segments?
function Test-CheckLost([string]$name, [string[]]$segments, $segBefore, $segAfter) {
    $word = '(?<![A-Za-z0-9_])' + [regex]::Escape($name) + '(?![A-Za-z0-9_])'
    foreach ($s in $segments) {
        $diff = Compare-CheckLists @(Get-PlainChecks $segBefore[$s]) @(Get-PlainChecks ([string]$segAfter[$s]))
        if (@($diff.Removed | Where-Object { $_ -cmatch $word }).Count -gt 0) { return $true }
    }
    return $false
}

# The removed entries without the false alarms. A declaration (ends with ';', a check never does) is left out
# only if every method that holds it still does so as often as before AND has lost no check that uses its name;
# a declaration outside of methods only if no method at all has lost such a check. In doubt it is listed.
function Select-RealChange([string[]]$removed, $segBefore, $segAfter) {
    foreach ($r in $removed) {
        if (-not $r.EndsWith(';')) { $r; continue }
        foreach ($segment in @($segBefore.Keys)) {
            $had = @(Get-DeclaredNames $segBefore[$segment] $r)
            if ($had.Count -eq 0) { continue }
            $scope = if ($segment -eq $script:OutsideName) { @($segBefore.Keys) } else { @($segment) }
            if (@(Get-DeclaredNames ([string]$segAfter[$segment]) $r).Count -lt $had.Count -or (Test-CheckLost $had[0] $scope $segBefore $segAfter)) { $r; break }
        }
    }
}
