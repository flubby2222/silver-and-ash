# Shared parts of the disk check (issues #1596, #1703): tools/platte-pruefen.ps1, .claude/hooks/platte-check.ps1 and
# tools/leere-temp-ordner.ps1. Dot-source it. It only reads: nothing here removes or writes a file.
# Keep this file ASCII-only (Windows PowerShell 5.1); umlauts come from [char] codes.

# Limits in GB free. Preliminary (issue #1596); this is the one place to change them.
$PlatteWarnungGB = 20
$PlatteSperreGB = 10

# The drive the project lies on (issue #1703): warning only, no lock. Preliminary.
$PlatteProjektWarnungGB = 50

# Our own causes in the temp folder of the user, one row each: label, pattern for the name of a direct entry and,
# with NurOrdner, folders only. An entry belongs to the first row that matches. Entries that match no row are not
# measured and never named: they may belong to other programs. The sessions come last, as they take longest.
$PlatteUrsachen = @(
    @{ Name = 'Protokolle Microsoft.NET.Workload_*.log'; Muster = '^Microsoft\.NET\.Workload_.*\.log$' }
    @{ Name = 'mktemp-Ordner (u. a. tools/gegenprobe.sh)'; Muster = '^tmp\.[A-Za-z0-9]{10}$' }
    @{ Name = 'Temp-Ordner von Python-Werkzeugen'; Muster = '^tmp[a-z0-9_]{8}(\.[a-z0-9]+)?$' }
    @{ Name = 'Ordner unserer Werkzeuge und Tests'; NurOrdner = $true; Muster = '^(silver|sc-versuch|drehfilm_|streifen_|kartenbild|hudhoch|gehalten_nah_|teleporter_|long_weapons_|psx_passes|column_base|saeule\d|checksums-test-|konsole-probe-|datensicherung-|spieltest-hook-test-|stryker-|rueckfrage-test-|schluessel-test-|waechter-test-|wikitest-|qc-|pr-nachziehen-|pa-[0-9a-f]|platte-test-|course-runs-|preview-runs-|photo-folder-)' }
    @{ Name = 'Bilder- und Filmordner (Einzelbilder)'; NurOrdner = $true; Muster = '(_bilder$|^bilder|^frames|^fotos)' }
    @{ Name = 'Zufallsordner von dotnet (build/test) und MSBuild'; NurOrdner = $true; Muster = '^([a-z0-9]{8}\.[a-z0-9]{3}|MSBuild.*|\.vstest)$' }
    @{ Name = 'Blender-Sitzungsordner'; NurOrdner = $true; Muster = '^blender_' }
    @{ Name = 'Scratchpads und Ausgabedateien der Sitzungen (Temp\claude)'; NurOrdner = $true; Muster = '^claude$' }
)

# Free space in GB, or $null if it cannot be measured.
function Get-FreierPlatzGB([string]$Laufwerk) {
    try { return [double](New-Object IO.DriveInfo $Laufwerk).AvailableFreeSpace / 1GB } catch { return $null }
}

# 0 = enough, 1 = below the warning limit, 2 = below the lock limit.
function Get-PlatteStufe([double]$FreiGB, [double]$WarnungGB, [double]$SperreGB) {
    if ($FreiGB -lt $SperreGB) { return 2 }
    if ($FreiGB -lt $WarnungGB) { return 1 }
    return 0
}

# The line about the drive the project lies on: an object with Knapp (below $PlatteProjektWarnungGB) and Text, or
# $null if there is nothing to say: the project lies on the checked drive $Laufwerk, whose own limits then count.
# $ProjektLaufwerk and $ProjektFreiGB are for trials and tests; empty and -1 mean: the drive of this file, measured.
function Get-ProjektPlatte([string]$Laufwerk, [string]$ProjektLaufwerk, [double]$ProjektFreiGB) {
    if (-not $ProjektLaufwerk) { $ProjektLaufwerk = $PSScriptRoot }
    $drive = $ProjektLaufwerk.Substring(0, 1).ToUpperInvariant()
    if ($drive -eq $Laufwerk.Substring(0, 1).ToUpperInvariant()) { return $null }
    $free = if ($ProjektFreiGB -ge 0) { $ProjektFreiGB } else { Get-FreierPlatzGB $drive }
    if ($null -eq $free) {
        return [pscustomobject]@{ Knapp = $false; Text = "Platte ${drive}: (Laufwerk des Projekts): freier Platz nicht messbar." }
    }
    $low = $free -lt $PlatteProjektWarnungGB
    $text = 'Platte {0}: (Laufwerk des Projekts): {1:N1} GB frei (Warnung unter {2} GB): {3}' -f `
        $drive, $free, $PlatteProjektWarnungGB, $(if ($low) { 'knapp (Warnung)' } else { 'genug' })
    if ($low) { $text += "`nFertige Arbeitskopien: python tools/arbeitskopien.py (listet nur; entfernen entscheidet der Mensch)." }
    return [pscustomobject]@{ Knapp = $low; Text = $text }
}

