# Tests for qc-runde.lib.ps1 with fake steps; no network, no git, no dotnet, no python.
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/qc-runde.tests.ps1
#
# Exit code 0 = all passed, 1 = at least one failed. Keep this file ASCII-only.

. (Join-Path $PSScriptRoot 'temp-umlenken.ps1')   # temp files go to tmp\t of this worktree (#1563)
. (Join-Path $PSScriptRoot 'qc-runde.lib.ps1')

$script:failed = 0
function Check([string]$name, [bool]$condition) {
    if ($condition) { "ok    $name" } else { "FAIL  $name"; $script:failed++ }
}
$ae = [string][char]0xE4
$ue = [string][char]0xFC
$dash = [string][char]0x2013

# --- Good case: all steps pass, protocol is complete.
$gut = @(
    (Invoke-QcSchritt -Id 'crap' -Name 'CRAP-Bericht' -Aktion { 'fake crap output' } -Auswerten {
        @{ Zusammenfassung = 'Zeilen 98,6 %'; Vergleich = 'Methoden 1 ~> 2'; Datei = 'crap-2026-12-14.md'
           Kennzahlen = @{ Zeilen = '98,6 %'; Zweige = '94,8 %'; Methoden = '2387'; Ueber30 = '14' } } }),
    (Invoke-QcSchritt -Id 'modelle' -Name 'Modelle' -Aktion { '99 Modelle, 75 mit Abweichung -> x' } -Auswerten {
        @{ Zusammenfassung = '75 Abweichungen'; Kennzahlen = @{ Abweichung = '75' } } }),
    (Invoke-QcSchritt -Id 'ueb' -Name 'Ueberschneidung' -OkCodes @(0, 1) -Aktion { 'x'; $global:LASTEXITCODE = 1 } -Auswerten {
        @{ Zusammenfassung = 'Befund Ueberschneidung' } })
)
Check 'good case: all steps ok' (@($gut | Where-Object { $_.Status -ne 'ok' }).Count -eq 0)
Check 'good case: exit code 1 inside OkCodes is ok' ($gut[2].Status -eq 'ok' -and $gut[2].ExitCode -eq 1)
Check 'good case: output captured' ($gut[0].Ausgabe -eq 'fake crap output')
$p = New-QcProtokoll '2026-12-14' $gut 'qc-2026-11-30.md' 'cmd'
Check 'good case: header with date' ($p.StartsWith("# QC-Runde (leicht) $dash 2026-12-14"))
Check 'good case: no step failed' ($p.Contains('Alle 3 Schritte sind gelaufen') -and -not $p.Contains('GESCHEITERT'))
Check 'good case: section Verbesserung der letzten Runde at the top' ($p.IndexOf('## Was aus der Verbesserung der letzten Runde wurde') -lt $p.IndexOf('## Ergebnis') -and $p.Contains('[qc-2026-11-30.md]'))
Check 'good case: section Verbesserung bis zur naechsten Runde at the bottom' ($p.TrimEnd().Contains("## Verbesserung bis zur n${ae}chsten Runde") -and $p.IndexOf('## Verbesserung bis zur n') -gt $p.IndexOf('## Modelle'))
Check 'good case: both placeholders' ($p.Split(@('PLATZHALTER'), [StringSplitOptions]::None).Count -eq 3)
Check 'good case: comparison and report link' ($p.Contains('Methoden 1 ~> 2') -and $p.Contains('[crap-2026-12-14.md](crap-2026-12-14.md)'))
Check 'good case: tool text is not token-expanded' (-not $p.Contains("Methoden 1 $([char]0x2192) 2"))
Check 'good case: verlauf row' ($p.Contains("| 2026-12-14 | leicht | 98,6 % | 94,8 % | 2387 | 14 | $dash | 75 | (Leitung tr${ae}gt ein) |"))
Check 'good case: no Stryker step in the protocol' (-not $p.Contains('Stryker.NET') -and -not ($gut | Where-Object { $_.Id -eq 'stryker' }))

