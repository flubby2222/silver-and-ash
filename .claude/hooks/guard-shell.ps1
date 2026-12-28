# PreToolUse hook for Bash and PowerShell.
# 1. Blocks commands whose effect cannot be undone (also in the 'git -C <dir> ...' form,
#    which the prefix-based deny rules in settings.json do not catch).
#    1c. Blocks release tags while problems from a playtest are open (tools/release-sperre.ps1).
# 2. Checks a pull request before it is created (changelog, asset provenance).
#    1d. Blocks faking the approval of design by the human (tools/design-sperre.ps1).
#    1e. Blocks faking the release for removing working copies (tools/loesch-sperre.ps1).
#    1f. Blocks removing or moving working copies of other sessions with git.
#    1g. Lets tools/pruefordner-aufraeumen.ps1 run with -DryRun only.
# 3. Allows 'gh pr merge' only as auto-merge, only with review and tester status, only when the design gate is free
#    (it then sets the commit status 'design'), and never for guardrail pull requests.
# Exit code 2 blocks the command and shows the message to Claude. Input that cannot be read and any error in this
# script block too (#1691).
# Keep this file ASCII-only.

# Without this an error would leave the script running or end it with exit code 0, which means allowed.
trap {
    [Console]::Error.WriteLine("Blocked: guard-shell could not check this call ($($_.Exception.Message -replace '\s+', ' ')).")
    exit 2
}

# Read the raw stream: setting [Console]::InputEncoding would switch the shared console to code page 65001, and from
# then on Windows PowerShell puts a byte order mark in front of what it pipes on. With such a mark ConvertFrom-Json
# fails and the hook would let everything through, so drop it.
$reader = New-Object IO.StreamReader([Console]::OpenStandardInput(), (New-Object System.Text.UTF8Encoding $false), $false)
$data = $reader.ReadToEnd().TrimStart([char]0xFEFF) | ConvertFrom-Json

function Block([string]$message) {
    [Console]::Error.WriteLine($message)
    exit 2
}

if ($data.tool_input -isnot [Management.Automation.PSCustomObject] -or -not $data.tool_input.PSObject.Properties['command']) {
    throw 'the input has no tool_input.command'
}
$command = [string]$data.tool_input.command
if (-not $command) { exit 0 }
if ($data.cwd -and (Test-Path -LiteralPath $data.cwd)) { Set-Location -LiteralPath $data.cwd }

# Text inside heredocs, here-strings and quotes (commit messages, PR bodies) is not a command:
# blank it out first, so a description that mentions a blocked command is not blocked itself.
$bare = $command
$bare = [regex]::Replace($bare, '(?s)<<-?\s*[''"]?(\w+)[''"]?.*?\r?\n\s*\1\b', '')
$bare = [regex]::Replace($bare, '(?s)@''.*?''@|@".*?"@', '')
$bare = $bare -replace '"[^"]*"', '""' -replace "'[^']*'", "''"
$git = '(?i)\bgit\b[^|;&\r\n]*'

# --- 1. Irreversible commands -------------------------------------------------

if ($bare -match ($git + '\bpush\b[^|;&\r\n]*(--force|\s-f\b|\s\+\S)')) {
    Block 'Blocked: force push overwrites history on GitHub and cannot be undone. Push normally; if the branch diverged, merge main into it.'
}
if ($bare -match ($git + '\bpush\b[^|;&\r\n]*[\s:]main(\s|$)')) {
    Block 'Blocked: never push to main directly. Open a pull request.'
}
if ($bare -match ($git + '\breset\b[^|;&\r\n]*--hard')) {
    Block 'Blocked: git reset --hard deletes uncommitted work. Commit or stash first, or restore single files with: git restore <file>.'
}
if ($bare -match ($git + '\bclean\b[^|;&\r\n]*\s-[a-z]*f')) {
    Block 'Blocked: git clean -f deletes untracked files for good. Delete the specific files you mean instead.'
}
if ($bare -match ($git + '\b(checkout\s+--|restore)\s+(--worktree\s+)?\.(\s|$)')) {
    Block 'Blocked: this throws away every uncommitted change in the folder. Restore single files by name instead.'
}
if ($bare -match '(?i)--no-verify\b') {
    Block 'Blocked: --no-verify skips checks. Fix what the check reports.'
}
if ($bare -match ($git + '\bconfig\b[^|;&\r\n]*user\.email')) {
    Block 'Blocked: the commit e-mail stays the noreply address. A different address in a public commit cannot be taken back.'
}
if ($bare -match '(?i)\bgh\s+(repo\s+delete|release\s+delete)\b') {
    Block 'Blocked: deleting the repository or a release is the human''s decision.'
}
if ($bare -match '(?i)\bgh\s+api\b[^|;&\r\n]*(-X|--method)[\s=]*DELETE') {
    Block 'Blocked: DELETE calls against the GitHub API are the human''s decision.'
}
if ($bare -match '(?i)\bgh\s+api\b[^|;&\r\n]*rulesets[^|;&\r\n]*(-X|--method)[\s=]*(PUT|PATCH|POST)' -or
    $bare -match '(?i)\bgh\s+api\b[^|;&\r\n]*(-X|--method)[\s=]*(PUT|PATCH|POST)[^|;&\r\n]*rulesets') {
    Block 'Blocked: the branch protection of main is changed by the human only.'
}

# --- 1b. Wait loops need a time limit ------------------------------------------
# A loop that sleeps until some text appears in a file runs forever when that text never comes
# (German test output says 'Fehler!', not 'Failed'; a Blender run may end without 'Blender quit').
# Such loops ran for hours and days unnoticed. So every sleeping until/while loop needs an upper
# bound: a 'timeout <seconds>' wrapper, $SECONDS, a counter compared with -lt/-le/-gt/-ge,
# or in PowerShell a deadline via Get-Date or a Stopwatch. for-loops over a fixed range are fine.

