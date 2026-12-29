# Test for .claude/hooks/rueckfrage-check.ps1: builds small invented transcripts (JSONL, real line
# structure, invented text), feeds the hook the way Claude Code does (JSON on stdin) and checks exit code and message.
#   powershell -NoProfile -File tools\rueckfrage-check.tests.ps1              # all cases must pass
#   powershell -NoProfile -File tools\rueckfrage-check.tests.ps1 -Gegenprobe  # one check after the other is taken out of
#                                                                            # a copy of the hook; each must turn a case red.
#                                                                            # Exit 0 = every check is covered.
# Keep this file ASCII-only.
param([switch]$Gegenprobe)
. (Join-Path $PSScriptRoot 'temp-umlenken.ps1')   # temp files go to tmp\t of this worktree (#1563)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$originalHook = Join-Path $repo '.claude/hooks/rueckfrage-check.ps1'
$work = Join-Path ([IO.Path]::GetTempPath()) ('rueckfrage-test-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work | Out-Null

try {
    $hook = $originalHook

    # --- helpers to write invented transcript lines (invented text, structure as in real transcripts) ---
    function Esc([string]$s) { return ($s | ConvertTo-Json -Compress) }
    function UserLine([string]$text) { '{"type":"user","isSidechain":false,"origin":{"kind":"human"},"message":{"role":"user","content":' + (Esc $text) + '}}' }
    function TaskNoteLine([string]$text) { '{"type":"user","isSidechain":false,"origin":{"kind":"task-notification","producer":"session-task","runId":"r1"},"message":{"role":"user","content":' + (Esc $text) + '}}' }
    function PeerLine([string]$text) { '{"type":"user","isMeta":true,"isSidechain":false,"origin":{"kind":"peer","from":"a1","senderTaskId":"a1","body":"x"},"message":{"role":"user","content":' + (Esc $text) + '}}' }
    function SummaryLine([string]$text) { '{"type":"user","isSidechain":false,"isVisibleInTranscriptOnly":true,"isCompactSummary":true,"message":{"role":"user","content":' + (Esc $text) + '}}' }
    function MetaLine([string]$text) { '{"type":"user","isMeta":true,"isSidechain":false,"message":{"role":"user","content":' + (Esc $text) + '}}' }
    function SideUserLine([string]$text) { '{"type":"user","isSidechain":true,"message":{"role":"user","content":' + (Esc $text) + '}}' }
    function ToolResultLine { '{"type":"user","isSidechain":false,"message":{"role":"user","content":[{"tool_use_id":"t1","type":"tool_result","content":"ok"}]}}' }
    function TextLine([string]$text) { '{"type":"assistant","isSidechain":false,"message":{"role":"assistant","content":[{"type":"text","text":' + (Esc $text) + '}]}}' }
    function ToolLine([string]$name, [bool]$side = $false) { '{"type":"assistant","isSidechain":' + $side.ToString().ToLower() + ',"message":{"role":"assistant","content":[{"type":"tool_use","id":"t1","name":"' + $name + '","input":{}}]}}' }
    function WrapUpLine([string]$ask) { $in = if ($ask) { '{"recap":"invented","ask":' + (Esc $ask) + ',"actions":[{"label":"Ausgefuehrt"},{"label":"Fehler"}]}' } else { '{"recap":"invented"}' }; '{"type":"assistant","isSidechain":false,"message":{"role":"assistant","content":[{"type":"tool_use","id":"t1","name":"mcp__ccd_turn__wrap_up","input":' + $in + '}]}}' }
    $fence = '```'
    $codeMessage = "Fertig. Bitte diese Befehle ausfuehren:`n${fence}powershell`nRemove-Item -Recurse .\alt`n${fence}"
    $wordMessage = 'Der Branch ist fertig, bitte selbst pruefen und das Ergebnis melden.'
    $plainMessage = 'Fertig. Der Test ist gruen, alle 12 Faelle laufen durch.'
    $earlierTurn = @((UserLine 'Frage 1'), (ToolLine 'AskUserQuestion'), (ToolResultLine), (TextLine 'Antwort ist da.'))

    function Run-Hook([string[]]$lines, [bool]$active = $false, [string]$agentId = '', [string]$lastMessage = '', [switch]$missing) {
        $transcript = Join-Path $work ([guid]::NewGuid().ToString('N') + '.jsonl')
        if (-not $missing) { [IO.File]::WriteAllText($transcript, (($lines -join "`n") + "`n"), (New-Object Text.UTF8Encoding $false)) }
        $in = @{ transcript_path = $transcript; stop_hook_active = $active; hook_event_name = 'Stop' }
        if ($agentId) { $in.agent_id = $agentId }
        if ($lastMessage) { $in.last_assistant_message = $lastMessage }
        $json = $in | ConvertTo-Json -Compress
        $psi = New-Object Diagnostics.ProcessStartInfo 'powershell.exe'
        $psi.Arguments = '-NoProfile -ExecutionPolicy Bypass -File "' + $hook + '"'
        $psi.RedirectStandardInput = $true; $psi.RedirectStandardError = $true; $psi.RedirectStandardOutput = $true
        $psi.UseShellExecute = $false
        $p = [Diagnostics.Process]::Start($psi)
        $bytes = (New-Object Text.UTF8Encoding $false).GetBytes($json); $p.StandardInput.BaseStream.Write($bytes, 0, $bytes.Length); $p.StandardInput.Close()
        $err = $p.StandardError.ReadToEnd(); [void]$p.StandardOutput.ReadToEnd(); $p.WaitForExit()
        return @{ Code = $p.ExitCode; Err = $err }
    }

    # Each case: name, transcript lines, expected exit code, text the message must contain
    $cases = @(
        @{ Name = '1 code block without window blocks'; Code = 2; Has = 'powershell code block';
           Lines = @((UserLine 'Mach das Issue'), (TextLine 'Ich starte.'), (ToolLine 'Bash'), (ToolResultLine), (TextLine $codeMessage)) },
        @{ Name = '2 code block with window passes'; Code = 0;
           Lines = @((UserLine 'Mach das Issue'), (ToolLine 'AskUserQuestion'), (ToolResultLine), (TextLine $codeMessage)) },
        @{ Name = '3 signal word without window blocks (any case)'; Code = 2; Has = 'signal word';
           Lines = @((UserLine 'Mach das Issue'), (TextLine $wordMessage.ToUpper())) },
        @{ Name = '4 neither code block nor signal word passes'; Code = 0;
           Lines = @((UserLine 'Mach das Issue'), (ToolLine 'Bash'), (ToolResultLine), (TextLine $plainMessage)) },
        @{ Name = '5 stop_hook_active passes'; Code = 0; Active = $true;
           Lines = @((UserLine 'Mach das Issue'), (TextLine $codeMessage)) },
        @{ Name = '6 unreadable transcript: exit 1 (non-blocking, visible) with warning'; Code = 1; Has = 'warning'; Missing = $true; Lines = @() },
        @{ Name = '7 window in an earlier human turn does not count'; Code = 2;
           Lines = $earlierTurn + @((UserLine 'Frage 2'), (TextLine $codeMessage)) },
        @{ Name = '8 tool results start no turn (window stays)'; Code = 0;
           Lines = @((UserLine 'Mach das Issue'), (ToolLine 'AskUserQuestion'), (ToolResultLine), (ToolLine 'Bash'), (ToolResultLine), (TextLine $codeMessage)) },
        @{ Name = '9 subagent stop (agent_id) is skipped'; Code = 0; Agent = 'a1b2c3';
           Lines = @((UserLine 'Mach das Issue'), (TextLine $codeMessage)) },
        @{ Name = '10 garbage lines are tolerated, not blocking'; Code = 0;
           Lines = @('not json at all', (UserLine 'x'), '{broken', (TextLine $plainMessage)) },
        @{ Name = '11 window in an earlier turn, then a task notification starts a turn: blocks'; Code = 2;
           Lines = $earlierTurn + @((TaskNoteLine '<task-notification>invented</task-notification>'), (TextLine $codeMessage)) },
        @{ Name = '12 window in an earlier turn, then a peer report starts a turn: blocks'; Code = 2;
           Lines = $earlierTurn + @((PeerLine 'Subagent report, invented'), (TextLine $codeMessage)) },
        @{ Name = '13 window, then continuation summary in the middle of the turn: passes'; Code = 0;
           Lines = @((UserLine 'Mach das Issue'), (ToolLine 'AskUserQuestion'), (ToolResultLine), (SummaryLine 'This session is being continued, invented'), (TextLine $codeMessage)) },
        @{ Name = '14 meta note without origin and side-chain user line start no turn'; Code = 0;
           Lines = @((UserLine 'Mach das Issue'), (ToolLine 'AskUserQuestion'), (ToolResultLine), (MetaLine 'Caveat, invented'), (SideUserLine 'inner task, invented'), (TextLine $codeMessage)) },
        @{ Name = '15 AskUserQuestion of a side chain does not count'; Code = 2;
           Lines = @((UserLine 'Mach das Issue'), (ToolLine 'AskUserQuestion' $true), (TextLine $codeMessage)) },
        @{ Name = '16 last_assistant_message from the input decides (plain text wins over a code block in the log)'; Code = 0; Last = $plainMessage;
           Lines = @((UserLine 'Mach das Issue'), (TextLine $codeMessage)) },
        @{ Name = '17 last_assistant_message from the input with trigger blocks'; Code = 2; Last = $codeMessage; Has = 'powershell code block';
           Lines = @((UserLine 'Mach das Issue'), (TextLine $plainMessage)) },
        @{ Name = '18 signal word "dein Ja" blocks'; Code = 2; Has = 'dein Ja';
           Lines = @((UserLine 'Mach das Issue'), (TextLine 'Ich brauche dein Ja fuer den Merge.')) },
        @{ Name = '19 code block with reply buttons (wrap_up with a question) passes'; Code = 0;
           Lines = @((UserLine 'Mach das Issue'), (WrapUpLine 'Hat der Befehl geklappt?'), (ToolResultLine), (TextLine $codeMessage)) },
        @{ Name = '20 wrap_up without a question brings no buttons: blocks'; Code = 2;
           Lines = @((UserLine 'Mach das Issue'), (WrapUpLine ''), (ToolResultLine), (TextLine $codeMessage)) },
        @{ Name = '21 reply buttons of an earlier turn do not count'; Code = 2;
           Lines = @((UserLine 'Frage 1'), (WrapUpLine 'Hat es geklappt?'), (ToolResultLine), (TextLine 'Antwort ist da.'), (UserLine 'Frage 2'), (TextLine $codeMessage)) }
    )

    function Run-Case($c) {
        $r = Run-Hook -lines $c.Lines -active ([bool]$c.Active) -agentId ([string]$c.Agent) -lastMessage ([string]$c.Last) -missing:([bool]$c.Missing)
        $ok = ($r.Code -eq $c.Code) -and ((-not $c.Has) -or ($r.Err -like "*$($c.Has)*"))
        return @{ Ok = $ok; Text = "exit $($r.Code) (expected $($c.Code)), stderr: $($r.Err.Trim())" }
    }

    if (-not $Gegenprobe) {
        $failed = 0
        foreach ($c in $cases) {
            $r = Run-Case $c
            if ($r.Ok) { Write-Host "ok     $($c.Name)" } else { $failed++; Write-Host "FAILED $($c.Name): $($r.Text)" }
        }
        if ($failed -gt 0) { Write-Host "$failed case(s) failed."; exit 1 }
        Write-Host 'All cases passed.'; exit 0
    }

    # --- Gegenprobe: every check that decides a case is taken out once; at least one case must turn red ---
    $original = [IO.File]::ReadAllText($originalHook).Replace("`r`n", "`n")
    $mutations = @(
        @{ Name = 'stop_hook_active check'; Old = "    if (`$data.stop_hook_active) { exit 0 }`n"; New = '' },
        @{ Name = 'agent_id check'; Old = "    if (`$data.agent_id) { exit 0 }`n"; New = '' },
        @{ Name = 'tool_result is no turn start'; Old = "    if (`$line -match '`"type`":`"tool_result`"') { return `$false }`n"; New = '' },
        @{ Name = 'side-chain user line is no turn start'; Old = "    if (`$entry.isSidechain) { return `$false }`n"; New = '' },
        @{ Name = 'continuation summary is no turn start'; Old = "    if (`$entry.isCompactSummary) { return `$false }`n"; New = '' },
        @{ Name = 'meta note without origin is no turn start'; Old = "    if (`$entry.isMeta -and -not `$entry.origin) { return `$false }`n"; New = '' },
        @{ Name = 'AskUserQuestion lookup'; Old = "`$questionTool = 'AskUserQuestion'"; New = "`$questionTool = 'NeverUsedToolName'" },
        @{ Name = 'reply button lookup'; Old = "`$buttonTool = 'mcp__ccd_turn__wrap_up'"; New = "`$buttonTool = 'NeverUsedToolName'" },
        @{ Name = 'reply buttons need a question'; Old = ' -and $line -match $buttonAskPattern'; New = '' },
        @{ Name = 'side-chain lines skipped in the lookup'; Old = "    foreach (`$line in `$turn) {`n        if (`$line -notmatch '`"type`":`"assistant`"' -or `$line -match '`"isSidechain`":true') { continue }"; New = "    foreach (`$line in `$turn) {`n        if (`$line -notmatch '`"type`":`"assistant`"') { continue }" },
        @{ Name = 'code block trigger'; Old = '$codeBlockPattern = ''(?i)```\s*powershell\b'''; New = '$codeBlockPattern = ''NeverMatchesThis''' },
        @{ Name = 'signal words compared without case'; Old = '[StringComparison]::OrdinalIgnoreCase'; New = '[StringComparison]::Ordinal' },
        @{ Name = 'signal word list (dein Ja)'; Old = "    'dein Ja',`n"; New = '' },
        @{ Name = 'last_assistant_message from the input'; Old = '$lastText = [string]$data.last_assistant_message'; New = "`$lastText = ''" },
        @{ Name = 'own errors exit 1 (visible)'; Old = "    exit 1`n}"; New = "    exit 0`n}" }
    )
    $notCovered = 0
    foreach ($m in $mutations) {
        if (-not $original.Contains($m.Old)) { throw "Gegenprobe: text for '$($m.Name)' not found in the hook" }
        $hook = Join-Path $work 'hook-mutated.ps1'
        [IO.File]::WriteAllText($hook, $original.Replace($m.Old, $m.New))
        $red = $null
        foreach ($c in $cases) { if (-not (Run-Case $c).Ok) { $red = $c.Name; break } }
        if ($red) { Write-Host "red    without '$($m.Name)': $red" } else { $notCovered++; Write-Host "GREEN  without '$($m.Name)': no case notices it" }
    }
    if ($notCovered -gt 0) { Write-Host "Gegenprobe: $notCovered check(s) not covered."; exit 1 }
    Write-Host 'Gegenprobe: every check turns at least one case red.'; exit 0
}
finally {
    if (Test-Path -LiteralPath $work) { Remove-Item -LiteralPath $work -Recurse -Force }
}
