# --- Own lines in *.md, three lines of context everywhere else (issue #1724) ----------
# What the script compares is Get-PullRequestPatchId -DocsByOwnLines. Every case starts
# from the same base; New-Case merges main into the pull request's branch.

$own = Join-Path ([IO.Path]::GetTempPath()) ("pr-nachziehen-" + [Guid]::NewGuid().ToString('N'))
$latin1 = [Text.Encoding]::GetEncoding(28591)

function OG { git -C $own @args 2>$null | Out-Null }
function OHead([string]$ref) { (git -C $own rev-parse $ref).Trim() }
function OSave([string]$file, [string[]]$lines) { [IO.File]::WriteAllBytes((Join-Path $own $file), $latin1.GetBytes(($lines -join "`n") + "`n")) }
# Changes the lines of a file: $change gets them as a list.
function OEdit([string]$file, [scriptblock]$change) {
    $lines = New-Object 'System.Collections.Generic.List[string]'
    foreach ($line in $latin1.GetString([IO.File]::ReadAllBytes((Join-Path $own $file))).TrimEnd("`n") -split "`n") { $lines.Add($line) }
    & $change $lines
    OSave $file $lines.ToArray()
}
function OCommit([string]$message) { OG add -A; OG commit --quiet --allow-empty -m $message }
# The line number (from 0) of the first line that reads $text apart from the spaces around it.
function At($lines, [string]$text) {
    for ($i = 0; $i -lt $lines.Count; $i++) { if ($lines[$i].Trim() -ceq $text) { return $i } }
    throw "no line '$text'"
}
# Replaces the first line that reads $old, keeping its indentation.
function Swap([string]$file, [string]$old, [string]$new) {
    OEdit $file { param($l) $i = At $l $old; $l[$i] = ($l[$i] -replace '^(\s*).*$', '$1') + $new }
}
function Add-After([string]$file, [string]$anchor, [string[]]$more) {
    OEdit $file { param($l) $l.InsertRange((At $l $anchor) + 1, $more) }
}

# Branch "pr" with the change $pr, main with $main, then main merged into the branch.
# $after changes the merge commit by hand.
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
function OSame($case, [switch]$Strict) {
    $old = Get-PullRequestPatchId -Base main -Head $case.Old -Repository $own -DocsByOwnLines:(-not $Strict)
    return $old -and $old -eq (Get-PullRequestPatchId -Base main -Head $case.New -Repository $own -DocsByOwnLines:(-not $Strict))
}
function Keeps([string]$name, $case) { Check "$name -> approvals stay" ($case.Clean -and (OSame $case)) }
function Drops([string]$name, $case) { Check "$name -> approvals go" ($case.Clean -and -not (OSame $case)) }

