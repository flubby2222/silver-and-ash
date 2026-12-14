# Backup of the repository and the Obsidian vault to another drive (issue #1155).
# Each run creates a new folder <Ziel>\<date> (or <date>-<time> if that exists) with
#   silver-and-ash.bundle   git bundle of all refs (branches, tags, remote refs): a single file a clone can be made from
#   Obsidian-Gamedev\       copy of the vault (robocopy), log in robocopy-vault.log
# Nothing is uploaded, nothing is deleted or overwritten. Not included: uncommitted and untracked files of the repository.
# Called by tools/qc-runde.ps1 as its own step. Restore: see docs/qualitaet/README.md.
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/datensicherung.ps1
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/datensicherung.ps1 -Ziel E:\Sicherung -Vault D:\Obsidian\Gamedev -Datum 2026-12-14
#
# -Ziel   target folder (default G:\Backup-SilverAndAsh, chosen by the human on 2026-12-14); its drive must exist
# -Repo   repository to bundle (default: the repository of this script)
# -Vault  vault folder to copy (default D:\Obsidian\Gamedev)
# -OhneVault  bundle only, no vault copy
# -Datum  name of the folder (default: today)
# Exit code 0 = backup written and verified, 1 = a step failed, 2 = bad parameters (target drive or source missing).
# Keep this file ASCII-only.
param(
    [string]$Ziel = 'G:\Backup-SilverAndAsh',
    [string]$Repo = '',
    [string]$Vault = 'D:\Obsidian\Gamedev',
    [string]$Datum = (Get-Date -Format 'yyyy-MM-dd'),
    [switch]$OhneVault
)
$ErrorActionPreference = 'Stop'
if ($Repo -eq '') { $Repo = Split-Path -Parent $PSScriptRoot }

if ($Datum -notmatch '^\d{4}-\d{2}-\d{2}$') { "Parameter -Datum muss JJJJ-MM-TT sein, war: $Datum"; exit 2 }
$laufwerk = [IO.Path]::GetPathRoot($Ziel)
if (-not $laufwerk -or -not (Test-Path -LiteralPath $laufwerk)) { "Ziel-Laufwerk fehlt: $Ziel"; exit 2 }
$ErrorActionPreference = 'Continue'
& git -C $Repo rev-parse --git-dir 2>&1 | Out-Null
$istRepo = ($LASTEXITCODE -eq 0)
$ErrorActionPreference = 'Stop'
if (-not $istRepo) { "Kein Git-Repository: $Repo"; exit 2 }
if (-not $OhneVault -and -not (Test-Path -LiteralPath $Vault)) { "Vault-Ordner fehlt: $Vault"; exit 2 }

try {
    $ordner = Join-Path $Ziel $Datum
    if (Test-Path -LiteralPath $ordner) { $ordner = Join-Path $Ziel ($Datum + '-' + (Get-Date -Format 'HHmmss')) }
    # No -Force: if even the fallback folder exists, the run fails instead of writing into an older backup.
    New-Item -ItemType Directory -Path $ordner | Out-Null

    $bundle = Join-Path $ordner 'silver-and-ash.bundle'
    $old = $ErrorActionPreference; $ErrorActionPreference = 'Continue'
    & git -C $Repo bundle create $bundle --all 2>&1 | Out-Null
    $code = $LASTEXITCODE
    if ($code -eq 0) { & git -C $Repo bundle verify $bundle 2>&1 | Out-Null; $code = $LASTEXITCODE }
    $refs = @(& git -C $Repo bundle list-heads $bundle 2>$null).Count
    $ErrorActionPreference = $old
    if ($code -ne 0 -or $refs -eq 0) { "Sicherung GESCHEITERT: git bundle (Exitcode $code, $refs Refs) in $ordner"; exit 1 }
    $mb = [math]::Round((Get-Item -LiteralPath $bundle).Length / 1MB, 1)

    $vaultText = 'ohne Vault'
    if (-not $OhneVault) {
        $vaultZiel = Join-Path $ordner 'Obsidian-Gamedev'
        & robocopy.exe $Vault $vaultZiel /E /R:1 /W:1 /NFL /NDL /NP "/LOG:$(Join-Path $ordner 'robocopy-vault.log')" | Out-Null
        # robocopy: 0 to 7 = copied (with or without extras), 8 and above = at least one file failed
        if ($LASTEXITCODE -ge 8) { "Sicherung GESCHEITERT: robocopy des Vaults (Exitcode $LASTEXITCODE), Log in $ordner"; exit 1 }
        $quelle = @(Get-ChildItem -LiteralPath $Vault -Recurse -File -Force).Count
        $kopie = @(Get-ChildItem -LiteralPath $vaultZiel -Recurse -File -Force).Count
        if ($kopie -ne $quelle) { "Sicherung GESCHEITERT: Vault hat $quelle Dateien, die Kopie $kopie ($ordner)"; exit 1 }
        $vaultText = "Vault $kopie Dateien"
    }

    $staende = @(Get-ChildItem -LiteralPath $Ziel -Directory).Count
    $frei = [math]::Round((New-Object IO.DriveInfo $laufwerk).AvailableFreeSpace / 1GB, 0)
    "Sicherung ok: $ordner, Bundle $mb MB mit $refs Refs, $vaultText, $staende Staende im Ziel, $frei GB frei"
    exit 0
} catch {
    "Sicherung GESCHEITERT: $($_.Exception.Message)"
    exit 1
}
