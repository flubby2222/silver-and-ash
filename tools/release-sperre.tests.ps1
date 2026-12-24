# Test for tools/release-sperre.ps1 and for section 1c of .claude/hooks/guard-shell.ps1.
# A stand-in gh.cmd in front of the PATH gives invented answers; GitHub is never asked.
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\release-sperre.tests.ps1
# Exit 0 = all cases pass. Keep this file ASCII-only.
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$gate = Join-Path $repo 'tools/release-sperre.ps1'
$hook = Join-Path $repo '.claude/hooks/guard-shell.ps1'
$work = Join-Path ([IO.Path]::GetTempPath()) ('release-sperre-test-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work | Out-Null
$oldPath = $env:PATH
$failed = 0

function Check([string]$name, [bool]$ok) {
    if ($ok) { "ok   $name" } else { "FAIL $name"; $script:failed++ }
}
function Set-Answer([string]$issues, [int]$labelCode = 0, [int]$listCode = 0) {
    [IO.File]::WriteAllText((Join-Path $work 'issues.json'), $issues)
    [IO.File]::WriteAllText((Join-Path $work 'gh.cmd'),
        "@echo off`r`nif `"%1`"==`"api`" exit /b $labelCode`r`ntype `"%~dp0issues.json`"`r`nexit /b $listCode`r`n")
}
function Run-Gate([string[]]$more = @()) {
    $out = & powershell -NoProfile -ExecutionPolicy Bypass -File $gate @more
    return @{ Code = $LASTEXITCODE; Text = ($out -join "`n") }
}
function Run-Hook([string]$command) {
    $json = @{ hook_event_name = 'PreToolUse'; tool_name = 'Bash'; tool_input = @{ command = $command } } |
        ConvertTo-Json -Depth 5 -Compress
    $ErrorActionPreference = 'Continue'
    $out = $json | & powershell -NoProfile -ExecutionPolicy Bypass -File $hook 2>&1
    return @{ Code = $LASTEXITCODE; Text = ($out -join "`n") }
}

$open = '[{"number":12,"title":"Tuer klemmt","labels":[{"name":"bug"},{"name":"spieltest"}]},' +
        '{"number":11,"title":"Zu leise","labels":[{"name":"spieltest"}]}]'
$mixed = '[{"number":12,"title":"Tuer klemmt","labels":[{"name":"spieltest"},{"name":"release-ausnahme"}]},' +
         '{"number":11,"title":"Zu leise","labels":[{"name":"spieltest"}]}]'
$onlyExcepted = '[{"number":12,"title":"Tuer klemmt","labels":[{"name":"spieltest"},{"name":"release-ausnahme"}]}]'

try {
    $env:PATH = "$work;$oldPath"

    Set-Answer $open
    $r = Run-Gate
    Check 'open problems: shut, both named' ($r.Code -eq 1 -and $r.Text -match '#11 Zu leise' -and $r.Text -match '#12 Tuer')
    $r = Run-Gate @('-NurMelden')
    Check 'dry run: names them, exit 0' ($r.Code -eq 0 -and $r.Text -match '#11 ')

    Set-Answer $mixed
    $r = Run-Gate
    Check 'one exception: the other still blocks' ($r.Code -eq 1 -and $r.Text -match ': 1 Probleme')

    Set-Answer $onlyExcepted
    $r = Run-Gate
    Check 'only exceptions: open, exception named' ($r.Code -eq 0 -and $r.Text -match '#12 ')

    Set-Answer '[]'
    $r = Run-Gate
    Check 'no open problem: open' ($r.Code -eq 0 -and $r.Text -match 'frei')
    $r = Run-Hook 'git tag -a v0.15.0 -m "x"'
    Check 'hook: tag allowed when nothing is open' ($r.Code -eq 0)

    Set-Answer '[]' 1
    $r = Run-Gate
    Check 'label missing: shut' ($r.Code -eq 2)
    Set-Answer '[]' 0 1
    $r = Run-Gate
    Check 'list fails: shut' ($r.Code -eq 2)
    $r = Run-Gate @('-NurMelden')
    Check 'list fails in the dry run: still an error' ($r.Code -eq 2)
    Set-Answer 'oops'
    $r = Run-Gate
    Check 'garbage answer: shut' ($r.Code -eq 2)
    $r = Run-Hook 'git tag v0.15.0'
    Check 'hook: blocks when the check fails' ($r.Code -eq 2)

    Set-Answer $open
    foreach ($c in 'git tag -a v0.15.0 -m "x"', 'git tag v0.15.0', 'git -C D:/Game tag "v0.15.0"', 'git push origin v0.15.0',
                   'git push origin refs/tags/v0.15.0', 'git push --tags', 'git push --follow-tags', 'gh release create v0.15.0') {
        $r = Run-Hook $c
        Check "hook blocks: $c" ($r.Code -eq 2 -and $r.Text -match '#11 ')
    }
    foreach ($c in 'git tag', 'git tag -l "v0*"', 'git tag --sort=-creatordate | head', 'git tag 2>/dev/null', 'git describe --tags',
                   'git push -u origin feat/v2-karte', 'gh release view v0.14.0', 'git commit -m "git tag v0.15.0"') {
        $r = Run-Hook $c
        Check "hook lets through: $c" ($r.Code -eq 0)
    }
    foreach ($c in 'gh issue edit 11 --add-label release-ausnahme', 'gh issue edit 11 --add-label "release-ausnahme"',
                   'gh issue edit 11 --remove-label spieltest', 'gh label delete spieltest --yes',
                   'gh api repos/x/y/issues/11/labels -f "labels[]=release-ausnahme"') {
        $r = Run-Hook $c
        Check "hook blocks: $c" ($r.Code -eq 2)
    }
    foreach ($c in 'gh issue edit 11 --add-label spieltest', 'gh issue list --label release-ausnahme',
                   'gh issue comment 11 --body "Label release-ausnahme fehlt"') {
        $r = Run-Hook $c
        Check "hook lets through: $c" ($r.Code -eq 0)
    }
} finally {
    $env:PATH = $oldPath
    Remove-Item -LiteralPath $work -Recurse -Force
}
if ($failed -gt 0) { "$failed failed"; exit 1 }
'all passed'
exit 0
