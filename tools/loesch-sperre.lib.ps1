# The release of a list of working copies by the human (issue #1703), shared by tools/loesch-sperre.ps1 (the gate that
# tools/arbeitskopien.py asks) and the hook .claude/hooks/loesch-freigabe.ps1 (records the releases).
# Listing writes <main>/tmp/loesch-listen/<nr>.txt; the number follows from the content of that file. Only the message
# 'Entfernen <nr>' of the human releases exactly this list, once, for 24 hours. Releases and their use lie in
# <main>/.claude/loesch-freigaben.jsonl, not in version control. A release counts only if the hook is installed in the
# main folder. Test: python tools/arbeitskopien.tests.py. Keep this file ASCII-only.
. (Join-Path $PSScriptRoot 'design-sperre.lib.ps1')   # Find-HumanMessage, Get-Transcript, Get-MainFolder

$ReleaseHours = 24

# The number of a message that is nothing but 'Entfernen <nr>', else ''.
function Get-ReleaseNumber([string]$prompt) {
    if ((Remove-LeadingReminders $prompt) -match '\A(?i:entfernen)[ \t]+([0-9]{8})[.!]?\z') { return $Matches[1] }
    return ''
}

function Get-ReleaseList([string]$Main, [string]$Number) { return [IO.Path]::Combine($Main, 'tmp', 'loesch-listen', "$Number.txt") }

function Get-ReleaseFile([string]$Main) { return [IO.Path]::Combine($Main, '.claude', 'loesch-freigaben.jsonl') }

function Get-ListHash([string]$path) {
    $sha = [Security.Cryptography.SHA256]::Create()
    try { return ([BitConverter]::ToString($sha.ComputeHash([IO.File]::ReadAllBytes($path))) -replace '-', '').ToLowerInvariant() }
    finally { $sha.Dispose() }
}

# The same number as number() in tools/arbeitskopien.py.
function Get-ListNumber([string]$hash) { return [string](([Convert]::ToInt64($hash.Substring(0, 12), 16) % 90000000) + 10000000) }

# Records that the message 'Entfernen <nr>' arrived in this session; called by the hook only. Whether the human sent it
# is checked when the list is removed. Returns what happened.
function Add-Release([string]$Number, [string]$Session, [string]$Repository) {
    $main = Get-MainFolder $Repository
    if (-not $main) { return "NOT recorded: main folder not found." }
    $list = Get-ReleaseList $main $Number
    if ($Number -notmatch '^[0-9]{8}$' -or -not (Test-Path -LiteralPath $list)) { return "NOT recorded: there is no list $Number. List again and offer the new number." }
    $hash = Get-ListHash $list
    if ((Get-ListNumber $hash) -ne $Number) { return "NOT recorded: the list $Number was changed after it was written. List again." }
    $transcript = Get-Transcript $Session
    if (-not $transcript) { return "NOT recorded: no transcript of this session." }
    $entry = [ordered]@{ nummer = $Number; sha256 = $hash; time = [DateTime]::UtcNow.ToString('yyyy-MM-ddTHH:mm:ssZ'); session = $Session; position = [long]$transcript.Length }
    $file = Get-ReleaseFile $main
    [void][IO.Directory]::CreateDirectory((Split-Path -Parent $file))
    [IO.File]::AppendAllText($file, (($entry | ConvertTo-Json -Compress) + "`n"))
    return "recorded: list $Number is released once, for $ReleaseHours hours."
}

# The command of the hook as .claude/settings.json of the project registers it. Only exactly this one counts: a text that
# merely names the file ('# ...', 'echo ...', another file) records nothing.
$ReleaseHookCommand = 'powershell -NoProfile -ExecutionPolicy Bypass -File "$CLAUDE_PROJECT_DIR/.claude/hooks/loesch-freigabe.ps1"'

# Whether these settings (text of a settings file) run the hook for every message. Throws if they are not readable.
function Test-ReleaseEntry([string]$json) {
    foreach ($entry in @(($json | ConvertFrom-Json).hooks.UserPromptSubmit)) {
        foreach ($hook in @($entry.hooks)) {
            if ([string]$hook.type -ceq 'command' -and [string]$hook.command -ceq $ReleaseHookCommand) { return $true }
        }
    }
    return $false
}

