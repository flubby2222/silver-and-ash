# PreToolUse hook for Bash and PowerShell (issue #1386): the replacement for GitHub's secret
# scanning, which goes away when the repository turns private (docs/repo-privat.md, step V5).
# Before 'git commit' it scans the staged changes; if the same command also stages ('git add',
# 'commit -a', 'commit <path>'), the unstaged and untracked files as well. Before 'git push' it
# scans what that push uploads: the commits of the pushed branch (and of branches the same command
# merges into it) that are on no remote yet, added lines and commit messages. Never the whole
# repository. The command text of a commit or push is scanned too. Images, models and sounds are
# skipped.
# A finding, and also a failure of the hook itself, blocks the command (exit 2). The message names
# file, line and kind of the pattern, never the value or a part of it.
# Limits: only Claude sessions run it; commits and pushes made inside scripts or through git
# aliases are not seen; files that the same command creates are not on disk yet.
# Test: tools/schluessel-check.tests.ps1. Keep this file ASCII-only.
# -ZeitgrenzeSekunden and -GitExe exist for the test only; the app starts this hook without parameters.
param([int]$ZeitgrenzeSekunden = 45, [string]$GitExe = 'git')

$ErrorActionPreference = 'Stop'
$script:reason = ''

function Block([string]$message) {
    [Console]::Error.WriteLine($message)
    exit 2
}

