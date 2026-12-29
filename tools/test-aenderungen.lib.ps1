# Splitting of a test file into methods, the comparison of one file method by method and the filter for false
# alarms of tools/test-aenderungen.ps1 (issues #1769, #1787). Needs .claude/hooks/test-waechter.lib.ps1
# dot-sourced before. Tests: tools/test-waechter.tests.ps1.
# Keep this file ASCII-only: Windows PowerShell 5.1 reads scripts without BOM as ANSI.

$script:OutsideName = '(ausserhalb der Methoden)'
$script:CommentOrLiteral = '(?s)/\*.*?\*/|//[^\r\n]*|""".*?"""|@"(?:[^"]|"")*"|"(?:\\.|[^"\\\r\n])*"|''(?:\\.|[^''\\\r\n])'''

# Comments, strings and char literals as blanks of the same length: their braces must not count.
function Hide-Literals([string]$text) {
    return [regex]::Replace($text, $script:CommentOrLiteral, [System.Text.RegularExpressions.MatchEvaluator] { param($m) ' ' * $m.Length })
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

# The parameter list that opens at $open, on one line.
function Get-ParameterList([string]$text, [string]$code, [int]$open) {
    $depth = 0
    for ($i = $open; $i -lt $code.Length; $i++) {
        if ($code[$i] -eq '(') { $depth++ }
        elseif ($code[$i] -eq ')') { $depth--; if ($depth -eq 0) { return $text.Substring($open, $i - $open + 1) -replace '\s+', ' ' } }
    }
    return ''
}

# The parts of a test file in file order, together exactly the text: every method (a test under its name, any
# other as "Name (Hilfsmethode)") and what lies between them (constants, fields). Id is the name with type and
# parameter list, for methods that share their name.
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
    $types = @([regex]::Matches($code, '\b(?:class|struct|record)[ \t]+(\w+)'))
    # Members of the class are the outermost methods; a static local function lies deeper.
    $classDepth = ($depths | Measure-Object -Minimum).Minimum
    $parts = @(); $done = 0
    for ($k = 0; $k -lt $found.Count; $k++) {
        $m = $found[$k]
        if ($depths[$k] -ne $classDepth -or $m.Index -lt $done) { continue }
        $start = [Math]::Max($done, (Find-MemberStart $code $m.Index))
        $end = Find-MethodEnd $code ($m.Index + $m.Length - 1)
        $name = $m.Groups[1].Value
        $kind = if ($code.Substring($start, $end - $start) -notmatch '\[(Fact|Theory)\b') { ' (Hilfsmethode)' } else { '' }
        $type = @($types | Where-Object { $_.Index -lt $m.Index + $m.Length } | ForEach-Object { $_.Groups[1].Value })[-1]
        $id = "$type.$name$(Get-ParameterList $text $code ($m.Index + $m.Length - 1))$kind"
        if ($start -gt $done) { $parts += @{ Name = $script:OutsideName; Id = $script:OutsideName; Text = $text.Substring($done, $start - $done) } }
        $parts += @{ Name = "$name$kind"; Id = $id; Text = $text.Substring($start, $end - $start) }
        $done = $end
    }
    if ($done -lt $text.Length) { $parts += @{ Name = $script:OutsideName; Id = $script:OutsideName; Text = $text.Substring($done) } }
    return $parts
}

# Names that more than one method of the file has (overloads, two classes with the same test).
function Get-RepeatedNames($parts) {
    return @($parts | Where-Object { $_.Name -ne $script:OutsideName } | Group-Object { $_.Name } -CaseSensitive |
        Where-Object { $_.Count -gt 1 } | ForEach-Object { $_.Name })
}

# The parts by name: name -> text, the pieces between the methods joined. A name in $qualify is keyed by its Id,
# so that a check cannot move unseen between two methods of the same name.
function Get-TestSegments($parts, [string[]]$qualify = @()) {
    $segments = New-Object System.Collections.Hashtable
    foreach ($p in @($parts)) {
        $key = if ($qualify -ccontains $p.Name) { $p.Id } else { $p.Name }
        $segments[$key] = [string]$segments[$key] + $p.Text
    }
    return $segments
}

# A method without its own name and without comments: equal for a method that was only renamed.
function Get-Shape([string]$text, [string]$key) {
    $name = $key -replace ' \(Hilfsmethode\)$', '' -replace '\(.*\)$', '' -replace '^.*\.', ''
    $code = [regex]::Replace($text, $script:CommentOrLiteral, [System.Text.RegularExpressions.MatchEvaluator] { param($m) if ($m.Value.StartsWith('/')) { '' } else { $m.Value } })
    $header = [regex]('(?<![\w.])' + [regex]::Escape($name) + '(?=\s*[<(])')
    return (@($header.Replace($code, '#', 1) -split "`n" | ForEach-Object { $_.Trim() } | Where-Object { $_ }) -join "`n")
}

