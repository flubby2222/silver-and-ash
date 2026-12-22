# Removes the check folders of tester and reviewer sessions once their pull request is merged or closed (issue #1375).
#
#   powershell -NoProfile -File tools\pruefordner-aufraeumen.ps1 -Root <folder> [-DryRun] [-Repo owner/name]
#
# Only direct subfolders of -Root are looked at, and only those named like a tester or reviewer folder: tester-, te,
# rev, rv, wt-rev or review directly before the pull request number (3 to 5 digits), then at most one short suffix
# (tester-1365b, rev1374r2, rev1359-neu). Every other name stays, agent copies (agent-<hex>) among them.
# Doubt means keep: failing gh or git, uncommitted changes, commits that no remote has, a bare repository, a locked or
# unregistered working copy. There is no --force. Links are removed, never followed.
# IGNORED FILES ARE DELETED with the folder (build output, logs, StrykerOutput/); the output says how many.
# If a folder with a working copy cannot be removed completely, <name>.loeschen-abgebrochen stays in -Root and later
# runs keep that folder: git may already have dropped its '.git', so the rest could not be checked again.
# Exit 0 = done, 1 = bad -Root, 2 = at least one folder could not be removed completely.
# Test: tools\pruefordner-aufraeumen.tests.ps1
# Keep this file ASCII-only (Windows PowerShell 5.1); umlauts come from [char] codes.
param(
    [Parameter(Mandatory = $true)][string]$Root,
    [switch]$DryRun,
    [string]$Repo = 'flubby2222/silver-and-ash'
)
$ErrorActionPreference = 'Stop'
$ae = [string][char]0xE4; $oe = [string][char]0xF6; $ue = [string][char]0xFC

