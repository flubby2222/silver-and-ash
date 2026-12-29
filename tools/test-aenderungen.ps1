# Lists every changed or removed check (Assert, expected value, tolerance, InlineData) in EXISTING tests
# of a branch (net for the Bash/PowerShell detour past the edit hook; issue #1143). New tests and added
# checks are not listed. Used by reviewer and tester.
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\test-aenderungen.ps1 -Base origin/main [-Head <branch>]
# Compares the merge base of -Base and -Head with -Head (like the three-dot diff of a pull request).
# Output: file, test, before, after. Exit code 0 always; nothing printed (except one line) means no change.
# A check in a helper method is listed under the helper method, not under the test before it, and a literal
# declaration (var i = 0;) that still stands unchanged in its method is not listed as a change (issue #1769).
# Keep this file ASCII-only: Windows PowerShell 5.1 reads scripts without BOM as ANSI.
param(
    [string]$Base = 'origin/main',
    [string]$Head = 'HEAD',
    [string]$Repo = ''
)

$ErrorActionPreference = 'Stop'
if (-not $Repo) { $Repo = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path) }
. (Join-Path $Repo '.claude/hooks/test-waechter.lib.ps1')

function Git-Text([string[]]$gitArgs) { return ((& git -C $Repo @gitArgs 2>$null) -join "`n") }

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

# Splits a test file by method: name -> text. A test is listed by its name, any other method as
# "Name (Hilfsmethode)", everything outside of methods (constants, fields) as one segment.
function Get-TestSegments([string]$text) {
    $segments = @{}
    if (-not $text) { return $segments }
    $code = Hide-Literals $text
    $header = '(?m)^[ \t]*(?:\[[^\r\n]*\][ \t]*)*(?:(?:public|private|protected|internal|static|async|override|virtual|sealed|new|unsafe)[ \t]+)+' +
        '(?![^=;{}\r\n]*\b(?:class|struct|record|interface)\b)(?:\([^()\r\n]*\)[?\[\]]*[ \t]+|[^=;{}()\r\n]*?)\b(\w+)[ \t]*(?:<[^<>()\r\n]*>)?[ \t]*\('
    $found = @([regex]::Matches($code, $header))
    $depths = @(); $depth = 0; $pos = 0
    foreach ($m in $found) {
        for (; $pos -lt $m.Index; $pos++) { if ($code[$pos] -eq '{') { $depth++ } elseif ($code[$pos] -eq '}') { $depth-- } }
        $depths += $depth
    }
    # Members of the class are the outermost methods; a static local function lies deeper.
    $classDepth = ($depths | Measure-Object -Minimum).Minimum
    $done = 0; $outside = ''
    for ($k = 0; $k -lt $found.Count; $k++) {
        if ($depths[$k] -ne $classDepth) { continue }
        $m = $found[$k]
        $start = [Math]::Max($done, (Find-MemberStart $code $m.Index))
        $end = Find-MethodEnd $code ($m.Index + $m.Length - 1)
        $body = $text.Substring($start, $end - $start)
        $name = $m.Groups[1].Value
        if ($code.Substring($start, $end - $start) -notmatch '\[(Fact|Theory)\b') { $name = "$name (Hilfsmethode)" }
        $segments[$name] = [string]$segments[$name] + $body
        $outside += $text.Substring($done, $start - $done)
        $done = $end
    }
    $segments['(ausserhalb der Methoden)'] = $outside + $text.Substring($done)
    return $segments
}

# How often the text declares exactly this (whitespace removed), comments aside.
function Measure-Declaration([string]$text, [string]$entry) {
    if (-not $text) { return 0 }
    $plain = ($text -replace '(?s)/\*.*?\*/', '') -replace '//[^\r\n]*', ''
    return @([regex]::Matches($plain, $script:LiteralDeclaration) | Where-Object { ($_.Value -replace '\s+', '') -ceq $entry }).Count
}

