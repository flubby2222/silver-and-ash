# Removes the check folders of tester and reviewer sessions once their pull request is merged or closed (issue #1375),
# reports folders full of numbered single pictures and warns when the drive runs full (issue #1442).
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\pruefordner-aufraeumen.ps1 -Root <folder> [-DryRun] [-Repo owner/name]
#       [-MindestBilder 50] [-SchwelleGB 20] [-Laufwerk C] [-TempPfad <folder>] [-ObenBis <folder>]
#
# Only direct subfolders of -Root are looked at, and only those named like a tester or reviewer folder: tester-, te,
# rev, rv, wt-rev, review or fotos, or the single letter c, p or r (without a hyphen), directly before the pull request
# number (3 to 5 digits), then at most one short suffix (tester-1365b, rev1374r2, rev1359-neu, c1384, r1374g). Every
# other name stays, agent copies (agent-<hex>) among them.
# SHORT NAMES (fotos, c, p, r) also start picture sizes and years (p1366, fotos-1366). Such a folder goes only if it
# holds a git working copy AND every file and link in it lies in one; else it is only reported, never removed.
# Long names (tester-, te, rev, rv, wt-rev, review) go with everything in them; the output says how many files and
# links lie outside the working copies.
# -Root must not be a check folder or lie in one: what is inside belongs to that pull request, open or not. So that
# this shows in the path, -Root must be the real one: no link anywhere in it, no subst or network drive.
# Folders without a check folder name are only counted, in one line.
# -ObenBis: the look upwards for a check folder in the path of -Root ends below this folder. Only for the test, whose
# temp folder may itself lie in one.
#
# SINGLE PICTURES: -DryRun also reports every folder below -Root (links not followed) with at least -MindestBilder
# numbered pictures of the same name (frame-0001.png ...). NOTHING deletes them here; what they lie in goes only as a
# whole, as a check folder above. A run without -DryRun does not search (that can take minutes) and names the command.
#
# FREE SPACE: with less than -SchwelleGB GB free on drive -Laufwerk the run warns and names the five largest folders
# directly under -TempPfad (default: the temp folder of this process).
# Doubt means keep: failing gh or git, uncommitted changes, commits that no remote has, a bare repository, a locked or
# unregistered working copy. There is no --force. Links are removed, never followed.
# IGNORED FILES ARE DELETED with the folder (build output, logs, StrykerOutput/); the output says how many.
# If a folder with a working copy cannot be removed completely, <name>.loeschen-abgebrochen stays in -Root and later
# runs keep that folder: git may already have dropped its '.git', so the rest could not be checked again.
# Exit 0 = done, 1 = bad -Root or parameter, 2 = at least one folder could not be removed completely.
# Test: tools\pruefordner-aufraeumen.tests.ps1
# Keep this file ASCII-only (Windows PowerShell 5.1); umlauts come from [char] codes.
param(
    [Parameter(Mandatory = $true)][string]$Root,
    [switch]$DryRun,
    [string]$Repo = 'flubby2222/silver-and-ash',
    [ValidateRange(10, 1000000)][int]$MindestBilder = 50,
    [ValidateRange(0, 1000000)][double]$SchwelleGB = 20,
    [ValidatePattern('^[A-Za-z]:?\\?$')][string]$Laufwerk = 'C',
    [string]$TempPfad = '',
    [string]$ObenBis = ''
)
$ErrorActionPreference = 'Stop'
$ae = [string][char]0xE4; $oe = [string][char]0xF6; $ue = [string][char]0xFC
. (Join-Path $PSScriptRoot 'ordner-loeschen.lib.ps1')
if ($ObenBis) { $ObenBis = Get-NormalPath $ObenBis }

