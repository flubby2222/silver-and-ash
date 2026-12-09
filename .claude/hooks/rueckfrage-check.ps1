# Stop hook: the lead must open an AskUserQuestion window whenever it asks the human to do something.
# Trigger: the last assistant text of the turn has a powershell code block or a signal word,
# and the same turn has no AskUserQuestion call. Then the stop is blocked (exit code 2).
# A turn is everything since the last real user message (not a tool result, not a system note).
# Own errors never block: warning on stderr, exit 0.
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

# The transcript is read from the end in growing chunks; logs can be hundreds of MB.
$firstChunkBytes = 2MB
$maxChunkBytes = 64MB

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

# True for a line that opens a turn: a real message of the human.
function Test-HumanMessage([string]$line) {
    if ($line -notmatch '"type":"user"') { return $false }
    if ($line -match '"type":"tool_result"') { return $false }
    if ($line -match '"isMeta":true') { return $false }
    if ($line -match '"isSidechain":true') { return $false }
    $entry = $line | ConvertFrom-Json
    if ($entry.isMeta -or $entry.isSidechain) { return $false }
    if ($entry.origin -and $entry.origin.kind -ne 'human') { return $false }
    $content = $entry.message.content
    if ($content -is [string]) { return $true }
    foreach ($part in @($content)) { if ($part.type -eq 'text') { return $true } }
    return $false
}

function Get-AssistantText([string]$line) {
    $entry = $line | ConvertFrom-Json
    $parts = @()
    foreach ($part in @($entry.message.content)) {
        if ($part.type -eq 'text') { $parts += [string]$part.text }
    }
    return ($parts -join "`n")
}

try {
    [Console]::InputEncoding = New-Object System.Text.UTF8Encoding $false
    $data = [Console]::In.ReadToEnd().TrimStart([char]0xFEFF) | ConvertFrom-Json

    # Second stop in a row: do not loop forever.
    if ($data.stop_hook_active) { exit 0 }
    # Only the main session. Subagents end with SubagentStop; a stop carrying an agent id is skipped anyway.
    if ($data.agent_id) { exit 0 }

    $path = [string]$data.transcript_path
    if (-not $path -or -not (Test-Path -LiteralPath $path)) { throw "transcript not found: '$path'" }

    $chunk = $firstChunkBytes
    $turn = $null
    while ($true) {
        $tail = Get-TailLines $path $chunk
        $lines = $tail.Lines
        $startIndex = -1
        for ($i = $lines.Count - 1; $i -ge 0; $i--) {
            if (Test-HumanMessage $lines[$i]) { $startIndex = $i; break }
        }
        if ($startIndex -ge 0) { $turn = @($lines[$startIndex..($lines.Count - 1)]); break }
        if ($tail.Complete -or $chunk -ge $maxChunkBytes) { $turn = @($lines); break }
        $chunk = $chunk * 4
    }

    # Last assistant line that carries a text block.
    $lastText = $null
    $hasQuestion = $false
    for ($i = $turn.Count - 1; $i -ge 0; $i--) {
        $line = $turn[$i]
        if ($line -notmatch '"type":"assistant"' -or $line -match '"isSidechain":true') { continue }
        if ($line.Contains("`"name`":`"$questionTool`"")) { $hasQuestion = $true }
        if ($null -eq $lastText -and $line -match '"type":"text"') {
            $text = Get-AssistantText $line
            if ($text) { $lastText = $text }
        }
    }
    if ($null -eq $lastText) { exit 0 }

    $trigger = $null
    if ($lastText -match $codeBlockPattern) { $trigger = 'powershell code block' }
    else {
        foreach ($word in $signalWords) {
            if ($lastText.IndexOf($word, [StringComparison]::OrdinalIgnoreCase) -ge 0) { $trigger = "signal word '$word'"; break }
        }
    }
    if (-not $trigger) { exit 0 }
    if ($hasQuestion) { exit 0 }

    $ue = [string][char]0xFC
    $oe = [string][char]0xF6
    [Console]::Error.WriteLine("R${ue}ckfragefenster fehlt: Die letzte Nachricht enth${ae}lt ein $trigger, aber in diesem Zug gab es keinen Aufruf von $questionTool. Braucht der Mensch etwas zu tun (Befehl, Entscheidung, Lesebest${ae}tigung), ${oe}ffne ein R${ue}ckfragefenster mit $questionTool; Befehle stehen zus${ae}tzlich als Codebl${oe}cke im Chat.")
    exit 2
}
catch {
    [Console]::Error.WriteLine("rueckfrage-check: warning, not checked: $($_.Exception.Message) at $($_.ScriptStackTrace -replace "`r?`n", " | ")")
    exit 0
}