# --- Error branch: one step fails by exception, one by exit code, one by a broken evaluation; the rest still runs.
$schlecht = @(
    (Invoke-QcSchritt -Id 'a' -Name 'Wirft' -Aktion { throw 'boom' }),
    (Invoke-QcSchritt -Id 'crap' -Name 'CRAP-Bericht' -Aktion { 'out'; $global:LASTEXITCODE = 3 } -Auswerten { @{ Zusammenfassung = 'never' } }),
    (Invoke-QcSchritt -Id 'c' -Name 'Auswertung kaputt' -Aktion { 'out' } -Auswerten { throw 'cannot read' }),
    (Invoke-QcSchritt -Id 'modelle' -Name 'Laeuft weiter' -Aktion { 'ok out' } -Auswerten { @{ Zusammenfassung = 'fine'; Kennzahlen = @{ Abweichung = '5' } } })
)
Check 'error: exception is a failure with message' ($schlecht[0].Status -eq 'gescheitert' -and $schlecht[0].Fehler -eq 'boom')
Check 'error: exit code outside OkCodes is a failure' ($schlecht[1].Status -eq 'gescheitert' -and $schlecht[1].Fehler -eq 'Exitcode 3' -and $schlecht[1].Zusammenfassung -eq '')
Check 'error: failing evaluation is a failure' ($schlecht[2].Status -eq 'gescheitert' -and $schlecht[2].Fehler -like 'Auswertung:*cannot read*')
Check 'error: later step still runs' ($schlecht[3].Status -eq 'ok' -and $schlecht[3].Zusammenfassung -eq 'fine')
$q = New-QcProtokoll '2026-12-14' $schlecht $null 'cmd'
Check 'error: protocol names the failed steps' ($q.Contains('**3 von 4 Schritten gescheitert:** Wirft, CRAP-Bericht, Auswertung kaputt'))
Check 'error: protocol marks each failed step' (([regex]::Matches($q, '\*\*GESCHEITERT:\*\*')).Count -eq 3)
Check 'error: table shows status' ($q.Contains('| Wirft | gescheitert |') -and $q.Contains('| Laeuft weiter | ok |'))
Check 'error: verlauf row uses a dash for the failed CRAP step' ($q.Contains("| 2026-12-14 | leicht | $dash | $dash | $dash | $dash | $dash | 5 |"))
Check 'error: no earlier round is said so' ($q.Contains("Keine fr${ue}here Runde"))

# --- Helpers.
$header = "- **Abdeckung Core:** Zeilen 98,6 % (17370 von 17624), Zweige 94,8 % (6621 von 6986)`n- **Methoden:** 2387, davon 14 mit CRAP ueber 30`n"
$k = Get-CrapKennzahlen $header
Check 'crap header: numbers' ($k.Zeilen -eq '98,6 %' -and $k.Zweige -eq '94,8 %' -and $k.Methoden -eq '2387' -and $k.Ueber30 -eq '14')
Check 'crap header: unreadable gives null' ($null -eq (Get-CrapKennzahlen 'nothing'))
$v = Get-CrapVergleich "text`n## Vergleich zum vorigen Bericht`n`n- a`n- b`n`n<!-- crap-data`n{}`n-->"
Check 'crap comparison: section without data block' ($v -eq "- a`n- b")
Check 'crap comparison: none gives empty' ((Get-CrapVergleich 'no section') -eq '')

