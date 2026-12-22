# Tests for spiel-fahren.lib.ps1 and spiel-fahren.ps1 (issue #1194). No game window: a small dummy program (a PowerShell
# script) stands in for the game and simulates a normal end, an error code, a crash and a hang. It changes settings.json,
# runs.log and discovered.json of a data folder under tmp-fahrten\ in the repository (never the real one), adds a recording
# and writes a log with time, path, seed and version.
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
[IO.File]::WriteAllText((Join-Path $daten 'logs\game-2020-01-09_10-00-00-000.log'), "hidden"); (Get-Item -LiteralPath (Join-Path $daten 'logs\game-2020-01-09_10-00-00-000.log')).Attributes = 'Hidden'
$fahrt = Join-Path $root 'fahrt.txt'
Set-Content -LiteralPath $fahrt -Value '10 close'

# The dummy: mode from SA_DUMMY_MODUS, data folder from SA_DUMMY_DATEN, label for the log from SA_DUMMY_NAME.
$dummy = Join-Path $root 'dummy.ps1'
@'
$m = $env:SA_DUMMY_MODUS
$d = $env:SA_DUMMY_DATEN
# like the game: logs\ is made if it is missing
New-Item -ItemType Directory -Path (Join-Path $d 'logs') -Force | Out-Null
if ($env:SA_DUMMY_SEEN -and (Test-Path -LiteralPath (Join-Path $d 'settings.json'))) { Add-Content -LiteralPath $env:SA_DUMMY_SEEN -Value (Get-FileHash -LiteralPath (Join-Path $d 'settings.json')).Hash }
# a different byte sequence each time, also a changed settings file and a runs.log that grows
[IO.File]::WriteAllBytes((Join-Path $d 'settings.json'), [byte[]](1, 2, 3, (Get-Random -Maximum 255)))
[IO.File]::AppendAllText((Join-Path $d 'runs.log'), "run $(Get-Random)`n")
if ($env:SA_DUMMY_SEEN) { Add-Content -LiteralPath ($env:SA_DUMMY_SEEN + '.discovered') -Value ([string](Get-Content -LiteralPath (Join-Path $d 'discovered.json') -Raw -ErrorAction SilentlyContinue)).Trim() }
[IO.File]::WriteAllText((Join-Path $d 'discovered.json'), "found $(Get-Random)")
# like F9 in the game: a new folder of pictures under recordings\
$aufnahme = Join-Path $d ('recordings\' + (Get-Date).ToString('yyyyMMdd-HHmmss-fff') + '-' + (Get-Random))
New-Item -ItemType Directory -Path $aufnahme -Force | Out-Null
[IO.File]::WriteAllBytes((Join-Path $aufnahme 'frame-000.png'), [byte[]](137, 80, 78, 71))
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
if ($m -eq 'link') {
    New-Item -ItemType Directory -Path (Join-Path $d 'recordings'), (Join-Path $d 'ziel') -Force | Out-Null
    New-Item -ItemType Junction -Path (Join-Path $d 'recordings\link') -Target (Join-Path $d 'ziel') | Out-Null
}
if ($m -eq 'sabotage') { Remove-Item -LiteralPath (Join-Path $env:SA_DUMMY_SICHERUNG 'logs') -Recurse -Force }
if ($m -eq 'hang') { Start-Sleep -Seconds 120 }
if ($m -eq 'crash') { throw 'simulated crash' }
if ($m -eq 'fail') { exit 7 }
exit 0
'@ | Set-Content -LiteralPath $dummy -Encoding ASCII

$ps = (Get-Command powershell.exe).Source
$vor = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $dummy)
$env:SA_DUMMY_DATEN = $daten
$tool = Join-Path $PSScriptRoot 'spiel-fahren.ps1'
# A name no process has: a game the human runs during the tests must not stop the drives against the dummy.
$spielName = 'sa-no-such-game'

