# Test for .claude/hooks/spieltest-liste.ps1: builds a small invented repository root (list and changelog),
# feeds the hook the way Claude Code does (JSON on stdin) and checks what it says.
#   powershell -NoProfile -File tools\spieltest-liste-hook.tests.ps1
# Exit 0 = all cases pass. Keep this file ASCII-only.
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$hook = Join-Path $repo '.claude/hooks/spieltest-liste.ps1'
$work = Join-Path ([IO.Path]::GetTempPath()) ('spieltest-hook-test-' + [guid]::NewGuid().ToString('N'))
$full = Join-Path $work 'full'
$empty = Join-Path $work 'empty'
New-Item -ItemType Directory -Path (Join-Path $full 'docs'), $empty | Out-Null
$failed = 0

try {
    $utf8 = New-Object Text.UTF8Encoding $false
    [IO.File]::WriteAllText((Join-Path $full 'docs/spieltest-liste.md'), @"
| Nr | Change | Issue | Where | Question | Urteil | Folge |
|---|---|---|---|---|---|---|
| 1 | invented one | #11 | game | ok? | offen | |
| 2 | invented two | #12, #13 | game | ok? | offen | |
| 3 | invented three | #14 | game | ok? | passt | |
"@, $utf8)
    [IO.File]::WriteAllText((Join-Path $full 'CHANGELOG.md'), @"
# Changelog
## [Unveroeffentlicht]
### Hinzugefuegt
- **Invented one (#11):** text that mentions #99 only in passing.
- **Invented two (#13):** text.
- **Invented four (#15, part of #16):** text.
- **Invented five (#1):** a prefix of #11 must not count as found.
## [0.1.0]
- **Old entry (#77):** text.
"@, $utf8)

    function Run-Hook([hashtable]$in, [string]$root) {
        $json = $in | ConvertTo-Json -Depth 5 -Compress
        $out = $json | & powershell -NoProfile -ExecutionPolicy Bypass -File $hook -Root $root
        return @{ Code = $LASTEXITCODE; Text = ($out -join "`n") }
    }
    function Check([string]$name, [bool]$ok) {
        if ($ok) { "ok   $name" } else { "FAIL $name"; $script:failed++ }
    }

    $r = Run-Hook @{ hook_event_name = 'UserPromptSubmit'; prompt = 'Bereite den Spieltest vor' } $full
    Check 'prompt with Spieltest: speaks' ($r.Code -eq 0 -and $r.Text -match '"hookEventName":"UserPromptSubmit"')
    Check 'counts two open rows' ($r.Text -match 'has 2 open rows')
    Check 'names the entries without a row' ($r.Text -match 'without a row: #15 #16, #1\.')
    Check 'entry of an older section is ignored' ($r.Text -notmatch '#77')
    Check 'number outside the title is ignored' ($r.Text -notmatch '#99')

    $r = Run-Hook @{ hook_event_name = 'UserPromptSubmit'; prompt = 'next RELEASE please' } $full
    Check 'prompt with release, other case: speaks' ($r.Text -match 'open rows')
    $r = Run-Hook @{ hook_event_name = 'UserPromptSubmit'; prompt = 'Starte die QC-Runde' } $full
    Check 'other prompt: silent' ($r.Code -eq 0 -and $r.Text -eq '')

    $r = Run-Hook @{ hook_event_name = 'PostToolUse'; tool_name = 'Bash'; tool_input = @{ command = 'gh release view v0.1.0' } } $full
    Check 'gh release: speaks' ($r.Text -match '"hookEventName":"PostToolUse"' -and $r.Text -match 'open rows')
    $r = Run-Hook @{ hook_event_name = 'PostToolUse'; tool_name = 'PowerShell'; tool_input = @{ command = 'git tag v0.2.0' } } $full
    Check 'git tag: speaks' ($r.Text -match 'open rows')
    $r = Run-Hook @{ hook_event_name = 'PostToolUse'; tool_name = 'Bash'; tool_input = @{ command = 'git status' } } $full
    Check 'other command: silent' ($r.Code -eq 0 -and $r.Text -eq '')

    $r = Run-Hook @{ hook_event_name = 'UserPromptSubmit'; prompt = 'Spieltest' } $empty
    Check 'no list: silent, no error' ($r.Code -eq 0 -and $r.Text -eq '')
    $r = Run-Hook @{ hook_event_name = 'Stop' } $full
    Check 'other event: silent' ($r.Code -eq 0 -and $r.Text -eq '')
} finally {
    Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue
}
if ($failed -gt 0) { "$failed case(s) failed"; exit 1 }
'all cases pass'
exit 0
