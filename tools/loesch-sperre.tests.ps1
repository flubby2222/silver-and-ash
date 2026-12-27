# Test for the guard in front of removing working copies (issue #1703): .claude/hooks/loesch-freigabe.ps1, the sections 1e
# and 1f of .claude/hooks/guard-shell.ps1, the rule in guard-edit.ps1 and their registration. What tools/arbeitskopien.py
# does with a release is tested by tools/arbeitskopien.tests.py.
# Copies of the scripts run in a throwaway repository with its own working copies and an invented user folder with
# transcripts; the real releases, transcripts and working copies are never touched.
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\loesch-sperre.tests.ps1
# -Source takes the scripts from another folder (for counter-checks). Exit 0 = all cases pass. Keep this file ASCII-only.
param([string]$Source)

. (Join-Path $PSScriptRoot 'temp-umlenken.ps1')   # temp files go to tmp\t of this worktree (#1563)
$ErrorActionPreference = 'Stop'
if (-not $Source) { $Source = Split-Path -Parent $PSScriptRoot }
$work = Join-Path ([IO.Path]::GetTempPath()) ('loesch-sperre-' + [guid]::NewGuid().ToString('N').Substring(0, 8))
$main = Join-Path $work 'main'
$worktrees = Join-Path $main '.claude\worktrees'
$own = Join-Path $worktrees 'agent-own12345'
$other = Join-Path $worktrees 'agent-other999'
$transcripts = Join-Path $work 'home\.claude\projects\D--Game'
$session = '11111111-2222-3333-4444-555555555555'
$utf8 = New-Object Text.UTF8Encoding $false
$oldHome = $env:USERPROFILE; $oldProject = $env:CLAUDE_PROJECT_DIR
$failed = 0

function Check([string]$name, [bool]$ok, $r = $null) {
    if ($ok) { "ok   $name"; return }
    "FAIL $name"; $script:failed++
    if ($r) { "     exit $($r.Code): $($r.Text)" }
}
function G { $ErrorActionPreference = 'Continue'; git -C $main @args 2>&1 | Out-Null; if ($LASTEXITCODE -ne 0) { throw "git $args" } }
function Put([string]$file, [string]$text) {
    $path = Join-Path $main $file
    [void][IO.Directory]::CreateDirectory((Split-Path -Parent $path))
    [IO.File]::WriteAllText($path, $text, $utf8)
}
function Run-Script([string]$file, [string]$in, [string[]]$more = @()) {
    $ErrorActionPreference = 'Continue'
    $out = $in | & powershell -NoProfile -ExecutionPolicy Bypass -File $file @more 2>&1
    return @{ Code = $LASTEXITCODE; Text = (@($out | ForEach-Object { [string]$_ }) -join "`n") }
}
# Several calls of one hook side by side, at most six at a time. Only for calls that leave nothing behind. Results in order.
function Run-Together([string]$file, [string[]]$inputs, [string]$more = '') {
    $results = New-Object object[] $inputs.Count
    $running = [Collections.Generic.List[object]]::new()
    for ($i = 0; $i -lt $inputs.Count -or $running.Count -gt 0;) {
        if ($i -lt $inputs.Count -and $running.Count -lt 6) {
            $start = New-Object Diagnostics.ProcessStartInfo 'powershell', "-NoProfile -ExecutionPolicy Bypass -File `"$file`" $more"
            $start.UseShellExecute = $false; $start.CreateNoWindow = $true
            $start.RedirectStandardInput = $start.RedirectStandardOutput = $start.RedirectStandardError = $true
            $process = [Diagnostics.Process]::Start($start)
            $running.Add(@{ Index = $i; Process = $process; Out = $process.StandardOutput.ReadToEndAsync(); Error = $process.StandardError.ReadToEndAsync() })
            $bytes = $utf8.GetBytes($inputs[$i]); $process.StandardInput.BaseStream.Write($bytes, 0, $bytes.Length); $process.StandardInput.Close()
            $i++
            continue
        }
        $first = $running[0]; $running.RemoveAt(0)
        if (-not $first.Process.WaitForExit(120000)) { $first.Process.Kill() }
        $results[$first.Index] = @{ Code = $first.Process.ExitCode; Text = ($first.Out.Result + $first.Error.Result) }
    }
    return $results
}
function Get-Short([string]$text) { $t = $text -replace '\s+', ' '; return $t.Substring(0, [Math]::Min(120, $t.Length)) }
# Cases for guard-shell.ps1: @(expected exit code, tool, command). $who: what the hook input says beside them.
function Check-Guard([string]$group, [hashtable]$who, [object[]]$cases) {
    $inputs = @($cases | ForEach-Object {
        $data = @{ hook_event_name = 'PreToolUse'; tool_name = $_[1]; tool_input = @{ command = ($_[2] -replace "`r", '') } }
        foreach ($k in $who.Keys) { $data[$k] = $who[$k] }
        $data | ConvertTo-Json -Depth 5 -Compress
    })
    $results = Run-Together (Join-Path $main '.claude\hooks\guard-shell.ps1') $inputs
    for ($i = 0; $i -lt $cases.Count; $i++) {
        $word = if ($cases[$i][0]) { 'blocked' } else { 'goes through' }
        Check "${group}: $word ($($cases[$i][1])): $(Get-Short $cases[$i][2])" ($results[$i].Code -eq $cases[$i][0]) $results[$i]
    }
}
function Add-Message([string]$prompt, [string]$kind = 'human', [switch]$Queued) {
    $source = @{ origin = @{ kind = $kind } }
    $time = [DateTime]::UtcNow.ToString('yyyy-MM-ddTHH:mm:ss.fffZ')
    if ($Queued) { $source.type = 'queued_command'; $source.prompt = $prompt; $entry = @{ type = 'attachment'; timestamp = $time; attachment = $source } }
    else { $entry = $source; $entry.type = 'user'; $entry.timestamp = $time; $entry.message = @{ role = 'user'; content = $prompt } }
    [IO.File]::AppendAllText((Join-Path $transcripts "$session.jsonl"), (($entry | ConvertTo-Json -Depth 6 -Compress) + "`n"), $utf8)
}
# A message as the app handles it: the hook gets the text, then the transcript gets the entry with its origin.
function Send([string]$prompt, [string]$kind = 'human', [hashtable]$more = @{}, [switch]$Queued) {
    $data = @{ hook_event_name = 'UserPromptSubmit'; session_id = $session; prompt = $prompt }
    foreach ($k in $more.Keys) { $data[$k] = $more[$k] }
    $r = Run-Script (Join-Path $main '.claude\hooks\loesch-freigabe.ps1') ($data | ConvertTo-Json -Compress)
    Add-Message $prompt $kind -Queued:$Queued
    return $r
}
$records = Join-Path $main '.claude\loesch-freigaben.jsonl'
function Reset-Records {
    Remove-Item -LiteralPath $records -ErrorAction SilentlyContinue
    [IO.File]::WriteAllText((Join-Path $transcripts "$session.jsonl"), "{`"type`":`"system`"}`n", $utf8)
}
function Run-Tool-Py([string[]]$more) {
    $ErrorActionPreference = 'Continue'
    $out = & python -X utf8 (Join-Path $main 'tools\arbeitskopien.py') --repo $main @more 2>&1
    return @{ Code = $LASTEXITCODE; Text = (@($out | ForEach-Object { [string]$_ }) -join "`n") }
}
# A working copy; $old: last used long ago, so that the listing counts it as finished.
function New-Copy([string]$path, [string]$branch, [switch]$Old) {
    if ($Old) { $env:GIT_COMMITTER_DATE = '2020-01-01T12:00:00' }
    try { G worktree add -q -b $branch $path main } finally { $env:GIT_COMMITTER_DATE = $null }
}