# Checked on the command with quotes kept (only heredocs, here-strings and -m messages removed),
# because loops are often wrapped: bash -c "until ...; do sleep 10; done".
$loop = [regex]::Replace($command, '(?s)<<-?\s*[''"]?(\w+)[''"]?.*?\r?\n\s*\1\b', '')
$loop = [regex]::Replace($loop, '(?s)@''.*?''@|@".*?"@', '')
$loop = [regex]::Replace($loop, '(?i)\s(-m|--message|--body|--title)[\s=]+("[^"]*"|''[^'']*'')', ' ')
$sleeps = $loop -match '(?i)\bsleep\b|\bStart-Sleep\b'
$openLoop = $loop -match '(?i)(^|[;&|\s{("''])(until|while)\b' -or $loop -match '(?i)\bdo\s*\{[^}]*\}\s*(until|while)\b'
if ($sleeps -and $openLoop) {
    $bounded = $loop -match '(?i)\btimeout\s+(-\S+\s+)*\d' -or
               $loop -match '\$SECONDS\b' -or
               $loop -match '(?i)\s-(lt|le|gt|ge)\s' -or
               $loop -match '(?i)\bGet-Date\b|\bStopwatch\b|\$deadline\b'
    if (-not $bounded) {
        Block ('Blocked: this wait loop has no time limit. If the text or file it waits for never comes, it runs for hours. ' +
               'Give it an upper bound, e.g.  timeout 3600 bash -c ''until grep -q ...; do sleep 10; done''  or count rounds: ' +
               'n=0; until ... || [ $n -ge 360 ]; do sleep 10; n=$((n+1)); done.  ' +
               'Better still: wait for the exit code of the process, not for a word in its output (dotnet test prints German words like "Fehler!").')
    }
}

# --- 1c. Release gate ----------------------------------------------------------
# No release while problems from a playtest are open (order of the human, 2026-12-24). The hard gate is the first job
# of .github/workflows/release.yml; this stops a session before the tag exists at all, because tags are never moved.
# The exception label is set by the human only, so a session can neither set it nor take an issue out of the count.

# Looked at word by word instead of with one pattern over the whole text: a word in quotes stays one word, so a comment,
# a heredoc or a grep that only mentions a command is not that command, while "v1.2.3" in quotes still is a tag name.

# Splits a command line into simple commands, each a list of words without their quotes. Heredocs, here-strings,
# comments and redirections are dropped. What stands in (), {} or backticks is split into commands of its own; the
# command around it goes on, and there the whole group is one word ('gh issue edit $(...) --add-label x').
# $escape is the escape character of the shell as a regex.
function Split-Commands([string]$text, [string]$escape) {
    $text = [regex]::Replace($text, '(?s)(?<!<)<<(?!<)-?[ \t]*[''"]?(\w+)[''"]?([^\r\n]*)\r?\n(.*?\r?\n)?[ \t]*\1\b', '$2')
    $text = [regex]::Replace($text, '(?s)@''[ \t]*\r?\n.*?\r?\n''@|@"[ \t]*\r?\n.*?\r?\n"@', "''")
    $text = [regex]::Replace($text, $escape + '\r?\n', ' ')
    $tick = if ($escape -eq '`') { '' } else { '|(?<tick>`)' }
    $part = '"[^"E]*(?:E.[^"E]*)*"|''[^'']*''|E.|\$\{[^}\r\n]*\}|\$|[^\s;|&(){}<>"''E`$]+'.Replace('E', $escape)
    $token = '(?<comment>(?<![^\s;|&()])#[^\r\n]*)|(?<redirect>&>>?|\d*>>?&?|<+)|(?<word>(?:' + $part + ')+)|' +
             '(?<end>\r?\n|[;|&])|(?<open>[({])|(?<close>[)}])' + $tick + '|(?<other>[^ \t])'

    $commands = New-Object System.Collections.ArrayList
    $words = New-Object System.Collections.ArrayList
    $groups = New-Object System.Collections.Stack
    $isTarget = $false
    $wordEnd = -1    # where the last word of this command ended: what starts there belongs to it
    $targetEnd = -1  # the same for the target of a redirection, which is dropped
    foreach ($m in [regex]::Matches($text, $token)) {
        if ($m.Groups['comment'].Success -or $m.Groups['other'].Success) { continue }
        if ($m.Groups['redirect'].Success) { $isTarget = $true; continue }
        $end = $m.Index + $m.Length

        if ($m.Groups['word'].Success) {
            if ($isTarget -or $m.Index -eq $targetEnd) { $isTarget = $false; $targetEnd = $end; continue }
            $word = ''
            foreach ($p in [regex]::Matches($m.Value, $part)) {
                $v = $p.Value
                if ($v.Length -gt 1 -and ($v[0] -eq '"' -or $v[0] -eq "'")) { $v = $v.Substring(1, $v.Length - 2) }
                elseif ($v -match ('^' + $escape + '[\s"''$`\\;|&(){}<>#]$')) { $v = $v.Substring(1) }
                $word += $v
            }
            if ($m.Index -eq $wordEnd) { $words[$words.Count - 1] += $word } else { [void]$words.Add($word) }
            $wordEnd = $end
            continue
        }

        $closes = $groups.Count -gt 0 -and $groups.Peek().Closer -eq $m.Value
        if (-not $closes -and ($m.Groups['open'].Success -or $m.Groups['tick'].Success)) {
            $closer = switch ($m.Value) { '(' { ')' } '{' { '}' } default { '`' } }
            $groups.Push(@{ Closer = $closer; Words = $words; Start = $m.Index; Glued = ($m.Index -eq $wordEnd)
                            Target = ($isTarget -or $m.Index -eq $targetEnd) })
            $words = New-Object System.Collections.ArrayList
            $isTarget = $false; $wordEnd = -1; $targetEnd = -1
            continue
        }

        # The end of a simple command: a separator, the end of a group, or a bracket without partner ('case x in a)').
        if ($words.Count -gt 0) { [void]$commands.Add([string[]]$words.ToArray()); $words.Clear() }
        $isTarget = $false; $wordEnd = -1; $targetEnd = -1
        if ($closes) {
            $group = $groups.Pop()
            $words = $group.Words
            if ($group.Target) { $targetEnd = $end }
            else {
                $whole = $text.Substring($group.Start, $end - $group.Start)
                if ($group.Glued) { $words[$words.Count - 1] += $whole } else { [void]$words.Add($whole) }
                $wordEnd = $end
            }
        }
    }
    while ($true) {
        if ($words.Count -gt 0) { [void]$commands.Add([string[]]$words.ToArray()) }
        if ($groups.Count -eq 0) { break }
        $words = $groups.Pop().Words
    }
    return , $commands
}

