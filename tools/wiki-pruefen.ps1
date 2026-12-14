# Checks the game wiki (issue #1173): every `balance:<key>` names a key that exists in balance.json,
# and every relative link points to an existing file. Prints one FEHLER line per problem.
# Exit code: 0 = fine, 1 = problems found, 2 = input missing.
#   powershell -File tools/wiki-pruefen.ps1
#   powershell -File tools/wiki-pruefen.ps1 -Wiki docs/wiki -Balance assets/balance.json
param(
    [string]$Wiki,
    [string]$Balance
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
. (Join-Path $PSScriptRoot 'wiki-pruefen.lib.ps1')
# Without arguments the paths are those of the repository the script lives in, whatever the current folder is.
if (-not $Wiki) { $Wiki = Join-Path $root 'docs/wiki' }
if (-not $Balance) { $Balance = Join-Path $root 'assets/balance.json' }

if (-not (Test-Path -LiteralPath $Wiki -PathType Container)) { Write-Output "Wiki-Ordner fehlt: $Wiki"; exit 2 }
if (-not (Test-Path -LiteralPath $Balance -PathType Leaf)) { Write-Output "Balance-Datei fehlt: $Balance"; exit 2 }

$keys = Get-BalanceKeys -BalanceFile (Resolve-Path -LiteralPath $Balance).Path
$pages = @(Get-ChildItem -LiteralPath $Wiki -Filter '*.md' -File -Recurse)
$failed = 0
foreach ($page in $pages) {
    foreach ($problem in (Get-PageProblems -Page $page.FullName -Keys $keys)) {
        Write-Output ('FEHLER ' + $problem)
        $failed++
    }
}
if ($failed -gt 0) { Write-Output "$failed Problem(e) in $($pages.Count) Seite(n)."; exit 1 }
Write-Output "Wiki in Ordnung: $($pages.Count) Seite(n), $($keys.Count) Schluessel in balance.json."
exit 0
