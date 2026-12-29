# Tests for stryker.lib.ps1 (patterns, no-match error, line ranges to spans); no Stryker, no dotnet.
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/stryker.tests.ps1
#
# Exit code 0 = all passed, 1 = at least one failed. Keep this file ASCII-only.

. (Join-Path $PSScriptRoot 'temp-umlenken.ps1')   # temp files go to tmp\t of this worktree (#1563)
. (Join-Path $PSScriptRoot 'stryker.lib.ps1')

$script:failed = 0
function Check([string]$name, [bool]$condition) {
    if ($condition) { "ok    $name" } else { "FAIL  $name"; $script:failed++ }
}
function Throws([scriptblock]$code) { try { & $code | Out-Null; return $false } catch { return $true } }

# --- Bare file name becomes a glob; real patterns stay as they are.
Check 'bare name gets **/' ((Resolve-StrykerMuster 'Player.cs') -eq '**/Player.cs')
Check 'glob stays' ((Resolve-StrykerMuster '**/Physics/**') -eq '**/Physics/**')
Check 'path with slash stays' ((Resolve-StrykerMuster 'Gameplay/Player.cs') -eq 'Gameplay/Player.cs')
Check 'span pattern stays' ((Resolve-StrykerMuster 'Player.cs{1..5}') -eq 'Player.cs{1..5}')
Check 'exclusion stays' ((Resolve-StrykerMuster '!Player.cs') -eq '!Player.cs')

