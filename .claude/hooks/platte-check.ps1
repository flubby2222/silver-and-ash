# PreToolUse hook for shell commands and agent starts (issue #1596): stops the sessions before drive C: is full.
# Only heavy actions are looked at: dotnet build/test/run/publish, Blender, ffmpeg, bot runs, Stryker,
# 'git worktree add', 'git clone', the tools that start these, and the start of a new agent. Everything else -
# reading, git status, commits, cleaning up - ends here at once, so the lock can always be left again.
#   below the lock limit    : blocks (exit 2) and says what takes space and how to clean up
#   below the warning limit : lets through and reports it
#   space not measurable    : lets through and reports it
# The drive of the project (issue #1703) only warns, at the same actions; it never blocks on its own.
# A failure of the hook itself never blocks. Limits and causes: tools/platte.lib.ps1. Background: docs/platte-c.md.
# Commands in scripts, aliases or variables that do not name the program are not seen.
# -FreiGB, -Laufwerk, -TempPfad and -Projekt* exist for the test only; the app starts this hook without parameters.
# Test: tools/platte-pruefen.tests.ps1. Keep this file ASCII-only.
param([double]$FreiGB = -1, [string]$Laufwerk = 'C', [string]$TempPfad = '',
    [string]$ProjektLaufwerk = '', [double]$ProjektFreiGB = -1)

$ErrorActionPreference = 'Stop'

# --- which program does a command start? -----------------------------------------

