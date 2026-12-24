# Careful deleting, shared by tools/stryker.ps1, tools/pruefordner-aufraeumen.ps1 and tools/leere-temp-ordner.ps1
# (issue #1442). Keep this file ASCII-only.
# Tests: tools/pruefordner-aufraeumen.tests.ps1, tools/stryker.tests.ps1

# Full path with backslashes and without one at the end.
function Get-NormalPath([string]$path) { [IO.Path]::GetFullPath($path.Replace('/', '\')).TrimEnd('\') }

# $path is $folder or lies below it.
function Test-Inside([string]$path, [string]$folder) {
    ($path -eq $folder) -or $path.StartsWith($folder + '\', [StringComparison]::OrdinalIgnoreCase)
}

# The kind of the drive a full path with a letter lies on, as [IO.DriveType] names it ('Fixed', 'Network', ...).
function Get-DriveKind([string]$path) { "$((New-Object IO.DriveInfo $path.Substring(0, 1)).DriveType)" }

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

# Removes a folder that this run created itself. $path must lie strictly below $parent; anything else, an empty or a
# relative value among them, throws before a single file is touched, and so does a link between $parent and $path (it
# leads elsewhere). A link as $path itself is removed as a link. A process that still has a
# file open gets $Tries seconds. Returns $null on success (also if there is nothing), else what went wrong.
function Remove-OwnFolder([string]$path, [string]$parent, [int]$Tries = 10) {
    if ([string]::IsNullOrWhiteSpace($path) -or [string]::IsNullOrWhiteSpace($parent)) { throw 'Remove-OwnFolder: leerer Pfad, nichts geloescht.' }
    # A relative path would count from the folder of the process, which is not the one the shell shows.
    foreach ($value in $path, $parent) {
        if ($value -notmatch '^([A-Za-z]:[\\/]|[\\/]{2})') { throw "Remove-OwnFolder: '$value' ist kein voller Pfad, nichts geloescht." }
    }
    $full = Get-NormalPath $path
    $root = Get-NormalPath $parent
    if ($full -eq $root -or -not (Test-Inside $full $root)) { throw "Remove-OwnFolder: '$full' liegt nicht unter '$root', nichts geloescht." }
    for ($dir = [IO.Path]::GetDirectoryName($full); $dir -and $dir.TrimEnd('\') -ne $root; $dir = [IO.Path]::GetDirectoryName($dir)) {
        $between = New-Object IO.DirectoryInfo $dir
        if ($between.Exists -and ($between.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw "Remove-OwnFolder: '$dir' ist eine Verknuepfung, nichts geloescht."
        }
    }
    $message = $null
    for ($i = 1; $i -le $Tries; $i++) {
        if (-not [IO.Directory]::Exists($full)) { return $null }
        try {
            $info = New-Object IO.DirectoryInfo $full
            if ($info.Attributes -band [IO.FileAttributes]::ReparsePoint) { Remove-Link $info } else { Remove-Tree $full }
            return $null
        } catch {
            $message = $_.Exception.Message
            if ($i -lt $Tries) { Start-Sleep -Seconds 1 }
        }
    }
    return $message
}