function Get-NormalPath([string]$path) { [IO.Path]::GetFullPath($path.Replace('/', '\')).TrimEnd('\') }

function Test-Inside([string]$path, [string]$folder) {
    ($path -eq $folder) -or $path.StartsWith($folder + '\', [StringComparison]::OrdinalIgnoreCase)
}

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

# Returns @{ Number; Reason }: Number is $null unless the name is that of a tester or reviewer folder. A looser rule
# would read agent copies like agent-a322bc43bf40f76e8 as pull request 322.
function Get-PrNumber([string]$name) {
    if ($name -match '^(?:tester|te|wt-rev|review|rev|rv)-?([1-9][0-9]{2,4})(?:[a-z][0-9]?|[-_][a-z]{1,8}[0-9]?)?$') {
        return @{ Number = $Matches[1]; Reason = $null }
    }
    return @{ Number = $null; Reason = "kein Pr${ue}fordner-Name (tester-, te, rev, rv, wt-rev, review + PR-Nummer)" }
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

# Walks a folder without following links: size, links, every '.git' entry and every bare repository.
function Get-Scan([string]$path) {
    $scan = @{ Bytes = [long]0; Links = New-Object System.Collections.ArrayList; Git = New-Object System.Collections.ArrayList; Bare = New-Object System.Collections.ArrayList }
    $todo = New-Object System.Collections.Stack
    $todo.Push($path)
    while ($todo.Count -gt 0) {
        $dir = $todo.Pop()
        $entries = @((New-Object IO.DirectoryInfo $dir).GetFileSystemInfos())
        # A git folder not called '.git' (git clone --bare): HEAD, objects/ and refs/. Folders below '.git' do not count.
        $isFolder = @{}
        foreach ($entry in $entries) { $isFolder[$entry.Name] = $entry -is [IO.DirectoryInfo] }
        if ($isFolder.ContainsKey('HEAD') -and -not $isFolder['HEAD'] -and $isFolder['objects'] -and $isFolder['refs'] -and
            $dir.Substring($path.Length) -notmatch '\\\.git(\\|$)') { [void]$scan.Bare.Add($dir) }
        foreach ($entry in $entries) {
            $isLink = [bool]($entry.Attributes -band [IO.FileAttributes]::ReparsePoint)
            $isDir = $entry -is [IO.DirectoryInfo]
            if ($entry.Name -eq '.git') { [void]$scan.Git.Add(@{ Dir = $dir; IsDir = $isDir; IsLink = $isLink }) }
            if ($isLink) { [void]$scan.Links.Add($entry) }
            elseif ($isDir) { $todo.Push($entry.FullName) }
            else { $scan.Bytes += $entry.Length }
        }
    }
    return $scan
}

# Checks one working copy inside the folder $folder. Returns @{ Reason } to keep, else
# @{ Dir; Common; Linked; Ignored }, Ignored being the number of ignored files that go with it.
function Test-Checkout($entry, [string]$folder) {
    $dir = Get-NormalPath $entry.Dir
    if ($entry.IsLink) { return @{ Reason = '.git ist eine Verkn' + $ue + 'pfung' } }
    $git = @('-C', $dir, '-c', 'core.longpaths=true')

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

# Removes the link itself, never what it points to.
function Remove-Link($entry) {
    if ($entry -is [IO.DirectoryInfo]) { [IO.Directory]::Delete($entry.FullName, $false) }
    else { [IO.File]::Delete($entry.FullName) }
}

# Own recursion: Remove-Item -Recurse in Windows PowerShell 5.1 can follow junctions.
function Remove-Tree([string]$path) {
    $folder = New-Object IO.DirectoryInfo $path
    foreach ($entry in $folder.GetFileSystemInfos()) {
        if ($entry.Attributes -band [IO.FileAttributes]::ReparsePoint) { Remove-Link $entry }
        elseif ($entry -is [IO.DirectoryInfo]) { Remove-Tree $entry.FullName }
        else { $entry.Attributes = [IO.FileAttributes]::Normal; $entry.Delete() }
    }
    $folder.Attributes = [IO.FileAttributes]::Directory
    $folder.Delete()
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

# --- the root: an existing folder, not a drive or share, not a link ---
$rootPath = $null
try {
    $resolved = Resolve-Path -LiteralPath $Root
    if ($resolved.Provider.Name -eq 'FileSystem') { $rootPath = Get-NormalPath $resolved.ProviderPath }
} catch { $rootPath = $null }
$problem = $null
if (-not $rootPath -or -not [IO.Directory]::Exists($rootPath + '\')) { $problem = 'ist kein vorhandener Ordner' }
elseif ($rootPath.StartsWith('\\')) { $problem = 'ist ein Netzwerkpfad' }
elseif ($rootPath -eq [IO.Path]::GetPathRoot($rootPath + '\').TrimEnd('\')) { $problem = 'ist ein Laufwerks-Stamm' }
elseif ((New-Object IO.DirectoryInfo $rootPath).Attributes -band [IO.FileAttributes]::ReparsePoint) { $problem = "ist eine Verkn${ue}pfung" }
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
$states = @{}
try {
    foreach ($folder in @((New-Object IO.DirectoryInfo ($rootPath + '\')).GetDirectories() | Sort-Object Name)) {
        $name = $folder.Name
        $keep = "behalten  $name  "
        if ($folder.Attributes -band [IO.FileAttributes]::ReparsePoint) { $keep + "Verkn${ue}pfung, nicht verfolgt"; continue }
        $pr = Get-PrNumber $name
        if (-not $pr.Number) { $keep + $pr.Reason; continue }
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

        $note = $state.Reason
        $count = 0
        foreach ($checkout in $checkouts) { $count += $checkout.Ignored }
        if ($count -eq 1) { $note += ', samt 1 ignorierter Datei' }
        elseif ($count -gt 1) { $note += ", samt $count ignorierter Dateien" }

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
} finally {
    foreach ($name in $gitVariables) { [Environment]::SetEnvironmentVariable($name, $saved[$name]) }
}

if ($DryRun) { "Probelauf, nichts gel${oe}scht. Frei w${ue}rden: $(Format-Megabytes $freed)" }
else { "Frei geworden: $(Format-Megabytes $freed)" }
if ($failed -gt 0) { exit 2 }
exit 0
