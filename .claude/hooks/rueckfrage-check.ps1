# Stop hook: whenever the lead asks the human to do something, the turn must give him a way to answer:
# reply buttons under the closing message (wrap_up with a question) or an AskUserQuestion window.
# Trigger: the last assistant text of the turn has a powershell code block or a signal word,
# and the same turn has neither of the two calls. Then the stop is blocked (exit code 2).
# A turn is everything since the last line that started work for the main session: a message of the
# human, a task notification or a report of another session (Stop fires after each of these turns).
# Tool results, side-chain lines, meta notes without origin and continuation summaries start no turn.
# Own errors never block: warning on stderr and exit 1 (non-blocking error, shown to the human).
# Keep this file ASCII-only: Windows PowerShell 5.1 reads scripts without BOM as ANSI.

# Signal words (compared case-insensitively). Umlauts are built from code points to stay ASCII.
$ae = [string][char]0xE4
$signalWords = @(
    'bitte selbst',
    'dein Ja',
    "Lesebest${ae}tigung",
    'bitte mergen',
    'musst du'
)
$codeBlockPattern = '(?i)```\s*powershell\b'
$questionTool = 'AskUserQuestion'
$buttonTool = 'mcp__ccd_turn__wrap_up'   # counts only with a question ("ask"), which brings the reply buttons
$buttonAskPattern = '"ask":"[^"]'

# The transcript is read from the end in growing chunks; logs can be hundreds of MB.
$firstChunkBytes = 2MB
$maxChunkBytes = 64MB   # reading steps: 2, 8, 32, 64 MB

function Get-TailLines([string]$path, [long]$bytes) {
    $stream = [IO.File]::Open($path, 'Open', 'Read', 'ReadWrite')
    try {
        $start = [Math]::Max(0L, $stream.Length - $bytes)
        [void]$stream.Seek($start, 'Begin')
        $buffer = New-Object byte[] ($stream.Length - $start)
        $read = 0
        while ($read -lt $buffer.Length) {
            $n = $stream.Read($buffer, $read, $buffer.Length - $read)
            if ($n -le 0) { break }
            $read += $n
        }
        $text = [Text.Encoding]::UTF8.GetString($buffer, 0, $read)
        $lines = $text -split "`n"
        # The first line is cut off unless the chunk starts at the file start.
        $complete = ($start -eq 0)
        if (-not $complete -and $lines.Count -gt 0) { $lines = $lines[1..($lines.Count - 1)] }
        return @{ Lines = $lines; Complete = $complete }
    }
    finally { $stream.Dispose() }
}

# True for a line that opens a turn (see the header).
function Test-TurnStart([string]$line) {
    if ($line -notmatch '"type":"user"') { return $false }
    if ($line -match '"type":"tool_result"') { return $false }
    $entry = $line | ConvertFrom-Json
    if ($entry.isSidechain) { return $false }
    if ($entry.isCompactSummary) { return $false }
    if ($entry.isMeta -and -not $entry.origin) { return $false }
    return $true
}

function Get-AssistantText([string]$line) {
    $entry = $line | ConvertFrom-Json
    $parts = @()
    foreach ($part in @($entry.message.content)) {
        if ($part.type -eq 'text') { $parts += [string]$part.text }
    }
    return ($parts -join "`n")
}

# Returns the trigger found in a text, or $null.
function Get-Trigger([string]$text) {
    if ($text -match $codeBlockPattern) { return 'powershell code block' }
    foreach ($word in $signalWords) {
        if ($text.IndexOf($word, [StringComparison]::OrdinalIgnoreCase) -ge 0) { return "signal word '$word'" }
    }
    return $null
}

# The lines of the current turn, read from the end of the transcript in growing chunks.
function Get-TurnLines([string]$path) {
    $chunk = $firstChunkBytes
    while ($true) {
        $tail = Get-TailLines $path $chunk
        $lines = $tail.Lines
        for ($i = $lines.Count - 1; $i -ge 0; $i--) {
            if (Test-TurnStart $lines[$i]) { return @($lines[$i..($lines.Count - 1)]) }
        }
        if ($tail.Complete -or $chunk -ge $maxChunkBytes) { return @($lines) }
        $chunk = [Math]::Min($chunk * 4, $maxChunkBytes)
    }
}

try {
    [Console]::InputEncoding = New-Object System.Text.UTF8Encoding $false
    $data = [Console]::In.ReadToEnd().TrimStart([char]0xFEFF) | ConvertFrom-Json

    # Second stop in a row: do not loop forever.
    if ($data.stop_hook_active) { exit 0 }
    # Only the main session. Subagents end with SubagentStop; a stop carrying an agent id is skipped anyway.
    if ($data.agent_id) { exit 0 }

    $path = [string]$data.transcript_path
    $lastText = [string]$data.last_assistant_message
    $turn = $null
    if (-not $lastText) {
        # No last message in the input: take the last text block of the turn from the transcript.
        if (-not $path -or -not (Test-Path -LiteralPath $path)) { throw "transcript not found: '$path'" }
        $turn = Get-TurnLines $path
        for ($i = $turn.Count - 1; $i -ge 0 -and -not $lastText; $i--) {
            $line = $turn[$i]
            if ($line -notmatch '"type":"assistant"' -or $line -match '"isSidechain":true') { continue }
            if ($line -match '"type":"text"') { $lastText = Get-AssistantText $line }
        }
    }
    if (-not $lastText) { exit 0 }

    $trigger = Get-Trigger $lastText
    if (-not $trigger) { exit 0 }

    # Only now the answer path is looked for: reply buttons or a window in the turn let the stop pass.
    if ($null -eq $turn) {
        if (-not $path -or -not (Test-Path -LiteralPath $path)) { throw "transcript not found: '$path'" }
        $turn = Get-TurnLines $path
    }
    foreach ($line in $turn) {
        if ($line -notmatch '"type":"assistant"' -or $line -match '"isSidechain":true') { continue }
        if ($line.Contains("`"name`":`"$questionTool`"")) { exit 0 }
        if ($line.Contains("`"name`":`"$buttonTool`"") -and $line -match $buttonAskPattern) { exit 0 }
    }

    $ue = [string][char]0xFC
    $oe = [string][char]0xF6
    [Console]::Error.WriteLine("Best${ae}tigung fehlt: Die letzte Nachricht enth${ae}lt ein $trigger, aber in diesem Zug gab es weder Antwort-Kn${oe}pfe ($buttonTool mit Frage) noch ein R${ue}ckfragefenster ($questionTool). Braucht der Mensch etwas zu tun (Befehl, Lesebest${ae}tigung), steht alles in der Abschlussnachricht, und darunter stehen h${oe}chstens zwei Antwort-Kn${oe}pfe. Ein R${ue}ckfragefenster ist nur f${ue}r Entscheidungen zwischen mehreren Wegen da.")
    exit 2
}
catch {
    # Exit 1 is a non-blocking error: the stop goes through, but Claude Code shows stderr (exit 0 would hide it).
    [Console]::Error.WriteLine("rueckfrage-check: warning, not checked: $($_.Exception.Message) at $($_.ScriptStackTrace -replace "`r?`n", " | ")")
    exit 1
}