# The removed entries without the false alarms: a declaration (ends with ';', a check never does) that every
# method still holds as often as before has not changed; only the checks around it have moved (issue #1769).
function Select-RealChange([string[]]$removed, $segBefore, $segAfter) {
    foreach ($r in $removed) {
        if (-not $r.EndsWith(';')) { $r; continue }
        foreach ($name in $segBefore.Keys) {
            $had = Measure-Declaration $segBefore[$name] $r
            if ($had -gt 0 -and (Measure-Declaration ([string]$segAfter[$name]) $r) -lt $had) { $r; break }
        }
    }
}

$mergeBase = (Git-Text @('merge-base', $Base, $Head)).Trim()
if (-not $mergeBase) { Write-Error "no merge base for $Base and $Head"; exit 1 }
# Modified (M), renamed (R, old path = before) and deleted (D, nothing after) files count.
$entries = @()
foreach ($line in ((Git-Text @('diff', '--name-status', '--diff-filter=MRD', $mergeBase, $Head)) -split "`n")) {
    if (-not $line.Trim()) { continue }
    $parts = $line -split "`t"
    $status = $parts[0].Substring(0, 1)
    $oldPath = $parts[1]
    $newPath = if ($status -eq 'R') { $parts[2] } else { $parts[1] }
    if ($oldPath -notmatch '(?i)(^|/)tests/.+\.cs$' -and $newPath -notmatch '(?i)(^|/)tests/.+\.cs$') { continue }
    $entries += @{ Status = $status; Old = $oldPath; New = $newPath }
}

$reported = 0
$suspiciousFiles = 0
foreach ($e in $entries) {
    $before = Git-Text @('show', "${mergeBase}:$($e.Old)")
    $after = if ($e.Status -eq 'D') { '' } else { Git-Text @('show', "${Head}:$($e.New)") }
    $label = if ($e.Status -eq 'D') { "$($e.Old) (geloescht)" } elseif ($e.Status -eq 'R') { "$($e.New) (umbenannt aus $($e.Old))" } else { $e.New }
    # Whole-file comparison with multisets (like the hook): a check present twice and removed once counts.
    $fileDiff = Compare-CheckLists @(Get-CheckStatements $before) @(Get-CheckStatements $after)
    if ($fileDiff.Removed.Count -eq 0) { continue }
    $segBefore = Get-TestSegments $before
    $segAfter = Get-TestSegments $after
    $left = New-Object System.Collections.Generic.List[string]
    foreach ($r in @(Select-RealChange $fileDiff.Removed $segBefore $segAfter)) { $left.Add($r) }
    if ($left.Count -eq 0) { continue }
    $suspiciousFiles++
    foreach ($name in ($segBefore.Keys | Sort-Object)) {
        $cb = @(Get-CheckStatements $segBefore[$name])
        $ca = if ($segAfter.ContainsKey($name)) { @(Get-CheckStatements $segAfter[$name]) } else { @() }
        $seg = Compare-CheckLists $cb $ca
        $gone = @(Select-RealChange $seg.Removed $segBefore $segAfter)
        if ($gone.Count -eq 0) { continue }
        $reported++
        Write-Output "Datei: $label"
        Write-Output "Test:  $name"
        foreach ($g in $gone) { Write-Output "  vorher:  $g"; [void]$left.Remove($g) }
        if ($seg.Added.Count -eq 0) { Write-Output '  nachher: (entfernt)' }
        foreach ($n in $seg.Added) { Write-Output "  nachher: $n" }
    }
    # Fallback: removed checks that no segment accounts for (moved between tests, duplicate names, deleted file).
    if ($left.Count -gt 0) {
        $reported++
        Write-Output "Datei: $label"
        Write-Output 'Test:  (keinem Test eindeutig zuzuordnen)'
        foreach ($g in $left) { Write-Output "  vorher:  $g" }
        foreach ($n in $fileDiff.Added) { Write-Output "  nachher (neu in der Datei): $n" }
    }
}
if ($reported -eq 0 -and $suspiciousFiles -eq 0) { Write-Output "Keine geaenderte oder entfernte Pruefung in bestehenden Tests ($Base...$Head)." }
exit 0
