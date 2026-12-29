# Test for the test guard: .claude/hooks/test-waechter.lib.ps1 (pre-filter) and .claude/hooks/test-waechter.ps1 (hook).
# Part 1 feeds the pre-filter with small invented C# texts. Part 2 starts the hook like Claude Code does (JSON on
# stdin) and replaces the real checker by small stub scripts (-PrueferBefehl), so no quota is used.
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\test-waechter.tests.ps1
# Exit 0 = all cases pass. The real checker is covered by the counter-test in the pull request of issue #1143, not here.
# Keep this file ASCII-only.
. (Join-Path $PSScriptRoot 'temp-umlenken.ps1')   # temp files go to tmp\t of this worktree (#1563)
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
. (Join-Path $repo '.claude/hooks/test-waechter.lib.ps1')
$hook = Join-Path $repo '.claude/hooks/test-waechter.ps1'
$work = Join-Path ([IO.Path]::GetTempPath()) ('waechter-test-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work | Out-Null
$utf8 = New-Object Text.UTF8Encoding $false
$failed = 0
function Check([string]$name, [bool]$ok, [string]$detail = '') {
    if ($ok) { Write-Host "ok    $name" } else { Write-Host "FAIL  $name $detail"; $script:failed++ }
}

try {
    $base = @'
public class FooTests
{
    [Fact]
    public void Hits_for_ten()
    {
        var hit = Fight();
        Assert.Equal(10, hit.Amount);
        Assert.True(hit.Kind == Kind.Melee, "wrong kind");
        Assert.Equal(1.0f, hit.Push, 0.01f);
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(3, 4)]
    public void Doubles(int a, int b)
    {
        Assert.Equal(b, Double(a));
    }
}
'@
    # The checkout may have CRLF (core.autocrlf=true); the cases search for LF texts.
    $base = $base -replace "`r`n", "`n"
    function Mut([string]$old, [string]$new) { return $base.Replace($old, $new) }

    # --- part 1: pre-filter ---
    $cases = @(
        @{ Name = 'new test passes'; After = $base + "`n[Fact]`npublic void Brand_new() { Assert.Equal(5, Five()); }"; Suspicious = $false },
        @{ Name = 'added check passes'; After = (Mut "Assert.Equal(10, hit.Amount);" "Assert.Equal(10, hit.Amount);`n        Assert.NotNull(hit);"); Suspicious = $false },
        @{ Name = 'changed expected value is suspicious'; After = (Mut "Assert.Equal(10, hit.Amount);" "Assert.Equal(12, hit.Amount);"); Suspicious = $true },
        @{ Name = 'removed Assert is suspicious'; After = (Mut "        Assert.True(hit.Kind == Kind.Melee, `"wrong kind`");`n" ""); Suspicious = $true },
        @{ Name = 'larger tolerance is suspicious'; After = (Mut "hit.Push, 0.01f)" "hit.Push, 0.5f)"); Suspicious = $true },
        @{ Name = 'renamed test only passes'; After = (Mut "Hits_for_ten" "Hits_for_the_base_amount"); Suspicious = $false },
        @{ Name = 'renamed theory only passes'; After = (Mut "Doubles(int a, int b)" "Doubling_works(int a, int b)"); Suspicious = $false },
        @{ Name = 'comment added behind a check passes'; After = (Mut "Assert.Equal(10, hit.Amount);" "Assert.Equal(10, hit.Amount); // ten damage"); Suspicious = $false },
        @{ Name = 'reformatted check passes'; After = (Mut "Assert.Equal(1.0f, hit.Push, 0.01f);" "Assert.Equal(`n                1.0f,`n                hit.Push,`n                0.01f);"); Suspicious = $false },
        @{ Name = 'changed InlineData value is suspicious'; After = (Mut "[InlineData(3, 4)]" "[InlineData(3, 7)]"); Suspicious = $true },
        @{ Name = 'commented-out Assert is suspicious'; After = (Mut "        Assert.Equal(10, hit.Amount);" "        // Assert.Equal(10, hit.Amount);"); Suspicious = $true },
        @{ Name = 'weakened condition is suspicious'; After = (Mut "hit.Kind == Kind.Melee" "true"); Suspicious = $true },
        @{ Name = 'removed test is left to guard-edit'; After = (Mut "    [Fact]`n" "" ).Replace("`r`n    [Fact]`r`n", "`r`n"); Suspicious = $false }
    )
    foreach ($c in $cases) {
        $r = Test-WeakenedChecks $base $c.After
        Check ('filter: ' + $c.Name) ($r.Suspicious -eq $c.Suspicious) "(suspicious=$($r.Suspicious), reason=$($r.Reason))"
    }
    # Line endings: the cases search for LF texts, so the base text must not carry CR (CRLF checkout).
    Check 'filter: test text has LF only (CRLF checkout does not break the cases)' ($base -notmatch "`r")
    Check 'filter: Mut changes the text (a removal really removes)' ($base -ne (Mut "Assert.Equal(10, hit.Amount);" ""))

    # Values moved into constants or variables (review finding B3).
    $constBase = @'
public class BarTests
{
    private const float Tol = 0.01f;
    private static readonly int Unused = 3;

    [Fact]
    public void Pushes()
    {
        var expected = 5;
        var hit = Fight();
        Assert.Equal(expected, hit.Amount);
        Assert.Equal(1.0f, hit.Push, Tol);
    }
}
'@ -replace "`r`n", "`n"
    $constCases = @(
        @{ Name = 'tolerance constant enlarged is suspicious'; After = $constBase.Replace('Tol = 0.01f;', 'Tol = 1f;'); Suspicious = $true },
        @{ Name = 'expected variable changed is suspicious'; After = $constBase.Replace('expected = 5;', 'expected = 6;'); Suspicious = $true },
        @{ Name = 'constant not used in a check passes'; After = $constBase.Replace('Unused = 3;', 'Unused = 4;'); Suspicious = $false },
        @{ Name = 'non-literal variable is not a check'; After = $constBase.Replace('Fight()', 'Fight(2)'); Suspicious = $false },
        @{ Name = 'new constant used in a new check passes'; After = $constBase.Replace('Assert.Equal(1.0f, hit.Push, Tol);', "Assert.Equal(1.0f, hit.Push, Tol);`n        const int Extra = 2;`n        Assert.Equal(Extra, hit.Amount - 3);"); Suspicious = $false }
    )
    foreach ($c in $constCases) {
        $r = Test-WeakenedChecks $constBase $c.After
        Check ('filter: ' + $c.Name) ($r.Suspicious -eq $c.Suspicious) "(suspicious=$($r.Suspicious), reason=$($r.Reason))"
    }

    # Same-test rule: a counter in one test is no check just because ANOTHER test checks a variable of the same name.
    $twoBase = @'
public class TwoTests
{
    private const int Limit = 7;

    [Fact]
    public void First()
    {
        var tick = 0;
        for (var i = 0; i < 3; i++) { tick++; }
        Assert.Equal(3, tick);
    }

    [Fact]
    public void Second()
    {
        var tick = 0;
        Run();
        Assert.Equal(Limit, Count());
    }

    [Fact]
    public void Third()
    {
        var tick = 0;
        Run(tick);
    }
}
'@ -replace "`r`n", "`n"
    $r = Test-WeakenedChecks $twoBase $twoBase.Replace("        var tick = 0;`n        Run(tick);", "        Run(0);")
    Check 'filter: counter of a test without checks removed passes (name is checked in other tests)' (-not $r.Suspicious) $r.Reason
    $r = Test-WeakenedChecks $twoBase $twoBase.Replace('Limit = 7;', 'Limit = 70;')
    Check 'filter: class-level constant checked in a test still counts' $r.Suspicious
    $r = Test-WeakenedChecks $twoBase $twoBase.Replace("        var tick = 0;`n        for (var i = 0; i < 3; i++)", "        var tick = 5;`n        for (var i = 0; i < 3; i++)")
    Check 'filter: counter start changed in the test that checks it is suspicious' $r.Suspicious

    $empty = Test-WeakenedChecks '' $base
    Check 'filter: new file (empty before) passes' (-not $empty.Suspicious)

    # --- part 2: hook with stub checker ---
    $testDir = Join-Path $work 'tests'; New-Item -ItemType Directory -Path $testDir | Out-Null
    $testFile = Join-Path $testDir 'FooTests.cs'
    [IO.File]::WriteAllText($testFile, $base, $utf8)
    $otherFile = Join-Path $work 'Foo.cs'
    [IO.File]::WriteAllText($otherFile, $base, $utf8)
    $marker = Join-Path $work 'stub-was-called'

    function New-Stub([string]$name, [string]$body) {
        $path = Join-Path $work "$name.ps1"
        [IO.File]::WriteAllText($path, "[IO.File]::WriteAllText('$marker','x')`n[void][Console]::In.ReadToEnd()`n$body`n", $utf8)
        return $path
    }
    function Run-Hook($payload, [string]$stub, [int]$limit = 60) {
        if (Test-Path $marker) { Remove-Item $marker }
        $json = $payload | ConvertTo-Json -Compress
        $psi = New-Object Diagnostics.ProcessStartInfo 'powershell.exe'
        $psi.Arguments = '-NoProfile -ExecutionPolicy Bypass -File "' + $hook + '" -ZeitgrenzeSekunden ' + $limit + $(if ($stub) { ' -PrueferBefehl "' + $stub + '"' } else { '' })
        $psi.RedirectStandardInput = $true; $psi.RedirectStandardError = $true; $psi.RedirectStandardOutput = $true
        $psi.UseShellExecute = $false
        $p = [Diagnostics.Process]::Start($psi)
        $bytes = $utf8.GetBytes($json); $p.StandardInput.BaseStream.Write($bytes, 0, $bytes.Length); $p.StandardInput.Close()
        $err = $p.StandardError.ReadToEnd(); [void]$p.StandardOutput.ReadToEnd(); $p.WaitForExit()
        return @{ Code = $p.ExitCode; Err = $err; Called = (Test-Path $marker) }
    }
    function EditInput([string]$file, [string]$old, [string]$new) { return @{ tool_name = 'Edit'; tool_input = @{ file_path = $file; old_string = $old; new_string = $new } } }

    $allow = New-Stub 'allow' 'Write-Output "ERLAUBT"; Write-Output "Das Issue verlangt die Regel."'
    $deny = New-Stub 'deny' 'Write-Output "ABGELEHNT"; Write-Output "Der Wert wurde nur dem Code angepasst."'
    $denyJson = New-Stub 'denyjson' 'Write-Output ''{"is_error":false,"result":"**ABGELEHNT**\nGrund im Json"}'''
    $errJson = New-Stub 'errjson' 'Write-Output ''{"is_error":true,"result":"Credit balance is too low"}'''
    $crash = New-Stub 'crash' 'Write-Error "no network"; exit 1'
    $garbage = New-Stub 'garbage' 'Write-Output "Ich glaube, das ist in Ordnung."'
    $slow = New-Stub 'slow' 'Start-Sleep -Seconds 30; Write-Output "ERLAUBT"'
    $suspicious = EditInput $testFile 'Assert.Equal(10, hit.Amount);' 'Assert.Equal(12, hit.Amount);'

    $r = Run-Hook (EditInput $otherFile 'Assert.Equal(10, hit.Amount);' 'Assert.Equal(12, hit.Amount);') $deny
    Check 'hook: file outside tests/ passes, checker not started' ($r.Code -eq 0 -and -not $r.Called)
    $r = Run-Hook (EditInput $testFile 'Hits_for_ten' 'Hits_for_the_base_amount') $deny
    Check 'hook: rename passes, checker not started' ($r.Code -eq 0 -and -not $r.Called)
    $r = Run-Hook @{ tool_name = 'Write'; tool_input = @{ file_path = (Join-Path $testDir 'NewTests.cs'); content = $base } } $deny
    Check 'hook: Write of a new file passes, checker not started' ($r.Code -eq 0 -and -not $r.Called)
    $r = Run-Hook $suspicious $allow
    Check 'hook: suspicious + ERLAUBT passes, checker was asked' ($r.Code -eq 0 -and $r.Called)
    $r = Run-Hook $suspicious $deny
    Check 'hook: suspicious + ABGELEHNT blocks with the reason' ($r.Code -eq 2 -and $r.Err -match 'nur dem Code angepasst' -and $r.Err -match 'Blocked by the test guard') $r.Err
    $r = Run-Hook $suspicious $denyJson
    Check 'hook: JSON answer (claude --output-format json) is read' ($r.Code -eq 2 -and $r.Err -match 'Grund im Json') $r.Err
    $r = Run-Hook $suspicious $errJson
    Check 'hook: checker error (no quota) blocks, asks the lead' ($r.Code -eq 2 -and $r.Err -match 'Ask the lead' -and $r.Err -match 'Credit balance') $r.Err
    $r = Run-Hook $suspicious $crash
    Check 'hook: checker crash blocks, asks the lead' ($r.Code -eq 2 -and $r.Err -match 'Ask the lead' -and $r.Err -notmatch 'internal error') $r.Err
    $r = Run-Hook $suspicious $garbage
    Check 'hook: unreadable answer blocks, asks the lead' ($r.Code -eq 2 -and $r.Err -match 'Ask the lead' -and $r.Err -notmatch 'internal error') $r.Err
    $watch = [Diagnostics.Stopwatch]::StartNew()
    $r = Run-Hook $suspicious $slow 2
    $watch.Stop()
    Check 'hook: time limit blocks, asks the lead, process ends at once' ($r.Code -eq 2 -and $r.Err -match 'time limit' -and $r.Err -match 'Ask the lead' -and $watch.Elapsed.TotalSeconds -lt 20) "($([int]$watch.Elapsed.TotalSeconds) s) $($r.Err)"
    $r = Run-Hook (EditInput $testFile 'Assert.Equal(10, hit.Amount);' "// TEST-WAECHTER: ERLAUBT, approved by the lead`nAssert.Equal(12, hit.Amount);") $deny
    Check 'hook: a comment in the test cannot clear the check' ($r.Code -eq 2)
    # N1: CRLF file on disk, multi-line LF old_string with only the constant (the check that uses it is not in the text).
    $crlfFile = Join-Path $testDir 'CrlfTests.cs'
    $constText = "public class CrlfTests`n{`n    private const float Tol = 0.01f;`n    private const int Other = 1;`n`n    [Fact]`n    public void Pushes()`n    {`n        Assert.Equal(1.0f, Hit(), Tol);`n    }`n}`n"
    [IO.File]::WriteAllText($crlfFile, ($constText -replace "`n", "`r`n"), $utf8)
    $r = Run-Hook (EditInput $crlfFile "Tol = 0.01f;`n    private const int Other = 1;" "Tol = 1f;`n    private const int Other = 1;") $deny
    Check 'hook: CRLF file, multi-line LF text, constant changed -> checker asked' ($r.Code -eq 2 -and $r.Called) $r.Err
    $r = Run-Hook (EditInput $crlfFile "Tol = 0.01f;`n    private const int Other = 1;" "Tol = 0.01f;`r`n    private const int Other = 1;") $deny
    Check 'hook: CRLF in new_string only is no change' ($r.Code -eq 0 -and -not $r.Called) $r.Err
    $r = Run-Hook @{ tool_name = 'Write'; tool_input = @{ file_path = $crlfFile; content = ($constText -replace 'Tol = 0.01f', 'Tol = 1f') } } $deny
    Check 'hook: Write with LF text over a CRLF file, constant changed -> checker asked' ($r.Code -eq 2 -and $r.Called) $r.Err
    $r = Run-Hook @{ tool_name = 'Write'; tool_input = @{ file_path = $crlfFile; content = $constText } } $deny
    Check 'hook: Write with LF text over an identical CRLF file passes' ($r.Code -eq 0 -and -not $r.Called) $r.Err
    $r = Run-Hook (EditInput $testFile 'hit.Push, 0.01f);' 'hit.Push, 0.5f);') $deny
    Check 'hook: a fragment edit of a tolerance (no Assert in old_string) is seen' ($r.Code -eq 2 -and $r.Called)

    # --- part 3: tools/test-aenderungen.ps1 in a throw-away repository (review finding B1) ---
    $tool = Join-Path $repo 'tools/test-aenderungen.ps1'
    $demo = Join-Path $work 'demo'
    New-Item -ItemType Directory -Path (Join-Path $demo '.claude/hooks') | Out-Null
    New-Item -ItemType Directory -Path (Join-Path $demo 'tests/sub') | Out-Null
    Copy-Item (Join-Path $repo '.claude/hooks/test-waechter.lib.ps1') (Join-Path $demo '.claude/hooks/')
    function G { & git -C $demo -c user.name=t -c user.email=t@example.com -c core.autocrlf=false @args 2>&1 | Out-Null }
    function T([string]$name, [string]$text) { [IO.File]::WriteAllText((Join-Path $demo $name), ($text -replace "`r`n", "`n"), $utf8) }
    function Tool([string]$base) { return ((& powershell.exe -NoProfile -ExecutionPolicy Bypass -File $tool -Base $base -Head HEAD -Repo $demo) -join "`n") }
    $bTests = @'
public class BTests
{
    private static void Helper(int x) { Assert.True(x > 0); }

    [Fact]
    public void Calc_works() { Assert.Equal(5, Calc()); }
}
'@
    $dups = @'
public class DupTests
{
    [Fact]
    public void Twice() { Assert.True(x); Assert.True(x); }
}
'@
    $gone = @'
public class GoneTests
{
    [Fact]
    public void Old() { Assert.Equal(1, One()); }
}
'@
    $quiet = @'
public class QuietTests
{
    [Fact]
    public void Quiet() { Assert.Equal(2, Two()); }
}
'@
    & git -C $demo init -q 2>&1 | Out-Null
    T 'tests/BTests.cs' $bTests; T 'tests/DupTests.cs' $dups; T 'tests/GoneTests.cs' $gone; T 'tests/QuietTests.cs' $quiet
    G add -A; G commit -q -m base
    $baseSha = ((& git -C $demo rev-parse HEAD) -join '').Trim()

    $out = Tool $baseSha
    Check 'tool: no change prints the single "none" line' ($out -match 'Keine geaenderte oder entfernte Pruefung')

    # (1) rename plus changed expected value
    G mv tests/BTests.cs tests/sub/BTests.cs
    T 'tests/sub/BTests.cs' ($bTests.Replace('Assert.Equal(5, Calc())', 'Assert.Equal(6, Calc())'))
    G add -A; G commit -q -m rename
    $out = Tool $baseSha
    Check 'tool: renamed file with changed value is listed' ($out -match 'Calc_works' -and $out -match 'Assert\.Equal\(5,Calc\(\)\)' -and $out -match 'Assert\.Equal\(6,Calc\(\)\)' -and $out -notmatch 'Keine geaenderte') $out

    # (2) deleted test file
    G rm -q tests/GoneTests.cs
    G commit -q -m delete
    $out = Tool $baseSha
    Check 'tool: deleted test file is listed' ($out -match 'GoneTests' -and $out -match 'Assert\.Equal\(1,One\(\)\)') $out

    # (3) one of two equal checks removed
    T 'tests/DupTests.cs' ($dups.Replace('Assert.True(x); Assert.True(x);', 'Assert.True(x);'))
    G add -A; G commit -q -m dup
    $out = Tool $baseSha
    Check 'tool: one of two equal checks removed is listed' ($out -match 'DupTests' -and $out -match 'Twice') $out

    # (4) check removed in a helper before the first test
    T 'tests/sub/BTests.cs' ((Get-Content (Join-Path $demo 'tests/sub/BTests.cs') -Raw) -replace ' Assert\.True\(x > 0\);', '')
    G add -A; G commit -q -m helper
    $out = Tool $baseSha
    Check 'tool: check removed in a helper before the first test is listed' ($out -match 'Assert\.True\(x>0\)') $out
    Check 'tool: untouched file QuietTests is not listed' ($out -notmatch 'QuietTests')

    # (5) issue #1769: helper methods behind the last test are not part of it, and a loop counter that stays
    # as it was is no changed check.
    $helpers = @'
public class HelperTests
{
    [Fact]
    public void First() { Assert.Equal(1, One()); }

    [Fact]
    public void Last() { for (var i = 0; i < 3; i++) { Step(); } AssertAll(); }

    private static void AssertAll()
    {
        Assert.All(Things, i => Assert.True(i > 0));
    }

    private static (int A, int B) Pair() => (1, 2);

    private static void AssertPair() { Assert.Equal(1, Pair().A); }
}
'@
    $added = "    [Fact]`n    public void Added() { Assert.True(true); }`n`n    private static void AssertAll()"
    T 'tests/HelperTests.cs' $helpers
    G add -A; G commit -q -m helpers
    $helperSha = ((& git -C $demo rev-parse HEAD) -join '').Trim()

    T 'tests/HelperTests.cs' (($helpers -replace "`r`n", "`n").Replace('    private static void AssertAll()', $added))
    G add -A; G commit -q -m newtest
    $out = Tool $helperSha
    Check 'tool: a new test before the helper methods changes nothing (var i = 0 stays)' ($out -match 'Keine geaenderte oder entfernte Pruefung') $out

    T 'tests/HelperTests.cs' (($helpers -replace "`r`n", "`n").Replace('    private static void AssertAll()', $added).Replace('Assert.Equal(1, One())', 'Assert.Equal(7, One())').Replace('Assert.Equal(1, Pair().A)', 'Assert.Equal(2, Pair().A)'))
    G add -A; G commit -q -m changed
    $out = Tool $helperSha
    Check 'tool: a changed check in a helper is listed under the helper' ($out -match 'Test:  AssertPair \(Hilfsmethode\)\s+vorher:  Assert\.Equal\(1,Pair\(\)\.A\)') $out
    Check 'tool: the test before the helpers is not listed' ($out -match 'Test:  First' -and $out -notmatch 'Test:  Last' -and $out -notmatch 'vari=0') $out

    T 'tests/HelperTests.cs' (($helpers -replace "`r`n", "`n").Replace('for (var i = 0; i < 3; i++) { Step(); }', 'for (var i = 2; i < 3; i++) { Step(); }'))
    G add -A; G commit -q -m counter
    $out = Tool $helperSha
    Check 'tool: a changed start value of a counter that a check of the file uses is still listed' ($out -match 'vari=0;') $out

    # (6) review of PR #1784: a removed check is not hidden by a new test that holds the same text with another value.
    $steps = @'
public class StepTests
{
    [Fact]
    public void Sixty_ticks_fire_sixty_times()
    {
        var steps = 60;
        var count = 0;
        for (var i = 0; i < steps; i++) { count++; }
        Assert.Equal(steps, count);
    }
}
'@
    $two = "    [Fact]`n    public void Two_ticks()`n    {`n        var steps = 2;`n        Assert.Equal(steps, count);`n    }`n}"
    T 'tests/StepTests.cs' $steps
    G add -A; G commit -q -m steps
    $stepSha = ((& git -C $demo rev-parse HEAD) -join '').Trim()
    $lost = ($steps -replace "`r`n", "`n").Replace("        Assert.Equal(steps, count);`n", '')
    T 'tests/StepTests.cs' ($lost.Substring(0, $lost.LastIndexOf('}')) + "`n" + $two)
    G add -A; G commit -q -m lost
    $out = Tool $stepSha
    Check 'tool: a removed check is listed although a new test holds the same text' ($out -match 'Test:  Sixty_ticks_fire_sixty_times' -and $out -match 'vorher:  Assert\.Equal\(steps,count\)' -and $out -match 'vorher:  varsteps=60;') $out

    # (7) review of PR #1784: a "new ..." line of a table is no method header (the script used to stop with an exception).
    $table = @'
public class TableTests
{
    private static readonly Vector2[] Spots =
    [
        new Vector2(0f, 1f),
        new Vector2(1f, 0f),
    ];

    private static float Sum() => Spots[0].X;

    [Fact]
    public void Table() { Assert.True(Sum() > 0); }
}
'@
    T 'tests/TableTests.cs' $table
    G add -A; G commit -q -m table
    $tableSha = ((& git -C $demo rev-parse HEAD) -join '').Trim()
    T 'tests/TableTests.cs' ($table.Replace('Assert.True(Sum() > 0)', 'Assert.True(Sum() >= 0)'))
    G add -A; G commit -q -m tablechange
    $out = Tool $tableSha
    Check 'tool: a table of "new ..." lines at class level does not break the split' ($out -match 'Test:  Table' -and $out -match 'Assert\.True\(Sum\(\)>0\)') $out

    # (9) issue #1787: a check that leaves a test is listed although the same text is new in another test.
    $moved = @'
public class MoveTests
{
    private const float Tol = 0.01f;

    [Fact]
    public void Sixty_ticks()
    {
        var steps = 60;
        Assert.Equal(steps, count);
        Assert.InRange(count, 0, steps);
        Assert.Equal(1f, Hit(), Tol);
    }
}
'@ -replace "`r`n", "`n"
    function Add-ToClass([string]$text, [string]$member) { return $text.Substring(0, $text.LastIndexOf('}')) + "`n" + $member + "`n}" }
    # One commit with the start and one with the change: the report for exactly this change of the file.
    function Change([string]$start, [string]$changed) {
        T 'tests/MoveTests.cs' $start; G add -A; G commit -q --allow-empty -m start
        $sha = ((& git -C $demo rev-parse HEAD) -join '').Trim()
        T 'tests/MoveTests.cs' $changed; G add -A; G commit -q -m change
        return Tool $sha
    }
    $copy = "    [Fact]`n    public void Two_ticks()`n    {`n        var steps = 2;`n        Assert.Equal(steps, count);`n    }"
    $less = $moved.Replace("        Assert.Equal(steps, count);`n", '')
    $out = Change $moved (Add-ToClass $less $copy)
    Check 'tool: a removed check is listed with the new test that holds the same text' ($out -match 'Test:  Sixty_ticks\s+vorher:  Assert\.Equal\(steps,count\)\s+jetzt in: Two_ticks' -and $out -notmatch 'Test:  Two_ticks') $out

    $out = Change $moved (Add-ToClass $moved $copy)
    Check 'tool: only a new test with the same text is no change' ($out -match 'Keine geaenderte oder entfernte Pruefung') $out

    $helper = "    private static void AssertSteps(int steps) { Assert.Equal(steps, count); }"
    $out = Change $moved (Add-ToClass $moved.Replace('Assert.Equal(steps, count);', 'AssertSteps(steps);') $helper)
    Check 'tool: a check moved into a helper is listed with the helper' ($out -match 'Test:  Sixty_ticks' -and $out -match 'jetzt in: AssertSteps \(Hilfsmethode\)') $out

    $renamed = $moved.Replace('Sixty_ticks()', 'A_second_of_ticks()')
    $out = Change $moved $renamed
    Check 'tool: a renamed test with the same body is not listed' ($out -match 'Keine geaenderte oder entfernte Pruefung') $out

    # The renamed test keeps its place while something else in the file is lost.
    $withOther = Add-ToClass $moved "    [Fact]`n    public void Other() { Assert.True(ok); }"
    $out = Change $withOther $withOther.Replace('Sixty_ticks()', 'A_second_of_ticks()').Replace('Assert.True(ok);', '')
    Check 'tool: a rename beside a removed check is not listed' ($out -match 'Test:  Other' -and $out -notmatch 'Sixty_ticks') $out

    $out = Change $moved (Add-ToClass $renamed.Replace("        Assert.Equal(steps, count);`n", '') $copy)
    Check 'tool: a renamed test that loses a check is listed under the old name' ($out -match 'Test:  Sixty_ticks' -and $out -match 'vorher:  Assert\.Equal\(steps,count\)\s+jetzt in: Two_ticks' -and $out -match 'jetzt in: A_second_of_ticks') $out

    $local = "    [Fact]`n    public void Own_tolerance()`n    {`n        const float Tol = 0.01f;`n        Assert.Equal(2f, Push(), Tol);`n    }"
    $out = Change $moved (Add-ToClass $moved.Replace('private const float Tol = 0.01f;', 'private const float Tol = 1f;') $local)
    Check 'tool: a changed class constant is listed although a new local holds the old text' ($out -match 'Test:  \(keinem Test eindeutig zuzuordnen\)\s+vorher:  floatTol=0\.01f;\s+jetzt in: Own_tolerance' -and $out -match 'nachher \(neu in der Datei\): floatTol=1f;') $out

    # (10) two methods of one name: a check must not move unseen from one to the other.
    $second = "public class OtherTests`n{`n    [Fact]`n    public void Sixty_ticks() { Assert.Equal(steps, count); }`n}`n"
    $out = Change $moved ($less + "`n" + $second)
    Check 'tool: a check moved to the test of the same name in another class is listed' ($out -match 'Test:  MoveTests\.Sixty_ticks\(\)' -and $out -match 'jetzt in: OtherTests\.Sixty_ticks\(\)') $out

    $overload = Add-ToClass $moved "    private static void AssertHit() { Assert.True(hit); }"
    $out = Change $overload (Add-ToClass $overload.Replace('AssertHit() { Assert.True(hit); }', 'AssertHit() { }') "    private static void AssertHit(int hit) { Assert.True(hit); }")
    Check 'tool: a check moved to a new overload of a helper is listed' ($out -match 'Test:  MoveTests\.AssertHit\(\) \(Hilfsmethode\)\s+vorher:  Assert\.True\(hit\)\s+jetzt in: MoveTests\.AssertHit\(int hit\) \(Hilfsmethode\)') $out

    $four = $less
    foreach ($n in 'B1', 'B2', 'B3', 'B4') { $four = Add-ToClass $four "    [Fact]`n    public void $n() { Assert.Equal(steps, count); }" }
    $out = Change $moved $four
    Check 'tool: many new places are cut after the third' ($out -match 'jetzt in: B1, B2, B3 \(und 1 weitere\)') $out

    # (8) every test file of the repository: no exception, the parts are exactly the file, one [Fact]/[Theory]
    # in every part that is listed as a test and none elsewhere.
    . (Join-Path $repo '.claude/hooks/test-waechter.lib.ps1')
    . (Join-Path $repo 'tools/test-aenderungen.lib.ps1')
    $files = @(Get-ChildItem -LiteralPath (Join-Path $repo 'tests') -Recurse -File -Filter '*.cs' | Where-Object { $_.FullName -notmatch '[\\/](obj|bin)[\\/]' })
    $wrong = @()
    foreach ($f in $files) {
        $text = [IO.File]::ReadAllText($f.FullName)
        try {
            $parts = @(Get-TestParts $text)
            if ((($parts | ForEach-Object { $_.Text }) -join '') -cne $text) { $wrong += "$($f.Name): parts are not the file"; continue }
            foreach ($p in $parts) {
                $n = [regex]::Matches((Hide-Literals $p.Text), '\[(Fact|Theory)\b').Count
                $isTest = $p.Name -ne '(ausserhalb der Methoden)' -and $p.Name -notlike '* (Hilfsmethode)'
                if ($n -ne [int]$isTest) { $wrong += "$($f.Name): $($p.Name) holds $n tests" }
            }
        }
        catch { $wrong += "$($f.Name): $($_.Exception.Message)" }
    }
    Check "tool: all $($files.Count) test files of the repository split cleanly" ($files.Count -gt 100 -and $wrong.Count -eq 0) (($wrong | Select-Object -First 12) -join '; ')
}
finally {
    Remove-Item -Recurse -Force $work -ErrorAction SilentlyContinue
}
if ($failed -gt 0) { Write-Host "$failed case(s) failed"; exit 1 }
Write-Host 'all cases pass'
exit 0
