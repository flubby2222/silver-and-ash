# Tests for spiel-fahren.lib.ps1 and spiel-fahren.ps1 (issue #1194). No game window: a small dummy program (a PowerShell
# script) stands in for the game and simulates a normal end, an error code, a crash and a hang. It changes settings.json and
# runs.log of a data folder under tmp-fahrten\ in the repository (never the real one) and writes a log with time, path, seed and version.
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/spiel-fahren.tests.ps1
#
# Exit code 0 = all passed, 1 = at least one failed. Keep this file ASCII-only.

. (Join-Path $PSScriptRoot 'spiel-fahren.lib.ps1')

$script:failed = 0
function Check([string]$name, [bool]$condition) {
    if ($condition) { "ok    $name" } else { "FAIL  $name"; $script:failed++ }
}

$root = Join-Path (Split-Path -Parent $PSScriptRoot) ('tmp-fahrten\tests-' + [guid]::NewGuid().ToString('N'))
$daten = Join-Path $root 'daten'
$ausgabe = Join-Path $root 'ausgabe'
New-Item -ItemType Directory -Path (Join-Path $daten 'logs') -Force | Out-Null
# the human's own logs: three of them, the dummy's rotation would push them out
foreach ($i in 1..3) { [IO.File]::WriteAllText((Join-Path $daten "logs\game-2020-01-0${i}_10-00-00-000.log"), "own log $i`n") }
$fahrt = Join-Path $root 'fahrt.txt'
Set-Content -LiteralPath $fahrt -Value '10 close'

# The dummy: mode from SA_DUMMY_MODUS, data folder from SA_DUMMY_DATEN, label for the log from SA_DUMMY_NAME.
$dummy = Join-Path $root 'dummy.ps1'
@'
$m = $env:SA_DUMMY_MODUS
$d = $env:SA_DUMMY_DATEN
# a different byte sequence each time, also a changed settings file and a runs.log that grows
[IO.File]::WriteAllBytes((Join-Path $d 'settings.json'), [byte[]](1, 2, 3, (Get-Random -Maximum 255)))
[IO.File]::AppendAllText((Join-Path $d 'runs.log'), "run $(Get-Random)`n")
$stamp = (Get-Date).ToString('yyyy-MM-dd HH:mm:ss.fff zzz')
$logName = 'game-' + (Get-Date).ToString('yyyy-MM-dd_HH-mm-ss-fff') + '.log'
$text = "$stamp [INFO ] Silver & Ash 0.0.0-dev+746645b39280b8142c7e9057662c8cca1f8b245c started (.NET 10.0.15).`n" +
        "$stamp [INFO ] Level C:\Temp\x\level$(Get-Random).txt, seed $(Get-Random), $env:SA_DUMMY_NAME`n" +
        "$stamp [INFO ] Args: $($args -join ' ')`n"
if ($m -eq 'differ') { $text += "$stamp [INFO ] token $(Get-Random)`n" }
[IO.File]::WriteAllText((Join-Path $d "logs\$logName"), $text)
# like the game's rotation: only the newest three logs stay
@(Get-ChildItem -LiteralPath (Join-Path $d 'logs') -Filter 'game-*.log' | Sort-Object Name | Select-Object -SkipLast 3) | Remove-Item -Force
if ($env:SA_DUMMY_ARGS) { Add-Content -LiteralPath $env:SA_DUMMY_ARGS -Value ($args -join '|') }
if ($m -eq 'hang') { Start-Sleep -Seconds 120 }
if ($m -eq 'crash') { throw 'simulated crash' }
if ($m -eq 'fail') { exit 7 }
exit 0
'@ | Set-Content -LiteralPath $dummy -Encoding ASCII

$ps = (Get-Command powershell.exe).Source
$vor = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $dummy)
$env:SA_DUMMY_DATEN = $daten
$tool = Join-Path $PSScriptRoot 'spiel-fahren.ps1'