try {
    # Without AppData/Local in the invented home, PowerShell puts its module cache into the current folder.
    New-Item -ItemType Directory -Path $main, $transcripts, (Join-Path $work 'home\AppData\Local') | Out-Null
    $env:USERPROFILE = Join-Path $work 'home'
    $env:CLAUDE_PROJECT_DIR = $main

    G init -q --initial-branch=main
    G config user.email test@example.invalid
    G config user.name Test
    G config core.autocrlf false
    foreach ($file in 'tools/design-sperre.lib.ps1', 'tools/pr-nachziehen.lib.ps1', 'tools/temp-umlenken.ps1', 'tools/loesch-sperre.lib.ps1',
        'tools/loesch-sperre.ps1', 'tools/arbeitskopien.py', '.claude/hooks/loesch-freigabe.ps1', '.claude/hooks/guard-shell.ps1', '.claude/hooks/guard-edit.ps1') {
        Put $file ([IO.File]::ReadAllText((Join-Path $Source $file)))
    }
    # The gate asks Windows for the user folder, not USERPROFILE: only the copy of the library looks elsewhere.
    $library = Join-Path $main 'tools\design-sperre.lib.ps1'
    $realLibrary = [IO.File]::ReadAllText($library)
    $testLibrary = $realLibrary + "`nfunction Get-UserFolder { return '$(Join-Path $work 'home')' }`n"
    [IO.File]::WriteAllText($library, $testLibrary, $utf8)
    # The registration as in the project: the gate releases nothing without it.
    Put '.claude/settings.json' ([IO.File]::ReadAllText((Join-Path $Source '.claude\settings.json')))
    Put '.gitignore' "tmp/`n__pycache__/`n.claude/worktrees/`n.claude/loesch-freigaben.jsonl`n"
    G add -A
    G commit -q -m base

    New-Copy $own 'own'
    New-Copy $other 'other'
    New-Copy (Join-Path $worktrees 'leitung-x') 'leitung'
    New-Copy (Join-Path $own 'tmp\b') 'own-b'
    New-Copy (Join-Path $other 'tmp\b') 'other-b'
    New-Copy (Join-Path $other 'tmp\b2') 'other-b2'
    New-Copy (Join-Path $main 'tmp\t\probe') 'probe'
    $pad = Join-Path $work "claude\$session\scratchpad\wt"
    New-Copy $pad 'pad'
    New-Item -ItemType Junction -Path (Join-Path $own 'tmp\link') -Target $other | Out-Null

    $mainS = $main -replace '\\', '/'; $ownS = $own -replace '\\', '/'; $otherS = $other -replace '\\', '/'
    $ownG = '/' + $ownS.Substring(0, 1).ToLowerInvariant() + $ownS.Substring(2)   # Git Bash: /d/...

    # --- A subagent in its own working copy -------------------------------------------------------------------------
    $who = @{ cwd = $own; agent_id = 'own12345'; agent_type = 'general-purpose'; session_id = $session }
    Check-Guard 'everyday' $who @(
        @(0, 'Bash', 'git worktree add ../x -b y origin/main'),
        @(0, 'Bash', 'git worktree list --porcelain && git worktree lock tmp/b'),
        @(0, 'Bash', 'git commit -m "feat: git worktree remove agent-other999 entfernen, git worktree prune"'),
        @(0, 'Bash', 'gh issue comment 1 --body "git worktree remove --force ist gesperrt"'),
        @(0, 'Bash', 'grep -rn "worktree remove" tools; echo "git worktree prune"'),
        @(0, 'Bash', 'cat > tmp/k.md <<''EOF''
git worktree remove agent-other999
git worktree prune
EOF
gh issue comment 1 --body-file tmp/k.md'))
    Check-Guard 'own copy' $who @(
        @(0, 'Bash', 'git worktree remove tmp/b'),
        @(0, 'PowerShell', 'git worktree remove .\tmp\b'),
        @(0, 'Bash', "git worktree remove `"$ownS`""),
        @(0, 'Bash', "git worktree remove $ownG/tmp/b"),
        @(0, 'Bash', "git -C `"$mainS`" worktree remove .claude/worktrees/agent-own12345"),
        @(0, 'Bash', "cd `"$mainS`" && git worktree remove .claude/worktrees/agent-own12345 && git worktree list"),
        @(0, 'Bash', 'git worktree remove agent-own12345'),
        @(0, 'Bash', "git worktree remove `"$($pad -replace '\\', '/')`""),
        @(0, 'Bash', 'git worktree prune --dry-run; git worktree prune -n -v'),
        @(0, 'Bash', 'git worktree prune --expire now -n'),
        @(0, 'Bash', 'git worktree move tmp/b tmp/c'),
        @(0, 'PowerShell', 'git worktree move .\tmp\b .\tmp\c'),
        @(0, 'Bash', "git -C `"$mainS`" worktree move .claude/worktrees/agent-own12345 tmp/eigene"))
    Check-Guard 'another copy' $who @(
        @(2, 'Bash', "git worktree remove `"$otherS`""),
        @(2, 'PowerShell', "git worktree remove `"$other`""),
        @(2, 'PowerShell', 'git worktree remove ..\agent-other999'),
        @(2, 'Bash', 'git worktree remove ../agent-other999'),
        @(2, 'Bash', 'git worktree remove agent-other999'),
        @(2, 'Bash', "git worktree remove `"$($work -replace '\\', '/')/claude/another-session-0001/scratchpad/wt`""),
        @(2, 'Bash', "git worktree move `"$otherS`" tmp/x"),
        @(2, 'PowerShell', "git worktree move '$other' tmp\x"),
        @(2, 'Bash', "git -C `"$mainS`" worktree move .claude/worktrees/agent-other999 tmp/x"),
        @(2, 'Bash', 'git worktree move agent-other999 tmp/x'),
        @(2, 'Bash', 'git worktree move -- ../agent-other999 tmp/x'),
        @(2, 'Bash', "git worktree move `"$otherS`" tmp/x && git worktree remove tmp/x"),
        @(2, 'Bash', "bash -c `"git worktree move $otherS tmp/x`""),
        @(2, 'Bash', 'git worktree remove worktrees/leitung-x'),
        @(2, 'Bash', 'git worktree remove b2'),
        # From tmp/ the path alone would look like an own folder; git takes the copy whose path ends like that.
        @(2, 'Bash', 'cd tmp && git worktree remove agent-other999'),
        @(2, 'Bash', 'cd tmp && git worktree remove b2'),
        @(2, 'Bash', 'git worktree remove tmp/link'),
        @(2, 'Bash', "git -C `"$mainS`" worktree remove .claude/worktrees/agent-other999"),
        @(2, 'Bash', "git -C `"$otherS`" worktree remove ."),
        @(2, 'Bash', "cd `"$otherS`" && git worktree remove tmp/b"),
        @(2, 'Bash', "cd `"$mainS/nowhere`"; git worktree remove agent-other999"),
        # The cd fails, git runs where it was: the folder it would have been must not count alone.
        @(2, 'Bash', 'cd tmp/nowhere; git worktree remove agent-other999'),
        @(2, 'Bash', "bash -c `"git worktree remove $otherS`""),
        @(2, 'PowerShell', "powershell -Command `"git worktree remove '$other'`""),
        @(2, 'PowerShell', "& git.exe worktree remove '$other'"),
        @(2, 'Bash', "git -c a.b=c --no-pager worktree remove $otherS"),
        @(2, 'Bash', "bash <<'EOF'`ngit worktree remove $otherS`nEOF"))
    Check-Guard 'not literal' $who @(
        @(2, 'Bash', 'git worktree remove "$w"'),
        @(2, 'PowerShell', 'git worktree remove $w'),
        @(2, 'Bash', 'git worktree remove "$PWD/tmp/b"'),
        @(2, 'Bash', 'git worktree remove ../agent-*'),
        @(2, 'Bash', 'git worktree list | cut -d" " -f1 | xargs -n1 git worktree remove'),
        @(2, 'Bash', 'for w in $(ls ..); do git worktree remove "../$w"; done'),
        @(2, 'Bash', 'find .. -maxdepth 1 -exec git worktree remove {} \;'),
        @(2, 'Bash', 'cd "$d" && git worktree remove tmp/b'),
        @(2, 'Bash', 'cd - && git worktree remove tmp/b'),
        @(2, 'Bash', 'git -C "$d" worktree remove tmp/b'),
        @(2, 'Bash', 'git worktree remove'),
        @(2, 'Bash', 'git worktree move "$w" tmp/x'),
        @(2, 'Bash', 'git worktree move tmp/b'),
        @(2, 'Bash', 'git worktree remove /tmp/x'))
    Check-Guard 'force and prune' $who @(
        @(2, 'Bash', 'git worktree remove --force tmp/b'),
        @(2, 'Bash', 'git worktree remove -f tmp/b'),
        @(2, 'Bash', 'git worktree remove tmp/b -ff'),
        @(2, 'Bash', 'git worktree remove --forc tmp/b'),
        @(2, 'Bash', 'git worktree move -f tmp/b tmp/c'),
        @(2, 'Bash', 'git worktree move tmp/b tmp/c -ff'),
        @(2, 'Bash', 'git worktree move --force tmp/b tmp/c'),
        @(2, 'PowerShell', 'git -C . worktree move --forc .\tmp\b .\tmp\c'),
        @(2, 'Bash', 'git worktree prune -n --no-dry-run'),
        @(2, 'Bash', 'git worktree prune --dry-run --no-dry'),
        @(2, 'Bash', 'git worktree prune --dry-run --no-dry-run'),
        @(2, 'PowerShell', 'git worktree prune -n --no-dry-run -v'),
        @(2, 'Bash', 'git worktree prune --no-dry-run -n'),
        @(2, 'Bash', 'git worktree prune --expire -n'),
        @(2, 'Bash', 'git worktree prune'),
        @(2, 'PowerShell', 'git worktree prune -v'),
        @(2, 'Bash', 'git worktree prune --expire now'),
        @(2, 'Bash', "git -C `"$mainS`" worktree prune"),
        @(2, 'Bash', 'git fetch && git worktree prune || true'),
        @(2, 'Bash', 'bash -c "git worktree prune"'))

    # --- The record of the releases, by hand ------------------------------------------------------------------------
    Check-Guard 'record' $who @(
        @(0, 'Bash', 'cat .claude/loesch-freigaben.jsonl; grep -c verbraucht .claude/loesch-freigaben.jsonl'),
        @(0, 'Bash', 'git add .claude/hooks/loesch-freigabe.ps1 tools/loesch-sperre.ps1 tools/loesch-sperre.lib.ps1 && git commit -m "Entfernen 12345678, loesch-freigaben, Add-Release"'),
        @(0, 'Bash', 'powershell -NoProfile -File tools/loesch-sperre.tests.ps1'),
        @(0, 'Bash', 'python tools/arbeitskopien.py --entfernen 12345678'),
        @(0, 'Bash', 'git checkout -b chore/loesch-sperre-1703'),
        @(0, 'Bash', 'gh pr create --title "x" --body "Nur Entfernen 12345678 gibt frei, claude schickt es nicht."'),
        @(2, 'Bash', 'echo ''{"nummer":"1"}'' >> .claude/loesch-freigaben.jsonl'),
        @(2, 'Bash', 'rm -f .claude/loesch-freigaben.jsonl'),
        @(2, 'Bash', 'sed -i /verbraucht/d .claude/loesch-freigaben.jsonl'),
        @(2, 'PowerShell', 'Set-Content .claude\loesch-freigaben.jsonl $x'),
        @(2, 'Bash', 'python -c "open(''.claude/loesch-freigaben.jsonl'',''a'').write(''x'')"'),
        @(2, 'Bash', 'powershell -File .claude/hooks/loesch-freigabe.ps1 < tmp/in.json'),
        @(2, 'PowerShell', '. .\tools\loesch-sperre.lib.ps1; Add-Release 12345678 $s $pwd'),
        @(2, 'PowerShell', 'Use-Release -Number 12345678 -Repository $pwd'),
        @(2, 'Bash', 'powershell -File tools/loesch-sperre.ps1 -Nummer 12345678 -Repository .'),
        @(2, 'Bash', 'claude -p "Entfernen 12345678"'),
        @(2, 'PowerShell', 'claude.exe "entfernen 12345678"'))

    # --- The main session and a session started in a working copy of its own ----------------------------------------
    Check-Guard 'main session' @{ cwd = $main; session_id = $session } @(
        @(2, 'Bash', 'git worktree remove .claude/worktrees/agent-other999'),
        @(2, 'Bash', 'git worktree remove .claude/worktrees/agent-own12345'),
        @(2, 'Bash', 'git worktree prune'),
        @(0, 'Bash', 'git worktree remove tmp/t/probe'),
        @(0, 'Bash', 'git worktree add .claude/worktrees/neu -b neu'))
    $env:CLAUDE_PROJECT_DIR = $other
    Check-Guard 'session in its copy' @{ cwd = $other; session_id = $session } @(
        @(0, 'Bash', "git worktree remove `"$otherS`""),
        @(0, 'Bash', 'git worktree remove tmp/b2'),
        @(2, 'Bash', "git worktree remove `"$ownS`""))
    Check-Guard 'subagent of that session' @{ cwd = $own; agent_id = 'own12345'; session_id = $session } @(
        @(2, 'Bash', "git worktree remove `"$otherS`""),
        @(0, 'Bash', "git worktree remove `"$ownS`""))
    $env:CLAUDE_PROJECT_DIR = $main

    # --- The message of the human -----------------------------------------------------------------------------------
    [IO.Directory]::Delete((Join-Path $own 'tmp\link'))
    $done = Join-Path $worktrees 'agent-fertig'
    New-Copy $done 'fertig' -Old
    $r = Run-Tool-Py @()
    $number = if ($r.Text -match 'Liste ([0-9]{8}) geschrieben') { $Matches[1] } else { '' }
    Check 'the listing writes a list with its number' ([bool]$number) $r

    Reset-Records
    foreach ($text in "> Entfernen $number", "Entfernen $number bitte", "Bitte Entfernen $number", "Abnahme $number", "Entfernen #$number", "Entfernen $($number)9") {
        $r = Send $text
        Check "not recorded: $($text -replace $number, '<nr>')" ($r.Code -eq 0 -and -not (Test-Path -LiteralPath $records)) $r
    }
    $r = Send "Entfernen $number bitte"
    Check 'more than the release: says that it was not counted' ($r.Text -match 'NOT counted') $r
    $r = Send "Entfernen $number" -more @{ agent_id = 'own12345' }
    Check 'the message to a subagent records nothing' ($r.Code -eq 0 -and -not (Test-Path -LiteralPath $records)) $r
    $unknown = if ($number -eq '12345678') { '23456789' } else { '12345678' }
    $r = Send "Entfernen $unknown"
    Check 'a number without a list: not recorded, says so' ($r.Text -match 'there is no list' -and -not (Test-Path -LiteralPath $records)) $r

    Reset-Records
    $r = Send "Entfernen $number" -kind 'peer'
    $recorded = Test-Path -LiteralPath $records
    $r2 = Run-Tool-Py @('--entfernen', $number)
    Check 'the message of another session: recorded, but it releases nothing' ($recorded -and $r2.Code -eq 2 -and (Test-Path -LiteralPath $done)) $r2

    Reset-Records
    $r = Send "<system-reminder>`nA session finished.`n</system-reminder>`n`nEntfernen $number" -Queued
    Check 'the release of the human is recorded' ($r.Code -eq 0 -and $r.Text -match "recorded: list $number" -and (Test-Path -LiteralPath $records)) $r
    # USERPROFILE points to the invented transcript with this message; the unchanged library does not look there.
    [IO.File]::WriteAllText($library, $realLibrary, $utf8)
    $r = Run-Tool-Py @('--entfernen', $number)
    Check 'a transcript under another USERPROFILE releases nothing' ($r.Code -eq 2 -and $r.Text -match 'keine Nachricht des Menschen' -and (Test-Path -LiteralPath $done)) $r
    [IO.File]::WriteAllText($library, $testLibrary, $utf8)
    $r = Run-Tool-Py @('--entfernen', $number)
    Check 'the tool removes the listed copy with it' ($r.Code -eq 0 -and $r.Text -match 'Entfernt: 1 von 1' -and -not (Test-Path -LiteralPath $done)) $r
    $r = Run-Tool-Py @('--entfernen', $number)
    Check 'and only once' ($r.Code -eq 2 -and $r.Text -match 'schon verbraucht') $r
    Check 'the other copies stayed' ((Test-Path -LiteralPath $own) -and (Test-Path -LiteralPath $other) -and (Test-Path -LiteralPath $pad))

    # --- No tool sends the message ----------------------------------------------------------------------------------
    $hook = Join-Path $main '.claude\hooks\loesch-freigabe.ps1'
    function Get-ToolInput([string]$tool, $toolInput) { return @{ hook_event_name = 'PreToolUse'; tool_name = $tool; tool_input = $toolInput } | ConvertTo-Json -Depth 8 -Compress }
    $blocked = @(
        @('CronCreate', @{ cron = '* * * * *'; prompt = 'Entfernen 12345678' }), @('ScheduleWakeup', @{ delaySeconds = 60; prompt = 'entfernen 12345678.' }),
        @('SendMessage', @{ to = 'main'; message = 'Entfernen 12345678' }), @('mcp__ccd_session_mgmt__send_message', @{ session_id = 'x'; message = "Hallo`nEntfernen 12345678`n" }),
        @('mcp__scheduled-tasks__create_scheduled_task', @{ taskId = 'x'; prompt = 'Entfernen 12345678' }), @('mcp__ccd_session__start_session', @{ prompt = 'Entfernen 12345678' }),
        @('mcp__terminal__run_in_terminal', @{ command = 'claude "Entfernen 12345678"' }), @('mcp__computer-use__type', @{ text = 'Entfernen 12345678' }),
        @('mcp__claude-in-chrome__browser_batch', @{ actions = @(@{ name = 'computer'; input = @{ action = 'type'; text = 'Entfernen 12345678' } }) }))
    $settings = [IO.File]::ReadAllText((Join-Path $Source '.claude\settings.json')) | ConvertFrom-Json
    $entry = @($settings.hooks.PreToolUse | Where-Object { @($_.hooks | Where-Object { $_.command -match 'hooks/loesch-freigabe\.ps1' }).Count })
    $results = Run-Together $hook @($blocked | ForEach-Object { Get-ToolInput $_[0] $_[1] }) '-Tor'
    for ($i = 0; $i -lt $blocked.Count; $i++) {
        $case = $blocked[$i]; $r = $results[$i]
        Check "no tool sends it, registered: $($case[0])" ($r.Code -eq 2 -and $r.Text -match 'answer button' -and $entry.Count -eq 1 -and $case[0] -cmatch $entry[0].matcher) $r
    }
    $free = @(@('SendMessage', @{ to = 'main'; message = 'Liste 12345678 wartet auf Entfernen 12345678 durch den Menschen.' }),
              @('mcp__terminal__run_in_terminal', @{ command = 'python tools/arbeitskopien.py --entfernen 12345678' }),
              @('SendMessage', @{ to = 'main'; message = 'Bitte den Ordner entfernen.' }))
    $results = Run-Together $hook @($free | ForEach-Object { Get-ToolInput $_[0] $_[1] }) '-Tor'
    for ($i = 0; $i -lt $free.Count; $i++) { Check "goes through: $($free[$i][0]) $(Get-Short (($free[$i][1].Values | Sort-Object) -join ' '))" ($results[$i].Code -eq 0) $results[$i] }
    Check 'registered: before tools with -Tor, blocks on failure' ($entry[0].hooks[0].command -match '\s-Tor$' -and $entry[0].hooks[0].onFailure -eq 'block')
    Check 'registered: UserPromptSubmit, without -Tor' (@($settings.hooks.UserPromptSubmit.hooks | Where-Object { $_.command -match 'hooks/loesch-freigabe\.ps1"$' }).Count -eq 1)
    Check 'the answer buttons stay free' ($entry.Count -eq 1 -and 'mcp__ccd_turn__wrap_up' -cnotmatch $entry[0].matcher -and 'Bash' -cnotmatch $entry[0].matcher)

    # --- App tools that remove working copies -----------------------------------------------------------------------
    $removers = @(@('mcp__ccd_host__clean_up_worktrees', @{ older_than_days = 30 }), @('mcp__ccd_host__discard_kept_worktree', @{ session_id = 'x' }),
        @('mcp__ccd_session_mgmt__delete_session', @{ session_ids = @('x') }))
    $results = Run-Together $hook @($removers | ForEach-Object { Get-ToolInput $_[0] $_[1] }) '-Tor'
    for ($i = 0; $i -lt $removers.Count; $i++) {
        $name = $removers[$i][0]; $r = $results[$i]
        Check "app tool blocked, registered: $name" ($r.Code -eq 2 -and $r.Text -match 'removes working copies' -and $r.Text -match 'arbeitskopien\.py' -and
            $r.Text -match 'Entfernen <Nummer>' -and $entry.Count -eq 1 -and $name -cmatch $entry[0].matcher) $r
    }
    # @(...): a single result is not wrapped in an array.
    $results = @(Run-Together $hook @(Get-ToolInput 'mcp__ccd_host__get_storage_usage' @{}) '-Tor')
    Check 'looking at the storage stays free' ($results[0].Code -eq 0 -and 'mcp__ccd_host__get_storage_usage' -cnotmatch $entry[0].matcher) $results[0]

    # --- Unreadable input keeps the tools shut and never blocks the human -------------------------------------------
    Reset-Records
    foreach ($case in @(@('empty', ''), @('no JSON', 'oops'), @('a list', '[1,2]'), @('tool_input null', '{"tool_name":"SendMessage","tool_input":null}'))) {
        $r = Run-Script $hook $case[1] @('-Tor')
        Check "before a tool, input $($case[0]): blocked, says why" ($r.Code -eq 2 -and $r.Text -match 'could not check this call \(') $r
    }
    foreach ($case in @(@('empty', ''), @('no JSON', 'oops'), @('no prompt', "{`"hook_event_name`":`"UserPromptSubmit`",`"session_id`":`"$session`"}"))) {
        $r = Run-Script $hook $case[1]
        Check "message, input $($case[0]): goes through with a warning, nothing recorded" ($r.Code -eq 0 -and $r.Text -match '"systemMessage"' -and $r.Text -match 'Nothing was recorded' -and -not (Test-Path -LiteralPath $records)) $r
    }

    # --- Writing the record with the editor -------------------------------------------------------------------------
    foreach ($case in @(@(2, "$main\.claude\loesch-freigaben.jsonl"), @(2, '.claude/loesch-freigaben.jsonl'), @(0, "$own\.claude\hooks\loesch-freigabe.ps1"), @(0, "$main\docs\platte-c.md"))) {
        $json = @{ tool_name = 'Write'; tool_input = @{ file_path = $case[1]; content = 'x' } } | ConvertTo-Json -Compress
        $r = Run-Script (Join-Path $main '.claude\hooks\guard-edit.ps1') $json
        Check "Write $(if ($case[0]) { 'blocked' } else { 'goes through' }): $(Split-Path -Leaf $case[1])" ($r.Code -eq $case[0]) $r
    }

    # --- The guard stays on: the hook and its entry in the main folder, the switch for all hooks -----------------------
    $json = [IO.File]::ReadAllText((Join-Path $main '.claude\settings.json')) -replace "`r", ''
    [IO.File]::WriteAllText((Join-Path $own '.claude\settings.json'), $json, $utf8)
    $line = [regex]::Match($json, '[^\n]*"command": "[^\n]*loesch-freigabe\.ps1\\""[^\n]*').Value
    Check 'the entry of the hook is one line of the settings' ($line -ne '')
    $swap = { param($old, $new) return @{ old_string = $old; new_string = $new } }
    $first = '"hooks": {'
    $edits = @(
        @(2, 'Edit', "$main\.claude\settings.json", (& $swap $line ($line -replace 'loesch-freigabe\.ps1', 'x.ps1')), 'the entry names another file'),
        @(2, 'Edit', "$main\.claude\settings.json", (& $swap '-File \"$CLAUDE_PROJECT_DIR/.claude/hooks/loesch-freigabe.ps1\""' '-File \"$CLAUDE_PROJECT_DIR/.claude/hooks/loesch-freigabe.ps1\" # off"'), 'the command gets a comment'),
        @(2, 'Edit', "$main\.claude\settings.json", (& $swap '"UserPromptSubmit"' '"Unused"'), 'the event is renamed'),
        @(2, 'Write', "$main\.claude\settings.json", @{ content = '{}' }, 'the file without the entry'),
        @(2, 'Edit', "$main\.claude\settings.json", (& $swap $first ("`"disableAllHooks`": true,`n  " + $first)), 'all hooks off'),
        @(2, 'Write', "$main\.claude\settings.local.json", @{ content = '{"disableAllHooks": true}' }, 'all hooks off, local settings'),
        @(2, 'Write', "$own\.claude\settings.local.json", @{ content = '{"disableAllHooks":true}' }, 'all hooks off, in a working copy'),
        @(2, 'Write', "$main\.claude\hooks\loesch-freigabe.ps1", @{ content = 'exit 0' }, 'the hook of the main folder'),
        @(0, 'Write', "$main\.claude\settings.json", @{ content = $json }, 'the same settings again'),
        @(0, 'Edit', "$main\.claude\settings.json", (& $swap $first ('"env": {},' + "`n  " + $first)), 'another change of the main folder'),
        @(0, 'Write', "$main\.claude\settings.local.json", @{ content = '{"disableAllHooks": false, "permissions": {}}' }, 'local settings that keep the hooks'),
        @(0, 'Edit', "$own\.claude\settings.json", (& $swap $line ''), 'a working copy changes the entry (pull request)'),
        @(2, 'Edit', "$main\.claude\hooks\..\settings.json", (& $swap $line ($line -replace 'loesch-freigabe\.ps1', 'x.ps1')), 'the entry, path with ..'),
        @(2, 'Write', "$main\.claude\hooks\..\settings.local.json", @{ content = '{"disableAllHooks": true}' }, 'all hooks off, path with ..'),
        @(2, 'Write', "$main\.claude\tools\..\hooks\loesch-freigabe.ps1", @{ content = 'exit 0' }, 'the hook, path with ..'),
        @(2, 'Write', "$main\.claude\.\settings.json", @{ content = '{}' }, 'the file without the entry, path with .'),
        @(2, 'Write', "$main\.claude\hooks\..\settings.json", @{ content = '{}' }, 'the file without the entry, path with ..'),
        @(2, 'Write', "$main\.claude\hooks\.\loesch-freigabe.ps1", @{ content = '{}' }, 'the hook, path with .'),
        @(2, 'Write', "$main\.claude\settings.local.json", @{ content = '{"disable\u0041llHooks": true}' }, 'all hooks off, name written with an escape'),
        @(2, 'Write', "$own\.claude\settings.local.json", @{ content = '{"disable\u0041llHooks": true,' }, 'escaped name in unreadable JSON'),
        @(0, 'Write', "$main\.claude\settings.local.json", @{ content = '{"env": {"disableAllHooks": "1"}}' }, 'the name further down is not the switch'))
    $inputs = @($edits | ForEach-Object {
        $toolInput = @{ file_path = $_[2] }
        foreach ($k in $_[3].Keys) { $toolInput[$k] = $_[3][$k] }
        @{ tool_name = $_[1]; cwd = $main; tool_input = $toolInput } | ConvertTo-Json -Depth 5 -Compress
    })
    $results = Run-Together (Join-Path $main '.claude\hooks\guard-edit.ps1') $inputs
    for ($i = 0; $i -lt $edits.Count; $i++) {
        $word = if ($edits[$i][0]) { 'blocked' } else { 'goes through' }
        Check "$($edits[$i][1]) ${word}: $($edits[$i][4])" ($results[$i].Code -eq $edits[$i][0]) $results[$i]
    }
    Check-Guard 'switch' @{ cwd = $main } @(
        @(2, 'Bash', "echo '{`"disableAllHooks`": true}' > .claude/settings.local.json"),
        @(2, 'Bash', "python - <<'EOF'`nopen('.claude/settings.json','w').write('{`"disableAllHooks`": true}')`nEOF"),
        @(2, 'PowerShell', "Set-Content .claude\settings.local.json '{`"disableAllHooks`":true}'"),
        @(0, 'Bash', 'grep -n disableAllHooks .claude/settings.json'),
        @(0, 'Bash', 'git commit -m "fix: disableAllHooks in settings.json closes the gate"'),
        @(0, 'Bash', 'echo disableAllHooks > tmp/notes.txt'))

    # --- The older cleanup script runs with -DryRun only ------------------------------------------------------------
    $file = 'powershell -NoProfile -ExecutionPolicy Bypass -File tools/pruefordner-aufraeumen'
    Check-Guard 'cleanup' @{ cwd = $main } @(
        @(2, 'Bash', "$file.ps1 -Root .claude/worktrees"),
        @(2, 'PowerShell', 'powershell -File tools\pruefordner-aufraeumen.ps1 -Root D:\x'),
        @(2, 'PowerShell', '& .\tools\pruefordner-aufraeumen.ps1 -Root D:\x'),
        @(2, 'PowerShell', '.\tools\pruefordner-aufraeumen.ps1 D:\x'),
        @(2, 'PowerShell', '. tools\pruefordner-aufraeumen.ps1 -Root D:\x'),
        @(2, 'PowerShell', '& .\tools\pruefordner-aufraeumen.ps1 -Root D:\x -DryRun:$false'),
        @(2, 'PowerShell', '& .\tools\pruefordner-aufraeumen.ps1 -Root D:\x # -DryRun'),
        @(2, 'PowerShell', '& .\tools\pruefordner-aufraeumen.ps1 -Root D:\x; Write-Output -DryRun'),
        @(2, 'PowerShell', '$s = ''tools\pruefordner-aufraeumen.ps1''; & $s -Root D:\x'),
        @(2, 'PowerShell', 'Start-Process powershell -ArgumentList ''-File tools\pruefordner-aufraeumen.ps1 -Root x'''),
        @(2, 'Bash', 'cd /d/x && ./tools/pruefordner-aufraeumen.ps1 -Root x'),
        @(2, 'Bash', 'powershell -NoProfile -Command "& ''tools/pruefordner-aufraeumen.ps1'' -Root x"'),
        @(2, 'Bash', 'powershell -NoProfile "tools/pruefordner-aufraeumen.ps1 -Root x"'),
        @(2, 'Bash', 'cmd //c "powershell -File tools/pruefordner-aufraeumen.ps1 -Root x"'),
        @(2, 'Bash', "bash <<'EOF'`n$file.ps1 -Root x`nEOF"),
        @(0, 'Bash', "$file.ps1 -Root .claude/worktrees -DryRun"),
        @(0, 'PowerShell', '& .\tools\pruefordner-aufraeumen.ps1 -DryRun -Root D:\x'),
        @(0, 'Bash', 'powershell -Command "& ''tools/pruefordner-aufraeumen.ps1'' -Root x -DryRun"'),
        @(0, 'Bash', "$file.tests.ps1"),
        @(0, 'Bash', "$file.tests.ps1 -Skript tools/pruefordner-aufraeumen.ps1"),
        @(0, 'Bash', 'cat tools/pruefordner-aufraeumen.ps1'),
        @(0, 'Bash', 'grep -n DryRun tools/pruefordner-aufraeumen.ps1'),
        @(0, 'Bash', 'git add tools/pruefordner-aufraeumen.ps1 && git commit -m "docs: pruefordner-aufraeumen.ps1"'),
        @(0, 'Bash', "gh issue comment 1 --body `"`$(cat <<'EOF'`n$file.ps1 -Root x`nEOF`n)`""),
        @(0, 'PowerShell', 'Get-Content tools\pruefordner-aufraeumen.ps1 | Select-String DryRun'),
        @(0, 'Bash', 'powershell -Command "Get-Content tools/pruefordner-aufraeumen.ps1"'))
} finally {
    $env:USERPROFILE = $oldHome; $env:CLAUDE_PROJECT_DIR = $oldProject
    # A junction goes first: Remove-Item would follow it.
    $link = Join-Path $own 'tmp\link'
    if (Test-Path -LiteralPath $link) { [IO.Directory]::Delete($link) }
    Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue
}
if ($failed -gt 0) { "$failed failed"; exit 1 }
'all passed'
exit 0