function Run-Tool([string]$modus, [int]$limit, [string[]]$extra = @(), [string]$name = 'a') {
    $env:SA_DUMMY_MODUS = $modus
    $env:SA_DUMMY_NAME = $name
    $argumente = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $tool, '-Exe', $ps, '-Skript', $fahrt, '-Datenordner', $daten,
        '-Ausgabe', $ausgabe, '-Zeitlimit', "$limit", '-Spielprozess', $spielName, '-VorArgumente', ($vor -join '|'), '-Versteckt') + $extra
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
    Restore-FahrtDaten $daten (Join-Path $root 's1') $vorher
    Check 'restore is byte for byte' (Test-FahrtGleich $vorher (Get-FahrtPruefsummen $daten))

    $leer = Join-Path $root 'leer'
    New-Item -ItemType Directory -Path $leer | Out-Null
    $vl = Get-FahrtPruefsummen $leer
    Save-FahrtDaten $leer (Join-Path $root 's2')
    Set-Content -LiteralPath (Join-Path $leer 'runs.log') -Value 'new'
    Restore-FahrtDaten $leer (Join-Path $root 's2') $vl
    Check 'a file the drive created is removed again' (-not (Test-Path -LiteralPath (Join-Path $leer 'runs.log')))
    $threw = $false
    try { Restore-FahrtDaten $leer (Join-Path $root 'no-backup') $vl } catch { $threw = $true }
    Check 'restore without a backup throws instead of guessing' $threw

    # --- logs\: restored with the same files, also one the drive removed (rotation), and a missing folder stays missing.
    $vorher = Get-FahrtPruefsummen $daten
    Check 'the checksum list names the logs' (@($vorher.Keys | Where-Object { $_ -like 'logs\*' }).Count -eq 4)
    Save-FahrtDaten $daten (Join-Path $root 's3')
    Remove-Item -LiteralPath (Join-Path $daten 'logs\game-2020-01-01_10-00-00-000.log')
    Set-Content -LiteralPath (Join-Path $daten 'logs\game-2020-01-02_10-00-00-000.log') -Value 'changed'
    Set-Content -LiteralPath (Join-Path $daten 'logs\game-extra.log') -Value 'new'
    Check 'a changed logs folder is noticed' (-not (Test-FahrtGleich $vorher (Get-FahrtPruefsummen $daten)))
    Restore-FahrtDaten $daten (Join-Path $root 's3') $vorher
    Check 'logs folder restored: removed, changed and added logs' (Test-FahrtGleich $vorher (Get-FahrtPruefsummen $daten))
    $vl = Get-FahrtPruefsummen $leer
    Save-FahrtDaten $leer (Join-Path $root 's4')
    New-Item -ItemType Directory -Path (Join-Path $leer 'logs') | Out-Null
    Set-Content -LiteralPath (Join-Path $leer 'logs\game-x.log') -Value 'x'
    Restore-FahrtDaten $leer (Join-Path $root 's4') $vl
    Check 'a logs folder the drive created is removed again' (-not (Test-Path -LiteralPath (Join-Path $leer 'logs')))

    # --- Safety before deleting: a missing or incomplete backup deletes nothing; hidden files count; both directions count.
    $vorher = Get-FahrtPruefsummen $daten
    Check 'before the drives: three own logs and a hidden one' (@($vorher.Keys | Where-Object { $_ -like 'logs\*' }).Count -eq 4)
    Save-FahrtDaten $daten (Join-Path $root 's5')
    Remove-Item -LiteralPath (Join-Path $root 's5\logs') -Recurse -Force
    $threw = $false
    try { Restore-FahrtDaten $daten (Join-Path $root 's5') $vorher } catch { $threw = $true }
    Check 'no backup of logs: restore throws and deletes nothing' ($threw -and (Test-FahrtGleich $vorher (Get-FahrtPruefsummen $daten)))
    Save-FahrtDaten $daten (Join-Path $root 's6')
    Remove-Item -LiteralPath (Join-Path $root 's6\logs\game-2020-01-02_10-00-00-000.log') -Force
    $threw = $false
    try { Restore-FahrtDaten $daten (Join-Path $root 's6') $vorher } catch { $threw = $true }
    Check 'incomplete backup: restore throws and deletes nothing' ($threw -and (Test-FahrtGleich $vorher (Get-FahrtPruefsummen $daten)))
    $a = [ordered]@{ x = '1' }; $b = [ordered]@{ x = '1'; y = '2' }
    Check 'comparison sees a file only on the new side' (-not (Test-FahrtGleich $a $b))
    Check 'comparison sees a file only on the old side' (-not (Test-FahrtGleich $b $a))
    Check 'comparison of equal lists' (Test-FahrtGleich $a ([ordered]@{ x = '1' }))
    Check 'a folder inside the data folder is detected' ((Test-FahrtUnter (Join-Path $daten 'logs\x') $daten) -and -not (Test-FahrtUnter (Join-Path $root 'ausgabe') $daten) -and -not (Test-FahrtUnter ($daten + '2') $daten))
    $threw = $false
    try { Save-FahrtDaten $daten (Join-Path $daten 'logs\sicherung') } catch { $threw = $true }
    Check 'backup inside the data folder: Save throws' $threw

    # --- The whole tool against the dummy: normal end, error code, crash, time limit.
    $vorher = Get-FahrtPruefsummen $daten
    $r = Run-Tool 'ok' 60
    Check 'normal end: exit code 0' ($r.Exit -eq 0)
    Check 'normal end: output names exit code and log' ($r.Text -match 'exit code: 0' -and $r.Text -match '<time> \[INFO \] Level <path>, seed <n>')
    Check 'normal end: files back' (Test-FahrtGleich $vorher (Get-FahrtPruefsummen $daten))
    Check 'normal end: logs back (the dummy rotated them away)' ((@(Get-ChildItem (Join-Path $daten 'logs') -Force).Count -eq 4) -and (Test-Path -LiteralPath (Join-Path $daten 'logs\game-2020-01-01_10-00-00-000.log')))
    Check 'normal end: the raw log of the drive lies next to the normalised one' ((Test-Path -LiteralPath (Join-Path $ausgabe 'neu.log')) -and ((Get-Content -LiteralPath (Join-Path $ausgabe 'neu.log') -Raw) -match 'seed \d{3,}'))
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

    # --- The second drive of a comparison starts from the same state as the first (settings.json is restored in between).
    $seen = Join-Path $root 'seen.txt'
    $env:SA_DUMMY_SEEN = $seen
    $null = Run-Tool 'ok' 60 @('-ExeAlt', $ps) 'seen'
    $gesehen = @(Get-Content -LiteralPath $seen)
    Check 'compare: both drives see the same settings.json at start' ($gesehen.Count -eq 2 -and $gesehen[0] -eq $gesehen[1])
    Remove-Item Env:SA_DUMMY_SEEN

    # --- Square brackets in the output path and in the data folder name: everything comes back all the same.
    $daten0 = $daten; $ausgabe0 = $ausgabe
    $daten = Join-Path $root 'd[2]'
    $ausgabe = Join-Path $root 'aus[1]'
    New-Item -ItemType Directory -Path (Join-Path $daten 'logs\unter') -Force | Out-Null
    [IO.File]::WriteAllBytes((Join-Path $daten 'settings.json'), [byte[]](5, 5, 5))
    [IO.File]::WriteAllText((Join-Path $daten 'runs.log'), "r`n")
    foreach ($i in 1..3) { [IO.File]::WriteAllText((Join-Path $daten "logs\game-2020-02-0${i}_10-00-00-000.log"), "klammer $i`n") }
    [IO.File]::WriteAllText((Join-Path $daten 'logs\unter\a[1].log'), 'sub')
    $env:SA_DUMMY_DATEN = $daten
    $vorherK = Get-FahrtPruefsummen $daten
    $r = Run-Tool 'ok' 60 @('-ExeAlt', $ps) 'klammer'
    Check 'brackets: exit 0 and restored' ($r.Exit -eq 0 -and $r.Text -match 'byte for byte: yes' -and (Test-FahrtGleich $vorherK (Get-FahrtPruefsummen $daten)) -and $vorherK.Count -eq 7)
    Check 'brackets: backup is complete' (Test-FahrtGleich $vorherK (Get-FahrtPruefsummen (Join-Path $ausgabe 'sicherung')))
    $r = Run-Tool 'hang' 3
    Check 'brackets: time limit, restored' ($r.Exit -eq 2 -and (Test-FahrtGleich $vorherK (Get-FahrtPruefsummen $daten)))
    $daten = $daten0; $ausgabe = $ausgabe0; $env:SA_DUMMY_DATEN = $daten

    # --- A restore that cannot happen (the dummy destroys the backup of logs\) ends with exit 5, names the backup, deletes nothing.
    $env:SA_DUMMY_SICHERUNG = Join-Path $ausgabe 'sicherung'
    $vorher = Get-FahrtPruefsummen $daten
    Save-FahrtDaten $daten (Join-Path $root 's7')
    $r = Run-Tool 'sabotage' 60
    Remove-Item Env:SA_DUMMY_SICHERUNG
    Check 'broken backup: exit 5 and names the backup' ($r.Exit -eq 5 -and $r.Text -match 'restored byte for byte: NO' -and $r.Text -match 'backup stays here' -and $r.Text -match 'sicherung')
    Restore-FahrtDaten $daten (Join-Path $root 's7') $vorher

    # --- -Ausgabe inside the data folder: stops before the drive, creates nothing.
    $innen = Join-Path $daten 'logs\ausgabe-innen'
    $p = Start-Process -FilePath $ps -ArgumentList @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $tool, '-Exe', $ps, '-Skript', $fahrt, '-Datenordner', $daten, '-Ausgabe', $innen) -Wait -PassThru -NoNewWindow -RedirectStandardOutput (Join-Path $root 'o4.txt')
    Check 'output folder inside the data folder: exit 1, nothing created' ($p.ExitCode -eq 1 -and (Get-Content -LiteralPath (Join-Path $root 'o4.txt') -Raw) -match 'must not lie inside' -and -not (Test-Path -LiteralPath $innen) -and (Test-FahrtGleich $vorher (Get-FahrtPruefsummen $daten)))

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

    # --- discovered.json and recordings (issue #1389). Everything on a data folder of its own.
    # Every file below a folder with hash and time: for "nothing that was there before changed".
    function Get-Stand([string]$ordner) {
        @(Get-ChildItem -LiteralPath $ordner -Recurse -Force | Sort-Object FullName | ForEach-Object {
            $hash = if ($_.PSIsContainer) { 'folder' } else { (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash + ' ' + $_.LastWriteTimeUtc.Ticks }
            $_.FullName.Substring($ordner.Length) + ' ' + $hash
        }) -join "`n"
    }
    function New-Datei([string]$pfad, [string]$inhalt) {
        New-Item -ItemType Directory -Path (Split-Path -Parent $pfad) -Force | Out-Null
        [IO.File]::WriteAllText($pfad, $inhalt)
    }

    $d = Join-Path $root 'u1'
    New-Datei (Join-Path $d 'discovered.json') 'mine'
    $davor = Get-FahrtPruefsummen $d
    Save-FahrtDaten $d (Join-Path $root 'u1s')
    [IO.File]::WriteAllText((Join-Path $d 'discovered.json'), 'more pieces')
    Restore-FahrtDaten $d (Join-Path $root 'u1s') $davor
    Check 'discovered.json comes back byte for byte' ([IO.File]::ReadAllText((Join-Path $d 'discovered.json')) -eq 'mine')
    Remove-Item -LiteralPath (Join-Path $d 'discovered.json')
    $davor = Get-FahrtPruefsummen $d
    Save-FahrtDaten $d (Join-Path $root 'u1s')
    New-Datei (Join-Path $d 'discovered.json') 'new list'
    Restore-FahrtDaten $d (Join-Path $root 'u1s') $davor
    Check 'discovered.json that did not exist before does not exist afterwards' (-not (Test-Path -LiteralPath (Join-Path $d 'discovered.json')))

    # recordings\ did not exist: the drive's recording moves out, the folder goes again.
    $d = Join-Path $root 'u2'; $ab = Join-Path $root 'u2ab'
    New-Item -ItemType Directory -Path $d | Out-Null
    $davor = Get-FahrtAufnahmen $d
    Check 'no recordings folder, nothing to move: true' ((Move-FahrtAufnahmen $d $ab $davor) -eq $true)
    New-Datei (Join-Path $d 'recordings\neu[1]\frame-000.png') 'a'
    New-Datei (Join-Path $d 'recordings\neu[1]\unter\versteckt.png') 'b'
    (Get-Item -LiteralPath (Join-Path $d 'recordings\neu[1]\unter\versteckt.png')).Attributes = 'Hidden'
    $inhalt = Get-Stand (Join-Path $d 'recordings\neu[1]')
    $ok = Move-FahrtAufnahmen $d $ab $davor
    Check 'new folder is moved with hidden and nested files, same bytes and times' ($ok -eq $true -and (Get-Stand (Join-Path $ab 'neu[1]')) -eq $inhalt)
    Check 'recordings folder the drive created is removed again' (-not (Test-Path -LiteralPath (Join-Path $d 'recordings')))

    # recordings\ with old content: untouched, also in a second drive that reuses a name already in the output.
    $d = Join-Path $root 'u3'; $ab = Join-Path $root 'u3ab'
    New-Datei (Join-Path $d 'recordings\alt\frame-000.png') 'old picture'
    New-Datei (Join-Path $d 'recordings\alt.gif') 'old gif'
    $alles = Get-Stand (Join-Path $d 'recordings')
    $davor = Get-FahrtAufnahmen $d
    New-Datei (Join-Path $d 'recordings\neu\frame-000.png') 'first'
    New-Datei (Join-Path $d 'recordings\neu.gif') 'first gif'
    $eins = Move-FahrtAufnahmen $d $ab $davor
    Check 'old recordings stay as they were, new folder and new file are gone' ($eins -eq $true -and (Get-Stand (Join-Path $d 'recordings')) -eq $alles)
    Check 'old recordings are not copied to the output' (-not (Test-Path -LiteralPath (Join-Path $ab 'alt')) -and -not (Test-Path -LiteralPath (Join-Path $ab 'alt.gif')))
    New-Datei (Join-Path $d 'recordings\neu\frame-000.png') 'second'
    New-Datei (Join-Path $d 'recordings\neu.gif') 'second gif'
    $zwei = Move-FahrtAufnahmen $d $ab $davor
    Check 'second drive: nothing at the target is overwritten' ($zwei -eq $true -and [IO.File]::ReadAllText((Join-Path $ab 'neu\frame-000.png')) -eq 'first' -and
        [IO.File]::ReadAllText((Join-Path $ab 'neu-2\frame-000.png')) -eq 'second' -and [IO.File]::ReadAllText((Join-Path $ab 'neu.gif')) -eq 'first gif' -and [IO.File]::ReadAllText((Join-Path $ab 'neu-2.gif')) -eq 'second gif')
    Check 'second drive: old recordings still as they were' ((Get-Stand (Join-Path $d 'recordings')) -eq $alles)

    # An empty recordings folder that was there before stays.
    $d = Join-Path $root 'u4'
    New-Item -ItemType Directory -Path (Join-Path $d 'recordings') | Out-Null
    $davor = Get-FahrtAufnahmen $d
    New-Datei (Join-Path $d 'recordings\neu\frame-000.png') 'x'
    $null = Move-FahrtAufnahmen $d (Join-Path $root 'u4ab') $davor
    Check 'an empty recordings folder from before stays' (Test-Path -LiteralPath (Join-Path $d 'recordings') -PathType Container)

    # Abort: a file that cannot be read stays where it is, the others still move, the result is false.
    $d = Join-Path $root 'u5'; $ab = Join-Path $root 'u5ab'
    New-Item -ItemType Directory -Path $d | Out-Null
    $davor = Get-FahrtAufnahmen $d
    New-Datei (Join-Path $d 'recordings\a-gesperrt\frame-000.png') 'locked'
    New-Datei (Join-Path $d 'recordings\b-frei\frame-000.png') 'free'
    $sperre = [IO.File]::Open((Join-Path $d 'recordings\a-gesperrt\frame-000.png'), 'Open', 'Read', 'None')
    try { $ok = Move-FahrtAufnahmen $d $ab $davor } finally { $sperre.Close() }
    Check 'locked recording: stays in the data folder, result false' ($ok -eq $false -and [IO.File]::ReadAllText((Join-Path $d 'recordings\a-gesperrt\frame-000.png')) -eq 'locked')
    Check 'locked recording: the other one is moved all the same' ((Test-Path -LiteralPath (Join-Path $ab 'b-frei\frame-000.png')) -and -not (Test-Path -LiteralPath (Join-Path $d 'recordings\b-frei')))

    # A copy that differs deletes nothing (the copy function is replaced by a broken one for this case).
    $d = Join-Path $root 'u6'
    New-Item -ItemType Directory -Path $d | Out-Null
    $davor = Get-FahrtAufnahmen $d
    New-Datei (Join-Path $d 'recordings\neu\frame-000.png') 'whole'
    function Copy-FahrtOrdner([string]$Von, [string]$Nach) { New-Datei (Join-Path $Nach 'frame-000.png') 'half' }
    $ok = Move-FahrtAufnahmen $d (Join-Path $root 'u6ab') $davor
    . (Join-Path $PSScriptRoot 'spiel-fahren.lib.ps1')
    Check 'broken copy: result false, the recording is not deleted' ($ok -eq $false -and [IO.File]::ReadAllText((Join-Path $d 'recordings\neu\frame-000.png')) -eq 'whole')

    # Links: a new junction, and a new folder that holds one, stay as they are; what they point to is not touched.
    $d = Join-Path $root 'u7'; $ab = Join-Path $root 'u7ab'
    New-Datei (Join-Path $d 'recordings\alt\frame-000.png') 'old'
    $alt = Get-Stand (Join-Path $d 'recordings\alt')
    $davor = Get-FahrtAufnahmen $d
    $link = Join-Path $d 'recordings\link'
    New-Item -ItemType Junction -Path $link -Target (Join-Path $d 'recordings\alt') | Out-Null
    New-Datei (Join-Path $d 'recordings\neu\frame-000.png') 'new'
    New-Datei (Join-Path $d 'recordings\mit-link\frame-000.png') 'own'
    $innen = Join-Path $d 'recordings\mit-link\innen'
    New-Item -ItemType Junction -Path $innen -Target (Join-Path $d 'recordings\alt') | Out-Null
    $ok = Move-FahrtAufnahmen $d $ab $davor
    Check 'a new link stays and the result says so' ($ok -eq $false -and (Test-Path -LiteralPath $link))
    Check 'a folder holding a link stays whole and is not copied' ([IO.File]::ReadAllText((Join-Path $d 'recordings\mit-link\frame-000.png')) -eq 'own' -and (Test-Path -LiteralPath $innen) -and -not (Test-Path -LiteralPath (Join-Path $ab 'mit-link')))
    Check 'links: the plain recording still moves, the linked old one stays as it was' (-not (Test-Path -LiteralPath (Join-Path $d 'recordings\neu')) -and (Test-Path -LiteralPath (Join-Path $ab 'neu\frame-000.png')) -and (Get-Stand (Join-Path $d 'recordings\alt')) -eq $alt)
    [IO.Directory]::Delete($link)
    if (Test-Path -LiteralPath $innen) { [IO.Directory]::Delete($innen) }

    # Only what was copied is removed: a file that came later stays, and so does its folder.
    $d = Join-Path $root 'u8\neu'
    New-Datei (Join-Path $d 'frame-000.png') 'copied'
    New-Datei (Join-Path $d 'unter\frame-001.png') 'copied too'
    $kopiert = @((Get-FahrtInhalt $d).Keys)
    New-Datei (Join-Path $d 'frame-002.png') 'came later'
    $threw = $false
    try { Remove-FahrtKopiert $d $kopiert } catch { $threw = $true }
    Check 'delete: only copied files go, the later one and its folder stay' ($threw -and -not (Test-Path -LiteralPath (Join-Path $d 'frame-000.png')) -and
        -not (Test-Path -LiteralPath (Join-Path $d 'unter')) -and [IO.File]::ReadAllText((Join-Path $d 'frame-002.png')) -eq 'came later')

    # A recording that is written while the move runs (the human's F9 during a drive) stays whole; later it moves.
    $d = Join-Path $root 'u9'; $ab = Join-Path $root 'u9ab'
    New-Item -ItemType Directory -Path $d | Out-Null
    $davor = Get-FahrtAufnahmen $d
    $neu = Join-Path $d 'recordings\neu'
    New-Item -ItemType Directory -Path $neu -Force | Out-Null
    $schreiber = [PowerShell]::Create()
    $null = $schreiber.AddScript({ param($o) foreach ($i in 0..29) { [IO.File]::WriteAllBytes((Join-Path $o ('frame-{0:d3}.png' -f $i)), (New-Object byte[] 1000)); Start-Sleep -Milliseconds 150 } }).AddArgument($neu)
    $schreibt = $schreiber.BeginInvoke()
    for ($i = 0; $i -lt 200 -and -not (Test-Path -LiteralPath (Join-Path $neu 'frame-000.png')); $i++) { Start-Sleep -Milliseconds 20 }
    $ok = Move-FahrtAufnahmen $d $ab $davor
    $null = $schreiber.EndInvoke($schreibt)
    $fehler = $schreiber.Streams.Error.Count
    $schreiber.Dispose()
    Check 'writing during the move: result false, the writer is not disturbed' ($ok -eq $false -and $fehler -eq 0)
    Check 'writing during the move: all 30 frames are still in the data folder' (@(Get-ChildItem -LiteralPath $neu -ErrorAction SilentlyContinue).Count -eq 30)
    $ok = Move-FahrtAufnahmen $d $ab $davor
    Check 'writing done: all 30 frames move' ($ok -eq $true -and @(Get-ChildItem -LiteralPath (Join-Path $ab 'neu') -ErrorAction SilentlyContinue).Count -eq 30 -and -not (Test-Path -LiteralPath $neu))

    # --- A running game: no drive, nothing changed (issue #1389). This test process stands in for the game.
    Check 'the game is looked for under its process name' ($script:FahrtSpielprozess -eq 'SilverAndAsh.Game')
    Check 'the query finds a running process and none of an unknown name' (@(Get-FahrtSpiele 'powershell').Count -ge 1 -and @(Get-FahrtSpiele 'sa-no-such-game').Count -eq 0)
    $daten0 = $daten; $ausgabe0 = $ausgabe
    $daten = Join-Path $root 'd-laeuft'; $ausgabe = Join-Path $root 'a-laeuft'
    $env:SA_DUMMY_DATEN = $daten
    New-Datei (Join-Path $daten 'discovered.json') 'my pieces'
    $alles = Get-Stand $daten
    $spielName = 'powershell'
    $r = Run-Tool 'ok' 60
    $spielName = 'sa-no-such-game'
    Check 'a game is running: exit 6 and a clear message' ($r.Exit -eq 6 -and $r.Text -match 'already running \(process id \d+' -and $r.Text -match 'Nothing was started')
    Check 'a game is running: nothing started, nothing changed' ($r.Text -notmatch 'exit code:' -and (Get-Stand $daten) -eq $alles -and -not (Test-Path -LiteralPath $ausgabe))

    # --- The whole tool: a recording that cannot be moved ends with exit 5, although the data files are restored.
    $daten = Join-Path $root 'd-link'; $ausgabe = Join-Path $root 'a-link'
    $env:SA_DUMMY_DATEN = $daten
    New-Item -ItemType Directory -Path $daten | Out-Null
    $r = Run-Tool 'link' 60
    Check 'recording cannot be moved: exit 5, data files restored all the same' ($r.Exit -eq 5 -and $r.Text -match 'recordings moved out of the data folder: NO' -and
        $r.Text -match 'restored byte for byte: yes' -and (Test-Path -LiteralPath (Join-Path $daten 'recordings\link')))
    if (Test-Path -LiteralPath (Join-Path $daten 'recordings\link')) { [IO.Directory]::Delete((Join-Path $daten 'recordings\link')) }
    $daten = $daten0; $ausgabe = $ausgabe0; $env:SA_DUMMY_DATEN = $daten

    # --- The whole tool: discovered.json and recordings after a normal end, an error code, a crash, a time limit (abort).
    $daten0 = $daten; $ausgabe0 = $ausgabe
    $daten = Join-Path $root 'd1389'
    $env:SA_DUMMY_DATEN = $daten
    New-Datei (Join-Path $daten 'discovered.json') 'my pieces'
    New-Datei (Join-Path $daten 'recordings\20200101-000000-000\frame-000.png') 'my recording'
    $alt = Get-Stand (Join-Path $daten 'recordings')
    foreach ($fall in @(@('ok', 60, 0), @('fail', 60, 3), @('crash', 60, 3), @('hang', 4, 2))) {
        $modus = $fall[0]
        $ausgabe = Join-Path $root "a-$modus"
        $r = Run-Tool $modus $fall[1]
        $neu = @(Get-ChildItem -LiteralPath (Join-Path $ausgabe 'recordings\neu') -ErrorAction SilentlyContinue)
        Check "${modus}: exit $($fall[2]), discovered.json back" ($r.Exit -eq $fall[2] -and [IO.File]::ReadAllText((Join-Path $daten 'discovered.json')) -eq 'my pieces')
        Check "${modus}: the drive's recording is in the output folder" ($neu.Count -eq 1 -and (Test-Path -LiteralPath (Join-Path $neu[0].FullName 'frame-000.png')) -and $r.Text -match 'recordings moved out of the data folder: yes')
        Check "${modus}: old recordings untouched, nothing new left" ((Get-Stand (Join-Path $daten 'recordings')) -eq $alt)
    }

    # Two drives of a comparison: both start with the same discovered.json, one recording each in the output.
    $ausgabe = Join-Path $root 'a-zwei'
    $seen = Join-Path $root 'seen-d.txt'
    $env:SA_DUMMY_SEEN = $seen
    $r = Run-Tool 'ok' 60 @('-ExeAlt', $ps)
    Remove-Item Env:SA_DUMMY_SEEN
    $gesehen = @(Get-Content -LiteralPath "$seen.discovered")
    Check 'two drives: the second starts with the same discovered.json' ($gesehen.Count -eq 2 -and $gesehen[0] -eq 'my pieces' -and $gesehen[1] -eq 'my pieces')
    Check 'two drives: one recording each in the output, old ones untouched' (@(Get-ChildItem -LiteralPath (Join-Path $ausgabe 'recordings\alt')).Count -eq 1 -and
        @(Get-ChildItem -LiteralPath (Join-Path $ausgabe 'recordings\neu')).Count -eq 1 -and (Get-Stand (Join-Path $daten 'recordings')) -eq $alt)

    # A data folder without discovered.json and recordings\: two tool calls in a row, afterwards neither exists.
    $daten = Join-Path $root 'd1389-leer'
    $env:SA_DUMMY_DATEN = $daten
    New-Item -ItemType Directory -Path $daten | Out-Null
    $ausgabe = Join-Path $root 'a-leer'
    $r1 = Run-Tool 'ok' 60
    $r2 = Run-Tool 'ok' 60
    Check 'empty data folder, two calls: no discovered.json and no recordings folder left' ($r1.Exit -eq 0 -and $r2.Exit -eq 0 -and
        -not (Test-Path -LiteralPath (Join-Path $daten 'discovered.json')) -and -not (Test-Path -LiteralPath (Join-Path $daten 'recordings')))
    Check 'empty data folder, two calls: both recordings are kept' (@(Get-ChildItem -LiteralPath (Join-Path $ausgabe 'recordings\neu')).Count -eq 2)

    # Abort by a restore that fails (the dummy destroys the backup): the recording still leaves the data folder.
    $ausgabe = Join-Path $root 'a-kaputt'
    $env:SA_DUMMY_SICHERUNG = Join-Path $ausgabe 'sicherung'
    New-Item -ItemType Directory -Path (Join-Path $daten 'logs') -Force | Out-Null
    $r = Run-Tool 'sabotage' 60
    Remove-Item Env:SA_DUMMY_SICHERUNG
    Check 'failed restore: exit 5, the recording is moved all the same' ($r.Exit -eq 5 -and -not (Test-Path -LiteralPath (Join-Path $daten 'recordings')) -and
        @(Get-ChildItem -LiteralPath (Join-Path $ausgabe 'recordings\neu')).Count -eq 1)
    $daten = $daten0; $ausgabe = $ausgabe0; $env:SA_DUMMY_DATEN = $daten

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
