# Probe for tools/datensicherung.ps1 (issue #1184): builds ONE invented case in a new temp folder, runs the backup in its own process with a
# time limit (an endless self-copy is ended by its process id and ends the probe with TIMEOUT), and says whether an invented bait value reached the target.
# The script never runs against real folders: every source and the target are explicit parameters pointing into the temp folder.
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\datensicherung-probe.ps1 -Fall Selbstkopie
#   -Fall      Selbstkopie (target in the vault), Ordnername (.obsidian.bak), RoheDatei (.env below .obsidian), Feld (apiKey on the top level),
#              Pfadformen (8.3 short names of target and repository, UNC and \\?\ target; fast: only a small repository is the source, 5 s a case)
#   -Skript    the script to probe (default: datensicherung.ps1 next to this file); a copy without one protection gives the counter-test (the probe turns red)
#   -Zeitgrenze seconds until the probe process is ended (default 60)
# Output: one line "OK ..." or "LECK ..." / "TIMEOUT ..."; exit 0 = protection holds, 1 = bait in the target or no abort, 3 = time limit. Keep this file ASCII-only.
param(
    [Parameter(Mandatory)][ValidateSet('Selbstkopie', 'Ordnername', 'RoheDatei', 'Feld', 'Pfadformen')][string]$Fall,
    [string]$Skript = '',
    [int]$Zeitgrenze = 60,
    [switch]$Behalten
)
$ErrorActionPreference = 'Stop'
if (-not $Skript) { $Skript = Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) 'datensicherung.ps1' }
$work = Join-Path ([IO.Path]::GetTempPath()) ('datensicherung-probe-' + [guid]::NewGuid().ToString('N'))
$repo = Join-Path $work 'repo'; $vault = Join-Path $work 'vault'; $ziel = Join-Path $work 'ziel'; $skills = Join-Path $work 'skills-leer'
$koeder = 'zzzKOEDERzzz'
function Write-Datei([string]$rel, [string]$text) {
    $p = Join-Path $vault $rel
    New-Item -ItemType Directory -Path (Split-Path -Parent $p) -Force | Out-Null
    [IO.File]::WriteAllText($p, $text)
}
try {
    New-Item -ItemType Directory -Path $repo, $vault, $ziel, $skills | Out-Null
    $g = @('-C', $repo, '-c', 'user.name=probe', '-c', 'user.email=probe@example.invalid')
    & git -C $repo init -q -b main 2>&1 | Out-Null
    Set-Content -LiteralPath (Join-Path $repo 'a.txt') -Value 'one'
    & git @g add -A 2>&1 | Out-Null; & git @g commit -q -m one 2>&1 | Out-Null
    Write-Datei 'note.md' 'note'
    switch ($Fall) {
        'Selbstkopie' { $ziel = Join-Path $vault 'sicherung' }
        'Ordnername' { Write-Datei '.obsidian.bak\plugins\p\data.json' ('{"apiKey":"' + $koeder + '"}') }
        'RoheDatei' { Write-Datei '.obsidian\.env' $koeder; Write-Datei '.obsidian\secrets.txt' $koeder }
        'Feld' { Write-Datei '.obsidian\app.json' ('{"apiKey":"' + $koeder + '","theme":"dark"}') }
    }
    if ($Fall -eq 'Pfadformen') {
        # Small repository with a long folder name (so it has a short name), -OhneVault: nothing can be copied without end; a form that slips
        # through shows as a new folder inside the repository or as exit 0.
        $lang = Join-Path $work 'repositorium-lang-genug'
        New-Item -ItemType Directory -Path $lang | Out-Null
        & git -C $lang init -q -b main 2>&1 | Out-Null
        Set-Content -LiteralPath (Join-Path $lang 'a.txt') -Value 'one'
        & git -C $lang -c user.name=probe -c user.email=probe@example.invalid add -A 2>&1 | Out-Null
        & git -C $lang -c user.name=probe -c user.email=probe@example.invalid commit -q -m one 2>&1 | Out-Null
        $kurz = (New-Object -ComObject Scripting.FileSystemObject).GetFolder($lang).ShortPath
        $laufw = $lang.Substring(0, 1)
        $unc = '\\localhost\' + $laufw + '$' + $lang.Substring(2)
        $faelle = @(
            @{ Name = 'short target (does not exist yet)'; Kurz = $true; Ziel = (Join-Path $kurz 's2'); Repo = $lang; Neu = 's2' },
            @{ Name = 'short repository'; Kurz = $true; Ziel = (Join-Path $lang 's3'); Repo = $kurz; Neu = 's3' },
            @{ Name = 'UNC target'; Kurz = $false; Ziel = (Join-Path $unc 's7'); Repo = $lang; Neu = 's7' },
            @{ Name = 'device path target'; Kurz = $false; Ziel = ('\\?\' + (Join-Path $lang 's8')); Repo = $lang; Neu = 's8' }
        )
        $schlecht = 0; $zeilen = @()
        foreach ($f in $faelle) {
            if ($f.Kurz -and $kurz -eq $lang) { $zeilen += "skipped: $($f.Name) (no 8.3 names on this volume)"; continue }
            $so = Join-Path $work ('ausgabe-' + [guid]::NewGuid().ToString('N') + '.txt')
            $arg = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $Skript, '-Ziel', $f.Ziel, '-Repo', $f.Repo, '-Vault', $vault, '-SkillsOrdner', $skills, '-Datum', '2026-01-01', '-OhneVault', '-OhneGitHub', '-OhnePersoenlich')
            $p = Start-Process -FilePath 'powershell.exe' -ArgumentList (($arg | ForEach-Object { '"' + $_ + '"' }) -join ' ') -PassThru -WindowStyle Hidden -RedirectStandardOutput $so
            $null = $p.Handle
            if (-not $p.WaitForExit($Zeitgrenze * 1000)) {
                & taskkill.exe /PID $p.Id /T /F 2>&1 | Out-Null
                "TIMEOUT Fall $Fall : $($f.Name) did not end within $Zeitgrenze s, process $($p.Id) ended"
                exit 3
            }
            $p.WaitForExit()
            $neu = Join-Path $lang $f.Neu
            if ($p.ExitCode -eq 2 -and -not (Test-Path -LiteralPath $neu)) { $zeilen += "ok: $($f.Name)" }
            else { $schlecht++; $zeilen += "LEAK: $($f.Name): exit $($p.ExitCode), folder in the repository: $(Test-Path -LiteralPath $neu)" }
        }
        if ($schlecht -eq 0) { "OK Fall $Fall : $($zeilen -join '; ')"; exit 0 }
        "LECK Fall $Fall : $($zeilen -join '; ')"; exit 1
    }
    $so = Join-Path $work 'ausgabe.txt'
    $arg = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $Skript, '-Ziel', $ziel, '-Repo', $repo, '-Vault', $vault, '-SkillsOrdner', $skills, '-Datum', '2026-01-01', '-OhneGitHub', '-OhnePersoenlich')
    $p = Start-Process -FilePath 'powershell.exe' -ArgumentList (($arg | ForEach-Object { '"' + $_ + '"' }) -join ' ') -PassThru -WindowStyle Hidden -RedirectStandardOutput $so
    $null = $p.Handle
    if (-not $p.WaitForExit($Zeitgrenze * 1000)) {
        & taskkill.exe /PID $p.Id /T /F 2>&1 | Out-Null
        "TIMEOUT Fall $Fall : the backup did not end within $Zeitgrenze s (endless self-copy?), process $($p.Id) ended"
        exit 3
    }
    $p.WaitForExit()
    $code = $p.ExitCode
    $text = ''; if (Test-Path -LiteralPath $so) { $text = [IO.File]::ReadAllText($so) }
    if ($Fall -eq 'Selbstkopie') {
        if ($code -eq 2 -and -not (Test-Path -LiteralPath $ziel)) { "OK Fall $Fall : exit 2, nothing written to the target" ; exit 0 }
        "LECK Fall $Fall : exit $code, the target exists or the run was not aborted"; exit 1
    }
    $treffer = @(Get-ChildItem -LiteralPath $ziel -Recurse -File -Force | Where-Object { ([IO.File]::ReadAllText($_.FullName) -match $koeder) })
    if ($treffer.Count -eq 0 -and ($text -notmatch $koeder)) { "OK Fall $Fall : exit $code, the bait value is in no file of the target and not in the output"; exit 0 }
    "LECK Fall $Fall : exit $code, the bait value reached $($treffer.Count) file(s) of the target or the output"; exit 1
} finally {
    if (-not $Behalten -and (Test-Path -LiteralPath $work)) {
        # After an endless copy the paths are too deep for Remove-Item: empty the folder first with robocopy /MIR from an empty folder (own temp folder only).
        $leer = Join-Path ([IO.Path]::GetTempPath()) ('datensicherung-leer-' + [guid]::NewGuid().ToString('N'))
        New-Item -ItemType Directory -Path $leer | Out-Null
        & (Join-Path $env:SystemRoot 'System32\robocopy.exe') $leer $work /MIR /R:0 /W:0 /NFL /NDL /NJH /NJS /NP 2>&1 | Out-Null
        Remove-Item -LiteralPath $leer -Force -ErrorAction SilentlyContinue
        Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue
    }
}
