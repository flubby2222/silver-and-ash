# Release gate: no release while problems from a playtest are still open.
# Order of the human, 2026-12-24: every problem from a playtest must be solved before the next release.
#
# Asks GitHub for open issues with the label 'spieltest'. An issue that also carries 'release-ausnahme' does not
# block; only the human sets that label. If the question cannot be answered (no network, label missing), the gate
# stays shut.
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\release-sperre.ps1
#   -NurMelden: list the open problems, but exit 0 (dry run of the release workflow).
# Exit 0 = release allowed, 1 = open problems, 2 = could not check.
# Used by .github/workflows/release.yml and .claude/hooks/guard-shell.ps1. Test: tools/release-sperre.tests.ps1.
# Keep this file ASCII-only (Windows PowerShell 5.1).
param(
    [string]$Repo = 'flubby2222/silver-and-ash',
    [switch]$NurMelden
)
$ErrorActionPreference = 'Continue'

function Stop-Unchecked([string]$reason) {
    "Release-Sperre: Die Abfrage ist gescheitert ($reason). Ohne Antwort gibt es kein Release."
    exit 2
}

# The console code page is shared with whoever called this script: switch to UTF-8 to read gh, and switch back on every
# way out ('exit' runs 'finally' too).
$previousEncoding = [Console]::OutputEncoding
try {
    try { [Console]::OutputEncoding = New-Object System.Text.UTF8Encoding $false } catch { }

    if (-not (Get-Command gh -ErrorAction SilentlyContinue)) { Stop-Unchecked 'gh fehlt' }

    # Without this check a renamed or deleted label would look like "no open problems".
    foreach ($label in 'spieltest') {
        $null = gh api "repos/$Repo/labels/$label"
        if ($LASTEXITCODE -ne 0) { Stop-Unchecked "Label '$label' nicht lesbar" }
    }

    # The REST list, not 'gh issue list --label': that one asks the search index, which lags behind a freshly set label.
    # Fields instead of a query string, so that no '&' has to get through a command line. --slurp wraps the pages into
    # one outer array. The list also contains pull requests; they are not problems from a playtest.
    $json = (gh api "repos/$Repo/issues" -X GET -f labels=spieltest -f state=open -f per_page=100 --paginate --slurp) -join "`n"
    if ($LASTEXITCODE -ne 0) { Stop-Unchecked 'gh api issues' }
    if ($json -notmatch '^\s*\[') { Stop-Unchecked 'unerwartete Antwort' }
    try { $pages = $json | ConvertFrom-Json } catch { Stop-Unchecked 'Antwort nicht lesbar' }
    $issues = @(foreach ($page in $pages) { foreach ($item in $page) { if (-not $item.pull_request) { $item } } })

    $blocking = @()
    $excepted = @()
    foreach ($issue in $issues) {
        $names = @($issue.labels | ForEach-Object { $_.name })
        if ($names -contains 'release-ausnahme') { $excepted += $issue } else { $blocking += $issue }
    }

    if ($excepted.Count -gt 0) {
        "Ausnahmen des Menschen (Label release-ausnahme): $($excepted.Count)"
        foreach ($issue in $excepted) { "  #$($issue.number) $($issue.title)" }
    }
    if ($blocking.Count -eq 0) {
        'Release-Sperre: frei. Alle Probleme aus dem letzten Spieltest sind erledigt.'
        exit 0
    }
    "Release-Sperre: $($blocking.Count) Probleme aus einem Spieltest sind noch offen."
    foreach ($issue in ($blocking | Sort-Object number)) { "  #$($issue.number) $($issue.title)" }
    if ($NurMelden) { 'Nur gemeldet (Probelauf). Ein echtes Release wuerde hier abbrechen.'; exit 0 }
    'Kein Release, bis sie geloest sind. Ausnahme nur durch den Menschen: Label release-ausnahme am Issue.'
    exit 1
} catch {
    # Without this an unexpected error would end the script with exit code 0, which means allowed (#1691).
    Stop-Unchecked "unerwarteter Fehler: $($_.Exception.Message)"
} finally {
    try { [Console]::OutputEncoding = $previousEncoding } catch { }
}
