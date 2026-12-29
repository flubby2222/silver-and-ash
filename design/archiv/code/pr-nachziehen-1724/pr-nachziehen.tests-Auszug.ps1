# --- The pull request's own changes after main came in (issue #1724) ------------------
# Test-SameOwnChanges decides what the script carries over: lines next to the pull
# request's lines may change on main; its own lines must stay the same, in the same file,
# order and place. Every case starts again from the same base.

$own = Join-Path ([IO.Path]::GetTempPath()) ("pr-nachziehen-" + [Guid]::NewGuid().ToString('N'))
foreach ($dir in 'src', 'docs', 'tools') { New-Item -ItemType Directory -Path (Join-Path $own $dir) -Force | Out-Null }
$latin1 = [Text.Encoding]::GetEncoding(28591)
$shy = [string][char]0xAD   # a soft hyphen: compared by culture it is not there at all

function OG { git -C $own @args 2>$null | Out-Null }
function OHead([string]$ref) { (git -C $own rev-parse $ref).Trim() }
function OText([string]$file) { $latin1.GetString([IO.File]::ReadAllBytes((Join-Path $own $file))) }
function OSave([string]$file, [string]$text) { [IO.File]::WriteAllBytes((Join-Path $own $file), $latin1.GetBytes($text)) }
# Changes the lines of a file: $change gets them as a list.
function OEdit([string]$file, [scriptblock]$change) {
    $lines = New-Object 'System.Collections.Generic.List[string]'
    foreach ($line in (OText $file).TrimEnd("`n") -split "`n") { $lines.Add($line) }
    & $change $lines
    OSave $file (($lines -join "`n") + "`n")
}
function OCommit([string]$message) { OG add -A; OG commit --quiet --allow-empty -m $message }
# The line number (from 0) of the first line that reads $text apart from the spaces around it.
function At($lines, [string]$text) {
    for ($i = 0; $i -lt $lines.Count; $i++) { if ($lines[$i].Trim() -ceq $text) { return $i } }
    throw "no line '$text'"
}

# Branch "pr" with the change $pr, main with $main, then main merged into the branch.
# $after changes the merge commit by hand. Returns the old and new head and the clean state of the merge.
function New-Case([scriptblock]$pr, [scriptblock]$main, [scriptblock]$after = $null) {
    OG checkout --quiet -f -B main base
    OG checkout --quiet -B pr base
    & $pr; OCommit 'pr'
    $old = OHead 'pr'
    OG checkout --quiet main
    & $main; OCommit 'main'
    OG checkout --quiet pr
    OG merge --quiet --no-edit main
    git -C $own merge-base --is-ancestor main pr 2>$null
    $clean = ($LASTEXITCODE -eq 0) -and -not (Test-Path -LiteralPath (Join-Path $own '.git\MERGE_HEAD'))
    if ($after) { & $after; OG add -A; OG commit --quiet --amend --no-edit }
    return @{ Old = $old; New = (OHead 'pr'); Clean = $clean }
}
function OSame($case, [string]$where = $own) { Test-SameOwnChanges -OldHead $case.Old -NewHead $case.New -Main main -Repository $where }
function OOldRule($case) {
    return (Get-PullRequestPatchId -Base main -Head $case.Old -Repository $own) -eq (Get-PullRequestPatchId -Base main -Head $case.New -Repository $own)
}
# The approvals stay: the merge went through and the own changes count as the same.
function Keeps([string]$name, $case) { Check "$name -> approvals stay" ($case.Clean -and (OSame $case)) }
function Drops([string]$name, $case) { Check "$name -> approvals go" ($case.Clean -and -not (OSame $case)) }