function Run-Tool([string]$modus, [int]$limit, [string[]]$extra = @(), [string]$name = 'a') {
    $env:SA_DUMMY_MODUS = $modus
    $env:SA_DUMMY_NAME = $name
    $argumente = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $tool, '-Exe', $ps, '-Skript', $fahrt, '-Datenordner', $daten,
        '-Ausgabe', $ausgabe, '-Zeitlimit', "$limit", '-VorArgumente', ($vor -join '|'), '-Versteckt') + $extra
    $p = Start-Process -FilePath $ps -ArgumentList (($argumente | ForEach-Object { if ($_ -match '\s') { '"' + $_ + '"' } else { $_ } }) -join ' ') `
        -Wait -PassThru -NoNewWindow -RedirectStandardOutput (Join-Path $root 'out.txt') -RedirectStandardError (Join-Path $root 'err.txt')
    [pscustomobject]@{ Exit = $p.ExitCode; Text = (Get-Content -LiteralPath (Join-Path $root 'out.txt') -Raw) }
}

try {
    # --- Normalising.
    $n = @(ConvertTo-NormalisiertesLog @(
        '2026-12-15 22:13:08.719 +01:00 [INFO ] Silver & Ash 0.0.0-dev+746645b39280b8142c7e9057662c8cca1f8b245c started (Microsoft Windows NT 10.0.19045.0, .NET 10.0.15).',
        '2026-12-15 22:13:08.729 +01:00 [INFO ] Level D:\Game\assets\levels\a.txt, seed 12345'))
    Check 'time is replaced' ($n[0].StartsWith('<time> [INFO ]'))
    Check 'version with hash is replaced' ($n[0] -notmatch '746645b3' -and $n[0] -match '<version>')
    Check 'path is replaced' ($n[1] -match '<path>' -and $n[1] -notmatch 'Game')
    Check 'seed is replaced' ($n[1] -match 'seed <n>')

    # Real lines from a drive on a German machine (review of PR #1200): decimal comma, date in the middle of the line.
    $echt = @(ConvertTo-NormalisiertesLog @(
        '2026-12-16 09:47:55.101 +01:00 [INFO ] Model assets\models\a.glb matches the checksum list (10,0 ms)',
        '2026-12-16 09:47:55.102 +01:00 [INFO ] Model assets\models\a.glb matches the checksum list (3,7 ms)',
        '2026-12-16 09:47:56.000 +01:00 [INFO ] Run ended: 2026-12-16 09:47:54 | aborted | 12 s'))
    Check 'decimal comma durations give the same line' ($echt[0] -eq $echt[1] -and $echt[0] -notmatch '\d')
    $ende = @(ConvertTo-NormalisiertesLog @(
        '2026-12-16 09:47:56.000 +01:00 [INFO ] Run ended: 2026-12-16 09:47:54 | aborted | seed 5 | 0:03 | gorm alive 0:00 | ticks 190 | room a.txt',
        '2026-12-16 09:47:56.000 +01:00 [INFO ] Run ended: 2026-12-16 09:47:54 | aborted | seed 5 | 0:02 | gorm alive 0:00 | ticks 193 | room a.txt'))
    Check 'run time and ticks of a run ending are normalised' ($ende[0] -eq $ende[1])
    Check 'date inside a line is replaced' ($echt[2] -eq '<time> [INFO ] Run ended: <time> | aborted | <duration>')

    # --- Backup and restore, byte for byte, also for a file that did not exist.
    [IO.File]::WriteAllBytes((Join-Path $daten 'settings.json'), [byte[]](9, 8, 7, 0, 255, 13, 10))
    [IO.File]::WriteAllBytes((Join-Path $daten 'runs.log'), [byte[]](65, 13, 10, 66))
    $vorher = Get-FahrtPruefsummen $daten
    Save-FahrtDaten $daten (Join-Path $root 's1')
    [IO.File]::WriteAllText((Join-Path $daten 'settings.json'), 'changed')
    Remove-Item -LiteralPath (Join-Path $daten 'runs.log')
    Restore-FahrtDaten $daten (Join-Path $root 's1')
    Check 'restore is byte for byte' (Test-FahrtGleich $vorher (Get-FahrtPruefsummen $daten))

    $leer = Join-Path $root 'leer'
    New-Item -ItemType Directory -Path $leer | Out-Null
    Save-FahrtDaten $leer (Join-Path $root 's2')
    Set-Content -LiteralPath (Join-Path $leer 'runs.log') -Value 'new'
    Restore-FahrtDaten $leer (Join-Path $root 's2')
    Check 'a file the drive created is removed again' (-not (Test-Path -LiteralPath (Join-Path $leer 'runs.log')))
    $threw = $false
    try { Restore-FahrtDaten $leer (Join-Path $root 'no-backup') } catch { $threw = $true }
    Check 'restore without a backup throws instead of guessing' $threw

    # --- logs\: restored with the same files, also one the drive removed (rotation), and a missing folder stays missing.
    $vorher = Get-FahrtPruefsummen $daten
    Check 'the checksum list names the logs' (@($vorher.Keys | Where-Object { $_ -like 'logs\*' }).Count -eq 3)
    Save-FahrtDaten $daten (Join-Path $root 's3')
    Remove-Item -LiteralPath (Join-Path $daten 'logs\game-2020-01-01_10-00-00-000.log')
    Set-Content -LiteralPath (Join-Path $daten 'logs\game-2020-01-02_10-00-00-000.log') -Value 'changed'
    Set-Content -LiteralPath (Join-Path $daten 'logs\game-extra.log') -Value 'new'
    Check 'a changed logs folder is noticed' (-not (Test-FahrtGleich $vorher (Get-FahrtPruefsummen $daten)))
    Restore-FahrtDaten $daten (Join-Path $root 's3')
    Check 'logs folder restored: removed, changed and added logs' (Test-FahrtGleich $vorher (Get-FahrtPruefsummen $daten))
    Save-FahrtDaten $leer (Join-Path $root 's4')
    New-Item -ItemType Directory -Path (Join-Path $leer 'logs') | Out-Null
    Set-Content -LiteralPath (Join-Path $leer 'logs\game-x.log') -Value 'x'
    Restore-FahrtDaten $leer (Join-Path $root 's4')
    Check 'a logs folder the drive created is removed again' (-not (Test-Path -LiteralPath (Join-Path $leer 'logs')))

    # --- The whole tool against the dummy: normal end, error code, crash, time limit.
    $vorher = Get-FahrtPruefsummen $daten
    $r = Run-Tool 'ok' 60
    Check 'normal end: exit code 0' ($r.Exit -eq 0)
    Check 'normal end: output names exit code and log' ($r.Text -match 'exit code: 0' -and $r.Text -match '<time> \[INFO \] Level <path>, seed <n>')
    Check 'normal end: files back' (Test-FahrtGleich $vorher (Get-FahrtPruefsummen $daten))
    Check 'normal end: logs back (the dummy rotated them away)' ((@(Get-ChildItem (Join-Path $daten 'logs')).Count -eq 3) -and (Test-Path -LiteralPath (Join-Path $daten 'logs\game-2020-01-01_10-00-00-000.log')))
    Check 'normal end: script argument reaches the program' ($r.Text -match '--input-script')

    $r = Run-Tool 'fail' 60
    Check 'error code of the game gives tool exit 3' ($r.Exit -eq 3 -and $r.Text -match 'exit code: 7')
    Check 'error code: files back' (Test-FahrtGleich $vorher (Get-FahrtPruefsummen $daten))

    $r = Run-Tool 'crash' 60
    Check 'crash gives tool exit 3' ($r.Exit -eq 3)
    Check 'crash: files back' (Test-FahrtGleich $vorher (Get-FahrtPruefsummen $daten))

    $watch = [Diagnostics.Stopwatch]::StartNew()
    $r = Run-Tool 'hang' 4
    Check 'time limit gives tool exit 2 and stops in time' ($r.Exit -eq 2 -and $r.Text -match 'time limit: yes' -and $watch.Elapsed.TotalSeconds -lt 60)
    Check 'time limit: files back' (Test-FahrtGleich $vorher (Get-FahrtPruefsummen $daten))

    # --- Compare mode: same dummy twice is equal, a different log line is found.
    $r = Run-Tool 'ok' 60 @('-ExeAlt', $ps) 'same'
    Check 'compare: equal logs, exit 0' ($r.Exit -eq 0 -and $r.Text -match 'identical')
    Check 'compare: files back' (Test-FahrtGleich $vorher (Get-FahrtPruefsummen $daten))

    $r = Run-Tool 'differ' 60 @('-ExeAlt', $ps) 'differ'
    Check 'compare: different logs, exit 4' ($r.Exit -eq 4 -and $r.Text -match 'differ')
    Check 'exit 4: files and logs back' (Test-FahrtGleich $vorher (Get-FahrtPruefsummen $daten))

    # --- The seed of a comparison: what the program really gets (the dummy writes its arguments to a file).
    $argsDatei = Join-Path $root 'args.txt'
    $env:SA_DUMMY_ARGS = $argsDatei
    function Get-Gegeben([string[]]$extra) {
        Remove-Item -LiteralPath $argsDatei -ErrorAction SilentlyContinue
        $null = Run-Tool 'ok' 60 $extra 'args'
        @(Get-Content -LiteralPath $argsDatei)
    }
    $g = Get-Gegeben @('-ExeAlt', $ps)
    Check 'compare without a seed: both runs get --seed 7' ($g.Count -eq 2 -and ($g | Where-Object { $_ -match '\|--seed\|7$' }).Count -eq 2)
    $g = Get-Gegeben @('-ExeAlt', $ps, '-Weitere', '--seed|9')
    Check 'compare with its own seed: only that seed, split at |' ($g.Count -eq 2 -and ($g | Where-Object { $_ -match '\|--seed\|9$' }).Count -eq 2)
    $g = Get-Gegeben @('-ExeAlt', $ps, '-Weitere', '--showroom')
    Check 'compare with --showroom: no seed' ($g.Count -eq 2 -and ($g | Where-Object { $_ -match '\|--showroom$' }).Count -eq 2)
    $g = Get-Gegeben @('-ExeAlt', $ps, '-Weitere', '--level|heights')
    Check 'compare with --level: still gets --seed 7' ($g.Count -eq 2 -and ($g | Where-Object { $_ -match '\|--level\|heights\|--seed\|7$' }).Count -eq 2)
    $g = @(Get-Gegeben @())
    Check 'single run: no seed added' ($g.Count -eq 1 -and $g[0] -match '--input-script' -and $g[0] -notmatch 'seed')
    Remove-Item Env:\SA_DUMMY_ARGS

    # --- Wrong parameters stop before anything is started.
    $env:SA_DUMMY_MODUS = 'ok'
    $p = Start-Process -FilePath $ps -ArgumentList @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $tool, '-Exe', (Join-Path $root 'nope.exe'), '-Skript', $fahrt) -Wait -PassThru -NoNewWindow -RedirectStandardOutput (Join-Path $root 'o2.txt')
    Check 'missing exe: exit 1' ($p.ExitCode -eq 1 -and (Get-Content -LiteralPath (Join-Path $root 'o2.txt') -Raw) -match 'Exe not found')
    $p = Start-Process -FilePath $ps -ArgumentList @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $tool, '-Exe', $ps, '-Skript', (Join-Path $root 'nope.txt')) -Wait -PassThru -NoNewWindow -RedirectStandardOutput (Join-Path $root 'o3.txt')
    Check 'missing script: exit 1' ($p.ExitCode -eq 1 -and (Get-Content -LiteralPath (Join-Path $root 'o3.txt') -Raw) -match 'Input script not found')
} catch {
    "FAIL  unexpected error: $($_.Exception.Message)"; $script:failed++
} finally {
    Remove-Item -LiteralPath $root -Recurse -Force -ErrorAction SilentlyContinue
    Remove-Item Env:SA_DUMMY_DATEN, Env:SA_DUMMY_MODUS, Env:SA_DUMMY_NAME -ErrorAction SilentlyContinue
}

if ($script:failed -gt 0) { "$script:failed check(s) failed."; exit 1 }
'All checks passed.'
exit 0