# --- No-match error against a fake source tree.
$root = Join-Path ([IO.Path]::GetTempPath()) ('stryker-tests-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path (Join-Path $root 'Gameplay') -Force | Out-Null
New-Item -ItemType Directory -Path (Join-Path $root 'Physics') -Force | Out-Null
New-Item -ItemType Directory -Path (Join-Path $root 'obj') -Force | Out-Null
Set-Content -LiteralPath (Join-Path $root 'Gameplay/Player.cs') -Value 'x'
Set-Content -LiteralPath (Join-Path $root 'Physics/Door.cs') -Value 'x'
Set-Content -LiteralPath (Join-Path $root 'Physics/Player.cs') -Value 'x'
Set-Content -LiteralPath (Join-Path $root 'obj/Gen.cs') -Value 'x'
try {
    Check 'pattern hits one file' ((Find-StrykerDateien '**/Door.cs' $root).Count -eq 1)
    Check 'bare name hits both Player.cs' ((Find-StrykerDateien (Resolve-StrykerMuster 'Player.cs') $root).Count -eq 2)
    Check 'folder glob hits' ((Find-StrykerDateien '**/Physics/**' $root).Count -eq 2)
    Check 'path pattern hits only that one' ((Find-StrykerDateien '**/Gameplay/Player.cs' $root).Count -eq 1)
    Check 'span suffix is ignored for matching' ((Find-StrykerDateien '**/Door.cs{1..5}{9..12}' $root).Count -eq 1)
    Check 'obj is not searched' ((Find-StrykerDateien '**/Gen.cs' $root).Count -eq 0)
    Check 'matching pattern does not throw' (-not (Throws { Assert-StrykerMusterTrifft '**/Door.cs' $root }))
    Check 'no match throws' (Throws { Assert-StrykerMusterTrifft '**/Nope.cs' $root })
    Check 'no match message names the pattern' ((& { try { Assert-StrykerMusterTrifft '**/Nope.cs' $root } catch { $_.Exception.Message } }) -like "*'**/Nope.cs'*")
    Check 'one file for line range: unique name ok' ((Find-StrykerEineDatei '**/Door.cs' $root) -like '*Door.cs')
    Check 'one file for line range: ambiguous name throws' (Throws { Find-StrykerEineDatei '**/Player.cs' $root })
    Check 'one file for line range: no match throws' (Throws { Find-StrykerEineDatei '**/Nope.cs' $root })
}
finally { Remove-Item -LiteralPath $root -Recurse -Force }

# --- Line range text.
$r = ConvertFrom-ZeilenBereiche '10-20,30'
Check 'ranges: two parsed' ($r.Count -eq 2 -and $r[0][0] -eq 10 -and $r[0][1] -eq 20 -and $r[1][0] -eq 30 -and $r[1][1] -eq 30)
Check 'ranges: garbage throws' (Throws { ConvertFrom-ZeilenBereiche 'abc' })
Check 'ranges: end before start throws' (Throws { ConvertFrom-ZeilenBereiche '20-10' })
Check 'ranges: line 0 throws' (Throws { ConvertFrom-ZeilenBereiche '0-5' })

# --- Lines to character spans (CRLF counts two characters; the span ends before the line break).
$text = "aaa`r`nbbbb`r`ncc`r`ndddd`r`n"   # offsets: a 0-2, CRLF 3-4, b 5-8, CRLF 9-10, c 11-12, CRLF 13-14, d 15-18, CRLF 19-20
$s = ConvertTo-StrykerSpannen $text @(, @(2, 2))
Check 'span: line 2 alone' ($s.Count -eq 1 -and $s[0][0] -eq 5 -and $s[0][1] -eq 9)
$s = ConvertTo-StrykerSpannen $text @(, @(1, 1))
Check 'span: line 1 alone' ($s[0][0] -eq 0 -and $s[0][1] -eq 3)
$s = ConvertTo-StrykerSpannen $text @(, @(2, 3))
Check 'span: lines 2 to 3' ($s[0][0] -eq 5 -and $s[0][1] -eq 13)
$s = ConvertTo-StrykerSpannen $text @(@(1, 1), @(4, 4))
Check 'span: two separate lines give two spans' ($s.Count -eq 2 -and $s[1][0] -eq 15 -and $s[1][1] -eq 19)
$s = ConvertTo-StrykerSpannen $text @(@(1, 2), @(3, 3))
Check 'span: touching ranges are merged' ($s.Count -eq 1 -and $s[0][0] -eq 0 -and $s[0][1] -eq 13)
$s = ConvertTo-StrykerSpannen $text @(, @(4, 99))
Check 'span: end beyond file is cut exactly before the last line break' ($s[0][0] -eq 15 -and $s[0][1] -eq 19)
$s = ConvertTo-StrykerSpannen $text @(, @(50, 60))
Check 'span: range behind the file gives no span' ($s.Count -eq 0)
$s = ConvertTo-StrykerSpannen "x`ny" @(, @(1, 2))
Check 'span: LF only, no trailing break' ($s[0][0] -eq 0 -and $s[0][1] -eq 3)
$mixed = "a`nb`r`nc"   # LF only after line 1, CRLF after line 2: a 0, LF 1, b 2, CR 3, LF 4, c 5
$s = ConvertTo-StrykerSpannen $mixed @(, @(1, 1))
Check 'span: LF line ends before the LF' ($s[0][0] -eq 0 -and $s[0][1] -eq 1)
$s = ConvertTo-StrykerSpannen $mixed @(, @(2, 2))
Check 'span: CRLF line ends before the CR (CR is stripped)' ($s[0][0] -eq 2 -and $s[0][1] -eq 3)
$s = ConvertTo-StrykerSpannen $text @(@(1, 4), @(2, 3))
Check 'span: a range inside another keeps the outer end' ($s.Count -eq 1 -and $s[0][0] -eq 0 -and $s[0][1] -eq 19)
$s = ConvertTo-StrykerSpannen $text @(@(4, 4), @(1, 1))
Check 'span: unsorted ranges are sorted' ($s.Count -eq 2 -and $s[0][0] -eq 0 -and $s[1][0] -eq 15)
Check 'pattern: file plus spans' ((New-StrykerZeilenMuster 'Player.cs' $text @(@(1, 1), @(4, 4))) -eq '**/Player.cs{0..3}{15..19}')
Check 'pattern: range behind the file throws' (Throws { New-StrykerZeilenMuster 'Player.cs' $text @(, @(50, 60)) })

# --- Changed lines from a diff.
$diff = @(
    'diff --git a/src/SilverAndAsh.Core/Gameplay/Player.cs b/src/SilverAndAsh.Core/Gameplay/Player.cs',
    '--- a/src/SilverAndAsh.Core/Gameplay/Player.cs',
    '+++ b/src/SilverAndAsh.Core/Gameplay/Player.cs',
    '@@ -10,2 +10,3 @@ class Player',
    '@@ -40 +41 @@',
    '@@ -50,3 +52,0 @@ deleted only',
    'diff --git a/src/SilverAndAsh.Core/Gone.cs b/src/SilverAndAsh.Core/Gone.cs',
    '--- a/src/SilverAndAsh.Core/Gone.cs',
    '+++ /dev/null',
    '@@ -1,5 +0,0 @@',
    'diff --git a/src/SilverAndAsh.Core/New.cs b/src/SilverAndAsh.Core/New.cs',
    '--- /dev/null',
    '+++ b/src/SilverAndAsh.Core/New.cs',
    '@@ -0,0 +1,7 @@'
)
$c = Get-GeaenderteBereiche $diff
Check 'diff: two files with additions' ($c.Count -eq 2)
$p = $c['src/SilverAndAsh.Core/Gameplay/Player.cs']
Check 'diff: counted range and single line' ($p.Count -eq 2 -and $p[0][0] -eq 10 -and $p[0][1] -eq 12 -and $p[1][0] -eq 41 -and $p[1][1] -eq 41)
Check 'diff: pure deletion is skipped' (-not $c.Contains('src/SilverAndAsh.Core/Gone.cs') -and $p.Count -eq 2)
Check 'diff: new file is whole' ($c['src/SilverAndAsh.Core/New.cs'][0][0] -eq 1 -and $c['src/SilverAndAsh.Core/New.cs'][0][1] -eq 7)
$tabName = Get-GeaenderteBereiche @("+++ b/src/SilverAndAsh.Core/Mit Leer.cs`t", '@@ -1 +1 @@')
Check 'diff: the TAB git appends to names with spaces is cut off' ($tabName.Contains('src/SilverAndAsh.Core/Mit Leer.cs'))
Check 'diff: empty diff gives nothing' ((Get-GeaenderteBereiche @()).Count -eq 0)

# --- The script itself with -Trocken (prints the Stryker arguments, starts nothing).
$script1 = Join-Path $PSScriptRoot 'stryker.ps1'
function Invoke-Trocken([string[]]$extra) {
    $o = & powershell -NoProfile -ExecutionPolicy Bypass -File $script1 @extra -Trocken 2>&1 | Out-String
    return @{ Code = $LASTEXITCODE; Text = $o }
}
$t = Invoke-Trocken @('-Mutate', 'ActionPriority.cs')
Check 'script: bare name becomes a glob in -m' ($t.Code -eq 0 -and $t.Text -match '-m \*\*/ActionPriority\.cs(\s|$)')
$t = Invoke-Trocken @('-Mutate', 'GibtEsNicht.cs')
Check 'script: pattern without a file aborts with a message' ($t.Code -ne 0 -and $t.Text -match 'trifft keine Datei' -and $t.Text -notmatch '-m ')
$t = Invoke-Trocken @('-Zeilen', 'ActionPriority.cs:55-65')
Check 'script: -Zeilen builds a span pattern' ($t.Code -eq 0 -and $t.Text -match '-m \*\*/ActionPriority\.cs\{\d+\.\.\d+\}')
$t = Invoke-Trocken @('-Zeilen', 'ActionPriority.cs')
Check 'script: -Zeilen without a range aborts' ($t.Code -ne 0)
$t = Invoke-Trocken @('-Zeilen', 'ActionPriority.cs:9-3')
Check 'script: -Zeilen with a bad range aborts' ($t.Code -ne 0 -and $t.Text -match 'ungueltig')

# --- Report summary from a fake json report.
$fake = Join-Path ([IO.Path]::GetTempPath()) ('stryker-report-' + [guid]::NewGuid().ToString('N') + '.json')
$mk = { param($st) [pscustomobject]@{ status = $st } }
$rep = [pscustomobject]@{ files = [pscustomobject]@{
    'D:\x\src\SilverAndAsh.Core\Gameplay\Player.cs' = [pscustomobject]@{ mutants = @((& $mk 'Killed'), (& $mk 'Killed'), (& $mk 'Timeout'), (& $mk 'Survived'), (& $mk 'NoCoverage'), (& $mk 'CompileError'), (& $mk 'Ignored')) }
    'D:\x\src\SilverAndAsh.Core\Other.cs' = [pscustomobject]@{ mutants = @((& $mk 'CompileError'), (& $mk 'CompileError')) }
} }
try {
    $rep | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $fake -Encoding UTF8
    $lines = @(Format-StrykerBericht $fake)
    Check 'report: header plus one row (file with only compile errors is left out)' ($lines.Count -eq 2)
    Check 'report: counts and score of the row' ($lines[1] -match '^Gameplay/Player\.cs \| 2 \| 1 \| 1 \| 1 \| 1 \| 60[,.]0 %$')
}
finally { Remove-Item -LiteralPath $fake -Force }

# --- Mutants that only ran into the time limit (issue #1765): listed one by one, not counted as killed.
$quelle = "class P`r`n{`r`n    Strike(a, b);`r`n    return x != y;`r`n    Go(`r`n        fast);`r`n}`r`n"
$mt = { param($st, $mutator, $neu, $z1, $s1, $z2, $s2)
    [pscustomobject]@{ status = $st; mutatorName = $mutator; replacement = $neu
        location = [pscustomobject]@{ start = [pscustomobject]@{ line = $z1; column = $s1 }; end = [pscustomobject]@{ line = $z2; column = $s2 } } } }
$rep = [pscustomobject]@{ files = [pscustomobject]@{
    'D:\x\src\SilverAndAsh.Core\Gameplay\Player.cs' = [pscustomobject]@{ source = $quelle; mutants = @(
        (& $mt 'Timeout' 'Statement mutation' ';' 5 5 6 15),
        (& $mt 'Timeout' 'Equality mutation' 'x == y' 4 12 4 18),
        (& $mt 'Killed' 'Statement mutation' 'KILLEDONE' 3 5 3 18),
        (& $mt 'Survived' 'Statement mutation' 'SURVIVEDONE' 3 5 3 18),
        (& $mt 'NoCoverage' 'Statement mutation' 'UNCOVERED' 3 5 3 18),
        (& $mt 'CompileError' 'Statement mutation' 'BROKEN' 3 5 3 18),
        (& $mt 'Ignored' 'Statement mutation' 'SKIPPED' 3 5 3 18)) }
} }
try {
    $rep | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $fake -Encoding UTF8
    $lines = @(Format-StrykerZeitueberschreitungen $fake)
    $text = $lines -join "`n"
    $liste = @($lines | Where-Object { $_ -like 'src/SilverAndAsh.Core/*' })
    Check 'timeouts: one line per timeout, none for the other states' ($liste.Count -eq 2 -and $text -notmatch 'KILLEDONE|SURVIVEDONE|UNCOVERED|BROKEN|SKIPPED')
    Check 'timeouts: file, line, mutator and the code before and after, sorted by line' ($liste[0] -ceq 'src/SilverAndAsh.Core/Gameplay/Player.cs:4 | Equality mutation | x != y -> x == y')
    Check 'timeouts: a span over two lines is put on one' ($liste[1] -ceq 'src/SilverAndAsh.Core/Gameplay/Player.cs:5 | Statement mutation | Go( fast); -> ;')
    Check 'timeouts: killed counted without them, score with and without' ($text -match 'Wirklich getoetet: 1 von 5, Score ohne Zeitueberschreitungen 20[,.]0 % \(mit: 60[,.]0 %\)')
    Check 'timeouts: says to run them again with gegenprobe.sh' ($text -match 'tools/gegenprobe\.sh ')
    Check 'timeouts: a finished gegenprobe.sh line under every one' (@($lines | Where-Object { $_ -like '  tools/gegenprobe.sh *Player.cs *Player' }).Count -eq 2)

    $rep.files.'D:\x\src\SilverAndAsh.Core\Gameplay\Player.cs'.mutants = @((& $mt 'Killed' 'Statement mutation' ';' 3 5 3 18))
    $rep | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $fake -Encoding UTF8
    $lines = @(Format-StrykerZeitueberschreitungen $fake)
    Check 'timeouts: without any, one line says so' ($lines.Count -eq 1 -and $lines[0] -ceq 'Zeitueberschreitungen: keine.')
}
finally { Remove-Item -LiteralPath $fake -Force }

# --- The finished call of gegenprobe.sh for a timeout (issue #1769).
$quelle = [string[]]@('class P', '{', '    void A() {', '        x = a + 1;', '    }', '    void B() {', '        x = a + 1;', '    }', "    var s = `$`"it's {n}`";", '    Go(', '        fast);', '}')
$ort = { param($z1, $s1, $z2, $s2) [pscustomobject]@{ start = [pscustomobject]@{ line = $z1; column = $s1 }; end = [pscustomobject]@{ line = $z2; column = $s2 } } }
$r = New-StrykerGegenprobe 'src/SilverAndAsh.Core/P.cs' $quelle (& $ort 9 13 9 24) '""' 'P'
Check 'gegenprobe line: a line that occurs once is taken literally, quotes escaped for bash' ($r -ceq "tools/gegenprobe.sh src/SilverAndAsh.Core/P.cs 'var s = `$`"it'\''s {n}`";' 'var s = `"`";' P")
$r = New-StrykerGegenprobe 'src/SilverAndAsh.Core/P.cs' $quelle (& $ort 7 13 7 18) 'a - 1' 'P'
Check 'gegenprobe line: a line that occurs twice takes the lines around it, with --regex' ($r -ceq "tools/gegenprobe.sh --regex src/SilverAndAsh.Core/P.cs 'void B\(\) \{(\s+)x \= a \+ 1\;(\s+)\}' 'void B() {`${1}x = a - 1;`${2}}' P")
$r = New-StrykerGegenprobe 'src/SilverAndAsh.Core/P.cs' $quelle (& $ort 10 5 11 15) ';' 'P'
Check 'gegenprobe line: a span over two lines is a regex over both' ($r -ceq "tools/gegenprobe.sh --regex src/SilverAndAsh.Core/P.cs 'Go\(\s+fast\)\;' ';' P")
Check 'gegenprobe line: nothing for a span outside the source' ((New-StrykerGegenprobe 'f' $quelle (& $ort 40 1 40 2) ';' 'P') -eq '')
Check 'gegenprobe line: nothing without source' ((New-StrykerGegenprobe 'f' $null (& $ort 1 1 1 2) ';' 'P') -eq '')

# --- Slow tests out of the test filter (issue #1769).
$trx = Join-Path ([IO.Path]::GetTempPath()) ('stryker-zeiten-' + [guid]::NewGuid().ToString('N') + '.trx')
$faelle = @(@('N.Mixed', 'N.Mixed.Fast', '00:00:00.0100000'), @('N.Mixed', 'N.Mixed.Slow(x: 1)', '00:00:00.2000000'), @('N.Mixed', 'N.Mixed.Slow(x: 2)', '00:00:03.0000000'),
    @('N.AllSlow', 'One', '00:00:02.0000000'), @('N.AllSlow', 'Two', '00:01:00.0000000'), @('N.AllFast', 'Quick', '00:00:00.9000000'))
$defs = ''; $res = ''; $i = 0
foreach ($f in $faelle) {
    $i++
    $defs += "<UnitTest name=`"t$i`" id=`"$i`"><TestMethod className=`"$($f[0])`" name=`"$($f[1])`" /></UnitTest>"
    $res += "<UnitTestResult testId=`"$i`" testName=`"t$i`" duration=`"$($f[2])`" />"
}
try {
    Set-Content -LiteralPath $trx -Encoding UTF8 -Value "<?xml version=`"1.0`"?><TestRun xmlns=`"http://microsoft.com/schemas/VisualStudio/TeamTest/2010`"><Results>$res</Results><TestDefinitions>$defs</TestDefinitions></TestRun>"
    $t = @(Get-StrykerLangsameTests $trx 1)
    Check 'slow tests: one term for the slow method, one for the class that is slow throughout, none for fast ones' (($t -join '|') -ceq 'FullyQualifiedName!~N.AllSlow.|FullyQualifiedName!=N.Mixed.Slow')
    Check 'slow tests: a higher limit keeps more' ((@(Get-StrykerLangsameTests $trx 10) -join '|') -ceq 'FullyQualifiedName!=N.AllSlow.Two')
    Check 'slow tests: missing file throws' (Throws { Get-StrykerLangsameTests "$trx.nope" 1 })
    Check 'filter: the own filter stays, in brackets' ((Join-StrykerTestFilter 'A|B' $t) -ceq '(A|B)&FullyQualifiedName!~N.AllSlow.&FullyQualifiedName!=N.Mixed.Slow')
    Check 'filter: without exclusions the own filter is unchanged' ((Join-StrykerTestFilter 'A|B' @()) -ceq 'A|B')
    Check 'filter: too long for a command line throws' (Throws { Join-StrykerTestFilter '' @(('x' * 20000), ('y' * 20000)) })
    $o = & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'stryker.ps1') -Trocken -OhneLangsame $trx -TestFilter 'FullyQualifiedName~N' 2>&1 | Out-String -Width 4000
    Check 'script: -OhneLangsame puts the exclusions into --test-case-filter' ($LASTEXITCODE -eq 0 -and $o.Contains('--test-case-filter (FullyQualifiedName~N)&FullyQualifiedName!~N.AllSlow.&FullyQualifiedName!=N.Mixed.Slow'))
}
finally { Remove-Item -LiteralPath $trx -Force -ErrorAction SilentlyContinue }

# --- The script against a throwaway repository: -Geaendert with uncommitted changes, and the
# --- table after a failed run. A fake "dotnet" stands in for Stryker.
$tmp = Join-Path ([IO.Path]::GetTempPath()) ('stryker-repo-' + [guid]::NewGuid().ToString('N'))
$utf8 = New-Object Text.UTF8Encoding($false)
function Write-Lf([string]$path, [string]$content) { [IO.File]::WriteAllText($path, $content, $utf8) }
function Invoke-Git([string[]]$gitArgs) { & git -C $tmp -c user.name=t -c user.email=t@example.invalid -c core.autocrlf=false @gitArgs 2>&1 | Out-Null }
function Invoke-TmpScript([string[]]$extra) {
    $o = & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $tmp 'tools/stryker.ps1') @extra 2>&1 | Out-String
    return @{ Code = $LASTEXITCODE; Text = $o }
}
$oldPath = $env:PATH
try {
    foreach ($d in 'tools', 'src/SilverAndAsh.Core/Gameplay', 'tests/SilverAndAsh.Core.Tests', 'fake') {
        New-Item -ItemType Directory -Path (Join-Path $tmp $d) -Force | Out-Null
    }
    Copy-Item (Join-Path $PSScriptRoot 'stryker.ps1') (Join-Path $tmp 'tools/stryker.ps1')
    Copy-Item (Join-Path $PSScriptRoot 'stryker.lib.ps1') (Join-Path $tmp 'tools/stryker.lib.ps1')
    Copy-Item (Join-Path $PSScriptRoot 'ordner-loeschen.lib.ps1') (Join-Path $tmp 'tools/ordner-loeschen.lib.ps1')
    Write-Lf (Join-Path $tmp 'tests/SilverAndAsh.Core.Tests/keep.txt') 'x'
    Write-Lf (Join-Path $tmp '.gitignore') "fake/`nStrykerOutput/`ntmp/`n"
    $thing = Join-Path $tmp 'src/SilverAndAsh.Core/Gameplay/Thing.cs'
    $lines = 1..10 | ForEach-Object { "line$_;" }
    Write-Lf $thing (($lines -join "`n") + "`n")
    Invoke-Git @('init')
    Invoke-Git @('add', '-A')
    Invoke-Git @('commit', '-m', 'base')
    Invoke-Git @('update-ref', 'refs/remotes/origin/main', 'HEAD')
    $lines[9] = 'line10 changed;'
    Write-Lf $thing (($lines -join "`n") + "`n")
    Invoke-Git @('commit', '-am', 'change last line')

    $t = Invoke-TmpScript @('-Geaendert', '-Trocken')
    Check 'tmp repo: -Geaendert on a clean tree builds a span pattern' ($t.Code -eq 0 -and $t.Text -match '-m \*\*/Gameplay/Thing\.cs\{\d+\.\.\d+\}')

    Write-Lf $thing ("extra;`n" + (($lines -join "`n") + "`n"))
    $t = Invoke-TmpScript @('-Geaendert', '-Trocken')
    Check 'tmp repo: uncommitted lines inserted in Core abort -Geaendert' ($t.Code -ne 0 -and $t.Text -match 'ungespeicherte' -and $t.Text -notmatch 'dotnet stryker')

    Write-Lf $thing "line1;`n"
    $t = Invoke-TmpScript @('-Geaendert', '-Trocken')
    Check 'tmp repo: uncommitted truncated file aborts, never a run without -m' ($t.Code -ne 0 -and $t.Text -notmatch 'dotnet stryker')
    $t = Invoke-TmpScript @('-Geaendert')
    Check 'tmp repo: same without -Trocken starts nothing' ($t.Code -ne 0 -and $t.Text -notmatch 'Dauer:')
    Write-Lf $thing (($lines -join "`n") + "`n")

    # Fake dotnet: "tool restore" works; the Stryker call behaves as FAKE_MODE says.
    $fake = Join-Path $tmp 'fake'
    [IO.File]::WriteAllText((Join-Path $fake 'dotnet.cmd'), "@echo off`r`nif /i `"%1`"==`"tool`" exit /b %FAKE_RESTORE%0`r`npowershell -NoProfile -ExecutionPolicy Bypass -File `"%~dp0fake-stryker.ps1`"`r`nexit /b %errorlevel%`r`n")
    Write-Lf (Join-Path $fake 'fake-stryker.ps1') @'
# Like Stryker: something in the temp folder, among it a link that leads outside.
if ($env:FAKE_SEEN) {
    [IO.File]::WriteAllLines($env:FAKE_SEEN, [string[]]@($env:TEMP, $env:TMP, $env:MSBUILDDISABLENODEREUSE, $env:UseSharedCompilation, $env:DOTNET_CLI_USE_MSBUILD_SERVER))
    New-Item -ItemType Directory -Force -Path (Join-Path $env:TEMP '.vstest\x') | Out-Null
    [IO.File]::WriteAllText((Join-Path $env:TEMP '.vstest\x\big.bin'), 'x')
    & $env:ComSpec /c mklink /J (Join-Path $env:TEMP 'raus') $env:FAKE_OUTSIDE | Out-Null
}
if ($env:FAKE_MODE -eq 'fail') { Write-Host 'fake stryker: no tests match'; exit 1 }
if ($env:FAKE_MODE -eq 'ok') {
    $m = [pscustomobject]@{ status = 'Killed' }
    $rep = [pscustomobject]@{ files = [pscustomobject]@{ 'D:\x\src\SilverAndAsh.Core\Fresh.cs' = [pscustomobject]@{ mutants = @($m) } } }
    $rep | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $env:FAKE_OUT 'reports/mutation-report.json') -Encoding UTF8
}
exit 0
'@
    $out = Join-Path $tmp 'StrykerOutput'
    New-Item -ItemType Directory -Path (Join-Path $out 'reports') -Force | Out-Null
    $env:FAKE_OUT = $out
    $env:PATH = "$fake;$oldPath"
    $stale = Join-Path $out 'reports/mutation-report.json'
    $staleJson = '{"files":{"D:\\x\\src\\SilverAndAsh.Core\\Stale.cs":{"mutants":[{"status":"Killed"}]}}}'

    Write-Lf $stale $staleJson; $env:FAKE_MODE = 'fail'
    $t = Invoke-TmpScript @('-Mutate', 'Thing.cs')
    Check 'tmp repo: failed run prints no table from the previous run' ($t.Text -notmatch 'Stale\.cs')
    Check 'tmp repo: failed run ends with an error and a non-zero exit' ($t.Code -ne 0 -and $t.Text -match 'FEHLER')

    Write-Lf $stale $staleJson; $env:FAKE_MODE = 'nobericht'
    $t = Invoke-TmpScript @('-Mutate', 'Thing.cs')
    Check 'tmp repo: exit 0 without a new report prints no old table and fails' ($t.Code -ne 0 -and $t.Text -notmatch 'Stale\.cs' -and $t.Text -match 'FEHLER')

    Write-Lf $stale $staleJson; $env:FAKE_MODE = 'ok'
    $t = Invoke-TmpScript @('-Mutate', 'Thing.cs')
    Check 'tmp repo: good run prints the table of this run only' ($t.Code -eq 0 -and $t.Text -match 'Fresh\.cs' -and $t.Text -notmatch 'Stale\.cs')
    Check 'tmp repo: good run reports the time limit mutants after the table' ($t.Text -match 'Zeitueberschreitungen: keine\.')

    # --- The temp folder of a run (issue #1442): below tmp/, gone afterwards, whatever the end was.
    $tempBase = Join-Path $tmp 'tmp'
    $other = Join-Path $tempBase 'stryker-anderer'
    $outside = Join-Path $tmp 'fake\outside'
    New-Item -ItemType Directory -Path $other, $outside -Force | Out-Null
    Write-Lf (Join-Path $other 'keep.txt') 'x'
    Write-Lf (Join-Path $outside 'precious.txt') 'x'
    $env:FAKE_SEEN = Join-Path $fake 'seen.txt'
    $env:FAKE_OUTSIDE = $outside
    foreach ($mode in 'ok', 'fail') {
        if (Test-Path -LiteralPath $env:FAKE_SEEN) { Remove-Item -LiteralPath $env:FAKE_SEEN }
        $env:FAKE_MODE = $mode
        $t = Invoke-TmpScript @('-Mutate', 'Thing.cs')
        $seen = @(Get-Content -LiteralPath $env:FAKE_SEEN)
        Check "temp ($mode): Stryker gets a folder of its own below tmp/ as TEMP and TMP" ($seen[0] -like "*\tmp\stryker-????????" -and $seen[1] -eq $seen[0] -and $seen[0] -ne $other)
        Check "temp ($mode): no build server survives the run" ($seen[2] -eq '1' -and $seen[3] -eq 'false' -and $seen[4] -eq '0')
        Check "temp ($mode): the folder of the run is gone" (-not (Test-Path -LiteralPath $seen[0]))
        Check "temp ($mode): other folders and link targets stay" ((Test-Path (Join-Path $other 'keep.txt')) -and (Test-Path (Join-Path $outside 'precious.txt')))
    }
    Check 'temp: the report stays' (Test-Path -LiteralPath $out)

    $env:FAKE_RESTORE = '1'
    $t = Invoke-TmpScript @('-Mutate', 'Thing.cs')
    $env:FAKE_RESTORE = $null
    Check 'temp: a run that dies before Stryker leaves no folder' ($t.Code -ne 0 -and @(Get-ChildItem -LiteralPath $tempBase -Directory).Count -eq 1)

    $env:FAKE_MODE = 'ok'
    $t = Invoke-TmpScript @('-Mutate', 'Thing.cs', '-Trocken')
    Check 'temp: -Trocken creates nothing' (@(Get-ChildItem -LiteralPath $tempBase -Directory).Count -eq 1)

    # Called inside a session (not with -File) the script gives TEMP and TMP back.
    $before = "$env:TEMP|$env:TMP|$env:UseSharedCompilation|$env:MSBUILDDISABLENODEREUSE"
    & (Join-Path $tmp 'tools/stryker.ps1') -Mutate 'Thing.cs' *> $null
    Check 'temp: TEMP, TMP and the build variables are restored' ("$env:TEMP|$env:TMP|$env:UseSharedCompilation|$env:MSBUILDDISABLENODEREUSE" -eq $before)
}
finally {
    $env:PATH = $oldPath
    Remove-Item Env:FAKE_MODE, Env:FAKE_OUT, Env:FAKE_SEEN, Env:FAKE_OUTSIDE, Env:FAKE_RESTORE, Env:SILVERANDASH_SEQUENTIAL_RUNS -ErrorAction SilentlyContinue
    # rmdir /s removes junctions without following them.
    if (Test-Path -LiteralPath $tmp) { & $env:ComSpec /c rmdir /s /q $tmp }
}

if ($script:failed -gt 0) { "$($script:failed) Pruefung(en) fehlgeschlagen."; exit 1 }
'Alle Pruefungen bestanden.'
exit 0
