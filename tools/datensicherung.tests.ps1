# Test for tools/datensicherung.ps1: builds an invented repository (two branches, one tag) and an invented vault
# in a temp folder, runs the backup into a temp target and restores from it.
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\datensicherung.tests.ps1
# Exit 0 = all cases pass. Keep this file ASCII-only.
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'temp-umlenken.ps1')   # temp files go to tmp\t of this worktree (#1563)
$script = Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) 'datensicherung.ps1'
$work = Join-Path ([IO.Path]::GetTempPath()) ('datensicherung-test-' + [guid]::NewGuid().ToString('N'))
$repo = Join-Path $work 'repo'; $vault = Join-Path $work 'vault'; $ziel = Join-Path $work 'ziel'
$skillsLeer = Join-Path $work 'skills-leer'   # every run gets an explicit skills folder: the real %USERPROFILE%\.agents\skills is never read
New-Item -ItemType Directory -Path $repo, (Join-Path $vault 'Retros'), $ziel, $skillsLeer | Out-Null
$failed = 0
function Check([string]$name, [bool]$ok) { if ($ok) { "ok   $name" } else { "FAIL $name"; $script:failed++ } }
# The older cases run without the GitHub and personal parts (they have their own cases below); -Voll runs everything.
function Run-Backup([string[]]$extra, [switch]$Voll) {
    if (-not $Voll) { $extra += @('-OhneGitHub', '-OhnePersoenlich') }
    if ($extra -notcontains '-SkillsOrdner') { $extra += @('-SkillsOrdner', $skillsLeer) }
    $out = & powershell -NoProfile -ExecutionPolicy Bypass -File $script @extra
    return @{ Code = $LASTEXITCODE; Text = ($out -join "`n") }
}

