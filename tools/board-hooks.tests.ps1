# Test for .claude/hooks/board.ps1 (issue #1642), without network: a stand-in for tools/board.py writes down every
# call and gives fixed answers; the hook is fed the way Claude Code does it (JSON on stdin). The rules behind the
# calls are tested in tools/board.tests.py. The last case checks that the real board.py knows every call.
#   powershell -NoProfile -File tools\board-hooks.tests.ps1
# Exit 0 = all cases pass. Keep this file ASCII-only.
. (Join-Path $PSScriptRoot 'temp-umlenken.ps1')   # temp files go to tmp\t of this worktree (#1563)
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$hook = Join-Path $repo '.claude/hooks/board.ps1'
$work = Join-Path ([IO.Path]::GetTempPath()) ('board-hooks-test-' + [guid]::NewGuid().ToString('N'))
$utf8 = New-Object Text.UTF8Encoding $false
[Console]::OutputEncoding = $utf8
$failed = 0

$main = Join-Path $work 'main'          # main checkout: .git is a folder
$worktree = Join-Path $work 'worktree'  # session in a worktree: .git is a file
New-Item -ItemType Directory -Path (Join-Path $main '.git'), (Join-Path $main 'vorlagen/offen'), $worktree | Out-Null
[IO.File]::WriteAllText((Join-Path $worktree '.git'), 'gitdir: elsewhere')
$stub = Join-Path $work 'stub.py'
$log = Join-Path $work 'calls.txt'
$answers = Join-Path $work 'answers.json'
$allCalls = New-Object Collections.Generic.List[string]
[IO.File]::WriteAllText($stub, @'
import json, pathlib, sys
here = pathlib.Path(__file__).parent
with open(here / "calls.txt", "a", encoding="utf-8") as log:
    log.write(json.dumps(sys.argv[1:]) + "\n")
answers = json.loads((here / "answers.json").read_text(encoding="utf-8"))
code, out = answers.get(sys.argv[1], [0, ""])
sys.stdout.reconfigure(encoding="utf-8")
if out:
    print(out)
sys.exit(code)
'@, $utf8)

# Calls the hook; .Calls are the calls of board.py without the three fixed options at the end.
function Run-Hook([hashtable]$in, [hashtable]$reply = @{}, [string]$root = $main) {
    [IO.File]::WriteAllText($answers, ($reply | ConvertTo-Json -Depth 4 -Compress), $utf8)
    [IO.File]::WriteAllText($log, '')
    $psi = New-Object Diagnostics.ProcessStartInfo 'powershell.exe'
    $psi.Arguments = "-NoProfile -ExecutionPolicy Bypass -File `"$hook`" -Root `"$root`" -Board `"$stub`""
    $psi.RedirectStandardInput = $true; $psi.RedirectStandardError = $true; $psi.RedirectStandardOutput = $true
    $psi.StandardOutputEncoding = $utf8; $psi.StandardErrorEncoding = $utf8
    $psi.UseShellExecute = $false
    $p = [Diagnostics.Process]::Start($psi)
    $bytes = $utf8.GetBytes(($in | ConvertTo-Json -Depth 5 -Compress))
    $p.StandardInput.BaseStream.Write($bytes, 0, $bytes.Length); $p.StandardInput.Close()
    $out = $p.StandardOutput.ReadToEnd(); $err = $p.StandardError.ReadToEnd(); $p.WaitForExit()
    $calls = @()
    foreach ($line in [IO.File]::ReadAllLines($log)) {
        $allCalls.Add($line)
        $a = @($line | ConvertFrom-Json | ForEach-Object { $_ })
        $end = [Array]::IndexOf([string[]]$a, '--cache')
        $calls += ($a[0..($end - 1)] -join ' ')
    }
    return @{ Code = $p.ExitCode; Out = $out.Trim(); Err = $err.Trim(); Calls = ($calls -join ' | ') }
}
function Check([string]$name, [bool]$ok, $r = $null) {
    if ($ok) { "ok   $name" } else {
        "FAIL $name"; if ($r) { "     code=$($r.Code) calls=[$($r.Calls)] out=[$($r.Out)] err=[$($r.Err)]" }; $script:failed++
    }
}
function Silent($r) { $r.Code -eq 0 -and $r.Out -eq '' -and $r.Err -eq '' -and $r.Calls -eq '' }
function AgentStart([string]$type, [string]$description, [string]$prompt) {
    @{ hook_event_name = 'PreToolUse'; tool_name = 'Agent'; session_id = 's1'
       tool_input = @{ subagent_type = $type; description = $description; prompt = $prompt } }
}
function Command([string]$command, [string]$stdout = '') {
    @{ hook_event_name = 'PostToolUse'; tool_name = 'Bash'; tool_input = @{ command = $command }
       tool_response = @{ stdout = $stdout; stderr = '' } }
}
function Prompt([string]$text) { @{ hook_event_name = 'UserPromptSubmit'; prompt = $text } }
function Stop([bool]$active = $false) { @{ hook_event_name = 'Stop'; session_id = 's1'; stop_hook_active = $active } }
$state = Join-Path $main 'tmp/board-hooks'
function Reset-State { Remove-Item -LiteralPath $state -Recurse -Force -ErrorAction SilentlyContinue }

try {
    # --- only the main session ---
    $inSubagent = AgentStart 'general-purpose' 'no number' 'do it'; $inSubagent.agent_id = 'a1b2'
    Check 'subagent (agent_id): silent, also without issue number' (Silent ($r = Run-Hook $inSubagent)) $r
    $typed = Stop; $typed.agent_type = 'tester'
    Check 'subagent (agent_type): silent at Stop' (Silent ($r = Run-Hook $typed @{ '--pruefen' = @(3, "a`tb") })) $r
    $r = Run-Hook (AgentStart 'general-purpose' 'no number' 'do it') @{} $worktree
    Check 'session in a worktree: silent' (Silent $r) $r
    $r = Run-Hook (Stop) @{ '--pruefen' = @(3, "a`tb") } $worktree
    Check 'session in a worktree: no block' (Silent $r) $r

    # --- PreToolUse Agent ---
    $r = Run-Hook (AgentStart 'general-purpose' 'fix the thing' 'no number here')
    Check 'start without issue number: blocked' ($r.Code -eq 2 -and $r.Err -match 'Issue-Nummer' -and $r.Err.Length -le 300) $r
    foreach ($type in 'Explore', 'Plan', 'claude-code-guide', 'web-fetch', 'fork') {
        Check "read-only agent $type without number: silent" (Silent ($r = Run-Hook (AgentStart $type 'look' 'look around'))) $r
    }
    $r = Run-Hook (AgentStart 'general-purpose' 'Board (#1642)' 'see PR #9')
    Check 'building session: In Arbeit' ($r.Code -eq 0 -and $r.Calls -eq '--sitzung 1642 9 --anwenden' -and $r.Out -eq '') $r
    $r = Run-Hook (AgentStart 'grafikdesigner' 'doors' 'compare PR #9, then Issue #1574.')
    Check 'the number named as Issue comes first' ($r.Calls -eq '--sitzung 1574 9 --anwenden') $r
    $r = Run-Hook (AgentStart 'grafikdesigner' 'colour #331111' 'paint it #402020, see #1574')
    Check 'colour values are no numbers' ($r.Calls -eq '--sitzung 1574 --anwenden') $r
    $r = Run-Hook (AgentStart 'grafikdesigner' 'colour' 'paint it #331111')
    Check 'only a colour: blocked like no number' ($r.Code -eq 2) $r
    foreach ($type in 'reviewer', 'tester') {
        $r = Run-Hook (AgentStart $type 'PR for #7' 'check it')
        Check "$type with number: allowed, no card move" (Silent $r) $r
    }
    $r = Run-Hook (AgentStart 'reviewer' 'check' 'no number')
    Check 'reviewer without number: blocked' ($r.Code -eq 2) $r
    $r = Run-Hook (AgentStart 'general-purpose' '#5' 'x') @{ '--sitzung' = @(2, 'Abbruch: kein Netz') }
    Check 'gh failure at a start: warns, does not block' ($r.Code -eq 1 -and $r.Err -match 'kein Netz' -and ($r.Err -split "`n").Count -eq 1) $r

    # --- PostToolUse: gh pr create / merge, gh issue close ---
    Reset-State
    $r = Run-Hook (Command 'gh pr create --title "x #3" -R flubby2222/silver-and-ash' "https://github.com/flubby2222/silver-and-ash/pull/1700`n")
    Check 'pr create: card to Pruefung' ($r.Code -eq 0 -and $r.Calls -eq '--pr 1700 --anwenden' -and $r.Out -eq '') $r
    $r = Run-Hook (Command 'gh pr merge 1700 --merge')
    Check 'pr merge: sync the PR' ($r.Calls -eq '--pr 1700 --anwenden') $r
    $r = Run-Hook (Command 'cd x && gh -R flubby2222/silver-and-ash pr merge --subject "Fix 2" 1701 --auto')
    Check 'pr merge with -R, chain and quoted number' ($r.Calls -eq '--pr 1701 --anwenden') $r
    $r = Run-Hook (Command 'git pull; gh issue close 42 -c "done"')
    Check 'issue close: card to Fertig' ($r.Calls -eq '--geschlossen 42 --anwenden') $r
    $r = Run-Hook (Command 'gh issue close https://github.com/flubby2222/silver-and-ash/issues/43')
    Check 'issue close by URL' ($r.Calls -eq '--geschlossen 43 --anwenden') $r
    foreach ($command in 'git status', 'gh pr view 5', 'echo "run gh pr merge 5 later"', 'gh issue close 5 -R other/repo', 'gh pr merge 5 --repo=other/repo') {
        Check "other command silent: $command" (Silent ($r = Run-Hook (Command $command))) $r
    }

    # --- new folder under vorlagen/offen ---
    Reset-State
    $offen = Join-Path $main 'vorlagen/offen'
    New-Item -ItemType Directory -Path (Join-Path $offen '10-old') | Out-Null
    $r = Run-Hook (Command 'git status')
    Check 'first look: only records, no card moves' (Silent $r) $r
    New-Item -ItemType Directory -Path (Join-Path $offen '11-new'), (Join-Path $offen 'no-number') | Out-Null
    $r = Run-Hook (Command 'git status')
    Check 'new folder: card to Wartet' ($r.Calls -eq '--vorlage 11 --anwenden') $r
    Check 'second look: silent' (Silent ($r = Run-Hook (Command 'git status'))) $r
    New-Item -ItemType Directory -Path (Join-Path $offen '12-new') | Out-Null
    $r = Run-Hook (Command 'git status') @{ '--vorlage' = @(2, 'Abbruch: kein Netz') }
    Check 'failed move: warns' ($r.Code -eq 1 -and $r.Err -match 'kein Netz') $r
    $r = Run-Hook (Command 'git status')
    Check 'failed move: tried again' ($r.Calls -eq '--vorlage 12 --anwenden') $r
    Remove-Item -LiteralPath $offen -Recurse -Force; New-Item -ItemType Directory -Path $offen | Out-Null

    # --- UserPromptSubmit ---
    $line = 'Wartet auf dich: #5 Tuer. Ist das eine Antwort darauf? Dann am Issue eintragen und Karte weitersetzen.'
    $r = Run-Hook (Prompt 'passt so') @{ '--wartet' = @(0, $line) }
    Check 'message of the human: one line with the waiting cards' ($r.Code -eq 0 -and $r.Calls -eq '--wartet' -and ($r.Out | ConvertFrom-Json).hookSpecificOutput.additionalContext -eq $line) $r
    $r = Run-Hook (Prompt '<pasted_content id="1">log</pasted_content>') @{ '--wartet' = @(0, $line) }
    Check 'pasted text is a message of the human' ($r.Calls -eq '--wartet') $r
    $r = Run-Hook (Prompt 'hallo')
    Check 'nothing waiting: no output' ($r.Code -eq 0 -and $r.Out -eq '' -and $r.Err -eq '') $r
    foreach ($text in '<task-notification><task-id>1</task-id></task-notification>', '<agent-message from="a1">done</agent-message>',
        'Another Claude session sent a message: <agent-message from="a1">', '<cross-session-message from="x">', 'This session is being continued from a previous one', '<system-reminder>x</system-reminder>') {
        $r = Run-Hook (Prompt $text) @{ '--wartet' = @(0, $line) }
        Check "automatic message silent: $($text.Substring(0, 20))" (Silent $r) $r
    }

    # --- Stop ---
    Reset-State
    $r = Run-Hook (Stop)
    Check 'no contradiction: silent' ($r.Code -eq 0 -and $r.Out -eq '' -and $r.Err -eq '' -and $r.Calls -eq '--pruefen --nur-widersprueche --kurz') $r
    $found = @{ '--pruefen' = @(3, "ohne1`t#1: in Pr$([char]0xFC)fung ohne offenen PR") }
    $r = Run-Hook (Stop) $found
    Check 'contradiction: blocked in one line, umlaut intact' ($r.Code -eq 2 -and $r.Err -match "#1: in Pr$([char]0xFC)fung" -and $r.Err.Length -le 300 -and ($r.Err -split "`n").Count -eq 1) $r
    $r = Run-Hook (Stop $true) $found
    Check 'same contradiction again in the turn: passes' ($r.Code -eq 0 -and $r.Err -eq '') $r
    $two = @{ '--pruefen' = @(3, "ohne1`ta`nzu2`tsecond") }
    $r = Run-Hook (Stop $true) $two
    Check 'a new contradiction in the turn: blocked' ($r.Code -eq 2) $r
    $r = Run-Hook (Stop $true) $two
    Check 'and then passes: no loop' ($r.Code -eq 0) $r
    $r = Run-Hook (Stop) $found
    Check 'next turn: blocked again' ($r.Code -eq 2) $r
    $many = (1..40 | ForEach-Object { "k$_`t#$($_): folder without card, long text to fill the line" }) -join "`n"
    $r = Run-Hook (Stop) @{ '--pruefen' = @(3, $many) }
    Check 'many contradictions: at most 300 characters' ($r.Code -eq 2 -and $r.Err.Length -le 300 -and $r.Err -match 'board\.py --pruefen') $r
    $r = Run-Hook (Stop) @{ '--pruefen' = @(2, 'Abbruch: gh api graphql: no network') }
    Check 'gh fails: passes and says it in one line' ($r.Code -eq 1 -and $r.Err -match 'nicht geprueft.*no network' -and ($r.Err -split "`n").Count -eq 1) $r

    Check 'other event: silent' (Silent ($r = Run-Hook @{ hook_event_name = 'SessionStart' })) $r

    # --- the real board.py knows every call of the hook (no network: gh is replaced) ---
    $list = Join-Path $work 'all.json'
    [IO.File]::WriteAllText($list, '[' + (($allCalls | Sort-Object -Unique) -join ',') + ']', $utf8)
    $probe = Join-Path $work 'probe.py'
    [IO.File]::WriteAllText($probe, @'
import json, sys
sys.path.insert(0, sys.argv[2])
import board
def gh(_):
    raise board.Abbruch("x")
calls = json.load(open(sys.argv[1], encoding="utf-8"))
for call in calls:
    board.main(call, gh=gh)
print("parsed", len(calls))
'@, $utf8)
    $ErrorActionPreference = 'Continue'
    $out = (& python $probe $list (Join-Path $repo 'tools') 2>&1 | ForEach-Object { [string]$_ }) -join "`n"
    $ErrorActionPreference = 'Stop'
    Check 'board.py accepts every call' ($LASTEXITCODE -eq 0 -and $out -match 'parsed \d\d' -and $out -notmatch 'usage:')

    # --- nach-merge.ps1 is silent in a subagent (gh is not needed for that) ---
    $merge = Command 'powershell -File tools\pr-nachziehen.ps1'; $merge.agent_id = 'a1b2'
    $out = ($merge | ConvertTo-Json -Depth 5 -Compress) | & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $repo '.claude/hooks/nach-merge.ps1')
    Check 'nach-merge in a subagent: silent' ($LASTEXITCODE -eq 0 -and -not $out)

    # --- registered for all events ---
    $settings = Get-Content -LiteralPath (Join-Path $repo '.claude/settings.json') -Raw | ConvertFrom-Json
    foreach ($pair in @(@('PreToolUse', 'Agent'), @('PostToolUse', 'Bash'), @('UserPromptSubmit', ''), @('Stop', ''))) {
        $hit = @($settings.hooks.($pair[0]) | Where-Object { (-not $pair[1] -or $_.matcher -match $pair[1]) -and @($_.hooks | Where-Object { $_.command -match 'hooks/board\.ps1' }).Count })
        Check "registered: $($pair[0])" ($hit.Count -eq 1)
    }
} finally {
    Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue
}
if ($failed -gt 0) { "$failed case(s) failed"; exit 1 }
'all cases pass'
exit 0