# Splits a command into its simple commands, each a list of words without their quotes; text in quotes stays one word
# and targets of redirections are dropped. What stands in (), {}, $( ) or backticks - $( ) and backticks also inside
# double quotes - is split into commands of its own; the command around it goes on, and there the whole group is part
# of one word (the approach of Split-Commands in the release lock of guard-shell.ps1, PR #1592).
function Split-Command([string]$text, [bool]$isPs) {
    $commands = New-Object Collections.Generic.List[object]
    $words = New-Object Collections.Generic.List[string]
    $word = New-Object Text.StringBuilder
    $started = $false
    $skip = $false     # the next word is the target of a redirection
    $quote = ''
    $groups = New-Object Collections.Generic.Stack[object]
    $n = $text.Length
    for ($i = 0; $i -lt $n; $i++) {
        $c = [string]$text[$i]
        $next = if ($i + 1 -lt $n) { [string]$text[$i + 1] } else { '' }
        $open = ''     # the closer of a group that starts here
        if ($quote -eq "'") {
            if ($c -eq "'") { $quote = '' } else { [void]$word.Append($c) }
            continue
        }
        if ($quote) {
            if ($c -eq '"') { $quote = ''; continue }
            if ($c -eq '$' -and $next -eq '(') { $open = ')' }
            elseif (-not $isPs -and $c -eq '`') { $open = '`' }
            elseif (($isPs -and $c -eq '`') -or (-not $isPs -and $c -eq '\' -and '"\$`'.Contains($next))) {
                [void]$word.Append($next); $i++; continue
            }
            else { [void]$word.Append($c); continue }
        } else {
            if ($c -eq '"' -or $c -eq "'") { $quote = $c; $started = $true; continue }
            # line continuation and escapes
            if (($isPs -and $c -eq '`') -or (-not $isPs -and $c -eq '\' -and ' "''`;|&(){}<>#$'.Contains($next)) -or
                (-not $isPs -and $c -eq '\' -and ($next -eq "`r" -or $next -eq "`n"))) {
                if ($next -ne "`r" -and $next -ne "`n") { [void]$word.Append($next); $started = $true }
                $i++
                if ($next -eq "`r" -and $i + 1 -lt $n -and $text[$i + 1] -eq "`n") { $i++ }
                continue
            }
            if ($c -eq '#' -and -not $started -and $word.Length -eq 0) {
                while ($i + 1 -lt $n -and $text[$i + 1] -ne "`n") { $i++ }
                continue
            }
            if ($c -eq '{' -and $word.Length -gt 0 -and $word[$word.Length - 1] -eq '$') {
                while ($i -lt $n -and $text[$i] -ne '}') { [void]$word.Append($text[$i]); $i++ }
                if ($i -lt $n) { [void]$word.Append('}') }
                continue
            }
            $closes = $groups.Count -gt 0 -and $groups.Peek().Closer -eq $c
            if (-not $closes) {
                if ($c -eq '$' -and $next -eq '(') { $open = ')' }
                elseif ($c -eq '(') { $open = ')' }
                elseif ($c -eq '{') { $open = '}' }
                elseif (-not $isPs -and $c -eq '`') { $open = '`' }
            }
        }
        if ($open) {
            $groups.Push(@{ Closer = $open; Start = $i; Words = $words; Word = $word; Started = $started; Skip = $skip
                    Quote = $quote })
            $words = New-Object Collections.Generic.List[string]
            $word = New-Object Text.StringBuilder
            $started = $false; $skip = $false; $quote = ''
            if ($c -eq '$') { $i++ }
            continue
        }

        $isRedirect = $c -eq '>' -or $c -eq '<' -or ($c -eq '&' -and $next -eq '>')
        $isSeparator = $closes -or (-not $isRedirect -and ";|&)}`r`n".Contains($c))
        if ($isRedirect -or $isSeparator -or $c -eq ' ' -or $c -eq "`t") {
            if ($isRedirect -and $word.ToString() -match '^\d$') { [void]$word.Clear(); $started = $false }   # 2>
            if ($started -or $word.Length -gt 0) {
                if (-not $skip) { $words.Add($word.ToString()) }
                [void]$word.Clear(); $started = $false; $skip = $false
            }
            if ($isRedirect) {
                while ($i + 1 -lt $n -and '<>&'.Contains([string]$text[$i + 1])) { $i++ }
                $skip = $true
            }
            if ($isSeparator) {
                $skip = $false
                if ($words.Count -gt 0) {
                    $commands.Add($words.ToArray())
                    $words.Clear()
                }
            }
            if ($closes) {
                $group = $groups.Pop()
                $words = $group.Words; $word = $group.Word; $skip = $group.Skip; $quote = $group.Quote
                [void]$word.Append($text.Substring($group.Start, $i - $group.Start + 1))
                $started = $true
            }
            continue
        }
        [void]$word.Append($c)
        $started = $true
    }
    while ($true) {
        if (($started -or $word.Length -gt 0) -and -not $skip) { $words.Add($word.ToString()) }
        if ($words.Count -gt 0) { $commands.Add($words.ToArray()) }
        if ($groups.Count -eq 0) { break }
        $group = $groups.Pop()
        $words = $group.Words; $word = $group.Word; $started = $group.Started; $skip = $group.Skip
    }
    return , $commands
}

# Text handed to a command (heredoc, here-string) is not run, unless a shell takes it; $( ) in a PowerShell
# here-string with double quotes is run.
function Remove-PlainText([string]$text) {
    $heredoc = '(?m)^(?<head>[^\r\n]*?)<<-?\s*[''"]?(?<tag>\w+)[''"]?(?<tail>[^\r\n]*)\r?\n(?s:.*?)\r?\n[ \t]*\k<tag>\b'
    $text = [regex]::Replace($text, $heredoc, {
        param($m)
        # Only the command that takes the text and what follows it on the line count, not an earlier 'bash x.sh &&'.
        $receiver = ($m.Groups['head'].Value -split '&&|\|\||[;&|]')[-1]
        if (($receiver + ' ' + $m.Groups['tail'].Value) -match '(?i)(^|[\s|;&])(bash|sh|zsh|pwsh|powershell)(\.exe)?([\s|;&-]|$)') { return $m.Value }
        return $m.Groups['head'].Value + ' ' + $m.Groups['tail'].Value
    })
    $text = [regex]::Replace($text, '(?s)@''.*?\r?\n''@', ' ')
    return [regex]::Replace($text, '(?s)@".*?\r?\n"@', {
        param($m)
        $run = [regex]::Matches($m.Value, '\$\((?>[^()]+|\((?<d>)|\)(?<-d>))*(?(d)(?!))\)')
        return ' ' + (@($run | ForEach-Object { $_.Value }) -join ' ') + ' '
    })
}

# Our tools that start heavy programs themselves.
$heavyScripts = @{
    'gegenprobe.sh' = 'Gegenprobe (dotnet test)'; 'stryker.ps1' = 'Stryker'; 'crap-report.py' = 'CRAP-Bericht (dotnet test)'
    'qc-runde.ps1' = 'QC-Runde'; 'clip.ps1' = 'ffmpeg (clip.ps1)'; 'mitschnitt.ps1' = 'Mitschnitt (dotnet run)'
    'rendern3.sh' = 'Blender (rendern3.sh)'; 'rendern4.sh' = 'Blender (rendern4.sh)'; 'rendern5.sh' = 'Blender (rendern5.sh)'
    'bildfolge3.sh' = 'ffmpeg (bildfolge3.sh)'; 'figur_pruefen.ps1' = 'Blender (figur_pruefen.ps1)'
    'gegenstaende_bauen.sh' = 'Blender (gegenstaende_bauen.sh)'; 'vorschau.sh' = 'Blender (vorschau.sh)'
}
$wrappers = @('nice', 'timeout', 'time', 'env', 'nohup', 'stdbuf', 'xargs', 'command', 'exec', 'call', 'setsid', 'winpty',
    'then', 'do', 'else', 'elif', 'if', 'while', 'until', '!', '.', 'source')
# Options of a wrapper whose value is the next word.
$wrapperValues = @{ 'env' = @('-u', '-C', '--unset', '--chdir'); 'xargs' = @('-I', '-a', '-d', '-E') }
# Every heavy action names one of these in its text; a command without any of them needs no closer look.
$heavyWords = '(?i)dotnet|msbuild|stryker|botrun|blender|ffmpeg|clone|worktree|' +
    (@($heavyScripts.Keys | ForEach-Object { [regex]::Escape($_) }) -join '|')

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
        if ($program -match '^(bash|sh|zsh|dash)$' -and $w -ceq '-n') { return '' }   # only reads the script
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
        # 'powershell "dotnet build"': without -File, what is no script is a command.
        if ($program -match '^(powershell|pwsh)$' -and $script -notmatch '\.ps1$') {
            return Get-HeavyKind ($rest[$i..($rest.Count - 1)] -join ' ') $true ($depth + 1)
        }
        return ''
    }
    return ''
}

# Start-Process [-FilePath] program [[-ArgumentList] a,b,c]
function Get-StartKind([string[]]$rest, [int]$depth) {
    $program = ''
    $inList = $false
    $arguments = @()
    for ($i = 0; $i -lt $rest.Count; $i++) {
        $w = $rest[$i]
        if ($w -match '^-filepath$' -and $i + 1 -lt $rest.Count) { $program = $rest[$i + 1]; $i++; $inList = $false }
        elseif ($w -match '^-(args|a[rgumentlis]*)$') { $inList = $true }
        elseif ($w -match '^-(workingdirectory|redirectstandard\w+|windowstyle|verb|credential)$') { $i++; $inList = $false }
        elseif ($w -match '^-(wait|nonewwindow|passthru|loaduserprofile|usenewenvironment)$') { $inList = $false }
        elseif (-not $inList -and $w.StartsWith('-')) { continue }
        elseif (-not $inList -and -not $program) { $program = $w }
        else { $arguments += $w }
    }
    if (-not $program) { return '' }
    # 'a','b' and @('a','b') arrive as one word, "a b" as one string: the program gets them one by one.
    $single = @(($arguments -join ' ') -replace '@?\(|\)', ' ' -split '[,\s''"]+' | Where-Object { $_ })
    return Get-SegmentKind (@($program) + $single) $true ($depth + 1)
}

function Get-SegmentKind([string[]]$words, [bool]$isPs, [int]$depth) {
    $i = 0
    $wrapped = ''
    while ($i -lt $words.Count) {
        $w = $words[$i]
        if ($w -match '^[A-Za-z_]\w*=') { $i++; continue }                                  # VAR=value cmd
        if ($w.StartsWith('$') -and $i + 1 -lt $words.Count -and $words[$i + 1] -eq '=') { $i += 2; continue }  # $x = cmd
        if ($wrappers -contains (Get-Leaf $w)) {
            # 'command -v ffmpeg' only asks where the program is.
            if ($w -eq 'command' -and $i + 1 -lt $words.Count -and $words[$i + 1] -cmatch '^-[vV]$') { return '' }
            $wrapped = Get-Leaf $w; $i++; continue
        }
        if ($wrapped -and $wrapperValues[[string]$wrapped] -ccontains $w) { $i += 2; continue }
        if ($wrapped -and ($w.StartsWith('-') -or $w -match '^(\d+(\.\d+)?[smhd]?|INT|TERM|KILL|HUP)$')) { $i++; continue }
        break
    }
    if ($i -ge $words.Count) { return '' }
    $leaf = Get-Leaf ($words[$i] -replace '^\$[\w:]+=', '')
    $program = $leaf -replace '\.(exe|cmd|bat|com)$', ''
    $rest = @()
    if ($i + 1 -lt $words.Count) { $rest = @($words[($i + 1)..($words.Count - 1)]) }
    if ($rest -contains '--help' -or $rest -contains '--version' -or $rest -ccontains '-version' -or $rest -ccontains '-h') { return '' }
    if ($program -match '^\$\{?env:comspec\}?$') { $program = 'cmd' }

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
    if ($program -eq 'find') { return Get-FindKind $rest $isPs $depth }
    return ''
}

# find ... -exec program ...
function Get-FindKind([string[]]$rest, [bool]$isPs, [int]$depth) {
    for ($i = 0; $i + 1 -lt $rest.Count; $i++) {
        if ($rest[$i] -cmatch '^-(exec|execdir|ok|okdir)$') {
            return Get-SegmentKind @($rest[($i + 1)..($rest.Count - 1)]) $isPs ($depth + 1)
        }
    }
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
        $command = [string]$data.tool_input.command
        if ($command -match $heavyWords) { $what = Get-HeavyKind $command ($tool -eq 'PowerShell') }
    }
    if (-not $what) { exit 0 }

    . (Join-Path (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) 'tools\platte.lib.ps1')
    # A trial with -FreiGB or -Laufwerk looks at that one drive only, unless the drive of the project is given too.
    $project = ''
    if (($FreiGB -lt 0 -and -not $PSBoundParameters.ContainsKey('Laufwerk')) -or $ProjektLaufwerk -or $ProjektFreiGB -ge 0) {
        $found = Get-ProjektPlatte $Laufwerk $ProjektLaufwerk $ProjektFreiGB
        if ($found -and $found.Knapp) { $project = "`n" + $found.Text }
    }
    $free = if ($FreiGB -ge 0) { $FreiGB } else { Get-FreierPlatzGB $Laufwerk }
    if ($null -eq $free) {
        Send-Note "Platte ${Laufwerk}: freier Platz nicht messbar (Hook platte-check). '$what' l$([char]0xE4)uft ungepr$([char]0xFC)ft.$project"
        exit 0
    }
    $level = Get-PlatteStufe $free $PlatteWarnungGB $PlatteSperreGB
    if ($level -eq 0) {
        if ($project) { Send-Note ($project.TrimStart() + "`n'$what' l$([char]0xE4)uft.") }
        exit 0
    }

    $name = '-TempPfad'
    if (-not $TempPfad) { $TempPfad = Get-BenutzerTemp; $name = '%LOCALAPPDATA%\Temp' }
    $causes = (Format-Verursacher (Get-Verursacher $TempPfad 3000) 4 $name) -join "`n"
    $ae = [string][char]0xE4; $ue = [string][char]0xFC; $oe = [string][char]0xF6
    $script = 'powershell -NoProfile -ExecutionPolicy Bypass -File tools/'

    if ($level -eq 1) {
        Send-Note (('Platte {0}: wird knapp - {1:N1} GB frei (Warnung unter {2} GB, Sperre unter {3} GB). ' -f
                $Laufwerk, $free, $PlatteWarnungGB, $PlatteSperreGB) +
            "'$what' l${ae}uft. Bitte jetzt aufr${ae}umen, Anleitung: docs/platte-c.md.`n$causes$project")
        exit 0
    }

    $text = @(
        ('Gesperrt (Platte {0}: fast voll): nur {1:N1} GB frei, Sperre unter {2} GB. Angehalten: {3}.' -f
            $Laufwerk, $free, $PlatteSperreGB, $what)
        $causes
        "So wird wieder Platz auf ${Laufwerk}: (alle Ursachen und Befehle: docs/platte-c.md):"
        "  1. Temp\claude ansehen (Scratchpads und Ausgaben der Sitzungen), l${oe}scht nichts:"
        "     ${script}platte-pruefen.ps1 -Sitzungen"
        "     Selbst Angelegtes l${oe}schen, alte Sitzungsordner dem Menschen zum L${oe}schen vorschlagen."
        "  2. Reste von dotnet in Temp: ${script}leere-temp-ordner.ps1   (Vorschau; mit -Loeschen entfernen)"
        "  3. eigene Klone, Baukopien und Einzelbilder in Temp und Scratchpad entfernen"
        "Weiter m${oe}glich: Lesen, git status, Commits, Aufr${ae}um-Werkzeuge. Nichts l${oe}schen, was andere angelegt haben;"
        "reicht das nicht, der Leitung bzw. dem Menschen melden, statt die Sperre zu umgehen."
    ) -join "`n"
    $text += $project
    [Console]::Error.WriteLine($text)
    exit 2
} catch {
    # A broken check must not become a trap: let the call through and say so.
    try { Send-Note "Hook platte-check ist fehlgeschlagen ($($_.Exception.GetType().Name)); der Aufruf l$([char]0xE4)uft ungepr$([char]0xFC)ft." } catch { }
    exit 0
}