# True if 'git <words>' creates a tag or pushes one. A variable as tag name counts; 'git push origin $v' does not,
# because it cannot be told apart from a branch push (the release workflow still stops such a release).
function Test-GitRelease([string[]]$words) {
    $i = 0
    while ($i -lt $words.Count -and $words[$i].StartsWith('-')) {
        if ($words[$i] -cmatch '^(-C|-c|--git-dir|--work-tree|--namespace|--config-env)$') { $i++ }
        $i++
    }
    if ($i -ge $words.Count) { return $false }
    $rest = @($words | Select-Object -Skip ($i + 1))

    if ($words[$i] -eq 'push') {
        foreach ($w in $rest) {
            if ($w -eq '--tags' -or $w -eq '--follow-tags') { return $true }
            if ($w.StartsWith('-')) { continue }
            $target = ($w -split ':')[-1].TrimStart('+')
            if ($target -match '^((refs/)?tags/)?v(\d+\.\d|\$)' -or $target -match '^refs/tags/\$') { return $true }
        }
        return $false
    }
    if ($words[$i] -ne 'tag') { return $false }
    $names = 0
    for ($j = 0; $j -lt $rest.Count; $j++) {
        $w = $rest[$j]
        # Listing, deleting and verifying create nothing.
        if ($w -cmatch '^(-[afsei]*[ldvn]|--(list|delete|verify|sort|contains|no-contains|merged|no-merged|points-at|format|column)(=|$))') { return $false }
        # These take the next word as their value.
        if ($w -cmatch '^(-[afsei]*[mFu]|--(message|file|local-user|cleanup|trailer))$') { $j++; continue }
        if (-not $w.StartsWith('-')) { $names++ }
    }
    return $names -gt 0
}

# What 'gh <words>' does to the gates: 'release', 'exception' (sets the exception label), 'label' (takes the playtest
# label away), 'merge' with the repository, the pull request and 'auto' behind it (tab-separated), or nothing.
function Get-GhEffect([string[]]$words) {
    $repo = ''
    $a = @(for ($i = 0; $i -lt $words.Count; $i++) {
        if ($words[$i] -cmatch '^(-R|--repo)$') { $i++; $repo = [string]$words[$i]; continue }
        if ($words[$i] -cmatch '^(-R|--repo=)(.+)$') { $repo = $Matches[2].TrimStart('=') } else { $words[$i] }
    })
    if ($a.Count -lt 2) { return }
    if ($a[0] -eq 'pr' -and $a[1] -eq 'merge') { return Get-MergeEffect $repo $a }
    if ($a[0] -eq 'release' -and $a[1] -eq 'create') { return 'release' }
    if ($a[0] -eq 'api' -and $a -match 'labels' -and $a -match 'release-ausnahme') { return 'exception' }
    if ($a[0] -eq 'label' -and $a[1] -match '^(delete|edit)$' -and $a -match '^(spieltest|release-ausnahme)$') { return 'label' }
    if ($a[0] -ne 'issue' -or $a[1] -notmatch '^(edit|create|new)$') { return }
    for ($i = 2; $i -lt $a.Count; $i++) {
        if ($a[$i] -cnotmatch '^(--add-label|--remove-label|--label|-l)(=|$)') { continue }
        $option = $Matches[1]
        $value = if ($a[$i].Contains('=')) { $a[$i].Substring($a[$i].IndexOf('=') + 1) } else { [string]$a[$i + 1] }
        if ($option -ceq '--remove-label') { if ($value -match 'spieltest') { return 'label' } }
        elseif ($value -match 'release-ausnahme') { return 'exception' }
    }
}

function Get-MergeEffect([string]$repo, [string[]]$a) {
    $target = ''; $auto = ''
    for ($i = 2; $i -lt $a.Count; $i++) {
        if ($a[$i] -ceq '--auto') { $auto = 'auto' }
        # These take the next word as their value.
        elseif ($a[$i] -cmatch '^(-[dmrs]*[bFtA]|--(body|body-file|subject|author-email|match-head-commit))$') { $i++ }
        elseif (-not $a[$i].StartsWith('-') -and -not $target) { $target = $a[$i] }
    }
    return ('merge', $repo, $target, $auto) -join "`t"
}

# The words behind position $i (no pipeline: a command can have thousands of words).
function Get-Rest([string[]]$words, [int]$i) {
    $rest = New-Object string[] ($words.Count - $i - 1)
    [Array]::Copy($words, $i + 1, $rest, 0, $rest.Length)
    return , $rest
}

# All effects of a command line, including what is handed to another shell ('bash -c "..."', 'eval ...').
# The first git, gh or shell of a simple command decides; what follows are its arguments.
function Get-GateEffects([string]$text, [string]$escape, [int]$depth = 0) {
    $program = New-Object regex '(^|[\\/])(git|gh|bash|sh|cmd|powershell|pwsh)(\.exe)?$|^(eval)$', 'IgnoreCase'
    foreach ($words in (Split-Commands $text $escape)) {
        for ($i = 0; $i -lt $words.Count; $i++) {
            $m = $program.Match($words[$i])
            if (-not $m.Success) { continue }
            $rest = Get-Rest $words $i
            $name = if ($m.Groups[4].Success) { 'eval' } else { $m.Groups[2].Value }
            if ($name -eq 'git') { if (Test-GitRelease $rest) { 'release' } }
            elseif ($name -eq 'gh') { Get-GhEffect $rest }
            elseif ($depth -ge 3) { }
            elseif ($name -eq 'eval') { Get-GateEffects ($rest -join ' ') $escape ($depth + 1) }
            else {
                $inner = if ($name -match '^(powershell|pwsh)$') { '`' } else { '\\' }
                for ($j = 0; $j -lt $rest.Count - 1; $j++) {
                    if ($rest[$j] -match '^(-[a-z]*c|-command|//?c)$') {
                        Get-GateEffects ((Get-Rest $rest $j) -join ' ') $inner ($depth + 1)
                        break
                    }
                }
            }
            break
        }
    }
}

$effects = @()
if ($command -match '(?i)\b(git|gh)\b') {
    $escape = if ($data.tool_name -eq 'PowerShell') { '`' } else { '\\' }
    $effects = @(Get-GateEffects $command $escape)
}
if ($effects -contains 'exception') {
    Block 'Blocked: the label release-ausnahme lets an open playtest problem through the release gate. Only the human sets it.'
}
if ($effects -contains 'label') {
    Block 'Blocked: the label spieltest feeds the release gate. Only the human takes it off an issue or changes the label.'
}