$auml = [string][char]0xE4
$ss = [string][char]0xDF
Check 'packages: German all-clear' ((Get-PaketBefund "F${ue}r das angegebene Projekt `"A`" liegen gem${auml}${ss} den aktuellen Quellen keine anf${auml}lligen Pakete vor.") -eq 'keine')
Check 'packages: English all-clear' ((Get-PaketBefund "The given project ``A`` has no vulnerable packages given the current sources.") -eq 'keine')
Check 'packages: English finding' ((Get-PaketBefund "Project ``A`` has the following vulnerable packages`n   [net10.0]:`n   Top-level Package  Resolved  Severity`n   > Foo  1.0.0  High") -eq 'befund')
Check 'packages: German finding by package row' ((Get-PaketBefund "Projekt A`n   > Foo  1.0.0  High") -eq 'befund')
Check 'packages: unknown text is not recognised' ($null -eq (Get-PaketBefund 'something else'))

$tmp = Join-Path ([System.IO.Path]::GetTempPath()) ("qc-test-" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $tmp | Out-Null
try {
    Check 'earlier protocol: none in empty folder' ($null -eq (Get-VorigesProtokoll $tmp '2026-12-14'))
    foreach ($n in 'qc-2026-11-30.md', 'qc-2026-12-14.md', 'qc-2026-12-28.md', 'crap-2026-12-20.md') { Set-Content -LiteralPath (Join-Path $tmp $n) -Value 'x' }
    Check 'earlier protocol: newest strictly older one' ((Get-VorigesProtokoll $tmp '2026-12-28') -eq 'qc-2026-12-14.md')
    Check 'earlier protocol: ignores other files and the same date' ((Get-VorigesProtokoll $tmp '2026-12-14') -eq 'qc-2026-11-30.md')
}
finally { Remove-Item -LiteralPath $tmp -Recurse -Force }

# --- Own process steps: time limit, working folder, output.
$psExe = (Get-Command powershell.exe).Source
$t0 = Get-Date
$haengt = Invoke-QcSchritt -Id 'haengt' -Name 'Haengt' -Datei $psExe -Zeitgrenze 4 -Argumente @('-NoProfile', '-Command', 'ping.exe -n 67 127.0.0.1')
$dauer = ((Get-Date) - $t0).TotalSeconds
$restPing = @(Get-CimInstance Win32_Process -Filter "Name='PING.EXE'" | Where-Object { $_.CommandLine -match '-n 67 ' }).Count
Check 'time limit: hanging step is a failure naming the limit' ($haengt.Status -eq 'gescheitert' -and $haengt.Fehler -like 'Zeitgrenze von 4 s*')
Check 'time limit: returns long before the step would end' ($dauer -lt 40)
Check 'time limit: grandchild process of the step is ended too' ($restPing -eq 0)
$danach = Invoke-QcSchritt -Id 'danach' -Name 'Danach' -Datei $psExe -Zeitgrenze 60 -Argumente @('-NoProfile', '-Command', 'Write-Output weiter') -Auswerten { param($t) @{ Zusammenfassung = $t } }
Check 'time limit: next step still runs after a timeout' ($danach.Status -eq 'ok' -and $danach.Zusammenfassung -eq 'weiter')
$q2 = New-QcProtokoll '2026-12-14' @($haengt, $danach) $null 'x'
Check 'time limit: protocol marks the timeout' ($q2.Contains('**GESCHEITERT:** Zeitgrenze von 4 s'))

$ordner = Join-Path ([System.IO.Path]::GetTempPath()) ("qc-cwd-" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $ordner | Out-Null
try {
    Push-Location ([System.Environment]::GetFolderPath('System'))
    try {
        $cwd = Invoke-QcSchritt -Id 'cwd' -Name 'Ordner' -Datei $psExe -Arbeitsordner $ordner -Zeitgrenze 60 -Argumente @('-NoProfile', '-Command', '(Get-Location).Path')
        $ohne = Invoke-QcSchritt -Id 'cwd2' -Name 'Ohne' -Datei $psExe -Zeitgrenze 60 -Argumente @('-NoProfile', '-Command', '(Get-Location).Path')
    }
    finally { Pop-Location }
    Check 'working folder: step runs in the given folder, not the current one' ($cwd.Ausgabe -eq $ordner -and $ohne.Ausgabe -ne $ordner)
    $lang = Invoke-QcSchritt -Id 'arg' -Name 'Argumente' -Datei $psExe -Zeitgrenze 60 -Argumente @('-NoProfile', '-Command', 'Write-Output "a b"; exit 3') -OkCodes @(3)
    Check 'own process: exit code, quoted argument and output' ($lang.Status -eq 'ok' -and $lang.ExitCode -eq 3 -and $lang.Ausgabe -eq 'a b')
}
finally { Remove-Item -LiteralPath $ordner -Recurse -Force }

# A child powershell with the console set to UTF-8 (as qc-runde.ps1 does) must arrive with its umlaut intact.
$altKodierung = [Console]::OutputEncoding
try {
    try { [Console]::OutputEncoding = [System.Text.Encoding]::UTF8 } catch { }
    $umlaut = Invoke-QcSchritt -Id 'uml' -Name 'Umlaut' -Datei $psExe -Zeitgrenze 60 -Kodierung 'konsole' -Argumente @('-NoProfile', '-Command', '[Console]::OutputEncoding = [System.Text.Encoding]::UTF8; Write-Output ("H" + [char]0xE4 + "rt")')
    Check 'encoding: umlaut of a powershell child survives with the console set to UTF-8' ($umlaut.Ausgabe -eq ("H" + [char]0xE4 + "rt"))
}
finally { try { [Console]::OutputEncoding = $altKodierung } catch { } }

# A grandchild that outlives the step and keeps the output file open must not make reading fail.
$enkel = Invoke-QcSchritt -Id 'enkel' -Name 'Enkel' -Datei 'cmd.exe' -Zeitgrenze 60 -Argumente @('/c', 'start /b ping -n 12 127.0.0.1 > nul & echo fertig')
Check 'output file: readable while a grandchild still holds it open' ($enkel.Status -eq 'ok' -and $enkel.Ausgabe -like '*fertig*')
$ohneArg = Invoke-QcSchritt -Id 'oa' -Name 'OhneArgumente' -Datei 'hostname.exe' -Zeitgrenze 60
Check 'own process: a step without arguments runs' ($ohneArg.Status -eq 'ok' -and $ohneArg.Ausgabe.Length -gt 0)

$mainText = [System.IO.File]::ReadAllText((Join-Path $PSScriptRoot 'qc-runde.ps1'))
Check 'main script: every step runs in the repository root' ($mainText -match '-Arbeitsordner \$root')
Check 'main script: CRAP is the last step' ($mainText.LastIndexOf("Id = 'crap'") -gt $mainText.LastIndexOf("Id = 'ueberschneidung'") -and $mainText.LastIndexOf("Id = 'crap'") -gt $mainText.LastIndexOf("Id = 'pakete'"))
Check 'main script: the backup is the first step' ($mainText.IndexOf("Id = 'sicherung'") -gt 0 -and $mainText.IndexOf("Id = 'sicherung'") -eq $mainText.IndexOf("Id = '") -and $mainText -match 'datensicherung\.ps1')
Check 'main script: the working copies are only listed, with numbers only (#1703)' ($mainText -match "arbeitskopien\.py'\), '--groessen', '--nur-zahlen'\)" -and $mainText -notmatch '--entfernen')
Check 'main script: CRAP has its own time limit' ($mainText -match 'Zeit = \$ZeitgrenzeCrap')
# Issue #1769: the CRAP step took 5959 s on 2026-12-28; the default leaves at least twice the room of that run.
$vorgabe = [regex]::Match($mainText, '\[int\]\$ZeitgrenzeCrap = (\d+)')
Check 'main script: default CRAP time limit is at least twice the longest run (5959 s)' ($vorgabe.Success -and [int]$vorgabe.Groups[1].Value -ge 2 * 5959)
Check 'main script: a limit of 0 is honoured per step' ($mainText -match "ContainsKey\('Zeit'\)")
$ast = [System.Management.Automation.Language.Parser]::ParseFile((Join-Path $PSScriptRoot 'qc-runde.ps1'), [ref]$null, [ref]$null)
$datumParam = $ast.ParamBlock.Parameters | Where-Object { $_.Name.VariablePath.UserPath -eq 'Datum' }
Check 'main script: -Datum defaults to today' ($datumParam.DefaultValue.Extent.Text -match "Get-Date -Format 'yyyy-MM-dd'")

# --- Packages: every project needs its own verdict.
$keine = "Fuer das angegebene Projekt A liegen gem${ae}${ss} den aktuellen Quellen keine anf${ae}lligen Pakete vor."
$zweiGut = "$keine`n$keine"
Check 'packages: one verdict per project is clear' ((Get-PaketBefund $zweiGut 2) -eq 'keine')
Check 'packages: one project without a verdict is not clear' ($null -eq (Get-PaketBefund "$keine`nWarnung: Quelle nicht erreichbar" 2))
Check 'packages: count 0 keeps the old behaviour' ((Get-PaketBefund $keine) -eq 'keine')

# --- Backup step end to end (issue #1172): the protocol is committed, so no name or path of the Claude folder may reach it.
$sw = Join-Path ([IO.Path]::GetTempPath()) ('qc-sicherung-' + [guid]::NewGuid().ToString('N'))
$swKlon = Join-Path $sw 'repo'; $swCl = Join-Path $sw 'koeder-privat\claude'; $swSk = Join-Path $sw 'koeder-privat\skills'; $swZiel = Join-Path $sw 'ziel'
try {
    foreach ($d in (Join-Path $swCl 'agents'), (Join-Path $swSk 'koederskill'), $swKlon, $swZiel) { New-Item -ItemType Directory -Path $d -Force | Out-Null }
    Set-Content -LiteralPath (Join-Path $swCl 'agents\koeder-token.md') -Value 'no'
    Set-Content -LiteralPath (Join-Path $swCl 'agents\fine.md') -Value 'fine'
    Set-Content -LiteralPath (Join-Path $swSk 'koederskill\koeder-secret.md') -Value 'no'
    Set-Content -LiteralPath (Join-Path $swSk 'koederskill\ok.md') -Value 'fine'
    Set-Content -LiteralPath (Join-Path $swKlon 'a.txt') -Value 'x'
    & git -C $swKlon init -q 2>$null
    & git -C $swKlon add a.txt 2>$null
    & git -C $swKlon -c user.name=t -c user.email=t@t.invalid commit -q -m x 2>$null
    $ps = (Get-Command powershell.exe).Source
    $extra = @('-Repo', $swKlon, '-OhneVault', '-OhneGitHub', '-ClaudeOrdner', $swCl, '-SkillsOrdner', $swSk)
    $args1 = Get-SicherungArgumente $PSScriptRoot\.. '2026-12-14' $swZiel $extra
    $s1 = Invoke-QcSchritt -Id 'sicherung' -Name 'Datensicherung' -Datei $ps -Argumente $args1 -Zeitgrenze 300 -Kodierung 'konsole' -Auswerten { param($t) Get-SicherungErgebnis $t }
    $p1 = New-QcProtokoll '2026-12-14' @($s1) '' 'cmd'
    Check 'backup step: runs with the decoy folders and reports numbers' ($s1.Status -eq 'ok' -and $s1.Zusammenfassung -match 'Claude-Einrichtung 1 Dateien \(1 ausgelassen: 1 Namensfilter' -and $s1.Zusammenfassung -match 'Skills 1 gesichert')
    Check 'backup step: the protocol text holds no name and no path from the decoy folders' ($p1 -notmatch 'koeder|koeder-privat' -and $p1 -match 'Skills 1 gesichert')
    # A failure goes into the protocol as well: a locked source file puts its path into the exception text.
    $lock = [IO.File]::Open((Join-Path $swCl 'agents\fine.md'), 'Open', 'Read', 'None')
    try { $s2 = Invoke-QcSchritt -Id 'sicherung' -Name 'Datensicherung' -Datei $ps -Argumente (Get-SicherungArgumente $PSScriptRoot\.. '2026-12-15' $swZiel $extra) -Zeitgrenze 300 -Kodierung 'konsole' -Auswerten { param($t) Get-SicherungErgebnis $t } }
    finally { $lock.Close() }
    $p2 = New-QcProtokoll '2026-12-15' @($s2) '' 'cmd'
    Check 'backup step: a failed backup names no path from the decoy folders in the protocol either' ($s2.Status -ne 'ok' -and $p2 -match 'GESCHEITERT' -and $p2 -notmatch 'koeder|privat')
    # A missing Claude folder: the error text of the part names the path; it must not reach the protocol.
    $extraFehlt = @('-Repo', $swKlon, '-OhneVault', '-OhneGitHub', '-ClaudeOrdner', (Join-Path $sw 'koeder-fehlt\claude'), '-SkillsOrdner', $swSk)
    $s4 = Invoke-QcSchritt -Id 'sicherung' -Name 'Datensicherung' -Datei $ps -Argumente (Get-SicherungArgumente $PSScriptRoot\.. '2026-12-16' $swZiel $extraFehlt) -Zeitgrenze 300 -Kodierung 'konsole' -Auswerten { param($t) Get-SicherungErgebnis $t }
    $p4 = New-QcProtokoll '2026-12-16' @($s4) '' 'cmd'
    Check 'backup step: a missing Claude folder names neither the folder nor the user folder in the protocol' ($s4.Status -ne 'ok' -and $p4 -match 'Claude-Ordner fehlt' -and $p4 -notmatch 'koeder|fehlt\\|Users|AppData')
    # Counter-proof of the test itself: without -NurZahlen the same run does name them.
    $argsOhne = @($args1 | Where-Object { $_ -ne '-NurZahlen' })
    $s3 = Invoke-QcSchritt -Id 'sicherung' -Name 'Datensicherung' -Datei $ps -Argumente $argsOhne -Zeitgrenze 300 -Kodierung 'konsole' -Auswerten { param($t) Get-SicherungErgebnis $t }
    $p3 = New-QcProtokoll '2026-12-14' @($s3) '' 'cmd'
    Check 'backup step: counter-proof, without -NurZahlen the protocol would hold the names' ($p3 -match 'koeder')
}
finally { try { Remove-Item -LiteralPath $sw -Recurse -Force -ErrorAction SilentlyContinue } catch { } }
Check 'backup step: the arguments always carry -NurZahlen' ((Get-SicherungArgumente 'r' '2026-12-14') -contains '-NurZahlen' -and (Get-SicherungArgumente 'r' '2026-12-14' 'z') -contains 'z')
Check 'backup step: the main script uses the helper functions' ($mainText -match 'Get-SicherungArgumente' -and $mainText -match 'Get-SicherungErgebnis')

# --- The scripts themselves: ASCII only, parse without errors, and no Stryker call.
foreach ($f in 'qc-runde.ps1', 'qc-runde.lib.ps1', 'qc-runde.tests.ps1') {
    $path = Join-Path $PSScriptRoot $f
    $bytes = [System.IO.File]::ReadAllBytes($path)
    Check "$f is ASCII-only" (@($bytes | Where-Object { $_ -gt 127 }).Count -eq 0)
    $errs = $null
    [void][System.Management.Automation.Language.Parser]::ParseFile($path, [ref]$null, [ref]$errs)
    Check "$f parses" ($errs.Count -eq 0)
}
$main = [System.IO.File]::ReadAllText((Join-Path $PSScriptRoot 'qc-runde.ps1'))
Check 'qc-runde.ps1 does not call stryker' ($main -notmatch 'stryker\.ps1|dotnet-stryker|dotnet stryker')

if ($script:failed -gt 0) { "$script:failed failed"; exit 1 }
'all passed'
exit 0