try {
    OG init --quiet --initial-branch=main
    OG config user.email test@example.invalid
    OG config user.name Test
    OG config core.autocrlf false
    OSave 'src/Fight.cs' ((@(
                'namespace Game;', '', 'public class Fight', '{',
                '    void A()', '    {',
                '        var a = 1;', '        var b = 2;', '        var c = 3;', '        var d = 4;',
                '        var e = 5;', '        var f = 6;', '        var g = 7;', '        var h = 8;',
                '    }', '',
                '    void B()', '    {', '        var x = 1;', '        var y = 2;', '    }', '}') -join "`n") + "`n")
    $twin = @('        if (on)', '        {', '            Start();', '            Stop();', '        }')
    OSave 'src/Twin.cs' ((@('class Twin', '{', '    void Go()', '    {') + $twin + $twin + @('    }', '', '    int far = 1;', '}') -join "`n") + "`n")
    OSave 'docs/liste.md' ((@('# Liste', '', '## Kampf', '', '| Nr | Was |', '|---|---|', '| 1 | a |', '| 2 | b |', '| 3 | c |', '| 4 | d |', '| 5 | e |') -join "`n") + "`n")
    OSave 'src/pic.bin' "P$([char]0)1`n"
    OSave 'src/other.cs' "class Other { }`n"
    OSave 'src/Cond.cs' ((@(
                'class Cond', '{', '    void Go()', '    {',
                '        var first = 0;',
                '        if (ready', '            && armed', '            && near)', '        {',
                '            var a = 1;', '            Fire();', '        }',
                '        if (calm)', '        {', '            Rest();', '            Sit();', '            Eat();', '        }',
                '        else', '        {', '            Run();', '            Hide();', '        }',
                '    }', '}') -join "`n") + "`n")
    OSave 'CHANGELOG.md' ((@('# Changelog', '', '## [Unreleased]', '', '### Added', '- Older entry', '', '## [0.1.0]', '', '- First') -join "`n") + "`n")
    OCommit 'base'
    OG tag base

    # The pull request of most cases: one more call near the end of A(), one changed line.
    $call = { OEdit 'src/Fight.cs' { param($l) $l.Insert((At $l 'var f = 6;') + 1, '        Hit();') } }
    $change = { OEdit 'src/Fight.cs' { param($l) $l[(At $l 'var e = 5;')] = '        var e = 50;' } }
    $elsewhere = { OEdit 'src/Fight.cs' { param($l) $l[(At $l 'var y = 2;')] = '        var y = 20;' } }

    # What stays.
    $case = New-Case $change { OEdit 'src/Fight.cs' { param($l) $l[(At $l 'var c = 3;')] = '        var c = 30;' } }
    Keeps 'O1 main changed a neighbouring line' $case
    Check 'O1b ... which the three-line fingerprint would have lost' (-not (OOldRule $case))
    Keeps 'O2 main inserted lines above and changed the line two below' (New-Case $change {
            OEdit 'src/Fight.cs' { param($l) $l[(At $l 'var g = 7;')] = '        var g = 70;'; $l.Insert(1, ''); $l.Insert(2, 'using System;') } })
    Keeps 'O3 main added a method with a return next to the changed one' (New-Case $call {
            OEdit 'src/Fight.cs' { param($l) $at = At $l 'void A()'
                $l.InsertRange($at, [string[]]@('    int Z()', '    {', '        return 1;', '    }', '')) } })
    Keeps 'O4 main added a row two above the own row of a Markdown table' (New-Case { OEdit 'docs/liste.md' { param($l) $l.Add('| 6 | f |') } } {
            OEdit 'docs/liste.md' { param($l) $l.Insert((At $l '| 3 | c |') + 1, '| 7 | g |') } })
    Keeps 'O5 a binary file of the pull request that main did not touch' (New-Case { OSave 'src/pic.bin' "P$([char]0)2`n" } $elsewhere)
    Keeps 'O6 a new file of the pull request' (New-Case { OSave 'src/new.cs' "new`n" } $elsewhere)

    # The own lines themselves differ after the update.
    Drops 'D1 own line changed' (New-Case $call $elsewhere { OEdit 'src/Fight.cs' { param($l) $l[(At $l 'Hit();')] = '        Hit(2);' } })
    Drops 'D2 own line removed' (New-Case { & $call; & $change } $elsewhere { OEdit 'src/Fight.cs' { param($l) $l.RemoveAt((At $l 'Hit();')) } })
    Drops 'D3 own line doubled' (New-Case $call $elsewhere { OEdit 'src/Fight.cs' { param($l) $l.Insert((At $l 'Hit();'), '        Hit();') } })
    Drops 'D4 own line moved within the method, main did not touch the file' (New-Case $call { OSave 'src/other.cs' "class Other2 { }`n" } {
            OEdit 'src/Fight.cs' { param($l) $l.RemoveAt((At $l 'Hit();')); $l.Insert((At $l 'var b = 2;') + 1, '        Hit();') } })
    Drops 'D5 own line moved within the method, main touched the file' (New-Case $call $elsewhere {
            OEdit 'src/Fight.cs' { param($l) $l.RemoveAt((At $l 'Hit();')); $l.Insert((At $l 'var b = 2;') + 1, '        Hit();') } })
    # Twin blocks: the same words around both places, so only the place itself tells them apart.
    $log = { OEdit 'src/Twin.cs' { param($l) $l.Insert((At $l 'Start();') + 1, '            Log();') } }
    $farAway = { OEdit 'src/Twin.cs' { param($l) $l[(At $l 'int far = 1;')] = '    int far = 2;' } }
    Keeps 'O7 main changed the same file far away (twin blocks)' (New-Case $log $farAway)
    Drops 'D6 own line moved to the twin block' (New-Case $log $farAway {
            OEdit 'src/Twin.cs' { param($l) $l.RemoveAt((At $l 'Log();')); $l.Insert($l.LastIndexOf('            Start();') + 1, '            Log();') } })
    Drops 'D7 two own lines in another order' (New-Case { OEdit 'src/Fight.cs' { param($l) $l.InsertRange((At $l 'var f = 6;') + 1, [string[]]@('        One();', '        Two();')) } } $elsewhere {
            OEdit 'src/Fight.cs' { param($l) $i = At $l 'One();'; $l[$i] = '        Two();'; $l[$i + 1] = '        One();' } })
    Drops 'D8 main made one of the own changes itself' (New-Case { & $call; & $elsewhere } $elsewhere)
    Drops 'D9 a file the pull request did not have' (New-Case $call $elsewhere { OSave 'src/extra.cs' "x`n" })
    Drops 'D10 a binary file of the pull request, other bytes' (New-Case { OSave 'src/pic.bin' "P$([char]0)2`n" } $elsewhere { OSave 'src/pic.bin' "P$([char]0)3`n" })
    Drops 'D11 the mode of a file changed' (New-Case $call $elsewhere { OG update-index --chmod=+x src/Fight.cs; OG commit --quiet --amend --no-edit })
    Drops 'D12 main renamed the file the pull request changed' (New-Case $change { OG mv src/Fight.cs src/Brawl.cs })
    Drops 'D13 own line now with CRLF' (New-Case $call $elsewhere { OEdit 'src/Fight.cs' { param($l) $l[(At $l 'Hit();')] += "`r" } })
    Drops 'D14 own line lost a soft hyphen (ordinal, not by culture)' (New-Case { OEdit 'src/Fight.cs' { param($l) $l.Insert((At $l 'var f = 6;') + 1, "        Say(`"a$($shy)b`");") } } $elsewhere {
            OEdit 'src/Fight.cs' { param($l) $i = (At $l 'var f = 6;') + 1; $l[$i] = '        Say("ab");' } })
    Drops 'D15 the newline at the end of the file came in after the update' (New-Case { OSave 'src/Fight.cs' ((OText 'src/Fight.cs') + 'class Tail { }') } $elsewhere { OSave 'src/Fight.cs' ((OText 'src/Fight.cs') + "`n") })

    # A list file: both add an entry at the same spot, merged by the list merge of the script.
    OG checkout --quiet -f -B main base
    OG checkout --quiet -B pr base
    OEdit 'CHANGELOG.md' { param($l) $l.Insert((At $l '### Added') + 1, '- entry of the pr') }; OCommit 'pr'
    $old = OHead 'pr'
    OG checkout --quiet main
    OEdit 'CHANGELOG.md' { param($l) $l.Insert((At $l '### Added') + 1, '- entry of main') }; OCommit 'main'
    $union = New-ListUnionMergeCommit -Base main -Head $old -Message m -Repository $own
    Check 'L1 changelog entries at the same spot -> approvals stay' ($union -and (Test-SameOwnChanges -OldHead $old -NewHead $union -Main main -Repository $own))
    OG checkout --quiet -B pr $union
    OEdit 'CHANGELOG.md' { param($l) $l[(At $l '- entry of the pr')] = '- entry of the pr, reworded' }; OCommit 'reworded'
    Check 'L2 own changelog entry reworded -> approvals go' (-not (Test-SameOwnChanges -OldHead $old -NewHead (OHead 'pr') -Main main -Repository $own))
    OG checkout --quiet -B pr $union
    OEdit 'CHANGELOG.md' { param($l) $l.RemoveAt((At $l '- entry of the pr')); $l.Add('- entry of the pr') }; OCommit 'moved'
    Check 'L3 own changelog entry now in the released version -> approvals go' (-not (Test-SameOwnChanges -OldHead $old -NewHead (OHead 'pr') -Main main -Repository $own))

    # The same lines, but they mean something else.
    $case = New-Case $call { OEdit 'src/Fight.cs' { param($l) $l.InsertRange((At $l 'var c = 3;') + 1, [string[]]@('    }', '', '    void C()', '    {')) } }
    Drops 'M1 the own line is now in another method' $case
    Check 'M1b ... although the three lines around it are the same as before' (OOldRule $case)
    Drops 'M2 main renamed the method around the own line' (New-Case $call { OEdit 'src/Fight.cs' { param($l) $l[(At $l 'void A()')] = '    void Never()' } })
    Drops 'M3 main commented the own line out from a distance' (New-Case $call { OEdit 'src/Fight.cs' { param($l)
                $l.Insert((At $l 'var a = 1;'), '        /*'); $l.Insert((At $l 'var h = 8;') + 1, '        */') } })
    Drops 'M4 main put a preprocessor condition around it' (New-Case $call { OEdit 'src/Fight.cs' { param($l)
                $l.Insert((At $l 'var a = 1;'), '#if NEVER'); $l.Insert((At $l 'var h = 8;') + 1, '#endif') } })
    Drops 'M5 main returns before the own line' (New-Case $call { OEdit 'src/Fight.cs' { param($l) $l.Insert((At $l 'var b = 2;') + 1, '        if (done) return;') } })
    Drops 'M6 main put a new heading above the own table row' (New-Case { OEdit 'docs/liste.md' { param($l) $l.Add('| 6 | f |') } } {
            OEdit 'docs/liste.md' { param($l) $l.InsertRange((At $l '| 2 | b |') + 1, [string[]]@('', '## Beute', '', '| Nr | Was |', '|---|---|')) } })
    Drops 'M7 main opened a brace above without indenting' (New-Case $call { OEdit 'src/Fight.cs' { param($l) $l.Insert((At $l 'var b = 2;') + 1, '        if (on) {'); $l.Add('}') } })

    $fired = { OEdit 'src/Cond.cs' { param($l) $l.Insert((At $l 'Fire();') + 1, '            Log();') } }
    Keeps 'O11 main changed a line next to the own one inside a condition over several lines' (New-Case $fired {
            OEdit 'src/Cond.cs' { param($l) $l[(At $l 'var a = 1;')] = '            var a = 2;' } })
    Drops 'M8 main changed a later line of the condition around the own line' (New-Case $fired {
            OEdit 'src/Cond.cs' { param($l) $l[(At $l '&& armed')] = '            && !armed' } })
    Drops 'M9 main changed the "if" of the "else" around the own line' (New-Case { OEdit 'src/Cond.cs' { param($l) $l.Insert((At $l 'Hide();') + 1, '            Log();') } } {
            OEdit 'src/Cond.cs' { param($l) $l[(At $l 'if (calm)')] = '        if (!calm)' } })
    Drops 'M10 main returns before the block around the own line' (New-Case $fired {
            OEdit 'src/Cond.cs' { param($l) $l.Insert((At $l 'var first = 0;') + 1, '        return;') } })

    Keeps 'O12 the own line is a member of a type and main added a method with a return above it' (New-Case {
            OEdit 'src/Twin.cs' { param($l) $l[(At $l 'int far = 1;')] = '    int far = 2;' } } {
            OEdit 'src/Twin.cs' { param($l) $l.InsertRange((At $l 'class Twin') + 2, [string[]]@('    void Extra()', '    {', '        return;', '    }', '')) } })

    # However it is called (as R1-R18 above for the fingerprint).
    $near = New-Case $change { OEdit 'src/Fight.cs' { param($l) $l[(At $l 'var c = 3;')] = '        var c = 30;' } }
    $bad = @{ Old = $near.Old; New = $near.New; Clean = $near.Clean }
    OSave 'src/Fight.cs' ((OText 'src/Fight.cs') -replace 'var e = 50;', 'var e = 51;'); OCommit 'one more own change'
    $bad.New = OHead 'pr'
    $env:GIT_DIFF_OPTS = '--unified=0'; $env:GIT_ICASE_PATHSPECS = '1'; $env:GIT_DIR = Join-Path $own 'no-such-repository'
    OG config diff.noprefix true
    try {
        $sub = Join-Path $own 'tools'
        Check 'O8 from a sub folder with GIT_* variables and own git config -> the same answers' ((OSame $near $sub) -and -not (OSame $bad $sub))
    }
    finally {
        foreach ($n in 'GIT_DIFF_OPTS', 'GIT_ICASE_PATHSPECS', 'GIT_DIR') { Remove-Item -LiteralPath "Env:$n" -ErrorAction SilentlyContinue }
        OG config --unset diff.noprefix
    }
    Check 'O9 an unknown commit -> approvals go' (-not (Test-SameOwnChanges -OldHead ('0' * 40) -NewHead $near.New -Main main -Repository $own))
    Check 'O10 outside a repository -> approvals go' (-not (Test-SameOwnChanges -OldHead $near.Old -NewHead $near.New -Main main -Repository ([IO.Path]::GetTempPath())))
}
catch { "FAIL  unexpected error: $_ $($_.InvocationInfo.PositionMessage)"; $script:failed++ }
finally { Remove-Item -LiteralPath $own -Recurse -Force -ErrorAction SilentlyContinue }

# --- The script itself, against an invented GitHub (issue #1724) ----------------------
# A stand-in gh in front of the PATH writes every call down; GitHub is never touched.

$work = Join-Path ([IO.Path]::GetTempPath()) ("pr-nachziehen-" + [Guid]::NewGuid().ToString('N'))
$clone = Join-Path $work 'clone'; $bare = Join-Path $work 'origin.git'
New-Item -ItemType Directory -Path (Join-Path $clone 'tools') -Force | Out-Null
$oldPath = $env:PATH

function SG { git -C $clone @args 2>$null | Out-Null }
function SHead([string]$ref) { (git -C $clone rev-parse $ref).Trim() }
function SWrite([string]$file, [string[]]$lines) { [IO.File]::WriteAllText((Join-Path $clone $file), (($lines -join "`n") + "`n")) }
function SCommit([string]$message) { SG add -A; SG commit --quiet -m $message }
function Run-Tool([string[]]$more) {
    $ErrorActionPreference = 'Continue'
    Remove-Item -LiteralPath (Join-Path $work 'calls.txt') -Force -ErrorAction SilentlyContinue
    $out = & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $clone 'tools/pr-nachziehen.ps1') @more 2>&1
    $code = $LASTEXITCODE
    $calls = if (Test-Path -LiteralPath (Join-Path $work 'calls.txt')) { @(Get-Content -LiteralPath (Join-Path $work 'calls.txt')) } else { @() }
    return @{ Code = $code; Text = (@($out | ForEach-Object { [string]$_ }) -join "`n"); Calls = $calls; Posts = @($calls | Where-Object { $_ -match 'statuses/' }) }
}
# A pull request that is BEHIND: the branch as it was approved, and what "Update branch" will turn it into.
function New-Behind([string]$name, [string[]]$statuses, [scriptblock]$after = $null) {
    SG checkout --quiet -f -B main base
    SG push --quiet -f origin main
    SG checkout --quiet -B $name base
    SWrite 'code.txt' @('one', 'two', 'three', 'four', 'five by the pr', 'six', 'seven')
    SCommit $name
    $old = SHead $name
    SG push --quiet -f origin $name
    SG checkout --quiet main
    SWrite 'code.txt' @('one', 'two', 'three by main', 'four', 'five', 'six', 'seven')
    SCommit 'main'
    SG push --quiet origin main
    SG checkout --quiet $name
    SG merge --quiet --no-edit main
    if ($after) { & $after; SG add -A; SG commit --quiet --amend --no-edit }
    $new = SHead $name
    SG push --quiet origin "$($new):refs/heads/next-$name"
    $state = @{ head = $old; next = $new; name = $name; statuses = @($statuses | ForEach-Object { $p = $_ -split '=', 2; @{ context = $p[0]; state = $p[1]; description = 'ok' } }) }
    [IO.File]::WriteAllText((Join-Path $work 'state.json'), ($state | ConvertTo-Json -Depth 5))
}

try {
    [IO.File]::WriteAllText((Join-Path $work 'gh.cmd'), "@echo off`r`npython -X utf8 `"%~dp0gh.py`" %*`r`nexit /b %errorlevel%`r`n")
    [IO.File]::WriteAllText((Join-Path $work 'gh.py'), @'
import json, os, sys
here = os.path.dirname(os.path.abspath(__file__))
a = sys.argv[1:]
with open(os.path.join(here, "calls.txt"), "a", encoding="utf-8") as f:
    f.write(" ".join(a) + "\n")
path = os.path.join(here, "state.json")
s = json.load(open(path, encoding="utf-8-sig"))
if a[:2] == ["repo", "view"]:
    print(json.dumps({"nameWithOwner": "nobody/nothing"}))
elif a[:2] == ["pr", "list"]:
    print(json.dumps([{"number": 1, "headRefOid": s["head"], "headRefName": s["name"], "isDraft": False, "isCrossRepository": False, "title": "t"}]))
elif a[:2] == ["pr", "view"]:
    print(json.dumps({"mergeStateStatus": "BEHIND", "headRefOid": s["head"]}))
elif a[:2] == ["pr", "update-branch"]:
    s["head"] = s["next"]
    json.dump(s, open(path, "w", encoding="utf-8"))
elif a[0] == "api" and a[1].endswith("/status"):
    print(json.dumps({"statuses": s["statuses"]}))
'@)
    git init --quiet --bare --initial-branch=main $bare 2>$null | Out-Null
    SG init --quiet --initial-branch=main
    SG config user.email test@example.invalid
    SG config user.name Test
    SG config core.autocrlf false
    SG remote add origin $bare
    foreach ($file in 'design-sperre.lib.ps1', 'pr-nachziehen.lib.ps1', 'pr-nachziehen.ps1', 'temp-umlenken.ps1') {
        Copy-Item -LiteralPath (Join-Path $PSScriptRoot $file) -Destination (Join-Path $clone "tools/$file")
    }
    SWrite '.gitignore' @('tmp/')
    SWrite 'code.txt' @('one', 'two', 'three', 'four', 'five', 'six', 'seven')
    SCommit 'base'
    SG tag base
    $env:PATH = "$work;$oldPath"

    New-Behind 'near' @('review=success', 'tester=success')
    $r = Run-Tool @()
    Check 'S1 main changed a neighbouring line -> the script carries review and tester' ($r.Code -eq 0 -and $r.Posts.Count -eq 2 -and $r.Text -match 'lines next to them changed')
    New-Behind 'moved' @('review=success', 'tester=success') { SWrite 'code.txt' @('one', 'five by the pr', 'two', 'three by main', 'four', 'six', 'seven') }
    $r = Run-Tool @()
    Check 'S2 own line moved in the update -> no status is set' ($r.Code -eq 0 -and $r.Posts.Count -eq 0 -and $r.Text -match 'NOT carried over')
    New-Behind 'half' @('review=failure')
    $r = Run-Tool @()
    Check 'S3 only what the old commit had is set, with its state' ($r.Posts.Count -eq 1 -and $r.Posts[0] -match 'state=failure' -and $r.Posts[0] -match 'context=review')
    New-Behind 'switch' @('review=success', 'tester=success')
    $remote = @(git -C $bare for-each-ref) -join ';'
    foreach ($bad in @(, @('-WhatIf')) + @(, @('-Number', '1', '-Confirm')) + @(, @('1', 'DryRun')) + @(, @('-DryRun', '-Verbose'))) {
        $r = Run-Tool $bad
        Check "S4 unknown argument ($bad) -> stops before anything" ($r.Code -eq 1 -and $r.Calls.Count -eq 0 -and $r.Text -match 'Unknown argument' -and (@(git -C $bare for-each-ref) -join ';') -eq $remote)
    }
    $r = Run-Tool @('-Number', '1', '-DryRun')
    Check 'S5 the known switches still work, a dry run changes nothing' ($r.Code -eq 0 -and $r.Text -match 'would update' -and @($r.Calls | Where-Object { $_ -match 'update-branch|statuses/' }).Count -eq 0)
}
catch { "FAIL  unexpected error: $_ $($_.InvocationInfo.PositionMessage)"; $script:failed++ }
finally {
    $env:PATH = $oldPath
    Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue
}

