# Test for tools/release-sperre.ps1 and for section 1c of .claude/hooks/guard-shell.ps1.
# A stand-in gh.cmd in front of the PATH gives invented answers; GitHub is never asked.
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\release-sperre.tests.ps1
# Exit 0 = all cases pass. Keep this file ASCII-only.
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$gate = Join-Path $repo 'tools/release-sperre.ps1'
$hook = Join-Path $repo '.claude/hooks/guard-shell.ps1'
$work = Join-Path ([IO.Path]::GetTempPath()) ('release-sperre-test-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work | Out-Null
$oldPath = $env:PATH
$failed = 0

function Check([string]$name, [bool]$ok) {
    if ($ok) { "ok   $name" } else { "FAIL $name"; $script:failed++ }
}
# $issues is one page of the list; the stand-in wraps it in the outer array of 'gh api --slurp'. -Raw: as it is.
function Set-Answer([string]$issues, [int]$labelCode = 0, [int]$listCode = 0, [switch]$Raw) {
    if (-not $Raw) { $issues = "[$issues]" }
    [IO.File]::WriteAllText((Join-Path $work 'issues.json'), $issues)
    [IO.File]::WriteAllText((Join-Path $work 'gh.cmd'), (@(
        '@echo off', '>>"%~dp0calls.txt" echo %*', 'if not "%1"=="api" exit /b 9',
        "echo %* | findstr /c:`"/labels/`" >nul && exit /b $labelCode", 'type "%~dp0issues.json"', "exit /b $listCode"
    ) -join "`r`n") + "`r`n")
}
function Run-Gate([string[]]$more = @()) {
    $out = & powershell -NoProfile -ExecutionPolicy Bypass -File $gate @more
    return @{ Code = $LASTEXITCODE; Text = ($out -join "`n") }
}
function Run-Hook([string]$command, [string]$tool = 'Bash') {
    $json = @{ hook_event_name = 'PreToolUse'; tool_name = $tool; tool_input = @{ command = $command } } |
        ConvertTo-Json -Depth 5 -Compress
    $ErrorActionPreference = 'Continue'
    $out = $json | & powershell -NoProfile -ExecutionPolicy Bypass -File $hook 2>&1
    return @{ Code = $LASTEXITCODE; Text = ($out -join "`n") }
}
# Feeds the hook from a file with a byte order mark, whatever code page this console has.
function Run-HookWithMark([string]$command) {
    $json = @{ tool_name = 'Bash'; tool_input = @{ command = $command } } | ConvertTo-Json -Depth 5 -Compress
    $file = Join-Path $work 'input.json'
    [IO.File]::WriteAllText($file, $json, (New-Object Text.UTF8Encoding $true))
    cmd.exe /c "powershell -NoProfile -ExecutionPolicy Bypass -File `"$hook`" < `"$file`" >nul 2>nul"
    return $LASTEXITCODE
}
# The code pages of this console as a fresh process sees them, "input/output". .NET caches them in this process.
function Get-CodePages {
    $probe = Join-Path $work 'codepage.ps1'
    [IO.File]::WriteAllText($probe, '"$([Console]::InputEncoding.CodePage)/$([Console]::OutputEncoding.CodePage)"')
    return [string](& powershell -NoProfile -ExecutionPolicy Bypass -File $probe)
}

$open = '[{"number":12,"title":"Tuer klemmt","labels":[{"name":"bug"},{"name":"spieltest"}]},' +
        '{"number":11,"title":"Zu leise","labels":[{"name":"spieltest"}]}]'
$mixed = '[{"number":12,"title":"Tuer klemmt","labels":[{"name":"spieltest"},{"name":"release-ausnahme"}]},' +
         '{"number":11,"title":"Zu leise","labels":[{"name":"spieltest"}]}]'
$onlyExcepted = '[{"number":12,"title":"Tuer klemmt","labels":[{"name":"spieltest"},{"name":"release-ausnahme"}]}]'

$oldCodePage = [regex]::Match([string](& chcp.com), '\d+').Value

try {
    $env:PATH = "$work;$oldPath"

    Set-Answer $open
    $r = Run-Gate
    Check 'open problems: shut, both named' ($r.Code -eq 1 -and $r.Text -match '#11 Zu leise' -and $r.Text -match '#12 Tuer')
    $r = Run-Gate @('-NurMelden')
    Check 'dry run: names them, exit 0' ($r.Code -eq 0 -and $r.Text -match '#11 ')

    Set-Answer $mixed
    $r = Run-Gate
    Check 'one exception: the other still blocks' ($r.Code -eq 1 -and $r.Text -match ': 1 Probleme')

    Set-Answer $onlyExcepted
    $r = Run-Gate
    Check 'only exceptions: open, exception named' ($r.Code -eq 0 -and $r.Text -match '#12 ')

    Set-Answer '[]'
    $r = Run-Gate
    Check 'no open problem: open' ($r.Code -eq 0 -and $r.Text -match 'frei')
    $r = Run-Hook 'git tag -a v0.15.0 -m "x"'
    Check 'hook: tag allowed when nothing is open' ($r.Code -eq 0)

    Set-Answer '[]' 1
    $r = Run-Gate
    Check 'label missing: shut' ($r.Code -eq 2)
    Set-Answer '[]' 0 1
    $r = Run-Gate
    Check 'list fails: shut' ($r.Code -eq 2)
    $r = Run-Gate @('-NurMelden')
    Check 'list fails in the dry run: still an error' ($r.Code -eq 2)
    Set-Answer 'oops' -Raw
    $r = Run-Gate
    Check 'garbage answer: shut' ($r.Code -eq 2)
    Set-Answer '' -Raw
    $r = Run-Gate
    Check 'empty answer: shut' ($r.Code -eq 2 -and $r.Text -notmatch 'frei')
    Set-Answer '[kaputt' -Raw
    $r = Run-Gate
    Check 'broken JSON: shut' ($r.Code -eq 2 -and $r.Text -notmatch 'frei')
    Set-Answer '{"message":"Not Found"}' -Raw
    $r = Run-Gate
    Check 'an object instead of a list: shut' ($r.Code -eq 2)
    Set-Answer 'oops' -Raw
    $r = Run-Hook 'git tag v0.15.0'
    Check 'hook: blocks when the check fails' ($r.Code -eq 2)

    Set-Answer $open
    foreach ($c in 'git tag -a v0.15.0 -m "x"', 'git tag v0.15.0', 'git -C D:/Game tag "v0.15.0"', 'git push origin v0.15.0',
                   'git push origin refs/tags/v0.15.0', 'git push --tags', 'git push --follow-tags', 'gh release create v0.15.0') {
        $r = Run-Hook $c
        Check "hook blocks: $c" ($r.Code -eq 2 -and $r.Text -match '#11 ')
    }
    foreach ($c in 'git tag', 'git tag -l "v0*"', 'git tag --sort=-creatordate | head', 'git tag 2>/dev/null', 'git describe --tags',
                   'git push -u origin feat/v2-karte', 'gh release view v0.14.0', 'git commit -m "git tag v0.15.0"') {
        $r = Run-Hook $c
        Check "hook lets through: $c" ($r.Code -eq 0)
    }
    foreach ($c in 'gh issue edit 11 --add-label release-ausnahme', 'gh issue edit 11 --add-label "release-ausnahme"',
                   'gh issue edit 11 --remove-label spieltest', 'gh label delete spieltest --yes',
                   'gh api repos/x/y/issues/11/labels -f "labels[]=release-ausnahme"') {
        $r = Run-Hook $c
        Check "hook blocks: $c" ($r.Code -eq 2)
    }
    foreach ($c in 'gh issue edit 11 --add-label spieltest', 'gh issue list --label release-ausnahme',
                   'gh issue comment 11 --body "Label release-ausnahme fehlt"') {
        $r = Run-Hook $c
        Check "hook lets through: $c" ($r.Code -eq 0)
    }

    # --- The query: REST list, all pages, no pull requests -------------------------------------------------------
    Remove-Item -LiteralPath (Join-Path $work 'calls.txt')
    Set-Answer '[[{"number":11,"title":"Page one","labels":[]}],[{"number":12,"title":"Page two","labels":[]}]]' -Raw
    $r = Run-Gate
    Check 'two pages: both named' ($r.Code -eq 1 -and $r.Text -match '#11 Page one' -and $r.Text -match '#12 Page two')
    $calls = [IO.File]::ReadAllText((Join-Path $work 'calls.txt'))
    Check 'asks the REST list for open playtest issues, all pages' ($calls -match 'repos/flubby2222/silver-and-ash/issues"? ' -and
        $calls -match '-X GET' -and $calls -match 'labels=spieltest' -and $calls -match 'state=open' -and
        $calls -match '--paginate' -and $calls -match '--slurp')

    Set-Answer '{"number":20,"title":"A pull request","labels":[{"name":"spieltest"}],"pull_request":{"url":"x"}}'
    $r = Run-Gate
    Check 'a pull request with the label does not block' ($r.Code -eq 0 -and $r.Text -match 'frei')

    # --- An error inside the script keeps the gate shut (#1691) --------------------------------------------------
    # A 'gh' that is no program: calling it throws, which used to end the script with exit code 0.
    Set-Answer '[]'
    $broken = Join-Path $work 'broken'
    New-Item -ItemType Directory -Path $broken | Out-Null
    [IO.File]::WriteAllText((Join-Path $broken 'gh.exe'), 'no program')
    $env:PATH = "$broken;$work;$oldPath"
    $r = Run-Gate
    Check 'gh cannot be started: shut, says why' ($r.Code -eq 2 -and $r.Text -match 'gescheitert \(unerwarteter Fehler: ')
    $r = Run-Hook 'git tag v0.15.0'
    Check 'hook: blocks when the gate throws' ($r.Code -eq 2)
    $env:PATH = "$work;$oldPath"
    # A gate that ends with 0 without saying 'frei' has not checked anything.
    $copy = Join-Path $work 'copy'
    New-Item -ItemType Directory -Path (Join-Path $copy '.claude/hooks'), (Join-Path $copy 'tools') | Out-Null
    Copy-Item -LiteralPath $hook -Destination (Join-Path $copy '.claude/hooks')
    $real = $hook; $hook = Join-Path $copy '.claude/hooks/guard-shell.ps1'
    foreach ($case in @(@('exit 0', 2), @("'Release-Sperre: 1 Probleme'; exit 0", 2), @("'Release-Sperre: frei.'; exit 2", 2), @("'Release-Sperre: frei.'; exit 0", 0))) {
        [IO.File]::WriteAllText((Join-Path $copy 'tools/release-sperre.ps1'), "$($case[0])`n")
        $r = Run-Hook 'git tag v0.15.0'
        Check "hook, the gate only does <$($case[0])>: $($case[1])" ($r.Code -eq $case[1])
    }
    $hook = $real

    # --- The console code page is left as it was -----------------------------------------------------------------
    foreach ($case in @(@{ Name = 'free'; Issues = ''; Label = 0; Code = 0 },
                        @{ Name = 'open problems'; Issues = '{"number":11,"title":"x","labels":[]}'; Label = 0; Code = 1 },
                        @{ Name = 'could not check'; Issues = ''; Label = 1; Code = 2 })) {
        Set-Answer "[$($case.Issues)]" $case.Label
        & chcp.com 850 | Out-Null
        $r = Run-Gate
        $pages = Get-CodePages
        Check "code page restored: $($case.Name)" ($r.Code -eq $case.Code -and $pages -eq '850/850')
    }

    # --- The hook: what is only mentioned goes through, every way of writing a tag is stopped ---------------------
    Set-Answer $open
    & chcp.com 850 | Out-Null
    $r = Run-Hook 'git tag v0.15.0'
    Check 'hook leaves the console code page alone' ($r.Code -eq 2 -and (Get-CodePages) -eq '850/850')

    Check 'byte order mark: tag still blocked' ((Run-HookWithMark 'git tag v0.15.0') -eq 2)
    Check 'byte order mark: the older rules still hold' ((Run-HookWithMark 'git reset --hard') -eq 2)
    Check 'byte order mark: harmless command goes through' ((Run-HookWithMark 'git status') -eq 0)

    $harmless = @(
        "git tag`ngit log -1",
        "git tag`r`ngit log -1",
        "gh pr comment 5 --body-file - <<'EOF'`ngh issue edit 11 --add-label release-ausnahme`ngit tag v0.15.0`nEOF",
        "git commit -F - <<EOF`ndocs: gh label delete spieltest`nEOF`ngit log -1",
        'grep -rn "gh issue edit 11 --add-label release-ausnahme" docs',
        "rg 'git tag v0.15.0' docs",
        'git log --oneline | grep "git push origin v0.15.0"',
        'git push -u origin docs/v0.15.0-changelog',
        'git push origin HEAD:refs/heads/docs/v0.15.0-changelog',
        'git push -u origin "$branch"',
        'git tag -v v0.14.0',
        'git tag -i -l "v0*"',
        'git tag --ignore-case --list',
        'git tag -n5',
        'git tag 2>&1',
        'git tag > tags.txt',
        'git tag # v0.15.0 is next',
        'echo "$(git tag -l)"',
        'bash -c "grep -n ''git tag v0.15.0'' docs/release.md"',
        'gh issue comment 11 -b "gh release create v0.15.0"',
        'gh issue list -R x/y --label spieltest'
    )
    foreach ($c in $harmless) {
        $r = Run-Hook $c
        Check "hook lets through: $($c -replace '\r?\n', ' \n ')" ($r.Code -eq 0)
    }
    $r = Run-Hook "gh pr comment 5 --body @'`ngh issue edit 11 --add-label release-ausnahme`ngit tag v0.15.0`n'@" 'PowerShell'
    Check 'hook lets through: here-string as comment body' ($r.Code -eq 0)
    # An apostrophe in the text must not end the here-string early and turn its next line into a command.
    $r = Run-Hook "gh pr comment 5 --body @'`nDon't run this:`ngh issue edit 11 --add-label release-ausnahme`n'@" 'PowerShell'
    Check 'hook lets through: here-string with an apostrophe' ($r.Code -eq 0)

    $tags = @(
        'git push origin "v0.15.0"',
        "git push origin 'v0.15.0'",
        'git push origin "refs/tags/v0.15.0"',
        'git push origin HEAD:refs/tags/v0.15.0',
        'git push origin refs/tags/$v',
        'git push origin tag v0.15.0',
        'git push origin :v0.14.0',
        'git tag $v',
        'git tag "$v"',
        'git tag ${v}',
        'git tag -a "v$(cat VERSION)" -m x',
        'git tag -a -m "-l" v0.15.0',
        'git tag -m"fix: done" v0.15.0',
        'git tag -i v0.15.0',
        'git --no-pager tag v0.15.0',
        'git -c tag.gpgSign=false tag v0.15.0',
        'git.exe tag v0.15.0',
        '"C:\Program Files\Git\cmd\git.exe" tag v0.15.0',
        'git --no-pager push origin v0.15.0',
        "git status`ngit tag v0.15.0",
        "git tag \`n  v0.15.0",
        "cat <<EOF && git tag v0.15.0`nx`nEOF",
        'x=$(git tag v0.15.0)',
        'bash -c "git tag v0.15.0"',
        'gh release -R x/y create v0.15.0'
    )
    foreach ($c in $tags) {
        $r = Run-Hook $c
        Check "hook blocks: $($c -replace '\r?\n', ' \n ')" ($r.Code -eq 2 -and $r.Text -match '#11 ')
    }
    foreach ($c in '& "C:\Program Files\Git\cmd\git.exe" tag v0.15.0', 'git tag $version; git push origin $version',
                   "git tag ```n  v0.15.0", 'powershell -NoProfile -Command "git tag v0.15.0"') {
        $r = Run-Hook $c 'PowerShell'
        Check "hook blocks (PowerShell): $($c -replace '\r?\n', ' \n ')" ($r.Code -eq 2 -and $r.Text -match '#11 ')
    }
    foreach ($c in 'bash -c "gh issue edit 11 --add-label release-ausnahme"',
                   'gh issue edit 11 --add-label=bug,release-ausnahme', 'gh issue create -t x -l release-ausnahme',
                   'gh issue -R x/y edit 11 --add-label release-ausnahme',
                   'gh issue edit 11 --remove-label "bug, spieltest"', 'gh label delete --yes spieltest',
                   'gh label edit -R x/y spieltest --name x') {
        $r = Run-Hook $c
        Check "hook blocks: $c" ($r.Code -eq 2)
    }

    # --- Brackets and backticks: their content is a command of its own, and the command around them goes on --------
    $grouped = @(
        'gh issue list -q .number | xargs -I{} gh issue edit {} --remove-label spieltest',
        'gh issue list -q .number | xargs -I{} gh issue edit {} --add-label release-ausnahme',
        'gh issue edit $(cat nr.txt) --add-label release-ausnahme',
        'gh issue edit `cat nr.txt` --add-label release-ausnahme',
        'gh issue edit $(echo $(cat nr.txt)) --add-label release-ausnahme',
        'gh issue edit $(cat `pwd`/nr.txt) --remove-label spieltest',
        'gh issue edit 11 --add-label $(echo release-ausnahme)'
    )
    foreach ($c in $grouped) {
        $r = Run-Hook $c
        Check "hook blocks: $c" ($r.Code -eq 2)
    }
    foreach ($c in 'gh issue edit ($x.number) --remove-label spieltest',
                   'gh issue edit $($x.number) --add-label release-ausnahme',
                   'gh issue edit (Get-Content (Join-Path . nr.txt)) --add-label release-ausnahme',
                   'gh issue edit 11 --add-label ("release-ausnahme")',
                   'gh issue edit 11 --add-label @("bug", "release-ausnahme")') {
        $r = Run-Hook $c 'PowerShell'
        Check "hook blocks (PowerShell): $c" ($r.Code -eq 2)
    }
    foreach ($c in 'git -C $(pwd) tag v0.15.0', 'git -C `pwd` tag v0.15.0', 'git -C $(pwd)/repo tag v0.15.0',
                   'git -C $(dirname $(pwd)) tag v0.15.0', 'git -C $(pwd) push origin v0.15.0',
                   '{ git status; git tag v0.15.0; }') {
        $r = Run-Hook $c
        Check "hook blocks: $c" ($r.Code -eq 2 -and $r.Text -match '#11 ')
    }
    foreach ($c in 'git -C (Get-Location) tag v0.15.0', 'git -C (Split-Path (Get-Location)) tag v0.15.0',
                   'git -C $(Get-Location) tag v0.15.0', 'if ($x) { git tag v0.15.0 }') {
        $r = Run-Hook $c 'PowerShell'
        Check "hook blocks (PowerShell): $c" ($r.Code -eq 2 -and $r.Text -match '#11 ')
    }
    $free = @(
        'git commit -m "fix(hook): gh issue edit {} --add-label release-ausnahme `git tag v0.15.0`"',
        'git commit -m ''gh issue edit $(cat nr.txt) --remove-label spieltest''',
        'gh issue create -t "Hook (spieltest)" -b "gh issue edit {} --remove-label spieltest, release-ausnahme" -l bug',
        'gh issue create --title "x" --body "git -C $(pwd) tag v0.15.0" --label spieltest',
        "git commit -m `"`$(cat <<'EOF'`nfix: gh issue edit {} --add-label release-ausnahme (git tag v1)`nEOF`n)`"",
        "gh issue create -t x --body `"`$(cat <<'EOF'`ngh issue edit (11) --add-label release-ausnahme`nEOF`n)`"",
        'git tag > $(mktemp)',
        'git tag > `mktemp`',
        'for t in $(git tag); do git show $t; done',
        'latest=$(git tag --sort=-v:refname | head -1); git log "$latest"..HEAD',
        'git -C $(pwd) status',
        'git show stash@{0}'
    )
    foreach ($c in $free) {
        $r = Run-Hook $c
        Check "hook lets through: $($c -replace '\r?\n', ' \n ')" ($r.Code -eq 0)
    }
    foreach ($c in '$t = @(git tag -l "v*")', 'if (git tag --list v0.15.0) { git log -1 }', 'git -C (Get-Location) status',
                   'git push -u origin (git branch --show-current)', 'gh issue create -t x -b ("a " + "release-ausnahme")') {
        $r = Run-Hook $c 'PowerShell'
        Check "hook lets through (PowerShell): $c" ($r.Code -eq 0)
    }

    # A generous limit: the parser once took minutes for a command with thousands of words.
    $clock = [Diagnostics.Stopwatch]::StartNew()
    $r = Run-Hook ('git add ' + ('file.txt ' * 7000))
    Check 'hook stays quick on a command with thousands of words' ($r.Code -eq 0 -and $clock.Elapsed.TotalSeconds -lt 30)
} finally {
    $env:PATH = $oldPath
    & chcp.com $oldCodePage | Out-Null
    Remove-Item -LiteralPath $work -Recurse -Force
}
if ($failed -gt 0) { "$failed failed"; exit 1 }
'all passed'
exit 0
