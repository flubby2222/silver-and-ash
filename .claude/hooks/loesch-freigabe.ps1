# The release of a list of working copies by the human (issue #1703). Registered in .claude/settings.json for:
#   UserPromptSubmit   a message that is nothing but 'Entfernen <nr>' (typed, or a click on an answer button) records the
#                      release of the list <nr>: number, hash of the list, time, session.
#   PreToolUse         stops tools that could send such a message in the place of the human (schedules, wake-ups,
#                      messages to other sessions, typing into a window), and the app tools that remove working
#                      copies (clean_up_worktrees, discard_kept_worktree, delete_session). Registered with -Tor.
# Input that cannot be read or an error: with -Tor the call is blocked. A message of the human is never blocked; it
# records nothing and warns. -Tor comes from the registration, because unreadable input does not say which it is.
# The hook input does not say who sent a message. So the record names the session, and tools/loesch-sperre.ps1 looks up
# in the transcript whether the human sent it; at this point the transcript does not have the message yet.
# Nobody calls this by hand (guard-shell.ps1 blocks it). The records lie in .claude/loesch-freigaben.jsonl of the main
# folder, not in version control. Test: tools/loesch-sperre.tests.ps1. Keep this file ASCII-only.
param([switch]$Tor)

# $text goes to Claude, $toHuman is shown to the human directly. Here and not in a library: it has to work when the
# library cannot be loaded.
function Send-Context([string]$text, [string]$toHuman) {
    $answer = @{ hookSpecificOutput = @{ hookEventName = 'UserPromptSubmit'; additionalContext = $text } }
    if ($toHuman) { $answer.systemMessage = $toHuman }
    $answer | ConvertTo-Json -Depth 4 -Compress
}

try {
    # Read the raw stream, see guard-shell.ps1: a byte order mark must not make the JSON unreadable.
    $reader = New-Object IO.StreamReader([Console]::OpenStandardInput(), (New-Object System.Text.UTF8Encoding $false), $false)
    $data = $reader.ReadToEnd().TrimStart([char]0xFEFF) | ConvertFrom-Json
    if ($data -isnot [Management.Automation.PSCustomObject]) { throw 'the input is not a JSON object' }
    $root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
    . (Join-Path $root 'tools/temp-umlenken.ps1')
    . (Join-Path $root 'tools/loesch-sperre.lib.ps1')

    if ($Tor -or $data.hook_event_name -eq 'PreToolUse') {
        # App tools that remove working copies (delete_session: the session with them). Blocked whatever they are given.
        if ([string]$data.tool_name -cmatch '^(mcp__ccd_host__(clean_up_worktrees|discard_kept_worktree)|mcp__ccd_session_mgmt__delete_session)$') {
            [Console]::Error.WriteLine("Blocked: $($data.tool_name) removes working copies without the human's release. Sessions remove them through tools/arbeitskopien.py only: run 'python tools/arbeitskopien.py' for the list, show it in the chat and offer 'Entfernen <Nummer>' as an answer button (wrap_up).")
            exit 2
        }
        if ($data.tool_input -isnot [Management.Automation.PSCustomObject]) { throw 'the input has no tool_input' }
        if (Test-ToolSends $data '(?i)(?<![\w-])entfernen\s+#?\d{8}' { param($text) [bool](Get-ReleaseNumber $text) }) {
            [Console]::Error.WriteLine("Blocked: 'Entfernen <Nummer>' is the release of the human for removing working copies. No tool sends it. Show the human the list in the chat and offer 'Entfernen <Nummer>' as an answer button (wrap_up). In a message to someone else, write it inside a sentence.")
            exit 2
        }
        exit 0
    }
    if (-not $data.hook_event_name) { throw 'the input has no hook_event_name' }
    if ($data.hook_event_name -ne 'UserPromptSubmit') { exit 0 }
    if ($data.agent_id -or $data.agent_type) { exit 0 }
    if (-not $data.PSObject.Properties['prompt']) { throw 'the input has no prompt' }

    $number = Get-ReleaseNumber ([string]$data.prompt)
    if (-not $number) {
        if ([string]$data.prompt -match '\A\s*(?i:entfernen)\s+#?\d{6,}') {
            Send-Context "Removal release: this message was NOT counted. It counts only if it is 'Entfernen <Nummer>' with the eight digits of a list and nothing else. If the human means a release, offer exactly that as an answer button."
        }
        exit 0
    }
    $answer = Add-Release $number ([string]$data.session_id) $root
    Send-Context ("Removal release (hook loesch-freigabe): $answer" +
        "`nIf it is recorded: python tools/arbeitskopien.py --entfernen $number (once; every copy is checked again before it goes).")
    exit 0
} catch {
    $why = $_.Exception.Message -replace '\s+', ' '
    if ($Tor -or $data.hook_event_name -eq 'PreToolUse') { [Console]::Error.WriteLine("Blocked: the removal release hook could not check this call ($why)."); exit 2 }
    Send-Context "Removal release: the hook failed ($why). Nothing was recorded; tell the human." 'Loesch-Freigabe: Der Hook konnte diese Nachricht nicht pruefen, eingetragen ist nichts.'
    exit 0
}