# Runs gh or git; stderr is kept apart so it never counts as output.
function Invoke-Tool([string]$exe, [string[]]$arguments) {
    $ErrorActionPreference = 'Continue'
    $encoding = $null
    try { $encoding = [Console]::OutputEncoding; [Console]::OutputEncoding = New-Object Text.UTF8Encoding($false) } catch { }
    try {
        $all = @(& $exe @arguments 2>&1)
        $code = $LASTEXITCODE
    } catch {
        return @{ Code = -1; Out = @(); Err = "$($_.Exception.Message)" }
    } finally {
        if ($encoding) { try { [Console]::OutputEncoding = $encoding } catch { } }
    }
    $out = @($all | Where-Object { $_ -isnot [System.Management.Automation.ErrorRecord] } | ForEach-Object { "$_" })
    $err = @($all | Where-Object { $_ -is [System.Management.Automation.ErrorRecord] } | ForEach-Object { "$_" }) -join ' '
    return @{ Code = $code; Out = $out; Err = $err.Trim() }
}

# Returns @{ Number; Short }: Number is $null unless the name is that of a tester or reviewer folder. A looser
# rule would read agent copies like agent-a322bc43bf40f76e8 as pull request 322. Short: fotos, c, p or r.
function Get-PrNumber([string]$name) {
    if ($name -match '^(?:(?:tester|te|wt-rev|review|rev|rv)-?|(fotos-?|[cpr]))([1-9][0-9]{2,4})(?:[a-z][0-9]?|[-_][a-z]{1,8}[0-9]?)?$') {
        return @{ Number = $Matches[2]; Short = [bool]$Matches[1] }
    }
    return @{ Number = $null }
}

# Returns @{ Done; Reason }: Done only for MERGED or CLOSED, everything else keeps the folder.
function Get-PrState([string]$number) {
    $r = Invoke-Tool 'gh' @('pr', 'view', $number, '--repo', $Repo, '--json', 'number,state')
    if ($r.Code -ne 0) { return @{ Done = $false; Reason = "PR #${number}: gh fehlgeschlagen ($($r.Err))" } }
    try { $pr = ($r.Out -join "`n") | ConvertFrom-Json } catch { $pr = $null }
    if ($null -eq $pr -or "$($pr.number)" -cne $number) { return @{ Done = $false; Reason = "PR #${number}: Antwort von gh unlesbar" } }
    $state = "$($pr.state)"
    if ($state -ceq 'MERGED' -or $state -ceq 'CLOSED') { return @{ Done = $true; Reason = "PR #$number $state" } }
    return @{ Done = $false; Reason = "PR #$number ist $state" }
}

# Walks a folder without following links: size, links, every '.git' entry and every bare repository. Loose and
# LooseBytes: the files and links that lie in no working copy, that is in no folder with a '.git' or below one.
function Get-Scan([string]$path) {
    $scan = @{ Bytes = [long]0; Loose = 0; LooseBytes = [long]0; Links = New-Object System.Collections.ArrayList; Git = New-Object System.Collections.ArrayList; Bare = New-Object System.Collections.ArrayList }
    $todo = New-Object System.Collections.Stack
    $todo.Push(@($path, $false))
    while ($todo.Count -gt 0) {
        $dir, $inCopy = $todo.Pop()
        $entries = @((New-Object IO.DirectoryInfo $dir).GetFileSystemInfos())
        # A git folder not called '.git' (git clone --bare): HEAD, objects/ and refs/. Folders below '.git' do not count.
        $isFolder = @{}
        foreach ($entry in $entries) { $isFolder[$entry.Name] = $entry -is [IO.DirectoryInfo] }
        if ($isFolder.ContainsKey('HEAD') -and -not $isFolder['HEAD'] -and $isFolder['objects'] -and $isFolder['refs'] -and
            $dir.Substring($path.Length) -notmatch '\\\.git(\\|$)') { [void]$scan.Bare.Add($dir) }
        if ($isFolder.ContainsKey('.git')) { $inCopy = $true }
        foreach ($entry in $entries) {
            $isLink = [bool]($entry.Attributes -band [IO.FileAttributes]::ReparsePoint)
            $isDir = $entry -is [IO.DirectoryInfo]
            if ($entry.Name -eq '.git') { [void]$scan.Git.Add(@{ Dir = $dir; IsDir = $isDir; IsLink = $isLink }) }
            if ($isLink) { [void]$scan.Links.Add($entry); if (-not $inCopy) { $scan.Loose++ } }
            elseif ($isDir) { $todo.Push(@($entry.FullName, $inCopy)) }
            else {
                $scan.Bytes += $entry.Length
                if (-not $inCopy) { $scan.Loose++; $scan.LooseBytes += $entry.Length }
            }
        }
    }
    return $scan
}

