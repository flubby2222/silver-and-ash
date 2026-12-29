# Checks that the Windows package holds exactly the files of assets/ that git tracks (issue #441).
# Why: v0.11.0 shipped without music - the single-file bundler packed two files into the .exe (#422).
# Run it on the output folder of "dotnet publish" (release.yml does so before it builds the .zip):
#   powershell -File tools/paket-assets-pruefen.ps1 -Paket publish
# Exit code: 0 = complete, 1 = files missing or extra (names are printed), 2 = input missing.
# ASCII only: Windows PowerShell 5.1 reads a script without byte order mark as ANSI.
param(
    # Folder "dotnet publish" wrote to (the folder that holds the .exe and assets/).
    [Parameter(Mandatory = $true)][string]$Paket,
    # Repository whose tracked assets are expected. Default: the repository this script lives in.
    [string]$Repo,
    # Files that are meant to stay out of the package: exact path as git prints it = reason.
    # No patterns. Empty on purpose: the project file takes assets/**/* as a whole, also
    # HERKUNFT.md and the *.sha256 lists.
    [hashtable]$Ausnahmen = @{}
)
$ErrorActionPreference = 'Stop'
if (-not $Repo) { $Repo = Split-Path -Parent $PSScriptRoot }

if (-not (Test-Path -LiteralPath $Paket -PathType Container)) { Write-Output "Paket-Ordner fehlt: $Paket"; exit 2 }
if (-not (Test-Path -LiteralPath $Repo -PathType Container)) { Write-Output "Repository-Ordner fehlt: $Repo"; exit 2 }
$paketPfad = (Resolve-Path -LiteralPath $Paket).ProviderPath.TrimEnd('\', '/')

# git writes UTF-8; without this, names with umlauts arrive garbled and would count as missing.
$alteKodierung = [Console]::OutputEncoding
try {
    [Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)
    $verfolgt = @(& git -C $Repo -c core.quotepath=off ls-files -- assets)
    $gitCode = $LASTEXITCODE
}
finally {
    [Console]::OutputEncoding = $alteKodierung
}
if ($gitCode -ne 0) { Write-Output "git ls-files ist in '$Repo' gescheitert (Exit $gitCode)."; exit 2 }
# An empty list would make every package pass.
if ($verfolgt.Count -eq 0) { Write-Output "git kennt unter assets/ keine Datei in '$Repo'."; exit 2 }

# Windows file names ignore case, and so does the game when it loads a file.
$imPaket = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::OrdinalIgnoreCase)
$assetOrdner = Join-Path $paketPfad 'assets'
if (Test-Path -LiteralPath $assetOrdner -PathType Container) {
    foreach ($datei in (Get-ChildItem -LiteralPath $assetOrdner -Recurse -File -Force)) {
        [void]$imPaket.Add($datei.FullName.Substring($paketPfad.Length + 1).Replace('\', '/'))
    }
}

$erwartet = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::OrdinalIgnoreCase)
foreach ($name in $verfolgt) {
    if (-not $Ausnahmen.ContainsKey($name)) { [void]$erwartet.Add($name) }
}

$fehlend = @($erwartet | Where-Object { -not $imPaket.Contains($_) } | Sort-Object)
$zuviel = @($imPaket | Where-Object { -not $erwartet.Contains($_) } | Sort-Object)

foreach ($name in $fehlend) { Write-Output "FEHLT  $name" }
foreach ($name in $zuviel) { Write-Output "ZUVIEL $name" }
if ($fehlend.Count -gt 0 -or $zuviel.Count -gt 0) {
    Write-Output "Paket weicht ab: $($fehlend.Count) Datei(en) fehlen, $($zuviel.Count) zu viel ($($erwartet.Count) erwartet)."
    exit 1
}
Write-Output "Paket vollstaendig: $($imPaket.Count) von $($erwartet.Count) Dateien unter assets/."
exit 0