$tagsRelease = $effects -contains 'release'
if ($tagsRelease) {
    $gate = Join-Path (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) 'tools/release-sperre.ps1'
    $answer = & powershell -NoProfile -ExecutionPolicy Bypass -File $gate
    # Exit code 0 alone is not enough, see the design gate below.
    if ($LASTEXITCODE -ne 0 -or @($answer | Where-Object { $_ -cmatch '^Release-Sperre: frei\.' }).Count -eq 0) {
        Block ("Blocked: release gate.`n" + ($answer -join "`n"))
    }
}

# --- 1d. The approval of design belongs to the human ----------------------------
# Alles was design betrifft, landet zunaechst bei mir (order of the human, 2026-12-25). His message 'Abnahme <nr>' is
# recorded by the hook design-abnahme.ps1, and only tools/design-sperre.ps1 sets the commit status 'design'. This stops
# the ways around it that go through a command line. A faked record would not pass either: the gate looks up in the
# transcript who sent the message.
# Texts for people (commit messages, descriptions, notes in files) may mention all of this; commands may not.

$isPowerShell = $data.tool_name -eq 'PowerShell'
$shellEscape = if ($isPowerShell) { '`' } else { '\\' }
# Programs that only show text, and those that only carry a text on to a file or to GitHub. What gets a text and is on
# neither list (python, bash, claude, xargs, ...) may run it.
$readers = '^(cat|type|head|tail|less|grep|findstr|rg|wc|ls|dir|stat|diff|echo|git|Get-Content|Get-Item|Get-ChildItem|Select-String|Test-Path|Measure-Object|gc|gci|sls)$'
$carriers = '^(gh|tee|printf|cd|pwd|mkdir|rm|cp|mv|test|\[|true|sleep|sort|uniq|tr|cut|export|Set-Content|Add-Content|Out-File|Out-Null|Write-Output|Write-Host|New-Item|Remove-Item|Copy-Item|Move-Item|Set-Location|Join-Path|\[(System\.)?IO\.File\]::(Write|Append)All(Text|Lines))$'

# What a shell runs inside double quotes and unquoted heredocs: $(...) and, in Bash, `...`.
function Get-Substitutions([string]$text) {
    for ($i = $text.IndexOf('$('); $i -ge 0; $i = $text.IndexOf('$(', $i + 2)) { $text.Substring($i + 2) }
    if (-not $isPowerShell) { foreach ($m in [regex]::Matches($text, '(?<!\\)`((?:[^`\\]|\\.)*)`')) { $m.Groups[1].Value } }
}

# The simple commands of a text, also those inside double quotes, each as Program, Words and Line. Program is ''
# for an assignment or a lone value. The keyword of a loop or condition and assignments in front do not count.
function Get-Programs([string]$text, [int]$depth = 0) {
    foreach ($words in (Split-Commands $text $shellEscape)) {
        $i = 0
        while ($i -lt $words.Count) {
            if ($words[$i] -match '^(do|then|else|elif|if|while|until|for|in|done|fi|!|time)$') { $i++; if ($words[$i - 1] -eq 'for') { $i = $words.Count } }
            elseif ($isPowerShell -and $words[$i] -match '^\$[\w:.]+$') { $i++; if ($i -lt $words.Count -and $words[$i] -match '^\+?=$') { $i++ } }
            elseif ($words[$i] -match '^\$?\w+\+?=') { $i++ }
            else { break }
        }
        $program = if ($i -lt $words.Count) { $words[$i] } else { '' }
        # 'sed -n 5,20p file' only prints; every other sed can write.
        if ($program -eq 'sed' -and $i + 2 -lt $words.Count -and $words[$i + 1] -ceq '-n' -and $words[$i + 2] -match '^[\d,$]+p$' -and
            -not ($words -match '^(-[a-z]*[ies]|--(in-place|expression|file))')) { $program = 'cat' }
        [pscustomobject]@{ Program = $program; Words = $words; Line = $words -join ' ' }
    }
    if ($depth -ge 4) { return }
    foreach ($m in [regex]::Matches($text, '(?s)''[^'']*''|"(?:[^"E]|E.)*"'.Replace('E', $shellEscape))) {
        if ($m.Value[0] -eq '"') { foreach ($inner in @(Get-Substitutions $m.Value.Trim('"'))) { Get-Programs $inner ($depth + 1) } }
    }
}