# Whether the hook that records releases is installed: its file lies in the main folder, the settings there run it, and
# neither settings.json nor settings.local.json switches all hooks off. Without it the file of releases has no guard, so
# nothing in it counts. Unreadable means no.
function Test-ReleaseHook([string]$Main) {
    try {
        if (-not (Test-Path -LiteralPath ([IO.Path]::Combine($Main, '.claude', 'hooks', 'loesch-freigabe.ps1')) -PathType Leaf)) { return $false }
        $settings = [IO.File]::ReadAllText([IO.Path]::Combine($Main, '.claude', 'settings.json'))
        if (($settings | ConvertFrom-Json).disableAllHooks -or -not (Test-ReleaseEntry $settings)) { return $false }
        $local = [IO.Path]::Combine($Main, '.claude', 'settings.local.json')
        if ((Test-Path -LiteralPath $local) -and ([IO.File]::ReadAllText($local) | ConvertFrom-Json).disableAllHooks) { return $false }
        return $true
    } catch { return $false }
}

# Uses up the release of a list: 'frei' if the human released exactly this list, at most 24 hours ago and not yet used,
# else the reason why not. The file is held while it is read and written, so one release serves one run only.
# Success is a word of its own: a function that breaks off returns nothing, and nothing must not mean yes.
function Use-Release([string]$Number, [string]$Repository) {
    $main = Get-MainFolder $Repository
    if (-not $main) { return 'Hauptordner nicht gefunden.' }
    if ($Number -notmatch '^[0-9]{8}$') { return 'Keine gueltige Nummer.' }
    $list = Get-ReleaseList $main $Number
    if (-not (Test-Path -LiteralPath $list)) { return "Es gibt keine Liste $Number." }
    $hash = Get-ListHash $list
    if ((Get-ListNumber $hash) -ne $Number) { return "Die Liste $Number wurde nach dem Schreiben geaendert." }
    if (-not (Test-ReleaseHook $main)) { return 'Der Freigabe-Hook ist im Hauptordner nicht eingebaut oder abgeschaltet; ohne ihn wird nichts entfernt.' }
    $file = Get-ReleaseFile $main
    if (-not (Test-Path -LiteralPath $file)) { return "Es gibt keine Freigabe fuer die Liste $Number." }

    $stream = New-Object IO.FileStream($file, [IO.FileMode]::Open, [IO.FileAccess]::ReadWrite, [IO.FileShare]::None)
    try {
        $reader = New-Object IO.StreamReader($stream, (New-Object Text.UTF8Encoding $false))
        $entries = New-Object Collections.ArrayList
        foreach ($line in ($reader.ReadToEnd() -split "`n")) {
            if (-not $line.Trim()) { continue }
            # A line that cannot be read may be the record of a use: then nothing counts.
            try { [void]$entries.Add(($line | ConvertFrom-Json)) } catch { return 'Die Datei der Freigaben ist nicht lesbar.' }
        }
        $mine = @($entries | Where-Object { [string]$_.nummer -ceq $Number -and [string]$_.sha256 -ceq $hash })
        if ($mine.Count -eq 0) { return "Es gibt keine Freigabe fuer die Liste $Number." }
        $used = @($entries | Where-Object { [string]$_.verbraucht -ceq $Number } | ForEach-Object { [string]$_.nachricht })
        $reason = 'Eine Freigabe ist eingetragen, aber im Gespraechsprotokoll steht dazu keine Nachricht des Menschen.'
        [array]::Reverse($mine)
        foreach ($entry in $mine) {
            try { $time = [datetime]$entry.time } catch { continue }
            $sent = Find-HumanMessage -Session ([string]$entry.session) -Time $time -Position ([long]$entry.position) -Word 'entfernen' -Test { param($text) (Get-ReleaseNumber $text) -ceq $Number }
            if ($null -eq $sent) { continue }
            # Counted from the message in the transcript, not from the record.
            $age = ([DateTime]::UtcNow - $sent).TotalHours
            if ($age -gt $ReleaseHours -or $age -lt -0.1) { $reason = "Die Freigabe ist abgelaufen (aelter als $ReleaseHours Stunden)."; continue }
            $key = $sent.ToString('yyyy-MM-ddTHH:mm:ss.fffZ')
            if ($used -ccontains $key) { $reason = 'Die Freigabe ist schon verbraucht.'; continue }
            $record = [ordered]@{ verbraucht = $Number; nachricht = $key; time = [DateTime]::UtcNow.ToString('yyyy-MM-ddTHH:mm:ssZ') }
            $bytes = (New-Object Text.UTF8Encoding $false).GetBytes(($record | ConvertTo-Json -Compress) + "`n")
            [void]$stream.Seek(0, [IO.SeekOrigin]::End)
            $stream.Write($bytes, 0, $bytes.Length)
            return 'frei'
        }
        return $reason
    } finally { $stream.Dispose() }
}
