# Helper functions for tools/wiki-pruefen.ps1 (issue #1173). ASCII only (Windows PowerShell 5.1).

# Returns the text of a JSON file with // comments removed (comments inside strings stay).
function Remove-JsonComments {
    param([string]$Text)
    $sb = New-Object System.Text.StringBuilder
    $inString = $false
    $i = 0
    while ($i -lt $Text.Length) {
        $c = $Text[$i]
        if ($inString) {
            [void]$sb.Append($c)
            if ($c -eq '\' -and ($i + 1) -lt $Text.Length) {
                $i++
                [void]$sb.Append($Text[$i])
            }
            elseif ($c -eq '"') { $inString = $false }
            $i++
            continue
        }
        if ($c -eq '"') {
            $inString = $true
            [void]$sb.Append($c)
            $i++
            continue
        }
        if ($c -eq '/' -and ($i + 1) -lt $Text.Length -and $Text[$i + 1] -eq '/') {
            while ($i -lt $Text.Length -and $Text[$i] -ne "`n") { $i++ }
            continue
        }
        [void]$sb.Append($c)
        $i++
    }
    return $sb.ToString()
}

# Adds the dotted path of every object leaf (and every object) of $Node to $Set.
function Add-KeyPaths {
    param($Node, [string]$Prefix, $Set)
    if ($Node -is [System.Management.Automation.PSCustomObject]) {
        foreach ($p in $Node.PSObject.Properties) {
            $path = if ($Prefix) { $Prefix + '.' + $p.Name } else { $p.Name }
            [void]$Set.Add($path)
            Add-KeyPaths -Node $p.Value -Prefix $path -Set $Set
        }
    }
}

# Returns a HashSet with every key path of a balance file, e.g. "club.knockback".
function Get-BalanceKeys {
    param([string]$BalanceFile)
    $raw = [System.IO.File]::ReadAllText($BalanceFile, (New-Object System.Text.UTF8Encoding($false, $true)))
    $json = ConvertFrom-Json (Remove-JsonComments $raw)
    $set = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
    Add-KeyPaths -Node $json -Prefix '' -Set $set
    return , $set
}

# Returns the problems of one wiki page as strings (empty array if none).
# Convention: a balance key is written as `balance:club.knockback` (inline code); a link is an ordinary relative Markdown link.
function Get-PageProblems {
    param([string]$Page, $Keys)
    $text = [System.IO.File]::ReadAllText($Page, (New-Object System.Text.UTF8Encoding($false, $true)))
    $dir = Split-Path -Parent $Page
    $problems = New-Object System.Collections.ArrayList
    $lineNo = 0
    $inFence = $false
    foreach ($line in ($text -split "`r?`n")) {
        $lineNo++
        if ($line -match '^\s*```') { $inFence = -not $inFence; continue }
        if ($inFence) { continue }
        foreach ($m in [regex]::Matches($line, '`balance:([A-Za-z0-9_.]+)`')) {
            $key = $m.Groups[1].Value
            if (-not $Keys.Contains($key)) {
                [void]$problems.Add(('{0}:{1}: Schluessel nicht in balance.json: {2}' -f $Page, $lineNo, $key))
            }
        }
        foreach ($m in [regex]::Matches($line, '\]\((?:<([^>]+)>|([^)\s]+))\)')) {
            $target = if ($m.Groups[1].Success) { $m.Groups[1].Value } else { $m.Groups[2].Value }
            if ($target -match '^(https?:|mailto:|#)') { continue }
            $file = ($target -split '#')[0]
            if ($file -eq '') { continue }
            $full = Join-Path $dir ($file -replace '/', '\')
            $exists = $false
            try { $exists = Test-Path -LiteralPath $full } catch { $exists = $false }
            if (-not $exists) {
                [void]$problems.Add(('{0}:{1}: Datei nicht gefunden: {2}' -f $Page, $lineNo, $target))
            }
        }
    }
    return , @($problems)
}