try {
    [Console]::InputEncoding = New-Object System.Text.UTF8Encoding $false
    $raw = [Console]::In.ReadToEnd().TrimStart([char]0xFEFF)
    if ($raw -notmatch 'commit|push') { exit 0 }   # every other command ends here, silently
    $data = $raw | ConvertFrom-Json
    $command = [string]$data.tool_input.command
    if (-not $command) { exit 0 }
    $isPs = [string]$data.tool_name -eq 'PowerShell'

    # --- which git calls does the command contain? ---------------------------------
    # One shell word, with quoted parts. Atomic: without that, a long path that no listed
    # subcommand follows takes exponential time.
    $word = '(?>(?:"[^"]*"|''[^'']*''|(?>[^\s"'';|&()<>]+))+)'
    # A folder or option value in front of the subcommand may also be $(...), (...), `...` or
    # contain escaped characters. It is read as one word, so that it cannot slip past unseen.
    $group = '\$?\((?>"[^"]*"|''[^'']*''|[^()"'']+|(?<open>\()|(?<-open>\)))*(?(open)(?!))\)'
    $escape = if ($isPs) { '`[^\r\n]|(?>[^\s"''`;|&()<>$]+)' } else { '`[^`]*`|\\[^\r\n]|(?>[^\s"''`;|&()<>$\\]+)' }
    $value = '(?>(?:"[^"]*"|''[^'']*''|' + $group + '|' + $escape + '|\$)+)'
    $gitCall = '(?<![\w.-])(?i:git(?:\.exe)?)["'']?' +
        '(?<globals>(?:[ \t]+(?:(?:-C|-c|--git-dir|--work-tree|--namespace)[ \t]+' + $value + '|--?\w[\w-]*(?:=' + $value + ')?))*)' +
        '[ \t]+["'']?(?<sub>commit|push|add|stage|checkout|switch|merge|rebase|cherry-pick|reset)(?![\w-])["'']?' +
        '(?<args>(?:[ \t]+' + $word + ')*)'

    # --- which part of the text is run? --------------------------------------------
    # Text handed to a command (heredoc, here-string) counts only if a shell runs it: a pull
    # request text that mentions 'git push' is not a push.
    $shell = '(?i)(?<![\w.$-])(?:bash|sh|zsh|dash|pwsh|powershell|cmd|iex|Invoke-Expression|eval|source|ssh|ComSpec)(?:\.exe)?(?![\w.-])'
    # $( ) and backticks in an unquoted heredoc or an expandable here-string run even in plain text.
    $substitution = if ($isPs) { '\$' + $group.Substring(3) } else { '\$' + $group.Substring(3) + '|`[^`]*`' }

    function Test-Run([string]$before, [string]$after, [string]$rest) {
        $segment = @($before -split ';|&&|\|\|')[-1] + ' ' + @($after -split ';|&&|\|\|')[0]
        $bare = $segment -replace '"[^"]*[\\/]((?:bash|sh|powershell|pwsh|cmd)(?:\.exe)?)"', ' $1 '
        if (($bare -replace '"[^"]*"|''[^'']*''', '') -match $shell) { return $true }
        # written to a file or a variable that the same command runs afterwards
        if ($segment -match '(?:>|\btee\s+(?:-a\s+)?)\s*["'']?([^\s"''<>|;&]+)' -or $before -match '(\$\w+)\s*=\s*$') {
            $name = [regex]::Escape($Matches[1])
            return $rest -match ('(?im)(?:^|[;&|])\s*(?:(?:bash|sh|pwsh|powershell|source|iex|Invoke-Expression|\.|&)(?:\.exe)?\s+(?:-\S+\s+)*["'']?|\./)' + $name)
        }
        return $false
    }

    # $body as commands if it runs, else only what is substituted in it.
    function Get-Run([string]$text, $match, [string]$body, [bool]$expands) {
        $from = $text.LastIndexOf([char]10, $match.Index) + 1
        $end = $match.Index + $match.Length
        $next = $text.IndexOf([char]10, $end)
        if ($next -lt 0) { $next = $text.Length }
        $after = $text.Substring($end, $next - $end)
        if (-not $isPs) { $after = $match.Groups[4].Value }
        if (Test-Run $text.Substring($from, $match.Index - $from) $after $text.Substring($end)) { return "`n$body`n" }
        if (-not $expands) { return '' }
        return (@([regex]::Matches($body, $substitution) | ForEach-Object { $_.Value }) -join ' ; ')
    }

    if ($isPs) {
        $code = [regex]::Replace($command, '(?s)@([''"])[ \t]*\r?\n((?:.*?\r?\n)??)\1@', [Text.RegularExpressions.MatchEvaluator] {
            param($m)
            $run = Get-Run $command $m $m.Groups[2].Value ($m.Groups[1].Value -eq '"')
            if ($run.StartsWith("`n", [StringComparison]::Ordinal)) { $run } else { '"" ' + $run }
        })
        $code = $code -replace '`\r?\n', ' '     # line continuations
        $quoted = '"(?:`.|""|[^"`])*"|''(?:''''|[^''])*'''
    }
    else {
        $code = [regex]::Replace($command, '(?m)(?<!<)<<(?!<)-?[ \t]*(\\?)([''"]?)(\w[\w-]*)\2([^\r\n]*)\r?\n((?:.*\n)*?)[ \t]*\3(?![\w-])', [Text.RegularExpressions.MatchEvaluator] {
            param($m)
            $m.Groups[4].Value + ' ' + (Get-Run $command $m $m.Groups[5].Value (-not ($m.Groups[1].Value + $m.Groups[2].Value)))
        })
        $code = $code -replace '\\\r?\n', ' '
        $quoted = '"(?:\\.|[^"\\])*"|''[^'']*'''
    }
    # Messages and texts are no commands.
    $code = [regex]::Replace($code, '(?s)(\s(?:-[a-zA-Z]*m|--message|--body|--title)|(?<=\bgh\s[^;&|\r\n]*)\s-[bt])([ \t=]+)(?:' + $quoted + ')', '$1$2""')
    $code = [regex]::Replace($code, '(?s)(\bbody=)(?:' + $quoted + ')', '$1""')
    $code = [regex]::Replace($code, '(?<=\s)(?:\d|\*)?>>?(?:&\d|[ \t]*' + $word + ')?', '')

    if (-not @([regex]::Matches($code, $gitCall) | Where-Object { $_.Groups['sub'].Value -cmatch '^(commit|push)$' }).Count) { exit 0 }

    # A directory named in the command, resolved against $base; $null if it cannot be known here.
    function Resolve-Dir([string]$token, [string]$base) {
        $bare = $token -replace '"[^"]*"|''[^'']*''', ''
        if ($bare -match '[()`]') { return $null }              # substitution or expression
        if (-not $isPs -and $bare -match '\\\s') { return $null }   # escaped blank
        $value = $token -replace '["'']', ''
        if ($value -match '^~(?=$|[\\/])') { $value = $env:USERPROFILE + $value.Substring(1) }
        foreach ($m in [regex]::Matches($value, '\$(?:env:(\w+)|\{(\w+)\}|(\w+))')) {
            $name = $m.Groups[1].Value + $m.Groups[2].Value + $m.Groups[3].Value
            if ($name -eq 'HOME') { $name = 'USERPROFILE' }
            $found = [Environment]::GetEnvironmentVariable($name)
            if ($found -and $name -ne 'PWD') { $value = $value.Replace($m.Value, $found) }
        }
        if (-not $value -or $value -eq '-' -or $value -match '[$`%*?]') { return $null }
        if ($value -match '^/([a-zA-Z])(/|$)') { $value = $Matches[1] + ':\' + $value.Substring($Matches[0].Length) }
        elseif ($value -match '^/tmp(/|$)') { $value = [IO.Path]::GetTempPath() + $value.Substring($Matches[0].Length) }
        elseif ($value -match '^/(?!/)') { return $null }   # another Git Bash path
        if ($value -match '^([a-zA-Z]:|\\\\|//)') { return $value }
        if (-not $base) { return $null }
        return [IO.Path]::Combine($base, $value)
    }

    $cwd = [string]$data.cwd
    if (-not $cwd) { $cwd = (Get-Location).ProviderPath }

    $cdCall = '(?i)(?:^|[;&|({\r\n"'']|\s(?:do|then)\s)[ \t]*(?:cd|chdir|sl|Set-Location|Push-Location|pushd)(?![\w-])' +
        '(?:[ \t]+(?:-LiteralPath|-Path|--|/d))?[ \t]+(?<dir>' + $value + ')'
    $events = @([regex]::Matches($code, $cdCall)) + @([regex]::Matches($code, $gitCall)) | Sort-Object Index

    $dirs = @($cwd)
    $current = $cwd
    $doCommit = $false; $doPush = $false
    $takeWorktree = $false
    $forced = @()    # 'git add -f': folder of the command and the named paths
    $steps = @()     # everything that decides what a push uploads, in order

    foreach ($e in $events) {
        if ($e.Groups['dir'].Success) { $current = Resolve-Dir $e.Groups['dir'].Value $current; continue }
        $sub = $e.Groups['sub'].Value
        $words = @([regex]::Matches($e.Groups['args'].Value, $word) | ForEach-Object { $_.Value -replace '["'']', '' })

        $dir = $current
        $globals = @([regex]::Matches($e.Groups['globals'].Value, $value) | ForEach-Object { $_.Value })
        for ($i = 0; $i -lt $globals.Count; $i++) {
            if ($globals[$i] -cmatch '^--(git-dir|work-tree)') { $dir = $null; break }
            if ($globals[$i] -ceq '-C') { $i++; $dir = Resolve-Dir $globals[$i] $dir }
            elseif ($globals[$i] -ceq '-c') { $i++ }
        }
        if ($sub -cmatch '^(commit|push|add|stage)$') {
            if (-not $dir) {
                Block ('Blocked by the key check: it cannot tell which repository this git command works on ' +
                       '(variable, substitution, escaped blank, --git-dir or an unknown path), so it cannot check it. ' +
                       'Write the folder literally: git -C "D:\path\to\repo" ...')
            }
            $dirs += $dir
        }

        switch -CaseSensitive ($sub) {
            'commit' {
                $doCommit = $true
                for ($i = 0; $i -lt $words.Count; $i++) {
                    $w = $words[$i]
                    if ($w -ceq '--' -or $w -cmatch '^--(all|include|only|interactive|patch)$') { $takeWorktree = $true }
                    elseif ($w -cmatch '^--(message|file|author|date|reuse-message|reedit-message|fixup|squash|template|trailer|cleanup)$') { $i++ }
                    elseif ($w -cmatch '^--') { }
                    elseif ($w -cmatch '^-[a-zA-Z]') {
                        for ($k = 1; $k -lt $w.Length; $k++) {
                            if ('aiop'.IndexOf($w[$k]) -ge 0) { $takeWorktree = $true }
                            if ('mFCct'.IndexOf($w[$k]) -ge 0) { if ($k -eq $w.Length - 1) { $i++ }; break }
                        }
                    }
                    elseif ($w) { $takeWorktree = $true }   # a path: its working tree content is committed
                }
            }
            { $_ -ceq 'add' -or $_ -ceq 'stage' } {
                $takeWorktree = $true
                if (@($words | Where-Object { $_ -cmatch '^(-[a-zA-Z]*f[a-zA-Z]*|--force)$' }).Count) {
                    $named = @($words | Where-Object { $_ -and $_ -notmatch '^-' })
                    if (-not $named.Count) { $named = @('.') }
                    if (@($named | Where-Object { $_ -match '[$`]' }).Count) {
                        Block ('Blocked by the key check: it cannot tell which files this "git add -f" takes. ' +
                               'Write the paths literally.')
                    }
                    $forced += @{ Dir = $dir; Paths = $named }
                }
            }
            default {
                if ($sub -ceq 'push') { $doPush = $true }
                $steps += @{ Sub = $sub; Words = $words; Dir = $dir }
            }
        }
    }

    # --- patterns -------------------------------------------------------------------
    # A key must not continue a longer word; "\n" or "%3D" in front of it is fine.
    $start = '(?:(?<![A-Za-z0-9])|(?<=\\[nrt])|(?<=%[0-9A-F]{2}))'
    $patterns = @(
        @{ Kind = 'Anthropic key'; Text = $start + 'sk-ant-[A-Za-z0-9_-]{20,}' },
        @{ Kind = 'GitHub token'; Text = $start + 'gh[pousr]_[A-Za-z0-9]{36,}' },
        @{ Kind = 'GitHub fine-grained token'; Text = $start + 'github_pat_[A-Za-z0-9_]{22,}' },
        @{ Kind = 'AWS access key ID'; Text = $start + '(?:AKIA|ASIA)[0-9A-Z]{16}(?![0-9A-Za-z])' },
        @{ Kind = 'AWS secret access key'; Text = '(?i:aws_secret_access_key|aws_secret_key)["'']?\s*[:=]\s*["'']?[A-Za-z0-9/+]{40}(?![A-Za-z0-9/+=])' },
        @{ Kind = 'Google API key'; Text = $start + 'AIza[0-9A-Za-z_-]{35}(?![0-9A-Za-z_-])' },
        @{ Kind = 'Google OAuth client secret'; Text = $start + 'GOCSPX-[0-9A-Za-z_-]{28}' },
        @{ Kind = 'private key block (PEM)'; Text = '-----BEGIN [A-Z0-9 ]{0,40}PRIVATE KEY(?: BLOCK)?-----' }
    )
    foreach ($p in $patterns) { $p.Anywhere = [regex]$p.Text; $p.Here = [regex]('\G(?:' + $p.Text + ')') }
    # One cheap pass finds the places; only there the patterns are tried. Fast for large diffs.
    $maybe = [regex]'sk-ant-|gh[pousr]_|github_pat_|AKIA|ASIA|(?i:aws_secret)|AIza|GOCSPX-|-----BEGIN '

    $hits = New-Object System.Collections.Generic.List[string]
    function Get-Kinds([string]$content, [int]$at) {
        foreach ($p in $patterns) { if ($p.Here.Match($content, $at).Success) { $p.Kind } }
    }
    function Add-Hit([string]$where, [int]$line, $kinds) {
        foreach ($q in $patterns) { $where = $q.Anywhere.Replace($where, '<hidden>') }   # a file name can be a key
        foreach ($kind in $kinds) {
            $entry = "${where}:$line - $kind"
            if (-not $hits.Contains($entry)) { $hits.Add($entry) }
        }
    }
    function Find-Keys([string]$content, [string]$where) {
        foreach ($c in $maybe.Matches($content)) {
            $kinds = @(Get-Kinds $content $c.Index)
            if ($kinds.Count) {
                Add-Hit $where ([regex]::Matches($content.Substring(0, $c.Index), "`n").Count + 1) $kinds
            }
            if ($hits.Count -ge 40) { return }
        }
    }

    # --- git ------------------------------------------------------------------------
    $utf8 = New-Object System.Text.UTF8Encoding $false
    $clock = [Diagnostics.Stopwatch]::StartNew()
    # Images, models and sounds: git calls them binary, and they are not read.
    $media = '\.(png|jpe?g|gif|bmp|ico|tga|glb|blend1?|wav|ogg|mp3|flac|mp4|webm|ttf|otf)$'

    function Start-Git([string]$dir, [string]$arguments, [bool]$withInput) {
        $psi = New-Object Diagnostics.ProcessStartInfo
        $psi.FileName = $GitExe
        $psi.Arguments = '-c core.quotepath=false -c diff.noprefix=false -c diff.mnemonicprefix=false ' + $arguments
        $psi.WorkingDirectory = $dir
        $psi.UseShellExecute = $false
        $psi.RedirectStandardInput = $withInput
        $psi.RedirectStandardOutput = $true; $psi.RedirectStandardError = $true
        $psi.StandardOutputEncoding = $utf8; $psi.StandardErrorEncoding = $utf8
        $psi.EnvironmentVariables['LC_ALL'] = 'C'
        $psi.EnvironmentVariables['GIT_OPTIONAL_LOCKS'] = '0'
        $script:reason = 'git could not be started'
        return [Diagnostics.Process]::Start($psi)
    }
    function Wait-Git($p) {
        $left = [int][Math]::Max(0, $ZeitgrenzeSekunden * 1000 - $clock.ElapsedMilliseconds)
        if (-not $p.WaitForExit($left)) {
            $p.Kill()
            $script:reason = "time limit of $ZeitgrenzeSekunden s exceeded"
            throw 'timeout'
        }
        $script:reason = ''
    }
    # Returns stdout. A failure throws (and so blocks), except with -MayFail: then $null.
    function Invoke-Git([string]$dir, [string]$arguments, [switch]$MayFail) {
        $p = Start-Git $dir $arguments $false
        $out = $p.StandardOutput.ReadToEndAsync()
        $err = $p.StandardError.ReadToEndAsync()
        Wait-Git $p
        if ($p.ExitCode -ne 0) {
            if ($MayFail) { return $null }
            if ($err.Result -match 'not a git repository') { return $null }
            $script:reason = "git exited with code $($p.ExitCode)"
            throw 'git failed'
        }
        return $out.Result
    }

    $roots = @{}
    function Get-Root([string]$dir) {
        if (-not $dir) { return $null }
        if (-not $roots.ContainsKey($dir)) {
            $roots[$dir] = $null
            if (Test-Path -LiteralPath $dir -PathType Container) {
                $top = Invoke-Git $dir 'rev-parse --show-toplevel'
                if ($top) { $roots[$dir] = $top.Trim() }
            }
        }
        return $roots[$dir]
    }
    function Get-Commit([string]$root, [string]$name) {
        if (-not $name -or $name -match '["\\]') { return $null }
        $id = Invoke-Git $root "rev-parse --verify --quiet --end-of-options `"$name^{commit}`"" -MayFail
        if ($id) { return $id.Trim() }
        return $null
    }

    function Find-InBytes([byte[]]$bytes, [string]$where) {
        if ($bytes.Length -ge 2 -and $bytes[0] -eq 0xFF -and $bytes[1] -eq 0xFE) { $text = [Text.Encoding]::Unicode.GetString($bytes) }
        elseif ($bytes.Length -ge 2 -and $bytes[0] -eq 0xFE -and $bytes[1] -eq 0xFF) { $text = [Text.Encoding]::BigEndianUnicode.GetString($bytes) }
        else { $text = $utf8.GetString($bytes).Replace("`0", '') }
        Find-Keys $text $where
    }

    function Read-File([string]$root, [string]$path) {
        if ($path -match $media) { return }
        $full = [IO.Path]::Combine($root, $path)
        if ([IO.File]::Exists($full)) { Find-InBytes ([IO.File]::ReadAllBytes($full)) $path }
    }

    # All blobs through one git process: one process per file takes minutes for large pushes.
    function Read-Blobs([string]$root, $wanted) {
        if (-not $wanted.Count) { return }
        $p = Start-Git $root 'cat-file --batch' $true
        $stream = New-Object IO.MemoryStream
        $copy = $p.StandardOutput.BaseStream.CopyToAsync($stream)
        $err = $p.StandardError.ReadToEndAsync()
        $ask = $utf8.GetBytes((@($wanted.ToArray() | ForEach-Object { $_.Spec }) -join "`n") + "`n")
        $p.StandardInput.BaseStream.Write($ask, 0, $ask.Length)
        $p.StandardInput.Close()
        Wait-Git $p
        $copy.Wait()
        $bytes = $stream.ToArray()
        $at = 0
        foreach ($one in $wanted) {
            $eol = [Array]::IndexOf($bytes, [byte]10, $at)
            $head = if ($eol -ge 0) { $utf8.GetString($bytes, $at, $eol - $at) } else { '' }
            if ($head -notmatch ' blob (\d+)$') {
                $script:reason = 'git could not read a file of a commit'
                throw 'cat-file'
            }
            $size = [int]$Matches[1]
            if ($size -le 5MB) {
                $blob = New-Object byte[] $size
                [Array]::Copy($bytes, $eol + 1, $blob, 0, $size)
                Find-InBytes $blob $one.Where
            }
            $at = $eol + 1 + $size + 1
        }
    }

    $diffOptions = '--no-color --no-ext-diff --no-textconv --no-renames --diff-filter=d --numstat -p -U0 --src-prefix=a/ --dst-prefix=b/'

    # Scans the added lines and commit messages of 'git diff' or 'git log -p' output. $source says
    # where binary files (also UTF-16 text) are read from: 'commit', 'index' or 'folder'.
    # All string comparisons are ordinal: the culture rules would skip some lines.
    function Read-Diff([string]$out, [string]$root, [string]$source) {
        if (-not $out) { return }
        $marks = @()
        if ($source -eq 'commit') { $marks = @([regex]::Matches($out, '(?m)^\x01([0-9a-f]{40})$')) }

        # binary files: the numstat lines in front of the first patch of each commit
        $wanted = New-Object System.Collections.Generic.List[object]
        $blocks = [Math]::Max(1, $marks.Count)
        for ($b = 0; $b -lt $blocks; $b++) {
            $from = 0; $to = $out.Length; $sha = ''
            if ($marks.Count) {
                $sha = $marks[$b].Groups[1].Value
                $from = $out.IndexOf([char]2, $marks[$b].Index) + 1
                if ($b + 1 -lt $marks.Count) { $to = $marks[$b + 1].Index }
            }
            $patch = $out.IndexOf("`ndiff --git ", $from, $to - $from, [StringComparison]::Ordinal)
            if ($patch -ge 0) { $to = $patch }
            foreach ($m in [regex]::Matches($out.Substring($from, $to - $from), '(?m)^-\t-\t(.*?)\r?$')) {
                $path = $m.Groups[1].Value.Trim('"')
                if ($path -match $media) { continue }
                if ($source -eq 'folder') { Read-File $root $path }
                elseif ($source -eq 'index') { $wanted.Add(@{ Spec = ":$path"; Where = $path }) }
                else { $wanted.Add(@{ Spec = "${sha}:$path"; Where = "$path (commit $($sha.Substring(0, 8)))" }) }
            }
        }
        Read-Blobs $root $wanted

        $mark = -1
        foreach ($c in $maybe.Matches($out)) {
            $at = $c.Index
            $kinds = @(Get-Kinds $out $at)
            if (-not $kinds.Count) { continue }
            while ($mark + 1 -lt $marks.Count -and $marks[$mark + 1].Index -lt $at) { $mark++ }
            $sha = if ($mark -ge 0) { $marks[$mark].Groups[1].Value.Substring(0, 8) } else { '' }
            if ($mark -ge 0 -and $out.IndexOf([char]2, $marks[$mark].Index) -gt $at) {
                $first = $marks[$mark].Index + $marks[$mark].Length
                Add-Hit "message of commit $sha" ([regex]::Matches($out.Substring($first, $at - $first), "`n").Count) $kinds
            }
            else {
                $lineStart = $out.LastIndexOf([char]10, $at) + 1
                if ([int]$out[$lineStart] -ne 43) { continue }   # only added lines ('+')
                $header = $out.LastIndexOf("`ndiff --git ", $lineStart, [StringComparison]::Ordinal)
                $hunk = $out.LastIndexOf("`n@@ ", $lineStart, [StringComparison]::Ordinal)
                if ($header -lt 0 -or $hunk -lt $header) { continue }   # the '+++' line
                $hunkEnd = $out.IndexOf([char]10, $hunk + 1)
                if ($out.Substring($hunk + 1, $hunkEnd - $hunk - 1) -notmatch '^@@ -\S+ \+(\d+)') { continue }
                $line = [int]$Matches[1] + [regex]::Matches($out.Substring($hunkEnd, $lineStart - $hunkEnd), '\n\+').Count
                $name = $out.IndexOf("`n+++ ", $header, [StringComparison]::Ordinal) + 1
                $file = $out.Substring($name, $out.IndexOf([char]10, $name) - $name)
                if ($file -match '^\+\+\+ (?:"?b/)?(.*?)"?\t?\r?$') { $file = $Matches[1] }
                if ($sha) { $file = "$file (commit $sha)" }
                Add-Hit $file $line $kinds
            }
            if ($hits.Count -ge 40) { return }
        }
    }

    function Test-Commit([string]$root) {
        Read-Diff (Invoke-Git $root "diff --cached $diffOptions") $root 'index'
        if (-not $takeWorktree) { return }
        Read-Diff (Invoke-Git $root "diff $diffOptions") $root 'folder'
        foreach ($path in ([string](Invoke-Git $root 'ls-files --others --exclude-standard -z')).Split([char]0)) {
            if ($path) { Read-File $root $path }
        }
    }

    # 'git add -f' takes ignored files; its paths are relative to the folder of that command.
    function Test-Forced {
        foreach ($f in $forced) {
            $root = Get-Root $f.Dir
            if (-not $root) { continue }
            foreach ($named in $f.Paths) {
                $path = ($named -replace '^/([a-zA-Z])/', '$1:/').TrimEnd('\')
                $ignored = Invoke-Git $f.Dir "ls-files --others --ignored --exclude-standard --full-name -z -- `"$path`""
                foreach ($found in ([string]$ignored).Split([char]0)) {
                    if ($found) { Read-File $root $found }
                }
            }
        }
    }

    # What the push uploads: the pushed branch, and what the commands before it bring into it.
    # Where the target stays unclear, the current branch is checked, not every branch.
    function Test-Push([string]$root) {
        $head = @('HEAD'); $previous = '@{-1}'
        $joined = @(); $picked = @(); $refs = @()
        foreach ($step in $steps) {
            if ((Get-Root $step.Dir) -cne $root) { continue }
            $words = $step.Words
            $plain = @($words | Where-Object { $_ -and $_ -notmatch '^-.' } | ForEach-Object { if ($_ -ceq '-') { $previous } else { $_ } })
            switch -CaseSensitive ($step.Sub) {
                { $_ -ceq 'checkout' -or $_ -ceq 'switch' } {
                    $names = $plain
                    if (@($words | Where-Object { $_ -cmatch '^(-b|-B|-c|-C|--create|--force-create|--orphan)$' }).Count) {
                        $names = @($plain | Select-Object -Skip 1)   # the new name; it starts at the next word
                    }
                    $switches = $names.Count -eq 1 -and -not ($words -ccontains '--')
                    foreach ($name in $names) {
                        if (-not (Get-Commit $root $name)) { continue }
                        if ($switches) { $previous = $head[0]; $head = @($name) } else { $joined += $name }
                    }
                }
                { $_ -ceq 'merge' -or $_ -ceq 'rebase' -or $_ -ceq 'reset' } {
                    $joined += @($plain | Where-Object { Get-Commit $root $_ })
                }
                'cherry-pick' {
                    $picked += @($plain | Where-Object { Get-Commit $root ($_ -split '\.\.')[-1] })
                }
                'push' {
                    $names = @(); $deletes = $false; $everything = $false
                    for ($i = 0; $i -lt $words.Count; $i++) {
                        $w = $words[$i]
                        if ($w -cmatch '^(--all|--branches|--mirror)$') { $refs += '--branches'; $everything = $true }
                        if ($w -cmatch '^(--tags|--follow-tags|--mirror)$') { $refs += '--tags' }
                        if ($w -cmatch '^(--delete|-d)$') { $deletes = $true }
                        if ($w -cmatch '^(-o|--push-option|--repo|--receive-pack|--exec)$') { $i++ }
                        elseif ($w -and $w -notmatch '^-') { $names += $w }
                    }
                    if ($deletes) { continue }
                    $specs = @($names | Select-Object -Skip 1 | Where-Object { $_ -cne 'tag' })
                    if (-not $specs.Count -and -not $everything) { $specs = @('HEAD') }
                    foreach ($spec in $specs) {
                        $from = ($spec.TrimStart('+') -split ':')[0]
                        if (-not $from) { continue }   # ':branch' deletes
                        if ($from -cne 'HEAD' -and $from -cne '@' -and (Get-Commit $root $from)) { $refs += $from }
                        else { $refs += $head }
                    }
                    $refs += $joined
                }
            }
        }
        if (-not $refs.Count) { return }
        $list = @($refs | ForEach-Object { if ($_.StartsWith('--', [StringComparison]::Ordinal)) { $_ } else { Get-Commit $root $_ } } | Select-Object -Unique) -join ' '
        $log = "log --diff-merges=remerge --format=%x01%H%n%B%x02 $diffOptions"
        if ($list) { Read-Diff (Invoke-Git $root "$log $list --not --remotes --") $root 'commit' }
        foreach ($one in $picked) { Read-Diff (Invoke-Git $root "$log --no-walk $one --") $root 'commit' }
    }

    # --- check ----------------------------------------------------------------------
    Find-Keys $command 'the command itself'

    $checked = @{}
    foreach ($dir in $dirs) {
        $root = Get-Root $dir
        if (-not $root -or $checked.ContainsKey($root)) { continue }
        $checked[$root] = $true
        if ($doCommit) { Test-Commit $root }
        if ($doPush) { Test-Push $root }
    }
    Test-Forced

    if ($hits.Count -gt 0) {
        $shown = @($hits | Select-Object -First 20)
        $more = if ($hits.Count -gt $shown.Count) { "`n  ... and more" } else { '' }
        Block ("Blocked by the key check: looks like a secret. Nothing was committed or pushed. File:line - kind (the value is not shown):`n  " +
               ($shown -join "`n  ") + $more +
               "`nTake the value out of the file. If it is already in a commit, do not push it and tell the lead: " +
               'the human must revoke the key. If it is a false alarm, ask the human; this check has no skip switch.')
    }
    exit 0
}
catch {
    # Fail closed. No exception text: it can quote the input, and so a key.
    $why = $script:reason
    if (-not $why) { $why = "$($_.Exception.GetType().Name) in line $($_.InvocationInfo.ScriptLineNumber)" }
    Block ("Blocked by the key check: the check itself failed ($why), so nothing was checked and the command does not run. " +
           'Do not retry in a loop; tell the lead.')
}
