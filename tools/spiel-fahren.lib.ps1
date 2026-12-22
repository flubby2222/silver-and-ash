# Logic for tools/spiel-fahren.ps1 (issue #1194): back up and restore the game's data files byte for byte, move new
# recordings out of the data folder, run an exe with a time limit, normalise a log. No game window is needed to test it:
# tools/spiel-fahren.tests.ps1 uses a dummy program.
# Keep this file ASCII-only.

# The files a drive may change and that must come back as they were. Names in the data folder.
$script:FahrtDateien = @('settings.json', 'runs.log', 'discovered.json')

# The process name of the game: while one runs, no drive starts.
$script:FahrtSpielprozess = 'SilverAndAsh.Game'

# The running processes of that name. Only looks, never touches them.
function Get-FahrtSpiele([string]$Name) {
    @(Get-Process -Name $Name -ErrorAction SilentlyContinue)
}

function Get-FahrtDatenordner {
    Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'SilverAndAsh'
}

# Copies a folder with .NET calls only (no wildcards: a path like aus[1] is taken literally). Timestamps and attributes are
# kept. Hidden files are included. Errors are not swallowed.
function Copy-FahrtOrdner([string]$Von, [string]$Nach) {
    [IO.Directory]::CreateDirectory($Nach) | Out-Null
    foreach ($eintrag in [IO.Directory]::GetFileSystemEntries($Von)) {
        $ziel = Join-Path $Nach ([IO.Path]::GetFileName($eintrag))
        if ([IO.Directory]::Exists($eintrag)) { Copy-FahrtOrdner $eintrag $ziel } else { [IO.File]::Copy($eintrag, $ziel, $true) }
    }
}

