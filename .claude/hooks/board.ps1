# Keeps the Kanban board current (issue #1642). Registered in .claude/settings.json for:
#   PreToolUse Agent|Task     a new session needs an issue number; a building session sets "In Arbeit"
#   PostToolUse Bash|PowerShell  gh pr create / gh pr merge / gh issue close move the card
#   UserPromptSubmit          a message of the human: one line with the cards in "Wartet auf dich"
#   Stop                      blocks while board and open PRs contradict each other
# A new folder vorlagen/offen/<nr>-... sets the card to "Wartet auf dich" (seen at the three events after PreToolUse).
# Only the main session: no subagent (agent_id) and no session in a worktree (.git is a file there).
# The rules and all access to GitHub are in tools/board.py. Only the number-less Agent call and a contradiction
# block (exit 2); a failure of gh or of this hook is one warning line (exit 1) and blocks nothing.
# -Root and -Board exist for the test only. Test: tools/board-hooks.tests.ps1. Keep this file ASCII-only.
param([string]$Root = '', [string]$Board = '')

$readOnlyAgents = @('Explore', 'Plan', 'claude-code-guide', 'web-fetch', 'fork')
$checkingAgents = @('reviewer', 'tester')
$lineMax = 300

function Stop-Warn([string]$text) {
    $line = ($text -replace '\s+', ' ').Trim()
    if ($line.Length -gt $lineMax) { $line = $line.Substring(0, $lineMax) }
    [Console]::Error.WriteLine($line)
    exit 1
}

# Runs tools/board.py; returns exit code and output lines.
function Invoke-Board([string[]]$arguments) {
    $out = @(& python $Board @arguments --cache $stateFolder --vorlagen $offen --frist 4 2>&1 | ForEach-Object { [string]$_ })
    return @{ Code = $LASTEXITCODE; Lines = $out }
}

# A card move; returns $true when it worked. A failure is reported once at the end.
function Set-Card([string[]]$arguments) {
    $r = Invoke-Board ($arguments + '--anwenden')
    if ($r.Code -eq 0) { return $true }
    $script:warnings += "$($arguments -join ' '): $($r.Lines[-1])"
    return $false
}

# Folders that are new since the last look set their card. The first look only records what is there.
function Sync-Folders {
    $now = @()
    if (Test-Path -LiteralPath $offen) {
        $now = @(Get-ChildItem -LiteralPath $offen -Directory | Where-Object { $_.Name -match '^\d+-' } | ForEach-Object { $_.Name })
    }
    $file = Join-Path $stateFolder 'folders-seen.txt'
    if (-not (Test-Path -LiteralPath $file)) { [IO.File]::WriteAllLines($file, [string[]]$now); return }
    $seen = @([IO.File]::ReadAllLines($file))
    $keep = @()
    foreach ($name in $now) {
        if ($seen -contains $name) { $keep += $name; continue }
        $nr = [regex]::Match($name, '^\d+').Value
        if (Set-Card @('--vorlage', $nr)) { $keep += $name }
    }
    [IO.File]::WriteAllLines($file, [string[]]$keep)
}

# The numbers a session may be started for, best first: "Issue #n" in the description, then in the prompt, then
# every "#n". Six digits and more are colours like #331111, not numbers of this repository. board.py takes the
# first one that is an open issue.
function Get-IssueNumbers([string]$description, [string]$prompt) {
    $numbers = @()
    foreach ($pattern in '(?i)\bissue\s*#?(\d{1,5})\b', '#(\d{1,5})\b') {
        foreach ($text in $description, $prompt) {
            foreach ($m in [regex]::Matches($text, $pattern)) {
                if ($numbers -notcontains $m.Groups[1].Value) { $numbers += $m.Groups[1].Value }
            }
        }
    }
    return @($numbers | Select-Object -First 5)
}

function On-AgentStart($data) {
    $type = [string]$data.tool_input.subagent_type
    if ($readOnlyAgents -contains $type) { exit 0 }
    $numbers = @(Get-IssueNumbers ([string]$data.tool_input.description) ([string]$data.tool_input.prompt))
    if ($numbers.Count -eq 0) {
        [Console]::Error.WriteLine("Board: Der Auftrag nennt keine Issue-Nummer. Jede Sitzung gehoert zu einem Issue: '#<nr>' in Beschreibung oder Auftrag schreiben (frei nur fuer $($readOnlyAgents -join ', ')).")
        exit 2
    }
    if ($checkingAgents -notcontains $type) { [void](Set-Card (@('--sitzung') + $numbers)) }
}

# The part of a command line that belongs to "gh <what> <verb>", or $null. Another repository (-R) gives $null.
function Get-GhCall([string]$command, [string]$what, [string]$verb) {
    $m = [regex]::Match($command, "(?m)(?:^|[;&|(])\s*gh(?<a>(?:\s+(?:-R|--repo)[\s=]+\S+)?)\s+$what\s+$verb\b(?<b>[^;&|\r\n]*)")
    if (-not $m.Success) { return $null }
    $call = $m.Groups['a'].Value + ' ' + $m.Groups['b'].Value
    $repo = [regex]::Match($call, '(?:-R|--repo)[\s=]+["'']?([^\s"'']+)')
    if ($repo.Success -and $repo.Groups[1].Value -notmatch '(?i)flubby2222/silver-and-ash') { return $null }
    return $call
}