try {
    foreach ($dir in 'src', 'docs') { New-Item -ItemType Directory -Path (Join-Path $own $dir) -Force | Out-Null }
    OG init --quiet --initial-branch=main
    OG config user.email test@example.invalid
    OG config user.name Test
    OG config core.autocrlf false
    OSave 'docs/liste.md' @('# Liste', '', '## Kampf', '', '| Nr | Was |', '|---|---|', '| 1 | a |', '| 2 | b |', '| 3 | c |', '| 4 | d |', '| 5 | e |', '', '## Beute', '', 'Text one.', 'Text two.', 'Text three.')
    OSave 'src/code.cs' @('var a = 1;', 'var b = 2;', 'var c = 3;', 'var d = 4;', 'var e = 5;', 'var f = 6;', 'var g = 7;', 'var h = 8;', 'var i = 9;', 'var j = 10;')
    OSave 'src/go.py' @('def go():', '    if ready:', '        prep()', '        fire()', '    done()')
    OSave 'src/each.cs' @('void A()', '{', '    foreach (var foe in foes)', '        if (foe.Alive)', '            Hit(foe);', '    Done();', '}')
    OSave 'src/brace.cs' @('void A()', '{', '    if (ready)', '    {', '        prep();', '        fire();', '    }', '    done();', '}')
    OSave 'src/load.ps1' @('if ($ready) {', '    Load', '    Fire', '} else {', '    Wait', '}')
    OSave 'src/ci.yml' @('jobs:', '  build:', '    runs-on: a', '    timeout: 5')
    OSave 'src/guard.cs' @('void A()', '{', '    if (dead)', '        return;', '    var c = 3;', '}')
    OSave 'src/else.cs' @('void A()', '{', '    if (calm)', '        Rest();', '}')
    OCommit 'base'
    OG tag base

    $elsewhere = { Swap 'src/code.cs' 'var j = 10;' 'var j = 100;' }

    # Markdown: only the own lines and where they stand count.
    $row = { Add-After 'docs/liste.md' '| 5 | e |' @('| 6 | f |') }
    $near = { Add-After 'docs/liste.md' '| 4 | d |' @('| 7 | g |') }
    $case = New-Case $row { Swap 'docs/liste.md' '| 4 | d |' '| 4 | dd |' }
    Keeps 'K1 main changed a neighbouring line in a .md file' $case
    Check 'K1b ... which the fingerprint with three lines of context would have lost' (-not (OSame $case -Strict))
    Keeps 'K2 main added a row right above the own one' (New-Case $row $near)
    Drops 'E1 own line changed' (New-Case $row $near { Swap 'docs/liste.md' '| 6 | f |' '| 6 | x |' })
    Drops 'E2 own line removed' (New-Case { & $row; Swap 'docs/liste.md' 'Text two.' 'Text 2.' } $near { OEdit 'docs/liste.md' { param($l) $l.RemoveAt((At $l '| 6 | f |')) } })
    Drops 'E3 own line doubled' (New-Case $row $near { Add-After 'docs/liste.md' '| 6 | f |' @('| 6 | f |') })
    Drops 'E4 own line moved under another heading' (New-Case $row $near { OEdit 'docs/liste.md' { param($l) $l.RemoveAt((At $l '| 6 | f |')); $l.Add('| 6 | f |') } })
    Drops 'E5 two own lines in another order' (New-Case { Add-After 'docs/liste.md' '| 5 | e |' @('| 8 | x |', '| 9 | y |') } $near {
            OEdit 'docs/liste.md' { param($l) $i = At $l '| 8 | x |'; $l[$i] = '| 9 | y |'; $l[$i + 1] = '| 8 | x |' } })
    Drops 'E6 main put a new heading above the own line' (New-Case $row { Add-After 'docs/liste.md' '| 2 | b |' @('', '## Neu', '') })
    Drops 'E7 main put the own line into a code block' (New-Case { Swap 'docs/liste.md' 'Text two.' 'Text 2.' } {
            Add-After 'docs/liste.md' '## Beute' @('```'); OEdit 'docs/liste.md' { param($l) $l.Add('```') } })

    # Every other file: as before, the lines next to the own ones count.
    $five = { Swap 'src/code.cs' 'var e = 5;' 'var e = 50;' }
    Drops 'C1 main changed a neighbouring line in a code file' (New-Case $five { Swap 'src/code.cs' 'var c = 3;' 'var c = 30;' })
    Keeps 'C2 main changed the same code file far away' (New-Case $five $elsewhere)

    # The cases from the review of PR 1725: the same own lines, but they mean something else.
    Drops 'R2 Python: the "if" above a block that reaches out of it' (New-Case {
            Swap 'src/go.py' 'fire()' 'fire(2)'; Swap 'src/go.py' 'done()' 'done(2)' } { Swap 'src/go.py' 'if ready:' 'if not ready:' })
    Drops 'R3 C# without braces: the loop above the own lines' (New-Case {
            Swap 'src/each.cs' 'Hit(foe);' 'Hit(foe, 2);'; Swap 'src/each.cs' 'Done();' 'Done(2);' } { Swap 'src/each.cs' 'foreach (var foe in foes)' 'foreach (var foe in others)' })
    Drops 'R4 C#: the block replaces the closing brace' (New-Case {
            OEdit 'src/brace.cs' { param($l) $i = At $l 'fire();'; $l.RemoveRange($i, 3); $l.InsertRange($i, [string[]]@('        fire(2);', '        done(2);', '    }')) } } {
            Swap 'src/brace.cs' 'if (ready)' 'if (!ready)' })
    Drops 'R5 PowerShell: else becomes elseif under a changed "if"' (New-Case {
            Swap 'src/load.ps1' 'Fire' 'Fire 2'; Swap 'src/load.ps1' '} else {' '} elseif ($late) {' } { Swap 'src/load.ps1' 'if ($ready) {' 'if (-not $ready) {' })
    Drops 'R6 YAML: main renamed the key' (New-Case { Swap 'src/ci.yml' 'timeout: 5' 'timeout: 10' } { Swap 'src/ci.yml' 'build:' 'release:' })
    Drops 'R7 guard on two lines: main turned the condition round' (New-Case { Add-After 'src/guard.cs' 'var c = 3;' @('    Hit();') } {
            Swap 'src/guard.cs' 'if (dead)' 'if (!dead)' })
    Drops 'R8 own "else": main turned the condition of its "if" round' (New-Case { Add-After 'src/else.cs' 'Rest();' @('    else', '        Hide();') } {
            Swap 'src/else.cs' 'if (calm)' 'if (!calm)' })
}
catch { "FAIL  unexpected error: $_ $($_.InvocationInfo.PositionMessage)"; $script:failed++ }
finally { Remove-Item -LiteralPath $own -Recurse -Force -ErrorAction SilentlyContinue }

