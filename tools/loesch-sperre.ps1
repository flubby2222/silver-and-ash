# The gate in front of removing working copies (issue #1703). tools/arbeitskopien.py calls it; nobody else needs to.
# It uses up the release of the human for the list <nr> (tools/loesch-sperre.lib.ps1) and says so.
# Exit 0 and the line 'Loesch-Sperre: <nr> ist frei.' = remove; anything else = remove nothing. Keep this file ASCII-only.
param([Parameter(Mandatory = $true)][string]$Nummer, [Parameter(Mandatory = $true)][string]$Repository)

$ErrorActionPreference = 'Stop'
try {
    . (Join-Path $PSScriptRoot 'loesch-sperre.lib.ps1')
    $answer = Use-Release -Number $Nummer -Repository $Repository
    if ($answer -cne 'frei') { "Loesch-Sperre: zu. $answer"; exit 1 }
    "Loesch-Sperre: $Nummer ist frei."
    exit 0
} catch {
    "Loesch-Sperre: zu. Fehler beim Pruefen: $($_.Exception.Message -replace '\s+', ' ')"
    exit 2
}
