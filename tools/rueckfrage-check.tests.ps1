# Test for .claude/hooks/rueckfrage-check.ps1: builds small invented transcripts (JSONL),
# feeds the hook the way Claude Code does (JSON on stdin) and checks exit code and message.
#   powershell -NoProfile -File tools\rueckfrage-check.tests.ps1              # all cases must pass
#   powershell -NoProfile -File tools\rueckfrage-check.tests.ps1 -Gegenprobe  # hook without the AskUserQuestion check:
#                                                                            # exit 0 = tests turned red as they should
# Keep this file ASCII-only.
param([switch]$Gegenprobe)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$hook = Join-Path $repo '.claude/hooks/rueckfrage-check.ps1'
$work = Join-Path ([IO.Path]::GetTempPath()) ('rueckfrage-test-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work | Out-Null

try {
    if ($Gegenprobe) {
        # Make the hook blind for the question tool: it looks for a name that never occurs.
        $text = [IO.File]::ReadAllText($hook)
        $changed = $text.Replace("`$questionTool = 'AskUserQuestion'", "`$questionTool = 'NeverUsedToolName'")
        if ($changed -eq $text) { throw 'Gegenprobe: the line with $questionTool was not found' }
        $hook = Join-Path $work 'hook-ohne-fenster.ps1'
        [IO.File]::WriteAllText($hook, $changed)
    }

    # --- helpers to write invented transcript lines (invented text only) ---
    function Esc([string]$s) { return ($s | ConvertTo-Json -Compress) }
    function UserLine([string]$text) { '{"type":"user","isSidechain":false,"message":{"role":"user","content":' + (Esc $text) + '}}' }
    function UserTextBlocks([string]$text) { '{"type":"user","isSidechain":false,"origin":{"kind":"human"},"message":{"role":"user","content":[{"type":"text","text":' + (Esc $text) + '}]}}' }
    function ToolResultLine { '{"type":"user","isSidechain":false,"message":{"role":"user","content":[{"tool_use_id":"t1","type":"tool_result","content":"ok"}]}}' }
    function NoteLine([string]$text) { '{"type":"user","isMeta":true,"isSidechain":false,"origin":{"kind":"peer"},"message":{"role":"user","content":' + (Esc $text) + '}}' }
    function TextLine([string]$text) { '{"type":"assistant","isSidechain":false,"message":{"role":"assistant","content":[{"type":"text","text":' + (Esc $text) + '}]}}' }
    function ToolLine([string]$name) { '{"type":"assistant","isSidechain":false,"message":{"role":"assistant","content":[{"type":"tool_use","id":"t1","name":"' + $name + '","input":{}}]}}' }
    $fence = '```'
    $codeMessage = "Fertig. Bitte diese Befehle ausfuehren:`n${fence}powershell`nRemove-Item -Recurse .\alt`n${fence}"
    $wordMessage = 'Der Branch ist fertig, bitte selbst pruefen und das Ergebnis melden.'
    $plainMessage = 'Fertig. Der Test ist gruen, alle 12 Faelle laufen durch.'

    function Run-Hook([string[]]$lines, [bool]$active = $false, [string]$agentId = '', [switch]$missing) {
        $transcript = Join-Path $work ([guid]::NewGuid().ToString('N') + '.jsonl')
        if (-not $missing) { [IO.File]::WriteAllText($transcript, (($lines -join "`n") + "`n"), (New-Object Text.UTF8Encoding $false)) }
        $in = @{ transcript_path = $transcript; stop_hook_active = $active; hook_event_name = 'Stop' }
        if ($agentId) { $in.agent_id = $agentId }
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
        @{ Name = '6 unreadable transcript passes with warning'; Code = 0; Has = 'warning'; Missing = $true; Lines = @() },
        @{ Name = '7 window in an earlier turn does not count'; Code = 2;
           Lines = @((UserLine 'Frage 1'), (ToolLine 'AskUserQuestion'), (ToolResultLine), (TextLine 'ok'), (UserTextBlocks 'Frage 2'), (TextLine $codeMessage)) },
        @{ Name = '8 tool results and system notes do not start a turn'; Code = 0;
           Lines = @((UserLine 'Mach das Issue'), (ToolLine 'AskUserQuestion'), (ToolResultLine), (NoteLine 'Subagent report'), (ToolResultLine), (TextLine $codeMessage)) },
        @{ Name = '9 subagent stop (agent_id) is skipped'; Code = 0; Agent = 'a1b2c3';
           Lines = @((UserLine 'Mach das Issue'), (TextLine $codeMessage)) },
        @{ Name = '10 garbage lines are tolerated, not blocking'; Code = 0;
           Lines = @('not json at all', (UserLine 'x'), '{broken', (TextLine $plainMessage)) }
    )

    $failed = 0
    foreach ($c in $cases) {
        $r = Run-Hook -lines $c.Lines -active ([bool]$c.Active) -agentId ([string]$c.Agent) -missing:([bool]$c.Missing)
        $ok = ($r.Code -eq $c.Code) -and ((-not $c.Has) -or ($r.Err -like "*$($c.Has)*"))
        if ($ok) { Write-Host "ok     $($c.Name)" } else { $failed++; Write-Host "FAILED $($c.Name): exit $($r.Code) (expected $($c.Code)), stderr: $($r.Err.Trim())" }
    }

    if ($Gegenprobe) {
        if ($failed -gt 0) { Write-Host "Gegenprobe: $failed case(s) turned red, as intended."; exit 0 }
        Write-Host 'Gegenprobe: tests stayed green - the AskUserQuestion check is not covered.'; exit 1
    }
    if ($failed -gt 0) { Write-Host "$failed case(s) failed."; exit 1 }
    Write-Host 'All cases passed.'; exit 0
}
finally {
    if (Test-Path -LiteralPath $work) { Remove-Item -LiteralPath $work -Recurse -Force }
}