# --- The script itself, against an invented GitHub (issue #1724) ----------------------
# A stand-in gh in front of the PATH writes every call down; GitHub is never touched.

$work = Join-Path ([IO.Path]::GetTempPath()) ("pr-nachziehen-" + [Guid]::NewGuid().ToString('N'))
$clone = Join-Path $work 'clone'; $bare = Join-Path $work 'origin.git'
$view = 'src/SilverAndAsh.Game/Rendering/View.cs'
$oldPath = $env:PATH

function SG { git -C $clone @args 2>$null | Out-Null }
function SHead([string]$ref) { (git -C $clone rev-parse $ref).Trim() }
function SWrite([string]$file, [string[]]$lines) { [IO.File]::WriteAllText((Join-Path $clone $file), (($lines -join "`n") + "`n")) }
function SSwap([string]$file, [string]$old, [string]$new) {
    SWrite $file @([IO.File]::ReadAllText((Join-Path $clone $file)).TrimEnd("`n") -split "`n" | ForEach-Object { if ($_ -ceq $old) { $new } else { $_ } })
}
function Run-Tool([string[]]$more) {
    $ErrorActionPreference = 'Continue'
    Remove-Item -LiteralPath (Join-Path $work 'calls.txt') -Force -ErrorAction SilentlyContinue
    $out = & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $clone 'tools/pr-nachziehen.ps1') @more 2>&1
    $code = $LASTEXITCODE
    $calls = if (Test-Path -LiteralPath (Join-Path $work 'calls.txt')) { @(Get-Content -LiteralPath (Join-Path $work 'calls.txt')) } else { @() }
    return @{ Code = $code; Text = (@($out | ForEach-Object { [string]$_ }) -join "`n"); Calls = $calls; Posts = @($calls | Where-Object { $_ -match 'statuses/' }) }
}
# A pull request that is BEHIND: the branch as it was approved ($pr), and what "Update branch"
# will turn it into after $main. $statuses: "context=state" or "context=state=description".
function New-Behind([string]$name, [string[]]$statuses, [scriptblock]$pr, [scriptblock]$main) {
    SG checkout --quiet -f -B main base
    SG push --quiet -f origin main
    SG checkout --quiet -B $name base
    & $pr; SG add -A; SG commit --quiet -m $name
    $old = SHead $name
    SG push --quiet -f origin $name
    SG checkout --quiet main
    & $main; SG add -A; SG commit --quiet -m main
    SG push --quiet origin main
    SG checkout --quiet $name
    SG merge --quiet --no-edit main
    SG push --quiet origin "$(SHead $name):refs/heads/next-$name"
    $list = @($statuses | ForEach-Object { $p = $_ -split '=', 3; @{ context = $p[0]; state = $p[1]; description = $(if ($p.Count -gt 2) { $p[2] } else { 'ok' }) } })
    $state = @{ head = $old; next = (SHead $name); name = $name; statuses = $list }
    [IO.File]::WriteAllText((Join-Path $work 'state.json'), ($state | ConvertTo-Json -Depth 5))
}
# Which of review, tester and design the run set, in that order.
function Get-Set($run) { return (@($run.Posts | ForEach-Object { if ($_ -match 'context=(\w+)') { $Matches[1] } }) -join ',') }

