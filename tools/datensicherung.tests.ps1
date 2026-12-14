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
function Run-Backup([string[]]$extra) {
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
    $r = Run-Backup @('-Ziel', $ziel, '-Repo', $repo, '-Vault', $vault, '-Datum', 'heute')
    Check 'bad date: exit 2' ($r.Code -eq 2)
} finally {
    Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue
}
if ($failed -gt 0) { "$failed case(s) failed"; exit 1 }
'all cases pass'
exit 0
