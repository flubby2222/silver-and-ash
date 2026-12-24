# PreToolUse hook for shell commands and agent starts (issue #1596): stops the sessions before drive C: is full.
# Only heavy actions are looked at: dotnet build/test/run/publish, Blender, ffmpeg, bot runs, Stryker,
# 'git worktree add', 'git clone', the tools that start these, and the start of a new agent. Everything else -
# reading, git status, commits, cleaning up - ends here at once, so the lock can always be left again.
#   below the lock limit    : blocks (exit 2) and says what takes space and how to clean up
#   below the warning limit : lets through and reports it
#   space not measurable    : lets through and reports it
# A failure of the hook itself never blocks. Limits and causes: tools/platte.lib.ps1. Background: docs/platte-c.md.
# Commands in scripts, aliases or variables that do not name the program are not seen.
# -FreiGB, -Laufwerk and -TempPfad exist for the test only; the app starts this hook without parameters.
# Test: tools/platte-pruefen.tests.ps1. Keep this file ASCII-only.
param([double]$FreiGB = -1, [string]$Laufwerk = 'C', [string]$TempPfad = '')

$ErrorActionPreference = 'Stop'

# --- which program does a command start? -----------------------------------------

# Splits a command into its simple commands, each a list of words; quotes are removed, text in quotes stays one word.
function Split-Command([string]$text, [bool]$isPs) {
    $segments = New-Object Collections.Generic.List[object]
    $words = New-Object Collections.Generic.List[string]
    $word = New-Object Text.StringBuilder
    $started = $false
    $quote = ''
    $n = $text.Length
    for ($i = 0; $i -lt $n; $i++) {
        $c = [string]$text[$i]
        $next = if ($i + 1 -lt $n) { [string]$text[$i + 1] } else { '' }
        if ($quote) {
            if ($c -eq $quote) { $quote = '' }
            elseif (-not $isPs -and $quote -eq '"' -and $c -eq '\' -and ($next -eq '"' -or $next -eq '\')) { [void]$word.Append($next); $i++ }
            else { [void]$word.Append($c) }
            continue
        }
        if ($c -eq '"' -or $c -eq "'") { $quote = $c; $started = $true; continue }
        # line continuation and escapes
        if (($isPs -and $c -eq '`') -or (-not $isPs -and $c -eq '\' -and ' "''`;|&()<>#'.Contains($next)) -or
            (-not $isPs -and $c -eq '\' -and ($next -eq "`r" -or $next -eq "`n"))) {
            if ($next -ne "`r" -and $next -ne "`n") { [void]$word.Append($next); $started = $true }
            $i++
            if ($next -eq "`r" -and $i + 1 -lt $n -and $text[$i + 1] -eq "`n") { $i++ }
            continue
        }
        if ($c -eq '#' -and -not $started) {
            while ($i + 1 -lt $n -and $text[$i + 1] -ne "`n") { $i++ }
            continue
        }
        if ($c -eq '{' -and $word.Length -gt 0 -and $word[$word.Length - 1] -eq '$') {
            while ($i -lt $n -and $text[$i] -ne '}') { [void]$word.Append($text[$i]); $i++ }
            if ($i -lt $n) { [void]$word.Append('}') }
            continue
        }
        $isSeparator = ";|&(){}`r`n".Contains($c) -or (-not $isPs -and $c -eq '`')
        if ($isSeparator -or $c -eq ' ' -or $c -eq "`t") {
            if ($started -or $word.Length -gt 0) { $words.Add($word.ToString()); [void]$word.Clear(); $started = $false }
            if ($isSeparator -and $words.Count -gt 0) {
                $segments.Add($words.ToArray())
                $words.Clear()
            }
            continue
        }
        [void]$word.Append($c)
        $started = $true
    }
    if ($started -or $word.Length -gt 0) { $words.Add($word.ToString()) }
    if ($words.Count -gt 0) { $segments.Add($words.ToArray()) }
    return , $segments
}

# Text handed to a command (heredoc, here-string) is not run, unless a shell takes it.
function Remove-PlainText([string]$text) {
    $heredoc = '(?m)^(?<head>[^\r\n]*?)<<-?\s*[''"]?(?<tag>\w+)[''"]?(?<tail>[^\r\n]*)\r?\n(?s:.*?)\r?\n[ \t]*\k<tag>\b'
    $text = [regex]::Replace($text, $heredoc, {
        param($m)
        if (($m.Groups['head'].Value + ' ' + $m.Groups['tail'].Value) -match '(?i)(^|[\s|;&])(bash|sh|zsh|pwsh|powershell)(\.exe)?([\s|;&-]|$)') { return $m.Value }
        return $m.Groups['head'].Value + ' ' + $m.Groups['tail'].Value
    })
    return [regex]::Replace($text, '(?s)@''.*?\r?\n''@|@".*?\r?\n"@', ' ')
}

# Our tools that start heavy programs themselves.
$heavyScripts = @{
    'gegenprobe.sh' = 'Gegenprobe (dotnet test)'; 'stryker.ps1' = 'Stryker'; 'crap-report.py' = 'CRAP-Bericht (dotnet test)'
    'qc-runde.ps1' = 'QC-Runde'; 'clip.ps1' = 'ffmpeg (clip.ps1)'; 'mitschnitt.ps1' = 'Mitschnitt (dotnet run)'
    'rendern3.sh' = 'Blender (rendern3.sh)'; 'rendern4.sh' = 'Blender (rendern4.sh)'; 'rendern5.sh' = 'Blender (rendern5.sh)'
    'bildfolge3.sh' = 'ffmpeg (bildfolge3.sh)'
}
$wrappers = @('nice', 'timeout', 'time', 'env', 'nohup', 'stdbuf', 'xargs', 'command', 'exec', 'call', 'setsid', 'winpty',
    'then', 'do', 'else', 'elif', 'if', 'while', 'until', '!', '.', 'source')

function Get-Leaf([string]$path) { return (($path -split '[\\/]')[-1]).ToLowerInvariant() }

function Get-FirstArgument([string[]]$rest) {
    foreach ($w in $rest) { if (-not $w.StartsWith('-')) { return $w } }
    return ''
}

function Get-DotnetKind([string[]]$rest) {
    $sub = (Get-FirstArgument $rest).ToLowerInvariant()
    if (@('build', 'test', 'run', 'publish', 'msbuild', 'pack', 'watch') -contains $sub) { return "dotnet $sub" }
    if ($sub -eq 'stryker' -or ($sub -eq 'tool' -and ($rest -join ' ') -match '(?i)\brun\b.*stryker')) { return 'Stryker' }
    if (($rest -join ' ') -match '(?i)botrun[^\s]*\.dll') { return 'Bot-Lauf' }
    return ''
}

function Get-GitKind([string[]]$rest) {
    $i = 0
    while ($i -lt $rest.Count -and $rest[$i].StartsWith('-')) {
        if (@('-C', '-c', '--git-dir', '--work-tree', '--namespace') -ccontains $rest[$i]) { $i++ }
        $i++
    }
    if ($i -ge $rest.Count) { return '' }
    if ($rest[$i] -eq 'clone') { return 'git clone' }
    if ($rest[$i] -eq 'worktree' -and $i + 1 -lt $rest.Count -and
        (Get-FirstArgument $rest[($i + 1)..($rest.Count - 1)]) -eq 'add') { return 'git worktree add' }
    return ''
}

# bash -c "...", powershell -Command ... / -File x, cmd //c ...
function Get-ShellKind([string]$program, [string[]]$rest, [int]$depth) {
    for ($i = 0; $i -lt $rest.Count; $i++) {
        $w = $rest[$i]
        $isCommand = if ($program -eq 'cmd') { $w -match '^//?[ck]$' }
            elseif ($program -match '^(powershell|pwsh)$') { $w -match '^-(c|command)$' }
            else { $w -cmatch '^-[a-z]*c$' }
        if ($isCommand) {
            if ($i + 1 -ge $rest.Count) { return '' }
            $inner = if ($program -match '^(cmd|powershell|pwsh)$') { $rest[($i + 1)..($rest.Count - 1)] -join ' ' } else { $rest[$i + 1] }
            return Get-HeavyKind $inner ($program -match '^(powershell|pwsh)$') ($depth + 1)
        }
        if ($program -match '^(powershell|pwsh)$') {
            if ($w -match '^-(executionpolicy|ep|version|windowstyle|outputformat)$') { $i++; continue }
            if ($w -match '^-(f|file)$') { continue }
        }
        if ($w.StartsWith('-') -or ($program -eq 'cmd')) { continue }
        $script = Get-Leaf $w
        if ($heavyScripts.ContainsKey($script)) { return $heavyScripts[$script] }
        return ''
    }
    return ''
}

# Start-Process [-FilePath] program [-ArgumentList ...]
function Get-StartKind([string[]]$rest, [int]$depth) {
    $program = ''
    $arguments = @()
    for ($i = 0; $i -lt $rest.Count; $i++) {
        if ($rest[$i] -match '^-filepath$' -and $i + 1 -lt $rest.Count) { $program = $rest[$i + 1]; $i++ }
        elseif ($rest[$i] -match '^-(argumentlist|args)$' -and $i + 1 -lt $rest.Count) { $arguments += $rest[$i + 1]; $i++ }
        elseif ($rest[$i] -match '^-(workingdirectory|redirectstandard\w+|windowstyle)$') { $i++ }
        elseif ($rest[$i].StartsWith('-')) { continue }
        elseif (-not $program) { $program = $rest[$i] }
        else { $arguments += $rest[$i] }
    }
    if (-not $program) { return '' }
    return Get-HeavyKind ('"' + $program + '" ' + ($arguments -join ' ')) $true ($depth + 1)
}

function Get-SegmentKind([string[]]$words, [bool]$isPs, [int]$depth) {
    $i = 0
    $wrapped = $false
    while ($i -lt $words.Count) {
        $w = $words[$i]
        if ($w -match '^[A-Za-z_]\w*=') { $i++; continue }                                  # VAR=value cmd
        if ($w.StartsWith('$') -and $i + 1 -lt $words.Count -and $words[$i + 1] -eq '=') { $i += 2; continue }  # $x = cmd
        if ($wrappers -contains (Get-Leaf $w)) { $i++; $wrapped = $true; continue }
        if ($wrapped -and ($w.StartsWith('-') -or $w -match '^(\d+(\.\d+)?[smhd]?|INT|TERM|KILL|HUP)$')) { $i++; continue }
        break
    }
    if ($i -ge $words.Count) { return '' }
    $leaf = Get-Leaf ($words[$i] -replace '^\$[\w:]+=', '')
    $program = $leaf -replace '\.(exe|cmd|bat|com)$', ''
    $rest = @()
    if ($i + 1 -lt $words.Count) { $rest = @($words[($i + 1)..($words.Count - 1)]) }
    if ($rest -contains '--help' -or $rest -contains '--version' -or $rest -ccontains '-version') { return '' }

    if ($heavyScripts.ContainsKey($leaf)) { return $heavyScripts[$leaf] }
    if ($program -eq 'dotnet') { return Get-DotnetKind $rest }
    if ($program -eq 'dotnet-stryker' -or $program -eq 'stryker') { return 'Stryker' }
    if ($program -eq 'msbuild') { return 'dotnet msbuild' }
    if ($program -eq 'blender' -or $program -eq 'blender-launcher' -or $program -match '^\$\{?(env:)?\w*blender\w*\}?$') { return 'Blender' }
    if ($program -eq 'ffmpeg' -or $program -match '^\$\{?(env:)?\w*ffmpeg\w*\}?$') { return 'ffmpeg' }
    if ($program -match '^silverandash\.botrun$') { return 'Bot-Lauf' }
    if ($program -eq 'git') { return Get-GitKind $rest }
    if ($program -eq 'gh' -and $rest.Count -ge 2 -and $rest[0] -eq 'repo' -and $rest[1] -eq 'clone') { return 'git clone' }
    if ($program -match '^(bash|sh|zsh|dash|powershell|pwsh|cmd|python|python3|py)$') { return Get-ShellKind $program $rest $depth }
    if ($program -match '^(eval|iex|invoke-expression)$') { return Get-HeavyKind ($rest -join ' ') $isPs ($depth + 1) }
    if ($program -match '^(start-process|saps|start)$') { return Get-StartKind $rest $depth }
    return ''
}

# The name of the first heavy action in a command, or '' if there is none.
function Get-HeavyKind([string]$command, [bool]$isPs, [int]$depth = 0) {
    if ($depth -gt 3) { return '' }
    foreach ($segment in (Split-Command (Remove-PlainText $command) $isPs)) {
        $kind = Get-SegmentKind $segment $isPs $depth
        if ($kind) { return $kind }
    }
    return ''
}

# --- the hook ---------------------------------------------------------------------

function Send-Note([string]$message) {
    @{ systemMessage = $message; hookSpecificOutput = @{ hookEventName = 'PreToolUse'; additionalContext = $message } } |
        ConvertTo-Json -Depth 4 -Compress
}

try {
    [Console]::InputEncoding = New-Object System.Text.UTF8Encoding $false
    [Console]::OutputEncoding = New-Object System.Text.UTF8Encoding $false
    $data = [Console]::In.ReadToEnd().TrimStart([char]0xFEFF) | ConvertFrom-Json
    $tool = [string]$data.tool_name

    $what = ''
    if (@('Agent', 'Task', 'Workflow') -contains $tool) { $what = 'Start eines neuen Agenten' }
    elseif (@('Bash', 'PowerShell', 'Monitor') -contains $tool) {
        $what = Get-HeavyKind ([string]$data.tool_input.command) ($tool -eq 'PowerShell')
    }
    if (-not $what) { exit 0 }

    . (Join-Path (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) 'tools\platte.lib.ps1')
    $free = if ($FreiGB -ge 0) { $FreiGB } else { Get-FreierPlatzGB $Laufwerk }
    if ($null -eq $free) {
        Send-Note "Platte ${Laufwerk}: freier Platz nicht messbar (Hook platte-check). '$what' l$([char]0xE4)uft ungepr$([char]0xFC)ft."
        exit 0
    }
    $level = Get-PlatteStufe $free $PlatteWarnungGB $PlatteSperreGB
    if ($level -eq 0) { exit 0 }

    $name = '-TempPfad'
    if (-not $TempPfad) { $TempPfad = Get-BenutzerTemp; $name = '%LOCALAPPDATA%\Temp' }
    $causes = (Format-Verursacher (Get-Verursacher $TempPfad 3000) 4 $name) -join "`n"
    $ae = [string][char]0xE4; $ue = [string][char]0xFC; $oe = [string][char]0xF6
    $script = 'powershell -NoProfile -ExecutionPolicy Bypass -File tools/'

    if ($level -eq 1) {
        Send-Note (('Platte {0}: wird knapp - {1:N1} GB frei (Warnung unter {2} GB, Sperre unter {3} GB). ' -f
                $Laufwerk, $free, $PlatteWarnungGB, $PlatteSperreGB) +
            "'$what' l${ae}uft. Bitte jetzt aufr${ae}umen, Anleitung: docs/platte-c.md.`n$causes")
        exit 0
    }

    $text = @(
        ('Gesperrt (Platte {0}: fast voll): nur {1:N1} GB frei, Sperre unter {2} GB. Angehalten: {3}.' -f
            $Laufwerk, $free, $PlatteSperreGB, $what)
        $causes
        "So wird wieder Platz (Anleitung mit allen Ursachen: docs/platte-c.md):"
        "  1. eigene tmp/-Ordner, Klone, Baukopien und Einzelbilder im eigenen Worktree entfernen"
        "  2. ${script}leere-temp-ordner.ps1   (Vorschau; mit -Loeschen entfernen)"
        "  3. ${script}platte-pruefen.ps1   (misst neu)"
        "Weiter m${oe}glich: Lesen, git status, Commits, Aufr${ae}um-Werkzeuge. Nichts l${oe}schen, was andere angelegt haben;"
        "reicht das nicht, der Leitung bzw. dem Menschen melden, statt die Sperre zu umgehen."
    ) -join "`n"
    [Console]::Error.WriteLine($text)
    exit 2
} catch {
    # A broken check must not become a trap: let the call through and say so.
    try { Send-Note "Hook platte-check ist fehlgeschlagen ($($_.Exception.GetType().Name)); der Aufruf l$([char]0xE4)uft ungepr$([char]0xFC)ft." } catch { }
    exit 0
}
