# PreToolUse hook for Bash and PowerShell (issue #1386): the replacement for GitHub's secret
# scanning, which goes away when the repository turns private (docs/repo-privat.md, step V5).
# Before 'git commit' it scans the staged changes; if the same command also stages ('git add',
# 'commit -a', 'commit <path>'), the unstaged and untracked files as well. Before 'git push' it
# scans the commits that are on no remote yet (added lines and commit messages). Never the whole
# repository. The command text of a commit or push is scanned too.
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

    # --- which git calls does the command contain? ---------------------------------
    # One shell word, with quoted parts.
    $word = '(?:"[^"]*"|''[^'']*''|[^\s"'';|&()<>]+)+'
    $gitCall = '(?<![\w.-])git(?:\.exe)?["'']?' +
        '(?<globals>(?:[ \t]+(?:(?:-C|-c|--git-dir|--work-tree|--namespace)[ \t]+' + $word + '|--?\w[\w-]*(?:=' + $word + ')?))*)' +
        '[ \t]+(?<sub>commit|push|add|stage|checkout|switch|merge|rebase|cherry-pick|reset|pull)(?![\w-])' +
        '(?<args>(?:[ \t]+' + $word + ')*)'

    $text = $command -replace '[\\`]\r?\n', ' '     # line continuations
    if (-not @([regex]::Matches($text, $gitCall) | Where-Object { $_.Groups['sub'].Value -match '^(commit|push)$' }).Count) { exit 0 }

    # For directories and arguments: without heredoc bodies, here-strings, messages and redirections,
    # so that words inside a commit message or a description are not read as commands.
    $code = [regex]::Replace($text, '(?m)<<-?[ \t]*([''"]?)(\w+)\1([^\r\n]*)\r?\n(?:.*\n)*?[ \t]*\2(?![\w])', '$3')
    $code = [regex]::Replace($code, '(?s)@''.*?''@|@".*?"@', '""')
    $code = [regex]::Replace($code, '(?s)(\s(?:-[a-zA-Z]*m|--message|--body|--title))([ \t=]+)(?:"(?:[\\`].|[^"\\`])*"|''[^'']*'')', '$1$2""')
    $code = [regex]::Replace($code, '(?<=\s)(?:\d|\*)?>>?(?:&\d|[ \t]*' + $word + ')?', '')

    # A directory named in the command, resolved against $base; $null if it cannot be known here.
    function Resolve-Dir([string]$token, [string]$base) {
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
        '(?:[ \t]+(?:-LiteralPath|-Path|--|/d))?[ \t]+(?<dir>' + $word + ')'
    $events = @([regex]::Matches($code, $cdCall)) + @([regex]::Matches($code, $gitCall)) | Sort-Object Index

    $dirs = @($cwd)
    $current = $cwd
    $doCommit = $false; $doPush = $false
    $takeWorktree = $false; $allBranches = $false
    $forcedPaths = @(); $pushArgs = @()

    foreach ($e in $events) {
        if ($e.Groups['dir'].Success) { $current = Resolve-Dir $e.Groups['dir'].Value $current; continue }
        $sub = $e.Groups['sub'].Value
        $words = @([regex]::Matches($e.Groups['args'].Value, $word) | ForEach-Object { $_.Value -replace '["'']', '' })

        if ($sub -cmatch '^(commit|push|add|stage)$') {
            $dir = $current
            $globals = @([regex]::Matches($e.Groups['globals'].Value, $word) | ForEach-Object { $_.Value })
            for ($i = 0; $i -lt $globals.Count; $i++) {
                if ($globals[$i] -cmatch '^--(git-dir|work-tree)') { $dir = $null; break }
                if ($globals[$i] -ceq '-C') { $i++; $dir = Resolve-Dir $globals[$i] $dir }
                elseif ($globals[$i] -ceq '-c') { $i++ }
            }
            if (-not $dir) {
                Block ('Blocked by the key check: it cannot tell which repository this git command works on ' +
                       '(variable, substitution, --git-dir or an unknown path), so it cannot check it. ' +
                       'Write the folder literally: git -C D:\path\to\repo ...')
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
            'push' { $doPush = $true; $pushArgs += , $words }
            { $_ -ceq 'add' -or $_ -ceq 'stage' } {
                $takeWorktree = $true
                if (@($words | Where-Object { $_ -cmatch '^(-[a-zA-Z]*f[a-zA-Z]*|--force)$' }).Count) {
                    $named = @($words | Where-Object { $_ -and $_ -notmatch '^-' })
                    if (-not $named.Count) { $named = @('.') }
                    $forcedPaths += $named
                }
            }
            default { $allBranches = $true }   # HEAD may differ when the push runs
        }
    }
    # The command names commit or push only inside a heredoc or a message: check the current folder anyway.
    if (-not $doCommit -and -not $doPush) { $doCommit = $true; $doPush = $true }

    # --- patterns -------------------------------------------------------------------
    # A key must not continue a longer word; "\n" or "%3D" in front of it is fine.
    $start = '(?:(?<![A-Za-z0-9])|(?<=\\[nrt])|(?<=%[0-9A-F]{2}))'
    $patterns = @(
        @{ Kind = 'Anthropic key'; Regex = [regex]($start + 'sk-ant-[A-Za-z0-9_-]{20,}') },
        @{ Kind = 'GitHub token'; Regex = [regex]($start + 'gh[pousr]_[A-Za-z0-9]{36,}') },
        @{ Kind = 'GitHub fine-grained token'; Regex = [regex]($start + 'github_pat_[A-Za-z0-9_]{22,}') },
        @{ Kind = 'AWS access key ID'; Regex = [regex]($start + '(?:AKIA|ASIA)[0-9A-Z]{16}(?![0-9A-Za-z])') },
        @{ Kind = 'AWS secret access key'; Regex = [regex]'(?i:aws_secret_access_key|aws_secret_key)["'']?\s*[:=]\s*["'']?[A-Za-z0-9/+]{40}(?![A-Za-z0-9/+=])' },
        @{ Kind = 'Google API key'; Regex = [regex]($start + 'AIza[0-9A-Za-z_-]{35}(?![0-9A-Za-z_-])') },
        @{ Kind = 'Google OAuth client secret'; Regex = [regex]($start + 'GOCSPX-[0-9A-Za-z_-]{28}') },
        @{ Kind = 'private key block (PEM)'; Regex = [regex]'-----BEGIN [A-Z0-9 ]{0,40}PRIVATE KEY(?: BLOCK)?-----' }
    )
    # Cheap first look, so that large diffs and binary files stay fast.
    $maybe = [regex]'sk-ant-|gh[pousr]_|github_pat_|AKIA|ASIA|(?i:aws_secret)|AIza|GOCSPX-|-----BEGIN '

    $hits = New-Object System.Collections.Generic.List[string]
    function Find-Keys([string]$content, [string]$where, [int]$firstLine) {
        if (-not $maybe.IsMatch($content)) { return }
        foreach ($p in $patterns) {
            foreach ($m in $p.Regex.Matches($content)) {
                $line = $firstLine + $content.Substring(0, $m.Index).Split("`n").Length - 1
                $safe = $where
                foreach ($q in $patterns) { $safe = $q.Regex.Replace($safe, '<hidden>') }   # a file name can be a key
                $entry = "${safe}:$line - $($p.Kind)"
                if (-not $hits.Contains($entry)) { $hits.Add($entry) }
            }
        }
    }

    # --- git ------------------------------------------------------------------------
    $utf8 = New-Object System.Text.UTF8Encoding $false
    $clock = [Diagnostics.Stopwatch]::StartNew()
    # Returns stdout. A failure throws (and so blocks), except with -MayFail: then $null.
    function Invoke-Git([string]$dir, [string]$arguments, [switch]$MayFail) {
        $psi = New-Object Diagnostics.ProcessStartInfo
        $psi.FileName = $GitExe
        $psi.Arguments = '-c core.quotepath=false -c diff.noprefix=false -c diff.mnemonicprefix=false ' + $arguments
        $psi.WorkingDirectory = $dir
        $psi.UseShellExecute = $false
        $psi.RedirectStandardOutput = $true; $psi.RedirectStandardError = $true
        $psi.StandardOutputEncoding = $utf8; $psi.StandardErrorEncoding = $utf8
        $psi.EnvironmentVariables['LC_ALL'] = 'C'
        $psi.EnvironmentVariables['GIT_OPTIONAL_LOCKS'] = '0'
        $script:reason = 'git could not be started'
        $p = [Diagnostics.Process]::Start($psi)
        $out = $p.StandardOutput.ReadToEndAsync()
        $err = $p.StandardError.ReadToEndAsync()
        $left = [int][Math]::Max(0, $ZeitgrenzeSekunden * 1000 - $clock.ElapsedMilliseconds)
        if (-not $p.WaitForExit($left)) {
            $p.Kill()
            $script:reason = "time limit of $ZeitgrenzeSekunden s exceeded"
            throw 'timeout'
        }
        $script:reason = ''
        if ($p.ExitCode -ne 0) {
            if ($MayFail) { return $null }
            if ($err.Result -match 'not a git repository') { return $null }
            $script:reason = "git exited with code $($p.ExitCode)"
            throw 'git failed'
        }
        return $out.Result
    }

    $diffOptions = '--no-color --no-ext-diff --no-textconv --no-renames --diff-filter=d --numstat -p -U0 --src-prefix=a/ --dst-prefix=b/'

    # Scans the added lines of 'git diff' or 'git log -p' output. Binary files (also UTF-16 text,
    # which git calls binary) are read whole: from the commit, the index or the folder.
    function Read-Diff([string]$out, [string]$root, [string]$source) {
        if (-not $out) { return }
        if (-not $maybe.IsMatch($out) -and $out -notmatch '(?m)^-\t-\t') { return }
        $file = ''; $commit = ''; $inMessage = $false
        $old = 0; $new = 0; $line = 0
        foreach ($row in $out.Split("`n")) {
            if ($inMessage) {
                $end = $row.IndexOf([char]2)
                if ($end -ge 0) { $row = $row.Substring(0, $end); $inMessage = $false }
                $line++
                Find-Keys $row "message of commit $($commit.Substring(0, 8))" $line
                continue
            }
            if ($old -gt 0 -or $new -gt 0) {
                if ($row.StartsWith('+')) {
                    $where = $file
                    if ($commit) { $where = "$file (commit $($commit.Substring(0, 8)))" }
                    Find-Keys $row.Substring(1) $where $line
                    $new--; $line++
                }
                elseif ($row.StartsWith('-')) { $old-- }
                elseif (-not $row.StartsWith('\')) { $old--; $new--; $line++ }
                continue
            }
            if ($row.StartsWith([string][char]1)) { $commit = $row.Substring(1).Trim(); $inMessage = $true; $line = 0 }
            elseif ($row -match '^@@ -\d+(?:,(\d+))? \+(\d+)(?:,(\d+))? @@') {
                $old = if ($Matches[1]) { [int]$Matches[1] } else { 1 }
                $new = if ($Matches[3]) { [int]$Matches[3] } else { 1 }
                $line = [int]$Matches[2]
            }
            elseif ($row -match '^\+\+\+ (?:"?b/)?(.*?)"?\t?\r?$') { $file = $Matches[1] }
            elseif ($row -match '^-\t-\t(.*?)\r?$') {
                $path = $Matches[1].Trim('"')
                if ($source -eq 'folder') {
                    Read-File $root $path
                }
                else {
                    $object = if ($source -eq 'index') { ":$path" } else { "${commit}:$path" }
                    $content = Invoke-Git $root "cat-file blob `"$object`""
                    $where = if ($source -eq 'index') { $path } else { "$path (commit $($commit.Substring(0, 8)))" }
                    Find-Keys ($content.Replace("`0", '')) $where 1
                }
            }
        }
    }

    function Read-File([string]$root, [string]$path) {
        $full = [IO.Path]::Combine($root, $path)
        if (-not [IO.File]::Exists($full)) { return }
        Find-Keys ([IO.File]::ReadAllText($full, $utf8).Replace("`0", '')) $path 1
    }

    function Test-Commit([string]$root) {
        Read-Diff (Invoke-Git $root "diff --cached $diffOptions") $root 'index'
        if (-not $takeWorktree) { return }
        Read-Diff (Invoke-Git $root "diff $diffOptions") $root 'folder'
        foreach ($path in ([string](Invoke-Git $root 'ls-files --others --exclude-standard -z')).Split([char]0)) {
            if ($path) { Read-File $root $path }
        }
        foreach ($named in $forcedPaths) {   # 'git add -f' takes ignored files
            $ignored = Invoke-Git $root "ls-files --others --ignored --exclude-standard -z -- `"$named`"" -MayFail
            foreach ($path in ([string]$ignored).Split([char]0)) {
                if ($path) { Read-File $root $path }
            }
        }
    }

    function Test-Push([string]$root) {
        $refs = @()
        foreach ($words in $pushArgs) {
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
            if (-not $specs.Count) {
                if ($everything) { continue }
                $specs = @('HEAD')
            }
            foreach ($spec in $specs) {
                $from = ($spec.TrimStart('+') -split ':')[0]
                if (-not $from) { continue }   # ':branch' deletes
                $id = Invoke-Git $root "rev-parse --verify --quiet --end-of-options `"$from^{commit}`"" -MayFail
                if ($id) { $refs += $id.Trim() }
                elseif ($from -cne 'HEAD') { $allBranches = $true }   # created by this command, or a variable
            }
        }
        if ($allBranches) {
            $refs += '--branches'
            if (Invoke-Git $root 'rev-parse --verify --quiet HEAD' -MayFail) { $refs += 'HEAD' }
        }
        if (-not $refs.Count) { return }
        $list = @($refs | Select-Object -Unique) -join ' '
        Read-Diff (Invoke-Git $root "log --diff-merges=remerge --format=%x01%H%n%B%x02 $diffOptions $list --not --remotes --") $root 'commit'
    }

    # --- check ----------------------------------------------------------------------
    Find-Keys $command 'the command itself' 1

    $checked = @{}
    foreach ($dir in $dirs) {
        if (-not (Test-Path -LiteralPath $dir -PathType Container)) { continue }
        $root = Invoke-Git $dir 'rev-parse --show-toplevel'
        if (-not $root) { continue }
        $root = $root.Trim()
        if ($checked.ContainsKey($root)) { continue }
        $checked[$root] = $true
        if ($doCommit) { Test-Commit $root }
        if ($doPush) { Test-Push $root }
    }

    if ($hits.Count -gt 0) {
        $shown = @($hits | Select-Object -First 20)
        $more = if ($hits.Count -gt $shown.Count) { "`n  ... and $($hits.Count - $shown.Count) more" } else { '' }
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