# The command line without the texts that are only passed on: heredocs and here-strings that end up in a file, a
# variable or a message. A text stays if a program that may run it touches it, directly or through that file or variable
# ('cat > a.sh <<EOF ...; bash a.sh'). Kept texts are marked with '<<'.
function Get-LiveText([string]$text) {
    $bodies = New-Object System.Collections.ArrayList
    $runs = New-Object System.Collections.ArrayList
    $keep = {
        param($m)
        [void]$bodies.Add($m.Groups['body'].Value)
        if (-not $m.Groups['quote'].Success) { foreach ($inner in @(Get-Substitutions $m.Groups['body'].Value)) { [void]$runs.Add($inner) } }
        return " TEXT$($bodies.Count - 1)TEXT " + $m.Groups['rest'].Value
    }
    if ($isPowerShell) { $text = [regex]::Replace($text, '(?s)@(?:(?<quote>'')|")[ \t]*\r?\n(?<body>.*?)\r?\n(?(quote)''|")@', $keep) }
    else { $text = [regex]::Replace($text, '(?s)(?<!<)<<(?!<)-?[ \t]*(?<quote>[''"\\])?(?<end>\w+)[''"]?(?<rest>[^\r\n]*)\r?\n(?<body>(?:.*?\r?\n)??)[ \t]*\k<end>(?=[\s)"`;]|$)', $keep) }
    if ($bodies.Count -eq 0) { return $text }

    # The parts of the command line, pipelines in one piece, quotes respected; an open quote or bracket keeps it together.
    $flat = [regex]::Replace($text, $shellEscape + '\r?\n', ' ')
    $piece = '(?s)(?:"(?:[^"E]|E.)*"|''[^'']*''|E.|\$?\((?>[^()]|(?<o>\()|(?<-o>\)))*(?(o)(?!))\)|(?!&&|\|\|)[^;\r\nA])+'
    $piece = $piece.Replace('E', $shellEscape).Replace('A', $(if ($isPowerShell) { '' } else { '&' }))
    $parts = @(foreach ($m in [regex]::Matches($flat, $piece)) {
        $names = @([regex]::Matches($m.Value, '[^\s"''=<>|();,&]+') | ForEach-Object { ($_.Value -split '[\\/]')[-1].TrimStart('$', '{', '@').TrimEnd('}') } |
            Where-Object { $_ -and $_ -notmatch '^-' })
        # In PowerShell '& x' and '. x' run x.
        $calls = $isPowerShell -and ($m.Value -replace '"[^"]*"|''[^'']*''', '""') -match '(^|[\s|(])[&.][ \t]*[\w$"(]'
        $passive = -not $calls -and
            @(Get-Programs $m.Value | Where-Object { $_.Program -and $_.Program -notmatch $readers -and $_.Program -notmatch $carriers -and $_.Program -notmatch '^TEXT\d+TEXT$' }).Count -eq 0
        [pscustomobject]@{ Names = $names; Passive = $passive }
    })
    for ($n = 0; $n -lt $bodies.Count; $n++) {
        $known = New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
        [void]$known.Add("TEXT${n}TEXT")
        $live = $false; $left = @($parts)
        do {
            $touched = @($left | Where-Object { @($_.Names | Where-Object { $known.Contains($_) }).Count -gt 0 })
            $left = @($left | Where-Object { $touched -notcontains $_ })
            foreach ($part in $touched) {
                if (-not $part.Passive) { $live = $true }
                foreach ($name in $part.Names) { if ($name -notmatch $readers -and $name -notmatch $carriers) { [void]$known.Add($name) } }
            }
        } while ($touched.Count -gt 0 -and -not $live)
        # 'bash *.sh' can mean the file as well.
        if (-not $live) { $live = @($left | Where-Object { -not $_.Passive -and $_.Names -match '[*?]' }).Count -gt 0 }
        $text = $text.Replace("TEXT${n}TEXT", $(if ($live) { "<<`n" + $bodies[$n] + "`n" } else { '' }))
    }
    return $text + (@($runs | ForEach-Object { "`n$_" }) -join '')
}

# A command line as the guards of the human's messages look at it: texts that are only passed on are gone.
function Get-GuardText([string]$text) {
    $live = Get-LiveText $text
    $live = [regex]::Replace($live, '(?i)\s(-m|-b|-t|--message|--body|--title|--subject|--notes)[\s=]*("(?:[^"$`\\]|\\.)*"|''[^'']*'')', ' ')
    return [regex]::Replace($live, '(?i)\s(description|body|title)=("(?:[^"$`\\]|\\.)*"|''[^'']*'')', ' ')
}

# True if the program claude gets to run something. The program, not the word: every description ends with 'Generated
# with [Claude Code]'.
function Test-ClaudeRuns([string]$live, $programs) {
    $claude = '(?<![\w./\\-])claude(\.exe|\.cmd)?(?=[\s"'']|$)'
    return ($live.Contains('<<') -and $live -cmatch $claude) -or
        @($programs | Where-Object { $_.Program -match '(^|[\\/])claude(\.exe|\.cmd)?$' -or
            ($_.Program -notmatch $readers -and $_.Program -notmatch $carriers -and $_.Line -cmatch $claude) }).Count -gt 0
}

# True if a record of the human's messages, or the hook that writes it, is written or run ($record: their names as a
# pattern). Reading, git and gh are fine. Programs that write files must not have it as a path (a word without spaces);
# others not at all.
function Test-RecordTouched([string]$live, $programs, [string]$record) {
    return $live -match $record -and ($live.Contains('<<') -or $live -match ('>\s*["'']?[^\s;|&"'']*(' + $record + ')') -or
        @($programs | Where-Object { $_.Line -match $record -and $(
            if ($_.Program -match $readers -or $_.Program -eq 'gh') { $_.Line -match '(?i)\s--output' }
            elseif ($_.Program -match $carriers) { @($_.Words | Where-Object { $_ -match $record -and $_ -notmatch '\s' }).Count -gt 0 }
            else { $true }) }).Count -gt 0)
}

if ($command -match '(?i)statuses|merge|enqueuePullRequest|abnahme') {
    $live = Get-GuardText $command
    $programs = @(Get-Programs $live)
    $keptText = $live.Contains('<<')
    # Whatever could talk to GitHub or start something; 'gh issue comment' and the like only carry a text.
    $acting = $keptText -or @($programs | Where-Object { $_.Program -and $_.Program -notmatch $readers -and
        ($_.Program -notmatch $carriers -or ($_.Program -eq 'gh' -and $_.Words -contains 'api')) }).Count -gt 0

    if ($acting -and $live -match 'statuses' -and
        ($live -match '(?i)context[\\"'']*\s*[=:]\s*[\\"'']*design\b' -or
         ($live -match '(?i)context[\\"'']*\s*[=:]\s*[\\"'']*[$%{(`]' -and $live -match '(?i)\bdesign\b') -or
         $live -match '(?i)\s--input\b')) {
        Block "Blocked: the commit status 'design' is set by tools/design-sperre.ps1 -Number <nr> -StatusSetzen only, after the human approved the design ('Abnahme <nr>' in the chat). Name every other status literally: -f context=review."
    }
    if ($acting -and ($live -match '(?i)\bpulls/[^\s/]+/merge\b' -or $live -match '(?i)\b(mergePullRequest|enablePullRequestAutoMerge|enqueuePullRequest)\b')) {
        Block 'Blocked: a pull request is merged only with: gh pr merge <nr> --auto --merge. Other ways skip the checks.'
    }
    if ($live -match '(?i)\babnahme\s+#?\d' -and (Test-ClaudeRuns $live $programs)) {
        Block "Blocked: 'Abnahme <nr>' is the approval of design by the human. No session sends it."
    }
    # By their file names; 'Design-Abnahme' is an ordinary word.
    if (Test-RecordTouched $live $programs 'design-abnahme(\.ps1|n\.jsonl|n?[*?\[])|(?-i:design-abnahmen)') {
        Block "Blocked: the approval of design is written by the hook design-abnahme only, when the human sends 'Abnahme <nr>'. Nobody writes the record or calls the hook by hand. To try the hook: tools/design-sperre.tests.ps1."
    }
}