# $true if $Pfad is $Ordner or lies below it (case-insensitive, no matter how the paths are written).
function Test-FahrtUnter([string]$Pfad, [string]$Ordner) {
    $p = [IO.Path]::GetFullPath($Pfad).TrimEnd('\') + '\'
    $o = [IO.Path]::GetFullPath($Ordner).TrimEnd('\') + '\'
    $p.StartsWith($o, [StringComparison]::OrdinalIgnoreCase)
}

# Copies the files above and the folder logs\ to <Sicherung>. A file or folder that does not exist is noted by a
# marker file "<name>.fehlt", so that the restore deletes what the drive created. The copy is checked against the original
# by checksums; if it is not complete, this throws before the drive starts.
function Save-FahrtDaten([string]$Daten, [string]$Sicherung) {
    if (Test-FahrtUnter $Sicherung $Daten) { throw "The backup folder '$Sicherung' must not lie inside the data folder '$Daten'." }
    New-Item -ItemType Directory -Path $Sicherung -Force | Out-Null
    foreach ($name in $script:FahrtDateien) {
        $quelle = Join-Path $Daten $name
        $ziel = Join-Path $Sicherung $name
        Remove-Item -LiteralPath $ziel, "$ziel.fehlt" -Force -ErrorAction SilentlyContinue
        if (Test-Path -LiteralPath $quelle -PathType Leaf) {
            [IO.File]::Copy($quelle, $ziel, $true)
        } else {
            [IO.File]::WriteAllBytes("$ziel.fehlt", [byte[]]@())
        }
    }
    # The game writes one game-*.log per start and keeps only ten: a few drives would push the human's own logs out.
    $logs = Join-Path $Daten 'logs'
    $logsKopie = Join-Path $Sicherung 'logs'
    Remove-Item -LiteralPath $logsKopie, "$logsKopie.fehlt" -Recurse -Force -ErrorAction SilentlyContinue
    if (Test-Path -LiteralPath $logs -PathType Container) {
        Copy-FahrtOrdner $logs $logsKopie
    } else {
        [IO.File]::WriteAllBytes("$logsKopie.fehlt", [byte[]]@())
    }
    if (-not (Test-FahrtGleich (Get-FahrtPruefsummen $Daten) (Get-FahrtPruefsummen $Sicherung))) {
        throw "The backup in '$Sicherung' is not complete: nothing was started."
    }
}

# Puts the files back byte for byte (also the timestamps, so that even a file that only was touched looks as before).
# <Erwartet> are the checksums taken before the backup (Get-FahrtPruefsummen of the data folder). Before anything is
# deleted, the backup is checked against them; if it is not complete, this throws and deletes nothing.
function Restore-FahrtDaten([string]$Daten, [string]$Sicherung, $Erwartet) {
    foreach ($name in $script:FahrtDateien + @('logs')) {
        $kopie = Join-Path $Sicherung $name
        if (-not ((Test-Path -LiteralPath "$kopie.fehlt") -or (Test-Path -LiteralPath $kopie))) {
            throw "Backup of '$name' is missing in '$Sicherung': the data folder was not restored."
        }
    }
    if (-not (Test-FahrtGleich $Erwartet (Get-FahrtPruefsummen $Sicherung))) {
        throw "The backup in '$Sicherung' is not complete: nothing was deleted and the data folder was not restored."
    }
    New-Item -ItemType Directory -Path $Daten -Force | Out-Null
    foreach ($name in $script:FahrtDateien) {
        $ziel = Join-Path $Daten $name
        $kopie = Join-Path $Sicherung $name
        if (Test-Path -LiteralPath "$kopie.fehlt") {
            Remove-Item -LiteralPath $ziel -Force -ErrorAction SilentlyContinue
        } else {
            [IO.File]::Copy($kopie, $ziel, $true)
        }
    }
    $logs = Join-Path $Daten 'logs'
    $logsKopie = Join-Path $Sicherung 'logs'
    Remove-Item -LiteralPath $logs -Recurse -Force -ErrorAction SilentlyContinue
    if (Test-Path -LiteralPath $logsKopie -PathType Container) { Copy-FahrtOrdner $logsKopie $logs }
}

# SHA-256 of every guarded file ("-" if it does not exist) and of every file in logs\ (key "logs\<name>", hidden files
# included): for comparing before and after with Test-FahrtGleich.
function Get-FahrtPruefsummen([string]$Daten) {
    $summen = [ordered]@{}
    foreach ($name in $script:FahrtDateien) {
        $pfad = Join-Path $Daten $name
        if (Test-Path -LiteralPath $pfad -PathType Leaf) {
            $summen[$name] = (Get-FileHash -LiteralPath $pfad -Algorithm SHA256).Hash
        } else {
            $summen[$name] = '-'
        }
    }
    $logs = Join-Path $Daten 'logs'
    if (Test-Path -LiteralPath $logs -PathType Container) {
        foreach ($datei in @(Get-ChildItem -LiteralPath $logs -File -Recurse -Force | Sort-Object FullName)) {
            $summen['logs\' + $datei.FullName.Substring($logs.Length + 1)] = (Get-FileHash -LiteralPath $datei.FullName -Algorithm SHA256).Hash
        }
    }
    $summen
}

# $true if both checksum lists have the same files with the same hashes (a file only on one side counts as a difference).
# Prints each difference.
function Test-FahrtGleich($Vorher, $Nachher) {
    $gleich = $true
    foreach ($name in @($Vorher.Keys) + @($Nachher.Keys) | Select-Object -Unique) {
        if ($Vorher[$name] -ne $Nachher[$name]) { $gleich = $false; Write-Host "WARNING: $name differs from before the drive." }
    }
    $gleich
}

# Recordings (issue #1389) are not backed up and restored: a drive only adds to recordings\, and whatever it adds is moved
# to the output folder. This notes what is there before the drive, so that nothing of it is ever moved or deleted.
function Get-FahrtAufnahmen([string]$Daten) {
    $ordner = Join-Path $Daten 'recordings'
    $namen = New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
    $da = [IO.Directory]::Exists($ordner)
    if ($da) { foreach ($e in [IO.Directory]::GetFileSystemEntries($ordner)) { $null = $namen.Add([IO.Path]::GetFileName($e)) } }
    [pscustomobject]@{ OrdnerDa = $da; Namen = $namen }
}

# SHA-256 of a file (key ".") or of every file of a folder, hidden ones included (key: path inside the folder).
function Get-FahrtInhalt([string]$Pfad) {
    $summen = [ordered]@{}
    if ([IO.Directory]::Exists($Pfad)) {
        foreach ($datei in @([IO.Directory]::GetFiles($Pfad, '*', [IO.SearchOption]::AllDirectories) | Sort-Object)) {
            $summen[$datei.Substring($Pfad.TrimEnd('\').Length + 1)] = (Get-FileHash -LiteralPath $datei -Algorithm SHA256 -ErrorAction Stop).Hash
        }
    } else {
        $summen['.'] = (Get-FileHash -LiteralPath $Pfad -Algorithm SHA256 -ErrorAction Stop).Hash
    }
    $summen
}

# $true if $Pfad or anything inside it is a link (junction, symbolic link). Links are not followed.
function Test-FahrtLink([string]$Pfad) {
    if ([IO.File]::GetAttributes($Pfad) -band [IO.FileAttributes]::ReparsePoint) { return $true }
    if ([IO.Directory]::Exists($Pfad)) {
        foreach ($eintrag in [IO.Directory]::GetFileSystemEntries($Pfad)) { if (Test-FahrtLink $eintrag) { return $true } }
    }
    $false
}

# Everything in <Pfad> with its size (folders: "-") as one text: if it is the same a moment later, nobody is writing.
function Get-FahrtGroessen([string]$Pfad) {
    if (-not [IO.Directory]::Exists($Pfad)) { return [string](New-Object IO.FileInfo $Pfad).Length }
    $zeilen = foreach ($e in [IO.Directory]::GetFileSystemEntries($Pfad, '*', [IO.SearchOption]::AllDirectories)) {
        if ([IO.Directory]::Exists($e)) { "$e|-" } else { "$e|" + (New-Object IO.FileInfo $e).Length }
    }
    (@($zeilen) | Sort-Object) -join "`n"
}

# Removes from <Quelle> only what was copied and compared (<Dateien>: the keys of Get-FahrtInhalt), then the empty
# folders. Never -recursive: a file that appeared meanwhile stays, and so does its folder (this then throws).
function Remove-FahrtKopiert([string]$Quelle, $Dateien) {
    if (-not [IO.Directory]::Exists($Quelle)) { [IO.File]::Delete($Quelle); return }
    foreach ($datei in $Dateien) { [IO.File]::Delete((Join-Path $Quelle $datei)) }
    foreach ($ordner in @([IO.Directory]::GetDirectories($Quelle, '*', [IO.SearchOption]::AllDirectories) | Sort-Object Length -Descending)) {
        [IO.Directory]::Delete($ordner)
    }
    [IO.Directory]::Delete($Quelle)
}

# Moves every folder (and file) of recordings\ that is not in <Vorher> (Get-FahrtAufnahmen) to <Ziel>. Copy, compare, only then
# delete: the output folder is usually on another drive, where a plain move of a folder fails. Nothing at the target is
# overwritten (a taken name gets -2, -3, ...). A link (junction), or a folder that holds one, stays where it is as a whole.
# Only what rests is moved: file list and sizes must stay the same for <RuheMs>. A recording that is still being written
# (the human pressed F9 while a drive ran) stays. If the drive created recordings\ itself and it is empty afterwards, it
# goes too. Never throws; returns $false if something new is still in recordings\.
function Move-FahrtAufnahmen([string]$Daten, [string]$Ziel, $Vorher, [int]$RuheMs = 2000) {
    $alles = $true
    try {
        $ordner = Join-Path $Daten 'recordings'
        if (-not [IO.Directory]::Exists($ordner)) { return $true }
        $stand = [ordered]@{}
        foreach ($quelle in [IO.Directory]::GetFileSystemEntries($ordner)) {
            if ($Vorher.Namen.Contains([IO.Path]::GetFileName($quelle))) { continue }
            try {
                if (Test-FahrtLink $quelle) { throw 'it is or holds a link, not a recording' }
                $stand[$quelle] = Get-FahrtGroessen $quelle
            } catch {
                Write-Host "WARNING: new recording stays in the data folder: $quelle ($($_.Exception.Message))"
                $alles = $false
            }
        }
        if ($stand.Count) { Start-Sleep -Milliseconds $RuheMs }
        foreach ($quelle in @($stand.Keys)) {
            $name = [IO.Path]::GetFileName($quelle)
            try {
                if ((Get-FahrtGroessen $quelle) -cne $stand[$quelle]) { throw 'it is still being written' }
                [IO.Directory]::CreateDirectory($Ziel) | Out-Null
                $ablage = Join-Path $Ziel $name
                for ($i = 2; Test-Path -LiteralPath $ablage; $i++) {
                    $ablage = Join-Path $Ziel ([IO.Path]::GetFileNameWithoutExtension($name) + "-$i" + [IO.Path]::GetExtension($name))
                }
                $istOrdner = [IO.Directory]::Exists($quelle)
                if ($istOrdner) { Copy-FahrtOrdner $quelle $ablage } else { [IO.File]::Copy($quelle, $ablage) }
                $inhalt = Get-FahrtInhalt $quelle
                if (-not (Test-FahrtGleich $inhalt (Get-FahrtInhalt $ablage))) { throw "the copy in '$ablage' differs" }
                Remove-FahrtKopiert $quelle @($inhalt.Keys)
                Write-Host "New recording moved to: $ablage"
            } catch {
                Write-Host "WARNING: new recording stays in the data folder: $quelle ($($_.Exception.Message))"
                $alles = $false
            }
        }
        # Something that appeared while the others were moved is still there: that is not a success either.
        foreach ($rest in [IO.Directory]::GetFileSystemEntries($ordner)) {
            if (-not $Vorher.Namen.Contains([IO.Path]::GetFileName($rest))) { $alles = $false }
        }
        # Without -recursive: only an empty folder can be removed this way.
        if (-not $Vorher.OrdnerDa -and [IO.Directory]::GetFileSystemEntries($ordner).Length -eq 0) { [IO.Directory]::Delete($ordner) }
    } catch {
        Write-Host "WARNING: could not move the new recordings: $($_.Exception.Message)"
        $alles = $false
    }
    $alles
}

# Makes two logs of the same drive comparable: time, paths, seed, version and process numbers are replaced.
function ConvertTo-NormalisiertesLog([string[]]$Zeilen) {
    foreach ($zeile in $Zeilen) {
        $z = $zeile
        # Date and time anywhere in the line (log prefix, "Run ended: 2026-12-16 09:47:54 | ...").
        $z = $z -replace '\d{4}-\d{2}-\d{2}[ T]\d{2}:\d{2}:\d{2}([.,]\d+)?( ?[+-]\d{2}:\d{2})?', '<time>'
        $z = $z -replace '[A-Za-z]:\\[^\s''"<>|,;)]*', '<path>'
        $z = $z -replace '(?i)seed(\s*[=:]?\s*)-?\d+', 'seed$1<n>'
        $z = $z -replace '\d+\.\d+\.\d+(-[0-9A-Za-z.]+)?(\+[0-9a-f]{7,40})?', '<version>'
        $z = $z -replace '(?i)\b(pid|process id)(\s*[=:]?\s*)\d+', '$1$2<n>'
        $z = $z -replace '\d+([.,]\d+)? ?(ms|s)\b', '<duration>'
        # Run times ("0:03") and tick counts follow the real frame time, so they vary a little from run to run.
        $z = $z -replace '\b\d+:\d{2}\b', '<duration>'
        $z = $z -replace '(?i)\bticks \d+', 'ticks <n>'
        $z
    }
}

# The newest game-*.log of <Daten>\logs written after $Seit, else $null.
function Find-FahrtLog([string]$Daten, [datetime]$Seit) {
    $ordner = Join-Path $Daten 'logs'
    if (-not (Test-Path -LiteralPath $ordner)) { return $null }
    Get-ChildItem -LiteralPath $ordner -Filter 'game-*.log' -File |
        Where-Object { $_.LastWriteTime -ge $Seit.AddSeconds(-1) } |
        Sort-Object Name | Select-Object -Last 1
}

# Starts the exe, waits at most $ZeitlimitSekunden, kills only the process it started (by id) on a time limit.
# Returns Exit (int or $null), Zeitlimit (bool), Start (datetime), Sekunden.
function Invoke-Fahrt([string]$Exe, [string[]]$Argumente, [int]$ZeitlimitSekunden, [string]$Arbeitsordner, [bool]$Versteckt = $false) {
    $start = Get-Date
    $info = @{ FilePath = $Exe; PassThru = $true; ErrorAction = 'Stop' }
    if ($Argumente -and $Argumente.Count -gt 0) {
        $info.ArgumentList = ($Argumente | ForEach-Object { if ($_ -match '\s') { '"' + $_ + '"' } else { $_ } }) -join ' '
    }
    # Only helper programs are hidden (tests); the game keeps its own window.
    if ($Versteckt) { $info.WindowStyle = 'Hidden' }
    if ($Arbeitsordner) { $info.WorkingDirectory = $Arbeitsordner }
    $prozess = Start-Process @info
    $zeitlimit = $false
    try {
        if (-not $prozess.WaitForExit($ZeitlimitSekunden * 1000)) {
            $zeitlimit = $true
            Stop-Process -Id $prozess.Id -Force -ErrorAction SilentlyContinue
            $null = $prozess.WaitForExit(10000)
        }
        $code = if ($zeitlimit) { $null } else { $prozess.ExitCode }
    } finally {
        if (-not $prozess.HasExited) {
            Stop-Process -Id $prozess.Id -Force -ErrorAction SilentlyContinue
            $null = $prozess.WaitForExit(10000)
        }
    }
    [pscustomobject]@{ Exit = $code; Zeitlimit = $zeitlimit; Start = $start; Sekunden = [math]::Round(((Get-Date) - $start).TotalSeconds, 1) }
}

# The extra game arguments of a drive. -Weitere may separate arguments with | (through -File a comma list arrives as one
# element). A comparison needs the same level in both runs, so it gets --seed 7 - unless the arguments name a seed or
# --showroom (LaunchOptions: the showroom takes no seed). A fixed --level still rolls its figures and loot with the seed.
function Get-FahrtWeitere([string[]]$Weitere, [bool]$Vergleich) {
    $w = @($Weitere | ForEach-Object { $_ -split '\|' } | Where-Object { $_ })
    if ($Vergleich -and -not ($w | Where-Object { $_ -in @('--seed', '--showroom') })) { $w += @('--seed', '7') }
    $w
}