# The number in the arguments of a gh call: a URL or a bare number (not inside quotes or an option).
function Get-CallNumber([string]$call) {
    $bare = $call -replace '"[^"]*"', ' ' -replace '''[^'']*''', ' '
    $m = [regex]::Match($bare, '(?:pull|issues)/(\d+)')
    if (-not $m.Success) { $m = [regex]::Match($bare, '(?<=\s)#?(\d+)(?=\s|$)') }
    if ($m.Success) { return $m.Groups[1].Value }
    return ''
}

function On-Command($data) {
    $command = [string]$data.tool_input.command
    if ($null -ne (Get-GhCall $command 'pr' 'create')) {
        $answer = $data.tool_response | ConvertTo-Json -Depth 4 -Compress
        $m = [regex]::Match([string]$answer, 'silver-and-ash(?:/|\\/)pull(?:/|\\/)(\d+)')
        if ($m.Success) { [void](Set-Card @('--pr', $m.Groups[1].Value)) }
    }
    $call = Get-GhCall $command 'pr' 'merge'
    if ($null -ne $call) {
        $nr = Get-CallNumber $call
        if ($nr) { [void](Set-Card @('--pr', $nr)) }
    }
    $call = Get-GhCall $command 'issue' 'close'
    if ($null -ne $call) {
        $nr = Get-CallNumber $call
        if ($nr) { [void](Set-Card @('--geschlossen', $nr)) }
    }
    Sync-Folders
}

# Task notifications, reports of agents and other sessions, summaries: they start a turn, but nobody answered.
function Test-Automatic([string]$prompt) {
    $start = $prompt.TrimStart()
    if ($start.StartsWith('<pasted_content')) { return $false }
    return $start -match '^(<|\[|Another Claude session sent a message|This session is being continued)'
}

function On-Prompt($data) {
    Sync-Folders
    if (Test-Automatic ([string]$data.prompt)) { return }
    $r = Invoke-Board @('--wartet')
    if ($r.Code -ne 0) { $script:warnings += "--wartet: $($r.Lines[-1])"; return }
    if ($r.Lines.Count -eq 0) { return }
    @{ hookSpecificOutput = @{ hookEventName = 'UserPromptSubmit'; additionalContext = $r.Lines[0] } } | ConvertTo-Json -Depth 4 -Compress
}

# Blocks each contradiction once per turn: the second stop of a turn passes unless there is something new.
function On-Stop($data) {
    Sync-Folders
    $r = Invoke-Board @('--pruefen', '--nur-widersprueche', '--kurz')
    if ($r.Code -eq 0) { return }
    if ($r.Code -ne 3) { Stop-Warn "Board nicht geprueft: $($r.Lines[-1])" }

    $keys = @($r.Lines | ForEach-Object { ($_ -split "`t")[0] })
    $texts = @($r.Lines | ForEach-Object { ($_ -split "`t")[1] })
    $session = [string]$data.session_id -replace '[^\w-]', ''
    $file = Join-Path $stateFolder "stop-$session.txt"
    $told = @()
    if ($data.stop_hook_active -and (Test-Path -LiteralPath $file)) { $told = @([IO.File]::ReadAllLines($file)) }
    $new = @($keys | Where-Object { $told -notcontains $_ })
    if ($new.Count -eq 0) { return }
    [IO.File]::WriteAllLines($file, [string[]](@($told) + $new))

    $tail = ' -> Karte setzen (python tools/board.py --pruefen).'
    $line = 'Board widerspricht sich: ' + ($texts -join '; ')
    if ($line.Length + $tail.Length -gt $lineMax) { $line = $line.Substring(0, $lineMax - $tail.Length - 4) + ' ...' }
    [Console]::Error.WriteLine($line + $tail)
    exit 2
}

$warnings = @()
try {
    [Console]::InputEncoding = New-Object System.Text.UTF8Encoding $false
    [Console]::OutputEncoding = New-Object System.Text.UTF8Encoding $false
    $env:PYTHONIOENCODING = 'utf-8'
    # A parent PowerShell 5.1 on code page 65001 puts a BOM in front of piped text; ConvertFrom-Json fails on it.
    $data = [Console]::In.ReadToEnd().TrimStart([char]0xFEFF) | ConvertFrom-Json

    if ($data.agent_id -or $data.agent_type) { exit 0 }
    if ($Root -eq '') { $Root = $env:CLAUDE_PROJECT_DIR }
    if (-not $Root) { $Root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot) }
    if (-not (Test-Path -LiteralPath (Join-Path $Root '.git') -PathType Container)) { exit 0 }

    if ($Board -eq '') { $Board = Join-Path $Root 'tools/board.py' }
    if (-not (Test-Path -LiteralPath $Board)) { exit 0 }
    $offen = Join-Path $Root 'vorlagen/offen'
    $stateFolder = Join-Path $Root 'tmp/board-hooks'
    [void][IO.Directory]::CreateDirectory($stateFolder)

    switch ([string]$data.hook_event_name) {
        'PreToolUse' { if ([string]$data.tool_name -match '^(Agent|Task)$') { On-AgentStart $data } }
        'PostToolUse' { if ([string]$data.tool_name -match '^(Bash|PowerShell)$') { On-Command $data } }
        'UserPromptSubmit' { On-Prompt $data }
        'Stop' { On-Stop $data }
    }
    if ($warnings.Count -gt 0) { Stop-Warn "Board-Hook: $($warnings -join '; ')" }
    exit 0
} catch {
    Stop-Warn "board-hook: warning, not checked: $($_.Exception.Message)"
}
