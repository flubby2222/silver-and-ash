# Test for tools/datensicherung.ps1: builds an invented repository (two branches, one tag) and an invented vault
# in a temp folder, runs the backup into a temp target and restores from it.
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\datensicherung.tests.ps1
# Exit 0 = all cases pass. Keep this file ASCII-only.
$ErrorActionPreference = 'Stop'
$script = Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) 'datensicherung.ps1'
$work = Join-Path ([IO.Path]::GetTempPath()) ('datensicherung-test-' + [guid]::NewGuid().ToString('N'))
$repo = Join-Path $work 'repo'; $vault = Join-Path $work 'vault'; $ziel = Join-Path $work 'ziel'
New-Item -ItemType Directory -Path $repo, (Join-Path $vault 'Retros'), $ziel | Out-Null
$failed = 0
function Check([string]$name, [bool]$ok) { if ($ok) { "ok   $name" } else { "FAIL $name"; $script:failed++ } }
# The older cases run without the GitHub and personal parts (they have their own cases below); -Voll runs everything.
function Run-Backup([string[]]$extra, [switch]$Voll) {
    if (-not $Voll) { $extra += @('-OhneGitHub', '-OhnePersoenlich') }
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

    $r = Run-Backup @('-Ziel', $ziel, '-Repo', $repo, '-Vault', $vault, '-Datum', 'heute')
    Check 'bad date: exit 2' ($r.Code -eq 2)

    # --- GitHub, tool versions, personal Claude setup, local repository settings (issue #1167) ---
    # A stand-in for gh (answers with small invented JSON, mode in FAKE_GH_MODE) and an invented Claude folder.
    $fake = Join-Path $work 'fake'
    New-Item -ItemType Directory -Path $fake | Out-Null
    Set-Content -LiteralPath (Join-Path $fake 'fake-gh.ps1') -Value @'
$mode = $env:FAKE_GH_MODE
$j = $args -join ' '
if ($mode -eq 'netz') { [Console]::Error.WriteLine('error connecting to api.github.com'); exit 1 }
if ($j -match 'branches/main/protection') { [Console]::Error.WriteLine('gh: Branch not protected (HTTP 404)'); exit 1 }
if ($j -match 'rulesets/7') { '{"id":7,"rules":[]}'; exit 0 }
if ($j -match 'rulesets') { '[{"id":7,"name":"x"}]'; exit 0 }
if ($j -match 'items\(') { '[{"data":{"user":{"projectV2":{"items":{"totalCount":3,"nodes":[{"id":"a"},{"id":"b"},{"id":"c"}]}}}}}]'; exit 0 }
if ($j -match 'reviews\(') { '[{"data":{"repository":{"pullRequests":{"nodes":[{"number":2}]}}}}]'; exit 0 }
if ($j -match 'fields\(') { '{"data":{"user":{"projectV2":{"title":"b"}}}}'; exit 0 }
if ($j -match 'issues\{totalCount\}') { $n = 1; if ($mode -eq 'zaehlung') { $n = 5 }; '{"data":{"repository":{"issues":{"totalCount":' + $n + '},"pullRequests":{"totalCount":1}}}}'; exit 0 }
if ($j -match 'issues/comments') { '[[{"id":1}]]'; exit 0 }
if ($j -match '/issues\?') { '[[{"number":1},{"number":2,"pull_request":{}}]]'; exit 0 }
if ($j -match '/pulls\?') { '[[{"number":2}]]'; exit 0 }
'[[]]'
'@
    Set-Content -LiteralPath (Join-Path $fake 'gh.cmd') -Value ('@echo off' + "`r`n" + 'powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0fake-gh.ps1" %*')
    $gh = Join-Path $fake 'gh.cmd'
    $cl = Join-Path $work 'claude'
    foreach ($d in 'skills\mine\sub', 'agents', 'projects', 'cache', 'plugins') { New-Item -ItemType Directory -Path (Join-Path $cl $d) | Out-Null }
    $nl = @{
        'skills\mine\SKILL.md' = 'skill'; 'skills\mine\sub\x.md' = 'x'; 'agents\a.md' = 'agent'; 'settings.json' = '{}'; 'CLAUDE.md' = 'rules'
        'skills\mine\my-token.txt' = 'no'; 'skills\mine\.env' = 'no'; '.credentials.json' = 'no'; 'projects\conv.jsonl' = 'no'
        'cache\c.bin' = 'no'; 'plugins\p.txt' = 'no' }
    foreach ($k in $nl.Keys) { Set-Content -LiteralPath (Join-Path $cl $k) -Value $nl[$k] }
    New-Item -ItemType Directory -Path (Join-Path $repo '.claude') | Out-Null
    Set-Content -LiteralPath (Join-Path $repo '.claude\settings.local.json') -Value '{}'
    $voll = @('-Repo', $repo, '-OhneVault', '-ClaudeOrdner', $cl, '-Gh', $gh)

    $env:FAKE_GH_MODE = 'ok'
    $r = Run-Backup -Voll ($voll + @('-Ziel', $ziel, '-Datum', '2026-02-01'))
    $d1 = Join-Path $ziel '2026-02-01'
    Check 'full run: exit 0, ok line names GitHub counts' ($r.Code -eq 0 -and $r.Text -match 'Sicherung ok: .*GitHub 1 Issues, 1 PRs, 3 Board-Karten')
    Check 'full run: personal setup counted, skipped ones named, local setting saved' ($r.Text -match 'Claude-Einrichtung 5 Dateien \(2 ausgelassen\), lokale Repository-Einstellung')
    Check 'GitHub files, counts and rules exist' ((Test-Path (Join-Path $d1 'GitHub\issues-und-prs.json')) -and (Test-Path (Join-Path $d1 'GitHub\board-karten.json')) -and (Test-Path (Join-Path $d1 'GitHub\ruleset-7.json')) -and ((Get-Content -LiteralPath (Join-Path $d1 'GitHub\zaehlung.txt') -Raw) -match 'Issues:\s+gesichert 1, GitHub 1'))
    Check 'unprotected branch is noted, not an error' ((Get-Content -LiteralPath (Join-Path $d1 'GitHub\schutz-main.json') -Raw) -match 'nicht_lesbar')
    Check 'tool versions file lists git and a missing tool as not found or version' ((Get-Content -LiteralPath (Join-Path $d1 'Werkzeug-Versionen.txt') -Raw) -match '== Git \(git\)\s+git version')
    $cp = Join-Path $d1 'Claude-persoenlich'
    Check 'personal setup: wanted files are there' ((Test-Path (Join-Path $cp 'skills\mine\sub\x.md')) -and (Test-Path (Join-Path $cp 'agents\a.md')) -and (Test-Path (Join-Path $cp 'settings.json')) -and (Test-Path (Join-Path $cp 'CLAUDE.md')))
    Check 'personal setup: credentials, tokens, .env, conversations, caches, plugins are not' (-not (Test-Path (Join-Path $cp '.credentials.json')) -and -not (Test-Path (Join-Path $cp 'projects')) -and -not (Test-Path (Join-Path $cp 'cache')) -and -not (Test-Path (Join-Path $cp 'plugins')) -and @(Get-ChildItem -LiteralPath $d1 -Recurse -Force | Where-Object { $_.Name -match 'credential|token|secret|\.env' }).Count -eq 0)
    Check 'local repository setting is saved' (Test-Path (Join-Path $d1 'Repository-lokal\settings.local.json'))

    $r = Run-Backup -Voll ($voll + @('-Ziel', $ziel, '-Datum', '2026-02-02', '-OhneGitHub', '-OhnePersoenlich'))
    Check 'switches: no GitHub folder, no personal setup' ($r.Code -eq 0 -and -not (Test-Path (Join-Path $ziel '2026-02-02\GitHub')) -and -not (Test-Path (Join-Path $ziel '2026-02-02\Claude-persoenlich')) -and -not (Test-Path (Join-Path $ziel '2026-02-02\Repository-lokal')))

    $r = Run-Backup -Voll (@('-Repo', $repo, '-OhneVault', '-ClaudeOrdner', $cl, '-Ziel', $ziel, '-Datum', '2026-02-03', '-Gh', 'Q:\gibt-es-nicht-9431\gh.exe'))
    $d3 = Join-Path $ziel '2026-02-03'
    Check 'no gh: exit 1, part GitHub named, the other parts are written' ($r.Code -eq 1 -and $r.Text -match 'Sicherung GESCHEITERT: Teil GitHub' -and (Test-Path (Join-Path $d3 'Claude-persoenlich\settings.json')) -and (Test-Path (Join-Path $d3 'Werkzeug-Versionen.txt')))
    $env:FAKE_GH_MODE = 'netz'
    $r = Run-Backup -Voll ($voll + @('-Ziel', $ziel, '-Datum', '2026-02-04'))
    Check 'no network: exit 1, part GitHub named with the reason' ($r.Code -eq 1 -and $r.Text -match 'Teil GitHub GESCHEITERT: gh api .*connecting' -and $r.Text -match 'Sicherung GESCHEITERT: Teil GitHub')
    $env:FAKE_GH_MODE = 'zaehlung'
    $r = Run-Backup -Voll ($voll + @('-Ziel', $ziel, '-Datum', '2026-02-05'))
    Check 'GitHub counts a different number of issues: exit 1' ($r.Code -eq 1 -and $r.Text -match 'Zaehlung stimmt nicht' -and (Test-Path (Join-Path $ziel '2026-02-05\GitHub\zaehlung.txt')))
    $env:FAKE_GH_MODE = 'ok'
    $vor = @(Get-ChildItem -LiteralPath $ziel -Directory).Count
    $r = Run-Backup -Voll @('-Ziel', $ziel, '-Repo', $repo, '-OhneVault', '-ClaudeOrdner', (Join-Path $work 'nope'), '-Gh', $gh, '-Datum', '2026-02-06')
    Check 'Claude folder missing: exit 2, nothing written' ($r.Code -eq 2 -and $r.Text -match 'Claude-Ordner fehlt' -and @(Get-ChildItem -LiteralPath $ziel -Directory).Count -eq $vor)
    $r = Run-Backup -Voll ($voll + @('-Ziel', $ziel, '-Datum', '2026-02-07', '-GitHubRepo', 'ohne-schraegstrich'))
    Check 'bad GitHub repository name: exit 2' ($r.Code -eq 2)
} finally {
    Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue
}
if ($failed -gt 0) { "$failed case(s) failed"; exit 1 }
'all cases pass'
exit 0
