# Test for tools/pruefordner-aufraeumen.ps1 and tools/leere-temp-ordner.ps1. Everything happens in a throwaway folder
# under %TEMP%; gh is always a dummy, so no network and no real pull request is involved. Both scripts only ever get
# folders inside that throwaway folder (-Root, -TempPfad).
#   Part A: dummies for gh and git (merged, open, no number; name rules, aborted removal).
#   Part B: real git on invented repositories (dirty, unpushed, locked, bare, links, short names, aborted removal,
#           -Root checks).
#   Part C: single pictures, free space warning, empty folders of dotnet.
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\pruefordner-aufraeumen.tests.ps1
#
# -Skript and -Leere point to other copies of the scripts (counter-check: break a check in the copy, a case must turn
# red); ordner-loeschen.lib.ps1 has to lie next to the copy.
# Exit 0 = all cases pass. Keep this file ASCII-only.
param([string]$Skript, [string]$Leere)
. (Join-Path $PSScriptRoot 'temp-umlenken.ps1')   # temp files go to tmp\t of this worktree (#1563)
$ErrorActionPreference = 'Stop'
if (-not $Skript) { $Skript = Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) 'pruefordner-aufraeumen.ps1' }
$Skript = (Resolve-Path -LiteralPath $Skript).ProviderPath
if (-not $Leere) { $Leere = Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) 'leere-temp-ordner.ps1' }
$Leere = (Resolve-Path -LiteralPath $Leere).ProviderPath
$work = Join-Path ([IO.Path]::GetFullPath([IO.Path]::GetTempPath())) ('pa-' + [guid]::NewGuid().ToString('N').Substring(0, 8))
$script:failed = 0
$script:text = ''
function Check([string]$name, [bool]$ok) { if ($ok) { "ok   $name" } else { "FAIL $name"; $script:failed++ } }
function Line([string]$pattern) { [regex]::IsMatch($script:text, "(?m)^$pattern") }
function Invoke-File([string]$file, [string[]]$arguments) {
    $ErrorActionPreference = 'Continue'
    $out = @(& powershell -NoProfile -ExecutionPolicy Bypass -File $file @arguments 2>&1 | ForEach-Object { "$_" })
    $script:code = $LASTEXITCODE
    $script:text = $out -join "`n"
}
# Without -SchwelleGB no warning: a full drive on this machine must not send a case through the real temp folder.
function Invoke-Script([string[]]$arguments) {
    if ($arguments -notcontains '-SchwelleGB') { $arguments += '-SchwelleGB', '0' }
    # TEMP may lie in a locked working copy or a check folder (agent sessions): the script looks no further up.
    $arguments += '-ObenBis', $work
    Invoke-File $Skript $arguments
}
function New-Folder([string]$path) { [void][IO.Directory]::CreateDirectory($path) }
function New-File([string]$path, [string]$value = 'x') { New-Folder (Split-Path -Parent $path); [IO.File]::WriteAllText($path, $value) }
# %ComSpec%: another 'cmd' earlier in PATH (msys2) must not be picked up.
function New-Junction([string]$link, [string]$target) { & $env:ComSpec /c mklink /J $link $target | Out-Null }

