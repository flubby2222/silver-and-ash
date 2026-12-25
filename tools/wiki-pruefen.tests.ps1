# Tests for tools/wiki-pruefen.ps1 and its lib (issue #1173). ASCII only.
#   powershell -File tools/wiki-pruefen.tests.ps1
. (Join-Path $PSScriptRoot 'temp-umlenken.ps1')   # temp files go to tmp\t of this worktree (#1563)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'wiki-pruefen.lib.ps1')
$script:failed = 0
$bt = [string][char]96
function Check([string]$Name, [bool]$Ok) {
    if ($Ok) { Write-Output "ok   $Name" } else { Write-Output "FAIL $Name"; $script:failed++ }
}

$tmp = Join-Path ([System.IO.Path]::GetTempPath()) ('wikitest-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $tmp | Out-Null
$utf8 = New-Object System.Text.UTF8Encoding($false)
try {
    $bal = Join-Path $tmp 'balance.json'
    [System.IO.File]::WriteAllText($bal, "{`n  // comment with `"quote`" and { brace`n  `"club`": { `"knockback`": 1.5, // trailing`n    `"url`": `"http://x//y`" },`n  `"ghoul`": { `"health`": 3 }`n}`n", $utf8)
    $keys = Get-BalanceKeys -BalanceFile $bal
    Check 'comment stripped, nested key found' ($keys.Contains('club.knockback'))
    Check 'object key found' ($keys.Contains('ghoul'))
    Check '// inside a string stays' ($keys.Contains('club.url'))
    Check 'unknown key not found' (-not $keys.Contains('club.nothing'))
    Check 'key match is case sensitive' (-not $keys.Contains('Club.knockback'))

    $wiki = Join-Path $tmp 'wiki'
    New-Item -ItemType Directory -Path $wiki | Out-Null
    [System.IO.File]::WriteAllText((Join-Path $wiki 'ziel.md'), "# Ziel`n", $utf8)

    $good = Join-Path $wiki 'gut.md'
    [System.IO.File]::WriteAllText($good, "Wert $($bt)balance:club.knockback$($bt) siehe [Ziel](ziel.md#a) und [Web](https://example.org/x) und [Anker](#oben).`n", $utf8)
    Check 'good page has no problems' ((Get-PageProblems -Page $good -Keys $keys).Count -eq 0)

    $badKey = Join-Path $wiki 'schluessel.md'
    [System.IO.File]::WriteAllText($badKey, "Wert $($bt)balance:club.fehlt$($bt) hier.`n", $utf8)
    $p = Get-PageProblems -Page $badKey -Keys $keys
    Check 'missing key is reported once' ($p.Count -eq 1)
    Check 'missing key names the key' ($p[0] -like '*club.fehlt*')

    $badLink = Join-Path $wiki 'link.md'
    [System.IO.File]::WriteAllText($badLink, "Siehe [weg](gibt-es-nicht.md).`n", $utf8)
    $p = Get-PageProblems -Page $badLink -Keys $keys
    Check 'missing file is reported once' ($p.Count -eq 1)
    Check 'missing file names the target' ($p[0] -like '*gibt-es-nicht.md*')

    $fence = Join-Path $wiki 'zaun.md'
    [System.IO.File]::WriteAllText($fence, "``````n$($bt)balance:nope.x$($bt)  [a](b.md)`n``````n", $utf8)
    Check 'code fence is ignored' ((Get-PageProblems -Page $fence -Keys $keys).Count -eq 0)

    $angle = Join-Path $wiki 'spitz.md'
    [System.IO.File]::WriteAllText($angle, "Gut [a](<ziel.md>) und schlecht [b](<fehlt hier.md>) und [c](<a:b.md>).`n", $utf8)
    $p = Get-PageProblems -Page $angle -Keys $keys
    Check 'angle-bracket link to existing file is fine' (-not ($p -like '*ziel.md*'))
    Check 'angle-bracket link to missing file is reported' (@($p | Where-Object { $_ -like '*fehlt hier.md*' }).Count -eq 1)
    Check 'illegal path character is reported, not thrown' (@($p | Where-Object { $_ -like '*a:b.md*' }).Count -le 1)
    Remove-Item $angle

    Push-Location $tmp
    $out = & powershell -NoProfile -File (Join-Path $PSScriptRoot 'wiki-pruefen.ps1')
    $code = $LASTEXITCODE
    Pop-Location
    Check 'default paths work from any folder' ($code -eq 0)
    $script = Join-Path $PSScriptRoot 'wiki-pruefen.ps1'
    Remove-Item $badKey, $badLink, $fence
    $out = & powershell -NoProfile -File $script -Wiki $wiki -Balance $bal
    Check 'script exit 0 on good wiki' ($LASTEXITCODE -eq 0)
    [System.IO.File]::WriteAllText($badKey, "Wert $($bt)balance:club.fehlt$($bt) hier.`n", $utf8)
    $out = & powershell -NoProfile -File $script -Wiki $wiki -Balance $bal
    Check 'script exit 1 on missing key' ($LASTEXITCODE -eq 1)
    Check 'script prints FEHLER line' (($out -join "`n") -like '*FEHLER*club.fehlt*')
    Remove-Item $badKey
    [System.IO.File]::WriteAllText($badLink, "Siehe [weg](gibt-es-nicht.md).`n", $utf8)
    $out = & powershell -NoProfile -File $script -Wiki $wiki -Balance $bal
    Check 'script exit 1 on missing file' ($LASTEXITCODE -eq 1)
    $out = & powershell -NoProfile -File $script -Wiki (Join-Path $tmp 'nix') -Balance $bal
    Check 'script exit 2 on missing wiki folder' ($LASTEXITCODE -eq 2)
}
finally {
    Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction SilentlyContinue
}
if ($script:failed -gt 0) { Write-Output "$script:failed check(s) failed."; exit 1 }
Write-Output 'All checks passed.'
exit 0
