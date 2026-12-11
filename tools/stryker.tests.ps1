# Tests for stryker.lib.ps1 (patterns, no-match error, line ranges to spans); no Stryker, no dotnet.
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/stryker.tests.ps1
#
# Exit code 0 = all passed, 1 = at least one failed. Keep this file ASCII-only.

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
Check 'span: end beyond file is cut at the last line' ($s[0][0] -eq 15 -and $s[0][1] -le $text.Length)
$s = ConvertTo-StrykerSpannen $text @(, @(50, 60))
Check 'span: range behind the file gives no span' ($s.Count -eq 0)
$s = ConvertTo-StrykerSpannen "x`ny" @(, @(1, 2))
Check 'span: LF only, no trailing break' ($s[0][0] -eq 0 -and $s[0][1] -eq 3)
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

if ($script:failed -gt 0) { "$($script:failed) Pruefung(en) fehlgeschlagen."; exit 1 }
'Alle Pruefungen bestanden.'
exit 0