try {
    foreach ($dir in 'tools', 'docs', (Split-Path $view)) { New-Item -ItemType Directory -Path (Join-Path $clone $dir) -Force | Out-Null }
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
    SWrite 'docs/notes.md' @('# Notes', '', 'one', 'two', 'three', 'four')
    SWrite 'code.txt' @('one', 'two', 'three', 'four', 'five', 'six', 'seven', 'eight')
    SWrite $view @('var glow = 1f;', 'var size = 2f;', 'Sprite(x, size * glow);', 'var a = 1;', 'var b = 2;', 'var c = 3;', 'var d = 4;', 'var e = 5;')
    SG add -A; SG commit --quiet -m base
    SG tag base
    $env:PATH = "$work;$oldPath"

    $all = 'review=success', 'tester=success', 'design=success'
    $blind = 'review=success=unsichtbar: nothing to see', 'tester=success', 'design=success'
    $note = { SSwap 'docs/notes.md' 'three' 'three by the pr' }
    $noteNear = { SSwap 'docs/notes.md' 'one' 'one by main' }
    $faint = { SSwap $view 'Sprite(x, size * glow);' 'Sprite(x, size);' }
    $far = { SSwap 'code.txt' 'eight' 'eight by main' }

    New-Behind 'md' $all $note $noteNear
    $r = Run-Tool @()
    Check 'S1 main changed a neighbouring line in a .md file -> the script carries all three' ($r.Code -eq 0 -and (Get-Set $r) -ceq 'review,tester,design' -and $r.Text -match 'lines next to them changed')
    New-Behind 'code' $all { SSwap 'code.txt' 'five' 'five by the pr' } { SSwap 'code.txt' 'three' 'three by main' }
    $r = Run-Tool @()
    Check 'S2 main changed a neighbouring line in another file -> no status is set' ($r.Code -eq 0 -and $r.Posts.Count -eq 0 -and $r.Text -match 'NOT carried over')
    New-Behind 'glow' $blind $faint { SSwap $view 'var glow = 1f;' 'var glow = 0.5f;' }
    $r = Run-Tool @()
    Check 'S3 review case: the invisible change became visible -> no status is set' ($r.Code -eq 0 -and $r.Posts.Count -eq 0 -and $r.Text -match 'NOT carried over')
    New-Behind 'blind' $blind { & $faint; & $note } $noteNear
    $r = Run-Tool @()
    Check 'S4 "unsichtbar:" and a neighbour changed in a .md file -> only tester goes along' ($r.Code -eq 0 -and (Get-Set $r) -ceq 'tester' -and $r.Text -match 'review NOT carried over' -and $r.Text -match 'design NOT carried over')
    New-Behind 'still' $blind { & $faint; & $note } $far
    $r = Run-Tool @()
    Check 'S5 "unsichtbar:" and nothing changed next to the own lines -> it goes along' ($r.Code -eq 0 -and (Get-Set $r) -ceq 'review,tester,design' -and @($r.Posts | Where-Object { $_ -match 'description=unsichtbar: ' }).Count -eq 1)
    New-Behind 'half' @('review=failure') $note $far
    $r = Run-Tool @()
    Check 'S6 only what the old commit had is set, with its state' ($r.Posts.Count -eq 1 -and $r.Posts[0] -match 'state=failure' -and $r.Posts[0] -match 'context=review')
    New-Behind 'switch' $all $note $far
    $remote = @(git -C $bare for-each-ref) -join ';'
    foreach ($bad in @(, @('-WhatIf')) + @(, @('-Number', '1', '-Confirm')) + @(, @('1', 'DryRun')) + @(, @('-DryRun', '-Verbose'))) {
        $r = Run-Tool $bad
        Check "S7 unknown argument ($bad) -> stops before anything" ($r.Code -eq 1 -and $r.Calls.Count -eq 0 -and $r.Text -match 'Unknown argument' -and (@(git -C $bare for-each-ref) -join ';') -eq $remote)
    }
    $r = Run-Tool @('-Number', '1', '-DryRun')
    Check 'S8 the known switches still work, a dry run changes nothing' ($r.Code -eq 0 -and $r.Text -match 'would update' -and @($r.Calls | Where-Object { $_ -match 'update-branch|statuses/' }).Count -eq 0)
}
catch { "FAIL  unexpected error: $_ $($_.InvocationInfo.PositionMessage)"; $script:failed++ }
finally {
    $env:PATH = $oldPath
    Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue
}

