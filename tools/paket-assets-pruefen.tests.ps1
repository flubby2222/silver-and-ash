# Tests for tools/paket-assets-pruefen.ps1 (issue #441). ASCII only.
#   powershell -File tools/paket-assets-pruefen.tests.ps1
$ErrorActionPreference = 'Stop'
$script:failed = 0
function Check([string]$Name, [bool]$Ok) {
    if ($Ok) { Write-Output "ok   $Name" } else { Write-Output "FAIL $Name"; $script:failed++ }
}

$script = Join-Path $PSScriptRoot 'paket-assets-pruefen.ps1'
$tmp = Join-Path ([System.IO.Path]::GetTempPath()) ('pakettest-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $tmp | Out-Null

function New-File([string]$Path) {
    New-Item -ItemType Directory -Path (Split-Path -Parent $Path) -Force | Out-Null
    [System.IO.File]::WriteAllText($Path, 'x')
}

# Runs the script in its own process, as the workflow does; returns exit code and output.
function Invoke-Check([string[]]$Arguments) {
    $out = & powershell -NoProfile -ExecutionPolicy Bypass -File $script @Arguments
    return [pscustomobject]@{ Code = $LASTEXITCODE; Text = ($out -join "`n") }
}

try {
    # A name with an umlaut (built from its code point, this file stays ASCII).
    $umlaut = 'assets/audio/t' + [string][char]0xFC + 'r.ogg'
    $names = @('assets/HERKUNFT.md', 'assets/audio/musik.ogg', $umlaut, 'assets/rooms/a b/hall.txt')

    $repo = Join-Path $tmp 'repo'
    foreach ($name in $names) { New-File (Join-Path $repo $name) }
    New-File (Join-Path $repo 'src/other.txt')
    & git -C $repo init --quiet
    & git -C $repo -c core.autocrlf=false add -- assets src
    Check 'test repository was set up' ($LASTEXITCODE -eq 0)

    $paket = Join-Path $tmp 'publish'
    foreach ($name in $names) { New-File (Join-Path $paket $name) }
    New-File (Join-Path $paket 'SilverAndAsh.Game.exe')

    $r = Invoke-Check @('-Paket', $paket, '-Repo', $repo)
    Check 'complete package: exit 0' ($r.Code -eq 0)
    Check 'complete package: counts the files' ($r.Text -like '*4 von 4*')

    Push-Location $tmp
    $r = Invoke-Check @('-Paket', 'publish', '-Repo', 'repo')
    Pop-Location
    Check 'relative paths work' ($r.Code -eq 0)

    Remove-Item -LiteralPath (Join-Path $paket 'assets/audio/musik.ogg'), (Join-Path $paket $umlaut)
    $r = Invoke-Check @('-Paket', $paket, '-Repo', $repo)
    Check 'missing files: exit 1' ($r.Code -eq 1)
    Check 'missing files: names the first' ($r.Text -like '*FEHLT  assets/audio/musik.ogg*')
    Check 'missing files: names the second' (@($r.Text -split "`n" | Where-Object { $_ -like 'FEHLT  assets/audio/t?r.ogg' }).Count -eq 1)
    Check 'missing files: counts them' ($r.Text -like '*2 Datei(en) fehlen, 0 zu viel*')
    Check 'missing files: present ones are not listed' (-not ($r.Text -like '*HERKUNFT*'))
    foreach ($name in $names) { New-File (Join-Path $paket $name) }

    # A file of the same name in another folder does not count.
    Move-Item -LiteralPath (Join-Path $paket 'assets/audio/musik.ogg') -Destination (Join-Path $paket 'musik.ogg')
    $r = Invoke-Check @('-Paket', $paket, '-Repo', $repo)
    Check 'file next to the exe is not found under assets' ($r.Code -eq 1 -and $r.Text -like '*FEHLT  assets/audio/musik.ogg*')
    Move-Item -LiteralPath (Join-Path $paket 'musik.ogg') -Destination (Join-Path $paket 'assets/audio/musik.ogg')

    New-File (Join-Path $paket 'assets/audio/alt.ogg')
    $r = Invoke-Check @('-Paket', $paket, '-Repo', $repo)
    Check 'extra file: exit 1 and named' ($r.Code -eq 1 -and $r.Text -like '*ZUVIEL assets/audio/alt.ogg*')
    Remove-Item -LiteralPath (Join-Path $paket 'assets/audio/alt.ogg')

    # Exceptions are exact paths; -File cannot pass a hashtable, so these two run via -Command.
    Remove-Item -LiteralPath (Join-Path $paket 'assets/HERKUNFT.md')
    $call = "& '$script' -Paket '$paket' -Repo '$repo' -Ausnahmen @{ 'assets/HERKUNFT.md' = 'test' }; exit `$LASTEXITCODE"
    $null = & powershell -NoProfile -ExecutionPolicy Bypass -Command $call
    Check 'listed exception may be missing' ($LASTEXITCODE -eq 0)
    $call = "& '$script' -Paket '$paket' -Repo '$repo' -Ausnahmen @{ '*.md' = 'test'; 'HERKUNFT.md' = 'test' }; exit `$LASTEXITCODE"
    $null = & powershell -NoProfile -ExecutionPolicy Bypass -Command $call
    Check 'patterns and bare file names are no exceptions' ($LASTEXITCODE -eq 1)
    New-File (Join-Path $paket 'assets/HERKUNFT.md')

    Remove-Item -LiteralPath (Join-Path $paket 'assets') -Recurse
    $r = Invoke-Check @('-Paket', $paket, '-Repo', $repo)
    Check 'no assets folder: exit 1, all missing' ($r.Code -eq 1 -and $r.Text -like '*4 Datei(en) fehlen*')

    $r = Invoke-Check @('-Paket', (Join-Path $tmp 'nix'), '-Repo', $repo)
    Check 'missing package folder: exit 2' ($r.Code -eq 2)

    $leer = Join-Path $tmp 'leer'
    New-Item -ItemType Directory -Path $leer | Out-Null
    & git -C $leer init --quiet
    $r = Invoke-Check @('-Paket', $paket, '-Repo', $leer)
    Check 'repository without assets: exit 2, never green' ($r.Code -eq 2)
}
finally {
    # git marks its object files read-only.
    Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction SilentlyContinue
}
if ($script:failed -gt 0) { Write-Output "$script:failed check(s) failed."; exit 1 }
Write-Output 'All checks passed.'