function New-Dummy([string]$bin, [string]$name, [string]$body) {
    New-File (Join-Path $bin "$name-fake.ps1") $body
    New-File (Join-Path $bin "$name.cmd") "@powershell -NoProfile -ExecutionPolicy Bypass -File `"%~dp0$name-fake.ps1`" %*`r`n"
}
$ghFake = @'
Add-Content -LiteralPath $env:FAKE_LOG -Value ('gh ' + ($args -join ' '))
$n = "$($args[2])"
$state = $null
foreach ($pair in $env:FAKE_STATES -split ';') { $kv = $pair -split '='; if ($kv[0] -eq $n) { $state = $kv[1] } }
if (-not $state) { [Console]::Error.WriteLine("GraphQL: Could not resolve to a PullRequest with the number of $n."); exit 1 }
if ($state -eq 'GARBAGE') { 'no json'; exit 0 }
if ($state -eq 'OTHER') { '{"number":1,"state":"MERGED"}'; exit 0 }
'{"number":' + $n + ',"state":"' + $state + '"}'
exit 0
'@
$gitFake = @'
Add-Content -LiteralPath $env:FAKE_LOG -Value ('git ' + ($args -join ' '))
$line = $args -join ' '
if ($line -like '*rev-parse --show-toplevel*') { $args[1].Replace('\', '/') }
elseif ($line -like '*status --porcelain*') {
    # The folder name says how 'git status' goes wrong.
    if ($args[1] -like '*-fails*') { [Console]::Error.WriteLine('fatal: index file corrupt'); exit 128 }
    if ($args[1] -like '*-couldnot*') { [Console]::Error.WriteLine("warning: could not open directory 'x/'") }
    if ($args[1] -like '*-denied*') { [Console]::Error.WriteLine('error: x: Permission denied') }
    if ($args[1] -like '*-toolong*') { [Console]::Error.WriteLine('warning: x: Filename too long') }
}
elseif ($line -like '*rev-list*') { '0' }
elseif ($line -like '*rev-parse --git-common-dir*') { $env:FAKE_COMMON }
elseif ($line -like '*worktree list*') { "worktree $env:FAKE_MAIN"; foreach ($copy in $env:FAKE_COPY -split ';') { ''; "worktree $copy" } }
elseif ($line -like '*worktree remove*') {
    $dir = $args[$args.Count - 1]
    if ($env:FAKE_FAIL_REMOVE) {
        # Like git with a file held open: '.git' is already gone, the rest stays.
        [IO.File]::Delete((Join-Path $dir '.git'))
        [Console]::Error.WriteLine("error: failed to delete '$dir'"); exit 1
    }
    [IO.Directory]::Delete($dir, $true)
}
exit 0
'@

$oldPath = $env:PATH
$variables = 'PATH', 'FAKE_LOG', 'FAKE_STATES', 'FAKE_COMMON', 'FAKE_MAIN', 'FAKE_COPY', 'FAKE_FAIL_REMOVE', 'GIT_CONFIG_GLOBAL', 'GIT_CONFIG_NOSYSTEM', 'GIT_DIR'
$saved = @{}
foreach ($v in $variables) { $saved[$v] = [Environment]::GetEnvironmentVariable($v) }
$drive = $null
$held = $null
try {
    # ---------- Part A: dummies for gh and git ----------
    $a = Join-Path $work 'a'; $root = Join-Path $a 'root'; $bin = Join-Path $a 'bin'
    New-Dummy $bin 'gh' $ghFake
    New-Dummy $bin 'git' $gitFake
    $env:PATH = "$bin;$oldPath"
    $env:FAKE_LOG = Join-Path $a 'calls.log'
    $env:FAKE_STATES = '101=MERGED;202=OPEN;303=CLOSED;505=GARBAGE;606=OTHER'
    $env:FAKE_COMMON = Join-Path $a 'common'
    $env:FAKE_MAIN = Join-Path $a 'main'
    $env:FAKE_COPY = (Join-Path $root 'tester-101\wt') + ';' + (Join-Path $root 'rev202-neu\wt')
    New-Folder $env:FAKE_COMMON
    New-File (Join-Path $root 'tester-101\wt\.git') 'gitdir: dummy'
    New-File (Join-Path $root 'tester-101\big.bin') ('x' * 2MB)
    New-File (Join-Path $root 'rev202-neu\wt\.git') 'gitdir: dummy'
    New-File (Join-Path $root 'rev202-neu\result.txt')
    New-File (Join-Path $root 'notizen\a.txt')
    New-File (Join-Path $root 'rev-303\a.txt')
    foreach ($n in 'tester-404', 'tester-505', 'tester-606') { New-File (Join-Path $root "$n\a.txt") }
    New-File (Join-Path $root 'file-101.txt')

    Invoke-Script @('-Root', $root, '-DryRun')
    Check 'dry run: exit 0' ($script:code -eq 0)
    Check 'dry run: merged folder listed' (Line 'w.rde l.schen\s+tester-101\s+PR #101 MERGED')
    Check 'dry run: nothing deleted' ((Test-Path "$root\tester-101\big.bin") -and (Test-Path "$root\rev-303\a.txt"))
    Check 'dry run: no worktree remove or prune' (-not (Select-String -LiteralPath $env:FAKE_LOG -Pattern 'worktree (remove|prune)' -Quiet))
    Check 'dry run: says how much would be freed' (Line 'Probelauf.*Frei w.rden: 2\.0 MB')

    [IO.File]::Delete($env:FAKE_LOG)
    Invoke-Script @('-Root', $root)
    $calls = @(Get-Content -LiteralPath $env:FAKE_LOG)
    Check 'run: exit 0' ($script:code -eq 0)
    Check 'merged: folder deleted' (-not (Test-Path "$root\tester-101"))
    Check 'merged: line says deleted and why' (Line 'gel.scht\s+tester-101\s+PR #101 MERGED')
    $remove = -1; $prune = -1
    for ($i = 0; $i -lt $calls.Count; $i++) {
        if ($calls[$i] -like '*worktree remove*tester-101\wt') { $remove = $i }
        if ($calls[$i] -like '*worktree prune') { $prune = $i }
    }
    Check 'merged: worktree remove, then prune' ($remove -ge 0 -and $prune -gt $remove)
    Check 'closed: folder deleted' ((-not (Test-Path "$root\rev-303")) -and (Line 'gel.scht\s+rev-303\s+PR #303 CLOSED'))
    Check 'open: folder and files stay' ((Test-Path "$root\rev202-neu\result.txt") -and (Test-Path "$root\rev202-neu\wt\.git"))
    Check 'open: reported as kept' (Line 'behalten\s+rev202-neu\s+PR #202 ist OPEN')
    Check 'open: git is never asked' (-not ($calls -like 'git *rev202*'))
    Check 'no number: folder stays, counted in one line' ((Test-Path "$root\notizen\a.txt") -and (Line 'behalten\s+1 Ordner ohne Pr.fordner-Namen') -and -not (Line '\S+\s+notizen\s'))
    Check 'no number: gh asked only for the numbered folders' (@($calls -like 'gh *').Count -eq 6)
    Check 'unknown number: stays' ((Test-Path "$root\tester-404\a.txt") -and (Line 'behalten\s+tester-404\s+PR #404: gh fehlgeschlagen'))
    Check 'unreadable answer: stays' ((Test-Path "$root\tester-505\a.txt") -and (Line 'behalten\s+tester-505\s+PR #505: Antwort'))
    Check 'answer for another number: stays' ((Test-Path "$root\tester-606\a.txt") -and (Line 'behalten\s+tester-606\s+PR #606: Antwort'))
    Check 'gh gets the default repository' ([bool]($calls -like 'gh pr view 101 --repo flubby2222/silver-and-ash --json number,state'))
    Check 'no --force anywhere' (-not ($calls -like '*--force*'))
    Check 'files directly in -Root are left alone' (Test-Path "$root\file-101.txt")
    Check 'freed megabytes at the end' (Line 'Frei geworden: 2\.0 MB')

    # Names that must not count as a check folder; every number in them is "merged".
    $names = 'frame-0001', 'shots2', '2026-12-22', 'rev101-2026-12-22', 'tester-101-202', 'v2-tester-101', 'a3f101c',
        'run20261222', '909', 'foto-1080', 't1343', 'scratch-1370', 'agent-a322bc43bf40f76e8',
        'agent-ac2569a9cf18d1d33', 'tester-101-weitere-runde', 'rev101xyz', 'prev-101',
        'c-1384', 'p-1146', 'x1384', 'cr1384', 'c99', 'foto1345', 'pc1146', 'r1374-weitere-runde'
    $checkNames = 'tester-707b', 'rev808-neu2', 'te-710', 'rv711', 'wt-rev712', 'review-713', 'rev714d', 'tester-715r2',
        'rev-1200', 'tester-1080'
    # Short names without git: picture sizes look the same, so they are reported and never removed.
    $shortNames = 'c1384', 'p1146', 'r1374g', 'fotos1345', 'p1366', 'fotos-1366', 'p720', 'p1080', 'fotos-2026'
    $root = Join-Path $a 'names'
    foreach ($n in $names + $checkNames + $shortNames) { New-File (Join-Path $root "$n\a.txt") }
    $numbers = '1', '2', '101', '202', '322', '909', '1080', '1343', '1345', '1370', '2026', '2569', '20261222',
        '707', '808', '710', '711', '712', '713', '714', '715', '99', '1146', '1366', '1374', '1384', '720', '1200'
    $env:FAKE_STATES = ($numbers | ForEach-Object { "$_=MERGED" }) -join ';'
    Invoke-Script @('-Root', $root, '-DryRun')
    foreach ($n in $shortNames) {
        Check "short name '$n' without git, -DryRun: reported, not offered" ((Line "behalten\s+$n\s+PR #[0-9]+ MERGED, Kurzname ohne git: nur gemeldet \(0\.0 MB\)") -and -not (Line "w.rde l.schen\s+$n\s"))
    }
    Invoke-Script @('-Root', $root, '-Repo', 'someone/else')
    foreach ($n in $names) { Check "name '$n': stays, no line of its own" ((Test-Path "$root\$n\a.txt") -and -not (Line "\S+\s+$n\s")) }
    Check 'names: the foreign folders are counted in one line' (Line "behalten\s+$($names.Count) Ordner ohne Pr.fordner-Namen")
    foreach ($n in $checkNames) { Check "name '$n': recognised" (-not (Test-Path "$root\$n")) }
    foreach ($n in $shortNames) {
        Check "short name '$n' without git: stays, reported" ((Test-Path "$root\$n\a.txt") -and (Line "behalten\s+$n\s.*Kurzname ohne git"))
    }
    Check '-Repo reaches gh' ([bool](@(Get-Content -LiteralPath $env:FAKE_LOG) -like 'gh pr view 707 --repo someone/else *'))

    # Agent working copies are called agent-a<16 hex>: none of them may yield a number, so gh is never asked.
    $random = New-Object Random 1375
    $root = Join-Path $a 'agents'
    $agents = @(1..500 | ForEach-Object { 'agent-a' + (-join (1..16 | ForEach-Object { '{0:x}' -f $random.Next(16) })) })
    foreach ($n in $agents) { New-Folder (Join-Path $root $n) }
    Check 'agents: the sample holds names with a number right after the letters' (@($agents -match '^agent-a[1-9][0-9]{2,4}[a-f]').Count -ge 5)
    [IO.File]::Delete($env:FAKE_LOG)
    Invoke-Script @('-Root', $root)
    Check 'agents: gh is never asked' (-not (Test-Path -LiteralPath $env:FAKE_LOG))
    Check 'agents: all 500 stay' (@(Get-ChildItem -LiteralPath $root -Directory).Count -eq $agents.Count)
    Check 'agents: one line for all of them' ((Line "behalten\s+$($agents.Count) Ordner ohne") -and -not (Line '\S+\s+agent-a'))

    # A removal that stops half way: the next run must not delete the rest unchecked.
    $root = Join-Path $a 'abort'
    New-File (Join-Path $root 'tester-101\wt\.git') 'gitdir: dummy'
    New-File (Join-Path $root 'tester-101\wt\rest.txt')
    $env:FAKE_STATES = '101=MERGED'
    $env:FAKE_COPY = Join-Path $root 'tester-101\wt'
    $env:FAKE_FAIL_REMOVE = '1'
    Invoke-Script @('-Root', $root)
    Check 'abort: exit 2, reported' ($script:code -eq 2 -and (Line 'Fehler\s+tester-101\s.*worktree remove fehlgeschlagen'))
    $env:FAKE_FAIL_REMOVE = $null
    Invoke-Script @('-Root', $root)
    Check 'abort: second run keeps the rest' ((Test-Path "$root\tester-101\wt\rest.txt") -and (Line 'behalten\s+tester-101\s.*abgebrochen'))
    [IO.File]::Delete("$root\tester-101.loeschen-abgebrochen")
    Invoke-Script @('-Root', $root)
    Check 'abort: without the marker the folder goes' (-not (Test-Path "$root\tester-101"))

    # 'git status' fails or cannot see everything: the folder stays. The fifth one proves that the setup would delete.
    $root = Join-Path $a 'status'
    $kinds = 'fails', 'couldnot', 'denied', 'toolong', 'fine'
    foreach ($k in $kinds) { New-File (Join-Path $root "tester-101-$k\wt\.git") 'gitdir: dummy' }
    $env:FAKE_COPY = @($kinds | ForEach-Object { Join-Path $root "tester-101-$_\wt" }) -join ';'
    Invoke-Script @('-Root', $root)
    Check 'status: the control folder goes' (-not (Test-Path "$root\tester-101-fine"))
    Check 'status: git status fails: stays' ((Test-Path "$root\tester-101-fails\wt\.git") -and (Line 'behalten\s+tester-101-fails\s.*git status fehlgeschlagen'))
    foreach ($k in 'couldnot', 'denied', 'toolong') {
        Check "status: git status incomplete ($k): stays" ((Test-Path "$root\tester-101-$k\wt\.git") -and (Line "behalten\s+tester-101-$k\s.*git status unvollst"))
    }

    # ---------- Part B: real git, gh still a dummy ----------
    $b = Join-Path $work 'b'; $bin = Join-Path $b 'bin'
    New-Dummy $bin 'gh' $ghFake
    $env:PATH = "$bin;$oldPath"
    $env:FAKE_LOG = Join-Path $b 'calls.log'
    $env:FAKE_STATES = ((101..115 + 117..122 + 1146, 1347, 1384, 1385 + 1401..1408 | ForEach-Object { "$_=MERGED" }) -join ';') + ';116=OPEN'
    New-File (Join-Path $b 'gitconfig') ''
    $env:GIT_CONFIG_GLOBAL = Join-Path $b 'gitconfig'
    $env:GIT_CONFIG_NOSYSTEM = '1'
    $root = Join-Path $b 'root'; $main = Join-Path $b 'main'; $origin = Join-Path $b 'origin.git'; $outside = Join-Path $b 'outside'
    New-Folder $root
    New-File (Join-Path $outside 'precious.txt')
    $id = @('-c', 'user.name=test', '-c', 'user.email=test@example.invalid')
    $ErrorActionPreference = 'Continue'
    & git init -q --bare -b main $origin 2>&1 | Out-Null
    & git init -q -b main $main 2>&1 | Out-Null
    New-File (Join-Path $main '.gitignore') "ignored/`n"
    New-File (Join-Path $main 'a.txt') "one`n"
    & git -C $main add -A 2>&1 | Out-Null
    & git -C $main @id commit -q -m one 2>&1 | Out-Null
    & git -C $main remote add origin $origin 2>&1 | Out-Null
    & git -C $main push -q origin main 2>&1 | Out-Null
    function Add-Copy([string]$path) { $ErrorActionPreference = 'Continue'; & git -C $main worktree add -q --detach $path origin/main 2>&1 | Out-Null }
    function Add-Clone([string]$path) { $ErrorActionPreference = 'Continue'; & git clone -q $origin $path 2>&1 | Out-Null }

    Add-Copy "$root\rev-101"
    Add-Copy "$root\tester-102\wt"
    New-Folder "$root\tester-102\wt\ignored"
    New-Junction "$root\tester-102\wt\ignored\link" $outside
    Add-Copy "$root\tester-103\wt"
    New-File "$root\tester-103\wt\new.txt"
    Add-Copy "$root\tester-104\wt"
    New-File "$root\tester-104\wt\a.txt" "changed`n"
    Add-Copy "$root\tester-105\wt"
    & git -C "$root\tester-105\wt" @id commit -q --allow-empty -m local 2>&1 | Out-Null
    Add-Copy "$root\tester-106\wt"
    & git -C $main worktree lock "$root\tester-106\wt" 2>&1 | Out-Null
    Add-Copy "$root\tester-107\a"
    Add-Copy "$root\tester-107\b"
    New-File "$root\tester-107\b\new.txt"
    New-File "$root\tester-108\ro.txt"
    (Get-Item -LiteralPath "$root\tester-108\ro.txt").IsReadOnly = $true
    New-Junction "$root\tester-108\link" $outside
    New-Junction "$root\tester-109" $outside
    Add-Clone "$root\tester-110\klon"
    & git -C "$root\tester-110\klon" checkout -q -b side 2>&1 | Out-Null
    & git -C "$root\tester-110\klon" @id commit -q --allow-empty -m side 2>&1 | Out-Null
    & git -C "$root\tester-110\klon" checkout -q main 2>&1 | Out-Null
    Add-Clone "$root\tester-120\klon"
    New-File "$root\tester-120\klon\a.txt" "put away`n"
    & git -C "$root\tester-120\klon" @id stash -q 2>&1 | Out-Null
    Add-Clone "$root\tester-111\klon"
    Add-Clone "$root\tester-121\klon"
    Move-Item -LiteralPath "$root\tester-121\klon\.git" -Destination "$b\klon121-git"
    New-Junction "$root\tester-121\klon\.git" "$b\klon121-git"
    New-File "$root\tester-111\klon\ignored\one.log"
    New-File "$root\tester-111\klon\ignored\two.log"
    # Git folders below '.git' (submodules) are not bare repositories of their own.
    New-File "$root\tester-111\klon\.git\modules\sub\HEAD"
    New-Folder "$root\tester-111\klon\.git\modules\sub\objects"
    New-Folder "$root\tester-111\klon\.git\modules\sub\refs"
    Add-Clone "$root\tester-112\klon"
    & git -C "$root\tester-112\klon" worktree add -q --detach (Join-Path $b 'elsewhere') 2>&1 | Out-Null
    New-File "$root\tester-113\wt\.git" "gitdir: $b\nowhere`n"
    Add-Copy "$root\tester-114\wt"
    New-Folder "$root\tester-114\wt\ignored\broken\.git"
    Add-Copy "$b\source"
    New-Folder "$root\tester-115\copy"
    foreach ($f in '.git', '.gitignore', 'a.txt') { [IO.File]::Copy("$b\source\$f", "$root\tester-115\copy\$f") }
    Add-Copy "$root\tester-116\wt"
    & git clone -q --bare $origin "$root\tester-118\bare" 2>&1 | Out-Null
    $tree = & git -C "$root\tester-118\bare" rev-parse 'HEAD^{tree}'
    $local = & git -C "$root\tester-118\bare" @id commit-tree $tree -p HEAD -m local
    & git -C "$root\tester-118\bare" branch neu $local 2>&1 | Out-Null
    & git clone -q --bare $origin "$root\tester-119" 2>&1 | Out-Null
    Add-Clone "$root\c1384"
    Add-Clone "$root\p1146\klon"
    Add-Copy "$root\r1347\wt"
    Add-Clone "$root\c1385"
    New-File "$root\c1385\new.txt"
    $ErrorActionPreference = 'Stop'

    $env:GIT_DIR = Join-Path $main '.git'
    Invoke-Script @('-Root', $root)
    $env:GIT_DIR = $null
    $copies = @(& git -C $main worktree list --porcelain) -join "`n"
    function Listed([string]$relative) { $copies.Contains('worktree ' + "$root\$relative".Replace('\', '/') + "`n") }
    Check 'real: exit 0' ($script:code -eq 0)
    Check 'real: folder that is a working copy: deleted, deregistered' ((-not (Test-Path "$root\rev-101")) -and -not (Listed 'rev-101'))
    Check 'real: clean copy inside: deleted, deregistered' ((-not (Test-Path "$root\tester-102")) -and -not (Listed 'tester-102\wt'))
    Check 'real: untracked file: stays' ((Test-Path "$root\tester-103\wt\new.txt") -and (Listed 'tester-103\wt') -and (Line 'behalten\s+tester-103\s.*nicht committete'))
    Check 'real: modified file: stays' ((Test-Path "$root\tester-104\wt\a.txt") -and (Listed 'tester-104\wt') -and (Line 'behalten\s+tester-104\s.*nicht committete'))
    Check 'real: unpushed commit: stays' ((Listed 'tester-105\wt') -and (Line 'behalten\s+tester-105\s.*1 nicht gepushte Commits'))
    Check 'real: locked copy: stays' ((Listed 'tester-106\wt') -and (Line 'behalten\s+tester-106\s.*gesperrt'))
    Check 'real: one dirty copy keeps the clean one too' ((Listed 'tester-107\a') -and (Listed 'tester-107\b') -and (Test-Path "$root\tester-107\a\a.txt"))
    Check 'real: plain folder with read-only file and junction: deleted' (-not (Test-Path "$root\tester-108"))
    Check 'real: junction as folder: stays' ((Test-Path "$root\tester-109") -and (Line 'behalten\s+tester-109\s+Verkn.pfung'))
    Check 'real: junction targets untouched' (Test-Path "$outside\precious.txt")
    Check 'real: clone with unpushed side branch: stays' ((Test-Path "$root\tester-110\klon\a.txt") -and (Line 'behalten\s+tester-110\s.*nicht gepushte'))
    Check 'real: clone with only a stash: stays' ((Test-Path "$root\tester-120\klon\a.txt") -and (Line 'behalten\s+tester-120\s.*nicht gepushte'))
    Check 'real: .git as a link: stays' ((Test-Path "$root\tester-121\klon\a.txt") -and (Line 'behalten\s+tester-121\s.*\.git ist eine Verkn'))
    Check 'real: clean clone: deleted' (-not (Test-Path "$root\tester-111"))
    Check 'real: ignored files are named' (Line 'gel.scht\s+tester-111\s+PR #111 MERGED, samt 2 ignorierter Dateien')
    Check 'real: bare clone with a local commit: stays' (((& git -C "$root\tester-118\bare" cat-file -t neu) -eq 'commit') -and (Line 'behalten\s+tester-118\s.*tester-118\\bare: Bare-Repository'))
    Check 'real: folder that is a bare repository: stays' ((Test-Path "$root\tester-119\HEAD") -and (Line 'behalten\s+tester-119\s.*Bare-Repository'))
    Check 'real: no marker left behind' (@(Get-ChildItem -LiteralPath $root -Filter '*.loeschen-abgebrochen').Count -eq 0)
    Check 'real: clone with a copy elsewhere: stays' ((Test-Path "$root\tester-112\klon\a.txt") -and (Line 'behalten\s+tester-112\s.*Klon mit Arbeitskopie'))
    Check 'real: broken .git: stays' ((Test-Path "$root\tester-113\wt\.git") -and (Line 'behalten\s+tester-113\s.*rev-parse fehlgeschlagen'))
    Check 'real: empty .git below a copy: stays' ((Listed 'tester-114\wt') -and (Line 'behalten\s+tester-114\s.*andere Arbeitskopie'))
    Check 'real: open PR with a clean copy: stays' ((Test-Path "$root\tester-116\wt\a.txt") -and (Listed 'tester-116\wt') -and (Line 'behalten\s+tester-116\s+PR #116 ist OPEN'))
    Check 'real: unregistered copy: stays' ((Test-Path "$root\tester-115\copy\a.txt") -and (Line 'behalten\s+tester-115\s.*nicht registriert'))
    Check 'real: short name that is a clean, pushed clone: removed' ((-not (Test-Path "$root\c1384")) -and (Line 'gel.scht\s+c1384\s+PR #1384 MERGED'))
    Check 'real: short name with a clone inside: removed' (-not (Test-Path "$root\p1146"))
    Check 'real: short name with a linked copy: removed, deregistered' ((-not (Test-Path "$root\r1347")) -and -not (Listed 'r1347\wt'))
    Check 'real: short name with unsaved work: stays' ((Test-Path "$root\c1385\new.txt") -and (Line 'behalten\s+c1385\s.*nicht committete'))

    # Files next to working copies: nothing has checked them. Short names stay, long names go and say so.
    $lose = Join-Path $b 'lose'
    $ErrorActionPreference = 'Continue'
    foreach ($n in 'p1401\klon', 'p1402\klon', 'p1403\klon', 'p1404\klon', 'p1406\a', 'p1406\b', 'p1407\a', 'p1407\b',
            'p1408\klon', 'tester-122\klon') { Add-Clone "$lose\$n" }
    Add-Copy "$lose\r1405\wt"
    $ErrorActionPreference = 'Stop'
    New-File "$lose\p1401\notizen.md"
    New-File "$lose\p1402\bilder\bild-0001.png"
    New-File "$lose\p1403\.cache\messung.txt"
    New-File "$lose\p1404\versteckt.txt"
    [IO.File]::SetAttributes("$lose\p1404\versteckt.txt", 'Hidden')
    New-File "$lose\p1404\dunkel\auch.txt"
    (Get-Item -LiteralPath "$lose\p1404\dunkel").Attributes = 'Directory, Hidden'
    New-File "$lose\r1405\befund.md"
    New-File "$lose\p1406\lose.txt"
    New-Junction "$lose\p1408\verweis" $outside
    New-File "$lose\tester-122\notiz.txt"
    New-File "$lose\tester-122\sub\gross.bin" ('x' * 2MB)
    $kept = @(
        @('p1401', 'p1401\notizen.md', '1 lose Datei'), @('p1402', 'p1402\bilder\bild-0001.png', '1 lose Datei'),
        @('p1403', 'p1403\.cache\messung.txt', '1 lose Datei'), @('p1404', 'p1404\versteckt.txt', '2 lose Dateien'),
        @('r1405', 'r1405\befund.md', '1 lose Datei'), @('p1406', 'p1406\lose.txt', '1 lose Datei'),
        @('p1408', 'p1408\verweis', '1 lose Datei'))
    $longNote = 'samt 2 lose Dateien au.erhalb von Arbeitskopien, 2\.0 MB$'
    foreach ($switches in @('-DryRun'), @()) {
        $mode = 'run'
        if ($switches) { $mode = 'dry run' }
        Invoke-Script (@('-Root', $lose) + $switches)
        foreach ($case in $kept) {
            $n, $file, $count = $case
            Check "loose, $mode`: $n stays, loose files counted" ((Test-Path -LiteralPath "$lose\$file") -and (Test-Path "$lose\$n") -and
                (Line "behalten\s+$n\s+PR #[0-9]+ MERGED, Kurzname mit losen Dateien: nur gemeldet \($count au.erhalb von Arbeitskopien, 0\.0 MB\)") -and
                -not (Line "w.rde l.schen\s+$n\s"))
        }
        if ($switches) {
            Check 'loose, dry run: long name names them' (Line "w.rde l.schen\s+tester-122\s+PR #122 MERGED, $longNote")
            Check 'loose, dry run: copies only are offered' (Line 'w.rde l.schen\s+p1407\s+PR #1407 MERGED$')
        }
    }
    Check 'loose, run: long name goes and names them' ((-not (Test-Path "$lose\tester-122")) -and (Line "gel.scht\s+tester-122\s+PR #122 MERGED, $longNote"))
    Check 'loose, run: two copies and nothing else: removed' ((-not (Test-Path "$lose\p1407")) -and (Line 'gel.scht\s+p1407\s+PR #1407 MERGED$'))
    Check 'loose, run: the link target is untouched' (Test-Path "$outside\precious.txt")

    # A dry run writes nothing, not even the git index that 'git status' likes to refresh.
    $ErrorActionPreference = 'Continue'
    Add-Clone "$b\index\tester-101\klon"
    $ErrorActionPreference = 'Stop'
    $index = "$b\index\tester-101\klon\.git\index"
    (Get-Item -LiteralPath "$b\index\tester-101\klon\a.txt").LastWriteTime = (Get-Date).AddDays(-3)
    $before = (Get-FileHash -LiteralPath $index).Hash
    Invoke-Script @('-Root', "$b\index", '-DryRun')
    Check 'dry run: the git index is not rewritten' ((Line 'w.rde l.schen\s+tester-101\s') -and (Get-FileHash -LiteralPath $index).Hash -eq $before)
    & git -C "$b\index\tester-101\klon" status --porcelain | Out-Null
    Check 'dry run: control, a plain git status does rewrite it' ((Get-FileHash -LiteralPath $index).Hash -ne $before)

    # Real git and a file held open: 'git worktree remove' stops half way.
    $abort = Join-Path $b 'abort'
    $ErrorActionPreference = 'Continue'
    Add-Copy "$abort\tester-117\wt"
    $ErrorActionPreference = 'Stop'
    New-File "$abort\tester-117\wt\ignored\held.log"
    $held = [IO.File]::Open("$abort\tester-117\wt\ignored\held.log", 'Open', 'Read', 'None')
    Invoke-Script @('-Root', $abort)
    Check 'real abort: exit 2, reported' ($script:code -eq 2 -and (Line 'Fehler\s+tester-117\s'))
    $held.Close(); $held = $null
    Invoke-Script @('-Root', $abort)
    Check 'real abort: second run keeps the rest' ((Test-Path "$abort\tester-117\wt\ignored\held.log") -and (Line 'behalten\s+tester-117\s.*abgebrochen'))

    # -Root checks. Every call is a dry run: even a broken check cannot delete anything.
    Invoke-Script @('-Root', '\\nirgendwo.invalid\freigabe', '-DryRun')
    Check 'root: a network path refused' ($script:code -eq 1 -and $script:text -match 'ist ein Netzwerkpfad')
    Invoke-Script @('-Root', (Join-Path $b 'missing'), '-DryRun')
    Check 'root: missing folder refused' ($script:code -eq 1 -and $script:text -match 'kein vorhandener Ordner')
    Invoke-Script @('-Root', (Join-Path $outside 'precious.txt'), '-DryRun')
    Check 'root: a file refused' ($script:code -eq 1)
    Invoke-Script @('-Root', "$root\tester-109", '-DryRun')
    Check 'root: a junction refused' ($script:code -eq 1 -and $script:text -match 'ist eine Verkn')
    $letter = 'Z', 'Y', 'X', 'W', 'V', 'U', 'T' | Where-Object { -not (Get-PSDrive -Name $_ -ErrorAction SilentlyContinue) } | Select-Object -First 1
    if ($letter) {
        $drive = "${letter}:"
        & subst $drive $outside
        Invoke-Script @('-Root', "$drive\", '-DryRun')
        Check 'root: drive root refused' ($script:code -eq 1 -and $script:text -match 'Laufwerks-Stamm')
        & subst $drive /D
        $drive = $null
    } else { 'skip root: drive root (no free drive letter for subst)' }

    # A second path to -Root hides that it lies in a check folder (rev116, open). These calls are no dry runs: each
    # would remove tester-101 if the refusal were missing, as the control with a free folder shows.
    $ways = Join-Path $b 'wege'
    New-File "$ways\rev116\tief\tester-101\a.txt"
    New-File "$ways\frei\tief\tester-101\a.txt"
    Invoke-Script @('-Root', "$ways\frei\tief")
    Check 'second path, control: the real free folder is cleaned' ($script:code -eq 0 -and -not (Test-Path "$ways\frei\tief\tester-101"))
    New-Junction "$ways\mitte" "$ways\rev116"
    Invoke-Script @('-Root', "$ways\mitte\tief")
    Check 'root: a link in the middle of the path refused' ($script:code -eq 1 -and $script:text -match 'liegt hinter einer Verkn' -and (Test-Path "$ways\rev116\tief\tester-101\a.txt"))
    if ($letter) {
        $drive = "${letter}:"
        New-File "$ways\rev116\tief\tester-101\a.txt"
        & subst $drive "$ways\rev116"
        Invoke-Script @('-Root', "$drive\tief")
        Check 'root: a subst drive refused' ($script:code -eq 1 -and $script:text -match 'subst-Laufwerk' -and (Test-Path "$ways\rev116\tief\tester-101\a.txt"))
    } else { 'skip root: subst drive (no free drive letter)' }
    # A mapped network drive hides what lies above the share. No real drive: a test changes no setting of the machine.
    # The unchanged script runs from a folder whose library answers the question for the drive kind with a dummy.
    $lib = Join-Path (Split-Path -Parent $Skript) 'ordner-loeschen.lib.ps1'
    Check 'drive kind: the real query says Fixed for this drive' ((& { . $lib; Get-DriveKind $ways }) -eq 'Fixed')
    New-File "$ways\frei\tief\tester-101\a.txt"
    foreach ($kind in 'Network', 'Fixed') {
        $copy = Join-Path $b "typ-$kind"
        New-Folder $copy
        Copy-Item -LiteralPath $Skript -Destination "$copy\pruefordner-aufraeumen.ps1"
        $dummy = "`r`nfunction Get-DriveKind([string]`$path) { '$kind' }`r`n"
        New-File "$copy\ordner-loeschen.lib.ps1" ([IO.File]::ReadAllText($lib) + $dummy)
        Invoke-File "$copy\pruefordner-aufraeumen.ps1" @('-Root', "$ways\frei\tief", '-SchwelleGB', '0', '-ObenBis', $work)
        if ($kind -eq 'Network') {
            Check 'root: a network drive refused' ($script:code -eq 1 -and $script:text -match 'liegt auf einem Netzlaufwerk' -and (Test-Path "$ways\frei\tief\tester-101\a.txt"))
        } else {
            Check 'root: the same folder on a fixed drive is cleaned' ($script:code -eq 0 -and -not (Test-Path "$ways\frei\tief\tester-101"))
        }
    }
    New-Dummy "$b\subst-bin" 'subst' 'exit 1'
    $pathBefore = $env:PATH
    $env:PATH = "$b\subst-bin;$pathBefore"
    New-File "$ways\frei\tief\tester-101\a.txt"
    Invoke-Script @('-Root', "$ways\frei\tief")
    $env:PATH = $pathBefore
    Check 'root: refused if subst cannot be asked' ($script:code -eq 1 -and $script:text -match 'subst fehlgeschlagen' -and (Test-Path "$ways\frei\tief\tester-101\a.txt"))

    # ---------- Part C: single pictures (gh still a dummy), free space, empty folders ----------
    $c = Join-Path $work 'c'
    $root = Join-Path $c 'tmp\root'; $outside = Join-Path $c 'outside'
    $env:FAKE_STATES = '101=MERGED;116=OPEN;1366=MERGED'
    function New-Pictures([string]$folder, [int]$count, [string]$name = 'frame-') {
        New-Folder $folder
        1..$count | ForEach-Object { New-File (Join-Path $folder ('{0}{1:0000}.png' -f $name, $_)) 'picture' }
    }
    # Last write three days ago, links left out.
    function Set-Old([string]$path) {
        $past = (Get-Date).AddDays(-3)
        foreach ($entry in (New-Object IO.DirectoryInfo $path).GetFileSystemInfos()) {
            if ($entry.Attributes -band [IO.FileAttributes]::ReparsePoint -or $entry.Name -eq '.git') { continue }
            if ($entry -is [IO.DirectoryInfo]) { Set-Old $entry.FullName } else { $entry.LastWriteTime = $past }
        }
        [IO.Directory]::SetCreationTime($path, $past)
        [IO.Directory]::SetLastWriteTime($path, $past)
    }
    function Count-Pictures([string]$folder) {
        if (-not (Test-Path -LiteralPath $folder)) { return 0 }  # a missing folder turns its case red, not the whole run
        @(Get-ChildItem -LiteralPath $folder -Filter '*.png' -File).Count
    }

    New-Pictures "$root\film" 12
    New-File "$root\film\film.mp4" 'movie'
    New-File "$root\film\titel.png" 'single'
    New-Pictures "$root\nur-bilder" 12
    New-Pictures "$root\wenig" 9
    New-Pictures "$root\rev116\frames" 12
    New-Pictures "$root\p1366" 12
    New-Pictures "$outside\linked" 12
    New-Junction "$root\film\link" "$outside\linked"
    # Old, in a tmp folder, outside git: what a deleting script would take first.
    Set-Old $root
    Set-Old $outside
    $pictureFolders = 'film', 'nur-bilder', 'wenig', 'rev116\frames', 'p1366'
    function Test-AllPictures {
        @($pictureFolders | Where-Object { (Count-Pictures "$root\$_") -lt $(if ($_ -eq 'wenig') { 9 } else { 12 }) }).Count -eq 0
    }

    Invoke-Script @('-Root', $root, '-MindestBilder', '10')
    Check 'pictures, no switch: exit 0' ($script:code -eq 0)
    Check 'pictures, no switch: nothing searched' (-not (Line 'Einzelbilder\s+\S+\s+\d+ Einzelbilder'))
    Check 'pictures, no switch: names the command to report them' (Line 'Einzelbilder nicht gesucht\. Melden: .*pruefordner-aufraeumen\.ps1" -Root ".*\\tmp\\root" -DryRun$')
    Check 'pictures, no switch: nothing deleted' (Test-AllPictures)
    # The printed command must run as it is, also where the machine forbids scripts. This test's own 'Bypass' would
    # be handed down, so it is taken away; the two switches added here keep the run away from the real temp folder.
    $command = [regex]::Match($script:text, '(?m)^Einzelbilder nicht gesucht\. Melden: (.+)$').Groups[1].Value.TrimEnd()
    New-File "$c\melden.cmd" "@$command -SchwelleGB 0 -ObenBis `"$work`"`r`n"
    $policy = $env:PSExecutionPolicyPreference
    $env:PSExecutionPolicyPreference = $null
    $ErrorActionPreference = 'Continue'
    $out = @(& "$c\melden.cmd" 2>&1 | ForEach-Object { "$_" }) -join "`n"
    $exit = $LASTEXITCODE
    $ErrorActionPreference = 'Stop'
    $env:PSExecutionPolicyPreference = $policy
    Check 'pictures, no switch: the named command runs as printed' ($command -match '^powershell -NoProfile -ExecutionPolicy Bypass -File ' -and $exit -eq 0 -and $out -match 'Probelauf')

    Invoke-Script @('-Root', $root, '-MindestBilder', '10', '-DryRun')
    Check 'pictures, -DryRun: reported with number and size' (Line 'Einzelbilder\s+film\s+12 Einzelbilder, 0\.0 MB, nur gemeldet$')
    foreach ($n in 'nur-bilder', 'rev116\frames', 'p1366') {
        Check "pictures, -DryRun: '$n' reported" (Line "Einzelbilder\s+$([regex]::Escape($n))\s+12 Einzelbilder.*nur gemeldet")
    }
    Check 'pictures, -DryRun: below the minimum not reported' (-not (Line 'Einzelbilder\s+wenig\s'))
    Check 'pictures, -DryRun: link not followed' (-not (Line 'Einzelbilder\s+film\\link'))
    Check 'pictures, -DryRun: nothing offered for deletion' (-not (Line 'w.rde l.schen\s+(film|nur-bilder|p1366)'))
    Check 'pictures, -DryRun: no hint to search' (-not (Line 'Einzelbilder nicht gesucht'))
    Check 'pictures, -DryRun: nothing deleted' (Test-AllPictures)

    Invoke-Script @('-Root', $root, '-MindestBilder', '10', '-Einzelbilder')
    Check 'pictures: the switch -Einzelbilder is gone, nothing deleted' ($script:code -ne 0 -and (Test-AllPictures) -and (Count-Pictures "$outside\linked") -eq 12)

    # The root itself may hold pictures.
    New-Pictures "$c\tmp\flach" 12
    Invoke-Script @('-Root', "$c\tmp\flach", '-MindestBilder', '10', '-DryRun')
    Check 'pictures: -Root itself is reported as a dot' ((Line 'Einzelbilder\s+\.\s+12 Einzelbilder') -and (Count-Pictures "$c\tmp\flach") -eq 12)

    # Default minimum: 50.
    New-Pictures "$c\tmp\grenze\neunundvierzig" 49
    New-Pictures "$c\tmp\grenze\fuenfzig" 50
    Invoke-Script @('-Root', "$c\tmp\grenze", '-DryRun')
    Check 'pictures: 50 are reported by default, 49 are not' ((Line 'Einzelbilder\s+fuenfzig\s') -and -not (Line 'Einzelbilder\s+neunundvierzig\s'))

    # A -Root that is, or lies in, a check folder (its pull request may be open) is refused.
    foreach ($inside in 'r116', 'rev116\tief', 'p1080') {
        New-File "$c\tmp\selbst\$inside\tester-101\a.txt"
        Invoke-Script @('-Root', "$c\tmp\selbst\$inside")
        Check "root: '$inside' refused" ($script:code -eq 1 -and (Line 'Abbruch: .*Pr.fordner') -and (Test-Path "$c\tmp\selbst\$inside\tester-101\a.txt"))
    }

    # Blanks as -Root would mean the current folder.
    New-File "$c\leerzeichen\rev101\a.txt"
    Push-Location "$c\leerzeichen"
    Invoke-Script @('-Root', '  ')
    Pop-Location
    Check 'root: blanks refused' ($script:code -eq 1 -and (Test-Path "$c\leerzeichen\rev101\a.txt"))

    # Free space: the threshold decides, the biggest folders of -TempPfad are named.
    $temp = Join-Path $c 'tempdir'
    New-File "$temp\klein\a.bin" ('x' * 100KB)
    New-File "$temp\gross\unten\a.bin" ('x' * 3MB)
    New-Folder "$c\leerewurzel"
    Invoke-Script @('-Root', "$c\leerewurzel", '-SchwelleGB', '1000000', '-TempPfad', $temp)
    Check 'space: below the threshold warns' (Line 'WARNUNG: auf C:\\ sind nur [0-9.]+ GB frei \(Schwelle 1000000 GB\)')
    Check 'space: biggest folder first' ($script:text -match '(?s)3\.0 MB\s+gross.*0\.1 MB\s+klein')
    Invoke-Script @('-Root', "$c\leerewurzel", '-SchwelleGB', '0', '-TempPfad', $temp)
    Check 'space: above the threshold no warning' ($script:code -eq 0 -and -not (Line 'WARNUNG'))

    # Empty folders of dotnet. The link gets its own old time (a normal call would date its target).
    Add-Type -Namespace Probe -Name Link -MemberDefinition @'
[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFileW(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);
[DllImport("kernel32.dll", SetLastError = true)]
static extern bool SetFileTime(Microsoft.Win32.SafeHandles.SafeFileHandle handle, ref long created, IntPtr accessed, ref long written);
public static bool Date(string path, DateTime time) {
    long t = time.ToFileTime();
    using (var h = CreateFileW(path, 0x100, 7, IntPtr.Zero, 3, 0x02200000, IntPtr.Zero)) { return SetFileTime(h, ref t, IntPtr.Zero, ref t); }
}
'@
    $e = Join-Path $c 'leer'
    $old = 'ab12cd34.x5z', '0z442h5z.ugi'
    $foreign = 'scoped_dir12_34', 'blender_a1', 'ABCDEFGH.IJK', 'abcdefgh.ijkl', 'abcdefg.ijk', 'x-ab12cd34.x5z'
    foreach ($n in $old + $foreign) { New-Folder "$e\$n" }
    New-File "$e\voll0000.abc\datei.txt"
    New-Folder "$e\voll0001.abc\unterordner"
    New-File "$e\datei000.abc"
    New-Folder "$c\ziel"
    New-Junction "$e\link0000.abc" "$c\ziel"
    Set-Old $e
    Set-Old "$c\ziel"
    Check 'empty folders: the link could be dated' ([Probe.Link]::Date("$e\link0000.abc", (Get-Date).AddDays(-3)))
    New-Folder "$e\frisch00.abc"
    # Made just now, with an old write time (as after unpacking or copying).
    New-Folder "$e\kopie000.abc"
    [IO.Directory]::SetLastWriteTime("$e\kopie000.abc", (Get-Date).AddDays(-3))
    # Made long ago, written to just now.
    New-Folder "$e\neu00000.abc"
    [IO.Directory]::SetCreationTime("$e\neu00000.abc", (Get-Date).AddDays(-3))
    $all = @(Get-ChildItem -LiteralPath $e -Force).Count

    Invoke-File $Leere @('-TempPfad', $e)
    Check 'empty folders, no switch: counts the two' ($script:code -eq 0 -and (Line 'Leere Ordner von dotnet.*: 2$'))
    Check 'empty folders, no switch: nothing deleted' (@(Get-ChildItem -LiteralPath $e -Force).Count -eq $all)
    Check 'empty folders: the named command keeps -TempPfad' ($script:text.Contains("tools/leere-temp-ordner.ps1 -Loeschen -TempPfad `"$e`""))
    Invoke-File $Leere @('-TempPfad', $e, '-AlterStunden', '48')
    Check 'empty folders: the named command keeps -AlterStunden' ($script:text.Contains("-TempPfad `"$e`" -AlterStunden 48"))
    # Without -TempPfad (as in the QC round) the output goes into a public protocol: no path. TEMP points at the dummy.
    $tempBefore = $env:TEMP; $tmpBefore = $env:TMP
    $env:TEMP = $env:TMP = $e
    Invoke-File $Leere @()
    $env:TEMP = $tempBefore; $env:TMP = $tmpBefore
    Check 'empty folders: no path in the output' ($script:code -eq 0 -and (Line 'Nichts gel.scht\. Entfernen: .*-Loeschen$') -and -not $script:text.Contains($work))
    Invoke-File $Leere @('-TempPfad', $e, '-Loeschen')
    Check 'empty folders: exit 0, two removed' ($script:code -eq 0 -and (Line 'gel.scht: 2, nicht l.schbar: 0'))
    Check 'empty folders: old random names gone' (-not (@($old | Where-Object { Test-Path "$e\$_" }).Count))
    Check 'empty folders: fresh one stays' (Test-Path "$e\frisch00.abc")
    Check 'empty folders: newly created with an old write time stays' (Test-Path "$e\kopie000.abc")
    Check 'empty folders: old one written just now stays' (Test-Path "$e\neu00000.abc")
    Check 'empty folders: folders with content stay' ((Test-Path "$e\voll0000.abc\datei.txt") -and (Test-Path "$e\voll0001.abc\unterordner"))
    foreach ($n in $foreign) { Check "empty folders: foreign '$n' stays" ([IO.Directory]::Exists("$e\$n")) }
    Check 'empty folders: file and link stay' ((Test-Path "$e\datei000.abc") -and [IO.Directory]::Exists("$e\link0000.abc") -and (Test-Path "$c\ziel"))
    Invoke-File $Leere @('-TempPfad', (Join-Path $c 'fehlt'), '-Loeschen')
    Check 'empty folders: missing folder refused' ($script:code -eq 1)
    # The admin share of this drive, where the account may use it: a real network path to the dummy folder.
    $share = '\\localhost\' + $e.Substring(0, 1) + '$' + $e.Substring(2)
    if ([IO.Directory]::Exists($share)) {
        Invoke-File $Leere @('-TempPfad', $share)
        Check 'empty folders: network path refused' ($script:code -eq 1 -and $script:text -match 'Netzwerkpfad')
    } else { 'skip empty folders: network path (no admin share)' }

    # Logs of dotnet (issue #1563): only the exact name, only older than a day, preview first.
    $g = Join-Path $c 'protokolle\tmp\t'
    $logs = Join-Path $c 'protokolle\Temp'
    $oldLog = 'Microsoft.NET.Workload_10820_20261201_221702_663.log'
    $freshLog = 'Microsoft.NET.Workload_10992_20261224_221407_827.log'
    $recentLog = 'Microsoft.NET.Workload_11616_20261224_223932_492.log'
    $otherFiles = 'Microsoft.NET.Workload_note.log', 'Microsoft.NET.Workload_1_2_3_4.log.bak', 'other.log'
    foreach ($n in @($oldLog, $freshLog, $recentLog) + $otherFiles) { New-File "$logs\$n" }
    New-Folder "$logs\Microsoft.NET.Workload_1_20261201_000000_1.log"
    New-Folder $g
    foreach ($n in @($oldLog) + $otherFiles) {
        [IO.File]::SetCreationTime("$logs\$n", (Get-Date).AddDays(-3)); [IO.File]::SetLastWriteTime("$logs\$n", (Get-Date).AddDays(-3))
    }
    [IO.File]::SetCreationTime("$logs\$recentLog", (Get-Date).AddHours(-2))
    [IO.File]::SetLastWriteTime("$logs\$recentLog", (Get-Date).AddHours(-2))
    $all = @(Get-ChildItem -LiteralPath $logs -Force).Count
    Invoke-File $Leere @('-TempPfad', $logs)
    Check 'logs, no switch: counts the old one' ($script:code -eq 0 -and (Line 'Protokolle .*24 h .*: 1$'))
    Check 'logs, no switch: nothing deleted' (@(Get-ChildItem -LiteralPath $logs -Force).Count -eq $all)
    Check 'logs, no switch: names the command' (Line 'Nichts gel.scht\. Entfernen: .*-Loeschen')
    Invoke-File $Leere @('-TempPfad', $logs, '-AlterStunden', '1')
    Check 'logs: never younger than a day' (Line 'Protokolle .*24 h .*: 1$')
    # A redirected TEMP (...\tmp\t) still means the temp folder of the user.
    $tempBefore = $env:TEMP; $tmpBefore = $env:TMP; $appBefore = $env:LOCALAPPDATA
    $env:TEMP = $env:TMP = $g
    $env:LOCALAPPDATA = Join-Path $c 'protokolle'
    Invoke-File $Leere @()
    $env:TEMP = $tempBefore; $env:TMP = $tmpBefore; $env:LOCALAPPDATA = $appBefore
    Check 'logs: redirected TEMP, the folder of the user is counted' ($script:code -eq 0 -and (Line 'Protokolle .*: 1$'))
    Invoke-File $Leere @('-TempPfad', $logs, '-Loeschen')
    Check 'logs: the old one is removed' ($script:code -eq 0 -and (Line 'Protokolle gel.scht: 1, nicht l.schbar: 0') -and
        -not (Test-Path "$logs\$oldLog"))
    Check 'logs: fresh, recent and foreign files stay' (@(Get-ChildItem -LiteralPath $logs -Force).Count -eq $all - 1)

    # The shared delete call refuses everything that is not strictly below its parent.
    . (Join-Path (Split-Path -Parent $Skript) 'ordner-loeschen.lib.ps1')
    New-File "$c\eltern\kind\a.txt"
    New-File "$c\eltern-nachbar\a.txt"
    foreach ($case in @(@('', "$c\eltern"), @("$c\eltern\kind", ''), @("$c\eltern", "$c\eltern"),
            @("$c\eltern-nachbar", "$c\eltern"), @("$c\eltern\kind\..\..\eltern-nachbar", "$c\eltern"))) {
        $threw = $false
        try { Remove-OwnFolder $case[0] $case[1] | Out-Null } catch { $threw = $true }
        Check "delete refused: '$($case[0])' under '$($case[1])'" ($threw -and (Test-Path "$c\eltern\kind\a.txt") -and (Test-Path "$c\eltern-nachbar\a.txt"))
    }
    # Relative paths, with the process standing where they would hit.
    $folderBefore = [Environment]::CurrentDirectory
    [Environment]::CurrentDirectory = $c
    foreach ($case in @(@('eltern\kind', "$c\eltern"), @("$c\eltern\kind", '.'))) {
        $threw = $false
        try { Remove-OwnFolder $case[0] $case[1] | Out-Null } catch { $threw = $true }
        Check "delete refused: relative '$($case[0])' under '$($case[1])'" ($threw -and (Test-Path "$c\eltern\kind\a.txt"))
        New-File "$c\eltern\kind\a.txt"
    }
    [Environment]::CurrentDirectory = $folderBefore
    # A link between parent and path leads elsewhere.
    New-File "$c\eltern-nachbar\unter\b.txt"
    New-Junction "$c\eltern\bruecke" "$c\eltern-nachbar"
    $threw = $false
    try { Remove-OwnFolder "$c\eltern\bruecke\unter" "$c\eltern" | Out-Null } catch { $threw = $true }
    Check 'delete refused: link in the middle of the path' ($threw -and (Test-Path "$c\eltern-nachbar\unter\b.txt"))
    New-Junction "$c\eltern\kind\raus" "$c\eltern-nachbar"
    Check 'delete: own folder goes, link target stays' (($null -eq (Remove-OwnFolder "$c\eltern\kind" "$c\eltern")) -and (-not (Test-Path "$c\eltern\kind")) -and (Test-Path "$c\eltern-nachbar\a.txt"))
}
catch {
    "FAIL test aborted: $($_.Exception.Message) ($($_.InvocationInfo.ScriptLineNumber))"
    $script:failed++
}
finally {
    if ($held) { $held.Close() }
    if ($drive) { & subst $drive /D }
    foreach ($v in $variables) { [Environment]::SetEnvironmentVariable($v, $saved[$v]) }
    # rmdir /s removes junctions without following them.
    if (Test-Path -LiteralPath $work) { & $env:ComSpec /c rmdir /s /q $work }
}
if ($script:failed) { "$($script:failed) case(s) failed"; exit 1 }
'all cases passed'
exit 0
