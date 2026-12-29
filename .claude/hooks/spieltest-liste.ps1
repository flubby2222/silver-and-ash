# Hook for UserPromptSubmit and for PostToolUse on Bash and PowerShell (issue #1153).
# Calls up the playtest list docs/spieltest-liste.md (#1151) when a playtest or a release comes up:
#   - a message of the human mentions Spieltest, Playtest or Release,
#   - a shell command touches a release (gh release, git tag, the release workflow).
# It tells the session how many rows are still open and which changelog entries under
# "Unveroeffentlicht" have no row yet. It never blocks; without the list it stays silent.
# -Root sets the repository root (default: CLAUDE_PROJECT_DIR, else the folder above .claude).
# Test: tools/spieltest-liste-hook.tests.ps1. Keep this file ASCII-only.
param([string]$Root = '')

try {
    [Console]::InputEncoding = New-Object System.Text.UTF8Encoding $false
    # A parent PowerShell 5.1 on code page 65001 puts a BOM in front of piped text; ConvertFrom-Json fails on it.
    $data = [Console]::In.ReadToEnd().TrimStart([char]0xFEFF) | ConvertFrom-Json

    $event = [string]$data.hook_event_name
    if ($event -eq 'UserPromptSubmit') {
        if ([string]$data.prompt -notmatch '(?i)spieltest|playtest|release') { exit 0 }
    } elseif ($event -eq 'PostToolUse') {
        if ([string]$data.tool_input.command -notmatch '(?i)\bgh\s+release\b|\bgit\s+tag\b|release\.yml') { exit 0 }
    } else { exit 0 }

    if ($Root -eq '') { $Root = $env:CLAUDE_PROJECT_DIR }
    if (-not $Root) { $Root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot) }
    $listFile = Join-Path $Root 'docs/spieltest-liste.md'
    if (-not (Test-Path -LiteralPath $listFile)) { exit 0 }
    $utf8 = New-Object System.Text.UTF8Encoding $false
    $list = [IO.File]::ReadAllText($listFile, $utf8)

    # Open rows: table rows whose verdict cell (second to last) is "offen" or starts with "offen (<date>)".
    $open = @($list -split "`n" | Where-Object { $_ -match '^\|.*\|\s*offen\s*(\([^|]*)?\|[^|]*\|\s*$' }).Count

    # Changelog entries of the first section whose issue numbers (in the bold title) are all missing in the list.
    $missing = @()
    $compared = $false
    $changelog = Join-Path $Root 'CHANGELOG.md'
    if (Test-Path -LiteralPath $changelog) {
        $compared = $true
        $section = 0
        foreach ($line in ([IO.File]::ReadAllText($changelog, $utf8) -split "`n")) {
            if ($line -match '^## ') { $section++; if ($section -gt 1) { break }; continue }
            if ($section -ne 1 -or $line -notmatch '^- \*\*(.+?)\*\*') { continue }
            $numbers = @([regex]::Matches($Matches[1], '#(\d+)') | ForEach-Object { $_.Groups[1].Value })
            if ($numbers.Count -eq 0) { continue }
            $found = $false
            foreach ($n in $numbers) { if ($list -match "#$n(?!\d)") { $found = $true } }
            if (-not $found) { $missing += ('#' + ($numbers -join ' #')) }
        }
    }

    $text = "Playtest list (hook spieltest-liste): docs/spieltest-liste.md has $open open rows."
    if ($missing.Count -gt 0) {
        $text += " Changelog entries without a row: $($missing -join ', '). Add them to the list first."
    } elseif ($compared) {
        $text += ' Every changelog entry under the first section has a row.'
    }
    $text += ' If this turn prepares a playtest or a release: read the list, show the human every open row in the chat ' +
        'together with the start command, and after the playtest ask for a verdict on each open row; ' +
        'a problem becomes an issue the same day. If the turn is about something else, ignore this note.'

    @{ hookSpecificOutput = @{ hookEventName = $event; additionalContext = $text } } | ConvertTo-Json -Depth 4 -Compress
} catch { }
exit 0