try {
    $ErrorActionPreference = 'Continue'
    $g = @('-C', $repo, '-c', 'user.name=test', '-c', 'user.email=test@example.invalid')
    & git -C $repo init -q -b main 2>&1 | Out-Null
    Set-Content -LiteralPath (Join-Path $repo 'a.txt') -Value 'one'
    & git @g add -A 2>&1 | Out-Null; & git @g commit -q -m 'one' 2>&1 | Out-Null
    & git @g tag v0 2>&1 | Out-Null
    & git @g checkout -q -b side 2>&1 | Out-Null
    Set-Content -LiteralPath (Join-Path $repo 'b.txt') -Value 'two'
    & git @g add -A 2>&1 | Out-Null; & git @g commit -q -m 'two' 2>&1 | Out-Null
    $sideSha = (& git -C $repo rev-parse side).Trim()
    Set-Content -LiteralPath (Join-Path $vault 'note.md') -Value 'note'
    Set-Content -LiteralPath (Join-Path $vault 'Retros\retro.md') -Value 'retro'
    $ErrorActionPreference = 'Stop'

    $r = Run-Backup @('-Ziel', $ziel, '-Repo', $repo, '-Vault', $vault, '-Datum', '2026-01-02')
    $dir = Join-Path $ziel '2026-01-02'
    Check 'first run: exit 0 and ok line' ($r.Code -eq 0 -and $r.Text -match 'Sicherung ok: .*2026-01-02, Bundle .* mit 4 Refs, Vault 2 Dateien, 1 Staende')
    Check 'bundle and vault copy exist' ((Test-Path (Join-Path $dir 'silver-and-ash.bundle')) -and (Test-Path (Join-Path $dir 'Obsidian-Gamedev\Retros\retro.md')))

    # 4 refs = main, side, tag v0 and HEAD.
    # Restore: a clone from the bundle has both branches and the tag.
    $klon = Join-Path $work 'klon'
    $ErrorActionPreference = 'Continue'
    & git clone -q (Join-Path $dir 'silver-and-ash.bundle') $klon 2>&1 | Out-Null
    $restored = (& git -C $klon rev-parse origin/side 2>$null)
    $tag = (& git -C $klon tag) -join ','
    $ErrorActionPreference = 'Stop'
    Check 'restore: branch side has the same commit' ("$restored".Trim() -eq $sideSha)
    Check 'restore: tag is there' ($tag -eq 'v0')

    # Restore as the README says: the bundle stays as remote "sicherung", GitHub (here: a bare clone that only
    # knows main) becomes origin. A fetch with --prune must not remove the branch that only the backup has.
    $hub = Join-Path $work 'hub.git'
    $ErrorActionPreference = 'Continue'
    & git clone -q --bare --single-branch -b main $repo $hub 2>&1 | Out-Null
    & git -C $klon remote rename origin sicherung 2>&1 | Out-Null
    & git -C $klon remote add origin $hub 2>&1 | Out-Null
    & git -C $klon fetch -q --prune origin 2>&1 | Out-Null
    $kept = (& git -C $klon rev-parse sicherung/side 2>$null)
    $main = (& git -C $klon rev-parse origin/main 2>$null)
    $ErrorActionPreference = 'Stop'
    Check 'restore: branch only in the backup survives fetch --prune' ("$kept".Trim() -eq $sideSha -and "$main".Trim().Length -eq 40)

    $r = Run-Backup @('-Ziel', $ziel, '-Repo', $repo, '-Vault', $vault, '-Datum', '2026-01-02')
    $dirs = @(Get-ChildItem -LiteralPath $ziel -Directory)
    Check 'second run same day: new folder, first untouched' ($r.Code -eq 0 -and $dirs.Count -eq 2 -and $r.Text -match '2 Staende')

    $r = Run-Backup @('-Ziel', $ziel, '-Repo', $repo, '-OhneVault', '-Datum', '2026-01-03')
    Check 'without vault: ok, no copy' ($r.Code -eq 0 -and $r.Text -match 'ohne Vault' -and -not (Test-Path (Join-Path $ziel '2026-01-03\Obsidian-Gamedev')))

    $r = Run-Backup @('-Ziel', 'Q:\gibt-es-nicht-9431', '-Repo', $repo, '-Vault', $vault)
    $before = @(Get-ChildItem -LiteralPath $ziel -Directory).Count
    Check 'missing target drive: exit 2' ($r.Code -eq 2 -and $r.Text -match 'Ziel-Laufwerk fehlt')
    $r = Run-Backup @('-Ziel', $ziel, '-Repo', $vault, '-Vault', $vault)
    Check 'source is no repository: exit 2' ($r.Code -eq 2 -and $r.Text -match 'Kein Git-Repository')
    $r = Run-Backup @('-Ziel', $ziel, '-Repo', $repo, '-Vault', (Join-Path $work 'nope'))
    Check 'missing vault: exit 2, nothing written' ($r.Code -eq 2 -and @(Get-ChildItem -LiteralPath $ziel -Directory).Count -eq $before)
    # Failures while writing: exit 1 and the line the QC round shows.
    $leer = Join-Path $work 'leer'
    New-Item -ItemType Directory -Path $leer | Out-Null
    $ErrorActionPreference = 'Continue'
    & git -C $leer init -q 2>&1 | Out-Null
    $ErrorActionPreference = 'Stop'
    $r = Run-Backup @('-Ziel', $ziel, '-Repo', $leer, '-Vault', $vault, '-Datum', '2026-01-04')
    Check 'repository without commits: exit 1, GESCHEITERT' ($r.Code -eq 1 -and $r.Text -match 'Sicherung GESCHEITERT: git bundle')
    $lock = [IO.File]::Open((Join-Path $vault 'note.md'), 'Open', 'Read', 'None')
    try { $r = Run-Backup @('-Ziel', $ziel, '-Repo', $repo, '-Vault', $vault, '-Datum', '2026-01-05') } finally { $lock.Close() }
    Check 'locked vault file: exit 1, GESCHEITERT' ($r.Code -eq 1 -and $r.Text -match 'Sicherung GESCHEITERT: robocopy')
    # Issue #1179: the early failure lines name the target folder; with -NurZahlen no path of the user folder stands in them.
    $r = Run-Backup @('-Ziel', $ziel, '-Repo', $leer, '-Vault', $vault, '-Datum', '2026-01-14', '-NurZahlen')
    Check '-NurZahlen: the failed git bundle line names no path' ($r.Code -eq 1 -and $r.Text -match 'Sicherung GESCHEITERT: git bundle' -and $r.Text -notmatch 'datensicherung-test|Users')
    $lock = [IO.File]::Open((Join-Path $vault 'note.md'), 'Open', 'Read', 'None')
    try { $r = Run-Backup @('-Ziel', $ziel, '-Repo', $repo, '-Vault', $vault, '-Datum', '2026-01-15', '-NurZahlen') } finally { $lock.Close() }
    Check '-NurZahlen: the failed robocopy line names no path' ($r.Code -eq 1 -and $r.Text -match 'Sicherung GESCHEITERT: robocopy' -and $r.Text -notmatch 'datensicherung-test|Users')

    $r = Run-Backup @('-Ziel', $ziel, '-Repo', $repo, '-Vault', $vault, '-Datum', 'heute')
    Check 'bad date: exit 2' ($r.Code -eq 2)

    # --- GitHub, tool versions, personal Claude setup, local repository settings (issue #1167) ---
    # A stand-in for gh (answers with small invented JSON in two pages, mode in FAKE_GH_MODE) and invented Claude folders.
    $fake = Join-Path $work 'fake'
    New-Item -ItemType Directory -Path $fake | Out-Null
    Set-Content -LiteralPath (Join-Path $fake 'fake-gh.ps1') -Value @'
$mode = $env:FAKE_GH_MODE
$j = $args -join ' '
if ($mode -eq 'netz') { [Console]::Error.WriteLine('error connecting to api.github.com'); exit 1 }
if ($j -match 'branches/main/protection') {
    if ($mode -eq 'schutz403') { [Console]::Error.WriteLine('gh: Forbidden (HTTP 403)') } else { [Console]::Error.WriteLine('gh: Branch not protected (HTTP 404)') }
    exit 1
}
if ($j -match 'rulesets/7') { '{"id":7,"rules":[]}'; exit 0 }
if ($j -match 'rulesets') { '[{"id":7,"name":"x"}]'; exit 0 }
if ($j -match 'items\(') {
    $t = 3; if ($mode -eq 'board') { $t = 4 }
    # A card was added between the two pages: the second page reports one more.
    $t2 = $t; if ($mode -eq 'board-waechst') { $t2 = 4 }
    $ft = 1; if ($mode -eq 'felder-abgeschnitten') { $ft = 30 }
    $c = '{"id":"c","fieldValues":{"totalCount":' + $ft + ',"nodes":[{}]}}'
    '[{"data":{"user":{"projectV2":{"items":{"totalCount":' + $t + ',"nodes":[' + $c + ',' + $c + ']}}}}},{"data":{"user":{"projectV2":{"items":{"totalCount":' + $t2 + ',"nodes":[' + $c + ']}}}}}]'
    exit 0
}
if ($j -match 'reviews\(') {
    $rt = 1; if ($mode -eq 'reviews-abgeschnitten') { $rt = 150 }
    $p2 = '{"number":2,"reviews":{"totalCount":' + $rt + ',"nodes":[{}]}}'
    $p4 = '{"number":4,"reviews":{"totalCount":1,"nodes":[{}]}}'
    $seiten = '{"data":{"repository":{"pullRequests":{"nodes":[' + $p2 + ']}}}}'
    if ($mode -eq 'tausch-reviews') { $p4 = $p4.Replace('"number":4', '"number":6') }
    if ($mode -ne 'reviews') { $seiten += ',{"data":{"repository":{"pullRequests":{"nodes":[' + $p4 + ']}}}}' }
    '[' + $seiten + ']'
    exit 0
}
if ($j -match 'fields\(') { '{"data":{"user":{"projectV2":{"title":"b"}}}}'; exit 0 }
if ($j -match 'issues\(first:1') {
    # The first call is the count before the lists, the second the one after them.
    $merker = Join-Path $PSScriptRoot 'zaehlung-gerufen'
    $erster = -not (Test-Path -LiteralPath $merker)
    if ($erster) { Set-Content -LiteralPath $merker -Value 'x' }
    $n = 2; if ($mode -eq 'zaehlung') { $n = 5 }
    $pr = 2
    if ($mode -eq 'waechst-ende' -and -not $erster) { $n = 3; $pr = 3 }
    if ($mode -eq 'waechst-mitte' -and -not $erster) { $pr = 3 }
    if ($mode -eq 'verlust') { $pr = 3; if (-not $erster) { $pr = 4 } }
    # One is lost and one is created: the totals alone would agree.
    if ($mode -like 'tausch-*' -and -not $erster) { if ($mode -eq 'tausch-issues') { $n = 3 } else { $pr = 3 } }
    # Before the download the newest issue is #3 and the newest pull request #4.
    $mi = 3; $mp = 4; if (-not $erster) { $mi = 7; $mp = 6 }
    '{"data":{"repository":{"issues":{"totalCount":' + $n + ',"nodes":[{"number":' + $mi + '}]},"pullRequests":{"totalCount":' + $pr + ',"nodes":[{"number":' + $mp + '}]}}}}'
    exit 0
}
if ($j -match 'issues/comments') { '[[{"id":1}],[{"id":2}]]'; exit 0 }
if ($j -match '/(issues|pulls)\?' -and $j -notmatch 'sort=created&direction=asc') { [Console]::Error.WriteLine('list not sorted oldest first'); exit 1 }
if ($j -match '/issues\?') {
    # The same issue on two pages, another one missing: counted entries agree, numbers do not.
    if ($mode -eq 'doppelt') { '[[{"number":1},{"number":2,"pull_request":{}}],[{"number":1},{"number":4,"pull_request":{}}]]'; exit 0 }
    # Issue #3 gone and #5 new, or pull request #4 gone and #6 new.
    if ($mode -eq 'tausch-issues') { '[[{"number":1},{"number":2,"pull_request":{}}],[{"number":5},{"number":4,"pull_request":{}}]]'; exit 0 }
    if ($mode -eq 'tausch-issue-prs') { '[[{"number":1},{"number":2,"pull_request":{}}],[{"number":3},{"number":6,"pull_request":{}}]]'; exit 0 }
    if ($mode -eq 'issueliste') { '[[{"number":1},{"number":2,"pull_request":{}}],[{"number":3}]]' } else { '[[{"number":1},{"number":2,"pull_request":{}}],[{"number":3},{"number":4,"pull_request":{}}]]' }
    exit 0
}
if ($j -match '/pulls\?') { if ($mode -eq 'tausch-pulls') { '[[{"number":2}],[{"number":6}]]' } elseif ($mode -eq 'pulls') { '[[{"number":2}]]' } elseif ($mode -eq 'waechst-mitte') { '[[{"number":2}],[{"number":4},{"number":6}]]' } else { '[[{"number":2}],[{"number":4}]]' }; exit 0 }
'[[]]'
'@
    Set-Content -LiteralPath (Join-Path $fake 'gh.cmd') -Value ('@echo off' + "`r`n" + 'powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0fake-gh.ps1" %*')
    $gh = Join-Path $fake 'gh.cmd'
    $cl = Join-Path $work 'claude'
    foreach ($d in 'skills\mine\sub', 'skills\mine\.ssh', 'agents', 'projects', 'cache', 'plugins') { New-Item -ItemType Directory -Path (Join-Path $cl $d) | Out-Null }
    $nl = @{
        'skills\mine\SKILL.md' = 'skill'; 'skills\mine\sub\x.md' = 'x'; 'agents\a.md' = 'agent'; 'settings.json' = '{}'; 'CLAUDE.md' = 'rules'
        'skills\mine\my-token.txt' = 'no'; 'skills\mine\.env' = 'no'; 'skills\mine\.Credentials.JSON' = 'no'; 'skills\mine\API_KEY.txt' = 'no'
        'skills\mine\.netrc' = 'no'; 'skills\mine\auth.json' = 'no'; 'skills\mine\k.pem' = 'no'; 'skills\mine\.ssh\id_ed25519' = 'no'
        '.credentials.json' = 'no'; 'projects\conv.jsonl' = 'no'; 'cache\c.bin' = 'no'; 'plugins\p.txt' = 'no' }
    foreach ($k in $nl.Keys) { Set-Content -LiteralPath (Join-Path $cl $k) -Value $nl[$k] }
    New-Item -ItemType Directory -Path (Join-Path $repo '.claude') | Out-Null
    Set-Content -LiteralPath (Join-Path $repo '.claude\settings.local.json') -Value '{}'
    $voll = @('-Repo', $repo, '-OhneVault', '-ClaudeOrdner', $cl, '-Gh', $gh)
    function Alle-Text([string]$ordner) { (@(Get-ChildItem -LiteralPath $ordner -Recurse -File -Force | ForEach-Object { [IO.File]::ReadAllText($_.FullName) }) -join "`n") }

    $env:FAKE_GH_MODE = 'ok'
    $merker = Join-Path $fake 'zaehlung-gerufen'
    $r = Run-Backup -Voll ($voll + @('-Ziel', $ziel, '-Datum', '2026-02-01'))
    $d1 = Join-Path $ziel '2026-02-01'
    Check 'full run: exit 0, ok line names GitHub counts' ($r.Code -eq 0 -and $r.Text -match 'Sicherung ok: .*GitHub 2 Issues, 2 PRs, 3 Board-Karten')
    Check 'full run: personal setup counted (numbers in the ok line), skipped ones named on their own line, local setting saved' ($r.Text -match 'Claude-Einrichtung 5 Dateien \(8 ausgelassen: 8 Namensfilter, 0 Links, 0 Schluessel-Muster oder nicht lesbar\), Skills 0 gesichert, 0 Dateien .*, lokale Repository-Einstellung' -and $r.Text -match 'Claude-persoenlich im Einzelnen .*vom Namensfilter ausgelassen: ')
    Check 'GitHub files, counts and rules exist' ((Test-Path (Join-Path $d1 'GitHub\issues-und-prs.json')) -and (Test-Path (Join-Path $d1 'GitHub\board-karten.json')) -and (Test-Path (Join-Path $d1 'GitHub\ruleset-7.json')) -and ((Get-Content -LiteralPath (Join-Path $d1 'GitHub\zaehlung.txt') -Raw) -match 'Issues:\s+gesichert 2, GitHub 2'))
    Check 'unprotected branch is noted, not an error' ((Get-Content -LiteralPath (Join-Path $d1 'GitHub\schutz-main.json') -Raw) -match 'nicht_lesbar')
    Check 'tool versions file lists git' ((Get-Content -LiteralPath (Join-Path $d1 'Werkzeug-Versionen.txt') -Raw) -match '== Git \(git\)\s+git version')
    $cp = Join-Path $d1 'Claude-persoenlich'
    Check 'personal setup: wanted files are there' ((Test-Path (Join-Path $cp 'skills\mine\sub\x.md')) -and (Test-Path (Join-Path $cp 'agents\a.md')) -and (Test-Path (Join-Path $cp 'settings.json')) -and (Test-Path (Join-Path $cp 'CLAUDE.md')))
    Check 'personal setup: credentials, tokens, keys, .env, .ssh, conversations, caches, plugins are not (also in other case)' (-not (Test-Path (Join-Path $cp '.credentials.json')) -and -not (Test-Path (Join-Path $cp 'projects')) -and -not (Test-Path (Join-Path $cp 'cache')) -and -not (Test-Path (Join-Path $cp 'plugins')) -and @(Get-ChildItem -LiteralPath $d1 -Recurse -Force | Where-Object { $_.Name -match 'credential|token|secret|\.env|key|auth|netrc|\.ssh|id_|\.pem' -and $_.Name -ne 'keybindings.json' -and $_.FullName -notmatch 'GitHub|silver-and-ash.bundle' }).Count -eq 0)
    Check 'local repository setting is saved' (Test-Path (Join-Path $d1 'Repository-lokal\settings.local.json'))

    # Keys: env values become <entfernt>, key-like text removes a file, links are not followed, bad JSON is left out.
    $aussen = Join-Path $work 'aussen'
    New-Item -ItemType Directory -Path $aussen | Out-Null
    Set-Content -LiteralPath (Join-Path $aussen 'outer.txt') -Value 'outside'
    $cl2 = Join-Path $work 'claude2'
    foreach ($d in 'skills\s1', 'projects') { New-Item -ItemType Directory -Path (Join-Path $cl2 $d) | Out-Null }
    Set-Content -LiteralPath (Join-Path $cl2 'settings.json') -Value '{"model":"m","env":{"ANTHROPIC_API_KEY":"sk-ant-FAKEFAKE1","GITHUB_TOKEN":"abc"},"mcpServers":{"x":{"env":{"T":"zzzSECRETzzz"}}}}'
    Set-Content -LiteralPath (Join-Path $cl2 'skills\s1\note.md') -Value 'my token ghp_FAKEFAKEFAKE1234'
    Set-Content -LiteralPath (Join-Path $cl2 'skills\s1\ok.md') -Value 'fine'
    Set-Content -LiteralPath (Join-Path $cl2 'projects\conv.jsonl') -Value 'conversation'
    New-Item -ItemType Junction -Path (Join-Path $cl2 'skills\raus') -Target $aussen | Out-Null
    New-Item -ItemType Junction -Path (Join-Path $cl2 'skills\kreis') -Target $cl2 | Out-Null
    New-Item -ItemType Junction -Path (Join-Path $cl2 'commands') -Target $aussen | Out-Null
    Set-Content -LiteralPath (Join-Path $repo '.claude\settings.local.json') -Value '{"env":{"X":"hidden-value-1"},"permissions":{"allow":["Bash(ls)"]}}'
    $r = Run-Backup -Voll @('-Repo', $repo, '-OhneVault', '-OhneGitHub', '-ClaudeOrdner', $cl2, '-Ziel', $ziel, '-Datum', '2026-03-01')
    $d4 = Join-Path $ziel '2026-03-01'
    $alles = Alle-Text (Join-Path $d4 'Claude-persoenlich')
    $set = Get-Content -LiteralPath (Join-Path $d4 'Claude-persoenlich\settings.json') -Raw -ErrorAction SilentlyContinue
    Check 'env values are replaced, names and other settings stay' ($set -notmatch 'FAKEFAKE1|abc|zzzSECRETzzz' -and $set -match 'ANTHROPIC_API_KEY' -and $set -match '<entfernt>' -and $set -match '"model"' -and $r.Text -match 'env-Werte entfernt in settings.json')
    Check 'file with a key-like pattern is removed, named by file name only, line says MIT AUSLASSUNGEN' ($r.Code -eq 0 -and -not (Test-Path (Join-Path $d4 'Claude-persoenlich\skills\s1\note.md')) -and (Test-Path (Join-Path $d4 'Claude-persoenlich\skills\s1\ok.md')) -and $r.Text -match 'MIT AUSLASSUNGEN \(Schluessel-Muster\): note.md' -and $r.Text -notmatch 'ghp_FAKE' -and $alles -notmatch 'ghp_')
    Check 'links out and in a circle are not followed but named' (-not (Test-Path (Join-Path $d4 'Claude-persoenlich\skills\raus')) -and -not (Test-Path (Join-Path $d4 'Claude-persoenlich\skills\kreis')) -and $alles -notmatch 'outside' -and $alles -notmatch 'conversation' -and $r.Text -match 'Links nicht gefolgt: skills.kreis skills.raus commands' -and -not (Test-Path (Join-Path $d4 'Claude-persoenlich\commands')))
    $lok = Get-Content -LiteralPath (Join-Path $d4 'Repository-lokal\settings.local.json') -Raw -ErrorAction SilentlyContinue
    Check 'local settings: env values replaced too' ($lok -notmatch 'hidden-value-1' -and $lok -match '<entfernt>' -and $r.Text -match 'lokale Repository-Einstellung \(env-Werte entfernt\)')
    Set-Content -LiteralPath (Join-Path $repo '.claude\settings.local.json') -Value '{"permissions":{"allow":["Bash(curl -H github_pat_FAKE12345)"]}}'
    Set-Content -LiteralPath (Join-Path $cl2 'settings.json') -Value '{not json'
    $r = Run-Backup -Voll @('-Repo', $repo, '-OhneVault', '-OhneGitHub', '-ClaudeOrdner', $cl2, '-Ziel', $ziel, '-Datum', '2026-03-02')
    $d5 = Join-Path $ziel '2026-03-02'
    Check 'unreadable settings.json and local settings with a key pattern are left out and named' ($r.Code -eq 0 -and -not (Test-Path (Join-Path $d5 'Claude-persoenlich\settings.json')) -and -not (Test-Path (Join-Path $d5 'Repository-lokal\settings.local.json')) -and $r.Text -match 'MIT AUSLASSUNGEN \(Schluessel-Muster\): .*settings.json' -and $r.Text -match 'lokale Repository-Einstellung MIT AUSLASSUNGEN')
    foreach ($l in 'skills\raus', 'skills\kreis', 'commands') { & cmd.exe /c rmdir (Join-Path $cl2 $l) | Out-Null }
    Set-Content -LiteralPath (Join-Path $repo '.claude\settings.local.json') -Value '{}'

    # Depth limit: an error of the part, not a silent cut.
    $cl3 = Join-Path $work 'claude3'
    $tief = Join-Path $cl3 'skills\a\b\c\d\e\f\g\h\i\j\k\l\m\n'
    New-Item -ItemType Directory -Path $tief | Out-Null
    Set-Content -LiteralPath (Join-Path $tief 'deep.md') -Value 'deep'
    $r = Run-Backup -Voll @('-Repo', $repo, '-OhneVault', '-OhneGitHub', '-ClaudeOrdner', $cl3, '-Ziel', $ziel, '-Datum', '2026-03-03')
    Check 'depth limit reached: exit 1, part named' ($r.Code -eq 1 -and $r.Text -match 'Tiefengrenze' -and $r.Text -match 'Sicherung GESCHEITERT: Teil Claude-persoenlich')
    # Abort halfway: a file with a key pattern was already copied before the depth limit hit. It must not stay in the target.
    New-Item -ItemType Directory -Path (Join-Path $cl3 'skills\0-first') | Out-Null
    Set-Content -LiteralPath (Join-Path $cl3 'skills\0-first\notes.md') -Value 'invented ghp_FAKEFAKEFAKE9876'
    $r = Run-Backup -Voll @('-Repo', $repo, '-OhneVault', '-OhneGitHub', '-ClaudeOrdner', $cl3, '-Ziel', $ziel, '-Datum', '2026-03-04')
    $d6 = Join-Path $ziel '2026-03-04'
    $rest = if (Test-Path (Join-Path $d6 'Claude-persoenlich')) { Alle-Text (Join-Path $d6 'Claude-persoenlich') } else { '' }
    Check 'abort in the middle of copying leaves no file with a key pattern' ($r.Code -eq 1 -and $r.Text -match 'Tiefengrenze' -and $rest -notmatch 'ghp_' -and -not (Test-Path (Join-Path $d6 'Claude-persoenlich\skills\0-first\notes.md')) -and $r.Text -match 'Teilkopie entfernt' -and $r.Text -notmatch 'ghp_FAKE')

    # Hints: UTF-16 without BOM, name filter named, doubled env block.
    $cl4 = Join-Path $work 'claude4'
    foreach ($d in 'skills\s1', 'skills\keybindings-help') { New-Item -ItemType Directory -Path (Join-Path $cl4 $d) | Out-Null }
    [IO.File]::WriteAllBytes((Join-Path $cl4 'skills\s1\wide.md'), [Text.Encoding]::Unicode.GetBytes('x ghp_FAKEFAKEFAKE5555'))
    Set-Content -LiteralPath (Join-Path $cl4 'skills\s1\fine.md') -Value 'fine'
    Set-Content -LiteralPath (Join-Path $cl4 'skills\keybindings-help\a.md') -Value 'a'
    Set-Content -LiteralPath (Join-Path $cl4 'settings.json') -Value '{"model":"m","env":{"API_TOKEN":"zzzDOUBLEzzz"},"env":{}}'
    $r = Run-Backup -Voll @('-Repo', $repo, '-OhneVault', '-OhneGitHub', '-ClaudeOrdner', $cl4, '-Ziel', $ziel, '-Datum', '2026-03-05')
    $d7 = Join-Path $ziel '2026-03-05'
    $alles7 = Alle-Text (Join-Path $d7 'Claude-persoenlich')
    Check 'UTF-16 file without BOM and a key prefix is left out and named' ($r.Code -eq 0 -and -not (Test-Path (Join-Path $d7 'Claude-persoenlich\skills\s1\wide.md')) -and (Test-Path (Join-Path $d7 'Claude-persoenlich\skills\s1\fine.md')) -and $r.Text -match 'MIT AUSLASSUNGEN \(Schluessel-Muster\): .*wide.md')
    Check 'name filter names what it dropped (paths only)' ($r.Text -match 'vom Namensfilter ausgelassen: skills.keybindings-help' -and -not (Test-Path (Join-Path $d7 'Claude-persoenlich\skills\keybindings-help')))
    $set7 = Get-Content -LiteralPath (Join-Path $d7 'Claude-persoenlich\settings.json') -Raw -ErrorAction SilentlyContinue
    Check 'doubled env block: the cleaned object is written, value nowhere, other settings stay' ($r.Code -eq 0 -and $set7 -match '"model"' -and $alles7 -notmatch 'zzzDOUBLEzzz' -and $r.Text -notmatch 'zzzDOUBLEzzz')
    # The two cases of the review of PR 1168: the detection saw only the first value (not a string / already replaced), the second block was empty.
    $cl5 = Join-Path $work 'claude5'
    New-Item -ItemType Directory -Path $cl5 | Out-Null
    $doppelt = @{ 'a' = '{"env":{"N":1,"API_TOKEN":"zzzLEAK2zzz"},"env":{}}'; 'b' = '{"env":{"A":"<entfernt>","API_TOKEN":"zzzLEAK3zzz"},"env":{}}' }
    $nn = 6
    foreach ($fall in 'a', 'b') {
        Set-Content -LiteralPath (Join-Path $cl5 'settings.json') -Value $doppelt[$fall]
        Set-Content -LiteralPath (Join-Path $repo '.claude\settings.local.json') -Value $doppelt[$fall]
        $r = Run-Backup -Voll @('-Repo', $repo, '-OhneVault', '-OhneGitHub', '-ClaudeOrdner', $cl5, '-Ziel', $ziel, '-Datum', "2026-03-0$nn")
        $dd = Join-Path $ziel "2026-03-0$nn"
        $voll5 = Alle-Text $dd
        $s5 = Get-Content -LiteralPath (Join-Path $dd 'Claude-persoenlich\settings.json') -Raw -ErrorAction SilentlyContinue
        $l5 = Get-Content -LiteralPath (Join-Path $dd 'Repository-lokal\settings.local.json') -Raw -ErrorAction SilentlyContinue
        Check "doubled env block, case $fall (review of PR 1168): value in no file of the backup, files written as cleaned object" ($r.Code -eq 0 -and $voll5 -notmatch 'zzzLEAK' -and $r.Text -notmatch 'zzzLEAK' -and $s5 -match '^\{"env":\{\}\}\s*$' -and $l5 -match '^\{"env":\{\}\}\s*$')
        $nn++
    }
    Set-Content -LiteralPath (Join-Path $repo '.claude\settings.local.json') -Value '{}'


    # --- Skills folder (the folder the skill links point to), issue #1172 ---
    $sk = Join-Path $work 'skillsq'
    foreach ($d in 'meinskill', 'zweiter', 'keybindings-help') { New-Item -ItemType Directory -Path (Join-Path $sk $d) | Out-Null }
    Set-Content -LiteralPath (Join-Path $sk 'meinskill\SKILL.md') -Value 'skill'
    Set-Content -LiteralPath (Join-Path $sk 'meinskill\config.json') -Value '{"name":"x","env":{"MY_VAR":"zzzSKENVzzz"}}'
    Set-Content -LiteralPath (Join-Path $sk 'meinskill\notes.md') -Value 'invented ghp_FAKEFAKEFAKE7777'
    Set-Content -LiteralPath (Join-Path $sk 'meinskill\api-token.txt') -Value 'no'
    Set-Content -LiteralPath (Join-Path $sk 'zweiter\y.md') -Value 'y'
    Set-Content -LiteralPath (Join-Path $sk 'keybindings-help\a.md') -Value 'a'
    New-Item -ItemType Junction -Path (Join-Path $sk 'raus') -Target $aussen | Out-Null
    $r = Run-Backup -Voll @('-Repo', $repo, '-OhneVault', '-OhneGitHub', '-ClaudeOrdner', $cl, '-SkillsOrdner', $sk, '-Ziel', $ziel, '-Datum', '2026-05-01')
    $d8 = Join-Path $ziel '2026-05-01\Skills-agents'
    $cfg = Get-Content -LiteralPath (Join-Path $d8 'meinskill\config.json') -Raw -ErrorAction SilentlyContinue
    $alles8 = Alle-Text $d8
    Check 'skills folder: own part, number of skills in the line, wanted files are there' ($r.Code -eq 0 -and $r.Text -match 'Skills 2 gesichert, 3 Dateien \(4 ausgelassen: 2 Namensfilter, 1 Links, 1 Schluessel-Muster oder nicht lesbar\)' -and (Test-Path (Join-Path $d8 'meinskill\SKILL.md')) -and (Test-Path (Join-Path $d8 'zweiter\y.md')))
    Check 'skills folder: name filter, key pattern, env block and links work as for the Claude folder' (-not (Test-Path (Join-Path $d8 'meinskill\api-token.txt')) -and -not (Test-Path (Join-Path $d8 'keybindings-help')) -and -not (Test-Path (Join-Path $d8 'meinskill\notes.md')) -and $alles8 -notmatch 'ghp_|zzzSKENVzzz|outside' -and $cfg -match '<entfernt>' -and $cfg -match '"name"' -and -not (Test-Path (Join-Path $d8 'raus')) -and $r.Text -match 'Skills-agents im Einzelnen .*Links nicht gefolgt: skills.raus' -and $r.Text -match 'MIT AUSLASSUNGEN \(Schluessel-Muster\): notes.md')
    & cmd.exe /c rmdir (Join-Path $sk 'raus') | Out-Null
    $r = Run-Backup -Voll @('-Repo', $repo, '-OhneVault', '-OhneGitHub', '-ClaudeOrdner', $cl, '-SkillsOrdner', (Join-Path $work 'gibt-es-nicht'), '-Ziel', $ziel, '-Datum', '2026-05-02')
    Check 'skills folder missing: noted, not a failure' ($r.Code -eq 0 -and $r.Text -match 'ohne Skills-Ordner' -and -not (Test-Path (Join-Path $ziel '2026-05-02\Skills-agents')))

    # --- Numbers only in the line (and with -NurZahlen everywhere): no names or paths from the Claude folder reach the QC protocol ---
    $priv = Join-Path $work 'privat-koeder'
    $clp = Join-Path $priv 'claude'; $skp = Join-Path $priv 'skills'
    foreach ($d in 'skills\koederskill', 'agents') { New-Item -ItemType Directory -Path (Join-Path $clp $d) | Out-Null }
    foreach ($d in 'skill-eins', 'skill-key') { New-Item -ItemType Directory -Path (Join-Path $skp $d) | Out-Null }
    Set-Content -LiteralPath (Join-Path $clp 'skills\koederskill\koeder-token.md') -Value 'no'
    Set-Content -LiteralPath (Join-Path $clp 'skills\koederskill\leak-koeder.md') -Value 'invented ghp_FAKEFAKEFAKE1212'
    Set-Content -LiteralPath (Join-Path $clp 'skills\koederskill\ok.md') -Value 'fine'
    Set-Content -LiteralPath (Join-Path $clp 'agents\koeder-secret.md') -Value 'no'
    Set-Content -LiteralPath (Join-Path $skp 'skill-eins\ok.md') -Value 'fine'
    Set-Content -LiteralPath (Join-Path $skp 'skill-eins\koeder-password.md') -Value 'no'
    Set-Content -LiteralPath (Join-Path $skp 'skill-key\x.md') -Value 'x'
    New-Item -ItemType Junction -Path (Join-Path $skp 'koeder-link') -Target $aussen | Out-Null
    $r = Run-Backup -Voll @('-Repo', $repo, '-OhneVault', '-OhneGitHub', '-ClaudeOrdner', $clp, '-SkillsOrdner', $skp, '-Ziel', $ziel, '-Datum', '2026-05-03')
    $okZeile = @($r.Text -split "`n" | Where-Object { $_ -match '^Sicherung ok: ' })[0]
    Check 'ok line has numbers only: no file name, no path of the Claude or skills folder' ($r.Code -eq 0 -and $okZeile -match 'Claude-Einrichtung 1 Dateien \(3 ausgelassen: 2 Namensfilter, 0 Links, 1 Schluessel-Muster oder nicht lesbar\)' -and $okZeile -match 'Skills 1 gesichert, 1 Dateien \(3 ausgelassen: 2 Namensfilter, 1 Links, 0 Schluessel-Muster' -and $okZeile -notmatch 'koeder|privat' -and $okZeile -notmatch 'skill-key|leak')
    Check 'the names stay in the output of the window' ($r.Text -match 'koeder-token.md' -and $r.Text -match 'koeder-link' -and $r.Text -match 'leak-koeder.md')
    $r = Run-Backup -Voll @('-Repo', $repo, '-OhneVault', '-OhneGitHub', '-ClaudeOrdner', $clp, '-SkillsOrdner', $skp, '-Ziel', $ziel, '-Datum', '2026-05-04', '-NurZahlen')
    Check '-NurZahlen: the whole output has no name and no path from the folders of the user, the numbers are still there' ($r.Code -eq 0 -and $r.Text -notmatch 'koeder|privat|skill-key|leak' -and $r.Text -match 'Claude-Einrichtung 1 Dateien \(3 ausgelassen: 2 Namensfilter' -and $r.Text -match 'Skills 1 gesichert')
    # Failures name no path either: depth limit (the folder name stays out) and an exception text that carries the path of a locked source file.
    New-Item -ItemType Directory -Path (Join-Path $clp 'skills\koederskill\a\b\c\d\e\f\g\h\i\j\k\l\m\n') -Force | Out-Null
    $r = Run-Backup -Voll @('-Repo', $repo, '-OhneVault', '-OhneGitHub', '-ClaudeOrdner', $clp, '-SkillsOrdner', $skp, '-Ziel', $ziel, '-Datum', '2026-05-05', '-NurZahlen')
    Check '-NurZahlen: failure by depth limit names no folder' ($r.Code -eq 1 -and $r.Text -match 'Teil Claude-persoenlich GESCHEITERT: Tiefengrenze erreicht \(Teilkopie entfernt' -and $r.Text -notmatch 'koeder|privat')
    Remove-Item -LiteralPath (Join-Path $clp 'skills\koederskill\a') -Recurse -Force
    $lock = [IO.File]::Open((Join-Path $clp 'skills\koederskill\ok.md'), 'Open', 'Read', 'None')
    try { $r = Run-Backup -Voll @('-Repo', $repo, '-OhneVault', '-OhneGitHub', '-ClaudeOrdner', $clp, '-SkillsOrdner', $skp, '-Ziel', $ziel, '-Datum', '2026-05-06', '-NurZahlen') } finally { $lock.Close() }
    Check '-NurZahlen: an exception text with the path of a locked file shows <Pfad> instead' ($r.Code -eq 1 -and $r.Text -match 'Teil Claude-persoenlich GESCHEITERT: .*<Pfad>' -and $r.Text -notmatch 'koeder|privat')
    & cmd.exe /c rmdir (Join-Path $skp 'koeder-link') | Out-Null

    # --- Searches in the raw bytes, the limit of 20 names, a partial copy that cannot be removed (issue #1172) ---
    $cl6 = Join-Path $work 'claude6'
    foreach ($d in 'skills\s1', 'agents') { New-Item -ItemType Directory -Path (Join-Path $cl6 $d) | Out-Null }
    $b16 = [Text.Encoding]::Unicode.GetBytes('x ghp_FAKEFAKEFAKE3131')
    [IO.File]::WriteAllBytes((Join-Path $cl6 'skills\s1\odd.md'), ([byte[]]@(0x41) + $b16))                                     # UTF-16LE after one byte: odd offset
    [IO.File]::WriteAllBytes((Join-Path $cl6 'skills\s1\nulbyte.md'), ([byte[]]@(0, 0) + [Text.Encoding]::ASCII.GetBytes('x ghp_FAKEFAKEFAKE4141')))   # ASCII text after a NUL
    Set-Content -LiteralPath (Join-Path $cl6 'skills\s1\fine.md') -Value 'fine'
    foreach ($i in 1..21) { Set-Content -LiteralPath (Join-Path $cl6 ('agents\token{0:00}.md' -f $i)) -Value 'no' }
    $r = Run-Backup -Voll @('-Repo', $repo, '-OhneVault', '-OhneGitHub', '-ClaudeOrdner', $cl6, '-Ziel', $ziel, '-Datum', '2026-05-07')
    $d9 = Join-Path $ziel '2026-05-07\Claude-persoenlich'
    Check 'UTF-16 after one byte (odd offset) is found in the raw bytes, left out and named' ($r.Code -eq 0 -and -not (Test-Path (Join-Path $d9 'skills\s1\odd.md')) -and $r.Text -match 'MIT AUSLASSUNGEN \(Schluessel-Muster\): .*odd.md')
    Check 'ASCII text after a NUL is found in the raw bytes, left out and named' (-not (Test-Path (Join-Path $d9 'skills\s1\nulbyte.md')) -and $r.Text -match 'MIT AUSLASSUNGEN \(Schluessel-Muster\): .*nulbyte.md' -and (Test-Path (Join-Path $d9 'skills\s1\fine.md')))
    Check 'name filter: 21 names, the first 20 are listed, then "und 1 weitere"' ($r.Text -match 'token20\.md' -and $r.Text -notmatch 'token21\.md' -and $r.Text -match '\(und 1 weitere\)' -and $r.Text -match '21 Namensfilter')
    # The partial copy cannot be removed: a stand-in process holds a copied file open (it may be read, not deleted) until the run is over.
    $sperre = Join-Path $work 'sperre.ps1'
    Set-Content -LiteralPath $sperre -Value @'
param($datei, $stop, $marker)
$ende = (Get-Date).AddSeconds(150)
$fs = $null
while ((Get-Date) -lt $ende -and -not $fs) { try { $fs = [IO.File]::Open($datei, 'Open', 'Read', 'Read') } catch { Start-Sleep -Milliseconds 5 } }
if ($fs) { Set-Content -LiteralPath $marker -Value 'gesperrt' }
while ((Get-Date) -lt $ende -and -not (Test-Path -LiteralPath $stop)) { Start-Sleep -Milliseconds 100 }
if ($fs) { $fs.Close() }
'@
    $cl7 = Join-Path $work 'claude7'
    New-Item -ItemType Directory -Path (Join-Path $cl7 'skills\0-first'), (Join-Path $cl7 'skills\1-viele'), (Join-Path $cl7 'skills\z-tief\a\b\c\d\e\f\g\h\i\j\k\l\m\n') | Out-Null
    Set-Content -LiteralPath (Join-Path $cl7 'skills\0-first\notes.md') -Value 'invented ghp_FAKEFAKEFAKE8888'
    foreach ($i in 1..400) { Set-Content -LiteralPath (Join-Path $cl7 ('skills\1-viele\f{0:000}.md' -f $i)) -Value 'x' }
    $stopDatei = Join-Path $work 'stop.txt'; $markeDatei = Join-Path $work 'marke.txt'
    $zielDatei = Join-Path $ziel '2026-05-08\Claude-persoenlich\skills\0-first\notes.md'
    $locker = Start-Process -FilePath 'powershell.exe' -ArgumentList @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $sperre, $zielDatei, $stopDatei, $markeDatei) -PassThru -WindowStyle Hidden
    try { $r = Run-Backup -Voll @('-Repo', $repo, '-OhneVault', '-OhneGitHub', '-ClaudeOrdner', $cl7, '-Ziel', $ziel, '-Datum', '2026-05-08') }
    finally {
        Set-Content -LiteralPath $stopDatei -Value 'stop'
        if (-not $locker.WaitForExit(20000)) { try { $locker.Kill() } catch { } }
    }
    Check 'partial copy cannot be removed: the message says so and names the folder' ((Test-Path -LiteralPath $markeDatei) -and $r.Code -eq 1 -and $r.Text -match 'Tiefengrenze' -and $r.Text -match 'Teilkopie konnte NICHT entfernt werden: .*Claude-persoenlich' -and $r.Text -notmatch 'Teilkopie entfernt')

    # --- Review of PR 1174: JSON that cannot be cleaned, env as list or text, escaped characters ---
    $skj = Join-Path $work 'skillsj'; $clj = Join-Path $work 'claudej'
    foreach ($d in (Join-Path $skj 'geheimskill\sub'), (Join-Path $clj 'agents\sub')) { New-Item -ItemType Directory -Path $d -Force | Out-Null }
    Set-Content -LiteralPath (Join-Path $skj 'geheimskill\config.json') -Value '{"env":{"API_TOKEN":"zzzRAWzzz"},}'
    Set-Content -LiteralPath (Join-Path $skj 'geheimskill\sub\c.json') -Value '{"x":1, // comment'
    Set-Content -LiteralPath (Join-Path $skj 'geheimskill\liste.json') -Value '{"env":["API_TOKEN=zzzLISTzzz"],"b":{"env":"zzzTEXTzzz"}}'
    Set-Content -LiteralPath (Join-Path $skj 'geheimskill\escape.json') -Value '{"a":"\\u003cb","c":"\u003ctag\u003e","env":{"K":"zzzESCzzz"}}'
    Set-Content -LiteralPath (Join-Path $skj 'geheimskill\SKILL.md') -Value 'skill'
    Set-Content -LiteralPath (Join-Path $clj 'agents\sub\kaputt.json') -Value '{"env":{"API_TOKEN":"zzzRAW2zzz"},}'
    Set-Content -LiteralPath (Join-Path $clj 'agents\gut.md') -Value 'fine'
    $r = Run-Backup -Voll @('-Repo', $repo, '-OhneVault', '-OhneGitHub', '-ClaudeOrdner', $clj, '-SkillsOrdner', $skj, '-Ziel', $ziel, '-Datum', '2026-05-09')
    $dj = Join-Path $ziel '2026-05-09'
    $allj = (Alle-Text (Join-Path $dj 'Skills-agents')) + (Alle-Text (Join-Path $dj 'Claude-persoenlich'))
    Check 'JSON that cannot be cleaned (comma at the end, comment) is never copied raw: left out, counted, named' ($r.Code -eq 0 -and $allj -notmatch 'zzzRAW' -and -not (Test-Path (Join-Path $dj 'Skills-agents\geheimskill\config.json')) -and -not (Test-Path (Join-Path $dj 'Claude-persoenlich\agents\sub\kaputt.json')) -and $r.Text -match 'JSON nicht lesbar, ausgelassen: .*config\.json' -and $r.Text -match 'JSON nicht lesbar, ausgelassen: .*kaputt\.json' -and $r.Text -match 'MIT AUSLASSUNGEN: 2 JSON-Dateien nicht lesbar' -and $r.Text -match 'MIT AUSLASSUNGEN: 1 JSON-Dateien nicht lesbar')
    $okj = @($r.Text -split "`n" | Where-Object { $_ -match '^Sicherung ok: ' })[0]
    Check 'unreadable JSON: the ok line has the number only, no file name' ($okj -match 'Claude-Einrichtung 1 Dateien \(1 ausgelassen: 0 Namensfilter, 0 Links, 1 Schluessel' -and $okj -notmatch 'kaputt|config')
    Check 'env as list or text: emptied, no value in the backup, all other files stay' ($allj -notmatch 'zzzLIST|zzzTEXT|zzzESC' -and (Test-Path (Join-Path $dj 'Skills-agents\geheimskill\liste.json')) -and (Test-Path (Join-Path $dj 'Skills-agents\geheimskill\SKILL.md')))
    $esc = Get-Content -LiteralPath (Join-Path $dj 'Skills-agents\geheimskill\escape.json') -Raw -ErrorAction SilentlyContinue
    $escOk = $false
    try { Add-Type -AssemblyName System.Web.Extensions; $o = (New-Object System.Web.Script.Serialization.JavaScriptSerializer).DeserializeObject($esc); $escOk = ($o['a'] -ceq '\u003cb') -and ($o['c'] -ceq '<tag>') } catch { }
    Check 'escaped characters: the copy is still valid JSON, a backslash before u003c stays, a real escape becomes a character' $escOk
    # Review 2 of PR 1174: keybindings.json and other JSON-like names in the personal folders
    $sk2 = Join-Path $work 'skills-r2'; $cl2 = Join-Path $work 'claude-r2'
    New-Item -ItemType Directory -Path (Join-Path $sk2 'sk') -Force | Out-Null; New-Item -ItemType Directory -Path (Join-Path $cl2 'agents') -Force | Out-Null
    Set-Content -LiteralPath (Join-Path $cl2 'keybindings.json') -Value '{"env":{"TOKEN":"zzzKEYBzzz"}}'
    Set-Content -LiteralPath (Join-Path $cl2 'agents\x.json.bak') -Value '{"env":{"TOKEN":"zzzBAKCzzz"}}'
    Set-Content -LiteralPath (Join-Path $cl2 'agents\y.jsonc') -Value '{"env":{"TOKEN":"zzzJSONCzzz"}}'
    Set-Content -LiteralPath (Join-Path $sk2 'sk\settings.json.bak') -Value '{"env":{"TOKEN":"zzzBAKSzzz"}}'
    Set-Content -LiteralPath (Join-Path $sk2 'sk\m.json5') -Value '{"env":{"TOKEN":"zzzJ5zzz"}}'
    Set-Content -LiteralPath (Join-Path $sk2 'sk\SKILL.md') -Value 'skill'
    $r = Run-Backup -Voll @('-Repo', $repo, '-OhneVault', '-OhneGitHub', '-ClaudeOrdner', $cl2, '-SkillsOrdner', $sk2, '-Ziel', $ziel, '-Datum', '2026-05-14')
    $d2 = Join-Path $ziel '2026-05-14'
    $all2 = (Alle-Text (Join-Path $d2 'Skills-agents')) + (Alle-Text (Join-Path $d2 'Claude-persoenlich'))
    $kb = Get-Content -LiteralPath (Join-Path $d2 'Claude-persoenlich\keybindings.json') -Raw -ErrorAction SilentlyContinue
    Check 'keybindings.json (parsable): cleaned like settings.json, value in no file, the file is there' ($r.Code -eq 0 -and $null -ne $kb -and $kb -match 'entfernt' -and $kb -notmatch 'zzzKEYB')
    Check '.json.bak, .jsonc, .json5: left out and counted in both parts, value in no file' ($all2 -notmatch 'zzzBAK|zzzJSONC|zzzJ5' -and -not (Test-Path (Join-Path $d2 'Skills-agents\sk\settings.json.bak')) -and ([regex]::Matches($r.Text, 'MIT AUSLASSUNGEN: 2 JSON-Dateien nicht lesbar').Count -eq 2) -and (Test-Path (Join-Path $d2 'Skills-agents\sk\SKILL.md')))
    Set-Content -LiteralPath (Join-Path $cl2 'keybindings.json') -Value '{"env":{"TOKEN":"zzzKEYB2zzz"},}'
    $r = Run-Backup -Voll @('-Repo', $repo, '-OhneVault', '-OhneGitHub', '-ClaudeOrdner', $cl2, '-SkillsOrdner', $sk2, '-Ziel', $ziel, '-Datum', '2026-05-15')
    $d3 = Join-Path $ziel '2026-05-15'
    Check 'keybindings.json (not parsable): left out and counted, value in no file' ($r.Code -eq 0 -and -not (Test-Path (Join-Path $d3 'Claude-persoenlich\keybindings.json')) -and (Alle-Text (Join-Path $d3 'Claude-persoenlich')) -notmatch 'zzzKEYB' -and $r.Text -match 'Claude-Einrichtung 0 Dateien \(3 ausgelassen: 0 Namensfilter, 0 Links, 3 Schluessel' -and $r.Text -match 'MIT AUSLASSUNGEN: 1 Dateien mit Schluessel-Muster')
    # Failure texts: no path of the user folder, also with single quotes or without quotes (English system messages), up to the QC protocol.
    $r = Run-Backup -Voll @('-Repo', $repo, '-OhneVault', '-OhneGitHub', '-ClaudeOrdner', (Join-Path $work 'koeder-fehlt\claude'), '-SkillsOrdner', $skj, '-Ziel', $ziel, '-Datum', '2026-05-10', '-NurZahlen')
    Check '-NurZahlen: a missing Claude folder names no path of the user folder (error text of the part)' ($r.Code -eq 1 -and $r.Text -match 'Teil Claude-persoenlich GESCHEITERT: Claude-Ordner fehlt' -and $r.Text -notmatch 'koeder|Users')
    $ast = [System.Management.Automation.Language.Parser]::ParseFile((Join-Path $PSScriptRoot 'datensicherung.ps1'), [ref]$null, [ref]$null)
    foreach ($fn in 'Hide-Pfad', 'Hide-Fehler') { . ([scriptblock]::Create(($ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $n.Name -eq $fn }, $true)[0].Extent.Text))) }
    $NurZahlen = [switch]$true; $ClaudeOrdner = Join-Path $env:USERPROFILE '.claude'; $SkillsOrdner = Join-Path $env:USERPROFILE '.agents\skills'
    $env:USERPROFILE = $env:USERPROFILE
    $h1 = Hide-Fehler "Cannot access the file 'D:\otherdir\koederskill\x.md' because it is being used by another process."
    $h2 = Hide-Fehler 'Access to the path D:\otherdir\koederskill\x.md is denied.'
    $h3 = Hide-Fehler "$env:USERPROFILE\koederdir\y.md could not be read"
    Check 'Hide-Fehler: paths in single quotes (with drive) and without quotes are masked, the sentence stays' ($h1 -notmatch 'koeder|otherdir' -and $h2 -notmatch 'koeder|otherdir' -and $h3 -notmatch 'koeder' -and $h1 -match 'because it is being used')
    $h4 = Hide-Fehler "Cannot find path '\\server\share\geheimdir\x.md' because it does not exist."
    $h5 = Hide-Fehler "Cannot find path 'geheimdir\x.md' because it does not exist."
    Check 'Hide-Fehler: UNC paths and relative paths in single quotes are masked, the sentence stays' ($h4 -notmatch 'geheimdir|server|share' -and $h5 -notmatch 'geheimdir' -and $h4 -match "'<Pfad>' because it does not exist" -and $h5 -match "'<Pfad>' because it does not exist")
    $NurZahlen = [switch]$false
    Check 'Hide-Fehler: without -NurZahlen the text stays as it is' ((Hide-Fehler $h1) -eq $h1 -and (Hide-Fehler 'C:\x\y') -eq 'C:\x\y')
    # The folder of the skills is itself a link: not followed, said so, nothing from the target in the backup.
    $skl = Join-Path $work 'skills-link'
    New-Item -ItemType Junction -Path $skl -Target $aussen | Out-Null
    $r = Run-Backup -Voll @('-Repo', $repo, '-OhneVault', '-OhneGitHub', '-ClaudeOrdner', $cl, '-SkillsOrdner', $skl, '-Ziel', $ziel, '-Datum', '2026-05-11')
    Check 'skills folder is itself a link: not followed, 0 skills, nothing from the target in the backup' ($r.Code -eq 0 -and $r.Text -match 'Skills-Ordner ist selbst ein Link' -and -not (Test-Path (Join-Path $ziel '2026-05-11\Skills-agents')))
    & cmd.exe /c rmdir $skl | Out-Null
    # A skills path that cannot be looked at (not "does not exist") is a reported failure, not a note.
    $r = Run-Backup -Voll @('-Repo', $repo, '-OhneVault', '-OhneGitHub', '-ClaudeOrdner', $cl, '-SkillsOrdner', (Join-Path $work 'skills|unlesbar'), '-Ziel', $ziel, '-Datum', '2026-05-13')
    Check 'skills path that cannot be read (not just missing): the part fails with a failure text, no note of success' ($r.Code -eq 1 -and $r.Text -match 'Teil Skills GESCHEITERT: Skills-Ordner nicht lesbar' -and $r.Text -notmatch 'ohne Skills-Ordner')
    # No access to the skills folder is a reported failure, not a success.
    $skn = Join-Path $work 'skills-gesperrt'
    New-Item -ItemType Directory -Path (Join-Path $skn 'ein-skill') -Force | Out-Null
    Set-Content -LiteralPath (Join-Path $skn 'ein-skill\SKILL.md') -Value 'x'
    & icacls.exe $skn /deny "$($env:USERNAME):(RD)" 2>&1 | Out-Null
    try { $r = Run-Backup -Voll @('-Repo', $repo, '-OhneVault', '-OhneGitHub', '-ClaudeOrdner', $cl, '-SkillsOrdner', $skn, '-Ziel', $ziel, '-Datum', '2026-05-12') }
    finally { & icacls.exe $skn /remove:d $env:USERNAME 2>&1 | Out-Null }
    Check 'skills folder without access: the part fails (exit 1), it is not reported as missing' ($r.Code -eq 1 -and $r.Text -match 'Teil Skills GESCHEITERT' -and $r.Text -notmatch 'ohne Skills-Ordner')

    # --- Issue #1179: every name with .json in it (any case) and the .obsidian folder of the vault ---
    $cl8 = Join-Path $work 'claude-n'; $sk8 = Join-Path $work 'skills-n'
    New-Item -ItemType Directory -Path (Join-Path $cl8 'agents'), (Join-Path $sk8 's1') -Force | Out-Null
    $koeder = '{"env":{"TOKEN":"zzzNAMEzzz"}}'
    foreach ($n8 in 'a.jsonl', 'b.json~', 'c.json_bak', 'd.json-alt', 'e.json_old', 'F.Json.BAK', 'G.JSONL', 'H.JSON') { Set-Content -LiteralPath (Join-Path $cl8 "agents\$n8") -Value $koeder }
    foreach ($n8 in 'x.jsonl', 'y.json~', 'Z.Json.BAK', 'Q.JSON') { Set-Content -LiteralPath (Join-Path $sk8 "s1\$n8") -Value $koeder }
    Set-Content -LiteralPath (Join-Path $cl8 'agents\ok.md') -Value 'fine'
    Set-Content -LiteralPath (Join-Path $sk8 's1\SKILL.md') -Value 'skill'
    $r = Run-Backup -Voll @('-Repo', $repo, '-OhneVault', '-OhneGitHub', '-ClaudeOrdner', $cl8, '-SkillsOrdner', $sk8, '-Ziel', $ziel, '-Datum', '2026-06-01')
    $d10 = Join-Path $ziel '2026-06-01'
    $all10 = (Alle-Text (Join-Path $d10 'Claude-persoenlich')) + (Alle-Text (Join-Path $d10 'Skills-agents'))
    Check '.jsonl, .json~, .json_bak, .json-alt, .json_old, .Json.BAK, .JSONL: left out in both parts, value in no file' ($r.Code -eq 0 -and $all10 -notmatch 'zzzNAME' -and $r.Text -notmatch 'zzzNAME' -and @(Get-ChildItem -LiteralPath $d10 -Recurse -File -Force | Where-Object { $_.Name -match '(?i)\.json' -and $_.Name -notmatch '(?i)\.json$' }).Count -eq 0)
    Check 'those names are counted: 7 in the Claude part, 3 in the skills part (own counts, numbers only in the line)' ($r.Text -match 'MIT AUSLASSUNGEN: 7 JSON-Dateien nicht lesbar' -and $r.Text -match 'MIT AUSLASSUNGEN: 3 JSON-Dateien nicht lesbar' -and $r.Text -match 'Claude-Einrichtung 2 Dateien \(7 ausgelassen' -and $r.Text -match 'Skills 1 gesichert, 2 Dateien \(3 ausgelassen')
    Check 'a name that ends exactly in .json in capitals (.JSON) is cleaned, not left out' ((Test-Path (Join-Path $d10 'Claude-persoenlich\agents\H.JSON')) -and (Test-Path (Join-Path $d10 'Skills-agents\s1\Q.JSON')) -and (Get-Content -LiteralPath (Join-Path $d10 'Skills-agents\s1\Q.JSON') -Raw) -match 'entfernt')

    $vault2 = Join-Path $work 'vault-obs'
    foreach ($d in 'Retros', '.obsidian\plugins\x', '.obsidian\plugins\y', '.obsidian\snippets', '.obsidian\themes\t') { New-Item -ItemType Directory -Path (Join-Path $vault2 $d) -Force | Out-Null }
    $obsDateien = @{
        'note.md' = 'note'; 'Retros\retro.md' = 'retro'
        '.obsidian\app.json' = '{"theme":"x","env":{"K":"zzzOBSENVzzz"}}'; '.obsidian\hotkeys.json' = '{"a":1}'; '.obsidian\broken.json' = '{"x":1,}'
        '.obsidian\themes\t\conf.json' = '{"t":"ghp_FAKEFAKEFAKE0001"}'
        '.obsidian\plugins\x\data.json' = '{"apiKey":"zzzPLUGKEYzzz"}'; '.obsidian\plugins\x\data.json~' = 'zzzPLUGKEY2zzz'; '.obsidian\plugins\x\main.js' = 'code'
        '.obsidian\plugins\y\settings.JSON' = '{"apiKey":"zzzPLUGKEY3zzz"}'
        '.obsidian\snippets\style.css' = 'css'; '.obsidian\snippets\old.jsonl' = '{"apiKey":"zzzSNIPzzz"}'; '.obsidian\workspace.JSON.bak' = '{"apiKey":"zzzWSBAKzzz"}' }
    foreach ($k in $obsDateien.Keys) { Set-Content -LiteralPath (Join-Path $vault2 $k) -Value $obsDateien[$k] }
    $r = Run-Backup @('-Ziel', $ziel, '-Repo', $repo, '-Vault', $vault2, '-Datum', '2026-06-02')
    $dv = Join-Path $ziel '2026-06-02\Obsidian-Gamedev'
    $allv = Alle-Text $dv
    Check 'vault with .obsidian: no value of a plugin file, a .json-named file or a key-like file in the backup' ($r.Code -eq 0 -and $allv -notmatch 'zzzPLUGKEY|zzzSNIP|zzzWSBAK|zzzOBSENV|ghp_FAKE' -and $r.Text -notmatch 'zzz|ghp_FAKE' -and -not (Test-Path (Join-Path $dv '.obsidian\plugins\x\data.json')) -and -not (Test-Path (Join-Path $dv '.obsidian\plugins\y\settings.JSON')) -and -not (Test-Path (Join-Path $dv '.obsidian\snippets\old.jsonl')) -and -not (Test-Path (Join-Path $dv '.obsidian\workspace.JSON.bak')))
    Check 'vault with .obsidian: counts in the line (6 files, 5 left out by name or plugins, 2 unreadable or key-like, 1 cleaned)' ($r.Text -match 'Vault 6 Dateien \(\.obsidian: 5 JSON ausgelassen \(plugins und andere Namen\), MIT AUSLASSUNGEN: 2 JSON nicht lesbar oder mit Schluessel-Muster, env-Werte entfernt in 1 JSON\)')
    $appKopie = Get-Content -LiteralPath (Join-Path $dv '.obsidian\app.json') -Raw -ErrorAction SilentlyContinue
    Check 'vault with .obsidian: notes, plugin code, css and plain settings stay unchanged; app.json cleaned, names on their own line' ((Get-Content -LiteralPath (Join-Path $dv 'note.md') -Raw).Trim() -eq 'note' -and (Test-Path (Join-Path $dv '.obsidian\plugins\x\main.js')) -and (Test-Path (Join-Path $dv '.obsidian\snippets\style.css')) -and (Get-Content -LiteralPath (Join-Path $dv '.obsidian\hotkeys.json') -Raw) -match '"a":1' -and $appKopie -match '"theme"' -and $appKopie -match 'entfernt' -and $r.Text -match '\.obsidian im Einzelnen .*data\.json')
    $r = Run-Backup @('-Ziel', $ziel, '-Repo', $repo, '-Vault', $vault2, '-Datum', '2026-06-03', '-NurZahlen')
    Check 'vault with .obsidian and -NurZahlen: numbers only, no file name of the vault in the output' ($r.Code -eq 0 -and $r.Text -match 'Vault 6 Dateien \(\.obsidian: 5 JSON ausgelassen' -and $r.Text -notmatch 'data\.json|broken|conf\.json|workspace|old\.jsonl|settings\.JSON')

    # --- Review of PR 1182: nested .obsidian, relative paths, links, no raw files after a failure ---
    function New-Vault([string]$name, [hashtable]$dateien) {
        $v = Join-Path $work $name
        New-Item -ItemType Directory -Path $v -Force | Out-Null
        foreach ($k in $dateien.Keys) { $f = Join-Path $v $k; New-Item -ItemType Directory -Path (Split-Path -Parent $f) -Force | Out-Null; Set-Content -LiteralPath $f -Value $dateien[$k] }
        return $v
    }
    $vault3 = New-Vault 'vault-nest' @{ 'note.md' = 'note'; '.obsidian\app.json' = '{"a":1}'; 'Projekte\Unter\n.md' = 'n'
        'Projekte\Unter\.obsidian\app.json' = '{"env":{"K":"zzzNESTENVzzz"}}'; 'Projekte\Unter\.obsidian\s.css' = 'css'
        'Projekte\Unter\.obsidian\plugins\p\data.json' = '{"apiKey":"zzzNESTEDzzz"}' }
    $r = Run-Backup @('-Ziel', $ziel, '-Repo', $repo, '-Vault', $vault3, '-Datum', '2026-06-04')
    $dn = Join-Path $ziel '2026-06-04\Obsidian-Gamedev'
    Check 'nested .obsidian: plugin value and env value in no file, plugin file absent, other files there' ($r.Code -eq 0 -and (Alle-Text $dn) -notmatch 'zzzNEST' -and -not (Test-Path (Join-Path $dn 'Projekte\Unter\.obsidian\plugins\p\data.json')) -and (Test-Path (Join-Path $dn 'Projekte\Unter\.obsidian\s.css')) -and (Test-Path (Join-Path $dn 'Projekte\Unter\n.md')))
    Check 'nested .obsidian: counts in the line (5 files, 1 left out, 1 cleaned)' ($r.Text -match 'Vault 5 Dateien \(\.obsidian: 1 JSON ausgelassen \(plugins und andere Namen\), env-Werte entfernt in 1 JSON\)')

    Push-Location $work
    try { $r = Run-Backup @('-Ziel', '.\ziel-rel', '-Repo', $repo, '-Vault', '.\vault-obs', '-Datum', '2026-06-05') } finally { Pop-Location }
    $dr = Join-Path $work 'ziel-rel\2026-06-05\Obsidian-Gamedev'
    Check 'relative -Vault and -Ziel: no plugin value in the backup, plugin file absent, counts right' ($r.Code -eq 0 -and (Test-Path $dr) -and (Alle-Text $dr) -notmatch 'zzzPLUGKEY|zzzSNIP|zzzOBSENV' -and -not (Test-Path (Join-Path $dr '.obsidian\plugins\x\data.json')) -and (Test-Path (Join-Path $dr '.obsidian\snippets\style.css')) -and $r.Text -match 'Vault 6 Dateien \(\.obsidian: 5 JSON ausgelassen')

    $decoy = New-Vault 'decoy' @{ '.credentials.json' = 'zzzJUNCTIONzzz'; 'x.txt' = 'zzzJUNCTION2zzz' }
    $vault4 = New-Vault 'vault-link' @{ 'note.md' = 'note'; 'sub\n2.md' = 'n2' }
    $link = Join-Path $vault4 'link'
    New-Item -ItemType Junction -Path $link -Target $decoy | Out-Null
    try { $r = Run-Backup @('-Ziel', $ziel, '-Repo', $repo, '-Vault', $vault4, '-Datum', '2026-06-06') } finally { & cmd.exe /c rmdir "$link" | Out-Null }
    Check 'junction in the vault: not followed, bait in no file, link counted' ($r.Code -eq 0 -and (Alle-Text (Join-Path $ziel '2026-06-06')) -notmatch 'zzzJUNCTION' -and -not (Test-Path (Join-Path $ziel '2026-06-06\Obsidian-Gamedev\link')) -and $r.Text -match 'Vault 2 Dateien, 1 Links nicht gesichert')

    $vault5 = New-Vault 'vault-lock' @{ 'note.md' = 'note'; 'other.md' = 'other' }
    $lock = [IO.File]::Open((Join-Path $vault5 'note.md'), 'Open', 'Read', 'None')
    try { $r = Run-Backup @('-Ziel', $ziel, '-Repo', $repo, '-Vault', $vault5, '-Datum', '2026-06-07') } finally { $lock.Close() }
    Check 'failed vault copy: exit 1, the partial copy is removed (no raw files in the target)' ($r.Code -eq 1 -and $r.Text -match 'Teilkopie entfernt' -and -not (Test-Path (Join-Path $ziel '2026-06-07\Obsidian-Gamedev')))

    $vault6 = New-Vault 'vault-lock2' @{ 'note.md' = 'note'; '.obsidian\s.css' = 'css' }
    $lock = [IO.File]::Open((Join-Path $vault6 '.obsidian\s.css'), 'Open', 'Read', 'None')
    try { $r = Run-Backup @('-Ziel', $ziel, '-Repo', $repo, '-Vault', $vault6, '-Datum', '2026-06-08', '-NurZahlen') } finally { $lock.Close() }
    Check '-NurZahlen: failed robocopy of .obsidian: line names no path, partial copy removed' ($r.Code -eq 1 -and $r.Text -match 'Sicherung GESCHEITERT: robocopy von \.obsidian' -and $r.Text -notmatch 'datensicherung-test|Users' -and -not (Test-Path (Join-Path $ziel '2026-06-08\Obsidian-Gamedev')))

    # --- Second review of PR 1182: .obsidian inside .obsidian, a link inside .obsidian, upper-case .OBSIDIAN ---
    $vault7 = New-Vault 'vault-obsobs' @{ 'note.md' = 'note'; '.obsidian\app.json' = '{"a":1}'
        '.obsidian\sub\.obsidian\plugins\p\data.json' = '{"apiKey":"zzzNEST2zzz"}'; '.obsidian\.obsidian\plugins\p\data.json' = '{"apiKey":"zzzNEST3zzz"}'
        'X\.OBSIDIAN\s.css' = 'css' }
    $r = Run-Backup @('-Ziel', $ziel, '-Repo', $repo, '-Vault', $vault7, '-Datum', '2026-06-09')
    $d7 = Join-Path $ziel '2026-06-09\Obsidian-Gamedev'
    Check '.obsidian inside .obsidian (sub\.obsidian and .obsidian\.obsidian): plugin values in no file, plugin files absent' ($r.Code -eq 0 -and (Alle-Text $d7) -notmatch 'zzzNEST' -and -not (Test-Path (Join-Path $d7 '.obsidian\sub\.obsidian\plugins\p\data.json')) -and -not (Test-Path (Join-Path $d7 '.obsidian\.obsidian\plugins\p\data.json')) -and (Test-Path (Join-Path $d7 'X\.OBSIDIAN\s.css')) -and $r.Text -match 'Vault 3 Dateien \(\.obsidian: 2 JSON ausgelassen')

    $vault8 = New-Vault 'vault-obslink' @{ 'note.md' = 'note'; '.obsidian\s.css' = 'css' }
    $link8 = Join-Path $vault8 '.obsidian\link'
    New-Item -ItemType Junction -Path $link8 -Target $decoy | Out-Null
    try { $r = Run-Backup @('-Ziel', $ziel, '-Repo', $repo, '-Vault', $vault8, '-Datum', '2026-06-10') } finally { & cmd.exe /c rmdir "$link8" | Out-Null }
    Check 'junction inside .obsidian: not followed, bait in no file, link counted, no count failure' ($r.Code -eq 0 -and (Alle-Text (Join-Path $ziel '2026-06-10')) -notmatch 'zzzJUNCTION' -and -not (Test-Path (Join-Path $ziel '2026-06-10\Obsidian-Gamedev\.obsidian\link')) -and $r.Text -match 'Vault 2 Dateien, 1 Links nicht gesichert')

    $vault9 = New-Vault 'vault-upper' @{ 'note.md' = 'note'; 'X\.OBSIDIAN\app.json' = '{"env":{"K":"zzzUPPERENVzzz"}}'; 'X\.OBSIDIAN\plugins\p\data.json' = '{"apiKey":"zzzUPPERzzz"}' }
    $r = Run-Backup @('-Ziel', $ziel, '-Repo', $repo, '-Vault', $vault9, '-Datum', '2026-06-11')
    $d9 = Join-Path $ziel '2026-06-11\Obsidian-Gamedev'
    Check 'nested .OBSIDIAN in capitals is treated like .obsidian: cleaned, plugin file left out, counts right' ($r.Code -eq 0 -and (Alle-Text $d9) -notmatch 'zzzUPPER' -and (Test-Path (Join-Path $d9 'X\.OBSIDIAN\app.json')) -and $r.Text -match 'Vault 2 Dateien \(\.obsidian: 1 JSON ausgelassen \(plugins und andere Namen\), env-Werte entfernt in 1 JSON\)')

    $r = Run-Backup -Voll ($voll + @('-Ziel', $ziel, '-Datum', '2026-02-02', '-OhneGitHub', '-OhnePersoenlich'))
    Check 'switches: no GitHub folder, no personal setup' ($r.Code -eq 0 -and -not (Test-Path (Join-Path $ziel '2026-02-02\GitHub')) -and -not (Test-Path (Join-Path $ziel '2026-02-02\Claude-persoenlich')) -and -not (Test-Path (Join-Path $ziel '2026-02-02\Repository-lokal')))

    # --- Issue #1184: target in a source, folder names like .obsidian, raw files below .obsidian, secret-named fields, link names ---
    # A run with a time limit in its own process: without the protection robocopy would copy the target into itself without end. Only the process
    # started here (and its children) is ended, by its id.
    function Run-BackupZeit([string[]]$extra, [switch]$Persoenlich, [int]$sek = 90, [string]$skriptPfad = $script) {
        $extra += @('-OhneGitHub')
        if (-not $Persoenlich) { $extra += @('-OhnePersoenlich') }
        if ($extra -notcontains '-SkillsOrdner') { $extra += @('-SkillsOrdner', $skillsLeer) }
        $alle = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $skriptPfad) + $extra
        $text = ($alle | ForEach-Object { '"' + $_ + '"' }) -join ' '
        $so = Join-Path $work ('zeit-' + [guid]::NewGuid().ToString('N') + '.txt')
        $p = Start-Process -FilePath 'powershell.exe' -ArgumentList $text -PassThru -WindowStyle Hidden -RedirectStandardOutput $so -WorkingDirectory (Get-Location).ProviderPath
        $null = $p.Handle
        if (-not $p.WaitForExit($sek * 1000)) {
            & taskkill.exe /PID $p.Id /T /F 2>&1 | Out-Null
            $p.WaitForExit(15000) | Out-Null
            return @{ Code = -9; Text = 'ZEITGRENZE' }
        }
        $p.WaitForExit()
        $t = ''; if (Test-Path -LiteralPath $so) { $t = [IO.File]::ReadAllText($so) }
        return @{ Code = $p.ExitCode; Text = $t }
    }
    function Anzahl([string]$ordner) { @(Get-ChildItem -LiteralPath $ordner -Recurse -File -Force).Count }
    $vsA = New-Vault 'vault-selbst' @{ 'note.md' = 'note'; 'Retros\r.md' = 'retro' }
    $nA = Anzahl $vsA
    $zIn = Join-Path $vsA 'sicherung'
    $r = Run-BackupZeit @('-Ziel', $zIn, '-Repo', $repo, '-Vault', $vsA, '-Datum', '2026-07-01')
    Check 'target inside the vault: exit 2 before anything is written, vault unchanged, no time limit hit' ($r.Code -eq 2 -and $r.Text -match 'Ziel liegt in der Quelle Vault' -and -not (Test-Path -LiteralPath $zIn) -and (Anzahl $vsA) -eq $nA -and @(Get-ChildItem -LiteralPath $vsA -Directory).Count -eq 1)
    $r = Run-BackupZeit @('-Ziel', $vsA, '-Repo', $repo, '-Vault', $vsA, '-Datum', '2026-07-02')
    Check 'target is the vault itself: exit 2, vault unchanged' ($r.Code -eq 2 -and $r.Text -match 'Ziel liegt in der Quelle Vault' -and (Anzahl $vsA) -eq $nA)
    $zTief = Join-Path $vsA 'Retros\tief\x'
    $r = Run-BackupZeit @('-Ziel', $zTief, '-Repo', $repo, '-Vault', $vsA, '-Datum', '2026-07-03')
    Check 'target deep inside the vault (several folders that do not exist yet): exit 2, no folder created' ($r.Code -eq 2 -and -not (Test-Path -LiteralPath (Join-Path $vsA 'Retros\tief')))
    $zRepo = Join-Path $repo 'sicherung'
    $r = Run-BackupZeit @('-Ziel', $zRepo, '-Repo', $repo, '-Vault', $vsA, '-Datum', '2026-07-04')
    Check 'target inside the repository: exit 2, nothing created' ($r.Code -eq 2 -and $r.Text -match 'Ziel liegt in der Quelle Repository' -and -not (Test-Path -LiteralPath $zRepo))
    $zCl = Join-Path $cl 'sicherung'
    $r = Run-BackupZeit -Persoenlich @('-Ziel', $zCl, '-Repo', $repo, '-OhneVault', '-ClaudeOrdner', $cl, '-Datum', '2026-07-05')
    Check 'target inside the Claude folder: exit 2, nothing created' ($r.Code -eq 2 -and $r.Text -match 'Ziel liegt in der Quelle Claude-Ordner' -and -not (Test-Path -LiteralPath $zCl))
    $zSk = Join-Path $sk 'sicherung'
    $r = Run-BackupZeit -Persoenlich @('-Ziel', $zSk, '-Repo', $repo, '-OhneVault', '-ClaudeOrdner', $cl, '-SkillsOrdner', $sk, '-Datum', '2026-07-06')
    Check 'target inside the skills folder: exit 2, nothing created' ($r.Code -eq 2 -and $r.Text -match 'Ziel liegt in der Quelle Skills-Ordner' -and -not (Test-Path -LiteralPath $zSk))
    $zl = Join-Path $work 'ziel-ueber-link'
    New-Item -ItemType Junction -Path $zl -Target $vsA | Out-Null
    try { $r = Run-BackupZeit @('-Ziel', (Join-Path $zl 's'), '-Repo', $repo, '-Vault', $vsA, '-Datum', '2026-07-07') } finally { & cmd.exe /c rmdir "$zl" | Out-Null }
    Check 'target that reaches the vault through a junction: exit 2, nothing created in the vault' ($r.Code -eq 2 -and $r.Text -match 'Ziel liegt in der Quelle Vault' -and -not (Test-Path -LiteralPath (Join-Path $vsA 's')) -and (Anzahl $vsA) -eq $nA)
    Push-Location $work
    try { $r = Run-BackupZeit @('-Ziel', '.\vault-selbst\rel', '-Repo', $repo, '-Vault', '.\vault-selbst', '-Datum', '2026-07-08') } finally { Pop-Location }
    Check 'relative target inside a relative vault: exit 2' ($r.Code -eq 2 -and -not (Test-Path -LiteralPath (Join-Path $vsA 'rel')))
    $vsB = New-Vault 'vault-selbst-b' @{ 'note.md' = 'note' }
    $zB = Join-Path $work 'vault-selbst-b-ziel'
    $r = Run-BackupZeit @('-Ziel', $zB, '-Repo', $repo, '-Vault', $vsB, '-Datum', '2026-07-09')
    Check 'target next to the vault with the same name start is no false alarm: ok, copy written' ($r.Code -eq 0 -and (Test-Path -LiteralPath (Join-Path $zB '2026-07-09\Obsidian-Gamedev\note.md')))
    $r = Run-BackupZeit @('-Ziel', (Join-Path $vsB 'sicherung2'), '-Repo', $repo, '-OhneVault', '-Datum', '2026-07-10')
    Check 'with -OhneVault the vault is no source: a target inside that folder is allowed' ($r.Code -eq 0 -and (Test-Path -LiteralPath (Join-Path $vsB 'sicherung2\2026-07-10\silver-and-ash.bundle')))

    # Path forms (review of PR 1191): 8.3 short names, UNC and device paths, a trailing backslash. Only a small repository is the source (-OhneVault):
    # a form that slips through shows as a new folder in it, nothing can be copied without end.
    $langR = Join-Path $work 'repositorium-lang-genug'
    New-Item -ItemType Directory -Path $langR | Out-Null
    Set-Content -LiteralPath (Join-Path $langR 'a.txt') -Value 'one'
    & git -C $langR init -q -b main 2>&1 | Out-Null
    & git -C $langR add -A 2>&1 | Out-Null
    & git -C $langR -c user.name=test -c user.email=test@example.invalid commit -q -m one 2>&1 | Out-Null
    $nL = @(Get-ChildItem -LiteralPath $langR -Force).Count
    $kurzR = (New-Object -ComObject Scripting.FileSystemObject).GetFolder($langR).ShortPath
    if ($kurzR -ne $langR) {
        $r = Run-BackupZeit @('-Ziel', (Join-Path $kurzR 's2'), '-Repo', $langR, '-OhneVault', '-Datum', '2026-07-19') -sek 40
        Check 'short (8.3) name of the repository with a target that does not exist yet: exit 2, no folder created in the repository' ($r.Code -eq 2 -and $r.Text -match 'Ziel liegt in der Quelle Repository' -and -not (Test-Path -LiteralPath (Join-Path $langR 's2')))
        $r = Run-BackupZeit @('-Ziel', (Join-Path $langR 's3'), '-Repo', $kurzR, '-OhneVault', '-Datum', '2026-07-20') -sek 40
        Check 'repository given as a short (8.3) name, target inside it written long: exit 2, no folder created' ($r.Code -eq 2 -and $r.Text -match 'Ziel liegt in der Quelle Repository' -and -not (Test-Path -LiteralPath (Join-Path $langR 's3')))
    } else { 'note: no 8.3 short names on this volume, the two short-name cases are skipped' }
    $uncZ = '\\localhost\' + $langR.Substring(0, 1) + '$' + $langR.Substring(2) + '\s7'
    $r = Run-BackupZeit @('-Ziel', $uncZ, '-Repo', $langR, '-OhneVault', '-Datum', '2026-07-21') -sek 40
    Check 'UNC target: exit 2 before anything is written, nothing created in the repository' ($r.Code -eq 2 -and $r.Text -match 'Laufwerk mit Buchstaben' -and -not (Test-Path -LiteralPath (Join-Path $langR 's7')))
    $r = Run-BackupZeit @('-Ziel', ('\\?\' + (Join-Path $langR 's8')), '-Repo', $langR, '-OhneVault', '-Datum', '2026-07-22') -sek 40
    Check 'device path target (\\?\): exit 2 (not 1), nothing created' ($r.Code -eq 2 -and $r.Text -match 'Laufwerk mit Buchstaben' -and -not (Test-Path -LiteralPath (Join-Path $langR 's8')))
    $r = Run-BackupZeit @('-Ziel', ($langR + '\\'), '-Repo', $langR, '-OhneVault', '-Datum', '2026-07-23') -sek 40
    Check 'target with a trailing backslash that is the repository itself: exit 2, nothing created' ($r.Code -eq 2 -and $r.Text -match 'Ziel liegt in der Quelle Repository' -and @(Get-ChildItem -LiteralPath $langR -Force).Count -eq $nL)
    $r = Run-BackupZeit @('-Ziel', ((Join-Path $vsA 'sicherung') + '\\'), '-Repo', $repo, '-Vault', $vsA, '-Datum', '2026-07-24')
    Check 'target inside the vault with a trailing backslash: exit 2, nothing created' ($r.Code -eq 2 -and -not (Test-Path -LiteralPath (Join-Path $vsA 'sicherung')) -and (Anzahl $vsA) -eq $nA)

    # Same folder under another spelling (subst drive): found by identity (volume serial number + file id), not by text. Own subst drive on
    # the own temp folder, removed in the finally (only if this test made it).
    $substLw = $null
    foreach ($c in [char[]]'ZYXWVUTSRQPONMLKJIHGFED') { if (-not (Test-Path -LiteralPath ("${c}:\"))) { $substLw = "${c}:"; break } }
    if ($substLw) {
        $substGemacht = $false
        try {
            & subst.exe $substLw $work | Out-Null
            $substGemacht = ($LASTEXITCODE -eq 0)
            if ($substGemacht) {
                $viaLw = $substLw + '\' + (Split-Path -Leaf $langR)
                $r = Run-BackupZeit @('-Ziel', ($viaLw + '\s4'), '-Repo', $langR, '-OhneVault', '-Datum', '2026-07-26') -sek 40
                Check 'target written through a subst drive, repository written long: exit 2 (identity), nothing created' ($r.Code -eq 2 -and $r.Text -match 'Ziel liegt in der Quelle Repository' -and -not (Test-Path -LiteralPath (Join-Path $langR 's4')))
                $r = Run-BackupZeit @('-Ziel', (Join-Path $langR 's5'), '-Repo', $viaLw, '-OhneVault', '-Datum', '2026-07-27') -sek 40
                Check 'repository given through a subst drive, target written long: exit 2 (identity), nothing created' ($r.Code -eq 2 -and $r.Text -match 'Ziel liegt in der Quelle Repository' -and -not (Test-Path -LiteralPath (Join-Path $langR 's5')))
                $r = Run-BackupZeit @('-Ziel', ($substLw + '\vault-selbst\s6'), '-Repo', $repo, '-Vault', $vsA, '-Datum', '2026-07-28') -sek 40
                Check 'target through a subst drive into the vault: exit 2 (identity), vault unchanged' ($r.Code -eq 2 -and $r.Text -match 'Ziel liegt in der Quelle Vault' -and (Anzahl $vsA) -eq $nA)
            } else { 'note: subst drive could not be made, the subst cases are skipped' }
        } finally {
            if ($substGemacht) { & subst.exe $substLw /D | Out-Null }
        }
    } else { 'note: no free drive letter, the subst cases are skipped' }
    $r = Run-BackupZeit @('-Ziel', ($langR + ' \s10'), '-Repo', $langR, '-OhneVault', '-Datum', '2026-07-29') -sek 40
    Check 'target with a space at the end of a path part: exit 2, nothing written' ($r.Code -eq 2 -and $r.Text -match 'Leerzeichen oder Punkt am Ende')

    # More secret-named fields: names ending in Key, auth, pwd, cookie, "api key"; numbers and true/false stay, author stays, hotkeys.json is untouched.
    $hot = '{"a:b":[{"modifiers":["Mod"],"key":"B"}]}'
    $vault15 = New-Vault 'vault-feld2' @{ 'note.md' = 'note'; '.obsidian\hotkeys.json' = $hot
        '.obsidian\app.json' = '{"openaiKey":"zzzOAIzzz","auth":"zzzAUTHzzz","pwd":"zzzPWDzzz","sessionCookie":"zzzCOOKzzz","api key":"zzzAPISPzzz","author":"Ann","maxTokens":4096,"tokenLimit":8000,"flag":{"token":true},"key":"B"}' }
    $r = Run-BackupZeit @('-Ziel', $ziel, '-Repo', $repo, '-Vault', $vault15, '-Datum', '2026-07-25')
    $app15 = Get-Content -LiteralPath (Join-Path $ziel '2026-07-25\Obsidian-Gamedev\.obsidian\app.json') -Raw -ErrorAction SilentlyContinue
    Check 'fields ending in Key, auth, pwd, cookie, "api key": value in no file and not in the output' ($r.Code -eq 0 -and $app15 -notmatch 'zzz' -and $r.Text -notmatch 'zzz' -and $app15 -match '"openaiKey":"<entfernt>"' -and $app15 -match '"auth":"<entfernt>"' -and $app15 -match '"pwd":"<entfernt>"' -and $app15 -match '"sessionCookie":"<entfernt>"' -and $app15 -match '"api key":"<entfernt>"')
    Check 'numbers and true/false in such fields stay (maxTokens, tokenLimit, token: true), author and a bare key stay' ($app15 -match '"maxTokens":4096' -and $app15 -match '"tokenLimit":8000' -and $app15 -match '"token":true' -and $app15 -match '"author":"Ann"' -and $app15 -match '"key":"B"')
    Check 'hotkeys.json goes through unchanged' ((Get-Content -LiteralPath (Join-Path $ziel '2026-07-25\Obsidian-Gamedev\.obsidian\hotkeys.json') -Raw) -eq $hot -or (Get-Content -LiteralPath (Join-Path $ziel '2026-07-25\Obsidian-Gamedev\.obsidian\hotkeys.json') -Raw).Trim() -eq $hot)

    $vault16 = New-Vault 'vault-feld3' @{ 'note.md' = 'note'; '.obsidian\app.json' = '{"passphrase":"zzzPASSzzz","pat":"zzzPATzzz","githubPat":"zzzGHPzzz","compat":"keep","path":"keep2"}' }
    $r = Run-BackupZeit @('-Ziel', $ziel, '-Repo', $repo, '-Vault', $vault16, '-Datum', '2026-07-30')
    $app16 = Get-Content -LiteralPath (Join-Path $ziel '2026-07-30\Obsidian-Gamedev\.obsidian\app.json') -Raw -ErrorAction SilentlyContinue
    Check 'fields passphrase, pat and ...Pat are replaced, compat and path stay' ($r.Code -eq 0 -and $app16 -notmatch 'zzz' -and $app16 -match '"compat":"keep"' -and $app16 -match '"path":"keep2"')

    # Folders with obsidian in the name (.obsidian.bak, .obsidian-alt, obsidian): treated like .obsidian, no raw plugin file.
    $vault10 = New-Vault 'vault-namen' @{ 'note.md' = 'note'; '.obsidian.bak\plugins\x\data.json' = '{"apiKey":"zzzBAKPLzzz"}'; '.obsidian.bak\notes.md' = 'keep'
        '.obsidian-alt\app.json' = '{"env":{"K":"zzzALTENVzzz"}}'; 'obsidian\plugins\p\data.json' = '{"apiKey":"zzzOBSDIRzzz"}'; 'Obsidian-Alt\snippets\raw.jsonl' = '{"apiKey":"zzzOBSJLzzz"}'
        'Notizen\n.md' = 'n' }
    $r = Run-BackupZeit @('-Ziel', $ziel, '-Repo', $repo, '-Vault', $vault10, '-Datum', '2026-07-11')
    $d11 = Join-Path $ziel '2026-07-11\Obsidian-Gamedev'
    Check 'folders named .obsidian.bak, .obsidian-alt, obsidian, Obsidian-Alt: no plugin value and no .jsonl in the backup, other files stay' ($r.Code -eq 0 -and (Alle-Text $d11) -notmatch 'zzz' -and $r.Text -notmatch 'zzz' -and -not (Test-Path -LiteralPath (Join-Path $d11 '.obsidian.bak\plugins\x\data.json')) -and -not (Test-Path -LiteralPath (Join-Path $d11 'obsidian\plugins\p\data.json')) -and -not (Test-Path -LiteralPath (Join-Path $d11 'Obsidian-Alt\snippets\raw.jsonl')) -and (Test-Path -LiteralPath (Join-Path $d11 '.obsidian.bak\notes.md')) -and (Test-Path -LiteralPath (Join-Path $d11 'Notizen\n.md')))
    Check 'those folders: counts (3 files, 3 left out, 1 cleaned), the cleaned file is there' ($r.Text -match 'Vault 4 Dateien \(\.obsidian: 3 JSON ausgelassen \(plugins und andere Namen\), env-Werte entfernt in 1 JSON\)' -and (Get-Content -LiteralPath (Join-Path $d11 '.obsidian-alt\app.json') -Raw) -match 'entfernt')

    # Files without .json below .obsidian: name filter and key patterns, as for the other parts.
    $vault11 = New-Vault 'vault-roh' @{ 'note.md' = 'note'; '.obsidian\.env' = 'zzzENVFILEzzz'; '.obsidian\secrets.txt' = 'zzzSECRETTXTzzz'; '.obsidian\my-secrets.json' = '{"x":"zzzSECRJSONzzz"}'
        '.obsidian\plugins\x\main.js' = 'const k = "ghp_FAKEFAKEFAKE7001";'; '.obsidian\plugins\x\ok.js' = 'code'; '.obsidian\snippets\ok.css' = 'css'
        '.obsidian\.ssh\id_x' = 'zzzSSHzzz'; '.obsidian\hotkeys.json' = '{"a":1}' }
    $r = Run-BackupZeit @('-Ziel', $ziel, '-Repo', $repo, '-Vault', $vault11, '-Datum', '2026-07-12')
    $d12 = Join-Path $ziel '2026-07-12\Obsidian-Gamedev'
    Check 'raw files below .obsidian: .env, secrets.txt, a secrets .json, a folder .ssh and a file with a key pattern are not in the backup, nothing leaks into the output' ($r.Code -eq 0 -and (Alle-Text $d12) -notmatch 'zzz|ghp_FAKE' -and $r.Text -notmatch 'zzz|ghp_FAKE' -and -not (Test-Path -LiteralPath (Join-Path $d12 '.obsidian\.env')) -and -not (Test-Path -LiteralPath (Join-Path $d12 '.obsidian\secrets.txt')) -and -not (Test-Path -LiteralPath (Join-Path $d12 '.obsidian\my-secrets.json')) -and -not (Test-Path -LiteralPath (Join-Path $d12 '.obsidian\.ssh\id_x')) -and -not (Test-Path -LiteralPath (Join-Path $d12 '.obsidian\plugins\x\main.js')))
    Check 'raw files below .obsidian: plugin code, css and hotkeys.json stay; counts and names (names only in the window)' ((Test-Path -LiteralPath (Join-Path $d12 '.obsidian\plugins\x\ok.js')) -and (Test-Path -LiteralPath (Join-Path $d12 '.obsidian\snippets\ok.css')) -and (Test-Path -LiteralPath (Join-Path $d12 '.obsidian\hotkeys.json')) -and $r.Text -match 'Vault 4 Dateien \(\.obsidian: 4 Namensfilter, MIT AUSLASSUNGEN: 1 Dateien mit Schluessel-Muster\)' -and $r.Text -match 'vom Namensfilter ausgelassen: .*secrets\.txt' -and $r.Text -match 'MIT AUSLASSUNGEN \(Schluessel-Muster\): .*main\.js')
    $r = Run-BackupZeit @('-Ziel', $ziel, '-Repo', $repo, '-Vault', $vault11, '-Datum', '2026-07-13', '-NurZahlen')
    Check 'raw files below .obsidian with -NurZahlen: the numbers are there, no file name' ($r.Code -eq 0 -and $r.Text -match 'Vault 4 Dateien \(\.obsidian: 4 Namensfilter, MIT AUSLASSUNGEN: 1 Dateien' -and $r.Text -notmatch 'secrets|main\.js|\.env|id_x')

    # A secret-named field on the top level (and deeper) of a cleaned JSON file: the value goes, the other fields (also "key": "B") stay.
    $vault12 = New-Vault 'vault-feld' @{ 'note.md' = 'note'; '.obsidian\app.json' = '{"apiKey":"zzzTOPKEYzzz","theme":"dark","nested":{"openai_token":"zzzNESTTOKzzz","keep":1,"password":["zzzPWLISTzzz"]},"hk":[{"key":"B"}]}' }
    $r = Run-BackupZeit @('-Ziel', $ziel, '-Repo', $repo, '-Vault', $vault12, '-Datum', '2026-07-14')
    $app = Get-Content -LiteralPath (Join-Path $ziel '2026-07-14\Obsidian-Gamedev\.obsidian\app.json') -Raw -ErrorAction SilentlyContinue
    Check 'apiKey on the top level and secret-named fields deeper: value in no file, names and other fields stay, counted as cleaned' ($r.Code -eq 0 -and $app -notmatch 'zzz' -and $app -match '"apiKey":"<entfernt>"' -and $app -match '"theme":"dark"' -and $app -match '"keep":1' -and $app -match '"key":"B"' -and $r.Text -match 'env-Werte entfernt in 1 JSON')
    $cl9 = Join-Path $work 'claude-feld'
    New-Item -ItemType Directory -Path $cl9 | Out-Null
    Set-Content -LiteralPath (Join-Path $cl9 'settings.json') -Value '{"apiKey":"zzzCLTOPzzz","model":"m"}'
    $r = Run-Backup -Voll @('-Repo', $repo, '-OhneVault', '-OhneGitHub', '-ClaudeOrdner', $cl9, '-Ziel', $ziel, '-Datum', '2026-07-15')
    $s9 = Get-Content -LiteralPath (Join-Path $ziel '2026-07-15\Claude-persoenlich\settings.json') -Raw -ErrorAction SilentlyContinue
    Check 'apiKey on the top level of settings.json: value in no file, other fields stay' ($r.Code -eq 0 -and $s9 -notmatch 'zzz' -and $s9 -match '"model":"m"' -and $s9 -match '<entfernt>')

    # The names of links in the vault stand in the window, never with -NurZahlen.
    $vault13 = New-Vault 'vault-linkname' @{ 'note.md' = 'note' }
    $link13 = Join-Path $vault13 'koederlink'
    New-Item -ItemType Junction -Path $link13 -Target $skillsLeer | Out-Null
    try {
        $r = Run-BackupZeit @('-Ziel', $ziel, '-Repo', $repo, '-Vault', $vault13, '-Datum', '2026-07-16')
        $r2 = Run-BackupZeit @('-Ziel', $ziel, '-Repo', $repo, '-Vault', $vault13, '-Datum', '2026-07-17', '-NurZahlen')
    } finally { & cmd.exe /c rmdir "$link13" | Out-Null }
    Check 'links in the vault are named in the window, only counted with -NurZahlen' ($r.Code -eq 0 -and $r.Text -match 'Vault im Einzelnen .*Links nicht gefolgt: koederlink' -and $r.Text -match '1 Links nicht gesichert' -and $r2.Code -eq 0 -and $r2.Text -notmatch 'koederlink' -and $r2.Text -match '1 Links nicht gesichert')

    # The count check of the vault part has its own case: a stand-in robocopy.exe deletes one copied file after its work.
    $fakeBin = Join-Path $work 'fakebin'
    New-Item -ItemType Directory -Path $fakeBin | Out-Null
    $quelleCs = 'using System; using System.Diagnostics; using System.IO; public static class P { public static int Main(string[] a) { var psi = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "robocopy.exe")); psi.UseShellExecute = false; psi.Arguments = string.Join(" ", Array.ConvertAll(a, x => x.Contains(" ") ? "\"" + x + "\"" : x)); var p = Process.Start(psi); p.WaitForExit(); try { File.Delete(Path.Combine(a[1], "note.md")); } catch { } return p.ExitCode; } }'
    Add-Type -TypeDefinition $quelleCs -OutputAssembly (Join-Path $fakeBin 'robocopy.exe') -OutputType ConsoleApplication
    $vault14 = New-Vault 'vault-zaehlung' @{ 'note.md' = 'note'; 'other.md' = 'other' }
    $pfadAlt = $env:PATH
    $env:PATH = $fakeBin + ';' + $env:PATH
    try { $r = Run-Backup @('-Ziel', $ziel, '-Repo', $repo, '-Vault', $vault14, '-Datum', '2026-07-18') } finally { $env:PATH = $pfadAlt }
    Check 'copy has fewer files than the vault: exit 1, the count line says so, the partial copy is removed' ($r.Code -eq 1 -and $r.Text -match 'Sicherung GESCHEITERT: Vault hat 2 Dateien, die Kopie 1' -and $r.Text -match 'Teilkopie entfernt' -and -not (Test-Path -LiteralPath (Join-Path $ziel '2026-07-18\Obsidian-Gamedev')))

    $r = Run-Backup -Voll @('-Repo', $repo, '-OhneVault', '-ClaudeOrdner', $cl, '-Ziel', $ziel, '-Datum', '2026-02-03', '-Gh', 'Q:\gibt-es-nicht-9431\gh.exe')
    $d3 = Join-Path $ziel '2026-02-03'
    Check 'no gh: exit 1, part GitHub named, the other parts are written' ($r.Code -eq 1 -and $r.Text -match 'Sicherung GESCHEITERT: Teil GitHub' -and (Test-Path (Join-Path $d3 'Claude-persoenlich\settings.json')) -and (Test-Path (Join-Path $d3 'Werkzeug-Versionen.txt')))
    $env:FAKE_GH_MODE = 'netz'
    $r = Run-Backup -Voll ($voll + @('-Ziel', $ziel, '-Datum', '2026-02-04'))
    Check 'no network: exit 1, part GitHub named with the reason' ($r.Code -eq 1 -and $r.Text -match 'Teil GitHub GESCHEITERT: gh api .*connecting' -and $r.Text -match 'Sicherung GESCHEITERT: Teil GitHub')
    $env:FAKE_GH_MODE = 'schutz403'
    $r = Run-Backup -Voll ($voll + @('-Ziel', $ziel, '-Datum', '2026-02-05'))
    Check 'branch protection answers 403 (not 404): exit 1, not swallowed' ($r.Code -eq 1 -and $r.Text -match 'Teil GitHub GESCHEITERT: gh api .*403')
    # Every count has its own case: only that number is wrong, all others agree.
    $n = 10
    foreach ($m in 'zaehlung', 'pulls', 'issueliste', 'reviews', 'board', 'doppelt', 'verlust', 'tausch-issues', 'tausch-pulls', 'tausch-issue-prs', 'tausch-reviews') {
        $env:FAKE_GH_MODE = $m
        Remove-Item -LiteralPath $merker -ErrorAction SilentlyContinue
        $r = Run-Backup -Voll ($voll + @('-Ziel', $ziel, '-Datum', "2026-04-$n", '-OhnePersoenlich'))
        Check "count differs ($m): exit 1, Zaehlung stimmt nicht, counts file is written" ($r.Code -eq 1 -and $r.Text -match 'Zaehlung stimmt nicht' -and (Test-Path (Join-Path $ziel "2026-04-$n\GitHub\zaehlung.txt")))
        $n++
    }
    # Issue #1769: an issue, a pull request or a card created while the backup runs is no error.
    $n = 30
    foreach ($m in 'waechst-ende', 'waechst-mitte', 'board-waechst') {
        $env:FAKE_GH_MODE = $m
        Remove-Item -LiteralPath $merker -ErrorAction SilentlyContinue
        $r = Run-Backup -Voll ($voll + @('-Ziel', $ziel, '-Datum', "2026-04-$n", '-OhnePersoenlich'))
        $z = Get-Content -LiteralPath (Join-Path $ziel "2026-04-$n\GitHub\zaehlung.txt") -Raw -ErrorAction SilentlyContinue
        Check "created during the run ($m): exit 0, the counts file names both numbers" ($r.Code -eq 0 -and $z -match 'zu Beginn, \d+ am Ende')
        $n = $n - 1
    }
    $n = 17
    foreach ($m in 'reviews-abgeschnitten', 'felder-abgeschnitten') {
        $env:FAKE_GH_MODE = $m
        $r = Run-Backup -Voll ($voll + @('-Ziel', $ziel, '-Datum', "2026-04-$n", '-OhnePersoenlich'))
        Check "query cut off ($m): exit 1, Abfrage abgeschnitten" ($r.Code -eq 1 -and $r.Text -match 'Abfrage abgeschnitten')
        $n++
    }
    $env:FAKE_GH_MODE = 'ok'

    # A missing Claude folder fails only its part: the repository is still backed up.
    $r = Run-Backup -Voll @('-Repo', $repo, '-OhneVault', '-ClaudeOrdner', (Join-Path $work 'nope'), '-Gh', $gh, '-Ziel', $ziel, '-Datum', '2026-02-06')
    Check 'Claude folder missing: exit 1, only that part named, bundle and GitHub written' ($r.Code -eq 1 -and $r.Text -match 'Sicherung GESCHEITERT: Teil Claude-persoenlich' -and $r.Text -notmatch 'Teil GitHub' -and (Test-Path (Join-Path $ziel '2026-02-06\silver-and-ash.bundle')) -and (Test-Path (Join-Path $ziel '2026-02-06\GitHub\zaehlung.txt')))
    $r = Run-Backup -Voll ($voll + @('-Ziel', $ziel, '-Datum', '2026-02-07', '-GitHubRepo', 'ohne-schraegstrich'))
    Check 'bad GitHub repository name: exit 2' ($r.Code -eq 2)
} finally {
    # Plain Remove-Item: it does not follow junctions. If it fails (too deep paths), the folder is named, nothing harder is tried.
    Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue
    if (Test-Path -LiteralPath $work) { "NOTE: test folder could not be removed: $work" }
}
if ($failed -gt 0) { "$failed case(s) failed"; exit 1 }
'all cases pass'
exit 0