# The guard in front of removing working copies must stay on (#1703): no command writes the switch that ends all hooks.
if ($command -match '(?i)disableAllHooks') {
    $live = Get-GuardText $command
    if (Test-RecordTouched $live @(Get-Programs $live) 'settings(\.local)?\.json') {
        Block "Blocked: 'disableAllHooks' switches off every hook, also the guard in front of removing working copies. No session writes it."
    }
}

# --- 1e. The release for removing working copies belongs to the human -------------
# The same for 'Entfernen <nr>' (issue #1703): the hook loesch-freigabe.ps1 records it and tools/loesch-sperre.ps1 uses it
# up, only when tools/arbeitskopien.py asks. A faked record would not pass either (the transcript decides); removing the
# record would let a used release count again.
if ($command -match '(?i)loesch|entfernen|-Release') {
    $live = Get-GuardText $command
    $programs = @(Get-Programs $live)
    if ($live -match '(?i)(?<![\w-])entfernen\s+#?\d{8}' -and (Test-ClaudeRuns $live $programs)) {
        Block "Blocked: 'Entfernen <Nummer>' is the release of the human for removing working copies. No session sends it."
    }
    $record = 'loesch-freigabe(\.ps1|n\.jsonl|n?[*?\[])|(?-i:loesch-freigaben)|loesch-sperre(\.lib)?(\.ps1|[*?\[])|(?<![\w-])(Add|Use)-Release(?![\w-])'
    if (Test-RecordTouched $live $programs $record) {
        Block "Blocked: the release for removing working copies is written by the hook loesch-freigabe only, when the human sends 'Entfernen <Nummer>', and used by tools/arbeitskopien.py only. Nobody writes or deletes the record or calls hook or gate by hand. To try them: tools/loesch-sperre.tests.ps1."
    }
}

# --- 1f. Working copies of others stay --------------------------------------------
# 'git worktree remove' and 'move' take the own copy of a session only, named literally and without --force;
# 'git worktree prune' only as a dry run (issue #1703, order of the human 2026-12-27). A moved copy would be gone for
# its session, and could be removed from its new place. What runs inside a script or a git alias is not seen here.

