# PreToolUse hook for Edit and Write.
# Blocks (exit code 2) edits that would weaken tests or touch the Obsidian settings.
# Input that cannot be read and any error in this script block too (#1691).
# Keep this file ASCII-only: Windows PowerShell 5.1 reads scripts without BOM as ANSI.

# Without this an error would leave the script running or end it with exit code 0, which means allowed.
trap {
    [Console]::Error.WriteLine("Blocked: guard-edit could not check this call ($($_.Exception.Message -replace '\s+', ' ')).")
    exit 2
}

# The raw stream, see guard-shell.ps1.
$reader = New-Object IO.StreamReader([Console]::OpenStandardInput(), (New-Object System.Text.UTF8Encoding $false), $false)
$data = $reader.ReadToEnd().TrimStart([char]0xFEFF) | ConvertFrom-Json

function Block([string]$message) {
    [Console]::Error.WriteLine($message)
    exit 2
}

if ($data.tool_input -isnot [Management.Automation.PSCustomObject] -or -not $data.tool_input.PSObject.Properties['file_path']) {
    throw 'the input has no tool_input.file_path'
}
$path = [string]$data.tool_input.file_path
if (-not $path) { exit 0 }
$normalized = $path -replace '\\', '/'

# The vault has no version history; its settings folder is never ours to change.
if ($normalized -match '(?i)/Obsidian/Gamedev/\.obsidian/') {
    Block "Blocked: $path belongs to the Obsidian settings (.obsidian). The vault has no version history. Write notes only, never settings."
}

# The approvals of design come from the human ('Abnahme <nr>' in the chat), and the transcripts prove it (#1658).
if ($normalized -match '(?i)(^|/)design-abnahmen' -or $normalized -match '(?i)/\.claude/projects/.+\.jsonl') {
    Block "Blocked: $path is written by the program only. The approval of design is the human's: show the finished state in the chat and offer 'Abnahme <nr>' as an answer button."
}
# The same for the releases to remove working copies ('Entfernen <nr>', #1703).
if ($normalized -match '(?i)(^|/)loesch-freigaben') {
    Block "Blocked: $path is written by the program only. The release for removing working copies is the human's: show the list in the chat and offer 'Entfernen <Nummer>' as an answer button."
}

# Tests must not be removed or skipped to get a green run.
if ($normalized -match '(?i)/tests/.+\.cs$') {
    if ($data.tool_name -eq 'Write') {
        $before = ''
        if (Test-Path -LiteralPath $path) { $before = [IO.File]::ReadAllText($path) }
        $after = [string]$data.tool_input.content
    }
    else {
        $before = [string]$data.tool_input.old_string
        $after = [string]$data.tool_input.new_string
    }

    $testAttribute = '\[(Fact|Theory)\b'
    $testsBefore = [regex]::Matches($before, $testAttribute).Count
    $testsAfter = [regex]::Matches($after, $testAttribute).Count
    if ($testsAfter -lt $testsBefore) {
        Block "Blocked: this edit removes $($testsBefore - $testsAfter) test(s) from $path. Tests are never deleted to get green. If the test itself is wrong, stop and ask the lead; the human decides."
    }

    $skip = '\bSkip\s*='
    if ([regex]::Matches($after, $skip).Count -gt [regex]::Matches($before, $skip).Count) {
        Block "Blocked: this edit adds 'Skip =' to a test in $path. Tests are never skipped to get green. Fix the code or ask the lead."
    }
}

exit 0
