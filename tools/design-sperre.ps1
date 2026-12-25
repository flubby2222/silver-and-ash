# Design gate: no pull request with design reaches main before the human has approved exactly this state (#1658).
# Order of the human, 2026-12-25: "Alles was design betrifft, landet zunaechst bei mir."
#
# Design is everything under assets/ (except HERKUNFT.md, models/models.sha256 and balance.json) and the code that draws
# or sounds (lists in design-sperre.lib.ps1). If only such code changes, a successful commit status 'review' whose
# description starts with 'unsichtbar:' is enough: the independent review says the change can be neither seen nor heard.
# Otherwise the human sends 'Abnahme <nr>' in the chat; .claude/hooks/design-abnahme.ps1 records it with the commit.
# If the design changes afterwards, even if a line only moves, the approval no longer holds; merging main in does not
# matter (Test-SameDesign). If it cannot check, the gate stays shut.
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\design-sperre.ps1 -Number 1653
#   -StatusSetzen: if free, set the commit status 'design' on the head (pull requests the human merges need it too).
# A merged pull request is judged as it was before its merge (looking back).
# Exit 0 = free, 1 = shut, 2 = could not check.
# Used by .claude/hooks/guard-shell.ps1. Test: tools/design-sperre.tests.ps1. Keep this file ASCII-only.
param(
    [Parameter(Mandatory)] [int]$Number,
    [string]$Repo = 'flubby2222/silver-and-ash',
    [switch]$StatusSetzen
)
. (Join-Path $PSScriptRoot 'temp-umlenken.ps1')   # temp files go to tmp\t of this worktree (#1563)
. (Join-Path $PSScriptRoot 'design-sperre.lib.ps1')
$ErrorActionPreference = 'Continue'

function Stop-Unchecked([string]$reason) {
    "Design-Sperre: Die Pruefung von PR #$Number ist gescheitert ($reason). Ohne Antwort kein Merge."
    exit 2
}
function Stop-Free([string]$reason) {
    "Design-Sperre: PR #$Number ist frei. $reason"
    if ($StatusSetzen) {
        if ($pr.State -ne 'OPEN') { Stop-Unchecked "der PR ist nicht offen ($($pr.State)), Status nicht gesetzt" }
        gh api "repos/$Repo/statuses/$($pr.Head)" -f state=success -f context=design -f "description=Design-Sperre: $reason" | Out-Null
        if ($LASTEXITCODE -ne 0) { Stop-Unchecked "Status 'design' liess sich nicht setzen" }
        "Status 'design' gesetzt auf $($pr.Head.Substring(0, 7))."
    }
    exit 0
}

# The console code page is shared with whoever called this script: switch back on every way out.
$previousEncoding = [Console]::OutputEncoding
try {
    try { [Console]::OutputEncoding = New-Object System.Text.UTF8Encoding $false } catch { }

    $root = Get-RepositoryRoot $PSScriptRoot
    if (-not $root) { Stop-Unchecked 'Repository nicht gefunden' }
    $pr = Get-PullRequestDesign -Number $Number -Repo $Repo -Repository $root
    if ($pr.Error) { Stop-Unchecked $pr.Error }
    if ($pr.Files.Count -eq 0) { Stop-Free 'Kein Design geaendert.' }

    $problem = Get-ApprovalProblem -File (Get-ApprovalFile $root) -Pr $pr -Repository $root
    if (-not $problem) { Stop-Free 'Vom Menschen abgenommen.' }

    $assets = @($pr.Files | Where-Object { $_.Kind -eq 'asset' })
    if ($assets.Count -eq 0) {
        $json = (gh api "repos/$Repo/commits/$($pr.Head)/status") -join "`n"
        if ($LASTEXITCODE -ne 0) { Stop-Unchecked 'Commit-Status nicht lesbar' }
        try { $statuses = ($json | ConvertFrom-Json).statuses } catch { Stop-Unchecked 'Commit-Status nicht lesbar' }
        $review = $statuses | Where-Object { $_.context -ceq 'review' } | Select-Object -First 1
        if ($review -and $review.state -eq 'success' -and ([string]$review.description) -cmatch '^unsichtbar:') {
            Stop-Free 'Nur Darstellungs-Code, laut Review unsichtbar.'
        }
    }

    "Design-Sperre: PR #$Number ist zu. $problem"
    "Design in diesem PR (Stand $($pr.Head.Substring(0, 7)), $($pr.Files.Count) Dateien):"
    $pr.Files | Select-Object -First 20 | ForEach-Object { "  $($_.Path)" }
    if ($pr.Files.Count -gt 20) { "  ... und $($pr.Files.Count - 20) weitere" }
    if ($pr.State -eq 'MERGED') { 'Rueckblick: Dieser PR ist schon gemergt.'; exit 1 }
    "Naechster Schritt: dem Menschen Bild, Film oder Ton des fertigen Standes im Chat zeigen und 'Abnahme $Number' als Antwort-Knopf anbieten."
    if ($assets.Count -eq 0) {
        "Nur Darstellungs-Code: Es genuegt auch, dass der Reviewer die Aenderung als weder sichtbar noch hoerbar bestaetigt (Status 'review', Beschreibung beginnt mit 'unsichtbar:')."
    }
    exit 1
} catch {
    # Without this an unexpected error would end the script with exit code 0, which means free (#1673).
    Stop-Unchecked "unerwarteter Fehler: $($_.Exception.Message)"
} finally {
    try { [Console]::OutputEncoding = $previousEncoding } catch { }
}