# A word of the command line as a full path, or '' if only the shell knows where it leads.
function Resolve-ShellPath([string]$path, [string]$base) {
    if (-not $path -or $path -match '[$%*?{}`]|^[(~]') { return '' }
    $path = $path -replace '/', '\'
    # Git Bash: /d/Game is D:\Game.
    if (-not $isPowerShell -and $path -match '^\\([a-zA-Z])(\\|$)') { $path = $Matches[1] + ':\' + $path.Substring(2).TrimStart('\') }
    if ($path -match '^\\(?!\\)' -or $path -match '^[a-zA-Z]:(?!\\)') { return '' }
    $absolute = $path -match '^([a-zA-Z]:\\|\\\\)'
    if (-not $absolute -and -not $base) { return '' }
    try {
        if (-not $absolute) { $path = [IO.Path]::Combine($base, $path) }
        return [IO.Path]::GetFullPath($path).TrimEnd('\')
    } catch { return '' }
}

# Every 'git worktree remove|move|prune' of a command line, also inside another shell, with the folder it runs in.
function Get-WorktreeCalls([string]$text, [string]$escape, [string]$dir, [int]$depth = 0) {
    $program = New-Object regex '(^|[\\/])(git|bash|sh|cmd|powershell|pwsh)(\.exe)?$|^(eval)$', 'IgnoreCase'
    foreach ($words in (Split-Commands $text $escape)) {
        $first = 0
        while ($first -lt $words.Count - 1 -and $words[$first] -match '^(do|then|else|elif|if|while|until|!|time|\$?\w+=.*)$') { $first++ }
        if ($words[$first] -match '^(cd|chdir|pushd|popd|sl|Set-Location|Push-Location|Pop-Location)$') {
            $targets = @($words | Select-Object -Skip ($first + 1) | Where-Object { -not $_.StartsWith('-') })
            $dir = if ($words[$first] -match '^pop' -or $targets.Count -eq 0) { '' } else { Resolve-ShellPath $targets[-1] $dir }
            continue
        }
        for ($i = 0; $i -lt $words.Count; $i++) {
            $m = $program.Match($words[$i])
            if (-not $m.Success) { continue }
            $rest = Get-Rest $words $i
            $name = if ($m.Groups[4].Success) { 'eval' } else { $m.Groups[2].Value }
            if ($name -eq 'git') {
                $j = 0; $base = $dir
                while ($j -lt $rest.Count -and $rest[$j].StartsWith('-')) {
                    if ($rest[$j] -ceq '-C') { $j++; $base = Resolve-ShellPath ([string]$rest[$j]) $base }
                    elseif ($rest[$j] -cmatch '^(-c|--git-dir|--work-tree|--namespace|--config-env)$') { $j++ }
                    $j++
                }
                if ($j + 1 -lt $rest.Count -and $rest[$j] -eq 'worktree' -and $rest[$j + 1] -match '^(remove|move|prune)$') {
                    $options = @(); $paths = @(); $literal = $false; $value = $false
                    foreach ($word in @($rest | Select-Object -Skip ($j + 2))) {
                        # 'prune --expire -n': the word behind --expire is its value, not an option.
                        if ($value) { $value = $false }
                        elseif (-not $literal -and $word -match '^--ex(p(i(r(e)?)?)?)?$') { $value = $true }
                        elseif (-not $literal -and $word -eq '--') { $literal = $true }
                        elseif (-not $literal -and $word.StartsWith('-')) { $options += $word }
                        else { $paths += $word }
                    }
                    [pscustomobject]@{ Verb = $rest[$j + 1].ToLowerInvariant(); Options = $options; Paths = $paths; Dir = $base }
                }
            }
            elseif ($depth -ge 3) { }
            elseif ($name -eq 'eval') { Get-WorktreeCalls ($rest -join ' ') $escape $dir ($depth + 1) }
            else {
                $inner = if ($name -match '^(powershell|pwsh)$') { '`' } else { '\\' }
                for ($k = 0; $k -lt $rest.Count - 1; $k++) {
                    if ($rest[$k] -match '^(-[a-z]*c|-command|//?c)$') {
                        Get-WorktreeCalls ((Get-Rest $rest $k) -join ' ') $inner $dir ($depth + 1)
                        break
                    }
                }
            }
            break
        }
    }
}

# True if a link or junction leads to this folder: git follows it, so its name says nothing.
function Test-Linked([string]$path) {
    for ($p = $path; $p; $p = Split-Path -Parent $p) {
        $item = Get-Item -LiteralPath $p -Force -ErrorAction SilentlyContinue
        if ($item -and ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) { return $true }
    }
    return $false
}

# The copies a session may remove itself: the one made for it (a subagent: agent-<id>; else the working copy it was
# started in), what it made under the tmp/ of that folder or of its project folder, and in its scratchpad.
function Test-OwnCopy([string]$path) {
    if (Test-Linked $path) { return $false }
    $at = [StringComparison]::OrdinalIgnoreCase
    $agent = [string]$data.agent_id
    if ($agent -match '^[\w-]{6,}$' -and $path -match ('\\\.claude\\worktrees\\agent-' + $agent + '(\\tmp\\.+)?$')) { return $true }
    $project = [string]$env:CLAUDE_PROJECT_DIR
    if ($project) {
        $project = [IO.Path]::GetFullPath($project).TrimEnd('\')
        if ($path.StartsWith("$project\tmp\", $at)) { return $true }
        # A folder whose .git is a file is a linked working copy, not the main folder.
        if (-not $agent -and -not $data.agent_type -and $path.Equals($project, $at) -and
            (Test-Path -LiteralPath (Join-Path $project '.git') -PathType Leaf)) { return $true }
    }
    $session = [string]$data.session_id
    return $session -match '^[\w-]{8,}$' -and $path.IndexOf("\$session\scratchpad\", $at) -ge 0
}

if ($command -match '(?i)worktree') {
    $start = [string]$data.cwd
    foreach ($call in @(Get-WorktreeCalls (Get-LiveText $command) $shellEscape $start)) {
        if ($call.Verb -eq 'prune') {
            # git goes by the last word, so a dry run taken back ('-n --no-dry-run') removes. Any such word blocks.
            if (-not ($call.Options -match '^(-[a-z]*n[a-z]*|--dry(-(r(un?)?)?)?)$') -or ($call.Options -match '^--no-d')) {
                Block "Blocked: 'git worktree prune' forgets working copies of other sessions, too. Only the dry run is allowed: git worktree prune --dry-run."
            }
            continue
        }
        $verb = $call.Verb
        $help = "To $verb your own copy: name it literally (no variable, no wildcard) and leave out --force; delete your own leftover files in it first. Other copies belong to other sessions: list them with 'python tools/arbeitskopien.py'; removing them needs the human's release 'Entfernen <Nummer>'."
        if ($call.Options -match '^(-f+|--f(o(r(c(e)?)?)?)?)$') { Block "Blocked: 'git worktree $verb --force' overrides what protects the copy. $help" }
        # The first path names the copy; 'move' has the new place behind it.
        $count = if ($verb -eq 'move') { 2 } else { 1 }
        $resolved = if ($call.Paths.Count -eq $count) { Resolve-ShellPath $call.Paths[0] $call.Dir } else { '' }
        if (-not $resolved) { Block "Blocked: it cannot be told which working copy 'git worktree $verb' would take here. $help" }

        # git also takes the end of a path as the name of a copy, if only one ends that way. So ask it for its copies,
        # from the folder of the call and from here ('cd' may fail), and judge every one the call could mean.
        $copies = @(foreach ($folder in @($call.Dir, $start, $env:CLAUDE_PROJECT_DIR) | Where-Object { $_ -and (Test-Path -LiteralPath $_) }) {
            git -C $folder worktree list --porcelain 2>$null | Where-Object { $_ -like 'worktree *' } |
                ForEach-Object { [IO.Path]::GetFullPath($_.Substring(9)).TrimEnd('\') }
        }) | Sort-Object -Unique
        $name = ($call.Paths[0] -replace '\\', '/').TrimEnd('/')
        $named = @($copies | Where-Object { ($_ -replace '\\', '/').EndsWith("/$name", [StringComparison]::OrdinalIgnoreCase) })
        $meant = @()
        if ($named.Count -eq 1) { $meant += $named[0] }
        foreach ($path in @($resolved, (Resolve-ShellPath $call.Paths[0] $start))) { if ($path -and $copies -contains $path) { $meant += $path } }
        if ($meant.Count -eq 0) { $meant = @($resolved) }
        foreach ($path in $meant) {
            if (-not (Test-OwnCopy $path)) { Block "Blocked: $path is not a working copy of this session. $help" }
        }
    }
}

# --- 1g. The older cleanup script only lists (#1703) ----------------------------
# tools/pruefordner-aufraeumen.ps1 removes folders without the human's release. Its test needs that, so the script stays
# as it is and a session may run it with -DryRun only. Reading, searching and committing it stay free.

# True if a command of this text runs that script without a plain -DryRun behind it ('-DryRun:$false' is not plain).
function Test-CleanupRun([string]$text, [int]$depth = 0) {
    $script = 'pruefordner-aufraeumen(\.ps1)?$'
    foreach ($call in @(Get-Programs $text)) {
        if ($call.Line -notmatch 'pruefordner-aufraeumen') { continue }
        $words = @($call.Words)
        if ($call.Program -match '^(start|saps|Start-Process)$' -and $call.Line -notmatch '(?<![\w-])-DryRun(?![\w:-])') { return $true }

        # Where another shell starts, which script it gets with -File and where the text of a command begins.
        $shell = -1; $file = -1; $inner = $words.Count
        for ($i = 0; $i -lt $words.Count; $i++) {
            if ($shell -lt 0) {
                if ($words[$i] -match '(^|[\\/])(powershell|pwsh|cmd|bash|sh)(\.exe)?$') { $shell = $i }
                elseif ($words[$i] -match '^(eval|iex|Invoke-Expression)$') { $shell = $i; $inner = $i + 1; break }
            }
            elseif ($words[$i] -match '^-f(i(l(e)?)?)?$') { $file = $i; break }
            elseif ($words[$i] -match '^(-[a-z]*c|-command|//?c)$') { $inner = $i + 1; break }
        }
        if ($inner -lt $words.Count -and $depth -lt 3 -and (Test-CleanupRun (@($words | Select-Object -Skip $inner) -join ' ') ($depth + 1))) { return $true }

        for ($i = 0; $i -lt $inner -and $i -lt $words.Count; $i++) {
            $behindShell = $shell -ge 0 -and $i -gt $shell
            # 'powershell "<command>"': a text with blanks is a command of its own.
            if ($behindShell -and $file -lt 0 -and $words[$i] -match '\s' -and $depth -lt 3 -and (Test-CleanupRun $words[$i] ($depth + 1))) { return $true }
            if ($words[$i] -notmatch $script) { continue }
            $before = if ($i -gt 0) { $words[$i - 1] } else { '' }
            $runs = $words[$i] -eq $call.Program -or $before -match '^(-File|=)$' -or
                ($before -eq $call.Program -and $before -match '^(\.|source)$') -or
                ($behindShell -and ($file -lt 0 -or $i -eq $file + 1))
            if ($runs -and -not (@($words | Select-Object -Skip ($i + 1)) -match '^-DryRun$')) { return $true }
        }
    }
    return $false
}

if ($command -match '(?i)pruefordner-aufraeumen' -and (Test-CleanupRun (Get-LiveText $command))) {
    Block ("Blocked: tools/pruefordner-aufraeumen.ps1 removes folders without the human's release. A session only lists with it: " +
           "call it directly and write -DryRun out. Working copies are removed through tools/arbeitskopien.py only: show its list " +
           "in the chat and offer 'Entfernen <Nummer>' as an answer button.")
}

# --- 2. Before a pull request is created --------------------------------------

if ($bare -match '(?i)\bgh\s+pr\s+create\b') {
    $files = @(git diff --name-only origin/main...HEAD 2>$null)

    $title = ''
    if ($command -match '(?i)--title[\s=]+["'']([^"'']+)') { $title = $Matches[1] }
    $invisibleKind = $title -match '^(refactor|test|chore|ci|docs|build)(\(.+\))?:'
    $touchesGame = $files | Where-Object { $_ -match '^(src/|assets/)' }
    if ($touchesGame -and -not $invisibleKind -and ($files -notcontains 'CHANGELOG.md')) {
        Block 'Blocked: this branch changes src/ or assets/ but not CHANGELOG.md. Add the visible change under "Unveroeffentlicht" (feat/fix), or use a refactor:/test:/chore: title if players cannot see it.'
    }

    $assetPattern = '^assets/.+\.(wav|ogg|mp3|flac|png|jpg|jpeg|bmp|obj|glb|gltf|fbx|blend|ttf|otf)$'
    $newAssets = @($files | Where-Object { $_ -match $assetPattern -and (Test-Path -LiteralPath $_) })
    if ($newAssets.Count -gt 0) {
        $provenance = ''
        if (Test-Path -LiteralPath 'assets/HERKUNFT.md') { $provenance = [IO.File]::ReadAllText((Resolve-Path 'assets/HERKUNFT.md')) }
        $missing = @($newAssets | Where-Object { $provenance -notmatch [regex]::Escape(($_ -replace '^assets/', '')) })
        if ($missing.Count -gt 0) {
            Block ("Blocked: these asset files have no entry in assets/HERKUNFT.md (file, generating script, date):`n  " + ($missing -join "`n  "))
        }
    }
}

# --- 3. Merging ---------------------------------------------------------------

# Every 'gh pr merge' of the command line, also inside 'bash -c "..."' and with -R in front of 'pr'.
foreach ($effect in $effects) {
    $word, $repo, $target, $auto = $effect -split "`t"
    if ($word -ne 'merge') { continue }
    if (-not $auto) {
        Block 'Blocked: Claude never merges directly. Use: gh pr merge <nr> --auto --merge. GitHub then merges once CI, review, tester and design are green.'
    }
    if ($target -match '[$`%{}()]') {
        Block 'Blocked: write the number of the pull request literally (gh pr merge 123 --auto --merge). With a variable this hook cannot check which one is merged.'
    }
    try {
        $viewArgs = @('pr', 'view')
        if ($target) { $viewArgs += $target }
        if ($repo) { $viewArgs += @('-R', $repo) }
        $viewArgs += @('--json', 'number,headRefOid,files')
        $pr = (& gh @viewArgs) | ConvertFrom-Json
        if (-not $pr.headRefOid) { throw 'pull request not found' }

        $guardrail = @($pr.files | ForEach-Object { $_.path } | Where-Object { $_ -match '^(CLAUDE\.md$|\.claude/|\.github/|docs/entscheidungen/)' })
        if ($guardrail.Count -gt 0) {
            Block ("Blocked: pull request #$($pr.number) changes guardrail files. Only the human merges it:`n  " + ($guardrail -join "`n  "))
        }

        if (-not $repo) { $repo = (& gh repo view --json nameWithOwner | ConvertFrom-Json).nameWithOwner }
        $status = (& gh api "repos/$repo/commits/$($pr.headRefOid)/status") | ConvertFrom-Json
        foreach ($context in 'review', 'tester') {
            $entry = $status.statuses | Where-Object { $_.context -eq $context } | Select-Object -First 1
            if (-not $entry -or $entry.state -ne 'success') {
                $state = if ($entry) { $entry.state } else { 'missing' }
                Block "Blocked: commit status '$context' on the latest commit of #$($pr.number) is '$state'. A fresh $context session must approve first. The author never sets this status."
            }
        }

        # Last, so that the status 'design' only lands on a commit that may be merged.
        $gate = Join-Path (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) 'tools/design-sperre.ps1'
        $answer = & powershell -NoProfile -ExecutionPolicy Bypass -File $gate -Number $pr.number -Repo $repo -StatusSetzen
        # Exit code 0 alone is not enough, a script that broke off can have it too: the answer must say that it is free.
        if ($LASTEXITCODE -ne 0 -or @($answer | Where-Object { $_ -cmatch "^Design-Sperre: PR #$($pr.number) ist frei\." }).Count -eq 0) {
            Block ("Blocked: design gate.`n" + ($answer -join "`n"))
        }
    }
    catch {
        Block "Blocked: could not verify the pull request before merging ($($_.Exception.Message)). Nothing was merged."
    }
}

exit 0