# Checks one working copy inside the folder $folder. Returns @{ Reason } to keep, else
# @{ Dir; Common; Linked; Ignored }, Ignored being the number of ignored files that go with it.
function Test-Checkout($entry, [string]$folder) {
    $dir = Get-NormalPath $entry.Dir
    if ($entry.IsLink) { return @{ Reason = '.git ist eine Verkn' + $ue + 'pfung' } }
    # --no-optional-locks: 'git status' would otherwise rewrite the index, also in a dry run.
    $git = @('-C', $dir, '--no-optional-locks', '-c', 'core.longpaths=true')

    $top = Invoke-Tool 'git' ($git + @('rev-parse', '--show-toplevel'))
    if ($top.Code -ne 0 -or $top.Out.Count -ne 1) { return @{ Reason = "git rev-parse fehlgeschlagen ($($top.Err))" } }
    # A broken '.git' makes git walk up to a repository around the folder.
    if ((Get-NormalPath $top.Out[0]) -ne $dir) { return @{ Reason = "git sieht hier eine andere Arbeitskopie" } }

    $status = Invoke-Tool 'git' ($git + @('status', '--porcelain', '--untracked-files=all', '--ignore-submodules=none'))
    if ($status.Code -ne 0) { return @{ Reason = "git status fehlgeschlagen ($($status.Err))" } }
    if ($status.Err -match 'could not|denied|too long') { return @{ Reason = "git status unvollst${ae}ndig ($($status.Err))" } }
    if (@($status.Out | Where-Object { $_.Trim() }).Count -gt 0) { return @{ Reason = "nicht committete $([char]0xC4)nderungen" } }

    $others = Invoke-Tool 'git' ($git + @('ls-files', '--others', '--ignored', '--exclude-standard'))
    if ($others.Code -ne 0) { return @{ Reason = "git ls-files fehlgeschlagen ($($others.Err))" } }
    $ignored = @($others.Out | Where-Object { $_ }).Count

    # A clone ('.git' folder) loses all its branches and stashes, a linked working copy only its HEAD.
    $refs = @('HEAD')
    if ($entry.IsDir) { $refs = @('--all', 'HEAD') }
    $ahead = Invoke-Tool 'git' ($git + @('rev-list', '--count') + $refs + @('--not', '--remotes'))
    if ($ahead.Code -ne 0 -or $ahead.Out.Count -ne 1) { return @{ Reason = "git rev-list fehlgeschlagen ($($ahead.Err))" } }
    if ($ahead.Out[0].Trim() -ne '0') { return @{ Reason = "$($ahead.Out[0].Trim()) nicht gepushte Commits" } }

    $common = Invoke-Tool 'git' ($git + @('rev-parse', '--git-common-dir'))
    if ($common.Code -ne 0 -or $common.Out.Count -ne 1) { return @{ Reason = "git rev-parse fehlgeschlagen ($($common.Err))" } }
    $commonDir = $common.Out[0].Replace('/', '\')
    if (-not [IO.Path]::IsPathRooted($commonDir)) { $commonDir = Join-Path $dir $commonDir }
    $commonDir = Get-NormalPath $commonDir

    $list = Invoke-Tool 'git' @('--git-dir', $commonDir, 'worktree', 'list', '--porcelain')
    if ($list.Code -ne 0) { return @{ Reason = "git worktree list fehlgeschlagen ($($list.Err))" } }
    $copies = @()
    foreach ($line in $list.Out) {
        if ($line.StartsWith('worktree ')) { $copies += @{ Path = Get-NormalPath $line.Substring(9); Locked = $false } }
        elseif ($line -match '^locked( |$)' -and $copies.Count -gt 0) { $copies[$copies.Count - 1].Locked = $true }
    }

    if ($entry.IsDir) {
        $outside = @($copies | Where-Object { -not (Test-Inside $_.Path $folder) })
        if ($outside.Count -gt 0) { return @{ Reason = "Klon mit Arbeitskopie au$([char]0xDF)erhalb des Ordners" } }
        return @{ Dir = $dir; Common = $commonDir; Linked = $false; Ignored = $ignored }
    }
    $own = @($copies | Where-Object { $_.Path -eq $dir })
    if ($own.Count -ne 1) { return @{ Reason = 'Arbeitskopie ist nicht registriert' } }
    if ($own[0].Locked) { return @{ Reason = 'Arbeitskopie ist gesperrt (git worktree lock)' } }
    return @{ Dir = $dir; Common = $commonDir; Linked = $true; Ignored = $ignored }
}

# Returns $null on success, else what went wrong.
function Remove-CheckFolder([string]$folder, $scan, $checkouts) {
    foreach ($link in $scan.Links) { Remove-Link $link }
    $linked = @($checkouts | Where-Object { $_.Linked } | Sort-Object { $_.Dir.Length } -Descending)
    foreach ($checkout in $linked) {
        $r = Invoke-Tool 'git' @('--git-dir', $checkout.Common, '-c', 'core.longpaths=true', 'worktree', 'remove', $checkout.Dir)
        if ($r.Code -ne 0) { return "git worktree remove fehlgeschlagen ($($r.Err))" }
    }
    if ([IO.Directory]::Exists($folder)) { Remove-Tree $folder }
    foreach ($common in @($linked | ForEach-Object { $_.Common } | Sort-Object -Unique)) {
        if (-not [IO.Directory]::Exists($common)) { continue }
        $r = Invoke-Tool 'git' @('--git-dir', $common, 'worktree', 'prune')
        if ($r.Code -ne 0) { return "git worktree prune fehlgeschlagen ($($r.Err))" }
    }
    return $null
}

function Format-Megabytes([long]$bytes) { ($bytes / 1MB).ToString('0.0', [Globalization.CultureInfo]::InvariantCulture) + ' MB' }

function Format-Gigabytes([double]$bytes) { ($bytes / 1GB).ToString('0.0', [Globalization.CultureInfo]::InvariantCulture) + ' GB' }

# Folders below $start (itself included) with numbered pictures, links and '.git' left out. Returns @{ Path; Files }:
# the pictures of every name that occurs often enough.
function Find-PictureFolders([string]$start) {
    $todo = New-Object System.Collections.Stack
    $todo.Push($start)
    while ($todo.Count -gt 0) {
        $dir = $todo.Pop()
        try { $entries = @((New-Object IO.DirectoryInfo $dir).GetFileSystemInfos()) }
        catch { continue }  # unreadable: not reported
        $groups = @{}
        foreach ($entry in $entries) {
            if ($entry.Attributes -band [IO.FileAttributes]::ReparsePoint) { continue }
            if ($entry -is [IO.DirectoryInfo]) { if ($entry.Name -ne '.git') { $todo.Push($entry.FullName) }; continue }
            if ($entry.Name -match '^(.*?)[0-9]{3,}(\.(?:png|jpg|jpeg|bmp|tif|tiff|exr|tga|ppm))$') {
                $key = $Matches[1] + '|' + $Matches[2]
                if (-not $groups.ContainsKey($key)) { $groups[$key] = New-Object System.Collections.ArrayList }
                [void]$groups[$key].Add($entry)
            }
        }
        $files = @($groups.Values | Where-Object { $_.Count -ge $MindestBilder } | ForEach-Object { $_ })
        if ($files.Count -gt 0) { @{ Path = $dir; Files = $files } }
    }
}

# The first part of $path (below -ObenBis) that is named like a check folder; else $null.
function Find-CheckPart([string]$path) {
    if ($ObenBis -and (Test-Inside $path $ObenBis)) { $path = $path.Substring($ObenBis.Length) }
    foreach ($part in $path.Split([char[]]'\', [StringSplitOptions]::RemoveEmptyEntries)) {
        if ((Get-PrNumber $part).Number) { return $part }
    }
    return $null
}

# The link at or above $path that is nearest to it, else $null.
function Find-Link([string]$path) {
    for ($dir = New-Object IO.DirectoryInfo $path; $dir.Parent; $dir = $dir.Parent) {
        if ($dir.Attributes -band [IO.FileAttributes]::ReparsePoint) { return $dir.FullName }
    }
    return $null
}

# A subst drive hides what lies above its folder. Says why -Root is refused for that, else $null.
function Get-SubstReason([string]$path) {
    $list = Invoke-Tool 'subst' @()
    if ($list.Code -ne 0) { return "ist nicht pr${ue}fbar (subst fehlgeschlagen)" }
    if ($list.Out -match "^$($path.Substring(0, 2))\\: => ") { return 'liegt auf einem subst-Laufwerk: den echten Pfad angeben' }
    return $null
}

# Size of a folder without following links; what cannot be read counts as nothing.
function Get-FolderBytes([string]$path) {
    $bytes = [long]0
    $todo = New-Object System.Collections.Stack
    $todo.Push($path)
    while ($todo.Count -gt 0) {
        try { $entries = @((New-Object IO.DirectoryInfo $todo.Pop()).GetFileSystemInfos()) } catch { continue }
        foreach ($entry in $entries) {
            if ($entry.Attributes -band [IO.FileAttributes]::ReparsePoint) { continue }
            if ($entry -is [IO.DirectoryInfo]) { $todo.Push($entry.FullName) } else { $bytes += $entry.Length }
        }
    }
    return $bytes
}

function Write-SpaceWarning {
    try {
        $disk = New-Object IO.DriveInfo ($Laufwerk.Substring(0, 1))
        $free = [double]$disk.AvailableFreeSpace
    } catch { "WARNUNG: freier Platz auf $Laufwerk nicht pr${ue}fbar ($($_.Exception.Message))"; return }
    if ($free -ge $SchwelleGB * 1GB) { return }
    "WARNUNG: auf $($disk.Name) sind nur $(Format-Gigabytes $free) frei (Schwelle $SchwelleGB GB)."
    $temp = $TempPfad
    if (-not $temp) {
        $temp = [IO.Path]::GetTempPath()
        # A redirected TEMP (<worktree>\tmp\t, issue #1563) is not the folder that fills the drive C:.
        if ($temp -match '[\\/]tmp[\\/]t[\\/]?$' -and $env:LOCALAPPDATA) { $temp = Join-Path $env:LOCALAPPDATA 'Temp' }
    }
    try { $folders = @((New-Object IO.DirectoryInfo $temp).GetDirectories()) }
    catch { "  Temp-Ordner nicht lesbar: $temp"; return }
    "  Gr$oe$([char]0xDF)te Ordner unter ${temp}:"
    $sizes = foreach ($folder in $folders) {
        if ($folder.Attributes -band [IO.FileAttributes]::ReparsePoint) { continue }
        New-Object PSObject -Property @{ Name = $folder.Name; Bytes = (Get-FolderBytes $folder.FullName) }
    }
    $sizes | Sort-Object Bytes -Descending | Select-Object -First 5 | ForEach-Object { '  {0,12}  {1}' -f (Format-Megabytes $_.Bytes), $_.Name }
}

# --- the root: an existing folder, not a drive or share, not a link ---
# Blanks only would mean the current folder.
$rootPath = $null
if (-not [string]::IsNullOrWhiteSpace($Root)) {
    try {
        $resolved = Resolve-Path -LiteralPath $Root
        if ($resolved.Provider.Name -eq 'FileSystem') { $rootPath = Get-NormalPath $resolved.ProviderPath }
    } catch { $rootPath = $null }
}
$problem = $null
if ($Root -match '^[\\/]{2}' -or "$rootPath".StartsWith('\\')) { $problem = 'ist ein Netzwerkpfad' }
elseif (-not $rootPath -or -not [IO.Directory]::Exists($rootPath + '\')) { $problem = 'ist kein vorhandener Ordner' }
elseif ($rootPath -eq [IO.Path]::GetPathRoot($rootPath + '\').TrimEnd('\')) { $problem = 'ist ein Laufwerks-Stamm' }
elseif ($link = Find-Link $rootPath) {
    if ($link -eq $rootPath) { $problem = "ist eine Verkn${ue}pfung" }
    else { $problem = "liegt hinter einer Verkn${ue}pfung ($link): den echten Pfad angeben" }
}
elseif ((Get-DriveKind $rootPath) -eq 'Network') { $problem = 'liegt auf einem Netzlaufwerk: den echten Pfad angeben' }
elseif ($subst = Get-SubstReason $rootPath) { $problem = $subst }
elseif (Find-CheckPart $rootPath) { $problem = "ist ein Pr${ue}fordner oder liegt in einem ($(Find-CheckPart $rootPath)): den Ordner dar${ue}ber angeben" }
if ($problem) { "Abbruch: -Root '$Root' $problem."; exit 1 }

# GIT_DIR and friends (set inside hooks) would point every git call somewhere else.
$gitVariables = 'GIT_DIR', 'GIT_WORK_TREE', 'GIT_INDEX_FILE', 'GIT_COMMON_DIR'
$saved = @{}
foreach ($name in $gitVariables) {
    $saved[$name] = [Environment]::GetEnvironmentVariable($name)
    [Environment]::SetEnvironmentVariable($name, $null)
}

$freed = [long]0
$failed = 0
$foreign = 0
$states = @{}
try {
    foreach ($folder in @((New-Object IO.DirectoryInfo ($rootPath + '\')).GetDirectories() | Sort-Object Name)) {
        $name = $folder.Name
        $keep = "behalten  $name  "
        if ($folder.Attributes -band [IO.FileAttributes]::ReparsePoint) { $keep + "Verkn${ue}pfung, nicht verfolgt"; continue }
        $pr = Get-PrNumber $name
        if (-not $pr.Number) { $foreign++; continue }
        $marker = "$rootPath\$name.loeschen-abgebrochen"
        if ([IO.File]::Exists($marker)) {
            $keep + "fr${ue}heres L${oe}schen abgebrochen: Rest ansehen, dann $name.loeschen-abgebrochen entfernen"
            continue
        }
        if (-not $states.ContainsKey($pr.Number)) { $states[$pr.Number] = Get-PrState $pr.Number }
        $state = $states[$pr.Number]
        if (-not $state.Done) { $keep + $state.Reason; continue }

        $path = Get-NormalPath $folder.FullName
        if (-not (Test-Inside $path $rootPath) -or $path -eq $rootPath) { $keep + "liegt nicht unter -Root"; continue }
        try {
            $scan = Get-Scan $path
            $checkouts = @()
            $why = $null
            if ($scan.Bare.Count -gt 0) { $why = "$($scan.Bare[0].Substring($rootPath.Length + 1)): Bare-Repository" }
            foreach ($entry in $scan.Git) {
                if ($why) { break }
                $checkout = Test-Checkout $entry $path
                if ($checkout.Reason) {
                    $where = (Get-NormalPath $entry.Dir).Substring($rootPath.Length + 1)
                    $why = "${where}: $($checkout.Reason)"
                    break
                }
                $checkouts += $checkout
            }
        } catch {
            $keep + "nicht pr${ue}fbar ($($_.Exception.Message))"
            continue
        }
        if ($why) { $keep + "$($state.Reason), $why"; continue }
        $files = 'lose Dateien'
        if ($scan.Loose -eq 1) { $files = 'lose Datei' }
        $loose = "$($scan.Loose) $files au$([char]0xDF)erhalb von Arbeitskopien, $(Format-Megabytes $scan.LooseBytes)"
        if ($pr.Short -and $checkouts.Count -eq 0) {
            $keep + "$($state.Reason), Kurzname ohne git: nur gemeldet ($(Format-Megabytes $scan.Bytes))"
            continue
        }
        if ($pr.Short -and $scan.Loose -gt 0) {
            $keep + "$($state.Reason), Kurzname mit losen Dateien: nur gemeldet ($loose)"
            continue
        }

        $note = $state.Reason
        $count = 0
        foreach ($checkout in $checkouts) { $count += $checkout.Ignored }
        if ($count -eq 1) { $note += ', samt 1 ignorierter Datei' }
        elseif ($count -gt 1) { $note += ", samt $count ignorierter Dateien" }
        if ($scan.Loose -gt 0) { $note += ", samt $loose" }

        if ($DryRun) {
            "w${ue}rde l${oe}schen  $name  $note"
            $freed += $scan.Bytes
            continue
        }
        try {
            if ($checkouts.Count -gt 0) { [IO.File]::WriteAllText($marker, "Unvollstaendig geloescht: $path") }
            $message = Remove-CheckFolder $path $scan $checkouts
        }
        catch { $message = $_.Exception.Message }
        if (-not [IO.Directory]::Exists($path)) { try { [IO.File]::Delete($marker) } catch { } }
        $left = [long]0
        if ([IO.Directory]::Exists($path)) {
            try { $left = (Get-Scan $path).Bytes } catch { $left = $scan.Bytes }
        }
        $freed += [Math]::Max([long]0, $scan.Bytes - $left)
        if ($message) { "Fehler    $name  nicht vollst${ae}ndig gel${oe}scht: $message"; $failed++ }
        else { "gel${oe}scht  $name  $note" }
    }

    if ($foreign -gt 0) {
        "behalten  $foreign Ordner ohne Pr${ue}fordner-Namen (tester-, te, rev, rv, wt-rev, review, fotos, c, p, r + PR-Nummer)"
    }

    # Reported only, never deleted. The search can take minutes, so only -DryRun does it.
    if ($DryRun) {
        foreach ($pictures in @(Find-PictureFolders $rootPath | Sort-Object { $_.Path })) {
            $path = $pictures.Path.TrimEnd('\')
            $shown = '.'
            if ($path.Length -gt $rootPath.Length) { $shown = $path.Substring($rootPath.Length + 1) }
            $bytes = [long]0
            foreach ($file in $pictures.Files) { $bytes += $file.Length }
            "Einzelbilder  $shown  $($pictures.Files.Count) Einzelbilder, $(Format-Megabytes $bytes), nur gemeldet"
        }
    }
} finally {
    foreach ($name in $gitVariables) { [Environment]::SetEnvironmentVariable($name, $saved[$name]) }
}

if (-not $DryRun) {
    "Einzelbilder nicht gesucht. Melden: powershell -NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`" -Root `"$rootPath`" -DryRun"
}
if ($DryRun) { "Probelauf, nichts gel${oe}scht. Frei w${ue}rden: $(Format-Megabytes $freed)" }
else { "Frei geworden: $(Format-Megabytes $freed)" }
Write-SpaceWarning
if ($failed -gt 0) { exit 2 }
exit 0