# The temp folder of the user on the system drive. A process whose TEMP was redirected to <worktree>\tmp\t
# (tools/temp-umlenken.*, issue #1563) still means the folder of the user here, not the redirected one.
function Get-BenutzerTemp {
    $temp = [IO.Path]::GetTempPath().TrimEnd('\')
    if ($temp -match '[\\/]tmp[\\/]t$' -and $env:LOCALAPPDATA) { return (Join-Path $env:LOCALAPPDATA 'Temp') }
    return $temp
}

# Sizes of our own causes in $TempPfad: an object with Zeilen (largest first: Name, Bytes, Anzahl of direct
# entries, Vollstaendig) and Vollstaendig. Stops measuring after $ZeitbudgetMs; what is not fully measured then has
# Vollstaendig = $false, its size is a lower bound. Links are never followed. Unreadable folders are skipped.
function Get-Verursacher([string]$TempPfad, [int]$ZeitbudgetMs) {
    $watch = [Diagnostics.Stopwatch]::StartNew()
    $rows = @()
    $listed = $true
    foreach ($cause in $PlatteUrsachen) {
        $rows += [pscustomobject]@{
            Name = $cause.Name; Bytes = [long]0; Anzahl = 0; Vollstaendig = $true
            Ordner = New-Object Collections.Generic.List[IO.DirectoryInfo]
        }
    }
    try {
        foreach ($entry in (New-Object IO.DirectoryInfo $TempPfad).EnumerateFileSystemInfos()) {
            if ($watch.ElapsedMilliseconds -ge $ZeitbudgetMs) { $listed = $false; break }
            if ($entry.Attributes -band [IO.FileAttributes]::ReparsePoint) { continue }
            $isFolder = $entry -is [IO.DirectoryInfo]
            for ($i = 0; $i -lt $PlatteUrsachen.Count; $i++) {
                if ($PlatteUrsachen[$i].NurOrdner -and -not $isFolder) { continue }
                if ($entry.Name -notmatch $PlatteUrsachen[$i].Muster) { continue }
                $rows[$i].Anzahl++
                if ($isFolder) { $rows[$i].Ordner.Add($entry) } else { $rows[$i].Bytes += $entry.Length }
                break
            }
        }
    } catch { $listed = $false }
    if (-not $listed) { foreach ($row in $rows) { $row.Vollstaendig = $false } }

    $seen = 0
    foreach ($row in $rows) {
        $stack = New-Object Collections.Generic.Stack[IO.DirectoryInfo]
        foreach ($folder in $row.Ordner) { $stack.Push($folder) }
        while ($stack.Count -gt 0) {
            if ($watch.ElapsedMilliseconds -ge $ZeitbudgetMs) { $row.Vollstaendig = $false; break }
            try {
                foreach ($item in $stack.Pop().EnumerateFileSystemInfos()) {
                    if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) { continue }
                    if ($item -is [IO.DirectoryInfo]) { $stack.Push($item) } else { $row.Bytes += $item.Length }
                    $seen++
                    if ($seen % 500 -eq 0 -and $watch.ElapsedMilliseconds -gt $ZeitbudgetMs) { break }
                }
            } catch { }
        }
    }
    $found = @($rows | Where-Object { $_.Anzahl -gt 0 } | Sort-Object Bytes -Descending |
        Select-Object Name, Bytes, Anzahl, Vollstaendig)
    return [pscustomobject]@{
        Zeilen = $found
        Vollstaendig = ($listed -and @($found | Where-Object { -not $_.Vollstaendig }).Count -eq 0)
    }
}

# The lines that name the largest causes. $TempName is what is printed for the folder (never a path with a user name).
function Format-Verursacher($Verursacher, [int]$Anzahl, [string]$TempName) {
    $oe = [string][char]0xF6; $ss = [string][char]0xDF
    $all = @($Verursacher.Zeilen)
    $cut = "  >= und 'nicht zu Ende gemessen' heisst: Zeitgrenze erreicht, es ist mindestens so viel."
    if ($all.Count -eq 0) {
        if (-not $Verursacher.Vollstaendig) { return @("Verursacher in $TempName nicht zu Ende gemessen.", $cut) }
        return @("Keine eigenen Verursacher in $TempName gefunden.")
    }
    $lines = @("Gr${oe}${ss}te eigene Verursacher in ${TempName}:")
    foreach ($row in ($all | Select-Object -First $Anzahl)) {
        $bound = if ($row.Vollstaendig) { '  ' } else { '>=' }
        $lines += '  {0} {1,9:N0} MB  {2} ({3} Eintr{4}ge)' -f $bound, ($row.Bytes / 1MB), $row.Name, $row.Anzahl, ([string][char]0xE4)
    }
    if (-not $Verursacher.Vollstaendig) { $lines += $cut }
    return $lines
}