# A method that only got another name keeps its place: its old text is keyed by the new name.
function Resolve-Renames($segBefore, $segAfter) {
    $fresh = @($segAfter.Keys | Where-Object { -not $segBefore.ContainsKey($_) } | Sort-Object)
    foreach ($old in @($segBefore.Keys | Where-Object { -not $segAfter.ContainsKey($_) } | Sort-Object)) {
        $shape = Get-Shape $segBefore[$old] $old
        foreach ($new in $fresh) {
            if ($segBefore.ContainsKey($new) -or (Get-Shape $segAfter[$new] $new) -cne $shape) { continue }
            $segBefore[$new] = $segBefore[$old]
            $segBefore.Remove($old)
            break
        }
    }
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

# Declarations outside of the methods (class constants, fields) that a check of the old file uses and that are
# gone there. A new local constant with the same text must not make up for them.
function Get-LostSharedDeclarations([string]$outsideBefore, [string]$outsideAfter, [string]$before) {
    $plain = ($outsideBefore -replace '(?s)/\*.*?\*/', '') -replace '//[^\r\n]*', ''
    $entries = @([regex]::Matches($plain, $script:LiteralDeclaration) | ForEach-Object { $_.Value -replace '\s+', '' } | Select-Object -Unique)
    if ($entries.Count -eq 0) { return @() }
    $checks = @(Get-PlainChecks $before)
    foreach ($entry in $entries) {
        $had = @(Get-DeclaredNames $outsideBefore $entry)
        if (@(Get-DeclaredNames $outsideAfter $entry).Count -ge $had.Count) { continue }
        $word = '(?<![A-Za-z0-9_])' + [regex]::Escape($had[0]) + '(?![A-Za-z0-9_])'
        if (@($checks | Where-Object { $_ -cmatch $word }).Count -gt 0) { $entry }
    }
}

# The line that names the other methods in which a removed check is new, nothing if there is none.
function Format-NewPlace([string]$check, [string]$key, [string[]]$keys, $diffs) {
    $now = @($keys | Where-Object { $_ -cne $key -and $_ -cne $script:OutsideName -and $diffs.ContainsKey($_) -and $diffs[$_].Added -ccontains $check })
    $more = if ($now.Count -gt 3) { " (und $($now.Count - 3) weitere)" } else { '' }
    if ($now.Count -gt 0) { "  jetzt in: $(@($now | Select-Object -First 3) -join ', ')$more" }
}

# The report lines for one test file, nothing if no check was changed or removed. Compared method by method: a
# check that leaves a method is listed even if the same text is new in another one, which is then named.
function Get-FileReport([string]$before, [string]$after, [string]$label) {
    if ($before -ceq $after) { return }
    $partsBefore = @(Get-TestParts $before)
    $partsAfter = @(Get-TestParts $after)
    $qualify = @(Get-RepeatedNames $partsBefore) + @(Get-RepeatedNames $partsAfter)
    $segBefore = Get-TestSegments $partsBefore $qualify
    $segAfter = Get-TestSegments $partsAfter $qualify
    Resolve-Renames $segBefore $segAfter
    # What every changed method loses and gains; an unchanged one does neither.
    $keys = @(@($segBefore.Keys) + @($segAfter.Keys) | Sort-Object -CaseSensitive -Unique)
    $diffs = New-Object System.Collections.Hashtable
    foreach ($key in $keys) {
        if ([string]$segBefore[$key] -ceq [string]$segAfter[$key]) { continue }
        $diffs[$key] = Compare-CheckLists @(Get-CheckStatements ([string]$segBefore[$key])) @(Get-CheckStatements ([string]$segAfter[$key]))
    }
    # The comparison of the whole file catches what no method accounts for (deleted class constant, deleted file).
    $fileDiff = Compare-CheckLists @(Get-CheckStatements $before) @(Get-CheckStatements $after)
    $left = New-Object System.Collections.Generic.List[string]
    foreach ($r in @(Select-RealChange $fileDiff.Removed $segBefore $segAfter)) { $left.Add($r) }
    foreach ($key in $keys) {
        if (-not $diffs.ContainsKey($key)) { continue }
        $gone = @(Select-RealChange $diffs[$key].Removed $segBefore $segAfter)
        if ($gone.Count -eq 0) { continue }
        "Datei: $label"
        "Test:  $key"
        foreach ($g in $gone) {
            "  vorher:  $g"
            [void]$left.Remove($g)
            Format-NewPlace $g $key $keys $diffs
        }
        if ($diffs[$key].Added.Count -eq 0) { '  nachher: (entfernt)' }
        foreach ($n in $diffs[$key].Added) { "  nachher: $n" }
    }
    # A class constant has no method: it would be lost unseen if a new local one holds the same text.
    $outside = $script:OutsideName
    foreach ($s in @(Get-LostSharedDeclarations ([string]$segBefore[$outside]) ([string]$segAfter[$outside]) $before)) {
        if (-not $left.Contains($s)) { $left.Add($s) }
    }
    if ($left.Count -gt 0) {
        "Datei: $label"
        'Test:  (keinem Test eindeutig zuzuordnen)'
        foreach ($g in $left) { "  vorher:  $g"; Format-NewPlace $g $outside $keys $diffs }
        foreach ($n in $fileDiff.Added) { "  nachher (neu in der Datei): $n" }
    }
}
