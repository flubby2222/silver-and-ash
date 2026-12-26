# The approval of design by the human (issue #1658). Registered in .claude/settings.json for:
#   UserPromptSubmit   a message that is nothing but 'Abnahme <nr>', or a list of them (typed, or a click on an answer
#                      button), records the approval of each pull request: number, commit, time, session.
#   PreToolUse         stops tools that could send such a message in the place of the human (schedules, wake-ups,
#                      messages to other sessions, typing into a window). Registered there with -Tor.
# Input that cannot be read or an error (#1691): with -Tor the call is blocked. A message of the human is never blocked;
# it records nothing and warns. -Tor comes from the registration, because unreadable input does not say which it is.
# The hook input does not say who sent a message. So the approval names the session, and tools/design-sperre.ps1 looks
# up in the transcript whether the human sent it; at this point the transcript does not have the message yet.
# Nobody calls this by hand (guard-shell.ps1 blocks it). The approvals lie in .claude/design-abnahmen.jsonl of the
# main folder, not in version control. Test: tools/design-sperre.tests.ps1. Keep this file ASCII-only.
param([string]$Repo = 'flubby2222/silver-and-ash', [switch]$Tor)

# $toHuman is shown to the human directly, $text goes to Claude.
function Send-Context([string]$text, [string]$toHuman) {
    $answer = @{ hookSpecificOutput = @{ hookEventName = 'UserPromptSubmit'; additionalContext = $text } }
    if ($toHuman) { $answer.systemMessage = $toHuman }
    $answer | ConvertTo-Json -Depth 4 -Compress
}

# Every text in a tool input, however deep it lies.
function Get-Texts($value) {
    if ($value -is [string]) { return $value }
    if ($value -is [array]) { foreach ($v in $value) { Get-Texts $v }; return }
    if ($value -is [Management.Automation.PSCustomObject]) { foreach ($p in $value.PSObject.Properties) { Get-Texts $p.Value } }
}

function On-Tool($data) {
    # A terminal gets a command line, where the message can stand anywhere; everywhere else a mere mention is fine and
    # only a line of its own counts.
    $terminal = [string]$data.tool_name -match '^mcp__terminal__'
    foreach ($text in @(Get-Texts $data.tool_input)) {
        $hit = $terminal -and $text -match '(?i)\babnahme\s+#?\d'
        # Line by line, and the text as a whole: a list of approvals may be spread over several lines.
        $lines = @($text -split '\r?\n|\\n')
        foreach ($part in $lines + ($lines -join "`n")) { if (@(Get-ApprovalNumbers $part.Trim(" `t`r`n`"'``")).Count -gt 0) { $hit = $true } }
        if ($hit) {
            [Console]::Error.WriteLine("Blocked: 'Abnahme <nr>' is the approval of design by the human. No tool sends it. Show the human the finished state in the chat and offer 'Abnahme <nr>' as an answer button (wrap_up). In a message to someone else, write it inside a sentence.")
            exit 2
        }
    }
}

function Add-Approval([int]$number, [string]$session, [string]$file, [string]$root) {
    $pr = Get-PullRequestDesign -Number $number -Repo $Repo -Repository $root
    if ($pr.Error) { return "PR #${number}: NOT recorded ($($pr.Error)). Tell the human and ask for 'Abnahme $number' again." }
    if ($pr.State -ne 'OPEN') { return "PR #${number}: NOT recorded, it is not open ($($pr.State))." }
    if ($pr.Files.Count -eq 0) { return "PR #${number}: nothing recorded, it changes no design; the gate is free without an approval." }

    $time = [DateTime]::UtcNow.ToString('yyyy-MM-ddTHH:mm:ssZ')
    $entry = [ordered]@{ pr = $number; head = $pr.Head; time = $time; session = $session
                         position = [long](Get-Transcript $session).Length }
    [IO.File]::AppendAllText($file, (($entry | ConvertTo-Json -Compress) + "`n"))

    $short = $pr.Head.Substring(0, 7)
    $note = "Design-Abnahme aus dem Chat eingetragen: Stand $short, $($pr.Files.Count) Dateien, $time. Dass sie vom Menschen kommt, prueft die Sperre vor dem Merge. Aendert sich das Design danach, gilt sie nicht mehr."
    gh pr comment $number -R $Repo --body $note | Out-Null
    $comment = if ($LASTEXITCODE -eq 0) { '' } else { ' The comment on the pull request failed; the approval holds anyway.' }
    return "PR #${number}: recorded for commit $short ($($pr.Files.Count) design files).$comment If what you showed the human was another state, tell them now."
}

try {
    # Read the raw stream, see guard-shell.ps1: a byte order mark must not make the JSON unreadable.
    $reader = New-Object IO.StreamReader([Console]::OpenStandardInput(), (New-Object System.Text.UTF8Encoding $false), $false)
    $data = $reader.ReadToEnd().TrimStart([char]0xFEFF) | ConvertFrom-Json
    if ($data -isnot [Management.Automation.PSCustomObject]) { throw 'the input is not a JSON object' }
    $root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
    . (Join-Path $root 'tools/temp-umlenken.ps1')
    . (Join-Path $root 'tools/design-sperre.lib.ps1')

    if ($Tor -or $data.hook_event_name -eq 'PreToolUse') {
        if ($data.tool_input -isnot [Management.Automation.PSCustomObject]) { throw 'the input has no tool_input' }
        On-Tool $data
        exit 0
    }
    if (-not $data.hook_event_name) { throw 'the input has no hook_event_name' }
    if ($data.hook_event_name -ne 'UserPromptSubmit') { exit 0 }
    if ($data.agent_id -or $data.agent_type) { exit 0 }
    if (-not $data.PSObject.Properties['prompt']) { throw 'the input has no prompt' }

    $numbers = @(Get-ApprovalNumbers ([string]$data.prompt) | Select-Object -Unique)
    if ($numbers.Count -eq 0) {
        if ([string]$data.prompt -match '\A\s*(?i:abnahme)\s+#?\d') {
            Send-Context "Design approval: this message was NOT counted, because it is more than approvals. It counts if it is 'Abnahme <nr>' or a list and nothing else: 'Abnahme 10, 12 und 13', 'Abnahme 10, Abnahme 12' or one per line. If the human means an approval, offer exactly that as an answer button."
        }
        exit 0
    }
    $file = Get-ApprovalFile $root
    if (-not $file) { throw 'main folder not found' }
    # One number that fails must not take the others with it.
    $answers = @(foreach ($number in $numbers) {
        try { Add-Approval $number ([string]$data.session_id) $file $root }
        catch { "PR #${number}: NOT recorded or not completely ($($_.Exception.Message -replace '\s+', ' ')). Tell the human and check with tools/design-sperre.ps1 -Number $number." }
    })
    Send-Context ("Design approval (hook design-abnahme):`n" + ($answers -join "`n") +
        "`nNext: gh pr merge <nr> --auto --merge, or for a pull request that the human merges: tools/design-sperre.ps1 -Number <nr> -StatusSetzen.")
    exit 0
} catch {
    $why = $_.Exception.Message -replace '\s+', ' '
    if ($Tor -or $data.hook_event_name -eq 'PreToolUse') { [Console]::Error.WriteLine("Blocked: the design approval hook could not check this call ($why)."); exit 2 }
    Send-Context "Design approval: the hook failed ($why). Nothing was recorded; tell the human." "Design-Abnahme: Der Hook konnte diese Nachricht nicht pruefen, eingetragen ist nichts."
    exit 0
}
