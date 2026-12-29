# PreToolUse hook for Edit and Write.
# Blocks (exit code 2) edits that would weaken tests, touch the Obsidian settings, write an approval of the human or take
# the guard in front of removing working copies away.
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
# The patterns below look at where the path leads: '.claude/hooks/../settings.json' is the settings file.
$full = $path
if (-not [IO.Path]::IsPathRooted($full) -and $data.cwd) { $full = Join-Path ([string]$data.cwd) $full }
if ([IO.Path]::IsPathRooted($full)) { $full = [IO.Path]::GetFullPath($full) }
$normalized = $full -replace '\\', '/'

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

# Whether these settings switch all hooks off. Read as JSON, which knows more than one way to write a name; what is
# not readable is searched as text with its escapes resolved.
function Test-HooksOff([string]$json) {
    try {
        $switch = ($json | ConvertFrom-Json).PSObject.Properties['disableAllHooks']
        return $null -ne $switch -and -not ($switch.Value -is [bool] -and -not $switch.Value)
    } catch {
        $plain = [regex]::Replace($json, '\\u([0-9a-fA-F]{4})', { param($m) [string][char][Convert]::ToInt32($m.Groups[1].Value, 16) })
        return $plain -match '"disableAllHooks"\s*:(?!\s*false\b)'
    }
}

# The guard in front of removing working copies must stay on (#1703): no settings file switches all hooks off, and in the
# main folder, where the gate looks, the hook and its entry stay. A working copy changes by pull request as before.
if ($normalized -match '(?i)(^|/)\.claude/(settings(\.local)?\.json|hooks/loesch-freigabe\.ps1)$') {
    $isHook = $full -match '(?i)\.ps1$'
    $root = Split-Path -Parent (Split-Path -Parent $full)
    if ($isHook) { $root = Split-Path -Parent $root }
    # Only the main folder has a folder '.git'; a working copy has a file of that name.
    $inMain = Test-Path -LiteralPath (Join-Path $root '.git') -PathType Container
    $ask = "Working copies are removed only with the release of the human, and the hook that records it must stay on. Change it on a branch in a working copy (pull request); the human merges."
    if ($isHook) {
        if ($inMain) { Block "Blocked: $path is the hook behind 'Entfernen <Nummer>' of the main folder. $ask" }
    } else {
        $before = ''
        if (Test-Path -LiteralPath $full) { $before = [IO.File]::ReadAllText($full) -replace "`r", '' }
        if ($data.tool_name -eq 'Write') { $after = [string]$data.tool_input.content }
        else {
            $old = ([string]$data.tool_input.old_string) -replace "`r", ''
            $new = ([string]$data.tool_input.new_string) -replace "`r", ''
            $after = $before
            $at = if ($old) { $before.IndexOf($old, [StringComparison]::Ordinal) } else { -1 }
            if ($at -ge 0 -and $data.tool_input.replace_all) { $after = $before.Replace($old, $new) }
            elseif ($at -ge 0) { $after = $before.Substring(0, $at) + $new + $before.Substring($at + $old.Length) }
            elseif (-not $before) { $after = $new }
        }
        if ((Test-HooksOff $after) -and -not (Test-HooksOff $before)) {
            Block "Blocked: this would switch off all hooks in $path. $ask"
        }
        if ($inMain -and $full -match '(?i)settings\.json$') {
            . (Join-Path $PSScriptRoot '..\..\tools\loesch-sperre.lib.ps1')
            $was = try { Test-ReleaseEntry $before } catch { $false }
            $stays = try { Test-ReleaseEntry $after } catch { $false }
            if ($was -and -not $stays) { Block "Blocked: this would take the entry of loesch-freigabe.ps1 out of $path (or leave no readable JSON). $ask" }
        }
    }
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
